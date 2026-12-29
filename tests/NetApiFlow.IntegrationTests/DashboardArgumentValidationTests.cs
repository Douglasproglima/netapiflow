using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using NetApiFlow.Dashboard;
using NetApiFlow.Dashboard.Endpoints;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class DashboardArgumentValidationTests
{
    [Fact]
    public void AddNetApiFlowDashboard_WithNullServices_ThrowsNamingTheParameter()
    {
        Should.Throw<ArgumentNullException>(() => NetApiFlowDashboardServiceCollectionExtensions.AddNetApiFlowDashboard(null!))
            .ParamName.ShouldBe("services");
    }

    [Fact]
    public void MapNetApiFlowDashboard_WithNullEndpoints_ThrowsNamingTheParameter()
    {
        Should.Throw<ArgumentNullException>(() => NetApiFlowDashboardEndpointRouteBuilderExtensions.MapNetApiFlowDashboard(null!))
            .ParamName.ShouldBe("endpoints");
    }

    [Fact]
    public async Task MapNetApiFlowDashboard_WithANullBasePath_ThrowsNamingTheParameter()
    {
        await using var app = WebApplication.CreateBuilder().Build();

        Should.Throw<ArgumentNullException>(() => ((IEndpointRouteBuilder)app).MapNetApiFlowDashboard(null!))
            .ParamName.ShouldBe("basePath");
    }

    [Fact]
    public async Task MapNetApiFlowDashboard_WithoutAddNetApiFlowDashboard_FailsAtStartupNamingTheCall()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddNetApiFlow();
        await using var app = builder.Build();

        Should.Throw<InvalidOperationException>(() => app.MapNetApiFlowDashboard())
            .Message.ShouldContain("AddNetApiFlowDashboard()");
    }

    [Fact]
    public async Task MapNetApiFlowDashboard_WithoutAddNetApiFlow_FailsAtStartupNamingTheCall()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddNetApiFlowDashboard();
        await using var app = builder.Build();

        Should.Throw<InvalidOperationException>(() => app.MapNetApiFlowDashboard())
            .Message.ShouldContain("AddNetApiFlow()");
    }
}
