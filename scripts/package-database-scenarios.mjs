import { randomBytes } from 'node:crypto';
import { join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { clientFor, delay, freePort, startApplication, untilReady } from './app-harness.mjs';

const TRACE_ID_HEADER = 'x-netapiflow-traceid';
const READY_PATH = '/ready';
const STORED_TIMEOUT_MS = 20_000;
const SEVERAL_COMMANDS_SPAN_COUNT = 5;
const EXPECTED_COMMANDS = ['SELECT users', 'SELECT orders', 'SELECT users'];
const TABLES_IN_ORDER = ['users', 'orders', 'users'];

const repoRoot = join(fileURLToPath(new URL('.', import.meta.url)), '..');

export const KINDS = {
  postgres: {
    component: 'Npgsql',
    tableQualifier: '',
    controller: 'PostgresController',
  },
  sqlserver: {
    component: 'SqlClient',
    tableQualifier: 'dbo.',
    controller: 'SqlServerController',
  },
};

export const SCENARIOS = [
  { id: 'several-commands', title: 'several commands in one method record one step each, under the controller, with the SQL and without moving the current activity' },
  { id: 'filters', title: 'the list of traces filters by status and by a route written without the constraint the trace was saved with' },
  { id: 'restart', title: 'the traces recorded before a restart of the host are listed again, with their steps' },
  { id: 'schema-script', title: 'the script that GetSchemaScript returns is enough for AutoCreateSchema = false', onlyFor: 'new' },
  { id: 'duplicate-key', title: 'a save that breaks a unique key has one error origin, the command', onlyFor: 'new' },
  { id: 'client-aborts-a-command', title: 'a command the client aborts ends as Cancelled, in its step and in its trace', onlyFor: 'new', onlyKind: 'sqlserver' },
  { id: 'client-aborts-a-save', title: 'a SaveChangesAsync the client aborts leaves every step and the trace Cancelled', onlyFor: 'new', onlyKind: 'sqlserver' },
  { id: 'minimal-api-client-aborts-a-command', title: 'the Endpoint step of a Minimal API request is kept when the client aborts its command', onlyFor: 'new', onlyKind: 'sqlserver' },
];

function applies(scenario, kind, label) {
  return (scenario.onlyFor === undefined || scenario.onlyFor === label) && (scenario.onlyKind === undefined || scenario.onlyKind === kind);
}

function scenarioCount() {
  return Object.keys(KINDS).flatMap((kind) => ['new', 'old'].flatMap((label) => SCENARIOS.filter((scenario) => applies(scenario, kind, label)))).length;
}

export const CHECK_IDS = Object.keys(KINDS).flatMap((kind) => SCENARIOS.filter((scenario) => applies(scenario, kind, scenario.onlyFor)).map((scenario) => `database:${kind}:${scenario.id}`));

class ScenarioFailure extends Error {}

function expect(condition, message) {
  if (!condition) {
    throw new ScenarioFailure(message);
  }
}

function variablesFor(kind, connection, prefix, extra = {}) {
  return {
    DATABASE_KIND: kind,
    DATABASE_CONNECTION: connection,
    DATABASE_TABLE_PREFIX: prefix,
    ...extra,
  };
}

async function startHost(dll, variables) {
  const port = await freePort();
  const application = startApplication(dll, { environment: 'Development', variables }, port);
  const app = clientFor(`http://127.0.0.1:${port}`);
  await untilReady(app, application, READY_PATH);
  return { app, application };
}

async function untilTraceStored(app, traceId, minimumSpans) {
  const deadline = Date.now() + STORED_TIMEOUT_MS;
  let lastSeen = 'no answer';
  while (Date.now() < deadline) {
    const answer = await app.get(`/flow/api/traces/${traceId}`);
    if (answer.status === 200) {
      const detail = JSON.parse(answer.text);
      if (detail.spans.length >= minimumSpans) {
        return detail;
      }

      lastSeen = `${detail.spans.length} steps`;
    } else {
      lastSeen = `HTTP ${answer.status}`;
    }

    await delay(250);
  }

  throw new ScenarioFailure(`the trace ${traceId} was not stored with ${minimumSpans} steps within ${STORED_TIMEOUT_MS} ms (last seen: ${lastSeen})`);
}

async function untilListed(app, traceIds) {
  const deadline = Date.now() + STORED_TIMEOUT_MS;
  while (Date.now() < deadline) {
    const listed = (await listTraces(app)).map((item) => item.traceId);
    if (traceIds.every((traceId) => listed.includes(traceId))) {
      return;
    }

    await delay(250);
  }

  throw new ScenarioFailure(`the traces ${traceIds.join(', ')} were not listed from the database within ${STORED_TIMEOUT_MS} ms`);
}

async function listTraces(app, query = '') {
  const answer = await app.get(`/flow/api/traces?pageSize=100${query}`);
  expect(answer.status === 200, `GET /flow/api/traces${query} answered ${answer.status}`);
  return JSON.parse(answer.text).items;
}

async function callAndGetTraceId(app, path, expectedStatus) {
  const answer = await app.get(path);
  expect(answer.status === expectedStatus, `GET ${path} answered ${answer.status}, expected ${expectedStatus}`);
  const traceId = answer.headers[TRACE_ID_HEADER];
  expect(Boolean(traceId), `GET ${path} answered without the ${TRACE_ID_HEADER} header`);
  return { traceId, body: answer.text };
}

function commandsOf(detail, kind) {
  return detail.spans.filter((span) => span.component === KINDS[kind].component).sort((first, second) => first.sequence - second.sequence);
}

function checkStatements(commands, kind) {
  const expectedSql = TABLES_IN_ORDER.map((table) => `SELECT count(*) FROM ${KINDS[kind].tableQualifier}${table}`);
  expect(
    JSON.stringify(commands.map((command) => command.tags?.sql)) === JSON.stringify(expectedSql),
    `the SQL of the steps is [${commands.map((command) => command.tags?.sql).join(' | ')}], expected [${expectedSql.join(' | ')}]`,
  );
}

export function checkStoredCommands(detail, kind) {
  const commands = commandsOf(detail, kind);
  expect(commands.length === EXPECTED_COMMANDS.length, 'the steps of the trace did not come back after the restart');
  checkStatements(commands, kind);
}

export function checkSeveralCommands(detail, kind, body) {
  const controller = detail.spans.find((span) => span.type === 'Controller');
  expect(controller !== undefined, `the trace has no Controller step, its steps are: ${detail.spans.map((span) => `${span.component}/${span.type}`).join(', ')}`);

  const commands = commandsOf(detail, kind);
  expect(
    JSON.stringify(commands.map((command) => command.operation)) === JSON.stringify(EXPECTED_COMMANDS),
    `the ${KINDS[kind].component} steps are [${commands.map((command) => command.operation).join(', ')}], expected one step for each of the three commands: [${EXPECTED_COMMANDS.join(', ')}]`,
  );
  expect(
    commands.every((command) => command.parentSpanId === controller.spanId && command.status === 'Success'),
    'a command step is not a successful child of the controller step',
  );
  checkStatements(commands, kind);

  const service = detail.spans.find((span) => span.component === 'Service');
  expect(service?.parentSpanId === controller.spanId, 'the step opened after the commands is not a child of the controller step');

  const seen = JSON.parse(body);
  const before = seen.find((entry) => entry.label === 'before');
  const moved = seen.filter((entry) => entry.label !== 'before' && (entry.id !== before.id || entry.isStopped !== false));
  expect(moved.length === 0, `the current activity of the caller changed after ${moved.map((entry) => entry.label).join(', ')}`);
}

export function checkMinimalApiClientAbortedCommand(detail, trace, kind) {
  const endpoint = detail.spans.find((span) => span.type === 'Endpoint');
  expect(endpoint !== undefined, `the trace has no Endpoint step, its steps are: ${detail.spans.map((span) => `${span.component}/${span.type}/${span.status}`).join(', ')}`);
  expect(endpoint.status === 'Cancelled', `the Endpoint step is ${endpoint.status}, expected Cancelled`);
  const commands = commandsOf(detail, kind);
  expect(commands.length === 1, `the trace has ${commands.length} ${KINDS[kind].component} steps, expected the one command the client aborted`);
  expect(commands[0].status === 'Cancelled', `the ${KINDS[kind].component} step of the aborted command is ${commands[0].status}, expected Cancelled`);
  expect(trace.status === 'Cancelled', `the trace is ${trace.status}, expected Cancelled`);
}

export function checkClientAbortedCommand(detail, trace, kind) {
  const commands = commandsOf(detail, kind);
  expect(commands.length === 1, `the trace has ${commands.length} ${KINDS[kind].component} steps, expected the one command the client aborted`);
  expect(commands[0].status === 'Cancelled', `the ${KINDS[kind].component} step of the aborted command is ${commands[0].status}, expected Cancelled`);
  const controller = detail.spans.find((span) => span.type === 'Controller');
  expect(controller?.status === 'Cancelled', `the Controller step is ${controller?.status}, expected Cancelled`);
  expect(trace.status === 'Cancelled', `the trace is ${trace.status}, expected Cancelled`);
}

export function checkClientAbortedSave(detail, trace) {
  const steps = () => detail.spans.map((span) => `${span.component}/${span.type}/${span.status}`).join(', ');
  const commands = detail.spans.filter((span) => span.component === 'EntityFrameworkCore');
  expect(commands.length === 1, `the trace has ${commands.length} EntityFrameworkCore steps, expected the one command the client aborted: ${steps()}`);
  expect(detail.spans.every((span) => span.status === 'Cancelled'), `every step should be Cancelled, the steps are: ${steps()}`);
  expect(trace.status === 'Cancelled', `the trace is ${trace.status}, expected Cancelled`);
}

export function checkDuplicateKey(detail, trace) {
  const steps = () => detail.spans.map((span) => `${span.component}/${span.status}${span.isErrorOrigin ? '/origin' : ''}`).join(', ');
  const origins = detail.spans.filter((span) => span.isErrorOrigin);
  expect(origins.length === 1 && origins[0].component === 'EntityFrameworkCore', `the one error origin should be the EntityFrameworkCore step: ${steps()}`);
  const controller = detail.spans.find((span) => span.type === 'Controller');
  expect(controller?.status === 'Error', `the Controller step is ${controller?.status}, expected Error: ${steps()}`);
  expect(trace.status === 'Error', `the trace is ${trace.status}, expected Error`);
}

async function checkDuplicateKeyHasOneOrigin(app, kind) {
  const { traceId } = await callAndGetTraceId(app, `/db/${kind}/duplicate-key`, 500);
  const detail = await untilTraceStored(app, traceId, 2);
  await untilListed(app, [traceId]);
  const [stored] = (await listTraces(app, '&status=Error')).filter((item) => item.traceId === traceId);
  expect(Boolean(stored), `the trace ${traceId} is not listed with status Error`);
  checkDuplicateKey(detail, stored);
}

async function untilAbortedTraceStored(app, route) {
  const deadline = Date.now() + STORED_TIMEOUT_MS;
  while (Date.now() < deadline) {
    const [item] = await listTraces(app, `&route=${encodeURIComponent(route)}`);
    if (item) {
      return item;
    }

    await delay(250);
  }

  throw new ScenarioFailure(`the aborted request to ${route} was not stored within ${STORED_TIMEOUT_MS} ms`);
}

async function abortTheCommandOf(app, route, waitRoute) {
  const sent = app.sendAndAbortLater({ path: route });
  const sentAnswer = await app.get(waitRoute);
  expect(sentAnswer.status === 200, `GET ${waitRoute} answered ${sentAnswer.status}`);
  await delay(500);
  sent.abort();
  return untilAbortedTraceStored(app, route);
}

async function checkClientAbortsACommand(app, kind) {
  const stored = await abortTheCommandOf(app, `/db/${kind}/waits`, `/db/${kind}/waits-until-the-command-is-sent`);
  checkClientAbortedCommand(await untilTraceStored(app, stored.traceId, 2), stored, kind);
}

async function checkClientAbortsASave(app, kind) {
  const stored = await abortTheCommandOf(app, `/db/${kind}/saves`, `/db/${kind}/saves-until-the-command-is-sent`);
  checkClientAbortedSave(await untilTraceStored(app, stored.traceId, 2), stored);
}

async function checkMinimalApiClientAbortsACommand(app, kind) {
  const stored = await abortTheCommandOf(app, `/db/${kind}/minimal-waits`, `/db/${kind}/minimal-waits-until-the-command-is-sent`);
  checkMinimalApiClientAbortedCommand(await untilTraceStored(app, stored.traceId, 2), stored, kind);
}

async function runSession(context) {
  const { kind, dll, connection } = context;
  const prefix = `p${randomBytes(4).toString('hex')}_`;
  const variables = variablesFor(kind, connection, prefix);
  const outcomes = new Map();
  const attempt = async (id, work) => {
    try {
      await work();
      outcomes.set(id, undefined);
    } catch (error) {
      if (!(error instanceof ScenarioFailure)) {
        throw error;
      }

      outcomes.set(id, error.message);
    }
  };

  const first = await startHost(dll, variables);
  const recorded = {};
  try {
    await attempt('several-commands', async () => {
      const { traceId, body } = await callAndGetTraceId(first.app, `/db/${kind}/several-commands`, 200);
      recorded.several = traceId;
      checkSeveralCommands(await untilTraceStored(first.app, traceId, SEVERAL_COMMANDS_SPAN_COUNT), kind, body);
    });

    const failing = await callAndGetTraceId(first.app, `/db/${kind}/fails/7`, 500).catch((error) => ({ error }));
    recorded.failing = failing.traceId;
    if (recorded.failing) {
      await untilTraceStored(first.app, recorded.failing, 2).catch(() => undefined);
    }

    await attempt('filters', async () => {
      expect(Boolean(recorded.several) && Boolean(recorded.failing), failing.error?.message ?? 'the traces to filter were not recorded');
      await untilListed(first.app, [recorded.several, recorded.failing]);
      const savedWithConstraint = `/db/${kind}/fails/{id:int}`;
      const writtenWithoutConstraint = `/db/${kind}/fails/{id}`;
      const byRoute = await listTraces(first.app, `&route=${encodeURIComponent(writtenWithoutConstraint)}`);
      expect(
        byRoute.length === 1 && byRoute[0].traceId === recorded.failing && byRoute[0].routeTemplate === savedWithConstraint,
        `filtering by ${writtenWithoutConstraint} listed [${byRoute.map((item) => item.routeTemplate).join(', ')}], expected only the trace saved as ${savedWithConstraint}`,
      );
      const byError = await listTraces(first.app, '&status=Error');
      expect(
        byError.length === 1 && byError[0].traceId === recorded.failing,
        `filtering by status Error listed ${byError.length} traces, expected only the failing one`,
      );
      const bySuccess = await listTraces(first.app, '&status=Success');
      expect(
        bySuccess.length === 1 && bySuccess[0].traceId === recorded.several,
        `filtering by status Success listed ${bySuccess.length} traces, expected only the one with the commands`,
      );
    });
  } finally {
    await first.application.stop();
  }

  const second = await startHost(dll, variables);
  try {
    await attempt('restart', async () => {
      expect(Boolean(recorded.several) && Boolean(recorded.failing), 'the traces to find again were not recorded');
      const listed = (await listTraces(second.app)).map((item) => item.traceId);
      for (const traceId of [recorded.several, recorded.failing]) {
        expect(listed.includes(traceId), `the trace ${traceId} is not listed after the restart, the list has ${listed.length} traces`);
      }

      const detail = await untilTraceStored(second.app, recorded.several, SEVERAL_COMMANDS_SPAN_COUNT);
      checkStoredCommands(detail, kind);
    });
  } finally {
    await second.application.stop();
  }

  return outcomes;
}

async function runSchemaScript(context) {
  const { kind, dll, connection } = context;
  const variables = variablesFor(kind, connection, `s${randomBytes(4).toString('hex')}_`, {
    DATABASE_SCHEMA_FROM_PACKAGE: 'true',
    DATABASE_AUTO_CREATE_SCHEMA: 'false',
  });

  const host = await startHost(dll, variables);
  try {
    const { traceId } = await callAndGetTraceId(host.app, `/db/${kind}/several-commands`, 200);
    await untilTraceStored(host.app, traceId, SEVERAL_COMMANDS_SPAN_COUNT);
  } finally {
    await host.application.stop();
  }
}

const OWN_HOST_SCENARIOS = [
  { id: 'duplicate-key', prefix: 'd', check: checkDuplicateKeyHasOneOrigin },
  { id: 'client-aborts-a-command', prefix: 'a', check: checkClientAbortsACommand },
  { id: 'client-aborts-a-save', prefix: 'v', check: checkClientAbortsASave },
  { id: 'minimal-api-client-aborts-a-command', prefix: 'm', check: checkMinimalApiClientAbortsACommand },
];

async function runOnItsOwnHost(context, { prefix, check }) {
  const { kind, dll, connection } = context;
  const host = await startHost(dll, variablesFor(kind, connection, `${prefix}${randomBytes(4).toString('hex')}_`));
  try {
    await check(host.app, kind);
  } finally {
    await host.application.stop();
  }
}

export async function runBuild(label, dll, connections) {
  const failures = [];
  for (const kind of Object.keys(KINDS)) {
    const context = { kind, dll, connection: connections[kind] };
    const outcomes = await runSession(context);
    if (label === 'new') {
      try {
        await runSchemaScript(context);
        outcomes.set('schema-script', undefined);
      } catch (error) {
        outcomes.set('schema-script', error instanceof ScenarioFailure ? error.message : `${error.message}`);
      }
    }

    for (const alone of OWN_HOST_SCENARIOS) {
      if (applies(SCENARIOS.find((scenario) => scenario.id === alone.id), kind, label)) {
        try {
          await runOnItsOwnHost(context, alone);
          outcomes.set(alone.id, undefined);
        } catch (error) {
          outcomes.set(alone.id, error.message);
        }
      }
    }

    for (const scenario of SCENARIOS.filter((candidate) => applies(candidate, kind, label))) {
      const failure = outcomes.get(scenario.id);
      if (failure === undefined) {
        console.log(`PASS database:${kind}:${scenario.id} [${label}] ${scenario.title}`);
      } else {
        failures.push(`database:${kind}:${scenario.id} [${label}]`);
        console.error(`FAIL database:${kind}:${scenario.id} [${label}] ${scenario.title}\n     ${failure}`);
      }
    }
  }

  return failures;
}

function parseArguments(argumentList) {
  const options = {};
  for (let index = 0; index < argumentList.length; index += 2) {
    const name = argumentList[index];
    const value = argumentList[index + 1];
    if (['--new-dll', '--old-dll', '--postgres', '--sqlserver'].includes(name)) {
      options[name.slice(2)] = value;
    } else {
      throw new Error(`Unknown argument "${name}". Use --new-dll <DatabaseApp.dll> --old-dll <DatabaseApp.dll> --postgres <connection string> --sqlserver <connection string>.`);
    }
  }

  for (const required of ['new-dll', 'old-dll', 'postgres', 'sqlserver']) {
    if (!options[required]) {
      throw new Error(`Pass --${required}.`);
    }
  }

  return options;
}

async function main() {
  const options = parseArguments(process.argv.slice(2));
  const connections = { postgres: options.postgres, sqlserver: options.sqlserver };
  const failures = [
    ...(await runBuild('new', options['new-dll'], connections)),
    ...(await runBuild('old', options['old-dll'], connections)),
  ];

  console.log(`\nSUMMARY scenarios=${scenarioCount()} failed=${failures.length}`);
  process.exit(failures.length > 0 ? 1 : 0);
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  await main();
}
