'use strict';

const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const fs = require('node:fs');
const fsp = fs.promises;
const http = require('node:http');
const os = require('node:os');
const path = require('node:path');
const { test } = require('node:test');
const { LocalBridge } = require('./bridge.cjs');
const { readSeasonLibrary, windowsExecutablePath } = require('./library.cjs');
const { browserProtocolUrl, parseProtocolRequest } = require('./protocol.cjs');
const { SessionStore } = require('./sessions.cjs');

const ORIGIN = 'http://127.0.0.1:5173';
const OTHER_ORIGIN = 'https://evil.example';

function address(base) {
  return `http://127.0.0.1:${base.address().port}`;
}

async function api(base, method, route, { token, csrf, origin = ORIGIN, body, host } = {}) {
  const response = await fetch(`${address(base)}${route}`, {
    method,
    headers: {
      Origin: origin,
      ...(host ? { Host: host } : {}),
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...(csrf ? { 'X-Rewynd-CSRF': csrf } : {}),
      ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
    },
    ...(body === undefined ? {} : { body: JSON.stringify(body) }),
  });
  const text = await response.text();
  return { status: response.status, headers: response.headers, body: text ? JSON.parse(text) : null };
}

async function fixture(options = {}) {
  const stateDir = await fsp.mkdtemp(path.join(os.tmpdir(), 'rewynd-local-bridge-'));
  const calls = { install: 0, launch: [], libraryInstall: [], cancel: 0 };
  const bridge = new LocalBridge({
    stateDir,
    port: 0,
    allowedOrigins: new Set([ORIGIN]),
    getEngineStatus: () => ({
      platform: 'darwin', arch: 'arm64', supported: true, installed: true, installing: false,
      running: false, version: '1.1.0', expectedVersion: '1.1.0', offlineReady: true,
      graphicsPreset: 'smooth', installMethod: 'one-click',
      appPath: '/must/not/leak', dataDir: '/must/not/leak',
      seasons: [{ name: 'Rewynd 1.8', changelist: 3724489, installed: true, selected: true }],
    }),
    installEngine: () => {
      calls.install += 1;
      return { ok: true, started: true };
    },
    getLibraryStatus: (eraId) => ({
      id: `chapter2-season${eraId === 12 ? 2 : 4}`, label: 'Full season', eraId, installed: false,
      build: { buildVersion: eraId === 12 ? '12.61' : '14.60', changelist: eraId === 12 ? 13498980 : 14786821, eraId },
      outputDir: '/must/not/leak', cacheDir: '/must/not/leak', cache: { logicalBytes: 123, allocatedBytes: 100 },
      job: { active: true, stage: 'downloading-and-preparing', completedBytes: 40, totalBytes: 100, wholeCompletedBytes: 40, wholeTotalBytes: 100, networkBytes: 20 },
    }),
    installLibrary: (eraId) => {
      calls.libraryInstall.push(eraId);
      return { ok: true, started: true };
    },
    cancelLibrary: () => {
      calls.cancel += 1;
      return { ok: true };
    },
    launchEngine: (eraId) => {
      calls.launch.push(eraId);
      return { ok: true };
    },
    ...options,
  });
  await bridge.start();
  return { bridge, calls, stateDir };
}

function pairRequest(intent = 'connect') {
  const request = parseProtocolRequest(browserProtocolUrl({
    session: '1'.repeat(32),
    proof: 'p'.repeat(43),
    origin: ORIGIN,
    intent,
  }));
  assert.equal(request.kind, 'pair');
  return request;
}

test('deep links are strictly parsed and contain no commands', () => {
  const request = pairRequest('install');
  assert.deepEqual(request, {
    kind: 'pair', session: '1'.repeat(32), proof: 'p'.repeat(43), origin: ORIGIN, intent: 'install',
  });
  assert.deepEqual(parseProtocolRequest('rewynd://play'), { kind: 'open' });
  assert.equal(parseProtocolRequest('rewynd://play?exec=calc.exe'), null);
  assert.equal(parseProtocolRequest('https://play'), null);
  assert.equal(parseProtocolRequest(browserProtocolUrl({ ...request, origin: 'file:///tmp/pwn' })), null);
  assert.equal(parseProtocolRequest(browserProtocolUrl({ ...request, proof: 'short' })), null);
  assert.equal(parseProtocolRequest(`rewynd://play?${'x'.repeat(2100)}`), null);
});

