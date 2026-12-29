using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.TestSupport;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class DiscardedTraceEventTests
{
    [Fact]
    public async Task ExcludedRouteUnderAPathBase_PublishesADiscardAndNeverACompletedTrace()
    {
        var listener = new RecordingListener();
        await using var app = await PathBaseApp.StartAsync(new PathBaseSetup
        {
            BeforeRouting = app => app.UseRouting().UsePathBase("/loja"),
            Services = services => services.AddSingleton<IFlowEventListener>(listener),
            Map = endpoints => endpoints.MapGet("/excluded", () => "ok").WithoutNetApiFlowTracking(),
        });

        using var response = await app.GetAsync("/loja/excluded");

        (await Eventually.TrueAsync(() => listener.Events.Any(e => e.Type == FlowEventType.TraceDiscarded), TimeSpan.FromSeconds(30))).ShouldBeTrue();
        var discarded = listener.Events.Single(e => e.Type == FlowEventType.TraceDiscarded);
        listener.Events.Where(e => e.TraceId == discarded.TraceId).Select(e => e.Type)
            .ShouldBe([FlowEventType.TraceStarted, FlowEventType.TraceDiscarded]);
        discarded.Trace.ShouldBeNull();
    }

    private sealed class RecordingListener : IFlowEventListener
    {
        public ConcurrentQueue<FlowEvent> Events { get; } = new();

        public ValueTask OnEventAsync(FlowEvent flowEvent, CancellationToken cancellationToken)
        {
            Events.Enqueue(flowEvent);
            return ValueTask.CompletedTask;
        }
    }
}
