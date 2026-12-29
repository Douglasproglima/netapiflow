namespace NetApiFlow;

/// <summary>Kind of <see cref="FlowEvent"/> published by the recorder.</summary>
public enum FlowEventType
{
    /// <summary>The middleware opened a trace.</summary>
    TraceStarted,

    /// <summary>An activity started.</summary>
    SpanStarted,

    /// <summary>An activity ended without an exception.</summary>
    SpanCompleted,

    /// <summary>An activity ended with an exception, or a descendant span failed.</summary>
    SpanFailed,

    /// <summary>The middleware closed a trace.</summary>
    TraceCompleted,

    /// <summary>The writer persisted a trace to the configured trace store.</summary>
    TracePersisted,

    /// <summary>A trace announced by <see cref="TraceStarted"/> was dropped because its endpoint is not traced. It is never
    /// completed or persisted, and the event carries only the trace id.</summary>
    TraceDiscarded,
}
