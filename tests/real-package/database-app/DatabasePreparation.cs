using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Npgsql;

public static partial class DatabasePreparation
{
    public static async Task PrepareAsync(DatabaseSettings settings)
    {
        if (settings.SchemaFromPackage)
        {
            var script = SchemaScriptOfThePackage(settings);
            foreach (var batch in BatchSeparator().Split(script).Where(batch => !string.IsNullOrWhiteSpace(batch)))
            {
                await ExecuteAsync(settings, batch);
            }
        }

        if (settings.Kind == "postgres")
        {
            await ExecuteAsync(settings, PostgresTables);
            return;
        }

        await ExecuteAsync(settings, SqlServerTables);
        await ExecuteAsync(settings, SqlServerSlowTrigger);
    }

    private static string SchemaScriptOfThePackage(DatabaseSettings settings)
    {
        var (typeName, assemblyName) = settings.Kind == "postgres"
            ? ("NetApiFlow.Storage.PostgreSql.PostgreSqlStorageOptions", "NetApiFlow.Storage.PostgreSql")
            : ("NetApiFlow.Storage.SqlServer.SqlServerStorageOptions", "NetApiFlow.Storage.SqlServer");
        var optionsType = Type.GetType($"{typeName}, {assemblyName}", throwOnError: true)!;
        var options = Activator.CreateInstance(optionsType)!;
        optionsType.GetProperty("TablePrefix")!.SetValue(options, settings.TablePrefix);
        return (string)optionsType.GetMethod("GetSchemaScript")!.Invoke(options, null)!;
    }

    private static async Task ExecuteAsync(DatabaseSettings settings, string commandText)
    {
        if (settings.Kind == "postgres")
        {
            await using var dataSource = NpgsqlDataSource.Create(settings.ConnectionString);
            await using var command = dataSource.CreateCommand(commandText);
            await command.ExecuteNonQueryAsync();
            return;
        }

        await using var connection = new SqlConnection(settings.ConnectionString);
        await connection.OpenAsync();
        await using var sqlCommand = new SqlCommand(commandText, connection);
        await sqlCommand.ExecuteNonQueryAsync();
    }

    private const string PostgresTables =
        "CREATE TABLE IF NOT EXISTS users (id int PRIMARY KEY); CREATE TABLE IF NOT EXISTS orders (id int PRIMARY KEY); CREATE TABLE IF NOT EXISTS duplicate_keys (\"Id\" int PRIMARY KEY); INSERT INTO duplicate_keys VALUES (1) ON CONFLICT DO NOTHING;";

    private const string SqlServerTables =
        "IF OBJECT_ID('dbo.users', 'U') IS NULL CREATE TABLE dbo.users (id int PRIMARY KEY); IF OBJECT_ID('dbo.orders', 'U') IS NULL CREATE TABLE dbo.orders (id int PRIMARY KEY); IF OBJECT_ID('dbo.slow_orders', 'U') IS NULL CREATE TABLE dbo.slow_orders (Id int IDENTITY(1,1) PRIMARY KEY, Total int NOT NULL); IF OBJECT_ID('dbo.duplicate_keys', 'U') IS NULL BEGIN CREATE TABLE dbo.duplicate_keys (Id int PRIMARY KEY); INSERT INTO dbo.duplicate_keys VALUES (1); END";

    private const string SqlServerSlowTrigger =
        "CREATE OR ALTER TRIGGER dbo.slow_orders_wait ON dbo.slow_orders AFTER INSERT AS WAITFOR DELAY '00:00:30';";

    [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.Multiline)]
    private static partial Regex BatchSeparator();
}
