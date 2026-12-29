import { createHmac, randomBytes } from 'node:crypto';
import { createServer, request as httpRequest } from 'node:http';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { clientFor, delay, freePort, startApplication, untilReady } from './app-harness.mjs';
import { findBrowser, openBrowser } from './browser-session.mjs';
import { describeEvent } from './verify-built-demo.mjs';

const PATH_PREFIX = '/shop';
const GROUP_PREFIX = '/tools';
const STREAM_PATH = '/api/stream';
const WAIT_MS = 20_000;
const LOGIN_WAIT_MS = 15_000;
const POLL_MS = 100;
const QUIET_MS = 600;
const IDLE_SETTLE_MS = 4_000;
const IDLE_WINDOW_MS = 10_000;
const LATE_WRITE_MS = 1_000;
const DEFAULT_PARALLEL_ROWS = 8;
const VIEWPORT = { width: 1280, height: 800 };
const WRITE_BUTTON_LABELS = ['Clear traces', 'Limpar traces', 'Mark a deploy', 'Marcar deploy'];
const DATE_FILTERED_ROUTES = ['/api/traces', '/api/metrics', '/api/metrics/components', '/api/metrics/routes'];

const READY = {
  flow: "document.querySelectorAll('.flow-graph__node').length > 0",
  history: "document.querySelectorAll('app-history tr').length > 1",
  comparison: "document.querySelector('.diff-page__header') !== null",
  components: "document.querySelectorAll('app-components mat-card').length > 0",
  insights: "document.querySelectorAll('app-insights tbody tr').length > 0",
  architecture: "document.querySelectorAll('app-architecture option').length > 1",
  runner: "document.querySelector('app-runner app-endpoint-form') !== null",
  shell: "document.querySelector('a.app-rail__item') !== null",
};

const SCREENS = [
  { name: 'Flow', path: (traces) => `/?trace=${traces.first}`, ready: READY.flow },
  { name: 'History', path: () => '/history', ready: READY.history },
  { name: 'Comparison', path: (traces) => `/diff?a=${traces.first}&b=${traces.second}`, ready: READY.comparison },
  { name: 'Components', path: () => '/components', ready: READY.components },
  { name: 'Insights', path: () => '/insights', ready: READY.insights },
  { name: 'Architecture', path: () => '/architecture', ready: READY.architecture },
  { name: 'Runner', path: () => '/runner', ready: READY.runner },
];

export const ROWS = [
  { id: 1, address: 'Root', access: 'Open', storage: 'Memory', framework: 'net10.0' },
  { id: 2, address: 'PathBase', access: 'CookieWriter', storage: 'PostgreSql', framework: 'net10.0' },
  { id: 3, address: 'PathBase', access: 'Open', storage: 'Memory', framework: 'net8.0' },
  { id: 4, address: 'RoutingThenPathBase', access: 'Cookie', storage: 'SqlServer', framework: 'net8.0' },
  { id: 5, address: 'PathBaseThenRouting', access: 'CookieReadOnly', storage: 'PostgreSql', framework: 'net8.0' },
  { id: 6, address: 'Proxy', access: 'Cookie', storage: 'SqlServer', framework: 'net10.0' },
  {
    id: 7,
    address: 'Group',
    access: 'Open',
    storage: 'Memory',
    framework: 'net10.0',
    knownFailure: {
      defect: 'inside a MapGroup the page of the dashboard keeps the base /flow/, so its script and styles answer 404',
      signal: /^HTTP 404: https?:\/\/[^/]+\/flow\/[^/?\s]+\.(?:js|css)$/,
    },
  },
  {
    id: 8,
    address: 'Root',
    access: 'JwtReadOnly',
    storage: 'SqlServer',
    framework: 'net8.0',
    environment: 'Production',
    missingOnPurpose: ['/swagger/v1/swagger.json'],
  },
];

export const CHECKS = {
  screens: 'screens-open',
  idle: 'idle-panel-asks-nothing',
  recording: 'own-routes-not-recorded',
  dates: 'dates-without-zone',
  writes: 'writes-follow-the-policy',
  session: 'ended-session-leads-to-login',
  restart: 'restart-with-the-tab-open',
};

