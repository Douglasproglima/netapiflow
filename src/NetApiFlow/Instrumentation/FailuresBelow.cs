using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace NetApiFlow.Instrumentation;

internal sealed class FailuresBelow
{
    private const int MaxRememberedPerStep = 64;
    private const int MaxExceptionsInspected = 32;

    private static readonly ConditionalWeakTable<Activity, FailuresBelow> ByStepAbove = new();

    private readonly List<Predicate<Exception>> _failures = [];

    public static void Report(Activity failedStep, Predicate<Exception> isThatFailure)
    {
        for (var above = failedStep.Parent; above is not null; above = above.Parent)
        {
            ByStepAbove.GetValue(above, _ => new FailuresBelow()).Remember(isThatFailure);
        }
    }

    public static bool Explains(Activity step, Exception exception) =>
        ByStepAbove.TryGetValue(step, out var below) && below.Recognizes(exception);

    private void Remember(Predicate<Exception> isThatFailure)
    {
        lock (_failures)
        {
            if (_failures.Count == MaxRememberedPerStep)
            {
                _failures.RemoveAt(0);
            }

            _failures.Add(isThatFailure);
        }
    }

    private bool Recognizes(Exception exception)
    {
        lock (_failures)
        {
            return CarriedBy(exception).Any(candidate => _failures.Exists(isThatFailure => isThatFailure(candidate)));
        }
    }

    private static IEnumerable<Exception> CarriedBy(Exception exception)
    {
        var pending = new Queue<Exception>([exception]);
        for (var inspected = 0; inspected < MaxExceptionsInspected && pending.TryDequeue(out var current); inspected++)
        {
            yield return current;
            if (current is AggregateException aggregate)
            {
                foreach (var inner in aggregate.InnerExceptions)
                {
                    pending.Enqueue(inner);
                }
            }
            else if (current.InnerException is { } inner)
            {
                pending.Enqueue(inner);
            }
        }
    }
}
