# Repository scripts

Run the unit tests of the scripts with `node --test scripts/*.test.mjs`. Node only, no dependency.

## The real-package job

`.github/workflows/real-package.yml` is the job that uses NetApiFlow the way a person who just found it
does. `ci.yml` and `release.yml` both call it, and the release waits for it. It packs the packages
with `-p:Version=<base>-ci.<run number>` into a folder outside the repository, makes a new
`dotnet new webapi` app, pastes the README code into it, builds it, runs it, and walks an HTTP script.

- `build-user-app.mjs` reads the blocks the README marks on the opening line of the fence (`csharp
  quickstart:program`, `csharp quickstart:registrations`, `csharp mcp:usings`, `csharp mcp:registration`, `bash
  quickstart:packages`, `bash mcp:package`) and builds `Program.cs` from them without editing any block. The MCP
  registration block is split on the `var app = builder.Build();` line, because it crosses it. The script fails
  when a marker is gone, so a README edit cannot switch the check off, and when `README.pt-BR.md` shows
  different code from `README.md` (a trailing `// comment` is ignored). What the README leaves to the reader
  comes from `tests/real-package/user-code/`: the `IOrderService` and `IOrderRepository` interfaces with their
  classes, two endpoints (one throws), an MCP server of the user at `/mcp`, and an exception handler that is on
  only with `USER_EXCEPTION_HANDLER=true`. The packages come from the job's feed with an exact version, so a
  version that is not in the feed fails the restore instead of falling back to nuget.org.
- `package-scenarios.mjs` starts the built app in four variants (`Development`, `Production`, and
  `Production` with `EmitTraceIdHeader` with and without an exception handler) and runs the scenarios
  that apply to each. `--list` prints them. `--base-url <url> --variant <name> --repeat <n>` runs one
  variant against an app that is already standing, which is how to check that a scenario is stable.
  A new scenario goes in the `SCENARIOS` list, with the promise it comes from in its title.
- `verify-live-panel.mjs` opens the panel of the built app in a headless Chrome and reads the nodes it
  draws. `tests/real-package/user-code/LiveProbeEndpoints.cs` gives it an endpoint that runs one step,
  and then either returns or waits at a gate that the script opens, so a request is held by the gate and
  never by a sleep. It runs three checks: `live-panel:old-trace` (an older trace is not redrawn with the
  steps of a later execution as not executed), `live-panel:running` (a request that is still running
  draws the steps it is expected to run as waiting, with its route known) and `live-panel:ended` (the same
  steps are drawn as not executed once the request ended without them). The panel follows the language of
  the browser, so a node is read as waiting or not executed in English and in Portuguese. Run it by hand
  with `node scripts/verify-live-panel.mjs --dll <app>/bin/Release/net10.0/UserApp.dll`.

## The built demo in a browser

The job `built-demo` of `ci.yml` builds the static demo (`npm run build:demo`) and opens it in a headless
Chrome, the one the runner already has, so no browser is downloaded and the scripts need no dependency.
`verify-built-demo.mjs` serves `dist/demo/browser` with `Cache-Control: no-store`, so the browser cannot show an
old build, opens the trace of **every** `api/traces/<id>` the manifest lists, and the screens `/history`,
`/components`, `/runner`, `/insights` and `/architecture` and the About dialog, and fails on any console error,
any uncaught exception, any response with an error status, any request that never gets an answer and any page
that does not draw what marks it as ready (the graph for a trace, the table, the cards, the form, the routes or
the dialog for a screen). It also opens the last step of one trace of each route, and checks at `1440x900`,
`1600x900` and `390x844` that the legend and the zoom buttons do not cover a step. It prints `0 errors in N of
N` for the traces, for the screens, for the sizes and for the routes, and it also fails when it visited fewer
traces than the manifest lists, so a loop that skips some cannot pass.

`browser-session.mjs` talks to the browser over the Chrome DevTools Protocol with the `WebSocket` of Node. It
looks for `google-chrome`, `chromium` or Edge, or uses `CHROME_PATH`, and passes `--no-sandbox` unless you pass
`--sandbox`. It removes the profile folder it created and never one that you gave with `--profile-directory`.

