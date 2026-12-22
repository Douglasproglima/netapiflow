using System.Security.Claims;

namespace NetApiFlow.AccessGate;

internal static class DashboardCookieScheme
{
    public const string Name = "NetApiFlow.Dashboard";

    public static bool IsTheOnlyAuthenticatedIdentity(ClaimsPrincipal user)
    {
        var authenticated = user.Identities.Where(identity => identity.IsAuthenticated).ToList();
        return authenticated.Count > 0 && authenticated.All(identity => identity.AuthenticationType == Name);
    }
}
