import { readFile, stat } from 'node:fs/promises';
import { createServer } from 'node:http';
import { dirname, extname, join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { delay, freePort } from './app-harness.mjs';
import { findBrowser, openBrowser } from './browser-session.mjs';

const MANIFEST_PATH = 'assets/demo-fixtures/manifest.json';
export const CHECKS = { traces: 'traces-of-the-manifest', screens: 'screens', overlays: 'graph-overlays-clear-of-steps', steps: 'a-step-of-each-route-opens', repeated: 'repeated-query-shows-its-badge', text: 'graph-text-inside-its-step', historyTotal: 'history-lists-what-the-metrics-count' };
export const CHECK_IDS = Object.values(CHECKS);
const TRACE_ID_ROUTE = /^api\/traces\/([0-9a-f]{32})$/;
const READY_TIMEOUT_MS = 20_000;
const QUIET_MS = 600;
const QUIET_TIMEOUT_MS = 10_000;
const POLL_MS = 100;
const VIEWPORT = { width: 1280, height: 800 };
const OVERLAY_VIEWPORTS = [
  { width: 1440, height: 900 },
  { width: 1600, height: 900 },
  { width: 390, height: 844 },
];
const SPANS_OF_THE_OVERLAY_TRACE = 3;
const REPEATED_QUERY_COUNT = 3;
const BADGE_DRAWN = "document.querySelectorAll('.flow-graph__node-badge').length > 0";
const READ_OVERLAY_LAYOUT = `(() => {
  const box = (element) => { const { left, top, right, bottom } = element.getBoundingClientRect(); return { left, top, right, bottom }; };
  const one = (selector) => { const element = document.querySelector(selector); return element ? box(element) : null; };
  return {
    width: innerWidth,
    legend: one('.flow-graph__legend'),
    zoom: one('.flow-graph__zoom-controls'),
    steps: [...document.querySelectorAll('.flow-graph__node')].map(box),
  };
})()`;

const LANGUAGES = ['pt-BR', 'en'];
const LANGUAGE_STORAGE_KEY = 'naf-lang';
const TEXT_TOLERANCE_PX = 0.5;
const STEP_MAX_WIDTH = 320;
const READ_STEP_TEXT_LAYOUT = `document.fonts.ready.then(() => {
  const box = (element) => { const { left, right } = element.getBoundingClientRect(); return { left, right }; };
  const optional = (step, selector) => { const element = step.querySelector(selector); return element ? box(element) : null; };
  return [...document.querySelectorAll('.flow-graph__node')].map((step) => ({
    name: step.querySelector('.flow-graph__node-component').textContent.trim(),
    width: Number(step.querySelector('.flow-graph__node-rect').getAttribute('width')),
    operationCut: step.querySelector('.flow-graph__node-operation').textContent.trim().endsWith('…'),
    step: box(step.querySelector('.flow-graph__node-rect')),
    component: box(step.querySelector('.flow-graph__node-component')),
    stateLine: box(step.querySelector('.flow-graph__node-state').parentElement),
    operation: box(step.querySelector('.flow-graph__node-operation')),
    duration: optional(step, '.flow-graph__node-duration'),
    badge: optional(step, '.flow-graph__node-badge-bg'),
    badgeText: optional(step, '.flow-graph__node-badge-text'),
  }));
})`;
const ARCHITECTURE_ROUTE_COUNT = "document.querySelector('app-architecture select').options.length - 1";
const chooseArchitectureRoute = (index) =>
  `(() => { const select = document.querySelector('app-architecture select'); select.value = select.options[${index}].value; select.dispatchEvent(new Event('change', { bubbles: true })); return select.value; })()`;
const architectureDrawn = (route) =>
  `document.querySelector('app-architecture select').value === ${JSON.stringify(route)} && document.querySelectorAll('app-architecture .flow-graph__node').length > 0 && document.querySelector('app-architecture .architecture__status') === null`;

const READ_LAST_STEP_NAME = "[...document.querySelectorAll('.flow-waterfall__label')].at(-1).title";
const CLICK_LAST_STEP = "[...document.querySelectorAll('.flow-waterfall__select')].at(-1).click()";
const TRACE_READY = "document.querySelectorAll('.flow-graph__node').length > 0";
const CHOOSE_FIRST_ARCHITECTURE_ROUTE =
  "(() => { const select = document.querySelector('app-architecture select'); select.value = select.options[1].value; select.dispatchEvent(new Event('change', { bubbles: true })); })()";
const OPEN_ABOUT_DIALOG = "document.querySelector('button.app-rail__item').click()";
const HISTORY_COUNT_DRAWN = "document.querySelector('app-history .history__results-count') !== null";
const READ_HISTORY_COUNT = "document.querySelector('app-history .history__results-count').textContent.trim()";

const SCREENS = [
  { path: '/history', ready: "document.querySelectorAll('app-history tr').length > 1" },
  { path: '/components', ready: "document.querySelectorAll('app-components mat-card').length > 0" },
  { path: '/runner', ready: "document.querySelector('app-runner app-endpoint-form') !== null" },
  { path: '/insights', ready: "document.querySelectorAll('app-insights tbody tr').length > 0" },
  {
    path: '/architecture',
    ready: "document.querySelectorAll('app-architecture option').length > 1",
    followUps: [{ run: CHOOSE_FIRST_ARCHITECTURE_ROUTE, ready: "document.querySelectorAll('app-architecture .flow-graph__node').length > 0" }],
  },
  {
    path: '/',
    name: 'the About dialog',
    ready: "document.querySelector('button.app-rail__item') !== null",
    followUps: [{ run: OPEN_ABOUT_DIALOG, ready: "document.querySelector('mat-dialog-container') !== null" }],
  },
];

const MIME_TYPES = {
  '.html': 'text/html',
  '.js': 'text/javascript',
  '.css': 'text/css',
  '.json': 'application/json',
  '.svg': 'image/svg+xml',
  '.png': 'image/png',
  '.ico': 'image/x-icon',
  '.woff2': 'font/woff2',
  '.txt': 'text/plain',
};

export function architectureRoutesOfManifest(manifest) {
  return Object.keys(manifest.routes).filter((key) => key.startsWith('api/architecture?')).length;
}

export function tracesOfManifest(manifest) {
  return Object.keys(manifest.routes)
    .map((key) => TRACE_ID_ROUTE.exec(key)?.[1])
    .filter((traceId) => traceId !== undefined);
}

export function describeEvent(message) {
  const { method, params } = message;
  if (method === 'Runtime.consoleAPICalled' && params.type === 'error') {
    const argument = params.args[0];
    return `console.error: ${String(argument?.description ?? argument?.value ?? '').slice(0, 200)}`;
  }

  if (method === 'Runtime.exceptionThrown') {
    const details = params.exceptionDetails;
    return `pageerror: ${String(details.exception?.description ?? details.text).slice(0, 200)}`;
  }

  if (method === 'Log.entryAdded' && params.entry.level === 'error') {
    return `log.error: ${params.entry.text.slice(0, 160)} ${params.entry.url ?? ''}`.trim();
  }

  if (method === 'Network.responseReceived' && params.response.status >= 400) {
    return `HTTP ${params.response.status}: ${params.response.url}`;
  }

  if (method === 'Network.loadingFailed' && !params.canceled) {
    return `request failed (${params.errorText}): ${params.requestId}`;
  }

  return undefined;
}

function isTrackedUrl(url) {
  return !url.startsWith('data:') && !url.startsWith('blob:');
}

export function createPageWatcher() {
  const problems = [];
  const pending = new Map();
  let lastActivityAt = Date.now();

  return {
    problems,
    pending,
    onEvent(message) {
      lastActivityAt = Date.now();
      const { method, params } = message;
      if (method === 'Network.requestWillBeSent' && isTrackedUrl(params.request.url)) {
        pending.set(params.requestId, { url: params.request.url, loaderId: params.loaderId });
      } else if (method === 'Network.loadingFinished' || method === 'Network.loadingFailed') {
        pending.delete(params.requestId);
      } else if (method === 'Page.frameNavigated' && params.frame.parentId === undefined) {
        forgetTheRequestsOfOtherDocuments(pending, params.frame.loaderId);
      }

      const problem = describeEvent(message);
      if (problem !== undefined) {
        problems.push(problem);
      }
    },
    quietFor: () => (pending.size === 0 ? Date.now() - lastActivityAt : 0),
    unanswered: () => [...pending.values()].map(({ url }) => `no answer: ${url}`),
  };
}

function forgetTheRequestsOfOtherDocuments(pending, loaderId) {
  for (const [requestId, request] of pending) {
    if (request.loaderId !== loaderId) {
      pending.delete(requestId);
    }
  }
}

function intersects(first, second) {
  return first.left < second.right && second.left < first.right && first.top < second.bottom && second.top < first.bottom;
}

export function overlayProblems(layout, requestedWidth) {
  if (layout.width !== requestedWidth) {
    return [`the page is ${layout.width} px wide, and ${requestedWidth} px was asked for`];
  }

  if (!layout.legend || !layout.zoom || layout.steps.length === 0) {
    return ['the legend, the zoom controls or the steps are not on the page'];
  }

  const covered = ['legend', 'zoom'].flatMap((name) =>
    layout.steps.flatMap((step, index) => (intersects(layout[name], step) ? [`the ${name} covers step ${index + 1}`] : [])),
  );
  return intersects(layout.legend, layout.zoom) ? [...covered, 'the legend and the zoom controls overlap'] : covered;
}

async function untilTrue(browser, expression, description) {
  const deadline = Date.now() + READY_TIMEOUT_MS;
  while (Date.now() < deadline) {
    if (await browser.evaluate(expression)) {
      return true;
    }

    await delay(POLL_MS);
  }

  return description;
}

async function untilQuiet(watcher) {
  const deadline = Date.now() + QUIET_TIMEOUT_MS;
  while (Date.now() < deadline && watcher.quietFor() < QUIET_MS) {
    await delay(POLL_MS);
  }
}

async function visit(browser, url, ready, followUps = []) {
  const watcher = createPageWatcher();
  browser.onEvent((message) => watcher.onEvent(message));
  await browser.send('Page.navigate', { url });

  const outcomes = [await untilTrue(browser, ready, `the page did not draw what marks it as ready (${ready}) in ${READY_TIMEOUT_MS} ms`)];
  await untilQuiet(watcher);

  for (const followUp of followUps) {
    await browser.evaluate(followUp.run);
    outcomes.push(await untilTrue(browser, followUp.ready, `the page did not draw what marks the next step as ready (${followUp.ready}) in ${READY_TIMEOUT_MS} ms`));
    await untilQuiet(watcher);
  }

  return [...watcher.problems, ...watcher.unanswered(), ...outcomes.filter((outcome) => outcome !== true)];
}

export function baseHrefProblem(indexHtml, basePath) {
  const baseHref = /<base href="([^"]*)"/.exec(indexHtml)?.[1];
  return baseHref === basePath
    ? undefined
    : `The demo was built with the base href "${baseHref}", and --base-path is "${basePath}". Pass the same value in both.`;
}

