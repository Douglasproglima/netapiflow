using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Domain;
using NetApiFlow.EntityFrameworkCore;
using NetApiFlow.Storage;
using Npgsql;
using Shouldly;
using Xunit;

namespace NetApiFlow.Npgsql.IntegrationTests;

public sealed class OriginItem
{
    public int Id { get; set; }
}

public sealed class OriginDbContext(DbContextOptions<OriginDbContext> options) : DbContext(options)
{
    public DbSet<OriginItem> OriginItems => Set<OriginItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<OriginItem>().Property(item => item.Id).ValueGeneratedNever();
}

[Collection(NpgsqlTestGroup.Name)]
public sealed class ErrorOriginOfADatabaseCommandTests(NpgsqlContainerFixture fixture)
{
    private CancellationToken _requestAborted;

    [Fact]
    public async Task L1_ASaveThatBreaksAUniqueKey_HasItsOriginOnlyInTheCommand()
    {
        var trace = await TraceOfAsync(async database =>
        {
            database.OriginItems.Add(new OriginItem { Id = 1 });
            await database.SaveChangesAsync();
        });

        OriginsOf(trace).ShouldBe(["EntityFrameworkCore"]);
        StepOf(trace, "Service").Status.ShouldBe(FlowStatus.Error);
    }

    [Fact]
    public async Task L2AndL3_ACommandTimeout_HasItsOriginOnlyInTheCommand()
    {
        var trace = await TraceOfAsync(async database =>
        {
            database.Database.SetCommandTimeout(1);
            await database.OriginItems.FromSqlRaw("SELECT 1 AS \"Id\" FROM pg_sleep(5)").ToListAsync();
        });

        OriginsOf(trace).ShouldBe(["EntityFrameworkCore"]);
    }

    [Fact]
    public async Task N4_ACommandCancelledByTheApp_HasItsOriginOnlyInTheCommand()
    {
        var trace = await TraceOfAsync(async database =>
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            await database.Database.ExecuteSqlRawAsync("SELECT pg_sleep(5)", limit.Token);
        });

        OriginsOf(trace).ShouldBe(["EntityFrameworkCore"]);
        StepOf(trace, "Service").Status.ShouldBe(FlowStatus.Error);
    }

    [Fact]
    public async Task C3_AQueryOnATableThatDoesNotExist_HasItsOriginOnlyInTheCommand()
    {
        var trace = await TraceOfAsync(database => database.Database.ExecuteSqlRawAsync("SELECT 1 FROM MissingTable"));

        OriginsOf(trace).ShouldBe(["EntityFrameworkCore"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task N2_AFailedCommandOfNpgsqlItself_HasItsOriginOnlyInTheCommand(bool wrapped)
    {
        var trace = await TraceOfAsync(async database =>
        {
            await using var source = NpgsqlDataSource.Create(fixture.ConnectionString);
            try
            {
                await using var command = source.CreateCommand("SELECT 1/0");
                await command.ExecuteScalarAsync();
            }
            catch (PostgresException exception) when (wrapped)
            {
                throw new WrapperException("wrapper", exception);
            }
        });

        OriginsOf(trace).ShouldBe(["Npgsql"]);
        StepOf(trace, "Service").Status.ShouldBe(FlowStatus.Error);
    }

    [Fact]
    public async Task C5_ACommandTheClientAbortedAndTheCodeWrapped_HasItsOriginOnlyInTheStepThatWrapped()
    {
        var trace = await TraceOfAsync(
            async database =>
            {
                try
                {
                    await database.Database.ExecuteSqlRawAsync("SELECT pg_sleep(5)", _requestAborted);
                }
                catch (OperationCanceledException exception)
                {
                    throw new WrapperException("wrapper", exception);
                }
            },
            clientAbortsAfter: TimeSpan.FromSeconds(2));

        StepOf(trace, "EntityFrameworkCore").Status.ShouldBe(FlowStatus.Cancelled);
        OriginsOf(trace).ShouldBe(["Service"]);
    }

    [Fact]
    public async Task E5_AQueryThatFailsOnTheThousandthRow_HasItsOriginOnlyInTheCommand()
    {
        var trace = await TraceOfAsync(database => database.OriginItems
            .FromSqlRaw("SELECT CAST(CASE WHEN n = 1000 THEN n::text || 'x' ELSE n::text END AS int) AS \"Id\" FROM generate_series(1, 2000) AS n")
            .AsNoTracking()
            .ToListAsync());

        OriginsOf(trace).ShouldBe(["EntityFrameworkCore"]);
        StepOf(trace, "EntityFrameworkCore").ErrorType.ShouldBe(typeof(PostgresException).FullName);
    }

    private static string[] OriginsOf(FlowTraceDetail trace) =>
        [.. trace.Spans.Where(span => span.IsErrorOrigin).Select(span => span.Component).Order(StringComparer.Ordinal)];

    private static FlowSpan StepOf(FlowTraceDetail trace, string component) =>
        trace.Spans.Single(span => span.Component == component);

    private async Task<FlowTraceDetail> TraceOfAsync(Func<OriginDbContext, Task> action, TimeSpan? clientAbortsAfter = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddNetApiFlow(options => options.ExternalSources = ExternalActivitySource.Npgsql);
        builder.Services.AddNetApiFlowEntityFrameworkCore();
        builder.Services.AddDbContext<OriginDbContext>((services, options) =>
            options.UseNpgsql(fixture.ConnectionString).AddInterceptors(services.GetRequiredService<FlowDbCommandInterceptor>()));
        await using var app = builder.Build();
        app.MapGet("/run", async (OriginDbContext database, CancellationToken requestAborted) =>
        {
            _requestAborted = requestAborted;
            using var step = Flow.Step("Service", "Run");
            try
            {
                await action(database);
            }
            catch (Exception exception)
            {
                step.MarkError(exception);
                throw;
            }
        });
        await app.StartAsync();
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<OriginDbContext>();
            await database.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS \"OriginItems\" (\"Id\" int PRIMARY KEY); INSERT INTO \"OriginItems\" VALUES (1) ON CONFLICT DO NOTHING");
        }

        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        using var abort = new CancellationTokenSource(clientAbortsAfter ?? Timeout.InfiniteTimeSpan);
        try
        {
            using var response = await client.GetAsync("/run", abort.Token);
        }
        catch (OperationCanceledException) when (abort.IsCancellationRequested)
        {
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

    private sealed class WrapperException(string message, Exception inner) : Exception(message, inner);
}
