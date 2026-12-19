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

public class MetricsCancelledCountTests
{
    private sealed class StoreWrittenBeforeCancelledCountExisted : ITraceStore
    {
        public ValueTask SaveAsync(FlowTrace trace, IReadOnlyList<FlowSpan> spans, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask<FlowTraceDetail?> GetAsync(string traceId, CancellationToken cancellationToken) => ValueTask.FromResult<FlowTraceDetail?>(null);

        public ValueTask<PagedResult<FlowTraceSummary>> QueryAsync(TraceQuery query, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new PagedResult<FlowTraceSummary> { Items = [], TotalCount = 0, Page = 1, PageSize = 1 });

        public ValueTask<IReadOnlyList<ComponentStat>> GetComponentStatsAsync(StatsQuery query, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<ComponentStat>>([]);

        public ValueTask<TraceStats> GetTraceStatsAsync(StatsQuery query, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new TraceStats
            {
                TotalTraces = 10,
                ErrorCount = 2,
                AverageDurationMicros = 1_000,
                P95DurationMicros = 2_000,
                MaxDurationMicros = 3_000,
            });

        public ValueTask<IReadOnlyList<RouteStat>> GetRouteStatsAsync(StatsQuery query, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<RouteStat>>([]);

        public ValueTask<ArchitectureMap> GetArchitectureMapAsync(string method, string routeKey, StatsQuery query, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<FlowTraceDetail?> GetLastSuccessfulAsync(string method, string routeKey, CancellationToken cancellationToken) =>
            ValueTask.FromResult<FlowTraceDetail?>(null);

        public ValueTask<int> ApplyRetentionAsync(RetentionPolicy policy, CancellationToken cancellationToken) => ValueTask.FromResult(0);
    }

    private static IHost StartDashboard(Action<IServiceCollection>? replaceStore = null) =>
        Host.CreateDefaultBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.UseEnvironment(Environments.Development);
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddNetApiFlow();
                    services.AddNetApiFlowDashboard();
                    replaceStore?.Invoke(services);
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapNetApiFlowDashboardApi());
                });
            })
            .Start();

    private static FlowTrace Trace(string traceId, FlowStatus status) => new()
    {
        TraceId = traceId,
        Method = "GET",
        RouteTemplate = "/api/orders",
        HttpStatus = 200,
        Status = status,
        StartedAt = DateTime.UtcNow,
        EndedAt = DateTime.UtcNow,
        DurationMicros = 1_000,
        SpanCount = 1,
        Truncated = false,
        Tags = new Dictionary<string, string>(),
    };

    [Fact]
    public async Task GetMetrics_WithACancelledTrace_CountsItApartFromTheErrorsAndKeepsTheErrorRate()
    {
        using var host = StartDashboard();
        var store = host.Services.GetRequiredService<InMemoryTraceStore>();
        await store.SaveAsync(Trace("c1", FlowStatus.Success), [], CancellationToken.None);
        await store.SaveAsync(Trace("c2", FlowStatus.Cancelled), [], CancellationToken.None);
        await store.SaveAsync(Trace("c3", FlowStatus.Error), [], CancellationToken.None);
        await store.SaveAsync(Trace("c4", FlowStatus.Cancelled), [], CancellationToken.None);

        var response = await host.GetTestServer().CreateClient().GetAsync("/flow/api/metrics");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("totalTraces").GetInt32().ShouldBe(4);
        document.RootElement.GetProperty("errorCount").GetInt32().ShouldBe(1);
        document.RootElement.GetProperty("cancelledCount").GetInt32().ShouldBe(2);
        document.RootElement.GetProperty("errorRate").GetDouble().ShouldBe(0.25);
    }

    [Fact]
    public async Task GetMetrics_WithNoCancelledTrace_ReportsZeroAndNotNull()
    {
        using var host = StartDashboard();

        var response = await host.GetTestServer().CreateClient().GetAsync("/flow/api/metrics");

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("cancelledCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task GetMetrics_WithAStorageThatDoesNotReportCancelled_AnswersNull()
    {
        using var host = StartDashboard(services =>
        {
            services.RemoveAll<ITraceStore>();
            services.AddSingleton<ITraceStore, StoreWrittenBeforeCancelledCountExisted>();
        });

        var response = await host.GetTestServer().CreateClient().GetAsync("/flow/api/metrics");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("cancelledCount").ValueKind.ShouldBe(JsonValueKind.Null);
        document.RootElement.GetProperty("totalTraces").GetInt32().ShouldBe(10);
    }
}
