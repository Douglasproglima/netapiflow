using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NetApiFlow.Versioning;

namespace NetApiFlow.Storage.SqlServer;

/// <summary>Registers <see cref="ITraceStore"/> backed by SQL Server.</summary>
public static class NetApiFlowSqlServerServiceCollectionExtensions
{
    private const string MissingConnectionStringMessage =
        "NetApiFlow: the SQL Server connection string is null or empty. Pass the connection string of the database where NetApiFlow keeps its traces, for example builder.Configuration.GetConnectionString(\"NetApiFlow\").";

    private const string LoggerCategory = "NetApiFlow.Storage.SqlServer";

    /// <summary>
    /// Replaces the default in-memory <see cref="ITraceStore"/> and <see cref="IDeployAnnotationStore"/>
    /// with ones backed by SQL Server. Call after <c>AddNetApiFlow(...)</c>, since this overrides their
    /// registration.
    /// </summary>
    public static IServiceCollection AddNetApiFlowSqlServerStorage(
        this IServiceCollection services, string connectionString, Action<SqlServerStorageOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, CoreVersionCheck>());
        ThrowIfMissing(connectionString);

        var options = new SqlServerStorageOptions();
        configure?.Invoke(options);

        services.Replace(ServiceDescriptor.Singleton<ITraceStore>(
            provider => new SchemaMissingTraceStore(new SqlServerTraceStore(connectionString, options, LoggerFor(provider)), IsMissingTable)));
        services.Replace(ServiceDescriptor.Singleton<IDeployAnnotationStore>(
            provider => new SchemaMissingDeployAnnotationStore(new SqlServerDeployAnnotationStore(connectionString, options, LoggerFor(provider)), IsMissingTable)));

        return services;
    }

    private const int InvalidObjectName = 208;

    private static bool IsMissingTable(Exception exception) =>
        exception is SqlException { Number: InvalidObjectName };

    private static ILogger LoggerFor(IServiceProvider provider) =>
        provider.GetService<ILoggerFactory>()?.CreateLogger(LoggerCategory) ?? NullLogger.Instance;

    private static void ThrowIfMissing(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw connectionString is null
                ? new ArgumentNullException(nameof(connectionString), MissingConnectionStringMessage)
                : new ArgumentException(MissingConnectionStringMessage, nameof(connectionString));
        }
    }
}
