using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Domain;
using NetApiFlow.Storage;
using NetApiFlow.TestSupport;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class ClearingTracesWithASlowStoreTests
{
    [Fact]
    public async Task ClearingTraces_DiscardsTheQueueAndWaitsForTheSaveInProgress()
    {
        var store = new GatedTraceStore();
        await using var app = await PathBaseApp.StartAsync(new PathBaseSetup
        {
            Dashboard = true,
            Services = services => services.AddSingleton<ITraceStore>(store),
        });
        for (var request = 0; request < 3; request++)
        {
            using var answered = await app.GetAsync(PathBaseApp.ControlRoute);
        }

        (await Eventually.TrueAsync(() => store.SavesStarted == 1, TimeSpan.FromSeconds(30))).ShouldBeTrue();

        var clearing = app.Client.DeleteAsync("/flow/api/traces");
        (await Task.WhenAny(clearing, Task.Delay(TimeSpan.FromMilliseconds(500)))).ShouldNotBe(clearing);
        store.Open();
        (await clearing).EnsureSuccessStatusCode();

        store.SavesStarted.ShouldBe(1);
        (await store.CountAsync()).ShouldBe(0);

        using var later = await app.GetAsync(PathBaseApp.ControlRoute);
        (await Eventually.TrueAsync(async () => await store.CountAsync() == 1, TimeSpan.FromSeconds(30))).ShouldBeTrue();
    }

    private sealed class GatedTraceStore : ITraceStore
    {
        private readonly InMemoryTraceStore _inner = new();
        private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _savesStarted;

        public int SavesStarted => Volatile.Read(ref _savesStarted);

        public void Open() => _gate.TrySetResult();

        public async Task<int> CountAsync() => (await _inner.QueryAsync(new TraceQuery(), CancellationToken.None)).TotalCount;

        public async ValueTask SaveAsync(FlowTrace trace, IReadOnlyList<FlowSpan> spans, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _savesStarted);
            await _gate.Task.WaitAsync(cancellationToken);
            await _inner.SaveAsync(trace, spans, cancellationToken);
        }

        public ValueTask<FlowTraceDetail?> GetAsync(string traceId, CancellationToken cancellationToken) =>
            _inner.GetAsync(traceId, cancellationToken);

        public ValueTask<PagedResult<FlowTraceSummary>> QueryAsync(TraceQuery query, CancellationToken cancellationToken) =>
            _inner.QueryAsync(query, cancellationToken);

        public ValueTask<IReadOnlyList<ComponentStat>> GetComponentStatsAsync(StatsQuery query, CancellationToken cancellationToken) =>
            _inner.GetComponentStatsAsync(query, cancellationToken);

        public ValueTask<TraceStats> GetTraceStatsAsync(StatsQuery query, CancellationToken cancellationToken) =>
            _inner.GetTraceStatsAsync(query, cancellationToken);

        public ValueTask<IReadOnlyList<RouteStat>> GetRouteStatsAsync(StatsQuery query, CancellationToken cancellationToken) =>
            _inner.GetRouteStatsAsync(query, cancellationToken);

        public ValueTask<ArchitectureMap> GetArchitectureMapAsync(string method, string routeKey, StatsQuery query, CancellationToken cancellationToken) =>
            _inner.GetArchitectureMapAsync(method, routeKey, query, cancellationToken);

        public ValueTask<FlowTraceDetail?> GetLastSuccessfulAsync(string method, string routeKey, CancellationToken cancellationToken) =>
            _inner.GetLastSuccessfulAsync(method, routeKey, cancellationToken);

        public ValueTask<int> ApplyRetentionAsync(RetentionPolicy policy, CancellationToken cancellationToken) =>
            _inner.ApplyRetentionAsync(policy, cancellationToken);
    }
}
