using NetApiFlow.Domain;

namespace NetApiFlow.Storage;

internal sealed class SchemaMissingTraceStore(ITraceStore inner, Func<Exception, bool> isMissingTable) : ITraceStore, IDisposable
{
    public ITraceStore Inner => inner;

    public ValueTask SaveAsync(FlowTrace trace, IReadOnlyList<FlowSpan> spans, CancellationToken cancellationToken) =>
        inner.SaveAsync(trace, spans, cancellationToken);

    public ValueTask<int> ApplyRetentionAsync(RetentionPolicy policy, CancellationToken cancellationToken) =>
        Translate(() => inner.ApplyRetentionAsync(policy, cancellationToken));

    public ValueTask<FlowTraceDetail?> GetAsync(string traceId, CancellationToken cancellationToken) =>
        Translate(() => inner.GetAsync(traceId, cancellationToken));

    public ValueTask<PagedResult<FlowTraceSummary>> QueryAsync(TraceQuery query, CancellationToken cancellationToken) =>
        Translate(() => inner.QueryAsync(query, cancellationToken));

    public ValueTask<IReadOnlyList<ComponentStat>> GetComponentStatsAsync(StatsQuery query, CancellationToken cancellationToken) =>
        Translate(() => inner.GetComponentStatsAsync(query, cancellationToken));

    public ValueTask<TraceStats> GetTraceStatsAsync(StatsQuery query, CancellationToken cancellationToken) =>
        Translate(() => inner.GetTraceStatsAsync(query, cancellationToken));

    public ValueTask<IReadOnlyList<RouteStat>> GetRouteStatsAsync(StatsQuery query, CancellationToken cancellationToken) =>
        Translate(() => inner.GetRouteStatsAsync(query, cancellationToken));

    public ValueTask<ArchitectureMap> GetArchitectureMapAsync(string method, string routeKey, StatsQuery query, CancellationToken cancellationToken) =>
        Translate(() => inner.GetArchitectureMapAsync(method, routeKey, query, cancellationToken));

    public ValueTask<FlowTraceDetail?> GetLastSuccessfulAsync(string method, string routeKey, CancellationToken cancellationToken) =>
        Translate(() => inner.GetLastSuccessfulAsync(method, routeKey, cancellationToken));

    public ValueTask<FlowTraceDetail?> GetLastSuccessfulAsync(string method, string routeKey, DateTime before, CancellationToken cancellationToken) =>
        Translate(() => inner.GetLastSuccessfulAsync(method, routeKey, before, cancellationToken));

    public void Dispose() => (inner as IDisposable)?.Dispose();

    private async ValueTask<T> Translate<T>(Func<ValueTask<T>> read)
    {
        try
        {
            return await read();
        }
        catch (Exception exception) when (isMissingTable(exception))
        {
            throw new TraceStoreSchemaMissingException(exception);
        }
    }
}
