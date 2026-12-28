using Microsoft.Extensions.Logging;
using NetApiFlow.Domain;
using NetApiFlow.Storage;

namespace NetApiFlow.Dashboard.Endpoints;

internal sealed partial class SpanMedianReader(ILogger<SpanMedianReader> logger)
{
    private int _failureReported;

    public async Task<long?> ReadAsync(ITraceStore store, FlowSpan span, CancellationToken cancellationToken)
    {
        try
        {
            var statistics = await store.GetComponentStatsAsync(new StatsQuery(), cancellationToken);
            Interlocked.Exchange(ref _failureReported, 0);
            return statistics.FirstOrDefault(s => s.Component == span.Component && s.Operation == span.Operation)?.MedianDurationMicros;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            if (Interlocked.Exchange(ref _failureReported, 1) == 0)
            {
                Log.SpanMedianUnavailable(logger, exception.GetType().Name);
            }

            return null;
        }
    }

    private static partial class Log
    {
        [LoggerMessage(
            EventId = 2061384529,
            EventName = "SpanMedianUnavailable",
            Level = LogLevel.Warning,
            Message = "NetApiFlow.Dashboard: the trace storage failed to give the median of a step ({ErrorType}), so the step is shown without it. This is logged once until the storage answers again.")]
        public static partial void SpanMedianUnavailable(ILogger logger, string errorType);
    }
}
