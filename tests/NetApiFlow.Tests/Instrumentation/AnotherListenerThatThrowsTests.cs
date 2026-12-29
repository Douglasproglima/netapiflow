using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetApiFlow.Instrumentation;
using NetApiFlow.Recording;
using NetApiFlow.TestSupport;
using Shouldly;
using Xunit;

namespace NetApiFlow.Tests.Instrumentation;

public sealed class AnotherListenerThatThrowsTests
{
    private const string Operation = "Reserve";
    private const int UnitsReserved = 3;

    public enum ListenerFailure
    {
        WhenTheStepStarts,
        WhenTheStepStops,
    }

    public enum ListenerOrder
    {
        RegisteredBeforeNetApiFlow,
        RegisteredAfterNetApiFlow,
    }

    [Theory]
    [InlineData(ListenerFailure.WhenTheStepStarts, ListenerOrder.RegisteredBeforeNetApiFlow)]
    [InlineData(ListenerFailure.WhenTheStepStarts, ListenerOrder.RegisteredAfterNetApiFlow)]
    [InlineData(ListenerFailure.WhenTheStepStops, ListenerOrder.RegisteredBeforeNetApiFlow)]
    [InlineData(ListenerFailure.WhenTheStepStops, ListenerOrder.RegisteredAfterNetApiFlow)]
    public void Step_WhenAnotherListenerThrows_ReturnsWhatTheCallReturnsAndRecordsTheStep(ListenerFailure failure, ListenerOrder order)
    {
        var component = $"Stock{Guid.NewGuid():N}";
        var withoutNetApiFlow = ReserveStock(component);
        var options = Options.Create(new NetApiFlowOptions());
        var recorder = new FlowRecorder(options);
        using var registeredBefore = order == ListenerOrder.RegisteredBeforeNetApiFlow ? ListenerThatThrows(component, failure) : null;
        using var netApiFlow = new FlowActivityListener(recorder, options, NullLoggerFactory.Instance);
        using var registeredAfter = order == ListenerOrder.RegisteredAfterNetApiFlow ? ListenerThatThrows(component, failure) : null;
        using var request = new Activity("TestRoot").Start();
        var traceId = FlowTestRequest.Begin(recorder, request);

        var withNetApiFlow = ReserveStock(component);

        withNetApiFlow.ShouldBe(withoutNetApiFlow);
        Activity.Current.ShouldBeSameAs(request);
        var step = recorder.GetActiveTrace(traceId)!.Spans.ShouldHaveSingleItem();
        step.Component.ShouldBe(component);
        step.Status.ShouldBe(FlowStatus.Success);
        step.DurationMicros.ShouldNotBeNull();
    }

    private static int ReserveStock(string component)
    {
        using var step = Flow.Step(component, Operation, ComponentType.Service);
        return UnitsReserved;
    }

    private static ActivityListener ListenerThatThrows(string component, ListenerFailure failure)
    {
        var stepName = $"{component}.{Operation}";
        void ThrowFor(Activity activity)
        {
            if (activity.OperationName == stepName)
            {
                throw new InvalidOperationException("A listener of another package failed.");
            }
        }

        var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == FlowActivitySource.Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> creation) =>
                creation.Name == stepName ? ActivitySamplingResult.AllData : ActivitySamplingResult.None,
            ActivityStarted = failure == ListenerFailure.WhenTheStepStarts ? ThrowFor : null,
            ActivityStopped = failure == ListenerFailure.WhenTheStepStops ? ThrowFor : null,
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }
}
