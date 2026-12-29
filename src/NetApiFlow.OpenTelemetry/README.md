# NetApiFlow.OpenTelemetry

Exports NetApiFlow traces to any OTLP-compatible backend (Jaeger, Tempo, Aspire Dashboard,
Honeycomb, or any OpenTelemetry Collector), by pointing the OpenTelemetry SDK at the
`ActivitySource` NetApiFlow already produces.

```csharp
using NetApiFlow.OpenTelemetry;

builder.Services.AddNetApiFlowOtlpExport();
```

If your app already configures OpenTelemetry, use `AddNetApiFlowSource()` (same namespace) and not
`AddNetApiFlowOtlpExport()`. It adds the `"NetApiFlow"` source to the tracing you already have, and no
exporter, so the steps go to the exporters you already set up. It also adds a processor that marks a traced
request as recorded when nothing samples it (see below). Calling it again on the same tracer provider adds nothing. `AddNetApiFlowOtlpExport()` adds its exporter to the
tracer provider of your app, and every source your app traces then also goes to the NetApiFlow endpoint.

Four things to know:

- **No `SERVER` span, and your sampler needs it.** NetApiFlow exports its own steps, not the request
  itself, so the first step of each trace has a parent that is not in the backend. Without the ASP.NET Core
  instrumentation, nothing samples the request, and the steps of every traced request are exported, with the
  calls out that NetApiFlow tracks when you add their source. Add
  `OpenTelemetry.Instrumentation.AspNetCore` and call `.AddAspNetCoreInstrumentation()`: the `SERVER` span is
  exported, and the steps follow your sampler. This package asks for the OpenTelemetry SDK 1.16.0 or later.
  Add `OpenTelemetry.Extensions.Hosting` and `OpenTelemetry.Exporter.OpenTelemetryProtocol` in the same
  version as the instrumentation, so every OpenTelemetry package of the app is in one version. On .NET 8,
  do not take version 1.21.0 of the instrumentation: it pulls `System.Diagnostics.DiagnosticSource` 11.0.0,
  and the app stops answering with a `MissingMethodException`.
- **A `traceparent` that says not to record is respected**, as long as ASP.NET Core opens an `Activity` for
  the request and your sampler follows the parent, as the default does. The steps of a request that comes in
  with the not-recorded flag are not exported, and its calls out carry the same flag. So a client can take its
  own requests out of the export, which up to 0.8.0 had every traced request. With no log provider
  (`ClearProviders()`), ASP.NET Core opens that `Activity` only with the ASP.NET Core instrumentation or with
  `CapturePrePipelineSteps` on. Without them, nothing reads the `traceparent`, and your sampler decides the
  first step.
- **The service name.** With nothing set, the backend shows `unknown_service:<process name>`. Set the
  `OTEL_SERVICE_NAME` environment variable.
- **The export can send more than the dashboard shows.** With `Enabled = false`, nothing is exported. The
  exporter reads every other step on its own, so what limits the dashboard does not limit the export. Tail
  sampling (`TailSampling`) does not reduce what your backend receives: a trace it leaves out of the history is
  still exported. The steps above `Limits.MaxSpansPerTrace`, and a `Flow.Step` opened outside a request, are
  exported too. A path that `ExcludePaths` leaves out exports nothing only while nothing samples the request:
  with the ASP.NET Core instrumentation, or with no log provider, its `Flow.Step` steps are exported.

Install it at the same version as `NetApiFlow`: this package asks for the core at exactly its own version.

See the [project README](https://github.com/Douglasproglima/netapiflow#readme) for quick start
and OTLP export guidance.
