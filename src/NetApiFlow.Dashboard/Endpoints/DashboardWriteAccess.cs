using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace NetApiFlow.Dashboard.Endpoints;

internal sealed record DashboardWriteRoute;

internal static partial class DashboardWriteAccess
{
    private const string Refusal = "The dashboard is read only for this user. Clearing the traces and marking a deploy need the write policy that the application declared.";

    public static RouteHandlerBuilder RequireTheWritePolicy(this RouteHandlerBuilder route) =>
        route.AddEndpointFilter(EnforceAsync).WithMetadata(new DashboardWriteRoute());

    public static async ValueTask<bool> IsAllowedAsync(HttpContext httpContext)
    {
        var services = httpContext.RequestServices;
        if (services.GetService<IFlowAccessFilter>() is { } accessFilter)
        {
            try
            {
                return await accessFilter.AuthorizeWriteAsync(httpContext);
            }
            catch (Exception exception)
            {
                Log.WriteCheckFailed(LoggerOf(services), exception, accessFilter.GetType().FullName);
                return false;
            }
        }

        var policy = services.GetRequiredService<IOptions<NetApiFlowOptions>>().Value.DashboardWritePolicy;
        if (policy is null)
        {
            return true;
        }

        var authorization = services.GetService<IAuthorizationService>();
        if (authorization is null)
        {
            Log.PolicyNotDeclared(LoggerOf(services), policy);
            return false;
        }

        try
        {
            return (await authorization.AuthorizeAsync(httpContext.User, policy)).Succeeded;
        }
        catch (InvalidOperationException)
        {
            Log.PolicyNotDeclared(LoggerOf(services), policy);
            return false;
        }
    }

    private static ILogger LoggerOf(IServiceProvider services) =>
        services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DashboardWriteAccess).FullName!);

    private static async ValueTask<object?> EnforceAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        await IsAllowedAsync(context.HttpContext)
            ? await next(context)
            : Results.Problem(statusCode: StatusCodes.Status403Forbidden, detail: Refusal);

    private static partial class Log
    {
        [LoggerMessage(
            EventId = 1893451027,
            EventName = "WritePolicyNotDeclared",
            Level = LogLevel.Warning,
            Message = "NetApiFlow.Dashboard: DashboardWritePolicy names the policy '{Policy}', but the application has no such policy or no authorization services, so the routes that write answer 403 to everyone. Declare the policy with AddAuthorization or fix the name.")]
        public static partial void PolicyNotDeclared(ILogger logger, string policy);

        [LoggerMessage(
            EventId = 1368204917,
            EventName = "WriteCheckFailed",
            Level = LogLevel.Warning,
            Message = "NetApiFlow.Dashboard: the access filter {Filter} threw in AuthorizeWriteAsync, so this request is treated as read only: the routes that write answer 403 and the dashboard hides their buttons. Fix the filter so AuthorizeWriteAsync answers true or false.")]
        public static partial void WriteCheckFailed(ILogger logger, Exception exception, string? filter);
    }
}
