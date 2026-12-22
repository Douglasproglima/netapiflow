using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace NetApiFlow.Mcp.Tools;

/// <summary>MCP tool listing recent traces, mirroring <c>GET /flow/api/traces</c>.</summary>
[McpServerToolType]
internal static class ListRecentTracesTool
{
    public const string Name = "list_recent_traces";

    /// <summary>Lists recent traces, most recent first, with optional filters.</summary>
    /// <param name="status">Filters by trace status: <c>Running</c>, <c>Success</c>, <c>Error</c>, <c>Cancelled</c> or <c>Timeout</c>.</param>
    /// <param name="method">Filters by HTTP method, e.g. <c>GET</c>. The case is ignored.</param>
    /// <param name="route">Filters by route template, e.g. <c>/api/orders/{id}</c>. A trailing slash is ignored and the case counts.</param>
    /// <param name="limit">Maximum number of traces to return. Between 1 and 200, default 50.</param>
    /// <param name="store">Trace store to read from.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The matching traces.</returns>
    /// <exception cref="McpException"><paramref name="status"/> or <paramref name="limit"/> is invalid.</exception>
    [McpServerTool(Name = Name, ReadOnly = true)]
    [Description("Lists recent NetApiFlow traces, most recent first, with optional filters.")]
    public static async Task<IReadOnlyList<FlowTraceSummary>> ListRecentTraces(
        ITraceStore store,
        [Description("Filters by trace status: Running, Success, Error, Cancelled or Timeout. The case is ignored.")]
        [AllowedValues("Running", "Success", "Error", "Cancelled", "Timeout", null)]
        string? status = null,
        [Description("Filters by HTTP method, e.g. GET. The case is ignored.")] string? method = null,
        [Description("Filters by route template, e.g. /api/orders/{id}. A trailing slash is ignored and the case counts.")] string? route = null,
        [Description("Maximum number of traces to return. Between 1 and 200, default 50.")]
        [Range(1, 200)]
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        FlowStatus? parsedStatus = null;
        if (status is not null)
        {
            var name = Enum.GetNames<FlowStatus>().FirstOrDefault(candidate => candidate.Equals(status, StringComparison.OrdinalIgnoreCase));
            if (name is null)
            {
                throw new McpException($"'{status}' is not a valid trace status. Accepted values: {string.Join(", ", Enum.GetNames<FlowStatus>())}.");
            }

            parsedStatus = Enum.Parse<FlowStatus>(name);
        }

        if (limit is < 1 or > 200)
        {
            throw new McpException($"'{limit}' is out of range. limit must be between 1 and 200.");
        }

        var query = new TraceQuery
        {
            Status = parsedStatus,
            Method = method,
            RouteTemplate = route,
            PageSize = limit ?? 50,
        };

        var result = await StorageSchemaMissing.ReadAsync(() => store.QueryAsync(query, cancellationToken));
        return result.Items;
    }
}
