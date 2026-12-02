using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace NetApiFlow.Benchmarks;

internal sealed class DropCounter : IDisposable
{
    private readonly MeterListener _listener = new();
    private readonly ConcurrentDictionary<string, long> _totals = new();

    public DropCounter()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == "NetApiFlow" && IsADropOrAFailure(instrument.Name))
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((instrument, measurement, _, _) =>
            _totals.AddOrUpdate(instrument.Name, measurement, (_, total) => total + measurement));
        _listener.Start();
    }

    public string Summary() =>
        _totals.IsEmpty
            ? "nothing dropped"
            : string.Join(", ", _totals.OrderBy(total => total.Key).Select(total => $"{total.Key}={total.Value}"));

    public void Dispose() => _listener.Dispose();

    private static bool IsADropOrAFailure(string instrumentName) =>
        instrumentName.Contains("dropped", StringComparison.Ordinal) || instrumentName.Contains("failures", StringComparison.Ordinal);
}
