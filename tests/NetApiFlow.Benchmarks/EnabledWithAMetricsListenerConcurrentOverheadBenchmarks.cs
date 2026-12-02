namespace NetApiFlow.Benchmarks;

public class EnabledWithAMetricsListenerConcurrentOverheadBenchmarks : ConcurrentOverheadBenchmarksBase
{
    protected override Action<NetApiFlowOptions>? ConfigureNetApiFlow => _ => { };

    protected override bool WithAUserMetricsListener => true;
}
