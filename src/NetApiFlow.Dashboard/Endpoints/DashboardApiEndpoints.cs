using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NetApiFlow.Dashboard.Authentication;
using NetApiFlow.Dashboard.Contracts;
using NetApiFlow.Dashboard.Json;
using NetApiFlow.Dashboard.Sse;
using NetApiFlow.DependencyInjection;
using NetApiFlow.Domain;
using NetApiFlow.Middleware;
using NetApiFlow.Recording;
using NetApiFlow.Routing;
using NetApiFlow.Storage;

namespace NetApiFlow.Dashboard.Endpoints;

/// <summary>
/// Maps the fifteen REST routes of the dashboard contract.
/// </summary>
internal static class DashboardApiEndpoints
{
    public static RouteGroupBuilder MapNetApiFlowDashboardApi(this IEndpointRouteBuilder endpoints, string basePath = "/flow")
    {
        ThrowIfARegistrationIsMissing(endpoints.ServiceProvider);
        var options = endpoints.ServiceProvider.GetRequiredService<IOptions<NetApiFlowOptions>>().Value;
        options.DashboardBasePath = basePath;

        var group = endpoints.MapGroup(basePath + "/api");
        group.AddEndpointFilter(DashboardAccessGate.EnforceAsync);
        group.AddEndpointFilter(AnswerA503WhenTheStorageHasNoTablesAsync);
        group.ExcludeFromDescription();
        group.WithoutNetApiFlowTracking();

        group.MapGet("/traces", GetTraces);
        group.MapGet("/traces/live", GetLiveTraces);
        group.MapGet("/traces/{traceId}", GetTraceDetail);
        group.MapGet("/traces/{traceId}/spans/{spanId}", GetSpanDetail);
        group.MapDelete("/traces", DeleteTraces).RequireTheWritePolicy();
        group.MapGet("/blueprint", GetBlueprint);
        group.MapGet("/endpoints", GetEndpoints);
        group.MapGet("/metrics", GetMetrics);
        group.MapGet("/metrics/components", GetComponentMetrics);
        group.MapGet("/metrics/routes", GetRouteMetrics);
        group.MapGet("/architecture", GetArchitecture);
        group.MapGet("/config", GetConfig);
        group.MapPost("/deploys", CreateDeploy).RequireTheWritePolicy();
        group.MapGet("/deploys", GetDeploys);
        group.MapStream();
        if (endpoints.ServiceProvider.GetService<DashboardCookieMarker>() is not null)
        {
            group.MapTheExchange();
        }

        return group;
    }

    private static void ThrowIfARegistrationIsMissing(IServiceProvider services)
    {
        if (services.GetService<NetApiFlowMarkerService>() is null)
        {
            throw new InvalidOperationException("NetApiFlow is not registered. Call builder.Services.AddNetApiFlow() before Build().");
        }

        if (services.GetService<SpanMedianReader>() is null)
        {
            throw new InvalidOperationException("The NetApiFlow dashboard is not registered. Call builder.Services.AddNetApiFlowDashboard() before Build().");
        }
    }

    private static readonly IReadOnlyDictionary<string, TraceSortField> SortFieldsByQueryValue = new Dictionary<string, TraceSortField>(StringComparer.OrdinalIgnoreCase)
    {
        ["startedAt"] = TraceSortField.StartedAt,
        ["duration"] = TraceSortField.Duration,
        ["httpStatus"] = TraceSortField.HttpStatus,
        ["method"] = TraceSortField.Method,
        ["route"] = TraceSortField.Route,
    };

    private static readonly IReadOnlyDictionary<string, SortDirection> SortDirectionsByQueryValue = new Dictionary<string, SortDirection>(StringComparer.OrdinalIgnoreCase)
    {
        ["asc"] = SortDirection.Ascending,
        ["desc"] = SortDirection.Descending,
    };

