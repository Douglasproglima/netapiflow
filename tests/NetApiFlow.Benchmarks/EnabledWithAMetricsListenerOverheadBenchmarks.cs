using System.Diagnostics.Metrics;

namespace NetApiFlow.Benchmarks;

public class EnabledWithAMetricsListenerOverheadBenchmarks : OverheadBenchmarksBase
{
    private MeterListener? _userListener;

    protected override Action<NetApiFlowOptions>? ConfigureNetApiFlow => _ => { };

    protected override void StartBeforeTheHost()
    {
        var listener = new MeterListener
        {
            InstrumentPublished = (instrument, meterListener) =>
            {
                if (instrument.Meter.Name == "Microsoft.AspNetCore.Routing")
                {
                    meterListener.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((_, _, _, _) => { });
        listener.Start();
        _userListener = listener;
    }

    protected override void StopAfterTheHost() => _userListener?.Dispose();
}
