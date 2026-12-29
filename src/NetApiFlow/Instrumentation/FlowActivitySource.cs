using System.Diagnostics;

namespace NetApiFlow.Instrumentation;

/// <summary>The single <see cref="ActivitySource"/> used for every span NetApiFlow records.</summary>
internal static class FlowActivitySource
{
    public const string Name = "NetApiFlow";

    public static readonly ActivitySource Source = new(Name);

    private static readonly object ListenersLock = new();
    private static FlowActivityListener[] _listeners = [];
    private static int _registeredListeners;
    private static int _enabledListeners;

    public static bool EveryRegisteredListenerIsDisabled =>
        Volatile.Read(ref _registeredListeners) > 0 && Volatile.Read(ref _enabledListeners) == 0;

    public static void RegisterListener(FlowActivityListener listener, bool enabled)
    {
        lock (ListenersLock)
        {
            _listeners = [.. _listeners, listener];
        }

        Interlocked.Increment(ref _registeredListeners);
        if (enabled)
        {
            Interlocked.Increment(ref _enabledListeners);
        }
    }

    public static void UnregisterListener(FlowActivityListener listener, bool enabled)
    {
        lock (ListenersLock)
        {
            _listeners = Array.FindAll(_listeners, registered => !ReferenceEquals(registered, listener));
        }

        Interlocked.Decrement(ref _registeredListeners);
        if (enabled)
        {
            Interlocked.Decrement(ref _enabledListeners);
        }
    }

    public static Activity? RecoverStartInterruptedByAnotherListener(Activity? parentOfTheStep, Exception exception)
    {
        var current = Activity.Current;
        var startedStep = current is not null && current.Source == Source && current.Parent == parentOfTheStep ? current : null;
        foreach (var listener in Volatile.Read(ref _listeners))
        {
            listener.RecoverStartInterruptedByAnotherListener(startedStep, exception);
        }

        return startedStep;
    }

    public static void RecoverStopInterruptedByAnotherListener(Activity step, Exception exception)
    {
        if (Activity.Current == step)
        {
            Activity.Current = step.Parent;
        }

        foreach (var listener in Volatile.Read(ref _listeners))
        {
            listener.RecoverStopInterruptedByAnotherListener(step, exception);
        }
    }
}
