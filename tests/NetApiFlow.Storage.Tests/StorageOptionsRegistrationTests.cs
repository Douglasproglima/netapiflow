extern alias pg;
extern alias sql;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetApiFlow.Storage.PostgreSql;
using NetApiFlow.Storage.SqlServer;
using Npgsql;
using Shouldly;

namespace NetApiFlow.Storage.Tests;

public class StorageOptionsRegistrationTests
{
    private const string PostgreSqlConnection = "Host=localhost;Database=x;Username=x;Password=x";
    private const string SqlServerConnection = "Server=localhost;Database=x;User Id=x;Password=x;Encrypt=false;TrustServerCertificate=true";

    private static IConfiguration Configuration(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(pair => pair.Key, pair => (string?)pair.Value)).Build();

    private static ServiceProvider Provider(IServiceCollection services, IConfiguration? configuration = null)
    {
        services.AddSingleton(configuration ?? Configuration());
        services.AddLogging();
        return services.BuildServiceProvider();
    }

    [Fact]
    public void PostgreSql_CalledTwice_AppliesTheConfigureOfEachCallInOrderToOneSetOfOptions()
    {
        var services = new ServiceCollection();
        services.AddNetApiFlowPostgreSqlStorage(PostgreSqlConnection, options =>
        {
            options.TablePrefix = "first_";
            options.AutoCreateSchema = false;
        });
        services.AddNetApiFlowPostgreSqlStorage(PostgreSqlConnection, options => options.TablePrefix = "second_");
        using var provider = Provider(services);

        var options = provider.GetRequiredService<IOptions<PostgreSqlStorageOptions>>().Value;

        options.TablePrefix.ShouldBe("second_");
        options.AutoCreateSchema.ShouldBeFalse();
    }

    [Fact]
    public void SqlServer_CalledTwice_AppliesTheConfigureOfEachCallInOrderToOneSetOfOptions()
    {
        var services = new ServiceCollection();
        services.AddNetApiFlowSqlServerStorage(SqlServerConnection, options =>
        {
            options.TablePrefix = "first_";
            options.AutoCreateSchema = false;
        });
        services.AddNetApiFlowSqlServerStorage(SqlServerConnection, options => options.TablePrefix = "second_");
        using var provider = Provider(services);

        var options = provider.GetRequiredService<IOptions<SqlServerStorageOptions>>().Value;

        options.TablePrefix.ShouldBe("second_");
        options.AutoCreateSchema.ShouldBeFalse();
    }

    [Fact]
    public void PostgreSql_ReadsTheOptionsFromServicesConfigureAndFromTheConfigurationSection()
    {
        var services = new ServiceCollection();
        services.Configure<PostgreSqlStorageOptions>(options => options.AutoCreateSchema = false);
        services.AddNetApiFlowPostgreSqlStorage(PostgreSqlConnection);
        using var provider = Provider(services, Configuration(("NetApiFlow:Storage:PostgreSql:TablePrefix", "section_")));

        var options = provider.GetRequiredService<IOptions<PostgreSqlStorageOptions>>().Value;

        options.TablePrefix.ShouldBe("section_");
        options.AutoCreateSchema.ShouldBeFalse();
    }

    [Fact]
    public void SqlServer_ReadsTheOptionsFromServicesConfigureAndFromTheConfigurationSection()
    {
        var services = new ServiceCollection();
        services.Configure<SqlServerStorageOptions>(options => options.AutoCreateSchema = false);
        services.AddNetApiFlowSqlServerStorage(SqlServerConnection);
        using var provider = Provider(services, Configuration(("NetApiFlow:Storage:SqlServer:TablePrefix", "section_")));

        var options = provider.GetRequiredService<IOptions<SqlServerStorageOptions>>().Value;

        options.TablePrefix.ShouldBe("section_");
        options.AutoCreateSchema.ShouldBeFalse();
    }

    [Theory]
    [InlineData("bad-prefix")]
    [InlineData("1starts_with_digit")]
    [InlineData("")]
    public async Task PostgreSql_WithAnInvalidPrefix_FailsAtStartNamingTheOptionAndTheValue(string prefix)
    {
        using var host = Host.CreateDefaultBuilder()
            .ConfigureServices(services => services.AddNetApiFlowPostgreSqlStorage(PostgreSqlConnection, options => options.TablePrefix = prefix))
            .Build();

        var failure = await Should.ThrowAsync<OptionsValidationException>(() => host.StartAsync());

        failure.Message.ShouldContain("NetApiFlow.Storage.PostgreSql: TablePrefix must start with a letter or an underscore");
        failure.Message.ShouldContain($"(was '{prefix}')");
    }

