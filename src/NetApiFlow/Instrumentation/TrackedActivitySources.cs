using System.Diagnostics;

namespace NetApiFlow.Instrumentation;

internal static class TrackedActivitySources
{
    public const ExternalActivitySource EveryExternalSource = ExternalActivitySource.HttpClient | ExternalActivitySource.Npgsql | ExternalActivitySource.SqlClient;

    public static bool Includes(string sourceName, ExternalActivitySource externalSources) =>
        sourceName == FlowActivitySource.Name
        || (sourceName == HttpClientActivityTagNames.SourceName && externalSources.HasFlag(ExternalActivitySource.HttpClient))
        || (sourceName == NpgsqlActivityTagNames.SourceName && externalSources.HasFlag(ExternalActivitySource.Npgsql));

    public static bool IsDriverCommandAlreadyRecorded(string sourceName, Activity? enclosing) =>
        sourceName == NpgsqlActivityTagNames.SourceName && ExistingDatabaseStep.Covers(enclosing);
}
