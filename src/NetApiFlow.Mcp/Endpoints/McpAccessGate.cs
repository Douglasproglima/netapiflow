using Microsoft.AspNetCore.Http;
using NetApiFlow.AccessGate;
using NetApiFlow.Mcp.Tools;

namespace NetApiFlow.Mcp.Endpoints;

internal static class McpAccessGate
{
    private static readonly AccessGate.AccessGate Gate = new(
        subject: "the MCP endpoint",
        cannotTellTheEndpoint: NetApiFlowToolScope.CannotTellTheEndpoint,
        onAdmitted: NetApiFlowMcpRequest.MarkCurrent,
        refusesTheDashboardCookie: true);

    public static ValueTask<object?> EnforceAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        Gate.EnforceAsync(context, next);
}
