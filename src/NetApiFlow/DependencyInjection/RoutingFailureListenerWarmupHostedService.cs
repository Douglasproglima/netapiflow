using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetApiFlow.Instrumentation;

namespace NetApiFlow.DependencyInjection;

internal sealed partial class RoutingFailureListenerWarmupHostedService(
    RoutingFailureListener listener,
    ILogger<RoutingFailureListenerWarmupHostedService> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            listener.Start();
        }
        catch (Exception exception)
        {
            Log.StartFailed(logger, exception);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static partial class Log
    {
        [LoggerMessage(EventId = 13747146, EventName = "StartFailed", Level = LogLevel.Warning, Message = "NetApiFlow: could not start the routing listener. A request that no endpoint matches appears when it ends, and not as soon as routing fails.")]
        public static partial void StartFailed(ILogger logger, Exception exception);
    }
}
