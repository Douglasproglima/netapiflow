using System.Collections.Concurrent;
using System.Net;
using System.Text;
using OpenTelemetry.Exporter;

namespace NetApiFlow.OpenTelemetry.Tests;

internal sealed class FakeOtlpCollector
{
    private readonly ConcurrentQueue<byte[]> _requests = new();
    private readonly ConcurrentQueue<ReceivedRequest> _received = new();

    public IReadOnlyList<byte[]> Requests => [.. _requests];

    public IReadOnlyList<ReceivedRequest> Received => [.. _received];

    public HttpClient CreateClient() => new(new RecordingHandler(_requests, _received));

    public void Configure(OtlpExporterOptions options)
    {
        options.Protocol = OtlpExportProtocol.HttpProtobuf;
        options.Endpoint = new Uri("http://collector.test/v1/traces");
        options.HttpClientFactory = CreateClient;
    }

    public bool ReceivedTheScope(string scopeName)
    {
        var name = Encoding.UTF8.GetBytes(scopeName);
        return _requests.Any(body => body.AsSpan().IndexOf(name) >= 0);
    }

    private sealed class RecordingHandler(ConcurrentQueue<byte[]> requests, ConcurrentQueue<ReceivedRequest> received) : HttpMessageHandler
    {
        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var body = new MemoryStream();
            request.Content?.CopyTo(body, null, cancellationToken);
            return Record(request, body.ToArray());
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Record(request, request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken));

        private HttpResponseMessage Record(HttpRequestMessage request, byte[] body)
        {
            requests.Enqueue(body);
            received.Enqueue(new ReceivedRequest(
                request.RequestUri!.ToString(),
                request.Headers.ToDictionary(header => header.Key, header => string.Join(",", header.Value), StringComparer.OrdinalIgnoreCase),
                request.Content?.Headers.ContentEncoding.FirstOrDefault()));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([]) };
        }
    }
}

internal sealed record ReceivedRequest(string Address, IReadOnlyDictionary<string, string> Headers, string? Encoding);
