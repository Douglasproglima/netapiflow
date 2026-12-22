using System.Diagnostics.Metrics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetApiFlow.Recording;
using NetApiFlow.Storage;

namespace NetApiFlow.Instrumentation;

internal sealed partial class RoutingFailureListener : IDisposable
{
    private const string MeterName = "Microsoft.AspNetCore.Routing";
    private const string MatchAttemptsInstrumentName = "aspnetcore.routing.match_attempts";
    private const string MatchStatusTagName = "aspnetcore.routing.match_status";
    private const string FailureStatus = "failure";

    private readonly FlowRecorder _recorder;
    private readonly IOptions<NetApiFlowOptions> _options;
    private readonly IMeterFactory? _meterFactory;
    private readonly ILogger<RoutingFailureListener> _logger;
    private readonly IntervalLogLimiter _failureLog = new(TimeSpan.FromSeconds(30));
    private MeterListener? _listener;
    private volatile bool _disposed;

    public RoutingFailureListener(
        FlowRecorder recorder,
        IOptions<NetApiFlowOptions> options,
        ILogger<RoutingFailureListener> logger,
        IMeterFactory? meterFactory = null)
    {
        _recorder = recorder;
        _options = options;
        _logger = logger;
        _meterFactory = meterFactory;
    }

    internal bool IsSubscribed => _listener is not null;

    public void Start()
    {
        if (_disposed || _listener is not null || _meterFactory is null || !_options.Value.Enabled)
        {
            return;
        }

        var listener = new MeterListener { InstrumentPublished = OnInstrumentPublished };
        listener.SetMeasurementEventCallback<long>(OnMeasurement);
        listener.Start();
        _listener = listener;
    }

    public void Dispose()
    {
        _disposed = true;
        _listener?.Dispose();
    }

    private void OnInstrumentPublished(Instrument instrument, MeterListener listener)
    {
        if (instrument.Meter.Name == MeterName
            && instrument.Name == MatchAttemptsInstrumentName
            && ReferenceEquals(instrument.Meter.Scope, _meterFactory))
        {
            listener.EnableMeasurementEvents(instrument);
        }
    }

    private void OnMeasurement(Instrument instrument, long measurement, ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state)
    {
        if (_disposed || !ReportsAFailure(tags))
        {
            return;
        }

        try
        {
            FlowTraceResolver.ForCurrentActivity()?.OpenWhenRoutingFailed(_recorder);
        }
        catch (Exception exception)
        {
            if (_failureLog.TryAcquire())
            {
                Log.PublishingFailed(_logger, exception);
            }
        }
    }

    private static bool ReportsAFailure(ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        foreach (var tag in tags)
        {
            if (tag.Key == MatchStatusTagName)
            {
                return tag.Value is FailureStatus;
            }
        }

        return false;
    }

    private static partial class Log
    {
        [LoggerMessage(EventId = 1358002453, EventName = "PublishingFailed", Level = LogLevel.Warning, Message = "NetApiFlow: showing a request no endpoint matched failed, so it appears when it ends. The request was not affected. This is logged at most once every 30 seconds.")]
        public static partial void PublishingFailed(ILogger logger, Exception exception);
    }
}
