'use strict';

const fs = require('node:fs');
const path = require('node:path');

function readSettings(file) {
  try {
    const value = JSON.parse(fs.readFileSync(file, 'utf8'));
    return value && typeof value === 'object' && !Array.isArray(value) ? value : {};
  } catch {
    return {};
  }
}

function writeSettings(file, value) {
  fs.mkdirSync(path.dirname(file), { recursive: true });
  const temporary = `${file}.${process.pid}.${Date.now()}.tmp`;
  try {
    fs.writeFileSync(temporary, `${JSON.stringify(value, null, 2)}\n`, 'utf8');
    fs.renameSync(temporary, file);
  } catch (error) {
    try { fs.rmSync(temporary, { force: true }); } catch { /* retain original failure */ }
    throw error;
  }
}

function sameRoot(left, right) {
  return String(left || '').replaceAll('/', '\\').replace(/\\+$/, '').toLowerCase()
    === String(right || '').replaceAll('/', '\\').replace(/\\+$/, '').toLowerCase();
}

function upsertBuild(builds, root, record) {
  const list = Array.isArray(builds) ? builds : [];
  const index = list.findIndex((entry) => sameRoot(entry?.Root || entry?.Path, root));
  if (index >= 0) list[index] = { ...list[index], ...record };
  else list.push(record);
  return list;
}

function legacyBuildRecord(registration) {
  const executable = String(registration.launchExe || 'FortniteGame/Binaries/Win64/FortniteLauncher.exe').replaceAll('/', '\\');
  return {
    Name: `${registration.label} (CL-${registration.changelist})`,
    Path: registration.root,
    Changelist: registration.changelist,
    EraId: registration.eraId,
    Executable: executable,
    ClientArguments: '-epicapp=Fortnite -epicenv=Prod -epicportal -SkipPatchCheck',
    ServerArguments: '-epicapp=Fortnite -epicenv=Prod -epicportal -SkipPatchCheck -nullrhi -nosplash -nosound -McpRegion=NA',
    UseHttpProxy: true,
    ClientDlls: ['Redirect', 'Client'],
    ServerDlls: ['Redirect', 'Server'],
    ReTiltedDefaultsAdded: false,
    ExtraServers: 0,
    ExecutablePath: `${registration.root}\\${executable}`,
    ...registration.packageFields,
  };
}

function registerSeasonBuild({ settingsPath, hostSettingsPath, ...registration }) {
  if (!Number.isSafeInteger(registration.changelist) || registration.changelist <= 0) throw new Error('The installed season changelist is invalid.');
  if (!Number.isInteger(registration.eraId) || registration.eraId < 0) throw new Error('The installed season identity is invalid.');
  if (typeof registration.root !== 'string' || !/^[A-Za-z]:\\/.test(registration.root)) throw new Error('The installed season Windows path is invalid.');
  if (typeof registration.version !== 'string' || !registration.version) throw new Error('The installed season version is invalid.');
  if (typeof registration.label !== 'string' || !registration.label) throw new Error('The installed season label is invalid.');
  const currentRecord = {
    Root: registration.root,
    Version: registration.version,
    Changelist: registration.changelist,
    EraId: registration.eraId,
    Branch: registration.branch || '',
    ...registration.packageFields,
  };
  const legacyRecord = legacyBuildRecord(registration);
  const current = readSettings(settingsPath);
  current.Library = upsertBuild(current.Library, registration.root, currentRecord);
  current.BuildPath = registration.root;
  // These compatible fields also let the hosting layer find the exact build.
  current.Builds = upsertBuild(current.Builds, registration.root, legacyRecord);
  current.SelectedBuild = legacyRecord.Name;
  writeSettings(settingsPath, current);
  if (hostSettingsPath && path.resolve(hostSettingsPath) !== path.resolve(settingsPath)) {
    const host = readSettings(hostSettingsPath);
    host.Builds = upsertBuild(host.Builds, registration.root, legacyRecord);
    host.SelectedBuild = legacyRecord.Name;
    writeSettings(hostSettingsPath, host);
  }
  return { name: legacyRecord.Name, currentRecord, legacyRecord };
}

module.exports = {
  legacyBuildRecord,
  registerSeasonBuild,
  sameRoot,
};
