namespace NetApiFlow.Benchmarks;

public class EnabledWithAMetricsListenerSilentLoggingConcurrentOverheadBenchmarks : ConcurrentOverheadBenchmarksBase
{
    protected override Action<NetApiFlowOptions>? ConfigureNetApiFlow => _ => { };

    protected override bool SilentLogging => true;

    protected override bool WithAUserMetricsListener => true;
}
