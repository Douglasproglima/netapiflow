# Send NetApiFlow traces to Datadog

NetApiFlow exports every request as an OpenTelemetry trace. Datadog accepts OpenTelemetry traces over
OTLP, so you can read the same flow in Datadog without a Datadog Agent and without a Collector.

This guide sends the traces straight to the OTLP traces intake of Datadog. You install no software on
your machine. You register one line of code and set four environment variables.

## What you need

- A Datadog account on the US1 site, the one you open at `app.datadoghq.com`. Another site uses another
  host, see [Other Datadog sites](#other-datadog-sites).
- A Datadog API key. It is an API key, not an application key. You find it in Datadog under
  Organization Settings, API Keys.
- An ASP.NET Core app with NetApiFlow 0.8.0 or later, `NetApiFlow.OpenTelemetry` and, to see SQL,
  `NetApiFlow.EntityFrameworkCore`.

## 1. Register the export

If you followed the Quick start, add the package and one line:

```bash
dotnet add package NetApiFlow.OpenTelemetry
```

```csharp
using NetApiFlow.OpenTelemetry;

builder.Services.AddNetApiFlow(options => options.CaptureSqlText = true);
builder.Services.AddNetApiFlowOtlpExport();
```

`CaptureSqlText` is what puts the SQL text in the trace. It is off by default. Read
[what it sends](#what-it-sends-to-datadog) before you turn it on in a real app.

If your app already configures OpenTelemetry, use `AddNetApiFlowSource()` and your own exporter, as the
[README](../../README.md#otlp-export) explains.

## 2. Set the environment variables

The key never goes in code or in a file of the repository. Keep it in an environment variable of your
machine, here `DD_API_KEY`, and build the OpenTelemetry variables from it.

```bash
export OTEL_SERVICE_NAME="orders-api"
export OTEL_EXPORTER_OTLP_ENDPOINT="https://otlp.datadoghq.com"
export OTEL_EXPORTER_OTLP_PROTOCOL="http/protobuf"
export OTEL_EXPORTER_OTLP_HEADERS="dd-api-key=${DD_API_KEY},compute_stats=true"
```

On Windows PowerShell:

```powershell
$env:OTEL_SERVICE_NAME = "orders-api"
$env:OTEL_EXPORTER_OTLP_ENDPOINT = "https://otlp.datadoghq.com"
$env:OTEL_EXPORTER_OTLP_PROTOCOL = "http/protobuf"
$env:OTEL_EXPORTER_OTLP_HEADERS = "dd-api-key=$($env:DD_API_KEY),compute_stats=true"
```

- `OTEL_SERVICE_NAME` is the name Datadog shows as the service.
- The endpoint is the host only. The exporter adds `/v1/traces` itself.
- Datadog accepts `http/protobuf` and `http/json` and does not accept `grpc`. The default of the
  OpenTelemetry .NET exporter is `grpc`, so the protocol line is not optional.
- `compute_stats=true` asks Datadog to compute the APM trace metrics (hits, errors, latency). Without it,
  traces sent straight to the intake have no trace metrics.

Use these general variables. Some Datadog pages show `OTEL_EXPORTER_OTLP_TRACES_*` variables instead. From
NetApiFlow 0.9.0 the export also reads them, and they win over the general ones. `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT`
is used as written, so it needs the whole address, with `/v1/traces`. Before 0.9.0, setting only those made the app
send nothing, and say nothing.

## 3. Run the app and make a request

```bash
dotnet run
curl <the URL that dotnet run prints>/api/orders/1
```

The exporter sends in batches, about every 5 seconds. Wait a little before you look in Datadog.

## 4. Find the trace in Datadog

Open APM, then Traces. Search for spans of your service, `service:orders-api`, with the time range on
Live Search, Past 15 Minutes. Each request is one trace with one span per step. In this app there are three:
the route, `Minimal API.GET /api/orders/{id:int}`, the service call `OrderService.FindAsync` and the SQL
command `EntityFrameworkCore.SELECT Orders`. Three requests give 9 spans. The screen below shows 12, because the run behind it made four requests: the
three and one warm-up request.

![The list of spans of the service orders-api in APM, Traces, with the three steps of each request](../images/datadog/datadog-spans-list.png)

The Method and Status Code columns stay empty. Datadog shows these spans as Internal, and the spans of
NetApiFlow carry no HTTP attributes.

Click a span to open the trace. The flame chart shows the steps nested, with their times.

![The trace in the flame chart, with the route, the service call and the SQL command nested](../images/datadog/datadog-trace-flame-chart.png)

## 5. Read the SQL text

Select the SQL span and read its attributes. The text of the command is there.

![The attributes of the SQL span, with the command text under db, statement, text](../images/datadog/datadog-sql-span-attributes.png)

NetApiFlow sends the command text under `db.query.text`, the name of the OpenTelemetry semantic
conventions. Datadog shows it under another name, `db.statement.text`, nested as `db`, `statement`, `text`.
Build your searches on the Datadog name. Up to 0.8.0, NetApiFlow also sent an attribute called `sql`.

## 6. Go from the dashboard to Datadog

The id that Datadog shows as `trace_id` is not the id that the NetApiFlow dashboard shows as "Trace". They
are two ids, on purpose:

- `trace_id` in Datadog is the W3C trace id of the request. ASP.NET Core takes it from the `traceparent`
  header of the call, or creates one. Several requests of the same operation can share it.
- The "Trace" id of the dashboard is the id that NetApiFlow creates for each request, random, with 32
  hexadecimal characters. It is the value of the `X-NetApiFlow-TraceId` header when you turn
  `EmitTraceIdHeader` on.

Every span that NetApiFlow itself creates carries the second id in the attribute `netapiflow.trace_id`. To find
in Datadog the request you have open in the dashboard, search for it:

```
@netapiflow.trace_id:<the Trace id of the dashboard>
```

![A search by @netapiflow.trace_id that finds the three spans of one request](../images/datadog/datadog-search-by-netapiflow-trace-id.png)

## 7. Add the metrics

`AddNetApiFlowOtlpExport` exports traces only. NetApiFlow also counts what it drops on a meter named
`NetApiFlow`, with one counter for each limit (the [README](../../README.md#metrics) lists them). To read the
counters in Datadog, add the meter to the OpenTelemetry metrics of your app, with one more registration:

```csharp
using OpenTelemetry.Metrics;

builder.Services.AddOpenTelemetry().WithMetrics(metrics => metrics
    .AddMeter("NetApiFlow")
    .AddOtlpExporter());
```

The metrics use the same four environment variables of step 2. The exporter adds `/v1/metrics` to the
endpoint, as it adds `/v1/traces` for the traces. Add one more variable:

```bash
export OTEL_EXPORTER_OTLP_METRICS_TEMPORALITY_PREFERENCE="delta"
```

```powershell
$env:OTEL_EXPORTER_OTLP_METRICS_TEMPORALITY_PREFERENCE = "delta"
```

This variable is not optional. The Datadog metrics intake requires delta temporality for counters. The
OpenTelemetry .NET exporter sends cumulative by default, and this was measured: without the variable the
counters leave the app as cumulative sums, and the Datadog page says that the intake drops cumulative
counters and still answers with success, so nothing shows up and nothing fails.

The exporter sends the metrics about every 60 seconds. For a first run, set `OTEL_METRIC_EXPORT_INTERVAL`, in
milliseconds, to a smaller value, such as `10000`.

A counter that never moved is not sent. To see one move, lower a limit. This app opens three steps for each
request, the route, the service call and the SQL command, so this line makes each request drop one step:

```csharp
builder.Services.AddNetApiFlow(options =>
{
    options.CaptureSqlText = true;
    options.Limits.MaxSpansPerTrace = 2;
});
```

Each request then adds 1 to `netapiflow.spans.dropped`. Put the limit back to its default, 300, when you are done.

### What Datadog shows

Open Metrics, then Catalog, and search for `netapiflow`. The metric keeps its name, `netapiflow.spans.dropped`.
Datadog lists it as a Count, with Metrics API as the origin product and OTLP as the subproduct. It has one
tag, `service`, with the value `service:orders-api`. The guide sets no `dd-otel-metric-config` header, and the
tag is there anyway.

![The panel of the metric netapiflow.spans.dropped in the Metrics Catalog, with the type Count and the tag service](../images/datadog/datadog-metric-detail.png)

To see the numbers, open Metrics, then Explorer, and query `sum:netapiflow.spans.dropped{*}.as_count()`. The app
sends the metric every 10 seconds in the run behind these screens, and sends only the change since the last
send, which is what delta temporality means. Datadog draws one point for each send.

![The query sum:netapiflow.spans.dropped as a count in the Metrics Explorer, with two points](../images/datadog/datadog-metric-explorer.png)

The app of this run served eight requests, and each one dropped one step. It sent the metric twice. The first send
carried the five requests that came before it, and the second carried the other three. Datadog shows the two
points, 5 and 3. Turn the visualization into a Query Value and the total of the window is 8.

![The same query as a Query Value, with the total 8](../images/datadog/datadog-metric-total.png)

## How long Datadog keeps it

Live Search shows the spans of the last 15 minutes. To keep traces longer than that, Datadog needs a
retention filter, which you create in Datadog. A Historical Search over the same window found nothing in
the trial account of this guide, where no retention filter was set up. This guide did not set one.

## What it sends to Datadog

- The name of each step, its time and its status. Tail sampling does not reduce this: a trace that it leaves
  out of the history of the dashboard still reaches Datadog.
- The error message of a failed step, sanitized and cut at `Limits.MaxErrorMessageLength` characters (300 by
  default). That message can carry a value of the request. PostgreSQL and SQL Server put the value in the message of
  a conversion that fails, and SQL Server also puts it in the message of a duplicate key, even with
  `CaptureSqlText` off.
- The route as a template, such as `/api/orders/{id}`. Never the URL of the request.
- With the metrics of step 7, the counters of what NetApiFlow drops. They carry the service name and no data of
  your requests.
- With `CaptureSqlText` on, the text of each SQL command, in the `db.query.text` attribute. NetApiFlow
  never records the value of a parameter, but a value that EF Core writes into the command text as a
  literal reaches Datadog.

Apart from what an error message carries, it never sends a request body, a header, a query string or the argument
of a method.

## If nothing shows up

First rule out the common causes:

- Before NetApiFlow 0.9.0, you set the `OTEL_EXPORTER_OTLP_TRACES_*` variables and not the general ones. Nothing was
  sent, and the app said nothing.
- You set `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT` with the host only. It is used as written, without `/v1/traces`.
- You did not set `OTEL_EXPORTER_OTLP_PROTOCOL`. The exporter then tries `grpc`, which the intake does not
  accept.
- You did not set `OTEL_EXPORTER_OTLP_METRICS_TEMPORALITY_PREFERENCE` to `delta`. The app then sends cumulative
  counters, which Datadog drops with a success answer, so the metrics never show up.
- The key is wrong or empty.
- You are looking at the wrong window. Live Search keeps 15 minutes.

To see what the exporter does, create a file called `OTEL_DIAGNOSTICS.json` in the folder that holds the
app, next to its `.dll`:

```json
{ "LogDirectory": "otel-diagnostics", "FileSize": 1024, "LogLevel": "Verbose" }
```

Run the app again and open the log file that appears in `otel-diagnostics`. A line such as
`Export succeeded for https://otlp.datadoghq.com/v1/traces` means that the intake accepted the batch.
With `Warning` the log stays silent when the export works. `FileSize` is in kilobytes, and the SDK
creates the file with that full size. Delete the file when you are done: the log can show the names of
your steps.

## Other Datadog sites

The host of the intake follows the site. The Datadog page for the OpenTelemetry Collector writes it as
`https://otlp.<your Datadog site>`. This guide was followed only on US1.

## What was tested

This guide was followed from the first step to the last, on a Datadog trial account on the US1 site, with
the OpenTelemetry .NET exporter 1.20.1 and a build of NetApiFlow 0.8.0 made before its release. The
screens above come from that run, and the metrics of step 7 were followed on the same account in a second run.

It was followed again on 29 December 2026 with a build of NetApiFlow 0.9.0 made before its release, on the same
site and with the same exporter version, on .NET 8 and .NET 10. On .NET 10, it was also followed with only the
`OTEL_EXPORTER_OTLP_TRACES_*` variables. The steps, the search by `@netapiflow.trace_id`, the SQL text, the failed
step and the metric of step 7 all reached Datadog.

The Datadog screens can change.