    [Theory]
    [InlineData("bad-prefix")]
    [InlineData("")]
    public async Task SqlServer_WithAnInvalidPrefix_FailsAtStartNamingTheOptionAndTheValue(string prefix)
    {
        using var host = Host.CreateDefaultBuilder()
            .ConfigureServices(services => services.AddNetApiFlowSqlServerStorage(SqlServerConnection, options => options.TablePrefix = prefix))
            .Build();

        var failure = await Should.ThrowAsync<OptionsValidationException>(() => host.StartAsync());

        failure.Message.ShouldContain("NetApiFlow.Storage.SqlServer: TablePrefix must start with a letter or an underscore");
        failure.Message.ShouldContain($"(was '{prefix}')");
    }

    [Fact]
    public async Task PostgreSql_WithAValidPrefix_StartsWithoutAnyDatabase()
    {
        using var host = Host.CreateDefaultBuilder()
            .ConfigureServices(services => services.AddNetApiFlowPostgreSqlStorage(PostgreSqlConnection, options => options.TablePrefix = "valid_one_"))
            .Build();

        await Should.NotThrowAsync(() => host.StartAsync());
        await host.StopAsync();
    }

    [Fact]
    public async Task PostgreSql_WithTheDataSourceOverload_RegistersTheVersionCheckAndItWarnsOnADifferentCore()
    {
        var logs = new CapturingLoggerProvider();
        await using var dataSource = NpgsqlDataSource.Create(PostgreSqlConnection);
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddProvider(logs));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddNetApiFlow();
        services.AddNetApiFlowPostgreSqlStorage(dataSource);
        services.AddSingleton(new pg::NetApiFlow.Versioning.CoreVersions("0.7.1", "0.8.0"));
        using var provider = services.BuildServiceProvider();

        await provider.GetServices<IHostedService>().OfType<pg::NetApiFlow.Versioning.CoreVersionCheck>().Single().StartAsync(CancellationToken.None);

        logs.Lines.Where(line => line.Level == LogLevel.Warning).ShouldHaveSingleItem().Message.ShouldContain("needs NetApiFlow 0.8.0, but NetApiFlow 0.7.1 is loaded");
    }

    [Fact]
    public void PostgreSql_WithTheDataSourceFromTheContainer_BuildsTheStoresWithoutAConnectionString()
    {
        using var dataSource = NpgsqlDataSource.Create(PostgreSqlConnection);
        var services = new ServiceCollection();
        services.AddSingleton(dataSource);
        services.AddNetApiFlow();
        services.AddNetApiFlowPostgreSqlStorage(options => options.AutoCreateSchema = false);
        using var provider = Provider(services);

        provider.GetRequiredService<ITraceStore>().ShouldBeOfType<pg::NetApiFlow.Storage.SchemaMissingTraceStore>();
        provider.GetRequiredService<IDeployAnnotationStore>().ShouldBeOfType<pg::NetApiFlow.Storage.SchemaMissingDeployAnnotationStore>();
    }

    [Fact]
    public void PostgreSql_WithoutAnyDataSourceInTheContainer_SaysWhatToRegister()
    {
        var services = new ServiceCollection();
        services.AddNetApiFlow();
        services.AddNetApiFlowPostgreSqlStorage();
        using var provider = Provider(services);

        var failure = Should.Throw<InvalidOperationException>(() => provider.GetRequiredService<ITraceStore>());

        failure.Message.ShouldContain("has no NpgsqlDataSource");
        failure.Message.ShouldContain("AddNpgsqlDataSource");
    }

    [Fact]
    public void GetSchemaScript_WithTheDefaultPrefix_ReturnsTheScriptOfTheRepositoryUntouched()
    {
        new PostgreSqlStorageOptions().GetSchemaScript().ReplaceLineEndings().ShouldBe(StorageSchemaScripts.PostgreSql("netapiflow_").ReplaceLineEndings());
        new SqlServerStorageOptions().GetSchemaScript().ReplaceLineEndings().ShouldBe(StorageSchemaScripts.SqlServer("netapiflow_").ReplaceLineEndings());
    }

    [Fact]
    public void GetSchemaScript_WithACustomPrefix_ReplacesItInEveryNameAndLeavesTheCommentsAlone()
    {
        var script = new PostgreSqlStorageOptions { TablePrefix = "app1_" }.GetSchemaScript();

        var code = script.Split('\n').Where(line => !line.TrimStart().StartsWith("--", StringComparison.Ordinal)).ToList();
        code.ShouldNotContain(line => line.Contains("netapiflow_", StringComparison.Ordinal));
        code.ShouldContain(line => line.Contains("app1_traces", StringComparison.Ordinal));
        code.ShouldContain(line => line.Contains("ix_app1_spans_trace_id", StringComparison.Ordinal));
        script.ShouldContain("-- NetApiFlow.Storage.PostgreSql schema");
    }

    [Fact]
    public void GetSchemaScript_WithAnInvalidPrefix_Throws()
    {
        Should.Throw<ArgumentException>(() => new PostgreSqlStorageOptions { TablePrefix = "bad prefix" }.GetSchemaScript());
        Should.Throw<ArgumentException>(() => new SqlServerStorageOptions { TablePrefix = "drop;--" }.GetSchemaScript());
    }
}
