using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Domain;
using Shouldly;

namespace NetApiFlow.Storage.Tests;

public sealed class InMemoryTraceStoreTests : TraceStoreTestsBase
{
    private const int MaxTraces = 10;

    protected override ITraceStore CreateStore() => new InMemoryTraceStore();

    [Fact]
    public async Task SaveAsync_TenTimesMaxTraces_NeverHoldsMoreThanMaxTracesAndKeepsTheNewest()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddNetApiFlow(options => options.Retention.MaxTraces = MaxTraces);
        using var provider = services.BuildServiceProvider();
        var store = provider.GetRequiredService<ITraceStore>();
        var savedIds = new List<string>();

        for (var saved = 1; saved <= MaxTraces * 10; saved++)
        {
            var traceId = Guid.NewGuid().ToString("N");
            savedIds.Add(traceId);
            await store.SaveAsync(TraceStartedAt(traceId, DateTime.UtcNow.AddSeconds(saved)), [], CancellationToken.None);

            var held = await store.QueryAsync(new TraceQuery { PageSize = MaxTraces * 10 }, CancellationToken.None);
            held.TotalCount.ShouldBe(Math.Min(saved, MaxTraces));
        }

        var kept = await store.QueryAsync(new TraceQuery { PageSize = MaxTraces * 10 }, CancellationToken.None);
        kept.Items.Select(trace => trace.TraceId).ShouldBe(savedIds.TakeLast(MaxTraces), ignoreOrder: true);
    }

    private static FlowTrace TraceStartedAt(string traceId, DateTime startedAt) => new()
    {
        TraceId = traceId,
        Method = "GET",
        RouteTemplate = "/api/orders/{id}",
        HttpStatus = 200,
        Status = FlowStatus.Success,
        StartedAt = startedAt,
        EndedAt = startedAt.AddMilliseconds(1),
        DurationMicros = 1_000,
        SpanCount = 0,
        Truncated = false,
        Tags = new Dictionary<string, string>(),
    };
}
