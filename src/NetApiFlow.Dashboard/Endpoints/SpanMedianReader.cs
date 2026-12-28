using Microsoft.Extensions.Logging;
using NetApiFlow.Domain;
using NetApiFlow.Storage;

namespace NetApiFlow.Dashboard.Endpoints;

internal sealed partial class SpanMedianReader(ILogger<SpanMedianReader> logger, TimeProvider timeProvider)
{
    internal static readonly TimeSpan Limit = TimeSpan.FromSeconds(2);

    private int _failureReported;

    private int _queriesStillRunningPastTheLimit;

    public async Task<long?> ReadAsync(ITraceStore store, FlowSpan span, CancellationToken requestAborted)
    {
        if (Volatile.Read(ref _queriesStillRunningPastTheLimit) > 0)
        {
            return null;
        }

        return await ReadWithinTheLimitAsync(store, span, requestAborted).WaitAsync(requestAborted);
    }

    private async Task<long?> ReadWithinTheLimitAsync(ITraceStore store, FlowSpan span, CancellationToken requestAborted)
    {
        var abandon = CancellationTokenSource.CreateLinkedTokenSource(requestAborted);
        var token = abandon.Token;
        var query = Task.Run(async () => await store.GetComponentStatsAsync(new StatsQuery(), token), CancellationToken.None);
        try
        {
            var statistics = await query.WaitAsync(Limit, timeProvider, CancellationToken.None);
            Interlocked.Exchange(ref _failureReported, 0);
            return statistics.FirstOrDefault(s => s.Component == span.Component && s.Operation == span.Operation)?.MedianDurationMicros;
        }
        catch (Exception exception)
        {
            if (!requestAborted.IsCancellationRequested)
            {
                ReportOnce(exception);
            }

            return null;
        }
        finally
        {
            if (query.IsCompleted)
            {
                abandon.Dispose();
            }
            else
            {
                Abandon(query, abandon);
            }
        }
    }

    private void Abandon(Task query, CancellationTokenSource abandon)
    {
        Interlocked.Increment(ref _queriesStillRunningPastTheLimit);
        _ = abandon.CancelAsync();
        _ = query.ContinueWith(
            ended =>
            {
                _ = ended.Exception;
                abandon.Dispose();
                Interlocked.Decrement(ref _queriesStillRunningPastTheLimit);
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private void ReportOnce(Exception exception)
    {
        if (Interlocked.Exchange(ref _failureReported, 1) == 0)
        {
            Log.SpanMedianUnavailable(logger, exception.GetType().Name);
        }
    }

    private static partial class Log
    {
        [LoggerMessage(
            EventId = 2061384529,
            EventName = "SpanMedianUnavailable",
            Level = LogLevel.Warning,
            Message = "NetApiFlow.Dashboard: the trace storage failed to give the median of a step, or took more than 2 seconds ({ErrorType}), so the step is shown without it. This is logged once until the storage answers again.")]
        public static partial void SpanMedianUnavailable(ILogger logger, string errorType);
    }
}
