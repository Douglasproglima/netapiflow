using System.Data.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetApiFlow.Domain;
using NetApiFlow.Instrumentation;
using NetApiFlow.TestSupport;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class AppCancellationStatusTests
{
    private const string CancelledByTheDriver = "0";
    private const string CommandTimeoutOfTheDriver = "-2";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    public enum Failure
    {
        CancelledByTheAppToken,
        CancelledInTheDriver,
        SaveCancelledInTheDriver,
        CommandTimeoutOfTheDriver,
    }

    public enum Handling
    {
        None,
        ExceptionHandler,
        DeveloperExceptionPage,
    }

    private sealed class FakeDriverException : DbException
    {
        public FakeDriverException(string errorNumber) => Data[SqlClientDiagnosticNames.ErrorNumberDataKey] = errorNumber;
    }

    [Theory]
    [InlineData(Failure.CancelledByTheAppToken, Handling.None, FlowStatus.Timeout)]
    [InlineData(Failure.CancelledByTheAppToken, Handling.ExceptionHandler, FlowStatus.Timeout)]
    [InlineData(Failure.CancelledByTheAppToken, Handling.DeveloperExceptionPage, FlowStatus.Timeout)]
    [InlineData(Failure.CancelledInTheDriver, Handling.None, FlowStatus.Timeout)]
    [InlineData(Failure.CancelledInTheDriver, Handling.ExceptionHandler, FlowStatus.Timeout)]
    [InlineData(Failure.CancelledInTheDriver, Handling.DeveloperExceptionPage, FlowStatus.Timeout)]
    [InlineData(Failure.SaveCancelledInTheDriver, Handling.None, FlowStatus.Timeout)]
    [InlineData(Failure.SaveCancelledInTheDriver, Handling.ExceptionHandler, FlowStatus.Timeout)]
    [InlineData(Failure.CommandTimeoutOfTheDriver, Handling.None, FlowStatus.Error)]
    [InlineData(Failure.CommandTimeoutOfTheDriver, Handling.ExceptionHandler, FlowStatus.Error)]
    public async Task CancellationByTheApp_WithTheClientStillConnected_IsATimeoutWhateverTheDriverAndTheHandler(Failure failure, Handling handling, FlowStatus expected)
    {
        await using var app = await StartAsync(failure, handling);

        await RequestAsync(app);

        var trace = await StoredTraceAsync(app);
        trace.Status.ShouldBe(expected);
        trace.HttpStatus.ShouldBe(500);
    }

    private static async Task<WebApplication> StartAsync(Failure failure, Handling handling)
    {
        var environment = handling == Handling.DeveloperExceptionPage ? Environments.Development : Environments.Production;
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddNetApiFlow();
        var app = builder.Build();
        if (handling == Handling.ExceptionHandler)
        {
            app.UseExceptionHandler(handler => handler.Run(context => context.Response.WriteAsync("handled")));
        }

        app.MapGet("/work", (Func<IResult>)(() => throw ExceptionOf(failure)));
        await app.StartAsync();
        return app;
    }

    private static async Task RequestAsync(WebApplication app)
    {
        try
        {
            using var response = await app.GetTestClient().GetAsync("/work");
        }
        catch (Exception exception) when (exception is OperationCanceledException or DbException or DbUpdateException)
        {
        }
    }

    private static Exception ExceptionOf(Failure failure) => failure switch
    {
        Failure.CancelledByTheAppToken => new OperationCanceledException("the app gave up"),
        Failure.CancelledInTheDriver => new FakeDriverException(CancelledByTheDriver),
        Failure.SaveCancelledInTheDriver => new DbUpdateException("saving failed", new FakeDriverException(CancelledByTheDriver)),
        _ => new FakeDriverException(CommandTimeoutOfTheDriver),
    };

    private static async Task<FlowTrace> StoredTraceAsync(WebApplication app)
    {
        var store = app.Services.GetRequiredService<ITraceStore>();
        var stored = await Eventually.ValueAsync(
            async () => (await store.QueryAsync(new TraceQuery(), CancellationToken.None)).Items is [var only] ? only : null,
            Patience);
        stored.ShouldNotBeNull("the request was never stored");
        return (await store.GetAsync(stored.TraceId, CancellationToken.None))!.Trace;
    }
}
