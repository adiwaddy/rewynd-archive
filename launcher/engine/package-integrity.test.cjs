'use strict';

const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const test = require('node:test');
const {
  inspectPackage,
  verifyPackage,
  compareVersions,
} = require('./package-integrity.cjs');

const { privateKey, publicKey } = crypto.generateKeyPairSync('ec', { namedCurve: 'prime256v1' });
const PUBLIC_KEY = publicKey.export({ type: 'spki', format: 'der' }).toString('base64');
const REQUIRED = {
  'ReTilted-Public.exe': 'launcher',
  'dlls/RewyndHQClient.dll': 'client',
  'dlls/RewyndHQRedirect.dll': 'redirect',
  'dlls/RewyndHQServer.dll': 'server',
  'backend/src/main.js': 'backend',
};

function fixture(overrides = {}) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), 'rewynd-integrity-'));
  const files = { ...REQUIRED, ...overrides };
  for (const [relative, contents] of Object.entries(files)) {
    const target = path.join(root, ...relative.split('/'));
    fs.mkdirSync(path.dirname(target), { recursive: true });
    fs.writeFileSync(target, contents);
  }
  fs.writeFileSync(path.join(root, 'RewyndEngine.exe'), files['ReTilted-Public.exe']);
  const hashes = Object.fromEntries(Object.keys(files).map((relative) => [relative, crypto.createHash('sha256').update(files[relative]).digest('hex').toUpperCase()]));
  const data = Buffer.from(`${JSON.stringify(hashes, null, 4)}\n`);
  const signature = crypto.sign('sha256', data, { key: privateKey, dsaEncoding: 'ieee-p1363' });
  fs.writeFileSync(path.join(root, 'integrity.json'), data);
  fs.writeFileSync(path.join(root, 'integrity.json.sig'), signature.toString('base64'));
  return { root, files };
}

function signManifest(root, files) {
  const data = Buffer.from(`${JSON.stringify(files, null, 4)}\n`);
  const signature = crypto.sign('sha256', data, { key: privateKey, dsaEncoding: 'ieee-p1363' });
  fs.writeFileSync(path.join(root, 'integrity.json'), data);
  fs.writeFileSync(path.join(root, 'integrity.json.sig'), signature.toString('base64'));
}

test('accepts an authentic signed package and verifies the branded executable alias', async (t) => {
  const { root } = fixture();
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  const inspection = inspectPackage(root, PUBLIC_KEY);
  assert.equal(inspection.state, 'signed', inspection.message);
  assert.equal(inspection.signed, true);
  const result = await verifyPackage({ root, publicKey: PUBLIC_KEY });
  assert.equal(result.ok, true);
  assert.equal(result.state, 'verified');
  assert.equal(result.checkedFiles, 6);
  assert.deepEqual(result.changed, []);
});

test('reports changed and missing files without claiming a successful repair', async (t) => {
  const { root } = fixture();
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  fs.writeFileSync(path.join(root, 'backend/src/main.js'), 'tampered');
  fs.rmSync(path.join(root, 'RewyndEngine.exe'));
  const result = await verifyPackage({ root, publicKey: PUBLIC_KEY });
  assert.equal(result.ok, false);
  assert.equal(result.state, 'repair-needed');
  assert.deepEqual([...result.changed].sort((a, b) => a.file < b.file ? -1 : a.file > b.file ? 1 : 0), [
    { file: 'RewyndEngine.exe', kind: 'missing' },
    { file: 'backend/src/main.js', kind: 'changed' },
  ]);
});

test('rejects a modified manifest and unsafe paths before opening package files', async (t) => {
  const { root } = fixture();
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  fs.appendFileSync(path.join(root, 'integrity.json'), ' ');
  let result = await verifyPackage({ root, publicKey: PUBLIC_KEY });
  assert.equal(result.state, 'invalid-manifest');
  assert.equal(result.ok, false);

  const hashes = JSON.parse(fs.readFileSync(path.join(root, 'integrity.json'), 'utf8'));
  hashes['../outside'] = '0'.repeat(64);
  signManifest(root, hashes);
  assert.equal(inspectPackage(root, PUBLIC_KEY).state, 'invalid-manifest');
  result = await verifyPackage({ root, publicKey: PUBLIC_KEY });
  assert.equal(result.state, 'invalid-manifest');
});

test('supports cancellation during explicit verification', async (t) => {
  const { root } = fixture();
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  const controller = new AbortController();
  controller.abort();
  await assert.rejects(verifyPackage({ root, publicKey: PUBLIC_KEY, signal: controller.signal }), { name: 'AbortError' });
});

test('compares public versions so an older package cannot replace a newer install', () => {
  assert.equal(compareVersions('1.1.0', '1.1.0'), 0);
  assert.equal(compareVersions('1.1.0', '1.0.9'), 1);
  assert.equal(compareVersions('1.0.9', '1.1.0'), -1);
  assert.equal(compareVersions('1.1', '1.1.0'), 0);
});
