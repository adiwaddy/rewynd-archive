'use strict';

const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { spawn, spawnSync } = require('node:child_process');
const test = require('node:test');

const SCRIPT = path.join(__dirname, 'install-mac.sh');
const WINE_SHA = '2a6bcf2a3bf13cddf825599b6bc1e3659cbf71e1282c6d77141a92f6ac8d4c68';
const LIBS_SHA = '39f8d3ee1bfbb6f106cddef7a6106159b49d4ac5427e7f138f1284e7091a81f5';
const PRODUCTION_KEY = 'MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE/4RUaf18XmFmst4JSPPv7syT7KuBnzWCSSuTbOTzRD+zZiH/QH4qo1c30oCCm4Vj+g661Fizaa80hwfxSiQm9g==';

function sha256(file) {
  return crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex');
}

function makePackage(root, publicKey, privateKey) {
  const packageRoot = path.join(root, 'package-fixture');
  const files = {
    'RewyndEngine.exe': 'new branded launcher',
    'ReTilted-Public.exe': 'new branded launcher',
    'dlls/RewyndHQClient.dll': 'client',
    'dlls/RewyndHQRedirect.dll': 'redirect',
    'dlls/RewyndHQServer.dll': 'server',
    'backend/src/main.js': 'backend',
    'rewynd.install': 'public',
  };
  const manifest = {};
  for (const [relative, contents] of Object.entries(files)) {
    const target = path.join(packageRoot, ...relative.split('/'));
    fs.mkdirSync(path.dirname(target), { recursive: true });
    fs.writeFileSync(target, contents);
    manifest[relative] = crypto.createHash('sha256').update(contents).digest('hex').toUpperCase();
  }
  const manifestBytes = Buffer.from(`${JSON.stringify(manifest, null, 4)}\n`);
  fs.writeFileSync(path.join(packageRoot, 'integrity.json'), manifestBytes);
  const signature = crypto.sign('sha256', manifestBytes, { key: privateKey, dsaEncoding: 'ieee-p1363' });
  fs.writeFileSync(path.join(packageRoot, 'integrity.json.sig'), signature.toString('base64'));
  const archive = path.join(root, 'engine-fixture.zip');
  const zipped = spawnSync('zip', ['-q', '-r', archive, '.'], { cwd: packageRoot, encoding: 'utf8' });
  assert.equal(zipped.status, 0, zipped.stderr);
  assert.ok(publicKey);
  return archive;
}

function prepareHome(root) {
  const home = path.join(root, 'home');
  const engine = path.join(home, 'Library', 'Application Support', 'Rewynd', 'Engine');
  const prefix = path.join(engine, 'prefix');
  const game = path.join(prefix, 'drive_c', 'Rewynd');
  const kept = {
    builds: path.join(game, 'Builds', 'Chapter 1 Season 1', 'build.json'),
    settings: path.join(prefix, 'drive_c', 'users', 'test', 'AppData', 'Local', 'RewyndHQ', 'Launcher', 'settings.json'),
    career: path.join(prefix, 'drive_c', 'users', 'test', 'AppData', 'Local', 'RewyndFN', 'BackendData', 'profiles', 'career.json'),
  };
  fs.mkdirSync(path.join(engine, 'runtime', 'wine', 'bin'), { recursive: true });
  fs.mkdirSync(path.join(engine, 'runtime', 'wine', 'share', 'wine', 'fonts'), { recursive: true });
  fs.writeFileSync(path.join(engine, 'runtime', 'wine', 'bin', 'wine'), '#!/bin/bash\nprintf \'%s\\n\' "$*" >>"${FAKE_WINE_LOG:-/dev/null}"\n', { mode: 0o755 });
  fs.writeFileSync(path.join(engine, 'runtime', 'checked'), `${WINE_SHA} ${LIBS_SHA}\n`);
  fs.mkdirSync(path.join(prefix, 'dosdevices'), { recursive: true });
  fs.writeFileSync(path.join(prefix, 'rewynd-ready'), '');
  fs.writeFileSync(path.join(prefix, 'rewynd-fonts'), '');
  for (const [name, target] of Object.entries(kept)) {
    fs.mkdirSync(path.dirname(target), { recursive: true });
    fs.writeFileSync(target, `${name}-kept`);
  }
  fs.mkdirSync(path.join(engine, 'downloads'), { recursive: true });
  return { home, engine, game, kept };
}

