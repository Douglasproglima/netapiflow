using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace NetApiFlow.Dashboard.Endpoints;

internal sealed record DashboardExchangeRoute;

internal sealed record DashboardShellRoute
{
    public static bool Matches(HttpContext context)
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<DashboardShellRoute>() is null)
        {
            return false;
        }

        var basePath = context.RequestServices.GetRequiredService<IOptions<NetApiFlowOptions>>().Value.DashboardBasePath;
        return !context.Request.Path.StartsWithSegments($"{basePath.TrimEnd('/')}/api", StringComparison.OrdinalIgnoreCase);
    }
}

internal static class DashboardSessionExchange
{
    private const string BearerPrefix = "Bearer ";
    private const string ExpirationClaim = "exp";

    public static RouteHandlerBuilder MapTheExchange(this RouteGroupBuilder group) =>
        group.MapPost("/session", ExchangeAsync).WithMetadata(new DashboardExchangeRoute());

    private static async Task<IResult> ExchangeAsync(HttpContext context, IOptions<NetApiFlowDashboardCookieOptions> options)
    {
        if (!context.Request.Headers.Authorization.ToString().StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return Results.Problem(
                detail: "Send the token in the Authorization header, as: Authorization: Bearer <token>.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var identities = context.User.Identities
            .Where(identity => identity.IsAuthenticated && identity.AuthenticationType != NetApiFlowDashboardCookieDefaults.AuthenticationScheme)
            .ToList();
        var now = (context.RequestServices.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow();
        var expires = EarlierOf(now + options.Value.MaxLifetime, TokenExpiration(identities));
        if (identities.Count == 0 || expires <= now)
        {
            return Results.Problem(
                detail: "The token was not accepted, or it has already expired. Send a token that is still valid.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var principal = new ClaimsPrincipal(identities.Select(identity =>
            new ClaimsIdentity(identity.Claims, NetApiFlowDashboardCookieDefaults.AuthenticationScheme, identity.NameClaimType, identity.RoleClaimType)));
        await context.SignInAsync(
            NetApiFlowDashboardCookieDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = true, AllowRefresh = false, ExpiresUtc = expires });
        return Results.NoContent();
    }

    private static DateTimeOffset? TokenExpiration(IEnumerable<ClaimsIdentity> identities) =>
        identities
            .Select(identity => identity.FindFirst(ExpirationClaim)?.Value)
            .Where(value => value is not null)
            .Select(value => long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) ? DateTimeOffset.FromUnixTimeSeconds(seconds) : (DateTimeOffset?)null)
            .Where(expiration => expiration is not null)
            .Min();

    private static DateTimeOffset EarlierOf(DateTimeOffset configured, DateTimeOffset? token) =>
        token is { } expiration && expiration < configured ? expiration : configured;
}