export function pathsOf(row) {
  const appPath = ['Root', 'Group'].includes(row.address) ? '' : PATH_PREFIX;
  const dashboardPath = row.address === 'Group' ? `${GROUP_PREFIX}/flow` : `${appPath}/flow`;
  return { appPath, dashboardPath };
}

export function signsInWithCookie(row) {
  return ['Cookie', 'CookieWriter', 'CookieReadOnly'].includes(row.access);
}

export function onlyReads(row) {
  return row.access === 'CookieReadOnly' || row.access === 'JwtReadOnly';
}

export function hasWritePolicy(row) {
  return onlyReads(row) || row.access === 'CookieWriter';
}

export function isStream(url) {
  return new URL(url).pathname.endsWith(STREAM_PATH);
}

export function requestsThatCount(urls) {
  return urls.filter((url) => !url.startsWith('data:') && !url.startsWith('blob:'));
}

export function verdictOf(row, results, browserProblems = []) {
  const passed = results.length > 0 && results.every((result) => result.passed);
  if (row.knownFailure === undefined) {
    return passed ? 'passed' : 'failed';
  }

  if (passed) {
    return 'known-failure-passed';
  }

  return browserProblems.some((problem) => row.knownFailure.signal.test(problem)) ? 'known-failure' : 'failed';
}

export function selectRows(requestedIds, parallel) {
  const unknown = (requestedIds ?? []).filter((id) => !ROWS.some((row) => row.id === id));
  if (unknown.length > 0) {
    throw new Error(`--rows names rows that do not exist: ${unknown.join(', ')}. The rows are 1 to ${ROWS.length}.`);
  }

  if (!Number.isInteger(parallel) || parallel < 1) {
    throw new Error(`--parallel must be a whole number of 1 or more, and it was ${parallel}.`);
  }

  const rows = ROWS.filter((row) => requestedIds === undefined || requestedIds.includes(row.id));
  if (rows.length === 0) {
    throw new Error('No row was selected, so nothing would be checked.');
  }

  return rows;
}

export function signedToken(key, claims) {
  const encode = (value) => Buffer.from(JSON.stringify(value)).toString('base64url');
  const unsigned = `${encode({ alg: 'HS256', typ: 'JWT' })}.${encode(claims)}`;
  return `${unsigned}.${createHmac('sha256', key).update(unsigned).digest('base64url')}`;
}

function isMissingOnPurpose(row, url) {
  return url !== undefined && (row.missingOnPurpose ?? []).some((path) => url.split('?')[0].endsWith(path));
}

function watchPage(browser, row) {
  const fresh = () => ({ problems: [], pending: new Map(), requests: [], lastActivityAt: Date.now() });
  let log = fresh();
  const everyProblem = [];

  browser.onEvent((message) => {
    const { method, params } = message;
    if (method === 'Network.requestWillBeSent') {
      log.requests.push({ url: params.request.url, at: Date.now() });
      if (!isStream(params.request.url)) {
        log.pending.set(params.requestId, { url: params.request.url, loaderId: params.loaderId });
        log.lastActivityAt = Date.now();
      }
    } else if (method === 'Page.frameNavigated' && params.frame.parentId === undefined) {
      log.pending = new Map([...log.pending].filter(([, request]) => request.loaderId === params.frame.loaderId));
      log.lastActivityAt = Date.now();
    } else if ((method === 'Network.loadingFinished' || method === 'Network.loadingFailed') && log.pending.has(params.requestId)) {
      log.pending.delete(params.requestId);
      log.lastActivityAt = Date.now();
    }

    const url = params?.response?.url ?? params?.entry?.url;
    if (isMissingOnPurpose(row, url)) {
      return;
    }

    const problem = describeEvent(message);
    if (problem !== undefined) {
      log.problems.push(problem);
      everyProblem.push(problem);
    }
  });

  return {
    restart: () => {
      log = fresh();
    },
    problems: () => [...log.problems],
    everyProblem: () => [...everyProblem],
    requestsSince: (time) => requestsThatCount(log.requests.filter((request) => request.at >= time).map((request) => request.url)),
    quietFor: () => (log.pending.size === 0 ? Date.now() - log.lastActivityAt : 0),
    pendingUrls: () => [...log.pending.values()].map((request) => request.url),
  };
}

