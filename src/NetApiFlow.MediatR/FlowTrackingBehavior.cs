using MediatR;
using NetApiFlow.Instrumentation;

namespace NetApiFlow.MediatR;

/// <summary>Wraps every MediatR request handler execution in a <see cref="ComponentType.UseCase"/> step.</summary>
public sealed class FlowTrackingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly string StepComponent = ReadableTypeName.Of(typeof(TRequest));

    /// <inheritdoc />
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        using var step = Flow.Step(StepComponent, "Handle", ComponentType.UseCase);

        try
        {
            return await next(cancellationToken);
        }
        catch (Exception ex)
        {
            step.MarkError(ex);
            throw;
        }
    }
}