test('health, preflight and Host/origin defenses', async (t) => {
  const { bridge } = await fixture();
  t.after(() => bridge.stop());
  const health = await api(bridge, 'GET', '/health');
  assert.equal(health.status, 200);
  assert.equal(health.body.bridge, 'rewynd-local');
  assert.ok(health.body.capabilities.includes('library.v1'));
  assert.equal(health.body.pairingRequired, true);
  assert.equal(health.headers.get('access-control-allow-origin'), ORIGIN);
  assert.equal(health.headers.get('cache-control'), 'no-store');
  const preflight = await fetch(`${address(bridge)}/v1/play`, {
    method: 'OPTIONS',
    headers: {
      Origin: ORIGIN,
      'Access-Control-Request-Method': 'POST',
      'Access-Control-Request-Private-Network': 'true',
    },
  });
  assert.equal(preflight.status, 204);
  assert.equal(preflight.headers.get('access-control-allow-private-network'), 'true');
  assert.equal((await api(bridge, 'GET', '/health', { origin: OTHER_ORIGIN })).status, 403);
  const rebound = await new Promise((resolve) => {
    const request = http.request(address(bridge), {
      method: 'GET', path: '/health', headers: { Origin: ORIGIN, Host: `evil.example:${bridge.address().port}` },
    }, (response) => {
      response.resume();
      response.on('end', () => resolve(response.statusCode));
    });
    request.end();
  });
  assert.equal(rebound, 403);
  assert.equal((await api(bridge, 'GET', '/v1/status')).status, 401);
  assert.equal((await api(bridge, 'GET', '/v1/unknown')).status, 404);
});

test('native-approved pairing yields origin-bound session and CSRF tokens', async (t) => {
  const { bridge, calls, stateDir } = await fixture();
  t.after(async () => {
    await bridge.stop();
    await fsp.rm(stateDir, { recursive: true, force: true });
  });
  const request = pairRequest('play');
  bridge.beginPair(request);
  const pending = await api(bridge, 'POST', '/v1/pair', { body: { session: request.session, proof: request.proof } });
  assert.equal(pending.status, 202);
  bridge.settlePair(request.session, true);
  const paired = await api(bridge, 'POST', '/v1/pair', { body: { session: request.session, proof: request.proof } });
  assert.equal(paired.status, 200);
  assert.equal(paired.body.token.length, 43);
  assert.equal(paired.body.csrfToken.length, 43);
  const { token, csrfToken } = paired.body;

  const wrongOrigin = await api(bridge, 'POST', '/v1/pair', {
    origin: OTHER_ORIGIN, body: { session: request.session, proof: request.proof },
  });
  assert.equal(wrongOrigin.status, 403);
  const status = await api(bridge, 'GET', '/v1/status', { token });
  assert.equal(status.status, 200);
  assert.equal(status.body.engine.offlineReady, true);
  assert.equal(status.body.engine.graphicsPreset, 'smooth');
  assert.equal(status.body.engine.seasons.length, 1);
  assert.equal('appPath' in status.body.engine, false);
  assert.equal('dataDir' in status.body.engine, false);

  assert.equal((await api(bridge, 'POST', '/v1/play', { token, body: { eraId: 1 } })).status, 403);
  assert.equal((await api(bridge, 'POST', '/v1/play', { token, csrf: 'wrong', body: { eraId: 1 } })).status, 403);
  assert.equal(calls.launch.length, 0);
  const played = await api(bridge, 'POST', '/v1/play', { token, csrf: csrfToken, body: { eraId: 1 } });
  assert.equal(played.status, 200);
  assert.deepEqual(calls.launch, [1]);

  const installed = await api(bridge, 'POST', '/v1/install', { token, csrf: csrfToken, body: {} });
  assert.equal(installed.status, 200);
  assert.equal(calls.install, 1);
  const library = await api(bridge, 'GET', '/v1/library?eraId=12', { token });
  assert.equal(library.status, 200);
  assert.equal(library.body.library.id, 'chapter2-season2');
  assert.equal(library.body.library.job.wholeTotalBytes, 100);
  assert.equal('outputDir' in library.body.library, false);
  assert.equal('cacheDir' in library.body.library, false);
  const libraryInstall = await api(bridge, 'POST', '/v1/library/install', { token, csrf: csrfToken, body: { eraId: 12 } });
  assert.equal(libraryInstall.status, 200);
  assert.deepEqual(calls.libraryInstall, [12]);
  assert.equal((await api(bridge, 'POST', '/v1/library/install', { token, csrf: csrfToken, body: { eraId: 13 } })).status, 400);
  const paused = await api(bridge, 'POST', '/v1/library/cancel', { token, csrf: csrfToken, body: {} });
  assert.equal(paused.status, 200);
  assert.equal(calls.cancel, 1);
  const denied = await api(bridge, 'POST', '/v1/play', {
    token, csrf: csrfToken, body: { eraId: 1, command: 'open -a Calculator' },
  });
  assert.equal(denied.status, 400);
  assert.deepEqual(calls.launch, [1]);

  const saved = await fsp.readFile(path.join(stateDir, 'sessions.json'), 'utf8');
  const persisted = JSON.parse(saved);
  assert.equal(persisted.sessions[request.session].origin, ORIGIN);
  assert.equal(persisted.sessions[request.session].proofHash.length, 64);
  assert.equal(saved.includes(request.proof), false);
  const restored = new SessionStore({ stateDir });
  assert.equal(restored.authenticate(token).origin, ORIGIN);
  assert.equal(restored.authorize(restored.authenticate(token), csrfToken), true);

  const revoked = await api(bridge, 'POST', '/v1/revoke', { token, csrf: csrfToken, body: {} });
  assert.equal(revoked.status, 200);
  assert.equal((await api(bridge, 'GET', '/v1/status', { token })).status, 401);
});