async function until(description, check, timeoutMs = WAIT_MS) {
  const deadline = Date.now() + timeoutMs;
  while (Date.now() < deadline) {
    const found = await check().catch(() => undefined);
    if (found) {
      return found;
    }

    await delay(POLL_MS);
  }

  throw new Error(`${description} (waited ${timeoutMs} ms)`);
}

async function fetchInPage(browser, url, init = {}) {
  return browser.evaluate(
    `fetch(${JSON.stringify(url)}, ${JSON.stringify(init)}).then(async (response) => ({ status: response.status, type: response.headers.get('content-type') ?? '', text: await response.text() }))`,
  );
}

async function storedTraces(browser, dashboardUrl, startedSince) {
  const since = startedSince === undefined ? '' : `&from=${startedSince}`;
  const answer = await fetchInPage(browser, `${dashboardUrl}/api/traces?pageSize=50${since}`);
  if (answer.status !== 200) {
    throw new Error(`GET ${dashboardUrl}/api/traces answered ${answer.status}`);
  }

  return JSON.parse(answer.text);
}

async function visitScreen(browser, page, url, ready) {
  page.restart();
  await browser.send('Page.navigate', { url });
  await until(`${url} did not draw what marks it as ready (${ready})`, () => browser.evaluate(ready));
  await until(`${url} kept loading`, async () => page.quietFor() >= QUIET_MS).catch((error) => {
    throw new Error(`${error.message}, still waiting for: ${page.pendingUrls().join(', ') || 'nothing, but new requests kept starting'}`);
  });
}

function clickMenu(path) {
  return `document.querySelector('a.app-rail__item[href$="${path}"]').click()`;
}

async function traceIdOf(appUrl, path) {
  const response = await fetch(`${appUrl}${path}`);
  await response.text();
  if (response.status !== 200) {
    throw new Error(`GET ${path} answered ${response.status}`);
  }

  const traceId = response.headers.get('x-netapiflow-traceid');
  if (!traceId) {
    throw new Error(`GET ${path} came back without the X-NetApiFlow-TraceId header`);
  }

  return traceId;
}

async function sendTraffic(appUrl) {
  const first = await traceIdOf(appUrl, '/orders/1');
  const second = await traceIdOf(appUrl, '/orders/1');
  const others = [await traceIdOf(appUrl, '/orders/2'), await traceIdOf(appUrl, '/orders/1/name')];
  return { first, second, all: [first, second, ...others] };
}

const HOP_BY_HOP_HEADERS = new Set(['connection', 'keep-alive', 'proxy-connection', 'transfer-encoding', 'upgrade']);

function withoutHopByHop(headers) {
  return Object.fromEntries(Object.entries(headers).filter(([name]) => !HOP_BY_HOP_HEADERS.has(name)));
}

export async function startPrefixProxy(targetPort, prefix) {
  const server = createServer((incoming, outgoing) => {
    const rest = incoming.url.startsWith(prefix) ? incoming.url.slice(prefix.length) : undefined;
    if (rest === undefined || !(rest === '' || rest.startsWith('/') || rest.startsWith('?'))) {
      outgoing.writeHead(404);
      outgoing.end();
      return;
    }

    const forwarded = httpRequest(
      {
        hostname: '127.0.0.1',
        port: targetPort,
        method: incoming.method,
        path: rest.startsWith('/') ? rest : `/${rest}`,
        headers: { ...withoutHopByHop(incoming.headers), 'x-forwarded-prefix': prefix },
      },
      (answer) => {
        outgoing.writeHead(answer.statusCode, withoutHopByHop(answer.headers));
        answer.pipe(outgoing);
      },
    );
    forwarded.on('error', () => {
      if (!outgoing.headersSent) {
        outgoing.writeHead(502);
      }

      outgoing.end();
    });
    outgoing.on('close', () => forwarded.destroy());
    incoming.pipe(forwarded);
  });

  await new Promise((resolveListening) => server.listen(0, '127.0.0.1', resolveListening));
  return {
    port: server.address().port,
    close: () =>
      new Promise((resolveClosed) => {
        server.closeAllConnections();
        server.close(resolveClosed);
      }),
  };
}

