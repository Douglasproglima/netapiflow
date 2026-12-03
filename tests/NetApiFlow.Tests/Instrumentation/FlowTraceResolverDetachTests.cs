using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Options;
using NetApiFlow.Instrumentation;
using NetApiFlow.Recording;
using NetApiFlow.TestSupport;
using Shouldly;
using Xunit;

namespace NetApiFlow.Tests.Instrumentation;

public class FlowTraceResolverDetachTests
{
    [Fact]
    public void Detach_ForAContextCapturedDuringTheRequest_StopsHoldingTheServerActivity()
    {
        var (capturedContext, serverActivity) = CaptureTheContextOfARequestThatEnds();

        CollectEverything();

        serverActivity.TryGetTarget(out _).ShouldBeFalse();
        GC.KeepAlive(capturedContext);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (ExecutionContext Context, WeakReference<Activity> ServerActivity) CaptureTheContextOfARequestThatEnds()
    {
        var recorder = new FlowRecorder(Options.Create(new NetApiFlowOptions()));
        var serverActivity = new Activity("ServerRequest");
        serverActivity.Start();
        FlowTestRequest.Begin(recorder, serverActivity);
        var activityOfTheCaller = Activity.Current;
        Activity.Current = null;
        var captured = ExecutionContext.Capture()!;
        Activity.Current = activityOfTheCaller;

        FlowTraceResolver.Detach();
        serverActivity.Stop();

        return (captured, new WeakReference<Activity>(serverActivity));
    }

    private static void CollectEverything()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
