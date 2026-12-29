using NetApiFlow.Domain;
using NetApiFlow.TestSupport;

namespace NetApiFlow.IntegrationTests;

internal static class TraceStoreWaiting
{
    private static readonly TimeSpan PersistenceDeadline = TimeSpan.FromSeconds(5);

    public static async Task<FlowTraceDetail> WaitForPersistedTraceAsync(this ITraceStore store, string traceId) =>
        await Eventually.ValueAsync(async () => await store.GetAsync(traceId, CancellationToken.None), PersistenceDeadline)
        ?? throw new InvalidOperationException($"Trace {traceId} was never persisted.");
}
