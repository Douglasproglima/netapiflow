using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Domain;
using NetApiFlow.Storage.PostgreSql;
using Npgsql;
using Shouldly;

namespace NetApiFlow.Storage.Tests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class PostgreSqlStoredTextTests(PostgreSqlContainerFixture fixture) : StoredTextTestsBase
{
    private const string WithNul = "before\0after";
    private const string WithTheReplacementCharacter = "before\uFFFDafter";

    [Fact]
    public async Task SaveAsync_ANulCharacterInAnyTextOfTheTrace_SavesItAsTheReplacementCharacter()
    {
        var store = CreateStore(NewTablePrefix());
        var tags = new Dictionary<string, string> { [WithNul] = WithNul };
        var logs = new[] { new LogEntry { Timestamp = DateTime.UtcNow, Level = "Warning", Message = WithNul, ExceptionType = WithNul, ExceptionMessage = WithNul } };

        await store.SaveAsync(Trace("nul", "GET", "/orders", WithNul, tags), [Span("nul", WithNul, WithNul, tags, logs)], CancellationToken.None);

        var saved = (await store.GetAsync("nul", CancellationToken.None)).ShouldNotBeNull();
        saved.Trace.ErrorMessage.ShouldBe(WithTheReplacementCharacter);
        saved.Trace.Tags.ShouldBe(new Dictionary<string, string> { [WithTheReplacementCharacter] = WithTheReplacementCharacter });
        var span = saved.Spans.ShouldHaveSingleItem();
        span.Operation.ShouldBe(WithTheReplacementCharacter);
        span.ErrorMessage.ShouldBe(WithTheReplacementCharacter);
        span.Tags.ShouldBe(new Dictionary<string, string> { [WithTheReplacementCharacter] = WithTheReplacementCharacter });
        var log = span.Logs.ShouldHaveSingleItem();
        new[] { log.Message, log.ExceptionType, log.ExceptionMessage }.ShouldAllBe(text => text == WithTheReplacementCharacter);
    }

    protected override void AddStorage(IServiceCollection services, string tablePrefix) =>
        services.AddNetApiFlowPostgreSqlStorage(fixture.ConnectionString, options => options.TablePrefix = tablePrefix);

    protected override async Task<IReadOnlyDictionary<string, int>> BoundedTextColumnsAsync(string tablePrefix)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT DISTINCT column_name, character_maximum_length FROM information_schema.columns
            WHERE table_schema = current_schema() AND table_name IN (@traces, @spans) AND character_maximum_length IS NOT NULL
            """,
            connection);
        command.Parameters.AddWithValue("traces", tablePrefix + "traces");
        command.Parameters.AddWithValue("spans", tablePrefix + "spans");
        var columns = new Dictionary<string, int>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            columns[reader.GetString(0)] = reader.GetInt32(1);
        }

        return columns;
    }

    protected override async Task ShrinkTheTypeColumnOfTheSpansAsync(string tablePrefix, int length)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"ALTER TABLE {tablePrefix}spans ALTER COLUMN type TYPE varchar({length})", connection);
        await command.ExecuteNonQueryAsync();
    }
}