function variablesOf(row, options, jwtKey) {
  const connectionString = { PostgreSql: options.postgres, SqlServer: options.sqlserver }[row.storage] ?? '';
  if (row.storage !== 'Memory' && !connectionString) {
    throw new Error(`Row ${row.id} needs --${row.storage === 'PostgreSql' ? 'postgres' : 'sqlserver'}, or leave it out with --rows.`);
  }

  return {
    MATRIX_ADDRESS: row.address,
    MATRIX_ACCESS: row.access,
    MATRIX_STORAGE: row.storage,
    MATRIX_CONNECTION_STRING: connectionString,
    MATRIX_TABLE_PREFIX: `matrix_row${row.id}_`,
    MATRIX_JWT_KEY: jwtKey,
  };
}

async function signIn(row, browser, dashboardUrl, dashboardPath, token, { maySkipTheLogin = false } = {}) {
  const opened = `location.pathname.startsWith(${JSON.stringify(dashboardPath)}) && document.querySelector('#token-gate-input') === null && ${READY.shell}`;
  const asksForLogin = "location.pathname.endsWith('/login') && document.querySelector('form') !== null";
  const asksForToken = "document.querySelector('#token-gate-input') !== null";
  await browser.send('Page.navigate', { url: `${dashboardUrl}/` });
  if (signsInWithCookie(row)) {
    const answered = maySkipTheLogin ? `(${asksForLogin}) || (${opened})` : asksForLogin;
    await until('the dashboard did not send the browser to the login page', () => browser.evaluate(answered));
    if (await browser.evaluate(asksForLogin)) {
      await browser.evaluate("document.querySelector('form').submit()");
    }
  } else if (row.access === 'JwtReadOnly') {
    await until('the dashboard did not ask for a token', () => browser.evaluate(asksForToken));
    await browser.evaluate(
      `(() => { const input = document.querySelector('#token-gate-input'); input.value = ${JSON.stringify(token)}; input.form.requestSubmit(); })()`,
    );
  }

  await until('the dashboard did not open after signing in', () => browser.evaluate(opened));
}

