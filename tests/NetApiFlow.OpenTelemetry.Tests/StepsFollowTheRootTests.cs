using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NetApiFlow.OpenTelemetry;
using OpenTelemetry;
using OpenTelemetry.Trace;
using Shouldly;

namespace NetApiFlow.OpenTelemetry.Tests;

public class StepsFollowTheRootTests
{
    private const string OrdersRoute = "/orders";
    private const string ExcludedRoute = "/excluded";
    private const string CallOutOutsideAStepRoute = "/call-out-outside-a-step";
    private const string StepWithNoEndpointStepRoute = "/step-with-no-endpoint-step";
    private const string StepSourceName = "NetApiFlow";
    private const string SamplingLogCategory = "NetApiFlow.OpenTelemetry.SamplingWhenNobodyDecides";

    private static readonly ActivitySource HttpClientSource = new("System.Net.Http");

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

    [Fact]
    public async Task AddNetApiFlowSource_WithoutTheAspNetCoreInstrumentation_MarksACallOutThatNoStepEnclosesAsRecorded()
    {
        await using var app = await StartAsync(builder =>
        {
            builder.Services.Configure<NetApiFlowOptions>(options => options.ExternalSources = ExternalActivitySource.HttpClient);
            builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing.AddNetApiFlowSource());
        });

        (await app.GetTestClient().GetStringAsync(CallOutOutsideAStepRoute)).ShouldBe(bool.TrueString);
    }

    [Fact]
    public async Task AddNetApiFlowSource_OnATracerProviderBuiltOutsideTheHost_MarksACallOutThatNoStepEnclosesAsRecorded()
    {
        using var tracerProvider = Sdk.CreateTracerProviderBuilder().AddNetApiFlowSource().AddSource(HttpClientSource.Name).Build();
        await using var app = await StartAsync(builder =>
            builder.Services.Configure<NetApiFlowOptions>(options => options.ExternalSources = ExternalActivitySource.HttpClient));

        (await app.GetTestClient().GetStringAsync(CallOutOutsideAStepRoute)).ShouldBe(bool.TrueString);
    }

    [Fact]
    public async Task AddNetApiFlowSource_NextToADisabledHostThatTracksHttpClient_LeavesACallOutOfAHostThatDoesNotTrackItUnrecorded()
    {
        await using var disabledHost = await StartAsync(builder => builder.Services.Configure<NetApiFlowOptions>(options =>
        {
            options.Enabled = false;
            options.ExternalSources = ExternalActivitySource.HttpClient;
        }));
        await using var app = await StartAsync(builder => builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing.AddNetApiFlowSource()));

        (await app.GetTestClient().GetStringAsync(CallOutOutsideAStepRoute)).ShouldNotBe(bool.TrueString);
    }

    [Fact]
    public async Task AddNetApiFlowSource_WhenALogProviderThrowsOnTheSamplingLog_AnswersEveryRequest()
    {
        var logProvider = new LoggerProviderThatThrowsFor(SamplingLogCategory);
        await using var app = await StartAsync(builder =>
        {
            builder.Logging.AddProvider(logProvider);
            builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing.AddNetApiFlowSource());
        });
        var client = app.GetTestClient();

        var statusCodes = new List<HttpStatusCode>();
        for (var request = 0; request < 3; request++)
        {
            using var response = await client.GetAsync(StepWithNoEndpointStepRoute);
            statusCodes.Add(response.StatusCode);
        }

        logProvider.FailedLogs.ShouldBeGreaterThan(0);
        statusCodes.ShouldAllBe(statusCode => statusCode == HttpStatusCode.OK);
    }

    [Fact]
    public async Task AddNetApiFlowSource_CalledAgainNextToAddNetApiFlowOtlpExport_ExportsEachStepOnceAndLeavesNothingBehind()
    {
        var exported = new List<Activity>();
        await using (var app = await StartAsync(builder =>
        {
            builder.Services.AddNetApiFlowOtlpExport();
            builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddNetApiFlowSource().AddNetApiFlowSource().AddInMemoryExporter(exported));
        }))
        {
            (await GetOrdersAsync(app, incomingMark: null)).ShouldBe(bool.TrueString);
        }

        await using var withoutOpenTelemetry = await StartAsync(_ => { });
        var outgoingRecordedOnceTheFirstHostStopped = await withoutOpenTelemetry.GetTestClient().GetStringAsync(OrdersRoute);

        exported.Count(span => span.OperationName == "OrderRepository.Find").ShouldBe(1);
        outgoingRecordedOnceTheFirstHostStopped.ShouldBe(bool.FalseString);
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
        app.Map(CallOutOutsideAStepRoute, CallOutOutsideAStep);
        app.Map(StepWithNoEndpointStepRoute, FindOrdersWithNoEndpointStep);
        await app.StartAsync();
        return app;
    }

    private static string FindOrders()
    {
        using var step = Flow.Step("OrderRepository", "Find");
        return Activity.Current?.Recorded.ToString() ?? "no activity";
    }

    private static Task FindOrdersWithNoEndpointStep(HttpContext context) => context.Response.WriteAsync(FindOrders());

    private static Task CallOutOutsideAStep(HttpContext context)
    {
        using var call = HttpClientSource.StartActivity("GET");
        return context.Response.WriteAsync(call?.Recorded.ToString() ?? "no activity");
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

    private sealed class LoggerProviderThatThrowsFor(string failingCategory) : ILoggerProvider
    {
        private int _failedLogs;

        public int FailedLogs => Volatile.Read(ref _failedLogs);

        public ILogger CreateLogger(string categoryName) => categoryName == failingCategory ? new LoggerThatThrows(this) : NullLogger.Instance;

        public void Dispose()
        {
        }

        private sealed class LoggerThatThrows(LoggerProviderThatThrowsFor provider) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                Interlocked.Increment(ref provider._failedLogs);
                throw new InvalidOperationException("The log provider failed.");
            }
        }
    }
}
