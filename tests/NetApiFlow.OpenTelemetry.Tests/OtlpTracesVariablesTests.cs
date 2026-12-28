using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Exporter;
using OpenTelemetry.Trace;
using Shouldly;

namespace NetApiFlow.OpenTelemetry.Tests;

public class OtlpTracesVariablesTests
{
    private const string GeneralEndpoint = "OTEL_EXPORTER_OTLP_ENDPOINT";
    private const string GeneralHeaders = "OTEL_EXPORTER_OTLP_HEADERS";
    private const string GeneralProtocol = "OTEL_EXPORTER_OTLP_PROTOCOL";
    private const string TracesEndpoint = "OTEL_EXPORTER_OTLP_TRACES_ENDPOINT";
    private const string TracesProtocol = "OTEL_EXPORTER_OTLP_TRACES_PROTOCOL";
    private const string TracesHeaders = "OTEL_EXPORTER_OTLP_TRACES_HEADERS";
    private const string TracesTimeout = "OTEL_EXPORTER_OTLP_TRACES_TIMEOUT";
    private const string TracesCompression = "OTEL_EXPORTER_OTLP_TRACES_COMPRESSION";

    private static readonly ActivitySource NetApiFlowSource = new("NetApiFlow");

    private readonly FakeOtlpCollector _collector = new();
    private readonly List<string> _warnings = [];

