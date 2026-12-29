using System.Diagnostics;
using System.Text.Json;

namespace SamplingApp;

internal static class Report
{
    private const string StepSourceName = "NetApiFlow";
    private const string ServerSourceName = "Microsoft.AspNetCore";
    private const string HttpClientSourceName = "System.Net.Http";

    private static readonly string[] Groups = [Requests.WithoutTraceparent, Requests.NotRecordedTraceparent, Requests.RecordedTraceparent, Requests.Excluded, Requests.OutsideAStep];

    public static string Write(string montage, IReadOnlyList<SentRequest> sent, ExportedSpans exported)
    {
        var spans = exported.All.ToList();
        var exportedSpanIds = spans.Select(span => span.SpanId).ToHashSet();
        var report = new
        {
            runtime = Environment.Version.ToString(),
            montage,
            serverSpans = spans.Count(span => span.Source.Name == ServerSourceName),
            groups = Groups.ToDictionary(group => group, group => Summarize(sent.Where(request => request.Group == group).ToList(), spans, exportedSpanIds)),
        };
        return JsonSerializer.Serialize(report);
    }

    private static object Summarize(IReadOnlyList<SentRequest> requests, List<Activity> spans, HashSet<ActivitySpanId> exportedSpanIds)
    {
        var perRequest = requests.Select(request =>
        {
            var traceId = request.Seen?.TraceId ?? string.Empty;
            List<Activity> ofThisRequest = traceId.Length == 0 ? [] : spans.Where(span => span.TraceId.ToHexString() == traceId).ToList();
            var steps = ofThisRequest.Where(span => span.Source.Name == StepSourceName).ToList();
            return new
            {
                request.Traced,
                OutgoingRecorded = request.Seen is { } seen && HasTheRecordedMark(seen.Outgoing),
                StepsExported = steps.Count > 0,
                ServerExported = ofThisRequest.Any(span => span.Source.Name == ServerSourceName),
                HttpClientExported = ofThisRequest.Any(span => span.Source.Name == HttpClientSourceName),
                Orphan = steps.Any(step => step.ParentSpanId != default && !exportedSpanIds.Contains(step.ParentSpanId)),
            };
        }).ToList();

        return new
        {
            requests = perRequest.Count,
            traced = perRequest.Count(request => request.Traced),
            outgoingRecorded = perRequest.Count(request => request.OutgoingRecorded),
            stepsExported = perRequest.Count(request => request.StepsExported),
            serverExported = perRequest.Count(request => request.ServerExported),
            httpClientExported = perRequest.Count(request => request.HttpClientExported),
            orphans = perRequest.Count(request => request.Orphan),
            stepsWithoutTheirServer = perRequest.Count(request => request.StepsExported && !request.ServerExported),
            serversWithoutTheirSteps = perRequest.Count(request => request.ServerExported && !request.StepsExported),
            outgoingDifferentFromTheServer = perRequest.Count(request => request.OutgoingRecorded != request.ServerExported),
            outgoingDifferentFromTheSteps = perRequest.Count(request => request.OutgoingRecorded != request.StepsExported),
        };
    }

    private static bool HasTheRecordedMark(string traceparent) =>
        ActivityContext.TryParse(traceparent, null, out var context) && context.TraceFlags.HasFlag(ActivityTraceFlags.Recorded);
}
