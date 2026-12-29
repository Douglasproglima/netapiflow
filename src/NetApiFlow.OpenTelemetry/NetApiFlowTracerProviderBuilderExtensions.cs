using OpenTelemetry.Trace;

namespace NetApiFlow.OpenTelemetry;

/// <summary>Adds NetApiFlow to the tracing an app already configures.</summary>
public static class NetApiFlowTracerProviderBuilderExtensions
{
    private const string NetApiFlowSourceName = "NetApiFlow";

    /// <summary>
    /// Adds the <c>"NetApiFlow"</c> <see cref="System.Diagnostics.ActivitySource"/> to this tracer provider, with no
    /// exporter and no other source. The steps of NetApiFlow then go to the exporters the app already has. Use it
    /// when the app configures OpenTelemetry itself.
    /// The steps of a request follow the sampling decision of the request: the one of your sampler, through the
    /// ASP.NET Core instrumentation of OpenTelemetry, or the one of the caller, through the <c>traceparent</c>
    /// header. When nothing decides, every traced request is recorded: its steps are exported, and so are the calls
    /// out that NetApiFlow tracks through <c>ExternalSources</c>, when the app adds their source. Calling it again on
    /// the same tracer provider adds nothing.
    /// </summary>
    public static TracerProviderBuilder AddNetApiFlowSource(this TracerProviderBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddSource(NetApiFlowSourceName);
        if (builder is IDeferredTracerProviderBuilder deferred)
        {
            deferred.Configure((_, tracing) => SamplingWhenNobodyDecides.AddOnce(tracing));
        }

        return builder;
    }
}
