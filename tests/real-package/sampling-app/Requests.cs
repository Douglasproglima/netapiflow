using System.Diagnostics;
using System.Net.Http.Json;

namespace SamplingApp;

internal sealed record RequestSeen(string TraceId, string Outgoing);

internal sealed record SentRequest(string Group, bool Traced, RequestSeen? Seen);

internal static class Requests
{
    public const string OrdersPath = "/orders";
    public const string ExcludedPath = "/excluded";
    public const string MissingPath = "/missing";
    public const string OutsideAStepPath = "/outside-a-step";
    public const string WithoutTraceparent = "without-traceparent";
    public const string NotRecordedTraceparent = "traceparent-00";
    public const string RecordedTraceparent = "traceparent-01";
    public const string Excluded = "excluded";
    public const string OutsideAStep = "outside-a-step";

    private const string TraceIdHeader = "X-NetApiFlow-TraceId";

    public static async Task<IReadOnlyList<SentRequest>> SendAsync(string baseAddress)
    {
        using var client = new HttpClient(new SocketsHttpHandler { ActivityHeadersPropagator = DistributedContextPropagator.CreateNoOutputPropagator() })
        {
            BaseAddress = new Uri(baseAddress),
        };
        var sent = new List<SentRequest>();
        await SendAsync(client, sent, WithoutTraceparent, OrdersPath, 40, flags: null);
        await SendAsync(client, sent, NotRecordedTraceparent, OrdersPath, 5, flags: "00");
        await SendAsync(client, sent, RecordedTraceparent, OrdersPath, 5, flags: "01");
        await SendAsync(client, sent, Excluded, ExcludedPath, 3, flags: null);
        await SendAsync(client, sent, "missing", MissingPath, 3, flags: null);
        await SendAsync(client, sent, OutsideAStep, OutsideAStepPath, 5, flags: null);
        return sent;
    }

    private static async Task SendAsync(HttpClient client, List<SentRequest> sent, string group, string path, int count, string? flags)
    {
        for (var index = 0; index < count; index++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            if (flags is not null)
            {
                request.Headers.Add("traceparent", $"00-{ActivityTraceId.CreateRandom().ToHexString()}-{ActivitySpanId.CreateRandom().ToHexString()}-{flags}");
            }

            using var response = await client.SendAsync(request);
            var seen = response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<RequestSeen>() : null;
            sent.Add(new SentRequest(group, response.Headers.Contains(TraceIdHeader), seen));
        }
    }
}
