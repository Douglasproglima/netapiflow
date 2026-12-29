using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Domain;
using Shouldly;

namespace NetApiFlow.Storage.Tests;

public abstract class StoredTextTestsBase
{
    protected const string TwentyLetterMethod = "ABCDEFGHIJKLMNOPQRST";
    private const int RouteLengthWhenTheColumnHasNoLimit = 401;

    private static readonly string[] ColumnsOnlyNetApiFlowFills = ["trace_id", "span_id", "parent_span_id", "status", "type"];
    private static readonly string[] ColumnsTheRequestFillsThatTheStoreCuts = ["method", "route_template", "route_key"];

    protected abstract void AddStorage(IServiceCollection services, string tablePrefix);

    protected abstract Task<IReadOnlyDictionary<string, int>> BoundedTextColumnsAsync(string tablePrefix);

    protected abstract Task ShrinkTheTypeColumnOfTheSpansAsync(string tablePrefix, int length);

    [Fact]
    public async Task SaveAsync_AValueOneCharacterLongerThanEachBoundedColumnTheRequestFills_SavesTheTraceCutToTheColumn()
    {
        var tablePrefix = NewTablePrefix();
        var store = CreateStore(tablePrefix);
        await store.SaveAsync(Trace("creates-the-tables", "GET", "/orders"), [], CancellationToken.None);
        var boundedColumns = await BoundedTextColumnsAsync(tablePrefix);

        boundedColumns.Keys.Except(ColumnsOnlyNetApiFlowFills).ShouldBeSubsetOf(
            ColumnsTheRequestFillsThatTheStoreCuts,
            "A new bounded text column needs its value cut to the column by the store before writing, and a place in this test.");

        var methodLength = boundedColumns["method"];
        var routeLength = boundedColumns.GetValueOrDefault("route_template");
        var longMethod = new string('M', methodLength + 1);
        var longRoute = "/" + new string('r', routeLength == 0 ? RouteLengthWhenTheColumnHasNoLimit : routeLength);
        await store.SaveAsync(Trace("one-character-longer", longMethod, longRoute), [], CancellationToken.None);

        var saved = (await store.GetAsync("one-character-longer", CancellationToken.None)).ShouldNotBeNull().Trace;
        saved.Method.ShouldBe(longMethod[..methodLength]);
        saved.RouteTemplate.ShouldBe(routeLength == 0 ? longRoute : longRoute[..routeLength]);
    }

    [Fact]
    public async Task SaveAsync_ACutThatWouldSplitAnEmojiInTwo_SavesTheTextUpToTheCharacterBeforeTheEmoji()
    {
        var tablePrefix = NewTablePrefix();
        var store = CreateStore(tablePrefix);
        await store.SaveAsync(Trace("creates-the-tables", "GET", "/orders"), [], CancellationToken.None);
        var methodLength = (await BoundedTextColumnsAsync(tablePrefix))["method"];
        var textBeforeTheEmoji = new string('M', methodLength - 1);

        await store.SaveAsync(Trace("emoji-on-the-cut", textBeforeTheEmoji + "\U0001F600M", "/orders"), [], CancellationToken.None);

        var saved = (await store.GetAsync("emoji-on-the-cut", CancellationToken.None)).ShouldNotBeNull().Trace;
        saved.Method.ShouldBe(textBeforeTheEmoji);
    }

    [Fact]
    public async Task SaveAsync_DataTheDatabaseRefuses_ThrowsTraceStoreDataRejectedExceptionAndSavesNothingOfTheTrace()
    {
        var tablePrefix = NewTablePrefix();
        var store = CreateStore(tablePrefix);
        await store.SaveAsync(Trace("creates-the-tables", "GET", "/orders"), [], CancellationToken.None);
        await ShrinkTheTypeColumnOfTheSpansAsync(tablePrefix, 2);

        var exception = await Should.ThrowAsync<TraceStoreDataRejectedException>(
            () => store.SaveAsync(Trace("refused", "GET", "/orders"), [Span("refused")], CancellationToken.None).AsTask());

        exception.InnerException.ShouldNotBeNull();
        (await store.GetAsync("refused", CancellationToken.None)).ShouldBeNull();
    }

    [Fact]
    public async Task ThreeRequestsWithATwentyLetterMethod_DoNotStopTheNextRequestFromBeingSaved()
    {
        var tablePrefix = NewTablePrefix();
        await using var host = await TraceIdentityHost.StartAsync(services => AddStorage(services, tablePrefix));

        for (var request = 0; request < 3; request++)
        {
            using var longMethodRequest = new HttpRequestMessage(new HttpMethod(TwentyLetterMethod), "/orders");
            using var _ = await host.Client.SendAsync(longMethodRequest);
        }

        using var commonResponse = await host.GetAsync("/orders");
        var traces = await host.StoredTracesAsync(4);

        traces.Count(trace => trace.Method == "GET").ShouldBe(1);
        traces.Count(trace => TwentyLetterMethod.StartsWith(trace.Method, StringComparison.Ordinal)).ShouldBe(3);
    }

    protected ITraceStore CreateStore(string tablePrefix)
    {
        var services = new ServiceCollection();
        AddStorage(services, tablePrefix);
        return services.BuildServiceProvider().GetRequiredService<ITraceStore>();
    }

    protected static string NewTablePrefix() => $"x{Guid.NewGuid():N}_";

    protected static FlowTrace Trace(string traceId, string method, string route, string? errorMessage = null, IReadOnlyDictionary<string, string>? tags = null) => new()
    {
        TraceId = traceId,
        Method = method,
        RouteTemplate = route,
        HttpStatus = 200,
        Status = FlowStatus.Success,
        StartedAt = DateTime.UtcNow,
        EndedAt = DateTime.UtcNow.AddMilliseconds(1),
        DurationMicros = 1_000,
        SpanCount = 1,
        Truncated = false,
        ErrorMessage = errorMessage,
        Tags = tags ?? new Dictionary<string, string>(),
    };

    protected static FlowSpan Span(string traceId, string operation = "FindAsync", string? errorMessage = null, IReadOnlyDictionary<string, string>? tags = null, IReadOnlyList<LogEntry>? logs = null) => new()
    {
        TraceId = traceId,
        SpanId = "span-1",
        Sequence = 0,
        Component = "OrderRepository",
        Operation = operation,
        Type = ComponentType.Repository,
        StartedAt = DateTime.UtcNow,
        EndedAt = DateTime.UtcNow.AddMilliseconds(1),
        DurationMicros = 1_000,
        Status = errorMessage is null ? FlowStatus.Success : FlowStatus.Error,
        ErrorType = errorMessage is null ? null : "System.InvalidOperationException",
        ErrorMessage = errorMessage,
        IsErrorOrigin = errorMessage is not null,
        Tags = tags ?? new Dictionary<string, string>(),
        Logs = logs ?? [],
    };
}
