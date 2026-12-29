using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Domain;
using NetApiFlow.Storage;
using NetApiFlow.TestSupport;
using Npgsql;
using Shouldly;
using Xunit;

namespace NetApiFlow.Npgsql.IntegrationTests;

[Collection(NpgsqlTestGroup.Name)]
public sealed class DirectDriverErrorWhileReadingTests(NpgsqlContainerFixture fixture)
{
    private const string Repository = "OrdersRepository";
    private const string Driver = "Npgsql";
    private const string FailsOnTheThousandthRow =
        "SELECT CAST(CASE WHEN n = 1000 THEN n::text || 'x' ELSE n::text END AS int) AS n FROM generate_series(1, 2000) AS n";
    private const string RepeatsAKeyAfterTheFirstResult =
        "CREATE TEMP TABLE keys (id int PRIMARY KEY); SELECT 1 AS n; INSERT INTO keys (id) VALUES (1), (1);";

    [Theory]
    [InlineData(FailsOnTheThousandthRow)]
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
            await ReadEverythingAsync(connection, "SELECT 1 AS n");
            await ReadEverythingAsync(connection, FailsOnTheThousandthRow);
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

    private static async Task ReadEverythingAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        do
        {
            while (await reader.ReadAsync())
            {
            }
        }
        while (await reader.NextResultAsync());
    }

    private async Task<WebApplication> StartAsync(Func<NpgsqlConnection, Task> work)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddNetApiFlow(options => options.ExternalSources = ExternalActivitySource.Npgsql);
        var app = builder.Build();
        app.MapGet("/run", async () =>
        {
            await using var connection = new NpgsqlConnection(fixture.ConnectionString);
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