    private static async ValueTask<object?> AnswerA503WhenTheStorageHasNoTablesAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (TraceStoreSchemaMissingException)
        {
            return Results.Problem(
                type: TraceStoreSchemaMissingException.ProblemType,
                title: "The trace storage has no tables",
                detail: TraceStoreSchemaMissingException.MessageForTheUser,
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> GetTraces(
        string? status, string? method, string? route, string? tenant,
        string? from, string? to, string? minDurationMicros,
        string? page, string? pageSize, string? sort, string? order,
        ITraceStore store, CancellationToken cancellationToken)
    {
        if (!DashboardQuery.TryReadTraceFilters(status, from, to, minDurationMicros, page, pageSize, out var filters, out var refusal))
        {
            return refusal;
        }

        TraceSortField? sortField = null;
        if (sort is not null)
        {
            if (!SortFieldsByQueryValue.TryGetValue(sort, out var resolvedField))
            {
                return Results.Problem(
                    detail: $"'{sort}' is not a valid sort field. Accepted values: {string.Join(", ", SortFieldsByQueryValue.Keys)}.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            sortField = resolvedField;
        }

        SortDirection? sortDirection = null;
        if (order is not null)
        {
            if (!SortDirectionsByQueryValue.TryGetValue(order, out var resolvedDirection))
            {
                return Results.Problem(
                    detail: $"'{order}' is not a valid sort order. Accepted values: {string.Join(", ", SortDirectionsByQueryValue.Keys)}.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            sortDirection = resolvedDirection;
        }

        var query = new TraceQuery
        {
            Status = filters.Status,
            Method = method,
            RouteTemplate = route is null ? null : RouteTemplateNormalizer.Normalize(route),
            Tenant = tenant,
            From = filters.From,
            To = filters.To,
            MinDurationMicros = filters.MinDurationMicros,
            Page = filters.Page,
            PageSize = filters.PageSize,
            SortBy = sortField,
            SortDirection = sortDirection,
        };

        var result = await store.QueryAsync(query, cancellationToken);
        return Results.Json(result, DashboardJsonOptions.Rest);
    }

    private static IResult GetLiveTraces(FlowRecorder recorder)
    {
        var items = recorder.GetActiveTraces()
            .Select(active => new FlowTraceSummary
            {
                TraceId = active.TraceId,
                Method = active.Method,
                RouteTemplate = active.RouteTemplate,
                HttpStatus = null,
                Status = FlowStatus.Running,
                StartedAt = active.StartedAtUtc,
                DurationMicros = null,
                Truncated = active.Truncated,
            })
            .ToList();

        return Results.Json(items, DashboardJsonOptions.Rest);
    }

    private static async Task<IResult> GetTraceDetail(string traceId, FlowRecorder recorder, ITraceStore store, CancellationToken cancellationToken)
    {
        var active = recorder.GetPublishedActiveTrace(traceId);
        if (active is not null)
        {
            return Results.Json(TraceDetailDto.From(active), DashboardJsonOptions.Rest);
        }

        var recent = recorder.GetRecentlyCompleted(traceId);
        if (recent is not null)
        {
            return Results.Json(TraceDetailDto.From(recent), DashboardJsonOptions.Rest);
        }

        var stored = await store.GetAsync(traceId, cancellationToken);
        return stored is null ? DashboardProblems.TraceNotFound(traceId) : Results.Json(TraceDetailDto.From(stored), DashboardJsonOptions.Rest);
    }

    private static async Task<IResult> GetSpanDetail(
        string traceId,
        string spanId,
        FlowRecorder recorder,
        ITraceStore store,
        SpanMedianReader medianReader,
        CancellationToken cancellationToken)
    {
        var spans = recorder.GetPublishedActiveTrace(traceId)?.Spans
            ?? recorder.GetRecentlyCompleted(traceId)?.Spans;

        if (spans is null)
        {
            var stored = await store.GetAsync(traceId, cancellationToken);
            if (stored is null)
            {
                return DashboardProblems.TraceNotFound(traceId);
            }

            spans = stored.Spans;
        }

        var span = spans.FirstOrDefault(s => s.SpanId == spanId);
        if (span is null)
        {
            return DashboardProblems.SpanNotFound(traceId, spanId);
        }

        var ancestors = new List<FlowSpan>();
        var parentId = span.ParentSpanId;
        while (parentId is not null)
        {
            var parent = spans.FirstOrDefault(s => s.SpanId == parentId);
            if (parent is null)
            {
                break;
            }

            ancestors.Add(parent);
            parentId = parent.ParentSpanId;
        }

        ancestors.Reverse();

        var children = spans.Where(s => s.ParentSpanId == span.SpanId).ToList();

        var median = await medianReader.ReadAsync(store, span, cancellationToken);
        var delta = median is not null && span.DurationMicros is not null ? span.DurationMicros - median : null;

        var response = new SpanDetailResponse
        {
            Span = SpanDto.From(span),
            Ancestors = [.. ancestors.Select(SpanRefDto.From)],
            Children = [.. children.Select(SpanRefDto.From)],
            MedianDurationMicros = median,
            DeltaFromMedianMicros = delta,
        };

        return Results.Json(response, DashboardJsonOptions.Rest);
    }

    private static async Task<IResult> DeleteTraces(
        ITraceStore store,
        FlowRecorder recorder,
        PersistenceWriter persistenceWriter,
        CancellationToken cancellationToken)
    {
        recorder.ClearActiveTraces();
        var everything = new RetentionPolicy { MaxTraces = 0, MaxAge = TimeSpan.Zero };
        await persistenceWriter.DiscardTheQueueAndDeleteAsync(
            async token => await store.ApplyRetentionAsync(everything, token),
            cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> GetBlueprint(string? method, string? route, string? before, ITraceStore store, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(method) || string.IsNullOrWhiteSpace(route))
        {
            return DashboardProblems.MethodAndRouteRequired();
        }

        var routeKey = RouteTemplateNormalizer.NormalizeForComparison(route);
        FlowTraceDetail? detail;
        if (before is null)
        {
            detail = await store.GetLastSuccessfulAsync(method, routeKey, cancellationToken);
        }
        else if (DateTimeOffset.TryParse(before, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var anchor))
        {
            detail = await store.GetLastSuccessfulAsync(method, routeKey, anchor.UtcDateTime, cancellationToken);
        }
        else
        {
            return DashboardProblems.BeforeNotADate();
        }

        return detail is null ? Results.NoContent() : Results.Json(TraceDetailDto.From(detail), DashboardJsonOptions.Rest);
    }

    private static IResult GetEndpoints(EndpointDataSource endpointDataSource, IOptions<NetApiFlowOptions> options)
    {
        var policy = new TracingRoutePolicy(options.Value);

        var descriptors = endpointDataSource.Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText is not null && e.Metadata.GetMetadata<EndpointTracingExclusion>() is null)
            .Select(e => (
                Methods: e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? (IReadOnlyList<string>)[],
                RouteTemplate: RouteTemplateNormalizer.Normalize(e.RoutePattern.RawText!),
                DisplayName: e.DisplayName ?? e.RoutePattern.RawText!))
            .Where(e => e.Methods.Count > 0 && policy.ShouldTrace(e.RouteTemplate))
            .SelectMany(e => e.Methods.Select(method => new EndpointDescriptor
            {
                Method = method,
                RouteTemplate = e.RouteTemplate,
                DisplayName = e.DisplayName,
            }))
            .OrderBy(e => e.RouteTemplate, StringComparer.Ordinal)
            .ThenBy(e => e.Method, StringComparer.Ordinal)
            .ToList();

        return Results.Json(descriptors, DashboardJsonOptions.Rest);
    }

    private static async Task<IResult> GetMetrics(string? from, string? to, ITraceStore store, CancellationToken cancellationToken)
    {
        if (!DashboardQuery.TryReadWindow(from, to, out var parsedFrom, out var parsedTo, out var refusal))
        {
            return refusal;
        }

        var stats = await store.GetTraceStatsAsync(new StatsQuery { From = parsedFrom, To = parsedTo }, cancellationToken);
        return Results.Json(MetricsSummary.From(stats), DashboardJsonOptions.Rest);
    }

    private static async Task<IResult> GetComponentMetrics(string? from, string? to, ITraceStore store, CancellationToken cancellationToken)
    {
        if (!DashboardQuery.TryReadWindow(from, to, out var parsedFrom, out var parsedTo, out var refusal))
        {
            return refusal;
        }

        var stats = await store.GetComponentStatsAsync(new StatsQuery { From = parsedFrom, To = parsedTo }, cancellationToken);
        var ordered = stats.OrderByDescending(s => s.ExecutionCount).ToList();
        return Results.Json(ordered, DashboardJsonOptions.Rest);
    }

    private static async Task<IResult> GetRouteMetrics(string? from, string? to, ITraceStore store, CancellationToken cancellationToken)
    {
        if (!DashboardQuery.TryReadWindow(from, to, out var parsedFrom, out var parsedTo, out var refusal))
        {
            return refusal;
        }

        var stats = await store.GetRouteStatsAsync(new StatsQuery { From = parsedFrom, To = parsedTo }, cancellationToken);
        var ordered = stats.OrderByDescending(s => s.ExecutionCount).ToList();
        return Results.Json(ordered, DashboardJsonOptions.Rest);
    }

    private static async Task<IResult> GetArchitecture(string? method, string? route, string? from, string? to, ITraceStore store, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(method) || string.IsNullOrWhiteSpace(route))
        {
            return DashboardProblems.MethodAndRouteRequired();
        }

        if (!DashboardQuery.TryReadWindow(from, to, out var parsedFrom, out var parsedTo, out var refusal))
        {
            return refusal;
        }

        var map = await store.GetArchitectureMapAsync(method, RouteTemplateNormalizer.NormalizeForComparison(route), new StatsQuery { From = parsedFrom, To = parsedTo }, cancellationToken);
        return Results.Json(map, DashboardJsonOptions.Rest);
    }

    private static async Task<IResult> GetConfig(IOptions<NetApiFlowOptions> options, HttpContext httpContext)
    {
        var config = new DashboardConfig
        {
            SlowThresholdMicros = (long)options.Value.SlowThreshold.TotalMicroseconds,
            Version = GetCoreVersion(),
            TailSamplingEnabled = options.Value.TailSampling.Enabled,
            SuccessSampleRate = options.Value.TailSampling.SuccessSampleRate,
            OpenApiDocumentPath = options.Value.OpenApiDocumentPath,
            HostPathBase = httpContext.Request.PathBase.Value ?? string.Empty,
            WriteAllowed = await DashboardWriteAccess.IsAllowedAsync(httpContext),
        };

        return Results.Json(config, DashboardJsonOptions.Rest);
    }

    private static async Task<IResult> CreateDeploy(HttpRequest httpRequest, IDeployAnnotationStore store, CancellationToken cancellationToken)
    {
        if (!httpRequest.HasJsonContentType())
        {
            return DashboardProblems.NotJson();
        }

        var request = await ReadDeployRequestAsync(httpRequest, cancellationToken);
        if (request is null)
        {
            return DashboardProblems.MalformedJson();
        }

        if (string.IsNullOrWhiteSpace(request.Label))
        {
            return DashboardProblems.LabelRequired();
        }

        var annotation = new DeployAnnotation
        {
            Id = Guid.NewGuid().ToString("n"),
            Timestamp = DateTime.UtcNow,
            Label = request.Label,
        };

        await store.SaveAsync(annotation, cancellationToken);
        return Results.Json(annotation, DashboardJsonOptions.Rest, statusCode: StatusCodes.Status201Created);
    }

    private static async Task<CreateDeployAnnotationRequest?> ReadDeployRequestAsync(HttpRequest httpRequest, CancellationToken cancellationToken)
    {
        try
        {
            return await httpRequest.ReadFromJsonAsync<CreateDeployAnnotationRequest>(cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task<IResult> GetDeploys(string? from, string? to, IDeployAnnotationStore store, CancellationToken cancellationToken)
    {
        if (from is null || to is null)
        {
            return DashboardProblems.FromAndToRequired();
        }

        if (!DashboardQuery.TryReadWindow(from, to, out var parsedFrom, out var parsedTo, out var refusal))
        {
            return refusal;
        }

        var annotations = await store.QueryAsync(parsedFrom!.Value, parsedTo!.Value, cancellationToken);
        return Results.Json(annotations, DashboardJsonOptions.Rest);
    }

    /// <summary>
    /// Reads the core package version from <c>NetApiFlow</c>'s own
    /// <see cref="AssemblyInformationalVersionAttribute"/>: the same value as
    /// <c>&lt;Version&gt;</c> in <c>Directory.Build.props</c>, stripped of the SourceLink commit
    /// suffix CI builds append after a <c>+</c>.
    /// </summary>
    private static string GetCoreVersion()
    {
        var informationalVersion = typeof(NetApiFlowOptions).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (string.IsNullOrEmpty(informationalVersion))
        {
            return "0.0.0";
        }

        var plusIndex = informationalVersion.IndexOf('+');
        return plusIndex < 0 ? informationalVersion : informationalVersion[..plusIndex];
    }
}