```bash
cd src/NetApiFlow.Dashboard/ClientApp && npm run build:demo && cd -
node scripts/verify-built-demo.mjs --directory src/NetApiFlow.Dashboard/ClientApp/dist/demo/browser
```

A demo built with another `--base-href`, such as the one of the site, needs the same value in `--base-path`. The
server then answers only below it, like GitHub Pages, and the script stops with both values when they differ. The
default is `/`. In Git Bash on Windows, an argument that starts with `/` is rewritten to a Windows path, so set
`MSYS_NO_PATHCONV=1`:

```bash
MSYS_NO_PATHCONV=1 node scripts/verify-built-demo.mjs --directory <dist/demo/browser> --base-path /netapiflow-site/demo/
```

The demo answers a dashboard call that it has no recording for with a 404 that never leaves the browser, so
it is silent unless the demo says so. It does: `demo-fixture.interceptor.ts` writes
`The demo has no recording for <url>` to the console, which is what the check reads. The `Vitest` spec
`demo-fixture-coverage.spec.ts` covers the manifest itself: every file it cites exists, and each blueprint key
points at the last successful trace of the same method and route that started strictly before it, or, for a key
in `noContent`, there is none.

## The regression guards

`check-regression-guards.mjs` reads `tests/regression-guards/guards.json` (see the `README.md` next to it)
and checks, after one run of the tests, that each guard it lists is still there and passed on every
framework where it ran. Run it by hand after `dotnet test ... --logger "trx;LogFilePrefix=<project>"
--results-directory <folder>` for the projects that the rows name. The prefix makes one file per framework,
`<project>_<framework>_<time>.trx`. The file given to `--expected-trx` lists the runs, one line
`<project> <framework>` each, and the check fails if a `.trx` of one of them is missing:

```bash
node scripts/check-regression-guards.mjs --trx <folder> --expected-trx <runs.txt> --vitest <report.json> --node-test <junit.xml>
```

The Vitest report comes from `npm run test:ci -- --reporters default --reporters json --output-file <report.json>`,
and the report of the scripts from
`node --test --test-reporter=junit --test-reporter-destination=<junit.xml> scripts/*.test.mjs`.

## The comparison with the published package

The second job of `real-package.yml`, `comparison`, runs the same scenarios against two builds of the same
app, `tests/real-package/comparison-app/`: one compiled against the packages of the build (the feed of the
job) and one against the last published version, which `tests/real-package/previous-published-version.txt`
pins and the CI restores from nuget.org. It is how a regression of behavior shows, the kind a test written for
the new code does not see.

- `build-comparison-apps.mjs` copies the app twice outside the repository, adds `NetApiFlow` and
  `NetApiFlow.Dashboard` with an exact version to each, and builds both.
- `compare-with-published.mjs` starts both apps for each variant of configuration (no `PathBase`, with `PathBase`,
  `ExcludePaths`, `IncludePaths`, an exception handler, a status code page, silent logs, Production, and
  Production with the dashboard open), sends the same requests to both, some of them aborted by the client, and
  compares what each one answered and recorded: the status, whether the `X-NetApiFlow-TraceId` header is there,
  and the traces (method, route and status), in the live list while a request is held and in the list after. A
  request is held by a gate of the app (`/__probe/...`), never by a sleep. It clears the traces before each
  scenario, after it waited for a trace of its own to be stored, so a write that is late cannot leak into the
  first one.
- `tests/real-package/expected-differences.json` lists each difference this build is known to have, with the
  scenario, the aspect, the value of each side, the reason and the text of the CHANGELOG entry that announces
  it. **A difference that is not in the list fails. A line of the list that does not appear any more fails
  too**, so the list cannot rot. A line whose CHANGELOG text is not in `[Unreleased]`, or in a release newer than
  the version in `tests/real-package/previous-published-version.txt`, fails as well. A release moves the text under
  its own version, and the text stays announced until the file points to that version.

