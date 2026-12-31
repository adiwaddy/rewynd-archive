'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const fs = require('node:fs');
const fsp = require('node:fs/promises');
const os = require('node:os');
const path = require('node:path');
const { downloadEngineArchive, installEngineArchive, writeEngineVersion } = require('./windows-bootstrap.cjs');

const sha256 = (data) => crypto.createHash('sha256').update(data).digest('hex');
const noWait = async () => undefined;

async function fixture(t) {
  const dir = await fsp.mkdtemp(path.join(os.tmpdir(), 'rewynd-windows-bootstrap-'));
  t.after(async () => fsp.rm(dir, { recursive: true, force: true }));
  return dir;
}

test('Engine archive resumes an existing partial range', async (t) => {
  const dir = await fixture(t);
  const bytes = Buffer.from('0123456789'.repeat(2000));
  const cachePath = path.join(dir, 'engine.zip');
  await fsp.writeFile(`${cachePath}.partial`, bytes.subarray(0, 731));
  const requests = [];
  const request = async (_url, options) => {
    requests.push(options.headers.range);
    const offset = 731;
    return new Response(bytes.subarray(offset), {
      status: 206,
      headers: {
        'content-range': `bytes ${offset}-${bytes.length - 1}/${bytes.length}`,
        'content-length': String(bytes.length - offset),
      },
    });
  };
  const result = await downloadEngineArchive({
    url: 'https://example.test/engine.zip',
    cachePath,
    expectedBytes: bytes.length,
    expectedSha256: sha256(bytes),
    request,
  });
  assert.deepEqual(requests, ['bytes=731-']);
  assert.equal(result.networkBytes, bytes.length - 731);
  assert.equal(result.completedBytes, bytes.length);
  assert.deepEqual(await fsp.readFile(cachePath), bytes);
});

test('a 200 response restarts a partial archive instead of mixing bytes', async (t) => {
  const dir = await fixture(t);
  const bytes = Buffer.from('new-engine-archive');
  const cachePath = path.join(dir, 'engine.zip');
  await fsp.writeFile(`${cachePath}.partial`, Buffer.from('old-bytes'));
  const request = async () => new Response(bytes, { status: 200, headers: { 'content-length': String(bytes.length) } });
  const result = await downloadEngineArchive({
    url: 'https://example.test/engine.zip', cachePath, expectedBytes: bytes.length, expectedSha256: sha256(bytes), request,
  });
  assert.equal(result.completedBytes, bytes.length);
  assert.equal(result.networkBytes, bytes.length);
  assert.deepEqual(await fsp.readFile(cachePath), bytes);
});

test('an interrupted response resumes with exact retry network accounting', async (t) => {
  const dir = await fixture(t);
  const bytes = Buffer.from('retry-the-engine-download-without-losing-progress');
  const cachePath = path.join(dir, 'engine.zip');
  let calls = 0;
  const request = async (_url, options) => {
    calls += 1;
    if (calls === 1) {
      const body = (async function* () {
        yield bytes.subarray(0, 11);
        throw new Error('socket closed');
      }());
      return { ok: true, status: 200, headers: new Headers({ 'content-length': String(bytes.length) }), body };
    }
    assert.equal(options.headers.range, 'bytes=11-');
    return new Response(bytes.subarray(11), {
      status: 206,
      headers: { 'content-range': `bytes 11-${bytes.length - 1}/${bytes.length}` },
    });
  };
  const result = await downloadEngineArchive({
    url: 'https://example.test/engine.zip', cachePath, expectedBytes: bytes.length, expectedSha256: sha256(bytes), request, wait: noWait,
  });
  assert.equal(calls, 2);
  assert.equal(result.networkBytes, bytes.length);
  assert.deepEqual(await fsp.readFile(cachePath), bytes);
});

test('a complete archive with the wrong checksum is never installed', async (t) => {
  const dir = await fixture(t);
  const bytes = Buffer.from('not-the-signed-engine');
  const cachePath = path.join(dir, 'engine.zip');
  let calls = 0;
  const request = async () => {
    calls += 1;
    return new Response(bytes, { status: 200, headers: { 'content-length': String(bytes.length) } });
  };
  await assert.rejects(downloadEngineArchive({
    url: 'https://example.test/engine.zip', cachePath, expectedBytes: bytes.length,
    expectedSha256: sha256(Buffer.from('expected-engine')), request, wait: noWait,
  }), /checksum did not match/);
  assert.equal(calls, 4);
  assert.equal(fs.existsSync(cachePath), false);
});

test('cancellation leaves verified partial bytes available for the next run', async (t) => {
  const dir = await fixture(t);
  const bytes = Buffer.from('cancel-after-this-chunk');
  const cachePath = path.join(dir, 'engine.zip');
  const controller = new AbortController();
  const request = async () => ({
    ok: true,
    status: 200,
    headers: new Headers({ 'content-length': String(bytes.length) }),
    body: (async function* () {
      yield bytes.subarray(0, 6);
      controller.abort();
      yield bytes.subarray(6);
    }()),
  });
  await assert.rejects(downloadEngineArchive({
    url: 'https://example.test/engine.zip', cachePath, expectedBytes: bytes.length,
    expectedSha256: sha256(bytes), request, signal: controller.signal, wait: noWait,
  }), { name: 'AbortError' });
  assert.deepEqual(await fsp.readFile(`${cachePath}.partial`), bytes.subarray(0, 6));
});

