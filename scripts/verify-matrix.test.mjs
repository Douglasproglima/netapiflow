import assert from 'node:assert/strict';
import { test } from 'node:test';
import { ROWS, requestsThatCount, selectRows, verdictOf } from './verify-matrix.mjs';

const row = { id: 1 };
const groupRow = ROWS.find((each) => each.knownFailure !== undefined);
const passed = [{ id: 'screens-open', passed: true }, { id: 'dates-without-zone', passed: true }];
const oneFailed = [{ id: 'screens-open', passed: true }, { id: 'dates-without-zone', passed: false }];
const assetOutsideTheGroupAnswered404 = ['HTTP 404: http://127.0.0.1:5000/flow/styles-CVAEJZTX.css'];

test('a row passes only when every check it ran passed', () => {
  assert.equal(verdictOf(row, passed), 'passed');
  assert.equal(verdictOf(row, oneFailed), 'failed');
  assert.equal(verdictOf(row, []), 'failed');
});

test('a row marked as a known failure stays out of the way while it fails with its defect, and fails the run once it passes', () => {
  assert.equal(verdictOf(groupRow, oneFailed, assetOutsideTheGroupAnswered404), 'known-failure');
  assert.equal(verdictOf(groupRow, oneFailed, ['HTTP 404: http://127.0.0.1:5000/flow/main-RTGAUCQ3.js']), 'known-failure');
  assert.equal(verdictOf(groupRow, passed, assetOutsideTheGroupAnswered404), 'known-failure-passed');
});

test('a row marked as a known failure that fails for another reason fails the run', () => {
  assert.equal(verdictOf(groupRow, oneFailed, []), 'failed');
  assert.equal(verdictOf(groupRow, oneFailed, ['HTTP 500: http://127.0.0.1:5000/tools/flow/api/traces?pageSize=50']), 'failed');
  assert.equal(verdictOf(groupRow, oneFailed, ['HTTP 404: http://127.0.0.1:5000/tools/flow/main-RTGAUCQ3.js']), 'failed');
  assert.equal(verdictOf(groupRow, oneFailed, ['HTTP 404: http://127.0.0.1:5000/flow/api/traces']), 'failed');
});

test('a selection that names no existing row, or no worker, is an error instead of an empty pass', () => {
  assert.throws(() => selectRows([9], 8), /do not exist: 9/);
  assert.throws(() => selectRows([1, 9], 8), /do not exist: 9/);
  assert.throws(() => selectRows([], 8), /No row was selected/);
  assert.throws(() => selectRows(undefined, 0), /--parallel/);
  assert.equal(selectRows([1, 7], 8).length, 2);
});

test('every request of an idle screen counts, a reopened live stream included, and only inline data does not', () => {
  const requests = [
    'http://127.0.0.1:5000/shop/flow/api/traces?page=1&pageSize=50',
    'http://127.0.0.1:5000/shop/flow/api/stream',
    'data:image/svg+xml;base64,PHN2Zz4=',
    'blob:http://127.0.0.1:5000/7f1c',
  ];
  assert.deepEqual(requestsThatCount(requests), requests.slice(0, 2));
});
