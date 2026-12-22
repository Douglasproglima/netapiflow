using System.Diagnostics;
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

public class ErrorMessageTagLimitTests
{
    private const string ErrorMessageTag = "netapiflow.error.message";
    private const string LongMessage = "xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx";

    private static ActivityListener ListenToTheErrorTag(List<string?> exported)
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "NetApiFlow",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (activity.GetTagItem(ErrorMessageTag) is string message)
                {
                    lock (exported)
                    {
                        exported.Add(message);
                    }
                }
            },
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }

    private static async Task<IHost> StartAsync(int maxErrorMessageLength) =>
        await Host.CreateDefaultBuilder()
            .ConfigureWebHost(web =>
            {
                web.UseTestServer();
                web.UseEnvironment(Environments.Production);
                web.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddNetApiFlow(options => options.Limits.MaxErrorMessageLength = maxErrorMessageLength);
                });
                web.Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapGet("/boom", async () =>
                    {
                        using var step = Flow.Step("Orders", "Fail");
                        step.MarkError(new InvalidOperationException(LongMessage));
                        await Task.Yield();
                        return "ok";
                    }));
                });
            })
            .StartAsync();

    [Fact]
    public async Task TheErrorMessageTagOfAStepInARequest_FollowsTheConfiguredLimit()
    {
        var exported = new List<string?>();
        using var listener = ListenToTheErrorTag(exported);
        using var host = await StartAsync(maxErrorMessageLength: 20);

        (await host.GetTestClient().GetAsync("/boom")).EnsureSuccessStatusCode();

        string?[] tags;
        lock (exported)
        {
            tags = [.. exported];
        }

        tags.ShouldContain(new string('x', 20));
        tags.ShouldAllBe(tag => tag!.Length <= 20);
    }

    [Fact]
    public async Task TheErrorMessageTagOfAStepInARequest_KeepsTheDefaultWhenTheLimitIsTheDefault()
    {
        var exported = new List<string?>();
        using var listener = ListenToTheErrorTag(exported);
        using var host = await StartAsync(maxErrorMessageLength: 300);

        (await host.GetTestClient().GetAsync("/boom")).EnsureSuccessStatusCode();

        string?[] tags;
        lock (exported)
        {
            tags = [.. exported];
        }

        tags.ShouldContain(new string('x', 300));
    }

    [Fact]
    public void TheErrorMessageTagOfAStepOutsideARequest_UsesTheDefaultLimit()
    {
        var exported = new List<string?>();
        using var listener = ListenToTheErrorTag(exported);

        using (var step = Flow.Step("Orders", "Fail"))
        {
            step.MarkError(new InvalidOperationException(LongMessage));
        }

        string?[] tags;
        lock (exported)
        {
            tags = [.. exported];
        }

        tags.ShouldContain(new string('x', 300));
    }
}
