using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using NetApiFlow.Domain;
using NetApiFlow.Instrumentation;
using NetApiFlow.Middleware;
using NetApiFlow.Sanitization;

namespace NetApiFlow.Recording;

/// <summary>Keeps in-memory state for traces that are still being recorded, within its limits.</summary>
internal sealed class FlowRecorder
{
    private readonly ConcurrentDictionary<string, ActiveTrace> _activeTraces = new();
    private readonly ConcurrentDictionary<string, FlowTraceDetail> _recentlyCompleted = new();
    private readonly ConcurrentQueue<string> _recentlyCompletedOrder = new();
    private readonly NetApiFlowOptions _options;
    private readonly FlowMetrics _metrics;
    private readonly int _maxActiveTraces;
    private readonly int _maxRecentlyCompletedTraces;
    private readonly int _maxErrorMessageLength;
    private long _droppedTraceCount;
    private long _droppedSpanCount;
    private long _droppedLogCount;

    public FlowRecorder(IOptions<NetApiFlowOptions> options, FlowMetrics? metrics = null)
    {
        _options = options.Value;
        _maxActiveTraces = _options.Limits.MaxActiveTraces;
        _maxRecentlyCompletedTraces = _options.Limits.MaxRecentlyCompletedTraces;
        _maxErrorMessageLength = _options.Limits.MaxErrorMessageLength;
        _metrics = metrics ?? FlowMetrics.CreateWithoutFactory();
    }

    public int ActiveTraceCount => _activeTraces.Count;

    public long DroppedTraceCount => Interlocked.Read(ref _droppedTraceCount);

    public long DroppedSpanCount => Interlocked.Read(ref _droppedSpanCount);

    public long DroppedLogCount => Interlocked.Read(ref _droppedLogCount);

    /// <summary>Raised when a trace is opened.</summary>
    public event Action<FlowTrace>? TraceStarted;

    /// <summary>Raised when a trace is closed, with its final consolidated state.</summary>
    public event Action<FlowTrace>? TraceCompleted;

    /// <summary>Raised when a span is opened.</summary>
    public event Action<FlowSpan>? SpanStarted;

    /// <summary>Raised when a span closes without an error.</summary>
    public event Action<FlowSpan>? SpanCompleted;

    /// <summary>Raised when a span closes in an error status.</summary>
    public event Action<FlowSpan>? SpanFailed;

    /// <summary>Raised when a trace closes, with its final state and spans, for the persistence writer.</summary>
    public event Action<FlowTrace, IReadOnlyList<FlowSpan>>? TraceReadyForPersistence;

    public bool TryStartTrace(
        string traceId, string method, string routeTemplate, DateTime startedAtUtc, IReadOnlyDictionary<string, string>? tags = null)
    {
        if (_activeTraces.Count >= _maxActiveTraces)
        {
            Interlocked.Increment(ref _droppedTraceCount);
            _metrics.DroppedTraces.Add(1);
            return false;
        }

        var trace = new ActiveTrace(traceId, method, routeTemplate, startedAtUtc);
        if (tags is not null)
        {
            trace.SetTags(tags);
        }

        if (!_activeTraces.TryAdd(traceId, trace))
        {
            return false;
        }

        TraceStarted?.Invoke(new FlowTrace
        {
            TraceId = traceId,
            Method = method,
            RouteTemplate = routeTemplate,
            Status = FlowStatus.Running,
            StartedAt = trace.StartedAtUtc,
            Tags = trace.Tags,
        });

        return true;
    }

    public bool TryReserveTrace(string traceId, string method, DateTime startedAtUtc)
    {
        if (_activeTraces.Count >= _maxActiveTraces)
        {
            return false;
        }

        return _activeTraces.TryAdd(
            traceId,
            new ActiveTrace(traceId, method, NetApiFlowMiddleware.UnmatchedRouteTemplate, startedAtUtc, published: false));
    }

    public bool PublishReserved(string traceId, string routeTemplate, IReadOnlyDictionary<string, string>? tags = null)
    {
        if (!_activeTraces.TryGetValue(traceId, out var trace) || trace.Published)
        {
            return false;
        }

        if (tags is not null)
        {
            trace.SetTags(tags);
        }

        TraceStarted?.Invoke(new FlowTrace
        {
            TraceId = trace.TraceId,
            Method = trace.Method,
            RouteTemplate = routeTemplate,
            Status = FlowStatus.Running,
            StartedAt = trace.StartedAtUtc,
            Tags = trace.Tags,
        });

        var heldSpans = trace.Publish(routeTemplate);
        if (heldSpans is null)
        {
            return false;
        }

        foreach (var span in heldSpans)
        {
            SpanStarted?.Invoke(span);
            if (span.Status == FlowStatus.Error)
            {
                SpanFailed?.Invoke(span);
            }
            else if (span.Status != FlowStatus.Running)
            {
                SpanCompleted?.Invoke(span);
            }
        }

        return true;
    }

    public void DiscardReserved(string traceId)
    {
        if (_activeTraces.TryGetValue(traceId, out var trace) && !trace.Published)
        {
            _activeTraces.TryRemove(traceId, out _);
        }
    }

    /// <summary>Attaches an explicit tag (e.g. the resolved tenant) to an open trace.</summary>
    public void SetTraceTag(string traceId, string key, string value)
    {
        if (_activeTraces.TryGetValue(traceId, out var trace))
        {
            trace.SetTag(key, value);
        }
    }

    /// <summary>Closes an open trace and returns its final consolidated state, or <see langword="null"/> if it was not tracked.</summary>
    public void CorrectRouteTemplate(string traceId, string routeTemplate)
    {
        if (_activeTraces.TryGetValue(traceId, out var trace))
        {
            trace.RouteTemplate = routeTemplate;
        }
    }