test('full-season bridge exposes one authenticated install/status/pause contract without paths', async (t) => {
  const { bridge, calls, stateDir } = await fixture();
  t.after(async () => {
    await bridge.stop();
    await fsp.rm(stateDir, { recursive: true, force: true });
  });
  const request = pairRequest('install');
  bridge.beginPair(request);
  await api(bridge, 'POST', '/v1/pair', { body: { session: request.session, proof: request.proof } });
  bridge.settlePair(request.session, true);
  const paired = await api(bridge, 'POST', '/v1/pair', { body: { session: request.session, proof: request.proof } });
  assert.equal(paired.status, 200);
  const { token, csrfToken } = paired.body;

  const noCsrf = await api(bridge, 'POST', '/v1/library/install', { token, body: { eraId: 12 } });
  assert.equal(noCsrf.status, 403);
  assert.deepEqual(calls.libraryInstall, []);
  const installed = await api(bridge, 'POST', '/v1/library/install', { token, csrf: csrfToken, body: { eraId: 12 } });
  assert.equal(installed.status, 200);
  assert.equal(installed.body.started, true);
  assert.deepEqual(calls.libraryInstall, [12]);

  const library = await api(bridge, 'GET', '/v1/library?eraId=14', { token });
  assert.equal(library.status, 200);
  assert.equal(library.body.library.eraId, 14);
  assert.equal(library.body.library.job.wholeCompletedBytes, 40);
  assert.equal(library.body.library.job.wholeTotalBytes, 100);
  assert.equal('outputDir' in library.body.library, false);
  assert.equal('cacheDir' in library.body.library, false);
  assert.equal(JSON.stringify(library.body).includes('/must/not/leak'), false);
  assert.equal((await api(bridge, 'GET', '/v1/library?eraId=1', { token })).status, 400);
  assert.equal((await api(bridge, 'GET', '/v1/library?eraId=14&command=calc', { token })).status, 400);
  assert.equal((await api(bridge, 'POST', '/v1/library/install', { token, csrf: csrfToken, body: { eraId: 14, command: 'calc' } })).status, 400);
  assert.deepEqual(calls.libraryInstall, [12]);

  const cancelled = await api(bridge, 'POST', '/v1/library/cancel', { token, csrf: csrfToken, body: {} });
  assert.equal(cancelled.status, 200);
  assert.equal(calls.cancel, 1);
});

