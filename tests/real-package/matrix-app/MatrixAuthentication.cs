using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using NetApiFlow;
using NetApiFlow.Dashboard;

public static class MatrixAuthentication
{
    public const string DashboardPolicy = "DashboardAccess";
    public const string WritePolicy = "DashboardWrite";
    private const string Writer = "Admin";
    private const string Reader = "Reader";

    public static void Add(IServiceCollection services, MatrixRow row)
    {
        switch (row.Access)
        {
            case Access.Cookie:
            case Access.CookieWriter:
            case Access.CookieReadOnly:
                services
                    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                    .AddCookie(options => options.LoginPath = "/login");
                AddPolicies(services, CookieAuthenticationDefaults.AuthenticationScheme);
                break;
            case Access.JwtReadOnly:
                services
                    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                    .AddJwtBearer(options => options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = false,
                        ValidateAudience = false,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(row.JwtKey)),
                    })
                    .AddNetApiFlowDashboardCookie();
                AddPolicies(services, JwtBearerDefaults.AuthenticationScheme, NetApiFlowDashboardCookieDefaults.AuthenticationScheme);
                break;
        }
    }

    public static void MapSignIn(WebApplication app, MatrixRow row)
    {
        if (!row.SignsInWithCookie)
        {
            return;
        }

        var role = row.OnlyReads ? Reader : Writer;
        app.MapGet("/login", (HttpContext context) => Results.Content(LoginPage(ReturnUrlOf(context)), "text/html")).WithoutNetApiFlowTracking();
        app.MapPost("/login", async (HttpContext context) =>
        {
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, role), new Claim(ClaimTypes.Role, role)], CookieAuthenticationDefaults.AuthenticationScheme);
            await context.SignInAsync(new ClaimsPrincipal(identity));
            return Results.LocalRedirect(ReturnUrlOf(context));
        }).WithoutNetApiFlowTracking();
        app.MapPost("/session/end", async (HttpContext context) =>
        {
            await context.SignOutAsync();
            return Results.NoContent();
        }).WithoutNetApiFlowTracking();
    }

    private static void AddPolicies(IServiceCollection services, params string[] schemes) =>
        services.AddAuthorization(options =>
        {
            options.AddPolicy(DashboardPolicy, policy => policy.AddAuthenticationSchemes(schemes).RequireRole(Writer, Reader));
            options.AddPolicy(WritePolicy, policy => policy.AddAuthenticationSchemes(schemes).RequireRole(Writer));
        });

    private static string ReturnUrlOf(HttpContext context)
    {
        string? returnUrl = context.Request.Query["ReturnUrl"];
        var isLocal = returnUrl is ['/', not '/' and not '\\', ..];
        return isLocal ? returnUrl! : $"{context.Request.PathBase}/";
    }

    private static string LoginPage(string returnUrl) =>
        $"""
        <!doctype html>
        <html lang="en">
        <head><meta charset="utf-8"><title>Sign in</title></head>
        <body>
        <form method="post" action="login?ReturnUrl={UrlEncoder.Default.Encode(returnUrl)}"><button type="submit">Sign in</button></form>
        </body>
        </html>
        """;
}
