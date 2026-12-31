'use strict';

const fs = require('node:fs');
const path = require('node:path');

function windowsExecutablePath(value, { platform = process.platform, prefixDir = '' } = {}) {
  if (typeof value !== 'string' || value.length > 4096 || value.includes('\0')) return null;
  if (platform === 'win32') return path.win32.normalize(value);
  if (platform !== 'darwin' || !prefixDir) return null;
  const match = /^([A-Za-z]):[\\/](.*)$/.exec(value);
  if (!match || match[1].toLowerCase() !== 'c') return null;
  const components = match[2].split(/[\\/]+/);
  if (components.some((component) => !component || component === '.' || component === '..')) return null;
  return path.join(prefixDir, 'drive_c', ...components);
}

const FULL_SEASON_PACKAGES = {
  13498980: { id: 'chapter2-season2', eraId: 12, liveEvent: 'theDevice1261', ltm: 'theDevice' },
  14786821: { id: 'chapter2-season4', eraId: 14, liveEvent: 'galactusEvent1460', ltm: 'galactusEvent' },
};
const FULL_SEASON_CONTRACT = 'rewynd.full-season-package.v1';
const FULL_SEASON_LAUNCH_EXE = 'FortniteGame/Binaries/Win64/FortniteLauncher.exe';

function fullSeasonPackageReceipt(build, root, platform, prefixDir) {
  const changelist = Number(build?.Changelist ?? build?.changelist);
  const expected = FULL_SEASON_PACKAGES[changelist];
  if (!expected) return { required: false, ready: null };
  const nativeRoot = windowsExecutablePath(root, { platform, prefixDir });
  if (!nativeRoot) return { required: true, ready: false };
  let marker;
  try {
    const markerPath = path.join(nativeRoot, '.rewynd-build.json');
    const stats = fs.lstatSync(markerPath);
    if (!stats.isFile() || stats.isSymbolicLink() || stats.size <= 0 || stats.size > 65_536) return { required: true, ready: false };
    marker = JSON.parse(fs.readFileSync(markerPath, 'utf8'));
  } catch {
    return { required: true, ready: false };
  }
  const content = marker?.content;
  const declaredReceipt = ['SeasonPackage', 'SeasonPackageContentSha256', 'LiveEvent', 'LiveEventPlaylist']
    .some((key) => build?.[key] !== undefined);
  const registrationMatches = !declaredReceipt || (
    build?.SeasonPackage === FULL_SEASON_CONTRACT
    && build?.SeasonPackageContentSha256 === content?.sha256
    && build?.LiveEvent === expected.liveEvent
    && build?.LiveEventPlaylist === expected.ltm
  );
  const ready = registrationMatches
    && marker?.contract === FULL_SEASON_CONTRACT
    && marker?.id === expected.id
    && marker?.changelist === changelist
    && marker?.eraId === expected.eraId
    && marker?.launchExe === FULL_SEASON_LAUNCH_EXE
    && content?.contract === FULL_SEASON_CONTRACT
    && /^[0-9a-f]{64}$/.test(content?.sha256 || '')
    && content?.liveEvent === expected.liveEvent
    && content?.ltm === expected.ltm
    && Number.isSafeInteger(content?.totalBytes) && content.totalBytes > 0
    && content?.networkBytes === 0;
  return { required: true, ready: Boolean(ready) };
}

function readSeasonLibrary({ settingsPath, platform = process.platform, prefixDir = '' }) {
  const empty = { seasons: [], selectedSeason: null, offlineReady: false };
  let settings;
  try {
    settings = JSON.parse(fs.readFileSync(settingsPath, 'utf8'));
  } catch {
    return empty;
  }
  if (!settings || typeof settings !== 'object') return empty;
  const current = Array.isArray(settings.Library);
  if (!current && !Array.isArray(settings.Builds)) return empty;
  const builds = current ? settings.Library.slice(0, 64) : settings.Builds.slice(0, 64);
  const seasons = builds.map((build, index) => {
    const root = build?.Root || build?.root || build?.Path || build?.path || '';
    const candidates = [
      build?.ExecutablePath,
      `${root}\\FortniteGame\\Binaries\\Win64\\FortniteLauncher.exe`,
      `${root}\\FortniteGame\\Binaries\\Win64\\FortniteClient-Win64-Shipping.exe`,
      `${root}\\FortniteGame\\Binaries\\Win32\\FortniteClient-Win32-Shipping.exe`,
    ].filter(Boolean);
    let installed = false;
    for (const executablePath of candidates) {
      const executable = windowsExecutablePath(executablePath, { platform, prefixDir });
      if (!executable) continue;
      try {
        installed = fs.statSync(executable).isFile();
        if (installed) break;
      } catch { /* try the next real client executable */ }
    }
    const changelist = Number(build?.Changelist ?? build?.changelist);
    const name = current
      ? `RewyndFN ${build?.Version || `build ${index + 1}`} (CL-${changelist})`
      : typeof build?.Name === 'string' && build.Name.trim()
        ? build.Name.trim().slice(0, 120)
        : `Installed build ${index + 1}`;
    const packageReceipt = fullSeasonPackageReceipt(build, root, platform, prefixDir);
    if (packageReceipt.required) installed = installed && packageReceipt.ready;
    return {
      name,
      changelist: Number.isSafeInteger(changelist) ? changelist : null,
      installed,
      selected: current ? settings.BuildPath === root : settings.SelectedBuild === build?.Name,
      packageRequired: packageReceipt.required,
      packageReady: packageReceipt.ready,
    };
  });
  return {
    seasons,
    selectedSeason: seasons.find((season) => season.selected)?.name || null,
    offlineReady: seasons.some((season) => season.installed),
  };
}

module.exports = {
  fullSeasonPackageReceipt,
  readSeasonLibrary,
  windowsExecutablePath,
};