test('denied, invalid and bounded requests never reach the Engine', async (t) => {
  const { bridge, calls, stateDir } = await fixture();
  t.after(async () => {
    await bridge.stop();
    await fsp.rm(stateDir, { recursive: true, force: true });
  });
  const request = pairRequest();
  bridge.beginPair(request);
  bridge.settlePair(request.session, false);
  assert.equal((await api(bridge, 'POST', '/v1/pair', { body: { session: request.session, proof: request.proof } })).status, 403);
  assert.equal(calls.install, 0);
  assert.deepEqual(calls.launch, []);
  const missingPair = await api(bridge, 'POST', '/v1/pair', { body: { session: '2'.repeat(32), proof: request.proof } });
  assert.equal(missingPair.status, 404);
  assert.equal(missingPair.headers.get('access-control-allow-origin'), ORIGIN, 'error responses need CORS headers in real Chrome');
  const badRequest = await api(bridge, 'POST', '/v1/pair', { body: { session: request.session, proof: request.proof, url: 'https://attacker' } });
  assert.equal(badRequest.status, 400);
  const response = await fetch(`${address(bridge)}/v1/pair`, {
    method: 'POST', headers: { Origin: ORIGIN, 'Content-Type': 'application/json' }, body: 'x'.repeat(5000),
  });
  assert.equal(response.status, 413);
  await response.text();
});

test('local season detection reports real files without exposing profile paths', async (t) => {
  const root = await fsp.mkdtemp(path.join(os.tmpdir(), 'rewynd-library-'));
  t.after(() => fsp.rm(root, { recursive: true, force: true }));
  const prefixDir = path.join(root, 'prefix');
  const relative = 'users/player/AppData/Local/RewyndFN/Builds/Chapter 1 Seasons/1.8/FortniteGame/Binaries/Win64/game.exe';
  const executable = path.join(prefixDir, 'drive_c', ...relative.split('/'));
  await fsp.mkdir(path.dirname(executable), { recursive: true });
  await fsp.writeFile(executable, 'fixture');
  const windowsPath = `C:\\${relative.replaceAll('/', '\\')}`;
  const settingsPath = path.join(root, 'settings.json');
  await fsp.writeFile(settingsPath, JSON.stringify({
    SelectedBuild: 'Rewynd 1.8',
    Builds: [{ Name: 'Rewynd 1.8', Changelist: 3724489, ExecutablePath: windowsPath }],
  }));
  const report = readSeasonLibrary({ settingsPath, platform: 'darwin', prefixDir });
  assert.equal(report.offlineReady, true);
  assert.equal(report.selectedSeason, 'Rewynd 1.8');
  assert.equal(report.seasons[0].installed, true);
  assert.equal(JSON.stringify(report).includes(root), false);
  assert.equal(windowsExecutablePath('C:\\..\\outside', { platform: 'darwin', prefixDir }), null);
  const currentRelative = 'users/player/AppData/Local/RewyndFN/Builds/Chapter 1 Seasons/1.8/Fortnite/Fortnite/FortniteGame/Binaries/Win64/FortniteClient-Win64-Shipping.exe';
  const currentExe = path.join(prefixDir, 'drive_c', ...currentRelative.split('/'));
  await fsp.mkdir(path.dirname(currentExe), { recursive: true });
  await fsp.writeFile(currentExe, 'fixture');
  const currentRoot = currentRelative.slice(0, currentRelative.indexOf('/FortniteGame/')).replaceAll('/', '\\');
  await fsp.writeFile(settingsPath, JSON.stringify({
    BuildPath: `C:\\${currentRoot}`,
    Library: [{ Root: `C:\\${currentRoot}`, Version: '1.8', Changelist: 3724489 }],
  }));
  const currentReport = readSeasonLibrary({ settingsPath, platform: 'darwin', prefixDir });
  assert.equal(currentReport.seasons[0].installed, true, 'Library builds use their real Shipping executable');
  assert.equal(currentReport.selectedSeason, 'RewyndFN 1.8 (CL-3724489)');
  report.seasons[0].installed = false;
  assert.equal(readSeasonLibrary({ settingsPath: path.join(root, 'missing.json'), platform: 'darwin', prefixDir }).offlineReady, false);
});

