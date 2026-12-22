namespace NetApiFlow.Dashboard;

/// <summary>Constants of the cookie scheme that lets the dashboard open in a browser in an app that only has JWT.</summary>
public static class NetApiFlowDashboardCookieDefaults
{
    /// <summary>
    /// The name of the authentication scheme that <c>AddNetApiFlowDashboardCookie</c> registers. Add it to the
    /// policy that protects the dashboard, next to the scheme that accepts the bearer token, so that the policy
    /// accepts the cookie explicitly.
    /// </summary>
    public const string AuthenticationScheme = AccessGate.DashboardCookieScheme.Name;
}
