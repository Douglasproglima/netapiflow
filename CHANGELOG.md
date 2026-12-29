# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added

- `NetApiFlow`: with tracing on, the app logs one line at `Information` at startup when MediatR is registered and `AddNetApiFlowMediatR()` was not called (`AddNetApiFlowMediatRMissing`, 1749263018). Before, the MediatR steps were missing and nothing said why. NetApiFlow finds MediatR by the name of `MediatR.IMediator`, so the core still does not reference it.
- `NetApiFlow`: `IFlowAccessFilter.AuthorizeWriteAsync`. With a filter registered, the dashboard asks it before clearing the traces or marking a deploy, and to decide whether to show those two buttons. Before, someone the filter let only read saw the buttons, and the click got a refusal. The method answers `true` unless the filter implements it, so a filter written before works as it did. If it throws, the dashboard logs a warning and treats the request as read only: the configuration still loads, the two buttons stay hidden and the writing routes answer 403.
- `NetApiFlow.Dashboard`: with `CaptureSqlText` on, the details of a database step show the SQL command, with a button to copy it. Everyone who opens the dashboard reads it, including a value written inside the command itself (SQL built by joining strings, or a `const` in an EF Core query).
- `NetApiFlow`: `TraceStoreDataRejectedException`. A storage throws it when the database refuses the data of one trace. NetApiFlow discards that trace, counts it in `netapiflow.persistence.failures` and saves the next ones, without the 30-second pause it makes when the database fails. The warning in the log comes at most once every 30 seconds, with the number of traces refused in between. The PostgreSQL and SQL Server storages throw it for the data errors of their database.
- `NetApiFlow.Dashboard`: two buttons on the History screen, to clear all traces and to mark a deploy. Both ask first, and are hidden from someone the `DashboardWritePolicy` refuses. The demo does not show them.

### Changed

