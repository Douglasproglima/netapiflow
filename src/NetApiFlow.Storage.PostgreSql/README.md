# NetApiFlow.Storage.PostgreSql

Persists NetApiFlow traces to PostgreSQL instead of memory, with automatic schema creation, or with
the schema created by you from the script that `GetSchemaScript()` returns when `AutoCreateSchema` is `false`.

The registration is in the namespace `NetApiFlow.Storage.PostgreSql`. Call it after `AddNetApiFlow`:

```csharp
using NetApiFlow.Storage.PostgreSql;

builder.Services.AddNetApiFlowPostgreSqlStorage(connectionString);
```

If your app already has an `NpgsqlDataSource`, pass it instead, or register it in DI and call the overload with no
connection string. The storage then shares the pool of the app and never disposes the data source. A literal `null` in
place of the connection string does not compile when another argument follows it, because it could mean a connection
string or a data source. A literal `null` alone means no configure action, so the storage takes the `NpgsqlDataSource`
from DI.

The schema script is inside this package. `new PostgreSqlStorageOptions { TablePrefix = "..." }.GetSchemaScript()`
returns it with your `TablePrefix` already in place, and you run the text it returns against the database.
It is the `schema.sql` of the repository, at the tag of the version you installed:
`https://github.com/Douglasproglima/netapiflow/tree/v<version>/src/NetApiFlow.Storage.PostgreSql`.
It creates what is missing, upgrades tables written by an earlier version, drops the index of the spans table that repeated its primary key, and is safe to run again.

The options also come from `services.Configure<PostgreSqlStorageOptions>` and from the section
`NetApiFlow:Storage:PostgreSql` of the configuration, and a `TablePrefix` that is not a valid name stops the app when it starts.

Until the tables exist, the dashboard API routes that read the saved traces answer 503 with a message that tells you to turn on `AutoCreateSchema` or to run the schema script (`GetSchemaScript()`), and the dashboard shows an alert.

The retention (`Retention.MaxAge`) is applied by a background pass that runs every 5 minutes, and the
first pass comes 5 minutes after the app starts.

Install it at the same version as `NetApiFlow`: this package asks for the core at exactly its own version.

See the [project README](https://github.com/Douglasproglima/netapiflow#readme) for quick start
and storage configuration.
