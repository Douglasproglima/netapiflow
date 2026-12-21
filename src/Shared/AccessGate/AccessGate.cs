using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace NetApiFlow.AccessGate;

internal sealed class AccessGate(
    string subject,
    Func<IServiceProvider, bool>? cannotTellTheEndpoint = null,
    Action? onAdmitted = null,
    Func<HttpContext, bool>? admitsWithoutCredential = null,
    bool refusesTheDashboardCookie = false)
{
    public async ValueTask<object?> EnforceAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;
        SecurityHeaders.Apply(httpContext.Response);
        var refusal = RequestOriginGuard.Refusal(httpContext, subject);
        if (refusal is not null)
        {
            return Results.Text(refusal, statusCode: StatusCodes.Status403Forbidden);
        }

        if (refusesTheDashboardCookie && DashboardCookieScheme.IsTheOnlyAuthenticatedIdentity(httpContext.User))
        {
            return Results.StatusCode(StatusCodes.Status401Unauthorized);
        }

        if (cannotTellTheEndpoint?.Invoke(httpContext.RequestServices) == true)
        {
            return Results.NotFound();
        }

        if (admitsWithoutCredential?.Invoke(httpContext) == true)
        {
            return await AdmitAsync(context, next);
        }

        var customFilter = httpContext.RequestServices.GetService<IFlowAccessFilter>();

        if (customFilter is not null)
        {
            return await customFilter.AuthorizeAsync(httpContext)
                ? await AdmitAsync(context, next)
                : Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var environment = httpContext.RequestServices.GetRequiredService<IHostEnvironment>();
        if (environment.IsDevelopment())
        {
            return await AdmitAsync(context, next);
        }

        return IsGuardedByAuthorization(httpContext.GetEndpoint()) ? await AdmitAsync(context, next) : Results.NotFound();
    }

    private ValueTask<object?> AdmitAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        onAdmitted?.Invoke();
        return next(context);
    }

    private static bool IsGuardedByAuthorization(Endpoint? endpoint) =>
        endpoint?.Metadata.GetMetadata<IAuthorizeData>() is not null
        && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null;
}
