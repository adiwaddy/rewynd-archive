'use strict';

const fs = require('node:fs');
const fsp = require('node:fs/promises');
const path = require('node:path');
const {
  FULL_SEASON_PACKAGE_CONTRACT,
  resolveSeasonPackage,
  verifySeasonPackageSupport,
} = require('./season-package.cjs');
const { safeOutputPath } = require('./retrac-manifest.cjs');
const { sameRoot } = require('./season-registration.cjs');

async function inspectSeasonPackage({
  descriptor,
  markerPath,
  outputDir,
  windowsRoot,
  settingsPath,
  enginePackageRoot,
  verifySupport = verifySeasonPackageSupport,
}) {
  const expected = resolveSeasonPackage(descriptor.changelist);
  let build = null;
  try {
    const stats = await fsp.lstat(markerPath);
    if (!stats.isFile() || stats.isSymbolicLink() || stats.size <= 0 || stats.size > 65_536) return { build, installed: false };
    const saved = JSON.parse(await fsp.readFile(markerPath, 'utf8'));
    if (saved && typeof saved === 'object' && !Array.isArray(saved)) build = saved;
  } catch { /* no complete package marker */ }
  const result = (installed) => ({ build, installed });
  if (!build
    || build.contract !== FULL_SEASON_PACKAGE_CONTRACT
    || build.id !== descriptor.id
    || Number(build.changelist) !== descriptor.changelist
    || Number(build.eraId) !== expected.eraId
    || build.launchExe !== expected.launchExe
    || build.content?.contract !== FULL_SEASON_PACKAGE_CONTRACT
    || !/^[a-f0-9]{64}$/.test(build.content?.sha256 || '')
    || build.content?.liveEvent !== expected.liveEvent
    || build.content?.ltm !== expected.ltm
    || !Number.isSafeInteger(build.content?.totalBytes) || build.content.totalBytes <= 0
    || build.content?.networkBytes !== 0) return result(false);

  let executable;
  try {
    executable = safeOutputPath(outputDir, build.launchExe);
    const stats = await fsp.lstat(executable);
    if (!stats.isFile() || stats.isSymbolicLink() || stats.size <= 0) return result(false);
  } catch { return result(false); }

  let settings;
  try { settings = JSON.parse(await fsp.readFile(settingsPath, 'utf8')); } catch { return result(false); }
  const registered = Array.isArray(settings?.Library)
    ? settings.Library.find((entry) => sameRoot(entry?.Root, windowsRoot) && Number(entry?.Changelist) === descriptor.changelist)
    : null;
  if (!registered) return result(false);
  const declaredReceipt = ['SeasonPackage', 'SeasonPackageContentSha256', 'LiveEvent', 'LiveEventPlaylist']
    .some((key) => registered[key] !== undefined);
  // The stock Engine can rewrite Library and discard unknown fields. The marker
  // is the durable receipt; if any registration metadata survives, it must be
  // complete and agree with that marker instead of pointing at stale support.
  if (declaredReceipt && (
    registered.SeasonPackage !== FULL_SEASON_PACKAGE_CONTRACT
    || registered.SeasonPackageContentSha256 !== build.content.sha256
    || registered.LiveEvent !== build.content.liveEvent
    || registered.LiveEventPlaylist !== build.content.ltm
  )) return result(false);

  let support;
  try {
    support = await verifySupport({ season: descriptor.changelist, enginePackageRoot });
  } catch { return result(false); }
  if (support?.contract !== FULL_SEASON_PACKAGE_CONTRACT
    || Number(support.changelist) !== descriptor.changelist
    || support.sha256 !== build.content.sha256
    || support.liveEvent?.id !== expected.liveEvent
    || support.ltm?.id !== expected.ltm
    || support.liveEvent?.id !== build.content.liveEvent
    || support.ltm?.id !== build.content.ltm
    || support.totalBytes !== build.content.totalBytes) return result(false);
  return { ...result(true), content: support };
}

function writeFileAtomic(file, value) {
  const temporary = `${file}.${process.pid}.${Date.now()}.tmp`;
  try {
    fs.mkdirSync(path.dirname(file), { recursive: true });
    fs.writeFileSync(temporary, `${JSON.stringify(value, null, 2)}\n`, 'utf8');
    fs.renameSync(temporary, file);
  } catch (error) {
    try { fs.rmSync(temporary, { force: true }); } catch { /* preserve the original error */ }
    throw error;
  }
}

module.exports = {
  inspectSeasonPackage,
  writeFileAtomic,
};
