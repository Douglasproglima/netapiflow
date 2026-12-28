using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace NetApiFlow.Dashboard.Authentication;

internal static class DashboardCookiePath
{
    public static string For(HttpContext context)
    {
        var basePath = context.RequestServices.GetRequiredService<IOptions<NetApiFlowOptions>>().Value.DashboardBasePath;
        return $"{context.Request.PathBase}{basePath}".TrimEnd('/') is { Length: > 0 } path ? path : "/";
    }
}