The `comparison` job also checks the sampling of OpenTelemetry with `tests/real-package/sampling-app/`, built twice the
same way, for `net8.0` and `net10.0`, with the OpenTelemetry packages in one version, as the README asks.
`build-sampling-apps.mjs` builds it, and `verify-sampling.mjs` runs each setup the app knows in its own process, on .NET 8,
on .NET 10 and on the `net10.0` build rolled forward to runtime 11, which the job installs for this. The setups are: no
OpenTelemetry, with and without a log provider; `AddNetApiFlowOtlpExport` alone, with and without a log provider;
`AddNetApiFlowSource` without the ASP.NET Core instrumentation; the same at 10% with no log provider; the instrumentation at
10%; the recipe of the README; a separate tracer provider at 10%; and a raw listener of the server source that answers
`PropagationData`, or `None`. Each run sends 40 requests with no `traceparent`, from a client that sends none on any runtime,
5 with the not-recorded flag, 5 with the recorded flag, 3 to a path of `ExcludePaths` and 3 to a path with no endpoint. The
endpoint calls a raw TCP listener that answers with the `traceparent` it got, so the flag of the call out is read where it
arrives. The app prints, per group, how many requests had their steps, their `SERVER` span and their outbound call
exported, how many steps lost their parent, and how many calls out carried the recorded flag, read as a bit, because runtime
11 also sets the random flag of W3C level 2. `MONTAGES` in the script says what each build must show. The published one is
the control: where the behavior changed, its row expects the old behavior, so the check proves it can see the defect.

The `real-package` job also has a PostgreSQL 16 and a SQL Server 2022 as service containers. The two scripts
below use them, with the app `tests/real-package/database-app/`, built twice like the comparison app: against the
packages of the build and against the last published version. Both builds have to pass the first three scenarios
below, and only this build has to pass the others.

- `build-database-apps.mjs` copies the app twice outside the repository and adds `NetApiFlow`,
  `NetApiFlow.Dashboard`, `NetApiFlow.EntityFrameworkCore` and both storage packages with an exact version. The
  app itself references `Microsoft.Data.SqlClient` 6.1.8, because with the 5.2.2 that
  `NetApiFlow.Storage.SqlServer` brings the README says that no SQL command is recorded.
- `package-database-scenarios.mjs` starts the app for each database with `ExternalSources` and `CaptureSqlText`
  on, and runs eight scenarios. The first three are `several-commands` (three commands in one method record one
  step each, in order, under the controller, with the SQL, and the current activity of the caller does not move),
  `filters` (the list filters by status, and by a route written without the constraint the trace was saved with),
  `restart` (after the host is stopped and started again, the traces and their steps are listed from the
  database). The others are `schema-script` (the script that `GetSchemaScript()` returns is enough with
  `AutoCreateSchema = false`), `duplicate-key` (a save that breaks a unique key has one error origin, the command)
  and, on SQL Server only, `client-aborts-a-command`, `client-aborts-a-save` and
  `minimal-api-client-aborts-a-command` (what the client aborts ends as `Cancelled`). A scenario waits until the
  trace is listed from the database before it filters or stops the host, so a late write cannot make it pass or
  fail by chance. The scenario ids, `database:<kind>:<scenario>`, are the ones a row of
  `tests/regression-guards/guards.json` can name.

To see what the differences are now, for example when you add a scenario, run with `--print`. A difference
without a CHANGELOG entry that can announce it is a regression, not a line for the list.

```bash
node scripts/compare-with-published.mjs --new-dll <new>/ComparisonApp.dll --old-dll <old>/ComparisonApp.dll --print
```

## The matrix of combinations

The third job of `real-package.yml`, `matrix`, opens the dashboard of one app set up in eight ways, the
combinations where defects showed up before. The app is `tests/real-package/matrix-app/`, built once for
`net8.0` and `net10.0` by `build-matrix-app.mjs`. Three environment variables choose the setup:
`MATRIX_ADDRESS`, `MATRIX_ACCESS` and `MATRIX_STORAGE`. The `Program.cs` follows the order of the README, so
what changes between the rows is in plain sight there.