async function runRow(row, options) {
  const lines = [];
  const results = [];
  const knownFailureStops = () => row.knownFailure !== undefined && results.some((result) => !result.passed);
  const check = async (id, title, body) => {
    if (knownFailureStops()) {
      return;
    }

    try {
      await body();
      results.push({ id, passed: true });
      lines.push(`PASS matrix:row-${row.id}:${id} ${title}`);
    } catch (error) {
      results.push({ id, passed: false });
      lines.push(`FAIL matrix:row-${row.id}:${id} ${title}\n     ${error.message.split('\n').join('\n     ')}`);
    }
  };

  const jwtKey = randomBytes(32).toString('hex');
  const environment = row.environment ?? 'Development';
  const variables = variablesOf(row, options, jwtKey);
  const dll = join(options.app, 'bin/Release', row.framework, 'MatrixApp.dll');
  const appPort = await freePort();
  const appClient = clientFor(`http://127.0.0.1:${appPort}`);
  const { appPath, dashboardPath } = pathsOf(row);
  let application = startApplication(dll, { environment, variables }, appPort);
  let proxy;
  let browser;
  let page;
  let setupFailure;

  try {
    proxy = row.address === 'Proxy' ? await startPrefixProxy(appPort, PATH_PREFIX) : undefined;
    const port = proxy?.port ?? appPort;
    const browserOrigin = `http://${row.access === 'JwtReadOnly' ? 'localhost' : '127.0.0.1'}:${port}`;
    const appUrl = `http://127.0.0.1:${port}${appPath}`;
    const dashboardUrl = `${browserOrigin}${dashboardPath}`;

    await untilReady(appClient, application, '/ready');
    let traces = await sendTraffic(appUrl);

    browser = await openBrowser({ executablePath: options.browser, port: await freePort(), sandbox: options.sandbox });
    for (const domain of ['Runtime', 'Log', 'Page', 'Network']) {
      await browser.send(`${domain}.enable`);
    }

    await browser.send('Network.setCacheDisabled', { cacheDisabled: true });
    await browser.send('Emulation.setDeviceMetricsOverride', { ...VIEWPORT, deviceScaleFactor: 1, mobile: false });
    page = watchPage(browser, row);
    const token = signedToken(jwtKey, { sub: 'reader', role: 'Reader', exp: Math.floor(Date.now() / 1000) + 3600 });
    await signIn(row, browser, dashboardUrl, dashboardPath, token);

    let screensStartedAt;
    const screenProblems = [];
    const idleRequests = [];
    await check(CHECKS.screens, 'the seven screens open with no console error and no unexpected error status', async () => {
      await untilStored(browser, dashboardUrl, traces);
      screensStartedAt = new Date().toISOString();

      for (const screen of SCREENS) {
        const url = `${dashboardUrl}${screen.path(traces)}`;
        try {
          await visitScreen(browser, page, url, screen.ready);
          await delay(IDLE_SETTLE_MS);
          const windowStart = Date.now();
          await delay(IDLE_WINDOW_MS);
          idleRequests.push(...page.requestsSince(windowStart).map((request) => `${screen.name}: ${request}`));
          screenProblems.push(...page.problems().map((problem) => `${screen.name}: ${problem}`));
        } catch (error) {
          screenProblems.push(`${screen.name}: ${error.message}`, ...page.problems().map((problem) => `${screen.name}: ${problem}`));
          if (row.knownFailure !== undefined) {
            break;
          }
        }
      }

      if (screenProblems.length > 0) {
        throw new Error(screenProblems.join('\n'));
      }
    });

    await check(CHECKS.idle, `a screen left alone asks nothing for ${IDLE_WINDOW_MS / 1000} s`, async () => {
      if (idleRequests.length > 0) {
        throw new Error(`${idleRequests.length} requests while nobody used the panel:\n${idleRequests.slice(0, 20).join('\n')}`);
      }
    });

    await check(CHECKS.recording, 'the requests of the dashboard are not recorded, and a 404 of the app is', async () => {
      const missing = await fetch(`${appUrl}/missing-page`);
      await missing.text();
      if (missing.status !== 404) {
        throw new Error(`GET ${appPath}/missing-page answered ${missing.status}, and a 404 was expected`);
      }

      if (screensStartedAt === undefined) {
        throw new Error('the screens were never visited, so there is nothing to compare');
      }

      await until('the 404 of the app was never recorded', async () => (await storedTraces(browser, dashboardUrl, screensStartedAt)).items.length > 0);
      await delay(LATE_WRITE_MS);
      const stored = await storedTraces(browser, dashboardUrl, screensStartedAt);
      const recorded = stored.items.map((item) => `${item.method} ${item.routeTemplate} ${item.httpStatus}`);
      if (recorded.length !== 1 || recorded[0] !== 'GET (unmatched) 404') {
        throw new Error(`the traces that started after the first screen opened are: ${recorded.join(' | ')}`);
      }
    });

    await check(CHECKS.dates, 'dates without a time zone in from and to answer 200', async () => {
      const from = new Date(Date.now() - 86_400_000).toISOString().slice(0, 19);
      const to = new Date(Date.now() + 3_600_000).toISOString().slice(0, 19);
      const refused = [];
      for (const route of DATE_FILTERED_ROUTES) {
        const answer = await fetchInPage(browser, `${dashboardUrl}${route}?from=${from}&to=${to}`);
        if (answer.status !== 200) {
          refused.push(`${route} answered ${answer.status}`);
        }
      }

      if (refused.length > 0) {
        throw new Error(refused.join('\n'));
      }
    });

    await check(CHECKS.writes, writesTitleOf(row), async () => {
      const mayWrite = !onlyReads(row);
      const problems = [];
      const config = JSON.parse((await fetchInPage(browser, `${dashboardUrl}/api/config`)).text);
      if (config.writeAllowed !== mayWrite) {
        problems.push(`GET /api/config says writeAllowed ${config.writeAllowed}`);
      }

      await visitScreen(browser, page, `${dashboardUrl}/history`, READY.history);
      const labels = await browser.evaluate("[...document.querySelectorAll('app-history button')].map((button) => button.textContent.trim())");
      const shown = labels.filter((label) => WRITE_BUTTON_LABELS.includes(label));
      if (shown.length !== (mayWrite ? 2 : 0)) {
        problems.push(`the History shows these write buttons: ${shown.join(', ') || 'none'}`);
      }

      if (hasWritePolicy(row)) {
        const marked = await fetchInPage(browser, `${dashboardUrl}/api/deploys`, {
          method: 'POST',
          headers: { 'content-type': 'application/json' },
          body: JSON.stringify({ label: 'matrix' }),
        });
        const deleted = await fetchInPage(browser, `${dashboardUrl}/api/traces`, { method: 'DELETE' });
        for (const [name, answer] of [['POST /api/deploys', marked], ['DELETE /api/traces', deleted]]) {
          const refused = answer.status === 403 && answer.type.includes('application/problem+json');
          const took = answer.status >= 200 && answer.status < 300;
          if (mayWrite ? !took : !refused) {
            problems.push(`${name} answered ${answer.status} ${answer.type}`);
          }
        }

        if (mayWrite) {
          traces = await sendTraffic(appUrl);
          await untilStored(browser, dashboardUrl, traces);
        }
      }

      if (problems.length > 0) {
        throw new Error(problems.join('\n'));
      }
    });

    if (signsInWithCookie(row)) {
      await check(CHECKS.session, 'after the session ends, a click on the menu leads to the login page', async () => {
        await visitScreen(browser, page, `${dashboardUrl}/runner`, READY.runner);
        const ended = await fetchInPage(browser, `${browserOrigin}${appPath}/session/end`, { method: 'POST' });
        if (ended.status !== 204) {
          throw new Error(`POST ${appPath}/session/end answered ${ended.status}`);
        }

        await browser.evaluate(clickMenu('/history'));
        await until('a click on History after the session ended did not reach the login page', () => browser.evaluate("location.pathname.endsWith('/login')"), LOGIN_WAIT_MS);
        await browser.evaluate("document.querySelector('form').submit()");
        await until('signing in again did not open History', () => browser.evaluate(`location.pathname.endsWith('/history') && ${READY.history}`));
      });
    }

    await check(CHECKS.restart, 'after the app restarts with the tab open, a click on the menu opens the screen', async () => {
      if (signsInWithCookie(row)) {
        await signIn(row, browser, dashboardUrl, dashboardPath, token, { maySkipTheLogin: true });
      }

      await visitScreen(browser, page, `${dashboardUrl}/history`, READY.history);
      await application.stop();
      application = startApplication(dll, { environment, variables }, appPort);
      await untilReady(appClient, application, '/ready');
      await traceIdOf(appUrl, '/orders/1');
      await browser.evaluate(clickMenu('/components'));
      await until('a click on Components after the restart did not open it', () => browser.evaluate(`location.pathname.endsWith('/components') && ${READY.components}`));
    });
  } catch (error) {
    results.push({ id: 'setup', passed: false });
    lines.push(`FAIL matrix:row-${row.id} could not run its checks: ${error.message}`);
    setupFailure = { appLog: application.logTail() };
  } finally {
    await browser?.close();
    await proxy?.close();
    await application.stop();
  }

  return { row, results, lines, browserProblems: page?.everyProblem() ?? [], setupFailure };
}

