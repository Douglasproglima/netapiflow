import { spawn } from 'node:child_process';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const RUN_TIMEOUT_MS = 120_000;
const WITHOUT_TRACEPARENT = 'without-traceparent';
const NOT_RECORDED = 'traceparent-00';
const RECORDED = 'traceparent-01';
const EXCLUDED = 'excluded';
const OUTSIDE_A_STEP = 'outside-a-step';
const GROUPS = [WITHOUT_TRACEPARENT, NOT_RECORDED, RECORDED, EXCLUDED, OUTSIDE_A_STEP];
const TRACED_GROUPS = [WITHOUT_TRACEPARENT, NOT_RECORDED, RECORDED];

export const RUNTIMES = [
  { label: '.NET 8', folder: 'net8.0', major: 8, env: {} },
  { label: '.NET 10', folder: 'net10.0', major: 10, env: {} },
  { label: 'runtime 11', folder: 'net10.0', major: 11, env: { DOTNET_ROLL_FORWARD: 'LatestMajor' } },
];

const everyTracedGroup = (fields) => Object.fromEntries(TRACED_GROUPS.map((group) => [group, fields]));

const EXPORT = {
  new: {
    [WITHOUT_TRACEPARENT]: { stepsExported: 'all', httpClientExported: 'all', serverExported: 0, outgoingRecorded: 'all' },
    [NOT_RECORDED]: { stepsExported: 0, httpClientExported: 0, outgoingRecorded: 0 },
    [RECORDED]: { stepsExported: 'all', httpClientExported: 'all', outgoingRecorded: 'all' },
    [EXCLUDED]: { stepsExported: 0, outgoingRecorded: 0 },
    serverSpans: 0,
  },
  old: {
    [WITHOUT_TRACEPARENT]: { stepsExported: 'all', httpClientExported: 'all', serverExported: 0, outgoingRecorded: 'all' },
    [NOT_RECORDED]: { stepsExported: 'all', outgoingRecorded: 'all' },
    [RECORDED]: { stepsExported: 'all', httpClientExported: 'all', outgoingRecorded: 'all' },
    [EXCLUDED]: { stepsExported: 0, outgoingRecorded: 0 },
    serverSpans: 0,
  },
};

const INSTRUMENTATION_AT_TEN_PERCENT = {
  new: {
    [WITHOUT_TRACEPARENT]: { stepsExported: 'not-all', stepsWithoutTheirServer: 0, serversWithoutTheirSteps: 0, outgoingDifferentFromTheServer: 0, orphans: 0 },
    [NOT_RECORDED]: { stepsExported: 0, serverExported: 0, outgoingRecorded: 0 },
    [RECORDED]: { stepsExported: 'all', serverExported: 'all', outgoingRecorded: 'all', orphans: 0 },
    [EXCLUDED]: { stepsWithoutTheirServer: 0 },
  },
  old: {
    [WITHOUT_TRACEPARENT]: { stepsExported: 'all', outgoingRecorded: 'all', stepsWithoutTheirServer: 'some' },
    [NOT_RECORDED]: { stepsExported: 'all', serverExported: 0, outgoingRecorded: 'all' },
    [RECORDED]: { stepsExported: 'all', serverExported: 'all', outgoingRecorded: 'all', orphans: 0 },
    [EXCLUDED]: { stepsWithoutTheirServer: 0 },
  },
};

