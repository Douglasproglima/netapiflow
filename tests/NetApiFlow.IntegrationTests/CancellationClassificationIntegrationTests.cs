using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetApiFlow.Domain;
using NetApiFlow.Recording;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

/// <summary>
/// Confirms, against a real Kestrel listener rather than <c>TestServer</c> (same reason as
/// <see cref="DashboardSseTests"/>: only a real client disconnect cancels
/// <c>HttpContext.RequestAborted</c>), that the full pipeline classifies a client disconnecting
/// and an internal cancellation into the right <see cref="FlowStatus"/>, end to end through
/// <c>NetApiFlowMiddleware</c> and <see cref="FlowRecorder"/>.
/// </summary>
public class CancellationClassificationIntegrationTests
{
    public enum ExceptionHandling
    {
        None,
        DeveloperExceptionPage,
        ExceptionHandlerMiddleware,
    }

    private static async Task<(IHost Host, HttpClient Client, CompletedTraces Completed, TaskCompletionSource ClientCancelHandlerWaiting)> CreateHostAsync(
        string environment = "Production",
        ExceptionHandling exceptionHandling = ExceptionHandling.None,
        bool captureMinimalApiEndpoints = true)
    {
        var completed = new CompletedTraces();
        var clientCancelHandlerWaiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var host = Host.CreateDefaultBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseEnvironment(environment);
                webBuilder.UseKestrel();
                webBuilder.UseUrls("http://127.0.0.1:0");
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddControllers().AddApplicationPart(typeof(DownloadGivenUpController).Assembly);
                    services.AddSingleton(clientCancelHandlerWaiting);
                    services.AddNetApiFlow(o =>
                    {
                        o.IncludePaths("/**");
                        o.CaptureMinimalApiEndpoints = captureMinimalApiEndpoints;
                    });
                });
                webBuilder.Configure(app =>
                {
                    if (exceptionHandling == ExceptionHandling.DeveloperExceptionPage)
                    {
                        app.UseDeveloperExceptionPage();
                    }
                    else if (exceptionHandling == ExceptionHandling.ExceptionHandlerMiddleware)
                    {
                        app.UseExceptionHandler(handler => handler.Run(context => context.Response.WriteAsync("handled")));
                    }

                    app.UseRouting();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapControllers();
                        endpoints.MapGet("/client-reads-it-all", () => "ok");

                        endpoints.MapGet("/client-cancel", async (HttpContext context) =>
                        {
                            clientCancelHandlerWaiting.TrySetResult();
                            await Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted);
                            return Results.Ok();
                        });

                        endpoints.MapGet("/client-cancel-after-headers", async (HttpContext context) =>
                        {
                            context.Response.StatusCode = StatusCodes.Status202Accepted;
                            await context.Response.StartAsync();
                            await context.Response.Body.FlushAsync();
                            clientCancelHandlerWaiting.TrySetResult();
                            await Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted);
                        });

                        endpoints.MapGet("/fails", (Func<IResult>)(() => throw new InvalidOperationException("boom")));

                        endpoints.MapGet("/internal-timeout", async () =>
                        {
                            using var internalTimeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
                            await Task.Delay(TimeSpan.FromSeconds(30), internalTimeout.Token);
                            return Results.Ok();
                        });
                    });
                });
            })
            .Build();

        await host.StartAsync();

        host.Services.GetRequiredService<FlowRecorder>().TraceCompleted += completed.Record;

        var addresses = host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses;
        var client = new HttpClient { BaseAddress = new Uri(addresses.Single()) };
        return (host, client, completed, clientCancelHandlerWaiting);
    }

    /// <summary>
    /// Resolves the moment <c>FlowRecorder.TraceCompleted</c> fires for a route, so the wait ends
    /// on the event itself. A polling loop against a short budget reports failure for CPU
    /// contention, which says nothing about whether the trace was classified correctly.
    /// </summary>
    private sealed class CompletedTraces
    {
        private readonly ConcurrentDictionary<string, TaskCompletionSource<FlowTrace>> _byRouteTemplate = new();

        public void Record(FlowTrace trace) => Awaiter(trace.RouteTemplate).TrySetResult(trace);

        public async Task<FlowTrace> WaitForAsync(string routeTemplate)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            return await Awaiter(routeTemplate).Task.WaitAsync(timeout.Token);
        }

        private TaskCompletionSource<FlowTrace> Awaiter(string routeTemplate) =>
            _byRouteTemplate.GetOrAdd(
                routeTemplate,
                _ => new TaskCompletionSource<FlowTrace>(TaskCreationOptions.RunContinuationsAsynchronously));
    }

    [Fact]
    public async Task ClientDisconnectingMidRequest_CompletesTraceAsCancelled()
    {
        var (host, client, completed, clientCancelHandlerWaiting) = await CreateHostAsync();
        using var _host = host;
        using var _client = client;

        using var clientSideCancellation = new CancellationTokenSource();
        var pendingRequest = client.GetAsync("/client-cancel", clientSideCancellation.Token);

        await clientCancelHandlerWaiting.Task.WaitAsync(TimeSpan.FromSeconds(30));
        clientSideCancellation.Cancel();

        await Should.ThrowAsync<Exception>(() => pendingRequest);

        var trace = await completed.WaitForAsync("/client-cancel");
        trace.Status.ShouldBe(FlowStatus.Cancelled);
    }

    [Fact]
    public async Task ClientDisconnectingAfterTheResponseStarted_KeepsTheStatusThatWasSent()
    {
        var (host, client, completed, clientCancelHandlerWaiting) = await CreateHostAsync();
        using var _host = host;
        using var _client = client;

        var response = await client.GetAsync("/client-cancel-after-headers", HttpCompletionOption.ResponseHeadersRead);
        await clientCancelHandlerWaiting.Task.WaitAsync(TimeSpan.FromSeconds(30));
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.Accepted);
        response.Dispose();

        var trace = await completed.WaitForAsync("/client-cancel-after-headers");
        trace.Status.ShouldBe(FlowStatus.Cancelled);
        trace.HttpStatus.ShouldBe(StatusCodes.Status202Accepted);
    }

    [Theory]
    [InlineData("Development", ExceptionHandling.DeveloperExceptionPage, "/client-cancel-after-headers", true)]
    [InlineData("Development", ExceptionHandling.DeveloperExceptionPage, "/client-cancel-after-headers", false)]
    [InlineData("Development", ExceptionHandling.DeveloperExceptionPage, "/download-given-up", true)]
    [InlineData("Production", ExceptionHandling.ExceptionHandlerMiddleware, "/client-cancel-after-headers", true)]
    [InlineData("Production", ExceptionHandling.ExceptionHandlerMiddleware, "/client-cancel-after-headers", false)]
    [InlineData("Production", ExceptionHandling.ExceptionHandlerMiddleware, "/download-given-up", true)]
    [InlineData("Production", ExceptionHandling.None, "/client-cancel-after-headers", true)]
    [InlineData("Production", ExceptionHandling.None, "/download-given-up", true)]
    public async Task ClientGivingUpOnAResponseThatStarted_CompletesTraceAndStepsAsCancelled(
        string environment,
        ExceptionHandling exceptionHandling,
        string route,
        bool captureMinimalApiEndpoints)
    {
        var (host, client, completed, clientCancelHandlerWaiting) =
            await CreateHostAsync(environment, exceptionHandling, captureMinimalApiEndpoints);
        using var _host = host;
        using var _client = client;

        var response = await client.GetAsync(route, HttpCompletionOption.ResponseHeadersRead);
        await clientCancelHandlerWaiting.Task.WaitAsync(TimeSpan.FromSeconds(30));
        response.Dispose();

        var trace = await completed.WaitForAsync(route);
        trace.Status.ShouldBe(FlowStatus.Cancelled);
        trace.HttpStatus.ShouldBe(StatusCodes.Status202Accepted);
        var detail = host.Services.GetRequiredService<FlowRecorder>().GetRecentlyCompleted(trace.TraceId)!;
        detail.Spans.ShouldAllBe(span => span.Status == FlowStatus.Cancelled);
        (detail.Spans.Count > 0).ShouldBe(captureMinimalApiEndpoints || route == "/download-given-up");
    }

    [Fact]
    public async Task ClientDisconnectingAfterReadingTheWholeResponse_CompletesTraceAsSuccess()
    {
        var (host, client, completed, _) = await CreateHostAsync("Development", ExceptionHandling.DeveloperExceptionPage);
        using var _host = host;

        using (client)
        {
            (await client.GetStringAsync("/client-reads-it-all")).ShouldBe("ok");
        }

        (await completed.WaitForAsync("/client-reads-it-all")).Status.ShouldBe(FlowStatus.Success);
    }

    [Theory]
    [InlineData("Development", ExceptionHandling.DeveloperExceptionPage)]
    [InlineData("Production", ExceptionHandling.ExceptionHandlerMiddleware)]
    [InlineData("Production", ExceptionHandling.None)]
    public async Task ClientDisconnectingMidRequest_WhenAnExceptionPageOrHandlerRunsFirst_CompletesTraceAsCancelled(
        string environment,
        ExceptionHandling exceptionHandling)
    {
        var (host, client, completed, clientCancelHandlerWaiting) = await CreateHostAsync(environment, exceptionHandling);
        using var _host = host;
        using var _client = client;

        using var clientSideCancellation = new CancellationTokenSource();
        var pendingRequest = client.GetAsync("/client-cancel", clientSideCancellation.Token);

        await clientCancelHandlerWaiting.Task.WaitAsync(TimeSpan.FromSeconds(30));
        clientSideCancellation.Cancel();

        await Should.ThrowAsync<Exception>(() => pendingRequest);

        var trace = await completed.WaitForAsync("/client-cancel");
        trace.Status.ShouldBe(FlowStatus.Cancelled);
        trace.HttpStatus.ShouldBe(StatusCodes.Status499ClientClosedRequest);
        var detail = host.Services.GetRequiredService<FlowRecorder>().GetRecentlyCompleted(trace.TraceId)!;
        detail.Spans.ShouldAllBe(span => span.Status == FlowStatus.Cancelled);
        detail.Spans.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task HandlerFailingWithAnExceptionPageInFront_CompletesTraceAsError()
    {
        var (host, client, completed, _) = await CreateHostAsync("Development", ExceptionHandling.DeveloperExceptionPage);
        using var _host = host;
        using var _client = client;

        using var response = await client.GetAsync("/fails");

        var trace = await completed.WaitForAsync("/fails");
        trace.Status.ShouldBe(FlowStatus.Error);
    }

    [Fact]
    public async Task InternalCancellationWithClientStillConnected_CompletesTraceAsTimeout()
    {
        var (host, client, completed, _) = await CreateHostAsync();
        using var _host = host;
        using var _client = client;

        using var response = await client.GetAsync("/internal-timeout");

        var trace = await completed.WaitForAsync("/internal-timeout");
        trace.Status.ShouldBe(FlowStatus.Timeout);
    }
}

public class DownloadGivenUpController : ControllerBase
{
    [HttpGet("/download-given-up")]
    public async Task Download([FromServices] TaskCompletionSource headersSent)
    {
        Response.StatusCode = StatusCodes.Status202Accepted;
        await Response.StartAsync();
        await Response.Body.FlushAsync();
        headersSent.TrySetResult();
        await Task.Delay(Timeout.InfiniteTimeSpan, HttpContext.RequestAborted);
    }
}
