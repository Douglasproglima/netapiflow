using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using NetApiFlow.Dashboard;
using NetApiFlow.Dashboard.Endpoints;
using NetApiFlow.EntityFrameworkCore;
using NetApiFlow.Mcp;
using NetApiFlow.Mcp.Endpoints;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class SqlStatementSurfaceTests
{
    private const string TraceIdHeader = "X-NetApiFlow-TraceId";

    [Fact]
    public async Task Rest_TraceAndSpanOfAnEfCoreCommand_ShowTheStatementOnlyAsTheSqlTag()
    {
        await using var app = await SqlApp.StartAsync();
        var traceId = await app.RunOneQueryAsync();
        await app.WaitForStoredTraceAsync(traceId);

        var trace = await app.Client.GetFromJsonAsync<JsonElement>($"/flow/api/traces/{traceId}");
        var databaseSpan = DatabaseSpanOf(trace.GetProperty("spans"));
        var spanId = databaseSpan.GetProperty("spanId").GetString();
        var detail = await app.Client.GetFromJsonAsync<JsonElement>($"/flow/api/traces/{traceId}/spans/{spanId}");

        AssertOnlyTheSqlTag(databaseSpan);
        AssertOnlyTheSqlTag(detail.GetProperty("span"));
    }

    [Fact]
    public async Task Stream_SpanCompletedOfAnEfCoreCommand_ShowsTheStatementOnlyAsTheSqlTag()
    {
        await using var app = await SqlApp.StartAsync();
        using var response = await app.Client.GetAsync("/flow/api/stream", HttpCompletionOption.ResponseHeadersRead);
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync());
        await ReadUntilAsync(reader, _ => true);

        await app.RunOneQueryAsync();
        var completed = await ReadUntilAsync(reader, data =>
            data.TryGetProperty("span", out var span)
            && span.GetProperty("type").GetString() == "Database"
            && span.GetProperty("tags").EnumerateObject().Any());

        AssertOnlyTheSqlTag(completed.GetProperty("span"));
    }

    [Fact]
    public async Task Mcp_GetTraceOfAnEfCoreCommand_ShowsTheStatementOnlyAsTheSqlTag()
    {
        await using var app = await SqlApp.StartAsync();
        var traceId = await app.RunOneQueryAsync();
        await app.WaitForStoredTraceAsync(traceId);
        await using var client = await McpClient.CreateAsync(
            new HttpClientTransport(
                new HttpClientTransportOptions { Endpoint = new Uri(app.Client.BaseAddress!, "/flow/mcp") }),
            cancellationToken: CancellationToken.None);

        var result = await client.CallToolAsync(
            "get_trace",
            new Dictionary<string, object?> { ["traceId"] = traceId },
            cancellationToken: CancellationToken.None);

        var text = result.Content.OfType<TextContentBlock>().Single().Text;
        using var payload = JsonDocument.Parse(text);
        AssertOnlyTheSqlTag(DatabaseSpanOf(payload.RootElement.GetProperty("trace").GetProperty("spans")));
    }

    private static JsonElement DatabaseSpanOf(JsonElement spans) =>
        spans.EnumerateArray().Single(span => span.GetProperty("type").GetString() == "Database");

    private static void AssertOnlyTheSqlTag(JsonElement span)
    {
        var tags = span.GetProperty("tags");
        tags.EnumerateObject().Select(tag => tag.Name).ShouldBe(["sql"]);
        tags.GetProperty("sql").GetString().ShouldNotBeNull().ShouldContain("FROM \"Orders\"");
    }

    private static async Task<JsonElement> ReadUntilAsync(StreamReader reader, Func<JsonElement, bool> matches)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (await reader.ReadLineAsync(timeout.Token) is { } line)
        {
            if (!line.StartsWith("data: ", StringComparison.Ordinal))
            {
                continue;
            }

            using var document = JsonDocument.Parse(line["data: ".Length..]);
            if (matches(document.RootElement))
            {
                return document.RootElement.Clone();
            }
        }

        throw new InvalidOperationException("The stream ended before the expected event.");
    }

    private sealed class SqlApp : IAsyncDisposable
    {
        private readonly IHost _host;
        private readonly SqliteConnection _connection;

        private SqlApp(IHost host, SqliteConnection connection, HttpClient client)
        {
            _host = host;
            _connection = connection;
            Client = client;
        }

        public HttpClient Client { get; }

        public static async Task<SqlApp> StartAsync()
        {
            var connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();
            var host = await Host.CreateDefaultBuilder()
                .ConfigureWebHost(webBuilder =>
                {
                    webBuilder.UseKestrel();
                    webBuilder.UseUrls("http://127.0.0.1:0");
                    webBuilder.UseEnvironment(Environments.Development);
                    webBuilder.ConfigureServices(services =>
                    {
                        services.AddRouting();
                        services.AddNetApiFlow(options =>
                        {
                            options.CaptureSqlText = true;
                            options.EmitTraceIdHeader = true;
                        });
                        services.AddNetApiFlowDashboard();
                        services.AddNetApiFlowMcp();
                        services.AddNetApiFlowEntityFrameworkCore();
                        services.AddDbContext<OrdersContext>((provider, options) =>
                            options.UseSqlite(connection).AddInterceptors(provider.GetRequiredService<FlowDbCommandInterceptor>()));
                    });
                    webBuilder.Configure(app =>
                    {
                        app.UseRouting();
                        app.UseEndpoints(endpoints =>
                        {
                            endpoints.MapGet("/api/orders", async (OrdersContext context) => await context.Orders.CountAsync())
                                .WithNetApiFlowTracking();
                            endpoints.MapNetApiFlowDashboardApi();
                            endpoints.MapNetApiFlowMcp();
                        });
                    });
                })
                .StartAsync();
            using (var scope = host.Services.CreateScope())
            {
                await scope.ServiceProvider.GetRequiredService<OrdersContext>().Database.EnsureCreatedAsync();
            }

            var address = host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            return new SqlApp(host, connection, new HttpClient { BaseAddress = new Uri(address) });
        }

        public Task<FlowTraceDetail> WaitForStoredTraceAsync(string traceId) =>
            _host.Services.GetRequiredService<ITraceStore>().WaitForPersistedTraceAsync(traceId);

        public async Task<string> RunOneQueryAsync()
        {
            using var response = await Client.GetAsync("/api/orders");
            response.EnsureSuccessStatusCode();
            return response.Headers.GetValues(TraceIdHeader).Single();
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await _host.StopAsync();
            _host.Dispose();
            _connection.Dispose();
        }
    }

    private sealed class OrdersContext(DbContextOptions<OrdersContext> options) : DbContext(options)
    {
        public DbSet<Order> Orders => Set<Order>();
    }

    private sealed class Order
    {
        public int Id { get; set; }
    }
}
