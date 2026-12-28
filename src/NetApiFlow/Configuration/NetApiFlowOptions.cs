using System.ComponentModel;

namespace NetApiFlow;

/// <summary>Configuration for NetApiFlow, bound from the <c>NetApiFlow</c> configuration section.</summary>
public sealed class NetApiFlowOptions
{
    private readonly List<string> _includePatterns = [];
    private readonly List<string> _excludePatterns = [];

    /// <summary>
    /// Base path where the dashboard is mounted. Routes under it are never traced, even without
    /// explicit configuration. Set internally by <c>MapNetApiFlowDashboard</c>. Default: <c>/flow</c>.
    /// </summary>
    internal string DashboardBasePath { get; set; } = "/flow";

    /// <summary>
    /// Whether tracing is active. When <see langword="false"/>, NetApiFlow records nothing and
    /// <see cref="Flow.Step(string, string, ComponentType)"/> opens no <see cref="System.Diagnostics.Activity"/>, so no other
    /// <see cref="System.Diagnostics.ActivityListener"/> in the process, such as an OpenTelemetry pipeline that
    /// listens to the <c>NetApiFlow</c> source, receives its steps either. Default: <see langword="true"/>.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Duration above which a span is considered slow. Default: 250 ms.</summary>
    public TimeSpan SlowThreshold { get; set; } = TimeSpan.FromMilliseconds(250);

    /// <summary>Whether to record the SQL command text (without parameter values) for database spans. Default: <see langword="false"/>.</summary>
    public bool CaptureSqlText { get; set; }

    /// <summary>Captures Authorization and Resource filter stages (MVC Controllers only) as steps, via
    /// <c>DiagnosticListener</c>/native filter. Default: <see langword="false"/>.</summary>
    public bool CapturePrePipelineSteps { get; set; }

    /// <summary>Ecosystem <c>ActivitySource</c> instances to also observe, besides NetApiFlow's own. Default: <see cref="ExternalActivitySource.None"/>.</summary>
    public ExternalActivitySource ExternalSources { get; set; } = ExternalActivitySource.None;

    /// <summary>
    /// Root-relative path of the OpenAPI document the dashboard's "Run an endpoint" panel reads to
    /// list your endpoints. Set it to wherever your host serves its document, for example
    /// <c>/swagger/v1/swagger.json</c> under Swashbuckle. Default: <c>/openapi/v1.json</c>, what
    /// <c>MapOpenApi()</c> serves. Requests to this path are never traced.
    /// Under <c>UsePathBase</c> the pattern is compared with the path relative to the <c>PathBase</c>
    /// when the request matches an endpoint, and with the full path when it does not, such as a
    /// static file or a 404.
    /// </summary>
    public string OpenApiDocumentPath { get; set; } = "/openapi/v1.json";

    /// <summary>
    /// The name of an authorization policy that the routes of the dashboard that write must also satisfy, which are
    /// <c>DELETE /traces</c> and <c>POST /deploys</c>. A request that fails it gets 403, and <c>GET /config</c>
    /// answers <c>writeAllowed: false</c> to that user. Leave it <see langword="null"/> and those routes use the same access as
    /// the reads. When an <see cref="IFlowAccessFilter"/> is registered, the filter decides alone and this is not read.
    /// Default: <see langword="null"/>.
    /// </summary>
    public string? DashboardWritePolicy { get; set; }

    /// <summary>
    /// Writes <c>X-NetApiFlow-TraceId</c> on the response of every traced request, so a caller can
    /// find the trace and <c>NetApiFlow.Testing</c> can read it. Default: <see langword="true"/> in
    /// Development and <see langword="false"/> everywhere else. Set it to <see langword="true"/> to keep
    /// the header in Production, or to <see langword="false"/> to keep the trace id out of responses
    /// in Development too. A 500 that the server
    /// builds because nothing in the pipeline handled an exception carries no header, because the
    /// server drops the headers set before it. Add <c>UseExceptionHandler</c> and the response carries it.
    /// </summary>
    public bool EmitTraceIdHeader { get; set; }

    /// <summary>
    /// Opens a <see cref="ComponentType.Endpoint"/> step for every Minimal API endpoint of a traced request,
    /// without marking it. Set it to <see langword="false"/> to get a step only for the endpoints marked with
    /// <c>WithNetApiFlowTracking()</c>. Default: <see langword="true"/>.
    /// </summary>
    public bool CaptureMinimalApiEndpoints { get; set; } = true;

    /// <summary>Retention policy for persisted traces.</summary>
    public RetentionOptions Retention { get; } = new();

    /// <summary>In-process limits for tracing overhead.</summary>
    public LimitsOptions Limits { get; } = new();

    /// <summary>Tail-based sampling of persisted traces.</summary>
    public TailSamplingOptions TailSampling { get; } = new();

    /// <summary>Log and exception correlation per step.</summary>
    public LogCorrelationOptions LogCorrelation { get; } = new();

    /// <summary>Route glob patterns (<c>*</c> for one segment, <c>**</c> for any depth) a request must match to be traced.</summary>
    public IReadOnlyList<string> IncludedPaths => _includePatterns;

    /// <summary>Route glob patterns excluded from tracing even when they match an included path.</summary>
    public IReadOnlyList<string> ExcludedPaths => _excludePatterns;

    /// <summary>The former name of <see cref="IncludedPaths"/>, which it returns.</summary>
    [Obsolete("Use IncludedPaths. It is removed in 0.9.0.")]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public IReadOnlyList<string> IncludePatterns => IncludedPaths;

    /// <summary>The former name of <see cref="ExcludedPaths"/>, which it returns.</summary>
    [Obsolete("Use ExcludedPaths. It is removed in 0.9.0.")]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public IReadOnlyList<string> ExcludePatterns => ExcludedPaths;

    /// <summary>
    /// Adds route glob patterns that must match for a request to be traced.
    /// Under <c>UsePathBase</c> the pattern is compared with the path relative to the <c>PathBase</c>
    /// when the request matches an endpoint, and with the full path when it does not, such as a
    /// static file or a 404.
    /// </summary>
    public NetApiFlowOptions IncludePaths(params string[] patterns)
    {
        ArgumentNullException.ThrowIfNull(patterns);
        _includePatterns.AddRange(patterns);
        return this;
    }

    /// <summary>
    /// Adds route glob patterns that are always excluded from tracing, even when they match an include pattern.
    /// Under <c>UsePathBase</c> the pattern is compared with the path relative to the <c>PathBase</c>
    /// when the request matches an endpoint, and with the full path when it does not, such as a
    /// static file or a 404.
    /// </summary>
    public NetApiFlowOptions ExcludePaths(params string[] patterns)
    {
        ArgumentNullException.ThrowIfNull(patterns);
        _excludePatterns.AddRange(patterns);
        return this;
    }
}
