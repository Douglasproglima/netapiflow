using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetApiFlow.Instrumentation;
using NetApiFlow.Marking;
using NetApiFlow.Recording;
using NetApiFlow.TestSupport;
using Shouldly;
using Xunit;

namespace NetApiFlow.Tests.Marking;

public sealed record Order;

public interface IRepo<T>
{
    void Save(T item);
}

public sealed class Repo<T> : IRepo<T>
{
    public void Save(T item)
    {
    }
}

public class FlowInterceptorProxyTests
{
    public interface IWorker
    {
        void DoSync();

        int GetSync();

        void ThrowSync();

        Task DoTaskAsync(int delayMs);

        Task<int> GetTaskAsync(int delayMs);

        Task FaultTaskAsync();

        Task FaultWithTwoExceptionsAsync();

        Task<int[]> FaultWithTwoExceptionsOfTAsync();

        Task<string> TimeOutLikeHttpClientAsync();

        Task ReturnNullTaskAsync();

        Task<int> ReturnNullTaskOfTAsync();

        Task CancelTaskAsync();

        Task<int> CancelTaskOfTAsync();

        ValueTask CancelValueTaskAsync();

        ValueTask DoValueTaskAsync(int delayMs);

        ValueTask<int> GetValueTaskAsync(int delayMs);
    }

    public sealed class Worker : IWorker
    {
        public void DoSync()
        {
        }

        public int GetSync() => 42;

        public void ThrowSync() => throw new InvalidOperationException("sync boom");

        public async Task DoTaskAsync(int delayMs) => await Task.Delay(delayMs);

        public async Task<int> GetTaskAsync(int delayMs)
        {
            await Task.Delay(delayMs);
            return 42;
        }

        public Task FaultTaskAsync() => Task.FromException(new InvalidOperationException("task boom"));

        public TaskCompletionSource Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task? LastReturned { get; private set; }

        public Task FaultWithTwoExceptionsAsync()
        {
            var returned = Task.WhenAll(FaultWhenTheGateOpens(new InvalidOperationException("first")), FaultWhenTheGateOpens(new ArgumentException("second")));
            LastReturned = returned;
            return returned;
        }

        public Task<int[]> FaultWithTwoExceptionsOfTAsync()
        {
            var returned = Task.WhenAll(FaultWhenTheGateOpens<int>(new InvalidOperationException("first")), FaultWhenTheGateOpens<int>(new ArgumentException("second")));
            LastReturned = returned;
            return returned;
        }

        public Task<string> TimeOutLikeHttpClientAsync()
        {
            var returned = FaultWhenTheGateOpens<string>(new TaskCanceledException(
                "The request was canceled due to the configured HttpClient.Timeout of 100 seconds elapsing.",
                new TimeoutException("The operation was canceled.")));
            LastReturned = returned;
            return returned;
        }

        public Task ReturnNullTaskAsync() => null!;

        public Task<int> ReturnNullTaskOfTAsync() => null!;

        private async Task FaultWhenTheGateOpens(Exception exception)
        {
            await Gate.Task;
            throw exception;
        }

        private async Task<T> FaultWhenTheGateOpens<T>(Exception exception)
        {
            await Gate.Task;
            throw exception;
        }

        public Task CancelTaskAsync() => Task.FromCanceled(new CancellationToken(true));

        public Task<int> CancelTaskOfTAsync() => Task.FromCanceled<int>(new CancellationToken(true));

        public ValueTask CancelValueTaskAsync() => ValueTask.FromCanceled(new CancellationToken(true));

        public async ValueTask DoValueTaskAsync(int delayMs) => await Task.Delay(delayMs);

        public async ValueTask<int> GetValueTaskAsync(int delayMs)
        {
            await Task.Delay(delayMs);
            return 42;
        }
    }

    private static (FlowRecorder Recorder, FlowActivityListener Listener, string TraceId, Activity Root) Arrange()
    {
        var options = Options.Create(new NetApiFlowOptions());
        var recorder = new FlowRecorder(options);
        var listener = new FlowActivityListener(recorder, options, NullLoggerFactory.Instance);

        var root = new Activity("TestRoot");
        root.Start();
        var traceId = FlowTestRequest.Begin(recorder, root, "GET", "/api/test");

        return (recorder, listener, traceId, root);
    }

    [Fact]
    public void Invoke_SyncVoidMethod_ClosesSpanImmediately()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(new Worker(), ComponentType.Service);

        proxy.DoSync();

