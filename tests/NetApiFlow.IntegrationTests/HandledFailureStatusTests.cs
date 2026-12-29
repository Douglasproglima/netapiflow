using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetApiFlow.Domain;
using NetApiFlow.TestSupport;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class HandledFailureStatusTests
{
    private const string Service = "OrderService";
    private const string Gateway = "PaymentGateway";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task AFailureTheServiceHandles_LeavesOnlyTheStepThatFailedInError()
    {
        await using var app = await StartAsync();

        var trace = await TraceOfAsync(app, "/handled");

        trace.Trace.Status.ShouldBe(FlowStatus.Success);
        StepOf(trace, Gateway).Status.ShouldBe(FlowStatus.Error);
        StepOf(trace, Gateway).IsErrorOrigin.ShouldBeTrue();
        StepOf(trace, Service).Status.ShouldBe(FlowStatus.Success);
        RootOf(trace).Status.ShouldBe(FlowStatus.Success);
    }

    [Fact]
    public async Task AFailureNobodyHandles_LeavesEveryStepItPassedThroughInError()
    {
        await using var app = await StartAsync();

        var trace = await TraceOfAsync(app, "/unhandled");

        trace.Trace.Status.ShouldBe(FlowStatus.Error);
        StepOf(trace, Gateway).Status.ShouldBe(FlowStatus.Error);
        StepOf(trace, Gateway).IsErrorOrigin.ShouldBeTrue();
        StepOf(trace, Service).Status.ShouldBe(FlowStatus.Error);
        StepOf(trace, Service).IsErrorOrigin.ShouldBeFalse();
        RootOf(trace).Status.ShouldBe(FlowStatus.Error);
    }

    private static FlowSpan StepOf(FlowTraceDetail trace, string component) => trace.Spans.Single(span => span.Component == component);

    private static FlowSpan RootOf(FlowTraceDetail trace) => trace.Spans.Single(span => span.ParentSpanId == null);

    private static void Charge()
    {
        using var step = Flow.Step(Gateway, "Charge");
        try
        {
            throw new InvalidOperationException("the card was declined");
        }
        catch (Exception exception)
        {
            step.MarkError(exception);
            throw;
        }
    }

    private static void PlaceOrder(bool handleTheDeclinedCard)
    {
        using var step = Flow.Step(Service, "Place");
        try
        {
            Charge();
        }
        catch (InvalidOperationException) when (handleTheDeclinedCard)
        {
        }
        catch (Exception exception)
        {
            step.MarkError(exception);
            throw;
        }
    }

    private static async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddNetApiFlow();
        var app = builder.Build();
        app.MapGet("/handled", () =>
        {
            PlaceOrder(handleTheDeclinedCard: true);
            return "placed without the card";
        });
        app.MapGet("/unhandled", () =>
        {
            PlaceOrder(handleTheDeclinedCard: false);
            return "never placed";
        });
        await app.StartAsync();
        return app;
    }

    private static async Task<FlowTraceDetail> TraceOfAsync(WebApplication app, string path)
    {
        try
        {
            using var response = await app.GetTestClient().GetAsync(path);
        }
        catch (InvalidOperationException)
        {
        }

        var store = app.Services.GetRequiredService<ITraceStore>();
        var stored = await Eventually.ValueAsync(
            async () => (await store.QueryAsync(new TraceQuery(), CancellationToken.None)).Items is [var only] ? only : null,
            Patience);
        stored.ShouldNotBeNull("the request was never stored");
        return (await store.GetAsync(stored.TraceId, CancellationToken.None))!;
    }
}
