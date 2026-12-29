using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Domain;
using NetApiFlow.Storage.SqlServer;
using Shouldly;

namespace NetApiFlow.Storage.Tests;

[Collection(MsSqlTestGroup.Name)]
public sealed class SqlServerLeastPrivilegeTests(MsSqlContainerFixture fixture)
{
    [Fact]
    public async Task AnUpgradedSchema_WithAUserThatCannotAlterTables_StillSavesAndReads()
    {
        var prefix = $"t{Guid.NewGuid():N}_";
        await CreateStore(fixture.ConnectionString, prefix).QueryAsync(new TraceQuery(), CancellationToken.None);
        await ExecuteAsync($"CREATE INDEX ix_{prefix}spans_trace_id ON dbo.{prefix}spans (trace_id)");
        var login = $"naf{Guid.NewGuid():N}";
        var password = $"Naf!{Guid.NewGuid():N}";
        await ExecuteAsync($"""
            CREATE LOGIN {login} WITH PASSWORD = '{password}';
            CREATE USER {login} FOR LOGIN {login};
            ALTER ROLE db_datareader ADD MEMBER {login};
            ALTER ROLE db_datawriter ADD MEMBER {login};
            """);
        var withoutAlter = new SqlConnectionStringBuilder(fixture.ConnectionString) { IntegratedSecurity = false, UserID = login, Password = password };
        var store = CreateStore(withoutAlter.ConnectionString, prefix);

        await store.SaveAsync(MakeTrace(), [], CancellationToken.None);

        (await store.GetAsync(MakeTrace().TraceId, CancellationToken.None)).ShouldNotBeNull();
    }

    private static ITraceStore CreateStore(string connectionString, string prefix)
    {
        var services = new ServiceCollection();
        services.AddNetApiFlowSqlServerStorage(connectionString, o => o.TablePrefix = prefix);
        return services.BuildServiceProvider().GetRequiredService<ITraceStore>();
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new SqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static FlowTrace MakeTrace() => new()
    {
        TraceId = "4bf92f3577b34da6a3ce929d0e0e4736",
        Method = "GET",
        RouteTemplate = "/api/orders/{id}",
        Status = FlowStatus.Success,
        StartedAt = new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc),
    };
}