test('a fully verified archive reuses zero network bytes', async (t) => {
  const dir = await fixture(t);
  const bytes = Buffer.from('verified-engine');
  const cachePath = path.join(dir, 'engine.zip');
  await fsp.writeFile(cachePath, bytes);
  let called = false;
  const result = await downloadEngineArchive({
    url: 'https://example.test/engine.zip', cachePath, expectedBytes: bytes.length,
    expectedSha256: sha256(bytes), request: async () => { called = true; },
  });
  assert.equal(result.reused, true);
  assert.equal(result.networkBytes, 0);
  assert.equal(called, false);
});

test('signed Engine extraction swaps only after full verification', async (t) => {
  const dir = await fixture(t);
  const packageRoot = path.join(dir, 'package');
  await fsp.mkdir(packageRoot);
  await fsp.writeFile(path.join(packageRoot, 'old.txt'), 'old');
  const result = await installEngineArchive({
    archivePath: path.join(dir, 'engine.zip'), packageRoot, sevenZipPath: 'runner', installedBytes: 3,
    runner: async (_command, args) => {
      const staging = args.find((arg) => arg.startsWith('-o')).slice(2);
      await fsp.writeFile(path.join(staging, 'new.txt'), 'new');
    },
    verify: async ({ root }) => {
      assert.equal((await fsp.readFile(path.join(root, 'new.txt'), 'utf8')), 'new');
      return { ok: true, state: 'verified', checkedFiles: 1, totalFiles: 1 };
    },
  });
  assert.equal(result.ok, true);
  assert.equal(result.verification.state, 'verified');
  assert.equal(fs.existsSync(path.join(packageRoot, 'old.txt')), false);
  assert.equal(await fsp.readFile(path.join(packageRoot, 'new.txt'), 'utf8'), 'new');
});

test('failed verification preserves the previous Engine and account-adjacent folders', async (t) => {
  const dir = await fixture(t);
  const packageRoot = path.join(dir, 'package');
  const career = path.join(dir, 'career.json');
  await fsp.mkdir(packageRoot);
  await fsp.writeFile(path.join(packageRoot, 'old.txt'), 'old');
  await fsp.writeFile(career, 'career');
  await assert.rejects(installEngineArchive({
    archivePath: path.join(dir, 'engine.zip'), packageRoot, sevenZipPath: 'runner',
    runner: async (_command, args) => {
      const staging = args.find((arg) => arg.startsWith('-o')).slice(2);
      await fsp.writeFile(path.join(staging, 'new.txt'), 'new');
    },
    verify: async () => ({ ok: false, message: 'signed files do not match' }),
  }), /signed files do not match/);
  assert.equal(await fsp.readFile(path.join(packageRoot, 'old.txt'), 'utf8'), 'old');
  assert.equal(fs.existsSync(path.join(packageRoot, 'new.txt')), false);
  assert.equal(await fsp.readFile(career, 'utf8'), 'career');
});

test('an interrupted package swap restores the previous Engine before retrying', async (t) => {
  const dir = await fixture(t);
  const packageRoot = path.join(dir, 'package');
  const previous = path.join(dir, `previous-${process.pid}`);
  await fsp.mkdir(previous);
  await fsp.writeFile(path.join(previous, 'old.txt'), 'previous-verified-engine');
  const result = await installEngineArchive({
    archivePath: path.join(dir, 'engine.zip'), packageRoot, sevenZipPath: 'runner', installedBytes: 3,
    runner: async (_command, args) => {
      assert.equal(await fsp.readFile(path.join(packageRoot, 'old.txt'), 'utf8'), 'previous-verified-engine');
      const staging = args.find((arg) => arg.startsWith('-o')).slice(2);
      await fsp.writeFile(path.join(staging, 'new.txt'), 'new-verified-engine');
    },
    verify: async () => ({ ok: true, state: 'verified', checkedFiles: 1, totalFiles: 1 }),
  });
  assert.equal(result.ok, true);
  assert.equal(await fsp.readFile(path.join(packageRoot, 'new.txt'), 'utf8'), 'new-verified-engine');
  assert.equal(fs.existsSync(previous), false);
});

test('the public Engine version receipt is written atomically after setup', async (t) => {
  const dir = await fixture(t);
  const file = path.join(dir, 'version');
  writeEngineVersion(file, '1.1.0');
  assert.equal(await fsp.readFile(file, 'utf8'), '1.1.0\n');
  writeEngineVersion(file, '1.1.1');
  assert.equal(await fsp.readFile(file, 'utf8'), '1.1.1\n');
  assert.deepEqual((await fsp.readdir(dir)).sort(), ['version']);
  assert.throws(() => writeEngineVersion(file, '1.1.0\n2.0.0'), /version is invalid/);
  assert.equal(await fsp.readFile(file, 'utf8'), '1.1.1\n');
});

test('the Windows main-process setup is downgrade-safe and records the verified version', () => {
  const main = fs.readFileSync(path.join(__dirname, '..', 'main.cjs'), 'utf8');
  assert.match(main, /if \(before\.versionStatus === 'newer'\)[\s\S]*?This PC already has Rewynd Engine/);
  const install = main.indexOf('async function installWindowsEngine()');
  const verified = main.indexOf('writeEngineVersion(path.join(before.dataDir, \'version\'), ENGINE_VERSION);', install);
  const finalCheck = main.indexOf("status.versionStatus !== 'current'", verified);
  assert.ok(install >= 0 && verified > install && finalCheck > verified);
  const download = main.indexOf('downloadEngineArchive({', install);
  const packageInstall = main.indexOf('installEngineArchive({', install);
  assert.ok(download > install && packageInstall > download && verified > packageInstall);
});