- `NetApiFlow.OpenTelemetry`: the package asks for `OpenTelemetry.Extensions.Hosting` and `OpenTelemetry.Exporter.OpenTelemetryProtocol` 1.16.0 or later, instead of 1.20.1. It builds against 1.16.0 and its tests pass there. If you add the ASP.NET Core instrumentation, add these two packages in the same version as it, so every OpenTelemetry package of the app is in one version.
- `NetApiFlow`: a call out of a traced request carries the sampling flag that the request decided, instead of the recorded flag (`-01`) every time. When nothing samples the request and `NetApiFlow.OpenTelemetry` is not configured (no `AddNetApiFlowSource()` or `AddNetApiFlowOtlpExport`), the flag that goes out is the one that came in, or the not-recorded one (`-00`) when no `traceparent` came in. A service downstream with a parent-based sampler then stops recording those traces.
- `NetApiFlow.OpenTelemetry`: `AddNetApiFlowOtlpExport` now reads `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT`, `_PROTOCOL`, `_HEADERS`, `_TIMEOUT` and `_COMPRESSION`, which it ignored. If you have a general variable and the one for traces, the export now sends where the one for traces says. `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT` is used as written, without appending `/v1/traces`: with `http/protobuf` and a base address there, the traces go to the wrong place with no error. `services.Configure<OtlpExporterOptions>` and `ConfigureOtlpExporter` still win.
- `NetApiFlow`: the path of an outbound call may show `*`. The mask knows where Slack (`hooks.slack.com/services/`), Discord (`/api/webhooks/` and `/api/v{n}/webhooks/` on `discord.com` and `discordapp.com`), Telegram (`api.telegram.org/bot<token>/` and `/file/bot<token>/`) and Zapier (`/hooks/catch/` on `hooks.zapier.com` and `zapier.com`) put the key, and masks those segments whatever they look like. On any other host, a segment becomes `*` when, after decoding, it has a run of 16 or more letters, digits, `-`, `_`, `+`, `=` and `/` that mixes letters and digits and is not made of words and numbers, so `dotnet-10-whats-new` and `report-2024-12-29.pdf` stay. A Slack token (`xoxb-`, `xoxp-`, `xoxa-`) and a Telegram bot token become `*` by their shape, on any host. A GUID in the path also becomes `*`. The same rule runs on every URL inside an error or log message. A Telegram token or the secret of a Slack webhook used to appear whole in the operation of the step and in its error message, and so in the dashboard, the REST API, the stream, the MCP and the storages, and on .NET 8 in the `url.full` that `IncludeHttpClientSource` exports. The mask is a heuristic: on a host it does not know, it misses a secret made only of letters, a secret shorter than 16 characters and a secret in the host name. Searches and alerts that match the full path of such a call, or a URL in an error message, need the `*`.
- `NetApiFlow`: `netapiflow.persistence.failures` no longer counts the traces dropped because the persistence queue was full, as announced in 0.8.0. It still counts the traces that failed to persist, including the ones discarded while NetApiFlow waits to try a failing storage again. If you alert on the full queue, move the alert to `netapiflow.persistence.dropped`.
- `NetApiFlow.Mcp`: the package asks for `ModelContextProtocol.AspNetCore` 2.2.0 or later, instead of 2.3.1. It builds against 2.2.0 and its tests pass there. An app that stays on 2.2 can now install it without moving the MCP SDK.
- `NetApiFlow.Storage.PostgreSql`: the package asks for `Npgsql` 8.0.3 or later, instead of 8.0.5. 8.0.3 is the first version of the 8 line without [GHSA-x9vc-6hfv-hg8c](https://github.com/advisories/GHSA-x9vc-6hfv-hg8c), and the storage tests pass on it.
- `NetApiFlow.Dashboard`: on `net8.0` the package asks for `Microsoft.Extensions.FileProviders.Embedded` 8.0.0 or later, instead of 8.0.34. The dashboard tests pass on 8.0.0.
- `NetApiFlow`, `NetApiFlow.MediatR`: a step named after a type shows its outer type and its type arguments. Two nested requests such as `CreateOrder.Command` and `CancelOrder.Command` were both shown as `Command`, and a generic repository as ``Repo`1``. They now show `CreateOrder.Command`, `CancelOrder.Command` and `Repo<Order>`. Each type keeps its .NET name, so a `Repo<int>` shows as `Repo<Int32>`. This covers MediatR requests, tracked services, controllers, authorization filters and the class of a minimal API handler method. The first comparison with an older execution of the same route shows these steps as new.

### Removed

- `NetApiFlow`: `NetApiFlowOptions.IncludePatterns` and `NetApiFlowOptions.ExcludePatterns`, obsolete since 0.8.0. Use `IncludedPaths` and `ExcludedPaths`, which return the same lists. Code that reads the old names no longer compiles. No configuration key changes.
- `NetApiFlow`, `NetApiFlow.EntityFrameworkCore`: the OTLP export no longer sends the command text of a SQL step under the `sql` attribute, deprecated in 0.8.0. It is sent under `db.query.text`. Change the searches and alerts of your observability backend that use `sql`. The `sql` tag of the REST API, the SSE stream, the MCP, the storages and the exported trace file does not change.

### Fixed

- `NetApiFlow`: disposing an app without stopping it, as a test with `WebApplicationFactory` may do, no longer logs `BackgroundService failed` with an `OperationCanceledException`. The traces still waiting to be saved on that path are discarded, and they are now counted in `netapiflow.persistence.dropped` and reported in a warning.
- `NetApiFlow`: a client that gives up in the middle of a response now ends the trace as `Cancelled` also when the developer exception page or `UseExceptionHandler` is in the pipeline. They swallow the cancellation, and the trace ended as `Success`. The recorded HTTP status stays the one that was sent. The steps left to the request, such as the `Endpoint` step of a Minimal API, end as `Cancelled` too. A client that read the whole response and closes the connection stays `Success`, even with the app still working. A response cut while the app throws nothing ends as before.
- `NetApiFlow`, `NetApiFlow.Dashboard`: "Clear traces" no longer lets the history come back. The traces still waiting to be saved in the instance that receives the clearing were saved after it, and with a slow storage they kept arriving for a while. That instance now drops them and waits for the save in progress before deleting. Other instances keep saving their own.
- `NetApiFlow`, `NetApiFlow.Dashboard`: under `UsePathBase`, a request to an endpoint that is not traced, such as a health check, no longer reloads the Flow page. NetApiFlow announced it as a finished, successful trace, and the dashboard asked for the metrics and the history again. It now publishes the new `FlowEventType.TraceDiscarded`, with the trace id only, and the dashboard just takes the row out of the live list. An `IFlowEventListener` of yours receives the new type in place of `TraceCompleted` for those requests.
- `NetApiFlow`: with `CaptureSqlText` on, the text of a command read from Npgsql, without EF Core, is now cut to `Limits.MaxTagValueLength`, 4000 characters by default, like the text from EF Core and SqlClient. It was kept whole: a command of 1 MB made a trace of 1 MB, in memory, in the database and in the dashboard API.
- `NetApiFlow`: with `SqlClient` in `ExternalSources`, a SQL command step no longer stays `Running` after its request ends. With `Microsoft.Data.SqlClient` 6.1.8, 2 to 5 steps in 9600 requests stayed open, because the driver reported the end of the command after the request or never. The step now closes when the request ends, with the time until then, as an error that says the command did not report its end. That error stays in the SQL step: it is not the origin of a failure and does not mark the endpoint or the trace, so a command you start without `await` does not make a successful request count as failed. When the client gave up on the request, the step is `Cancelled`, like the endpoint. A report that arrives later is ignored.
- `NetApiFlow`: when the app stops, the traces still in the persistence queue and the ones of the requests still running are saved. They were lost with no log or count: a stop with five requests running saved none of them, in every way of setting up the host. The save has 5 seconds from the start of the stop, and does not wait when the database is down. What is not saved in time is counted in `netapiflow.persistence.dropped`, with one warning. The stop can take up to 5 seconds more.
- `NetApiFlow`, `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer`: a very large `page` in the history no longer answers 500 with a database, or the first page with the in-memory storage. A page past the end comes back empty, with the right total.
- `NetApiFlow`, `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer`: code that queries the storage with a `Local` date now gets the traces of that instant. The in-memory and SQL Server storages read it as UTC and returned nothing, and PostgreSQL threw. PostgreSQL now also accepts an `Unspecified` date, read as UTC, also when a deploy annotation is saved. The dashboard API and the MCP server were not affected.
- `NetApiFlow`, `NetApiFlow.Storage.SqlServer`: a filter whose `to` or `from` is the start time the dashboard shows for a trace now includes that trace, for the traces saved from this version on. The start was kept with seven decimals of a second and shown with six, and SQL Server also rounded the dates of the filters. Dates before 1753 no longer answer 500, or a tool error in the MCP server, with SQL Server.
- `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer`: several instances starting together against an empty database no longer lose traces while the tables are created. Each one failed the save that ran into another creating the same table or index. They now create the schema one at a time. An instance that cannot get its turn in 25 seconds fails that use with a message that says so, and the next one tries again.
- `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer`: the spans table no longer has the index on the trace id alone, which repeated the primary key and made every save and every retention pass more expensive. A new install does not create it. An existing one drops it on the first use with `AutoCreateSchema`, and without it the schema script has the statement that drops it. In SQL Server, a database user without `ALTER` permission on the table keeps saving and reading, and the index stays until the script is run.
- `NetApiFlow.Storage.SqlServer`: opening a trace, and filtering the history by method or status, use the indexes again. The parameters were sent as `nvarchar` against `varchar` columns, which made SQL Server read the whole table. With 20,000 traces, opening one read 130 and 234 pages, and now reads 3 and 3.
- `NetApiFlow.Storage.SqlServer`: with two or more instances writing to a newly created table, a trace was lost now and then, with the error "Insert bulk failed due to a schema change of the target table" or a deadlock. The save is now tried once more, in a new transaction.
- `NetApiFlow`, `NetApiFlow.OpenTelemetry`: NetApiFlow no longer overrides the sampling of OpenTelemetry. It marked every step of a traced request as recorded, so the sampler of the app did not apply to the steps or to the calls out under them, and a request that came in with a `traceparent` saying not to record was exported and called out as recorded. The steps now follow the decision of the request. Any listener of the `Microsoft.AspNetCore` source decides it, not only the ASP.NET Core instrumentation: a raw `ActivityListener` that answers `PropagationData` stops the export of the steps (0 of 40 requests exported, against 40 in 0.8.0), and a separate `TracerProvider` with the instrumentation at 10%, next to `AddNetApiFlowOtlpExport`, leaves about one request in ten (4 of 40). A `traceparent` that comes in decides too, so a client that sends the not-recorded flag takes its own requests out of the export. When nothing decides, `AddNetApiFlowOtlpExport` and `AddNetApiFlowSource()` export the steps of every traced request, and the calls out that NetApiFlow tracks when the app adds their source, as before, and log it once (in a process with several NetApiFlow hosts, in the logs of the host that started last). An app that added the source by name, with `AddSource("NetApiFlow")` and without the instrumentation, no longer exports the steps of a request that nothing samples: use `AddNetApiFlowSource()`.
- `NetApiFlow.Dashboard`: a dashboard path with a trailing slash, such as `MapNetApiFlowDashboard("/flow/")`, `("flow/")` or `("/internal/flow/")`, stopped the app at startup with a `RoutePatternException` ("The route template separator character '/' cannot appear consecutively"). `MapNetApiFlowDashboard("flow")`, with no leading slash, started, but served a page with a relative `<base href>` whose script answered 404. The path now works with or without the two slashes.
- `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer`: a request with an HTTP method longer than 16 characters no longer stops the history. Its save failed, and three of them in a row made NetApiFlow discard every trace for 30 seconds, which anyone on the internet could repeat. The method is cut to 16 characters, and in SQL Server the route to 400. With PostgreSQL, a NUL character in an error message, a tag or a log line no longer makes the save fail: it is saved as `\uFFFD`.
- `NetApiFlow`: the in-memory storage, the default one, keeps at most `Retention.MaxTraces` traces at every save. Between two retention passes, five minutes apart, it grew without limit, and an API under load could run out of memory.
- `NetApiFlow.Dashboard`: under `UsePathBase`, the Flow page of an idle app no longer requests its own API over and over.
- `NetApiFlow.Dashboard`: a `from`, `to` or `before` date without a time zone is read as UTC. With PostgreSQL storage it answered 500.
- `NetApiFlow.Mcp`: `get_component_stats` reads a date without a time zone as UTC and converts one with a time zone. It failed with PostgreSQL storage, failed with SQL Server when the date had an offset, and filtered by the wrong hour in memory.
- `NetApiFlow.Dashboard`: `GET /flow/api/endpoints` no longer lists routes that are never traced, such as the ones marked with `WithoutNetApiFlowTracking()` and an MCP server mounted outside the dashboard path. They stayed as dead routes forever.
- `NetApiFlow`: under `UsePathBase`, opening the dashboard of an app with no OpenAPI document no longer records its own 404.
- `NetApiFlow.Dashboard`: after the session ends, a click on the menu goes to the login page. The click did nothing, because the file of the screen came back as the login page.
- `NetApiFlow`: a tracked interface with a method the proxy cannot call (`Span`, `ReadOnlySpan` or another `ref struct`, a pointer, a `ref` return, or a `static abstract` member on .NET 8) no longer makes the calls fail, which happened even with tracing off. The service is registered without the proxy, records no step, and the host logs a warning naming it.
- `NetApiFlow.Dashboard`: the Runner no longer keeps the previous answer on the screen beside the message of an empty path parameter or an invalid body.
- `NetApiFlow.Dashboard`: the text of a graph node stays inside the node, and the badge of a repeated query is as wide as its number.
- `NetApiFlow.Dashboard`: the Waiting and Not executed steps have the contrast of a readable text in both themes.
- `NetApiFlow.Dashboard`: in smaller windows the page scrolls instead of the footer cards covering the graph, and the replay bar, the legend, the zoom buttons and the Replay button are no longer cut.
- `NetApiFlow.Dashboard`: the metric cards, the Trace column of History and, on a phone, the routes of a comparison are no longer cut.
- `NetApiFlow.Dashboard`: `MapNetApiFlowDashboard` without `AddNetApiFlow` or `AddNetApiFlowDashboard` now fails at startup with a message naming the missing call. Before, the application started and then answered 500 to every request, its own routes included.
- `NetApiFlow.Dashboard`: on the Flow screen, the rows of the requests still running follow the theme of the dashboard, instead of showing as plain browser buttons.
- `NetApiFlow.Dashboard`: the legend of the flow graph no longer covers the first steps. It is a row at the bottom of the graph in every window size, always with the names of the states.
- `NetApiFlow.Mcp`: with no MCP session, which is the default, and the dashboard mounted at `/flow`, a `GET` on `/flow/mcp` answered `200` with the HTML of the dashboard. It now answers `405` with `Allow: POST`, as the MCP specification asks. A `GET` from someone without access gets the same answer as the `POST`: `404`, or the answer of your authorization policy.
- `NetApiFlow`: the error origin now is the step where the exception was thrown. A wrapped exception (your own wrapper, the `DbUpdateException` of `SaveChangesAsync`, an `AggregateException`), an `HttpClient` call that got no response and a failed Npgsql command had two or three origins, and now have one per failure, in `isErrorOrigin` of the REST API, the SSE stream, the MCP and the storages.
- `NetApiFlow`: an exception instance thrown again, by a cached `Lazy<T>` or a failed static initializer for example, left the trace as `Error` with every step `Success`. Each step that throws it is now `Error` and an origin, so the error count of those components goes up.
- `NetApiFlow`: a controller action that answered a 5xx without an exception, with `Problem()`, `StatusCode(503)` or `Results.Problem()`, recorded its step as `Success`. The step is now `Error` and the origin, as in Minimal API, so the error count of the controller goes up.
- `NetApiFlow`: in the OTLP export, `netapiflow.error.origin` is now `True` only on the step that threw the exception. When what failed is an `HttpClient` call or a command your code sent straight through Npgsql, no exported span has it, because that span belongs to the library. If you search or alert on that tag, those requests no longer match.
- `NetApiFlow.Dashboard`: the "Error origin" banner pointed at the first origin of the trace, even when that failure had been handled. It now points at the one behind the failure that brought the request down.
- `NetApiFlow`: a step of your own that had both a `sql` tag and a `db.query.text` tag lost `db.query.text` in the dashboard API, the SSE stream, the MCP and the storages. Both tags are now kept as you wrote them.
- `NetApiFlow`: with SQL Server and EF Core, a request the client abandoned during a `SaveChangesAsync` ended as `Error`. It now ends as `Cancelled`. In the same case, and when a query is abandoned while it runs, the steps above the command (your services and the endpoint) ended as `Error`. They now end as `Cancelled`, so the error count of those components goes down. A command timeout, a failure with the client still connected and an exception your own code throws still end as `Error`.
- `NetApiFlow.Dashboard`: a step of a trace that was still in memory could not be opened while the trace storage was failing, for example before its tables existed. It now opens. When the storage fails or takes more than 2 seconds to give the median of the step, the step opens without it and a warning is logged once. While a query that passed the 2 seconds is still running, no other one is started.
- `NetApiFlow.Dashboard`: after one failure to open a step, clicking any step did nothing until the page was reloaded. The panel now says that the step could not be opened, and the next click asks again. The Architecture page also says when it cannot read the list of endpoints.
- `NetApiFlow.EntityFrameworkCore`: an error that the database sends while the result is read, such as a unique key broken by a `SaveChangesAsync` on a table with an `IDENTITY` key, or a conversion that fails in the middle of a query, left the command step as `Success` and put the error origin on your service. The command step is now `Error` and the origin, also for the request the client abandoned during a save. So the error count of the `EntityFrameworkCore` component goes up, and on the live stream the step is published as completed and then as failed. The message of the database is now recorded where only the generic message of EF Core was: SQL Server includes the repeated value, as in `The duplicate key value is (...)`. The message filter removes an e-mail address and the other formats it knows, and a person's name stays. An exporter that sends each span as soon as it ends does not carry this error. One case stays as before: a query that fails while it is read with an error that the retry strategy repeats, when the retries run out, keeps its commands as `Success` and the origin on your service.
- `NetApiFlow.Dashboard`: on the Flow screen, each request that starts or ends makes one `GET /flow/api/traces/live`. It made two, one for the count in the top bar and one for the list.
- `NetApiFlow.Dashboard`: the buttons that copy the trace id, on the Flow screen and in History, say whether the copy worked. When the browser refuses it, or the page is served over HTTP on an address other than `localhost`, the message shows the whole id to copy by hand.
- `NetApiFlow.Dashboard`: Insights says from when its numbers count when the oldest stored execution is well after the start of the window, as with the default retention of 24 hours and the window of 7 days. The dead routes then say "since" that date, and so does the Architecture page when a route has no execution.
- `NetApiFlow.Dashboard`: the logo of the menu is 40 px, the smallest size at which the brand keeps the rings and the center of the mark. It was 36 px.
- `NetApiFlow.Dashboard`: the package no longer carries the code that answers the static demo from recorded files. The main script of the dashboard is 5,132 bytes smaller.
- `NetApiFlow.Dashboard`: the graph measures the text of each step in its real font, in one place for the Flow and the Architecture pages, after the fonts load. A step no longer grows for an operation and then cuts it, as `GetShippingStatus` shown as `GetShippingStat…`.
- `NetApiFlow.Dashboard`: the titles of the Insights cards are 14 px, the size the design guide sets for a card title. They were 16 px.
- `NetApiFlow.Dashboard`: the Flow page no longer asks for the OpenAPI document on every load. In an app without one, that put a 404 in the browser console each time. The action form now asks each time it appears: at once on the Runner and on a Flow page wide enough to show the form beside the graph, and below 1600 px only when its drawer opens.
- `NetApiFlow`: a method that `DecorateFlowTracked` or `TrackFlowByConvention` tracks, and whose `Task` fails with more than one exception, such as a `Task.WhenAll`, now hands the caller every exception, as without NetApiFlow. It handed only the first, and the step recorded `System.AggregateException` instead of the type that the caller's `await` receives.
- `NetApiFlow`: a method that `DecorateFlowTracked` or `TrackFlowByConvention` tracks, and that returns a `null` task, no longer leaves its step running forever in a trace that ends as a success. The step closes at once, and the caller gets the `null` back and the same `NullReferenceException` from its own `await` as without NetApiFlow, instead of one thrown inside NetApiFlow.
- `NetApiFlow`: an `ActivityListener` of another package that throws when a NetApiFlow step starts or stops no longer makes the call of the user fail. NetApiFlow catches the exception, sets `Activity.Current` back to what it was and still records the step, even when the listener that threw ran first and cut NetApiFlow off. When it is the `Sample` callback of the other listener that throws, .NET creates no activity, so that step is not recorded, but the call still succeeds. It logs a warning at most once every 30 seconds, with the `EventName` `AnotherListenerThrew` and the `EventId` `849780006`.

## [0.8.0] - 2026-12-22

### Added

- `NetApiFlow`: `NetApiFlowOptions.IncludedPaths` and `NetApiFlowOptions.ExcludedPaths`, read-only lists of the route patterns that `IncludePaths(...)` and `ExcludePaths(...)` add. They return the same lists that `IncludePatterns` and `ExcludePatterns` return, and they use the word of the method and of the `NetApiFlow:IncludePaths` and `NetApiFlow:ExcludePaths` configuration keys. No configuration key changes.
- `NetApiFlow`, `NetApiFlow.EntityFrameworkCore`: with `CaptureSqlText` on, the SQL step that NetApiFlow opens for an EF Core or a `Microsoft.Data.SqlClient` command now also carries the command text under `db.query.text`, the attribute of the OpenTelemetry semantic conventions, with the same value as `sql`. The OTLP export sends both. The span that the dashboard, the REST API, the SSE stream, the MCP and the storages show still has the single tag `sql`, with no copy of `db.query.text`. Nothing changes when `CaptureSqlText` is off.
- `NetApiFlow`, `NetApiFlow.Dashboard`: three new counters on the `NetApiFlow` meter. `netapiflow.persistence.dropped` counts the traces dropped because the persistence queue was full. `netapiflow.sse.clients.refused` counts the dashboard stream clients refused with 503 because the client limit was reached. `netapiflow.sse.events.dropped` counts the events removed from the queue of a dashboard stream client that fell behind. The README lists every counter.
- `NetApiFlow`: `TraceStoreSchemaMissingException` is now public, in the `NetApiFlow` namespace, with its three constants (`DataKey`, `ProblemType` and `MessageForTheUser`). A trace storage written by someone else can throw it when its tables are missing, and it gets the same 503 on the dashboard and the same error on the MCP tools that our storages get.
- `NetApiFlow`, `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer`, `NetApiFlow.Dashboard`: `TraceStats.CancelledCount`, an `int?` that the in-memory, PostgreSQL and SQL Server storages fill with the traces that ended `Cancelled`, and the `cancelledCount` field of `GET /flow/api/metrics`. `null` means the storage does not report it, and `0` means there are none. A storage written for an earlier version still compiles and loads, and answers `null`. `errorRate` does not change.
- `NetApiFlow.Dashboard`: the details of a slow trace now say where the time went. The panel compares each step with the usual time of its component, from the `GET /metrics/components` it already reads, and points at the step with the most time of its own among those that stood out (at or above the p95, three times the median or more, and 5 ms or more above the median, with at least 10 runs on record). With no history, or when no step stood out, it says so and names the step with the most time of its own. With tail sampling on, it warns that the usual times come from a sample. There is no new route, field or option.
- `NetApiFlow`, `NetApiFlow.Dashboard`: eight new options in `LimitsOptions`, for limits that were fixed in the code: `MaxActiveTraces` (500), `MaxRecentlyCompletedTraces` (500), `PersistenceQueueCapacity` (1000), `EventQueueCapacity` (5000), `MaxErrorMessageLength` (300, from 1 to 300, so it only shortens), `MaxSseClients` (50), `SseReplayBufferCapacity` (1000) and `SseClientQueueCapacity` (5000). The key is `NetApiFlow:Limits:<Name>`, and a value outside its range stops the app at startup. The defaults are the values of 0.7.1.
- `NetApiFlow.Dashboard`, `NetApiFlow.Mcp`, `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer`, `NetApiFlow.EntityFrameworkCore`, `NetApiFlow.MediatR`, `NetApiFlow.OpenTelemetry` (`AddNetApiFlowOtlpExport`): when the host starts, each package compares its own version with the one of the `NetApiFlow` core that is loaded, and logs one warning, `CoreVersionDiffers`, if they differ, naming both and asking to update every NetApiFlow package together. It runs once at start, not for each request. A `MissingMethodException` thrown while the services are registered happens before the host starts, so the warning does not come in that case. `AddNetApiFlowSource` and `NetApiFlow.Testing` do not check.
- `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer`: the storage options (`TablePrefix`, `AutoCreateSchema`) are now bound to `IOptions<T>`, so they also come from `services.Configure<...StorageOptions>` and from the sections `NetApiFlow:Storage:PostgreSql` and `NetApiFlow:Storage:SqlServer`. Calling the registration twice applies the `configure` of each call, in order, to one set of options. A `TablePrefix` that is not a valid name now stops the app when it starts, with a message that names the option and the value, instead of failing on the first use.
- `NetApiFlow.Storage.PostgreSql`: `AddNetApiFlowPostgreSqlStorage(NpgsqlDataSource, ...)`, which shares the pool of the application and never disposes the data source, and `AddNetApiFlowPostgreSqlStorage(...)` with no connection string, which takes the `NpgsqlDataSource` registered in DI and says what to register if there is none.
- `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer`: `GetSchemaScript()` on the options classes, which returns the `schema.sql` embedded in the package with the `TablePrefix` already in place, to run when `AutoCreateSchema` is `false`.
- `NetApiFlow`, `NetApiFlow.Dashboard`: `NetApiFlowOptions.DashboardWritePolicy` (key `NetApiFlow:DashboardWritePolicy`), the name of an authorization policy that `DELETE /flow/api/traces` and `POST /flow/api/deploys` must also satisfy. A user that fails it gets 403 with a `problem+json`, and `GET /flow/api/config` has the new field `writeAllowed`, calculated for each request. It is `null` by default, which keeps today's behavior, and a registered `IFlowAccessFilter` still decides alone.
- `NetApiFlow.Dashboard`: a dashboard that opens in a browser in an app that only has JWT. `AddNetApiFlowDashboardCookie()` on the `AuthenticationBuilder` turns on `POST /flow/api/session`, which trades a bearer token for a short `HttpOnly`, `Secure`, `SameSite=Strict` cookie limited to the dashboard path, and the dashboard asks for the token on a screen. It is off by default. New public API: `AddNetApiFlowDashboardCookie`, `NetApiFlowDashboardCookieOptions` (`MaxLifetime`, 30 minutes by default) and `NetApiFlowDashboardCookieDefaults.AuthenticationScheme`. An app with several instances must share the Data Protection keys.

### Changed

- `NetApiFlow.Dashboard`: the error answers of the REST API now say what is wrong in the `detail` of the `problem+json`, with the value received and how to fix it: the six query parameters that failed in the binding (`status`, `from`, `to`, `minDurationMicros`, `page` and `pageSize`, also `from` and `to` of the metrics, the architecture and the deploys) and the missing `method`, `route`, `from` and `to`; a `POST /deploys` that is not JSON (415), is malformed or has no `label` (400); a trace or a span that does not exist (404); and the 503 of the stream, which names `Limits.MaxSseClients`. In Production the binding errors had an empty body, and in Development they carried the stack trace of the framework. The `status` of `GET /traces` no longer accepts a number or a list: it takes only the five names, in any case, so `1` is refused and `Success,Error` no longer filters, in silence, by the sum of their numbers (which is `Cancelled`).
- `NetApiFlow.Dashboard`: a path that does not exist under `/flow/api/` now answers 404 with a `problem+json`, no longer 200 with the `index.html` of the dashboard.
- `NetApiFlow.Mcp`: the schema of `list_recent_traces` lists the five values of `status` (`Running`, `Success`, `Error`, `Cancelled`, `Timeout`) as an `enum`, which still accepts another case, gives `limit` a `minimum` of 1 and a `maximum` of 200, and says in the description of `method` and `route` what is measured about the case and the trailing slash. A `status` that is a number in text, such as `"1"`, used to filter by `Success` and now answers an error with the accepted values, and so do a number that names nothing, such as `"99"`, and a list, such as `"Success,Error"`, which used to answer an empty list with no error.
- `NetApiFlow.Storage.PostgreSql`: because of the new overloads, a literal `null` in place of the connection string no longer compiles when another argument follows it (`CS0121`), as in `AddNetApiFlowPostgreSqlStorage(null, options => ...)`. A literal `null` alone compiles and means no configure action, so the storage takes the `NpgsqlDataSource` from DI. It is a break of source only: a typed `string` or `NpgsqlDataSource` variable, or a lambda, compiles as before.
- `NetApiFlow`: the `NetApiFlow` meter is now created by the `IMeterFactory` of the host, no longer once for the whole process. Two hosts in the same process now have separate measurements. The name of the meter and of the counters does not change, so `AddMeter("NetApiFlow")` and a `MeterListener` that subscribes by name keep reading them.
- `NetApiFlow`: the trace of a request the client aborts now records HTTP 499 when the response had not started, also in `Production` with no exception handler, where it recorded the default 200. This is the number that the REST API, the SSE stream and the MCP return as the HTTP status of that trace. NetApiFlow only changes the number it records: the status that ASP.NET Core sends is the same, and a trace whose response had started keeps the status that was sent.
- `NetApiFlow`: a SqlClient command the client aborts now ends as `Cancelled`, not as `Error`, and so does the trace of that request. It applies when the request was aborted by the client and the `SqlException` carries the driver's error number 0 in `Exception.Data`, which the driver sets for a command cancelled through its token (measured with `Microsoft.Data.SqlClient` 6.0.2 and 6.1.8). A database error and a command timeout still end as `Error`. Number 0 is the generic client-side error of the driver, so another client-side failure after the client left also ends as `Cancelled`. The steps above the command become `Cancelled` too, and the error does not count in the error count of the component. EF Core with SQL Server already ended as `Cancelled`.
- `NetApiFlow`, `NetApiFlow.Dashboard`, `NetApiFlow.Mcp`, `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer`: the `EventId` and the `EventName` of every log entry are now fixed, with the values they had in 0.7.0. Before, both came from the name of the method that writes the entry, so an internal rename changed them, as it did for `DashboardWouldBeChallenged` in 0.7.0. A filter or an alert that matches them now keeps working from one version to the next.

### Deprecated

- `NetApiFlow`: `NetApiFlowOptions.IncludePatterns` and `NetApiFlowOptions.ExcludePatterns` are obsolete. Use `IncludedPaths` and `ExcludedPaths`. The old properties still return the same lists, and they are removed in 0.9.0.
- `NetApiFlow`, `NetApiFlow.EntityFrameworkCore`: the `sql` attribute of the OTLP export is deprecated. Use `db.query.text`. The export sends both in 0.8.0 and stops sending `sql` in 0.9.0. The `sql` tag that the dashboard, the REST API and the MCP show does not change.
- `NetApiFlow`: `netapiflow.persistence.failures` still counts the traces dropped because the persistence queue was full in 0.8.0, and from 0.9.0 it counts only the traces that failed to persist. To alert on the full queue, use `netapiflow.persistence.dropped`.

### Removed

- `NetApiFlow`: the static class `NetApiFlow.NetApiFlow`, which forwarded to `Flow` since 0.6.0. Use `Flow`: `Flow.Step(...)`, `Flow.CurrentTraceId` and `Flow.GetRecentTrace(...)`.
- `NetApiFlow.Dashboard`: `UseNetApiFlowDashboard`, which forwarded to `MapNetApiFlowDashboard` since 0.6.0. Use `MapNetApiFlowDashboard`.
- `NetApiFlow.Mcp`: `UseNetApiFlowMcp`, which forwarded to `MapNetApiFlowMcp` since 0.6.0. Use `MapNetApiFlowMcp`.

### Fixed

- `NetApiFlow`: the `netapiflow.error.message` tag of the `Activity`, which an OpenTelemetry exporter sends, now follows `Limits.MaxErrorMessageLength` for a step inside a request. It always used 300 characters, so a smaller limit cut the dashboard, the store, the MCP tools and the logs but not the tag. A step outside a request still uses 300.
- `NetApiFlow.Mcp`: the cookie of the dashboard no longer opens the MCP endpoint. An app that gave the MCP endpoint the same policy as the dashboard, with the scheme of the cookie in it, let the browser reach the tools with the cookie, because its `Path` covers `/flow/mcp`. The endpoint now answers 401 when the only authenticated identity of the request is the one of the cookie. A bearer token keeps working with that policy.
- `NetApiFlow`, `NetApiFlow.Dashboard`, `NetApiFlow.Mcp`, `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer`: the warning for packages of different versions now says to update every package to the newer of the two versions. It used to name the version of the package that logged it, which told someone who had updated only the core to go back to the old one.
- `README`: outside Development, `.RequireAuthorization("YourPolicy")` was presented as the way to open the dashboard, but in an app that only has JWT it protects the dashboard API and does not open it in a browser. The text now says so and points to the cookie exchange, a proxy or an `IFlowAccessFilter`.
- `NetApiFlow.Dashboard`: the "Successful" card no longer counts a cancelled trace as successful. It shows the total minus the errors and the cancelled traces. With a storage that does not report `cancelledCount`, it shows the old number marked with `~` and a hint that it may include cancelled requests.
- `NetApiFlow`: the message of the 503 that the dashboard answers when the storage has no tables (and the error of the MCP tools) told you to run "the schema.sql of the storage package", and the file is not in the package. The message now tells you to turn on `AutoCreateSchema`, or to run the schema script of the storage, as the README of the storage explains. The defect is in the published 0.7.0.
- `NetApiFlow`: a Minimal API endpoint mapped with the signature of a `RequestDelegate` now gets its `Endpoint` step, like any other Minimal API endpoint. C# picks the `RequestDelegate` overload of `MapGet`, `MapPost` and `MapMethods` for a handler such as `async (HttpContext context) => await ...`, and an endpoint mapped that way carries no `MethodInfo`, so its step was never opened. The trace of such a request had no `Endpoint` step, whether or not the client aborted it, and a database command that the client aborted left a trace with only the `SqlClient` step. The step is named like the one of an anonymous handler, `Minimal API` with the verb and the route. Endpoints that ASP.NET Core maps by itself still get no `Endpoint` step: `MapFallback`, `MapFallbackToFile`, the static assets, `MapHealthChecks` and the SignalR hubs.
- `NetApiFlow`: the trace of a request the client aborts now ends as `Cancelled`, not as `Success`, when an exception page or an exception handler (`UseDeveloperExceptionPage`, `UseExceptionHandler`) swallows the cancellation before NetApiFlow sees it, which is the usual case in `Development`. The HTTP status recorded stays 499, and the `Endpoint` step of a Minimal API endpoint ends as `Cancelled` too. A request that finishes before the client leaves is still `Success`, and a real error is still `Error`.

## [0.7.1] - 2026-12-19

### Changed

- `NetApiFlow.Mcp`: on `net8.0` the package now declares `System.Text.Json` 10.0.16 as a dependency. `ModelContextProtocol.AspNetCore` 2.3.1 brings `System.Text.Json` 10.0.13 into a `net8.0` app, and that version has two high severity advisories, [GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg) and [GHSA-mr7c-36pq-2g89](https://github.com/advisories/GHSA-mr7c-36pq-2g89), fixed in 10.0.16. An app that audits its transitive dependencies (`NuGetAuditMode` set to `all`) got the `NU1903` warning for it after installing the package, and an error when the build treats warnings as errors. The floor of `ModelContextProtocol.AspNetCore` does not change. On `net10.0` nothing changes, because `System.Text.Json` comes with the framework and the package brings no copy of it.

## [0.7.0] - 2026-12-03

### Changed

- `NetApiFlow`: a step ends as `Cancelled`, not as `Error`, when the client aborts the request and the step failed with an `OperationCanceledException`. The `Endpoint` step, the outbound HTTP step, the Npgsql command and a step you close with `MarkError` all follow this rule, and the steps above one that was cancelled become `Cancelled` too, unless a sibling failed for real, which stays `Error`. The error count of a component no longer includes them. It is sent on the stream as `SpanCompleted`, not as `SpanFailed`. A manual `Flow.Step` that you only dispose, without `MarkError`, still ends as `Success` when the exception passes through it, as before. The dashboard draws a cancelled step in the neutral color of a step that did not run, with its own icon and label.
- `NetApiFlow`: a request that no endpoint matches (a terminal middleware, a WebSocket) is listed as running, as `(unmatched)`, as soon as routing fails, and its steps show up while it runs. Before, it appeared only when it ended. A terminal middleware that runs before an explicit `UseRouting` never reaches routing, so it still appears only when it ends. A branch with its own `UseRouting` fails the routing of the app first, so its requests show as `(unmatched)` for an instant, until the routing of the branch matches, and from then on with the template of the branch endpoint. If that endpoint is excluded with `WithoutNetApiFlowTracking()`, the request can show up as `(unmatched)` for an instant, between the two routings, with none of its steps, and it is never recorded.
- `NetApiFlow.Dashboard`: the startup warning about an authorization `FallbackPolicy` no longer says that the
  authorization middleware "answers 401". It says that the middleware answers with the challenge of the
  application's authentication scheme, which is a 302 to the login page with cookies and a 401 with JWT bearer.
  The `EventName` of the log entry is now `DashboardWouldBeChallenged` and its `EventId` changes with it, so a
  filter or an alert that matches the old name or id has to be updated.

### Added

- `NetApiFlow.Dashboard`: when a trace has steps that were not executed, the flow says which execution they were compared with: the details panel shows its id and start time, with a link that opens it. A trace with no earlier success to compare with, a replay and an imported trace show nothing. "Choose another run" lists the successful executions of the same route and method and compares the steps against the one picked; the choice goes in the URL as `reference=<trace id>`, and "Back to the default reference" takes it out. If the chosen execution was removed by the retention (a 404), the flow says so and goes back to the default one; if it could not be loaded for another reason, the flow says that, keeps the choice in the URL so a reload tries again, and draws with the default one; a run of another route or method, a run that was not a success and the run on screen itself are refused with a notice. The notice stays until another reference is chosen or another trace is opened.
- Sample API and demo: the sample has two more routes, `GET /api/orders/{id}/summary?cached=true`, which answers before it asks the repository, and `GET /api/orders/{id}/export?holdMs=...`, which a client can abandon. The demo records them, so its flow view now shows a "Não executado" step and a "Cancelado" step, which it never did. The demo published on the site changes with the next release.
- `NetApiFlow.Dashboard`: the keyboard reaches more of the panel. The arrow keys move the selection in every group of options (language, status, period and the others), with Tab entering and leaving the group on its selected option. A skip link at the top of the page takes the focus to the main content. Escape closes the step panel and gives the focus back to the node that opened it, while the Try an endpoint drawer keeps its own Escape. A screen reader is told, once every few seconds at most, when a request finishes, with its route and its status.

### Fixed

- `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer`, `NetApiFlow.Dashboard`, `NetApiFlow.Mcp`: when the storage has no tables yet, every query of the dashboard API answers a 503 `application/problem+json` that points at the `schema.sql`, with the stable type `urn:netapiflow:problem:storage-schema-missing`, an MCP tool returns the same sentence as its error, and the panel shows an alert that says so. Before, each route answered a 500 and the panel showed only "failed to load", and the reason was only in the log. Nothing is remembered: once the schema exists, the same routes answer 200 with no restart. The button that clears the traces of the panel (`DELETE /flow/api/traces`) answers the same 503.
- `NetApiFlow.Dashboard`: opening another screen moves the keyboard focus to its title, as a page load does, instead of leaving it wherever it was. A change that only touches the query string, such as a filter of the History, keeps the focus where it is.
- `NetApiFlow.Dashboard`: the Architecture screen and the History screen use the singular for exactly one: "1 execução nesta janela" and "1 resultado" in Portuguese, and "1 execution in this window" and "1 result" in English. They wrote "1 execuções", "1 resultados", "1 executions" and "1 results".
- `NetApiFlow`: a recorded step no longer copies the whole list of spans of its trace each time it starts and ends, so the memory and the time a step costs inside a request stop growing with the number of steps of that request. In a request with 250 steps, a step allocated about 3.6 KB and took about 2.7 to 3.4 μs, and now allocates about 1.4 to 1.6 KB and takes about 1.8 to 2.3 μs, on a laptop, on .NET 8 and .NET 10.
- `NetApiFlow`: the steps of a request are recorded when nothing creates the server `Activity` of ASP.NET Core, which is what happens with `ClearProviders()` and no OpenTelemetry. Before, such an app recorded the trace with no step at all, not even the automatic `Endpoint` step of a Minimal API, so the dashboard showed empty traces and an assertion of `NetApiFlow.Testing` passed without looking at anything. A test that passed because nothing was recorded can fail now.
- `NetApiFlow`: an `ExecutionContext` captured during a request (by a `Timer` or a long `Task.Run`) no longer keeps the server `Activity` of that request alive after the request ends.
- `NetApiFlow.Storage.PostgreSql` and `NetApiFlow.Storage.SqlServer`: the filter by method, the last successful trace of a route and the architecture map compare the method in a way that uses the `(method, route_key)` index, instead of `ILIKE` and `UPPER`. A method stored in upper or in lower case still matches a filter written in any case. A method stored in mixed case, like `Get`, now matches only a filter written exactly as it is stored. There is no schema change.
- `NetApiFlow`: a request that `UseExceptionHandler` or `UseStatusCodePagesWithReExecute` answers is recorded with the route of the original request, and no longer with the route of the error page. A `GET /boom` that throws is recorded as `GET /boom` with its 500, not as `GET /error`. A URL that no endpoint matches is recorded as `(unmatched)`, not as `GET /error/{code}`. Traces that are already stored keep the route they have.
- `NetApiFlow`: an exception that nothing handles, before the response has started, is recorded with the status the server sends: 500, or the status code of a `BadHttpRequestException`. Before, the trace had the status `Error` and an `HttpStatus` of 200, because the middleware read the status before the server set the 500. The response that the client receives is the same as before.
- `NetApiFlow`: with two hosts in the same process (the case of `WebApplicationFactory` and of `NetApiFlow.Testing`), the SqlClient command listener and the authorization filter listener of one host no longer act on the requests of the other. Before, a SQL command or an authorization filter step was recorded twice when both hosts recorded it, and was recorded in a host that had the option off when the other had it on.

## [0.6.0] - 2026-11-25

### Added

- `NetApiFlow.Dashboard`: the Runner shows what the request got back. After a send it shows
  `HTTP <status>`, also for a 4xx and a 5xx, the trace id as a link that opens the trace, and the body of
  the response in a folded "Response body" block. The body is shown as text only, never as markup, cut at
  4000 characters, and nothing from the headers of the response is shown. It stays in the memory of the
  page: it goes away at the next send, when you pick another endpoint and when you leave the screen. A
  response that is not text says its type and shows nothing. A `POST` starts with the `example` that the
  OpenAPI document gives for its request body, when it gives one.
- `NetApiFlow`: the class `Flow`, the new name of the entry point for marking a step by hand:
  `Flow.Step("OrderRepository", "Find")`, `Flow.CurrentTraceId` and `Flow.GetRecentTrace`. It needs
  only `using NetApiFlow;` and works from a top-level `Program.cs` too, where `NetApiFlow.Step(...)`
  did not compile.
- `NetApiFlow.Dashboard` and `NetApiFlow.Mcp`: `MapNetApiFlowDashboard` and `MapNetApiFlowMcp`, the
  new names of `UseNetApiFlowDashboard` and `UseNetApiFlowMcp`, following the `Map*` convention of
  ASP.NET Core for adding endpoints.
- `NetApiFlow`: `WithNetApiFlowTracking()` works on any `IEndpointConventionBuilder`, and no longer
  only on `RouteHandlerBuilder` and `RouteGroupBuilder`.
- `NetApiFlow`: `FlowStep.Tag` accepts an `int`, a `long`, a `double`, a `bool` or an enum value, and
  records it as text. An enum value is recorded as the name of its member. Before, only a `string`
  compiled.
- `NetApiFlow.OpenTelemetry`: `AddNetApiFlowSource()`, for an app that already configures OpenTelemetry.
  It adds the `"NetApiFlow"` source to the tracing of the app and nothing else, so the steps go to the
  exporters the app already has. `AddNetApiFlowOtlpExport(...)` does not change: it adds its exporter to the
  tracer provider of the app, so in an app with its own OpenTelemetry every source of the app also goes to
  the NetApiFlow endpoint. The README says when to use each one.
- `NetApiFlow`: `WithoutNetApiFlowTracking()` keeps an endpoint, a group, `MapControllers()` or
  `MapHealthChecks()` out of tracing, for a health check, a metrics route or anything that must never
  show up in history. It is read from the matched endpoint, so it holds under `UsePathBase`, and it
  wins over `ExcludePaths`, `IncludePaths` and `WithNetApiFlowTracking()` on the same endpoint. The
  dashboard and the MCP server mark their own routes with it.
- `NetApiFlow`: `TrackFlowByConvention()` tracks the application's own services, repositories and
  handlers with one line, called after the registrations. `*Service` becomes a `Service` step,
  `*Repository` a `Repository` step and `*Handler` a `UseCase` step, for the types of the entry
  assembly, or of the assemblies and namespaces you name with `IncludeAssembly` and
  `IncludeNamespacePrefix`. It never touches a type of the framework, of a third-party package or of
  NetApiFlow, and it leaves MediatR handlers to `NetApiFlow.MediatR`. When the host starts it logs a
  warning naming a registration made after the call and a registration made by factory, which
  cannot be decorated. It is optional, `AddNetApiFlow()` never turns it on.
- `NetApiFlow`: a Minimal API endpoint becomes an `Endpoint` step with no marking, so the graph of the
  default `dotnet new webapi` app is no longer empty. The `CaptureMinimalApiEndpoints` option
  (`NetApiFlowOptions`, or `NetApiFlow:CaptureMinimalApiEndpoints` in configuration, default `true`)
  turns it off. What this changes in your traces is under Changed.
- `NetApiFlow`: the `EmitTraceIdHeader` option (`NetApiFlowOptions`, or `NetApiFlow:EmitTraceIdHeader`
  in configuration) turns the `X-NetApiFlow-TraceId` response header on or off. Its default is under
  Changed. With it off, requests are still traced, but `GetFlowTrace` from `NetApiFlow.Testing` reads
  that header and throws, and its message now names the option.
- `NetApiFlow.Storage.PostgreSql` and `NetApiFlow.Storage.SqlServer`: the `AutoCreateSchema` option
  (default `true`, so nothing changes unless you set it). With `false` the storage runs no `CREATE`,
  `ALTER` or `UPDATE` on your database. On first use it only checks that the tables and the
  `route_key` column exist, and when something is missing it logs an error that says what and where
  the script is, without failing the request. For an application whose database user cannot run DDL.
- `NetApiFlow.Dashboard`: an application with an authorization `FallbackPolicy` that mounts the
  dashboard with neither `AllowAnonymous()` nor `RequireAuthorization(...)` now logs one warning when
  it starts. Until now the dashboard answered with the challenge of the authentication scheme of the
  app (a 401 with JWT bearer, a redirect to the login page with cookies) and nothing said why. The
  warning names the 401 and how to fix it.
- `NetApiFlow` and `NetApiFlow.Dashboard`: `GET /flow/api/blueprint` takes an optional `before`, an
  ISO 8601 date and time, normally the `startedAt` of the trace being drawn. It answers with the last
  successful execution that started strictly before it, so a trace is never its own blueprint and a
  later execution no longer changes the drawing of an earlier one. Without `before` it answers as it
  did, and a `before` that is not a date is a 400. `ITraceStore` gets
  `GetLastSuccessfulAsync(method, routeKey, before, cancellationToken)` as a member with a default
  implementation, so a store written for an earlier release keeps compiling and loading. The default
  asks for the latest successful trace and returns it only if it started before `before`, so it can
  return nothing where an exact store would find an earlier one. The in-memory, PostgreSQL and SQL
  Server stores implement it exactly, with `started_at < before` on the index they already have.
- `NetApiFlow`: the metric `netapiflow.persistence.failures` counts the traces the writer discards while
  the store keeps failing. The policy is under Changed.

### Changed

- `NetApiFlow.Dashboard`: "Slowest step" names the step that spent the most time in its own code, which
  is its duration minus the duration of its direct children, and the banner says "own time". Before, it
  named the longest duration, which was always the step that contains all the others. The slow threshold
  now applies to that time of its own, so a trace whose steps only wait for each other shows no banner.
- `NetApiFlow.Dashboard`, `NetApiFlow.EntityFrameworkCore`, `NetApiFlow.Mcp`, `NetApiFlow.MediatR`,
  `NetApiFlow.OpenTelemetry`, `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer` and
  `NetApiFlow.Testing`: each package now asks for `NetApiFlow` at exactly its own version, `[0.6.0]` for
  the 0.6.0 release, and no longer at that version or later. The packages are published together, and
  the panel and the two storages use some internal types of the core, so a mix of releases could fail at
  run time. Now NuGet says so when it restores: updating a package without the core gives `NU1605` (an
  error), and updating the core without a package gives `NU1608` (only a warning, worth turning into an
  error with `WarningsAsErrors`). Update all the NetApiFlow packages together. The packages already
  published, up to 0.5.3, keep the open range, so they get none of this: with the 0.6.0 core and the
  0.5.3 `NetApiFlow.Dashboard`, the restore passes with no message, and in the paths we exercised (the
  panel API with a trace in flight, the detail of a live trace, the history, the metrics and clearing
  the traces) nothing broke.
- `NetApiFlow` and `NetApiFlow.EntityFrameworkCore`: a SQL step is named after its table, not its
  schema. `SELECT Id FROM dbo.Users` was the step `SELECT dbo`, and it is now `SELECT Users`. The same
  goes for `[dbo].[Users]`, `"public"."orders"`, `public.orders` and a name with three parts, for
  SqlClient, Npgsql and EF Core with `HasDefaultSchema`. If you already record schema-qualified SQL
  with 0.5.3, the history and the statistics per component show the old name and the new one as two
  different steps. Two tables of the same schema no longer share one name, so they no longer light a
  false N+1 badge.
- `NetApiFlow.Mcp`: `/flow/mcp` answers `NetApiFlow` as the server name in `initialize` and
  `server/discover`. Before, it answered the name of the host assembly of the app. The MCP endpoint of
  an app that hosts its own server keeps its own name, or the default of the SDK when it sets none.
- `NetApiFlow.Mcp`: the tool classes `GetTraceTool`, `ListRecentTracesTool`, `GetComponentStatsTool`
  and the result type `TraceLookupResult` are no longer public. They were meant to be called by an MCP
  client and not from code. The tools, their names and their answers stay the same.
- Every registration entry point now checks its arguments: a null `services`, `builder`,
  `endpoints`, `basePath`, `predicate` or array of patterns throws `ArgumentNullException` naming the
  parameter. `AddNetApiFlowPostgreSqlStorage` and `AddNetApiFlowSqlServerStorage` throw at startup when
  the connection string is null, empty or blank, with a message that says what to pass.
- `NetApiFlow`: events now reach an `IFlowEventListener`, the live panel included, from a background
  queue and no longer on the thread of the request. Before, the synchronous part of every listener ran
  inside the request. A listener that took 200 ms per event made a request to an empty endpoint take
  811 ms instead of 0.4 ms. Now it takes 0.5 ms. Each listener has its own queue of 5000 events and gets
  them one at a time, in the order they happened. A slow listener only delays its own events and never
  holds back the others. When the queue of a listener is full, a new event is dropped for that listener
  only and counted in `netapiflow.events.dropped`, and the request never waits. A listener now gets the
  shutdown token instead of `CancellationToken.None`. When the app stops, the event a listener is
  handling is awaited only until that token, and the events still in its queue are not delivered.
- **`NetApiFlow`: a null, empty or blank pattern in `IncludePaths` or `ExcludePaths` now stops the app
  at startup.** This holds in code and in the `NetApiFlow` configuration section, so an empty
  environment variable such as `NetApiFlow__ExcludePaths__1=` also stops it. The message names the
  option and the position of the pattern. In 0.5.3 the app started, and each case did something
  different. A null pattern made every request fail with a `NullReferenceException`. An empty pattern
  matched only the root path `/`. A blank pattern, made only of spaces, never matched anything.
- **`NetApiFlow`: each request gets its own trace id, and the id of a trace is no longer the W3C trace
  id of the request.** The id is random and has the same format as before, 32 hexadecimal
  characters. `X-NetApiFlow-TraceId`, `NetApiFlow.GetRecentTrace`, `NetApiFlow.Testing`, the REST API,
  the stream and the MCP tools use it. `NetApiFlow.CurrentTraceId` now returns it, and `null` when the
  request has no trace in progress, including a request that is not traced, where it used to return
  the W3C trace id. The W3C trace id is in the tag `w3c.trace_id` of the trace and in
  `Activity.Current.TraceId`, and the details of a trace in the dashboard show both with their
  labels. The `TraceStarted` event of the stream and the detail of a trace that is still running
  carry `w3c.trace_id` and the tenant from the start, which they did not carry before, so a consumer
  of the stream can match the first event with OpenTelemetry. Every NetApiFlow activity carries the
  tag `netapiflow.trace_id`, so a span in an OTLP
  backend leads to its trace, and the exported spans keep the W3C trace id. A trace saved before
  stays readable. If a test or a log line compared `CurrentTraceId` or the header with
  `Activity.Current.TraceId`, read the W3C trace id from the tag.
- `NetApiFlow`: a step started with an explicit `ActivityContext` as its parent, in a thread that does
  not carry the `ExecutionContext` of the request, is not recorded any more. It used to be, because
  it shared the W3C trace id of the request. The README lists it next to `ExecutionContext.SuppressFlow()`.
- `NetApiFlow`: the trace of a request that matches an endpoint now opens when routing picks the
  endpoint, with its route already known. The `TraceStarted` event, the live list and the REST list
  show `/orders/{id}` where they used to show `(unmatched)` until the request ended. The start time is
  still the start of the request, and a step created before routing is kept.
- **`NetApiFlow`: a request that matches no endpoint is now recorded only when it ends.** A static
  file, a 404, a branch with its own terminal middleware and a WebSocket handler used to be listed as
  running, as `(unmatched)`, from the start of the request, and the live list and the stream showed
  its steps as they happened, such as an EF Core or `HttpClient` call. Now none of it appears until
  the request ends: the trace, with its steps, is published then. It is still recorded and listed.
  What you lose is seeing it while it runs, in the live list, in the stream and in
  `GET /traces/{id}`. This is what lets a route that you excluded, with `.WithoutNetApiFlowTracking()`
  or with `ExcludePaths` under a `PathBase`, never show up at all.
- `NetApiFlow`: `DecorateFlowTracked` no longer decorates a type of NetApiFlow's own packages,
  whatever the predicate says. A predicate such as `type.Name.EndsWith("Service")` used to put a
  proxy on NetApiFlow's own hosted services, so their `StartAsync` and `StopAsync` went through it.
- **`NetApiFlow`: every Minimal API endpoint now gets one step per traced request by default.** A
  trace of an app that did not mark its endpoints goes from 0 steps to 1, so the span count, the
  architecture map and the limit of 300 steps per trace see one more step per request, and a step
  you open inside a handler now has the `Endpoint` step as its parent. The step runs from routing
  to the end of the request, so it includes the middleware in between, such as authentication,
  while `.WithNetApiFlowTracking()` measures only the filters and the handler. It is marked as
  failed when the endpoint throws, and also when the response is a 5xx with no exception. Set
  `CaptureMinimalApiEndpoints = false` to go back to marking each endpoint. An endpoint that is
  already marked still gets one step.
- **`NetApiFlow`: from 0.6.0 the `X-NetApiFlow-TraceId` response header is sent only in Development by
  default. To keep it in Production, set `EmitTraceIdHeader = true`**, in code or in
  `NetApiFlow:EmitTraceIdHeader`. In Production it is no longer sent and nothing warns you, so a
  client, a log pipeline or a test that read it there stops finding it. The default is off there so a
  response does not announce that the application runs NetApiFlow. `NetApiFlow.Testing` keeps working
  under `WebApplicationFactory`, which runs in Development. If your tests run in another environment,
  set the option in the test host. The dashboard's Runner reads this header too, so turn it on if you
  use the Runner against a Production host.
- `NetApiFlow`: the step that `.WithNetApiFlowTracking()` records for a Minimal API endpoint is named
  from the handler, no longer from the framework's display name. It used to read
  `HTTP: GET /hello./hello` in the dashboard. A handler that is a named method is shown as its type
  and method (`Handlers.StaticGet`). A lambda or a local function is shown as `Minimal API` with its
  endpoint name when it has `WithName(...)`, or with its verbs and route (`GET /hello`) when it does
  not. Traces already stored in PostgreSQL or SQL Server keep the old names, so the architecture map
  and the diff show two nodes for the same endpoint until the old history ages out. If you assert on
  the step name with `NetApiFlow.Testing` or read it through the MCP tools, update the name you expect.
- **`NetApiFlow`: `net8.0` stops shipping in the first version published on or after 10 May 2027.**
  It left Microsoft's support window on 10 November 2026, and the package still ships an asset for
  it until then. If you need it after that date, stay on the last version that has it. This closes
  the open question that the notes of `0.4.1` left about when to stop shipping it.
- `NetApiFlow`: a `net11.0` app uses the `net10.0` asset, and an asset of its own for `net11.0` will
  exist only on the day the code uses an API that only .NET 11 has.
- `NetApiFlow`: a store that fails to save no longer fills the log with one error and a stack trace per
  trace. A failed save logs a warning with the type and the message of the exception, and the next trace
  is tried normally. After three failures in a row the writer discards the traces that arrive for 30
  seconds while counting them in the new metric `netapiflow.persistence.failures`, then tries again with
  one warning for each attempt that fails, and logs one line when saving works again. You see it with
  `AutoCreateSchema = false` before the tables exist, and when the database is down. The full exception
  is still logged at `Debug`.
- `NetApiFlow`: the requests of NetApiFlow itself are no longer traced. That is the dashboard (its
  pages, the REST API and the stream) and the MCP server, also in Production, where they answer 404,
  with or without a `PathBase`, and the request that fetches your OpenAPI document
  (`OpenApiDocumentPath`, `/openapi/v1.json` by default; the match ignores case and only covers that one
  path). They used to show up in recent executions and in the metrics as if they were your traffic, and
  a second dashboard client saw the stream of the first one as a trace that stayed `Running` for the
  whole connection. If a chart or an alert counted them, expect a drop.

### Deprecated

- `NetApiFlow`: the class `NetApiFlow.NetApiFlow`. Use `NetApiFlow.Flow`, which has the same members.
- `NetApiFlow.Dashboard` and `NetApiFlow.Mcp`: `UseNetApiFlowDashboard` and `UseNetApiFlowMcp`. Use
  `MapNetApiFlowDashboard` and `MapNetApiFlowMcp`.
- The old names still work and forward to the new ones, with warning `CS0618`. They will be removed in
  a later version, announced here before it happens.

### Fixed

- `NetApiFlow.OpenTelemetry`: the XML doc of `IncludeHttpClientSource` no longer says that the full
  outbound URL, query string included, can be exported. It says what was measured: on .NET 10 the span
  carries `http://host/target?*`, on .NET 8 `http://host/target`, and neither exports the query string
  or the fragment. The XML docs of the public API no longer cite ADRs, decisions, risks or plan
  documents.
- The README, the Portuguese README and the package READMEs now say what the product does. Every sentence
  of the audit's list was measured against a new app first, and the table is in
  `tests/manual-verification/Fase59ReadmeVerdadeiroVerification/`. The corrections: the Quick start on
  .NET 8 (the template has no `AddOpenApi()`, and the Runner needs `OpenApiDocumentPath`); the `using` of
  the storage packages and of `Microsoft.AspNetCore.Mvc.Testing`, and `public partial class Program` on
  .NET 8; what OTLP exports (nothing for a disabled or excluded request, the sampler of the host does not
  apply, no `SERVER` span and how to add it, and the query string that `IncludeHttpClientSource` did not
  export); what `CapturePrePipelineSteps` shows, `IAsyncEnumerable` and Native AOT (the first call into a
  tracked service answers 500); the buffer of 500 traces of `Flow.GetRecentTrace`; the retention pass every
  5 minutes; the `SqlClient` 5.2.2 of `NetApiFlow.Storage.SqlServer`; the license of MediatR 13 and later;
  the routes that write in the dashboard; the fixed limits; `IFlowTenantResolver`; and the status codes of
  the MCP route outside `Development`. The Portuguese README now writes "trace" in the masculine
  everywhere, as the screen does.
- `CONTRIBUTING.md` lists the prerequisites and `npm run format:check`, `SECURITY.md` puts the MCP server in
  scope, the pull request template asks for `format:check`, and the issue templates link to the security
  policy.
- `NetApiFlow`: `Enabled = false` now keeps every step silent. Before, another `ActivityListener` on
  the `NetApiFlow` source, such as an OpenTelemetry pipeline that adds it, still received the
  controller, service and handler steps, although NetApiFlow recorded no trace. Now no step is opened at
  all. If you relied on those steps reaching your exporter with NetApiFlow disabled, keep `Enabled` on.
- `NetApiFlow`, `NetApiFlow.Storage.PostgreSql` and `NetApiFlow.Storage.SqlServer`: filtering the trace
  history by route ignores the constraint. `/api/orders/{id}` finds the traces recorded as
  `/api/orders/{id:int}`, in `GET /flow/api/traces?route=` and in the `route` argument of the
  `list_recent_traces` MCP tool, with the in-memory store, PostgreSQL and SQL Server. Before, only the
  exact template with the constraint matched, so the example that the tool itself gives returned nothing.
  The stored data does not change.
- `NetApiFlow.Testing`: the message of `ShouldCallAtMost` uses the singular for a limit of 1, as in
  "Expected at most 1 Database call, found 2.". Before it said "1 Database calls". The README quotes the
  new message.
- Samples: the README of `SampleApi.Controllers` no longer tells you to run `dotnet run` without `-f`,
  which fails on a project that targets two frameworks, and no longer cites `GET /api/orders`, which
  answers 404. It starts PostgreSQL with a `docker run`, lists the six requests that show each scenario,
  and says that the Aspire Dashboard asks for a login token and that its trace id is the "W3C trace"
  field of NetApiFlow. `SampleApi.MinimalMediatR` now has a README. Every command in both was run.
- `NetApiFlow.Dashboard`, on a phone: Compare, Insights and History stack their rows instead of
  scrolling sideways, so the B and Delta columns, the p95 and the Compare button are no longer off the
  screen, and the route of a History row wraps instead of ending in an ellipsis. The "Try an endpoint"
  drawer now ends 1 rem above the bottom of the window in every width where it appears, and "Send
  request" is no longer 5 px from the edge, below the screen: it did not scroll into view, not even with
  `Tab`.
- `NetApiFlow.Dashboard`, texts and states: "Error origin" shows the duration of the step that started
  the error and not the duration of the trace. A share of time no step covers that rounds to 0 reads
  "<1%". The status of a step and the name of the request summary are translated. The route in the header
  of the Flow screen and in the summary has a tooltip with the whole route. The "Steps" list of the
  summary can be clicked to inspect a step. The button that opens the endpoint drawer has a name on a
  narrow screen. The connection chip no longer says "Live" while an imported trace is on screen, and says
  "Imported trace". The labels of the fields of the Runner are no longer glued ("idpath"). In the History,
  picking a third execution to compare says that the oldest one was unchecked, and the "Slow only" switch
  is named once.
- `NetApiFlow.Dashboard`, Architecture: a step that runs more than once in each execution says how many
  times (`SELECT items (×5)`), the map no longer explains node states that it does not have, and the
  exported SVG keeps its font sizes, weights and line widths when it is opened on its own.
- `NetApiFlow.Dashboard`: the panel can be used from the keyboard where it used to stop. The focus of
  the Material buttons and menu items was a faint tint, between 1.09 and 1.44 to 1 against the
  surface, and is now a 2 px ring in the focus color of the brand, 4.2 to 1 in the dark theme and 6.5
  to 1 in the light one. The "Try an endpoint" drawer is a dialog now: it has a name, takes the focus
  when it opens, keeps it inside, closes with `Esc` and gives the focus back to the button that opened
  it, and its close button moved inside it. The focus no longer falls on the page when you pick an
  endpoint in the Runner, go back to its list, remove a custom header or sort the History by a
  column. Picking an endpoint now puts the focus on its first field, so the next `Tab` no longer
  skips the required `id` and lands on "Send request". The arrow keys in the language selector, a
  link to skip to the content, `Esc` in the step panel and a live region are not part of this fix.
- `NetApiFlow` with `Microsoft.Data.SqlClient`: several commands in one method record one step each
  again, and the code that follows them has the right parent. Since `ExternalActivitySource.SqlClient`
  exists, the step of a command stayed the current `Activity` of your code after its `await`, already
  stopped. A repository with three queries recorded the first one only, because the stopped step then
  covered the next ones, a Npgsql command that followed it disappeared from the trace, and the next
  `Flow.Step` became a child of the finished SQL step. The same happened after a failed command, a
  cancelled one and an `ExecuteReader`. The step is still opened in `WriteCommandBefore` and closed in
  `WriteCommandAfter`, but it no longer replaces the current activity of the caller. A trace can have
  more steps than before for the same request, and an N+1 made of SqlClient commands in one method now
  lights the N+1 badge, which it could not before because only the first command was recorded.
- `NetApiFlow` with Npgsql 10: a command is named after its SQL again, and `CaptureSqlText` records
  the text again. Npgsql 10 moved the text from `db.statement` to `db.query.text`, and only the old
  tag was read, so every command came out as `SQL command`. Both are read now, so Npgsql 8 and 9 keep
  working. The connection open of Npgsql 10 (`CONNECT <database>`) is no longer recorded as a second
  `Database` step, which also lit a false N+1 badge, and a refused connection now fails the step that
  opened it, as on Npgsql 8 and 9. A command your app names `CONNECT ...` through
  `ConfigureCommandSpanNameProvider` is still recorded, with its SQL.
- `NetApiFlow.Dashboard`: the Runner says why a response opened no trace. When the response comes
  without the `X-NetApiFlow-TraceId` header, it names the causes that fit: `EmitTraceIdHeader` turned
  off, or a route that is not traced, and for a 5xx, an exception with no exception handler, which
  ends the response before the header is written. Before, it said nothing.
- `NetApiFlow.Dashboard`: the Runner no longer reports a plain-text success as "Request failed". It
  read every answer as JSON, so a `200` with a text body failed to parse.
- `NetApiFlow.MediatR`: the README, the Portuguese README and the package README now say that
  `AddNetApiFlowMediatR()` is required. Without it, no MediatR step is recorded.
- `NetApiFlow`: a null argument to `Step`, `FlowStep.Tag` or `FlowStep.MarkError` no longer breaks
  the request or the step. `MarkError(null)` threw an `ArgumentNullException` into your code, and a
  tag with a null key made the step lose every tag it had. Now a null component or operation records
  no step, a null tag key or value is ignored, and `MarkError(null)` does nothing. Each case logs a
  warning, at most once every 30 seconds.
- `NetApiFlow.Dashboard`: calling `Finally(...)` on the builder `MapNetApiFlowDashboard` returns threw
  `NotImplementedException`. It now applies the convention to every route of the dashboard.
- `NetApiFlow.OpenTelemetry`: a second `AddNetApiFlowOtlpExport(...)` added a second exporter, so every span
  was sent twice. Now there is one exporter, and the options of every call are applied, in the order of the
  calls.
- `NetApiFlow`, `NetApiFlow.Dashboard` and `NetApiFlow.MediatR`: calling a registration more than once is
  now safe. A second `AddNetApiFlow(...)` used to drop its `configure`. Now the `configure` of every call is
  applied, in the order of the calls, and nothing is registered twice. A second `AddNetApiFlowDashboard()`
  registered the live stream twice, so every event reached the panel twice. A second
  `AddNetApiFlowMediatR()` recorded every handler as two steps. Both now register once.
- `NetApiFlow`: a failure inside NetApiFlow itself no longer reaches your request. Before, an exception while
  recording a step was thrown from your own code, where the step started or ended, and an exception while
  the middleware opened or closed the trace broke the response. A step with a reserved tag set to a value
  of the wrong type was enough. Now the failure is logged as an error that says the request was not
  affected, at most once every 30 seconds, and the request goes on. Only the trace or the step can be
  missing.
- `NetApiFlow.Storage.PostgreSql` and `NetApiFlow.Storage.SqlServer`: a trace is never stored without its
  steps. The trace and its steps were written one after the other with no transaction, so a failure while
  writing the steps left the trace in history with a step count and no step to show, and a new attempt to
  store the same trace failed with a primary key violation. Both are now written in one transaction, and a
  failure leaves nothing behind. The cost of a save did not change in the measurement.
- `NetApiFlow`: requests that carry the same `traceparent`, which is what happens when a service calls
  your API more than once, no longer lose traces or mix their steps. In sequence, the in-memory store
  kept only the last trace and PostgreSQL and SQL Server only the first, and at the same time the steps
  of both requests went into one trace. Each request is now its own trace, and the client controls only
  the tag `w3c.trace_id`: see the new trace id under Changed. This is a defect of correctness and not a
  vulnerability: a client can only collide with an id it chose itself, and it cannot read or delete the
  trace of someone else.
- `NetApiFlow.Dashboard`: a request that was still running was drawn without the steps it was expected
  to run, so the Waiting state never showed. The panel asked for the blueprint of a running request
  under the route `(unmatched)`, because the route was only known at the end. The route is known from
  the start now, so the expected steps show as Waiting while the request runs and as Not executed when
  it ends without them.
- `NetApiFlow`: under `app.UsePathBase("/api")`, `ExcludePaths`, `IncludePaths` and
  `OpenApiDocumentPath` compared the full path, `/api/health`, with patterns written for `/health`, so
  none of them matched. Now, whenever the request matches an endpoint, they value the path your
  application sees. A request that matches no endpoint, a static file served by `UseStaticFiles` or a
  404, is still decided by the full path, and the pattern has to carry the prefix. The README says so.
- `NetApiFlow`: `IncludePaths("/orders")` under `UsePathBase` left your own route out of the store,
  because the filter compared `/api/orders`. The route is kept now.
- `NetApiFlow.Dashboard`: the graph of a trace no longer changes when a newer execution of the endpoint
  arrives. The steps drawn as "Not executed" came from the latest successful execution of the endpoint,
  even one that started after the trace you were looking at, and it could be the trace itself. They now
  come from the last successful execution that started before the trace. When there is none, the graph
  shows only what happened. A trace with no matched route asks for no blueprint. A trace you already
  stored can be drawn differently now.
- `NetApiFlow.EntityFrameworkCore`: a query cancelled by its `CancellationToken` no longer leaves its
  step open. The interceptor did not handle the cancellation event, so the step stayed in its
  internal table for good and the span kept showing as running. The span now closes as failed with
  an `OperationCanceledException`, and the step is released.
- `NetApiFlow`: `DecorateFlowTracked` no longer leaves the services it decorates undisposed. It built
  the original with `ActivatorUtilities`, so a decorated service that implements `IDisposable` was
  never disposed. The container now owns the original and disposes it with the lifetime the service
  was registered with. The original is registered with a private key, so the container has to
  support keyed services. The default container does, from .NET 8.
- `NetApiFlow`: a call through a tracked interface (`AddFlowTracked` or `DecorateFlowTracked`) that
  returns a cancelled `Task` or `ValueTask` now hands the caller a cancelled task. It used to hand
  back a faulted one, and the span closed as a success. The span now closes as failed with the
  cancellation exception.
- `NetApiFlow.Storage.PostgreSql` and `NetApiFlow.Storage.SqlServer`: with `AutoCreateSchema = false`,
  a schema check that failed on a transient error, such as a dropped connection, was marked as done
  for good and never ran again. It now runs again on the next call until it completes, and logs the
  failure at most once every 30 seconds.
- `NetApiFlow`: a request that throws an exception nothing in your pipeline handled now keeps the
  `X-NetApiFlow-TraceId` header in Development. The developer exception page rewrites the response
  before NetApiFlow could write the header, so the 500 came back without it. The dashboard's Runner
  then showed only "The request failed." and `GetFlowTrace` from `NetApiFlow.Testing` said NetApiFlow
  did not track the request when it had. The header is now written at the moment the response starts.
  One 500 still carries no header even with the option on: in Production with no exception handler,
  the server builds the 500 itself and drops the headers set before, so add `UseExceptionHandler` if
  you need it there. Measured on Kestrel, `net8.0` and `net10.0`. NetApiFlow does not change that
  response.
- `NetApiFlow.Storage.PostgreSql` and `NetApiFlow.Storage.SqlServer`: `schema.sql` is now the whole
  schema. It was missing the `route_key` column and its index, so a database created by hand from the
  script was rejected by the code. It now also carries the four indexes and the deploy annotations
  table the package creates, and an upgrade section that adds `route_key` and fills it for tables
  written by an earlier version. It is safe to run again.
- `NetApiFlow.Dashboard`: a trace with no steps no longer draws a blank graph. It now says the request
  was recorded but no step was marked, and shows how to mark one: MVC controllers and Minimal API
  endpoints become a step on their own (a Minimal API endpoint needs `.WithNetApiFlowTracking()` only
  when `CaptureMinimalApiEndpoints` is `false`), and other code can call `Flow.Step(...)` or use
  `AddFlowTracked`. The message is in English and Portuguese.
- `NetApiFlow.Dashboard`: the details panel no longer says that 100% of the time is uncovered for a
  trace whose steps last microseconds, and the waterfall bars of such a trace no longer all start at
  the same point. Both are now measured in microseconds, the precision the timestamps already carry.
- `NetApiFlow.Dashboard`: a step name cut with an ellipsis now shows its full text in a tooltip, on the
  graph node and on the waterfall label of the details panel. Before, two routes of the same group
  looked alike once the end of the name was cut. A node whose operation fits shows no tooltip.
- `NetApiFlow.Dashboard` demo: the Architecture screen loads the recorded map of each route again. The
  screen asks for a time window and the demo only knew the recording made without one, so every route
  ended in "Failed to load the architecture map."

### Security

- `NetApiFlow.Mcp`: the NetApiFlow tools are served only on the NetApiFlow MCP endpoint, and that
  endpoint serves nothing of the app. From 0.2.0 to
  0.5.3, an app that hosts its own MCP server (`AddMcpServer()` and `MapMcp(...)`) also served
  `list_recent_traces`, `get_trace` and `get_component_stats` on its own endpoint, because the SDK has
  one MCP server per process. That endpoint does not follow the rule of the dashboard, so in Production,
  with no authorization configured, `/flow/mcp` answered 404 while the `/mcp` of the app answered
  whoever could reach it: `list_recent_traces` gave the id, method, route, status and duration of the
  traces, and `get_trace` the steps of a trace. NetApiFlow never records a body, an argument, a header,
  a query string or SQL with its parameters, so none of those leaked. The same single server made
  `/flow/mcp` serve what the app registered, under the rule of the dashboard: its tools, prompts,
  resources and completions, and a tool of the app named like a NetApiFlow tool. Now each message is
  checked against the endpoint it came through. The endpoint of the app no longer lists or calls the
  NetApiFlow tools, even with a session opened on `/flow/mcp`, and keeps its own prompts, resources and
  completions. `/flow/mcp` answers only `initialize`, `server/discover`, `ping`, `tools/list`,
  `tools/call` and `logging/setLevel`, and only for the three NetApiFlow tools. Every other method gets
  `-32601 Method '...' is not available`, including the ones a later protocol revision adds. A tool is
  told apart by the method that runs it, not by its name, so when the app registers its own `get_trace`
  first, `/flow/mcp` serves neither and one warning at startup names the tool to rename. An app that
  does not host its own MCP server sees no change. When the MCP server
  of the app keeps sessions and sets `PerSessionExecutionContext = true`, NetApiFlow cannot tell the
  endpoint of a call, so its tools are served on no endpoint, `/flow/mcp` answers 404, and one warning
  at startup says how to get them back.
- `NetApiFlow.Dashboard` and `NetApiFlow.Mcp`: chaining `AllowAnonymous()` together with
  `RequireAuthorization(...)` no longer opens the dashboard and the MCP endpoint outside Development.
  The authorization middleware ignores the policy when an endpoint also allows anonymous access, and
  the access gate only checked that a policy was present. So every dashboard route was served,
  including `DELETE /flow/api/traces`, which deletes every stored trace, and the MCP endpoint
  answered. A route now counts as protected only when it requires authorization and does not allow
  anonymous access. If you relied on the two chained calls to open the dashboard, it now answers 404:
  register an `IFlowAccessFilter` instead.
- `NetApiFlow`: the error message of a failed step is now sanitized, and then truncated to 300
  characters, before it is written on the `Activity`, so it reaches OpenTelemetry (OTLP) clean. It used
  to be exported as thrown, with no sanitization and no length limit, while the dashboard showed a
  version that truncated first and sanitized after, so a secret cut by the limit could leave a piece
  behind. The key is matched by containing a sensitive word, and the sanitizer now covers the forms it
  missed: an `Authorization` value of any length (`Bearer`, `Basic`, `Digest`, an AWS signature, with
  all their parameters), `token: Bearer ...` and a bare `Bearer <token>`, `access_token=`,
  `client_secret=`, `DB_PASSWORD=`, `api_key=` and `apikey=`, `Pwd=` and `passwd=` pairs, quoted values
  (also with an escaped quote inside), a key in brackets such as `config[password]`, `Cookie:` and
  `Set-Cookie:` headers, the Azure keys `AccountKey`, `SharedAccessKey` and `SharedAccessSignature`,
  `sig=` in a signed URL, the keys `passphrase` and `private_key`, a bare JWT, and the password in a URL
  (`scheme://user:password@host`). A secret in a quoted JSON string leaves valid JSON,
  `{"password":"[redacted]"}`, where it used to leave `{"password=[redacted]}`. A harmless message such
  as `Unexpected token: '}'` now loses its value too, because of how the key is matched. The sanitizer
  is a filter for known shapes and does not promise that no secret survives. The README says so, and
  lists what it does not touch: `Basic <base64>` without `Authorization`, `credentials: ...`, a cookie
  in `name=value` form, an unquoted value with a space or a `;` (it is cut there, as in a connection
  string), a JSON value that is not a string, and a URL password with an unencoded `@`.
- `NetApiFlow.Dashboard` and `NetApiFlow.Mcp`: both now refuse a request whose `Host` or `Origin` is
  not their own, with a 403 that says what to change. They used to answer any page on the web, so
  with the dashboard or the MCP endpoint open, which is the default in Development, a page under an
  attacker's control could use DNS rebinding to read your traces, delete all of them with
  `DELETE /flow/api/traces` and call the MCP tools. In Development the `Host` must now be
  `localhost`, `127.0.0.1`, `[::1]` or a name you declare in `AllowedHosts` (a `*` does not count),
  so opening the dashboard by a LAN address, `host.docker.internal` or a WSL address needs that
  declaration. In every environment an `Origin` must match the `Host` the application sees, and the
  scheme is not compared. Behind a reverse proxy that rewrites the `Host`, keep the original `Host`
  or call `UseForwardedHeaders` with `XForwardedHost`, otherwise a `DELETE` from the browser gets 403.
- `NetApiFlow.Dashboard` and `NetApiFlow.Mcp`: every response now carries `X-Content-Type-Options:
  nosniff`, `Referrer-Policy: no-referrer`, `X-Frame-Options: DENY` and `Content-Security-Policy:
  frame-ancestors 'none'`, the 403 and 404 of the access check included. Before, nothing was sent, so
  any page could show the dashboard in a frame and place its delete button under a click. The
  dashboard can no longer be embedded in a frame of another page. The dashboard page also carries a
  full policy with `script-src 'self'` and no `'unsafe-inline'`. Its `style-src` allows inline styles,
  because Angular adds the styles of each component at run time. To keep `script-src` strict the
  dashboard build no longer inlines its critical CSS, so the page loads one stylesheet file instead,
  and `index.html` went from about 14 KB to under 1 KB. If your middleware sets a
  `Content-Security-Policy` on the dashboard or MCP routes, the one of the package replaces it.
- `NetApiFlow.Dashboard`: `POST /flow/api/deploys` now reads and validates its body after the access
  check. Before, a body that failed to bind (`{}`, broken JSON, or a content type that is not JSON)
  was answered with 400 or 415 before the check ran, so a caller without access learned that the
  route exists and what it expects, instead of the 404 or 403 every other route gives, and the
  README said every dashboard route answers 404 by default. A caller without access now gets the
  404 or the 403 whatever the body is. With access, a bad body is still a 400 and a wrong content
  type a 415. The other routes only take optional query values, and a malformed one was already
  answered by the check first.

## [0.5.3] - 2026-11-20

### Fixed

- `NetApiFlow`: a failure of the trace store no longer stops your application. When the store threw
  while the retention service applied the retention policy, for example with PostgreSQL unreachable,
  the exception left the background service on its next five-minute tick, and the host's default for
  a failed background service (`StopHost`) ended the process. The service now logs a warning and
  tries again at the next interval. The writer that saves traces had the same flaw with a
  cancellation the store threw on its own outside a shutdown, such as a command timeout: it now
  counts a failed save and goes on with the next trace.

## [0.5.2] - 2026-11-20

### Fixed

- `NetApiFlow.Dashboard`: the routes the dashboard maps itself (`/flow/api/*`, its static route and
  the live stream) no longer show up in the app's OpenAPI document. An app that published the
  document listed 14 dashboard paths, which in Production answer 404 unless the dashboard is
  authorized, so an SDK generated from it got endpoints that do not exist.
- `NetApiFlow.Mcp`: the MCP endpoint is now marked as excluded from the document too. It was not
  listed with the MCP SDK this package ships against, and the mark keeps it out if a newer SDK
  exposes it to the API explorer.

## [0.5.1] - 2026-11-20

### Fixed

- `NetApiFlow.EntityFrameworkCore`: the package asked for EF Core 9 even on `net8.0`, so an app on
  EF Core 8 with an EF 8 provider failed with a `TypeLoadException` as soon as the package was
  installed. It now asks for EF Core 8.0.10, the first version of the 8 line without a known
  vulnerability, and works with EF Core 8, 9 and 10.

## [0.5.0] - 2026-11-19

### Added

- `NetApiFlow.Dashboard`: the dashboard now reaches the same depth on a narrow screen as it does
  on desktop, across all six screens (Flow, History, Components, Runner, Architecture, Insights).
  Nothing that used to require a wide window is hidden or unreachable on a phone anymore: the
  History trace ID and its copy action, the graph legend, the metric cards, and the endpoint
  runner's form all stay fully usable. The graph itself gains a proper height floor and automatic
  top-to-bottom orientation on a tall, narrow canvas, with the same automatic orientation now also
  applying to the Architecture screen's graph. The same depth now holds on a short desktop window:
  the graph legend shrinks to icons on a low canvas, the `/components` table scrolls inside its own
  card, the metric cards show at most three digits of duration, and the Runner form fits in a
  single scroll.
- `NetApiFlow.Testing`: new package, published for the first time in this release. It adds
  assertions over the flow a request actually took, for integration tests, such as how many
  database calls an endpoint makes. It pulls in no assertion library.
- `NetApiFlow`: SQL Server commands issued outside EF Core (Dapper, a plain `SqlCommand`) become
  database spans through `ExternalActivitySource.SqlClient`. The application's own
  `Microsoft.Data.SqlClient` has to be `6.0` or newer, and installing
  `NetApiFlow.Storage.SqlServer` does not raise it (its floor stays `5.2.2`). An app on an older
  driver has to update its own SqlClient to see these spans.
- `NetApiFlow.Dashboard`: the Runner shows the time left on a pasted JWT in the Authorize panel,
  marks the routes that require authentication, and retries the OpenAPI document with the
  remembered bearer token when the first request returns 401. The Runner URL is now resolved
  against the host's `PathBase` through `GET /config`, which closes the limitation documented in
  0.3.2.
- `NetApiFlow`, `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer`: a route recorded
  with a routing constraint (`/api/orders/{id:int}`) and the same route listed from an OpenAPI
  document without one (`/api/orders/{id}`) are now recognized as the same route by the
  architecture map and the blueprint lookup. Both already matched correctly once a parameter's
  presence or absence lined up; the mismatch only showed up for a constrained parameter.

### Changed

- `NetApiFlow`: the native external sources (`HttpClient`, `Npgsql` and `SqlClient`) are on by
  default in the Development environment, so an upgraded app shows new spans without any
  configuration change. Set `ExternalSources = ExternalActivitySource.None` to turn them off. A
  value stated explicitly, in code or in configuration, still wins over the default.
- `ITraceStore.GetArchitectureMapAsync` and `GetLastSuccessfulAsync` take `routeKey`, not
  `routeTemplate`: the value is compared ignoring a route parameter's constraint, not by exact
  string equality anymore. The two official storage packages already do this. A custom
  `ITraceStore` implementation needs the same comparison rule for these two methods specifically;
  every other method keeps comparing the recorded route template as-is.

### Fixed

- `NetApiFlow.Storage.SqlServer`: the HTTP method is compared without regard to letter case,
  whatever the database collation.
- `NetApiFlow.Dashboard`: the in-flight request counter updates again after a failed live traces
  call.
- `NetApiFlow.Dashboard`: a warning appears when none of the OpenAPI document's authorization
  alternatives applies.
- `NetApiFlow.Dashboard`: the Runner route list keeps three rows visible in a short window.
- `NetApiFlow`: with `ExternalActivitySource.Npgsql` on, a SQL command issued inside an action, a
  service, a repository or any other NetApiFlow step (Dapper, a plain `NpgsqlCommand`) produced no
  span. Only commands issued outside every step were recorded, which in an MVC action means none.
  They are now recorded as children of the step that issued them, and EF Core commands are still
  recorded once.
- `NetApiFlow`: `LogCorrelation.Enabled` and `CapturePrePipelineSteps` set only in the `NetApiFlow`
  section of the configuration changed the option's value but did not turn the feature on. They
  now do, the same as when set in the lambda passed to `AddNetApiFlow`. Left off, both cost
  nothing per request.
- All packages: the nuget.org page and the Visual Studio package manager showed the SDK's
  placeholder description ("Package Description") and no tags. Every package now has a one-line
  description, tags and a project URL, and `dotnet pack` fails when one is missing.

## [0.4.4] - 2026-11-18

### Fixed

- `NetApiFlow.Dashboard`: on a short browser window, such as the content height a real 1080p
  monitor leaves after its taskbar and the browser's own tabs/address bar, the replay bar's play
  button could be clipped out of the graph card and become unclickable. The replay bar no longer
  shares the graph card's clipped area, so it always keeps its own space and stays fully visible
  and clickable regardless of viewport height.

## [0.4.3] - 2026-11-18

### Fixed

- `NetApiFlow`: `AddNetApiFlow()` on its own reported six Native AOT and trimming warnings
  (`IL2026`/`IL3050`), from the reflection-based `ConfigurationBinder` calls that read
  `NetApiFlowOptions` from the `NetApiFlow` configuration section. Every Native AOT host got them,
  whether or not it used a configuration file. The core now builds with
  `EnableConfigurationBindingGenerator`, so that binding is generated at compile time: a host
  calling only `AddNetApiFlow()` and `NetApiFlow.Step(...)` publishes with zero warnings. The
  values read, and the configuration keys they come from, are unchanged.
- `NetApiFlow`: a disposed `FlowAuthorizationFilterListener` could still open a step, and a
  disposed `HttpClientActivityTagBackfill` could still write a tag. Disposing a
  `DiagnosticListener` subscription does not synchronously stop delivery, so an event already in
  flight reached the observer after `Dispose()` returned. A step opened that late was never closed
  by anything. Both now ignore events once disposed.

### Documentation

- README.md/README.pt-BR.md and the `[RequiresDynamicCode]` messages on
  `AddFlowTracked`/`DecorateFlowTracked` no longer present the `NetApiFlow.EntityFrameworkCore`
  interceptor as a Native AOT safe alternative. `NetApiFlow.Step(...)` is, and is now proven by a
  check in the repository. Any path through EF Core inherits EF Core's own documented Native AOT
  limitation, which NetApiFlow cannot remove.

## [0.4.2] - 2026-11-17

### Fixed

- `NetApiFlow.MediatR`: a host resolving `MediatR` 12.5.0 or newer threw
  `System.MissingMethodException` inside `FlowTrackingBehavior.Handle` on the first request through
  the pipeline. `MediatR` 12.5.0 added an optional `CancellationToken` parameter to
  `RequestHandlerDelegate<TResponse>`, which compiles against either version but changes the method
  the compiled assembly looks for at run time. The package now builds against `12.5.0` and passes
  the request's `CancellationToken` to the next delegate explicitly, so the token also reaches the
  rest of the pipeline instead of being dropped.

`MediatR` stays on `12.5.0`, the last Apache-2.0 release. From `13.0.0` it is dual-licensed under
RPL-1.5 plus a commercial license, which does not fit the MIT-compatible rule this project applies
to every dependency.

## [0.4.1] - 2026-11-16

### Fixed

- `NetApiFlow`: `FlowStep.MarkError` no longer writes to the caught exception's own `Data`
  dictionary to track which step first claimed its origin. A non-string key there could surprise
  application or logging code that enumerates `Data`; the tracking now lives in a
  `ConditionalWeakTable` outside the exception itself.
- `NetApiFlow.Dashboard`: a `net8.0` host no longer risks `Microsoft.Extensions.FileProviders.Embedded`
  resolving to a `10.x` assembly it did not ask for. The dependency is now pinned per target
  framework (`8.0.34` for `net8.0`, `10.0.0` for `net10.0`), with package pruning explicitly
  disabled for the `net8.0` group so the package's build-time manifest generation still runs.
- `AddFlowTracked`/`DecorateFlowTracked` are now annotated `[RequiresDynamicCode]` (and
  `DecorateFlowTracked` also `[RequiresUnreferencedCode]`), so a Native AOT build reports the
  incompatibility at build time instead of failing at startup with no warning.
- README.md/README.pt-BR.md: the manual marking and trace-assertion snippets
  (`NetApiFlow.Step(...)`, `NetApiFlow.GetRecentTrace(...)`) did not compile when copied into code
  with no namespace declared, for example a minimal API's top-level `Program.cs`, because of the
  name collision between the `NetApiFlow` namespace and the `NetApiFlow` class. Both snippets now
  add `using static NetApiFlow.NetApiFlow;` and call the member unqualified.

### Known limitation

- `GetRecentTrace(IServiceProvider, string)`'s XML doc now states explicitly that it is meant for
  integration tests built on `WebApplicationFactory`, not for use inside the normal request
  pipeline.
- The live trace view (`GET /traces/live`, the "Live" tab) reads the in-memory recorder of
  whichever replica answered the call; behind a load balancer without sticky sessions, each
  request can land on a different replica. Documented in the README; persisted history (with a
  storage package configured) does not have this problem.
- `net8.0` left Microsoft's official support window on 10 November 2026. NetApiFlow still ships an
  asset for it for now, because the next LTS (`net12.0`) is not expected until November 2027; when
  to stop shipping `net8.0` is still an open question.

## [0.4.0] - 2026-11-16

### Added

- `NetApiFlow.Dashboard`: "Try an endpoint" reads the host's OpenAPI `securitySchemes` and shows
  an "Authorize" section above the request form. Paste a value for each declared scheme (Bearer,
  API key, or a pasted access token for OAuth2/OpenID Connect); the right header or query
  parameter is applied automatically to every request whose route requires it, a manually added
  header with the same name still wins, and the value lives only in `sessionStorage` for the
  current browser tab.

## [0.3.2] - 2026-11-15

### Added

- `NetApiFlow.Dashboard`: "Try an endpoint" now has an optional custom headers section (key/value
  pairs), for testing an endpoint that requires `Authorization` or any other header.

### Fixed

- `NetApiFlow.Dashboard`: `localStorage` access in the theme and language services no longer
  throws and blocks app startup in a private-browsing context, a storage-quota failure, or an
  iframe with storage blocked. Both services fall back to their default (system theme, pt-BR)
  instead.
- `NetApiFlow.Dashboard`: an unmatched URL (a typo, a stale bookmark, a removed route) now falls
  back to the flow page instead of leaving the router outlet blank.
- `NetApiFlow.Dashboard`: a transient network failure no longer leaves the metrics and recent-
  executions error state stuck for the rest of the session. The root cause ran deeper than the
  visible symptom: an unhandled error inside a `switchMap` chain silently killed the whole
  subscription, so auto-refresh stopped firing entirely after one failure, not just the message.
- `NetApiFlow.Dashboard`: a live graph node now responds to the Space key (same as Enter) and
  exposes `aria-pressed` for the selected node.
- `NetApiFlow.Dashboard`: the sidebar navigation is now wrapped in a `<nav>` landmark with
  `aria-current` marking the active route.
- `NetApiFlow.Dashboard`: the SSE connection chip now announces a state change via
  `aria-live="polite"`.
- `NetApiFlow.Dashboard`: replaying a trace at 4x speed no longer collapses the minimum visual
  delay between steps to an imperceptible value; a real multi-second gap between spans is now
  capped instead of freezing playback for its full duration.
- `NetApiFlow.Dashboard`: the live in-progress trace list now shows a translated status instead of
  the literal `"Running"` string regardless of the selected language.
- `NetApiFlow.Dashboard`: a translation whose text repeats the same placeholder more than once now
  has every occurrence replaced, not just the first.
- `NetApiFlow.Dashboard`: "Try an endpoint" now validates every path parameter has a value before
  sending the request, instead of silently turning an empty one into a broken URL segment.
- `NetApiFlow.Dashboard`: the embedded Angular build no longer exceeds its initial bundle budget
  (reduced from 805.71 kB to 528.23 kB via route-level lazy loading) and drops the deprecated
  `provideNoopAnimations()` provider.

### Known limitation

- `NetApiFlow.Dashboard`: "Try an endpoint" still targets the application's root path, not the
  dashboard's own mount path, so a host running behind a reverse proxy's `PathBase` sees requests
  resolved against the dashboard's `<base href>` (`PathBase` + the dashboard's own mount path)
  rather than `PathBase` alone. Fixing this precisely needs a new `GET /config` field separating
  the two, deferred to a future minor release.

