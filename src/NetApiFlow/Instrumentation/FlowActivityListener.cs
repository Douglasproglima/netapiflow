using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetApiFlow.Domain;
using NetApiFlow.Recording;
using NetApiFlow.Sanitization;
using NetApiFlow.Storage;

namespace NetApiFlow.Instrumentation;

internal sealed partial class FlowActivityListener : IDisposable
{
    private readonly FlowRecorder _recorder;
    private readonly IOptions<NetApiFlowOptions> _options;
    private readonly FlowMetrics _metrics;
    private readonly ActivityListener _listener;
    private readonly bool _registeredAsEnabled;
    private readonly ILogger<FlowActivityListener> _logger;
    private readonly IntervalLogLimiter _failureLog = new(TimeSpan.FromSeconds(30));
    private readonly IntervalLogLimiter _anotherListenerFailureLog = new(TimeSpan.FromSeconds(30));
    private readonly IDisposable? _liveHost;
    private int _disposed;
#if NET8_0
    private readonly HttpClientActivityTagBackfill? _httpClientActivityTagBackfill;
#endif

    private int MaxErrorMessageLength => _options.Value.Limits.MaxErrorMessageLength;

    public FlowActivityListener(FlowRecorder recorder, IOptions<NetApiFlowOptions> options, ILoggerFactory loggerFactory, FlowMetrics? metrics = null)
    {
        _recorder = recorder;
        _options = options;
        _metrics = metrics ?? FlowMetrics.CreateWithoutFactory();
        _logger = loggerFactory.CreateLogger<FlowActivityListener>();
        NullStepArgumentLog.Attach(_logger);
        _registeredAsEnabled = options.Value.Enabled;
        FlowActivitySource.RegisterListener(this, _registeredAsEnabled);

        _listener = new ActivityListener
        {
            ShouldListenTo = SafeShouldListenTo,
            Sample = SafeSample,
            ActivityStarted = SafeOnActivityStarted,
            ActivityStopped = SafeOnActivityStopped,
        };

        ActivitySource.AddActivityListener(_listener);
#if NET8_0
        var tracksHttpClient = _registeredAsEnabled && options.Value.ExternalSources.HasFlag(ExternalActivitySource.HttpClient);
        _httpClientActivityTagBackfill = tracksHttpClient
            ? new HttpClientActivityTagBackfill(loggerFactory.CreateLogger<HttpClientActivityTagBackfill>())
            : null;
#endif
        if (_registeredAsEnabled)
        {
            _liveHost = TrackedActivitySources.RegisterLiveHost(options.Value.ExternalSources, loggerFactory);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        NullStepArgumentLog.Detach(_logger);
        FlowActivitySource.UnregisterListener(this, _registeredAsEnabled);
        _listener.Dispose();
        _liveHost?.Dispose();
#if NET8_0
        _httpClientActivityTagBackfill?.Dispose();
#endif
    }

    public void CorrectClosedStep(Activity step, Exception exception)
    {
        var request = FlowTraceResolver.ForActivity(step);
        if (request is null
            || (request.ClientAbortedTheRequest && DriverCancellation.IsReportedBy(exception))
            || _recorder.GetActiveTrace(request.TraceId)?.FindSpan(step.SpanId.ToString()) is null)
        {
            return;
        }

        new FlowStep(step).MarkError(exception);
        SafeOnActivityStopped(step);
    }

    public void RecoverStartInterruptedByAnotherListener(Activity? startedStep, Exception exception)
    {
        LogAnotherListenerFailure(exception);
        var startAlreadyRecorded = startedStep?.GetTagItem(FlowTagNames.TraceId) is not null;
        if (startedStep is not null && !startAlreadyRecorded)
        {
            SafeOnActivityStarted(startedStep);
        }
    }

    public void RecoverStopInterruptedByAnotherListener(Activity step, Exception exception)
    {
        LogAnotherListenerFailure(exception);
        var traceId = FlowTraceResolver.ForActivity(step)?.TraceId;
        var recorded = traceId is null ? null : _recorder.GetActiveTrace(traceId)?.FindSpan(step.SpanId.ToString());
        if (recorded?.Status == FlowStatus.Running)
        {
            SafeOnActivityStopped(step);
        }
    }

    private void LogAnotherListenerFailure(Exception exception)
    {
        if (_anotherListenerFailureLog.TryAcquire())
        {
            Log.AnotherListenerThrew(_logger, exception);
        }
    }

    private bool SafeShouldListenTo(ActivitySource source)
    {
        try
        {
            return ShouldListenTo(source);
        }
        catch (Exception exception)
        {
            LogFailure(exception);
            return false;
        }
    }

    private ActivitySamplingResult SafeSample(ref ActivityCreationOptions<ActivityContext> options)
    {
        try
        {
            return Sample(ref options);
        }
        catch (Exception exception)
        {
            LogFailure(exception);
            return ActivitySamplingResult.None;
        }
    }

    private void SafeOnActivityStarted(Activity activity)
    {
        try
        {
            OnActivityStarted(activity);
        }
        catch (Exception exception)
        {
            LogFailure(exception);
        }
    }

    private void SafeOnActivityStopped(Activity activity)
    {
        try
        {
            OnActivityStopped(activity);
        }
        catch (Exception exception)
        {
            LogFailure(exception);
        }
    }

    private void LogFailure(Exception exception)
    {
        if (_failureLog.TryAcquire())
        {
            Log.RecordingFailed(_logger, exception);
        }
    }

    private bool ShouldListenTo(ActivitySource source) => TrackedActivitySources.Includes(source.Name, _options.Value.ExternalSources);

    private ActivitySamplingResult Sample(ref ActivityCreationOptions<ActivityContext> options)
    {
        if (!_options.Value.Enabled || TrackedActivitySources.IsDriverCommandAlreadyRecorded(options.Source.Name, Activity.Current))
        {
            return ActivitySamplingResult.None;
        }

        var traceId = FlowTraceResolver.ForSampling(options.TraceId)?.TraceId;
        return traceId is null || _recorder.GetActiveTrace(traceId) is null
            ? ActivitySamplingResult.None
            : ActivitySamplingResult.AllData;
    }

    private void OnActivityStarted(Activity activity)
    {
        if (TrackedActivitySources.IsDriverCommandAlreadyRecorded(activity.Source.Name, activity.Parent)
            || NpgsqlActivityTagNames.IsNamedLikeAConnectionOpen(activity))
        {
            return;
        }

        var traceId = FlowTraceResolver.ForActivity(activity)?.TraceId;
        var trace = traceId is null ? null : _recorder.GetActiveTrace(traceId);
        if (traceId is null || trace is null)
        {
            return;
        }

        var span = activity.Source.Name switch
        {
            HttpClientActivityTagNames.SourceName => BuildHttpClientSpan(activity, traceId, trace),
            NpgsqlActivityTagNames.SourceName => BuildNpgsqlSpan(activity, traceId, trace),
            _ => BuildFlowSpan(activity, traceId, trace),
        };

        _recorder.TryAddSpan(traceId, span);

        if (activity.Source.Name == FlowActivitySource.Name)
        {
            activity.SetTag(FlowTagNames.TraceId, traceId);
        }
    }

    private static FlowSpan BuildFlowSpan(Activity activity, string traceId, ActiveTrace trace)
    {
        var componentType = activity.GetTagItem(FlowTagNames.ComponentType) as string;
        var type = componentType is not null && Enum.TryParse<ComponentType>(componentType, out var parsed)
            ? parsed
            : ComponentType.Custom;

        return new FlowSpan
        {
            TraceId = traceId,
            SpanId = activity.SpanId.ToString(),
            ParentSpanId = ResolveParentSpanId(activity, trace),
            Sequence = trace.NextSequence(),
            Component = activity.GetTagItem(FlowTagNames.Component) as string ?? activity.OperationName,
            Operation = activity.GetTagItem(FlowTagNames.Operation) as string ?? activity.OperationName,
            Type = type,
            StartedAt = activity.StartTimeUtc,
            Status = FlowStatus.Running,
        };
    }

    /// <summary>
    /// The real method/host/path only become reliably available in <see cref="OnActivityStopped"/>:
    /// on <c>net8.0</c> they are backfilled by a <c>HttpClientActivityTagBackfill</c> subscriber
    /// whose ordering relative to this callback is not guaranteed. The span starts with a generic
    /// name and is finalized on completion.
    /// </summary>
    private static FlowSpan BuildHttpClientSpan(Activity activity, string traceId, ActiveTrace trace) =>
        new()
        {
            TraceId = traceId,
            SpanId = activity.SpanId.ToString(),
            ParentSpanId = ResolveParentSpanId(activity, trace),
            Sequence = trace.NextSequence(),
            Component = "HttpClient",
            Operation = "HTTP request",
            Type = ComponentType.Http,
            StartedAt = activity.StartTimeUtc,
            Status = FlowStatus.Running,
        };

    /// <summary>
    /// The command text only lands on the <see cref="Activity"/> while the command runs, so the
    /// span starts with a generic name and is finalized on completion.
    /// </summary>
    private static FlowSpan BuildNpgsqlSpan(Activity activity, string traceId, ActiveTrace trace) =>
        new()
        {
            TraceId = traceId,
            SpanId = activity.SpanId.ToString(),
            ParentSpanId = ResolveParentSpanId(activity, trace),
            Sequence = trace.NextSequence(),
            Component = NpgsqlActivityTagNames.SourceName,
            Operation = "SQL command",
            Type = ComponentType.Database,
            StartedAt = activity.StartTimeUtc,
            Status = FlowStatus.Running,
        };

    private void OnActivityStopped(Activity activity)
    {
        var traceId = FlowTraceResolver.ForActivity(activity)?.TraceId;
        var trace = traceId is null ? null : _recorder.GetActiveTrace(traceId);
        if (traceId is null || trace is null)
        {
            return;
        }

        var spanId = activity.SpanId.ToString();
        var existing = trace.FindSpan(spanId)
            ?? StartCommandNamedLikeAConnectionOpen(activity, traceId, trace);
        if (existing is null)
        {
            return;
        }

        var (updated, isErrorOrigin) = activity.Source.Name switch
        {
            HttpClientActivityTagNames.SourceName => CompleteHttpClientSpan(activity, existing),
            NpgsqlActivityTagNames.SourceName => CompleteNpgsqlSpan(activity, existing),
            _ => CompleteFlowSpan(activity, existing),
        };

        _recorder.CompleteSpan(traceId, updated);

        if (isErrorOrigin)
        {
            PropagateStatusToAncestors(trace, activity.Parent, FlowStatus.Error);
        }
        else if (updated.Status == FlowStatus.Cancelled)
        {
            PropagateStatusToAncestors(trace, activity.Parent, FlowStatus.Cancelled);
        }
    }

    private FlowSpan? StartCommandNamedLikeAConnectionOpen(Activity activity, string traceId, ActiveTrace trace)
    {
        if (!NpgsqlActivityTagNames.IsNamedLikeAConnectionOpen(activity)
            || NpgsqlActivityTagNames.StatementOf(activity) is null
            || TrackedActivitySources.IsDriverCommandAlreadyRecorded(activity.Source.Name, activity.Parent))
        {
            return null;
        }

        var span = BuildNpgsqlSpan(activity, traceId, trace);
        return _recorder.TryAddSpan(traceId, span) ? span : null;
    }

    private static bool IsCancellationTypeAbortedByTheClient(Activity activity, string? errorType) =>
        errorType is "System.Threading.Tasks.TaskCanceledException" or "System.OperationCanceledException"
        && FlowTraceResolver.ForActivity(activity)?.ClientAbortedTheRequest == true;

    private static bool IsCancellationByTheClient(Activity activity) =>
        (string?)activity.GetTagItem(FlowTagNames.ErrorIsCancellation) == bool.TrueString
        && FlowTraceResolver.ForActivity(activity)?.ClientAbortedTheRequest == true;

    private static bool ErrorStaysInTheStep(Activity activity) =>
        (string?)activity.GetTagItem(FlowTagNames.ErrorStaysInTheStep) == bool.TrueString;

    private (FlowSpan Span, bool IsErrorOrigin) CompleteFlowSpan(Activity activity, FlowSpan existing)
    {
        var isErrorOrigin = (string?)activity.GetTagItem(FlowTagNames.ErrorOrigin) == bool.TrueString
            && !IsCancellationByTheClient(activity);
        var status = isErrorOrigin || existing.Status == FlowStatus.Error || ErrorStaysInTheStep(activity)
            ? FlowStatus.Error
            : IsCancellationByTheClient(activity) || existing.Status == FlowStatus.Cancelled
                ? FlowStatus.Cancelled
                : FlowStatus.Success;

        var updated = existing with
        {
            EndedAt = activity.StartTimeUtc + activity.Duration,
            DurationMicros = (long)activity.Duration.TotalMicroseconds,
            Status = status,
            ErrorType = activity.GetTagItem(FlowTagNames.ErrorType) as string,
            ErrorMessage = ErrorMessageSanitizer.Sanitize(activity.GetTagItem(FlowTagNames.ErrorMessage) as string, MaxErrorMessageLength),
            IsErrorOrigin = isErrorOrigin,
            Tags = BuildFlowSpanTags(activity, existing),
        };

        return (updated, isErrorOrigin);
    }

    private IReadOnlyDictionary<string, string> BuildFlowSpanTags(Activity activity, FlowSpan existing)
    {
        var limits = _options.Value.Limits;
        var opensTheStatement = IsSqlStepOfNetApiFlow(existing);
        Dictionary<string, string>? tags = null;
        var droppedCount = 0;

        foreach (var (activityKey, value) in activity.Tags)
        {
            var key = activityKey;
            if (value is null || key.StartsWith(FlowTagNames.ReservedPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            if (opensTheStatement && key == SqlTagNames.QueryText)
            {
                if (activity.GetTagItem(SqlTagNames.CapturedStatement) is not null)
                {
                    continue;
                }

                key = SqlTagNames.CapturedStatement;
            }

            if ((tags?.Count ?? 0) >= limits.MaxTagsPerSpan)
            {
                droppedCount++;
                continue;
            }

            (tags ??= new Dictionary<string, string>(StringComparer.Ordinal))[key] =
                value.Length > limits.MaxTagValueLength ? value[..limits.MaxTagValueLength] : value;
        }

        if (droppedCount > 0)
        {
            _metrics.DroppedTags.Add(droppedCount);
        }

        return tags ?? existing.Tags;
    }

    private bool IsSqlStepOfNetApiFlow(FlowSpan span) =>
        _options.Value.CaptureSqlText
        && span.Type == ComponentType.Database
        && span.Component is SqlTagNames.EntityFrameworkCoreComponent or SqlClientDiagnosticNames.Component;

    /// <summary>
    /// Maps the outbound call's method, status code and error onto the span. The URL is reduced
    /// to <c>host/path</c> before it ever reaches <see cref="FlowSpan.Operation"/>: query string
    /// and fragment are never recorded. A 4xx/5xx response marks the span as
    /// <see cref="FlowStatus.Error"/>; only a network-level failure (no response at all) marks it as
    /// the error's origin, since an HTTP error status is a result the span itself already reports.
    /// </summary>
    private (FlowSpan Span, bool IsErrorOrigin) CompleteHttpClientSpan(Activity activity, FlowSpan existing)
    {
        var method = activity.GetTagItem(HttpClientActivityTagNames.Method) as string;
        var sanitizedTarget = OutboundUrlSanitizer.SanitizeHostAndPath(activity.GetTagItem(HttpClientActivityTagNames.UrlFull) as string);
        var statusCode = TryGetStatusCode(activity);
        var errorType = activity.GetTagItem(HttpClientActivityTagNames.ErrorType) as string;

        var cancelled = statusCode is null
            && (IsCancellationTypeAbortedByTheClient(activity, errorType) || IsCancellationByTheClient(activity));
        var isErrorOrigin = statusCode is null && errorType is not null && !cancelled;
        var status = isErrorOrigin || statusCode is >= 400
            ? FlowStatus.Error
            : cancelled ? FlowStatus.Cancelled : FlowStatus.Success;
        if (isErrorOrigin)
        {
            FailuresBelow.Report(activity, candidate => candidate is HttpRequestException { StatusCode: null } or OperationCanceledException);
        }

        var updated = existing with
        {
            Operation = method is not null && sanitizedTarget is not null ? $"{method} {sanitizedTarget}" : existing.Operation,
            EndedAt = activity.StartTimeUtc + activity.Duration,
            DurationMicros = (long)activity.Duration.TotalMicroseconds,
            Status = status,
            ErrorType = isErrorOrigin ? errorType : null,
            ErrorMessage = isErrorOrigin
                ? ErrorMessageSanitizer.Sanitize($"Outbound HTTP call to {sanitizedTarget} failed.", MaxErrorMessageLength)
                : null,
            IsErrorOrigin = isErrorOrigin,
        };

        return (updated, isErrorOrigin);
    }

    /// <summary>
    /// Tags are curated, never copied wholesale: the driver also reports connection string,
    /// database user, peer address and port, none of which NetApiFlow's own instrumentation is
    /// allowed to record. The full command text is kept only behind
    /// <see cref="NetApiFlowOptions.CaptureSqlText"/>, the same rule the EF Core interceptor follows.
    /// </summary>
    private (FlowSpan Span, bool IsErrorOrigin) CompleteNpgsqlSpan(Activity activity, FlowSpan existing)
    {
        var statement = NpgsqlActivityTagNames.StatementOf(activity);
        var failure = NpgsqlCommandFailure.From(activity);
        var cancelled = failure is not null && IsCancellationTypeAbortedByTheClient(activity, failure.Type);
        var isErrorOrigin = failure is not null && !cancelled;
        if (isErrorOrigin && failure is { Type: { } failureType })
        {
            var failureMessage = failure.Message;
            FailuresBelow.Report(activity, candidate => candidate.GetType().FullName == failureType && candidate.Message == failureMessage);
        }

        var updated = existing with
        {
            Operation = statement is null ? existing.Operation : SqlCommandDescriber.Describe(statement),
            EndedAt = activity.StartTimeUtc + activity.Duration,
            DurationMicros = (long)activity.Duration.TotalMicroseconds,
            Status = isErrorOrigin ? FlowStatus.Error : cancelled ? FlowStatus.Cancelled : FlowStatus.Success,
            ErrorType = failure?.Type,
            ErrorMessage = ErrorMessageSanitizer.Sanitize(failure?.Message, MaxErrorMessageLength),
            IsErrorOrigin = isErrorOrigin,
            Tags = BuildCapturedSqlTags(statement, existing),
        };

        return (updated, isErrorOrigin);
    }

    private IReadOnlyDictionary<string, string> BuildCapturedSqlTags(string? statement, FlowSpan existing) =>
        _options.Value.CaptureSqlText && statement is not null
            ? new Dictionary<string, string>(StringComparer.Ordinal) { [SqlTagNames.CapturedStatement] = statement }
            : existing.Tags;

    private static int? TryGetStatusCode(Activity activity) =>
        activity.GetTagItem(HttpClientActivityTagNames.StatusCode) switch
        {
            int statusCode => statusCode,
            string text when int.TryParse(text, out var parsed) => parsed,
            _ => null,
        };

    /// <summary>
    /// <see cref="Activity.Parent"/> reflects the real .NET Activity graph, which includes
    /// ambient parents NetApiFlow never recorded as a span (e.g. ASP.NET Core's own request
    /// Activity for the root span of a trace). Only a parent already present in this trace's own
    /// spans is a real NetApiFlow parent; anything else means this span is the trace's root, and
    /// the API contract requires a root span's <c>parentSpanId</c> to
    /// be <see langword="null"/>, not a dangling id the frontend can never resolve.
    /// </summary>
    private static string? ResolveParentSpanId(Activity activity, ActiveTrace trace)
    {
        var parentSpanId = activity.Parent?.SpanId.ToString();
        return parentSpanId is not null && trace.FindSpan(parentSpanId) is not null
            ? parentSpanId
            : null;
    }

    private void PropagateStatusToAncestors(ActiveTrace trace, Activity? parent, FlowStatus status)
    {
        while (parent is not null)
        {
            var parentSpanId = parent.SpanId.ToString();
            var parentSpan = trace.FindSpan(parentSpanId);
            if (parentSpan is not null && parentSpan.Status != FlowStatus.Error && parentSpan.Status != status)
            {
                _recorder.UpdateSpan(trace.TraceId, parentSpan with { Status = status });
            }

            parent = parent.Parent;
        }
    }

    private static partial class Log
    {
        [LoggerMessage(
            EventId = 161965631,
            EventName = "RecordingFailed",
            Level = LogLevel.Error,
            Message = "NetApiFlow: recording a step failed, so the step may be missing from its trace. The request was not affected. This is logged at most once every 30 seconds.")]
        public static partial void RecordingFailed(ILogger logger, Exception exception);

        [LoggerMessage(
            EventId = 849780006,
            EventName = "AnotherListenerThrew",
            Level = LogLevel.Warning,
            Message = "NetApiFlow: another ActivityListener threw while a NetApiFlow step started or stopped. NetApiFlow caught the exception, so the request was not affected, but that listener may have missed the step. This is logged at most once every 30 seconds.")]
        public static partial void AnotherListenerThrew(ILogger logger, Exception exception);
    }
}
