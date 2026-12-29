using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetApiFlow.Domain;
using NetApiFlow.EntityFrameworkCore;
using NetApiFlow.TestSupport;
using Shouldly;

namespace NetApiFlow.SqlClient.IntegrationTests;

public sealed class RequestInsideTheCommand
{
    private readonly TaskCompletionSource<string> _traceId = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<string> TraceId => _traceId.Task;

    public void Reached() => _traceId.TrySetResult(Flow.CurrentTraceId!);
}

[ApiController]
[Route("api/sql-cancel")]
public sealed class SqlCancelController(
    SqlServerConnectionString connectionString,
    RequestInsideTheCommand insideTheCommand,
    IServiceProvider services) : ControllerBase
{
    [HttpGet("raw-wait")]
    public async Task<IActionResult> RawWait(CancellationToken requestAborted)
    {
        await using var connection = new SqlConnection(connectionString.Value);
        await connection.OpenAsync(requestAborted);
        await using var command = new SqlCommand("WAITFOR DELAY '00:00:20'; SELECT 1", connection);
        insideTheCommand.Reached();
        return Ok(await command.ExecuteScalarAsync(requestAborted));
    }

    [HttpGet("raw-database-error")]
    public async Task<IActionResult> RawDatabaseError(CancellationToken requestAborted)
    {
        await using var connection = new SqlConnection(connectionString.Value);
        await connection.OpenAsync(requestAborted);
        await using var command = new SqlCommand("SELECT 1/0", connection);
        insideTheCommand.Reached();
        return Ok(await command.ExecuteScalarAsync(requestAborted));
    }

    [HttpGet("raw-command-timeout")]
    public async Task<IActionResult> RawCommandTimeout()
    {
        await using var connection = new SqlConnection(connectionString.Value);
        await connection.OpenAsync();
        await using var command = new SqlCommand("WAITFOR DELAY '00:00:20'; SELECT 1", connection) { CommandTimeout = 2 };
        insideTheCommand.Reached();
        return Ok(await command.ExecuteScalarAsync());
    }

    [HttpGet("entity-framework-wait")]
    public async Task<IActionResult> EntityFrameworkWait(CancellationToken requestAborted)
    {
        await using var context = services.GetRequiredService<SqlServerTestDbContext>();
        insideTheCommand.Reached();
        return Ok(await context.Database.ExecuteSqlRawAsync("WAITFOR DELAY '00:00:20'", requestAborted));
    }

    [HttpGet("entity-framework-read-under-a-step")]
    public async Task<IActionResult> EntityFrameworkReadUnderAStep(CancellationToken requestAborted)
    {
        insideTheCommand.Reached();
        await UnderAStepAsync(() => ReadAfterAWaitAsync(requestAborted));
        return Ok();
    }

    [HttpGet("entity-framework-save-under-a-step")]
    public async Task<IActionResult> EntityFrameworkSaveUnderAStep(CancellationToken requestAborted)
    {
        await using var context = SlowOrders();
        context.Orders.Add(new SlowOrder { Total = 1 });
        insideTheCommand.Reached();
        await UnderAStepAsync(() => context.SaveChangesAsync(requestAborted));
        return Ok();
    }

    [HttpGet("entity-framework-save-with-retry-under-a-step")]
    public async Task<IActionResult> EntityFrameworkSaveWithRetryUnderAStep(CancellationToken requestAborted)
    {
        await using var context = SlowOrders(retryOnFailure: true);
        context.Orders.Add(new SlowOrder { Total = 1 });
        insideTheCommand.Reached();
        await UnderAStepAsync(() => context.SaveChangesAsync(requestAborted));
        return Ok();
    }

    [HttpGet("entity-framework-timeout")]
    public async Task<IActionResult> EntityFrameworkTimeout()
    {
        await using var context = SlowOrders();
        context.Database.SetCommandTimeout(2);
        context.Orders.Add(new SlowOrder { Total = 1 });
        insideTheCommand.Reached();
        await UnderAStepAsync(() => context.SaveChangesAsync());
        return Ok();
    }

    [HttpGet("entity-framework-cancelled-by-the-application")]
    public async Task<IActionResult> EntityFrameworkCancelledByTheApplication()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        insideTheCommand.Reached();
        await UnderAStepAsync(() => ReadAfterAWaitAsync(deadline.Token));
        return Ok();
    }

    [HttpGet("own-exception-after-the-abort")]
    public async Task<IActionResult> OwnExceptionAfterTheAbort(CancellationToken requestAborted)
    {
        insideTheCommand.Reached();
        await UnderAStepAsync(async () =>
        {
            try
            {
                await ReadAfterAWaitAsync(requestAborted);
            }
            catch (SqlException)
            {
                throw new InvalidOperationException("the order was not placed");
            }
        });
        return Ok();
    }

    [HttpGet("own-exception-around-the-driver-exception")]
    public async Task<IActionResult> OwnExceptionAroundTheDriverException(CancellationToken requestAborted)
    {
        insideTheCommand.Reached();
        await UnderAStepAsync(async () =>
        {
            try
            {
                await ReadAfterAWaitAsync(requestAborted);
            }
            catch (SqlException exception)
            {
                throw new InvalidOperationException("the order was not placed", exception);
            }
        });
        return Ok();
    }

    private static async Task UnderAStepAsync(Func<Task> work)
    {
        using var step = Flow.Step("Orders", "Place", ComponentType.Service);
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

    private async Task ReadAfterAWaitAsync(CancellationToken cancellationToken)
    {
        await using var context = services.GetRequiredService<SqlServerTestDbContext>();
        await context.Users.FromSqlRaw("WAITFOR DELAY '00:00:20'; SELECT * FROM Users").AsNoTracking().ToListAsync(cancellationToken);
    }

    private SlowOrdersDbContext SlowOrders(bool retryOnFailure = false) =>
        new(new DbContextOptionsBuilder<SlowOrdersDbContext>()
            .UseSqlServer(connectionString.Value, sql =>
            {
                if (retryOnFailure)
                {
                    sql.EnableRetryOnFailure();
                }
            })
            .AddInterceptors(services.GetRequiredService<FlowDbCommandInterceptor>())
            .Options);
}