## [0.3.1] - 2026-11-15

### Fixed

- `NetApiFlow`: a route template is now recorded and queried in one consistent shape (a leading
  slash, never a trailing one), regardless of whether the route was declared as a Controller
  attribute route or a Minimal API group. Previously, Controller-style routes were recorded
  without a leading slash, so the architecture map, `GET /blueprint`, and the `/traces`/
  `/architecture` route filters never matched their executions. Existing rows in
  `NetApiFlow.Storage.PostgreSql` and `NetApiFlow.Storage.SqlServer` are normalized in place the
  next time each store starts.
- `NetApiFlow.Dashboard`: "Try an endpoint" no longer ships a fixed "Scenarios" tab with sample
  routes that don't exist on the host's own API.
- `NetApiFlow.Dashboard`: metrics, the in-progress trace list, and the live graph no longer
  trigger a fresh HTTP request for every single SSE event during a burst of traces; requests are
  now coalesced.
- `NetApiFlow.Dashboard`: `/flow?trace=<id>` with an expired or invalid trace id now shows an
  explicit "trace not found" state instead of staying on "Loading" forever.
- `NetApiFlow.Dashboard`: replaying a trace no longer marks a step the replay hasn't reached yet
  as "not executed"; it now shows "waiting" until the replay actually reveals it.
