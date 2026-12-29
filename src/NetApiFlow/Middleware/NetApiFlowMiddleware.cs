using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetApiFlow.Domain;
using NetApiFlow.Instrumentation;
using NetApiFlow.Recording;
using NetApiFlow.Storage;

namespace NetApiFlow.Middleware;

internal sealed partial class NetApiFlowMiddleware(
    RequestDelegate next,
    FlowRecorder recorder,
    IOptions<NetApiFlowOptions> options,
    RequestTracingDecider decider,
    ILogger<NetApiFlowMiddleware> logger)
{
    internal const string UnmatchedRouteTemplate = "(unmatched)";

    private readonly IntervalLogLimiter _failureLog = new(TimeSpan.FromSeconds(30));

    public NetApiFlowMiddleware(RequestDelegate next, FlowRecorder recorder, IOptions<NetApiFlowOptions> options)
        : this(
            next,
            recorder,
            options,
            new RequestTracingDecider(options, NullLogger<RequestTracingDecider>.Instance),
            NullLogger<NetApiFlowMiddleware>.Instance)
    {
    }

    [ThreadStatic]
    private static bool _notingAThrownCancellation;

    static NetApiFlowMiddleware() => AppDomain.CurrentDomain.FirstChanceException += NoteACancellationOfTheRequest;

    private static void NoteACancellationOfTheRequest(object? sender, FirstChanceExceptionEventArgs thrown)
    {
        if (_notingAThrownCancellation)
        {
            return;
        }

        _notingAThrownCancellation = true;
        try
        {
            if (thrown.Exception is OperationCanceledException or IOException)
            {
                FlowTraceResolver.ForCurrentActivity()?.NoteACancellationThrownInTheRequest();
            }
        }
        catch (Exception)
        {
        }
        finally
        {
            _notingAThrownCancellation = false;
        }
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var flowOptions = options.Value;
        if (!flowOptions.Enabled)
        {
            await next(context);
            return;
        }

        var state = TryStartRequest(context, flowOptions);
        if (state is null)
        {
            await next(context);
            return;
        }

        Exception? caughtException = null;
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            caughtException = ex;
            throw;
        }
        finally
        {
            TryFinishRequest(context, state, caughtException);
        }
    }

    private FlowRequestState? TryStartRequest(HttpContext context, NetApiFlowOptions flowOptions)
    {
        var traceId = ActivityTraceId.CreateRandom().ToHexString();
        var startedAtUtc = DateTime.UtcNow;
        var reserved = false;
        try
        {
            reserved = recorder.TryReserveTrace(traceId, context.Request.Method, startedAtUtc);
            return StartRequest(context, flowOptions, traceId, startedAtUtc, reserved);
        }
        catch (Exception exception)
        {
            LogFailure(exception);
            AbandonRequest(context, traceId, reserved);
            return null;
        }
    }

    private void AbandonRequest(HttpContext context, string traceId, bool reserved)
    {
        if (reserved)
        {
            recorder.DiscardReserved(traceId);
        }

        context.Items.Remove(FlowHttpContextItems.RequestState);
        FlowTraceResolver.Detach();
    }

    private void TryFinishRequest(HttpContext context, FlowRequestState state, Exception? caughtException)
    {
        try
        {
            FinishRequest(context, state, caughtException);
        }
        catch (Exception exception)
        {
            LogFailure(exception);
        }
        finally
        {
            FlowTraceResolver.Detach();
        }
    }

    private void LogFailure(Exception exception)
    {
        if (_failureLog.TryAcquire())
        {
            Log.TracingFailed(logger, exception);
        }
    }

    private FlowRequestState StartRequest(HttpContext context, NetApiFlowOptions flowOptions, string traceId, DateTime startedAtUtc, bool reserved)
    {
        var serverActivity = Activity.Current;
        var traceByFullPath = decider.ShouldTraceFullPath(context.Request.Path.Value ?? "/");
        var state = new FlowRequestState(
            recorder, decider, flowOptions, context.Response, traceId, serverActivity?.TraceId ?? default, startedAtUtc, reserved, traceByFullPath);
        FlowTraceResolver.Attach(serverActivity, state);
        context.Items[FlowHttpContextItems.RequestState] = state;
        if (flowOptions.EmitTraceIdHeader)
        {
            state.RegisterHeaderWhenTheFullPathAccepts();
        }

        return state;
    }

    private void FinishRequest(HttpContext context, FlowRequestState state, Exception? caughtException)
    {
        try
        {
            state.OpenWhenNoEndpointWasMatched(context);
            state.ReleaseReservation();
            if (state.Opened)
            {
                CompleteTrace(context, state, caughtException);
            }
        }
        finally
        {
            state.MarkFinished();
        }
    }

    private void CompleteTrace(HttpContext context, FlowRequestState state, Exception? caughtException)
    {
        var traceId = state.TraceId;
        var stepFailure = caughtException ?? context.Features.Get<IExceptionHandlerFeature>()?.Error;
        var clientAbortWasSwallowed = caughtException is null && ClientAbortWasSwallowedByTheFramework(context, state);
        CloseStepsLeftOpen(context, traceId, stepFailure, clientAbortWasSwallowed);

        var status = caughtException switch
        {
            OperationCanceledException when context.RequestAborted.IsCancellationRequested => FlowStatus.Cancelled,
            not null when context.RequestAborted.IsCancellationRequested && DriverCancellation.IsReportedBy(caughtException) => FlowStatus.Cancelled,
            null when context.RequestAborted.IsCancellationRequested && FailureSwallowedByAnExceptionPage(context) is { } swallowed && DriverCancellation.IsReportedBy(swallowed) => FlowStatus.Cancelled,
            OperationCanceledException => FlowStatus.Timeout,
            not null => FlowStatus.Error,
            null when context.Response.StatusCode >= 500 => FlowStatus.Error,
            null when clientAbortWasSwallowed => FlowStatus.Cancelled,
            _ => FlowStatus.Success,
        };

        recorder.CompleteTrace(traceId, HttpStatusSentFor(context, status, caughtException), status, caughtException?.Message);
    }

    private static bool ClientAbortWasSwallowedByTheFramework(HttpContext context, FlowRequestState state) =>
        state.ClientAbortedTheRequest
        && (context.Response.StatusCode == StatusCodes.Status499ClientClosedRequest
            || (context.Response.HasStarted && state.ACancellationWasThrownAfterTheClientLeft));

    private static Exception? FailureSwallowedByAnExceptionPage(HttpContext context) =>
        context.Features.Get<IExceptionHandlerFeature>()?.Error
        ?? (context.Items.TryGetValue(FlowHttpContextItems.SwallowedException, out var swallowed) ? swallowed as Exception : null);

    private static int HttpStatusSentFor(HttpContext context, FlowStatus status, Exception? caughtException)
    {
        if (status == FlowStatus.Cancelled && !context.Response.HasStarted)
        {
            return StatusCodes.Status499ClientClosedRequest;
        }

        if (caughtException is null || context.Response.HasStarted)
        {
            return context.Response.StatusCode;
        }

        return caughtException is BadHttpRequestException badRequest
            ? badRequest.StatusCode
            : StatusCodes.Status500InternalServerError;
    }

    private static void CloseStepsLeftOpen(HttpContext context, string traceId, Exception? failure, bool clientAbortWasSwallowed)
    {
        context.RequestServices?.GetService<FlowAuthorizationFilterListener>()?.CloseOrphanedSteps(traceId, failure);
        context.RequestServices?.GetService<SqlClientCommandListener>()?.CloseCommandsLeftOpen(traceId, failure, clientAbortWasSwallowed);
        CloseImplicitEndpointStep(context, failure, clientAbortWasSwallowed);
    }

    private static void CloseImplicitEndpointStep(HttpContext context, Exception? failure, bool clientAbortWasSwallowed)
    {
        if (!context.Items.Remove(FlowHttpContextItems.ImplicitEndpointStep, out var opened) || opened is not FlowStep step)
        {
            return;
        }

        failure ??= context.Items.TryGetValue(FlowHttpContextItems.SwallowedException, out var swallowed) ? swallowed as Exception : null;

        if (failure is not null)
        {
            step.MarkError(failure);
        }
        else if (clientAbortWasSwallowed)
        {
            step.MarkCancelledByTheClient();
        }
        else if (context.Response.StatusCode >= StatusCodes.Status500InternalServerError)
        {
            step.MarkFailedWithoutException();
        }

        step.Dispose();
    }

    private static partial class Log
    {
        [LoggerMessage(
            EventId = 1607516680,
            EventName = "TracingFailed",
            Level = LogLevel.Error,
            Message = "NetApiFlow: tracing a request failed, so the request may be missing from history. The request was not affected. This is logged at most once every 30 seconds.")]
        public static partial void TracingFailed(ILogger logger, Exception exception);
    }
}
