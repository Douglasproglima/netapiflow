using System.Globalization;
using System.Net.Http.Headers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenTelemetry.Exporter;

namespace NetApiFlow.OpenTelemetry;

internal sealed partial class OtlpTracesVariables
{
    private const string Prefix = "OTEL_EXPORTER_OTLP_TRACES_";
    private const string TheExporterAddsIt = "User-Agent";

    private readonly List<Action<OtlpExporterOptions>> _write = [];
    private readonly List<Action<OtlpExporterOptions, OtlpExporterOptions>> _copy = [];
    private readonly List<string> _unreadable = [];

    private OtlpTracesVariables(IConfiguration configuration)
    {
        Read<Uri>(configuration, "ENDPOINT", ReadAddress, (options, value) => options.Endpoint = value, options => options.Endpoint);
        Read<OtlpExportProtocol>(configuration, "PROTOCOL", ReadProtocol, (options, value) => options.Protocol = value, options => options.Protocol);
        Read<string>(configuration, "HEADERS", ReadHeaders, (options, value) => options.Headers = value, options => options.Headers!);
        Read<int>(configuration, "TIMEOUT", ReadTimeout, (options, value) => options.TimeoutMilliseconds = value, options => options.TimeoutMilliseconds);
        Read<OtlpExportCompression>(configuration, "COMPRESSION", ReadCompression, (options, value) => options.Compression = value, options => options.Compression);
    }

    private delegate bool Parser<T>(string text, out T value);

    public static void Apply(
        IConfiguration configuration,
        ILogger logger,
        IOptionsFactory<OtlpExporterOptions> factory,
        OtlpExporterOptions exporterOptions)
    {
        var variables = new OtlpTracesVariables(configuration);
        foreach (var name in variables._unreadable)
        {
            UnreadableTracesVariable(logger, name);
        }

        if (variables._write.Count == 0)
        {
            return;
        }

        var underTheCodeOfTheApp = BeforeTheCodeOfTheApp.Create(factory, options => variables._write.ForEach(write => write(options)));
        variables._copy.ForEach(copy => copy(underTheCodeOfTheApp, exporterOptions));
    }

    private void Read<T>(
        IConfiguration configuration,
        string suffix,
        Parser<T> parse,
        Action<OtlpExporterOptions, T> set,
        Func<OtlpExporterOptions, T> get)
    {
        var text = configuration[Prefix + suffix];
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        if (!parse(text.Trim(), out var value))
        {
            _unreadable.Add(Prefix + suffix);
            return;
        }

        _write.Add(options => set(options, value));
        _copy.Add((from, to) => set(to, get(from)));
    }

    private static bool ReadAddress(string text, out Uri value) =>
        Uri.TryCreate(text, UriKind.Absolute, out value!) && (value.Scheme == Uri.UriSchemeHttp || value.Scheme == Uri.UriSchemeHttps);

    private static bool ReadProtocol(string text, out OtlpExportProtocol value)
    {
        var isHttp = text.Equals("http/protobuf", StringComparison.OrdinalIgnoreCase);
        value = isHttp ? OtlpExportProtocol.HttpProtobuf : OtlpExportProtocol.Grpc;
        return isHttp || text.Equals("grpc", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ReadHeaders(string text, out string value)
    {
        value = text;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { TheExporterAddsIt };
        using var request = new HttpRequestMessage();
        return Uri.UnescapeDataString(text)
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .All(pair => CanBeSent(pair, names, request.Headers));
    }

    private static bool CanBeSent(string pair, HashSet<string> names, HttpRequestHeaders headers)
    {
        var separator = pair.IndexOf('=');
        if (separator <= 0)
        {
            return false;
        }

        var name = pair[..separator].Trim();
        var value = pair[(separator + 1)..].Trim();
        if (!names.Add(name) || !value.All(char.IsAscii))
        {
            return false;
        }

        try
        {
            headers.Add(name, value);
            return true;
        }
        catch (Exception exception) when (exception is FormatException or InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    private static bool ReadTimeout(string text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value > 0;

    private static bool ReadCompression(string text, out OtlpExportCompression value)
    {
        var isGzip = text.Equals("gzip", StringComparison.OrdinalIgnoreCase);
        value = isGzip ? OtlpExportCompression.GZip : OtlpExportCompression.None;
        return isGzip || text.Equals("none", StringComparison.OrdinalIgnoreCase);
    }

    [LoggerMessage(
        EventId = 873214906,
        EventName = nameof(UnreadableTracesVariable),
        Level = LogLevel.Warning,
        Message = "NetApiFlow ignored {Variable}: its value cannot be read. The general OTLP variable, if set, applies.")]
    private static partial void UnreadableTracesVariable(ILogger logger, string variable);
}