export async function startStaticServer(directory, basePath = '/') {
  const server = createServer(async (request, response) => {
    const fullPath = decodeURIComponent(new URL(request.url, 'http://localhost').pathname);
    if (!fullPath.startsWith(basePath)) {
      response.writeHead(404, { 'Cache-Control': 'no-store' });
      response.end();
      return;
    }

    const pathname = fullPath.slice(basePath.length - 1);
    const requested = join(directory, pathname);
    const isFile = await stat(requested).then((entry) => entry.isFile(), () => false);
    const isRoute = extname(pathname) === '';
    if (!isFile && !isRoute) {
      response.writeHead(404, { 'Cache-Control': 'no-store' });
      response.end();
      return;
    }

    const file = isFile ? requested : join(directory, 'index.html');
    response.writeHead(200, { 'Content-Type': MIME_TYPES[extname(file)] ?? 'application/octet-stream', 'Cache-Control': 'no-store' });
    response.end(await readFile(file));
  });
  await new Promise((resolveListening) => server.listen(0, '127.0.0.1', resolveListening));
  return { url: `http://127.0.0.1:${server.address().port}`, close: () => new Promise((resolveClosed) => server.close(resolveClosed)) };
}

export function stepTextProblems(steps) {
  const runsPast = (text, edge) => text.right > edge + TEXT_TOLERANCE_PX;
  return steps.flatMap((step) => {
    const operationEdge = step.duration ? step.duration.left : step.step.right;
    return [
      runsPast(step.component, step.step.right) && `the name of the step "${step.name}" runs past its right edge`,
      runsPast(step.stateLine, step.step.right) && `the state line of the step "${step.name}" runs past its right edge`,
      runsPast(step.operation, operationEdge) && `the operation of the step "${step.name}" runs ${step.duration ? 'into its duration' : 'past its right edge'}`,
      step.operationCut && step.width < STEP_MAX_WIDTH && `the operation of the step "${step.name}" is cut, though its step is ${step.width} wide and could grow to ${STEP_MAX_WIDTH}`,
      step.badge && runsPast(step.badgeText, step.badge.right) && `the count of the repeated query badge of the step "${step.name}" runs past the badge`,
    ].filter(Boolean);
  });
}

