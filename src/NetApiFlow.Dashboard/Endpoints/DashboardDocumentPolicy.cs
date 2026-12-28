using Microsoft.AspNetCore.Http;

namespace NetApiFlow.Dashboard.Endpoints;

internal static class DashboardDocumentPolicy
{
    private const string Policy =
        "default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; "
        + "font-src 'self'; connect-src 'self'; base-uri 'self'; object-src 'none'; form-action 'self'; frame-ancestors 'none'";

    public static void Apply(HttpResponse response) =>
        response.Headers["Content-Security-Policy"] = Policy;
}
