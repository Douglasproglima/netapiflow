using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Instrumentation;

namespace NetApiFlow.TestSupport;

internal sealed class MeterProbe : IDisposable
{
    private readonly MeterListener _listener = new();
    private readonly ConcurrentDictionary<string, long> _sums = new();
    private readonly ConcurrentDictionary<string, byte> _published = new();

    public MeterProbe(IMeterFactory factory)
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name != FlowMetrics.MeterName || !ReferenceEquals(instrument.Meter.Scope, factory))
            {
                return;
            }

            _published[instrument.Name] = 0;
            listener.EnableMeasurementEvents(instrument);
        };
        _listener.SetMeasurementEventCallback<long>((instrument, measurement, _, _) =>
            _sums.AddOrUpdate(instrument.Name, measurement, (_, current) => current + measurement));
        _listener.Start();
    }

    public IReadOnlyCollection<string> PublishedInstruments => [.. _published.Keys];

    public static IMeterFactory NewFactory() =>
        new ServiceCollection().AddMetrics().BuildServiceProvider().GetRequiredService<IMeterFactory>();

    public long Sum(string instrumentName) => _sums.GetValueOrDefault(instrumentName);

    public void Dispose() => _listener.Dispose();
}
