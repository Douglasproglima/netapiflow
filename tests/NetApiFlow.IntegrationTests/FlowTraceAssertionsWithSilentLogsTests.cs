using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using NetApiFlow.Domain;
using NetApiFlow.Testing;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class FlowTraceAssertionsWithSilentLogsTests
{
    private const string WorkComponent = "WorkService";

    private static void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/work", () =>
        {
            using (Flow.Step(WorkComponent, "Run"))
            {
            }

            return "done";
        });
        endpoints.MapGet("/fails", () =>
        {
            using var step = Flow.Step(WorkComponent, "Run");
            step.MarkError(new InvalidOperationException("The work failed."));
            return "done";
        });
    }

    private static async Task<FlowTraceDetail> TraceOfAsync(string path)
    {
        await using var app = await PathBaseApp.StartAsync(new PathBaseSetup { SilentLogging = true, Map = MapEndpoints });
        var response = await app.GetAsync(path);
        return await app.StoredAsync(response);
    }

    [Fact]
    public async Task ShouldHaveCalled_ForAStepOfARequestWithSilentLogs_Passes()
    {
        var trace = await TraceOfAsync("/work");

        trace.ShouldHaveCalled(WorkComponent, "Run");
    }

    [Fact]
    public async Task ShouldNeverCall_ForAStepOfARequestWithSilentLogs_Fails()
    {
        var trace = await TraceOfAsync("/work");

        Should.Throw<Exception>(() => trace.ShouldNeverCall(WorkComponent));
    }

    [Fact]
    public async Task ShouldCallAtMost_ForMoreStepsThanTheLimitWithSilentLogs_Fails()
    {
        var trace = await TraceOfAsync("/work");

        Should.Throw<Exception>(() => trace.ShouldCallAtMost(ComponentType.Custom, 0));
    }

    [Fact]
    public async Task ShouldHaveNoErrors_ForAFailedStepOfARequestWithSilentLogs_Fails()
    {
        var trace = await TraceOfAsync("/fails");

        Should.Throw<Exception>(() => trace.ShouldHaveNoErrors());
    }
}
