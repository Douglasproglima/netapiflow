using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetApiFlow.Versioning;
using Npgsql;

namespace NetApiFlow.Storage.PostgreSql;

/// <summary>Registers <see cref="ITraceStore"/> backed by PostgreSQL.</summary>
public static class NetApiFlowPostgreSqlServiceCollectionExtensions
{
    private const string MissingConnectionStringMessage =
        "NetApiFlow: the PostgreSQL connection string is null or empty. Pass the connection string of the database where NetApiFlow keeps its traces, for example builder.Configuration.GetConnectionString(\"NetApiFlow\").";

    private const string MissingDataSourceMessage =
        "NetApiFlow: AddNetApiFlowPostgreSqlStorage was called without a connection string and the application has no NpgsqlDataSource. Register one with AddNpgsqlDataSource, or call AddNetApiFlowPostgreSqlStorage with a connection string or with the NpgsqlDataSource itself.";

    private const string LoggerCategory = "NetApiFlow.Storage.PostgreSql";

    // Each overload keeps configure optional, so a call with only a connection string, only a data source or nothing at all stays valid.
#pragma warning disable RS0026
    /// <summary>
    /// Replaces the default in-memory <see cref="ITraceStore"/> and <see cref="IDeployAnnotationStore"/>
    /// with ones backed by PostgreSQL. Call after <c>AddNetApiFlow(...)</c>, since this overrides their
    /// registration. The options also come from <c>services.Configure&lt;PostgreSqlStorageOptions&gt;</c> and from the
    /// <c>NetApiFlow:Storage:PostgreSql</c> section of the configuration, and calling it twice applies
    /// the <paramref name="configure"/> of each call, in order, to one set of options.
    /// </summary>
    public static IServiceCollection AddNetApiFlowPostgreSqlStorage(
        this IServiceCollection services, string connectionString, Action<PostgreSqlStorageOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ThrowIfMissing(connectionString);
        return Register(services, _ => PostgreSqlConnections.FromConnectionString(connectionString), configure);
    }

    /// <summary>
    /// Replaces the default in-memory stores with ones backed by PostgreSQL, opening their connections from
    /// <paramref name="dataSource"/>, so they share the pool of the application. The storage never disposes the data source.
    /// </summary>
    public static IServiceCollection AddNetApiFlowPostgreSqlStorage(
        this IServiceCollection services, NpgsqlDataSource dataSource, Action<PostgreSqlStorageOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(dataSource);
        return Register(services, _ => PostgreSqlConnections.FromDataSource(dataSource), configure);
    }

    /// <summary>
    /// Replaces the default in-memory stores with ones backed by PostgreSQL, opening their connections from the
    /// <see cref="NpgsqlDataSource"/> that the application registered, for example with <c>AddNpgsqlDataSource</c>.
    /// The first use of the storage throws with a message that says what to register if there is none.
    /// </summary>
    public static IServiceCollection AddNetApiFlowPostgreSqlStorage(
        this IServiceCollection services, Action<PostgreSqlStorageOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        return Register(
            services,
            provider => PostgreSqlConnections.FromDataSource(provider.GetService<NpgsqlDataSource>() ?? throw new InvalidOperationException(MissingDataSourceMessage)),
            configure);
    }

#pragma warning restore RS0026

    private static IServiceCollection Register(
        IServiceCollection services, Func<IServiceProvider, PostgreSqlConnections> connections, Action<PostgreSqlStorageOptions>? configure)
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, CoreVersionCheck>());
        services.AddOptions<PostgreSqlStorageOptions>().ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IConfigureOptions<PostgreSqlStorageOptions>, PostgreSqlStorageOptionsSetup>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<PostgreSqlStorageOptions>, PostgreSqlStorageOptionsValidator>());
        if (configure is not null)
        {
            services.Configure(configure);
        }

        services.Replace(ServiceDescriptor.Singleton<ITraceStore>(
            provider => new SchemaMissingTraceStore(new PostgreSqlTraceStore(connections(provider), OptionsOf(provider), LoggerFor(provider)), IsMissingTable)));
        services.Replace(ServiceDescriptor.Singleton<IDeployAnnotationStore>(
            provider => new SchemaMissingDeployAnnotationStore(new PostgreSqlDeployAnnotationStore(connections(provider), OptionsOf(provider), LoggerFor(provider)), IsMissingTable)));

        return services;
    }

    private static PostgreSqlStorageOptions OptionsOf(IServiceProvider provider) =>
        provider.GetRequiredService<IOptions<PostgreSqlStorageOptions>>().Value;

    private static bool IsMissingTable(Exception exception) =>
        exception is PostgresException { SqlState: PostgresErrorCodes.UndefinedTable };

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
