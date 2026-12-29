using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Recording;
using NetApiFlow.Routing;

namespace NetApiFlow.Middleware;

internal sealed class FlowRequestState
{
    private const string TraceIdHeaderName = "X-NetApiFlow-TraceId";
    private const string W3CTraceIdTagName = "w3c.trace_id";
    private const string TenantTagName = "tenant";

    private readonly FlowRecorder _recorder;
    private readonly RequestTracingDecider _decider;
    private readonly NetApiFlowOptions _options;
    private readonly HttpResponse _response;
    private readonly DateTime _startedAtUtc;
    private readonly bool _traceByFullPath;
    private bool _reservationHeld;
    private bool _decided;
    private bool _headerRegistered;
    private bool _publishedWhenRoutingFailed;
    private bool _routeSettled;
    private bool _finished;

    public FlowRequestState(
        FlowRecorder recorder,
        RequestTracingDecider decider,
        NetApiFlowOptions options,
        HttpResponse response,
        string traceId,
        ActivityTraceId w3cTraceId,
        DateTime startedAtUtc,
        bool reserved,
        bool traceByFullPath)
    {
        _recorder = recorder;
        _decider = decider;
        _options = options;
        _response = response;
        TraceId = traceId;
        W3CTraceId = w3cTraceId;
        _startedAtUtc = startedAtUtc;
        _reservationHeld = reserved;
        _traceByFullPath = traceByFullPath;
    }

    public string TraceId { get; }

    public ActivityTraceId W3CTraceId { get; }

    public bool HasW3CTraceId => W3CTraceId != default;

    public int MaxErrorMessageLength => _options.Limits.MaxErrorMessageLength;

    public bool RecordsTo(FlowRecorder recorder) => ReferenceEquals(_recorder, recorder);

    public bool Opened { get; private set; }

    public bool Discarded { get; private set; }

    public bool IsRecording => !_finished && !Discarded && (Opened || _reservationHeld);

    public void MarkFinished() => _finished = true;

    public bool ClientAbortedTheRequest => !_finished && _response.HttpContext.RequestAborted.IsCancellationRequested;

    public bool ACancellationWasThrownAfterTheClientLeft { get; private set; }

    public void NoteACancellationThrownInTheRequest()
    {
        try
        {
            ACancellationWasThrownAfterTheClientLeft |= ClientAbortedTheRequest;
        }
        catch (Exception exception)
        {
            _decider.LogFailure(exception);
        }
    }

    public bool CaptureMinimalApiEndpoints => _options.CaptureMinimalApiEndpoints;

    public void RegisterHeaderWhenTheFullPathAccepts()
    {
        if (_traceByFullPath && _reservationHeld)
        {
            RegisterHeader();
        }
    }

    public void OpenWhenRoutingFailed(FlowRecorder recorder)
    {
        if (!RecordsTo(recorder) || _decided || _finished || !_traceByFullPath)
        {
            return;
        }

        var path = _response.HttpContext.Request.Path;
        if (IsTheOpenApiDocument(path))
        {
            _decided = true;
            ReleaseReservation();
            return;
        }

        if (MayBeOursUnderAPathBaseNotYetApplied(path))
        {
            return;
        }

        _decided = true;
        try
        {
            Open(_response.HttpContext, NetApiFlowMiddleware.UnmatchedRouteTemplate);
            _publishedWhenRoutingFailed = Opened;
        }
        catch (Exception exception)
        {
            _decider.LogFailure(exception);
        }
    }

    private bool IsTheOpenApiDocument(PathString pathRelativeToPathBase) =>
        string.Equals(pathRelativeToPathBase.Value, _options.OpenApiDocumentPath, StringComparison.OrdinalIgnoreCase);

    private bool MayBeOursUnderAPathBaseNotYetApplied(PathString fullPath)
    {
        var path = fullPath.Value ?? string.Empty;
        var dashboard = _options.DashboardBasePath.TrimEnd('/');
        return path.EndsWith(_options.OpenApiDocumentPath, StringComparison.OrdinalIgnoreCase)
            || (dashboard.Length > 0
                && (path.EndsWith(dashboard, StringComparison.OrdinalIgnoreCase)
                    || path.Contains(dashboard + "/", StringComparison.OrdinalIgnoreCase)));
    }

