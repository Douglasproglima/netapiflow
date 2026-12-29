# NetApiFlow

See, live, the path every HTTP request takes through your own ASP.NET Core API: Controller/Endpoint → Handler → Services → Repositories → SQL, with per-step duration, where it failed, what was slow, and what never ran.

[![NuGet](https://img.shields.io/nuget/v/NetApiFlow.svg)](https://www.nuget.org/packages/NetApiFlow)
[![CI](https://github.com/Douglasproglima/netapiflow/actions/workflows/ci.yml/badge.svg)](https://github.com/Douglasproglima/netapiflow/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![.NET 8 | .NET 10](https://img.shields.io/badge/.NET-8%20%7C%2010-512BD4)](https://dotnet.microsoft.com/)

🇧🇷 [Leia em português](README.pt-BR.md)

![The flow graph lighting up live as a request executes](docs/images/flow-demo.gif)

> The GIF above is recorded from `samples/SampleApi.Controllers` with the dashboard mounted.
> See [Quick start](#quick-start) to reproduce it yourself.

[Website](https://douglasproglima.github.io/netapiflow-site/en/) · [Live demo](https://douglasproglima.github.io/netapiflow-site/demo/)

## What it is, and what it isn't

NetApiFlow instruments your own API's internal call path, not external latency, not
infrastructure metrics, not distributed tracing across services. It answers "where did *this*
request spend its time, inside *my* code" for a single ASP.NET Core process.

It is **not**:

- A distributed tracing system (no cross-service context propagation). NetApiFlow's own
  `ActivityListener` coexists peacefully with the OpenTelemetry SDK (see
  [`docs/adr/0002-activitysource-nativo-sem-otel-sdk.md`](docs/adr/0002-activitysource-nativo-sem-otel-sdk.md)),
  and `NetApiFlow.OpenTelemetry` exports its traces to any OTLP backend (see
  [OTLP export](#otlp-export)).
- An APM (no alerting, no dashboards beyond the one it ships, no long-term metrics storage
  beyond what you configure via a storage package).
- A profiler (it measures the steps you mark, not every method call in your process).

## Quick start

In a project created with `dotnet new webapi`:

```bash quickstart:packages
dotnet add package NetApiFlow
dotnet add package NetApiFlow.Dashboard
```

> **Update all the NetApiFlow packages together.** Each package asks for the core at exactly its own
> version. If they do not match, NuGet tells you when it restores: `NU1605` (an error) when the core
> is older than a package needs, and `NU1608` (a warning, worth turning into an error) when it is newer.
> When the app starts with versions that do not match, each package that is out of step also logs one
> warning, `CoreVersionDiffers`, that names both versions.

Then add the NetApiFlow lines to the `Program.cs` the template generated. On .NET 10, `AddOpenApi()`
and `MapOpenApi()` are the template's own, so keep them: the dashboard's Runner lists your endpoints
from your app's OpenAPI document, which is `/openapi/v1.json` unless you set `OpenApiDocumentPath`.
The `/hello` line stands for your own endpoints. On .NET 8, read the note under the block.

```csharp quickstart:program
using NetApiFlow;
using NetApiFlow.Dashboard;
using NetApiFlow.Dashboard.Endpoints;
using NetApiFlow.Marking;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOpenApi();
builder.Services.AddNetApiFlow();
builder.Services.AddNetApiFlowDashboard();

var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapNetApiFlowDashboard(); // mounted at /flow by default

app.MapGet("/hello", () => "Hello");

app.Run();
```

**On .NET 8**, the `dotnet new webapi` template has no `AddOpenApi()` and no `MapOpenApi()`. It uses
Swashbuckle: `AddSwaggerGen()`, `UseSwagger()` and `UseSwaggerUI()`. Pasting those two lines gives
`CS1061`. Keep what the template generated, leave the two lines out, and point the Runner at the
document Swashbuckle serves:

```csharp
builder.Services.AddNetApiFlow(options => options.OpenApiDocumentPath = "/swagger/v1/swagger.json");
```

Without that path the Runner says it could not load the OpenAPI document and lists no endpoint.
Nothing else in the Quick start changes.

Calling `AddNetApiFlow(...)`, `AddNetApiFlowDashboard()`, `AddNetApiFlowMediatR()` or
`AddNetApiFlowOtlpExport(...)` again is safe, for example from an extension method of your own or
from a test. Nothing is registered twice, and the options of every call to `AddNetApiFlow(...)` and
`AddNetApiFlowOtlpExport(...)` are applied, in the order of the calls.

MVC controllers and Minimal API endpoints become a step on their own, with nothing to mark. That
includes the default `dotnet new webapi` template. A Minimal API endpoint gets one `Endpoint` step
for each traced request, from the moment routing picks it to the end of the request, so the step
also counts the middleware that runs in between, such as authentication. That includes a handler with the
signature of a `RequestDelegate`, such as `async (HttpContext context) => ...`, when the route is mapped with an
HTTP method, as `MapGet` does. The same handler on `app.Map(...)` gets no step. The endpoints that ASP.NET Core
maps by itself, such as `MapFallbackToFile`, `MapHealthChecks` and the SignalR hubs, get no `Endpoint` step.
A request that matches no route, a 404 or a static file for example, is still recorded and listed. It has no steps unless something it runs records one, such as an EF Core or
`HttpClient` call in a terminal middleware (see the note on `(unmatched)` further down).

To turn the automatic step off, set `CaptureMinimalApiEndpoints = false`. A Minimal API endpoint
then becomes a step only with `.WithNetApiFlowTracking()`, on the endpoint or on a whole group
(`app.MapGroup("/api").WithNetApiFlowTracking()`). Marking an endpoint while the option is on does
no harm: it never gets two steps.

To draw the layers under the endpoint too, add these lines where you register your own services,
before `builder.Build()`. The `using NetApiFlow.Marking;` at the top of the block above is for the
last one:

```csharp quickstart:registrations
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.TrackFlowByConvention();
```

Every interface of your own code whose implementation is named `*Service`, `*Repository` or
`*Handler` then becomes a step, with the matching component type. Call it after the
registrations: one made later is not tracked, and the host logs a warning that names it.
[Marking forms](#marking-forms) has the other ways.

Open `http://localhost:<port>/flow` and send a request to the endpoint. See
[Dashboard security in production](#dashboard-security-in-production) before deploying this
anywhere but your own machine.

## Marking forms

NetApiFlow needs to know where one step ends and the next begins. Pick whichever form fits each
layer. They compose freely in the same request. `AddFlowTracked`, `DecorateFlowTracked` and
`TrackFlowByConvention` are in the `NetApiFlow.Marking` namespace, so `Program.cs` needs
`using NetApiFlow.Marking;` at the top, next to the `using NetApiFlow;` the Quick start already has.
The `using NetApiFlow;` covers `.WithNetApiFlowTracking()` and `ComponentType`.

| Form | What it does | When to use it |
|---|---|---|
| `.WithNetApiFlowTracking()` | Wraps a Minimal API endpoint, or every endpoint of a `MapGroup`, in an `Endpoint` step | Only with `CaptureMinimalApiEndpoints = false`. Otherwise every Minimal API endpoint already gets the step, and MVC controllers always do |
| `Flow.Step(...)` | Manually opens and closes a step around a block of code | Any code, no dependency on DI |
| `.WithoutNetApiFlowTracking()` | Keeps an endpoint, a group, `MapControllers()` or `MapHealthChecks()` out of tracing | A health check, a metrics route, any route that must never show up in history, also under a `PathBase` |
| `AddFlowTracked<TInterface, TImpl>(...)` | Wraps every call to an interface's implementation in a step, via a dynamic proxy | A repository/service interface already registered in DI |
| `TrackFlowByConvention()` | Wraps the `*Service`, `*Repository` and `*Handler` interfaces of your own code in steps, each with its component type | A layered app: one line after your registrations |
| `DecorateFlowTracked(predicate, ...)` | Same as above, applied in bulk to every registration matching a predicate | Many interfaces that share a naming convention you choose yourself |
| `NetApiFlow.MediatR` | A pipeline behavior that wraps every `IRequest` handled by MediatR. Register it with `builder.Services.AddNetApiFlowMediatR()` (namespace `NetApiFlow.MediatR`) next to your `AddMediatR(...)`. Without that call, no MediatR step is recorded, and the app logs one line at `Information` at startup that names the call | Projects already using MediatR for commands/queries |
| `NetApiFlow.EntityFrameworkCore` | A `DbCommandInterceptor` that marks each SQL command as a `Database` step | Projects using EF Core |

Manual form, used explicitly:

```csharp
using NetApiFlow;

public async Task<Order?> FindAsync(int id, CancellationToken cancellationToken)
{
    using var step = Flow.Step(nameof(OrderRepository), nameof(FindAsync), ComponentType.Repository);
    return await _dbContext.Orders.FindAsync([id], cancellationToken);
}
```

`Flow` lives in the `NetApiFlow` namespace, so `using NetApiFlow;` is all it needs, from a
top-level `Program.cs` too. If another library you import also has a type named `Flow`, write
`NetApiFlow.Flow.Step(...)`, or give it an alias such as `using Tracing = NetApiFlow.Flow;` and call
`Tracing.Step(...)`.

A manual step does not see the exception of the block it wraps. If the block throws and you never call
`MarkError`, the step is recorded as `Success`, and only the step above it (the `Endpoint` or the
`Controller`) is marked as failed. To make the step itself show the failure, catch the exception and call
`step.MarkError(exception)` before you rethrow it.

In 0.6.0 this class was renamed from `NetApiFlow.NetApiFlow` to `Flow`, and the dashboard and the MCP
server are mounted with `MapNetApiFlowDashboard` and `MapNetApiFlowMcp`, not with `UseNetApiFlowDashboard`
and `UseNetApiFlowMcp`. The old names stopped working in 0.8.0. The CHANGELOG says what to use in their place.

Automatic form, from `samples/SampleApi.Controllers/Program.cs`: `OrderService`/`OrderRepository`
carry no NetApiFlow code at all, every call to them is tracked because of this one registration:

```csharp
builder.Services.AddFlowTracked<IOrderRepository, OrderRepository>(ComponentType.Repository);
builder.Services.AddFlowTracked<IOrderService, OrderService>(ComponentType.Service);
```

One line covers the usual layers. Call `TrackFlowByConvention` after your own registrations:

```csharp
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.TrackFlowByConvention(); // after the registrations above
```

It tracks `*Service` as a `Service`, `*Repository` as a `Repository` and `*Handler` as a `UseCase`,
for the interfaces whose implementation is a type of your application's entry assembly. It never
touches a type of the framework, of a third-party package or of NetApiFlow. When the repositories
live in another assembly, name it, or a namespace:

```csharp
builder.Services.TrackFlowByConvention(options =>
{
    options.IncludeAssembly(typeof(OrderRepository).Assembly);
    options.IncludeNamespacePrefix("MyCompany.Orders");
});
```

Any of the two calls replaces the default scope, the entry assembly. Under `WebApplicationFactory`
the entry assembly is the test host, so name yours with
`options.IncludeAssembly(typeof(Program).Assembly)`, or the shortcut tracks none of your services
in those tests. A MediatR handler is left out,
because `NetApiFlow.MediatR` already opens its step. Two cases the shortcut cannot cover are
logged as warnings when the host starts, naming the types: a registration made after the call,
and a registration made by factory, for which `AddFlowTracked<TInterface, TImplementation>` is the
way. It stays optional, `AddNetApiFlow()` never turns it on.

`DecorateFlowTracked` is what it is built on: it decorates every interface already registered in DI
whose implementation type matches a predicate you write. Add the assembly to the predicate, or it
also matches types of the framework and of other packages:

```csharp
builder.Services.DecorateFlowTracked(
    type => type.Assembly == typeof(Program).Assembly && type.Name.EndsWith("Repository"),
    ComponentType.Repository);
```

The predicate receives the concrete implementation type registered in DI, never the interface, so
matching on an interface-only naming convention (`IOrderRepository`) will not work. A type of
NetApiFlow itself is never decorated, whatever the predicate says.

### EF Core database commands

`NetApiFlow.EntityFrameworkCore` takes two steps, not one. `AddNetApiFlowEntityFrameworkCore()`
only registers `FlowDbCommandInterceptor` in DI. You attach it to each `DbContext` yourself,
because EF Core has no global interceptor registration:

```csharp
using Microsoft.EntityFrameworkCore;
using NetApiFlow.EntityFrameworkCore;

builder.Services.AddNetApiFlowEntityFrameworkCore();

builder.Services.AddDbContext<AppDbContext>((sp, options) =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default"));
    options.AddInterceptors(sp.GetRequiredService<FlowDbCommandInterceptor>());
});
```

`FlowDbCommandInterceptor` is in `NetApiFlow.EntityFrameworkCore`, and `UseNpgsql` and `AddInterceptors` are in
`Microsoft.EntityFrameworkCore`: keep both `using` lines at the top of `Program.cs`.

The package works with EF Core 8.0.10 or later, on `net8.0` and on `net10.0`. It was tested on
EF Core 8, 9 and 10.

### Tagging a step

A step opened with `Flow.Step(...)` accepts free key/value tags, recorded on that span:

```csharp
using NetApiFlow;

using var step = Flow.Step(nameof(OrderService), nameof(ConfirmAsync), ComponentType.Service);
step.Tag("order.status", order.Status);
step.Tag("payment.provider", provider.Name);
```

`Tag` takes a `string`, an `int`, a `long`, a `double`, a `bool` or an enum value. A number is
recorded as text in the invariant culture, a `bool` as `true` or `false`, and an enum value as the
name of its member. A null key or value is ignored and logs a warning, so a tag never breaks the
request.

Call `Tag` at any point while the step is open, not only right after opening it: tags are read off
the step when it completes. A key starting with `netapiflow.` is reserved and never recorded.
`Limits.MaxTagsPerSpan` caps how many tags a span keeps (extra ones are discarded and counted),
and `Limits.MaxTagValueLength` truncates a long value without dropping the tag. Both are in
[Configuration](#configuration).

> **A tag value is never sanitized.** Every other field NetApiFlow records is either structural or
> passed through the error sanitizer. A tag is free text you chose to store, so it is persisted
> and served exactly as written. Keep it to identifiers and short labels, never a request payload,
> a user's data or a credential.

Tags travel on `FlowSpan.Tags`: `GET /traces/{traceId}`, `Flow.GetRecentTrace`,
`NetApiFlow.Mcp`'s `get_trace` and both storage packages all carry them. The dashboard shows the
command text, the `sql` tag, in the details of a database step, and no other tag in this version.

## Asserting on flow in tests

An integration test built on `WebApplicationFactory<TEntryPoint>` already has the response its
own request just produced. `Flow.GetRecentTrace` reads that trace straight from a buffer in memory
that holds, by default, the last 500 completed traces (`Limits.MaxRecentlyCompletedTraces`), whether or not
they were already persisted, so there's no
`Task.Delay` or retry loop waiting for the asynchronous write to finish:

```csharp
using Microsoft.AspNetCore.Mvc.Testing;
using NetApiFlow;

public class OrdersEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task GetOrder_DoesNotTriggerMoreThanOneDatabaseQuery()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/orders/42");

        var traceId = response.Headers.GetValues("X-NetApiFlow-TraceId").Single();
        var trace = Flow.GetRecentTrace(factory.Services, traceId);

        Assert.NotNull(trace);
        Assert.Equal(1, trace.Spans.Count(s => s.Type == ComponentType.Database));
    }
}
```

The test project needs the `Microsoft.AspNetCore.Mvc.Testing` package, in the version of your .NET.
`WebApplicationFactory<Program>` also needs the test project to see the `Program` class of the app. The
.NET 10 template needs nothing. The .NET 8 template makes `Program` internal, so the test project does not
compile (`CS0122`) until you add this line at the end of the app's `Program.cs`:

```csharp
public partial class Program { }
```

`GetRecentTrace` returns a plain `FlowTraceDetail` (the `FlowTrace` and the `FlowSpan`s it
recorded), not an assertion DSL: query `trace.Spans` with whatever LINQ expresses the rule
("no more than N database calls", "this route never calls that repository", "no step failed")
and whatever assertion library the test project already uses, xUnit's own `Assert` included.
It returns `null` when the trace already aged out of the in-memory buffer (by default 500 traces,
`Limits.MaxRecentlyCompletedTraces`, completed between the call and the assertion) or when NetApiFlow was never registered, never when the HTTP
call itself failed.

### `NetApiFlow.Testing`

The same test, written with the optional `NetApiFlow.Testing` package, which skips the header
read and the null check and names the rule instead of spelling out the LINQ:

```csharp
using Microsoft.AspNetCore.Mvc.Testing;
using NetApiFlow;
using NetApiFlow.Testing;

public class OrdersEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task GetOrder_DoesNotTriggerMoreThanOneDatabaseQuery()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/orders/42");

        response.GetFlowTrace(factory.Services)
            .ShouldHaveNoErrors()
            .ShouldCallAtMost(ComponentType.Database, 1)
            .ShouldHaveCalled("OrderRepository", "FindAsync")
            .ShouldNeverCall("PaymentGateway");
    }
}
```

Five assertions, all chainable: `ShouldHaveStatus`, `ShouldHaveNoErrors`, `ShouldCallAtMost`,
`ShouldHaveCalled` and `ShouldNeverCall`. `ShouldHaveCalled`/`ShouldNeverCall` match on the
component alone when the operation is left out, or on the exact pair when it is given.

The package references nothing but `NetApiFlow` itself, so it imposes no assertion library on
your test project. A failed assertion throws `FlowAssertionException` with a message saying what
was expected and what was found, for example
`Expected at most 1 Database call, found 5.`; every test framework reports that as a failure.
`GetFlowTrace` throws the same exception instead of returning `null` when the response carries no
`X-NetApiFlow-TraceId` header or the trace already left the buffer.

## Optional packages

| Package | Adds |
|---|---|
| [`NetApiFlow.Dashboard`](https://www.nuget.org/packages/NetApiFlow.Dashboard) | The REST/SSE API and the embedded Angular UI |
| [`NetApiFlow.MediatR`](https://www.nuget.org/packages/NetApiFlow.MediatR) | Automatic tracking of MediatR requests |
| [`NetApiFlow.EntityFrameworkCore`](https://www.nuget.org/packages/NetApiFlow.EntityFrameworkCore) | Tracking of EF Core database commands, once the interceptor is attached to your `DbContext` |
| [`NetApiFlow.Storage.PostgreSql`](https://www.nuget.org/packages/NetApiFlow.Storage.PostgreSql) | Persists traces to PostgreSQL instead of memory |
| [`NetApiFlow.Storage.SqlServer`](https://www.nuget.org/packages/NetApiFlow.Storage.SqlServer) | Persists traces to SQL Server instead of memory |
| [`NetApiFlow.Mcp`](https://www.nuget.org/packages/NetApiFlow.Mcp) | A read-only MCP server so an AI agent can query traces directly |
| [`NetApiFlow.OpenTelemetry`](https://www.nuget.org/packages/NetApiFlow.OpenTelemetry) | Exports traces to any OTLP backend (Jaeger, Tempo, Aspire Dashboard, Honeycomb, a collector) |
| [`NetApiFlow.Testing`](https://www.nuget.org/packages/NetApiFlow.Testing) | Assertions over the recorded flow, for integration tests |

The core (`NetApiFlow`) has zero dependencies beyond the ASP.NET Core shared framework. Every
one of the above is opt-in.

`NetApiFlow.MediatR` asks for MediatR 12.5.0, which is under the Apache-2.0 license. MediatR 13.0.0 and
later changed the license: their package carries a `LICENSE.md` that says Reciprocal Public License 1.5,
or a commercial license of Lucky Penny Software for those who do not want to release the source of what
they build. Read it before your app moves to MediatR 13 or later.

## Reading the graph

Every node is one step. Color reinforces its state, but never is the only signal: each state
also has a distinct icon and text label, so the graph stays legible to color blindness or a
black-and-white printout.

| State | Meaning |
|---|---|
| ⏳ Waiting | Inferred from a previous successful execution of this endpoint (the "blueprint"); the current request hasn't reached this step yet |
| ▶ Running | Currently executing |
| ✓ Completed | Finished without error, under the slow threshold |
| ⚠ Slow | Finished without error, at or above the configured slow threshold |
| ✕ Error | Finished with an exception or answered a 5xx, or a descendant step failed |
| ∅ Not executed | The blueprint expected this step, but the request finished without reaching it (e.g. an early return, a short-circuited branch) |
| ⊘ Cancelled | The client aborted the request and the step stopped with an `OperationCanceledException`, or a step below it was cancelled. It is not counted as an error |

The blueprint of a trace is the last successful execution of the same method and route that started
before it. By default, a trace is never drawn with steps that only a later execution ran, so an old trace looks
the same today as it did when it ended. The first execution of an endpoint has no blueprint, so it
shows no Waiting or Not executed node. If retention already removed the execution that would have
been the blueprint, the trace is drawn from the one before it, or with none. When a trace has steps
that were not executed, the details panel names the execution they were compared with, with its
time, and links to it. "Choose another run" lists the successful executions of the same route and
method, and you may pick one that ran after the trace. The choice goes in the URL (`reference=<trace id>`), so it survives a reload and a
copied link. "Back to the default reference" takes it out.

A `Database` node also shows an N+1 badge, e.g. `⚠ ×12`, when 3 or more `Database` steps in the
same trace share the same component and operation, even under different parents. That shape is
what a classic N+1 loop produces: one query per loop iteration, same SQL format, different
instance of the step in the loop.

A finished trace also shows how much of its total duration isn't covered by any recorded step,
e.g. "30% of the time (55 ms of 183 ms) is not covered by any recorded step." The math is the
union of every step's `[startedAt, endedAt)` interval, not a naive sum of durations, so a nested
step or two parallel branches of a `Task.WhenAll` never get counted twice.

A step is only drawn as Cancelled when something tells NetApiFlow that it was cancelled. These steps become Cancelled:

- the `Endpoint` step;
- the outbound HTTP call;
- the Npgsql command;
- the SqlClient command, sent straight through the driver, with Dapper or plain ADO.NET;
- the EF Core command;
- the steps NetApiFlow opens around your code, which close with the exception: the controller action, the MediatR
  handler, and the classes registered with `AddFlowTracked` or `TrackFlowByConvention`;
- a manual step on which you call `MarkError` with the `OperationCanceledException`.

The steps above a cancelled step become Cancelled too, unless a sibling step failed for real. A manual step you only
dispose, without `MarkError`, is still recorded as Completed, as the note after the `Flow.Step` example says, as long as
no step below it was cancelled. The SqlClient driver reports the cancellation of a command as a `SqlException`, and
NetApiFlow takes it for a cancellation only when the request was aborted by the client and the exception carries the
driver's error number 0, which is what the driver sets for a command cancelled through its token. A database error, which
has its own number, and a command timeout (number -2) still end as Error. Number 0 is the generic client-side error of the
driver, so another client-side failure that happens after the client left, such as a connection that drops, also ends as
Cancelled. The number is read from `Exception.Data`, which is what the driver does today and not a promise of it. The trace
of such a request ends as Cancelled too.

The same seven states are listed in a fixed legend in the bottom-left corner of the canvas, so you
never have to recall what an icon means. The bottom-right corner has zoom in, zoom out and "fit to
screen" buttons plus the current zoom percentage. Wheel, drag and pinch keep working as before.
The buttons just make the same zoom reachable without a gesture.

While a trace is still running, a "Pause live" button appears in the graph's header. Pausing
freezes the graph where it is, so you can inspect a step without the picture moving under you.
Events arriving meanwhile are queued, not dropped, and "Resume live" applies the whole backlog in
order. It is a different thing from Replay: pausing stays on the running trace, Replay steps
through a trace that already finished.

The metrics strip above the graph carries a p95 latency card with a sparkline of the last 50
executions. The p95 figure comes from `GET /metrics` for the whole window. The sparkline is the
shape of the recent series next to it. Both refresh as traces complete. The card and its sparkline are
shown only in a window 1600 px wide or more, and are hidden below that.

## Try an endpoint

"Try an endpoint" (in the top bar on `/flow`, or the `/runner` page) sends a real request to your
API from the dashboard, so the graph has something to draw without you leaving the browser or
reaching for a REST client.

The panel builds its form from your application's own OpenAPI document: pick an endpoint, fill in
path and query parameters and a JSON body, send. It needs `MapOpenApi()` (or an equivalent OpenAPI
endpoint) in the host application, and says so when the document can't be loaded. The dashboard's
own routes are filtered out of the list.

When the OpenAPI document declares a security scheme (`http`/`bearer`, `apiKey`, `oauth2`,
`openIdConnect`), an "Authorize" section appears between the parameters and the headers of the request
form. Paste a value into its masked field for each scheme; a preview below it shows which header or
query parameter will carry it, with the value itself masked except for its last four characters
(`Authorization: Bearer ••••-123`). The right one is applied automatically to every request whose route requires that
scheme, and a header added by hand always wins over the automatic one. The pasted value lives only
in `sessionStorage` for the current tab: closing it clears the value, and nothing is written to
disk.

## Export and import a trace

A trace on `/flow` can be downloaded as a `.json` file ("Download trace (.json)") and opened again
in any other dashboard instance ("Import trace (.json)"). Both happen entirely in the browser:
exporting serializes the trace already in memory, importing reads the file locally, and neither
makes an HTTP call in either direction. The person receiving the file needs no access to the API
that produced it, nor to its database, which is what makes a trace mailable to a colleague or
pastable into a conversation with an AI agent.

An imported trace renders through the same graph and waterfall as a live one. The metric cards keep
showing the numbers of the instance you are looking at, not those of the file, and the event feed stays
on "Waiting for events", because an imported trace has no live events. It carries a visible
"Imported trace" badge for as long as it is open, and has a
"Back to live traces" action to leave. It is never persisted: it does not enter `ITraceStore` and
never shows up in `/history`, `/insights`, `/metrics` or `/architecture`, so someone else's trace
can't contaminate your own statistics. A file that isn't a NetApiFlow export gets a clear error
message, never a blank screen.

Clicking a span of an imported trace builds its ancestors and children from the file itself, with
no round trip. That span detail has no median duration and no delta from the median: those come
from previous executions of the same operation, and the instance reading the file has no history
for a trace it never recorded.

## Compare two executions

Two executions of the same route can be compared side by side. On `/history`, select exactly two
rows and press "Compare". That opens `/diff?a=<traceIdA>&b=<traceIdB>`, a shareable URL for as
long as both executions still exist in the `ITraceStore` of whoever opens it.

Steps are matched by component and operation, never by span id (a span id is unique to one
execution and never repeats across two). A step repeated within one execution, which is what an
N+1 loop produces, is summed into a single row showing the count on each side, instead of filling
the table with near-identical rows. A step that only one of the two executions ran shows as "not
executed" on the other side, with the same icon and label the graph already uses, never as a
matched step with zero duration. Matched steps show the duration of each side and the delta
between them.

Comparing two executions of different routes still works, every step simply lands on one side
only. The page flags it as a warning, since that's rarely what you meant.

## Deploy annotations

A deploy marker on `/history` helps you correlate an incident you're investigating later with a
deploy someone else made, often on another machine, another day. Mark one right after a deploy
finishes, as a step in your release pipeline:

```bash
curl -X POST https://your-api.example.com/flow/api/deploys \
  -H "Content-Type: application/json" \
  -d '{"label": "v1.4.2"}'
```

The server assigns the timestamp; a client clock running a few seconds off never shifts a marker's
position on the timeline. The marker shows up in `/history` as a full-width row, in chronological
order among the executions around it, visible to everyone who opens the dashboard, not just the
browser that created it. You can also mark one by hand with "Mark a deploy" on `/history`, which
takes the current time of the server. The command above is still the better way, because nobody has
to remember it. There is no way to edit or delete a marker once saved. The marker rows only show
while the list has executions and is sorted by date.

"Clear traces", on the same screen, deletes every stored trace after a confirmation. The filters of
the screen do not apply, and deploy markers are kept. It clears the whole tables, so if another
application or another instance writes to them, its traces go too. A request that is still running in
the instance that receives the clearing is dropped and not saved. One that runs in another instance is
saved. Traces that were still waiting to be saved are saved after the clearing and
show up again. With a slow storage they can be many, and they keep arriving for a while.

## Dashboard preferences

The dashboard UI defaults to Portuguese (pt-BR); switch to English from the language toggle in
the top bar. It also follows your OS's light/dark preference automatically, with a manual
override next to the language toggle. Both choices persist across reloads; the displayed package
version always comes from a live `GET /config` call, so it matches whatever's actually installed.

In the history list (`/history`), every column header sorts the whole result set server-side, not
just the current page. Combine "slow only" with sorting by Duration (descending) to get the
slowest executions across the entire history.

## Insights

`/insights` is an aggregated view across every traceable route of the host API, for a chosen time
window (last 24 hours, last 7 days by default, or last 30 days): the slowest routes by p95
duration, the routes with the most errors, and dead routes, those that exist in the host API but
did not run in the window. The slowest routes and the top errors are two sortings of
`GET /metrics/routes`. Dead routes is the dashboard comparing it with every route the host API
exposes, from `GET /endpoints`. That includes the route that serves your OpenAPI document
(`GET /openapi/{documentName}.json`), which always shows up as dead.

The storage can hold less than the window, because `Retention.MaxTraces` and `Retention.MaxAge`
(24 hours by default) limit what it keeps. So the dashboard also asks for the oldest execution stored
in the window, with `GET /traces?from=<start of the window>&sort=startedAt&order=asc&pageSize=1`.
When that execution is later than the first 5% of the window, Insights says that the numbers only
cover the executions since its date, and a dead route is one that did not run since then.

## Architecture map

`/architecture` is the static call graph of a single route (HTTP method and route template),
built from every execution recorded within a chosen time window, not just the last one: the same
question `/blueprint` answers from one trace ("what does this route normally do"), generalized to
the whole window. Pick a route and a window; a step that didn't run on every execution shows its
occurrence percentage right in its label (e.g. `TryGetAsync (14%)`), so a conditional path like a
cache hit stands out. Export the graph as Mermaid or SVG, both generated in the browser from the
data already loaded, no extra request.

> **The map reflects what was persisted, not necessarily every real execution.** With tail
> sampling (below) enabled and a low `SuccessSampleRate`, most persisted executions of a route are
> its errors and slow runs, so the map skews toward that path instead of the typical successful
> one. Expected consequence of sampling, not a bug.

## Configuration

```csharp
builder.Services.AddNetApiFlow(options =>
{
    options.Enabled = true; // master switch; false skips every check at near-zero cost
    options.SlowThreshold = TimeSpan.FromMilliseconds(250);
    options.CaptureSqlText = false; // never captures parameter values, only enables the SQL text itself
    options.Retention.MaxTraces = 1000;
    options.Retention.MaxAge = TimeSpan.FromHours(24);
    options.Limits.MaxSpansPerTrace = 300;
    options.Limits.MaxTagsPerSpan = 20; // default shown; extra tags are discarded and counted
    options.Limits.MaxTagValueLength = 4000; // default shown; a longer value is truncated, not dropped
    options.IncludePaths("/api/**"); // only trace matching routes; default traces everything
    options.ExcludePaths("/api/health"); // excluded even if it also matches an include pattern
    options.ExternalSources = ExternalActivitySource.HttpClient | ExternalActivitySource.Npgsql; // default is None, except in Development
    options.CapturePrePipelineSteps = true; // opt-in; default is false, see below
    options.CaptureMinimalApiEndpoints = true; // default shown; false asks for WithNetApiFlowTracking()
    options.TailSampling.Enabled = true; // opt-in; see Tail sampling below
    options.TailSampling.SuccessSampleRate = 0.1; // default shown
    options.LogCorrelation.Enabled = true; // opt-in; see Log correlation below
    options.Limits.MaxLogEntriesPerSpan = 20; // default shown
    options.OpenApiDocumentPath = "/swagger/v1/swagger.json"; // default is /openapi/v1.json
});
```

`Retention.MaxAge` is applied by a background pass that runs every 5 minutes, and the first pass comes 5
minutes after the app starts. Until then, a trace older than `MaxAge` is still listed.

With the in-memory storage, the default one, `Retention.MaxTraces` (1000 by default) holds at every save:
when a new trace comes in above the limit, the one saved longest ago leaves. The SQL storages apply
`MaxTraces` in the same 5-minute pass.

With `CaptureSqlText` on, the dashboard shows the command in the details of a database step, and
everyone who opens the dashboard reads it. A value written inside the command itself shows up with it:
SQL built by joining strings, or an EF Core query that uses a `const` or a `static readonly`, which EF
Core writes straight into the command. The filter that removes passwords, tokens and e-mail addresses
from error messages does not run over the command text. Turning the option off does not erase what was
already recorded: old traces keep showing the command until retention removes them or someone clears
them.

`OpenApiDocumentPath` tells the dashboard's "Try an endpoint" panel where your application serves
its OpenAPI document. The default is what `MapOpenApi()` serves. Point it at
`/swagger/v1/swagger.json` for Swashbuckle, or wherever else you serve it. The panel lists your
endpoints from that document, so a wrong path leaves it with nothing to show. Requests to that path
are never traced, so the document the dashboard fetches does not show up in your traces. Under a
`PathBase` see [Paths under `UsePathBase`](#paths-under-usepathbase).

`CapturePrePipelineSteps` records what runs before your controller is even called, on MVC
Controller routes: one step per Authorization filter, under the component `AuthorizationFilters`
with the filter's type name as its operation, and one step around the Resource filter stage,
under the component `ResourceFilters` with the action name as its operation. The latter becomes
the parent of the `Controller` step already in the graph, so the stages nest instead of
duplicating. That's the answer to "the request took 400 ms but my controller only took
20 ms, where did the rest go" when the time went to an authorization filter of MVC or to a resource
filter. It is off by default and changes nothing for anyone who hasn't turned it on.

Two things it does not show. A plain `[Authorize]` is handled by the authorization middleware, not by
an MVC filter, so it gets no `AuthorizationFilters` step. A filter you write that implements
`IAuthorizationFilter` does. And output caching is a middleware too: the first request of a cached
action shows its steps, and a cache hit shows none, because the request never reaches MVC.
Minimal API routes have no MVC filter stage, so they see no new step either way.

`CaptureMinimalApiEndpoints` opens the `Endpoint` step of a Minimal API endpoint with no marking. It
listens to the routing's `Microsoft.AspNetCore.Routing.EndpointMatched` diagnostic event, which the
framework writes and does not document as an API, so a future framework version could rename it.
A test in the repository fails when it stops firing, and `.WithNetApiFlowTracking()` keeps
working either way. The step is marked as failed when the endpoint throws and also when the
response is a 5xx with no exception, which `.WithNetApiFlowTracking()` does not do. `MapHealthChecks`
and static files get no step.

`ExternalSources` ingests the `Activity` instances the .NET runtime and the common database
drivers already produce, with no code change in your services.

In `Development` all three are on by default, so a new install shows outbound HTTP and SQL without
configuring anything. Everywhere else the default stays `None`. Whatever you state explicitly
wins, from configuration or from code, including setting it back to
`ExternalActivitySource.None` while developing.

`HttpClient` covers outbound calls (ADR-0012). The outbound call is recorded as `HttpClient`, with the
operation `GET host[:port]/path`: no scheme, and the query string and the fragment are never
captured, same guarantee as every other span. A path segment that holds a secret shows as `*`.

The mask knows where four services put the key in the URL, and masks it whatever it looks like:

| Service | Host | Masked |
|---|---|---|
| Slack incoming webhook | `hooks.slack.com` | the three segments after `/services/` |
| Discord webhook | `discord.com`, `discordapp.com` | the id and the token after `/api/webhooks/` or `/api/v{n}/webhooks/` |
| Telegram bot | `api.telegram.org` | the `bot<token>` segment, also under `/file/` |
| Zapier catch hook | `hooks.zapier.com`, `zapier.com` | the two segments after `/hooks/catch/` |

So `api.telegram.org/bot123456:AAH.../sendMessage` is recorded as `api.telegram.org/*/sendMessage`.

On any other host, a segment becomes `*` when it has a run of 16 or more letters, digits, `-`, `_`, `+`,
`=` and escaped `/` that mixes letters and digits. A run made of words and numbers stays: every piece
between `-`, `_`, `+`, `/` and `=` is a number or a word in lowercase, in uppercase or with only the first
letter in uppercase. So `dotnet-10-whats-new`, `report-2024-12-29.pdf` and `dotnet+aspnetcore+2024` stay,
and a JWT, a base64 token, a `ghp_` or `sk_live_` token and a GUID become `*`. A word that mixes the case
inside it does not count as a word, so `iOS-17-release-notes` is recorded as `*`. A Slack token (`xoxb-`,
`xoxp-`, `xoxa-` followed by a digit) and a Telegram bot token (`bot<digits>:<token>`) become `*` by their
shape, on any host, when the segment has a run of 16 characters or more. So `xoxb-1234` stays. A GUID is not a route, and masking it keeps the number of
different operations small. `/api/orders/42` stays as it is. The run is read after decoding the
segment, so `/produtos/promoção` stays as it is too.

The same rule runs on every URL inside an error or log message, so the failure of such a call does not
bring the key back.

The mask is a heuristic, not a guarantee. On a host it does not know, it misses a secret made only of
letters, a secret shorter than 16 characters and a secret in the host name. Measured with 100,000
random tokens of each kind, it missed 1.7% of the 24-character base64url tokens, 0.4% of the
32-character ones and 2.8% of the standard base64 tokens of 16 bytes. Every one of them had no digit.

If one of your calls carries a secret like these, leave `HttpClient` out of `ExternalSources`. That keeps
the call out of the trace, but not its URL out of a message: the message of an exception, and a log line
that `LogCorrelation` records, reach the dashboard with only the mask on them. In a message, the mask reads
only a URL that starts with `http://` or `https://`. It does not read a URL with no scheme
(`hooks.slack.com/services/...`), a URL inside JSON with escaped slashes (`https:\/\/...`), or a URL
encoded in the query of another (`?target=https%3A%2F%2F...`).

`Npgsql` covers SQL commands (ADR-0018), recorded as a `Database` span named after the command
type and the main table it touches, for example `SELECT Users`. When you also use
`NetApiFlow.EntityFrameworkCore`, the two never record the same command twice: the driver's own
`Activity` is dropped only when a `Database` step already wraps the call, which is exactly what
`FlowDbCommandInterceptor` opens. Inside a controller, a service, a repository or any other step,
the command is recorded as a child of that step. A manual `Database` step around direct SQL swallows
the driver's commands that run inside it. Without that package (plain Npgsql, or Dapper over
Npgsql), the driver's `Activity` is the only record of the call and is ingested normally. The full SQL text
only reaches the span when `CaptureSqlText` is enabled, the same rule the EF Core interceptor
follows.

`SqlClient` does the same for SQL Server, so a Dapper query or a raw `SqlCommand` still shows up
as a `Database` span instead of leaving a gap in the flow. It follows the same rule as the Npgsql
one against `NetApiFlow.EntityFrameworkCore` (dropped only when a `Database` step already wraps the
command), and obeys the same `CaptureSqlText` rule. One difference worth knowing: unlike Npgsql, `Microsoft.Data.SqlClient` publishes no
`ActivitySource` of its own, so NetApiFlow reads the driver's diagnostic events instead. Those
events only carry a readable payload from `Microsoft.Data.SqlClient` 6.0 on. If your application
pins an older driver, the flag is accepted but records nothing, and NetApiFlow logs that once at
`Information` level naming the version requirement, rather than leaving you with an enabled
feature and an empty flow.

With `Microsoft.Data.SqlClient` or Npgsql used directly, an error that the database only sends while
your code reads the rows does not mark the command. The command step stays `Success`, and the error
origin is on the step that called it. Dapper over `Microsoft.Data.SqlClient` does the same in
`QueryAsync`. With EF Core, the command is marked.

Mounting the dashboard at a path other than the default, and protecting it:

```csharp
app.MapNetApiFlowDashboard("/internal/flow")
    .RequireAuthorization("AdminOnly"); // or register an IFlowAccessFilter in DI
```

Persisting to a real database instead of memory (call after `AddNetApiFlow`, it replaces the
default store). `AddNetApiFlowPostgreSqlStorage` is in the namespace `NetApiFlow.Storage.PostgreSql`, so
`Program.cs` also needs `using NetApiFlow.Storage.PostgreSql;` at the top, next to the `using NetApiFlow;`
the Quick start already has:

```csharp
builder.Services.AddNetApiFlowPostgreSqlStorage(
    connectionString,
    options => options.TablePrefix = "netapiflow_"); // default shown
```

`NetApiFlow.Storage.SqlServer` mirrors the same shape: `AddNetApiFlowSqlServerStorage`, with
`using NetApiFlow.Storage.SqlServer;`.

PostgreSQL has two more forms. `AddNetApiFlowPostgreSqlStorage(dataSource)` takes the `NpgsqlDataSource` of your
app, so the storage shares its pool and never disposes it. `AddNetApiFlowPostgreSqlStorage()` with no connection string
takes the `NpgsqlDataSource` you registered in DI, for example with `AddNpgsqlDataSource`, and its first use throws a
message that says what to register if there is none. A literal `null` in place of the connection string does not compile
when another argument follows it (`CS0121`), because it could mean a connection string or a data source. A literal
`null` alone means no configure action, so the storage takes the `NpgsqlDataSource` from DI. For both storages, the
options (`TablePrefix` and `AutoCreateSchema`) also come from `services.Configure<...StorageOptions>` and from the
configuration section `NetApiFlow:Storage:PostgreSql` or `NetApiFlow:Storage:SqlServer`. Calling the registration
twice applies the configure of each call, in order, to one set of options, and a `TablePrefix` that is not a valid
name stops the app when it starts, with a message that names the option and the value.

`NetApiFlow.Storage.SqlServer` depends on `Microsoft.Data.SqlClient` 5.2.2. With that version,
`ExternalActivitySource.SqlClient` records no SQL command: the driver reports its events in a form
NetApiFlow cannot read, and the host logs that once at `Information`. To record SQL commands, add
`Microsoft.Data.SqlClient` 6.0 or later to your own project (6.1.8 was tested).

### Tenants

In an app that serves several tenants, register an `IFlowTenantResolver`. Its `Resolve` method returns
the tenant of the request, or `null`, and NetApiFlow puts it on the trace as the `tenant` tag. With no
resolver registered, traces carry no `tenant` tag. The interface is in the `NetApiFlow` namespace.

```csharp
public sealed class HeaderTenantResolver : IFlowTenantResolver
{
    public string? Resolve(HttpContext context) => context.Request.Headers["X-Tenant"].FirstOrDefault();
}

builder.Services.AddSingleton<IFlowTenantResolver, HeaderTenantResolver>();
```

`GET /flow/api/traces?tenant=acme` lists only the traces of that tenant.

### Limits

Every limit has a default, and each one below can be changed under `NetApiFlow:Limits` in the configuration or
through `options.Limits`. A value outside its range stops the app at startup, with a message that
names the limit and its range. The queue sizes are read once, when the queue is created, so a change takes effect on the next start.

| Limit | Option | Default |
|---|---|---|
| Traces in progress at the same time | `Limits.MaxActiveTraces` | 500 |
| Completed traces kept for `Flow.GetRecentTrace` | `Limits.MaxRecentlyCompletedTraces` | 500 |
| Traces waiting to be persisted | `Limits.PersistenceQueueCapacity` | 1000 |
| Events waiting to be published to the dashboard | `Limits.EventQueueCapacity` | 5000 |
| Error message, in characters (from 1 to 300) | `Limits.MaxErrorMessageLength` | 300 |
| Dashboard clients connected to the live stream | `Limits.MaxSseClients` | 50 |
| Events kept to replay to a client that reconnects | `Limits.SseReplayBufferCapacity` | 1000 |
| Events queued for each connected client | `Limits.SseClientQueueCapacity` | 5000 |

The length of an outbound URL, 300 characters, has no option.

When the app stops, NetApiFlow saves the traces still waiting in the queue of `Limits.PersistenceQueueCapacity`,
including the ones of the requests that were still running. It has 5 seconds from the start of the stop, so the stop
can take up to 5 seconds more when there are traces in the queue. With the database down, it does not wait. What is not
saved in time is counted in `netapiflow.persistence.dropped` and reported in one warning, with the number.

### Metrics

NetApiFlow counts what it drops, discards or refuses on a `Meter` named `NetApiFlow`, with the counters of the table below. The host
creates the `Meter` through its `IMeterFactory`, so two hosts in the same process keep their own
measurements. To read them with OpenTelemetry, add the meter by its name: `metrics.AddMeter("NetApiFlow")`.
`AddNetApiFlowOtlpExport` exports traces only, not these counters.

| Counter | Counts |
|---|---|
| `netapiflow.traces.dropped` | Traces not tracked because `Limits.MaxActiveTraces` were already in progress |
| `netapiflow.spans.dropped` | Spans discarded because the trace reached `Limits.MaxSpansPerTrace` |
| `netapiflow.logs.dropped` | Log entries discarded because the span reached `Limits.MaxLogEntriesPerSpan` |
| `netapiflow.tags.dropped` | Tags discarded because the span reached `Limits.MaxTagsPerSpan` |
| `netapiflow.traces.sampled_out` | Traces that tail sampling chose not to persist |
| `netapiflow.events.dropped` | Events a listener missed because its queue of `Limits.EventQueueCapacity` was full |
| `netapiflow.persistence.dropped` | Traces dropped because the queue of `Limits.PersistenceQueueCapacity` waiting to be persisted was full, or not saved when the app stopped |
| `netapiflow.persistence.failures` | Traces that failed to persist |
| `netapiflow.sse.clients.refused` | Dashboard stream clients refused with 503 because `Limits.MaxSseClients` were already connected |
| `netapiflow.sse.events.dropped` | Events removed from the queue of a dashboard stream client that fell behind |

Since 0.9.0, `netapiflow.persistence.failures` no longer counts the traces dropped by a full queue. If you alert on
the full queue, alert on `netapiflow.persistence.dropped`.

### Paths under `UsePathBase`

`ExcludePaths`, `IncludePaths` and `OpenApiDocumentPath` value the path you see, relative to the
`PathBase`, whenever the request matches an endpoint. With `app.UsePathBase("/api")`,
`ExcludePaths("/health")` keeps `GET /api/health` out of tracing. NetApiFlow decides it when routing
picks the endpoint, which is where the path is already relative.

A request that matches no endpoint, a static file served by `UseStaticFiles` or a 404, is decided by
the full path, `PathBase` included, because there is no endpoint to read it from. Write the pattern
with the prefix: `ExcludePaths("/api/site.css")`. A static file served as an endpoint, with
`MapStaticAssets()`, is an endpoint and follows the first rule.

`OpenApiDocumentPath` is also left out when nothing answers it. The dashboard asks for the document even
when your app serves none, and that 404 is not recorded under a `PathBase` either.

The routes of the dashboard (its pages, its REST API and its stream) and of the MCP server are never
traced, with or without a `PathBase`. They are told apart by what they are, not by their text. Mark
your own routes the same way, whatever the patterns say:

```csharp
app.MapHealthChecks("/healthz").WithoutNetApiFlowTracking();
app.MapGroup("/internal").WithoutNetApiFlowTracking();
```

`WithoutNetApiFlowTracking()` works on a Minimal API endpoint, on a group, on `MapControllers()` and
on `MapHealthChecks()`, and it wins over `ExcludePaths`, `IncludePaths` and `WithNetApiFlowTracking()`
on the same endpoint. A controller marked by attribute has no equivalent.

What was measured: Kestrel with and without `UsePathBase`, IIS Express with the ASP.NET Core Module
v2, in-process and out-of-process, and nginx and YARP in front of Kestrel. Where the framework sets the
`PathBase` before NetApiFlow runs (IIS) or the proxy cuts the prefix, the problem never existed: it
came from `UsePathBase` called in your own code. What was not measured: the full IIS.

### Running without DDL permission

By default the storage creates and upgrades its tables on first use, with a `CREATE TABLE`, an
`ALTER TABLE` and an `UPDATE` against your application's database. Several instances of your app can start together against an empty database,
because they create the tables one at a time. An upgrade drops an index of the spans table that repeated its primary key. In SQL Server, a user that
cannot alter the table keeps working and the index stays, until you run the schema script. If the database user of your
application cannot run DDL, turn that off and create the tables yourself (same `using` as above):

```csharp
builder.Services.AddNetApiFlowPostgreSqlStorage(
    connectionString,
    options => options.AutoCreateSchema = false);
```

With `AutoCreateSchema = false` nothing is created or changed. On first use the storage only checks
that the tables and the `route_key` column exist. If something is missing it logs an error that says
what is missing and where the script is, and it does not take your request down. Run the schema script
yourself. It is inside the package: `new PostgreSqlStorageOptions { TablePrefix = "..." }.GetSchemaScript()`, or
`new SqlServerStorageOptions { TablePrefix = "..." }.GetSchemaScript()`, returns it with your `TablePrefix` already in
place, and you run the text against the database. It is the `schema.sql` of the repository, at the tag of the
version you installed (`https://github.com/Douglasproglima/netapiflow/tree/v<version>/src`). The script creates what
is missing and upgrades tables written by an earlier version, and it is safe to run again. The SQL Server script
separates its batches with `GO`, so run it with `sqlcmd`, SSMS or Azure Data Studio.

While the tables are missing, the dashboard says so instead of failing in silence. Every route of the dashboard API
that reads the saved traces (the History list, a finished trace that has already left memory, the metrics, the architecture map and the reference of the
flow) answers 503 with `application/problem+json`, with the type `urn:netapiflow:problem:storage-schema-missing` and the message
"The trace storage has no tables yet. Turn on AutoCreateSchema, or run the schema script of the storage, as the README
of the storage explains." The panel shows an alert with that sentence, the tools of the MCP server return it as their error,
and `DELETE /flow/api/traces` answers the same 503. The live view keeps working: a step of a trace that is still in memory opens, without the median of that step when the storage fails or takes more than 2 seconds to give it. Nothing is remembered: once the
schema exists, the same routes answer 200 with no restart.

Until the tables exist, the traces your application produces cannot be saved. A save that fails
logs a warning with the type and the message of the exception, and the next trace is tried
normally. After three failures in a row, the storage discards the traces that arrive for 30
seconds and tries again, with one warning for each attempt that fails. The traces that were not
saved are counted in `netapiflow.persistence.failures`. After such a pause, the first save that works
logs one line with how many traces were not saved. After one or two failures there is no such line:
each of them already logged its warning. The same happens when the database is unreachable. The full
exception is logged at `Debug`.

A trace whose data the database refuses is different: it is discarded alone, with a count in
`netapiflow.persistence.failures`, and the next trace is saved normally, with no pause. The warning in the
log comes at most once every 30 seconds and says how many traces were refused in between. Before saving,
the PostgreSQL and SQL Server storages cut the HTTP method to 16 characters, and SQL Server also cuts the
route to 400. PostgreSQL also replaces the NUL character, which it refuses in text, with `\uFFFD`. A
storage written by you can throw `TraceStoreDataRejectedException` to get the same behavior.

## Dashboard security in production

> **The dashboard shows internal implementation details of your API: component names, operation
> names, SQL table names, error messages.** Treat its exposure with the same care as any other
> internal diagnostics endpoint.
>
> Outside `IHostEnvironment.IsDevelopment()`, every dashboard route (REST, SSE and the UI itself)
> responds **404** unless you explicitly configure one of:
>
> - `.RequireAuthorization("YourPolicy")`, chained on `app.MapNetApiFlowDashboard(...)`.
> - A custom `IFlowAccessFilter` registered in DI, checked on every request
>   regardless of environment. A request it refuses gets a **403**, on the API and on the page.
>
> There is no "partially open" default. If neither is configured, production answers
> 404 to every request that a route serves. A method that the route does not serve gets a **405**.
>
> **The same rule covers the two routes that write.** `DELETE /flow/api/traces` deletes every stored trace,
> and `POST /flow/api/deploys` adds a deploy marker. Whoever can open the dashboard can call both, unless
> you name an authorization policy in `options.DashboardWritePolicy` (or in the key
> `NetApiFlow:DashboardWritePolicy`). Then those two routes also evaluate that policy, a user that fails it
> gets a 403 with a `problem+json`, and `GET /flow/api/config` answers `writeAllowed: false` to that user.
> Someone who fails it does not see the two buttons. Reading stays as open as before. A registered
> `IFlowAccessFilter` still decides alone and the policy is not read. Its `AuthorizeWriteAsync` decides the
> two routes that write and the `writeAllowed` of `GET /flow/api/config`, so someone it lets only read does not
> see the two buttons. A filter that does not implement it answers `true`, and whoever `AuthorizeAsync` admits
> can write, as before. A filter that refuses the writes in `AuthorizeAsync`, by the method of the request,
> still works, but the two buttons show. If yours does that, let two `POST` through for whoever can only read:
> `/flow/mcp`, because MCP sends everything by `POST`, and `/flow/api/session`, the token exchange described
> below.
>
> **An app with a `FallbackPolicy` that requires an authenticated user** (common in JWT APIs) gets
> the challenge of its authentication scheme on the dashboard instead, in every environment: a
> **401** with JWT bearer, a **302** to the login page with cookies. The authorization middleware
> answers before the dashboard's own check, and a browser does not send a bearer token when it
> navigates to `/flow`. In Development, let the dashboard through:
>
> ```csharp
> var dashboard = app.MapNetApiFlowDashboard();
> if (app.Environment.IsDevelopment())
> {
>     dashboard.AllowAnonymous();
> }
> ```
>
> Outside Development, either chain `.RequireAuthorization("YourPolicy")` and nothing else, or
> chain `.AllowAnonymous()` and register an `IFlowAccessFilter`, which then decides every request.
> Chaining `.AllowAnonymous()` together with `.RequireAuthorization()` authorizes nothing:
> `AllowAnonymous` wins over the policy, so without an `IFlowAccessFilter` every route answers 404.
>
> **In an app that only has JWT, `.RequireAuthorization("YourPolicy")` protects the dashboard API
> but does not open the dashboard in a browser**, because the browser sends no bearer token when it
> navigates to `/flow` and the live stream cannot send a header at all. Use the cookie exchange
> described next, put in front a proxy that signs the person in and adds the header, or use an
> `IFlowAccessFilter`.
>
> #### Opening the dashboard in an app that only has JWT
>
> Turn on the exchange when you register authentication. It is off by default, and without it
> nothing changes, including the 404 outside Development. It needs the
> `Microsoft.AspNetCore.Authentication.JwtBearer` package, which your app already has.
>
> ```csharp
> using Microsoft.AspNetCore.Authentication.JwtBearer;
> using NetApiFlow.Dashboard;
>
> builder.Services
>     .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
>     .AddJwtBearer()
>     .AddNetApiFlowDashboardCookie();
>
> builder.Services.AddAuthorization(options =>
>     options.AddPolicy("DashboardAccess", policy => policy
>         .AddAuthenticationSchemes(
>             JwtBearerDefaults.AuthenticationScheme,
>             NetApiFlowDashboardCookieDefaults.AuthenticationScheme)
>         .RequireRole("Admin")));
>
> app.MapNetApiFlowDashboard().RequireAuthorization("DashboardAccess");
> ```
>
> Opening `/flow` then shows a screen that asks for a token. The person pastes the same bearer token
> your API accepts. The page sends it once, in the `Authorization` header of a `POST` to
> `/flow/api/session`, and never keeps it. Your `JwtBearer` validates it, your policy has to admit
> the user, and the answer sets a cookie that is `HttpOnly`, `Secure` and `SameSite=Strict`, limited
> to the path of the dashboard (the `PathBase` included). The cookie lasts the shorter of
> `MaxLifetime` (30 minutes by default, set it in the callback of `AddNetApiFlowDashboardCookie`;
> it must be greater than zero, or the app does not start) and the `exp` of that token. It is never
> renewed: when it ends, the screen asks for a token again.
>
> - **The cookie only opens the dashboard.** It does not authenticate your own API or the MCP
>   endpoint, and your default scheme stays JWT. The dashboard policy accepts it because you list
>   `NetApiFlowDashboardCookieDefaults.AuthenticationScheme` in it.
> - **The page of the dashboard answers without a credential** while the exchange is on, because
>   the screen that asks for the token has to load. It has no data. The data, the live stream and
>   the two routes that write still need your policy. In production, this means anyone can see
>   that the dashboard exists, where today it answers 404.
> - **The cookie is `Secure` even when your app sees plain HTTP**, for example behind a proxy that
>   ends TLS, so the browser has to reach the app by HTTPS (or `localhost`).
> - **With more than one instance, share the Data Protection keys** (`AddDataProtection()` with a
>   shared key store). Without that, a cookie made by one instance gets a 401 on another.
> - **With `DashboardWritePolicy`,** the writing routes read the user of the cookie, so the policy
>   decides for the cookie like for a bearer token. A `DELETE` or a `POST` whose `Origin` does not match
>   the dashboard is refused, as always.
> - **With an `IFlowAccessFilter`,** keep `.RequireAuthorization(...)` with the policy that lists the
>   cookie scheme. The filter then sees the user of the cookie. With `.AllowAnonymous()` in its place,
>   the filter sees no user: the exchange answers 204, and a filter that asks for a user refuses every
>   call after it with a 403.
>
> When the application starts with a `FallbackPolicy` and a dashboard that has neither
> `.AllowAnonymous()` nor `.RequireAuthorization()`, NetApiFlow logs one warning that names the challenge
> and the way out, so it does not stay unexplained.

### Which `Host` and `Origin` are accepted

The dashboard and the MCP endpoint check the `Host` and the `Origin` of every request, on every
method: the REST API, the live stream, the files and the MCP transport. The check runs after your
own pipeline, so `UseForwardedHeaders` has already set the `Host`. A refused request gets a **403**
whose message says why and what to change.

- **In Development**, the `Host` must be `localhost`, `127.0.0.1` or `[::1]`, or a name you declare
  in the `AllowedHosts` setting. A `"*"` does not count as declaring. This is what stops DNS
  rebinding: a page on another site whose own name resolves to your machine reaches the dashboard
  with that name as the `Host`, so only the `Host` can refuse it.
- **In every environment**, a request with an `Origin` must have the host and the port of the `Host`
  the application sees. The scheme is not compared. A request without an `Origin` passes, such as a
  `GET` from the same page or a client that is not a browser, and an `Origin: null` is refused.
- **Outside Development**, the `Host` follows your own `AllowedHosts` and `UseForwardedHeaders`.

To open the dashboard in Development by a name other than localhost, for example from a phone
through the address of your machine on the local network, or `host.docker.internal`, declare it:

```json
{ "AllowedHosts": "localhost;192.168.1.13" }
```

An entry is a name without a port, and `*.example.com` matches subdomains. ASP.NET Core reads the same
setting in its own host filtering, so once the list names specific hosts, keep `localhost` in it or
the application answers 400 to `localhost` itself.

Behind a reverse proxy the application has to see the original `Host`. Otherwise the `Origin` the
browser sends does not match it, the script of the page gets a 403, and the dashboard opens blank.
Keep the `Host` in the proxy (`proxy_set_header Host $http_host;` in nginx), or call
`UseForwardedHeaders` with `ForwardedHeaders.XForwardedHost` before the dashboard and let the proxy
send `X-Forwarded-Host`. YARP replaces the `Host` by default and already sends that header, so there
`ForwardedHeaders.XForwardedHost` in the application is enough.
A proxy that ends TLS needs nothing for the scheme, because it is not compared.

A proxy that cuts a prefix from the path, so that `/shop/flow` reaches the application as `/flow`, has
to send `X-Forwarded-Prefix: /shop`, and the application needs `ForwardedHeaders.XForwardedPrefix` in
`UseForwardedHeaders`, before the dashboard. Without it the dashboard looks for its files at the wrong
path.

In YARP, adding the header is not enough, because YARP has its own rule for it. Turn that rule off in
the transforms of the route and set the header yourself:

```json
"Transforms": [
  { "PathRemovePrefix": "/shop" },
  { "X-Forwarded": "Set", "Prefix": "Off" },
  { "RequestHeader": "X-Forwarded-Prefix", "Set": "/shop" }
]
```

### The trace id header

NetApiFlow writes `X-NetApiFlow-TraceId` on the response of every traced request in Development. It
carries the id of the trace, a random id the server makes for each request. It is not the W3C trace
id of the `traceparent` header: that one is in the tag `w3c.trace_id` of the trace and in
`Activity.Current.TraceId`, and the details of a trace in the dashboard show both. It is how
`NetApiFlow.Testing` finds the trace of a response and how the dashboard's Runner opens the graph of
the request it sent. Knowing a trace id does not open the dashboard: its routes stay behind the
rules above.

**Before 0.6.0 the id of the trace was the W3C trace id.** Two requests with the same `traceparent`
shared one id and lost a trace. If a test or a log line compared `Flow.CurrentTraceId` or this
header with `Activity.Current.TraceId`, read the W3C trace id from the tag instead.

**From 0.6.0 the header is sent only in Development by default. To keep it in Production, set
`EmitTraceIdHeader = true`.**

```csharp
builder.Services.AddNetApiFlow(options => options.EmitTraceIdHeader = true);
```

Or in `appsettings.json`: `"NetApiFlow": { "EmitTraceIdHeader": true }`. Set it to `false` to keep
the trace id out of your responses in Development too. Requests are traced either way.
`GetFlowTrace` from `NetApiFlow.Testing` reads this header, so it throws while the header is off. A
test host built with `WebApplicationFactory` runs in Development and needs nothing. If your tests run
in another environment, such as `Testing` or `Staging`, set `EmitTraceIdHeader = true` in the test
host.

One response does not carry it even with the header on. In Production with no exception handler,
an exception that nothing handles reaches the server, and the server builds the 500 itself and
drops the headers set before. That 500 has no `X-NetApiFlow-TraceId`, although the trace is
recorded. Measured on Kestrel, on
`net8.0` and `net10.0`. NetApiFlow does not change that response. Add `UseExceptionHandler` and the
500 is answered inside your pipeline, so it carries the header. In Development the developer
exception page does that for you.

### Security headers

Every response that NetApiFlow writes, in the dashboard and in the MCP endpoint, carries `X-Content-Type-Options: nosniff`,
`Referrer-Policy: no-referrer`, `X-Frame-Options: DENY` and `Content-Security-Policy: frame-ancestors
'none'`. That includes the 403 and the 404 of its access check. The 401 and the 403 that the authorization middleware
of your app writes come before NetApiFlow, and carry only the headers your app adds. No other page can show the dashboard
in a frame, so another site cannot frame the dashboard to trick a click.

The page of the dashboard itself carries a full policy:

```text
default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; base-uri 'self'; object-src 'none'; form-action 'self'; frame-ancestors 'none'
```

`script-src` has no `'unsafe-inline'`: the dashboard runs only the script files it ships. `style-src`
has it, on purpose. Angular adds the styles of each component as `<style>` elements when the page
runs, there are dozens of them, and a hash for each would change with every build. An inline style
cannot run code. If your own middleware sets a `Content-Security-Policy` on these routes, the one of
the dashboard replaces it.

## MCP server

```bash mcp:package
dotnet add package NetApiFlow.Mcp
```

Add these two lines at the top of `Program.cs`, next to the `using NetApiFlow;` the Quick start
already has:

```csharp mcp:usings
using NetApiFlow.Mcp;
using NetApiFlow.Mcp.Endpoints;
```

Then register the server before `builder.Build()` and mount it right after:

```csharp mcp:registration
builder.Services.AddNetApiFlowMcp();

var app = builder.Build();
app.MapNetApiFlowMcp(); // mounted at /flow/mcp by default
```

Three read-only tools, backed by the same `ITraceStore` the dashboard reads from: `list_recent_traces`,
`get_trace` and `get_component_stats`. No write tool exists in this version: nothing deletes a
trace or triggers a replay through MCP.

The `status` of `list_recent_traces` is one of `Running`, `Success`, `Error`, `Cancelled` or `Timeout`, and the schema
of the tool lists the five. The case is ignored, so `success` works. A number, such as `1`, or a list, such as
`Success,Error`, answers an error that names the accepted values. `limit` is between 1 and 200. `method` ignores
the case, and `route` ignores a trailing slash but not the case.

> **Same security rule as the dashboard.** Outside `IHostEnvironment.IsDevelopment()`, every request
> that the MCP endpoint serves responds **404** unless you explicitly configure
> `.RequireAuthorization(...)` or a custom `IFlowAccessFilter`, exactly like
> [Dashboard security in production](#dashboard-security-in-production). A method that the endpoint does
> not serve responds **405**, which tells that the route exists. By default, with no session, the endpoint
> serves only `POST`, so `GET`, `HEAD`, `DELETE` and `PUT` answer 405. If your app keeps MCP sessions, the
> endpoint serves `GET` and `DELETE` too, and `HEAD` and `PUT` answer 405. With no session, a `GET` from
> someone without access gets the same answer as the `POST`: 404, the answer of your authorization
> policy, or **403** when your `IFlowAccessFilter` refuses the request.
> An AI agent reading trace data is the same exposure risk as the visual dashboard.
>
> The three tools exist only on the NetApiFlow endpoint. An app that hosts its own MCP server
> (`AddMcpServer()` and `MapMcp(...)`) does not serve them on its own endpoint, so they stay behind
> the rule above, and `/flow/mcp` does not serve the tools of the app. `/flow/mcp` answers only the
> three tools, the handshake and `logging/setLevel`. Prompts, resources, completions and any other method of the app get
> `-32601 Method '...' is not available`, even when the `initialize` of the app announces those
> capabilities. One configuration is the
> exception. When the MCP server of the app keeps sessions (a `SessionMode` other than `Stateless`)
> and sets `PerSessionExecutionContext = true`, a tool call does not carry the HTTP request that sent
> it, so NetApiFlow cannot tell which endpoint it came from. The NetApiFlow tools are then served on
> no endpoint, `/flow/mcp` answers 404, and the app logs one warning at startup that says so. Set
> `PerSessionExecutionContext = false`, or use the stateless mode, to get them back.
>
> The endpoint also refuses, with a **403**, a request whose `Origin` does not match the `Host` the
> application sees. In Development it refuses as well a `Host` that is not `localhost`, `127.0.0.1`,
> `[::1]` or a name declared in `AllowedHosts`. An MCP client that is
> not a browser, such as the MCP Inspector or the official C# client, sends no `Origin`, so it is
> not affected. The details, and what to set behind a reverse proxy, are in
> [Which `Host` and `Origin` are accepted](#which-host-and-origin-are-accepted). Its responses carry
> the same [security headers](#security-headers) as the dashboard's.

See `samples/SampleApi.Controllers/README.md` for how to point a real MCP client (e.g. Claude
Code) at a running instance.

## OTLP export

```bash
dotnet add package NetApiFlow.OpenTelemetry
```

Add `using NetApiFlow.OpenTelemetry;` at the top of `Program.cs`, next to the `using NetApiFlow;` the
Quick start already has, then register the export before `builder.Build()`:

```csharp
builder.Services.AddNetApiFlowOtlpExport();
```

The NetApiFlow core already produces real `Activity` instances on the `"NetApiFlow"`
`ActivitySource` (ADR-0002). `AddNetApiFlowOtlpExport` points the OpenTelemetry SDK at that
source and exports it via OTLP, to any compatible backend: Jaeger, Tempo, Aspire Dashboard,
Honeycomb, or an OpenTelemetry Collector. There is no NetApiFlow-specific serialization: the SDK
exports the same `Activity` the dashboard reads from. The trace id that the backend shows is the W3C
trace id, which the details of a trace in the dashboard list as "W3C trace". It is not the "Trace" field
above it, which is NetApiFlow's own id for the request.

With `CaptureSqlText` on, a SQL step that NetApiFlow opens (EF Core and `Microsoft.Data.SqlClient`) exports
the command text under `db.query.text`, the name of the OpenTelemetry semantic conventions. Since 0.9.0 the
export no longer sends it under `sql`. If you search or alert on `sql` in your backend, use `db.query.text`.
The dashboard, the REST API, the live stream, the MCP, the storages and the exported trace file keep the
tag `sql`.

Some database errors only arrive after the command ended, and NetApiFlow then marks the step that was
already closed. The default batch export carries that error. An exporter that sends each span as soon
as it ends sends the command without it.

**If your app already configures OpenTelemetry, use `AddNetApiFlowSource()` and not
`AddNetApiFlowOtlpExport`.** `AddNetApiFlowOtlpExport` adds its exporter to the tracer provider of
your app. In that app, every source your app traces also goes to the NetApiFlow endpoint, and that
can send data to a destination you did not expect. `AddNetApiFlowSource()` adds the `"NetApiFlow"`
source to the tracing you already have, with no exporter and no other source. The
steps then go to the exporters you already set up. Such an app already has `using OpenTelemetry.Trace;`
at the top of `Program.cs`. Add `using NetApiFlow.OpenTelemetry;` next to it:

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddSource("MyApp")
        .AddNetApiFlowSource()
        .AddOtlpExporter());
```

Use `AddNetApiFlowOtlpExport` when NetApiFlow is all your app exports and you do not want to set up
OpenTelemetry yourself.

To read the traces in Datadog, with no Agent and no Collector, follow the
[Datadog guide](docs/guides/datadog.md).

```csharp
builder.Services.AddNetApiFlowOtlpExport(options =>
{
    options.IncludeHttpClientSource = true; // default: false, see the warning below
    options.ConfigureOtlpExporter = otlp => otlp.Endpoint = new Uri("http://localhost:4317");
});
```

The export reads the standard OTLP variables: the general ones, such as `OTEL_EXPORTER_OTLP_ENDPOINT`, and the
ones for traces, `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT`, `_PROTOCOL`, `_HEADERS`, `_TIMEOUT` and `_COMPRESSION`.
From the weakest to the strongest: the default of the exporter, the general variable, the variable for traces, your
own `services.Configure<OtlpExporterOptions>`, and `ConfigureOtlpExporter`. A value for traces that cannot be read is
ignored with a warning that names the variable. An exporter you add yourself with `AddOtlpExporter` does not change.

> **`OTEL_EXPORTER_OTLP_TRACES_ENDPOINT` is used as written.** With `http/protobuf`, nothing appends `/v1/traces` to
> it, so put the whole address there. A base address sends the traces to the wrong place, with no error. Before 0.9.0
> the export ignored the variables for traces.

> **`IncludeHttpClientSource` exports the outbound call from the runtime's own `Activity`, not from
> the one NetApiFlow sanitizes.** Enabling it also observes the native `"System.Net.Http"`
> `ActivitySource`, mirroring `NetApiFlowOptions.ExternalSources` so the exported trace has the same
> outbound HTTP spans the dashboard shows. That `Activity` never passes through NetApiFlow's own URL
> sanitizer (which only sanitizes `FlowSpan`), so what reaches the backend is what the runtime wrote.
> It was measured with a call to `http://host/target?token=SECRET#fragment`: on .NET 10 the span carries
> `url.full` as `http://host/target?*`, and on .NET 8 as `http://host/target`. The query and the
> fragment were not exported on either. On .NET 8 it is NetApiFlow that writes this `url.full`, and a
> path segment that looks like a secret goes as `*`, as in the dashboard. On .NET 10 the runtime writes
> it, and the path goes as the runtime wrote it. Another runtime version may behave differently, so the
> default stays `false`.

> **The export can send more than the dashboard shows.** With `Enabled = false`, nothing is exported. The
> exporter reads every other step on its own, so what limits the dashboard does not limit the export. These
> reach your backend too:
>
> - **The traces that tail sampling leaves out.** [Tail sampling](#tail-sampling) chooses what goes to the
>   history of the dashboard. It does not reduce what your backend receives.
> - The steps above `Limits.MaxSpansPerTrace`, which the dashboard drops.
> - A `Flow.Step` opened outside a request, in a background job for example, which the dashboard does not show.
> - A request on a path that `ExcludePaths` leaves out, when something samples it. With the ASP.NET Core
>   instrumentation, your sampler decides it like any other request, and its `SERVER` span, its `Flow.Step` steps
>   and its calls out are exported. With no log provider, its `Flow.Step` steps are exported. With neither,
>   nothing of it is exported.
>
> Without the ASP.NET Core instrumentation, nothing samples the request, so your sampler does not apply to the
> NetApiFlow steps: they are exported for every traced request, and so are the calls out that NetApiFlow tracks,
> when you add their source. One `Information` log line says so. With the instrumentation, shown below, the steps
> follow your sampler. In both cases a `traceparent` header that comes in with the not-recorded flag is
> respected, as long as ASP.NET Core opens an `Activity` for the request (see the paragraph on
> `ClearProviders` below) and your sampler follows the parent, as the default `ParentBased` one does.
>
> If you read the export as an audit trail, know that a client can take its own requests out of it: the steps of
> a request that comes in with the not-recorded flag are not exported. That is how OpenTelemetry works. Up to
> 0.8.0, NetApiFlow exported every traced request.

**The exported trace has no `SERVER` span.** NetApiFlow exports its own steps. The request itself, the
`SERVER` span that ASP.NET Core opens, is not one of them, so the first step of each trace points at a
parent that is not in the backend, and the trace there starts at a step with a missing parent. To export
the `SERVER` span too, and to make your sampler apply to the steps, add the ASP.NET Core instrumentation.
`NetApiFlow.OpenTelemetry` asks for the OpenTelemetry SDK 1.16.0 or later, and the instrumentation asks for the
OpenTelemetry API in its own version. To keep every OpenTelemetry package of the app in one version, add the SDK
packages in the same version as the instrumentation:

```bash
dotnet add package OpenTelemetry.Instrumentation.AspNetCore --version 1.20.1
dotnet add package OpenTelemetry.Extensions.Hosting --version 1.20.1
dotnet add package OpenTelemetry.Exporter.OpenTelemetryProtocol --version 1.20.1
```

Then, with `using OpenTelemetry.Trace;` at the top of `Program.cs`:

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddAspNetCoreInstrumentation(options =>
        options.Filter = context => !context.Request.Path.StartsWithSegments("/flow")));
```

The NetApiFlow steps then hang under the `SERVER` span and follow the decision of your sampler: a request it
leaves out exports no step. The `Filter` keeps the requests of the dashboard itself out of the export. Do not take
the latest version of the instrumentation package on .NET 8: version 1.21.0 pulls
`System.Diagnostics.DiagnosticSource` 11.0.0, the build warns that it does not support `net8.0`, and next to an
SDK 1.20.1 the app stops answering with a `MissingMethodException`.

In an app with no log provider (`builder.Logging.ClearProviders()`), ASP.NET Core opens an `Activity` for the
request only when something listens to it: the ASP.NET Core instrumentation, or NetApiFlow itself with
`CapturePrePipelineSteps` on. With one of them, the `traceparent` that comes in is read and respected as in an app
with logging. With neither, nothing reads it, and the first step of the request is the root, which your sampler
decides: `AddNetApiFlowOtlpExport` alone then exports every step, also of a request that came in with the
not-recorded flag.

**Name the service.** With nothing set, the backend shows your app as `unknown_service:<process name>`,
for example `unknown_service:dotnet`. Set the `OTEL_SERVICE_NAME` environment variable, for example
`OTEL_SERVICE_NAME=my-orders-api`, and the exported `service.name` is that.

## Tail sampling

```csharp
builder.Services.AddNetApiFlow(options =>
{
    options.TailSampling.Enabled = true; // default: false, every completed trace is persisted
    options.TailSampling.SuccessSampleRate = 0.1; // default shown, keep 10% of the rest
});
```

Disabled by default: every completed trace is persisted, same as before this option existed.
Enabled, the decision is made once, when a trace is ready to persist, before it ever reaches the
`ITraceStore`:

- A trace with an error, or whose request timed out while the client stayed connected, is always
  persisted. A client disconnecting before the request finished does not count as an error here:
  it follows the same sampling as a successful trace, since a client giving up says nothing about
  the server.
- A trace at or above `SlowThreshold` is always persisted (the same threshold already used to
  color the UI, not a second concept of "slow").
- Any other trace (successful, not slow, not a client disconnect) is persisted with probability
  `SuccessSampleRate`.

> **The live view never changes.** `GET /traces/live` and the SSE stream read from the in-memory
> recorder, not from the store, so a sampled-out trace still shows up while it runs. Only the
> persisted history is affected. The OTLP export does not change either: a sampled-out trace is still
> sent to your backend.

> **`/blueprint`, `/architecture` and the aggregated metrics reflect the sample, not the real
> traffic, once enabled.** A low `SuccessSampleRate` can leave `/blueprint` without a recent
> successful trace to replay, skews `/architecture` toward the error and slow executions that are
> always kept, and `/metrics`, `/metrics/components` and `/metrics/routes` count only what was
> kept. This is the expected result of sampling, not a bug. `GET /config` exposes the current
> state so `/history` shows a visible banner whenever tail sampling is on.

## Log correlation

```csharp
builder.Services.AddNetApiFlow(options =>
{
    options.LogCorrelation.Enabled = true; // default: false
    options.LogCorrelation.MinLevel = LogLevel.Warning; // default shown
});
```

Disabled by default. Enabled, every `ILogger` call made at or above `MinLevel` while a `FlowStep`
is active is correlated to that span's `Logs`, right next to its error, no second tool to open to
see what the application logged while that step ran. The mechanism is a second `ILoggerProvider`,
registered alongside whatever providers your app already has (Console, Application Insights,
etc.): it never replaces or filters them, logging to your usual destinations keeps working
exactly as before. A log call outside a tracked step (startup, an uninstrumented background job)
is never observed by this provider.

**With Serilog, pass `writeToProviders: true`.** `builder.Host.UseSerilog(...)` replaces the
logger factory and, by default, does not hand log events to the other registered providers, so
the trace shows no logs even though the console still prints them:

```csharp
using Serilog;

builder.Host.UseSerilog(
    (context, configuration) => configuration.WriteTo.Console(),
    writeToProviders: true);
```

> **Sanitization here is the same best-effort regex already used for `FlowStep.MarkError`, not a
> new or stronger guarantee.** A log message is free text your own code writes, and can in
> principle contain anything, including data the regex-based sanitizer doesn't recognize. This is
> why the feature defaults to off and `MinLevel` defaults to `Warning`: lower the blast radius
> before you decide the trade-off is worth it for your application.

## Sensitive data

NetApiFlow never captures, under any configuration:

- Request or response bodies.
- Method arguments or return values.
- Headers or query strings (routes are always recorded as templates, e.g. `/api/orders/{id}`,
  never the resolved URI).
- SQL parameter values, even with `CaptureSqlText = true` (that flag only captures the command
  text and the main table it touches). A value written inside the command itself is captured with
  the command, and everyone who opens the dashboard reads it.
- Query strings or fragments of outbound URLs, when `ExternalSources` is enabled (the call is
  recorded as `GET host[:port]/path`).
- Connection string, database user or peer address, when `ExternalActivitySource.Npgsql` is
  enabled. The driver reports all of them on its own `Activity`; none is ever copied onto a span.

The message of an error can still carry one of these values, because your code or the database wrote
it there. See "A value of the request can come back inside an exception message", below.

> **A request that never matches a route is recorded as `(unmatched)`, never its real path.** A
> 404 on a typo'd URL and a successful request to a static file both land in history as
> `(unmatched)`, indistinguishable from each other. That's the same template guarantee above, just
> for the case where there's no template to use yet. If static assets or your own OpenAPI document
> are cluttering your history with `(unmatched)` noise, `ExcludePaths` keeps them out of tracing
> entirely.
>
> A request that matches no route is listed as running, as `(unmatched)`, as soon as routing fails.
> What it does after that shows up while it runs, such as an EF Core or `HttpClient` call inside a
> terminal middleware or a WebSocket handler. A request that matches an endpoint shows as running
> from the moment routing picks it.
>
> Two cases do not work that way. A terminal middleware that runs before an explicit `UseRouting`
> never reaches routing, so that request still appears only when it ends. And a branch with its own
> `UseRouting` fails the routing of the app first, because the branch endpoints are not mapped
> there: its requests show as `(unmatched)` for an instant, until the routing of the branch
> matches, and from then on with the template of the branch endpoint. If that endpoint is excluded with `WithoutNetApiFlowTracking()`, the
> request can show up as `(unmatched)` for an instant, between the two routings, with none of its
> steps. It is never recorded: the trace is dropped when the branch routing matches it.

Error messages are sanitized and then truncated to `Limits.MaxErrorMessageLength` characters, 300 by default, in every output: the dashboard,
the MCP tools, the stored trace, correlated logs and the `netapiflow.error.message` tag on the
`Activity`, which is what an OpenTelemetry exporter sends. Sanitizing first means a secret cut by
the limit leaves nothing behind.

**A value of the request can come back inside an exception message.** NetApiFlow never reads the body,
but it records the message of the exception that ends a step. If your code puts a value of the body in
that message, the value is in the trace. `int.Parse` does it: with `{"quantity":"my-secret-value-9876"}`,
the recorded message is `The input string 'my-secret-value-9876' was not in a correct format.` The
database does the same, also with `CaptureSqlText` off. SQL Server puts the repeated value in the
message of a duplicate key, as in `The duplicate key value is (...)`. Both databases put the value in
the message of a conversion that fails, as in `invalid input syntax for type integer: "..."` in
PostgreSQL. The
sanitizer below removes the shapes it lists and nothing more. Keep request data out of exception
messages.

The sanitizer is on by default and it is a filter for known shapes, not a guarantee that no secret
survives. What it removes: e-mail addresses, CPF, CNPJ, numeric sequences of 12 digits or more, a JWT (three
base64url segments starting with `eyJ`), the password in a URL (`scheme://user:password@host`), and
the value of any `key=value`, `key: value` or JSON `"key": "value"` pair whose key contains
`password`, `passwd`, `pwd`, `token`, `secret`, `api-key` (also `api_key` and `apikey`),
`passphrase`, `private_key` or `authorization`, in any case. A key inside brackets, such as
`config[password]`, counts. The Azure keys `AccountKey`, `SharedAccessKey`,
`SharedAccessSignature` count too, and so does a `sig=` in a signed URL. A URL in the message loses the
path segments that hold a secret, with the rule of the outbound `HttpClient` call described in
[Configuration](#configuration).

How a value ends:

- A quoted value is removed whole, escaped quotes included. When it is a quoted string in JSON, the
  JSON around it stays valid.
- The value of `Authorization` includes its scheme (`Bearer`, `Basic`, `Digest`, AWS) and its
  parameters. A `Cookie:` or `Set-Cookie:` header loses the rest of the line.
- A bare `Bearer <token>` is removed.
- An unquoted value ends at a space or at `;`, like a connection string pair. So `password=ab;cd`
  leaves `;cd`.

Any message with one of those words followed by `:` or `=` loses what comes after it, even a
harmless one such as `Unexpected token: '}'`, because a secret cannot be told apart from it and
leaking one is the worse failure. For the same reason `the bearer of the card` loses the word after
`bearer`. See [`docs/adr/0007-nunca-capturar-payload.md`](docs/adr/0007-nunca-capturar-payload.md).

What it does not touch, or touches only in part:

- `Basic <base64>` on its own, without `Authorization`.
- `credentials: ...`, as in `Invalid credentials: ana`.
- A cookie in `name=value` form without the `Cookie:` prefix, such as `.AspNetCore.Cookies=...`.
- An unquoted value with a space: it is cut at the first space, so `password=two words` leaves
  `words`. Only a quoted value can hold spaces.
- A JSON value that is not a string: `{"token":12345}` becomes `{"token":[redacted]`, and the closing
  brace goes with it.
- A password with a `@` that is not percent-encoded in a URL: `postgres://u:p@ss@host/db` leaves what
  follows the first `@`.

Two things are stored and served with no sanitization: the tags you write on a step (see
[Tagging a step](#tagging-a-step)) and, with `CaptureSqlText` on, the text of the SQL command.

## Performance and overhead

**The numbers published with 0.6.0 were too low.** The benchmark host cleared the logging providers, so ASP.NET Core
created no request `Activity` and NetApiFlow recorded no step: the enabled rows measured a request without its steps. The
host now keeps a logging provider that writes nothing, so every step is recorded, as in an app with logging on.

Measured with `tests/NetApiFlow.Benchmarks` (BenchmarkDotNet) on 0.7.0, against a minimal ASP.NET Core pipeline with
NetApiFlow **absent** (package not installed), **disabled** (`Enabled = false`) and **enabled** (default options). There are
three endpoints. `Simple` has no steps marked. `Nested` has four nested `Flow.Step` calls, mirroring a
Controller→Service→Repository→Database chain. `No matching endpoint` is a request that no route matches, which NetApiFlow
lists as soon as routing fails. Enabled is measured two ways: a typical app, with logging on or OpenTelemetry, and an app
with silent logs (`ClearProviders()` and no OpenTelemetry), where no request `Activity` exists.

One request at a time, in microseconds per request:

| Scenario | Simple, .NET 8 | Simple, .NET 10 | Nested, 4 steps, .NET 8 | Nested, 4 steps, .NET 10 |
|---|---|---|---|---|
| Absent (package not installed) | 8 | 8 | 11 | 13 |
| Disabled (`Enabled = false`) | 10 | 15 | 23 | 24 |
| Enabled, typical app | 44 | 34 | 62 | 65 |
| Enabled, silent logs | 25 | 37 | 45 | 61 |

16 requests in flight at once, the time of the batch divided by 16, in microseconds per request:

| Scenario | Nested, 4 steps, .NET 8 | Nested, 4 steps, .NET 10 | No matching endpoint, .NET 8 | No matching endpoint, .NET 10 |
|---|---|---|---|---|
| Absent (package not installed) | 7 | 14 | 5 | 9 |
| Disabled (`Enabled = false`) | 7 | 18 | 5 | 12 |
| Enabled, typical app | 33 | 58 | 12 | 25 |
| Enabled, silent logs | 24 | 63 | 15 | 15 |

Median of 2 rounds, with the two versions measured in alternating order, on a 12th Gen Intel Core i7-1255U laptop running
Windows 10, with .NET 8.0.34 and .NET 10.0.15. One request at a time uses the BenchmarkDotNet medium job, and 16 in flight
uses the short job. The laptop was shared with other programs, with the CPU load at 69% and 59% at the start of the runs and 6% at the end of the last one, and two rounds of the
same side differed by up to 4 times. **Read the times as an order of magnitude.**

What holds up better than the absolute times is the difference inside the same round. Tracing a request with default options
adds about 15 to 55 μs to `Simple` and about 35 to 65 μs to `Nested`, which is 3 to 8 times the cost of the same request
without the package. With silent logs it adds about 12 to 32 μs to `Simple` and about 30 to 55 μs to `Nested`. Turning
tracing off (`Enabled = false`) keeps most of that away without removing the package: it adds 2 to 9 μs to `Simple` and 2 to 23 μs to
`Nested` in this run. The 23 μs comes from the order of the rounds and from the machine load, not from the code: a control on a quiet
machine, with the order swapped, measured 8.6 to 9.5 μs for the disabled `Nested` request against 7.3 to 8.2 μs without the package. The memory is more stable than the time. An enabled `Simple` request allocates about 12 KB
and an enabled `Nested` request about 18 to 20 KB, against about 7 KB for a request without the package.

With more requests in flight, the enabled `Nested` request took about 33 μs per request with 16 on .NET 8 and about 58 μs
on .NET 10. **With 16 and 64 requests in flight, the persistence queue dropped traces in some rounds**, from a few hundred to
a few thousand in one run (counted by `persistence.failures` in the version measured, and today by `persistence.dropped`), and up to about 22 000 in 0.7.0 and about 18 000 in 0.6.0, in one round, for requests that no route matches. A
dropped trace is not written, so those rows leave out the cost of writing it. 0.6.0 drops traces the same way when the queue
of 1000 traces is full.

`Flow.Step` itself, compared with the published 0.5.3 on the same machine:

- With `Enabled = false` a step costs about 0.5 ns and allocates nothing outside a traced request, against 68 to 84 ns and
  232 bytes in 0.5.3 (measured for 0.6.0, not repeated here).
- With `Enabled = true`, inside a traced request, a step allocates about 1.4 to 1.6 KB and takes about 1.8 to 2.3 μs in a
  request with 250 steps, on this build (measured for 0.7.0). 0.6.0 allocated about 3.6 to 4 KB and took about 2.7 to 3.4 μs for the same step,
  because it copied the list of spans of the trace each time a step started and ended, so the cost of a step grew with the
  number of steps of the request. The 350 bytes published for 0.6.0 left out the recording of the steps. Compared with
  0.5.3 on the same request, with the steps recorded in both, this build is cheaper: 0.5.3 allocated 3.4 to 3.7 KB and
  took 2.9 to 3.9 μs per step. The +41 ns of 0.6.0 over 0.5.3 was measured without the recording and is not a cost to rely
  on.

Method: each scenario runs as its own process, isolating .NET's process-wide `ActivitySource` listener registration so one
scenario can't bias another. The full report has every table with its ranges, the hardware, the machine load and the
commands to repeat the measurement: [docs/benchmarks/0.7.0.md](docs/benchmarks/0.7.0.md). The 0.6.0 report stays at
[docs/benchmarks/0.6.0.md](docs/benchmarks/0.6.0.md), and its enabled rows have no steps recorded.

## Known limitations

- `Activity.Current` (and therefore step nesting) is lost across `ExecutionContext.SuppressFlow()`
  or a custom, non-flowing thread pool. Spans created after such a boundary start a new root
  activity, and NetApiFlow does not attach them to the trace of the request.
- A step started with an explicit `ActivityContext` as its parent, in a thread that does not carry
  the `ExecutionContext` of the request, is not part of any trace. Before 0.6.0 it was recorded,
  because it shared the W3C trace id of the request. Start it inside the flow of the request, or set
  `Activity.Current` to an activity of the request first.
- gRPC calls are recorded, but a request whose call fails still shows as `Success`. gRPC answers
  HTTP 200 and sends the error in the `grpc-status` trailer, which NetApiFlow does not read. This
  includes an `RpcException`, an unhandled exception and an exceeded deadline. A tracked step that
  fails inside the call shows as an error.
- Automatic tracking (`AddFlowTracked`, `DecorateFlowTracked` and `TrackFlowByConvention`) does not
  follow an `IAsyncEnumerable<T>` return type. The step closes when the method hands back the
  enumerator, a fraction of a millisecond later, and is recorded as `Success`, even if the
  enumeration throws afterwards. Only the step above it is marked as failed.
- Automatic tracking cannot wrap an interface with a method that takes or returns a `Span`, a `ReadOnlySpan` or another
  `ref struct`, takes a pointer, returns by `ref`, or has a type parameter that `allows ref struct`. On .NET 8, an interface with a `static abstract` member cannot be
  wrapped either. The service works, none of its methods records a step, and the host logs a warning that names it. Mark
  the steps with `Flow.Step(...)` instead.
- Automatic tracking does not work under Native AOT either. `AddFlowTracked`,
  `DecorateFlowTracked` and `TrackFlowByConvention` build their proxy with `DispatchProxy`, which
  emits a type at run time, and the last two also match implementation types by reflection. All
  three carry `[RequiresDynamicCode]` (and the last two also `[RequiresUnreferencedCode]`), so you
  get an `IL3050`, `IL3053` or `IL2026` warning at build time. If you publish anyway, the binary starts, and the
  first call into a tracked service fails: the request answers 500 with
  `PlatformNotSupportedException: Dynamic code generation is not supported on this platform`. The
  marking form that stays safe under Native AOT and trimming is `Flow.Step(...)`: a host calling only
  `AddNetApiFlow()` and `Flow.Step(...)` publishes with zero AOT or trimming warnings on net8.0 and
  net10.0. The steps `Publish the core as native AOT, any trim or AOT warning fails` and
  `Publish the net8.0 core host as native AOT, any IL warning in the output fails` of
  `.github/workflows/ci.yml` prove it, and also prove that a Minimal API endpoint becomes an
  `Endpoint` step in the native binary.
- The `NetApiFlow.EntityFrameworkCore` interceptor is a separate question from the one above. The
  interceptor itself emits no warning, but EF Core states it is not fully compatible with Native
  AOT, and a published host using it reports that: `IL2026`/`IL3050` on the `DbContext`
  constructor and `IL2104`/`IL3053` on the EF Core assemblies. That limitation belongs to EF Core,
  not to NetApiFlow, and no change here can remove it. Under Native AOT, mark database work with
  `Flow.Step(...)` if you want a warning-free publish.
- The live view is per process, not per cluster. `GET /traces/live` reads the in-memory recorder of
  whichever replica answered that call, so behind a load balancer without sticky sessions `/flow`
  shows only the traffic that one replica handled, and the browser can land on a different replica
  on the very next request. Persisted history does not have this problem: with a storage package
  configured every replica writes to the same database, so `GET /traces/{traceId}` and the History
  screen find a trace no matter which replica recorded it.
- `net8.0` left Microsoft's official support window on 10 November 2026, and NetApiFlow still ships
  an asset for it. It stops shipping in the first version published on or after 10 May 2027. If you
  still need it after that, stay on the last version that has it. Keeping it until then does mean
  the package has a target framework that no longer gets servicing updates from Microsoft, which is
  worth knowing if your own policy forbids that.
- A `net11.0` app uses the `net10.0` asset. The CI runs the whole test suite on the .NET 11 runtime,
  on Linux, against the build of `net10.0`, and the storage package was tested against a real SQL
  Server with `Microsoft.Data.SqlClient` 7.1.2. An asset of its own for `net11.0` will exist only on
  the day the code uses an API that only .NET 11 has.
- `net9.0` (STS) is not a supported target. Multi-targeting covers `net8.0` and `net10.0` (both
  LTS); a `net9.0` consumer resolves to the `net8.0` asset, including the hand-written SSE
  implementation used there instead of `net10.0`'s native `TypedResults.ServerSentEvents`.

## Contributing

Issues and pull requests are welcome. This project follows Conventional Commits and Gitflow. See
`docs/gitflow.md` if you're sending a PR.

## Support

NetApiFlow is free and open source. If it saved you time, consider buying the author a coffee:
PIX key `douglasproglima@gmail.com`.

## License

MIT. See [LICENSE](LICENSE).

## Inspiration

NetApiFlow is inspired by the idea behind [apiflow](https://github.com/joshuamaia/apiflow) (Spring
Boot): visualizing a request's path through an API in real time. No code, file or asset from
that project was copied or ported. Everything here is written from scratch, for .NET.
