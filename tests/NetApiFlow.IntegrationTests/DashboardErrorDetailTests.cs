using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetApiFlow.Dashboard;
using NetApiFlow.Dashboard.Endpoints;
using NetApiFlow.Dashboard.Sse;
using NetApiFlow.Domain;
using NetApiFlow.Storage;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class DashboardErrorDetailTests
{
    private sealed class AdmitEveryone : IFlowAccessFilter
    {
        public ValueTask<bool> AuthorizeAsync(HttpContext context) => ValueTask.FromResult(true);
    }

    private static async Task<IHost> StartInProductionAsync(Action<NetApiFlowOptions>? configure = null) =>
        await Host.CreateDefaultBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.UseEnvironment(Environments.Production);
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddNetApiFlow(configure);
                    services.AddNetApiFlowDashboard();
                    services.AddSingleton<IFlowAccessFilter, AdmitEveryone>();
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapNetApiFlowDashboard());
                });
            })
            .StartAsync();

    private static async Task<(HttpStatusCode Status, string? MediaType, string? Detail, string Body)> SendAsync(
        IHost host, HttpMethod method, string path, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, path) { Content = content };
        using var response = await host.GetTestServer().CreateClient().SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        string? detail = null;
        if (response.Content.Headers.ContentType?.MediaType == "application/problem+json")
        {
            using var document = JsonDocument.Parse(body);
            detail = document.RootElement.TryGetProperty("detail", out var value) ? value.GetString() : null;
        }

        return (response.StatusCode, response.Content.Headers.ContentType?.MediaType, detail, body);
    }

    public static TheoryData<string, string> TheGetsThatFail() => new()
    {
        { "/flow/api/traces?page=0", "page must be 1 or greater (was 0)." },
        { "/flow/api/traces?page=-3", "page must be 1 or greater (was -3)." },
        { "/flow/api/traces?pageSize=0", "pageSize must be between 1 and 200 (was 0)." },
        { "/flow/api/traces?pageSize=201", "pageSize must be between 1 and 200 (was 201)." },
        { "/flow/api/traces?status=banana", "'banana' is not a valid status. status must be one of: Running, Success, Error, Cancelled, Timeout." },
        { "/flow/api/traces?status=99", "'99' is not a valid status. status must be one of: Running, Success, Error, Cancelled, Timeout." },
        { "/flow/api/traces?status=1", "'1' is not a valid status. status must be one of: Running, Success, Error, Cancelled, Timeout." },
        { "/flow/api/traces?status=Success,Error", "'Success,Error' is not a valid status. status must be one of: Running, Success, Error, Cancelled, Timeout." },
        { "/flow/api/traces?status=", "'' is not a valid status. status must be one of: Running, Success, Error, Cancelled, Timeout." },
        { "/flow/api/traces?from=notadate", "'notadate' is not a valid from. from must be an ISO 8601 date and time, for example 2026-12-19T10:00:00Z." },
        { "/flow/api/traces?to=", "'' is not a valid to. to must be an ISO 8601 date and time, for example 2026-12-19T10:00:00Z." },
        { "/flow/api/traces?minDurationMicros=abc", "'abc' is not a valid minDurationMicros. minDurationMicros must be a whole number." },
        { "/flow/api/traces?page=abc", "'abc' is not a valid page. page must be a whole number." },
        { "/flow/api/traces?pageSize=abc", "'abc' is not a valid pageSize. pageSize must be a whole number." },
        { "/flow/api/traces?sort=bad", "'bad' is not a valid sort field." },
        { "/flow/api/traces?order=bad", "'bad' is not a valid sort order." },
        { "/flow/api/metrics?from=x", "'x' is not a valid from." },
        { "/flow/api/metrics/components?to=x", "'x' is not a valid to." },
        { "/flow/api/metrics/routes?from=x", "'x' is not a valid from." },
        { "/flow/api/blueprint", "method and route are required. For example: ?method=GET&route=/api/orders/{id}." },
        { "/flow/api/blueprint?method=GET&route=/x&before=bad", "before must be an ISO 8601 date and time, for example 2026-12-19T10:00:00Z." },
        { "/flow/api/architecture", "method and route are required. For example: ?method=GET&route=/api/orders/{id}." },
        { "/flow/api/architecture?method=GET&route=/x&from=x", "'x' is not a valid from." },
        { "/flow/api/deploys", "from and to are required, as ISO 8601 dates and times. For example: ?from=2026-12-01T00:00:00Z&to=2026-12-31T00:00:00Z." },
        { "/flow/api/deploys?from=x&to=y", "'x' is not a valid from." },
    };

    [Theory]
    [MemberData(nameof(TheGetsThatFail))]
    public async Task InProduction_AWrongQuery_AnswersA400ThatSaysWhatIsWrong(string path, string expectedDetail)
    {
        using var host = await StartInProductionAsync();

        var (status, mediaType, detail, body) = await SendAsync(host, HttpMethod.Get, path);

        status.ShouldBe(HttpStatusCode.BadRequest);
        mediaType.ShouldBe("application/problem+json");
        detail.ShouldNotBeNull().ShouldStartWith(expectedDetail);
        body.ShouldNotContain("at Microsoft.AspNetCore");
    }

    [Theory]
    [InlineData("/flow/api/traces?status=success")]
    [InlineData("/flow/api/traces?status=CANCELLED")]
    [InlineData("/flow/api/traces?from=2026-12-19T10:00:00Z&to=2026-12-20T10:00:00Z&minDurationMicros=5&page=2&pageSize=10")]
    [InlineData("/flow/api/metrics?from=2026-12-19T10:00:00Z")]
    [InlineData("/flow/api/deploys?from=2026-12-01T00:00:00Z&to=2026-12-31T00:00:00Z")]
    public async Task InProduction_ARightQuery_StillAnswers200(string path)
    {
        using var host = await StartInProductionAsync();

        var (status, _, _, _) = await SendAsync(host, HttpMethod.Get, path);

        status.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AListOfStatuses_IsRefusedAndNeverReadAsTheSumOfTheirNumbers()
    {
        using var host = await StartInProductionAsync();
        var store = host.Services.GetRequiredService<InMemoryTraceStore>();
        await store.SaveAsync(TraceWith("cancelled-one", FlowStatus.Cancelled), [], CancellationToken.None);
        await store.SaveAsync(TraceWith("success-one", FlowStatus.Success), [], CancellationToken.None);

        var (status, _, detail, body) = await SendAsync(host, HttpMethod.Get, "/flow/api/traces?status=Success,Error");

        status.ShouldBe(HttpStatusCode.BadRequest);
        detail.ShouldNotBeNull().ShouldContain("one of: Running, Success, Error, Cancelled, Timeout");
        body.ShouldNotContain("cancelled-one");
    }

    private static FlowTrace TraceWith(string traceId, FlowStatus status) => new()
    {
        TraceId = traceId,
        Method = "GET",
        RouteTemplate = "/api/orders",
        HttpStatus = 200,
        Status = status,
        StartedAt = DateTime.UtcNow,
        EndedAt = DateTime.UtcNow,
        DurationMicros = 1_000,
        SpanCount = 0,
        Truncated = false,
        Tags = new Dictionary<string, string>(),
    };

    [Fact]
    public async Task ATraceThatDoesNotExist_AnswersA404ThatNamesIt()
    {
        using var host = await StartInProductionAsync();

        var (status, mediaType, detail, _) = await SendAsync(host, HttpMethod.Get, "/flow/api/traces/missing-trace");

        status.ShouldBe(HttpStatusCode.NotFound);
        mediaType.ShouldBe("application/problem+json");
        detail.ShouldBe("There is no trace with id 'missing-trace'. It may have been removed by the retention, or never recorded.");
    }

    [Fact]
    public async Task ASpanOfATraceThatDoesNotExist_AnswersTheSameAsATraceThatDoesNotExist()
    {
        using var host = await StartInProductionAsync();

        var (status, _, detail, _) = await SendAsync(host, HttpMethod.Get, "/flow/api/traces/missing-trace/spans/s1");

        status.ShouldBe(HttpStatusCode.NotFound);
        detail.ShouldNotBeNull().ShouldStartWith("There is no trace with id 'missing-trace'.");
    }

    [Fact]
    public async Task ASpanThatDoesNotExistInATraceThatDoes_SaysItIsTheSpanThatIsMissing()
    {
        using var host = await StartInProductionAsync();
        var store = host.Services.GetRequiredService<InMemoryTraceStore>();
        var trace = new FlowTrace
        {
            TraceId = "known-trace",
            Method = "GET",
            RouteTemplate = "/api/orders",
            HttpStatus = 200,
            Status = FlowStatus.Success,
            StartedAt = DateTime.UtcNow,
            EndedAt = DateTime.UtcNow,
            DurationMicros = 1_000,
            SpanCount = 0,
            Truncated = false,
            Tags = new Dictionary<string, string>(),
        };
        await store.SaveAsync(trace, [], CancellationToken.None);

        var (status, _, detail, _) = await SendAsync(host, HttpMethod.Get, "/flow/api/traces/known-trace/spans/s1");

        status.ShouldBe(HttpStatusCode.NotFound);
        detail.ShouldBe("The trace 'known-trace' has no span 's1'.");
    }

    [Theory]
    [InlineData("/flow/api/nothing-here")]
    [InlineData("/flow/api/traces/live/extra")]
    [InlineData("/flow/api")]
    [InlineData("/flow/API/Nothing")]
    public async Task APathUnderTheApiThatDoesNotExist_AnswersA404InsteadOfTheIndexPage(string path)
    {
        using var host = await StartInProductionAsync();

        var (status, mediaType, detail, body) = await SendAsync(host, HttpMethod.Get, path);

        status.ShouldBe(HttpStatusCode.NotFound);
        mediaType.ShouldBe("application/problem+json");
        detail.ShouldNotBeNull().ShouldContain("no such route");
        body.ShouldNotContain("<html");
    }

    [Fact]
    public async Task TheIndexPageAndAScreenPath_StillAnswerTheDashboard()
    {
        using var host = await StartInProductionAsync();

        var (rootStatus, rootType, _, _) = await SendAsync(host, HttpMethod.Get, "/flow/");
        var (screenStatus, screenType, _, _) = await SendAsync(host, HttpMethod.Get, "/flow/history");

        rootStatus.ShouldBe(HttpStatusCode.OK);
        rootType.ShouldBe("text/html");
        screenStatus.ShouldBe(HttpStatusCode.OK);
        screenType.ShouldBe("text/html");
    }

    [Fact]
    public async Task APostThatIsNotJson_AnswersA415WithTheWayToFixIt()
    {
        using var host = await StartInProductionAsync();

        var (status, mediaType, detail, _) = await SendAsync(
            host, HttpMethod.Post, "/flow/api/deploys", new StringContent("v1", Encoding.UTF8, "text/plain"));

        status.ShouldBe(HttpStatusCode.UnsupportedMediaType);
        mediaType.ShouldBe("application/problem+json");
        detail.ShouldBe("Send the body as JSON, with Content-Type: application/json, for example {\"label\":\"v1.2.3\"}.");
    }

    [Theory]
    [InlineData("{bad", "The body is not valid JSON. Send an object such as {\"label\":\"v1.2.3\"}.")]
    [InlineData("", "The body is not valid JSON. Send an object such as {\"label\":\"v1.2.3\"}.")]
    [InlineData("{}", "label is required and must not be blank. Send an object such as {\"label\":\"v1.2.3\"}.")]
    [InlineData("{\"label\":\"   \"}", "label is required and must not be blank. Send an object such as {\"label\":\"v1.2.3\"}.")]
    public async Task APostWithABadBody_SaysWhichPartIsWrong(string body, string expectedDetail)
    {
        using var host = await StartInProductionAsync();

        var (status, mediaType, detail, _) = await SendAsync(
            host, HttpMethod.Post, "/flow/api/deploys", new StringContent(body, Encoding.UTF8, "application/json"));

        status.ShouldBe(HttpStatusCode.BadRequest);
        mediaType.ShouldBe("application/problem+json");
        detail.ShouldBe(expectedDetail);
    }

    [Fact]
    public async Task TheStreamClientOverTheLimit_AnswersA503ThatNamesTheLimitAndHowManyAreConnected()
    {
        using var host = await StartInProductionAsync(options => options.Limits.MaxSseClients = 1);
        using var firstClient = host.Services.GetRequiredService<SseBroadcaster>().TrySubscribe(lastEventId: null).ShouldNotBeNull();

        var (status, mediaType, detail, _) = await SendAsync(host, HttpMethod.Get, "/flow/api/stream");

        status.ShouldBe(HttpStatusCode.ServiceUnavailable);
        mediaType.ShouldBe("application/problem+json");
        detail.ShouldBe("The dashboard already has 1 clients connected, which is the limit set by Limits.MaxSseClients. Close another tab and try again.");
    }
}
