using Microsoft.AspNetCore.Http;

namespace NetApiFlow;

/// <summary>
/// Custom authorization check for a diagnostic surface (dashboard, MCP server), as an alternative
/// to <c>RequireAuthorization</c>. Register an implementation in DI to have it
/// run before any request is served; returning <see langword="false"/> responds with <c>403</c>.
/// </summary>
public interface IFlowAccessFilter
{
    /// <summary>Returns <see langword="false"/> to deny the request with a <c>403</c>.</summary>
    ValueTask<bool> AuthorizeAsync(HttpContext context);

    /// <summary>
    /// Returns <see langword="false"/> to refuse the routes of the dashboard that write, <c>DELETE /traces</c> and
    /// <c>POST /deploys</c>, with a <c>403</c>, and to hide their buttons, because <c>GET /config</c> asks it too and
    /// answers <c>writeAllowed</c>. It runs after <see cref="AuthorizeAsync"/> admitted the request, with the context of
    /// that request. The default answers <see langword="true"/>, so whoever <see cref="AuthorizeAsync"/> admits can write.
    /// An exception counts as <see langword="false"/> and is logged as a warning, so <c>GET /config</c> still answers.
    /// </summary>
    ValueTask<bool> AuthorizeWriteAsync(HttpContext context) => ValueTask.FromResult(true);
}
