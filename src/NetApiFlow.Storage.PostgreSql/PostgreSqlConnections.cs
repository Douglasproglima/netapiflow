using Npgsql;

namespace NetApiFlow.Storage.PostgreSql;

internal sealed class PostgreSqlConnections
{
    private readonly Func<NpgsqlConnection> _create;

    private PostgreSqlConnections(Func<NpgsqlConnection> create) => _create = create;

    public static PostgreSqlConnections FromConnectionString(string connectionString) =>
        new(() => new NpgsqlConnection(connectionString));

    public static PostgreSqlConnections FromDataSource(NpgsqlDataSource dataSource) =>
        new(dataSource.CreateConnection);

    public NpgsqlConnection Create() => _create();
}