    [Fact]
    public void Case1_OnlyTheGeneralVariable_IsUsedWithThePathOfTheSignalAppended()
    {
        var request = ExportOneStep(Variables((GeneralEndpoint, "http://general.test")));

        request.Address.ShouldBe("http://general.test/v1/traces");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Case2And3_TheVariableOfTheSignal_WinsAndGoesAsWritten(bool withTheGeneral)
    {
        var variables = Variables((TracesEndpoint, "http://traces.test/intake"));
        if (withTheGeneral)
        {
            variables[GeneralEndpoint] = "http://general.test";
        }

        var request = ExportOneStep(variables);

        request.Address.ShouldBe("http://traces.test/intake");
    }

    [Fact]
    public void Case4_ConfigureOtlpExporter_WinsOverBothVariables()
    {
        var variables = Variables((GeneralEndpoint, "http://general.test"), (TracesEndpoint, "http://traces.test/intake"));

        var request = ExportOneStep(variables, configure: options => options.Endpoint = new Uri("http://code.test/x"));

        request.Address.ShouldBe("http://code.test/x");
    }

    [Fact]
    public void Case5_EachVariable_GoesToItsOwnField()
    {
        var variables = Variables((TracesEndpoint, "http://traces.test/intake"), (GeneralHeaders, "x-general=1"));

        var request = ExportOneStep(variables);

        request.Address.ShouldBe("http://traces.test/intake");
        request.Headers["x-general"].ShouldBe("1");
    }

    [Fact]
    public void TheHeadersTimeoutCompressionAndProtocolOfTheSignal_WinOverTheGeneralOnes()
    {
        var variables = Variables(
            (GeneralHeaders, "x-general=1"),
            (TracesHeaders, "x-traces=2"),
            (TracesTimeout, "1234"),
            (TracesCompression, "gzip"),
            (TracesProtocol, "http/protobuf"));
        variables[GeneralProtocol] = "grpc";
        OtlpExporterOptions? seen = null;

        var request = ExportOneStep(variables, configure: options => seen = options);

        request.Headers.ShouldContainKey("x-traces");
        request.Headers.ShouldNotContainKey("x-general");
        request.Encoding.ShouldBe("gzip");
        seen!.TimeoutMilliseconds.ShouldBe(1234);
        seen.Protocol.ShouldBe(OtlpExportProtocol.HttpProtobuf);
    }

    [Theory]
    [InlineData(TracesEndpoint, "not an address SECRET")]
    [InlineData(TracesProtocol, "SECRET")]
    [InlineData(TracesHeaders, "SECRET")]
    [InlineData(TracesTimeout, "SECRET")]
    [InlineData(TracesCompression, "SECRET")]
    public void Case6_AValueThatCannotBeRead_IsIgnoredWithAWarningThatNeverRepeatsIt(string variable, string value)
    {
        var variables = Variables((GeneralEndpoint, "http://general.test"), (GeneralHeaders, "x-general=1"), (variable, value));

        var request = ExportOneStep(variables);

        request.Address.ShouldBe("http://general.test/v1/traces");
        request.Headers["x-general"].ShouldBe("1");
        _warnings.ShouldHaveSingleItem().ShouldContain(variable);
        _warnings.ShouldAllBe(warning => !warning.Contains("SECRET", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(TracesEndpoint, "not an address")]
    [InlineData(TracesProtocol, "SECRET")]
    [InlineData(TracesTimeout, "0")]
    [InlineData(TracesCompression, "SECRET")]
    [InlineData(TracesHeaders, "SECRET")]
    [InlineData(TracesHeaders, "x-key=1,x-key=2")]
    [InlineData(TracesHeaders, "User-Agent=SECRET")]
    [InlineData(TracesHeaders, "bad key=SECRET")]
    [InlineData(TracesHeaders, "(x)=SECRET")]
    [InlineData(TracesHeaders, "content-type=text/plain")]
    [InlineData(TracesHeaders, "x-key=SECRET%0Ainjected")]
    [InlineData(TracesHeaders, "x-key=SECRET-ação")]
    public async Task Case6_AValueThatCannotBeUsed_LetsTheAppStartAndSaysWhichVariable(string variable, string value)
    {
        var variables = Variables((GeneralEndpoint, "http://127.0.0.1:9"), (variable, value));
        using var host = new HostBuilder()
            .ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(variables))
            .ConfigureServices(services =>
            {
                services.AddLogging(logging => logging.AddProvider(new Warnings(_warnings)));
                services.AddNetApiFlowOtlpExport();
            })
            .Build();

        await host.StartAsync();

        _warnings.ShouldHaveSingleItem().ShouldContain(variable);
        _warnings.ShouldAllBe(warning => !warning.Contains("SECRET", StringComparison.Ordinal));
        await host.StopAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Case7_TheExporterOfTheApp_DoesNotReadTheVariablesOfTheSignal(bool netApiFlowFirst)
    {
        var variables = Variables((GeneralEndpoint, "http://general.test"), (TracesEndpoint, "http://traces.test/intake"));
        var services = Services(variables);
        if (netApiFlowFirst)
        {
            services.AddNetApiFlowOtlpExport();
        }

        services.AddOpenTelemetry().WithTracing(builder => builder.AddOtlpExporter());
        if (!netApiFlowFirst)
        {
            services.AddNetApiFlowOtlpExport();
        }

        Export(services);

        _collector.Received.Select(request => request.Address).Order()
            .ShouldBe(["http://general.test/v1/traces", "http://traces.test/intake"]);
    }

    [Fact]
    public void Case8_WhatTheAppWroteWithConfigure_WinsOverTheVariableOfTheSignal()
    {
        var variables = Variables((TracesEndpoint, "http://traces.test/intake"), (TracesHeaders, "x-traces=2"));
        var services = Services(variables);
        services.Configure<OtlpExporterOptions>(options => options.Endpoint = new Uri("http://app.test/x"));
        services.AddNetApiFlowOtlpExport();

        Export(services);

        var request = _collector.Received.ShouldHaveSingleItem();
        request.Address.ShouldBe("http://app.test/x");
        request.Headers["x-traces"].ShouldBe("2");
    }

    private static Dictionary<string, string?> Variables(params (string Name, string Value)[] variables)
    {
        var all = new Dictionary<string, string?> { [GeneralProtocol] = "http/protobuf" };
        foreach (var (name, value) in variables)
        {
            all[name] = value;
        }

        return all;
    }

    private ReceivedRequest ExportOneStep(Dictionary<string, string?> variables, Action<OtlpExporterOptions>? configure = null)
    {
        var services = Services(variables);
        services.AddNetApiFlowOtlpExport(options => options.ConfigureOtlpExporter = configure);

        Export(services);

        return _collector.Received.ShouldHaveSingleItem();
    }

    private ServiceCollection Services(Dictionary<string, string?> variables)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(variables).Build());
        services.AddLogging(logging => logging.AddProvider(new Warnings(_warnings)));
        services.Configure<OtlpExporterOptions>(options => options.HttpClientFactory = _collector.CreateClient);
        return services;
    }

    private static void Export(IServiceCollection services)
    {
        using var provider = services.BuildServiceProvider();
        var tracerProvider = provider.GetRequiredService<TracerProvider>();
        using (NetApiFlowSource.StartActivity("netapiflow-step"))
        {
        }

        tracerProvider.ForceFlush();
    }

    private sealed class Warnings(List<string> messages) : ILoggerProvider, ILogger
    {
        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                messages.Add(formatter(state, exception) + exception);
            }
        }

        public void Dispose()
        {
        }
    }
}
