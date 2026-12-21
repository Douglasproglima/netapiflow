using Microsoft.Extensions.Options;

namespace NetApiFlow.Dashboard.Authentication;

internal sealed class DashboardCookieOptionsValidator : IValidateOptions<NetApiFlowDashboardCookieOptions>
{
    public ValidateOptionsResult Validate(string? name, NetApiFlowDashboardCookieOptions options) =>
        options.MaxLifetime > TimeSpan.Zero
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail($"NetApiFlow.Dashboard: MaxLifetime of the dashboard cookie must be greater than zero (was {options.MaxLifetime}).");
}
