using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetApiFlow.Domain;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class StepRecordingAllocationTests
{
    private const int StepsPerRequest = 250;
    private const int MaxBytesPerStep = 2000;

    [Fact]
    public async Task Step_InARequestWithManySteps_AllocatesAFixedAmountPerStep()
    {
        var allocatedBytes = 0L;
        using var host = await new HostBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddNetApiFlow();
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapGet("/steps", () =>
                    {
                        var before = GC.GetAllocatedBytesForCurrentThread();
                        for (var step = 0; step < StepsPerRequest; step++)
                        {
                            using var openStep = Flow.Step("OrderService", "Process", ComponentType.Service);
                        }

                        allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - before;
                        return Results.Ok();
                    }));
                });
            })
            .StartAsync();
        using var client = host.GetTestClient();

        await client.GetAsync("/steps");
        await client.GetAsync("/steps");

        (allocatedBytes / StepsPerRequest).ShouldBeLessThan(MaxBytesPerStep, $"allocated {allocatedBytes} bytes for {StepsPerRequest} steps");
    }
}