function fakeCommands(root) {
  const bin = path.join(root, 'bin');
  fs.mkdirSync(bin, { recursive: true });
  const write = (name, source) => {
    const file = path.join(bin, name);
    fs.writeFileSync(file, source, { mode: 0o755 });
  };
  write('sw_vers', '#!/bin/bash\nprintf "14.6\\n"\n');
  write('arch', '#!/bin/bash\nexit 0\n');
  write('pgrep', '#!/bin/bash\nexit 1\n');
  write('curl', `#!/bin/bash
out=""
while [ "$#" -gt 0 ]; do
  if [ "$1" = "-o" ]; then out="$2"; shift 2; else shift; fi
done
[ -n "$out" ] || exit 98
printf 'resumable-data' >"$out"
printf 'called\\n' >"\${FAKE_CURL_MARKER:-/dev/null}"
if [ "\${FAKE_CURL_MODE:-fail}" = "hold" ]; then
  trap 'exit 130' INT
  while :; do sleep 1; done
fi
exit 97
`);
  return bin;
}

function runInstaller(script, context, extra = {}) {
  const result = spawnSync('/bin/bash', [script, '--repair'], {
    encoding: 'utf8',
    env: {
      ...process.env,
      HOME: context.home,
      USER: 'test',
      TMPDIR: path.dirname(script),
      PATH: `${context.bin}:${process.env.PATH}`,
      REWYND_AUTO_YES: '1',
      REWYND_NONINTERACTIVE: '1',
      REWYND_ENGINE_CACHE: context.cache,
      REWYND_ENGINE_SHA: context.packageSha,
      REWYND_ENGINE_URL: 'https://invalid.example/never-download.zip',
      REWYND_RETINA: '0',
      FAKE_WINE_LOG: context.wineLog,
      ...extra,
    },
    timeout: 30_000,
  });
  assert.ok(context.kept);
  return result;
}

async function stopDuringDownload(script, context) {
  const child = spawn('/bin/bash', [script, '--repair'], {
    detached: true,
    env: {
      ...process.env,
      HOME: context.home,
      USER: 'test',
      TMPDIR: path.dirname(script),
      PATH: `${context.bin}:${process.env.PATH}`,
      REWYND_AUTO_YES: '1',
      REWYND_NONINTERACTIVE: '1',
      REWYND_ENGINE_CACHE: context.cache,
      REWYND_ENGINE_SHA: context.packageSha,
      REWYND_ENGINE_URL: 'https://invalid.example/package.zip',
      FAKE_CURL_MODE: 'hold',
      FAKE_CURL_MARKER: context.curlMarker,
    },
    stdio: ['ignore', 'pipe', 'pipe'],
  });
  let output = '';
  child.stdout.on('data', (chunk) => { output += chunk; });
  child.stderr.on('data', (chunk) => { output += chunk; });
  const startedAt = Date.now();
  while (!fs.existsSync(context.curlMarker)) {
    if (Date.now() - startedAt > 10_000) throw new Error(`Downloader did not start: ${output}`);
    await new Promise((resolve) => setTimeout(resolve, 25));
  }
  process.kill(-child.pid, 'SIGINT');
  let timeout;
  const result = await Promise.race([
    new Promise((resolve) => child.once('close', (code, signal) => resolve({ code, signal }))),
    new Promise((resolve) => {
      timeout = setTimeout(() => resolve(null), 10_000);
      timeout.unref();
    }),
  ]);
  clearTimeout(timeout);
  if (!result) {
    process.kill(-child.pid, 'SIGKILL');
    throw new Error(`Installer did not stop: ${output}`);
  }
  return result;
}

