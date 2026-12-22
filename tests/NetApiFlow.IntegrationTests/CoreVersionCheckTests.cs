using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetApiFlow.Dashboard;
using NetApiFlow.Dashboard.Endpoints;
using NetApiFlow.Versioning;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class CoreVersionCheckTests
{
    private static async Task<IReadOnlyList<(LogLevel Level, string Message)>> StartTheDashboardCheckAsync(CoreVersions? versions)
    {
        var logs = new List<(LogLevel, string)>();
        using var host = Host.CreateDefaultBuilder()
            .ConfigureLogging(builder => builder.ClearProviders().AddProvider(new ListLoggerProvider(logs)))
            .ConfigureServices(services =>
            {
                services.AddNetApiFlow();
                services.AddNetApiFlowDashboard();
                if (versions is not null)
                {
                    services.AddSingleton(versions);
                }
            })
            .Build();

        await host.Services.GetServices<IHostedService>().OfType<CoreVersionCheck>().Single().StartAsync(CancellationToken.None);
        return logs;
    }

    [Fact]
    public async Task Dashboard_WhenTheCoreHasAnotherVersion_WarnsOnce()
    {
        var logs = await StartTheDashboardCheckAsync(new CoreVersions("0.7.1", "0.8.0"));

        var warning = logs.Where(line => line.Level == LogLevel.Warning).ShouldHaveSingleItem();
        warning.Message.ShouldContain("NetApiFlow.Dashboard 0.8.0 needs NetApiFlow 0.8.0, but NetApiFlow 0.7.1 is loaded.");
        warning.Message.ShouldContain("dotnet list package");
    }

    [Theory]
    [InlineData("0.7.1", "0.8.0", "0.8.0")]
    [InlineData("0.8.0-audit.7", "0.8.0-audit.6", "0.8.0-audit.7")]
    [InlineData("0.8.0-audit.6", "0.8.0-audit.7", "0.8.0-audit.7")]
    [InlineData("0.8.0-audit.9", "0.8.0-audit.10", "0.8.0-audit.10")]
    [InlineData("0.8.0", "0.8.0-audit.7", "0.8.0")]
    [InlineData("0.8.0-audit.7", "0.8.0", "0.8.0")]
    [InlineData("0.9.0", "0.8.9", "0.9.0")]
    public async Task Dashboard_WhenTheVersionsDiffer_TellsEveryPackageToGoToTheNewerOne(string core, string satellite, string expected)
    {
        var logs = await StartTheDashboardCheckAsync(new CoreVersions(core, satellite));

        var warning = logs.Where(line => line.Level == LogLevel.Warning).ShouldHaveSingleItem();
        warning.Message.ShouldContain($"Update every NetApiFlow package of the app to {expected} (");
    }

    [Fact]
    public async Task Dashboard_WhenTheCoreHasTheSameVersion_DoesNotWarn()
    {
        var logs = await StartTheDashboardCheckAsync(new CoreVersions("0.8.0", "0.8.0"));

        logs.Where(line => line.Level >= LogLevel.Warning).ShouldBeEmpty();
    }

    [Fact]
    public async Task Dashboard_WithTheAssembliesOfTheBuild_DoesNotWarn()
    {
        var logs = await StartTheDashboardCheckAsync(versions: null);

        logs.Where(line => line.Level >= LogLevel.Warning).ShouldBeEmpty();
    }

    [Fact]
    public async Task Dashboard_WithADifferentCoreVersion_WarnsOnceAtStartAndNotOnEveryRequest()
    {
        var logs = new List<(LogLevel, string)>();
        using var host = await Host.CreateDefaultBuilder()
            .ConfigureLogging(builder => builder.ClearProviders().AddProvider(new ListLoggerProvider(logs)))
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.UseEnvironment(Environments.Development);
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddNetApiFlow();
                    services.AddNetApiFlowDashboard();
                    services.AddSingleton(new CoreVersions("0.7.1", "0.8.0"));
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapNetApiFlowDashboardApi());
                });
            })
            .StartAsync();
        var client = host.GetTestServer().CreateClient();

        for (var request = 0; request < 5; request++)
        {
            (await client.GetAsync("/flow/api/config")).EnsureSuccessStatusCode();
        }

        logs.Count(line => line.Item1 == LogLevel.Warning && line.Item2.Contains("needs NetApiFlow")).ShouldBe(1);
    }

    [Theory]
    [InlineData("0.8.0", "0.8.0", false)]
    [InlineData("0.8.0-verify.1", "0.8.0-verify.1", false)]
    [InlineData("0.8.0", "0.8.0-verify.1", true)]
    [InlineData("0.8.0-verify.1", "0.8.0-verify.2", true)]
    public async Task Dashboard_ComparesTheWholeVersionByEquality(string core, string package, bool warns)
    {
        var logs = await StartTheDashboardCheckAsync(new CoreVersions(core, package));

        logs.Any(line => line.Level == LogLevel.Warning).ShouldBe(warns);
    }

    private sealed class ListLoggerProvider(List<(LogLevel, string)> lines) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new ListLogger(lines);

        public void Dispose()
        {
        }

        private sealed class ListLogger(List<(LogLevel, string)> lines) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                lines.Add((logLevel, formatter(state, exception)));
        }
    }
}
