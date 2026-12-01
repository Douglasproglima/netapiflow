using BenchmarkDotNet.Attributes;
using Microsoft.AspNetCore.TestHost;

namespace NetApiFlow.Benchmarks;

[MemoryDiagnoser]
public abstract class OverheadBenchmarksBase
{
    private const int ConcurrentRequests = 16;
    protected const int EndpointStep = 1;
    protected const int NestedSteps = 4;

    private TestServer _server = null!;

    protected abstract Action<NetApiFlowOptions>? ConfigureNetApiFlow { get; }

    protected virtual string PathBase => string.Empty;

    protected virtual int ExpectedStepsOfASimpleRequest => ConfigureNetApiFlow is null ? 0 : EndpointStep;

    protected virtual int ExpectedStepsOfANestedRequest => ConfigureNetApiFlow is null ? 0 : EndpointStep + NestedSteps;

    [GlobalSetup]
    public void Setup()
    {
        StartBeforeTheHost();
        _server = BenchmarkHost.Start(ConfigureNetApiFlow, PathBase);
        FailUnlessTheStepsAreRecorded("/simple", ExpectedStepsOfASimpleRequest);
        FailUnlessTheStepsAreRecorded("/nested", ExpectedStepsOfANestedRequest);
    }

    [GlobalCleanup]
    public void Cleanup() => StopAfterTheHost();

    protected virtual void StartBeforeTheHost()
    {
    }

    protected virtual void StopAfterTheHost()
    {
    }

    private void FailUnlessTheStepsAreRecorded(string path, int expectedSteps)
    {
        if (expectedSteps > 0)
        {
            BenchmarkHost.FailUnlessTheStepsAreRecorded(_server, PathBase + path, expectedSteps);
        }
    }

    protected Task Send(string path) => _server.SendAsync(context =>
    {
        context.Request.Method = "GET";
        context.Request.Path = PathBase + path;
    });

    [Benchmark]
    public Task Simple() => Send("/simple");

    [Benchmark]
    public Task Nested() => Send("/nested");

    [Benchmark(OperationsPerInvoke = ConcurrentRequests)]
    public Task NestedConcurrent() => Task.WhenAll(Enumerable.Range(0, ConcurrentRequests).Select(_ => Send("/nested")));
}
