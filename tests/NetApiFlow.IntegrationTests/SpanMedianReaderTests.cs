using Microsoft.Extensions.Logging;
using NetApiFlow.Dashboard.Endpoints;
using NetApiFlow.Domain;
using NetApiFlow.Storage;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class SpanMedianReaderTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private static readonly FlowSpan Step = new()
    {
        TraceId = "trace",
        SpanId = "span",
        Sequence = 0,
        Component = "Orders",
        Operation = "List",
        Type = ComponentType.Service,
        StartedAt = DateTime.UnixEpoch,
        Status = FlowStatus.Success,
    };

    private readonly TimersFiredByTheTest _clock = new();
    private readonly CountedWarnings _warnings = new();

    private SpanMedianReader Reader() => new(_warnings, _clock);

    [Fact]
    public async Task ReadAsync_WhenTheStorageDoesNotAnswerWithinTheLimit_GivesNoMedianAndCancelsTheQuery()
    {
        var store = new StoreThatAnswersWhenTold();
        var reading = Reader().ReadAsync(store, Step, CancellationToken.None);
        var token = await store.NextToken();

        _clock.Elapse(SpanMedianReader.Limit);

        (await reading.WaitAsync(Patience)).ShouldBeNull();
        await CancellationOf(token).WaitAsync(Patience);
        _warnings.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ReadAsync_WhileAQueryPastTheLimitIsStillRunning_AnswersAtOnceAndStartsNoOther()
    {
        var store = new StoreThatAnswersWhenTold();
        var reader = Reader();
        var first = reader.ReadAsync(store, Step, CancellationToken.None);
        await store.NextToken();
        _clock.Elapse(SpanMedianReader.Limit);
        await first.WaitAsync(Patience);

        var second = reader.ReadAsync(store, Step, CancellationToken.None);

        second.IsCompletedSuccessfully.ShouldBeTrue();
        (await second).ShouldBeNull();
        store.Calls.ShouldBe(1);
        _warnings.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ReadAsync_AfterTheQueryPastTheLimitEnds_AsksTheStorageAgainAndGivesTheMedian()
    {
        var store = new StoreThatAnswersWhenTold();
        var reader = Reader();
        var first = reader.ReadAsync(store, Step, CancellationToken.None);
        await store.NextToken();
        _clock.Elapse(SpanMedianReader.Limit);
        await first.WaitAsync(Patience);
        store.Fail(new InvalidOperationException("connection lost"));
        store.AnswerFromNowOn(median: 40);

        long? median = null;
        for (var attempt = 0; attempt < 1_000 && median is null; attempt++)
        {
            median = await reader.ReadAsync(store, Step, CancellationToken.None).WaitAsync(Patience);
            await Task.Delay(1);
        }

        median.ShouldBe(40);
    }

    [Fact]
    public async Task ReadAsync_WithTwoClicksAtOnceAndAStorageThatAnswers_GivesBothTheMedian()
    {
        var store = new StoreThatAnswersWhenTold();
        var reader = Reader();
        var first = reader.ReadAsync(store, Step, CancellationToken.None);
        var second = reader.ReadAsync(store, Step, CancellationToken.None);
        await store.NextToken();
        await store.NextToken();

        store.Answer(median: 40);

        (await first.WaitAsync(Patience)).ShouldBe(40);
        (await second.WaitAsync(Patience)).ShouldBe(40);
        _warnings.Count.ShouldBe(0);
    }

    [Fact]
    public async Task ReadAsync_WhenTheStorageBlocksTheThreadBeforeReturning_StillStopsWaitingAtTheLimit()
    {
        using var release = new ManualResetEventSlim();
        var store = new StoreThatAnswersWhenTold { BlockedUntil = release };

        var reading = Reader().ReadAsync(store, Step, CancellationToken.None);
        await store.NextToken();
        _clock.Elapse(SpanMedianReader.Limit);

        (await reading.WaitAsync(Patience)).ShouldBeNull();
        release.Set();
    }

    [Fact]
    public async Task ReadAsync_WhenTheRequestIsAborted_StopsWaitingAndCancelsTheQueryWithoutAWarning()
    {
        var store = new StoreThatAnswersWhenTold();
        using var request = new CancellationTokenSource();
        var reading = Reader().ReadAsync(store, Step, request.Token);
        var token = await store.NextToken();

        await request.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => reading.WaitAsync(Patience));
        token.IsCancellationRequested.ShouldBeTrue();
        store.Fail(new OperationCanceledException(token));
        _warnings.Count.ShouldBe(0);
    }

    private static Task CancellationOf(CancellationToken token)
    {
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        token.Register(() => cancelled.TrySetResult());
        return cancelled.Task;
    }

    private sealed class CountedWarnings : ILogger<SpanMedianReader>
    {
        private int _count;

        public int Count => Volatile.Read(ref _count);

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Interlocked.Increment(ref _count);
    }

    private sealed class TimersFiredByTheTest : TimeProvider
    {
        private readonly List<Timer> _timers = [];

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new Timer(callback, state, dueTime);
            lock (_timers)
            {
                _timers.Add(timer);
            }

            return timer;
        }

        public void Elapse(TimeSpan by)
        {
            Timer[] due;
            lock (_timers)
            {
                due = [.. _timers.Where(timer => timer.DueTime <= by)];
                _timers.RemoveAll(timer => timer.DueTime <= by);
            }

            foreach (var timer in due)
            {
                timer.Fire();
            }
        }

        private sealed class Timer(TimerCallback callback, object? state, TimeSpan dueTime) : ITimer
        {
            private bool _disposed;

            public TimeSpan DueTime { get; } = dueTime;

            public void Fire()
            {
                if (!_disposed)
                {
                    callback(state);
                }
            }

            public bool Change(TimeSpan newDueTime, TimeSpan period) => true;

            public void Dispose() => _disposed = true;

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class StoreThatAnswersWhenTold : ITraceStore
    {
        private readonly System.Threading.Channels.Channel<CancellationToken> _calls = System.Threading.Channels.Channel.CreateUnbounded<CancellationToken>();
        private TaskCompletionSource<IReadOnlyList<ComponentStat>> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _callCount;

        public ManualResetEventSlim? BlockedUntil { get; init; }

        public int Calls => Volatile.Read(ref _callCount);

        public Task<CancellationToken> NextToken() => _calls.Reader.ReadAsync().AsTask().WaitAsync(Patience);

        public void Answer(long median) => _answer.TrySetResult(StatisticsWith(median));

        public void Fail(Exception exception) => _answer.TrySetException(exception);

        public void AnswerFromNowOn(long median)
        {
            _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Answer(median);
        }

        public ValueTask<IReadOnlyList<ComponentStat>> GetComponentStatsAsync(StatsQuery query, CancellationToken cancellationToken)
        {
            var answer = _answer;
            Interlocked.Increment(ref _callCount);
            _calls.Writer.TryWrite(cancellationToken);
            BlockedUntil?.Wait(CancellationToken.None);
            return new ValueTask<IReadOnlyList<ComponentStat>>(answer.Task);
        }

        private static IReadOnlyList<ComponentStat> StatisticsWith(long median) =>
        [
            new ComponentStat
            {
                Component = Step.Component,
                Operation = Step.Operation,
                ExecutionCount = 1,
                ErrorCount = 0,
                MedianDurationMicros = median,
                AverageDurationMicros = median,
                P95DurationMicros = median,
                MaxDurationMicros = median,
            },
        ];

        public ValueTask SaveAsync(FlowTrace trace, IReadOnlyList<FlowSpan> spans, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask<FlowTraceDetail?> GetAsync(string traceId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<PagedResult<FlowTraceSummary>> QueryAsync(TraceQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<TraceStats> GetTraceStatsAsync(StatsQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<IReadOnlyList<RouteStat>> GetRouteStatsAsync(StatsQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<ArchitectureMap> GetArchitectureMapAsync(string method, string routeKey, StatsQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<FlowTraceDetail?> GetLastSuccessfulAsync(string method, string routeKey, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<int> ApplyRetentionAsync(RetentionPolicy policy, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
