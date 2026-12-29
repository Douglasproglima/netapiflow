import assert from 'node:assert/strict';
import { test } from 'node:test';
import { requestsThatCount, verdictOf } from './verify-matrix.mjs';

const row = { id: 1 };
const rowThatFailsOnPurpose = { id: 7, knownFailure: 'the reason it fails' };
const passed = [{ id: 'screens-open', passed: true }, { id: 'dates-without-zone', passed: true }];
const oneFailed = [{ id: 'screens-open', passed: true }, { id: 'dates-without-zone', passed: false }];

test('a row passes only when every check it ran passed', () => {
  assert.equal(verdictOf(row, passed), 'passed');
  assert.equal(verdictOf(row, oneFailed), 'failed');
  assert.equal(verdictOf(row, []), 'failed');
});

test('a row marked as a known failure stays out of the way while it fails, and fails the run once it passes', () => {
  assert.equal(verdictOf(rowThatFailsOnPurpose, oneFailed), 'known-failure');
  assert.equal(verdictOf(rowThatFailsOnPurpose, passed), 'known-failure-passed');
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
