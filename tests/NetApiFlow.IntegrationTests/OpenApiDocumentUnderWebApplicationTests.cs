using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetApiFlow.Dashboard;
using NetApiFlow.Dashboard.Endpoints;
using NetApiFlow.Middleware;
using NetApiFlow.Recording;
using NetApiFlow.Storage;
using Shouldly;

namespace NetApiFlow.IntegrationTests;

public sealed class OpenApiDocumentUnderWebApplicationTests
{
    private const string TraceIdHeader = "X-NetApiFlow-TraceId";

    public enum Pipeline
    {
        PathBaseBeforeRouting,
        OnlyPathBase,
        RoutingBeforePathBase,
        PathBaseAndStatusCodeReExecution,
        PathBaseAndOwnDocumentPath,
    }

    [Theory]
    [InlineData(Pipeline.PathBaseBeforeRouting)]
    [InlineData(Pipeline.OnlyPathBase)]
    [InlineData(Pipeline.RoutingBeforePathBase)]
    [InlineData(Pipeline.PathBaseAndStatusCodeReExecution)]
    [InlineData(Pipeline.PathBaseAndOwnDocumentPath)]
    public async Task TheMissingDocument_IsNeverTraced_AndAnotherMissingPathIs(Pipeline pipeline)
    {
        var documentPath = pipeline == Pipeline.PathBaseAndOwnDocumentPath ? "/docs/api.json" : "/openapi/v1.json";
        await using var app = await StartAsync(pipeline, options => options.OpenApiDocumentPath = documentPath);
        var recorder = app.Services.GetRequiredService<FlowRecorder>();
        var listed = new ConcurrentQueue<string>();
        var delisted = new ConcurrentQueue<string>();
        recorder.TraceStarted += trace => listed.Enqueue(trace.TraceId);
        recorder.TraceCompleted += trace => delisted.Enqueue(trace.TraceId);
        var client = app.GetTestClient();

        using var document = await client.GetAsync("/loja" + documentPath);
        using var missing = await client.GetAsync("/loja/missing");

        document.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        document.Headers.Contains(TraceIdHeader).ShouldBeFalse();
        missing.Headers.Contains(TraceIdHeader).ShouldBeTrue();
        var recorded = missing.Headers.GetValues(TraceIdHeader).Single();
        (await StoredTracesAsync(app.Services, recorded)).ShouldBe([recorded]);
        listed.Except(delisted).ShouldBeEmpty();
        listed.Where(traceId => traceId != recorded).ShouldAllBe(traceId => Flow.GetRecentTrace(app.Services, traceId) == null);
    }

    [Theory]
    [InlineData(Pipeline.PathBaseBeforeRouting, "/flow")]
    [InlineData(Pipeline.OnlyPathBase, "/flow")]
    [InlineData(Pipeline.RoutingBeforePathBase, "/flow")]
    [InlineData(Pipeline.PathBaseAndStatusCodeReExecution, "/flow")]
    [InlineData(Pipeline.PathBaseAndOwnDocumentPath, "/flow")]
    [InlineData(Pipeline.OnlyPathBase, "/diagnostics")]
    public async Task TheRequestsOfTheDashboard_NeverEnterTheLiveList(Pipeline pipeline, string dashboardPath)
    {
        await using var app = await StartAsync(pipeline, dashboardPath: dashboardPath);
        var recorder = app.Services.GetRequiredService<FlowRecorder>();
        var published = new ConcurrentQueue<string>();
        recorder.TraceStarted += trace => published.Enqueue("started " + trace.RouteTemplate);
        recorder.TraceCompleted += trace => published.Enqueue("completed " + trace.RouteTemplate);
        var client = app.GetTestClient();

        using var api = await client.GetAsync($"/loja{dashboardPath}/api/traces");
        using var page = await client.GetAsync($"/loja{dashboardPath}/history");
        using var document = await client.GetAsync("/loja/openapi/v1.json");

        api.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        published.ShouldBeEmpty();
        api.Headers.Contains(TraceIdHeader).ShouldBeFalse();
    }

    [Theory]
    [InlineData(Pipeline.PathBaseBeforeRouting)]
    [InlineData(Pipeline.OnlyPathBase)]
    [InlineData(Pipeline.RoutingBeforePathBase)]
    [InlineData(Pipeline.PathBaseAndStatusCodeReExecution)]
    public async Task RoutesOfTheAppThatOnlyLookLikeOurs_AreStillRecorded(Pipeline pipeline)
    {
        await using var app = await StartAsync(pipeline);
        var client = app.GetTestClient();
        var traceIds = new List<string>();

        foreach (var path in new[] { "/loja/flowers", "/loja/flow/missing", "/loja/docs/openapi/v1.json", "/loja/work/flow/1" })
        {
            using var response = await client.GetAsync(path);
            response.Headers.Contains(TraceIdHeader).ShouldBeTrue(path);
            traceIds.Add(response.Headers.GetValues(TraceIdHeader).Single());
        }

        var routes = new List<string>();
        foreach (var traceId in traceIds)
        {
            await StoredTracesAsync(app.Services, traceId);
            var stored = await app.Services.GetRequiredService<ITraceStore>().GetAsync(traceId, CancellationToken.None);
            routes.Add(stored.ShouldNotBeNull().Trace.RouteTemplate);
        }

        var unmatched = NetApiFlowMiddleware.UnmatchedRouteTemplate;
        routes.ShouldBe([unmatched, unmatched, "/docs/openapi/v1.json", "/work/flow/{id:int}"]);
    }

    private static async Task<WebApplication> StartAsync(Pipeline pipeline, Action<NetApiFlowOptions>? configure = null, string? dashboardPath = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseTestServer();
        builder.Services.AddNetApiFlow(options =>
        {
            options.EmitTraceIdHeader = true;
            configure?.Invoke(options);
        });
        if (dashboardPath is not null)
        {
            builder.Services.AddNetApiFlowDashboard();
        }

        var app = builder.Build();
        if (pipeline == Pipeline.RoutingBeforePathBase)
        {
            app.UseRouting();
        }

        app.UsePathBase("/loja");
        if (pipeline == Pipeline.PathBaseBeforeRouting)
        {
            app.UseRouting();
        }

        if (pipeline == Pipeline.PathBaseAndStatusCodeReExecution)
        {
            app.UseStatusCodePagesWithReExecute("/error");
        }

        app.MapGet("/error", () => "error");
        app.MapGet("/docs/openapi/v1.json", () => "their own document");
        app.MapGet("/work/flow/{id:int}", (int id) => "work " + id);
        if (dashboardPath is not null)
        {
            app.MapNetApiFlowDashboard(dashboardPath);
        }

        await app.StartAsync();
        return app;
    }

    private static async Task<IReadOnlyList<string>> StoredTracesAsync(IServiceProvider services, string expected)
    {
        var store = services.GetRequiredService<ITraceStore>();
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (await store.GetAsync(expected, CancellationToken.None) is null && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        var page = await store.QueryAsync(new TraceQuery(), CancellationToken.None);
        return [.. page.Items.Select(trace => trace.TraceId)];
    }
}
