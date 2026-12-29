using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Storage.SqlServer;

namespace NetApiFlow.Storage.Tests;

[Collection(MsSqlTestGroup.Name)]
public sealed class SqlServerStoredTextTests(MsSqlContainerFixture fixture) : StoredTextTestsBase
{
    protected override void AddStorage(IServiceCollection services, string tablePrefix) =>
        services.AddNetApiFlowSqlServerStorage(fixture.ConnectionString, options => options.TablePrefix = tablePrefix);

    protected override async Task<IReadOnlyDictionary<string, int>> BoundedTextColumnsAsync(string tablePrefix)
    {
        await using var connection = new SqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(
            """
            SELECT DISTINCT COLUMN_NAME, CHARACTER_MAXIMUM_LENGTH FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME IN (@traces, @spans) AND CHARACTER_MAXIMUM_LENGTH > 0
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
        await using var connection = new SqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand($"ALTER TABLE dbo.{tablePrefix}spans ALTER COLUMN type varchar({length}) NOT NULL", connection);
        await command.ExecuteNonQueryAsync();
    }
}
