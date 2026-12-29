using Microsoft.Extensions.Options;
using OpenTelemetry.Exporter;

namespace NetApiFlow.OpenTelemetry;

internal sealed class BeforeTheCodeOfTheApp : IConfigureOptions<OtlpExporterOptions>
{
    [ThreadStatic]
    private static Action<OtlpExporterOptions>? _ofThisCreation;

    public static OtlpExporterOptions Create(IOptionsFactory<OtlpExporterOptions> factory, Action<OtlpExporterOptions> configureFirst)
    {
        _ofThisCreation = configureFirst;
        try
        {
            return factory.Create(Options.DefaultName);
        }
        finally
        {
            _ofThisCreation = null;
        }
    }

    public void Configure(OtlpExporterOptions options) => _ofThisCreation?.Invoke(options);
}