- `NetApiFlow.Dashboard`: a live trace now uses `GET /blueprint` to mark a branch the blueprint
  predicted but the trace skipped as "not executed", instead of only working during replay.
- `NetApiFlow.Dashboard`: the live graph's legend no longer lists "Cancelled"/"Timeout", states
  that only apply to a whole trace, never to an individual node.
- `NetApiFlow.Dashboard`: a manual zoom or pan on the live graph is no longer undone by the next
  live update.
- `NetApiFlow.Dashboard`: an in-flight request superseded by a newer one (history, insights,
  architecture map, node/span selection) no longer lets its stale response overwrite the newer
  result.
- `NetApiFlow.Dashboard`: replay is disabled while a trace is still `Running`, and no longer
  resets its current step on every SSE event for the same trace.
- `NetApiFlow.Dashboard`: the exported architecture map SVG is now self-contained (resolved
  colors and embedded state icons), so it renders correctly outside the dashboard.
- `NetApiFlow.Dashboard`: the "Flow" sidebar item is only marked active on the root route, not on
  every route under it.
- `NetApiFlow.Dashboard`: `GET /config` is now fetched once and shared across every consumer,
  with a sane fallback and error handling when the call fails.
- `NetApiFlow.Dashboard`: the dead-route warning now adds a caveat when tail sampling is enabled,
  since sampling can explain the absence of traces as well as a genuinely unused route.
