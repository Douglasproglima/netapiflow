using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.AspNetCore;
using NetApiFlow.Mcp.Endpoints;
using NetApiFlow.TestSupport;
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

    [Theory]
    [InlineData("production, RequireAuthorization, caller not signed in", HttpStatusCode.Unauthorized)]
    [InlineData("production, RequireAuthorization, caller lacks the claim", HttpStatusCode.Forbidden)]
    public async Task Get_InTheStatelessModeRefusedByTheAuthorizationPolicy_GetsTheAnswerOfThePost(string matrixCase, HttpStatusCode refusal)
    {
        var policy = AuthorizationMatrix.ByName(matrixCase);
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = policy.Environment });
        builder.WebHost.UseTestServer();
        builder.Services.AddNetApiFlow();
        builder.Services.AddNetApiFlowMcp();
        AuthorizationMatrix.ConfigureServices(builder.Services, policy);
        await using var app = builder.Build();
        AuthorizationMatrix.Map(app, policy, endpoints => endpoints.MapNetApiFlowMcp());
        await app.StartAsync();
        using var client = app.GetTestClient();

        using var get = await client.GetAsync("/flow/mcp");
        using var post = await client.PostAsync("/flow/mcp", null);

        get.StatusCode.ShouldBe(refusal);
        post.StatusCode.ShouldBe(refusal);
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
