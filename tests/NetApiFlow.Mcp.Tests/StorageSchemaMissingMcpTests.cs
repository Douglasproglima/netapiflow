using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelContextProtocol.Protocol;
using NetApiFlow.Domain;
using Shouldly;
using Xunit;

namespace NetApiFlow.Mcp.Tests;

public class StorageSchemaMissingMcpTests
{
    private const string TheSentenceOfTheStorage = "The trace storage has no tables yet. Turn on AutoCreateSchema, or run the schema script of the storage, as the README of the storage explains.";

    private const string TheMessageOfAnExceptionFromOutside = "The tables of this storage are gone.";

    private sealed class StoreWithoutItsTables : StoreThatThrows
    {
        protected override Exception TheMissingSchema() =>
            new TraceStoreSchemaMissingException(new InvalidOperationException("relation does not exist"));
    }

    private sealed class StoreWhoseExceptionOnlyCarriesTheKey : StoreThatThrows
    {
        protected override Exception TheMissingSchema() =>
            new InvalidOperationException(TheMessageOfAnExceptionFromOutside) { Data = { ["netapiflow.schema-missing"] = true } };
    }

    private abstract class StoreThatThrows : ITraceStore
    {
        protected abstract Exception TheMissingSchema();

        public ValueTask SaveAsync(FlowTrace trace, IReadOnlyList<FlowSpan> spans, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask<FlowTraceDetail?> GetAsync(string traceId, CancellationToken cancellationToken) => throw TheMissingSchema();

        public ValueTask<PagedResult<FlowTraceSummary>> QueryAsync(TraceQuery query, CancellationToken cancellationToken) => throw TheMissingSchema();

        public ValueTask<IReadOnlyList<ComponentStat>> GetComponentStatsAsync(StatsQuery query, CancellationToken cancellationToken) => throw TheMissingSchema();

        public ValueTask<TraceStats> GetTraceStatsAsync(StatsQuery query, CancellationToken cancellationToken) => throw TheMissingSchema();

        public ValueTask<IReadOnlyList<RouteStat>> GetRouteStatsAsync(StatsQuery query, CancellationToken cancellationToken) => throw TheMissingSchema();

        public ValueTask<ArchitectureMap> GetArchitectureMapAsync(string method, string routeKey, StatsQuery query, CancellationToken cancellationToken) => throw TheMissingSchema();

        public ValueTask<FlowTraceDetail?> GetLastSuccessfulAsync(string method, string routeKey, CancellationToken cancellationToken) => throw TheMissingSchema();

        public ValueTask<int> ApplyRetentionAsync(RetentionPolicy policy, CancellationToken cancellationToken) => ValueTask.FromResult(0);
    }

    [Theory]
    [InlineData("get_trace", "traceId")]
    [InlineData("list_recent_traces", null)]
    [InlineData("get_component_stats", null)]
    public async Task Tool_WhenTheStorageHasNoTables_ReturnsTheSentenceThatPointsAtTheSchemaAsAnError(string tool, string? argument)
    {
        await using var fixture = await McpTestFixture.StartAsync(services =>
        {
            services.RemoveAll<ITraceStore>();
            services.AddSingleton<ITraceStore, StoreWithoutItsTables>();
        });
        var arguments = argument is null ? null : new Dictionary<string, object?> { [argument] = "t-1" };

        var result = await fixture.Client.CallToolAsync(tool, arguments, cancellationToken: CancellationToken.None);

        result.IsError.ShouldBe(true);
        result.Content.OfType<TextContentBlock>().Single().Text.ShouldContain(TheSentenceOfTheStorage);
    }

    [Theory]
    [InlineData("get_trace", "traceId")]
    [InlineData("list_recent_traces", null)]
    [InlineData("get_component_stats", null)]
    public async Task Tool_WhenAStorageThrowsAnExceptionThatOnlyCarriesTheKey_ReturnsItsMessageAsAnError(string tool, string? argument)
    {
        await using var fixture = await McpTestFixture.StartAsync(services =>
        {
            services.RemoveAll<ITraceStore>();
            services.AddSingleton<ITraceStore, StoreWhoseExceptionOnlyCarriesTheKey>();
        });
        var arguments = argument is null ? null : new Dictionary<string, object?> { [argument] = "t-1" };

        var result = await fixture.Client.CallToolAsync(tool, arguments, cancellationToken: CancellationToken.None);

        result.IsError.ShouldBe(true);
        result.Content.OfType<TextContentBlock>().Single().Text.ShouldContain(TheMessageOfAnExceptionFromOutside);
    }
}