    public void OpenForTheMatchedEndpoint(HttpContext context)
    {
        if (_publishedWhenRoutingFailed)
        {
            SettleTheRoutePublishedWhenRoutingFailed(context);
            return;
        }

        if (_decided)
        {
            return;
        }

        _decided = true;
        try
        {
            var reExecution = IsReExecution(context);
            if (!AcceptsTheMatchedEndpoint(context, reExecution))
            {
                ReleaseReservation();
                return;
            }

            Open(context, RouteTemplateOf(context, reExecution));
        }
        catch (Exception exception)
        {
            _decider.LogFailure(exception);
            ReleaseReservation();
        }
    }

    private void SettleTheRoutePublishedWhenRoutingFailed(HttpContext context)
    {
        if (_routeSettled || IsReExecution(context))
        {
            return;
        }

        _routeSettled = true;
        try
        {
            if (!_decider.ShouldTraceMatchedEndpoint(context.GetEndpoint(), context.Request.Path.Value ?? "/"))
            {
                Discarded = true;
                context.Items.Remove(FlowHttpContextItems.TraceStarted);
                _recorder.DiscardPublished(TraceId);
                return;
            }

            _recorder.CorrectRouteTemplate(TraceId, RouteTemplateOf(context, reExecution: false));
        }
        catch (Exception exception)
        {
            _decider.LogFailure(exception);
        }
    }

    private static string RouteTemplateOf(HttpContext context, bool reExecution) =>
        !reExecution && context.GetEndpoint() is RouteEndpoint { RoutePattern.RawText: { } rawText }
            ? RouteTemplateNormalizer.Normalize(rawText)
            : NetApiFlowMiddleware.UnmatchedRouteTemplate;

    private static bool IsReExecution(HttpContext context) =>
        context.Features.Get<IStatusCodeReExecuteFeature>() is not null
        || context.Features.Get<IExceptionHandlerFeature>() is not null;

    private bool AcceptsTheMatchedEndpoint(HttpContext context, bool reExecution) =>
        reExecution
            ? _traceByFullPath
            : _decider.ShouldTraceMatchedEndpoint(context.GetEndpoint(), context.Request.Path.Value ?? "/");

    public void OpenWhenNoEndpointWasMatched(HttpContext context)
    {
        if (_decided || !_traceByFullPath)
        {
            return;
        }

        _decided = true;
        try
        {
            Open(context, RouteTemplateOf(context, IsReExecution(context)));
        }
        catch (Exception exception)
        {
            _decider.LogFailure(exception);
        }
    }

    public void ReleaseReservation()
    {
        if (_reservationHeld && !Opened)
        {
            _recorder.DiscardReserved(TraceId);
        }

        _reservationHeld = false;
    }

    private void Open(HttpContext context, string routeTemplate)
    {
        var tags = OpeningTags(context);
        var published = _reservationHeld
            ? _recorder.PublishReserved(TraceId, routeTemplate, tags)
            : _recorder.TryStartTrace(TraceId, context.Request.Method, routeTemplate, _startedAtUtc, tags);
        if (!published)
        {
            return;
        }

        Opened = true;
        _reservationHeld = false;
        context.Items[FlowHttpContextItems.TraceStarted] = true;
        if (_options.EmitTraceIdHeader)
        {
            RegisterHeader();
        }
    }

    private Dictionary<string, string> OpeningTags(HttpContext context)
    {
        var tags = new Dictionary<string, string>(StringComparer.Ordinal);
        if (HasW3CTraceId)
        {
            tags[W3CTraceIdTagName] = W3CTraceId.ToHexString();
        }

        try
        {
            var tenant = context.RequestServices?.GetService<IFlowTenantResolver>()?.Resolve(context);
            if (!string.IsNullOrEmpty(tenant))
            {
                tags[TenantTagName] = tenant;
            }
        }
        catch (Exception exception)
        {
            _decider.LogFailure(exception);
        }

        return tags;
    }

    private void RegisterHeader()
    {
        if (_headerRegistered)
        {
            return;
        }

        _headerRegistered = true;
        _response.OnStarting(WriteTraceIdHeaderWhenRecorded, this);
    }

    private static Task WriteTraceIdHeaderWhenRecorded(object state)
    {
        var request = (FlowRequestState)state;
        var recorded = (request.Opened && !request.Discarded) || (!request._decided && request._traceByFullPath && request._reservationHeld);
        if (recorded)
        {
            request._response.Headers[TraceIdHeaderName] = request.TraceId;
        }

        return Task.CompletedTask;
    }
}
