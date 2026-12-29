using System.Data.Common;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NetApiFlow.Instrumentation;

namespace NetApiFlow.EntityFrameworkCore;

internal sealed partial class LateDatabaseErrors :
    IHostedService, IDisposable, IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
{
    private readonly CommandsBeingRead _beingRead;
    private readonly Action<Activity, Exception>? _correct;
    private readonly ILogger _logger;
    private readonly List<IDisposable> _subscriptions = [];

    public LateDatabaseErrors(IServiceProvider services)
        : this(
            services.GetRequiredService<FlowDbCommandInterceptor>().BeingRead,
            services.GetService<FlowActivityListener>() is { } listener ? listener.CorrectClosedStep : null,
            services.GetService<ILogger<LateDatabaseErrors>>() ?? NullLogger<LateDatabaseErrors>.Instance)
    {
    }

    internal LateDatabaseErrors(CommandsBeingRead beingRead, Action<Activity, Exception>? correct, ILogger logger)
    {
        _beingRead = beingRead;
        _correct = correct;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (_correct is not null)
        {
            Keep(DiagnosticListener.AllListeners.Subscribe(this));
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void Dispose()
    {
        lock (_subscriptions)
        {
            _subscriptions.ForEach(subscription => subscription.Dispose());
            _subscriptions.Clear();
        }
    }

    public void OnNext(DiagnosticListener value)
    {
        if (value.Name == DbLoggerCategory.Name)
        {
            Keep(value.Subscribe(this, IsAFailureAfterTheCommand));
        }
    }

    public void OnNext(KeyValuePair<string, object?> value)
    {
        try
        {
            switch (value.Value)
            {
                case DbContextErrorEventData { Context: { } context } failedSave when value.Key == CoreEventId.SaveChangesFailed.Name:
                    Correct(_beingRead.TakeTheOneOfTheSave(context), ReportedByTheDatabaseInASave(failedSave.Exception));
                    break;
                case DbContextTypeErrorEventData failedQuery when value.Key == CoreEventId.QueryIterationFailed.Name:
                    if (ReportedByTheDatabase(failedQuery.Exception) is { } error)
                    {
                        Correct(_beingRead.TakeTheOnlyQuery(), error);
                    }

                    break;
            }
        }
        catch (Exception exception)
        {
            LateDatabaseErrorNotRecorded(_logger, exception);
        }
    }

    public void OnCompleted()
    {
    }

    public void OnError(Exception error)
    {
    }

    private static bool IsAFailureAfterTheCommand(string eventName) =>
        eventName == CoreEventId.SaveChangesFailed.Name || eventName == CoreEventId.QueryIterationFailed.Name;

    private static Exception WithoutTheRetryWrapper(Exception exception) =>
        exception is RetryLimitExceededException or InvalidOperationException && exception.InnerException is { } inner
            ? inner
            : exception;

    private static DbException? ReportedByTheDatabase(Exception exception) =>
        WithoutTheRetryWrapper(exception) as DbException;

    private static DbException? ReportedByTheDatabaseInASave(Exception exception) =>
        WithoutTheRetryWrapper(exception) is DbUpdateException { InnerException: DbException error } ? error : null;

    private void Correct(Activity? step, Exception? error)
    {
        if (step is not null && error is not null)
        {
            _correct!(step, error);
        }
    }

    private void Keep(IDisposable subscription)
    {
        lock (_subscriptions)
        {
            _subscriptions.Add(subscription);
        }
    }

    [LoggerMessage(
        EventId = 873214907,
        EventName = "LateDatabaseErrorNotRecorded",
        Level = LogLevel.Warning,
        Message = "NetApiFlow: an error the database reported while the result was being read was not recorded. The request was not affected.")]
    private static partial void LateDatabaseErrorNotRecorded(ILogger logger, Exception exception);
}