- `NetApiFlow.Dashboard`: the standalone `/runner` page no longer stretches its form edge to edge
  on wide viewports.
- `NetApiFlow.Dashboard`: the live graph's `viewBox` no longer grows without bound when the
  canvas is short (for example, while the replay bar is open), and caps how much of the canvas an
  overlay (the state legend) can reserve.
- `NetApiFlow.Dashboard`: the "Send request" button no longer shrinks below a readable height in
  a narrow flex layout.

## [0.3.0] - 2026-11-14

### Fixed

- `NetApiFlow`: a request that never matches a route (MVC Controllers or Minimal API) no longer
  persists the resolved request path. Every unmatched request now records the route template as
  `(unmatched)` instead, closing a gap where a path segment (an id, an email, a token sitting in
  the URL) could reach a trace before the route was known (ADR-0007). `(unmatched)` is recorded
  for any request without a matched route, not only 404s. A request that fails after matching a
  route (authorization, a thrown exception) still keeps the real route template.
- `NetApiFlow.EntityFrameworkCore`: attaching `FlowDbCommandInterceptor` more than once to the
  same `DbContext` type, for example once via `AddDbContext` and once via `AddDbContextFactory`,
  no longer leaves a phantom `Database` span stuck in `Running`. Only the attachment that reaches
  a command first opens its span; every other attachment reuses it instead of opening a second
  one.
