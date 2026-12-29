using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.OpenTelemetry;
using OpenTelemetry;
using OpenTelemetry.Trace;
using Shouldly;

namespace NetApiFlow.OpenTelemetry.Tests;

public class StepsFollowTheRootTests
{
    private const string OrdersRoute = "/orders";
    private const string ExcludedRoute = "/excluded";
    private const string StepSourceName = "NetApiFlow";

    [Fact]
    public async Task AddNetApiFlowOtlpExport_WithAnIncomingTraceparentThatSaysNotToRecord_ExportsNoStepAndCallsOutWithoutTheRecordedMark()
    {
        var exported = new List<Activity>();
        await using var app = await StartAsync(builder =>
        {
            builder.Services.AddNetApiFlowOtlpExport();
            builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(exported));
        });

        var outgoingRecorded = await GetOrdersAsync(app, incomingMark: "00");

        outgoingRecorded.ShouldBe(bool.FalseString);
        exported.Where(span => span.Source.Name == StepSourceName).ShouldBeEmpty();
    }

    [Fact]
    public async Task AddNetApiFlowSource_WithTheAspNetCoreInstrumentationAndASamplerThatDropsTheRequest_ExportsNoStep()
    {
        var exported = new List<Activity>();
        await using var app = await StartAsync(builder => builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing
            .SetSampler(new ParentBasedSampler(new AlwaysOffSampler()))
            .AddAspNetCoreInstrumentation()
            .AddNetApiFlowSource()
            .AddInMemoryExporter(exported)));

        var outgoingRecorded = await GetOrdersAsync(app, incomingMark: null);

        outgoingRecorded.ShouldBe(bool.FalseString);
        exported.ShouldBeEmpty();
    }

    [Fact]
    public async Task AddNetApiFlowSource_WithoutTheAspNetCoreInstrumentation_ExportsTheStepsOfATracedRequest()
    {
        var exported = new List<Activity>();
        await using var app = await StartAsync(builder => builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing
            .AddNetApiFlowSource()
            .AddInMemoryExporter(exported)));

        var outgoingRecorded = await GetOrdersAsync(app, incomingMark: null);

        outgoingRecorded.ShouldBe(bool.TrueString);
        exported.Select(span => span.OperationName).ShouldContain("OrderRepository.Find");
    }

    [Fact]
    public async Task AddNetApiFlowOtlpExport_OnAPathThatExcludePathsLeavesOut_ExportsNoStep()
    {
        var exported = new List<Activity>();
        await using var app = await StartAsync(builder =>
        {
            builder.Services.AddNetApiFlowOtlpExport();
            builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(exported));
        });

        (await app.GetTestClient().GetStringAsync(ExcludedRoute)).ShouldBe(bool.FalseString);
        exported.ShouldBeEmpty();
    }

    private static async Task<WebApplication> StartAsync(Action<WebApplicationBuilder> configure)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddNetApiFlow(options => options.ExcludePaths(ExcludedRoute));
        configure(builder);
        var app = builder.Build();
        app.MapGet(OrdersRoute, FindOrders);
        app.MapGet(ExcludedRoute, FindOrders);
        await app.StartAsync();
        return app;
    }

    private static string FindOrders()
    {
        using var step = Flow.Step("OrderRepository", "Find");
        return Activity.Current?.Recorded.ToString() ?? "no activity";
    }

    private static async Task<string> GetOrdersAsync(WebApplication app, string? incomingMark)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, OrdersRoute);
        if (incomingMark is not null)
        {
            request.Headers.Add("traceparent", $"00-{ActivityTraceId.CreateRandom().ToHexString()}-{ActivitySpanId.CreateRandom().ToHexString()}-{incomingMark}");
        }

        using var response = await app.GetTestClient().SendAsync(request);
        app.Services.GetRequiredService<TracerProvider>().ForceFlush();
        return await response.Content.ReadAsStringAsync();
    }
}
