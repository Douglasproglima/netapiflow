import assert from 'node:assert/strict';
import { test } from 'node:test';
import { CHECK_IDS, checkClientAbortedCommand, checkClientAbortedSave, checkDuplicateKey, checkMinimalApiClientAbortedCommand, checkSeveralCommands, checkStoredCommands, KINDS } from './package-database-scenarios.mjs';

const CONTROLLER_SPAN_ID = 'c0';
const BEFORE = { label: 'before', id: '00-trace-span-01', isStopped: false };

function detailFor(kind, overrides = {}) {
  const { component, tableQualifier } = KINDS[kind];
  const command = (sequence, table, extra = {}) => ({
    sequence,
    spanId: `s${sequence}`,
    parentSpanId: CONTROLLER_SPAN_ID,
    component,
    type: 'Database',
    operation: `SELECT ${table}`,
    status: 'Success',
    tags: { sql: `SELECT count(*) FROM ${tableQualifier}${table}` },
    ...extra,
  });

  return {
    spans: [
      { sequence: 1, spanId: CONTROLLER_SPAN_ID, parentSpanId: null, component: 'Controller', type: 'Controller', status: 'Success' },
      command(2, 'users'),
      command(3, 'orders'),
      command(4, 'users'),
      { sequence: 5, spanId: 's5', parentSpanId: CONTROLLER_SPAN_ID, component: 'Service', type: 'Service', status: 'Success' },
    ],
    ...overrides,
  };
}

function bodyOf(entries = []) {
  return JSON.stringify([BEFORE, ...['users', 'orders', 'users'].map((label) => ({ ...BEFORE, label })), ...entries]);
}

for (const kind of Object.keys(KINDS)) {
  test(`checkSeveralCommands_ForTheThreeCommandsOfAMethod_AcceptsOneStepEachOn_${kind}`, () => {
    assert.doesNotThrow(() => checkSeveralCommands(detailFor(kind), kind, bodyOf()));
  });

  test(`checkSeveralCommands_WhenTheCommandsCollapseIntoFewerSteps_FailsAndSaysWhatItSaw_${kind}`, () => {
    const detail = detailFor(kind);
    detail.spans = detail.spans.filter((span) => span.sequence !== 3 && span.sequence !== 4);

    assert.throws(() => checkSeveralCommands(detail, kind, bodyOf()), /steps are \[SELECT users\], expected one step for each/);
  });

  test(`checkSeveralCommands_WhenACommandIsNotAChildOfTheController_Fails_${kind}`, () => {
    const detail = detailFor(kind);
    detail.spans[3].parentSpanId = 's2';

    assert.throws(() => checkSeveralCommands(detail, kind, bodyOf()), /not a successful child of the controller/);
  });

  test(`checkStoredCommands_WhenTheStepsKeptTheirSql_Accepts_${kind}`, () => {
    assert.doesNotThrow(() => checkStoredCommands(detailFor(kind), kind));
  });

  test(`checkStoredCommands_WhenAStoredStepLostItsSql_Fails_${kind}`, () => {
    const detail = detailFor(kind);
    detail.spans[1].tags = {};

    assert.throws(() => checkStoredCommands(detail, kind), /the SQL of the steps is/);
  });

  test(`checkSeveralCommands_WhenTheSqlWasNotCaptured_Fails_${kind}`, () => {
    const detail = detailFor(kind);
    detail.spans[1].tags = {};

    assert.throws(() => checkSeveralCommands(detail, kind, bodyOf()), /the SQL of the steps is/);
  });

  test(`checkSeveralCommands_WhenTheStepAfterTheCommandsHangsUnderACommand_Fails_${kind}`, () => {
    const detail = detailFor(kind);
    detail.spans[4].parentSpanId = 's4';

    assert.throws(() => checkSeveralCommands(detail, kind, bodyOf()), /opened after the commands is not a child of the controller/);
  });

  test(`checkSeveralCommands_WhenTheCurrentActivityMovedAfterACommand_Fails_${kind}`, () => {
    const moved = JSON.stringify([BEFORE, { ...BEFORE, label: 'users', id: '00-trace-other-01' }]);

    assert.throws(() => checkSeveralCommands(detailFor(kind), kind, moved), /current activity of the caller changed after users/);
  });
}

test('CHECK_IDS_NameEveryScenarioOfEveryKind_AndOnlyThoseOfTheRegressionGuards', () => {
  assert.ok(CHECK_IDS.includes('database:sqlserver:several-commands'));
  assert.ok(CHECK_IDS.includes('database:postgres:restart'));
  assert.equal(new Set(CHECK_IDS).size, CHECK_IDS.length);
  assert.equal(CHECK_IDS.length, Object.keys(KINDS).length * 5 + 3);
  assert.ok(CHECK_IDS.includes('database:postgres:duplicate-key'));
  assert.ok(CHECK_IDS.includes('database:sqlserver:client-aborts-a-command'));
  assert.ok(!CHECK_IDS.includes('database:postgres:client-aborts-a-command'));
  assert.ok(CHECK_IDS.includes('database:sqlserver:client-aborts-a-save'));
  assert.ok(!CHECK_IDS.includes('database:postgres:client-aborts-a-save'));
  assert.ok(CHECK_IDS.includes('database:sqlserver:minimal-api-client-aborts-a-command'));
  assert.ok(!CHECK_IDS.includes('database:postgres:minimal-api-client-aborts-a-command'));
});

