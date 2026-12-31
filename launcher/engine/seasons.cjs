'use strict';

const fs = require('node:fs');
const path = require('node:path');

const ERA_VERSIONS = ['1.7', '1.8', '2.5', '3.5', '4.5', '5.10', '6.20', '7.40', '8.50', '9.40', '10.40', '11.00', '12.61', '13.40', '14.60'];

function buildEraId(build) {
  if (Number.isInteger(build?.EraId) && build.EraId >= 0 && build.EraId < ERA_VERSIONS.length) return build.EraId;
  const changelist = Number(build?.Changelist ?? build?.changelist);
  if (changelist === 3724489) return 1;
  if (changelist === 13498980) return 12;
  if (changelist === 14786821) return 14;
  const text = `${build?.Name || build?.name || ''} ${build?.Path || build?.path || build?.Root || build?.root || ''}`;
  const match = text.match(/(?:^|[^0-9])v?(\d+\.\d+)(?:[^0-9]|$)/i);
  if (match) {
    const index = ERA_VERSIONS.indexOf(match[1]);
    if (index >= 0) return index;
  }
  return null;
}

function installedSeasons(settingsPath, platform, prefixDir, readLibrary) {
  if (typeof readLibrary !== 'function') throw new TypeError('selectSeasonBuild requires readLibrary');
  return readLibrary({ settingsPath, platform, prefixDir }).seasons;
}

async function selectSeasonBuild({
  eraId,
  settingsPath,
  platform = process.platform,
  prefixDir = '',
  running = false,
  readLibrary,
  loadCapabilities,
}) {
  if (!Number.isInteger(eraId) || eraId < 0 || eraId >= ERA_VERSIONS.length) {
    return { ok: false, code: 'invalid-season', error: 'Choose a valid season.' };
  }
  if (typeof loadCapabilities !== 'function') throw new TypeError('selectSeasonBuild requires loadCapabilities');
  let settings;
  try {
    settings = JSON.parse(fs.readFileSync(settingsPath, 'utf8'));
  } catch {
    return { ok: false, code: 'engine-required', error: 'Install the real Engine first.' };
  }
  const currentLibrary = Array.isArray(settings?.Library);
  const builds = currentLibrary ? settings.Library : Array.isArray(settings?.Builds) ? settings.Builds : [];
  const entry = builds.find((candidate) => buildEraId(candidate) === eraId);
  if (!entry) {
    return { ok: false, code: 'season-not-installed', eraId, error: 'This season is not installed yet. Install it from the season library.' };
  }
  const root = entry.Root || entry.root || entry.Path || entry.path || '';
  const build = {
    ...entry,
    Name: entry.Name || `RewyndFN ${entry.Version || 'build'} (CL-${entry.Changelist})`,
    Path: entry.Path || root,
    Root: entry.Root || root,
    ExecutablePath: entry.ExecutablePath || `${root}\\FortniteGame\\Binaries\\Win64\\FortniteLauncher.exe`,
  };
  let manifest;
  try {
    manifest = await loadCapabilities(build);
  } catch {
    return { ok: false, code: 'engine-capabilities-required', eraId, error: 'The installed Engine cannot verify this build. Verify or update the Engine before playing.' };
  }
  if (manifest?.manifestVersion !== 1 || manifest?.known !== true) {
    return { ok: false, code: 'season-unregistered', eraId, error: 'This exact build is not registered for real Engine play. Choose a registered build.' };
  }
  if (manifest.era?.season !== eraId) {
    return { ok: false, code: 'season-era-mismatch', eraId, error: 'The selected build does not match the requested season. Verify the Engine build registration.' };
  }
  if (!['battleRoyale', 'matchmaking', 'bots'].every((name) => manifest.capabilities?.[name] === true)) {
    return { ok: false, code: 'season-unsupported', eraId, error: 'This build does not provide the real Battle Royale, matchmaking and 50-bot gameplay required here.' };
  }
  const installed = installedSeasons(settingsPath, platform, prefixDir, readLibrary);
  if (!installed.some((season) => season.name === build.Name && season.installed)) {
    return { ok: false, code: 'season-not-installed', eraId, error: 'This season needs its game files. Install or repair it from the season library.' };
  }
  const selected = currentLibrary ? settings.BuildPath === build.Root : settings.SelectedBuild === build.Name;
  if (!selected) {
    if (running) {
      return { ok: false, code: 'engine-running', eraId, error: 'Close the Engine, choose your season again, and it will launch in the new era.' };
    }
    if (currentLibrary) settings.BuildPath = build.Root;
    else settings.SelectedBuild = build.Name;
    fs.mkdirSync(path.dirname(settingsPath), { recursive: true });
    const temporary = `${settingsPath}.${process.pid}.tmp`;
    try {
      fs.writeFileSync(temporary, `${JSON.stringify(settings, null, 2)}\n`, 'utf8');
      fs.renameSync(temporary, settingsPath);
    } catch (error) {
      try { fs.rmSync(temporary, { force: true }); } catch { /* preserve the original error */ }
      return { ok: false, code: 'season-write-failed', eraId, error: `Could not save the season choice: ${error.message || error}` };
    }
  }
  return { ok: true, eraId, name: build.Name };
}

module.exports = {
  ERA_VERSIONS,
  buildEraId,
  selectSeasonBuild,
};