export function summarize(results, expected) {
  const clean = results.filter((result) => result.problems.length === 0).length;
  return clean === expected ? `0 errors in ${clean} of ${expected}` : `errors found: only ${clean} of ${expected} are clean`;
}

async function oneTraceOfEachRoute(directory, manifest, traceIds) {
  const byRoute = new Map();
  for (const traceId of traceIds) {
    const fixture = join(directory, dirname(MANIFEST_PATH), manifest.routes[`api/traces/${traceId}`]);
    const { method, routeTemplate } = JSON.parse(await readFile(fixture, 'utf8'));
    byRoute.set(`${method} ${routeTemplate}`, traceId);
  }

  return byRoute;
}

async function openTheLastStep(browser, url) {
  const watcher = createPageWatcher();
  browser.onEvent((message) => watcher.onEvent(message));
  await browser.send('Page.navigate', { url });
  const drawn = await untilTrue(browser, "document.querySelectorAll('.flow-waterfall__select').length > 0", 'the steps of the trace were not listed');
  if (drawn !== true) {
    return [...watcher.problems, drawn];
  }

  await untilQuiet(watcher);
  const name = await browser.evaluate(READ_LAST_STEP_NAME);
  await browser.evaluate(CLICK_LAST_STEP);
  const opened = await untilTrue(
    browser,
    `document.querySelector('.flow-details h2')?.textContent.trim() === ${JSON.stringify(name)}`,
    `the details of the step "${name}" did not open`,
  );
  await untilQuiet(watcher);
  return [...watcher.problems, ...watcher.unanswered(), ...(opened === true ? [] : [opened])];
}

