using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using NetApiFlow.Dashboard.Authentication;

namespace NetApiFlow.Dashboard;

/// <summary>Turns on the exchange of a bearer token for a short dashboard cookie.</summary>
public static class NetApiFlowDashboardAuthenticationBuilderExtensions
{
    private const string CookieName = "__Secure-NetApiFlow.Dashboard";

    /// <summary>
    /// Registers the cookie scheme <see cref="NetApiFlowDashboardCookieDefaults.AuthenticationScheme"/> and turns on
    /// <c>POST {dashboard}/api/session</c>, which trades a valid bearer token in the <c>Authorization</c> header for a cookie
    /// that is <c>HttpOnly</c>, <c>Secure</c> and <c>SameSite=Strict</c>, limited to the path of the dashboard. Without this call
    /// the route does not exist and nothing changes. The cookie never lives longer than the token or than
    /// <see cref="NetApiFlowDashboardCookieOptions.MaxLifetime"/>, and it only authenticates when a policy asks for its scheme.
    /// Call it after the scheme that validates the token, and keep that scheme as the default one of the app.
    /// </summary>
    /// <param name="builder">The authentication builder of the app.</param>
    /// <param name="configure">Changes the <see cref="NetApiFlowDashboardCookieOptions"/>.</param>
    /// <returns>The same <paramref name="builder"/>.</returns>
    public static AuthenticationBuilder AddNetApiFlowDashboardCookie(
        this AuthenticationBuilder builder, Action<NetApiFlowDashboardCookieOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;
        services.AddOptions<NetApiFlowDashboardCookieOptions>().ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<NetApiFlowDashboardCookieOptions>, DashboardCookieOptionsValidator>());
        if (configure is not null)
        {
            services.Configure(configure);
        }

        if (services.Any(descriptor => descriptor.ServiceType == typeof(DashboardCookieMarker)))
        {
            return builder;
        }

        services.AddSingleton<DashboardCookieMarker>();
        services.AddOptions<CookieAuthenticationOptions>(NetApiFlowDashboardCookieDefaults.AuthenticationScheme)
            .Configure<IOptions<NetApiFlowDashboardCookieOptions>>(ConfigureCookie);
        return builder.AddCookie(NetApiFlowDashboardCookieDefaults.AuthenticationScheme, _ => { });
    }

    private static void ConfigureCookie(CookieAuthenticationOptions cookie, IOptions<NetApiFlowDashboardCookieOptions> own)
    {
        cookie.Cookie.Name = CookieName;
        cookie.Cookie.HttpOnly = true;
        cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        cookie.Cookie.SameSite = SameSiteMode.Strict;
        cookie.Cookie.IsEssential = true;
        cookie.ExpireTimeSpan = own.Value.MaxLifetime;
        cookie.SlidingExpiration = false;
        cookie.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        cookie.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
        cookie.CookieManager = new DashboardCookieManager();
    }
}
