'use strict';

const assert = require('node:assert/strict');
const { EventEmitter } = require('node:events');
const { test } = require('node:test');
const { EngineLaunchCoordinator, startEngineProcess } = require('./launch-process.cjs');

function deferred() {
  let resolve;
  let reject;
  const promise = new Promise((done, fail) => {
    resolve = done;
    reject = fail;
  });
  return { promise, resolve, reject };
}

test('Play waits for the spawn event and detaches the real process', async () => {
  const child = new EventEmitter();
  let unrefCalls = 0;
  child.unref = () => { unrefCalls += 1; };
  const options = { detached: true, stdio: 'ignore' };
  let observed;
  const resultPromise = startEngineProcess({
    command: '/engine/RewyndEngine.exe',
    args: [],
    options,
    spawnImpl(command, args, actualOptions) {
      observed = { command, args, actualOptions };
      return child;
    },
  });
  let settled = false;
  void resultPromise.then(() => { settled = true; });
  await new Promise((resolve) => setImmediate(resolve));
  assert.equal(settled, false, 'spawning is not a synchronous success claim');
  child.emit('spawn');
  assert.deepEqual(await resultPromise, { ok: true, started: true });
  assert.equal(unrefCalls, 1);
  assert.deepEqual(observed, {
    command: '/engine/RewyndEngine.exe',
    args: [],
    actualOptions: options,
  });
});

test('asynchronous spawn errors become an honest failed Play result', async () => {
  const child = new EventEmitter();
  child.unref = () => {};
  const resultPromise = startEngineProcess({
    command: '/missing/RewyndEngine.exe',
    spawnImpl: () => child,
  });
  child.emit('error', Object.assign(new Error('spawn ENOENT'), { code: 'ENOENT' }));
  assert.deepEqual(await resultPromise, {
    ok: false,
    code: 'engine-start-failed',
    error: 'The real Engine could not start: spawn ENOENT',
  });
});

test('synchronous process creation failures are returned, not thrown past the bridge', async () => {
  const result = await startEngineProcess({
    command: 'unused',
    spawnImpl() { throw new Error('permission denied'); },
  });
  assert.equal(result.ok, false);
  assert.equal(result.code, 'engine-start-failed');
  assert.match(result.error, /permission denied/);
});

test('real child_process spawn errors are caught through the same adapter', async () => {
  const result = await startEngineProcess({
    command: `/definitely/missing/rewynd-engine-${process.pid}`,
    options: { detached: true, stdio: 'ignore' },
  });
  assert.equal(result.ok, false);
  assert.equal(result.code, 'engine-start-failed');
  assert.match(result.error, /ENOENT/);
});

test('real successful process creation is acknowledged', async () => {
  const result = await startEngineProcess({
    command: process.execPath,
    args: ['-e', ''],
    options: { detached: true, stdio: 'ignore' },
  });
  assert.deepEqual(result, { ok: true, started: true });
});

test('identical rapid Play requests share one start and conflicting eras fail closed', async () => {
  const coordinator = new EngineLaunchCoordinator();
  const work = deferred();
  let starts = 0;
  const task = () => {
    starts += 1;
    return work.promise;
  };
  const first = coordinator.run(1, task);
  const duplicate = coordinator.run(1, task);
  const conflicting = coordinator.run(14, task);
  await new Promise((resolve) => setImmediate(resolve));
  assert.equal(starts, 1);
  assert.deepEqual(await conflicting, {
    ok: false,
    code: 'engine-launch-busy',
    error: 'Another season is already opening. Wait for it to finish before changing seasons.',
  });
  work.resolve({ ok: true, started: true });
  assert.deepEqual(await first, { ok: true, started: true });
  assert.deepEqual(await duplicate, { ok: true, started: true });
  assert.equal(coordinator.pending, null);
  assert.equal(coordinator.eraId, null);
});

test('coordinator recovers after success and failure', async () => {
  const coordinator = new EngineLaunchCoordinator();
  await coordinator.run(1, async () => ({ ok: true, started: true }));
  await assert.rejects(coordinator.run(1, async () => { throw new Error('selection failed'); }), /selection failed/);
  assert.equal(coordinator.pending, null);
  const retry = await coordinator.run(14, async () => ({ ok: true, started: true }));
  assert.deepEqual(retry, { ok: true, started: true });
  assert.equal(coordinator.pending, null);
});
