using Microsoft.Extensions.Logging;

namespace NetApiFlow.Benchmarks;

internal sealed class CriticalOnlyLoggerProvider : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => CriticalOnlyLogger.Instance;

    public void Dispose()
    {
    }

    private sealed class CriticalOnlyLogger : ILogger
    {
        public static CriticalOnlyLogger Instance { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Critical;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
        }
    }
}
