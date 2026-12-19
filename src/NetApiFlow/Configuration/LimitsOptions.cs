namespace NetApiFlow;

/// <summary>In-process limits that protect the host application from unbounded tracing overhead.</summary>
public sealed class LimitsOptions
{
    /// <summary>Maximum number of spans recorded per trace before extra spans are discarded. Default: 300.</summary>
    public int MaxSpansPerTrace { get; set; } = 300;

    /// <summary>Maximum log entries correlated per span, before extra entries are
    /// discarded. Default: 20.</summary>
    public int MaxLogEntriesPerSpan { get; set; } = 20;

    /// <summary>Maximum custom tags recorded per span, before extra tags are discarded.
    /// Default: 20.</summary>
    public int MaxTagsPerSpan { get; set; } = 20;

    /// <summary>Maximum length of a single tag value, before it is truncated. Default: 4000.</summary>
    public int MaxTagValueLength { get; set; } = 4000;

    /// <summary>Maximum number of traces being recorded at the same time. A trace that starts above it is not recorded
    /// and is counted as dropped. Default: 500.</summary>
    public int MaxActiveTraces { get; set; } = 500;

    /// <summary>Maximum number of finished traces kept in memory for immediate lookup, while the persistence writer
    /// catches up. Default: 500.</summary>
    public int MaxRecentlyCompletedTraces { get; set; } = 500;

    /// <summary>Capacity of the queue that holds finished traces until the storage saves them. Read once, when the
    /// queue is created. Default: 1000.</summary>
    public int PersistenceQueueCapacity { get; set; } = 1000;

    /// <summary>Capacity of the queue each event listener has. Read once, when the queue is created. Default: 5000.</summary>
    public int EventQueueCapacity { get; set; } = 5000;

    /// <summary>Maximum length of an error or log message, after redaction. A longer message is truncated.
    /// Must be between 1 and 300, so the option only shortens. Default: 300.</summary>
    public int MaxErrorMessageLength { get; set; } = 300;

    /// <summary>Maximum number of dashboard stream clients connected at the same time. The next one is refused with 503.
    /// Default: 50.</summary>
    public int MaxSseClients { get; set; } = 50;

    /// <summary>Number of recent events the dashboard stream keeps, to serve a client that reconnects with
    /// <c>Last-Event-ID</c>. Default: 1000.</summary>
    public int SseReplayBufferCapacity { get; set; } = 1000;

    /// <summary>Capacity of the queue of each dashboard stream client. The oldest events are dropped once a slow client
    /// falls behind. Read once, when the client connects. Default: 5000.</summary>
    public int SseClientQueueCapacity { get; set; } = 5000;
}
