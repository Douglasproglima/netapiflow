using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetApiFlow.Dashboard;
using NetApiFlow.Dashboard.Endpoints;
using NetApiFlow.Mcp;
using NetApiFlow.Mcp.Endpoints;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class DashboardCookieExchangeTests
{
    private const string Cookie = NetApiFlowDashboardCookieDefaults.AuthenticationScheme;
    private const string CookieName = "__Secure-NetApiFlow.Dashboard";
    private const string FarFuture = "4102444800";

    private sealed class FakeBearerHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var header = Request.Headers.Authorization.ToString();
            if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var parts = header["Bearer ".Length..].Split(':');
            var claims = new List<Claim>();
            switch (parts[0])
            {
                case "admin":
                    claims.AddRange([new Claim("dashboard", "yes"), new Claim("write", "yes")]);
                    break;
                case "viewer":
                    claims.Add(new Claim("dashboard", "yes"));
                    break;
                case "outsider":
                    break;
                default:
                    return Task.FromResult(AuthenticateResult.Fail("Unknown token."));
            }

            claims.Add(new Claim("exp", parts.Length > 1 ? parts[1] : FarFuture));
            var identity = new ClaimsIdentity(claims, Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed record Setup(
        bool WithCookie = true,
        TimeSpan? MaxLifetime = null,
        string? WritePolicy = null,
        string? PathBase = null,
        bool PolicyListsTheCookie = true,
        bool WithMcp = false,
        bool McpSharesTheDashboardPolicy = false,
        Action<IServiceCollection>? Services = null);

    private static async Task<IHost> StartAsync(Setup setup) =>
        await Host.CreateDefaultBuilder()
            .ConfigureWebHost(web =>
            {
                web.UseTestServer();
                web.UseEnvironment(Environments.Production);
                web.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddNetApiFlow(options => options.DashboardWritePolicy = setup.WritePolicy);
                    services.AddNetApiFlowDashboard();
                    var authentication = services.AddAuthentication("Bearer").AddScheme<AuthenticationSchemeOptions, FakeBearerHandler>("Bearer", _ => { });
                    if (setup.WithCookie)
                    {
                        authentication.AddNetApiFlowDashboardCookie(options =>
                        {
                            if (setup.MaxLifetime is { } lifetime)
                            {
                                options.MaxLifetime = lifetime;
                            }
                        });
                    }

                    services.AddAuthorization(options =>
                    {
                        options.AddPolicy("Dashboard", policy =>
                        {
                            policy.AddAuthenticationSchemes(setup.WithCookie && setup.PolicyListsTheCookie ? ["Bearer", Cookie] : ["Bearer"]);
                            policy.RequireClaim("dashboard", "yes");
                        });
                        options.AddPolicy("CanWrite", policy => policy.RequireClaim("write", "yes"));
                    });
                    if (setup.WithMcp)
                    {
                        services.AddNetApiFlowMcp();
                    }

                    setup.Services?.Invoke(services);
                });
                web.Configure(app =>
                {
                    if (setup.PathBase is not null)
                    {
                        app.UsePathBase(setup.PathBase);
                    }

                    app.UseAuthentication();
                    app.UseRouting();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapNetApiFlowDashboard().RequireAuthorization("Dashboard");
                        endpoints.MapGet("/app/secret", () => "secret").RequireAuthorization();
                        if (setup.WithMcp)
                        {
                            var mcp = endpoints.MapNetApiFlowMcp();
                            if (setup.McpSharesTheDashboardPolicy)
                            {
                                mcp.RequireAuthorization("Dashboard");
                            }
                            else
                            {
                                mcp.RequireAuthorization();
                            }
                        }
                    });
                });
            })
            .StartAsync();

    private static HttpClient Client(IHost host) => host.GetTestServer().CreateClient();

    private static async Task<HttpResponseMessage> ExchangeAsync(HttpClient client, string? token, string pathBase = "", string? origin = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{pathBase}/flow/api/session");
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        return await client.SendAsync(request);
    }

    private static string SetCookieOf(HttpResponseMessage response) => response.Headers.GetValues("Set-Cookie").Single();

    private static string CookieHeaderOf(HttpResponseMessage response) => SetCookieOf(response).Split(';')[0];

    private static async Task<HttpResponseMessage> SendWithCookieAsync(HttpClient client, HttpMethod method, string path, string cookie, string? origin = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add("Cookie", cookie);
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        return await client.SendAsync(request);
    }

    private static async Task<string> CookieOfAsync(HttpClient client, string token, string pathBase = "")
    {
        var response = await ExchangeAsync(client, token, pathBase);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return CookieHeaderOf(response);
    }

    [Fact]
    public async Task WithoutTheCookieScheme_TheExchangeDoesNotExistAndTheShellStaysBehindThePolicy()
    {
        using var host = await StartAsync(new Setup(WithCookie: false));
        var client = Client(host);

        var exchange = await ExchangeAsync(client, "admin");
        var shell = await client.GetAsync("/flow/");

        exchange.IsSuccessStatusCode.ShouldBeFalse();
        exchange.Headers.Contains("Set-Cookie").ShouldBeFalse();
        shell.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TheExchange_GivesAnHttpOnlySecureSameSiteStrictCookieLimitedToTheDashboard()
    {
        using var host = await StartAsync(new Setup());

        var response = await ExchangeAsync(Client(host), "admin");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var setCookie = SetCookieOf(response).ToLowerInvariant();
        setCookie.ShouldStartWith(CookieName.ToLowerInvariant() + "=");
        setCookie.ShouldContain("httponly");
        setCookie.ShouldContain("secure");
        setCookie.ShouldContain("samesite=strict");
        setCookie.ShouldContain("path=/flow;");
        setCookie.ShouldContain("expires=");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-known-token")]
    public async Task TheExchange_WithoutAValidToken_AnswersNoCookie(string? token)
    {
        using var host = await StartAsync(new Setup());

        var response = await ExchangeAsync(Client(host), token);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }

    [Fact]
    public async Task TheExchange_CalledWithOnlyTheCookie_SaysWhereTheTokenGoes()
    {
        using var host = await StartAsync(new Setup());
        var client = Client(host);
        var cookie = await CookieOfAsync(client, "admin");

        var response = await SendWithCookieAsync(client, HttpMethod.Post, "/flow/api/session", cookie);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        (await response.Content.ReadAsStringAsync()).ShouldContain("Authorization: Bearer <token>");
    }

    [Fact]
    public async Task TheExchange_WithATokenThatEndsBeforeItStarts_SaysItWasNotAccepted()
    {
        using var host = await StartAsync(new Setup());
        var expired = DateTimeOffset.UtcNow.AddMinutes(-5).ToUnixTimeSeconds();

        var response = await ExchangeAsync(Client(host), $"admin:{expired}");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Contains("Set-Cookie").ShouldBeFalse();
        (await response.Content.ReadAsStringAsync()).ShouldContain("The token was not accepted, or it has already expired.");
    }

    [Fact]
    public async Task TheExchange_WithATokenThatThePolicyOfTheDashboardRefuses_AnswersNoCookie()
    {
        using var host = await StartAsync(new Setup());

        var response = await ExchangeAsync(Client(host), "outsider");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }

    [Fact]
    public async Task TheExchange_WithAnOriginFromAnotherSite_IsRefusedByTheGuardAndGivesNoCookie()
    {
        using var host = await StartAsync(new Setup());

        var response = await ExchangeAsync(Client(host), "admin", origin: "https://evil.example");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }

    [Fact]
    public async Task TheExchange_CalledWithTheCookieItself_DoesNotRenewTheSession()
    {
        using var host = await StartAsync(new Setup());
        var client = Client(host);
        var cookie = await CookieOfAsync(client, "admin");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/flow/api/session");
        request.Headers.Add("Cookie", cookie);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "unknown");
        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }

    [Fact]
    public async Task TheCookie_OpensTheDataRoutesOfTheDashboard_AndNothingWorksWithoutIt()
    {
        using var host = await StartAsync(new Setup());
        var client = Client(host);
        var cookie = await CookieOfAsync(client, "viewer");

        (await SendWithCookieAsync(client, HttpMethod.Get, "/flow/api/config", cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendWithCookieAsync(client, HttpMethod.Get, "/flow/api/traces", cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/flow/api/config")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.GetAsync("/flow/api/traces")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.GetAsync("/flow/api/stream")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.DeleteAsync("/flow/api/traces")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("/flow/")]
    [InlineData("/flow/history")]
    [InlineData("/flow/anything-the-client-router-handles")]
    public async Task WithTheExchangeOn_TheShellOfTheDashboardAnswersWithoutACredential(string path)
    {
        using var host = await StartAsync(new Setup());

        var response = await Client(host).GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
    }

    [Fact]
    public async Task WithTheExchangeOn_AnUnknownPathUnderTheApiIsNeverServedAsTheShell()
    {
        using var host = await StartAsync(new Setup());

        var response = await Client(host).GetAsync("/flow/api/nothing-here");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        (await response.Content.ReadAsStringAsync()).ShouldContain("There is no such route in the dashboard API. Check the path and the method.");
    }

    [Fact]
    public async Task TheCookie_ExpiresAtTheEndOfTheTokenWhenTheTokenEndsBeforeTheConfiguredLifetime()
    {
        using var host = await StartAsync(new Setup());
        var tokenEnds = DateTimeOffset.UtcNow.AddSeconds(90);

        var response = await ExchangeAsync(Client(host), $"admin:{tokenEnds.ToUnixTimeSeconds()}");

        var expires = ExpiresOf(SetCookieOf(response));
        expires.ShouldBeLessThanOrEqualTo(tokenEnds.AddSeconds(1));
        expires.ShouldBeGreaterThan(tokenEnds.AddSeconds(-2));
    }

    [Fact]
    public async Task TheCookie_ExpiresAtTheConfiguredLifetimeWhenTheTokenLastsLonger()
    {
        using var host = await StartAsync(new Setup(MaxLifetime: TimeSpan.FromMinutes(10)));

        var response = await ExchangeAsync(Client(host), "admin");

        var expires = ExpiresOf(SetCookieOf(response));
        expires.ShouldBeLessThanOrEqualTo(DateTimeOffset.UtcNow.AddMinutes(10).AddSeconds(2));
        expires.ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(9));
    }

    [Fact]
    public async Task TheCookie_StopsWorkingWhenItExpires_AndIsNeverRenewedWhileItWorks()
    {
        using var host = await StartAsync(new Setup(MaxLifetime: TimeSpan.FromSeconds(2)));
        var client = Client(host);
        var cookie = await CookieOfAsync(client, "admin");

        var whileValid = await SendWithCookieAsync(client, HttpMethod.Get, "/flow/api/config", cookie);
        await Task.Delay(TimeSpan.FromSeconds(3));
        var afterExpiry = await SendWithCookieAsync(client, HttpMethod.Get, "/flow/api/config", cookie);

        whileValid.StatusCode.ShouldBe(HttpStatusCode.OK);
        whileValid.Headers.Contains("Set-Cookie").ShouldBeFalse();
        afterExpiry.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TheCookie_DoesNotAuthenticateTheApiOfTheApp_AndTheDefaultSchemeStaysTheBearer()
    {
        using var host = await StartAsync(new Setup());
        var client = Client(host);
        var cookie = await CookieOfAsync(client, "admin");

        var withCookie = await SendWithCookieAsync(client, HttpMethod.Get, "/app/secret", cookie);
        using var withBearer = new HttpRequestMessage(HttpMethod.Get, "/app/secret");
        withBearer.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "admin");

        withCookie.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.SendAsync(withBearer)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var defaultScheme = await host.Services.GetRequiredService<IAuthenticationSchemeProvider>().GetDefaultAuthenticateSchemeAsync();
        defaultScheme!.Name.ShouldBe("Bearer");
    }

    [Fact]
    public async Task TheCookie_DoesNotAuthenticateTheMcpEndpoint()
    {
        using var host = await StartAsync(new Setup(WithMcp: true));
        var client = Client(host);
        var cookie = await CookieOfAsync(client, "admin");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/flow/mcp")
        {
            Content = new StringContent("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}""", System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Cookie", cookie);
        request.Headers.Add("Accept", "application/json, text/event-stream");
        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TheCookie_DoesNotAuthenticateTheMcpEndpointEvenWhenItSharesThePolicyOfTheDashboard()
    {
        using var host = await StartAsync(new Setup(WithMcp: true, McpSharesTheDashboardPolicy: true));
        var client = Client(host);
        var cookie = await CookieOfAsync(client, "admin");

        var response = await ListMcpToolsAsync(client, cookie: cookie);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TheBearerToken_StillOpensTheMcpEndpointWhenItSharesThePolicyOfTheDashboard()
    {
        using var host = await StartAsync(new Setup(WithMcp: true, McpSharesTheDashboardPolicy: true));

        var response = await ListMcpToolsAsync(Client(host), bearer: "admin");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TheCookieNextToABearerToken_StillOpensTheMcpEndpoint()
    {
        using var host = await StartAsync(new Setup(WithMcp: true, McpSharesTheDashboardPolicy: true));
        var client = Client(host);
        var cookie = await CookieOfAsync(client, "admin");

        var response = await ListMcpToolsAsync(client, cookie: cookie, bearer: "admin");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task<HttpResponseMessage> ListMcpToolsAsync(HttpClient client, string? cookie = null, string? bearer = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/flow/mcp")
        {
            Content = new StringContent("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}""", System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Accept", "application/json, text/event-stream");
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        if (bearer is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        return await client.SendAsync(request);
    }

    [Fact]
    public async Task APolicyThatDoesNotListTheCookieScheme_DoesNotAcceptIt()
    {
        using var host = await StartAsync(new Setup(PolicyListsTheCookie: false));
        var client = Client(host);
        var cookie = await CookieOfAsync(client, "admin");

        (await SendWithCookieAsync(client, HttpMethod.Get, "/flow/api/config", cookie)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("admin", HttpStatusCode.NoContent)]
    [InlineData("viewer", HttpStatusCode.Forbidden)]
    public async Task ADeleteWithTheCookieAndTheRightOrigin_IsAcceptedOrRefusedByTheWritePolicy(string token, HttpStatusCode expected)
    {
        using var host = await StartAsync(new Setup(WritePolicy: "CanWrite"));
        var client = Client(host);
        var cookie = await CookieOfAsync(client, token);

        var response = await SendWithCookieAsync(client, HttpMethod.Delete, "/flow/api/traces", cookie, origin: "http://localhost");

        response.StatusCode.ShouldBe(expected);
    }

    [Fact]
    public async Task ADeleteWithTheCookieAndAnOriginFromAnotherSite_IsRefusedBeforeTheWritePolicy()
    {
        using var host = await StartAsync(new Setup(WritePolicy: "CanWrite"));
        var client = Client(host);
        var cookie = await CookieOfAsync(client, "admin");

        var response = await SendWithCookieAsync(client, HttpMethod.Delete, "/flow/api/traces", cookie, origin: "https://evil.example");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UnderAPathBase_TheCookiePathIncludesItAndStaysSecureOverPlainHttp()
    {
        using var host = await StartAsync(new Setup(PathBase: "/behind-proxy"));

        var response = await ExchangeAsync(Client(host), "admin", pathBase: "/behind-proxy");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var setCookie = SetCookieOf(response).ToLowerInvariant();
        setCookie.ShouldContain("path=/behind-proxy/flow;");
        setCookie.ShouldContain("secure");
    }

    [Fact]
    public async Task AProxyThatSaysHttpsButIsNotTrusted_StillGetsASecureCookie()
    {
        using var host = await StartAsync(new Setup());
        using var request = new HttpRequestMessage(HttpMethod.Post, "/flow/api/session");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "admin");
        request.Headers.Add("X-Forwarded-Proto", "http");

        var response = await Client(host).SendAsync(request);

        SetCookieOf(response).ToLowerInvariant().ShouldContain("secure");
    }

    [Fact]
    public async Task ACookieFromOneInstance_IsRefusedByAnotherThatDoesNotShareTheKeys_AndAcceptedByOneThatDoes()
    {
        var keys = Directory.CreateTempSubdirectory("netapiflow-keys-");
        try
        {
            void Shared(IServiceCollection services) => services.AddDataProtection().SetApplicationName("netapiflow-test").PersistKeysToFileSystem(keys);
            using var first = await StartAsync(new Setup(Services: Shared));
            using var second = await StartAsync(new Setup(Services: Shared));
            using var stranger = await StartAsync(new Setup());
            var cookie = await CookieOfAsync(Client(first), "admin");

            (await SendWithCookieAsync(Client(second), HttpMethod.Get, "/flow/api/config", cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
            (await SendWithCookieAsync(Client(stranger), HttpMethod.Get, "/flow/api/config", cookie)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }
        finally
        {
            keys.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task ALifetimeOfZero_StopsTheAppWhenItStartsAndSaysWhatIsWrong()
    {
        using var host = Host.CreateDefaultBuilder()
            .ConfigureServices(services => services
                .AddAuthentication("Bearer")
                .AddScheme<AuthenticationSchemeOptions, FakeBearerHandler>("Bearer", _ => { })
                .AddNetApiFlowDashboardCookie(options => options.MaxLifetime = TimeSpan.Zero))
            .Build();

        var failure = await Should.ThrowAsync<OptionsValidationException>(() => host.StartAsync());

        failure.Message.ShouldContain("MaxLifetime of the dashboard cookie must be greater than zero (was 00:00:00).");
    }

    [Fact]
    public async Task CallingTheRegistrationTwice_RegistersTheSchemeOnce()
    {
        using var host = await StartAsync(new Setup(Services: services => services.AddAuthentication().AddNetApiFlowDashboardCookie()));

        var schemes = await host.Services.GetRequiredService<IAuthenticationSchemeProvider>().GetAllSchemesAsync();

        schemes.Count(scheme => scheme.Name == Cookie).ShouldBe(1);
    }

    [Fact]
    public async Task TheExchangeRoute_IsLeftOutOfTheOpenApiDocumentOfTheApp()
    {
        using var host = await StartAsync(new Setup());

        var route = host.Services.GetRequiredService<IEnumerable<EndpointDataSource>>()
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(endpoint => endpoint.RoutePattern.RawText == "/flow/api/session");

        route.Metadata.GetMetadata<IExcludeFromDescriptionMetadata>().ShouldNotBeNull().ExcludeFromDescription.ShouldBeTrue();
        route.Metadata.GetMetadata<DashboardExchangeRoute>().ShouldNotBeNull();
    }

    [Fact]
    public async Task WithTheExchangeOn_TheOnlyWritingRouteWithoutTheWritePolicyIsTheExchangeItself()
    {
        using var host = await StartAsync(new Setup(WritePolicy: "CanWrite"));

        var writingRoutesWithoutThePolicy = host.Services.GetRequiredService<IEnumerable<EndpointDataSource>>()
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText?.StartsWith("/flow/api", StringComparison.Ordinal) == true)
            .Where(endpoint => (endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? []).Any(method => method is not ("GET" or "HEAD" or "OPTIONS")))
            .Where(endpoint => endpoint.Metadata.GetMetadata<DashboardWriteRoute>() is null)
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .ToList();

        writingRoutesWithoutThePolicy.ShouldBe(["/flow/api/session"]);
    }

    private static DateTimeOffset ExpiresOf(string setCookie)
    {
        var expires = setCookie.Split(';').Select(part => part.Trim()).Single(part => part.StartsWith("expires=", StringComparison.OrdinalIgnoreCase));
        return DateTimeOffset.Parse(expires["expires=".Length..], System.Globalization.CultureInfo.InvariantCulture);
    }
}