        var span = recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IWorker.DoSync));
        span.Status.ShouldBe(FlowStatus.Success);
        span.Component.ShouldBe($"{nameof(FlowInterceptorProxyTests)}.{nameof(Worker)}");
        span.DurationMicros.ShouldNotBeNull();
    }

    [Fact]
    public void Invoke_OnAGenericImplementation_NamesTheStepWithItsTypeArguments()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var proxy = FlowInterceptorProxy.Create<IRepo<Order>, Repo<Order>>(new Repo<Order>(), ComponentType.Repository);

        proxy.Save(new Order());

        recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IRepo<Order>.Save)).Component
            .ShouldBe("Repo<Order>");
    }

    [Fact]
    public void Invoke_SyncMethodWithReturnValue_ReturnsValueAndClosesSpan()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(new Worker(), ComponentType.Service);

        var result = proxy.GetSync();

        result.ShouldBe(42);
        recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IWorker.GetSync)).Status
            .ShouldBe(FlowStatus.Success);
    }

    [Fact]
    public void Invoke_WhenSyncMethodThrows_MarksSpanAsErrorAndRethrows()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(new Worker(), ComponentType.Service);

        Should.Throw<InvalidOperationException>(() => proxy.ThrowSync());

        var span = recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IWorker.ThrowSync));
        span.Status.ShouldBe(FlowStatus.Error);
        span.IsErrorOrigin.ShouldBeTrue();
    }

    [Fact]
    public async Task Invoke_TaskMethod_ClosesSpanWhenTaskCompletesReflectingRealDelay()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(new Worker(), ComponentType.Service);

        await proxy.DoTaskAsync(50);

        var span = recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IWorker.DoTaskAsync));
        span.Status.ShouldBe(FlowStatus.Success);
        span.DurationMicros.ShouldNotBeNull();
        span.DurationMicros!.Value.ShouldBeGreaterThanOrEqualTo(30_000);
    }

    [Fact]
    public async Task Invoke_TaskOfTMethod_ReturnsValueAndReflectsRealDelay()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(new Worker(), ComponentType.Service);

        var result = await proxy.GetTaskAsync(50);

        result.ShouldBe(42);
        var span = recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IWorker.GetTaskAsync));
        span.DurationMicros!.Value.ShouldBeGreaterThanOrEqualTo(30_000);
    }

    [Fact]
    public async Task Invoke_WhenTaskFaults_MarksSpanAsError()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(new Worker(), ComponentType.Service);

        await Should.ThrowAsync<InvalidOperationException>(() => proxy.FaultTaskAsync());

        var span = recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IWorker.FaultTaskAsync));
        span.Status.ShouldBe(FlowStatus.Error);
    }

    [Fact]
    public async Task Invoke_WhenTaskFaultsWithTwoExceptions_ReturnsBothAndRecordsTheOneTheAwaitThrows()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var target = new Worker();
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(target, ComponentType.Service);

        var throughTheProxy = proxy.FaultWithTwoExceptionsAsync();
        throughTheProxy.IsCompleted.ShouldBeFalse();
        target.Gate.SetResult();
        var thrownToTheCaller = await Record.ExceptionAsync(() => throughTheProxy);

        var withoutTheProxy = target.LastReturned!;
        withoutTheProxy.Exception!.InnerExceptions.Count.ShouldBe(2);
        throughTheProxy.Exception!.InnerExceptions.ShouldBe(withoutTheProxy.Exception.InnerExceptions);
        var span = recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IWorker.FaultWithTwoExceptionsAsync));
        span.ErrorType.ShouldBe(thrownToTheCaller!.GetType().FullName);
    }

    [Fact]
    public async Task Invoke_WhenTaskOfTFaultsWithTwoExceptions_ReturnsBothAndRecordsTheOneTheAwaitThrows()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var target = new Worker();
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(target, ComponentType.Service);

        var throughTheProxy = proxy.FaultWithTwoExceptionsOfTAsync();
        throughTheProxy.IsCompleted.ShouldBeFalse();
        target.Gate.SetResult();
        var thrownToTheCaller = await Record.ExceptionAsync(() => throughTheProxy);

        var withoutTheProxy = target.LastReturned!;
        withoutTheProxy.Exception!.InnerExceptions.Count.ShouldBe(2);
        throughTheProxy.Exception!.InnerExceptions.ShouldBe(withoutTheProxy.Exception.InnerExceptions);
        var span = recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IWorker.FaultWithTwoExceptionsOfTAsync));
        span.ErrorType.ShouldBe(thrownToTheCaller!.GetType().FullName);
    }

    [Fact]
    public async Task Invoke_WhenTheMethodReturnsANullTask_ReturnsTheNullAndClosesTheStep()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(new Worker(), ComponentType.Service);
        var thrownWithoutTheProxy = await Record.ExceptionAsync(async () => await new Worker().ReturnNullTaskAsync());

        var returned = proxy.ReturnNullTaskAsync();
        var thrownThroughTheProxy = await Record.ExceptionAsync(async () => await returned);

        returned.ShouldBeNull();
        thrownThroughTheProxy!.GetType().ShouldBe(thrownWithoutTheProxy!.GetType());
        var span = recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IWorker.ReturnNullTaskAsync));
        span.Status.ShouldBe(FlowStatus.Success);
        span.DurationMicros.ShouldNotBeNull();
    }

    [Fact]
    public async Task Invoke_WhenTheMethodReturnsANullTaskOfT_ReturnsTheNullAndClosesTheStep()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(new Worker(), ComponentType.Service);
        var thrownWithoutTheProxy = await Record.ExceptionAsync(async () => await new Worker().ReturnNullTaskOfTAsync());

        var returned = proxy.ReturnNullTaskOfTAsync();
        var thrownThroughTheProxy = await Record.ExceptionAsync(async () => await returned);

        returned.ShouldBeNull();
        thrownThroughTheProxy!.GetType().ShouldBe(thrownWithoutTheProxy!.GetType());
        var span = recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IWorker.ReturnNullTaskOfTAsync));
        span.Status.ShouldBe(FlowStatus.Success);
        span.DurationMicros.ShouldNotBeNull();
    }

    [Fact]
    public async Task Invoke_WhenTaskIsCanceled_ReturnsACanceledTaskAndClosesTheSpanAsTheCancellation()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(new Worker(), ComponentType.Service);

        var returned = proxy.CancelTaskAsync();
        await Should.ThrowAsync<TaskCanceledException>(() => returned);

        returned.IsCanceled.ShouldBeTrue();
        var span = recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IWorker.CancelTaskAsync));
        span.Status.ShouldBe(FlowStatus.Error);
        span.ErrorType.ShouldBe(typeof(TaskCanceledException).FullName);
    }

    [Fact]
    public async Task Invoke_WhenTheTaskIsCanceledByAnHttpClientTimeout_HandsTheCallerTheSameExceptionWithItsTimeout()
    {
        var (_, listener, _, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var target = new Worker();
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(target, ComponentType.Service);

        var throughTheProxy = proxy.TimeOutLikeHttpClientAsync();
        throughTheProxy.IsCompleted.ShouldBeFalse();
        target.Gate.SetResult();
        var thrownToTheCaller = await Record.ExceptionAsync(() => throughTheProxy);

        var thrownWithoutTheProxy = await Record.ExceptionAsync(() => target.LastReturned!);
        throughTheProxy.IsCanceled.ShouldBeTrue();
        thrownToTheCaller.ShouldBeSameAs(thrownWithoutTheProxy);
        thrownToTheCaller.ShouldBeOfType<TaskCanceledException>().InnerException.ShouldBeOfType<TimeoutException>();
    }

    [Fact]
    public async Task Invoke_WhenTaskOfTIsCanceled_ReturnsACanceledTaskAndClosesTheSpanAsTheCancellation()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(new Worker(), ComponentType.Service);

        var returned = proxy.CancelTaskOfTAsync();
        await Should.ThrowAsync<TaskCanceledException>(() => returned);

        returned.IsCanceled.ShouldBeTrue();
        var span = recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IWorker.CancelTaskOfTAsync));
        span.Status.ShouldBe(FlowStatus.Error);
        span.ErrorType.ShouldBe(typeof(TaskCanceledException).FullName);
    }

    [Fact]
    public async Task Invoke_WhenValueTaskIsCanceled_ReturnsACanceledTaskAndClosesTheSpanAsTheCancellation()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(new Worker(), ComponentType.Service);

        var returned = proxy.CancelValueTaskAsync();
        await Should.ThrowAsync<TaskCanceledException>(async () => await returned);

        returned.IsCanceled.ShouldBeTrue();
        var span = recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IWorker.CancelValueTaskAsync));
        span.Status.ShouldBe(FlowStatus.Error);
        span.ErrorType.ShouldBe(typeof(TaskCanceledException).FullName);
    }

    [Fact]
    public async Task Invoke_ValueTaskMethod_ClosesSpanWhenCompletes()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(new Worker(), ComponentType.Service);

        await proxy.DoValueTaskAsync(10);

        var span = recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IWorker.DoValueTaskAsync));
        span.Status.ShouldBe(FlowStatus.Success);
    }

    [Fact]
    public async Task Invoke_ValueTaskOfTMethod_ReturnsValueAndReflectsRealDelay()
    {
        var (recorder, listener, traceId, root) = Arrange();
        using var _ = listener;
        using var __ = root;
        var proxy = FlowInterceptorProxy.Create<IWorker, Worker>(new Worker(), ComponentType.Service);

        var result = await proxy.GetValueTaskAsync(50);

        result.ShouldBe(42);
        var span = recorder.GetActiveTrace(traceId)!.Spans.Single(s => s.Operation == nameof(IWorker.GetValueTaskAsync));
        span.DurationMicros!.Value.ShouldBeGreaterThanOrEqualTo(30_000);
    }
}
