import assert from 'node:assert/strict';
import { test } from 'node:test';
import { classifyFindings, COMBOS, parseDetectorOutput, problemsOfProbe } from './design-quality-gate.mjs';

const finding = (antipattern) => ({ antipattern, snippet: 'p' });

test('a low-contrast finding blocks', () => {
  const { blocking, warnings } = classifyFindings([finding('low-contrast')]);

  assert.equal(blocking.length, 1);
  assert.equal(warnings.length, 0);
});

test('an undersized-ui-text finding blocks', () => {
  assert.equal(classifyFindings([finding('undersized-ui-text')]).blocking.length, 1);
});

test('an ai-color-palette finding is only a warning', () => {
  const { blocking, warnings } = classifyFindings([finding('ai-color-palette')]);

  assert.equal(blocking.length, 0);
  assert.equal(warnings.length, 1);
});

test('a rule that nobody listed is only a warning', () => {
  const { blocking, warnings } = classifyFindings([finding('a-rule-of-a-future-version')]);

  assert.equal(blocking.length, 0);
  assert.equal(warnings.length, 1);
});

test('a low-contrast finding among warnings still blocks', () => {
  const { blocking, warnings } = classifyFindings([finding('overused-font'), finding('low-contrast'), finding('flat-type-hierarchy')]);

  assert.equal(blocking.length, 1);
  assert.equal(warnings.length, 2);
});

test('an empty output of the detector is not read as zero findings', () => {
  assert.throws(() => parseDetectorOutput(''), /did not print a JSON list/);
  assert.throws(() => parseDetectorOutput('Error: Navigation timeout of 30000 ms exceeded'), /did not print a JSON list/);
});

test('an empty list of the detector is zero findings', () => {
  assert.deepEqual(parseDetectorOutput('[]'), []);
});

test('the list of the detector is read as findings', () => {
  assert.deepEqual(parseDetectorOutput(JSON.stringify([finding('low-contrast')])), [finding('low-contrast')]);
});

const probeOf = (overrides) => ({ width: 390, prefersDark: true, appHtmlLength: 60000, ...overrides });
const expectedDark390 = { width: 390, dark: true };

test('a probe that matches the combination has no problem', () => {
  assert.deepEqual(problemsOfProbe(probeOf({}), expectedDark390), []);
});

test('a page that did not draw is an invalid run, and its zero would mean nothing', () => {
  assert.equal(problemsOfProbe(probeOf({ appHtmlLength: 300 }), expectedDark390).length, 1);
});

test('a width other than the one asked for is an invalid run', () => {
  assert.equal(problemsOfProbe(probeOf({ width: 496 }), expectedDark390).length, 1);
});

test('a theme other than the one asked for is an invalid run', () => {
  assert.equal(problemsOfProbe(probeOf({ prefersDark: false }), expectedDark390).length, 1);
});

test('the combinations are the two themes at the two sizes', () => {
  const asked = COMBOS.map((combo) => `${combo.dark ? 'dark' : 'light'} ${combo.width}x${combo.height}`).sort();

  assert.deepEqual(asked, ['dark 1440x900', 'dark 390x844', 'light 1440x900', 'light 390x844']);
});
