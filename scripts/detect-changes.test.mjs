import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

const workflow = readFileSync(fileURLToPath(new URL('../.github/workflows/ci.yml', import.meta.url)), 'utf8');

const REAL_PACKAGE_INPUT_RULE = /grep -qE '([^']+)'; then\s+echo "(?:readme|contract_docs)_changed=true"/;

function filesThatTurnOnTheRealPackage() {
  const rule = REAL_PACKAGE_INPUT_RULE.exec(workflow);
  assert.ok(rule, 'detect-changes of ci.yml has no rule that turns the real-package job on for a changed document');
  return new RegExp(rule[1]);
}

test('the README of each language turns the real-package job on', () => {
  const turnsOn = filesThatTurnOnTheRealPackage();

  assert.ok(turnsOn.test('README.md'));
  assert.ok(turnsOn.test('README.pt-BR.md'));
});

test('the CHANGELOG turns the real-package job on, because the comparison reads it', () => {
  assert.ok(filesThatTurnOnTheRealPackage().test('CHANGELOG.md'));
});

test('a document that the real-package job does not read does not turn it on', () => {
  const turnsOn = filesThatTurnOnTheRealPackage();

  for (const file of ['docs/brand/README.md', 'src/NetApiFlow/README.md', 'docs/gitflow.md', 'CHANGELOG.md.bak', 'CONTRIBUTING.md']) {
    assert.ok(!turnsOn.test(file), file);
  }
});

const PULL_REQUEST_DIFF_RANGE = /^\s*(DIFF_RANGE="\$BASE_SHA\.\.\.\$HEAD_SHA")$/m;

const CHANGED_FILES_COMMAND = /^\s*CHANGED=\$\((git diff --name-only [^)]+)\)$/m;

function git(folder, ...args) {
  const result = spawnSync('git', ['-c', 'user.name=test', '-c', 'user.email=test@example.com', ...args], { cwd: folder, encoding: 'utf8' });
  assert.equal(result.status, 0, result.stderr);
  return result.stdout.trim();
}

function commitFile(folder, file, content) {
  mkdirSync(dirname(join(folder, file)), { recursive: true });
  writeFileSync(join(folder, file), content);
  git(folder, 'add', file);
  git(folder, 'commit', '-m', `change ${file}`);
}

function filesChangedByThePullRequest(folder, baseSha, headSha) {
  const command = CHANGED_FILES_COMMAND.exec(workflow);
  assert.ok(command, 'detect-changes of ci.yml has no line that lists the changed files');
  const range = PULL_REQUEST_DIFF_RANGE.exec(workflow);
  assert.ok(range, 'detect-changes of ci.yml does not diff a pull request from the merge-base');
  const result = spawnSync('bash', ['-c', `${range[1]}
${command[1]}`], { cwd: folder, encoding: 'utf8', env: { ...process.env, BASE_SHA: baseSha, HEAD_SHA: headSha } });
  assert.equal(result.status, 0, result.stderr);
  return result.stdout.split('\n').filter(Boolean);
}

function repositoryWhereDevelopMergedCodeAfterTheBranchWasCreated(branchChange) {
  const folder = mkdtempSync(join(tmpdir(), 'detect-changes-'));
  git(folder, 'init', '-q', '-b', 'develop');
  commitFile(folder, 'README.md', 'first');
  git(folder, 'switch', '-q', '-c', 'feature/change');
  commitFile(folder, branchChange.file, branchChange.content);
  const headSha = git(folder, 'rev-parse', 'HEAD');
  git(folder, 'switch', '-q', 'develop');
  commitFile(folder, 'src/Code.cs', 'class Code {}');
  return { folder, baseSha: git(folder, 'rev-parse', 'HEAD'), headSha };
}

test('a pull request that changes only a document does not list the code that develop merged after the branch was created', () => {
  const { folder, baseSha, headSha } = repositoryWhereDevelopMergedCodeAfterTheBranchWasCreated({ file: 'docs/guide/note.md', content: 'note' });

  try {
    assert.deepEqual(filesChangedByThePullRequest(folder, baseSha, headSha), ['docs/guide/note.md']);
  } finally {
    rmSync(folder, { recursive: true, force: true });
  }
});

test('a pull request that changes code lists its own code and not the code that develop merged meanwhile', () => {
  const { folder, baseSha, headSha } = repositoryWhereDevelopMergedCodeAfterTheBranchWasCreated({ file: 'src/Feature.cs', content: 'class Feature {}' });

  try {
    assert.deepEqual(filesChangedByThePullRequest(folder, baseSha, headSha), ['src/Feature.cs']);
  } finally {
    rmSync(folder, { recursive: true, force: true });
  }
});

function filesThatTurnOn(output) {
  const rule = new RegExp(`grep -qE '([^']+)'; then\\s+echo "${output}=true"`).exec(workflow);
  assert.ok(rule, `detect-changes of ci.yml has no rule that turns ${output} on`);
  return new RegExp(rule[1]);
}

const FILES_OF_THE_DESIGN_QUALITY_GATE = [
  'scripts/design-quality-gate.mjs',
  'scripts/design-quality-gate.test.mjs',
  'scripts/browser-session.mjs',
  'scripts/verify-built-demo.mjs',
  'scripts/app-harness.mjs',
  '.github/workflows/ci.yml',
];

test('a change in the dashboard turns the visual-quality job on', () => {
  assert.ok(filesThatTurnOn('visual_quality_changed').test('src/NetApiFlow.Dashboard/ClientApp/src/app/app.routes.ts'));
});

test('a change in a file that the design-quality gate runs through turns the visual-quality job on', () => {
  const turnsOn = filesThatTurnOn('visual_quality_changed');

  for (const file of FILES_OF_THE_DESIGN_QUALITY_GATE) {
    assert.ok(turnsOn.test(file), file);
  }
});

test('a file that the design-quality gate does not run through does not turn the visual-quality job on', () => {
  const turnsOn = filesThatTurnOn('visual_quality_changed');

  for (const file of ['scripts/focus-ring.mjs', 'scripts/verify-live-panel.mjs', 'src/NetApiFlow/Flow.cs', '.github/workflows/release.yml', 'scripts/design-quality-gate.mjs.bak']) {
    assert.ok(!turnsOn.test(file), file);
  }
});

test('a change in the design-quality gate does not turn the build of the dashboard on', () => {
  const turnsOn = filesThatTurnOn('clientapp_changed');

  for (const file of FILES_OF_THE_DESIGN_QUALITY_GATE) {
    assert.ok(!turnsOn.test(file), file);
  }
});
