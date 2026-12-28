using System.Text.Json;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using NetApiFlow.Domain;
using Shouldly;
using Xunit;

namespace NetApiFlow.Mcp.Tests;

public class ListRecentTracesSchemaTests
{
    private static readonly string[] TheFiveStatuses = ["Running", "Success", "Error", "Cancelled", "Timeout"];

    public static TheoryData<HttpServerSessionMode, string?> EveryModeWithEveryRevision()
    {
        var data = new TheoryData<HttpServerSessionMode, string?>();
        foreach (var mode in new[] { HttpServerSessionMode.Stateless, HttpServerSessionMode.Stateful, HttpServerSessionMode.StatefulForInitializeClients })
        {
            foreach (var revision in new string?[] { "2025-06-18", "2025-11-25", null })
            {
                data.Add(mode, revision);
            }
        }

        return data;
    }

    private static async Task<(McpAppHost Host, McpClient Client)> ConnectAsync(HttpServerSessionMode mode, string? revision)
    {
        var host = await McpAppHost.StartAsync(new McpAppSetup { SessionMode = mode });
        var client = await host.ConnectAsync("/flow/mcp", clientOptions: revision is null ? null : new McpClientOptions { ProtocolVersion = revision });
        return (host, client);
    }

    private static async Task<CallToolResult> CallAsync(McpClient client, string status) =>
        await client.CallToolAsync("list_recent_traces", new Dictionary<string, object?> { ["status"] = status }, cancellationToken: CancellationToken.None);

    private static string ErrorOf(CallToolResult result) => string.Join(" ", result.Content.OfType<TextContentBlock>().Select(block => block.Text));

    [Theory]
    [MemberData(nameof(EveryModeWithEveryRevision))]
    public async Task TheSchemaOfStatus_ListsTheFiveNamesAndTheSchemaOfLimitHasItsRange(HttpServerSessionMode mode, string? revision)
    {
        var (host, client) = await ConnectAsync(mode, revision);
        await using var _ = host;
        await using var __ = client;

        var tools = await client.ListToolsAsync(cancellationToken: CancellationToken.None);
        var properties = tools.Single(tool => tool.Name == "list_recent_traces").JsonSchema.GetProperty("properties");

        client.NegotiatedProtocolVersion.ShouldNotBeNullOrEmpty();
        var status = properties.GetProperty("status");
        status.GetProperty("enum").EnumerateArray().Where(value => value.ValueKind == JsonValueKind.String).Select(value => value.GetString()).ShouldBe(TheFiveStatuses);
        status.GetProperty("description").GetString()!.ShouldContain("Cancelled");
        status.GetProperty("description").GetString()!.ShouldContain("Timeout");
        var limit = properties.GetProperty("limit");
        limit.GetProperty("minimum").GetInt32().ShouldBe(1);
        limit.GetProperty("maximum").GetInt32().ShouldBe(200);
        properties.GetProperty("method").GetProperty("description").GetString()!.ShouldContain("case is ignored");
        properties.GetProperty("route").GetProperty("description").GetString()!.ShouldContain("trailing slash is ignored");
    }

    [Theory]
    [MemberData(nameof(EveryModeWithEveryRevision))]
    public async Task AStatusInAnotherCase_StillFilters(HttpServerSessionMode mode, string? revision)
    {
        var (host, client) = await ConnectAsync(mode, revision);
        await using var _ = host;
        await using var __ = client;

        var result = await CallAsync(client, "success");

        result.IsError.ShouldNotBe(true);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("99")]
    [InlineData("Success,Error")]
    [InlineData("")]
    public async Task ANumberAnUnknownNumberAListOrNothing_AnswerAnErrorWithTheAcceptedValues(string status)
    {
        await using var host = await McpAppHost.StartAsync(new McpAppSetup { SessionMode = HttpServerSessionMode.Stateful });
        await using var client = await host.ConnectAsync("/flow/mcp");

        var result = await CallAsync(client, status);

        result.IsError.ShouldBe(true);
        ErrorOf(result).ShouldContain("Accepted values: Running, Success, Error, Cancelled, Timeout.");
    }
}
