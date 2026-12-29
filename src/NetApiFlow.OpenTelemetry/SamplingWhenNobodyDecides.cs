using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetApiFlow.Instrumentation;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace NetApiFlow.OpenTelemetry;

internal sealed partial class SamplingWhenNobodyDecides : BaseProcessor<Activity>
{
    private const string ServerActivityName = "Microsoft.AspNetCore.Hosting.HttpRequestIn";

    private static readonly object Gate = new();
    private static readonly List<SamplingWhenNobodyDecides> LiveProcessors = [];
    private static readonly ConditionalWeakTable<TracerProviderBuilder, object> ProvidersWithAProcessor = new();
    private static ActivityListener? _listener;
    private static volatile bool _anyLiveProcessor;
    private static volatile ExternalActivitySource _externalSourcesOfLiveProcessors;
    private static ILogger? _logger;
    private static int _decisionLogged;
    private static int _failureLogged;

    private readonly ILogger? _ownLogger;
    private readonly ExternalActivitySource _externalSources;
    private int _released;

    private SamplingWhenNobodyDecides(ILoggerFactory? loggerFactory, ExternalActivitySource externalSources)
    {
        _ownLogger = loggerFactory?.CreateLogger<SamplingWhenNobodyDecides>();
        _externalSources = externalSources;
        ListenOnce();
        lock (Gate)
        {
            LiveProcessors.Add(this);
            RefreshTheLiveState();
        }
    }

    public static void AddOnce(IServiceProvider services, TracerProviderBuilder tracing)
    {
        lock (Gate)
        {
            if (ProvidersWithAProcessor.TryGetValue(tracing, out _))
            {
                return;
            }

            ProvidersWithAProcessor.Add(tracing, Gate);
        }

        tracing.AddProcessor(new SamplingWhenNobodyDecides(services.GetService<ILoggerFactory>(), ExternalSourcesOfTheApp(services)));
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

    private static ExternalActivitySource ExternalSourcesOfTheApp(IServiceProvider services)
    {
        try
        {
            return services.GetService<IOptions<NetApiFlowOptions>>()?.Value.ExternalSources ?? ExternalActivitySource.None;
        }
        catch (OptionsValidationException)
        {
            return ExternalActivitySource.None;
        }
    }

    private void Release()
    {
        if (Interlocked.Exchange(ref _released, 1) == 1)
        {
            return;
        }

        lock (Gate)
        {
            LiveProcessors.Remove(this);
            RefreshTheLiveState();
        }
    }

    private static void RefreshTheLiveState()
    {
        var externalSources = ExternalActivitySource.None;
        ILogger? logger = null;
        foreach (var processor in LiveProcessors)
        {
            externalSources |= processor._externalSources;
            logger = processor._ownLogger ?? logger;
        }

        _externalSourcesOfLiveProcessors = externalSources;
        Volatile.Write(ref _logger, logger);
        _anyLiveProcessor = LiveProcessors.Count > 0;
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
            LogOnce(ref _failureLogged, logger => SamplingFailed(logger, exception));
            return ActivitySamplingResult.None;
        }
    }

    private static ActivitySamplingResult Sample(string sourceName, ActivityContext parent)
    {
        var enclosing = Activity.Current;
        if (!_anyLiveProcessor
            || !TrackedActivitySources.Includes(sourceName, _externalSourcesOfLiveProcessors)
            || parent == default
            || !NobodyDecidedTheRequest(enclosing)
            || TrackedActivitySources.IsDriverCommandAlreadyRecorded(sourceName, enclosing)
            || Flow.CurrentTraceId is null)
        {
            return ActivitySamplingResult.None;
        }

        LogOnce(ref _decisionLogged, ExportingEveryTracedRequest);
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