async function useLanguage(browser, demoUrl, language) {
  await browser.send('Page.navigate', { url: `${demoUrl}/` });
  await untilTrue(browser, "document.readyState === 'complete'", 'the page did not load');
  await browser.evaluate(`localStorage.setItem(${JSON.stringify(LANGUAGE_STORAGE_KEY)}, ${JSON.stringify(language)})`);
}

async function languageProblems(browser, language) {
  const shown = await browser.evaluate('document.documentElement.lang');
  return shown === language ? [] : [`the page is in ${shown}, not in ${language}`];
}

async function stepTextOfTrace(browser, url, language) {
  const problems = await visit(browser, url, TRACE_READY);
  return [...problems, ...(await languageProblems(browser, language)), ...stepTextProblems(await browser.evaluate(READ_STEP_TEXT_LAYOUT))];
}

async function stepTextOfEachArchitectureRoute(browser, url, language) {
  const problems = [
    ...(await visit(browser, url, "document.querySelectorAll('app-architecture option').length > 1")),
    ...(await languageProblems(browser, language)),
  ];
  const routeCount = await browser.evaluate(ARCHITECTURE_ROUTE_COUNT);
  const results = [];
  for (let index = 1; index <= routeCount; index++) {
    const watcher = createPageWatcher();
    browser.onEvent((message) => watcher.onEvent(message));
    const route = await browser.evaluate(chooseArchitectureRoute(index));
    await untilQuiet(watcher);
    const drawn = await untilTrue(browser, architectureDrawn(route), `the architecture of ${route} was not drawn`);
    const routeProblems = [...watcher.problems, ...(drawn === true ? stepTextProblems(await browser.evaluate(READ_STEP_TEXT_LAYOUT)) : [drawn])];
    results.push({ name: `architecture of ${route}`, problems: index === 1 ? [...problems, ...routeProblems] : routeProblems });
  }

  return results;
}

async function metricsTotal(directory, manifest) {
  const metrics = JSON.parse(await readFile(join(directory, dirname(MANIFEST_PATH), manifest.routes['api/metrics']), 'utf8'));
  return metrics.totalTraces;
}

function historyTotalProblems(historyCount, totalTraces) {
  return Number(historyCount.replace(/\D/g, '')) === totalTraces
    ? []
    : [`the History says "${historyCount}" and the metrics count ${totalTraces} traces`];
}

async function traceWithSpans(directory, manifest, traceIds, spanCount) {
  for (const traceId of traceIds) {
    const fixture = join(directory, dirname(MANIFEST_PATH), manifest.routes[`api/traces/${traceId}`]);
    if (JSON.parse(await readFile(fixture, 'utf8')).spans.length === spanCount) {
      return traceId;
    }
  }

  throw new Error(`The manifest ${MANIFEST_PATH} has no trace of ${spanCount} steps, so there is nothing to measure.`);
}

