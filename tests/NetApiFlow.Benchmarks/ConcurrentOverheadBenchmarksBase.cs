using BenchmarkDotNet.Attributes;
using Microsoft.AspNetCore.TestHost;

namespace NetApiFlow.Benchmarks;

[MemoryDiagnoser]
[ThreadingDiagnoser]
public abstract class ConcurrentOverheadBenchmarksBase
{
    private const string SimplePath = "/simple";
    private const string NestedPath = "/nested";
    private const string UnmatchedPath = "/no-endpoint-matches-this";
    private const int EndpointStep = 1;
    private const int NestedSteps = 4;

    private TestServer _server = null!;
    private DropCounter _drops = null!;
    private MeterListenerOfTheUser? _userMetrics;

    [Params(1, 4, 16, 64)]
    public int Concurrency { get; set; }

    protected abstract Action<NetApiFlowOptions>? ConfigureNetApiFlow { get; }

    protected virtual bool SilentLogging => false;

    protected virtual bool WithAUserMetricsListener => false;

    protected virtual bool RecordsTheRequests => ConfigureNetApiFlow is not null;

    protected virtual bool StepsAreRecorded => RecordsTheRequests;

    [GlobalSetup]
    public void Setup()
    {
        _drops = new DropCounter();
        _userMetrics = WithAUserMetricsListener ? new MeterListenerOfTheUser() : null;
        _server = BenchmarkHost.Start(ConfigureNetApiFlow, string.Empty, SilentLogging);
        if (StepsAreRecorded)
        {
            BenchmarkHost.FailUnlessTheStepsAreRecorded(_server, SimplePath, EndpointStep);
            BenchmarkHost.FailUnlessTheStepsAreRecorded(_server, NestedPath, EndpointStep + NestedSteps);
        }

        if (RecordsTheRequests)
        {
            BenchmarkHost.FailUnlessATraceIsRecorded(_server, UnmatchedPath);
        }
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        Console.WriteLine($"// {GetType().Name}, {Concurrency} in parallel: {_drops.Summary()}");
        _userMetrics?.Dispose();
        _drops.Dispose();
    }

    [Benchmark]
    public Task Simple() => InParallel(SimplePath);

    [Benchmark]
    public Task Nested() => InParallel(NestedPath);

    [Benchmark]
    public Task NoMatchingEndpoint() => InParallel(UnmatchedPath);

    private Task InParallel(string path) =>
        Task.WhenAll(Enumerable.Range(0, Concurrency).Select(_ => Send(path)));

    private Task Send(string path) => _server.SendAsync(context =>
    {
        context.Request.Method = "GET";
        context.Request.Path = path;
    });
}