export const MONTAGES = [
  {
    id: 'no-otel',
    title: 'Without OpenTelemetry, a call out carries the mark that came in, and NetApiFlow never turns on the recorded one',
    new: { [WITHOUT_TRACEPARENT]: { outgoingRecorded: 0 }, [NOT_RECORDED]: { outgoingRecorded: 0 }, [RECORDED]: { outgoingRecorded: 'all' }, [EXCLUDED]: { outgoingRecorded: 0 } },
    old: { ...everyTracedGroup({ outgoingRecorded: 'all' }), [EXCLUDED]: { outgoingRecorded: 0 } },
  },
  {
    id: 'no-otel-without-log-providers',
    title: 'Without OpenTelemetry and without a log provider, the request is still traced and no call out is marked recorded',
    new: { ...everyTracedGroup({ outgoingRecorded: 0 }), [EXCLUDED]: { outgoingRecorded: 0 } },
    old: { ...everyTracedGroup({ outgoingRecorded: 'all' }), [EXCLUDED]: { outgoingRecorded: 0 } },
  },
  {
    id: 'export',
    title: 'AddNetApiFlowOtlpExport alone exports the steps of every traced request, and a traceparent that says not to record is respected',
    ...EXPORT,
  },
  {
    id: 'export-without-log-providers',
    title: 'With no server Activity, the first step is the root and the sampler of the app decides, by default as before',
    new: { ...everyTracedGroup({ stepsExported: 'all', outgoingRecorded: 'all' }), [EXCLUDED]: { stepsExported: 'same' }, serverSpans: 0 },
    old: { ...everyTracedGroup({ stepsExported: 'all', outgoingRecorded: 'all' }), [EXCLUDED]: { stepsExported: 'same' }, serverSpans: 0 },
  },
  {
    id: 'source-without-instrumentation',
    title: 'AddNetApiFlowSource without the ASP.NET Core instrumentation still exports the steps, as the README promises',
    new: {
      [WITHOUT_TRACEPARENT]: { stepsExported: 'all', serverExported: 0, outgoingRecorded: 'all' },
      [NOT_RECORDED]: { stepsExported: 0, outgoingRecorded: 0 },
      [RECORDED]: { stepsExported: 'all', outgoingRecorded: 'all' },
      [EXCLUDED]: { stepsExported: 0 },
      serverSpans: 0,
    },
    old: { ...everyTracedGroup({ stepsExported: 'all', outgoingRecorded: 'all' }), [EXCLUDED]: { stepsExported: 0 }, serverSpans: 0 },
  },
  {
    id: 'source-without-log-providers-at-10-percent',
    title: 'With no server Activity, the sampler of the app decides the root step, and the call out carries its decision',
    new: { ...everyTracedGroup({ stepsExported: 'not-all', outgoingDifferentFromTheSteps: 0 }), [EXCLUDED]: { outgoingDifferentFromTheSteps: 0 }, serverSpans: 0 },
    old: { ...everyTracedGroup({ stepsExported: 'all', outgoingRecorded: 'all' }), [EXCLUDED]: { outgoingDifferentFromTheSteps: 0 }, serverSpans: 0 },
  },
  {
    id: 'source-with-instrumentation-at-10-percent',
    title: 'With the ASP.NET Core instrumentation at 10%, the steps follow the request the sampler chose, with no orphan',
    ...INSTRUMENTATION_AT_TEN_PERCENT,
  },
  {
    id: 'readme',
    title: 'The recipe of the README exports the SERVER span, the steps and the outbound call, and respects a traceparent that says not to record',
    new: {
      [WITHOUT_TRACEPARENT]: { stepsExported: 'all', serverExported: 'all', httpClientExported: 'all', orphans: 0, outgoingRecorded: 'all' },
      [NOT_RECORDED]: { stepsExported: 0, serverExported: 0, httpClientExported: 0, outgoingRecorded: 0 },
      [RECORDED]: { stepsExported: 'all', serverExported: 'all', orphans: 0, outgoingRecorded: 'all' },
      [EXCLUDED]: { stepsWithoutTheirServer: 0 },
    },
    old: {
      [WITHOUT_TRACEPARENT]: { stepsExported: 'all', serverExported: 'all', httpClientExported: 'all', orphans: 0, outgoingRecorded: 'all' },
      [NOT_RECORDED]: { stepsExported: 'all', serverExported: 0, outgoingRecorded: 'all' },
      [RECORDED]: { stepsExported: 'all', serverExported: 'all', orphans: 0, outgoingRecorded: 'all' },
      [EXCLUDED]: { stepsWithoutTheirServer: 0 },
    },
  },
  {
    id: 'separate-provider-at-10-percent',
    title: 'With a separate tracer provider that samples the requests at 10%, the exported steps follow its decision',
    ...INSTRUMENTATION_AT_TEN_PERCENT,
  },
  {
    id: 'source-tracking-calls-out',
    title: 'With nothing deciding, a call out that NetApiFlow tracks outside any step is still exported and marked recorded, as before',
    new: {
      [WITHOUT_TRACEPARENT]: { stepsExported: 'all', httpClientExported: 'all', serverExported: 0, outgoingRecorded: 'all' },
      [NOT_RECORDED]: { stepsExported: 0, httpClientExported: 0, outgoingRecorded: 0 },
      [RECORDED]: { stepsExported: 'all', httpClientExported: 'all', outgoingRecorded: 'all' },
      [EXCLUDED]: { stepsExported: 0 },
      [OUTSIDE_A_STEP]: { traced: 'all', httpClientExported: 'all', outgoingRecorded: 'all' },
      serverSpans: 0,
    },
    old: {
      ...everyTracedGroup({ stepsExported: 'all', httpClientExported: 'all', outgoingRecorded: 'all' }),
      [EXCLUDED]: { stepsExported: 0 },
      [OUTSIDE_A_STEP]: { traced: 'all', httpClientExported: 'all', outgoingRecorded: 'all' },
      serverSpans: 0,
    },
  },
  {
    id: 'raw-listener-propagation-data',
    title: 'A listener of the server source that answers PropagationData decides, and no step is exported, while a request it records is exported',
    new: {
      [WITHOUT_TRACEPARENT]: { stepsExported: 0, outgoingRecorded: 0 },
      [NOT_RECORDED]: { stepsExported: 0, outgoingRecorded: 0 },
      [RECORDED]: { stepsExported: 'all', outgoingRecorded: 'all' },
      [EXCLUDED]: { stepsExported: 0 },
      serverSpans: 0,
    },
    old: { ...everyTracedGroup({ stepsExported: 'all', outgoingRecorded: 'all' }), [EXCLUDED]: { stepsExported: 0 }, serverSpans: 0 },
  },
  {
    id: 'raw-listener-none',
    title: 'A listener of the server source that answers None decides nothing, and the export behaves as with no listener',
    ...EXPORT,
  },
];

