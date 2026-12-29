using System.ComponentModel;
using ModelContextProtocol.Server;

namespace NetApiFlow.Mcp.Tools;

/// <summary>MCP tool getting aggregated component statistics, mirroring <c>GET /flow/api/metrics/components</c>.</summary>
[McpServerToolType]
internal static class GetComponentStatsTool
{
    public const string Name = "get_component_stats";

    /// <summary>Gets aggregated statistics per component/operation pair.</summary>
    /// <param name="from">Only include spans from traces started at or after this UTC timestamp.</param>
    /// <param name="to">Only include spans from traces started at or before this UTC timestamp.</param>
    /// <param name="store">Trace store to read from.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Statistics ordered by execution count, descending.</returns>
    [McpServerTool(Name = Name, ReadOnly = true)]
    [Description("Gets aggregated NetApiFlow statistics per component/operation pair, ordered by execution count.")]
    public static async Task<IReadOnlyList<ComponentStat>> GetComponentStats(
        ITraceStore store,
        [Description("Only include spans from traces started at or after this timestamp. Read as UTC when it has no time zone.")] DateTime? from = null,
        [Description("Only include spans from traces started at or before this timestamp. Read as UTC when it has no time zone.")] DateTime? to = null,
        CancellationToken cancellationToken = default)
    {
        var stats = await StorageSchemaMissing.ReadAsync(() => store.GetComponentStatsAsync(new StatsQuery { From = AsUtc(from), To = AsUtc(to) }, cancellationToken));
        return [.. stats.OrderByDescending(s => s.ExecutionCount)];
    }

    private static DateTime? AsUtc(DateTime? value) => value switch
    {
        { Kind: DateTimeKind.Local } local => local.ToUniversalTime(),
        { } other => DateTime.SpecifyKind(other, DateTimeKind.Utc),
        null => null,
    };
}
