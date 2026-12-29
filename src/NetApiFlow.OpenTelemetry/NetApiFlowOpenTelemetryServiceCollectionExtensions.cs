using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetApiFlow.Versioning;
using OpenTelemetry.Exporter;
using OpenTelemetry.Trace;

namespace NetApiFlow.OpenTelemetry;

/// <summary>Registers the OpenTelemetry SDK to export NetApiFlow traces to an OTLP backend.</summary>
public static class NetApiFlowOpenTelemetryServiceCollectionExtensions
{
    private const string HttpClientSourceName = "System.Net.Http";

    /// <summary>
    /// Registers a <c>TracerProvider</c> observing the <c>"NetApiFlow"</c> <see cref="System.Diagnostics.ActivitySource"/>
    /// and exports it via OTLP. The step limit of a trace, the sampling of NetApiFlow and the rule that
    /// ignores a step outside a request do not apply to the export, so it can send more than the
    /// dashboard shows. The steps of a request follow the sampling decision of the request, as
    /// <c>AddNetApiFlowSource()</c> describes.
    /// The exporter is added to the <c>TracerProvider</c> of the app, so in an app that already configures
    /// OpenTelemetry it also receives every source of the app. Use <c>AddNetApiFlowSource()</c> there instead.
    /// Calling it again adds no exporter, and the <paramref name="configure"/> of every call is applied, in
    /// the order of the calls.
    /// </summary>
    public static IServiceCollection AddNetApiFlowOtlpExport(
        this IServiceCollection services,
        Action<NetApiFlowOtlpExportOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, CoreVersionCheck>());
        var registration = services
            .Select(descriptor => descriptor.ImplementationInstance)
            .OfType<NetApiFlowOtlpExportRegistration>()
            .FirstOrDefault();

        if (registration is null)
        {
            registration = new NetApiFlowOtlpExportRegistration();
            services.AddSingleton(registration);
            AddExport(services, registration.Options);
        }

        configure?.Invoke(registration.Options);
        return services;
    }

    private static void AddExport(IServiceCollection services, NetApiFlowOtlpExportOptions options)
    {
        services.Insert(0, ServiceDescriptor.Singleton<IConfigureOptions<OtlpExporterOptions>, BeforeTheCodeOfTheApp>());
        services.AddOpenTelemetry().WithTracing(builder =>
        {
            builder.AddNetApiFlowSource();
            IServiceProvider? provider = null;
            ((IDeferredTracerProviderBuilder)builder).Configure((services, tracing) =>
            {
                provider = services;
                if (options.IncludeHttpClientSource)
                {
                    tracing.AddSource(HttpClientSourceName);
                }
            });
            builder.AddOtlpExporter(exporterOptions =>
            {
                ReadTracesVariables(provider!, exporterOptions);
                options.ConfigureOtlpExporter?.Invoke(exporterOptions);
            });
        });
    }

    private static void ReadTracesVariables(IServiceProvider provider, OtlpExporterOptions exporterOptions) =>
        OtlpTracesVariables.Apply(
            provider.GetRequiredService<IConfiguration>(),
            provider.GetService<ILogger<OtlpTracesVariables>>() ?? NullLogger<OtlpTracesVariables>.Instance,
            provider.GetRequiredService<IOptionsFactory<OtlpExporterOptions>>(),
            exporterOptions);

    private sealed class NetApiFlowOtlpExportRegistration
    {
        public NetApiFlowOtlpExportOptions Options { get; } = new();
    }
}