- `NetApiFlow.Dashboard`: `/flow` no longer redirects to `/flow/flow`.
- `NetApiFlow.Dashboard`: the action panel's route list no longer grows past its column on wide
  screens (`>= 1600px` layout) when the OpenAPI document behind "Try an endpoint" lists a real
  number of routes. The list used to have no height limit of its own, so it pushed the flow graph
  out of view.

### Added

- `NetApiFlow`: `NetApiFlowOptions.OpenApiDocumentPath` (default `/openapi/v1.json`), so "Try an
  endpoint" can read an OpenAPI document served at a different path, such as the one Swashbuckle
  serves at `/swagger/v1/swagger.json`.
- `NetApiFlow`: `FlowStatus` gains `Cancelled` (the client disconnected before the request
  finished) and `Timeout` (an internal cancellation fired while the client was still connected),
  distinguishing the two instead of recording both as `Error` (ADR-0020). `Timeout` still counts
  toward `ErrorCount` and is always persisted under tail sampling, same as `Error`; `Cancelled`
  counts toward neither, since a client giving up is not a sign of a server-side problem.
  `NetApiFlow.Dashboard` shows the two with their own icon, color and filter option on `/history`.
- `NetApiFlow`: `IDeployAnnotationStore` and `DeployAnnotation`, a sibling of `ITraceStore` for
  marking a deploy on the `/history` timeline, shared across everyone who opens the dashboard.
  `NetApiFlow.Dashboard` exposes `POST`/`GET /flow/api/deploys`; the timestamp is always assigned
  by the server. `NetApiFlow.Storage.PostgreSql` and `NetApiFlow.Storage.SqlServer` persist
  annotations the same way they already persist traces.

