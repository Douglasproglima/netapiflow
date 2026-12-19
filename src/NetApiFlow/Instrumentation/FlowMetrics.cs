using System.Diagnostics.Metrics;

namespace NetApiFlow.Instrumentation;

internal sealed class FlowMetrics
{
    public const string MeterName = "NetApiFlow";

    public FlowMetrics(IMeterFactory meterFactory)
        : this(meterFactory.Create(new MeterOptions(MeterName)))
    {
    }

    private FlowMetrics(Meter meter)
    {
        DroppedTraces = meter.CreateCounter<long>("netapiflow.traces.dropped", description: "Traces not tracked because the active-trace limit was reached.");
        DroppedSpans = meter.CreateCounter<long>("netapiflow.spans.dropped", description: "Spans discarded because the per-trace span limit was reached.");
        PersistenceFailures = meter.CreateCounter<long>("netapiflow.persistence.failures", description: "Traces that failed to persist, or were dropped because the persistence queue was full.");
        SampledOutTraces = meter.CreateCounter<long>("netapiflow.traces.sampled_out", description: "Traces discarded by tail-based sampling before reaching the persistence queue.");
        DroppedLogs = meter.CreateCounter<long>("netapiflow.logs.dropped", description: "Log entries discarded because the per-span log limit was reached.");
        DroppedTags = meter.CreateCounter<long>("netapiflow.tags.dropped", description: "Tags discarded because the per-span tag limit was reached.");
        DroppedEvents = meter.CreateCounter<long>("netapiflow.events.dropped", description: "Events not delivered to the listeners because the event queue was full.");
        PersistenceDropped = meter.CreateCounter<long>("netapiflow.persistence.dropped", description: "Traces dropped because the persistence queue was full.");
        SseClientsRefused = meter.CreateCounter<long>("netapiflow.sse.clients.refused", description: "Dashboard stream clients refused with 503 because the client limit was reached.");
        SseEventsDropped = meter.CreateCounter<long>("netapiflow.sse.events.dropped", description: "Events dropped from the queue of a dashboard stream client that fell behind.");
    }

    public Counter<long> DroppedTraces { get; }

    public Counter<long> DroppedSpans { get; }

    public Counter<long> PersistenceFailures { get; }

    public Counter<long> SampledOutTraces { get; }

    public Counter<long> DroppedLogs { get; }

    public Counter<long> DroppedTags { get; }

    public Counter<long> DroppedEvents { get; }

    public Counter<long> PersistenceDropped { get; }

    public Counter<long> SseClientsRefused { get; }

    public Counter<long> SseEventsDropped { get; }

    public static FlowMetrics CreateWithoutFactory() => new(new Meter(MeterName));
}
