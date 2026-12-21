namespace NetApiFlow.Storage.SqlServer;

/// <summary>Configuration for <c>AddNetApiFlowSqlServerStorage</c>.</summary>
public sealed class SqlServerStorageOptions
{
    /// <summary>Prefix for every table this package creates and reads. Default: <c>netapiflow_</c>.</summary>
    public string TablePrefix { get; set; } = "netapiflow_";

    /// <summary>
    /// Creates and upgrades the tables on first use, with a <c>CREATE TABLE</c>, an
    /// <c>ALTER TABLE</c> and an <c>UPDATE</c> against the application's database. Default:
    /// <see langword="true"/>. With <see langword="false"/> nothing is created or changed and the
    /// tables must already exist; <see cref="GetSchemaScript"/> returns the script that creates them.
    /// </summary>
    public bool AutoCreateSchema { get; set; } = true;

    /// <summary>
    /// Returns the SQL script that creates the tables, with the <see cref="TablePrefix"/> already in place. It is the
    /// <c>schema.sql</c> of the repository, embedded in the package, with <c>GO</c> lines between its batches, and it is
    /// safe to run again.
    /// </summary>
    /// <returns>The script, ready to run against the database of the application.</returns>
    /// <exception cref="ArgumentException">The <see cref="TablePrefix"/> is not a valid table name prefix.</exception>
    public string GetSchemaScript()
    {
        SqlServerTableNames.ValidateOrThrow(TablePrefix);
        return SchemaScript.With(typeof(SqlServerStorageOptions).Assembly, "NetApiFlow.Storage.SqlServer.schema.sql", TablePrefix);
    }
}
