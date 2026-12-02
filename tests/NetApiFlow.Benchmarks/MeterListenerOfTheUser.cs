using System.Diagnostics.Metrics;

namespace NetApiFlow.Benchmarks;

internal sealed class MeterListenerOfTheUser : IDisposable
{
    private readonly MeterListener _listener = new();

    public MeterListenerOfTheUser()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == "Microsoft.AspNetCore.Routing")
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((_, _, _, _) => { });
        _listener.Start();
    }

    public void Dispose() => _listener.Dispose();
}