## [0.2.0] - 2026-11-12

### Fixed

- `NetApiFlow`: tags attached with `FlowStep.Tag(key, value)` now reach `FlowSpan.Tags`. The
  public API existed since `0.1.0` and wrote to the underlying `Activity`, but nothing ever copied
  those values back into the span, so they never reached the REST API, the storage packages or
  `NetApiFlow.Mcp`. The copy happens when the span completes, so a tag added at any point in the
  step's life is picked up; every `netapiflow.`-prefixed name is excluded, since those already are
  first-class `FlowSpan` properties. Two new limits bound it, matching the rest of the product:
  `Limits.MaxTagsPerSpan` (default 20, extra tags discarded and counted by a new
  `netapiflow.tags.dropped` counter) and `Limits.MaxTagValueLength` (default 4000, longer values
  truncated, never dropped). Side effect of the same gap: `CaptureSqlText = true` with
  `NetApiFlow.EntityFrameworkCore` records the SQL text on the span again.
- `NetApiFlow.Dashboard`: semantic text (HTTP verb badges, status chips, error/warning banners,
  graph node state labels) sitting directly on its own tinted background now uses a dedicated
  `-on-tint` color token instead of the flat-surface base color, fixing six low-contrast pairs
  found by Impeccable (ADR-0014).
