namespace NetApiFlow.Benchmarks;

public class EnabledConcurrentOverheadBenchmarks : ConcurrentOverheadBenchmarksBase
{
    protected override Action<NetApiFlowOptions>? ConfigureNetApiFlow => _ => { };
}
