namespace NetApiFlow.Benchmarks;

public class DisabledConcurrentOverheadBenchmarks : ConcurrentOverheadBenchmarksBase
{
    protected override Action<NetApiFlowOptions>? ConfigureNetApiFlow => options => options.Enabled = false;

    protected override bool RecordsTheRequests => false;
}
