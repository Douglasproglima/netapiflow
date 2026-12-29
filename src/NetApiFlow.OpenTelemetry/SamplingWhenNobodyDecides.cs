using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OpenTelemetry;

namespace NetApiFlow.OpenTelemetry;

internal sealed partial class SamplingWhenNobodyDecides : BaseProcessor<Activity>
{
    private const string NetApiFlowSourceName = "NetApiFlow";
    private const string ServerActivityName = "Microsoft.AspNetCore.Hosting.HttpRequestIn";

    private static readonly object ListenerGate = new();
    private static ActivityListener? _listener;
    private static int _liveTracerProviders;
    private static ILogger? _logger;
    private static int _decisionLogged;
    private static int _failureLogged;

    private readonly ILogger? _ownLogger;
    private int _released;

    public SamplingWhenNobodyDecides(ILoggerFactory? loggerFactory)
    {
        _ownLogger = loggerFactory?.CreateLogger<SamplingWhenNobodyDecides>();
        if (_ownLogger is not null)
        {
            Volatile.Write(ref _logger, _ownLogger);
        }

        ListenOnce();
        Interlocked.Increment(ref _liveTracerProviders);
    }

    protected override void Dispose(bool disposing)
    {
        if (Interlocked.Exchange(ref _released, 1) == 0)
        {
            Interlocked.Decrement(ref _liveTracerProviders);
            Interlocked.CompareExchange(ref _logger, null, _ownLogger);
        }

        base.Dispose(disposing);
    }

    private static void ListenOnce()
    {
        lock (ListenerGate)
        {
            if (_listener is not null)
            {
                return;
            }

            _listener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == NetApiFlowSourceName,
                Sample = SafeSample,
            };
            ActivitySource.AddActivityListener(_listener);
        }
    }

    private static ActivitySamplingResult SafeSample(ref ActivityCreationOptions<ActivityContext> options)
    {
        try
        {
            return Sample(options.Parent);
        }
        catch (Exception exception)
        {
            LogOnce(ref _failureLogged, logger => SamplingFailed(logger, exception));
            return ActivitySamplingResult.None;
        }
    }

    private static ActivitySamplingResult Sample(ActivityContext parent)
    {
        if (Volatile.Read(ref _liveTracerProviders) == 0
            || parent == default
            || !NobodyDecidedTheRequest(Activity.Current)
            || Flow.CurrentTraceId is null)
        {
            return ActivitySamplingResult.None;
        }

        LogOnce(ref _decisionLogged, ExportingEveryTracedRequest);
        return ActivitySamplingResult.AllDataAndRecorded;
    }

    private static bool NobodyDecidedTheRequest(Activity? parent)
    {
        var request = parent;
        while (request?.Parent is { } above)
        {
            request = above;
        }

        return request is not null
            && request.Source.Name.Length == 0
            && request.OperationName == ServerActivityName
            && request.ParentId is null;
    }

    private static void LogOnce(ref int logged, Action<ILogger> log)
    {
        if (Volatile.Read(ref logged) == 1)
        {
            return;
        }

        var logger = Volatile.Read(ref _logger);
        if (logger is null || Interlocked.Exchange(ref logged, 1) == 1)
        {
            return;
        }

        try
        {
            log(logger);
        }
        catch (ObjectDisposedException)
        {
        }
    }

    [LoggerMessage(
        EventId = 1729384650,
        EventName = "ExportingEveryTracedRequest",
        Level = LogLevel.Information,
        Message = "NetApiFlow.OpenTelemetry exports the steps of every traced request: nothing samples the requests of this app, because no listener hears the \"Microsoft.AspNetCore\" source and no traceparent header came in. Add the ASP.NET Core instrumentation of OpenTelemetry for your sampler to apply to the steps.")]
    private static partial void ExportingEveryTracedRequest(ILogger logger);

    [LoggerMessage(
        EventId = 1729384651,
        EventName = "SamplingFailed",
        Level = LogLevel.Warning,
        Message = "NetApiFlow.OpenTelemetry could not choose the sampling of a step, and left it to the sampler of the app.")]
    private static partial void SamplingFailed(ILogger logger, Exception exception);
}
