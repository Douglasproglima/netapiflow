using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetApiFlow.TestSupport;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class DisposingWithoutStoppingTests
{
    private static readonly TimeSpan TimeForTheBackgroundServicesToStartRunning = TimeSpan.FromSeconds(1);

    [Fact]
    public async Task DisposingTheHostWithoutStoppingIt_LogsNoError()
    {
        var logs = new ErrorRecorder();
        var host = Host.CreateDefaultBuilder()
            .ConfigureLogging(logging => logging.ClearProviders().AddProvider(logs))
            .ConfigureServices(services => services.AddNetApiFlow())
            .Build();
        await host.StartAsync();
        await Task.Delay(TimeForTheBackgroundServicesToStartRunning);

        host.Dispose();

        (await Eventually.TrueAsync(() => !logs.Errors.IsEmpty, TimeSpan.FromSeconds(2))).ShouldBeFalse(string.Join(" | ", logs.Errors));
    }

    private sealed class ErrorRecorder : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Errors { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Error)
            {
                Errors.Enqueue($"{formatter(state, exception)} {exception?.GetType().Name}");
            }
        }

        public void Dispose()
        {
        }
    }
}
