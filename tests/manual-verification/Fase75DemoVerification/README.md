# The demo shows a skipped step and a step the client cancelled

The public demo had no run that skips a step, so the "Não executado" node of the flow view, the central part of that view, never showed in it, and no step ended as "Cancelado" either. The sample now has two more routes and the fixture generator records them.

> This page records what was measured when the change was made, in the 0.7.0 cycle. Two things are different since
> then: the trace of the aborted request now ends as `Cancelled` with HTTP 499, and the generator records `api/deploys`
> itself, so nothing has to be put back by hand. The number of traces has grown too.

## What was added

- `GET /api/orders/{id}/summary?cached=true` (the sample): with `cached=true` the service answers before it asks the repository, so the trace has the controller and the service steps and not the repository and SQL ones. The usual call (`cached` absent, which is what the OpenAPI sweep of the generator sends) runs the full flow.
- `GET /api/orders/{id}/export?holdMs=...` (the sample): the service waits `holdMs` milliseconds. Without `holdMs` it answers at once, so the sweep of the generator does not hang. The generator calls it with `holdMs=30000` and gives up after 400 ms with an `AbortController`, so the step of the service ends as `Cancelled`. The service is registered with `AddFlowTracked`, which marks the cancellation with no `Flow.Step`.
- `scripts/generate-demo-fixtures.mjs`: one full `summary` first (it becomes the blueprint of the next ones), two with `cached=true`, and two aborted `export` calls. A scenario can carry `abortAfterMs`.

## What the demo shows now

Regenerated with the sample on `net10.0` and a PostgreSQL 16 (`scripts/generate-demo-fixtures.mjs --base-url http://localhost:5080`): 33 traces, up from 26.

- A `summary` trace with `cached=true`: two nodes "Concluído" (`OrdersController GetSummary`, `OrderService GetSummaryAsync`) and two nodes **"Não executado"** (`OrderRepository FindAsync` and the `SELECT Orders`).
- An `export` trace aborted by the client: two nodes **"Cancelado"** (`OrdersController Export` and `OrderService ExportAsync`).
- **What the trace itself says.** The fixtures are recorded with the sample in `Development`, and there the trace of the aborted request is stored as `Success` with HTTP 499 (item 80 of the roadmap: the exception page of `Development` swallows the exception before the middleware sees it). The demo records it as it is. It shows the state of the step, not the fix of that item.

`verify-built-demo.mjs` over the built demo: 0 errors in 33 of 33 traces and 0 in 6 of 6 screens.

Captures, in the dark and the light theme: `demo75-nao-executado-*.png` and `demo75-cancelado-*.png`.

## Repeating it

```bash
docker run --rm -d --name naf-sample-pg -e POSTGRES_PASSWORD=postgres -p 5432:5432 postgres:16
dotnet build samples/SampleApi.Controllers -c Release
cd samples/SampleApi.Controllers
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5080 dotnet run -c Release -f net10.0 --no-build --no-launch-profile
# in another terminal, from the repository root:
node scripts/generate-demo-fixtures.mjs --base-url http://localhost:5080
```

The generator does not record `api/deploys` (the sample answers it with an empty body), so `deploys.json` and its line in the manifest are the ones written by hand before; the regeneration removes them and they have to be put back.

## What it does not show

- The demo published on the site only changes when the release regenerates it from the tag.
- The `Cancelado` state is shown on the step, and the trace stays `Success`/499 as above.

## The reference run of the "Não executado" steps (item 81)

In the same built demo, opening the `summary?cached=true` trace (`b7ed9456cfb7b349ba44b3732f44c15a`) now shows, under the three counters of the details panel, a line that says which execution the not executed steps were compared with: "Passos não executados comparados com a execução de `a3e57c5d` · 02/12 17:11:47". The id is a real link (`/?trace=a3e57c5d6f79c24df6cc7c29901f61de`): clicking it opens the full run, which has four completed nodes and no reference line (it is the first run of the route). Captures: `ref81-claro-desktop.png`, `ref81-escuro-desktop.png` and `ref81-escuro-390.png` (the full page at 390 wide).

The detector of `design-quality.md` (Edge with CDP, with the probe of every run, which here also waits for the reference line): zero findings in the dark and the light theme, at 1440 and at 390.

## Choosing another reference (item 81, second part)

In the built demo, on the same `summary?cached=true` trace, only with the keyboard: `Tab` to "Escolher outra execução" and `Enter` opens the list and puts the focus in it, with the successful runs of the same route and method without the one on screen (`87fe8171`, `915ddfbd`, `a3e57c5d`). The arrow key on the list picks one at once (the native behaviour of a closed `select`), the URL gets `&reference=87fe81718a6f4a45a3566583a6d330ac`, the line says "comparados com a execução que você escolheu: 87fe8171 · 02/12 17:11:51", the focus goes back to the action, and "Voltar à referência padrão" appears. A reload of that URL keeps the choice. Captures: `ref81b-escolhida-claro.png`, `ref81b-escolhida-escuro.png` and `ref81b-escolhida-escuro-390.png`. The detector (with the probe that waits for the reference line): zero findings, dark and light, 1440 and 390.

The list of each route is recorded by `scripts/generate-demo-fixtures.mjs` (`--reference-candidates-only` rewrites it from the recorded traces without the sample), and `demo-fixture-coverage.spec.ts` fails for a route that has none.

**What the demo cannot show:** the case of a chosen run that the retention removed. The demo answers an unknown trace id with the first trace of its fixtures (`useFirstTraceForTracesWithoutRecording`), so `reference=ffff...` shows an arbitrary run and not the "no longer exists" message. That message is proved by the unit test of the flow page.