    public void DiscardPublished(string traceId)
    {
        if (!TryCompleteTrace(traceId, out var trace) || trace is null)
        {
            return;
        }

        var endedAtUtc = DateTime.UtcNow;
        TraceCompleted?.Invoke(new FlowTrace
        {
            TraceId = trace.TraceId,
            Method = trace.Method,
            RouteTemplate = trace.RouteTemplate,
            Status = FlowStatus.Success,
            StartedAt = trace.StartedAtUtc,
            EndedAt = endedAtUtc,
            DurationMicros = (long)(endedAtUtc - trace.StartedAtUtc).TotalMicroseconds,
            SpanCount = 0,
            Truncated = false,
            Tags = trace.Tags,
        });
    }

    public FlowTrace? CompleteTrace(string traceId, int? httpStatus, FlowStatus status, string? errorMessage)
    {
        if (!TryCompleteTrace(traceId, out var trace) || trace is null)
        {
            return null;
        }

        var endedAtUtc = DateTime.UtcNow;
        var result = new FlowTrace
        {
            TraceId = trace.TraceId,
            Method = trace.Method,
            RouteTemplate = trace.RouteTemplate,
            HttpStatus = httpStatus,
            Status = status,
            StartedAt = trace.StartedAtUtc,
            EndedAt = endedAtUtc,
            DurationMicros = (long)(endedAtUtc - trace.StartedAtUtc).TotalMicroseconds,
            SpanCount = trace.Spans.Count,
            Truncated = trace.Truncated,
            ErrorMessage = ErrorMessageSanitizer.Sanitize(errorMessage, _maxErrorMessageLength),
            Tags = trace.Tags,
        };

        RememberCompleted(result, trace.Spans);
        TraceCompleted?.Invoke(result);
        TraceReadyForPersistence?.Invoke(result, trace.Spans);
        return result;
    }

    private void RememberCompleted(FlowTrace trace, IReadOnlyList<FlowSpan> spans)
    {
        _recentlyCompleted[trace.TraceId] = new FlowTraceDetail { Trace = trace, Spans = spans };
        _recentlyCompletedOrder.Enqueue(trace.TraceId);

        while (_recentlyCompletedOrder.Count > _maxRecentlyCompletedTraces && _recentlyCompletedOrder.TryDequeue(out var evictedTraceId))
        {
            _recentlyCompleted.TryRemove(evictedTraceId, out _);
        }
    }

    public bool TryAddSpan(string traceId, FlowSpan span)
    {
        if (!_activeTraces.TryGetValue(traceId, out var trace))
        {
            return false;
        }

        if (trace.TryAddSpan(span, _options.Limits.MaxSpansPerTrace, out var published))
        {
            if (published)
            {
                SpanStarted?.Invoke(span);
            }

            return true;
        }

        Interlocked.Increment(ref _droppedSpanCount);
        _metrics.DroppedSpans.Add(1);
        return false;
    }

    /// <summary>Updates a span in place without publishing an event. Used to propagate an error status to a still-running ancestor.</summary>
    public void UpdateSpan(string traceId, FlowSpan span)
    {
        if (_activeTraces.TryGetValue(traceId, out var trace))
        {
            trace.ReplaceSpan(span);
        }
    }

    /// <summary>Records a span's final state and publishes <see cref="SpanCompleted"/> or <see cref="SpanFailed"/>.</summary>
    public void CompleteSpan(string traceId, FlowSpan span)
    {
        if (!_activeTraces.TryGetValue(traceId, out var trace))
        {
            return;
        }

        if (!trace.ReplaceSpan(span))
        {
            return;
        }

        if (span.Status == FlowStatus.Error)
        {
            SpanFailed?.Invoke(span);
        }
        else
        {
            SpanCompleted?.Invoke(span);
        }
    }

    /// <summary>Correlates a log entry to a span, dropping and counting it once <see cref="LimitsOptions.MaxLogEntriesPerSpan"/> is reached.</summary>
    public void AddLogEntry(string traceId, string spanId, LogEntry entry)
    {
        if (!_activeTraces.TryGetValue(traceId, out var trace))
        {
            return;
        }

        if (trace.TryAddLogEntry(spanId, entry, _options.Limits.MaxLogEntriesPerSpan))
        {
            return;
        }

        Interlocked.Increment(ref _droppedLogCount);
        _metrics.DroppedLogs.Add(1);
    }

    public ActiveTrace? GetActiveTrace(string traceId) =>
        _activeTraces.TryGetValue(traceId, out var trace) ? trace : null;

    public ActiveTrace? GetPublishedActiveTrace(string traceId) =>
        _activeTraces.TryGetValue(traceId, out var trace) && trace.Published ? trace : null;

    /// <summary>Snapshot of every trace currently being recorded.</summary>
    public IReadOnlyList<ActiveTrace> GetActiveTraces() => [.. _activeTraces.Values.Where(trace => trace.Published)];

    /// <summary>A trace that finished recently, kept in memory while the persistence writer catches up.</summary>
    public FlowTraceDetail? GetRecentlyCompleted(string traceId) =>
        _recentlyCompleted.TryGetValue(traceId, out var detail) ? detail : null;

    /// <summary>Discards every in-flight and recently-completed trace. Used by <c>DELETE /traces</c>.</summary>
    public void ClearActiveTraces()
    {
        _activeTraces.Clear();
        _recentlyCompleted.Clear();
        _recentlyCompletedOrder.Clear();
    }

    public bool TryCompleteTrace(string traceId, out ActiveTrace? trace) =>
        _activeTraces.TryRemove(traceId, out trace);
}
