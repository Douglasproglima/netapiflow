using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetApiFlow.Dashboard;
using NetApiFlow.Dashboard.Endpoints;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class DashboardWritePolicyTests
{
    private const string WritePolicy = "CanChangeTheDashboard";
    private const string WriterHeader = "X-Test-Writer";

    private sealed class AdmitEveryone : IFlowAccessFilter
    {
        public ValueTask<bool> AuthorizeAsync(HttpContext context) => ValueTask.FromResult(true);
    }

    private sealed class LetEveryoneReadAndNobodyWrite : IFlowAccessFilter
    {
        public ValueTask<bool> AuthorizeAsync(HttpContext context) => ValueTask.FromResult(true);

        public ValueTask<bool> AuthorizeWriteAsync(HttpContext context) => ValueTask.FromResult(false);
    }

    private sealed class WriteCheckThatThrows : IFlowAccessFilter
    {
        public ValueTask<bool> AuthorizeAsync(HttpContext context) => ValueTask.FromResult(true);

        public ValueTask<bool> AuthorizeWriteAsync(HttpContext context) => throw new HttpRequestException("The permission service is down.");
    }

    private static async Task<IHost> StartAsync(
        string? writePolicy,
        bool withAuthorization = true,
        Action<IServiceCollection>? configureServices = null,
        List<(LogLevel Level, string Message)>? logs = null) =>
        await Host.CreateDefaultBuilder()
            .ConfigureLogging(builder =>
            {
                if (logs is not null)
                {
                    builder.AddProvider(new ListLoggerProvider(logs));
                }
            })
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.UseEnvironment(Environments.Development);
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddNetApiFlow(options => options.DashboardWritePolicy = writePolicy);
                    services.AddNetApiFlowDashboard();
                    if (withAuthorization)
                    {
                        services.AddAuthorization(options =>
                            options.AddPolicy(WritePolicy, policy => policy.RequireClaim("writer", "yes")));
                    }

                    configureServices?.Invoke(services);
                });
                webBuilder.Configure(app =>
                {
                    app.Use(async (context, next) =>
                    {
                        if (context.Request.Headers.ContainsKey(WriterHeader))
                        {
                            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("writer", "yes")], "test"));
                        }

                        await next();
                    });
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapNetApiFlowDashboardApi());
                });
            })
            .StartAsync();

    private static HttpClient Client(IHost host, bool asWriter)
    {
        var client = host.GetTestServer().CreateClient();
        if (asWriter)
        {
            client.DefaultRequestHeaders.Add(WriterHeader, "1");
        }

        return client;
    }

    private static Task<HttpResponseMessage> ClearTracesAsync(HttpClient client) => client.DeleteAsync("/flow/api/traces");

    private static Task<HttpResponseMessage> MarkDeployAsync(HttpClient client) =>
        client.PostAsJsonAsync("/flow/api/deploys", new { label = "v1" });

    private static async Task<bool> WriteAllowedAsync(HttpClient client)
    {
        using var document = JsonDocument.Parse(await client.GetStringAsync("/flow/api/config"));
        return document.RootElement.GetProperty("writeAllowed").GetBoolean();
    }

    [Fact]
    public async Task WithAWritePolicy_AUserThatFailsIt_GetsA403WithAProblemOnBothWritingRoutes()
    {
        using var host = await StartAsync(WritePolicy);
        var client = Client(host, asWriter: false);

        var clear = await ClearTracesAsync(client);
        var deploy = await MarkDeployAsync(client);

        foreach (var response in new[] { clear, deploy })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
            using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            problem.RootElement.GetProperty("status").GetInt32().ShouldBe(403);
            problem.RootElement.GetProperty("detail").GetString()!.ShouldContain("read only");
        }
    }

    [Fact]
    public async Task WithAWritePolicy_AUserThatFailsIt_StillReadsAndSeesWriteAllowedFalse()
    {
        using var host = await StartAsync(WritePolicy);
        var client = Client(host, asWriter: false);

        (await client.GetAsync("/flow/api/traces")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await WriteAllowedAsync(client)).ShouldBeFalse();
    }

    [Fact]
    public async Task WithAWritePolicy_AUserThatPassesIt_WritesAndSeesWriteAllowedTrue()
    {
        using var host = await StartAsync(WritePolicy);
        var client = Client(host, asWriter: true);

        (await ClearTracesAsync(client)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await MarkDeployAsync(client)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await WriteAllowedAsync(client)).ShouldBeTrue();
    }

    [Fact]
    public async Task WithoutAWritePolicy_EveryoneWritesLikeBefore()
    {
        using var host = await StartAsync(writePolicy: null);
        var client = Client(host, asWriter: false);

        (await ClearTracesAsync(client)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await MarkDeployAsync(client)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await WriteAllowedAsync(client)).ShouldBeTrue();
    }

    [Fact]
    public async Task WithAnAccessFilterRegistered_TheFilterDecidesAloneAndThePolicyIsNotRead()
    {
        using var host = await StartAsync(WritePolicy, configureServices: services => services.AddSingleton<IFlowAccessFilter, AdmitEveryone>());
        var client = Client(host, asWriter: false);

        (await ClearTracesAsync(client)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await WriteAllowedAsync(client)).ShouldBeTrue();
    }

    [Fact]
    public async Task WithAnAccessFilterThatLetsOnlyRead_TheWritingRoutesAnswer403AndWriteAllowedIsFalse()
    {
        using var host = await StartAsync(writePolicy: null, configureServices: services => services.AddSingleton<IFlowAccessFilter, LetEveryoneReadAndNobodyWrite>());
        var client = Client(host, asWriter: true);

        (await client.GetAsync("/flow/api/traces")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ClearTracesAsync(client)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await MarkDeployAsync(client)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await WriteAllowedAsync(client)).ShouldBeFalse();
    }

    [Fact]
    public async Task WithAnAccessFilterWhoseWriteCheckThrows_TheConfigStillAnswersAndTheWritingRoutesAnswer403()
    {
        var logs = new List<(LogLevel Level, string Message)>();
        using var host = await StartAsync(writePolicy: null, configureServices: services => services.AddSingleton<IFlowAccessFilter, WriteCheckThatThrows>(), logs: logs);
        var client = Client(host, asWriter: true);

        (await WriteAllowedAsync(client)).ShouldBeFalse();
        (await ClearTracesAsync(client)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await MarkDeployAsync(client)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        logs.ShouldContain(line => line.Level == LogLevel.Warning && line.Message.Contains(nameof(WriteCheckThatThrows)));
    }

    [Fact]
    public async Task WithAPolicyThatTheApplicationNeverRegistered_TheWritingRoutesAnswer403InsteadOfOpening()
    {
        var logs = new List<(LogLevel Level, string Message)>();
        using var host = await StartAsync("ANameNobodyDeclared", logs: logs);
        var client = Client(host, asWriter: true);

        (await ClearTracesAsync(client)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await WriteAllowedAsync(client)).ShouldBeFalse();

        var warning = logs.First(line => line.Level == LogLevel.Warning && line.Message.Contains("ANameNobodyDeclared"));
        warning.Message.ShouldContain("Declare the policy with AddAuthorization or fix the name");
    }

    [Fact]
    public async Task WithAPolicyAndNoAuthorizationServices_TheWritingRoutesAnswer403InsteadOfOpening()
    {
        var logs = new List<(LogLevel Level, string Message)>();
        using var host = await StartAsync(WritePolicy, withAuthorization: false, logs: logs);
        var client = Client(host, asWriter: true);

        (await MarkDeployAsync(client)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        logs.ShouldContain(line => line.Level == LogLevel.Warning && line.Message.Contains(WritePolicy));
    }

    [Fact]
    public async Task WithADeclaredPolicy_NothingIsWarnedAbout()
    {
        var logs = new List<(LogLevel Level, string Message)>();
        using var host = await StartAsync(WritePolicy, logs: logs);
        var client = Client(host, asWriter: false);

        await ClearTracesAsync(client);

        logs.ShouldNotContain(line => line.Level >= LogLevel.Warning && line.Message.Contains("DashboardWritePolicy"));
    }

    [Fact]
    public async Task TheKeyOfTheConfigurationSetsTheWritePolicy()
    {
        using var host = await Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["NetApiFlow:DashboardWritePolicy"] = WritePolicy,
            }))
            .ConfigureServices(services => services.AddNetApiFlow())
            .StartAsync();

        host.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<NetApiFlowOptions>>().Value.DashboardWritePolicy.ShouldBe(WritePolicy);
    }

    [Fact]
    public async Task EveryRouteOfTheDashboardThatWritesEvaluatesTheWritePolicy()
    {
        var routesThatMayWriteWithoutIt = new HashSet<string>();
        using var host = await StartAsync(WritePolicy);

        var writingRoutes = host.Services.GetRequiredService<IEnumerable<EndpointDataSource>>()
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText?.StartsWith("/flow/api", StringComparison.Ordinal) == true)
            .Select(endpoint => (Route: endpoint, Methods: endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? []))
            .Where(route => route.Methods.Any(method => method is not ("GET" or "HEAD" or "OPTIONS")))
            .ToList();

        writingRoutes.Count.ShouldBe(2);
        writingRoutes
            .Where(route => !routesThatMayWriteWithoutIt.Contains(route.Route.RoutePattern.RawText!))
            .Where(route => route.Route.Metadata.GetMetadata<DashboardWriteRoute>() is null)
            .Select(route => $"{string.Join(",", route.Methods)} {route.Route.RoutePattern.RawText}")
            .ShouldBeEmpty("A route of the dashboard that writes must evaluate DashboardWritePolicy, or the read only role does not hold.");
    }

    private sealed class ListLoggerProvider(List<(LogLevel Level, string Message)> lines) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new ListLogger(lines);

        public void Dispose()
        {
        }

        private sealed class ListLogger(List<(LogLevel Level, string Message)> lines) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                lines.Add((logLevel, formatter(state, exception)));
        }
    }
}
