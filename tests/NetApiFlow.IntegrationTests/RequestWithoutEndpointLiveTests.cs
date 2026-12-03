using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class RequestWithoutEndpointLiveTests
{
    private const string UnmatchedRoute = "(unmatched)";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private sealed class HeldRequest
    {
        public TaskCompletionSource Inside { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public RequestDelegate Hold => async context =>
        {
            using (Flow.Step("HeldWork", "Hold"))
            {
                Inside.TrySetResult();
                await Release.Task.WaitAsync(Patience);
            }

            await context.Response.WriteAsync("done");
        };
    }

    private static PathBaseSetup TerminalMiddlewareAfterRouting(HeldRequest held, Action<NetApiFlowOptions>? configure = null, string pathBase = "") => new()
    {
        PathBase = pathBase,
        Configure = configure,
        AfterRouting = app => app.Map("/terminal", branch => branch.Run(held.Hold)),
    };

    [Fact]
    public async Task RequestNoEndpointMatches_AfterRoutingFailed_IsVisibleWhileItRuns()
    {
        var held = new HeldRequest();
        await using var app = await PathBaseApp.StartAsync(TerminalMiddlewareAfterRouting(held));

        var request = app.GetAsync("/terminal");
        await held.Inside.Task.WaitAsync(Patience);

        var live = app.StartedTraces.ShouldHaveSingleItem();
        live.RouteTemplate.ShouldBe(UnmatchedRoute);
        app.Recorder.GetActiveTraces().ShouldHaveSingleItem().Published.ShouldBeTrue();
        held.Release.TrySetResult();
        var response = await request;
        (await app.StoredAsync(response)).Trace.RouteTemplate.ShouldBe(UnmatchedRoute);
    }

    [Fact]
    public async Task RequestNoEndpointMatches_UnderAPathBase_IsVisibleWhileItRuns()
    {
        var held = new HeldRequest();
        await using var app = await PathBaseApp.StartAsync(TerminalMiddlewareAfterRouting(held, pathBase: "/api"));

        var request = app.GetAsync("/terminal");
        await held.Inside.Task.WaitAsync(Patience);

        app.StartedTraces.ShouldHaveSingleItem().RouteTemplate.ShouldBe(UnmatchedRoute);
        held.Release.TrySetResult();
        (await request).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task RequestNoEndpointMatches_ForAPathInExcludePaths_NeverAppears()
    {
        var held = new HeldRequest();
        await using var app = await PathBaseApp.StartAsync(TerminalMiddlewareAfterRouting(held, options => options.ExcludePaths("/terminal")));

        var request = app.GetAsync("/terminal");
        await held.Inside.Task.WaitAsync(Patience);

        app.StartedTraces.ShouldBeEmpty();
        app.Recorder.GetActiveTraces().ShouldBeEmpty();
        held.Release.TrySetResult();
        var response = await request;
        response.Headers.Contains(PathBaseApp.TraceIdHeader).ShouldBeFalse();
        (await app.RoutesInTheStoreAsync()).ShouldBe(["/control"]);
    }

    [Fact]
    public async Task RequestNoEndpointMatches_WhenTheFullPathIsNotInIncludePaths_NeverAppears()
    {
        var held = new HeldRequest();
        await using var app = await PathBaseApp.StartAsync(
            TerminalMiddlewareAfterRouting(held, options => options.IncludePaths("/orders/**", PathBaseApp.ControlRoute)));

        var request = app.GetAsync("/terminal");
        await held.Inside.Task.WaitAsync(Patience);

        app.StartedTraces.ShouldBeEmpty();
        held.Release.TrySetResult();
        (await request).EnsureSuccessStatusCode();
        (await app.RoutesInTheStoreAsync()).ShouldBe(["/control"]);
    }

    [Fact]
    public async Task EndpointExcludedByItsIdentity_NeverAppearsWhileItRuns()
    {
        var held = new HeldRequest();
        await using var app = await PathBaseApp.StartAsync(new PathBaseSetup
        {
            Map = endpoints => endpoints.MapGet("/healthz", held.Hold).WithoutNetApiFlowTracking(),
        });

        var request = app.GetAsync("/healthz");
        await held.Inside.Task.WaitAsync(Patience);

        app.StartedTraces.ShouldBeEmpty();
        app.Recorder.GetActiveTraces().ShouldBeEmpty();
        held.Release.TrySetResult();
        (await request).Headers.Contains(PathBaseApp.TraceIdHeader).ShouldBeFalse();
        (await app.RoutesInTheStoreAsync()).ShouldBe(["/control"]);
    }

    [Fact]
    public async Task RequestNoEndpointMatches_ThenAnEndpointOfANestedRoutingMatches_EndsWithTheRealTemplate()
    {
        var held = new HeldRequest();
        await using var app = await PathBaseApp.StartAsync(new PathBaseSetup
        {
            AfterRouting = application => application.Map("/branch", branch =>
            {
                branch.UseRouting();
                branch.UseEndpoints(endpoints => endpoints.MapGet("/orders/{id:int}", (int id, HttpContext context) => held.Hold(context)));
            }),
        });

        var request = app.GetAsync("/branch/orders/7");
        await held.Inside.Task.WaitAsync(Patience);

        var response = await ReleaseAsync(held, request);
        (await app.StoredAsync(response)).Trace.RouteTemplate.ShouldBe("/orders/{id:int}");
    }

    [Fact]
    public async Task RequestNoEndpointMatches_ThenAnEndpointExcludedByItsIdentityMatches_IsNeverRecorded()
    {
        var held = new HeldRequest();
        await using var app = await PathBaseApp.StartAsync(new PathBaseSetup
        {
            AfterRouting = application => application.Map("/branch", branch =>
            {
                branch.UseRouting();
                branch.UseEndpoints(endpoints => endpoints.MapGet("/healthz", (HttpContext context) => held.Hold(context)).WithoutNetApiFlowTracking());
            }),
        });

        var request = app.GetAsync("/branch/healthz");
        await held.Inside.Task.WaitAsync(Patience);
        var visibleWhileItRan = app.StartedTraces.Select(trace => trace.TraceId).ToList();

        var response = await ReleaseAsync(held, request);

        response.Headers.Contains(PathBaseApp.TraceIdHeader).ShouldBeFalse();
        app.Recorder.ActiveTraceCount.ShouldBe(0);
        (await app.RoutesInTheStoreAsync()).ShouldBe(["/control"]);
        visibleWhileItRan.ShouldAllBe(traceId => app.Recorder.GetRecentlyCompleted(traceId) == null);
    }

    [Fact]
    public async Task RequestNoEndpointMatches_ThenAnEndpointExcludedByItsIdentityMatches_StartsNoStepOfIt()
    {
        var held = new HeldRequest();
        await using var app = await PathBaseApp.StartAsync(new PathBaseSetup
        {
            AfterRouting = application => application.Map("/branch", branch =>
            {
                branch.UseRouting();
                branch.UseEndpoints(endpoints => endpoints.MapGet("/healthz", (HttpContext context) => held.Hold(context)).WithoutNetApiFlowTracking());
            }),
        });

        var request = app.GetAsync("/branch/healthz");
        await held.Inside.Task.WaitAsync(Patience);

        app.StartedSpans.ShouldBeEmpty();
        app.Recorder.GetActiveTraces().ShouldBeEmpty();
        await ReleaseAsync(held, request);
    }

    [Fact]
    public async Task RequestNoEndpointMatches_WithTwoHostsInTheProcess_AppearsOnlyInTheHostThatServesIt()
    {
        var held = new HeldRequest();
        await using var serving = await PathBaseApp.StartAsync(TerminalMiddlewareAfterRouting(held));
        await using var other = await PathBaseApp.StartAsync(new PathBaseSetup());

        var request = serving.GetAsync("/terminal");
        await held.Inside.Task.WaitAsync(Patience);
        var otherResponse = await other.GetAsync("/nothing-matches-this");

        serving.StartedTraces.ShouldHaveSingleItem();
        other.StartedTraces.Select(trace => trace.RouteTemplate).ShouldBe([UnmatchedRoute]);
        otherResponse.Headers.Contains(PathBaseApp.TraceIdHeader).ShouldBeTrue();
        held.Release.TrySetResult();
        (await request).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task RoutingFailureOfAHostWithoutNetApiFlow_InTheFlowOfARequest_DoesNotPublishTheRequestOfAnotherHost()
    {
        using var plainHost = await new HostBuilder()
            .ConfigureWebHost(web => web
                .UseTestServer(options => options.PreserveExecutionContext = true)
                .ConfigureServices(services => services.AddRouting())
                .Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(_ => { });
                }))
            .StartAsync();
        using var plainClient = plainHost.GetTestClient();
        await using var app = await PathBaseApp.StartAsync(new PathBaseSetup
        {
            BeforeRouting = application => application.Use(async (context, next) =>
            {
                using var ignored = await plainClient.GetAsync("/nothing-matches-this");
                await next();
            }),
            Map = endpoints => endpoints.MapGet("/healthz", () => "ok").WithoutNetApiFlowTracking(),
        });

        using var response = await app.GetAsync("/healthz");

        response.Headers.Contains(PathBaseApp.TraceIdHeader).ShouldBeFalse();
        app.StartedTraces.ShouldBeEmpty();
    }

    [Fact]
    public async Task RoutingMatchMetric_ForARequestNoEndpointMatches_ReportsAFailureTheListenerCanRead()
    {
        var failures = 0;
        var successes = 0;
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == "Microsoft.AspNetCore.Routing" && instrument.Name == "aspnetcore.routing.match_attempts")
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, _, tags, _) =>
        {
            foreach (var tag in tags)
            {
                if (tag is { Key: "aspnetcore.routing.match_status", Value: "failure" })
                {
                    Interlocked.Increment(ref failures);
                }
                else if (tag is { Key: "aspnetcore.routing.match_status", Value: "success" })
                {
                    Interlocked.Increment(ref successes);
                }
            }
        });
        listener.Start();
        await using var app = await PathBaseApp.StartAsync(new PathBaseSetup());

        (await app.GetAsync("/nothing-matches-this")).Dispose();
        (await app.GetAsync(PathBaseApp.ControlRoute)).Dispose();

        failures.ShouldBeGreaterThanOrEqualTo(1);
        successes.ShouldBeGreaterThanOrEqualTo(1);
    }

    private static async Task<HttpResponseMessage> ReleaseAsync(HeldRequest held, Task<HttpResponseMessage> request)
    {
        held.Release.TrySetResult();
        return await request;
    }
}
