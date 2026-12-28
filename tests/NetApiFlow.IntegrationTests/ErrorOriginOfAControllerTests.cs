#pragma warning disable CA1822

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Domain;
using NetApiFlow.Storage;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

[ApiController]
[Route("api/error-origin")]
public sealed class ErrorOriginController : ControllerBase
{
    [HttpGet("problem")]
    public IActionResult ReturnsProblem() => Problem();

    [HttpGet("unavailable")]
    public IActionResult ReturnsServiceUnavailable() => StatusCode(StatusCodes.Status503ServiceUnavailable);

    [HttpGet("written-status")]
    public void WritesTheStatusItself() => Response.StatusCode = StatusCodes.Status500InternalServerError;

    [HttpGet("result")]
    public IResult ReturnsAnHttpResult() => Results.Problem(instance: Request.Path);

    [HttpGet("handled-then-problem")]
    public IActionResult HandlesAFailureAndReturnsProblem()
    {
        try
        {
            using var step = Flow.Step("Repo", "Run");
            var failure = new InvalidOperationException("repo");
            step.MarkError(failure);
            throw failure;
        }
        catch (InvalidOperationException)
        {
            return Problem();
        }
    }

    [HttpGet("hidden-result-property")]
    public IActionResult ReturnsAResultThatHidesAResultProperty() => new ResultThatHidesAProperty();

    [HttpGet("throwing-result-property")]
    public IActionResult ReturnsAResultWhoseResultPropertyThrows() => new ResultWithAThrowingProperty();

    [HttpGet("not-found")]
    public IActionResult ReturnsNotFound() => NotFound();

    [HttpGet("bad-request")]
    public IActionResult ReturnsBadRequest() => BadRequest();
}

public class ResultWithAResultProperty : IActionResult
{
    public const string Body = "the answer of the user";

    public object? Result => Body;

    public Task ExecuteResultAsync(ActionContext context) => context.HttpContext.Response.WriteAsync(Body);
}

public sealed class ResultThatHidesAProperty : ResultWithAResultProperty
{
    public new string Result => Body;
}

public sealed class ResultWithAThrowingProperty : IActionResult
{
    public object Result => throw new InvalidOperationException("the getter of the user");

    public Task ExecuteResultAsync(ActionContext context) => context.HttpContext.Response.WriteAsync(ResultWithAResultProperty.Body);
}

public sealed class ErrorOriginOfAControllerTests
{
    private const string Controller = nameof(ErrorOriginController);

    [Theory]
    [InlineData("problem")]
    [InlineData("unavailable")]
    [InlineData("written-status")]
    [InlineData("result")]
    public async Task L13_AnActionThatAnswersAServerErrorWithoutAnException_HasTheControllerAsItsOrigin(string route)
    {
        var trace = await TraceOfAsync(route);

        var step = trace.Spans.Single(span => span.Component == Controller);
        step.Status.ShouldBe(FlowStatus.Error);
        step.IsErrorOrigin.ShouldBeTrue();
        step.ErrorType.ShouldBeNull();
        step.ErrorMessage.ShouldBeNull();
    }

    [Theory]
    [InlineData("hidden-result-property")]
    [InlineData("throwing-result-property")]
    public async Task AResultOfTheUserWithAResultProperty_IsAnsweredUntouched(string route)
    {
        var trace = await TraceOfAsync(route, ResultWithAResultProperty.Body);

        trace.Trace.Status.ShouldBe(FlowStatus.Success);
    }

    [Fact]
    public async Task L11b_AnActionThatHandlesAFailureAndAnswersProblem_HasTheFailureAndTheControllerAsOrigins()
    {
        var trace = await TraceOfAsync("handled-then-problem");

        trace.Spans.Where(span => span.IsErrorOrigin).Select(span => span.Component).Order().ShouldBe([Controller, "Repo"]);
    }

    [Theory]
    [InlineData("not-found")]
    [InlineData("bad-request")]
    public async Task C6_AnActionThatAnswersAClientError_HasNoFailedStep(string route)
    {
        var trace = await TraceOfAsync(route);

        trace.Trace.Status.ShouldBe(FlowStatus.Success);
        trace.Spans.ShouldAllBe(span => span.Status == FlowStatus.Success && !span.IsErrorOrigin);
    }

    private static async Task<FlowTraceDetail> TraceOfAsync(string route, string? expectedBody = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers().AddApplicationPart(typeof(ErrorOriginController).Assembly);
        builder.Services.AddNetApiFlow();
        await using var app = builder.Build();
        app.MapControllers();
        await app.StartAsync();
        using var client = app.GetTestClient();
        using var response = await client.GetAsync($"/api/error-origin/{route}");
        if (expectedBody is not null)
        {
            (await response.Content.ReadAsStringAsync()).ShouldBe(expectedBody);
        }

        var store = app.Services.GetRequiredService<ITraceStore>();
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            var stored = (await store.QueryAsync(new TraceQuery(), CancellationToken.None)).Items;
            if (stored.Count > 0)
            {
                return (await store.GetAsync(stored[0].TraceId, CancellationToken.None))!;
            }

            DateTime.UtcNow.ShouldBeLessThan(deadline, "the trace was never stored");
            await Task.Delay(20);
        }
    }
}
