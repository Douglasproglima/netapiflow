# NetApiFlow.Storage.SqlServer

Persists NetApiFlow traces to SQL Server instead of memory, with automatic schema creation, or with
the schema created by you from the script that `GetSchemaScript()` returns when `AutoCreateSchema` is `false`.

The registration is in the namespace `NetApiFlow.Storage.SqlServer`. Call it after `AddNetApiFlow`:

```csharp
using NetApiFlow.Storage.SqlServer;

builder.Services.AddNetApiFlowSqlServerStorage(connectionString);
```

The schema script is inside this package. `new SqlServerStorageOptions { TablePrefix = "..." }.GetSchemaScript()`
returns it with your `TablePrefix` already in place, and you run the text it returns against the database.
It is the `schema.sql` of the repository, at the tag of the version you installed:
`https://github.com/Douglasproglima/netapiflow/tree/v<version>/src/NetApiFlow.Storage.SqlServer`.
It creates what is missing, upgrades tables written by an earlier version, drops the index of the spans table that repeated its primary key, and is safe to run again.
With `AutoCreateSchema`, that index is dropped only when the database user can alter the table. Otherwise it stays until you run the script.
Its batches are separated by `GO`, so run it with `sqlcmd`, SSMS or Azure Data Studio.
The options also come from `services.Configure<SqlServerStorageOptions>` and from the section
`NetApiFlow:Storage:SqlServer` of the configuration, and a `TablePrefix` that is not a valid name stops the app when it starts.

Until the tables exist, the dashboard API routes that read the saved traces answer 503 with a message that tells you to turn on `AutoCreateSchema` or to run the schema script (`GetSchemaScript()`), and the dashboard shows an alert.

This package depends on `Microsoft.Data.SqlClient` 5.2.2. With that version,
`ExternalActivitySource.SqlClient` records no SQL command: the driver reports its events in a form
NetApiFlow cannot read, and the host logs that once at `Information`. To record SQL commands, add
`Microsoft.Data.SqlClient` 6.0 or later to your own project (6.1.8 was tested).

The retention (`Retention.MaxAge`) is applied by a background pass that runs every 5 minutes, and the
first pass comes 5 minutes after the app starts.

Install it at the same version as `NetApiFlow`: this package asks for the core at exactly its own version.

See the [project README](https://github.com/Douglasproglima/netapiflow#readme) for quick start
and storage configuration.
