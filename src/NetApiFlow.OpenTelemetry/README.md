# NetApiFlow.OpenTelemetry

Exports NetApiFlow traces to any OTLP-compatible backend (Jaeger, Tempo, Aspire Dashboard,
Honeycomb, or any OpenTelemetry Collector), by pointing the OpenTelemetry SDK at the
`ActivitySource` NetApiFlow already produces.

```csharp
using NetApiFlow.OpenTelemetry;

builder.Services.AddNetApiFlowOtlpExport();
```

If your app already configures OpenTelemetry, use `AddNetApiFlowSource()` (same namespace) and not
`AddNetApiFlowOtlpExport()`. It adds only the `"NetApiFlow"` source to the tracing you already have, so
the steps go to the exporters you already set up. `AddNetApiFlowOtlpExport()` adds its exporter to the
tracer provider of your app, and every source your app traces then also goes to the NetApiFlow endpoint.

Four things to know:

- **No `SERVER` span, and your sampler needs it.** NetApiFlow exports its own steps, not the request
  itself, so the first step of each trace has a parent that is not in the backend. Without the ASP.NET Core
  instrumentation, nothing samples the request, and the steps of every traced request are exported. Add
  `OpenTelemetry.Instrumentation.AspNetCore` and call `.AddAspNetCoreInstrumentation()`: the `SERVER` span is
  exported, and the steps follow your sampler. This package asks for the OpenTelemetry SDK 1.16.0 or later.
  Add `OpenTelemetry.Extensions.Hosting` and `OpenTelemetry.Exporter.OpenTelemetryProtocol` in the same
  version as the instrumentation, so every OpenTelemetry package of the app is in one version. On .NET 8,
  do not take version 1.21.0 of the instrumentation: it pulls `System.Diagnostics.DiagnosticSource` 11.0.0,
  and the app stops answering with a `MissingMethodException`.
- **A `traceparent` that says not to record is respected.** The steps of a request that comes in with the
  not-recorded flag are not exported, and its calls out carry the same flag.
- **The service name.** With nothing set, the backend shows `unknown_service:<process name>`. Set the
  `OTEL_SERVICE_NAME` environment variable.
- **The export can send more than the dashboard shows.** With `Enabled = false`, or for a path that
  `ExcludePaths` leaves out, nothing is exported. The exporter reads every other step on its own, so
  what limits the dashboard does not limit the export. Tail sampling (`TailSampling`) does not reduce what
  your backend receives: a trace it leaves out of the history is still exported. The steps above
  `Limits.MaxSpansPerTrace`, and a `Flow.Step` opened outside a request, are exported too.

Install it at the same version as `NetApiFlow`: this package asks for the core at exactly its own version.

See the [project README](https://github.com/Douglasproglima/netapiflow#readme) for quick start
and OTLP export guidance.
