using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class TwoHostsInOneProcessTests
{
    private const string AuthorizationFiltersComponent = "AuthorizationFilters";

    private sealed class AllowEveryone : IAsyncAuthorizationFilter
    {
        public Task OnAuthorizationAsync(AuthorizationFilterContext context) => Task.CompletedTask;
    }

    private static PathBaseSetup ControllersHost(bool capturePrePipelineSteps) => new()
    {
        Controllers = true,
        Configure = options => options.CapturePrePipelineSteps = capturePrePipelineSteps,
        Services = services => services.Configure<MvcOptions>(options => options.Filters.Add(new AllowEveryone())),
        Map = endpoints => endpoints.MapControllers(),
    };

    private static async Task<int> AuthorizationFilterStepsOfARequestAsync(PathBaseApp app)
    {
        var response = await app.GetAsync("/api/orders/1");
        var detail = await app.StoredAsync(response);
        return detail.Spans.Count(span => span.Component == AuthorizationFiltersComponent);
    }

    [Fact]
    public async Task AuthorizationFilterStep_WithTwoHostsThatRecordIt_IsRecordedOncePerRequest()
    {
        await using var first = await PathBaseApp.StartAsync(ControllersHost(capturePrePipelineSteps: true));
        await using var second = await PathBaseApp.StartAsync(ControllersHost(capturePrePipelineSteps: true));

        (await AuthorizationFilterStepsOfARequestAsync(second)).ShouldBe(1);
        (await AuthorizationFilterStepsOfARequestAsync(first)).ShouldBe(1);
    }

    [Fact]
    public async Task AuthorizationFilterStep_OfAHostThatDoesNotRecordIt_IsNotAddedByAnotherHostInTheProcess()
    {
        await using var recording = await PathBaseApp.StartAsync(ControllersHost(capturePrePipelineSteps: true));
        await using var notRecording = await PathBaseApp.StartAsync(ControllersHost(capturePrePipelineSteps: false));

        (await AuthorizationFilterStepsOfARequestAsync(notRecording)).ShouldBe(0);
        (await AuthorizationFilterStepsOfARequestAsync(recording)).ShouldBe(1);
    }
}
