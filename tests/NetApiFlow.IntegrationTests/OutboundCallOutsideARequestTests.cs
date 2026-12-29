using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetApiFlow;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public sealed class OutboundCallOutsideARequestTests
{
    private static readonly TimeSpan UpstreamWait = TimeSpan.FromSeconds(30);

    public enum NetApiFlowSetup
    {
        NotInstalled,
        DefaultOptions,
        TrackingHttpClient,
        DisabledWhileTrackingHttpClient,
    }

    [Theory]
    [InlineData(NetApiFlowSetup.NotInstalled)]
    [InlineData(NetApiFlowSetup.DefaultOptions)]
    [InlineData(NetApiFlowSetup.TrackingHttpClient)]
    [InlineData(NetApiFlowSetup.DisabledWhileTrackingHttpClient)]
    public async Task HttpClientCall_FromABackgroundService_SendsNoTraceparent(NetApiFlowSetup setup)
    {
        using var upstream = new UpstreamThatRecordsTheTraceparent();
        var backgroundCall = new BackgroundCallToTheUpstream(upstream.BaseUrl);
        using var host = CreateHost(setup, backgroundCall);

        await host.StartAsync();
        var traceparent = await upstream.TraceparentOfTheFirstRequest.WaitAsync(UpstreamWait);
        await host.StopAsync();

        backgroundCall.HadACurrentActivity.ShouldBeFalse();
        traceparent.ShouldBeNull();
    }

    private static IHost CreateHost(NetApiFlowSetup setup, BackgroundCallToTheUpstream backgroundCall) =>
        Host.CreateDefaultBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddHttpClient();
                    services.AddHostedService(_ => backgroundCall);
                    switch (setup)
                    {
                        case NetApiFlowSetup.DefaultOptions:
                            services.AddNetApiFlow();
                            break;
                        case NetApiFlowSetup.TrackingHttpClient:
                            services.AddNetApiFlow(options => options.ExternalSources = ExternalActivitySource.HttpClient);
                            break;
                        case NetApiFlowSetup.DisabledWhileTrackingHttpClient:
                            services.AddNetApiFlow(options =>
                            {
                                options.Enabled = false;
                                options.ExternalSources = ExternalActivitySource.HttpClient;
                            });
                            break;
                    }
                });
                webBuilder.Configure(app => app.UseRouting());
            })
            .Build();

    private sealed class BackgroundCallToTheUpstream(string baseUrl) : BackgroundService
    {
        public bool HadACurrentActivity { get; private set; }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            HadACurrentActivity = Activity.Current is not null;
            using var client = new HttpClient();
            using var response = await client.GetAsync($"{baseUrl}orders/sync", stoppingToken);
        }
    }

    private sealed class UpstreamThatRecordsTheTraceparent : IDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly TaskCompletionSource<string?> _traceparent = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public UpstreamThatRecordsTheTraceparent()
        {
            BaseUrl = $"http://localhost:{FreeTcpPort()}/";
            _listener.Prefixes.Add(BaseUrl);
            _listener.Start();
            _ = AnswerTheFirstRequest();
        }

        public string BaseUrl { get; }

        public Task<string?> TraceparentOfTheFirstRequest => _traceparent.Task;

        public void Dispose() => _listener.Close();

        private async Task AnswerTheFirstRequest()
        {
            try
            {
                var context = await _listener.GetContextAsync();
                _traceparent.TrySetResult(context.Request.Headers["traceparent"]);
                context.Response.StatusCode = 200;
                context.Response.Close();
            }
            catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException)
            {
                _traceparent.TrySetException(exception);
            }
        }

        private static int FreeTcpPort()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }
    }
}
