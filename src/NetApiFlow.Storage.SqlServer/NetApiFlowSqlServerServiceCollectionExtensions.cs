using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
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
    /// registration. The options also come from <c>services.Configure&lt;SqlServerStorageOptions&gt;</c> and from the
    /// <c>NetApiFlow:Storage:SqlServer</c> section of the configuration, and calling it twice applies
    /// the <paramref name="configure"/> of each call, in order, to one set of options.
    /// </summary>
    public static IServiceCollection AddNetApiFlowSqlServerStorage(
        this IServiceCollection services, string connectionString, Action<SqlServerStorageOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, CoreVersionCheck>());
        ThrowIfMissing(connectionString);

        services.AddOptions<SqlServerStorageOptions>().ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IConfigureOptions<SqlServerStorageOptions>, SqlServerStorageOptionsSetup>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<SqlServerStorageOptions>, SqlServerStorageOptionsValidator>());
        if (configure is not null)
        {
            services.Configure(configure);
        }

        services.Replace(ServiceDescriptor.Singleton<ITraceStore>(
            provider => new SchemaMissingTraceStore(new SqlServerTraceStore(connectionString, OptionsOf(provider), LoggerFor(provider)), IsMissingTable)));
        services.Replace(ServiceDescriptor.Singleton<IDeployAnnotationStore>(
            provider => new SchemaMissingDeployAnnotationStore(new SqlServerDeployAnnotationStore(connectionString, OptionsOf(provider), LoggerFor(provider)), IsMissingTable)));

        return services;
    }

    private static SqlServerStorageOptions OptionsOf(IServiceProvider provider) =>
        provider.GetRequiredService<IOptions<SqlServerStorageOptions>>().Value;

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
