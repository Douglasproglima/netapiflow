using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetApiFlow.Dashboard;
using NetApiFlow.EntityFrameworkCore;
using NetApiFlow.Mcp;
using NetApiFlow.MediatR;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class CoreVersionCheckRegistrationTests
{
    private static IEnumerable<string?> AssembliesThatCheckTheCoreVersion(IServiceCollection services) =>
        services
            .Where(descriptor => descriptor.ServiceType == typeof(IHostedService))
            .Select(descriptor => descriptor.ImplementationType)
            .Where(type => type?.Name == "CoreVersionCheck")
            .Select(type => type!.Assembly.GetName().Name);

    [Fact]
    public void AddNetApiFlowDashboard_RegistersTheCheckOnceEvenWhenCalledTwice()
    {
        var services = new ServiceCollection();

        services.AddNetApiFlowDashboard();
        services.AddNetApiFlowDashboard();

        AssembliesThatCheckTheCoreVersion(services).ShouldBe(["NetApiFlow.Dashboard"]);
    }

    [Fact]
    public void AddNetApiFlowMcp_RegistersTheCheck()
    {
        var services = new ServiceCollection();

        services.AddNetApiFlowMcp();

        AssembliesThatCheckTheCoreVersion(services).ShouldBe(["NetApiFlow.Mcp"]);
    }

    [Fact]
    public void AddNetApiFlowEntityFrameworkCore_RegistersTheCheck()
    {
        var services = new ServiceCollection();

        services.AddNetApiFlowEntityFrameworkCore();

        AssembliesThatCheckTheCoreVersion(services).ShouldBe(["NetApiFlow.EntityFrameworkCore"]);
    }

    [Fact]
    public void AddNetApiFlowMediatR_RegistersTheCheck()
    {
        var services = new ServiceCollection();

        services.AddNetApiFlowMediatR();

        AssembliesThatCheckTheCoreVersion(services).ShouldBe(["NetApiFlow.MediatR"]);
    }

    [Fact]
    public void TheSatellitesTogether_RegisterOneCheckEach()
    {
        var services = new ServiceCollection();

        services.AddNetApiFlowDashboard();
        services.AddNetApiFlowMcp();
        services.AddNetApiFlowEntityFrameworkCore();
        services.AddNetApiFlowMediatR();

        AssembliesThatCheckTheCoreVersion(services)
            .ShouldBe(["NetApiFlow.Dashboard", "NetApiFlow.Mcp", "NetApiFlow.EntityFrameworkCore", "NetApiFlow.MediatR"], ignoreOrder: true);
    }
}
