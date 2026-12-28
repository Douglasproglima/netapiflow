using System.Data.Common;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NetApiFlow.Instrumentation;

namespace NetApiFlow.EntityFrameworkCore;

internal sealed class CommandsBeingRead
{
    private readonly ConditionalWeakTable<DbContext, Activity> _lastOfTheSave = new();
    private readonly ConditionalWeakTable<object, Queries> _queriesByStepAbove = new();
    private readonly ConditionalWeakTable<DbDataReader, Queries> _queriesByReader = new();
    private readonly EventHandler<SavedChangesEventArgs> _forgetTheSave;

    public CommandsBeingRead()
    {
        _forgetTheSave = (context, _) => CommandStarted(context as DbContext);
    }

    public void CommandStarted(DbContext? context)
    {
        if (context is not null)
        {
            _lastOfTheSave.Remove(context);
        }
    }

    public void Opened(CommandExecutedEventData eventData, Activity closedStep, DbDataReader reader)
    {
        if (eventData.CommandSource == CommandSource.SaveChanges)
        {
            if (eventData.Context is { } context)
            {
                _lastOfTheSave.AddOrUpdate(context, closedStep);
                context.SavedChanges -= _forgetTheSave;
                context.SavedChanges += _forgetTheSave;
            }
        }
        else if (StepAbove() is { } above)
        {
            var queries = _queriesByStepAbove.GetValue(above, _ => new Queries());
            queries.Add(reader, closedStep);
            _queriesByReader.AddOrUpdate(reader, queries);
        }
    }

    public void Disposed(DbDataReader reader)
    {
        if (_queriesByReader.TryGetValue(reader, out var queries))
        {
            queries.Remove(reader);
            _queriesByReader.Remove(reader);
        }
    }

    public Activity? TakeTheOneOfTheSave(DbContext context)
    {
        if (!_lastOfTheSave.TryGetValue(context, out var step))
        {
            return null;
        }

        _lastOfTheSave.Remove(context);
        return step.Parent == Activity.Current ? step : null;
    }

    public Activity? TakeTheOnlyQuery() =>
        StepAbove() is { } above && _queriesByStepAbove.TryGetValue(above, out var queries) ? queries.TakeTheOnlyOne() : null;

    private static object? StepAbove() => (object?)Activity.Current ?? FlowTraceResolver.ForCurrentActivity();

    private sealed class Queries
    {
        private readonly List<(DbDataReader Reader, Activity Step)> _open = [];

        public void Add(DbDataReader reader, Activity step)
        {
            lock (_open)
            {
                _open.Add((reader, step));
            }
        }

        public void Remove(DbDataReader reader)
        {
            lock (_open)
            {
                _open.RemoveAll(query => ReferenceEquals(query.Reader, reader));
            }
        }

        public Activity? TakeTheOnlyOne()
        {
            lock (_open)
            {
                if (_open.Count != 1)
                {
                    return null;
                }

                var only = _open[0].Step;
                _open.Clear();
                return only;
            }
        }
    }
}