function writesTitleOf(row) {
  if (onlyReads(row)) {
    return 'a user who only reads sees no write button and the API refuses the write';
  }

  return hasWritePolicy(row)
    ? 'a user the write policy lets in sees the two write buttons and the API takes the write'
    : 'with no write policy, the user sees the two write buttons';
}

async function untilStored(browser, dashboardUrl, traces) {
  await until('the traffic sent to the app was not stored', async () => {
    const stored = await storedTraces(browser, dashboardUrl);
    return traces.all.every((traceId) => stored.items.some((item) => item.traceId === traceId));
  });
}

async function runRows(rows, parallel, run, report) {
  const queue = [...rows];
  const outcomes = [];
  const worker = async () => {
    for (let row = queue.shift(); row !== undefined; row = queue.shift()) {
      const started = Date.now();
      const outcome = { ...(await run(row)), seconds: Math.round((Date.now() - started) / 1000) };
      outcomes.push(outcome);
      report(outcome);
    }
  };
  await Promise.all(Array.from({ length: Math.min(parallel, rows.length) }, worker));
  return outcomes;
}

function reportRow({ row, results, lines, browserProblems, setupFailure, seconds }) {
  const verdict = verdictOf(row, results, browserProblems);
  const output = [`\n${describeRow(row)}, ${seconds} s`, ...lines.map((line) => `  ${line}`)];
  if (setupFailure !== undefined) {
    output.push(`     browser: ${browserProblems.slice(-10).join('\n              ') || 'no error'}`);
  }

  if (verdict === 'known-failure') {
    output.push(`  KNOWN FAILURE matrix:row-${row.id}: ${row.knownFailure.defect}`);
  } else if (verdict === 'known-failure-passed') {
    output.push(`  FAIL matrix:row-${row.id} passes now, so take its known failure out of ROWS: ${row.knownFailure.defect}`);
  } else if (verdict === 'failed' && row.knownFailure !== undefined) {
    output.push(`  FAIL matrix:row-${row.id} failed, but not with the known failure: ${row.knownFailure.defect}`);
  }

  if (verdict === 'failed' && setupFailure !== undefined) {
    output.push(`     app log:\n${setupFailure.appLog}`);
  }

  console.log(output.join('\n'));
}

