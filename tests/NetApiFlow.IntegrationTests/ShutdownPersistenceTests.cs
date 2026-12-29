using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetApiFlow.Domain;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class ShutdownPersistenceTests
{
    private const int FinishedBeforeTheStop = 8;
    private const int InFlightAtTheStop = 3;
    private static readonly TimeSpan SaveDuration = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan InFlightRequestDuration = TimeSpan.FromMilliseconds(700);

    public static TheoryData<string, bool> Setups()
    {
        var data = new TheoryData<string, bool>();
        foreach (var stopConcurrently in new[] { false, true })
        {
            foreach (var setup in new[] { "WebApplication", "Startup class", "web.ConfigureServices", "host.ConfigureServices before the web host", "host.ConfigureServices after the web host" })
            {
                data.Add(setup, stopConcurrently);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Setups))]
    public async Task StopAsync_WithTracesInTheQueueAndRequestsInFlight_SavesAllOfThem(string setup, bool stopConcurrently)
    {
        var store = new SlowTraceStore(SaveDuration);
        using var host = Build(setup, new AppServices(store, stopConcurrently));
        await host.StartAsync();
        using var client = new HttpClient { BaseAddress = AddressOf(host) };

        var finished = new List<string>();
        for (var i = 0; i < FinishedBeforeTheStop; i++)
        {
            using var response = await client.GetAsync("/finished");
            finished.Add(TraceIdOf(response));
        }

        var inFlight = Enumerable.Range(0, InFlightAtTheStop).Select(_ => client.GetAsync("/in-flight")).ToList();
        await Task.Delay(TimeSpan.FromMilliseconds(400));
        var stopping = host.StopAsync();
        var responses = await Task.WhenAll(inFlight);
        await stopping;

        var expected = finished.Concat(responses.Select(TraceIdOf)).ToList();
        foreach (var response in responses)
        {
            response.Dispose();
        }

        store.Saved.ShouldBe(expected, ignoreOrder: true);
    }

    private static IHost Build(string setup, AppServices services) => setup switch
    {
        "WebApplication" => WithWebApplication(services),
        "Startup class" => WithTheGenericHost(services, web =>
        {
            web.ConfigureServices(services.AddTheTestDoubles);
            web.UseStartup<StartupClass>();
            web.UseSetting(WebHostDefaults.ApplicationKey, typeof(ShutdownPersistenceTests).Assembly.GetName().Name);
        }),
        "web.ConfigureServices" => WithTheGenericHost(services, web =>
        {
            web.ConfigureServices(collection =>
            {
                collection.AddRouting();
                services.AddAll(collection);
            });
            web.Configure(MapTheApp);
        }),
        "host.ConfigureServices before the web host" => WithTheGenericHost(services, WebWithRoutingOnly, servicesBeforeTheWebHost: true),
        "host.ConfigureServices after the web host" => WithTheGenericHost(services, WebWithRoutingOnly, servicesBeforeTheWebHost: false),
        _ => throw new ArgumentOutOfRangeException(nameof(setup), setup, null),
    };

    private static WebApplication WithWebApplication(AppServices services)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.SetMinimumLevel(LogLevel.Critical);
        services.AddAll(builder.Services);
        var app = builder.Build();
        MapTheEndpoints(app);
        return app;
    }

    private static IHost WithTheGenericHost(AppServices services, Action<IWebHostBuilder> configureWeb, bool? servicesBeforeTheWebHost = null)
    {
        var builder = Host.CreateDefaultBuilder()
            .UseEnvironment(Environments.Production)
            .ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Critical));
        if (servicesBeforeTheWebHost == true)
        {
            builder.ConfigureServices(services.AddAll);
        }

        builder.ConfigureWebHostDefaults(web =>
        {
            web.UseUrls("http://127.0.0.1:0");
            configureWeb(web);
        });
        if (servicesBeforeTheWebHost == false)
        {
            builder.ConfigureServices(services.AddAll);
        }

        return builder.Build();
    }

    private static void WebWithRoutingOnly(IWebHostBuilder web)
    {
        web.ConfigureServices(collection => collection.AddRouting());
        web.Configure(MapTheApp);
    }

    private static void MapTheApp(IApplicationBuilder app)
    {
        app.UseRouting();
        app.UseEndpoints(MapTheEndpoints);
    }

    private static void MapTheEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/finished", () => "ok");
        endpoints.MapGet("/in-flight", async () =>
        {
            await Task.Delay(InFlightRequestDuration);
            return "ok";
        });
    }

    private static Uri AddressOf(IHost host) =>
        new(host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single());

    private static string TraceIdOf(HttpResponseMessage response) => response.Headers.GetValues("X-NetApiFlow-TraceId").Single();

    private sealed record AppServices(SlowTraceStore Store, bool StopConcurrently)
    {
        public void AddTheTestDoubles(IServiceCollection services)
        {
            services.Configure<HostOptions>(options => options.ServicesStopConcurrently = StopConcurrently);
            services.AddSingleton<ITraceStore>(Store);
        }

        public void AddAll(IServiceCollection services)
        {
            AddTheTestDoubles(services);
            services.AddNetApiFlow(options => options.EmitTraceIdHeader = true);
        }

        public void AddAll(HostBuilderContext context, IServiceCollection services) => AddAll(services);
    }

    private sealed class StartupClass
    {
        public static void ConfigureServices(IServiceCollection services)
        {
            services.AddRouting();
            services.AddNetApiFlow(options => options.EmitTraceIdHeader = true);
        }

        public static void Configure(IApplicationBuilder app) => MapTheApp(app);
    }

    private sealed class SlowTraceStore(TimeSpan saveDuration) : ITraceStore
    {
        private readonly ConcurrentQueue<string> _saved = new();

        public IReadOnlyCollection<string> Saved => _saved.ToArray();

        public async ValueTask SaveAsync(FlowTrace trace, IReadOnlyList<FlowSpan> spans, CancellationToken cancellationToken)
        {
            await Task.Delay(saveDuration, cancellationToken);
            _saved.Enqueue(trace.TraceId);
        }

        public ValueTask<FlowTraceDetail?> GetAsync(string traceId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<PagedResult<FlowTraceSummary>> QueryAsync(TraceQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<IReadOnlyList<ComponentStat>> GetComponentStatsAsync(StatsQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<TraceStats> GetTraceStatsAsync(StatsQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<IReadOnlyList<RouteStat>> GetRouteStatsAsync(StatsQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<ArchitectureMap> GetArchitectureMapAsync(string method, string routeTemplate, StatsQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<FlowTraceDetail?> GetLastSuccessfulAsync(string method, string routeTemplate, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<int> ApplyRetentionAsync(RetentionPolicy policy, CancellationToken cancellationToken) => ValueTask.FromResult(0);
    }
}
