namespace NetApiFlow.Benchmarks;

public class AbsentConcurrentOverheadBenchmarks : ConcurrentOverheadBenchmarksBase
{
    protected override Action<NetApiFlowOptions>? ConfigureNetApiFlow => null;
}
