import assert from 'node:assert/strict';
import { EventEmitter } from 'node:events';
import { createServer } from 'node:http';
import { test } from 'node:test';
import { freePort } from './app-harness.mjs';
import { openBrowser } from './browser-session.mjs';

const QUICK_GIVE_UP_MS = 300;
const SLOW_EXIT_MS = 150;

function fakeBrowserProcess() {
  const process = new EventEmitter();
  process.killed = false;
  process.kill = () => {
    process.killed = true;
    queueMicrotask(() => process.emit('exit'));
  };
  return process;
}

function debuggerAnsweringWithOnePage() {
  return createServer((request, response) => {
    response.setHeader('content-type', 'application/json');
    response.end(JSON.stringify([{ type: 'page', webSocketDebuggerUrl: 'ws://fake-debugger/page' }]));
  });
}

function withFakeWebSocket(run) {
  const original = globalThis.WebSocket;
  globalThis.WebSocket = class {
    constructor() {
      queueMicrotask(() => this.onopen());
    }

    close() {}

    send() {}
  };
  return run().finally(() => {
    globalThis.WebSocket = original;
  });
}

test('a browser that never opens its debugging port is started a second time, and then the open fails', async () => {
  const processes = [];
  const spawnBrowser = () => {
    processes.push(fakeBrowserProcess());
    return processes.at(-1);
  };

  await assert.rejects(
    openBrowser({
      executablePath: 'browser',
      port: await freePort(),
      profileDirectory: 'unused',
      debuggerStartTimeoutMs: QUICK_GIVE_UP_MS,
      spawnBrowser,
    }),
    /did not open its debugging port/,
  );

  assert.equal(processes.length, 2);
  assert.ok(processes.every((process) => process.killed));
});

test('a browser that opens its debugging port on the second start is used', async () => {
  const port = await freePort();
  const server = debuggerAnsweringWithOnePage();
  const processes = [];
  const spawnBrowser = () => {
    processes.push(fakeBrowserProcess());
    if (processes.length === 2) {
      server.listen(port, '127.0.0.1');
    }

    return processes.at(-1);
  };

  try {
    await withFakeWebSocket(async () => {
      const browser = await openBrowser({
        executablePath: 'browser',
        port,
        profileDirectory: 'unused',
        debuggerStartTimeoutMs: QUICK_GIVE_UP_MS,
        spawnBrowser,
      });
      await browser.close();
    });
  } finally {
    server.close();
  }

  assert.equal(processes.length, 2);
  assert.ok(processes[0].killed);
});

test('a browser that opens its debugging port on the first start is started only once', async () => {
  const port = await freePort();
  const server = debuggerAnsweringWithOnePage();
  await new Promise((resolve) => server.listen(port, '127.0.0.1', resolve));
  const processes = [];
  const spawnBrowser = () => {
    processes.push(fakeBrowserProcess());
    return processes.at(-1);
  };

  try {
    await withFakeWebSocket(async () => {
      const browser = await openBrowser({
        executablePath: 'browser',
        port,
        profileDirectory: 'unused',
        debuggerStartTimeoutMs: QUICK_GIVE_UP_MS,
        spawnBrowser,
      });
      await browser.close();
    });
  } finally {
    server.close();
  }

  assert.equal(processes.length, 1);
});

test('the second browser is started only after the first one has exited', async () => {
  const processes = [];
  const firstHadExitedWhenTheSecondStarted = [];
  const spawnBrowser = () => {
    if (processes.length === 1) {
      firstHadExitedWhenTheSecondStarted.push(processes[0].exited);
    }

    const process = fakeBrowserProcess();
    process.exited = false;
    process.kill = () => {
      process.killed = true;
      setTimeout(() => {
        process.exited = true;
        process.emit('exit');
      }, SLOW_EXIT_MS);
    };
    processes.push(process);
    return process;
  };

  await assert.rejects(
    openBrowser({
      executablePath: 'browser',
      port: await freePort(),
      profileDirectory: 'unused',
      debuggerStartTimeoutMs: QUICK_GIVE_UP_MS,
      spawnBrowser,
    }),
    /did not open its debugging port/,
  );

  assert.deepEqual(firstHadExitedWhenTheSecondStarted, [true]);
});