async function traceWithARepeatedQuery(directory, manifest, traceIds) {
  for (const traceId of traceIds) {
    const fixture = join(directory, dirname(MANIFEST_PATH), manifest.routes[`api/traces/${traceId}`]);
    const queries = JSON.parse(await readFile(fixture, 'utf8')).spans.filter((span) => span.type === 'Database');
    const counts = Map.groupBy(queries, (span) => `${span.component}::${span.operation}`);
    if ([...counts.values()].some((group) => group.length >= REPEATED_QUERY_COUNT)) {
      return traceId;
    }
  }

  throw new Error(`The manifest ${MANIFEST_PATH} has no trace with a query repeated ${REPEATED_QUERY_COUNT} times, so the demo never shows the badge.`);
}

async function main() {
  const options = parseArguments(process.argv.slice(2));
  const manifest = JSON.parse(await readFile(join(options.directory, MANIFEST_PATH), 'utf8'));
  const traceIds = tracesOfManifest(manifest);
  if (traceIds.length === 0) {
    throw new Error(`The manifest ${MANIFEST_PATH} lists no trace, so there is nothing to open.`);
  }

  const problem = baseHrefProblem(await readFile(join(options.directory, 'index.html'), 'utf8'), options.basePath);
  if (problem !== undefined) {
    throw new Error(problem);
  }

  const overlayTraceId = await traceWithSpans(options.directory, manifest, traceIds, SPANS_OF_THE_OVERLAY_TRACE);
  const repeatedTraceId = await traceWithARepeatedQuery(options.directory, manifest, traceIds);
  const server = await startStaticServer(options.directory, options.basePath);
  const demoUrl = `${server.url}${options.basePath.slice(0, -1)}`;
  const browser = await openBrowser({
    executablePath: options.browser ?? (await findBrowser()),
    port: await freePort(),
    profileDirectory: options.profileDirectory,
    sandbox: options.sandbox,
  });

  const traces = [];
  const screens = [];
  const overlays = [];
  const steps = [];
  const repeated = [];
  const stepText = [];
  const historyTotal = [];
  const routes = await oneTraceOfEachRoute(options.directory, manifest, traceIds);
  const totalTraces = await metricsTotal(options.directory, manifest);
  try {
    await browser.send('Runtime.enable');
    await browser.send('Log.enable');
    await browser.send('Page.enable');
    await browser.send('Network.enable');
    await browser.send('Network.setCacheDisabled', { cacheDisabled: true });
    await browser.send('Emulation.setDeviceMetricsOverride', { ...VIEWPORT, deviceScaleFactor: 1, mobile: false });
    await browser.send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-color-scheme', value: 'light' }] });

    for (const traceId of traceIds) {
      const problems = await visit(browser, `${demoUrl}/?trace=${traceId}`, TRACE_READY);
      traces.push({ name: `trace ${traceId}`, problems });
      console.log(`${problems.length === 0 ? 'OK  ' : 'FAIL'} trace ${traceId}${problems.length > 0 ? `\n       ${problems.join('\n       ')}` : ''}`);
    }

    for (const screen of SCREENS) {
      const name = screen.name ?? screen.path;
      const problems = await visit(browser, `${demoUrl}${screen.path}`, screen.ready, screen.followUps);
      screens.push({ name, problems });
      console.log(`${problems.length === 0 ? 'OK  ' : 'FAIL'} screen ${name}${problems.length > 0 ? `\n       ${problems.join('\n       ')}` : ''}`);
    }

    const historyProblems = await visit(browser, `${demoUrl}/history`, HISTORY_COUNT_DRAWN);
    historyProblems.push(...historyTotalProblems(await browser.evaluate(READ_HISTORY_COUNT), totalTraces));
    historyTotal.push({ name: 'History total', problems: historyProblems });
    console.log(`${historyProblems.length === 0 ? 'OK  ' : 'FAIL'} History total against the metrics${historyProblems.length > 0 ? `\n       ${historyProblems.join('\n       ')}` : ''}`);

    for (const [route, traceId] of routes) {
      const problems = await openTheLastStep(browser, `${demoUrl}/?trace=${traceId}`);
      steps.push({ name: route, problems });
      console.log(`${problems.length === 0 ? 'OK  ' : 'FAIL'} step of ${route}${problems.length > 0 ? `\n       ${problems.join('\n       ')}` : ''}`);
    }

    const badgeProblems = await visit(browser, `${demoUrl}/?trace=${repeatedTraceId}`, BADGE_DRAWN);
    repeated.push({ name: 'repeated query', problems: badgeProblems });
    console.log(`${badgeProblems.length === 0 ? 'OK  ' : 'FAIL'} badge of the repeated query${badgeProblems.length > 0 ? `\n       ${badgeProblems.join('\n       ')}` : ''}`);

    for (const viewport of OVERLAY_VIEWPORTS) {
      await browser.send('Emulation.setDeviceMetricsOverride', { ...viewport, deviceScaleFactor: 1, mobile: false });
      const problems = await visit(browser, `${demoUrl}/?trace=${overlayTraceId}`, TRACE_READY);
      problems.push(...overlayProblems(await browser.evaluate(READ_OVERLAY_LAYOUT), viewport.width));
      const name = `graph overlays at ${viewport.width}x${viewport.height}`;
      overlays.push({ name, problems });
      console.log(`${problems.length === 0 ? 'OK  ' : 'FAIL'} ${name}${problems.length > 0 ? `\n       ${problems.join('\n       ')}` : ''}`);
    }

    await browser.send('Emulation.setDeviceMetricsOverride', { ...VIEWPORT, deviceScaleFactor: 1, mobile: false });
    for (const language of LANGUAGES) {
      await useLanguage(browser, demoUrl, language);
      const results = [];
      for (const traceId of traceIds) {
        results.push({ name: `trace ${traceId}`, problems: await stepTextOfTrace(browser, `${demoUrl}/?trace=${traceId}`, language) });
      }

      results.push(...(await stepTextOfEachArchitectureRoute(browser, `${demoUrl}/architecture`, language)));
      for (const result of results) {
        const name = `step text in ${language}, ${result.name}`;
        stepText.push({ name, problems: result.problems });
        console.log(`${result.problems.length === 0 ? 'OK  ' : 'FAIL'} ${name}${result.problems.length > 0 ? `\n       ${result.problems.join('\n       ')}` : ''}`);
      }
    }
  } finally {
    await browser.close();
    await server.close();
  }

  console.log(`\n${CHECKS.traces}: ${summarize(traces, traceIds.length)}`);
  console.log(`${CHECKS.screens}: ${summarize(screens, SCREENS.length)}`);
  console.log(`${CHECKS.overlays}: ${summarize(overlays, OVERLAY_VIEWPORTS.length)}`);
  console.log(`${CHECKS.steps}: ${summarize(steps, routes.size)}`);
  console.log(`${CHECKS.repeated}: ${summarize(repeated, 1)}`);
  const expectedStepText = LANGUAGES.length * (traceIds.length + architectureRoutesOfManifest(manifest));
  console.log(`${CHECKS.text}: ${summarize(stepText, expectedStepText)}`);
  console.log(`${CHECKS.historyTotal}: ${summarize(historyTotal, 1)}`);

  const visitedEveryTrace = traces.length === traceIds.length && stepText.length === expectedStepText;
  const failed = [...traces, ...screens, ...overlays, ...steps, ...repeated, ...stepText, ...historyTotal].some((result) => result.problems.length > 0);
  if (!visitedEveryTrace || failed) {
    process.exit(1);
  }
}

function parseArguments(argumentList) {
  const options = { sandbox: false, basePath: '/' };
  for (let index = 0; index < argumentList.length; index++) {
    const name = argumentList[index];
    if (name === '--sandbox') {
      options.sandbox = true;
      continue;
    }

    const value = argumentList[++index];
    if (name === '--directory') {
      options.directory = resolve(value);
    } else if (name === '--base-path') {
      options.basePath = value.endsWith('/') ? value : `${value}/`;
    } else if (name === '--browser') {
      options.browser = value;
    } else if (name === '--profile-directory') {
      options.profileDirectory = resolve(value);
    } else {
      throw new Error(`Unknown argument "${name}". Use --directory <dist/demo/browser> [--base-path <path>] [--browser <path>] [--profile-directory <folder>] [--sandbox].`);
    }
  }

  if (!options.directory) {
    throw new Error('Pass --directory, the folder of the built demo (dist/demo/browser).');
  }

  return options;
}

if (import.meta.url === pathToFileURL(process.argv[1]).href) {
  await main();
}
