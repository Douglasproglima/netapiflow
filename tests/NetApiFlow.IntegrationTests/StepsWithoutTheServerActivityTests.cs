using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetApiFlow.Domain;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class StepsWithoutTheServerActivityTests
{
    private const string WorkComponent = "WorkService";
    private const int TheEndpointStepAndTheManualOne = 2;

    private sealed class CriticalOnlyLoggerProvider : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => CriticalOnlyLogger.Instance;

        public void Dispose()
        {
        }

        private sealed class CriticalOnlyLogger : ILogger
        {
            public static CriticalOnlyLogger Instance { get; } = new();

            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Critical;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
            }
        }
    }

    private static void MapWork(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/work", () =>
        {
            using (Flow.Step(WorkComponent, "Run"))
            {
            }

            return "done";
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TestServerRequest_WhateverTheLogProviders_RecordsTheEndpointStepAndTheManualStep(bool silentLogging)
    {
        await using var app = await PathBaseApp.StartAsync(new PathBaseSetup { SilentLogging = silentLogging, Map = MapWork });

        var response = await app.GetAsync("/work");

        var spans = (await app.StoredAsync(response)).Spans;
        spans.Count.ShouldBe(TheEndpointStepAndTheManualOne);
        spans.Select(span => span.Component).ShouldContain(WorkComponent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task KestrelRequest_WhateverTheLogProviders_RecordsTheEndpointStepAndTheManualStep(bool silentLogging)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        if (!silentLogging)
        {
            builder.Logging.AddProvider(new CriticalOnlyLoggerProvider());
        }

        builder.Services.AddNetApiFlow(options => options.EmitTraceIdHeader = true);
        await using var app = builder.Build();
        MapWork(app);
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        using var response = await client.GetAsync("/work");

        var traceId = response.Headers.GetValues("X-NetApiFlow-TraceId").Single();
        var detail = await WaitForTheTraceAsync(app.Services, traceId);
        detail.Spans.Count.ShouldBe(TheEndpointStepAndTheManualOne);
        detail.Spans.Select(span => span.Component).ShouldContain(WorkComponent);
    }

    [Fact]
    public async Task OutboundHttpCall_InDevelopmentWithSilentLogs_IsRecordedAsAStep()
    {
        var targetBuilder = WebApplication.CreateBuilder();
        targetBuilder.WebHost.UseUrls("http://127.0.0.1:0");
        targetBuilder.Logging.ClearProviders();
        await using var target = targetBuilder.Build();
        target.MapGet("/ping", () => "pong");
        await target.StartAsync();
        var targetUrl = target.Urls.Single();
        await using var app = await PathBaseApp.StartAsync(new PathBaseSetup
        {
            SilentLogging = true,
            Map = endpoints => endpoints.MapGet("/outbound", async () =>
            {
                using var client = new HttpClient();
                return await client.GetStringAsync($"{targetUrl}/ping");
            }),
        });

        var response = await app.GetAsync("/outbound");

        (await app.StoredAsync(response)).Spans.ShouldContain(span => span.Type == ComponentType.Http);
    }

    private static async Task<FlowTraceDetail> WaitForTheTraceAsync(IServiceProvider services, string traceId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (Flow.GetRecentTrace(services, traceId) is { } detail)
            {
                return detail;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException($"The trace {traceId} did not complete in 15 seconds.");
    }
}
