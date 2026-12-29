using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetApiFlow.Instrumentation;
using NetApiFlow.MediatR;
using NetApiFlow.Recording;
using NetApiFlow.TestSupport;
using Shouldly;
using Xunit;

namespace NetApiFlow.Tests.MediatR;

public sealed record Ping(string Message) : IRequest<string>;

public sealed class PingHandler : IRequestHandler<Ping, string>
{
    public Task<string> Handle(Ping request, CancellationToken cancellationToken) => Task.FromResult(request.Message);
}

public static class CreateOrder
{
    public sealed record Command : IRequest<string>;

    public sealed class Handler : IRequestHandler<Command, string>
    {
        public Task<string> Handle(Command request, CancellationToken cancellationToken) => Task.FromResult("created");
    }
}

public static class CancelOrder
{
    public sealed record Command : IRequest<string>;

    public sealed class Handler : IRequestHandler<Command, string>
    {
        public Task<string> Handle(Command request, CancellationToken cancellationToken) => Task.FromResult("canceled");
    }
}

public class FlowTrackingBehaviorTests
{
    [Fact]
    public async Task Handle_TwoNestedRequestsWithTheSameName_NamesEachStepWithItsOuterType()
    {
        var options = Options.Create(new NetApiFlowOptions());
        var recorder = new FlowRecorder(options);
        using var listener = new FlowActivityListener(recorder, options, NullLoggerFactory.Instance);

        using var root = new Activity("TestRoot");
        root.Start();
        var traceId = FlowTestRequest.Begin(recorder, root, "POST", "/api/orders");

        var services = new ServiceCollection();
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<PingHandler>());
        services.AddNetApiFlowMediatR();
        using var provider = services.BuildServiceProvider();

        var mediator = provider.GetRequiredService<IMediator>();
        await mediator.Send(new CreateOrder.Command());
        await mediator.Send(new CancelOrder.Command());

        recorder.GetActiveTrace(traceId)!.Spans
            .Where(s => s.Type == ComponentType.UseCase)
            .Select(s => s.Component)
            .ShouldBe(["CreateOrder.Command", "CancelOrder.Command"]);
    }

    [Fact]
    public async Task Handle_WrapsHandlerExecution_RecordsUseCaseSpan()
    {
        var options = Options.Create(new NetApiFlowOptions());
        var recorder = new FlowRecorder(options);
        using var listener = new FlowActivityListener(recorder, options, NullLoggerFactory.Instance);

        using var root = new Activity("TestRoot");
        root.Start();
        var traceId = FlowTestRequest.Begin(recorder, root, "GET", "/api/test");

        var services = new ServiceCollection();
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<PingHandler>());
        services.AddNetApiFlowMediatR();
        using var provider = services.BuildServiceProvider();

        var mediator = provider.GetRequiredService<IMediator>();
        var result = await mediator.Send(new Ping("hello"));

        result.ShouldBe("hello");
        var span = recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Type == ComponentType.UseCase);
        span.Component.ShouldBe(nameof(Ping));
        span.Status.ShouldBe(FlowStatus.Success);
    }
}
