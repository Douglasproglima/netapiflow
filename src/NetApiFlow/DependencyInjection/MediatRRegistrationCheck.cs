using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace NetApiFlow.DependencyInjection;

internal sealed partial class MediatRRegistrationCheck(
    IServiceCollection services,
    IOptions<NetApiFlowOptions> options,
    ILogger<MediatRRegistrationCheck> logger) : IHostedService
{
    private const string MediatorType = "MediatR.IMediator";
    private const string StepOfEachMediatRRequest = "NetApiFlow.MediatR.FlowTrackingBehavior`2";

    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (options.Value.Enabled && services.Any(IsTheMediator) && !services.Any(IsTheStepOfEachMediatRRequest))
            {
                Log.AddNetApiFlowMediatRMissing(logger);
            }
        }
        catch (Exception exception)
        {
            Log.CheckFailed(logger, exception);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static bool IsTheMediator(ServiceDescriptor descriptor) => descriptor.ServiceType.FullName == MediatorType;

    private static bool IsTheStepOfEachMediatRRequest(ServiceDescriptor descriptor) =>
        !descriptor.IsKeyedService && descriptor.ImplementationType?.FullName == StepOfEachMediatRRequest;

    private static partial class Log
    {
        [LoggerMessage(
            EventId = 1749263018,
            EventName = "AddNetApiFlowMediatRMissing",
            Level = LogLevel.Information,
            Message = "NetApiFlow: MediatR is registered, but AddNetApiFlowMediatR() was not called, so no request that MediatR handles records its UseCase step. Install the NetApiFlow.MediatR package and call builder.Services.AddNetApiFlowMediatR().")]
        public static partial void AddNetApiFlowMediatRMissing(ILogger logger);

        [LoggerMessage(EventId = 1104412306, EventName = "CheckFailed", Level = LogLevel.Warning, Message = "NetApiFlow: could not check whether MediatR is registered without AddNetApiFlowMediatR().")]
        public static partial void CheckFailed(ILogger logger, Exception exception);
    }
}
