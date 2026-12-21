using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace NetApiFlow.Dashboard.Endpoints;

internal sealed record DashboardWriteRoute;

internal static class DashboardWriteAccess
{
    private const string Refusal = "The dashboard is read only for this user. Clearing the traces and marking a deploy need the write policy that the application declared.";

    public static RouteHandlerBuilder RequireTheWritePolicy(this RouteHandlerBuilder route) =>
        route.AddEndpointFilter(EnforceAsync).WithMetadata(new DashboardWriteRoute());

    public static async ValueTask<bool> IsAllowedAsync(HttpContext httpContext)
    {
        var services = httpContext.RequestServices;
        var policy = services.GetRequiredService<IOptions<NetApiFlowOptions>>().Value.DashboardWritePolicy;
        if (policy is null || services.GetService<IFlowAccessFilter>() is not null)
        {
            return true;
        }

        var authorization = services.GetService<IAuthorizationService>();
        if (authorization is null)
        {
            return false;
        }

        try
        {
            return (await authorization.AuthorizeAsync(httpContext.User, policy)).Succeeded;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static async ValueTask<object?> EnforceAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        await IsAllowedAsync(context.HttpContext)
            ? await next(context)
            : Results.Problem(statusCode: StatusCodes.Status403Forbidden, detail: Refusal);
}
