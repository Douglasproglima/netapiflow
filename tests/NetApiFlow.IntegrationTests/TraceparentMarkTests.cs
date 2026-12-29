using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class TraceparentMarkTests
{
    private const string MarkRoute = "/mark";
    private const string ServerSourceRoute = "/server-source";

    [Theory]
    [InlineData(null, false)]
    [InlineData("00", false)]
    [InlineData("01", true)]
    public async Task TracedRequest_WithoutOpenTelemetry_CallsOutWithTheMarkThatCameIn(string? incomingMark, bool expectedRecorded)
    {
        await using var app = await PathBaseApp.StartAsync(new PathBaseSetup
        {
            Environment = "Production",
            Map = endpoints => endpoints.MapGet(MarkRoute, () =>
            {
                using var step = Flow.Step("OrderRepository", "Find");
                return Activity.Current?.Recorded.ToString() ?? "no activity";
            }),
        });
        using var request = new HttpRequestMessage(HttpMethod.Get, MarkRoute);
        if (incomingMark is not null)
        {
            request.Headers.Add("traceparent", $"00-{ActivityTraceId.CreateRandom().ToHexString()}-{ActivitySpanId.CreateRandom().ToHexString()}-{incomingMark}");
        }

        using var response = await app.Client.SendAsync(request);

        response.Headers.Contains(PathBaseApp.TraceIdHeader).ShouldBeTrue();
        (await response.Content.ReadAsStringAsync()).ShouldBe(expectedRecorded.ToString());
    }

    [Fact]
    public async Task Request_WithEveryExternalSource_LeavesTheServerActivityToTheConstructorOfAspNetCore()
    {
        await using var app = await PathBaseApp.StartAsync(new PathBaseSetup
        {
            Configure = options => options.ExternalSources = ExternalActivitySource.HttpClient | ExternalActivitySource.Npgsql | ExternalActivitySource.SqlClient,
            Map = endpoints => endpoints.MapGet(ServerSourceRoute, (HttpContext context) =>
                context.Features.Get<IHttpActivityFeature>()?.Activity is { } server ? $"[{server.Source.Name}]" : "no server activity"),
        });

        (await app.Client.GetStringAsync(ServerSourceRoute)).ShouldBe("[]");
    }
}
