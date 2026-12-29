using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NetApiFlow.Instrumentation;

namespace NetApiFlow.Marking;

internal class FlowInterceptorProxy : DispatchProxy
{
    private const string OnlyCreatedFromDynamicCodeEntryPoints =
        "This proxy only exists when it was created through FlowInterceptorProxy.Create, which requires dynamic code, so a Native AOT caller already got that warning. The wrapped methods have no generic constraint and no reflection requirement.";

    private static readonly MethodInfo WrapTaskGenericMethod = typeof(FlowInterceptorProxy)
        .GetMethod(nameof(WrapTaskGeneric), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly MethodInfo WrapValueTaskGenericMethod = typeof(FlowInterceptorProxy)
        .GetMethod(nameof(WrapValueTaskGeneric), BindingFlags.NonPublic | BindingFlags.Static)!;

    private object _target = null!;
    private string _component = null!;
    private ComponentType _componentType;

    internal object Target => _target;

    [RequiresDynamicCode("DispatchProxy emits a new type at run time.")]
    public static TInterface Create<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TInterface, TImplementation>(TImplementation target, ComponentType componentType)
        where TInterface : class
        where TImplementation : notnull, TInterface
    {
        object proxyObject = Create<TInterface, FlowInterceptorProxy>()!;
        var proxy = (FlowInterceptorProxy)proxyObject;
        proxy._target = target;
        proxy._component = ReadableTypeName.Of(typeof(TImplementation));
        proxy._componentType = componentType;
        return (TInterface)proxyObject;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2060", Justification = OnlyCreatedFromDynamicCodeEntryPoints)]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = OnlyCreatedFromDynamicCodeEntryPoints)]
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);

        var activityToRestoreAfterTheSynchronousCall = Activity.Current;
        var step = Flow.Step(_component, targetMethod.Name, _componentType);

        object? result;
        try
        {
            result = targetMethod.Invoke(_target, args);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            step.MarkError(ex.InnerException);
            step.Dispose();
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }

        var returnType = targetMethod.ReturnType;
        var returnedNothingToWaitFor = returnType == typeof(void) || result is null;

        if (returnedNothingToWaitFor)
        {
            step.Dispose();
            return result;
        }

        if (returnType == typeof(Task))
        {
            var wrapped = WrapTask((Task)result!, step);
            Activity.Current = activityToRestoreAfterTheSynchronousCall;
            return wrapped;
        }

        if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
        {
            var elementType = returnType.GetGenericArguments()[0];
            var wrapped = WrapTaskGenericMethod.MakeGenericMethod(elementType).Invoke(null, [result, step]);
            Activity.Current = activityToRestoreAfterTheSynchronousCall;
            return wrapped;
        }

        if (returnType == typeof(ValueTask))
        {
#pragma warning disable CA2012 // The boxed ValueTask from reflection is passed straight through to WrapValueTask, which consumes it exactly once via AsTask().
            var wrapped = WrapValueTask((ValueTask)result!, step);
#pragma warning restore CA2012
            Activity.Current = activityToRestoreAfterTheSynchronousCall;
            return wrapped;
        }

        if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(ValueTask<>))
        {
            var elementType = returnType.GetGenericArguments()[0];
            var wrapped = WrapValueTaskGenericMethod.MakeGenericMethod(elementType).Invoke(null, [result, step]);
            Activity.Current = activityToRestoreAfterTheSynchronousCall;
            return wrapped;
        }

        step.Dispose();
        return result;
    }

    private static Task WrapTask(Task task, FlowStep step)
    {
        if (task.IsCompleted)
        {
            CloseSpan(task, step);
            return task;
        }

        return task.ContinueWith(
                static (completed, stepToClose) =>
                {
                    CloseSpan(completed, (FlowStep)stepToClose!);
                    return completed;
                },
                step,
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default)
            .Unwrap();
    }

    private static Task<T> WrapTaskGeneric<T>(Task<T> task, FlowStep step)
    {
        if (task.IsCompleted)
        {
            CloseSpan(task, step);
            return task;
        }

        return task.ContinueWith(
                static (completed, stepToClose) =>
                {
                    CloseSpan(completed, (FlowStep)stepToClose!);
                    return completed;
                },
                step,
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default)
            .Unwrap();
    }

    private static ValueTask WrapValueTask(ValueTask valueTask, FlowStep step)
    {
        var materializedTask = valueTask.AsTask();
        return new ValueTask(WrapTask(materializedTask, step));
    }

    private static ValueTask<T> WrapValueTaskGeneric<T>(ValueTask<T> valueTask, FlowStep step)
    {
        var materializedTask = valueTask.AsTask();
        return new ValueTask<T>(WrapTaskGeneric(materializedTask, step));
    }

    private static void CloseSpan(Task task, FlowStep step)
    {
        if (task.IsFaulted && task.Exception is not null)
        {
            var exceptionTheAwaitThrows = task.Exception.InnerExceptions[0];
            step.MarkError(exceptionTheAwaitThrows);
        }
        else if (task.IsCanceled)
        {
            step.MarkError(CancellationOf(task));
        }

        step.Dispose();
    }

    private static OperationCanceledException CancellationOf(Task canceled)
    {
        try
        {
            canceled.GetAwaiter().GetResult();
        }
        catch (OperationCanceledException cancellation)
        {
            return cancellation;
        }

        return new TaskCanceledException(canceled);
    }
}
