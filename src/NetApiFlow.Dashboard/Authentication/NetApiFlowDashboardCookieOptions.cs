namespace NetApiFlow.Dashboard;

/// <summary>Options of the cookie that the dashboard hands out in exchange for a bearer token.</summary>
public sealed class NetApiFlowDashboardCookieOptions
{
    /// <summary>
    /// The longest a dashboard session lasts. The cookie expires at the earlier of this duration and the <c>exp</c> of the
    /// token that was exchanged, and it is never renewed. Must be greater than zero. Default: 30 minutes.
    /// </summary>
    public TimeSpan MaxLifetime { get; set; } = TimeSpan.FromMinutes(30);
}
