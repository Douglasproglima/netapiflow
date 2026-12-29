using System.Diagnostics;
using NetApiFlow;
using NetApiFlow.OpenTelemetry;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace SamplingApp;

internal sealed record Montage(string Name, bool KeepsTheLogProviders, Func<WebApplicationBuilder, ExportedSpans, IDisposable?> Setup)
{
    private const string ServerSourceName = "Microsoft.AspNetCore";
    private const string HttpClientSourceName = "System.Net.Http";
    private const double TenPercent = 0.1;

    private static readonly Montage[] All =
    [
        new("no-otel", true, (_, _) => null),
        new("no-otel-without-log-providers", false, (_, _) => null),
        new("export", true, AddExport),
        new("export-without-log-providers", false, AddExport),
        new("source-without-instrumentation", true, AddSourceWithoutInstrumentation),
        new("source-without-log-providers-at-10-percent", false, AddSourceAtTenPercent),
        new("source-with-instrumentation-at-10-percent", true, AddSourceWithInstrumentationAtTenPercent),
        new("readme", true, AddTheRecipeOfTheReadme),
        new("separate-provider-at-10-percent", true, AddExportNextToASeparateProviderAtTenPercent),
        new("source-tracking-calls-out", true, AddSourceWithTheCallsOutNetApiFlowTracks),
        new("raw-listener-propagation-data", true, (builder, exported) => AddExportNextToARawListener(builder, exported, RecordsOnlyWhatTheCallerRecorded)),
        new("raw-listener-none", true, (builder, exported) => AddExportNextToARawListener(builder, exported, DecidesNothing)),
    ];

    public static Montage Named(string name) =>
        All.SingleOrDefault(montage => montage.Name == name)
        ?? throw new ArgumentException($"Unknown montage \"{name}\". Use one of: {string.Join(", ", All.Select(montage => montage.Name))}.");

    public IDisposable? Configure(WebApplicationBuilder builder, ExportedSpans exported) => Setup(builder, exported);

    private static IDisposable? AddExport(WebApplicationBuilder builder, ExportedSpans exported)
    {
        builder.Services.AddNetApiFlowOtlpExport(options =>
        {
            options.IncludeHttpClientSource = true;
            options.ConfigureOtlpExporter = otlp => otlp.Endpoint = new Uri("http://127.0.0.1:9");
        });
        builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(exported.ByTheApp));
        return null;
    }

    private static IDisposable? AddSourceWithoutInstrumentation(WebApplicationBuilder builder, ExportedSpans exported)
    {
        builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing.AddNetApiFlowSource().AddInMemoryExporter(exported.ByTheApp));
        return null;
    }

    private static IDisposable? AddSourceWithTheCallsOutNetApiFlowTracks(WebApplicationBuilder builder, ExportedSpans exported)
    {
        builder.Services.Configure<NetApiFlowOptions>(options => options.ExternalSources = ExternalActivitySource.HttpClient);
        builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing
            .AddNetApiFlowSource()
            .AddSource(HttpClientSourceName)
            .AddInMemoryExporter(exported.ByTheApp));
        return null;
    }

    private static IDisposable? AddSourceAtTenPercent(WebApplicationBuilder builder, ExportedSpans exported)
    {
        builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing
            .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(TenPercent)))
            .AddNetApiFlowSource()
            .AddInMemoryExporter(exported.ByTheApp));
        return null;
    }

    private static IDisposable? AddSourceWithInstrumentationAtTenPercent(WebApplicationBuilder builder, ExportedSpans exported)
    {
        builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing
            .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(TenPercent)))
            .AddAspNetCoreInstrumentation(options => options.Filter = LeavesThePanelOut)
            .AddNetApiFlowSource()
            .AddInMemoryExporter(exported.ByTheApp));
        return null;
    }

    private static IDisposable? AddTheRecipeOfTheReadme(WebApplicationBuilder builder, ExportedSpans exported)
    {
        builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing.AddAspNetCoreInstrumentation(options => options.Filter = LeavesThePanelOut));
        return AddExport(builder, exported);
    }

    private static IDisposable? AddExportNextToASeparateProviderAtTenPercent(WebApplicationBuilder builder, ExportedSpans exported)
    {
        AddExport(builder, exported);
        return Sdk.CreateTracerProviderBuilder()
            .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(TenPercent)))
            .AddAspNetCoreInstrumentation(options => options.Filter = LeavesThePanelOut)
            .AddInMemoryExporter(exported.ByASeparateProvider)
            .Build();
    }

    private static IDisposable? AddExportNextToARawListener(WebApplicationBuilder builder, ExportedSpans exported, SampleActivity<ActivityContext> sample)
    {
        AddExport(builder, exported);
        var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == ServerSourceName,
            Sample = sample,
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }

    private static ActivitySamplingResult RecordsOnlyWhatTheCallerRecorded(ref ActivityCreationOptions<ActivityContext> options) =>
        options.Parent.TraceFlags.HasFlag(ActivityTraceFlags.Recorded) ? ActivitySamplingResult.AllDataAndRecorded : ActivitySamplingResult.PropagationData;

    private static ActivitySamplingResult DecidesNothing(ref ActivityCreationOptions<ActivityContext> options) => ActivitySamplingResult.None;

    private static bool LeavesThePanelOut(HttpContext context) => !context.Request.Path.StartsWithSegments("/flow");
}
