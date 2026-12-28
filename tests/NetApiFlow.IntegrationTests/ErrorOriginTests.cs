using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Domain;
using NetApiFlow.Storage;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public sealed class ErrorOriginTests
{
    private const string RouteStep = "Minimal API";

    [Fact]
    public async Task L4_AnExceptionWrappedByAStepAbove_HasItsOriginOnlyWhereItWasThrown()
    {
        var trace = await TraceOfAsync(() => Run("Service", () =>
        {
            try
            {
                Run("Repo", () => Fail("repo"));
            }
            catch (InvalidOperationException exception)
            {
                throw new WrapperException("wrapper", exception);
            }
        }));

        OriginsOf(trace).ShouldBe(["Repo"]);
        StepOf(trace, "Service").Status.ShouldBe(FlowStatus.Error);
    }

    [Fact]
    public async Task L5_AnAggregateOfTheFailuresOfTwoSteps_HasTheTwoAsOriginsAndNotTheStepAbove()
    {
        var trace = await TraceOfAsync(() => RunAsync("Service", async () =>
        {
            var all = Task.WhenAll(RunAsync("A", () => FailAsync("a")), RunAsync("B", () => FailAsync("b")));
            try
            {
                await all;
            }
            catch (InvalidOperationException)
            {
                throw all.Exception!;
            }
        }));

        OriginsOf(trace).ShouldBe(["A", "B"]);
        StepOf(trace, "Service").Status.ShouldBe(FlowStatus.Error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task L6AndN3_AnHttpCallThatGotNoResponse_HasItsOriginOnlyInTheCall(bool wrapped)
    {
        using var client = new HttpClient();
        var trace = await TraceOfAsync(() => RunAsync("Gateway", async () =>
        {
            try
            {
                await client.GetStringAsync(new Uri("http://127.0.0.1:1/closed"));
            }
            catch (HttpRequestException exception) when (wrapped)
            {
                throw new WrapperException("wrapper", exception);
            }
        }));

        OriginsOf(trace).ShouldBe(["HttpClient"]);
        StepOf(trace, "Gateway").Status.ShouldBe(FlowStatus.Error);
    }

    [Fact]
    public async Task AFailedResponseAfterAHandledConnectionFailure_KeepsTheStepThatThrewAsAnOrigin()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var server = builder.Build();
        server.MapGet("/unavailable", () => Results.StatusCode(StatusCodes.Status500InternalServerError));
        await server.StartAsync();
        using var client = new HttpClient();

        var trace = await TraceOfAsync(() => RunAsync("Gateway", async () =>
        {
            try
            {
                await client.GetStringAsync(new Uri("http://127.0.0.1:1/closed"));
            }
            catch (HttpRequestException)
            {
            }

            using var response = await client.GetAsync(new Uri(server.Urls.First() + "/unavailable"));
            response.EnsureSuccessStatusCode();
        }));

        OriginsOf(trace).ShouldBe(["Gateway", "HttpClient"]);
    }

    [Fact]
    public async Task TheLastOfMoreHandledFailuresThanAreRemembered_StillHasItsOriginWhereItWasThrown()
    {
        var trace = await TraceOfAsync(() => Run("Service", () =>
        {
            for (var attempt = 0; attempt < 65; attempt++)
            {
                Handled(() => Run("Cache", () => Fail("cache")));
            }

            Run("Repo", () => Fail("repo"));
        }));

        StepOf(trace, "Service").IsErrorOrigin.ShouldBeFalse();
    }

    [Fact]
    public async Task L7_AHandledFailureAndThenAnother_HasBothAsOrigins()
    {
        var trace = await TraceOfAsync(() => Run("Service", () =>
        {
            Handled(() => Run("Cache", () => Fail("cache")));
            Run("Repo", () => Fail("repo"));
        }));

        OriginsOf(trace).ShouldBe(["Cache", "Repo"]);
    }

    [Fact]
    public async Task L8_TheSameCachedExceptionInASecondRequest_HasItsStepAsTheOriginAgain()
    {
        var settings = new Lazy<string>(() => throw new InvalidOperationException("no settings"));
        await using var app = await App.StartAsync(() => Run("Settings", () => _ = settings.Value));

        var first = await app.TraceOfAsync();
        var second = await app.TraceOfAsync();

        foreach (var trace in new[] { first, second })
        {
            OriginsOf(trace).ShouldBe(["Settings"]);
            StepOf(trace, "Settings").Status.ShouldBe(FlowStatus.Error);
            StepOf(trace, RouteStep).Status.ShouldBe(FlowStatus.Error);
        }
    }

    [Fact]
    public async Task L9_TheSameExceptionThrownAgainByASiblingStepAfterBeingHandled_HasBothAsOrigins()
    {
        var trace = await TraceOfAsync(() => Handled(() =>
        {
            var failure = new InvalidOperationException("repo");
            Handled(() => Run("Repo", () => throw failure));
            Run("Fallback", () => throw failure);
        }));

        OriginsOf(trace).ShouldBe(["Fallback", "Repo"]);
        StepOf(trace, "Fallback").Status.ShouldBe(FlowStatus.Error);
    }

    [Fact]
    public async Task L10_AWhenAllAwaitedByTheStepAbove_HasTheTwoAsOrigins()
    {
        var trace = await TraceOfAsync(() => RunAsync(
            "Service",
            () => Task.WhenAll(RunAsync("A", () => FailAsync("a")), RunAsync("B", () => FailAsync("b")))));

        OriginsOf(trace).ShouldBe(["A", "B"]);
    }

    [Fact]
    public async Task N1_TheExceptionOfAStaticInitializerThatFailed_HasItsStepAsTheOriginInEveryRequest()
    {
        await using var app = await App.StartAsync(() => Run("Settings", () => _ = BrokenSettings.Value));

        var first = await app.TraceOfAsync();
        var second = await app.TraceOfAsync();

        OriginsOf(first).ShouldBe(["Settings"]);
        OriginsOf(second).ShouldBe(["Settings"]);
    }

    [Fact]
    public async Task N6_TheSameCachedExceptionInRequestsAtTheSameTime_HasOneOriginInEachTrace()
    {
        var settings = new Lazy<string>(() => throw new InvalidOperationException("no settings"));
        await using var app = await App.StartAsync(() => Run("Settings", () => _ = settings.Value));

        var traces = await app.TracesOfAsync(20);

        traces.Count.ShouldBe(20);
        traces.ShouldAllBe(trace => OriginsOf(trace).SequenceEqual(new[] { "Settings" }));
    }

    [Fact]
    public async Task C1_AnExceptionThatBubblesThroughSteps_HasTheDeepestAsItsOrigin()
    {
        var trace = await TraceOfAsync(() => Run("Service", () => Run("Repo", () => Fail("repo"))));

        OriginsOf(trace).ShouldBe(["Repo"]);
    }

    [Fact]
    public async Task C2_ANewExceptionThatDoesNotCarryTheOldOne_HasItsOwnOrigin()
    {
        var trace = await TraceOfAsync(() => Run("Service", () =>
        {
            Handled(() => Run("Repo", () => Fail("repo")));
            throw new WrapperException("new one");
        }));

        OriginsOf(trace).ShouldBe(["Repo", "Service"]);
    }

    [Fact]
    public async Task AStepMarkedTwiceWithTheSameException_StaysItsOrigin()
    {
        var trace = await TraceOfAsync(() =>
        {
            using var step = Flow.Step("Repo", "Run");
            var failure = new InvalidOperationException("repo");
            step.MarkError(failure);
            step.MarkError(failure);
            throw failure;
        });

        OriginsOf(trace).ShouldBe(["Repo"]);
    }

    private sealed class WrapperException(string message, Exception? inner = null) : Exception(message, inner);

    private static class BrokenSettings
    {
        public static readonly int Value = int.Parse("not a number", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string[] OriginsOf(FlowTraceDetail trace) =>
        [.. trace.Spans.Where(span => span.IsErrorOrigin).Select(span => span.Component).Order(StringComparer.Ordinal)];

    private static FlowSpan StepOf(FlowTraceDetail trace, string component) =>
        trace.Spans.Single(span => span.Component == component);

    private static void Fail(string message) => throw new InvalidOperationException(message);

    private static async Task FailAsync(string message)
    {
        await Task.Yield();
        Fail(message);
    }

    private static void Handled(Action action)
    {
        try
        {
            action();
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static void Run(string component, Action action)
    {
        using var step = Flow.Step(component, "Run");
        try
        {
            action();
        }
        catch (Exception exception)
        {
            step.MarkError(exception);
            throw;
        }
    }

    private static async Task RunAsync(string component, Func<Task> action)
    {
        using var step = Flow.Step(component, "Run");
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            step.MarkError(exception);
            throw;
        }
    }

    private static Task<FlowTraceDetail> TraceOfAsync(Action action) => TraceOfAsync(() =>
    {
        action();
        return Task.CompletedTask;
    });

    private static async Task<FlowTraceDetail> TraceOfAsync(Func<Task> action)
    {
        await using var app = await App.StartAsync(action);
        return await app.TraceOfAsync();
    }

    private sealed class App : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly HttpClient _client;
        private readonly HashSet<string> _seen = [];

        private App(WebApplication app)
        {
            _app = app;
            _client = app.GetTestClient();
        }

        public static Task<App> StartAsync(Action action) => StartAsync(() =>
        {
            action();
            return Task.CompletedTask;
        });

        public static async Task<App> StartAsync(Func<Task> action)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddNetApiFlow(options => options.ExternalSources = ExternalActivitySource.HttpClient);
            var app = builder.Build();
            app.MapGet("/run", async () =>
            {
                await action();
                return "done";
            });
            await app.StartAsync();
            return new App(app);
        }

        public async Task<FlowTraceDetail> TraceOfAsync() => (await TracesOfAsync(1)).Single();

        public async Task<IReadOnlyList<FlowTraceDetail>> TracesOfAsync(int requests)
        {
            await Task.WhenAll(Enumerable.Range(0, requests).Select(_ => CallAsync()));
            var store = _app.Services.GetRequiredService<ITraceStore>();
            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (true)
            {
                var stored = (await store.QueryAsync(new TraceQuery { PageSize = 100 }, CancellationToken.None)).Items;
                var fresh = stored.Where(trace => !_seen.Contains(trace.TraceId)).ToList();
                if (fresh.Count >= requests)
                {
                    var details = new List<FlowTraceDetail>();
                    foreach (var trace in fresh)
                    {
                        _seen.Add(trace.TraceId);
                        details.Add((await store.GetAsync(trace.TraceId, CancellationToken.None))!);
                    }

                    return details;
                }

                DateTime.UtcNow.ShouldBeLessThan(deadline, "the traces were never stored");
                await Task.Delay(20);
            }
        }

        public async ValueTask DisposeAsync()
        {
            _client.Dispose();
            await _app.DisposeAsync();
        }

        private async Task CallAsync()
        {
            try
            {
                using var response = await _client.GetAsync("/run");
            }
            catch (Exception exception) when (exception is InvalidOperationException or WrapperException or AggregateException or TypeInitializationException or FormatException or HttpRequestException)
            {
            }
        }
    }
}
