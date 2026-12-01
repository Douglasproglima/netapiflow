using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetApiFlow.Domain;
using NetApiFlow.Recording;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class SpanCancelledByTheClientTests
{
    private const string WaitingComponent = "WaitingService";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private static void MapWaitUntilAborted(IEndpointRouteBuilder endpoints, TaskCompletionSource inside) =>
        endpoints.MapGet("/wait", async (HttpContext context) =>
        {
            using var step = Flow.Step(WaitingComponent, "Wait");
            try
            {
                inside.TrySetResult();
                await Task.Delay(Timeout.Infinite, context.RequestAborted);
            }
            catch (OperationCanceledException exception)
            {
                step.MarkError(exception);
                throw;
            }

            return "never";
        });

    private static void MapFailWithCancellationWithoutAbort(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/self-cancel", () =>
        {
            using var step = Flow.Step(WaitingComponent, "Wait");
            step.MarkError(new OperationCanceledException("Canceled by the code, not by the client."));
            return "done";
        });

    private static async Task<(WebApplication App, FlowRecorder Recorder, HttpClient Client)> StartKestrelAsync(
        Action<IEndpointRouteBuilder> map,
        bool silentLogging)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        if (silentLogging)
        {
            builder.Logging.ClearProviders();
        }

        builder.Services.AddNetApiFlow();
        var app = builder.Build();
        map(app);
        await app.StartAsync();
        var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        return (app, app.Services.GetRequiredService<FlowRecorder>(), client);
    }

    private static async Task<FlowTraceDetail> TheCompletedTraceAsync(WebApplication app, Task<string> completedTrace)
    {
        var traceId = await completedTrace.WaitAsync(Patience);
        var deadline = DateTime.UtcNow + Patience;
        while (DateTime.UtcNow < deadline)
        {
            if (Flow.GetRecentTrace(app.Services, traceId) is { } detail)
            {
                return detail;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException($"The trace {traceId} was not found.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Step_WhenTheClientAbortsTheRequest_EndsAsCancelledAndNotAsAnError(bool silentLogging)
    {
        var inside = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var (app, recorder, client) = await StartKestrelAsync(endpoints => MapWaitUntilAborted(endpoints, inside), silentLogging);
        await using var _ = app;
        using var __ = client;
        var completedTrace = recorder.WaitForTheNextCompletion();
        using var abort = new CancellationTokenSource();

        var request = client.GetAsync("/wait", abort.Token);
        await inside.Task.WaitAsync(Patience);
        await abort.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(request);

        var detail = await TheCompletedTraceAsync(app, completedTrace);
        var waiting = detail.Spans.Single(span => span.Component == WaitingComponent);
        waiting.Status.ShouldBe(FlowStatus.Cancelled);
        detail.Spans.Where(span => span.ParentSpanId is null).ShouldAllBe(span => span.Status == FlowStatus.Cancelled);
        detail.Spans.ShouldNotContain(span => span.Status == FlowStatus.Error);
    }

    [Fact]
    public async Task Step_WhenTheCodeThrowsACancellationWithoutAnAbort_EndsAsAnError()
    {
        var (app, recorder, client) = await StartKestrelAsync(MapFailWithCancellationWithoutAbort, silentLogging: false);
        await using var _ = app;
        using var __ = client;
        var completedTrace = recorder.WaitForTheNextCompletion();

        using var response = await client.GetAsync("/self-cancel");

        var detail = await TheCompletedTraceAsync(app, completedTrace);
        detail.Spans.Single(span => span.Component == WaitingComponent).Status.ShouldBe(FlowStatus.Error);
    }
}

internal static class RecorderCompletionExtensions
{
    public static Task<string> WaitForTheNextCompletion(this FlowRecorder recorder)
    {
        var completed = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        recorder.TraceCompleted += trace => completed.TrySetResult(trace.TraceId);
        return completed.Task;
    }
}
