using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetApiFlow.Dashboard.Sse;
using NetApiFlow.Instrumentation;
using NetApiFlow.Recording;
using NetApiFlow.TestSupport;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class LimitCountersIntegrationTests
{
    [Fact]
    public void TrySubscribe_WithAConfiguredMaxSseClients_RefusesTheClientAboveIt()
    {
        var options = new NetApiFlowOptions();
        options.Limits.MaxSseClients = 2;
        var subject = new SseBroadcaster(options: Microsoft.Extensions.Options.Options.Create(options));
        using var first = subject.TrySubscribe(lastEventId: null).ShouldNotBeNull();
        using var second = subject.TrySubscribe(lastEventId: null).ShouldNotBeNull();

        subject.TrySubscribe(lastEventId: null).ShouldBeNull();
    }

    [Fact]
    public void TrySubscribe_PastTheClientLimit_CountsTheRefusal()
    {
        var factory = MeterProbe.NewFactory();
        using var probe = new MeterProbe(factory);
        var subject = new SseBroadcaster(new FlowMetrics(factory));
        var subscriptions = new List<SseSubscription>();

        try
        {
            for (var i = 0; i < new LimitsOptions().MaxSseClients; i++)
            {
                subscriptions.Add(subject.TrySubscribe(lastEventId: null).ShouldNotBeNull());
            }

            probe.Sum("netapiflow.sse.clients.refused").ShouldBe(0);

            subject.TrySubscribe(lastEventId: null).ShouldBeNull();

            probe.Sum("netapiflow.sse.clients.refused").ShouldBe(1);
        }
        finally
        {
            subscriptions.ForEach(subscription => subscription.Dispose());
        }
    }

    [Fact]
    public async Task OnEventAsync_ToAClientThatNeverReads_CountsEachEventThatLeftItsQueue()
    {
        var factory = MeterProbe.NewFactory();
        using var probe = new MeterProbe(factory);
        var subject = new SseBroadcaster(new FlowMetrics(factory));
        using var subscription = subject.TrySubscribe(lastEventId: null).ShouldNotBeNull();

        for (var i = 0; i < new LimitsOptions().SseClientQueueCapacity + 7; i++)
        {
            await subject.OnEventAsync(
                new FlowEvent { EventId = i, Type = FlowEventType.SpanStarted, TraceId = "flood", Timestamp = DateTime.UtcNow },
                CancellationToken.None);
        }

        probe.Sum("netapiflow.sse.events.dropped").ShouldBe(7);
    }

    [Fact]
    public async Task Request_WhenTheActiveTraceLimitIsReached_CountsOneDroppedTraceAndRecordsNoTrace()
    {
        using var host = await StartHostAsync();
        var recorder = host.Services.GetRequiredService<FlowRecorder>();
        using var probe = new MeterProbe(host.Services.GetRequiredService<IMeterFactory>());
        for (var i = 0; i < new LimitsOptions().MaxActiveTraces; i++)
        {
            recorder.TryStartTrace($"held-{i}", "GET", "/held", DateTime.UtcNow).ShouldBeTrue();
        }

        var response = await host.GetTestServer().CreateClient().GetAsync("/ping");

        response.IsSuccessStatusCode.ShouldBeTrue();
        probe.Sum("netapiflow.traces.dropped").ShouldBe(1);
        recorder.ActiveTraceCount.ShouldBe(new LimitsOptions().MaxActiveTraces);
    }

    [Fact]
    public async Task MeterListener_SubscribedByTheNameNetApiFlow_SeesTheCountersOfARunningHost()
    {
        var published = new HashSet<string>();
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, _) =>
            {
                if (instrument.Meter.Name == "NetApiFlow")
                {
                    lock (published)
                    {
                        published.Add(instrument.Name);
                    }
                }
            },
        };
        listener.Start();

        using var host = await StartHostAsync();
        host.Services.GetRequiredService<FlowMetrics>();

        lock (published)
        {
            published.ShouldContain("netapiflow.traces.dropped");
            published.ShouldContain("netapiflow.persistence.dropped");
            published.ShouldContain("netapiflow.sse.clients.refused");
            published.ShouldContain("netapiflow.sse.events.dropped");
        }
    }

    private static async Task<IHost> StartHostAsync() =>
        await Host.CreateDefaultBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.UseEnvironment(Environments.Development);
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddNetApiFlow();
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapGet("/ping", () => "pong"));
                });
            })
            .StartAsync();
}
