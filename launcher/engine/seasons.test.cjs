'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { buildEraId, selectSeasonBuild } = require('./seasons.cjs');
const { readSeasonLibrary } = require('../../local-bridge/library.cjs');

function fixture(t) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), 'rewynd-seasons-'));
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  const prefixDir = path.join(root, 'prefix');
  const settingsPath = path.join(root, 'settings.json');
  const builds = [
    {
      Name: 'Rewynd 1.8',
      Path: 'C:\\rewynd-one',
      Changelist: 3724489,
      ExecutablePath: 'C:\\rewynd-one\\game.exe',
      ClientDlls: ['Redirect', 'Client'],
    },
    {
      Name: 'Chapter 2 · Season 4',
      Path: 'C:\\rewynd-fourteen',
      Changelist: 14786821,
      ExecutablePath: 'C:\\rewynd-fourteen\\game.exe',
    },
  ];
  for (const folder of ['rewynd-one', 'rewynd-fourteen']) {
    const executable = path.join(prefixDir, 'drive_c', folder, 'game.exe');
    fs.mkdirSync(path.dirname(executable), { recursive: true });
    fs.writeFileSync(executable, 'fixture');
  }
  Object.assign(builds[1], {
    SeasonPackage: 'rewynd.full-season-package.v1',
    SeasonPackageContentSha256: 'a'.repeat(64),
    LiveEvent: 'galactusEvent1460',
    LiveEventPlaylist: 'galactusEvent',
  });
  fs.writeFileSync(path.join(prefixDir, 'drive_c', 'rewynd-fourteen', '.rewynd-build.json'), JSON.stringify({
    contract: 'rewynd.full-season-package.v1',
    id: 'chapter2-season4',
    changelist: 14786821,
    eraId: 14,
    launchExe: 'FortniteGame/Binaries/Win64/FortniteLauncher.exe',
    content: {
      contract: 'rewynd.full-season-package.v1',
      sha256: 'a'.repeat(64),
      liveEvent: 'galactusEvent1460',
      ltm: 'galactusEvent',
      totalBytes: 1,
      networkBytes: 0,
    },
  }));
  fs.writeFileSync(settingsPath, JSON.stringify({
    Version: 3,
    SelectedBuild: builds[0].Name,
    Builds: builds,
    Backend: { Port: 5595 },
  }));
  return { root, prefixDir, settingsPath, builds };
}

function select(options) {
  return selectSeasonBuild({
    platform: 'darwin',
    readLibrary: readSeasonLibrary,
    async loadCapabilities(build) {
      return {
        manifestVersion: 1,
        known: true,
        era: { season: buildEraId(build) },
        capabilities: { battleRoyale: true, matchmaking: true, bots: true },
      };
    },
    ...options,
  });
}

async function realCapabilities(build) {
  const modulePath = path.join(__dirname, '..', '..', 'engine', 'backend', 'src', 'builds', 'capabilities.js');
  const { capabilityManifest } = await import(pathToFileURL(modulePath).href);
  return capabilityManifest(build.Changelist);
}

test('maps real builds to stable era ids', () => {
  assert.equal(buildEraId({ Changelist: 3724489 }), 1);
  assert.equal(buildEraId({ changelist: 14786821 }), 14);
  assert.equal(buildEraId({ EraId: 8, Changelist: 3724489 }), 8);
  assert.equal(buildEraId({ Name: 'Rewynd v8.50' }), 8);
  assert.equal(buildEraId({ Path: 'C:\\Builds\\14.60' }), 14);
  assert.equal(buildEraId({ Name: 'Custom build' }), null);
});

test('validates input and missing Engine settings', async (t) => {
  const { root } = fixture(t);
  const missing = await select({ eraId: 1, settingsPath: path.join(root, 'missing.json'), prefixDir: root });
  assert.equal(missing.ok, false);
  assert.equal(missing.code, 'engine-required');
  const invalid = await select({ eraId: 99, settingsPath: path.join(root, 'missing.json'), prefixDir: root });
  assert.equal(invalid.code, 'invalid-season');
});

test('does not mark an era selected when its executable is absent', async (t) => {
  const { prefixDir, settingsPath, builds } = fixture(t);
  fs.rmSync(path.join(prefixDir, 'drive_c', 'rewynd-fourteen', 'game.exe'));
  const result = await select({ eraId: 14, settingsPath, prefixDir });
  assert.equal(result.ok, false);
  assert.equal(result.code, 'season-not-installed');
  assert.equal(JSON.parse(fs.readFileSync(settingsPath, 'utf8')).SelectedBuild, builds[0].Name);
});

