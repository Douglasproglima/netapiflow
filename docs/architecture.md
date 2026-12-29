# Architecture

NetApiFlow instruments a request once, at the ASP.NET Core middleware pipeline, and fans the
result out to two independent consumers: a persistent store and a live SSE stream. Neither
consumer blocks the request thread.

Solid arrows run while the request is in flight or right after it. Dashed arrows are readers that only
exist when the optional package is installed.

```mermaid
flowchart TD
    USER("User's API<br/>incoming HTTP request") --> MW["NetApiFlowMiddleware<br/>reserves the trace"]
    MW -- routing raises EndpointMatched --> EML["EndpointMatchedListener<br/>publishes it if the route is traced"]
    MW -- routing reports a failed match --> RFL["RoutingFailureListener<br/>publishes it as (unmatched)"]
    MW -- TryReserveTrace --> REC["FlowRecorder<br/>active and recently completed traces"]
    EML -- PublishReserved --> REC
    RFL -- PublishReserved --> REC
    DRV["Native sources (ExternalSources)<br/>HttpClient, Npgsql"] -- Activity --> AL["FlowActivityListener<br/>samples each span"]
    SQLDRV["Microsoft.Data.SqlClient 6.0 or later<br/>(ExternalSources)"] -- DiagnosticListener events --> SCL["SqlClientCommandListener<br/>opens one step per command"]
    SCL -- Activity, source NetApiFlow --> AL
    STEPS["Steps<br/>Flow.Step, MediatR behavior, EF Core interceptor"] -- Activity --> AL
    AL -- TryAddSpan, CompleteSpan --> REC
    STEPS -. ActivitySource NetApiFlow .-> OTEL("NetApiFlow.OpenTelemetry<br/>OTLP export")
    REC -. recently completed buffer .-> TEST("NetApiFlow.Testing<br/>assertions in integration tests")
    REC -- TraceReadyForPersistence --> PW["PersistenceWriter<br/>bounded Channel + BackgroundService"]
    REC -- trace and span events --> EP["FlowEventPublisher<br/>BackgroundService"]
    REC -. active traces .-> DASH("NetApiFlow.Dashboard<br/>REST + embedded Angular UI")
    PW -- SaveAsync --> STORE[("ITraceStore<br/>in-memory, PostgreSQL, SQL Server")]
    PW -- TraceSaved --> EP
    EP --> SSE["SseBroadcaster<br/>GET /flow/api/stream"]
    STORE --> MCP("NetApiFlow.Mcp<br/>read-only MCP tools")
    STORE --> DASH
    SSE --> DASH
```

One traced request, step by step:

```mermaid
sequenceDiagram
    autonumber
    participant Client
    participant MW as NetApiFlowMiddleware
    participant EML as EndpointMatchedListener
    participant RFL as RoutingFailureListener
    participant Code as Your code<br/>(Step, MediatR, EF Core)
    participant AL as FlowActivityListener
    participant REC as FlowRecorder
    participant PW as PersistenceWriter
    participant Store as ITraceStore
    participant EP as FlowEventPublisher
    participant Dash as Dashboard (SSE)

    Client->>MW: HTTP request
    MW->>REC: TryReserveTrace(traceId)
    Note over MW,REC: Reserved but not visible yet. Route is "(unmatched)"
    alt routing matches an endpoint
        MW->>EML: next(), routing raises EndpointMatched
        opt RequestTracingDecider accepts the route
            EML->>REC: PublishReserved(traceId, routeTemplate)
            REC-->>EP: TraceStarted
            Note over EML: For a Minimal API endpoint, it also opens the Endpoint step
        end
    else routing matches nothing
        MW->>RFL: next(), routing reports match_status failure
        opt the full path is traced
            RFL->>REC: PublishReserved(traceId, "(unmatched)")
            REC-->>EP: TraceStarted
        end
        opt routing matches later, and the endpoint is not traced
            EML->>REC: DiscardPublished(traceId)
            REC-->>EP: TraceDiscarded
        end
    end
    MW->>Code: next() reaches the endpoint
    loop each step
        Code->>AL: StartActivity on source NetApiFlow
        AL->>REC: Sample accepts, TryAddSpan
        REC-->>EP: SpanStarted
        Code->>AL: Activity stopped
        AL->>REC: CompleteSpan
        REC-->>EP: SpanCompleted or SpanFailed
    end
    Code-->>MW: response starts: OnStarting adds X-NetApiFlow-TraceId if EmitTraceIdHeader
    Code-->>MW: returns or throws
    Note over MW: finally block. Any instrumentation error is logged and swallowed
    MW->>REC: CompleteTrace(httpStatus, status)
    Note over MW,REC: Status is Success, Error (exception or 5xx), Cancelled or Timeout
    REC-->>EP: TraceCompleted
    REC-->>PW: TraceReadyForPersistence
    Note over PW: Enqueue: tail sampling, then Channel.TryWrite (dropped if full)
    MW-->>Client: response completes (exception rethrown unchanged)
    Note over PW,Dash: Background services, off the request thread
    PW->>Store: SaveAsync(trace, spans)
    PW-->>EP: TraceSaved, published as TracePersisted
    EP->>Dash: every event, through SseBroadcaster, GET /flow/api/stream
```