export const CHECK_IDS = MONTAGES.map((montage) => `sampling:${montage.id}`);

export function expectationProblems(expected, result, other) {
  const problems = [];
  for (const group of GROUPS) {
    const fields = { ...(TRACED_GROUPS.includes(group) ? { traced: 'all' } : {}), ...(expected[group] ?? {}) };
    const summary = result.groups[group];
    for (const [field, wanted] of Object.entries(fields)) {
      const actual = summary[field];
      const problem = fieldProblem(wanted, actual, summary.requests, other?.groups[group]?.[field]);
      if (problem !== undefined) {
        problems.push(`${group}: ${field} is ${actual} of ${summary.requests}, expected ${problem}`);
      }
    }
  }

  if (expected.serverSpans !== undefined && result.serverSpans !== expected.serverSpans) {
    problems.push(`serverSpans is ${result.serverSpans}, expected ${expected.serverSpans}`);
  }

  return problems;
}

function fieldProblem(wanted, actual, requests, otherSide) {
  if (wanted === 'all') {
    return actual === requests ? undefined : `all ${requests}`;
  }

  if (wanted === 'not-all') {
    return actual < requests ? undefined : `fewer than ${requests}`;
  }

  if (wanted === 'some') {
    return actual > 0 ? undefined : 'at least one';
  }

  if (wanted === 'same') {
    return actual === otherSide ? undefined : `the same as the other build (${otherSide})`;
  }

  return actual === wanted ? undefined : `${wanted}`;
}

function runApp(dll, montage, runtime) {
  return new Promise((resolvePromise, reject) => {
    const child = spawn('dotnet', [dll, montage], { cwd: resolve(dll, '..'), env: { ...process.env, ...runtime.env } });
    let output = '';
    let errors = '';
    const timer = setTimeout(() => child.kill(), RUN_TIMEOUT_MS);
    child.stdout.on('data', (chunk) => {
      output += chunk;
    });
    child.stderr.on('data', (chunk) => {
      errors += chunk;
    });
    child.on('error', reject);
    child.on('close', (code) => {
      clearTimeout(timer);
      const line = output.split(/\r?\n/).reverse().find((text) => text.startsWith('{'));
      if (code !== 0 || line === undefined) {
        reject(new Error(`${dll} ${montage} exited with ${code} and printed no result.\n${output}\n${errors}`));
        return;
      }

      resolvePromise(JSON.parse(line));
    });
  });
}

function oneLine(result) {
  const outside = result.groups[OUTSIDE_A_STEP];
  return [
    ...TRACED_GROUPS.map((group) => {
      const summary = result.groups[group];
      return `${group} steps ${summary.stepsExported}/${summary.requests} server ${summary.serverExported} out-01 ${summary.outgoingRecorded}`;
    }),
    `${OUTSIDE_A_STEP} http ${outside.httpClientExported}/${outside.requests} out-01 ${outside.outgoingRecorded}`,
  ].join(' | ');
}

export function parseArguments(argumentList) {
  const options = {};
  for (let index = 0; index < argumentList.length; index += 2) {
    const name = argumentList[index];
    if (name !== '--new-app' && name !== '--old-app') {
      throw new Error(`Unknown argument "${name}". Use --new-app <folder> --old-app <folder>.`);
    }

    options[name === '--new-app' ? 'newApp' : 'oldApp'] = resolve(argumentList[index + 1]);
  }

  if (!options.newApp || !options.oldApp) {
    throw new Error('Pass --new-app <folder> and --old-app <folder>, each with the sampling app built in bin/Release.');
  }

  return options;
}

async function main() {
  const options = parseArguments(process.argv.slice(2));
  const failures = [];
  let runs = 0;
  for (const runtime of RUNTIMES) {
    for (const montage of MONTAGES) {
      const dllOf = (app) => join(app, 'bin', 'Release', runtime.folder, 'SamplingApp.dll');
      const [fresh, published] = await Promise.all([runApp(dllOf(options.newApp), montage.id, runtime), runApp(dllOf(options.oldApp), montage.id, runtime)]);
      for (const [side, result, other] of [['new', fresh, published], ['old', published, fresh]]) {
        runs++;
        const major = Number(result.runtime.split('.')[0]);
        const problems = major === runtime.major ? expectationProblems(montage[side], result, other) : [`ran on ${result.runtime}, not on ${runtime.label}: install it`];
        const label = `${runtime.label} ${montage.id} ${side === 'new' ? 'this build' : 'published'}`;
        console.log(`${problems.length === 0 ? 'ok  ' : 'FAIL'} ${label}: ${oneLine(result)}`);
        if (problems.length > 0) {
          failures.push(`${label} (${montage.title}):\n  ${problems.join('\n  ')}`);
        }
      }
    }
  }

  console.log(`\n${runs - failures.length} of ${runs} runs behaved as expected, on ${RUNTIMES.map((runtime) => runtime.label).join(', ')}.`);
  if (failures.length > 0) {
    console.error(`\n${failures.join('\n\n')}`);
    process.exit(1);
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  await main();
}
