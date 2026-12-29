using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetApiFlow;
using NetApiFlow.Domain;
using NetApiFlow.EntityFrameworkCore;
using NetApiFlow.Storage;
using Shouldly;
using Xunit;

namespace NetApiFlow.SqlClient.IntegrationTests;

public sealed class ReadItem
{
    public int Id { get; set; }

    public string Name { get; set; } = "";
}

public sealed class ReadKey
{
    public int Id { get; set; }
}

public sealed class ReadDbContext(DbContextOptions<ReadDbContext> options) : DbContext(options)
{
    public DbSet<ReadItem> ReadItems => Set<ReadItem>();

    public DbSet<ReadKey> ReadKeys => Set<ReadKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<ReadKey>().Property(key => key.Id).ValueGeneratedNever();
}

[Collection(SqlServerTestGroup.Name)]
public sealed class ErrorWhileReadingTests(SqlServerContainerFixture fixture)
{
    private const string Ef = "EntityFrameworkCore";
    private const string TakenEmail = "taken-person@example.com";
    private const string TakenName = "Taken Person";
    private const string FailsOnTheSecondRow =
        "SELECT Id, CASE WHEN Id = 2 THEN CAST(CAST(Name AS int) AS nvarchar(200)) ELSE Name END AS Name FROM ReadItems";

    private IServiceProvider _services = null!;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task E1_ASaveThatFailsWhileReading_HasItsOriginInTheCommandWithTheMessageOfTheDatabase(bool synchronous)
    {
        var trace = await TraceOfAsync(async database =>
        {
            database.ReadItems.Add(new ReadItem { Name = TakenName });
            if (synchronous)
            {
                database.SaveChanges();
            }
            else
            {
                await database.SaveChangesAsync();
            }
        });

        OriginsOf(trace).ShouldBe([Ef]);
        var command = CommandsOf(trace).ShouldHaveSingleItem();
        command.Status.ShouldBe(FlowStatus.Error);
        command.ErrorType.ShouldBe(typeof(SqlException).FullName);
        command.ErrorMessage.ShouldNotBeNull().ShouldContain("duplicate key");
        StepOf(trace, "Service").Status.ShouldBe(FlowStatus.Error);
    }

    [Fact]
    public async Task E2_ABatchOfThreeRowsWithOneRepeated_HasItsOriginInTheCommandOfTheBatch()
    {
        var trace = await TraceOfAsync(async database =>
        {
            database.ReadItems.AddRange(
                new ReadItem { Name = Guid.NewGuid().ToString() },
                new ReadItem { Name = TakenName },
                new ReadItem { Name = Guid.NewGuid().ToString() });
            await database.SaveChangesAsync();
        });

        OriginsOf(trace).ShouldBe([Ef]);
    }

    [Theory]
    [InlineData("ToList", false)]
    [InlineData("ToListAsync", false)]
    [InlineData("FirstAsync", false)]
    [InlineData("ToList", true)]
    [InlineData("ToListAsync", true)]
    [InlineData("FirstAsync", true)]
    public async Task E3_AQueryThatFailsWhileReading_HasItsOriginInTheCommand(string reading, bool retryOnFailure)
    {
        var trace = await TraceOfAsync(async database =>
        {
            var query = database.ReadItems.FromSqlRaw("SELECT CAST(CAST(Name AS int) AS int) AS Id, Name FROM ReadItems");
            switch (reading)
            {
                case "ToList":
                    _ = query.ToList();
                    break;
                case "ToListAsync":
                    await query.ToListAsync();
                    break;
                default:
                    await query.FirstAsync();
                    break;
            }
        },
            sqlServer: options =>
            {
                if (retryOnFailure)
                {
                    options.EnableRetryOnFailure();
                }
            });

        OriginsOf(trace).ShouldBe([Ef]);
        CommandsOf(trace).ShouldHaveSingleItem().ErrorMessage.ShouldNotBeNull().ShouldContain("Conversion failed");
    }

    [Fact]
    public async Task E4_ASaveThatIsRetried_HasItsOriginInTheLastCommand()
    {
        var trace = await TraceOfAsync(
            async database =>
            {
                database.ReadItems.Add(new ReadItem { Name = TakenName });
                await database.SaveChangesAsync();
            },
            sqlServer: options => options.EnableRetryOnFailure(2, TimeSpan.FromMilliseconds(1), [2627]));

        var commands = CommandsOf(trace);
        commands.Length.ShouldBe(3);
        commands[^1].IsErrorOrigin.ShouldBeTrue();
        commands[..^1].ShouldAllBe(command => command.Status == FlowStatus.Success);
    }

