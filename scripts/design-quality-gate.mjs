import { spawnSync } from 'node:child_process';
import { appendFileSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { delay, freePort } from './app-harness.mjs';
import { findBrowser, openBrowser } from './browser-session.mjs';
import { startStaticServer, tracesOfManifest } from './verify-built-demo.mjs';

const MANIFEST_PATH = 'assets/demo-fixtures/manifest.json';
const BLOCKING_RULES = ['low-contrast', 'undersized-ui-text'];
const MIN_DRAWN_HTML_LENGTH = 1000;
const DRAW_TIMEOUT_MS = 30_000;
const SETTLE_MS = 1_500;
const POLL_MS = 500;
const DETECTOR_TIMEOUT_MS = 180_000;
const DETECTOR_ATTEMPTS = 2;

export const COMBOS = [
  { dark: true, width: 1440, height: 900 },
  { dark: false, width: 1440, height: 900 },
  { dark: true, width: 390, height: 844 },
  { dark: false, width: 390, height: 844 },
];

const SCREENS = [
  { name: 'flow', path: (traceId) => `/?trace=${traceId}` },
  { name: 'history', path: () => '/history' },
  { name: 'components', path: () => '/components' },
  { name: 'insights', path: () => '/insights' },
  { name: 'architecture', path: () => '/architecture' },
  { name: 'runner', path: () => '/runner' },
];

const PROBE_EXPRESSION = `JSON.stringify({
  width: innerWidth,
  prefersDark: matchMedia('(prefers-color-scheme: dark)').matches,
  appHtmlLength: document.querySelector('app-root')?.innerHTML.length ?? 0
})`;

export function classifyFindings(findings) {
  return {
    blocking: findings.filter((finding) => BLOCKING_RULES.includes(finding.antipattern)),
    warnings: findings.filter((finding) => !BLOCKING_RULES.includes(finding.antipattern)),
  };
}

export function parseDetectorOutput(stdout) {
  let parsed;
  try {
    parsed = JSON.parse(stdout);
  } catch {
    parsed = undefined;
  }

  if (!Array.isArray(parsed)) {
    throw new Error(`The detector did not print a JSON list: ${String(stdout).trim().slice(0, 200) || '(empty)'}`);
  }

  return parsed;
}

export function problemsOfProbe(probe, expected) {
  const problems = [];
  if (probe.width !== expected.width) {
    problems.push(`the page is ${probe.width} px wide, not ${expected.width}`);
  }

  if (probe.prefersDark !== expected.dark) {
    problems.push(`the page is in the ${probe.prefersDark ? 'dark' : 'light'} theme, not the ${expected.dark ? 'dark' : 'light'} one`);
  }

  if (probe.appHtmlLength <= MIN_DRAWN_HTML_LENGTH) {
    problems.push(`the page drew only ${probe.appHtmlLength} characters of HTML, so a zero of the detector would mean nothing`);
  }

  return problems;
}

async function untilDrawn(browser) {
  const deadline = Date.now() + DRAW_TIMEOUT_MS;
  let probe = JSON.parse(await browser.evaluate(PROBE_EXPRESSION));
  while (probe.appHtmlLength <= MIN_DRAWN_HTML_LENGTH && Date.now() < deadline) {
    await delay(POLL_MS);
    probe = JSON.parse(await browser.evaluate(PROBE_EXPRESSION));
  }

  await delay(SETTLE_MS);
  return JSON.parse(await browser.evaluate(PROBE_EXPRESSION));
}

function runDetector({ clientAppDirectory, debuggingPort, target }) {
  let failure;
  for (let attempt = 1; attempt <= DETECTOR_ATTEMPTS; attempt++) {
    const run = spawnSync(`npx impeccable detect --json --cdp ${debuggingPort} --target "${target}"`, {
      cwd: clientAppDirectory,
      encoding: 'utf8',
      shell: true,
      timeout: DETECTOR_TIMEOUT_MS,
    });
    try {
      return parseDetectorOutput(run.stdout ?? '');
    } catch (error) {
      failure = new Error(`${error.message} (exit ${run.status}, stderr: ${String(run.stderr ?? '').trim().slice(0, 200) || '(empty)'})`);
      console.warn(`The detector failed on attempt ${attempt} of ${DETECTOR_ATTEMPTS} for ${target}: ${failure.message}`);
    }
  }

  throw failure;
}

function countByRule(findings) {
  const counts = new Map();
  for (const finding of findings) {
    counts.set(finding.antipattern, (counts.get(finding.antipattern) ?? 0) + 1);
  }

  return [...counts].map(([rule, count]) => `${rule} ${count}`).join(', ');
}

function describeRun({ screen, combo, probe, blocking, warnings, problems }) {
  const where = `${screen} ${combo.dark ? 'dark' : 'light'} ${combo.width}x${combo.height}`;
  const proof = probe ? `probe width ${probe.width}, dark ${probe.prefersDark}, app html ${probe.appHtmlLength}` : 'no probe';
  if (problems.length > 0) {
    return { where, failed: true, line: `INVALID ${where}: ${problems.join('; ')} (${proof})` };
  }

  const blockers = blocking.length > 0 ? `BLOCKED by ${countByRule(blocking)}` : 'no blocker';
  const warned = warnings.length > 0 ? `, warnings: ${countByRule(warnings)}` : '';
  return { where, failed: blocking.length > 0, line: `${blocking.length > 0 ? 'FAIL' : 'OK  '} ${where}: ${blockers}${warned} (${proof})` };
}

async function main() {
  const options = parseArguments(process.argv.slice(2));
  const manifest = JSON.parse(await readFile(join(options.directory, MANIFEST_PATH), 'utf8'));
  const [traceId] = tracesOfManifest(manifest);
  if (traceId === undefined) {
    throw new Error(`The manifest ${MANIFEST_PATH} lists no trace, so the flow screen cannot be opened.`);
  }

  const server = await startStaticServer(options.directory);
  const debuggingPort = await freePort();
  const executablePath = options.browser ?? (await findBrowser());
  console.log(`browser: ${executablePath}`);
  const browser = await openBrowser({
    executablePath,
    port: debuggingPort,
    profileDirectory: options.profileDirectory,
    sandbox: options.sandbox,
  });

  const runs = [];
  try {
    await browser.send('Page.enable');
    await browser.send('Runtime.enable');
    for (const combo of COMBOS) {
      await browser.send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-color-scheme', value: combo.dark ? 'dark' : 'light' }] });
      await browser.send('Emulation.setDeviceMetricsOverride', { width: combo.width, height: combo.height, deviceScaleFactor: 1, mobile: false });
      for (const screen of SCREENS) {
        const path = screen.path(traceId);
        await browser.send('Page.navigate', { url: `${server.url}${path}` });
        const probe = await untilDrawn(browser);
        const problems = problemsOfProbe(probe, combo);
        let findings = [];
        if (problems.length === 0) {
          try {
            findings = runDetector({ clientAppDirectory: options.clientApp, debuggingPort, target: `${new URL(server.url).host}${path}` });
          } catch (error) {
            problems.push(error.message);
          }
        }

        const { blocking, warnings } = classifyFindings(findings);
        const run = describeRun({ screen: screen.name, combo, probe, blocking, warnings, problems });
        runs.push({ ...run, blocking, warnings });
        console.log(run.line);
      }
    }
  } finally {
    await browser.close();
    await server.close();
  }

  const failedRuns = runs.filter((run) => run.failed);
  const summary = [
    `design-quality: ${runs.length - failedRuns.length} of ${runs.length} runs without a blocker (low-contrast and undersized-ui-text block, every other rule is a warning)`,
    ...runs.map((run) => `- ${run.line}`),
  ].join('\n');
  console.log(`\n${summary.split('\n')[0]}`);
  if (process.env.GITHUB_STEP_SUMMARY) {
    appendFileSync(process.env.GITHUB_STEP_SUMMARY, `${summary}\n`);
  }

  if (failedRuns.length > 0) {
    process.exit(1);
  }
}

function parseArguments(argumentList) {
  const options = { sandbox: false };
  for (let index = 0; index < argumentList.length; index++) {
    const name = argumentList[index];
    if (name === '--sandbox') {
      options.sandbox = true;
      continue;
    }

    const value = argumentList[++index];
    if (name === '--directory') {
      options.directory = resolve(value);
    } else if (name === '--client-app') {
      options.clientApp = resolve(value);
    } else if (name === '--browser') {
      options.browser = value;
    } else if (name === '--profile-directory') {
      options.profileDirectory = resolve(value);
    } else {
      throw new Error(`Unknown argument "${name}". Use --directory <dist/demo/browser> --client-app <ClientApp folder> [--browser <path>] [--profile-directory <folder>] [--sandbox].`);
    }
  }

  if (!options.directory || !options.clientApp) {
    throw new Error('Pass --directory, the folder of the built demo (dist/demo/browser), and --client-app, the folder where the detector is installed.');
  }

  return options;
}

if (import.meta.url === pathToFileURL(process.argv[1]).href) {
  await main();
}