| Row | Address | Access | Storage | .NET |
|---|---|---|---|---|
| 1 | root | no sign in | memory | 10 |
| 2 | `UsePathBase` alone | cookie, with a write policy the user meets | PostgreSQL | 10 |
| 3 | `UsePathBase` alone | no sign in | memory | 8 |
| 4 | `UseRouting` before `UsePathBase` | cookie | SQL Server | 8 |
| 5 | `UsePathBase` before `UseRouting` | cookie, with a write policy the user does not meet | PostgreSQL | 8 |
| 6 | a proxy that cuts the prefix | cookie | SQL Server | 10 |
| 7 | `MapGroup` | no sign in | memory | 10 |
| 8 | root, `Production`, JWT | a write policy the user does not meet | SQL Server | 8 |

`verify-matrix.mjs` runs the eight apps at once. Each app gets its own browser with a single tab, because the
tabs of one browser share its connections, and the live stream of each tab holds one of them. For each row it
checks that:

- the seven screens open (Flow, History, the comparison, Components, Insights, Architecture and Runner) with no
  console error and no error status. The one exception is the OpenAPI document of row 8, which the app maps only
  in Development;
- a screen left alone sends no request for 10 s, counted after 4 s to settle. A live stream that opens again
  counts;
- the requests of the dashboard are not recorded, and one 404 of the app is;
- `from` and `to` without a time zone answer 200;
- the write buttons of the History follow the write policy. In row 2 the user meets the policy: they see the two
  buttons, and marking a deploy and clearing the traces answer 2xx (the script then sends its traffic again). In
  rows 5 and 8 the user does not meet it: they see no button, and the API answers both writes with a 403
  `problem+json`. The other rows have no write policy, and the user sees the two buttons;
- in the cookie rows, a click on the menu after the session ended leads to the login page. The app has its own
  `/login` and `/session/end`, so nothing waits for a clock;
- after the app restarts with the tab open, a click on the menu opens the screen.

Row 6 goes through a proxy of a few lines of `node:http` that cuts `/shop`, sends `X-Forwarded-Prefix` and lets
the live stream through. Row 8 signs in with a JWT that the script signs and pastes into the token screen, and it
opens the dashboard by `localhost`, because the cookie of that exchange is `Secure`.

A row can carry a known failure: the defect, and the browser error that shows it. The row stops at its first
failed check, and it fails without failing the job only when that browser error was seen. Row 7 carries one: under
`/tools/flow` the page keeps the base `/flow/`, so its script and styles answer 404 outside the group. If the row fails any other way, the job fails and prints
the app log. Once the row passes, the job fails too, so the mark comes out together with the fix.

Each row prints its checks as soon as it ends, so a job that runs out of time still shows which row did not
finish. When a row cannot run its checks, it prints the last browser errors too. `--rows` with a row that does not
exist, or `--parallel` below 1, stops with an error instead of passing with nothing checked.

`app-builder.mjs` is what the three build scripts share. It copies an app outside the repository, adds the
packages with an exact version and builds it with warnings as errors, except the advisory ones.

To run the matrix by hand, choose the rows that need no database, or point it at a database of your own:

```bash
node scripts/build-matrix-app.mjs --out <folder> --feed <feed> --version <version>
node scripts/verify-matrix.mjs --app <folder> --rows 1,3,7
node scripts/verify-matrix.mjs --app <folder> --rows 4,6,8 --sqlserver "<connection string>"
```

## The checks of the dashboard styles and of the texts

- `design-quality-gate.mjs` is the job `visual-quality` of `ci.yml`. It opens the six screens of the built demo in
  both themes, at `1440x900` and at `390x844`, proves the size and the theme of each page, and runs the Impeccable
  detector on it. Only `low-contrast` and `undersized-ui-text` fail the job. The other findings are warnings.
