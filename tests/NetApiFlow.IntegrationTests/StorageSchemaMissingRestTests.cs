using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using NetApiFlow.Dashboard;
using NetApiFlow.Dashboard.Endpoints;
using NetApiFlow.Domain;
using NetApiFlow.Storage;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class StorageSchemaMissingRestTests
{
    private sealed class StoreWithoutItsTables(InMemoryTraceStore inner) : ITraceStore
    {
        public bool SchemaExists { get; set; }

        private T Guard<T>(Func<ValueTask<T>> read) =>
            SchemaExists ? read().AsTask().GetAwaiter().GetResult() : throw new TraceStoreSchemaMissingException(new InvalidOperationException("relation does not exist"));

        public ValueTask SaveAsync(FlowTrace trace, IReadOnlyList<FlowSpan> spans, CancellationToken cancellationToken) => inner.SaveAsync(trace, spans, cancellationToken);

        public ValueTask<FlowTraceDetail?> GetAsync(string traceId, CancellationToken cancellationToken) => ValueTask.FromResult(Guard(() => inner.GetAsync(traceId, cancellationToken)));

        public ValueTask<PagedResult<FlowTraceSummary>> QueryAsync(TraceQuery query, CancellationToken cancellationToken) => ValueTask.FromResult(Guard(() => inner.QueryAsync(query, cancellationToken)));

        public ValueTask<IReadOnlyList<ComponentStat>> GetComponentStatsAsync(StatsQuery query, CancellationToken cancellationToken) => ValueTask.FromResult(Guard(() => inner.GetComponentStatsAsync(query, cancellationToken)));

        public ValueTask<TraceStats> GetTraceStatsAsync(StatsQuery query, CancellationToken cancellationToken) => ValueTask.FromResult(Guard(() => inner.GetTraceStatsAsync(query, cancellationToken)));

        public ValueTask<IReadOnlyList<RouteStat>> GetRouteStatsAsync(StatsQuery query, CancellationToken cancellationToken) => ValueTask.FromResult(Guard(() => inner.GetRouteStatsAsync(query, cancellationToken)));

        public ValueTask<ArchitectureMap> GetArchitectureMapAsync(string method, string routeKey, StatsQuery query, CancellationToken cancellationToken) => ValueTask.FromResult(Guard(() => inner.GetArchitectureMapAsync(method, routeKey, query, cancellationToken)));

        public ValueTask<FlowTraceDetail?> GetLastSuccessfulAsync(string method, string routeKey, CancellationToken cancellationToken) => ValueTask.FromResult(Guard(() => inner.GetLastSuccessfulAsync(method, routeKey, cancellationToken)));

        public ValueTask<int> ApplyRetentionAsync(RetentionPolicy policy, CancellationToken cancellationToken) => inner.ApplyRetentionAsync(policy, cancellationToken);
    }

    private static (IHost Host, StoreWithoutItsTables Store) StartDashboard()
    {
        var store = new StoreWithoutItsTables(new InMemoryTraceStore());
        var host = Host.CreateDefaultBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.UseEnvironment(Environments.Development);
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddNetApiFlow();
                    services.AddNetApiFlowDashboard();
                    services.RemoveAll<ITraceStore>();
                    services.AddSingleton<ITraceStore>(store);
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapNetApiFlowDashboardApi());
                });
            })
            .Start();
        return (host, store);
    }

    [Theory]
    [InlineData("/flow/api/traces")]
    [InlineData("/flow/api/traces/some-trace")]
    [InlineData("/flow/api/metrics")]
    [InlineData("/flow/api/metrics/components")]
    [InlineData("/flow/api/metrics/routes")]
    [InlineData("/flow/api/architecture?method=GET&route=%2Forders")]
    [InlineData("/flow/api/blueprint?method=GET&route=%2Forders")]
    public async Task EveryQueryOfTheStore_WhenItsTablesAreMissing_AnswersA503ThatPointsAtTheSchema(string path)
    {
        var (host, _) = StartDashboard();
        using var _ = host;
        using var client = host.GetTestClient();

        using var response = await client.GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        problem.RootElement.GetProperty("type").GetString().ShouldBe(TraceStoreSchemaMissingException.ProblemType);
        problem.RootElement.GetProperty("detail").GetString().ShouldBe("The trace storage has no tables yet. Turn on AutoCreateSchema, or run the schema script of the storage, as the README of the storage explains.");
    }

    private sealed class StoreWhoseRetentionFindsNoTables(InMemoryTraceStore inner) : ITraceStore
    {
        public ValueTask SaveAsync(FlowTrace trace, IReadOnlyList<FlowSpan> spans, CancellationToken cancellationToken) => inner.SaveAsync(trace, spans, cancellationToken);

        public ValueTask<FlowTraceDetail?> GetAsync(string traceId, CancellationToken cancellationToken) => inner.GetAsync(traceId, cancellationToken);

        public ValueTask<PagedResult<FlowTraceSummary>> QueryAsync(TraceQuery query, CancellationToken cancellationToken) => inner.QueryAsync(query, cancellationToken);

        public ValueTask<IReadOnlyList<ComponentStat>> GetComponentStatsAsync(StatsQuery query, CancellationToken cancellationToken) => inner.GetComponentStatsAsync(query, cancellationToken);

        public ValueTask<TraceStats> GetTraceStatsAsync(StatsQuery query, CancellationToken cancellationToken) => inner.GetTraceStatsAsync(query, cancellationToken);

        public ValueTask<IReadOnlyList<RouteStat>> GetRouteStatsAsync(StatsQuery query, CancellationToken cancellationToken) => inner.GetRouteStatsAsync(query, cancellationToken);

        public ValueTask<ArchitectureMap> GetArchitectureMapAsync(string method, string routeKey, StatsQuery query, CancellationToken cancellationToken) => inner.GetArchitectureMapAsync(method, routeKey, query, cancellationToken);

        public ValueTask<FlowTraceDetail?> GetLastSuccessfulAsync(string method, string routeKey, CancellationToken cancellationToken) => inner.GetLastSuccessfulAsync(method, routeKey, cancellationToken);

        public ValueTask<int> ApplyRetentionAsync(RetentionPolicy policy, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("relation does not exist");
    }

    [Fact]
    public async Task ClearingTheTraces_WhenTheDecoratedStoreFindsNoTables_AnswersTheSame503()
    {
        var store = new SchemaMissingTraceStore(new StoreWhoseRetentionFindsNoTables(new InMemoryTraceStore()), exception => exception is InvalidOperationException);
        using var host = Host.CreateDefaultBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.UseEnvironment(Environments.Development);
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddNetApiFlow();
                    services.AddNetApiFlowDashboard();
                    services.RemoveAll<ITraceStore>();
                    services.AddSingleton<ITraceStore>(store);
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapNetApiFlowDashboardApi());
                });
            })
            .Start();
        using var client = host.GetTestClient();

        using var response = await client.DeleteAsync("/flow/api/traces");

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        problem.RootElement.GetProperty("type").GetString().ShouldBe(TraceStoreSchemaMissingException.ProblemType);
    }

    [Fact]
    public async Task TheSameRoute_OnceTheSchemaExists_AnswersOkWithNoRestart()
    {
        var (host, store) = StartDashboard();
        using var _ = host;
        using var client = host.GetTestClient();
        using var before = await client.GetAsync("/flow/api/traces");

        store.SchemaExists = true;
        using var after = await client.GetAsync("/flow/api/traces");

        before.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        after.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
