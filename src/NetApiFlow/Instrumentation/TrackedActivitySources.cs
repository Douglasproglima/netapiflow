using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace NetApiFlow.Instrumentation;

internal static class TrackedActivitySources
{
    public const ExternalActivitySource EveryExternalSource = ExternalActivitySource.HttpClient | ExternalActivitySource.Npgsql | ExternalActivitySource.SqlClient;

    private static readonly object Gate = new();
    private static readonly List<LiveHost> LiveHosts = [];
    private static volatile ExternalActivitySource _externalSourcesOfLiveHosts;
    private static ILoggerFactory? _loggerFactoryOfTheLatestHost;

    public static ExternalActivitySource ExternalSourcesOfLiveHosts => _externalSourcesOfLiveHosts;

    public static ILoggerFactory? LoggerFactoryOfTheLatestHost => Volatile.Read(ref _loggerFactoryOfTheLatestHost);

    public static bool Includes(string sourceName, ExternalActivitySource externalSources) =>
        sourceName == FlowActivitySource.Name
        || (sourceName == HttpClientActivityTagNames.SourceName && externalSources.HasFlag(ExternalActivitySource.HttpClient))
        || (sourceName == NpgsqlActivityTagNames.SourceName && externalSources.HasFlag(ExternalActivitySource.Npgsql));

    public static bool IsDriverCommandAlreadyRecorded(string sourceName, Activity? enclosing) =>
        sourceName == NpgsqlActivityTagNames.SourceName && ExistingDatabaseStep.Covers(enclosing);

    public static IDisposable RegisterLiveHost(ExternalActivitySource externalSources, ILoggerFactory loggerFactory)
    {
        var host = new LiveHost(externalSources, loggerFactory);
        lock (Gate)
        {
            LiveHosts.Add(host);
            RefreshTheLiveHosts();
        }

        return host;
    }

    private static void Forget(LiveHost host)
    {
        lock (Gate)
        {
            LiveHosts.Remove(host);
            RefreshTheLiveHosts();
        }
    }

    private static void RefreshTheLiveHosts()
    {
        var externalSources = ExternalActivitySource.None;
        foreach (var host in LiveHosts)
        {
            externalSources |= host.ExternalSources;
        }

        _externalSourcesOfLiveHosts = externalSources;
        Volatile.Write(ref _loggerFactoryOfTheLatestHost, LiveHosts.Count > 0 ? LiveHosts[^1].LoggerFactory : null);
    }

    private sealed class LiveHost(ExternalActivitySource externalSources, ILoggerFactory loggerFactory) : IDisposable
    {
        private int _disposed;

        public ExternalActivitySource ExternalSources { get; } = externalSources;

        public ILoggerFactory LoggerFactory { get; } = loggerFactory;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                Forget(this);
            }
        }
    }
}
