using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using NetApiFlow.Instrumentation;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace NetApiFlow.OpenTelemetry;

internal sealed partial class SamplingWhenNobodyDecides : BaseProcessor<Activity>
{
    private const string ServerActivityName = "Microsoft.AspNetCore.Hosting.HttpRequestIn";

    private static readonly object Gate = new();
    private static readonly ConditionalWeakTable<TracerProviderBuilder, object> ProvidersWithAProcessor = new();
    private static readonly ConditionalWeakTable<ILoggerFactory, object> HostsToldOfTheDecision = new();
    private static readonly ConditionalWeakTable<ILoggerFactory, object> HostsToldOfAFailure = new();
    private static ActivityListener? _listener;
    private static int _liveProcessors;

    private int _released;

    private SamplingWhenNobodyDecides()
    {
        ListenOnce();
        Interlocked.Increment(ref _liveProcessors);
    }

    public static void AddOnce(TracerProviderBuilder tracing)
    {
        lock (Gate)
        {
            if (ProvidersWithAProcessor.TryGetValue(tracing, out _))
            {
                return;
            }

            ProvidersWithAProcessor.Add(tracing, Gate);
        }

        tracing.AddProcessor(new SamplingWhenNobodyDecides());
    }

    protected override bool OnShutdown(int timeoutMilliseconds)
    {
        Release();
        return base.OnShutdown(timeoutMilliseconds);
    }

    protected override void Dispose(bool disposing)
    {
        Release();
        base.Dispose(disposing);
    }

    private void Release()
    {
        if (Interlocked.Exchange(ref _released, 1) == 0)
        {
            Interlocked.Decrement(ref _liveProcessors);
        }
    }

    private static void ListenOnce()
    {
        lock (Gate)
        {
            if (_listener is not null)
            {
                return;
            }

            _listener = new ActivityListener
            {
                ShouldListenTo = source => TrackedActivitySources.Includes(source.Name, TrackedActivitySources.EveryExternalSource),
                Sample = SafeSample,
            };
            ActivitySource.AddActivityListener(_listener);
        }
    }

    private static ActivitySamplingResult SafeSample(ref ActivityCreationOptions<ActivityContext> options)
    {
        try
        {
            return Sample(options.Source.Name, options.Parent);
        }
        catch (Exception exception)
        {
            LogOnce(HostsToldOfAFailure, logger => SamplingFailed(logger, exception));
            return ActivitySamplingResult.None;
        }
    }

    private static ActivitySamplingResult Sample(string sourceName, ActivityContext parent)
    {
        var enclosing = Activity.Current;
        if (Volatile.Read(ref _liveProcessors) == 0
            || !TrackedActivitySources.Includes(sourceName, TrackedActivitySources.ExternalSourcesOfLiveHosts)
            || parent == default
            || !NobodyDecidedTheRequest(enclosing)
            || TrackedActivitySources.IsDriverCommandAlreadyRecorded(sourceName, enclosing)
            || Flow.CurrentTraceId is null)
        {
            return ActivitySamplingResult.None;
        }

        LogOnce(HostsToldOfTheDecision, ExportingEveryTracedRequest);
        return ActivitySamplingResult.AllDataAndRecorded;
    }

    private static bool NobodyDecidedTheRequest(Activity? enclosing)
    {
        var request = enclosing;
        while (request?.Parent is { } above)
        {
            request = above;
        }

        return request is not null
            && request.Source.Name.Length == 0
            && request.OperationName == ServerActivityName
            && request.ParentId is null;
    }

    private static void LogOnce(ConditionalWeakTable<ILoggerFactory, object> hostsAlreadyTold, Action<ILogger> log)
    {
        var loggerFactory = TrackedActivitySources.LoggerFactoryOfTheLatestHost;
        if (loggerFactory is null || hostsAlreadyTold.TryGetValue(loggerFactory, out _))
        {
            return;
        }

        lock (Gate)
        {
            if (hostsAlreadyTold.TryGetValue(loggerFactory, out _))
            {
                return;
            }

            hostsAlreadyTold.Add(loggerFactory, Gate);
        }

        try
        {
            log(loggerFactory.CreateLogger<SamplingWhenNobodyDecides>());
        }
        catch (Exception)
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
