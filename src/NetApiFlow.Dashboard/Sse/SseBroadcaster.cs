using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.Extensions.Options;
using NetApiFlow.Domain;
using NetApiFlow.Instrumentation;

namespace NetApiFlow.Dashboard.Sse;

/// <summary>
/// Fans out <see cref="FlowEvent"/>s to every connected <c>GET /stream</c> client, keeping a
/// circular replay buffer for <c>Last-Event-ID</c> reconnection and enforcing the
/// client and per-client queue limits.
/// </summary>
internal sealed class SseBroadcaster : IFlowEventListener
{
    private readonly ConcurrentQueue<FlowEvent> _replayBuffer = new();
    private int _replayBufferCount;
    private readonly ConcurrentDictionary<Guid, Channel<FlowEvent>> _clients = new();
    private readonly FlowMetrics _metrics;
    private readonly int _maxClients;
    private readonly int _replayBufferCapacity;
    private readonly int _clientQueueCapacity;

    public SseBroadcaster(FlowMetrics? metrics = null, IOptions<NetApiFlowOptions>? options = null)
    {
        _metrics = metrics ?? FlowMetrics.CreateWithoutFactory();
        var limits = (options?.Value ?? new NetApiFlowOptions()).Limits;
        _maxClients = limits.MaxSseClients;
        _replayBufferCapacity = limits.SseReplayBufferCapacity;
        _clientQueueCapacity = limits.SseClientQueueCapacity;
    }

    public int ClientCount => _clients.Count;

    public int MaxClients => _maxClients;

    public ValueTask OnEventAsync(FlowEvent flowEvent, CancellationToken cancellationToken)
    {
        _replayBuffer.Enqueue(flowEvent);
        if (Interlocked.Increment(ref _replayBufferCount) > _replayBufferCapacity && _replayBuffer.TryDequeue(out _))
        {
            Interlocked.Decrement(ref _replayBufferCount);
        }

        foreach (var channel in _clients.Values)
        {
            channel.Writer.TryWrite(flowEvent);
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Registers a new client, or returns <see langword="null"/> when <see cref="LimitsOptions.MaxSseClients"/> are already connected.
    /// Replay events are queued before the client is registered for live broadcast, so a reconnecting
    /// client can miss an event born in that narrow window but never receives one twice.
    /// </summary>
    public SseSubscription? TrySubscribe(long? lastEventId)
    {
        if (_clients.Count >= _maxClients)
        {
            _metrics.SseClientsRefused.Add(1);
            return null;
        }

        var channel = Channel.CreateBounded<FlowEvent>(
            new BoundedChannelOptions(_clientQueueCapacity)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = false,
            },
            _ => _metrics.SseEventsDropped.Add(1));

        if (lastEventId is not null)
        {
            var replay = _replayBuffer.ToArray()
                .Where(e => e.EventId > lastEventId)
                .OrderBy(e => e.EventId);

            foreach (var e in replay)
            {
                channel.Writer.TryWrite(e);
            }
        }

        var id = Guid.NewGuid();
        if (!_clients.TryAdd(id, channel))
        {
            return null;
        }

        return new SseSubscription(channel.Reader, () => _clients.TryRemove(id, out _));
    }
}
