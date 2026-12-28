using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.AspNetCore;
using Shouldly;
using Xunit;

namespace NetApiFlow.Mcp.Tests;

public class McpGetWithoutAStreamTests
{
    [Theory]
    [InlineData(false, "/flow/mcp")]
    [InlineData(true, "/flow/mcp")]
    [InlineData(false, "/tools/mcp")]
    public async Task Get_InTheStatelessMode_AnswersThatTheMethodIsNotAllowed(bool catchAllPage, string basePath)
    {
        await using var host = await McpAppHost.StartAsync(new McpAppSetup { CatchAllPageBelowFlow = catchAllPage, NetApiFlowBasePath = basePath });

        using var response = await GetStreamAsync(host, basePath);

        response.StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
        response.Content.Headers.Allow.ShouldBe(["POST"]);
    }

    [Fact]
    public async Task Get_InTheStatelessModeWithoutAccess_KeepsTheAnswerOfTheAccessGate()
    {
        await using var host = await McpAppHost.StartAsync(new McpAppSetup { CatchAllPageBelowFlow = true, Environment = Environments.Production });

        using var response = await GetStreamAsync(host, "/flow/mcp");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Get_OnTheOtherPagesBelowFlow_StillOpensThem()
    {
        await using var host = await McpAppHost.StartAsync(new McpAppSetup { CatchAllPageBelowFlow = true });

        using var response = await host.Http.GetAsync("/flow/history");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [MemberData(nameof(McpSessionModes.WithSessions), MemberType = typeof(McpSessionModes))]
    public async Task Get_InAModeWithSessions_IsStillAnsweredByTheSdk(HttpServerSessionMode sessionMode)
    {
        await using var host = await McpAppHost.StartAsync(new McpAppSetup { CatchAllPageBelowFlow = true, SessionMode = sessionMode });
        var session = await host.InitializeAsync("/flow/mcp");

        using var response = await GetStreamAsync(host, "/flow/mcp", session.SessionId);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/event-stream");
    }

    private static async Task<HttpResponseMessage> GetStreamAsync(McpAppHost host, string path, string? sessionId = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        if (sessionId is not null)
        {
            request.Headers.Add("Mcp-Session-Id", sessionId);
        }

        return await host.Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
    }
}
