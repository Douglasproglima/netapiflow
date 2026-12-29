using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetApiFlow.MediatR;
using Shouldly;
using Xunit;

namespace NetApiFlow.IntegrationTests;

public class MediatRRegistrationCheckTests
{
    private const string MissingCall = "AddNetApiFlowMediatR()";

    [Theory]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, true, false)]
    [InlineData(false, false, true, false)]
    [InlineData(true, false, false, false)]
    public async Task Start_WithMediatRRegistered_TellsOnceWhenAddNetApiFlowMediatRIsMissing(bool registerMediatR, bool callAddNetApiFlowMediatR, bool tracingEnabled, bool tells)
    {
        var logs = new List<(LogLevel Level, string Message)>();
        using var host = Host.CreateDefaultBuilder()
            .ConfigureLogging(builder => builder.ClearProviders().AddProvider(new ListLoggerProvider(logs)))
            .ConfigureServices(services =>
            {
                services.AddNetApiFlow(options => options.Enabled = tracingEnabled);
                if (registerMediatR)
                {
                    services.AddMediatR(configuration => configuration.RegisterServicesFromAssemblyContaining<MediatRRegistrationCheckTests>());
                }

                if (callAddNetApiFlowMediatR)
                {
                    services.AddNetApiFlowMediatR();
                }
            })
            .Build();

        await host.StartAsync();
        await host.StopAsync();

        logs.Count(line => line.Level == LogLevel.Information && line.Message.Contains(MissingCall)).ShouldBe(tells ? 1 : 0);
    }

    private sealed class ListLoggerProvider(List<(LogLevel Level, string Message)> lines) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new ListLogger(lines);

        public void Dispose()
        {
        }

        private sealed class ListLogger(List<(LogLevel Level, string Message)> lines) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                lock (lines)
                {
                    lines.Add((logLevel, formatter(state, exception)));
                }
            }
        }
    }
}