    [Fact]
    public async Task E6_AFailureWhileReadingThatTheCodeHandles_LeavesTheCommandAsAnErrorInASuccessfulTrace()
    {
        var trace = await TraceOfAsync(async database =>
        {
            database.ReadItems.Add(new ReadItem { Name = TakenName });
            try
            {
                await database.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
            }
        });

        trace.Trace.Status.ShouldBe(FlowStatus.Success);
        OriginsOf(trace).ShouldBe([Ef]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task S1AndS2_TheRepeatedValue_IsFilteredAsTheOtherMessagesAre(bool captureSqlText)
    {
        var trace = await TraceOfAsync(
            async database =>
            {
                database.ReadItems.Add(new ReadItem { Name = TakenEmail });
                await database.SaveChangesAsync();
            },
            captureSqlText: captureSqlText);

        var command = CommandsOf(trace).ShouldHaveSingleItem();
        command.ErrorMessage.ShouldNotBeNull().ShouldContain("[redacted-email]");
        command.ErrorMessage.ShouldNotContain(TakenEmail);
        command.Tags.ContainsKey("sql").ShouldBe(captureSqlText);
    }

    [Fact]
    public async Task S3_ALongMessageOfTheDatabase_IsCutAtTheLimit()
    {
        var trace = await TraceOfAsync(
            async database =>
            {
                database.ReadItems.Add(new ReadItem { Name = TakenName });
                await database.SaveChangesAsync();
            },
            maxErrorMessageLength: 40);

        CommandsOf(trace).ShouldHaveSingleItem().ErrorMessage.ShouldNotBeNull().Length.ShouldBeLessThanOrEqualTo(40);
    }

    [Fact]
    public async Task G1_WhenTheSecondCommandOfASaveFailsOnExecution_OnlyItFails()
    {
        var trace = await TraceOfAsync(
            async database =>
            {
                database.ReadItems.Add(new ReadItem { Name = Guid.NewGuid().ToString() });
                database.ReadKeys.Add(new ReadKey { Id = 1 });
                await database.SaveChangesAsync();
            },
            sqlServer: options => options.MaxBatchSize(1));

        var commands = CommandsOf(trace);
        commands.Length.ShouldBe(2);
        commands.Select(command => (command.Operation, command.Status))
            .ShouldBe([("SQL ReadItems", FlowStatus.Success), ("SQL ReadKeys", FlowStatus.Error)]);
    }

    [Fact]
    public async Task G2_WhenTheCommitFails_TheCommandStaysSuccessful()
    {
        var trace = await TraceOfAsync(
            async database =>
            {
                database.Database.AutoTransactionBehavior = AutoTransactionBehavior.Always;
                database.ReadItems.Add(new ReadItem { Name = Guid.NewGuid().ToString() });
                await database.SaveChangesAsync();
            },
            interceptor: new FailingCommit());

        CommandsOf(trace).ShouldHaveSingleItem().Status.ShouldBe(FlowStatus.Success);
        OriginsOf(trace).ShouldBe(["Service"]);
    }

    [Fact]
    public async Task G3_WhenAnUpdateFindsNoRow_TheCommandStaysSuccessful()
    {
        var trace = await TraceOfAsync(async database =>
        {
            database.ReadItems.Update(new ReadItem { Id = 999_999, Name = "nobody" });
            await database.SaveChangesAsync();
        });

        CommandsOf(trace).ShouldHaveSingleItem().Status.ShouldBe(FlowStatus.Success);
        OriginsOf(trace).ShouldBe(["Service"]);
    }

    [Fact]
    public async Task G4_WhenTheConnectionDoesNotOpen_TheCommandOfAnEarlierSaveStaysSuccessful()
    {
        var trace = await TraceOfAsync(async database =>
        {
            database.ReadItems.Add(new ReadItem { Name = Guid.NewGuid().ToString() });
            await database.SaveChangesAsync();
            database.Database.SetConnectionString("Server=127.0.0.1,1;Database=none;User Id=sa;Password=none;Connect Timeout=1");
            database.ReadItems.Add(new ReadItem { Name = Guid.NewGuid().ToString() });
            await database.SaveChangesAsync();
        });

        CommandsOf(trace).ShouldAllBe(command => command.Status == FlowStatus.Success);
    }

    [Fact]
    public async Task G5_WhenTheCodeOfTheAppFailsWhileReading_TheCommandStaysSuccessful()
    {
        var trace = await TraceOfAsync(database => database.ReadItems.Select(item => Refuse(item.Name)).ToListAsync());

        CommandsOf(trace).ShouldHaveSingleItem().Status.ShouldBe(FlowStatus.Success);
        OriginsOf(trace).ShouldBe(["Service"]);
    }

    [Fact]
    public async Task G6_WithTwoQueriesBeingReadInTheSameStep_NeitherTakesTheBlame()
    {
        var trace = await TraceOfAsync(async database =>
        {
            await using var scope = _services.CreateAsyncScope();
            var other = scope.ServiceProvider.GetRequiredService<ReadDbContext>();
            await using var healthy = other.ReadItems.AsNoTracking().AsAsyncEnumerable().GetAsyncEnumerator();
            await healthy.MoveNextAsync();
            await database.ReadItems.FromSqlRaw(FailsOnTheSecondRow).ToListAsync();
        });

        CommandsOf(trace).ShouldAllBe(command => command.Status == FlowStatus.Success);
    }

    [Fact]
    public async Task G7_WithAPooledContext_ALaterFailureThatNeverReachesTheDatabaseLeavesTheEarlierCommandAlone()
    {
        await using var app = await StartAsync(
            async database =>
            {
                database.ReadItems.Add(new ReadItem { Name = Guid.NewGuid().ToString() });
                await database.SaveChangesAsync();
            },
            pooled: true);

        var first = await CallAsync(app);
        var second = await CallAsync(app);

        CommandsOf(first).ShouldAllBe(command => command.Status == FlowStatus.Success);
        CommandsOf(second).ShouldAllBe(command => command.Status == FlowStatus.Success);
    }

    [Fact]
    public async Task G8_WithTwoHostsInTheProcess_OnlyTheHostOfTheFailureCorrectsItOnce()
    {
        Func<ReadDbContext, Task> save = async database =>
        {
            database.ReadItems.Add(new ReadItem { Name = TakenName });
            await database.SaveChangesAsync();
        };
        var bystander = new FailedSteps();
        var owner = new FailedSteps();
        await using var other = await StartAsync(save, listener: bystander);
        await using var app = await StartAsync(save, listener: owner);

        var trace = await CallAsync(app);

        await owner.UntilATraceCompletesAsync();
        OriginsOf(trace).ShouldBe([Ef]);
        owner.Failed.Count(span => span.Component == Ef).ShouldBe(1);
        bystander.Failed.ShouldBeEmpty();

        await other.DisposeAsync();
        var afterwards = await CallAsync(app, after: trace.Trace.TraceId);

        OriginsOf(afterwards).ShouldBe([Ef]);
    }

    [Fact]
    public async Task O1_WhenOurObserverFails_TheSaveStillThrowsItsOwnExceptionAndAWarningIsLogged()
    {
        var warnings = new Warnings();
        Exception? thrown = null;
        await using var app = await StartAsync(
            async database =>
            {
                database.ReadItems.Add(new ReadItem { Name = TakenName });
                thrown = await Record.ExceptionAsync(() => database.SaveChangesAsync());
            },
            configureServices: services =>
            {
                services.Remove(services.Single(service => service.ImplementationType == typeof(LateDatabaseErrors)));
                services.AddSingleton<IHostedService>(provider => new LateDatabaseErrors(
                    provider.GetRequiredService<FlowDbCommandInterceptor>().BeingRead,
                    (_, _) => throw new NotSupportedException("ours"),
                    warnings));
            });

        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        using var response = await client.GetAsync("/run");

        thrown.ShouldBeOfType<DbUpdateException>();
        warnings.Messages.ShouldHaveSingleItem().ShouldContain("was not recorded");
    }

    [Fact]
    public async Task O2_AFailureWhileReadingAfterTheRequestEnded_ChangesNothing()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task? background = null;
        var events = new FailedSteps();
        await using var app = await StartAsync(
            _ =>
            {
                background = Task.Run(async () =>
                {
                    await release.Task;
                    await using var scope = _services.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<ReadDbContext>().ReadItems.FromSqlRaw(FailsOnTheSecondRow).ToListAsync();
                });
                return Task.CompletedTask;
            },
            listener: events);
        var trace = await CallAsync(app);
        release.SetResult();
        await Should.ThrowAsync<SqlException>(() => background!);

        await events.UntilATraceCompletesAsync();
        events.Failed.ShouldBeEmpty();
        events.CompletedTraces.ShouldBe(1);
        trace.Trace.Status.ShouldBe(FlowStatus.Success);
    }

    [Fact]
    public async Task O3_AStepOpenedWhileReading_IsAChildOfTheStepAboveTheCommand()
    {
        var trace = await TraceOfAsync(async database =>
        {
            await foreach (var _ in database.ReadItems.AsNoTracking().AsAsyncEnumerable())
            {
                using var inside = Flow.Step("Mapper", "Map");
                await Task.Delay(150);
                break;
            }
        });

        StepOf(trace, "Mapper").ParentSpanId.ShouldBe(StepOf(trace, "Service").SpanId);
        CommandsOf(trace).ShouldHaveSingleItem().DurationMicros!.Value.ShouldBeLessThan(StepOf(trace, "Mapper").DurationMicros!.Value);
    }

    [Fact]
    public async Task O4_WhenTheClientAbortsWhileReading_TheCommandKeepsTheStatusItHad()
    {
        var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken aborted = default;
        await using var app = await StartAsync(
            async database =>
            {
                await database.ReadItems.FromSqlRaw("SELECT 1 AS Id, N'a' AS Name; RAISERROR(N'first row sent', 0, 1) WITH NOWAIT; WAITFOR DELAY '00:00:10'; SELECT 1 AS Id, N'a' AS Name")
                    .ToListAsync(aborted);
            },
            onRequest: token => aborted = token,
            interceptor: new ReaderOpened(reading));
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        using var abort = new CancellationTokenSource();

        var request = client.GetAsync("/run", abort.Token);
        await reading.Task.WaitAsync(TimeSpan.FromSeconds(20));
        await abort.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(request);
        var trace = await StoredAsync(app, null);

        CommandsOf(trace).ShouldHaveSingleItem().Status.ShouldNotBe(FlowStatus.Error);
    }

    [Fact]
    public async Task O4_AnErrorOfTheDatabaseAfterTheClientLeft_IsStillAnError()
    {
        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var saved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken aborted = default;
        await using var app = await StartAsync(
            async database =>
            {
                running.SetResult();
                await Task.Delay(Timeout.Infinite, aborted).ContinueWith(_ => { }, TaskScheduler.Default);
                database.ReadItems.Add(new ReadItem { Name = TakenName });
                try
                {
                    await database.SaveChangesAsync();
                }
                finally
                {
                    saved.SetResult();
                }
            },
            onRequest: token => aborted = token);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        using var abort = new CancellationTokenSource();

        var request = client.GetAsync("/run", abort.Token);
        await running.Task.WaitAsync(TimeSpan.FromSeconds(20));
        await abort.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(request);
        await saved.Task.WaitAsync(TimeSpan.FromSeconds(20));
        var trace = await StoredAsync(app, null);

        CommandsOf(trace).ShouldHaveSingleItem().Status.ShouldBe(FlowStatus.Error);
    }

    [Fact]
    public async Task O5_TheCommandIsPublishedAsCompletedAndThenAsFailed()
    {
        var events = new FailedSteps();
        await using var app = await StartAsync(
            async database =>
            {
                database.ReadItems.Add(new ReadItem { Name = TakenName });
                await database.SaveChangesAsync();
            },
            listener: events);

        await CallAsync(app);
        await events.UntilATraceCompletesAsync();

        events.Received.Where(received => received.Component == Ef).Select(received => received.Type)
            .ShouldBe([FlowEventType.SpanStarted, FlowEventType.SpanCompleted, FlowEventType.SpanFailed]);
    }

    private static string Refuse(string name) => throw new InvalidOperationException($"the app refuses {name.Length}");

    private static FlowSpan[] CommandsOf(FlowTraceDetail trace) =>
        [.. trace.Spans.Where(span => span.Component == Ef).OrderBy(span => span.Sequence)];

    private static string[] OriginsOf(FlowTraceDetail trace) =>
        [.. trace.Spans.Where(span => span.IsErrorOrigin).Select(span => span.Component).Order(StringComparer.Ordinal)];

    private static FlowSpan StepOf(FlowTraceDetail trace, string component) =>
        trace.Spans.Single(span => span.Component == component);

    private async Task<FlowTraceDetail> TraceOfAsync(
        Func<ReadDbContext, Task> action,
        Action<Microsoft.EntityFrameworkCore.Infrastructure.SqlServerDbContextOptionsBuilder>? sqlServer = null,
        bool captureSqlText = false,
        int? maxErrorMessageLength = null,
        IInterceptor? interceptor = null)
    {
        await using var app = await StartAsync(
            action,
            sqlServer: sqlServer,
            captureSqlText: captureSqlText,
            maxErrorMessageLength: maxErrorMessageLength,
            interceptor: interceptor);
        return await CallAsync(app);
    }

    private async Task<WebApplication> StartAsync(
        Func<ReadDbContext, Task> action,
        Action<Microsoft.EntityFrameworkCore.Infrastructure.SqlServerDbContextOptionsBuilder>? sqlServer = null,
        bool captureSqlText = false,
        int? maxErrorMessageLength = null,
        IInterceptor? interceptor = null,
        IFlowEventListener? listener = null,
        Action<CancellationToken>? onRequest = null,
        bool pooled = false,
        Action<IServiceCollection>? configureServices = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddNetApiFlow(options =>
        {
            options.CaptureSqlText = captureSqlText;
            if (maxErrorMessageLength is { } limit)
            {
                options.Limits.MaxErrorMessageLength = limit;
            }
        });
        builder.Services.AddNetApiFlowEntityFrameworkCore();
        if (listener is not null)
        {
            builder.Services.AddSingleton(listener);
        }

        Action<IServiceProvider, DbContextOptionsBuilder> configure = (services, options) =>
        {
            options.UseSqlServer(fixture.ConnectionString, sqlServer)
                .AddInterceptors(services.GetRequiredService<FlowDbCommandInterceptor>());
            if (interceptor is not null)
            {
                options.AddInterceptors(interceptor);
            }
        };
        if (pooled)
        {
            builder.Services.AddDbContextPool<ReadDbContext>(configure, poolSize: 1);
        }
        else
        {
            builder.Services.AddDbContext<ReadDbContext>(configure);
        }

        configureServices?.Invoke(builder.Services);
        var app = builder.Build();
        _services = app.Services;
        app.MapGet("/run", async (ReadDbContext database, CancellationToken requestAborted) =>
        {
            onRequest?.Invoke(requestAborted);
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
        await SeedAsync();
        return app;
    }

    private async Task SeedAsync()
    {
        await using var connection = new SqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(
            $"""
            IF OBJECT_ID('ReadItems') IS NULL BEGIN
                CREATE TABLE ReadItems (Id int IDENTITY(1,1) PRIMARY KEY, Name nvarchar(200) NOT NULL UNIQUE);
                INSERT INTO ReadItems (Name) VALUES (N'{TakenName}'), (N'{TakenEmail}');
            END
            IF OBJECT_ID('ReadKeys') IS NULL BEGIN
                CREATE TABLE ReadKeys (Id int PRIMARY KEY);
                INSERT INTO ReadKeys (Id) VALUES (1);
            END
            """,
            connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<FlowTraceDetail> CallAsync(WebApplication app, string? after = null)
    {
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        using var response = await client.GetAsync("/run");
        return await StoredAsync(app, after);
    }

    private static async Task<FlowTraceDetail> StoredAsync(WebApplication app, string? after)
    {
        var store = app.Services.GetRequiredService<ITraceStore>();
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            var stored = (await store.QueryAsync(new TraceQuery(), CancellationToken.None)).Items;
            if (stored.Count > 0 && stored[0].TraceId != after)
            {
                return (await store.GetAsync(stored[0].TraceId, CancellationToken.None))!;
            }

            DateTime.UtcNow.ShouldBeLessThan(deadline, "the trace was never stored");
            await Task.Delay(20);
        }
    }

    private sealed class ReaderOpened(TaskCompletionSource opened) : DbCommandInterceptor
    {
        public override ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            opened.TrySetResult();
            return ValueTask.FromResult(result);
        }
    }

    private sealed class FailingCommit : DbTransactionInterceptor
    {
        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            await using var command = transaction.Connection!.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "SELECT 1 FROM NoSuchTable";
            await command.ExecuteNonQueryAsync(cancellationToken);
            return result;
        }
    }

    private sealed class Warnings : ILogger
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Enqueue(formatter(state, exception));
    }

    private sealed class FailedSteps : IFlowEventListener
    {
        private int _completedTraces;

        public ConcurrentQueue<(FlowEventType Type, string? Component)> Received { get; } = new();

        public ConcurrentQueue<FlowSpan> Failed { get; } = new();

        public int CompletedTraces => _completedTraces;

        public async Task UntilATraceCompletesAsync()
        {
            var deadline = DateTime.UtcNow.AddSeconds(20);
            while (CompletedTraces == 0)
            {
                DateTime.UtcNow.ShouldBeLessThan(deadline, "no trace completed");
                await Task.Delay(20);
            }
        }

        public ValueTask OnEventAsync(FlowEvent flowEvent, CancellationToken cancellationToken)
        {
            Received.Enqueue((flowEvent.Type, flowEvent.Span?.Component));
            if (flowEvent.Type == FlowEventType.SpanFailed)
            {
                Failed.Enqueue(flowEvent.Span!);
            }

            if (flowEvent.Type == FlowEventType.TraceCompleted)
            {
                Interlocked.Increment(ref _completedTraces);
            }

            return ValueTask.CompletedTask;
        }
    }
}
