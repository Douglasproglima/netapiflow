using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetApiFlow.Domain;
using NetApiFlow.Recording;
using NetApiFlow.Storage;
using NetApiFlow.TestSupport;
using Shouldly;
using Xunit;

namespace NetApiFlow.Tests.Storage;

public class PersistenceWriterShutdownTests
{
    private static readonly TimeSpan ShortDeadline = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task StopAsync_WithASaveInFlight_LetsTheSaveFinishInsteadOfCancellingIt()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var harness = new Harness((_, token) => release.Task.WaitAsync(token));
        await harness.Writer.StartAsync(CancellationToken.None);
        harness.Complete("in-flight");
        await WaitUntilAsync(() => harness.SaveCalls == 1);

        var stopping = harness.Writer.StopAsync(CancellationToken.None);
        await Task.Delay(100);
        release.SetResult();
        await stopping;

        harness.Saved.ShouldBe(["in-flight"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StoppedAsync_AfterTheWriterWasDisposed_DoesNotThrow(bool stoppedBeforeTheDisposal)
    {
        await using var harness = new Harness((_, _) => Task.CompletedTask);
        await harness.Writer.StartAsync(CancellationToken.None);
        if (stoppedBeforeTheDisposal)
        {
            await harness.Writer.StopAsync(CancellationToken.None);
            await harness.Writer.StoppedAsync(CancellationToken.None);
        }

        harness.Writer.Dispose();

        await Should.NotThrowAsync(() => harness.Writer.StoppedAsync(CancellationToken.None));
    }

    [Fact]
    public async Task StoppedAsync_CalledAgainWithTracesLeftByTheFirstStop_DoesNotWarnAgain()
    {
        await using var harness = new Harness((_, token) => Task.Delay(Timeout.InfiniteTimeSpan, token));
        await harness.Writer.StartAsync(CancellationToken.None);
        await harness.Writer.StoppingAsync(CancellationToken.None);
        await harness.Writer.StopAsync(CancellationToken.None);
        harness.Complete("t1", "t2");
        await harness.Writer.StoppedAsync(CancellationToken.None);
        harness.Writer.Dispose();

        await harness.Writer.StoppedAsync(CancellationToken.None);

        harness.Warnings.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task StoppedAsync_WithTracesThatArrivedDuringTheStop_SavesThem()
    {
        await using var harness = new Harness((_, _) => Task.CompletedTask);
        await harness.Writer.StartAsync(CancellationToken.None);
        await harness.Writer.StoppingAsync(CancellationToken.None);
        await harness.Writer.StopAsync(CancellationToken.None);

        harness.Complete("finished-during-the-stop-1", "finished-during-the-stop-2");
        await harness.Writer.StoppedAsync(CancellationToken.None);

        harness.Saved.ShouldBe(["finished-during-the-stop-1", "finished-during-the-stop-2"], ignoreOrder: true);
        harness.Writer.DroppedCount.ShouldBe(0);
        harness.Warnings.ShouldBeEmpty();
    }

    [Fact]
    public async Task StoppedAsync_WithAStoreThatNeverAnswers_ReturnsAtTheDeadlineAndCountsWhatWasNotSaved()
    {
        await using var harness = new Harness((_, token) => Task.Delay(Timeout.InfiniteTimeSpan, token));
        await harness.Writer.StartAsync(CancellationToken.None);
        await harness.Writer.StoppingAsync(CancellationToken.None);
        await harness.Writer.StopAsync(CancellationToken.None);
        harness.Complete("t1", "t2", "t3");

        var stopwatch = Stopwatch.StartNew();
        await harness.Writer.StoppedAsync(CancellationToken.None);
        stopwatch.Stop();

        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(3));
        harness.SaveCalls.ShouldBe(1);
        harness.Writer.DroppedCount.ShouldBe(3);
        harness.Warnings.Single().ShouldContain("3 traces were not saved when the app stopped");
    }

    [Fact]
    public async Task StoppedAsync_WithTheCircuitOpen_DoesNotTryTheStoreAndCountsWhatWasLeft()
    {
        await using var harness = new Harness((_, _) => Task.FromException(new InvalidOperationException("the database is down")));
        await harness.Writer.StartAsync(CancellationToken.None);
        harness.Complete("t1", "t2", "t3");
        await WaitUntilAsync(() => harness.Writer.FailureCount == 3);
        await harness.Writer.StoppingAsync(CancellationToken.None);
        await harness.Writer.StopAsync(CancellationToken.None);
        harness.Complete("t4", "t5");

        var stopwatch = Stopwatch.StartNew();
        await harness.Writer.StoppedAsync(CancellationToken.None);
        stopwatch.Stop();

        stopwatch.Elapsed.ShouldBeLessThan(ShortDeadline);
        harness.SaveCalls.ShouldBe(3);
        harness.Writer.DroppedCount.ShouldBe(2);
        harness.Warnings[^1].ShouldContain("2 traces were not saved when the app stopped");
    }

    [Fact]
    public async Task StoppedAsync_WhenASaveFailsDuringTheStop_DoesNotTryTheRest()
    {
        await using var harness = new Harness((_, _) => Task.FromException(new InvalidOperationException("the database is down")));
        await harness.Writer.StartAsync(CancellationToken.None);
        await harness.Writer.StoppingAsync(CancellationToken.None);
        await harness.Writer.StopAsync(CancellationToken.None);
        harness.Complete("t1", "t2", "t3");

        await harness.Writer.StoppedAsync(CancellationToken.None);

        harness.SaveCalls.ShouldBe(1);
        harness.Writer.FailureCount.ShouldBe(1);
        harness.Writer.DroppedCount.ShouldBe(2);
    }

    [Fact]
    public async Task Dispose_WithoutStopping_EndsTheLoopWithoutThrowingAndCountsWhatWasQueued()
    {
        await using var harness = new Harness((_, token) => Task.Delay(Timeout.InfiniteTimeSpan, token));
        await harness.Writer.StartAsync(CancellationToken.None);
        harness.Complete("in-flight", "queued-1", "queued-2");
        await WaitUntilAsync(() => harness.SaveCalls == 1);

        harness.Writer.Dispose();

        await Task.WhenAny(harness.Writer.ExecuteTask!);
        harness.Writer.ExecuteTask!.IsCompletedSuccessfully.ShouldBeTrue();
        harness.Writer.DroppedCount.ShouldBe(3);
        harness.Warnings.Single().ShouldContain("2 traces still waiting to be saved were discarded");
    }

    [Fact]
    public async Task StoppedAsync_AfterADisposalWithoutAStop_WarnsOnlyOnce()
    {
        await using var harness = new Harness((_, token) => Task.Delay(Timeout.InfiniteTimeSpan, token));
        await harness.Writer.StartAsync(CancellationToken.None);
        harness.Complete("in-flight", "queued-1", "queued-2");
        await WaitUntilAsync(() => harness.SaveCalls == 1);
        harness.Writer.Dispose();

        await harness.Writer.StoppedAsync(CancellationToken.None);

        harness.Warnings.ShouldHaveSingleItem().ShouldContain("A save already in progress is not in this number");
    }

    private static async Task WaitUntilAsync(Func<bool> condition) =>
        (await Eventually.TrueAsync(condition, WaitLimit)).ShouldBeTrue();

    private sealed class Harness : IAsyncDisposable
    {
        private readonly FlowRecorder _recorder;
        private readonly CapturingLogger _logger = new();
        private readonly ConcurrentQueue<string> _saved = new();
        private int _saveCalls;

        public Harness(Func<FlowTrace, CancellationToken, Task> save)
        {
            var options = Options.Create(new NetApiFlowOptions());
            _recorder = new FlowRecorder(options);
            Writer = new PersistenceWriter(
                _recorder,
                new ControlledTraceStore(async (trace, token) =>
                {
                    Interlocked.Increment(ref _saveCalls);
                    await save(trace, token);
                    _saved.Enqueue(trace.TraceId);
                }),
                options,
                _logger,
                shutdownSaveDeadline: ShortDeadline);
        }

        public PersistenceWriter Writer { get; }

        public int SaveCalls => Volatile.Read(ref _saveCalls);

        public IReadOnlyCollection<string> Saved => _saved.ToArray();

        public IReadOnlyList<string> Warnings => _logger.Lines.Where(line => line.Level == LogLevel.Warning).Select(line => line.Message).ToList();

        public void Complete(params string[] traceIds)
        {
            foreach (var traceId in traceIds)
            {
                _recorder.TryStartTrace(traceId, "GET", "/api/orders", DateTime.UtcNow);
                _recorder.CompleteTrace(traceId, 200, FlowStatus.Success, null);
            }
        }

        public async ValueTask DisposeAsync()
        {
            await Writer.StopAsync(CancellationToken.None);
            Writer.Dispose();
        }
    }

    private sealed class ControlledTraceStore(Func<FlowTrace, CancellationToken, Task> save) : ITraceStore
    {
        public ValueTask SaveAsync(FlowTrace trace, IReadOnlyList<FlowSpan> spans, CancellationToken cancellationToken) => new(save(trace, cancellationToken));

        public ValueTask<FlowTraceDetail?> GetAsync(string traceId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<PagedResult<FlowTraceSummary>> QueryAsync(TraceQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<IReadOnlyList<ComponentStat>> GetComponentStatsAsync(StatsQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<TraceStats> GetTraceStatsAsync(StatsQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<IReadOnlyList<RouteStat>> GetRouteStatsAsync(StatsQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<ArchitectureMap> GetArchitectureMapAsync(string method, string routeTemplate, StatsQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<FlowTraceDetail?> GetLastSuccessfulAsync(string method, string routeTemplate, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<int> ApplyRetentionAsync(RetentionPolicy policy, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed record LogLine(LogLevel Level, string Message);

    private sealed class CapturingLogger : ILogger<PersistenceWriter>
    {
        public ConcurrentQueue<LogLine> Lines { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Enqueue(new LogLine(logLevel, formatter(state, exception)));
    }
}
