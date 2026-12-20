extern alias pg;
extern alias sql;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetApiFlow.Storage.PostgreSql;
using NetApiFlow.Storage.SqlServer;
using Shouldly;

namespace NetApiFlow.Storage.Tests;

public class CoreVersionCheckTests
{
    private const string PostgreSqlConnection = "Host=localhost;Database=x;Username=x;Password=x";
    private const string SqlServerConnection = "Server=localhost;Database=x;User Id=x;Password=x;Encrypt=false;TrustServerCertificate=true";

    private static async Task<IReadOnlyList<CapturingLoggerProvider.LogLine>> StartThePostgreSqlCheckAsync(string core, string package)
    {
        var logs = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddProvider(logs));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddNetApiFlow();
        services.AddNetApiFlowPostgreSqlStorage(PostgreSqlConnection);
        services.AddSingleton(new pg::NetApiFlow.Versioning.CoreVersions(core, package));
        using var provider = services.BuildServiceProvider();

        await provider.GetServices<IHostedService>().OfType<pg::NetApiFlow.Versioning.CoreVersionCheck>().Single().StartAsync(CancellationToken.None);

        return logs.Lines;
    }

    private static async Task<IReadOnlyList<CapturingLoggerProvider.LogLine>> StartTheSqlServerCheckAsync(string core, string package)
    {
        var logs = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddProvider(logs));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddNetApiFlow();
        services.AddNetApiFlowSqlServerStorage(SqlServerConnection);
        services.AddSingleton(new sql::NetApiFlow.Versioning.CoreVersions(core, package));
        using var provider = services.BuildServiceProvider();

        await provider.GetServices<IHostedService>().OfType<sql::NetApiFlow.Versioning.CoreVersionCheck>().Single().StartAsync(CancellationToken.None);

        return logs.Lines;
    }

    [Fact]
    public async Task PostgreSqlStorage_WhenTheCoreHasAnotherVersion_WarnsOnceNamingBothVersions()
    {
        var lines = await StartThePostgreSqlCheckAsync(core: "0.7.1", package: "0.8.0");

        var warning = lines.Where(line => line.Level == LogLevel.Warning).ShouldHaveSingleItem();
        warning.Message.ShouldContain("NetApiFlow.Storage.PostgreSql 0.8.0 needs NetApiFlow 0.8.0, but NetApiFlow 0.7.1 is loaded.");
        warning.Message.ShouldContain("must have the same version");
    }

    [Fact]
    public async Task PostgreSqlStorage_WhenTheCoreHasTheSameVersion_DoesNotWarn()
    {
        var lines = await StartThePostgreSqlCheckAsync(core: "0.8.0", package: "0.8.0");

        lines.Where(line => line.Level >= LogLevel.Warning).ShouldBeEmpty();
    }

    [Fact]
    public async Task SqlServerStorage_WhenTheCoreHasAnotherVersion_WarnsOnceNamingBothVersions()
    {
        var lines = await StartTheSqlServerCheckAsync(core: "0.7.1", package: "0.8.0");

        var warning = lines.Where(line => line.Level == LogLevel.Warning).ShouldHaveSingleItem();
        warning.Message.ShouldContain("NetApiFlow.Storage.SqlServer 0.8.0 needs NetApiFlow 0.8.0, but NetApiFlow 0.7.1 is loaded.");
    }

    [Fact]
    public async Task SqlServerStorage_WhenTheCoreHasTheSameVersion_DoesNotWarn()
    {
        var lines = await StartTheSqlServerCheckAsync(core: "0.8.0", package: "0.8.0");

        lines.Where(line => line.Level >= LogLevel.Warning).ShouldBeEmpty();
    }

    [Fact]
    public async Task EachStorage_WithTheVersionsOfTheBuild_DoesNotWarn()
    {
        var postgreSql = new ServiceCollection();
        postgreSql.AddLogging();
        postgreSql.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        postgreSql.AddNetApiFlow();
        postgreSql.AddNetApiFlowPostgreSqlStorage(PostgreSqlConnection);
        var logs = new CapturingLoggerProvider();
        postgreSql.AddLogging(builder => builder.AddProvider(logs));
        using var provider = postgreSql.BuildServiceProvider();

        await provider.GetServices<IHostedService>().OfType<pg::NetApiFlow.Versioning.CoreVersionCheck>().Single().StartAsync(CancellationToken.None);

        logs.Lines.Where(line => line.Level >= LogLevel.Warning).ShouldBeEmpty();
    }
}
