namespace NetApiFlow.Benchmarks;

public class EnabledSilentLoggingConcurrentOverheadBenchmarks : ConcurrentOverheadBenchmarksBase
{
    protected override Action<NetApiFlowOptions>? ConfigureNetApiFlow => _ => { };

    protected override bool SilentLogging => true;
}
