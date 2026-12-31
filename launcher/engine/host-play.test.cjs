'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs/promises');
const os = require('node:os');
const path = require('node:path');
const { hostPlayArguments, hostPlayResultPaths, selectHostBuild, waitForHostResult } = require('./host-play.cjs');

test('host handoff uses exact argv values and never a shell command', () => {
  const args = hostPlayArguments({ root: 'C:\\builds\\season with spaces', changelist: 13498980, resultPath: path.resolve('host-result.json') });
  assert.deepEqual(args, ['--host-play', '--host-build=C:\\builds\\season with spaces', '--host-changelist=13498980', `--host-result=${path.resolve('host-result.json')}`]);
  assert.throws(() => hostPlayArguments({ root: '', changelist: 1, resultPath: path.resolve('x') }));
  assert.throws(() => hostPlayArguments({ root: 'C:\\valid', changelist: 0, resultPath: path.resolve('x') }));
  assert.throws(() => hostPlayArguments({ root: 'C:\\valid', changelist: 1, resultPath: 'relative.json' }));
});

test('host handoff selects the selected exact build when an era has multiple installs', () => {
  const first = { Root: 'C:\\builds\\first', Changelist: 3724489 };
  const selected = { Root: 'C:\\builds\\selected', Changelist: 3724489 };
  const settings = { BuildPath: selected.Root, Library: [first, selected] };
  const era = (build) => build.Changelist === 3724489 ? 1 : null;
  assert.equal(selectHostBuild(settings, 1, era), selected);
  assert.equal(selectHostBuild({ ...settings, BuildPath: 'C:\\builds\\unregistered' }, 1, era), null);
  assert.equal(selectHostBuild({ ...settings, BuildPath: selected.Root }, 14, era), null);
});

test('macOS host handoff uses matching Wine and native result paths', () => {
  const paths = hostPlayResultPaths({
    platform: 'darwin',
    userData: '/Users/test/Library/Application Support/Rewynd',
    packageRoot: '/Users/test/Library/Application Support/Rewynd/Engine/prefix/drive_c/Rewynd',
    fileName: '42-7.json',
  });
  assert.deepEqual(paths, {
    resultPath: '/Users/test/Library/Application Support/Rewynd/Engine/prefix/drive_c/Rewynd/host-play/42-7.json',
    hostResultPath: 'C:\\Rewynd\\host-play\\42-7.json',
  });
  const args = hostPlayArguments({ root: 'C:\\builds\\selected', changelist: 3724489, resultPath: paths.hostResultPath });
  assert.equal(args[3], '--host-result=C:\\Rewynd\\host-play\\42-7.json');
  assert.throws(() => hostPlayResultPaths({ platform: 'darwin', packageRoot: 'relative', fileName: 'result.json' }));
  assert.throws(() => hostPlayResultPaths({ platform: 'darwin', packageRoot: '/absolute', fileName: '../result.json' }));
  assert.deepEqual(hostPlayResultPaths({ platform: 'win32', userData: 'C:\\Users\\test\\AppData\\Roaming\\Rewynd', fileName: '42-7.json' }), {
    resultPath: 'C:\\Users\\test\\AppData\\Roaming\\Rewynd\\host-play\\42-7.json',
    hostResultPath: 'C:\\Users\\test\\AppData\\Roaming\\Rewynd\\host-play\\42-7.json',
  });
});

test('host handoff resolves only for a real started game process', async (t) => {
  const dir = await fs.mkdtemp(path.join(os.tmpdir(), 'rewynd-host-play-'));
  t.after(() => fs.rm(dir, { recursive: true, force: true }));
  const file = path.join(dir, 'result.json');
  const pending = waitForHostResult(file, { pollMs: 10 });
  await fs.writeFile(file, JSON.stringify({ protocol: 'rewynd-host-play/v1', state: 'starting-backend' }));
  await new Promise((resolve) => setTimeout(resolve, 20));
  await fs.writeFile(file, JSON.stringify({ protocol: 'rewynd-host-play/v1', state: 'started', processId: 4321 }));
  const result = await pending;
  assert.equal(result.ok, true);
  assert.equal(result.processId, 4321);
});

test('host handoff returns actionable validation failure', async (t) => {
  const dir = await fs.mkdtemp(path.join(os.tmpdir(), 'rewynd-host-play-'));
  t.after(() => fs.rm(dir, { recursive: true, force: true }));
  const file = path.join(dir, 'result.json');
  await fs.writeFile(file, JSON.stringify({ protocol: 'rewynd-host-play/v1', state: 'failed', error: 'The exact Library build changed.' }));
  const result = await waitForHostResult(file, { pollMs: 5 });
  assert.equal(result.ok, false);
  assert.equal(result.error, 'The exact Library build changed.');
});

test('host handoff does not claim success without a result', async (t) => {
  const dir = await fs.mkdtemp(path.join(os.tmpdir(), 'rewynd-host-play-'));
  t.after(() => fs.rm(dir, { recursive: true, force: true }));
  const result = await waitForHostResult(path.join(dir, 'missing.json'), { pollMs: 5, timeoutMs: 20 });
  assert.equal(result.ok, false);
  assert.equal(result.state, 'timeout');
});
