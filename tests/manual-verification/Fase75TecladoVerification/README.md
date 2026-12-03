# The keyboard of the dashboard, before and after

Proves in a real browser, with the keyboard only, the keyboard work of the `0.7.0`: the arrow keys in a group of options, the skip link, the focus on the title of a new screen, Escape on the step panel and the live region. A unit test cannot show what `Tab` and the arrows do in a real page, so this is run by hand, like the Phase 68 walk.

## Running it

From `src/NetApiFlow.Dashboard/ClientApp`:

```bash
npm ci
npm run build:demo
python -I ../../../tests/manual-verification/Fase68AcessibilidadeVerification/serve-spa.py dist/demo/browser 4871
```

Run `keyboard-walk.js` through the Playwright MCP (`browser_run_code_unsafe`). It has a `stage` constant, `antes` for a build of `develop` before this work and `depois` for the fixed one, and an `outDir`, which the MCP needs as an absolute path inside its allowed folder. It walks, at `1440x900` and at `390x844`, in the dark and the light theme: the first `Tab` of the History, the arrow key in the Status group, a route change by the keyboard, and Enter and Escape on a node of the Flow.

## What it found

Same walk, `develop` (before) against this branch (after). The same results hold in the dark and the light theme.

| What | Before | After |
|---|---|---|
| First `Tab` on the History | the language button `PT` (at 390, the hamburger); no skip link | the skip link "Pular para o conteúdo principal", on screen |
| Tab stops of the Status group (6 options) | 6 (every option) | 1 (`0, -1, -1, -1, -1, -1`) |
| Right arrow on the first option of Status | nothing moves: "Todos" stays selected and has the focus | "Sucesso" is selected and has the focus (at 1440) |
| Focus after opening Components from the rail with Enter | the rail link that was used | the title of the screen (`h1`) |
| Escape with the step panel open | the step stays selected, the panel stays open | the panel closes and the focus goes back to the node |
| Live region in the page | none | present (`cdk-live-announcer-element`) |

## What this walk does not show

- At `390x844`, the filters of the History and the rail are behind a collapsed area and a closed overlay, so the walk could not focus the Status group nor the rail link there. At that width it shows the skip link, the step panel and Escape. The arrow keys and the focus on the title at 390 are covered only by the unit tests.
- The live region is present in the page, but the demo has no live stream, so nothing is announced there. The unit tests show the announcement once per window.
- No screen reader was used.

Screenshots of both stages, dark at 1440 and light at 390, are in this folder.