test('does not select a client-only 14.60 install without its event package receipt', async (t) => {
  const { prefixDir, settingsPath } = fixture(t);
  fs.rmSync(path.join(prefixDir, 'drive_c', 'rewynd-fourteen', '.rewynd-build.json'));
  const result = await select({ eraId: 14, settingsPath, prefixDir });
  assert.equal(result.ok, false);
  assert.equal(result.code, 'season-not-installed');
});

test('blocks a build change while the Engine is running', async (t) => {
  const { prefixDir, settingsPath, builds } = fixture(t);
  const before = fs.readFileSync(settingsPath, 'utf8');
  const result = await select({ eraId: 14, settingsPath, prefixDir, running: true });
  assert.equal(result.ok, false);
  assert.equal(result.code, 'engine-running');
  assert.equal(fs.readFileSync(settingsPath, 'utf8'), before);
  assert.equal(JSON.parse(before).SelectedBuild, builds[0].Name);
});

test('allows the current build while running without rewriting settings', async (t) => {
  const { prefixDir, settingsPath } = fixture(t);
  const before = fs.readFileSync(settingsPath, 'utf8');
  const result = await select({ eraId: 1, settingsPath, prefixDir, running: true });
  assert.deepEqual(result, { ok: true, eraId: 1, name: 'Rewynd 1.8' });
  assert.equal(fs.readFileSync(settingsPath, 'utf8'), before);
});

test('selects an installed era atomically and preserves Engine settings', async (t) => {
  const { root, prefixDir, settingsPath } = fixture(t);
  const result = await select({ eraId: 14, settingsPath, prefixDir });
  assert.equal(result.ok, true);
  assert.equal(result.name, 'Chapter 2 · Season 4');
  const settings = JSON.parse(fs.readFileSync(settingsPath, 'utf8'));
  assert.equal(settings.SelectedBuild, 'Chapter 2 · Season 4');
  assert.equal(settings.Version, 3);
  assert.deepEqual(settings.Backend, { Port: 5595 });
  assert.deepEqual(settings.Builds[0].ClientDlls, ['Redirect', 'Client']);
  assert.equal(settings.Builds.length, 2);
  assert.deepEqual(fs.readdirSync(root).filter((name) => name.includes('.tmp')), []);
});

test('loads the real backend capability registry before selecting a build', async (t) => {
  const { prefixDir, settingsPath } = fixture(t);
  const result = await select({ eraId: 1, settingsPath, prefixDir, loadCapabilities: realCapabilities });
  assert.deepEqual(result, { ok: true, eraId: 1, name: 'Rewynd 1.8' });
});

test('rejects an unregistered exact build without changing settings', async (t) => {
  const { prefixDir, settingsPath, builds } = fixture(t);
  builds[0].Changelist = 99999999;
  fs.writeFileSync(settingsPath, JSON.stringify({ Version: 3, SelectedBuild: builds[0].Name, Builds: builds }));
  const before = fs.readFileSync(settingsPath, 'utf8');
  const result = await select({ eraId: 1, settingsPath, prefixDir, loadCapabilities: realCapabilities });
  assert.equal(result.ok, false);
  assert.equal(result.code, 'season-unregistered');
  assert.equal(fs.readFileSync(settingsPath, 'utf8'), before);
});

test('fails closed when capability loading or required gameplay capabilities fail', async (t) => {
  const { prefixDir, settingsPath } = fixture(t);
  const before = fs.readFileSync(settingsPath, 'utf8');
  const unloadable = await select({
    eraId: 14,
    settingsPath,
    prefixDir,
    async loadCapabilities() { throw new Error('missing module'); },
  });
  assert.equal(unloadable.code, 'engine-capabilities-required');
  const mismatched = await select({
    eraId: 14,
    settingsPath,
    prefixDir,
    async loadCapabilities() {
      return { manifestVersion: 1, known: true, era: { season: 13 }, capabilities: { battleRoyale: true, matchmaking: true, bots: true } };
    },
  });
  assert.equal(mismatched.code, 'season-era-mismatch');
  const unsupported = await select({
    eraId: 14,
    settingsPath,
    prefixDir,
    async loadCapabilities() {
      return { manifestVersion: 1, known: true, era: { season: 14 }, capabilities: { battleRoyale: true, matchmaking: true, bots: false } };
    },
  });
  assert.equal(unsupported.code, 'season-unsupported');
  assert.equal(fs.readFileSync(settingsPath, 'utf8'), before);
});
