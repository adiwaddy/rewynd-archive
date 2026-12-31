'use strict';

const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const test = require('node:test');
const {
  PRESETS,
  normalizePreset,
  applyIniPreset,
  applyGraphicsPreset,
  engineConfigPaths,
} = require('./graphics.cjs');

test('normalizes unknown presets without silently selecting quality', () => {
  assert.equal(normalizePreset('balanced'), 'balanced');
  assert.equal(normalizePreset('__proto__'), 'smooth');
  assert.equal(normalizePreset(null), 'smooth');
});

test('updates real-style settings in their correct sections and preserves unrelated values', () => {
  const original = `[/Script/FortniteGame.FortGameUserSettings]\nbMotionBlur=True\nResolutionSizeX=1736\nFrameRateLimit=120.000000\n\n[ScalabilityGroups]\nsg.ShadowQuality=3\nsg.ResolutionQuality=100.000000\n\n[ChatSettings]\nSoundEnabled=False\n`;
  const next = applyIniPreset(original, PRESETS.smooth);
  assert.match(next, /bMotionBlur=False/);
  assert.match(next, /FrameRateLimit=60\.000000/);
  assert.match(next, /sg\.ShadowQuality=1/);
  assert.match(next, /sg\.EffectsQuality=1/);
  assert.match(next, /sg\.ResolutionQuality=100\.000000/);
  assert.match(next, /ResolutionSizeX=1736/);
  assert.match(next, /SoundEnabled=False/);
  assert.equal((next.match(/FrameRateLimit=/g) || []).length, 1);
  assert.equal((next.match(/sg\.ShadowQuality=/g) || []).length, 1);
});

test('is idempotent and can create a first-launch config', () => {
  const once = applyIniPreset('', PRESETS.smooth);
  const twice = applyIniPreset(once, PRESETS.smooth);
  assert.equal(twice, once);
  assert.match(once, /\[\/Script\/FortniteGame\.FortGameUserSettings\]/);
  assert.match(once, /bMotionBlur=False/);
  assert.match(once, /\[ScalabilityGroups\]/);
});

test('applies the profile atomically and reduces only the BR server count', (t) => {
  const homeDir = fs.mkdtempSync(path.join(os.tmpdir(), 'rewynd-graphics-'));
  t.after(() => fs.rmSync(homeDir, { recursive: true, force: true }));
  const paths = engineConfigPaths(homeDir);
  fs.mkdirSync(path.dirname(paths.gameIni), { recursive: true });
  fs.mkdirSync(path.dirname(paths.launcherSettings), { recursive: true });
  fs.writeFileSync(paths.gameIni, '[/Script/FortniteGame.FortGameUserSettings]\nFrameRateLimit=120.000000\n');
  fs.writeFileSync(paths.launcherSettings, JSON.stringify({
    PlayerName: 'Probe',
    SelectedBuild: 'RewyndHQ 1.8',
    Servers: { Enabled: true, Instances: 0, BattleRoyaleInstances: 2 },
  }));
  const result = applyGraphicsPreset({ homeDir, preset: 'smooth' });
  assert.equal(result.preset, 'smooth');
  assert.equal(result.launcherUpdated, true);
  const settings = JSON.parse(fs.readFileSync(paths.launcherSettings, 'utf8'));
  assert.equal(settings.PlayerName, 'Probe');
  assert.equal(settings.Servers.Enabled, true);
  assert.equal(settings.Servers.Instances, 0);
  assert.equal(settings.Servers.BattleRoyaleInstances, 1);
  const ini = fs.readFileSync(paths.gameIni, 'utf8');
  assert.match(ini, /FrameRateLimit=60\.000000/);
  assert.match(ini, /bMotionBlur=False/);
  const second = applyGraphicsPreset({ homeDir, preset: 'smooth' });
  assert.equal(fs.readFileSync(paths.gameIni, 'utf8'), ini);
  assert.equal(second.preset, 'smooth');
});