function describeRow(row) {
  return `row ${row.id} (${row.address}, ${row.access}, ${row.storage}, ${row.framework}${row.environment ? `, ${row.environment}` : ''})`;
}

async function main() {
  const options = parseArguments(process.argv.slice(2));
  options.browser ??= await findBrowser();
  const rows = selectRows(options.rows, options.parallel);
  const outcomes = await runRows(rows, options.parallel, (row) => runRow(row, options), reportRow);
  const verdicts = outcomes.map((outcome) => verdictOf(outcome.row, outcome.results, outcome.browserProblems));
  const count = (verdict) => verdicts.filter((each) => each === verdict).length;
  console.log(`\nSUMMARY matrix passed=${count('passed')} known-failures=${count('known-failure')} of ${outcomes.length} rows`);
  process.exit(count('failed') + count('known-failure-passed') > 0 ? 1 : 0);
}

function parseArguments(argumentList) {
  const options = { sandbox: false, parallel: DEFAULT_PARALLEL_ROWS };
  for (let index = 0; index < argumentList.length; index++) {
    const name = argumentList[index];
    if (name === '--sandbox') {
      options.sandbox = true;
      continue;
    }

    const value = argumentList[++index];
    if (name === '--app') {
      options.app = resolve(value);
    } else if (name === '--postgres' || name === '--sqlserver') {
      options[name.slice(2)] = value;
    } else if (name === '--rows') {
      options.rows = value.split(',').map(Number);
    } else if (name === '--parallel') {
      options.parallel = Number(value);
    } else if (name === '--browser') {
      options.browser = value;
    } else {
      throw new Error(
        `Unknown argument "${name}". Use --app <built matrix app folder> [--postgres <connection string>] [--sqlserver <connection string>] [--rows 1,3,7] [--parallel <n>] [--browser <path>] [--sandbox].`,
      );
    }
  }

  if (!options.app) {
    throw new Error('Pass --app, the folder where build-matrix-app.mjs built the matrix app.');
  }

  return options;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  await main();
}
