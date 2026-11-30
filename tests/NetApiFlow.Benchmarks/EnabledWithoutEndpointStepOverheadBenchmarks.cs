namespace NetApiFlow.Benchmarks;

public class EnabledWithoutEndpointStepOverheadBenchmarks : OverheadBenchmarksBase
{
    protected override Action<NetApiFlowOptions>? ConfigureNetApiFlow => options => options.CaptureMinimalApiEndpoints = false;

    protected override int ExpectedStepsOfASimpleRequest => 0;

    protected override int ExpectedStepsOfANestedRequest => NestedSteps;
}
