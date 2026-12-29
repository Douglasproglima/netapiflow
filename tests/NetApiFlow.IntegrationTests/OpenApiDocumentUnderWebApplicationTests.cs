using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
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
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddNetApiFlow(options =>
        {
            options.OpenApiDocumentPath = documentPath;
            options.EmitTraceIdHeader = true;
        });
        await using var app = builder.Build();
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
        await app.StartAsync();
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
