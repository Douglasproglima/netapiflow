using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Domain;
using NetApiFlow.Storage.SqlServer;
using Shouldly;

namespace NetApiFlow.Storage.Tests;

[Collection(MsSqlTestGroup.Name)]
public sealed class SqlServerRetriedSaveTests(MsSqlContainerFixture fixture)
{
    private static readonly TimeSpan BlockedSessionDeadline = TimeSpan.FromSeconds(30);

    [Fact]
    public Task SaveAsync_WhenTheBulkInsertIsTheVictimOfADeadlock_WritesTheTraceAgain() =>
        SaveAgainstADeadlockAsync("SELECT COUNT(*) FROM {0} WITH (TABLOCKX, HOLDLOCK);");

    [Fact]
    public Task SaveAsync_WhenTheMetadataOfTheBulkInsertIsTheVictimOfADeadlock_WritesTheTraceAgain() =>
        SaveAgainstADeadlockAsync("ALTER TABLE {0} ADD rival_column int NULL;");

    private async Task SaveAgainstADeadlockAsync(string lockOfTheSpansTable)
    {
        var prefix = $"t{Guid.NewGuid():N}_";
        var store = CreateStore(prefix);
        await store.QueryAsync(new TraceQuery(), CancellationToken.None);
        await using var rival = new SqlConnection(fixture.ConnectionString);
        await rival.OpenAsync();
        await ExecuteAsync(rival, "SET DEADLOCK_PRIORITY HIGH; BEGIN TRANSACTION; " + string.Format(CultureInfo.InvariantCulture, lockOfTheSpansTable, $"dbo.{prefix}spans"));

        var save = store.SaveAsync(MakeTrace(), [MakeSpan("span-root", 0), MakeSpan("span-child", 1)], CancellationToken.None).AsTask();
        await WaitUntilItBlocksAsync(await SessionIdAsync(rival), save);
        await ExecuteAsync(rival, $"SELECT COUNT(*) FROM dbo.{prefix}traces; COMMIT TRANSACTION;");
        await save;

        var detail = (await store.GetAsync(MakeTrace().TraceId, CancellationToken.None)).ShouldNotBeNull();
        detail.Spans.Select(span => span.SpanId).ShouldBe(["span-root", "span-child"]);
    }

    [Fact]
    public async Task SaveAsync_WhenTheBulkInsertFailsForAnotherReason_WritesOnlyOnce()
    {
        var prefix = $"t{Guid.NewGuid():N}_";
        var store = CreateStore(prefix);
        await store.QueryAsync(new TraceQuery(), CancellationToken.None);
        await using var connection = new SqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await ExecuteAsync(connection, $"CREATE SEQUENCE dbo.{prefix}attempts AS int START WITH 1 NO CACHE");
        await ExecuteAsync(connection, $"ALTER TABLE dbo.{prefix}traces ADD attempt int NOT NULL DEFAULT NEXT VALUE FOR dbo.{prefix}attempts");
        await ExecuteAsync(connection, $"DROP TABLE dbo.{prefix}spans");

        await Should.ThrowAsync<InvalidOperationException>(() => store.SaveAsync(MakeTrace(), [MakeSpan("span-root", 0)], CancellationToken.None).AsTask());

        await using var nextAttempt = new SqlCommand($"SELECT CAST(NEXT VALUE FOR dbo.{prefix}attempts AS int)", connection);
        (await nextAttempt.ExecuteScalarAsync()).ShouldBe(2);
    }

    private ITraceStore CreateStore(string prefix)
    {
        var services = new ServiceCollection();
        services.AddNetApiFlowSqlServerStorage(fixture.ConnectionString, o => o.TablePrefix = prefix);
        return services.BuildServiceProvider().GetRequiredService<ITraceStore>();
    }

    private static async Task ExecuteAsync(SqlConnection connection, string sql)
    {
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<int> SessionIdAsync(SqlConnection connection)
    {
        await using var command = new SqlCommand("SELECT CAST(@@SPID AS int)", connection);
        return (int)(await command.ExecuteScalarAsync())!;
    }

    private async Task WaitUntilItBlocksAsync(int blockingSessionId, Task save)
    {
        await using var observer = new SqlConnection(fixture.ConnectionString);
        await observer.OpenAsync();
        await using var command = new SqlCommand("SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id = @session", observer);
        command.Parameters.AddWithValue("session", blockingSessionId);
        var deadline = DateTime.UtcNow + BlockedSessionDeadline;
        while ((int)(await command.ExecuteScalarAsync())! == 0)
        {
            save.IsCompleted.ShouldBeFalse();
            DateTime.UtcNow.ShouldBeLessThan(deadline);
            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }
    }

    private static FlowTrace MakeTrace() => new()
    {
        TraceId = "deadlocked-1",
        Method = "GET",
        RouteTemplate = "/api/orders/{id}",
        HttpStatus = 200,
        Status = FlowStatus.Success,
        StartedAt = DateTime.UtcNow,
        EndedAt = DateTime.UtcNow.AddMilliseconds(1),
        DurationMicros = 1_000,
        SpanCount = 2,
        Truncated = false,
        ErrorMessage = null,
        Tags = new Dictionary<string, string>(),
    };

    private static FlowSpan MakeSpan(string spanId, int sequence) => new()
    {
        TraceId = MakeTrace().TraceId,
        SpanId = spanId,
        ParentSpanId = null,
        Sequence = sequence,
        Component = "OrderRepository",
        Operation = "FindAsync",
        Type = ComponentType.Repository,
        StartedAt = DateTime.UtcNow,
        EndedAt = DateTime.UtcNow.AddMilliseconds(1),
        DurationMicros = 1_000,
        Status = FlowStatus.Success,
        ErrorType = null,
        ErrorMessage = null,
        IsErrorOrigin = false,
        Tags = new Dictionary<string, string>(),
        Logs = [],
    };
}