test('Mac repair preserves user data, reuses cache, blocks downgrade and cancels safely', { skip: process.platform !== 'darwin' }, async (t) => {
  for (const command of ['zip', 'unzip', 'ditto', 'openssl', 'xxd']) {
    if (spawnSync('which', [command], { stdio: 'ignore' }).status !== 0) {
      t.skip(`requires ${command}`);
      return;
    }
  }
  const root = fs.mkdtempSync(path.join(os.tmpdir(), 'rewynd-install-test-'));
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  const { privateKey, publicKey } = crypto.generateKeyPairSync('ec', { namedCurve: 'prime256v1' });
  const publicBase64 = publicKey.export({ type: 'spki', format: 'der' }).toString('base64');
  const testKey = { key: privateKey };
  const archive = makePackage(root, publicBase64, testKey.key);
  const packageSha = sha256(archive);
  const context = {
    ...prepareHome(root),
    cache: path.join(root, 'home', 'Library', 'Application Support', 'Rewynd', 'Engine', 'downloads', 'engine.zip'),
    wineLog: path.join(root, 'wine-args.log'),
    packageSha,
    bin: fakeCommands(root),
    curlMarker: path.join(root, 'curl-called'),
  };
  fs.writeFileSync(path.join(context.engine, 'version'), '1.0.0\n');
  const script = path.join(root, 'install-test.sh');
  const source = fs.readFileSync(SCRIPT, 'utf8');
  assert.ok(source.includes(PRODUCTION_KEY));
  fs.writeFileSync(script, source.replace(PRODUCTION_KEY, publicBase64));

  const first = runInstaller(script, context, {
    REWYND_ENGINE_PACKAGE: archive,
    REWYND_ENGINE_SHA: packageSha,
    FAKE_CURL_MARKER: context.curlMarker,
    REWYND_RETINA: '1',
  });
  assert.equal(first.status, 0, `${first.stdout}\n${first.stderr}`);
  const retinaCommands = fs.readFileSync(context.wineLog, 'utf8');
  assert.match(retinaCommands, /RetinaMode .* \/d y \/f/);
  assert.match(retinaCommands, /LogPixels .* \/d 192 \/f/);
  assert.match(retinaCommands, /FontSmoothing .* \/d 2 \/f/);
  assert.match(retinaCommands, /FontSmoothingType .* \/d 2 \/f/);
  assert.equal(fs.readFileSync(path.join(context.game, 'RewyndEngine.exe'), 'utf8'), 'new branded launcher');
  for (const [name, target] of Object.entries(context.kept)) {
    assert.equal(fs.readFileSync(target, 'utf8'), `${name}-kept`);
  }
  assert.equal(fs.readFileSync(path.join(context.engine, 'version'), 'utf8').trim(), '1.1.0');
  assert.equal(sha256(context.cache), packageSha);

  fs.rmSync(context.curlMarker, { force: true });
  fs.rmSync(context.wineLog, { force: true });
  const cached = runInstaller(script, context, { FAKE_CURL_MARKER: context.curlMarker });
  assert.equal(cached.status, 0, `${cached.stdout}\n${cached.stderr}`);
  const standardCommands = fs.readFileSync(context.wineLog, 'utf8');
  assert.match(standardCommands, /RetinaMode .* \/d n \/f/);
  assert.match(standardCommands, /LogPixels .* \/d 96 \/f/);
  assert.equal(fs.existsSync(context.curlMarker), false, 'cache reuse must not call curl');
  for (const [name, target] of Object.entries(context.kept)) {
    assert.equal(fs.readFileSync(target, 'utf8'), `${name}-kept`);
  }

  fs.writeFileSync(path.join(context.engine, 'version'), '1.2.0\n');
  const newer = runInstaller(script, context, { FAKE_CURL_MARKER: context.curlMarker });
  assert.notEqual(newer.status, 0);
  assert.match(`${newer.stdout}\n${newer.stderr}`, /will not replace a newer install/);
  assert.equal(fs.readFileSync(path.join(context.engine, 'version'), 'utf8').trim(), '1.2.0');
  for (const [name, target] of Object.entries(context.kept)) {
    assert.equal(fs.readFileSync(target, 'utf8'), `${name}-kept`);
  }

  fs.writeFileSync(path.join(context.engine, 'version'), '1.1.0\n');
  fs.rmSync(context.cache, { force: true });
  fs.rmSync(context.curlMarker, { force: true });
  const stopped = await stopDuringDownload(script, context);
  assert.ok(stopped.signal === 'SIGINT' || stopped.code === 130 || stopped.code === 1, JSON.stringify(stopped));
  assert.equal(fs.readFileSync(`${context.cache}.partial`, 'utf8'), 'resumable-data');
  assert.equal(fs.existsSync(context.cache), false, 'a cancelled download must not become a verified cache');
  for (const [name, target] of Object.entries(context.kept)) {
    assert.equal(fs.readFileSync(target, 'utf8'), `${name}-kept`);
  }
});
