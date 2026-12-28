using Microsoft.AspNetCore.Http;
using NetApiFlow.AccessGate;

namespace NetApiFlow.Dashboard.Endpoints;

internal static class DashboardAccessGate
{
    private static readonly AccessGate.AccessGate Gate = new(
        subject: "the dashboard",
        admitsWithoutCredential: DashboardShellRoute.Matches);

    public static ValueTask<object?> EnforceAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        Gate.EnforceAsync(context, next);
}
