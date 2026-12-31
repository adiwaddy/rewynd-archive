'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { inspectSeasonPackage, writeFileAtomic } = require('./season-package-status.cjs');
const { registerSeasonBuild } = require('./season-registration.cjs');
const { FULL_SEASON_PACKAGE_CONTRACT } = require('./season-package.cjs');

const descriptor = {
  id: 'chapter2-season4', label: 'Chapter 2 · Season 4', version: '14.60', changelist: 14786821,
};
const launchExe = 'FortniteGame/Binaries/Win64/FortniteLauncher.exe';
const support = {
  contract: FULL_SEASON_PACKAGE_CONTRACT,
  changelist: descriptor.changelist,
  sha256: 'a'.repeat(64),
  totalBytes: 100,
  liveEvent: { id: 'galactusEvent1460', name: 'The Devourer of Worlds' },
  ltm: { id: 'galactusEvent', event: 'galactusEvent1460' },
};

function fixture(t) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), 'rewynd-package-status-'));
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  const outputDir = path.join(root, 'Builds', 'Chapter 2 Season 4');
  const markerPath = path.join(outputDir, '.rewynd-build.json');
  const settingsPath = path.join(root, 'settings.json');
  const windowsRoot = 'C:\\RewyndFN\\Builds\\Chapter 2 Season 4';
  fs.mkdirSync(path.join(outputDir, path.dirname(launchExe)), { recursive: true });
  fs.writeFileSync(path.join(outputDir, launchExe), 'real client');
  registerSeasonBuild({
    settingsPath,
    root: windowsRoot,
    changelist: descriptor.changelist,
    eraId: 14,
    version: descriptor.version,
    label: descriptor.label,
    packageFields: {
      SeasonPackage: FULL_SEASON_PACKAGE_CONTRACT,
      SeasonPackageContentSha256: support.sha256,
      LiveEvent: support.liveEvent.id,
      LiveEventPlaylist: support.ltm.id,
    },
  });
  const marker = {
    contract: FULL_SEASON_PACKAGE_CONTRACT,
    id: descriptor.id,
    label: descriptor.label,
    buildVersion: descriptor.version,
    changelist: descriptor.changelist,
    eraId: 14,
    launchExe,
    installedAt: new Date().toISOString(),
    content: {
      contract: FULL_SEASON_PACKAGE_CONTRACT,
      sha256: support.sha256,
      liveEvent: support.liveEvent.id,
      ltm: support.ltm.id,
      totalBytes: 100,
      networkBytes: 0,
    },
  };
  writeFileAtomic(markerPath, marker);
  return { descriptor, outputDir, windowsRoot, markerPath, settingsPath, enginePackageRoot: root, marker };
}

test('package status requires client, registration and matching historical event support', async (t) => {
  const files = fixture(t);
  const options = { ...files, verifySupport: async () => support };
  const complete = await inspectSeasonPackage(options);
  assert.equal(complete.installed, true);
  assert.equal(complete.content.liveEvent.id, 'galactusEvent1460');

  const changed = await inspectSeasonPackage({ ...options, verifySupport: async () => ({ ...support, sha256: 'b'.repeat(64) }) });
  assert.equal(changed.installed, false);

  const missingSupport = await inspectSeasonPackage({ ...options, verifySupport: async () => { throw new Error('unsupported'); } });
  assert.equal(missingSupport.installed, false);

  const settings = JSON.parse(fs.readFileSync(files.settingsPath, 'utf8'));
  delete settings.Library[0].SeasonPackageContentSha256;
  fs.writeFileSync(files.settingsPath, JSON.stringify(settings));
  const unregistered = await inspectSeasonPackage(options);
  assert.equal(unregistered.installed, false);

  for (const key of ['SeasonPackage', 'SeasonPackageContentSha256', 'LiveEvent', 'LiveEventPlaylist']) {
    delete settings.Library[0][key];
  }
  fs.writeFileSync(files.settingsPath, JSON.stringify(settings));
  const stockEngineSave = await inspectSeasonPackage(options);
  assert.equal(stockEngineSave.installed, true, 'normal Engine saves do not invalidate the durable marker');

  Object.assign(settings.Library[0], {
    SeasonPackage: FULL_SEASON_PACKAGE_CONTRACT,
    SeasonPackageContentSha256: support.sha256,
    LiveEvent: support.liveEvent.id,
    LiveEventPlaylist: support.ltm.id,
  });
  for (const [key, staleValue] of [
    ['SeasonPackage', 'stale-package'],
    ['SeasonPackageContentSha256', 'b'.repeat(64)],
    ['LiveEvent', 'staleEvent'],
    ['LiveEventPlaylist', 'stalePlaylist'],
  ]) {
    const original = settings.Library[0][key];
    settings.Library[0][key] = staleValue;
    fs.writeFileSync(files.settingsPath, JSON.stringify(settings));
    const staleRegistration = await inspectSeasonPackage(options);
    assert.equal(staleRegistration.installed, false, `surviving ${key} metadata must agree with the marker`);
    settings.Library[0][key] = original;
  }
});

test('client files without a verified package marker are not a complete season', async (t) => {
  const files = fixture(t);
  fs.rmSync(files.markerPath);
  const missing = await inspectSeasonPackage({ ...files, verifySupport: async () => support });
  assert.equal(missing.installed, false);

  writeFileAtomic(files.markerPath, files.marker);
  const marker = { ...files.marker, content: { ...files.marker.content, sha256: 'c'.repeat(64) } };
  writeFileAtomic(files.markerPath, marker);
  const mismatched = await inspectSeasonPackage({ ...files, verifySupport: async () => support });
  assert.equal(mismatched.installed, false);

  fs.rmSync(path.join(files.outputDir, launchExe));
  const noClient = await inspectSeasonPackage({ ...files, marker, verifySupport: async () => ({ ...support, sha256: 'c'.repeat(64) }) });
  assert.equal(noClient.installed, false);
});
