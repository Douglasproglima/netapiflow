using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetApiFlow.Dashboard;
using NetApiFlow.Dashboard.Endpoints;
using NetApiFlow.Mcp;
using NetApiFlow.Mcp.Endpoints;
using Shouldly;

namespace NetApiFlow.IntegrationTests;

public sealed class EndpointListTracingExclusionTests
{
    [Fact]
    public async Task GetEndpoints_LeavesOutWhatIsNeverTraced()
    {
        using var host = await Host.CreateDefaultBuilder()
            .ConfigureWebHost(web =>
            {
                web.UseTestServer();
                web.UseEnvironment(Environments.Development);
                web.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddNetApiFlow();
                    services.AddNetApiFlowDashboard();
                    services.AddNetApiFlowMcp();
                });
                web.Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapGet("/orders", () => "ok");
                        endpoints.MapGet("/internal/ping", () => "ok").WithoutNetApiFlowTracking();
                        endpoints.MapGroup("/internal/group").WithoutNetApiFlowTracking().MapPost("/job", () => "ok");
                        endpoints.MapNetApiFlowMcp("/agents");
                        endpoints.MapNetApiFlowDashboardApi();
                    });
                });
            })
            .StartAsync();

        var body = await host.GetTestServer().CreateClient().GetStringAsync("/flow/api/endpoints");

        using var document = JsonDocument.Parse(body);
        document.RootElement.EnumerateArray()
            .Select(endpoint => endpoint.GetProperty("routeTemplate").GetString())
            .ShouldBe(["/orders"]);
    }
}
