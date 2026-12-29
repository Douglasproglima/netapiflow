using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Domain;
using NetApiFlow.TestSupport;
using Shouldly;
using Xunit;

namespace NetApiFlow.SqlClient.IntegrationTests;

[Collection(SqlServerTestGroup.Name)]
public sealed class DirectDriverErrorWhileReadingTests(SqlServerContainerFixture fixture)
{
    private const string Repository = "OrdersRepository";
    private const string Driver = "SqlClient";
    private const string FailsOnTheSecondRow = "SELECT CAST(v AS int) AS N FROM (VALUES ('1'), ('not a number')) AS t(v)";
    private const string RepeatsAKeyAfterTheFirstResult =
        "CREATE TABLE #Keys (Id int PRIMARY KEY); SELECT 1 AS N; INSERT INTO #Keys (Id) VALUES (1), (1);";

    [Theory]
    [InlineData(FailsOnTheSecondRow)]
    [InlineData(RepeatsAKeyAfterTheFirstResult)]
    public async Task TheOnlyCommandOfTheDriverInAStep_WhenTheDatabaseFailsWhileItIsRead_IsTheOrigin(string sql)
    {
        await using var app = await StartAsync(connection => InAStepAsync(() => ReadEverythingAsync(connection, sql)));

        var trace = await CallAsync(app);

        var command = trace.Spans.Single(span => span.Component == Driver);
        command.Status.ShouldBe(FlowStatus.Error);
        command.IsErrorOrigin.ShouldBeTrue();
        trace.Spans.Single(span => span.Component == Repository).IsErrorOrigin.ShouldBeFalse();
    }

    [Fact]
    public async Task TwoCommandsOfTheDriverInAStep_WhenTheDatabaseFailsWhileOneIsRead_NeitherTakesTheBlame()
    {
        await using var app = await StartAsync(connection => InAStepAsync(async () =>
        {
            await ReadEverythingAsync(connection, "SELECT 1 AS N");
            await ReadEverythingAsync(connection, FailsOnTheSecondRow);
        }));

        var trace = await CallAsync(app);

        trace.Spans.Where(span => span.Component == Driver).ShouldAllBe(span => !span.IsErrorOrigin);
        trace.Spans.Single(span => span.Component == Repository).IsErrorOrigin.ShouldBeTrue();
    }

    private static async Task InAStepAsync(Func<Task> work)
    {
        using var step = Flow.Step(Repository, "Read");
        try
        {
            await work();
        }
        catch (Exception exception)
        {
            step.MarkError(exception);
            throw;
        }
    }

    private static async Task ReadEverythingAsync(SqlConnection connection, string sql)
    {
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        do
        {
            while (await reader.ReadAsync())
            {
            }
        }
        while (await reader.NextResultAsync());
    }

    private async Task<WebApplication> StartAsync(Func<SqlConnection, Task> work)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddNetApiFlow(options => options.ExternalSources = ExternalActivitySource.SqlClient);
        var app = builder.Build();
        app.MapGet("/run", async () =>
        {
            await using var connection = new SqlConnection(fixture.ConnectionString);
            await connection.OpenAsync();
            await work(connection);
            return "read";
        });
        await app.StartAsync();
        return app;
    }

    private static async Task<FlowTraceDetail> CallAsync(WebApplication app)
    {
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        using var response = await client.GetAsync("/run");
        var store = app.Services.GetRequiredService<ITraceStore>();
        var stored = await Eventually.ValueAsync(
            async () => (await store.QueryAsync(new TraceQuery(), CancellationToken.None)).Items is [var only] ? only : null,
            TimeSpan.FromSeconds(30));
        stored.ShouldNotBeNull("the trace was never stored");
        return (await store.GetAsync(stored.TraceId, CancellationToken.None))!;
    }
}
