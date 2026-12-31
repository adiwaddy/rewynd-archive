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

function readSeasonLibrary({ settingsPath, platform = process.platform, prefixDir = '' }) {
  const empty = { seasons: [], selectedSeason: null, offlineReady: false };
  let settings;
  try {
    settings = JSON.parse(fs.readFileSync(settingsPath, 'utf8'));
  } catch {
    return empty;
  }
  if (!settings || typeof settings !== 'object' || !Array.isArray(settings.Builds)) return empty;
  const seasons = settings.Builds.slice(0, 64).map((build, index) => {
    const executable = windowsExecutablePath(build?.ExecutablePath, { platform, prefixDir });
    let installed = false;
    if (executable) {
      try { installed = fs.statSync(executable).isFile(); } catch { /* An incomplete or unlinked build. */ }
    }
    const changelist = Number(build?.Changelist);
    const name = typeof build?.Name === 'string' && build.Name.trim()
      ? build.Name.trim().slice(0, 120)
      : `Installed build ${index + 1}`;
    return {
      name,
      changelist: Number.isSafeInteger(changelist) ? changelist : null,
      installed,
      selected: settings.SelectedBuild === build?.Name,
    };
  });
  return {
    seasons,
    selectedSeason: seasons.find((season) => season.selected)?.name || null,
    offlineReady: seasons.some((season) => season.installed),
  };
}

module.exports = {
  readSeasonLibrary,
  windowsExecutablePath,
};
