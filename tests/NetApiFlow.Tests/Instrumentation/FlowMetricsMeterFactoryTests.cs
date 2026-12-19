using System.Diagnostics.Metrics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NetApiFlow.Instrumentation;
using NetApiFlow.Recording;
using NetApiFlow.Storage;
using NetApiFlow.TestSupport;
using Shouldly;
using Xunit;

namespace NetApiFlow.Tests.Instrumentation;

[Collection("FlowMetrics")]
public class FlowMetricsMeterFactoryTests
{
    private static readonly string[] AllCounters =
    [
        "netapiflow.traces.dropped",
        "netapiflow.spans.dropped",
        "netapiflow.persistence.failures",
        "netapiflow.traces.sampled_out",
        "netapiflow.logs.dropped",
        "netapiflow.tags.dropped",
        "netapiflow.events.dropped",
        "netapiflow.persistence.dropped",
        "netapiflow.sse.clients.refused",
        "netapiflow.sse.events.dropped",
    ];

    [Fact]
    public void Add_OnTwoHostsOfTheSameProcess_KeepsTheMeasurementsApart()
    {
        var firstFactory = MeterProbe.NewFactory();
        var secondFactory = MeterProbe.NewFactory();
        using var first = new MeterProbe(firstFactory);
        using var second = new MeterProbe(secondFactory);
        var firstMetrics = new FlowMetrics(firstFactory);
        var secondMetrics = new FlowMetrics(secondFactory);

        firstMetrics.DroppedTraces.Add(1);
        secondMetrics.DroppedTraces.Add(5);
        secondMetrics.PersistenceDropped.Add(2);

        first.Sum("netapiflow.traces.dropped").ShouldBe(1);
        second.Sum("netapiflow.traces.dropped").ShouldBe(5);
        first.Sum("netapiflow.persistence.dropped").ShouldBe(0);
        second.Sum("netapiflow.persistence.dropped").ShouldBe(2);
    }

    [Fact]
    public void Meter_OfAHostRegisteredWithAddNetApiFlow_IsPublishedUnderTheNameNetApiFlowWithTheTenCounters()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddNetApiFlow();
        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IMeterFactory>();
        using var probe = new MeterProbe(factory);

        var metrics = provider.GetRequiredService<FlowMetrics>();
        metrics.SseClientsRefused.Add(1);

        probe.PublishedInstruments.ShouldBe(AllCounters, ignoreOrder: true);
        probe.Sum("netapiflow.sse.clients.refused").ShouldBe(1);
    }

    [Fact]
    public void MeterListener_SubscribedByTheNameNetApiFlow_SeesTheCountersOfAHostRegisteredWithAddNetApiFlow()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddNetApiFlow();
        using var provider = services.BuildServiceProvider();
        var seen = new HashSet<string>();
        var received = 0L;
        var factory = provider.GetRequiredService<IMeterFactory>();
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, meterListener) =>
            {
                if (instrument.Meter.Name == "NetApiFlow" && ReferenceEquals(instrument.Meter.Scope, factory))
                {
                    lock (seen)
                    {
                        seen.Add(instrument.Name);
                    }

                    meterListener.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((_, measurement, _, _) => Interlocked.Add(ref received, measurement));
        listener.Start();

        provider.GetRequiredService<FlowMetrics>().DroppedTraces.Add(3);

        seen.OrderBy(name => name).ShouldBe(AllCounters.OrderBy(name => name));
        received.ShouldBe(3);
    }

    [Fact]
    public void Enqueue_WhenTheQueueIsFull_CountsTheTraceAsDroppedAndStillAsAPersistenceFailure()
    {
        var factory = MeterProbe.NewFactory();
        using var probe = new MeterProbe(factory);
        var metrics = new FlowMetrics(factory);
        var options = Options.Create(new NetApiFlowOptions());
        var recorder = new FlowRecorder(options, metrics);
        using var subject = new PersistenceWriter(
            recorder,
            new NoStore(),
            options,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PersistenceWriter>.Instance,
            metrics: metrics);

        for (var i = 0; i < 1002; i++)
        {
            recorder.TryStartTrace($"trace-{i}", "GET", "/api/orders", DateTime.UtcNow);
            recorder.CompleteTrace($"trace-{i}", 200, FlowStatus.Success, null);
        }

        probe.Sum("netapiflow.persistence.dropped").ShouldBe(2);
        probe.Sum("netapiflow.persistence.failures").ShouldBe(2);
    }

    [Fact]
    public void TryStartTrace_WhenTheActiveTraceLimitIsReached_CountsTheDroppedTrace()
    {
        var factory = MeterProbe.NewFactory();
        using var probe = new MeterProbe(factory);
        var recorder = new FlowRecorder(Options.Create(new NetApiFlowOptions()), new FlowMetrics(factory));

        for (var i = 0; i < new LimitsOptions().MaxActiveTraces; i++)
        {
            recorder.TryStartTrace($"trace-{i}", "GET", "/api/orders", DateTime.UtcNow).ShouldBeTrue();
        }

        recorder.TryStartTrace("over", "GET", "/api/orders", DateTime.UtcNow).ShouldBeFalse();

        probe.Sum("netapiflow.traces.dropped").ShouldBe(1);
    }

    private sealed class NoStore : ITraceStore
    {
        public ValueTask SaveAsync(Domain.FlowTrace trace, IReadOnlyList<Domain.FlowSpan> spans, CancellationToken cancellationToken) =>
            ValueTask.CompletedTask;

        public ValueTask<FlowTraceDetail?> GetAsync(string traceId, CancellationToken cancellationToken) =>
            ValueTask.FromResult<FlowTraceDetail?>(null);

        public ValueTask<PagedResult<FlowTraceSummary>> QueryAsync(TraceQuery query, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<TraceStats> GetTraceStatsAsync(StatsQuery query, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<IReadOnlyList<ComponentStat>> GetComponentStatsAsync(StatsQuery query, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<IReadOnlyList<RouteStat>> GetRouteStatsAsync(StatsQuery query, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<ArchitectureMap> GetArchitectureMapAsync(string method, string routeKey, StatsQuery query, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<FlowTraceDetail?> GetLastSuccessfulAsync(string method, string routeKey, CancellationToken cancellationToken) =>
            ValueTask.FromResult<FlowTraceDetail?>(null);

        public ValueTask<int> ApplyRetentionAsync(RetentionPolicy policy, CancellationToken cancellationToken) =>
            ValueTask.FromResult(0);
    }
}
