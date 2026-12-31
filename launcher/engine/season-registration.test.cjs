'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { registerSeasonBuild } = require('./season-registration.cjs');

function fixture(t) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), 'rewynd-registration-'));
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  const settingsPath = path.join(root, 'settings.json');
  const hostSettingsPath = path.join(root, 'Launcher', 'settings.json');
  const oldRoot = 'C:\\games\\Chapter 1 Seasons\\1.8-CL-3724489\\Fortnite';
  fs.writeFileSync(settingsPath, JSON.stringify({
    PlayerName: 'ExistingPlayer', BuildPath: oldRoot,
    Library: [{ Root: oldRoot, Version: '1.8', Changelist: 3724489, ExeStamp: 42 }],
    ActiveUserId: 'keep-me', Builds: [], SelectedBuild: '',
  }));
  fs.mkdirSync(path.dirname(hostSettingsPath), { recursive: true });
  fs.writeFileSync(hostSettingsPath, JSON.stringify({ SetupComplete: true, Password: 'do-not-change', Builds: [] }));
  return { settingsPath, hostSettingsPath, oldRoot };
}

test('season registration synchronizes both schemas and preserves existing account and 1.8 build', (t) => {
  const files = fixture(t);
  const root = 'C:\\games\\Chapter 2 Season 2';
  const result = registerSeasonBuild({
    ...files, root, changelist: 13498980, eraId: 12, version: '12.61', label: 'Chapter 2 · Season 2',
    packageFields: { LiveEvent: 'theDevice1261', LiveEventPlaylist: 'theDevice' },
  });
  const current = JSON.parse(fs.readFileSync(files.settingsPath, 'utf8'));
  const host = JSON.parse(fs.readFileSync(files.hostSettingsPath, 'utf8'));
  assert.equal(current.PlayerName, 'ExistingPlayer');
  assert.equal(current.ActiveUserId, 'keep-me');
  assert.equal(current.BuildPath, root);
  assert.equal(current.Library.length, 2);
  assert.deepEqual(current.Library[0], { Root: files.oldRoot, Version: '1.8', Changelist: 3724489, ExeStamp: 42 });
  assert.equal(current.Library[1].Changelist, 13498980);
  assert.equal(current.Library[1].LiveEvent, 'theDevice1261');
  assert.equal(current.SelectedBuild, result.name);
  assert.equal(host.Password, 'do-not-change');
  assert.equal(host.SelectedBuild, result.name);
  assert.equal(host.Builds[0].Path, root);
  assert.equal(host.Builds[0].Changelist, 13498980);
  assert.equal(host.Builds[0].ExecutablePath, `${root}\\FortniteGame\\Binaries\\Win64\\FortniteLauncher.exe`);
});

test('registering another season does not discard prior seasons or credentials', (t) => {
  const files = fixture(t);
  const common = { version: '14.60', label: 'Chapter 2 · Season 4' };
  registerSeasonBuild({ ...files, ...common, root: 'C:\\games\\Chapter 2 Season 4', changelist: 14786821, eraId: 14 });
  const current = JSON.parse(fs.readFileSync(files.settingsPath, 'utf8'));
  assert.equal(current.Library.length, 2);
  assert.equal(current.Library[0].Changelist, 3724489);
  assert.equal(current.Library[1].Changelist, 14786821);
  assert.equal(current.BuildPath, 'C:\\games\\Chapter 2 Season 4');
  const host = JSON.parse(fs.readFileSync(files.hostSettingsPath, 'utf8'));
  assert.equal(host.Password, 'do-not-change');
  assert.equal(host.SetupComplete, true);
});

test('same root registration updates rather than duplicates a season', (t) => {
  const files = fixture(t);
  const registration = { ...files, root: 'C:\\games\\Season4', changelist: 14786821, eraId: 14, version: '14.60', label: 'Chapter 2 · Season 4' };
  registerSeasonBuild(registration);
  registerSeasonBuild({ ...registration, packageFields: { LiveEvent: 'galactusEvent1460' } });
  const current = JSON.parse(fs.readFileSync(files.settingsPath, 'utf8'));
  const host = JSON.parse(fs.readFileSync(files.hostSettingsPath, 'utf8'));
  assert.equal(current.Library.length, 2);
  assert.equal(current.Builds.length, 1);
  assert.equal(current.Builds[0].LiveEvent, 'galactusEvent1460');
  assert.equal(host.Builds.length, 1);
});