test('full-season local status requires a matching client and event receipt', async (t) => {
  const root = await fsp.mkdtemp(path.join(os.tmpdir(), 'rewynd-full-season-library-'));
  t.after(() => fsp.rm(root, { recursive: true, force: true }));
  const prefixDir = path.join(root, 'prefix');
  const outputDir = path.join(prefixDir, 'drive_c', 'Builds', 'Season4');
  const launchExe = path.join(outputDir, 'FortniteGame', 'Binaries', 'Win64', 'FortniteLauncher.exe');
  await fsp.mkdir(path.dirname(launchExe), { recursive: true });
  await fsp.writeFile(launchExe, 'real client');
  const windowsRoot = 'C:\\Builds\\Season4';
  const sha256 = 'a'.repeat(64);
  const settingsPath = path.join(root, 'settings.json');
  const registration = {
    Root: windowsRoot,
    Version: '14.60',
    Changelist: 14786821,
    EraId: 14,
    SeasonPackage: 'rewynd.full-season-package.v1',
    SeasonPackageContentSha256: sha256,
    LiveEvent: 'galactusEvent1460',
    LiveEventPlaylist: 'galactusEvent',
  };
  await fsp.writeFile(settingsPath, JSON.stringify({ BuildPath: windowsRoot, Library: [registration] }));
  const status = () => readSeasonLibrary({ settingsPath, platform: 'darwin', prefixDir });
  assert.equal(status().seasons[0].installed, false, 'client files alone are not a complete season');
  assert.equal(status().seasons[0].packageRequired, true);
  assert.equal(status().seasons[0].packageReady, false);
  assert.equal(status().offlineReady, false);

  const marker = {
    contract: 'rewynd.full-season-package.v1',
    id: 'chapter2-season4',
    buildVersion: '14.60',
    changelist: 14786821,
    eraId: 14,
    launchExe: 'FortniteGame/Binaries/Win64/FortniteLauncher.exe',
    content: {
      contract: 'rewynd.full-season-package.v1', sha256,
      liveEvent: 'galactusEvent1460', ltm: 'galactusEvent', totalBytes: 100, networkBytes: 0,
    },
  };
  await fsp.writeFile(path.join(outputDir, '.rewynd-build.json'), JSON.stringify(marker));
  assert.equal(status().seasons[0].installed, true);
  assert.equal(status().seasons[0].packageReady, true);
  assert.equal(status().offlineReady, true);
  assert.equal(JSON.stringify(status()).includes(root), false, 'no native profile paths leak to Chrome');

  const stockRegistration = { Root: windowsRoot, Version: '14.60', Changelist: 14786821, EraId: 14 };
  await fsp.writeFile(settingsPath, JSON.stringify({ BuildPath: windowsRoot, Library: [stockRegistration] }));
  assert.equal(status().seasons[0].installed, true, 'stock Engine saves may discard custom fields without discarding the durable marker');
  assert.equal(status().seasons[0].packageReady, true);

  await fsp.writeFile(settingsPath, JSON.stringify({ BuildPath: windowsRoot, Library: [{ ...registration, SeasonPackageContentSha256: 'b'.repeat(64) }] }));
  assert.equal(status().seasons[0].installed, false, 'a stale Engine registration cannot bypass the package receipt');
  assert.equal(status().seasons[0].packageReady, false);
});

test('raw HTTP cannot bypass the JSON body limit', async (t) => {
  const { bridge, stateDir } = await fixture();
  t.after(async () => {
    await bridge.stop();
    await fsp.rm(stateDir, { recursive: true, force: true });
  });
  const token = crypto.randomBytes(32).toString('base64url');
  const result = await new Promise((resolve) => {
    const request = http.request(`${address(bridge)}/v1/status`, {
      method: 'GET', headers: { Origin: ORIGIN, Authorization: `Bearer ${token}` },
    }, (response) => {
      let text = '';
      response.on('data', (chunk) => { text += chunk; });
      response.on('end', () => resolve({ status: response.statusCode, body: JSON.parse(text) }));
    });
    request.end();
  });
  assert.equal(result.status, 401);
  assert.equal(result.body.code, 'session_required');
});
