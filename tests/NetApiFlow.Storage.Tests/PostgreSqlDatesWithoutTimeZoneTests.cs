using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using NetApiFlow.Dashboard;
using NetApiFlow.Dashboard.Endpoints;
using NetApiFlow.Mcp;
using NetApiFlow.Mcp.Endpoints;
using NetApiFlow.Storage.PostgreSql;
using Shouldly;

namespace NetApiFlow.Storage.Tests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class PostgreSqlDatesWithoutTimeZoneTests(PostgreSqlContainerFixture fixture) : IAsyncLifetime, IDisposable
{
    private const string Route = "/api/orders/{id:int}";

    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddNetApiFlow();
        builder.Services.AddNetApiFlowPostgreSqlStorage(fixture.ConnectionString, options => options.TablePrefix = $"d{Guid.NewGuid():N}_");
        builder.Services.AddNetApiFlowDashboard();
        builder.Services.AddNetApiFlowMcp();

        _app = builder.Build();
        _app.MapNetApiFlowDashboard();
        _app.MapNetApiFlowMcp();
        await _app.StartAsync();

        var address = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        _client = new HttpClient { BaseAddress = new Uri(address) };

        await _app.Services.GetRequiredService<ITraceStore>().SaveAsync(
            SchemaScriptTestData.Trace("dated-1", Route),
            [SchemaScriptTestData.Span("dated-1", "span-1")],
            CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
    }

    public void Dispose() => _client.Dispose();

    [Theory]
    [InlineData("traces")]
    [InlineData("metrics")]
    [InlineData("metrics/components")]
    [InlineData("metrics/routes")]
    [InlineData("architecture")]
    public async Task ADateWithoutATimeZone_IsReadAsUtc(string endpoint)
    {
        var day = SchemaScriptTestData.Trace("dated-1", Route).StartedAt.Date;
        var route = endpoint == "architecture" ? "&route=" + Uri.EscapeDataString(Route) + "&method=GET" : string.Empty;

        foreach (var from in new[] { Format(day, "yyyy-MM-dd"), Format(day, "yyyy-MM-ddTHH:mm:ss") })
        {
            using var response = await _client.GetAsync($"/flow/api/{endpoint}?from={from}&to={Format(day.AddDays(2), "yyyy-MM-dd")}{route}");

            response.StatusCode.ShouldBe(HttpStatusCode.OK, from);
        }
    }

    [Theory]
    [InlineData(-1, "Z", true)]
    [InlineData(-1, "", true)]
    [InlineData(-1, "-03:00", true)]
    [InlineData(1, "", false)]
    [InlineData(1, "-03:00", false)]
    public async Task TheMcpComponentStats_ReadTheDateInItsTimeZone_AndAsUtcWithoutOne(int hoursFromTheTrace, string zone, bool found)
    {
        var instant = SchemaScriptTestData.Trace("dated-1", Route).StartedAt.AddHours(hoursFromTheTrace);
        var written = zone == "-03:00" ? instant.AddHours(-3) : instant;
        await using var mcp = await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions { Endpoint = new Uri(_client.BaseAddress!, "/flow/mcp") }));

        var result = await mcp.CallToolAsync("get_component_stats", new Dictionary<string, object?> { ["from"] = Format(written, "yyyy-MM-ddTHH:mm:ss") + zone });

        var text = string.Concat(result.Content.OfType<TextContentBlock>().Select(block => block.Text));
        (result.IsError ?? false).ShouldBeFalse(text);
        text.Contains("\"executionCount\"", StringComparison.Ordinal).ShouldBe(found, text);
    }

    private static string Format(DateTime value, string format) => value.ToString(format, CultureInfo.InvariantCulture);
}