The same two diagrams are drawn on a [Miro board](https://miro.com/app/board/uXjVEIPM8uk=/), in English and
Portuguese. The board is a read-only copy of the two diagrams in this file. Its subtitle names the `develop` commit
it was drawn from. When the two disagree, this file is right.

## Components

- **`NetApiFlowMiddleware`**: reserves a trace at the start of each request
  (`FlowRecorder.TryReserveTrace`). A reserved trace is not visible yet. In its `finally` block it
  publishes the trace with the route `(unmatched)` when routing reported neither a match nor a
  failure (a terminal middleware that runs before an explicit `UseRouting`) and the full request
  path is traced, releases a reservation that was never used, closes the steps left open, and
  completes the trace with its status. `RequestTracingDecider` decides whether a request is traced,
  from `IncludePaths`, `ExcludePaths` and the matched endpoint.
- **`EndpointMatchedListener`**: observes the `Microsoft.AspNetCore.Routing.EndpointMatched` event
  of the `"Microsoft.AspNetCore"` `DiagnosticListener`. When `RequestTracingDecider` accepts the
  matched endpoint, it publishes the reserved trace with the route template (`PublishReserved`).
  For a Minimal API endpoint, it also opens the `Endpoint` step.
- **`RoutingFailureListener`**: a `MeterListener` on the `aspnetcore.routing.match_attempts`
  instrument of the `"Microsoft.AspNetCore.Routing"` meter, and only on the instrument that the
  `IMeterFactory` of its own host created. When the measurement says `match_status` is `failure`,
  it finds the request through the `AsyncLocal` of `FlowTraceResolver` and publishes the reserved
  trace as `(unmatched)` if the full path is traced, so a terminal middleware or a WebSocket shows
  as running. A branch with its own `UseRouting` fails the routing of the app first, so the trace
  is corrected to the template of the branch endpoint when it matches, or dropped from the
  recorder, with none of its steps, when that endpoint is excluded.
- **`FlowActivityListener`**: bridges `System.Diagnostics.Activity` into `FlowRecorder`. Every
  `Flow.Step(...)` call becomes an `Activity`; this listener decides, per span, whether NetApiFlow
  records it (`ActivityListener.Sample`). It answers `AllData` and never sets the `Recorded` bit, so the
  sampling of the request decides what an exporter receives. The sources it observes come from
  `TrackedActivitySources`, where each live listener of a host with `Enabled = true` also registers the
  `ExternalSources` and the `ILoggerFactory` of the app, which `NetApiFlow.OpenTelemetry` reads. The processor
  logs its decision through the `ILoggerFactory` of the host that registered last. It takes no OpenTelemetry SDK
  dependency (see [ADR-0002](adr/0002-activitysource-nativo-sem-otel-sdk.md)). When
  `ExternalSources` is enabled, it also observes `HttpClient`'s own `ActivitySource` and maps
  outbound calls to a sanitized `Http` span (see [ADR-0012](adr/0012-ingestao-httpclient-via-activitysource-externo.md)).
  It does the same for the `"Npgsql"` source, mapped to a `Database` span.
- **`FlowRecorder`**: in-memory state of every active and recently-completed trace. The single
  source of truth both the dashboard's live view and the persistence path read from.
- **`PersistenceWriter`**: a `BackgroundService` draining a bounded `Channel` of completed traces.
  Nothing calls `ITraceStore.SaveAsync` from the request thread, so persistence I/O never adds
  request latency. After each save it raises `TraceSaved`.
- **`FlowEventPublisher`**: a `BackgroundService`. It subscribes to the trace and span events of
  `FlowRecorder` and to `PersistenceWriter.TraceSaved`, published as `TracePersisted`, and queues
  each one as a `FlowEvent` for every `IFlowEventListener`. Each listener's queue holds at most
  `Limits.EventQueueCapacity` events (5000 by default), and dropped events are counted.
  `SseBroadcaster` is the dashboard's listener and serves `GET /flow/api/stream`.
- **`ITraceStore`**: the one interface every storage package implements. Default is in-memory;
  `NetApiFlow.Storage.PostgreSql` and `NetApiFlow.Storage.SqlServer` persist the same shape via
  raw ADO.NET (see [ADR-0004](adr/0004-storages-ado-net-direto.md)).
- **`NetApiFlow.EntityFrameworkCore`**: `FlowDbCommandInterceptor`, a `DbCommandInterceptor` that
  opens a `Database` step with component `EntityFrameworkCore` for each command. EF Core has no
  global interceptor registration, so it is attached to each `DbContext` by the application. The
  package requires EF Core 8.0.10 or later, on `net8.0` and `net10.0`. Some database errors only
  arrive while the result is read, after the step is closed. The package observes two events of the
  `"Microsoft.EntityFrameworkCore"` `DiagnosticListener`, `SaveChangesFailed` and
  `QueryIterationFailed`, and marks that closed step as the one that failed.
- **`NetApiFlow.MediatR`**: `FlowTrackingBehavior<TRequest, TResponse>`, an `IPipelineBehavior`
  that opens a `UseCase` step named after the request type, with operation `Handle`.
- **Native SQL sources** (`ExternalSources`): `Npgsql` is read from its own `ActivitySource` by
  `FlowActivityListener`. `Microsoft.Data.SqlClient` publishes only a `DiagnosticListener`, so
  `SqlClientCommandListener` reads its events, and only from driver version 6.0 on. The listener
  is always registered but subscribes only when the resolved options include `SqlClient`, decided
  by a hosted service at host start, so a value from the Development default or from
  configuration counts, not only one set in code. In `Development` the three sources are on by
  default. A driver command is recorded as a child of the step that issued it, and dropped only
  when the immediately enclosing step is a NetApiFlow `Database` step (`ExistingDatabaseStep`),
  which is what the EF Core interceptor opens, so a command is never recorded twice. See
  [ADR-0018](adr/0018-ingestao-npgsql-dedup-por-parent.md) and
  [ADR-0024](adr/0024-descarte-de-comando-sql-so-por-step-de-banco.md).
- **Pre-pipeline steps and log correlation**: both are decided from the resolved options, never
  from the `AddNetApiFlow` lambda alone. `FlowResourceFilter` is added to MVC's filters by a
  `FlowResourceFilterMvcOptionsSetup` only when `CapturePrePipelineSteps` is on, and
  `FlowAuthorizationFilterListener` subscribes only then. `FlowLoggerProvider` is always
  registered, and its logger records nothing unless `LogCorrelation.Enabled` is on.
- **Route key**: each stored trace keeps `route_template` as recorded, for display, and a
  `route_key`, the same template reduced by `RouteTemplateNormalizer.NormalizeForComparison`
  (constraints and optional or catch-all markers removed, so `/api/orders/{id:int}` and
  `/api/orders/{id}` are one route). `ITraceStore.GetArchitectureMapAsync` and
  `GetLastSuccessfulAsync` take a `routeKey`, and both SQL stores index `(method, route_key)`.
- **`NetApiFlow.OpenTelemetry`**: `AddNetApiFlowOtlpExport` registers a `TracerProvider` that
  observes the `"NetApiFlow"` `ActivitySource` (and `"System.Net.Http"` when asked) and exports it
  over OTLP. `AddNetApiFlowSource` adds only the source to a tracing the app already has. Both add, once per
  tracer provider, `SamplingWhenNobodyDecides`: a processor with one `ActivityListener` per process, over the
  sources the core tracks (`"NetApiFlow"` and the ones the `ExternalSources` of a live host turns on, read from
  `TrackedActivitySources`, so it works on a tracer provider built outside the host too). When no listener of
  `"Microsoft.AspNetCore"` created the request `Activity` and no `traceparent` came in, it answers
  `AllDataAndRecorded`, so the steps and the calls out of every traced request are exported, as before. In any
  other case it stays out, and they follow the sampling of the request. The exporter reads each `Activity` on its
  own, so neither `Limits.MaxSpansPerTrace` nor tail sampling applies to it, and it also reads a `Flow.Step`
  opened outside a request. The exported volume can exceed what the dashboard shows. With `Enabled = false`,
  nothing is exported. An excluded path exports nothing only while nothing samples the request.
- **`NetApiFlow.Testing`**: `GetFlowTrace` reads the `X-NetApiFlow-TraceId` header off a response
  and returns the trace from the recorder's recently-completed buffer, and assertions such as
  `ShouldHaveNoErrors`, `ShouldCallAtMost`, `ShouldNeverCall` and `ShouldHaveCalled` run on it.
  It references only the core and the framework, so it imposes no assertion library on the
  test project.
- **`NetApiFlow.Dashboard`**: REST + SSE API under `{basePath}/api`, and the compiled Angular
  client served from the same assembly, embedded as a manifest resource (see
  [ADR-0005](adr/0005-dashboard-angular-embutido.md)). Access is gated outside Development unless
  `RequireAuthorization` or `IFlowAccessFilter` is configured (see
  [ADR-0006](adr/0006-dashboard-restrito-a-development.md)). The two routes that write also
  evaluate `DashboardWritePolicy` when it is set, and `GET /config` tells the client with
  `writeAllowed`. In an app that only has JWT, `AddNetApiFlowDashboardCookie` turns on
  `POST {basePath}/api/session`: it trades a bearer token, validated by the app's own
  authentication, for a short `HttpOnly` cookie limited to the dashboard path. The cookie
  authenticates only the dashboard routes, and the page of the dashboard answers without a
  credential so the screen that asks for the token can load (see
  [ADR-0031](adr/0031-painel-num-app-so-com-jwt.md)).
- **`NetApiFlow.Mcp`**: three read-only MCP tools over the same `ITraceStore`, no dependency on
  `NetApiFlow.Dashboard` (see [ADR-0013](adr/0013-servidor-mcp-somente-leitura.md)). It shares the
  dashboard's access gate as linked source files, in `src/Shared/AccessGate`, compiled into both
  packages, with a hook for what is specific to the MCP, and the filter is `IFlowAccessFilter` in
  the core (see [ADR-0015](adr/0015-filtro-de-acesso-unico-no-nucleo.md)).

## Cross-cutting decisions

- Every public package multi-targets `net8.0` and `net10.0` (see
  [ADR-0003](adr/0003-multi-targeting-net8-net10.md)).
- No span, trace or log ever captures a request/response body, argument, header or query string;
  routes are always recorded as templates (see [ADR-0007](adr/0007-nunca-capturar-payload.md)).
- Gitflow and SemVer govern branching and releases (see
  [ADR-0001](adr/0001-gitflow-e-semver.md)).

See `docs/adr/` for the full list, and `docs/plano/contratos.md` for the frozen public surface of
every package.