- `focus-ring.mjs` reads the styles of the dashboard and checks that the focus color reaches a contrast of 3:1 over
  every surface, in both themes, and that the Material buttons and menu items draw the ring. It runs with the unit
  tests of the scripts.
- `check-citations.mjs` fails when a file of `src/`, `tests/`, `scripts/` or `.github/` cites the number of a
  decision, a risk or a task, or a document of the plan. A file that needs to cite one is in its list of exceptions,
  with the reason.

## `nuspec-snapshot.mjs`

Reads the `.nuspec` of every `.nupkg` in a folder and writes what matters about its dependencies in a
normal form: the package id, then for each target framework every dependency with its version range,
then the framework references. The version of the package itself is replaced by `{version}`, so only a
real change shows. `tests/nuspec-snapshot/<PackageId>.txt` holds the approved form of each package.

```bash
for project in src/*/*.csproj; do dotnet pack "$project" -c Release -p:Version=0.0.0-snapshot.1 -o /tmp/feed; done
node scripts/nuspec-snapshot.mjs --feed /tmp/feed
node scripts/nuspec-snapshot.mjs --feed /tmp/feed --update
```

Without `--update` it compares, prints the diff of what differs, and exits with 1. A package with no
approved file, and an approved file with no package, also fail. Pack all the packages before comparing,
or the approved files of the others count as packages that went missing.

## `generate-demo-fixtures.mjs`

Records the dashboard's own REST answers from a running sample app into the fixture set the
static demo build serves. Nothing is edited by hand, so the demo cannot drift from the real
contract.

Start the sample first, in `Development` (outside it the dashboard answers 404 by design):

```bash
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:60803 NetApiFlow__CaptureSqlText=true \
  dotnet run --project samples/SampleApi.Controllers -f net10.0 --no-launch-profile

node scripts/generate-demo-fixtures.mjs --base-url http://localhost:60803
```

It exercises each demo scenario ten times, so every component has the ten runs the explanation of a slow trace needs, and then
`GET /api/orders/2/confirm` three times, which fails because that order is already shipped. The recorder waits for the traces
to reach the history, then captures every route `ApiService` calls plus the host's own OpenAPI document. It follows every page of
the history and records the steps of every trace, so the demo History lists the total the metrics count. It stops with an error
when the recorded list does not hold that total, when no captured trace ended with `Error`, or when no database step has the `sql`
tag. The recorder empties the fixture folder before it starts, so a stop leaves it half written: `git restore
src/NetApiFlow.Dashboard/ClientApp/src/assets/demo-fixtures` brings back the recorded set.

It also sends one `GET` to every route of the sample listed in that OpenAPI document and records
the answer (status, content type, body) together with the `X-NetApiFlow-TraceId` the host
returned. That is what the Runner receives in the static demo, and why each recorded trace
belongs to a response the Runner can follow. The recorder stops with an error when a route
answers without that header, so a sample started with `EmitTraceIdHeader` off never produces a
demo that cannot open a graph.

The recorder formats the JSON it writes with the Prettier of the dashboard, so run `npm ci` in
`src/NetApiFlow.Dashboard/ClientApp` once before running it. Start the sample fresh each time:
traces live in memory, and a sample that already served requests puts them into the history.

`--dashboard` defaults to `/flow` and rarely needs passing. On Git Bash for Windows, a leading
slash in an argument is rewritten into a Windows path (`/flow` becomes `C:/Program Files/Git/flow`),
so pass it as `--dashboard flow` if you ever need to.

### Serving the result

```bash
cd src/NetApiFlow.Dashboard/ClientApp
npm run build:demo
npx http-server dist/demo/browser -c-1 --proxy "http://localhost:8080?"
```

The `--proxy` argument is what makes unknown paths fall back to `index.html`. Without it,
`http-server` answers 404 for every route except `/`, the app never boots on a deep link, and the
page looks empty rather than broken. Any static host needs the same fallback (on GitHub Pages
that means a `404.html` copy of `index.html`).