public sealed class SlowOrder
{
    public int Id { get; set; }

    public int Total { get; set; }
}

public sealed class SlowOrdersDbContext(DbContextOptions<SlowOrdersDbContext> options) : DbContext(options)
{
    public DbSet<SlowOrder> Orders => Set<SlowOrder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<SlowOrder>().ToTable("SlowOrders", table => table.HasTrigger("SlowOrdersWait"));
}

[Collection(SqlServerTestGroup.Name)]
public sealed class SqlClientCommandCancelledByTheClientIntegrationTests(SqlServerContainerFixture fixture)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private async Task<(IHost Host, HttpClient Client, RequestInsideTheCommand Inside)> StartHostAsync(bool developerExceptionPage = false)
    {
        var inside = new RequestInsideTheCommand();
        var host = Host.CreateDefaultBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseKestrel();
                webBuilder.UseUrls("http://127.0.0.1:0");
                webBuilder.UseEnvironment(developerExceptionPage ? Environments.Development : Environments.Production);
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddControllers().AddApplicationPart(typeof(SqlCancelController).Assembly);
                    services.AddNetApiFlow(options =>
                    {
                        options.IncludePaths("/api/**");
                        options.ExternalSources = ExternalActivitySource.SqlClient;
                    });
                    services.AddNetApiFlowEntityFrameworkCore();
                    services.AddSingleton(new SqlServerConnectionString(fixture.ConnectionString));
                    services.AddSingleton(inside);
                    services.AddTransient(serviceProvider =>
                    {
                        var builder = new DbContextOptionsBuilder<SqlServerTestDbContext>()
                            .UseSqlServer(fixture.ConnectionString)
                            .AddInterceptors(serviceProvider.GetRequiredService<FlowDbCommandInterceptor>());
                        return new SqlServerTestDbContext(builder.Options);
                    });
                });
                webBuilder.Configure(app =>
                {
                    if (developerExceptionPage)
                    {
                        app.UseDeveloperExceptionPage();
                    }

                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapControllers());
                });
            })
            .Build();

        await host.StartAsync();
        var address = host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return (host, new HttpClient { BaseAddress = new Uri(address) }, inside);
    }

    private static async Task<FlowTraceDetail> CompletedTraceAsync(IHost host, string traceId) =>
        await Eventually.ValueAsync(() => Flow.GetRecentTrace(host.Services, traceId), Patience)
        ?? throw new TimeoutException($"The trace {traceId} did not complete in {Patience.TotalSeconds} seconds.");

    private async Task<FlowTraceDetail> RunAsync(string path, bool clientLeavesWhileTheCommandRuns, bool developerExceptionPage = false)
    {
        var (host, client, inside) = await StartHostAsync(developerExceptionPage);
        using var _host = host;
        using var _client = client;

        using var clientSide = new CancellationTokenSource();
        var pending = client.GetAsync(path, clientSide.Token);
        var traceId = await inside.TraceId.WaitAsync(TimeSpan.FromSeconds(60));

        if (clientLeavesWhileTheCommandRuns)
        {
            await WaitUntilTheServerRunsTheWaitAsync();
            clientSide.Cancel();
        }

        try
        {
            await pending;
        }
        catch (Exception)
        {
        }

        return await CompletedTraceAsync(host, traceId);
    }

    private async Task WaitUntilTheServerRunsTheWaitAsync()
    {
        using var patience = new CancellationTokenSource(Patience);
        await using var connection = new SqlConnection(fixture.ConnectionString);
        await connection.OpenAsync(patience.Token);
        var waiting = await Eventually.TrueAsync(
            async () =>
            {
                await using var command = new SqlCommand("SELECT count(*) FROM sys.dm_exec_requests WHERE wait_type = 'WAITFOR'", connection);
                return (int)(await command.ExecuteScalarAsync(patience.Token))! > 0;
            },
            Patience);
        waiting.ShouldBeTrue("the server never ran the WAITFOR");
    }

    private static FlowSpan Command(FlowTraceDetail trace) => trace.Spans.Single(span => span.Component == "SqlClient");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RawCommand_WhenTheClientAbortsTheRequestWhileItRuns_EndsAsCancelled(bool developerExceptionPage)
    {
        var trace = await RunAsync("/api/sql-cancel/raw-wait", clientLeavesWhileTheCommandRuns: true, developerExceptionPage);

        Command(trace).Status.ShouldBe(FlowStatus.Cancelled);
        trace.Spans.Single(span => span.Type == ComponentType.Controller).Status.ShouldBe(FlowStatus.Cancelled);
        trace.Trace.Status.ShouldBe(FlowStatus.Cancelled);
    }

    [Fact]
    public async Task RawCommand_WhenTheDatabaseFailsAndTheClientStaysConnected_EndsAsError()
    {
        var trace = await RunAsync("/api/sql-cancel/raw-database-error", clientLeavesWhileTheCommandRuns: false);

        Command(trace).Status.ShouldBe(FlowStatus.Error);
    }

    [Fact]
    public async Task RawCommand_WhenTheCommandTimesOutAfterTheClientLeft_StillEndsAsError()
    {
        var trace = await RunAsync("/api/sql-cancel/raw-command-timeout", clientLeavesWhileTheCommandRuns: true);

        Command(trace).Status.ShouldBe(FlowStatus.Error);
    }

    [Fact]
    public async Task EntityFrameworkCommand_WhenTheClientAbortsTheRequestWhileItRuns_EndsAsCancelled()
    {
        var trace = await RunAsync("/api/sql-cancel/entity-framework-wait", clientLeavesWhileTheCommandRuns: true);

        trace.Spans.Single(span => span.Type == ComponentType.Database).Status.ShouldBe(FlowStatus.Cancelled);
    }

    [Theory]
    [InlineData("entity-framework-read-under-a-step", false)]
    [InlineData("entity-framework-read-under-a-step", true)]
    [InlineData("entity-framework-save-under-a-step", false)]
    [InlineData("entity-framework-save-under-a-step", true)]
    [InlineData("entity-framework-save-with-retry-under-a-step", false)]
    public async Task EntityFramework_WhenTheClientAbortsTheRequest_LeavesEveryStepAndTheTraceCancelled(
        string route,
        bool developerExceptionPage)
    {
        var trace = await RunAsync($"/api/sql-cancel/{route}", clientLeavesWhileTheCommandRuns: true, developerExceptionPage);

        trace.Spans.ShouldContain(span => span.Type == ComponentType.Database);
        trace.Spans.ShouldAllBe(span => span.Status == FlowStatus.Cancelled);
        trace.Trace.Status.ShouldBe(FlowStatus.Cancelled);
    }

    [Theory]
    [InlineData("entity-framework-timeout", true)]
    [InlineData("entity-framework-cancelled-by-the-application", false)]
    [InlineData("own-exception-after-the-abort", true)]
    [InlineData("own-exception-around-the-driver-exception", true)]
    public async Task EntityFramework_WhenTheFailureIsNotTheClientCancellingTheCommand_KeepsTheStepsAboveAsErrors(
        string route,
        bool clientLeaves)
    {
        var trace = await RunAsync($"/api/sql-cancel/{route}", clientLeaves);

        trace.Spans.Single(span => span.Component == "Orders").Status.ShouldBe(FlowStatus.Error);
        trace.Trace.Status.ShouldBe(FlowStatus.Error);
    }
}
