using Microsoft.Data.SqlClient;
using NetApiFlow.Routing;

namespace NetApiFlow.Storage.SqlServer;

/// <summary>Creates the schema on first use, equivalent to <c>schema.sql</c>.</summary>
internal static class SqlServerSchemaInitializer
{
    private const string SchemaCreationLockName = "NetApiFlow.SchemaCreation";
    private const int SchemaCreationLockTimeoutMilliseconds = 25_000;

    public static async Task EnsureCreatedAsync(SqlConnection connection, string tracesTable, string spansTable, CancellationToken cancellationToken)
    {
        var sql = $"""
            IF OBJECT_ID('{tracesTable}', 'U') IS NULL
            BEGIN
                CREATE TABLE {tracesTable} (
                    trace_id varchar(64) NOT NULL PRIMARY KEY,
                    method varchar(16) NOT NULL,
                    route_template nvarchar(400) NOT NULL,
                    http_status int NULL,
                    status varchar(16) NOT NULL,
                    started_at datetimeoffset NOT NULL,
                    ended_at datetimeoffset NULL,
                    duration_micros bigint NULL,
                    span_count int NOT NULL,
                    truncated bit NOT NULL,
                    error_message nvarchar(max) NULL,
                    tags nvarchar(max) NOT NULL
                );

                CREATE INDEX ix_{SafeIndexName(tracesTable)}_started_at ON {tracesTable} (started_at);
                CREATE INDEX ix_{SafeIndexName(tracesTable)}_status ON {tracesTable} (status);
                CREATE INDEX ix_{SafeIndexName(tracesTable)}_method_route ON {tracesTable} (method, route_template);
                CREATE INDEX ix_{SafeIndexName(tracesTable)}_duration_micros ON {tracesTable} (duration_micros);
            END;

            IF COL_LENGTH('{tracesTable}', 'route_key') IS NULL
            BEGIN
                ALTER TABLE {tracesTable} ADD route_key nvarchar(400) NOT NULL DEFAULT '';
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'ix_{SafeIndexName(tracesTable)}_method_route_key' AND object_id = OBJECT_ID('{tracesTable}'))
            BEGIN
                CREATE INDEX ix_{SafeIndexName(tracesTable)}_method_route_key ON {tracesTable} (method, route_key);
            END;

            IF OBJECT_ID('{spansTable}', 'U') IS NULL
            BEGIN
                CREATE TABLE {spansTable} (
                    trace_id varchar(64) NOT NULL,
                    span_id varchar(64) NOT NULL,
                    parent_span_id varchar(64) NULL,
                    sequence int NOT NULL,
                    component nvarchar(max) NOT NULL,
                    operation nvarchar(max) NOT NULL,
                    type varchar(32) NOT NULL,
                    started_at datetimeoffset NOT NULL,
                    ended_at datetimeoffset NULL,
                    duration_micros bigint NULL,
                    status varchar(16) NOT NULL,
                    error_type nvarchar(max) NULL,
                    error_message nvarchar(max) NULL,
                    is_error_origin bit NOT NULL,
                    tags nvarchar(max) NOT NULL,
                    logs nvarchar(max) NOT NULL,
                    CONSTRAINT pk_{SafeIndexName(spansTable)} PRIMARY KEY (trace_id, span_id),
                    CONSTRAINT fk_{SafeIndexName(spansTable)}_trace FOREIGN KEY (trace_id)
                        REFERENCES {tracesTable} (trace_id) ON DELETE CASCADE
                );
            END;

            IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'ix_{SafeIndexName(spansTable)}_trace_id' AND object_id = OBJECT_ID('{spansTable}'))
                AND HAS_PERMS_BY_NAME(N'{spansTable}', 'OBJECT', 'ALTER') = 1
            BEGIN
                DROP INDEX ix_{SafeIndexName(spansTable)}_trace_id ON {spansTable};
            END;
            """;

        await CreateOneInstanceAtATimeAsync(connection, sql, cancellationToken);
    }

    private static async Task CreateOneInstanceAtATimeAsync(SqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await using (var lockCommand = new SqlCommand($"""
            DECLARE @granted int;
            EXEC @granted = sp_getapplock @Resource = '{SchemaCreationLockName}', @LockMode = 'Exclusive', @LockTimeout = {SchemaCreationLockTimeoutMilliseconds};
            IF @granted < 0 THROW 50000, 'NetApiFlow: another instance is still creating the schema. The next use tries again.', 1;
            """, connection, transaction))
        {
            await lockCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var command = new SqlCommand(sql, connection, transaction))
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// Brings every already-stored row's <c>route_template</c> and <c>route_key</c> to
    /// <see cref="RouteTemplateNormalizer"/>'s canonical shape, idempotent: once every row is
    /// canonical, the distinct set to check next time is unaffected and nothing is rewritten.
    /// </summary>
    public static async Task NormalizeRoutesAsync(SqlConnection connection, string tracesTable, CancellationToken cancellationToken)
    {
        var distinctRouteTemplates = new List<string>();
        await using (var selectCommand = new SqlCommand($"SELECT DISTINCT route_template FROM {tracesTable}", connection))
        await using (var reader = await selectCommand.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                distinctRouteTemplates.Add(reader.GetString(0));
            }
        }

        foreach (var routeTemplate in distinctRouteTemplates)
        {
            var normalized = RouteTemplateNormalizer.Normalize(routeTemplate);
            if (normalized != routeTemplate)
            {
                await using var updateTemplateCommand = new SqlCommand(
                    $"UPDATE {tracesTable} SET route_template = @normalized WHERE route_template = @original",
                    connection);
                updateTemplateCommand.Parameters.AddWithValue("normalized", normalized);
                updateTemplateCommand.Parameters.AddWithValue("original", routeTemplate);
                await updateTemplateCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            var routeKey = RouteTemplateNormalizer.NormalizeForComparison(normalized);
            await using var updateKeyCommand = new SqlCommand(
                $"UPDATE {tracesTable} SET route_key = @key WHERE route_template = @template AND route_key <> @key",
                connection);
            updateKeyCommand.Parameters.AddWithValue("key", routeKey);
            updateKeyCommand.Parameters.AddWithValue("template", normalized);
            await updateKeyCommand.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    public static async Task EnsureDeployAnnotationsCreatedAsync(SqlConnection connection, string deployAnnotationsTable, CancellationToken cancellationToken)
    {
        var sql = $"""
            IF OBJECT_ID('{deployAnnotationsTable}', 'U') IS NULL
            BEGIN
                CREATE TABLE {deployAnnotationsTable} (
                    id varchar(64) NOT NULL PRIMARY KEY,
                    timestamp datetimeoffset NOT NULL,
                    label nvarchar(max) NOT NULL
                );

                CREATE INDEX ix_{SafeIndexName(deployAnnotationsTable)}_timestamp ON {deployAnnotationsTable} (timestamp);
            END;
            """;

        await CreateOneInstanceAtATimeAsync(connection, sql, cancellationToken);
    }

    private static string SafeIndexName(string tableName) => tableName.Replace("dbo.", string.Empty, StringComparison.Ordinal);
}