function duplicateKeyDetail(originsOfSteps) {
  return {
    spans: [
      { component: 'Controller', type: 'Controller', status: 'Error', isErrorOrigin: originsOfSteps.includes('Controller') },
      { component: 'EntityFrameworkCore', type: 'Database', status: 'Error', isErrorOrigin: originsOfSteps.includes('EntityFrameworkCore') },
    ],
  };
}

test('checkDuplicateKey_WhenTheCommandIsTheOnlyOrigin_Accepts', () => {
  assert.doesNotThrow(() => checkDuplicateKey(duplicateKeyDetail(['EntityFrameworkCore']), { status: 'Error' }));
});

test('checkDuplicateKey_WhenTheControllerIsAnOriginToo_Fails', () => {
  assert.throws(() => checkDuplicateKey(duplicateKeyDetail(['EntityFrameworkCore', 'Controller']), { status: 'Error' }), /the one error origin/);
});

function abortedDetail(commandStatus, controllerStatus = 'Cancelled') {
  return {
    spans: [
      { sequence: 1, spanId: 'c0', parentSpanId: null, component: 'Controller', type: 'Controller', status: controllerStatus },
      { sequence: 2, spanId: 's1', parentSpanId: 'c0', component: 'SqlClient', type: 'Database', status: commandStatus },
    ],
  };
}

test('checkClientAbortedCommand_WhenTheStepAndTheTraceAreCancelled_Accepts', () => {
  assert.doesNotThrow(() => checkClientAbortedCommand(abortedDetail('Cancelled'), { status: 'Cancelled' }, 'sqlserver'));
});

test('checkClientAbortedCommand_WhenTheCommandStepEndedAsError_Fails', () => {
  assert.throws(() => checkClientAbortedCommand(abortedDetail('Error'), { status: 'Cancelled' }, 'sqlserver'), /is Error, expected Cancelled/);
});

test('checkClientAbortedCommand_WhenTheTraceEndedAsError_Fails', () => {
  assert.throws(() => checkClientAbortedCommand(abortedDetail('Cancelled'), { status: 'Error' }, 'sqlserver'), /trace is Error, expected Cancelled/);
});

function abortedSaveDetail(controllerStatus) {
  return {
    spans: [
      { component: 'Controller', type: 'Controller', status: controllerStatus },
      { component: 'EntityFrameworkCore', type: 'Database', status: 'Cancelled' },
    ],
  };
}

test('checkClientAbortedSave_WhenEveryStepAndTheTraceAreCancelled_Accepts', () => {
  assert.doesNotThrow(() => checkClientAbortedSave(abortedSaveDetail('Cancelled'), { status: 'Cancelled' }));
});

test('checkClientAbortedSave_WhenAStepAboveTheCommandEndedAsError_Fails', () => {
  assert.throws(() => checkClientAbortedSave(abortedSaveDetail('Error'), { status: 'Error' }), /every step should be Cancelled/);
});

test('checkClientAbortedSave_WhenTheCommandNeverRan_Fails', () => {
  const detail = { spans: [{ component: 'Controller', type: 'Controller', status: 'Cancelled' }] };

  assert.throws(() => checkClientAbortedSave(detail, { status: 'Cancelled' }), /0 EntityFrameworkCore steps/);
});

function minimalApiAbortedDetail({ endpoint = 'Cancelled', command = 'Cancelled' } = {}) {
  const spans = [{ sequence: 2, spanId: 's2', parentSpanId: 'e1', component: 'SqlClient', type: 'Database', operation: 'SQL Unknown', status: command }];
  if (endpoint !== null) {
    spans.unshift({ sequence: 1, spanId: 'e1', parentSpanId: null, component: 'Minimal API', type: 'Endpoint', operation: 'GET /db/sqlserver/minimal-waits', status: endpoint });
  }

  return { spans };
}

test('checkMinimalApiClientAbortedCommand_WhenTheEndpointAndTheCommandAreCancelled_Accepts', () => {
  assert.doesNotThrow(() => checkMinimalApiClientAbortedCommand(minimalApiAbortedDetail(), { status: 'Cancelled' }, 'sqlserver'));
});

test('checkMinimalApiClientAbortedCommand_WhenTheTraceHasNoEndpointStep_Fails', () => {
  assert.throws(() => checkMinimalApiClientAbortedCommand(minimalApiAbortedDetail({ endpoint: null }), { status: 'Cancelled' }, 'sqlserver'), /has no Endpoint step/);
});

test('checkMinimalApiClientAbortedCommand_WhenTheEndpointStepEndedAsError_Fails', () => {
  assert.throws(() => checkMinimalApiClientAbortedCommand(minimalApiAbortedDetail({ endpoint: 'Error' }), { status: 'Cancelled' }, 'sqlserver'), /Endpoint step is Error, expected Cancelled/);
});

test('checkMinimalApiClientAbortedCommand_WhenTheCommandStepEndedAsError_Fails', () => {
  assert.throws(() => checkMinimalApiClientAbortedCommand(minimalApiAbortedDetail({ command: 'Error' }), { status: 'Cancelled' }, 'sqlserver'), /is Error, expected Cancelled/);
});
