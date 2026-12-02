using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetApiFlow.Domain;

namespace NetApiFlow.Benchmarks;

internal static class BenchmarkHost
{
    public const int StepsPerRequest = 250;

    public static TestServer Start(Action<NetApiFlowOptions>? configureNetApiFlow, string pathBase, bool silentLogging = false)
    {
        var host = Host.CreateDefaultBuilder()
            .ConfigureLogging(logging =>
            {
                logging.ClearProviders();
                if (!silentLogging)
                {
                    logging.AddProvider(new CriticalOnlyLoggerProvider());
                }
            })
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    if (configureNetApiFlow is not null)
                    {
                        services.AddNetApiFlow(configureNetApiFlow);
                    }
                });
                webBuilder.Configure(app =>
                {
                    if (pathBase.Length > 0)
                    {
                        app.UsePathBase(pathBase);
                    }

                    app.UseRouting();
                    app.UseEndpoints(MapEndpoints);
                });
            })
            .Start();

        return host.GetTestServer();
    }

    public static void FailUnlessTheStepsAreRecorded(TestServer server, string path, int expectedSteps)
    {
        var store = server.Services.GetRequiredService<ITraceStore>();
        var tracesBefore = CountTraces(store);
        using var client = server.CreateClient();
        using var response = client.GetAsync(path).GetAwaiter().GetResult();
        var recorded = WaitForTheStepsOfTheNewTrace(store, tracesBefore);
        if (recorded < expectedSteps)
        {
            throw new InvalidOperationException(
                $"GET {path} recorded {recorded} steps and at least {expectedSteps} were expected. " +
                "A host that does not record the steps measures a cost that leaves out recording them.");
        }
    }

    public static void FailUnlessATraceIsRecorded(TestServer server, string path)
    {
        var store = server.Services.GetRequiredService<ITraceStore>();
        var tracesBefore = CountTraces(store);
        using var client = server.CreateClient();
        using var response = client.GetAsync(path).GetAwaiter().GetResult();
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (CountTraces(store) > tracesBefore)
            {
                return;
            }

            Thread.Sleep(50);
        }

        throw new InvalidOperationException(
            $"GET {path} recorded no trace. A host that does not record the request measures a cost that leaves out recording it.");
    }

    private static int CountTraces(ITraceStore store) =>
        store.QueryAsync(new TraceQuery { PageSize = 1 }, CancellationToken.None).AsTask().GetAwaiter().GetResult().TotalCount;

    private static int WaitForTheStepsOfTheNewTrace(ITraceStore store, int tracesBefore)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            var page = store.QueryAsync(new TraceQuery { PageSize = 1 }, CancellationToken.None).AsTask().GetAwaiter().GetResult();
            if (page.TotalCount > tracesBefore)
            {
                var detail = store.GetAsync(page.Items[0].TraceId, CancellationToken.None).AsTask().GetAwaiter().GetResult();
                return detail?.Spans.Count ?? 0;
            }

            Thread.Sleep(50);
        }

        return 0;
    }

    private static void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/simple", () => Results.Ok());
        endpoints.MapGet("/excluded", () => Results.Ok());
        endpoints.MapGet("/nested", async () =>
        {
            using var controller = Flow.Step("OrdersController", "Get", ComponentType.Controller);
            using var service = Flow.Step("OrderService", "Process", ComponentType.Service);
            using var repository = Flow.Step("OrderRepository", "FindAsync", ComponentType.Repository);
            using var database = Flow.Step("Database", "SELECT orders", ComponentType.Database);
            await Task.Yield();
            return Results.Ok();
        });
        endpoints.MapGet("/steps", () =>
        {
            RunSequentialSteps();
            return Results.Ok();
        });
    }

    public static void RunSequentialSteps()
    {
        for (var step = 0; step < StepsPerRequest; step++)
        {
            using var openStep = Flow.Step("OrderService", "Process", ComponentType.Service);
        }
    }
}
