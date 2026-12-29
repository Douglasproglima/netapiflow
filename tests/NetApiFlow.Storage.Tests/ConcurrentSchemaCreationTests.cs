using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Storage.PostgreSql;
using NetApiFlow.Storage.SqlServer;
using NetApiFlow.TestSupport;
using Npgsql;
using Shouldly;

namespace NetApiFlow.Storage.Tests;

public abstract class ConcurrentSchemaCreationTestsBase
{
    private const int Instances = 8;
    private const int Deployments = 5;

    protected abstract IServiceCollection AddStorage(IServiceCollection services, string tablePrefix);

    [Fact]
    public async Task FirstUse_ByInstancesStartingTogetherOnAnEmptyDatabase_SucceedsInAllOfThem()
    {
        for (var deployment = 0; deployment < Deployments; deployment++)
        {
            var tablePrefix = $"c{Guid.NewGuid():N}_";
            var instances = Enumerable.Range(0, Instances)
                .Select(_ => AddStorage(new ServiceCollection(), tablePrefix).BuildServiceProvider())
                .ToList();

            var firstUses = instances.Select(instance => Task.Run(async () =>
            {
                await instance.GetRequiredService<ITraceStore>().GetAsync("warm-up", CancellationToken.None);
                await instance.GetRequiredService<IDeployAnnotationStore>()
                    .QueryAsync(DateTime.UtcNow.AddDays(-1), DateTime.UtcNow, CancellationToken.None);
            }));

            await Should.NotThrowAsync(() => Task.WhenAll(firstUses));
        }
    }
}

[Collection(PostgreSqlTestGroup.Name)]
public sealed class PostgreSqlConcurrentSchemaCreationTests(PostgreSqlContainerFixture fixture) : ConcurrentSchemaCreationTestsBase
{
    [Fact]
    public async Task FirstUse_WhileTheSchemaOfAnotherAppIsBeingCreated_DoesNotWaitForIt()
    {
        var busyApp = await CreateSchemaAsync();
        var otherApp = await CreateSchemaAsync();
        await StoreIn(busyApp).GetAsync("warm-up", CancellationToken.None);
        await using var rival = new NpgsqlConnection(fixture.ConnectionString);
        await rival.OpenAsync();
        await using var holdingTheTable = await rival.BeginTransactionAsync();
        await ExecuteAsync(rival, $"LOCK TABLE {busyApp}.netapiflow_traces IN ACCESS SHARE MODE");

        var blockedStart = StoreIn(busyApp).GetAsync("warm-up", CancellationToken.None).AsTask();
        await WaitUntilSomeoneWaitsForALockAsync(blockedStart);

        await StoreIn(otherApp).GetAsync("warm-up", CancellationToken.None).AsTask().WaitAsync(TimeSpan.FromSeconds(10));

        await holdingTheTable.RollbackAsync();
        await blockedStart;
    }

    [Fact]
    public async Task FirstUse_WhileAnotherSessionKeepsTheSchemaLock_FailsWithAMessageInsteadOfWaitingForever()
    {
        var schema = await CreateSchemaAsync();
        await using var rival = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { SearchPath = schema }.ConnectionString);
        await rival.OpenAsync();
        await ExecuteAsync(rival, "SELECT pg_advisory_lock(1312903241, hashtext(current_schema()))");
        var waitingForever = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { SearchPath = schema, CommandTimeout = 0 };
        var store = new ServiceCollection()
            .AddNetApiFlowPostgreSqlStorage(waitingForever.ConnectionString)
            .BuildServiceProvider()
            .GetRequiredService<ITraceStore>();

        var firstUse = store.GetAsync("warm-up", CancellationToken.None).AsTask();

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => firstUse.WaitAsync(TimeSpan.FromSeconds(45)));
        failure.Message.ShouldContain("another instance is still creating the schema");
        await ExecuteAsync(rival, "SELECT pg_advisory_unlock_all()");
    }

    private ITraceStore StoreIn(string schema) =>
        new ServiceCollection()
            .AddNetApiFlowPostgreSqlStorage(new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { SearchPath = schema }.ConnectionString)
            .BuildServiceProvider()
            .GetRequiredService<ITraceStore>();

    private async Task<string> CreateSchemaAsync()
    {
        var schema = $"s{Guid.NewGuid():N}";
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await ExecuteAsync(connection, $"CREATE SCHEMA {schema}");
        return schema;
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task WaitUntilSomeoneWaitsForALockAsync(Task blockedStart)
    {
        await using var observer = new NpgsqlConnection(fixture.ConnectionString);
        await observer.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT COUNT(*) FROM pg_locks WHERE NOT granted", observer);
        var someoneWaits = await Eventually.TrueAsync(
            async () => blockedStart.IsCompleted || (long)(await command.ExecuteScalarAsync())! > 0,
            TimeSpan.FromSeconds(10));
        someoneWaits.ShouldBeTrue();
        blockedStart.IsCompleted.ShouldBeFalse();
    }

    protected override IServiceCollection AddStorage(IServiceCollection services, string tablePrefix) =>
        services.AddNetApiFlowPostgreSqlStorage(fixture.ConnectionString, options => options.TablePrefix = tablePrefix);
}

[Collection(MsSqlTestGroup.Name)]
public sealed class SqlServerConcurrentSchemaCreationTests(MsSqlContainerFixture fixture) : ConcurrentSchemaCreationTestsBase
{
    protected override IServiceCollection AddStorage(IServiceCollection services, string tablePrefix) =>
        services.AddNetApiFlowSqlServerStorage(fixture.ConnectionString, options => options.TablePrefix = tablePrefix);
}