- `NetApiFlow.Dashboard`: interface text below the 11px floor (version label, graph sub-labels,
  input placeholders) raised to 11px or given a readable `::placeholder` color.
- `NetApiFlow.Dashboard`: card titles and body text now follow the dashboard's type scale (Inter
  14/20 for card titles, 13/20 for body/list items) instead of inheriting the page-title scale.
- `NetApiFlow.Dashboard`: the error box in the span details panel no longer reads as a card nested
  inside the details panel card.
- `NetApiFlow.Dashboard`: "Try an endpoint" moved from a button floating in the graph panel to the
  topbar, matching the `/flow` workspace guide.

### Added

- `NetApiFlow.Dashboard`: a "Scenarios" tab in the action panel, next to the existing "Custom"
  form, with four one-click requests (Success, Slow, Error, Sequential (N+1)) aimed at the bundled
  sample APIs, plus an artificial delay selector (none, 250 ms, 1000 ms, 3000 ms) applied to the
  scenario before it is dispatched. The delay travels as an `X-NetApiFlow-Demo-Delay-Ms` request
  header, honored by a `DemoDelayMiddleware` that lives in `samples/` only: it is never part of
  any published package, and the core never delays a request (D-106).
- `NetApiFlow.Dashboard`: live controls on the flow graph. Zoom and pan are now driven by visible
  buttons (zoom in, zoom out, fit to screen, plus the current percentage) instead of wheel and
  drag alone, a fixed legend lists the six node states with their icon and label, the metrics
  strip gained a p95 latency card with a sparkline over the last 50 executions, and a
  pause/resume toggle stops the graph from repainting while a trace is still running, replaying
  every buffered event in order when resumed.
- `NetApiFlow`: `NetApiFlow.GetRecentTrace(services, traceId)`, reading a trace that finished
  recently straight from the in-memory buffer the dashboard's `GET /traces/{traceId}` already
  uses, never falling back to `ITraceStore`. Built for an integration test that just awaited its
  own HTTP call: read `X-NetApiFlow-TraceId` off the response, call this, assert on `FlowSpan`s
  with plain LINQ and whatever assertion library the test project already uses. Returns `null`
  when the trace already aged out of the buffer or NetApiFlow was never registered.
- `NetApiFlow`: `NetApiFlowOptions.CapturePrePipelineSteps` (opt-in, default `false`), recording
  what runs before the controller or handler on MVC Controller routes: one `Service` span per
  Authorization filter (`AuthorizationFilters`, named after the filter type) and one around the
  Resource filter stage (`ResourceFilters`, named after the action), the latter being the parent
  of the `Controller` span already recorded. Disabled, nothing changes for anyone who did not
  turn it on. Minimal API routes have no MVC filter stage and are unaffected (ADR-0019).
- `NetApiFlow.Dashboard`: comparing two executions side by side. `/history` lets you select
  exactly two rows and open `/diff?a=<traceIdA>&b=<traceIdB>`, which matches the spans of both
  executions by `(Component, Operation)`, never by span id. A key repeated inside one execution
  (an N+1 loop) is summed into a single row instead of listed many times, and a key missing from
  one side always shows as "not executed" there, with its icon and label, never as a matched step
  with zero duration. Selecting two executions of different routes is a visible warning, not a
  block.
- `NetApiFlow.Dashboard`: exporting and importing a trace as JSON. "Download trace (.json)"
  serializes the trace already loaded on `/flow`, and "Import trace (.json)" reads a file back
  into the same graph, waterfall, metric cards and event feed. Both run entirely in the browser,
  with no HTTP call in either direction, so a trace recorded on one machine can be read on another
  that never saw the API or its database. An imported trace is marked with a permanent badge, is
  never persisted, and never reaches `/history`, `/insights`, `/metrics` or `/architecture`.
  Clicking one of its spans builds the ancestors and children locally, without median duration or
  delta: the receiving instance has no history for a trace it never recorded.
- `NetApiFlow`: `ExternalActivitySource.Npgsql`, ingesting the SQL command `Activity` the Npgsql
  driver already emits as a `Database` span (ADR-0018). Opt-in, `None` still the default. When
  `NetApiFlow.EntityFrameworkCore` is also in use, the driver's activity is dropped instead of
  producing a second span for the same command. Only the command type and the main table reach the
  span; the full SQL text still requires `CaptureSqlText`, and the connection string, database user
  and peer address the driver reports are never copied.
- `NetApiFlow`: log and exception correlation per step, via a second `ILoggerProvider` registered
  alongside the host's own providers (`NetApiFlowOptions.LogCorrelation`, ADR-0017). Disabled by
  default; enabled, every `ILogger` call at or above `MinLevel` (default `Warning`) made while a
  `FlowStep` is active is recorded on that span's new `Logs` field, sanitized by the same
  `ErrorMessageSanitizer` already used for `FlowStep.MarkError`. Bounded by
  `LimitsOptions.MaxLogEntriesPerSpan` (default 20), extra entries discarded and counted (new
  `netapiflow.logs.dropped` counter). `NetApiFlow.Dashboard`'s span details panel shows a new
  "Logs" section; `NetApiFlow.Mcp`'s `get_trace` returns the field with no extra wiring needed.
  `NetApiFlow.Storage.PostgreSql` and `NetApiFlow.Storage.SqlServer` persist the field in a new
  `logs` column on the spans table, same `jsonb`/`nvarchar(max)` treatment already used for `tags`.
- `NetApiFlow.Dashboard`: a new "Architecture map" page (`/architecture`, D-83), the static call
  graph of a single route built from every execution recorded within a chosen time window, not
  just the last one. `ITraceStore.GetArchitectureMapAsync` and `ArchitectureMap` (nodes by
  `(Component, Operation)`, edges by observed parent-child relationship), implemented by the
  in-memory store and both storage packages, exposed via `GET /architecture`. The occurrence
  percentage of a step below 100% is embedded in its label (e.g. `TryGetAsync (14%)`), computed by
  the frontend from `executionCount`/`totalExecutions`, same treatment as `/metrics`'s `errorRate`.
  Reuses the existing SVG graph renderer unmodified; exports the graph as Mermaid or SVG, both
  generated client-side from the data already loaded.
- `NetApiFlow`: tail-based sampling of persisted traces (`NetApiFlowOptions.TailSampling`, D-82).
  Disabled by default. Enabled, a trace with an error or a duration at or above `SlowThreshold`
  is always persisted, and any other trace is kept with probability `SuccessSampleRate` (default
  `0.1`). The decision is made in `PersistenceWriter`, before a trace reaches `ITraceStore`; the
  live view (`GET /traces/live`, SSE) is unaffected. `GET /config` exposes the current state so
  `/history` shows a banner when tail sampling is on. New `netapiflow.traces.sampled_out` counter.
- `NetApiFlow.OpenTelemetry`: a new optional package exporting NetApiFlow traces to any
  OTLP-compatible backend (Jaeger, Tempo, Aspire Dashboard, Honeycomb, a collector), via
  `AddNetApiFlowOtlpExport()`. Points the OpenTelemetry SDK at the existing `"NetApiFlow"`
  `ActivitySource` (ADR-0002), no custom serialization. `IncludeHttpClientSource` (default
  `false`) optionally observes the native `"System.Net.Http"` source, which is not sanitized by
  NetApiFlow's own URL sanitizer (ADR-0016, R-16). Published alongside the other seven packages
  on the same tag from this release onward.
- `NetApiFlow`: `ITraceStore.GetRouteStatsAsync` and `RouteStat`, aggregated statistics per HTTP
  method/route template (D-81), implemented by the in-memory store and both storage packages.
- `NetApiFlow.Dashboard`: `GET /metrics/routes` and a new "Insights" page (`/insights`), an
  aggregated view of every traceable route: slowest routes, top errors, and dead routes (routes
  the host API exposes but that never ran in the chosen time window).
- `NetApiFlow.Mcp`: a new optional package embedding a read-only MCP (Model Context Protocol)
  server over the existing `ITraceStore`, so an AI agent can list recent traces, get a trace by
  id, and read per-component statistics without any REST client code. Same Development-only gate
  as the dashboard (`IFlowAccessFilter`, ADR-0015); no write tool exists (ADR-0013). Published
  alongside the other six packages on the same tag from this release onward.
- `NetApiFlow`: outbound `HttpClient` calls can now be ingested as `Http` spans, opt-in via
  `NetApiFlowOptions.ExternalSources = ExternalActivitySource.HttpClient` (ADR-0012). The outbound
  URL is always reduced to `scheme://host[:port]/path`; query string and fragment are never
  recorded.
- `NetApiFlow.Dashboard`: the flow graph flags a suspected N+1 query pattern, a badge on every
  `Database` step whose component and operation repeat three or more times anywhere in the trace
  (not just under the same parent, since a classic N+1 loop puts each query under a different
  instance of the looped step). The span details panel shows the group's size and a shortcut to
  the first occurrence.
- Impeccable (ADR-0014) adopted as a dev-only visual quality guard: installed skill and hook for
  Claude Code sessions, `DESIGN.md` now generated from `docs/brand/tokens.md`, and a warn-only CI
  job runs the detector against a live sample on every PR that touches
  `NetApiFlow.Dashboard/ClientApp`.
- `NetApiFlow.Dashboard`: a finished trace now shows how much of its total duration isn't covered
  by any recorded step, as the union of every step's `[startedAt, endedAt)` interval rather than a
  naive sum of durations, so a nested step or two parallel `Task.WhenAll` branches are never
  counted twice (D-78).

## [0.1.1] - 2026-11-03

### Fixed

- `NetApiFlow.Dashboard`'s embedded Angular bundle rebuilt against a patched `@angular/build`,
  resolving a high-severity `vite`/`launch-editor` advisory (arbitrary command execution via a
  crafted editor CLI flag) that shipped in the `0.1.0` build tooling. No application behavior
  changed; the fix only updates the Angular framework packages compiled into the dashboard UI.

## [0.1.0] - 2026-10-22

### Added

- Core instrumentation (`NetApiFlow`): middleware that opens one trace per request, `NetApiFlow.Step(...)`
  for manually marked steps, route include/exclude glob matching, in-memory trace store with
  retention, bounded queues and discard counters so the instrumentation never blocks or crashes the
  host application.
- Marking forms beyond manual steps: `AddFlowTracked`/`DecorateFlowTracked` (proxy-based automatic
  tracking), `NetApiFlow.MediatR` (pipeline behavior) and `NetApiFlow.EntityFrameworkCore`
  (`DbCommand` interceptor).
- `NetApiFlow.Dashboard`: eleven-route REST API plus a live SSE stream (`GET /flow/api/stream`),
  the Angular 22 dashboard UI (live flow graph, replay, history, per-component metrics, an
  OpenAPI-driven request runner), embedded in the NuGet package itself — installing it is enough,
  no separate frontend build or deploy step.
- Dashboard access control: every route 404s outside `IHostEnvironment.IsDevelopment()` unless
  `RequireAuthorization` or a custom `IDashboardAuthorizationFilter` is configured.
- Persistent storage packages, `NetApiFlow.Storage.PostgreSql` and `NetApiFlow.Storage.SqlServer`,
  both implementing `ITraceStore` over raw ADO.NET with automatic schema creation and a
  `schema.sql` for manual migrations.
- Sample applications (`samples/SampleApi.Controllers`, `samples/SampleApi.MinimalMediatR`)
  demonstrating the controller-based and minimal-API/MediatR integration paths, with the dashboard
  mounted.
- `tests/NetApiFlow.Benchmarks`: BenchmarkDotNet suite measuring instrumentation overhead with
  tracing enabled, disabled and absent.
- `README.md`, `README.pt-BR.md` and `docs/architecture.md`.
- Dashboard UI language selector (pt-BR by default, English secondary), switching live without a
  reload.
- Manual light/dark theme toggle, alongside the automatic `prefers-color-scheme` detection that
  already existed.
- Column sorting in the trace history list (status, method, route, started at, duration), applied
  server-side across all three `ITraceStore` implementations so the order holds across pages.

### Fixed

- Metric cards and the recent-executions list on `/flow` now update live as new traces complete,
  instead of only on the page's initial load.
- The package version shown in the dashboard sidebar and the "About" dialog now always comes from
  `GET /config`, matching the installed package; it previously came from a constant baked in at
  Angular build time, which could drift out of sync with a rebuild outside the full MSBuild
  pipeline.
