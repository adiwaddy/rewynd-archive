'use strict';

const crypto = require('node:crypto');
const fsp = require('node:fs/promises');
const path = require('node:path');
const { pathToFileURL } = require('node:url');

const {
  planInstall,
  installBuild,
} = require('./retrac-download.cjs');
const { safeOutputPath } = require('./retrac-manifest.cjs');
const {
  archiveStatus,
  downloadArchive,
  extractArchive,
} = require('./archive-download.cjs');

const FULL_SEASON_PACKAGE_CONTRACT = 'rewynd.full-season-package.v1';
const LAUNCH_EXE = 'FortniteGame/Binaries/Win64/FortniteLauncher.exe';
const MODULE_CAPABILITIES = 'builds/capabilities.js';
const MODULE_LIVE_EVENTS = 'events/liveevents.js';
const MODULE_EVENT_PLAYLISTS = 'events/eventplaylists.js';
const MODULE_LTMS = 'events/ltms.js';

const SEASON_PACKAGES = [
  {
    id: 'chapter2-season2', label: 'Chapter 2 · Season 2', version: '12.61',
    changelist: 13498980, eraId: 12, eraSeason: 12, clientKind: 'archive',
    liveEvent: 'theDevice1261', liveEventName: 'The Device', ltm: 'theDevice',
  },
  {
    id: 'chapter2-season4', label: 'Chapter 2 · Season 4', version: '14.60',
    changelist: 14786821, eraId: 14, eraSeason: 14, clientKind: 'manifest',
    liveEvent: 'galactusEvent1460', liveEventName: 'The Devourer of Worlds', ltm: 'galactusEvent',
  },
].map((season) => Object.freeze({ ...season, launchExe: LAUNCH_EXE }));

function seasonPackageError(message) {
  return new Error(`Full season package: ${message}`);
}

function throwIfAborted(signal) {
  if (!signal?.aborted) return;
  throw Object.assign(new Error('Full season package paused.'), { name: 'AbortError' });
}

function resolveSeasonPackage(reference) {
  const source = reference && typeof reference === 'object' ? reference : {};
  const text = typeof reference === 'string' ? reference : `${source.buildVersion || source.version || ''}`;
  const explicit = typeof reference === 'number' ? reference : source.changelist ?? source.Changelist;
  const parsedChangelist = explicit ?? (/CL-(\d+)/i.exec(text)?.[1] || undefined);
  const changelist = parsedChangelist === undefined ? null : Number(parsedChangelist);
  if (changelist !== null && (!Number.isSafeInteger(changelist) || changelist <= 0)) {
    throw seasonPackageError('the build changelist is invalid.');
  }
  const versionMatch = /(?:^|[^0-9])(\d+\.\d+)(?:[^0-9]|$)/.exec(text);
  const version = source.version || versionMatch?.[1] || null;
  let season = changelist === null ? null : SEASON_PACKAGES.find((item) => item.changelist === changelist);
  if (!season && version) season = SEASON_PACKAGES.find((item) => item.version === version);
  if (!season) throw seasonPackageError('choose the exact 12.61 or 14.60 build.');
  if (changelist !== null && season.changelist !== changelist) {
    throw seasonPackageError(`build ${changelist} does not match ${season.version} (CL-${season.changelist}).`);
  }
  if (version && season.version !== version) {
    throw seasonPackageError(`build ${version} does not match ${season.version} (CL-${season.changelist}).`);
  }
  return season;
}

function resolveClientKind(options, season) {
  const archive = options.archiveBuild !== undefined || options.build !== undefined;
  if (archive && season.clientKind !== 'archive') throw seasonPackageError('14.60 requires its verified manifest.');
  if (!archive && season.clientKind !== 'manifest') throw seasonPackageError('12.61 requires its season archive.');
  if (options.manifest && options.archiveBuild) throw seasonPackageError('only one client installer can be selected.');
  if (archive && options.archiveBuild && options.build) {
    throw seasonPackageError('only one archive identity can be supplied.');
  }
  if (options.expectedSeason !== undefined) {
    const expected = resolveSeasonPackage(options.expectedSeason);
    if (expected.changelist !== season.changelist) {
      throw seasonPackageError('the selected season does not match the selected client.');
    }
  }
  return archive ? 'archive' : 'manifest';
}

async function supportFiles(root, signal) {
  const files = [];
  const walk = async (relative) => {
    throwIfAborted(signal);
    const target = path.join(root, relative);
    const entries = await fsp.readdir(target, { withFileTypes: true });
    for (const entry of entries) {
      throwIfAborted(signal);
      const child = relative ? path.join(relative, entry.name) : entry.name;
      if (entry.isSymbolicLink()) throw seasonPackageError(`unsafe support path: ${child}`);
      if (entry.isDirectory()) await walk(child);
      else if (entry.isFile() && entry.name.endsWith('.js')) files.push(child);
    }
  };
  await walk('builds');
  await walk('events');
  const replayClock = path.join(root, 'store', 'itemshop.js');
  const stats = await fsp.lstat(replayClock);
  if (!stats.isFile() || stats.isSymbolicLink()) throw seasonPackageError('the historical replay clock is invalid.');
  files.push(path.join('store', 'itemshop.js'));
  files.sort((a, b) => a.localeCompare(b));
  return files;
}

async function hashSeasonSupport(root, signal) {
  const files = await supportFiles(root, signal);
  if (!files.length) throw seasonPackageError('the installed Engine has no historical content support.');
  const hash = crypto.createHash('sha256');
  let totalBytes = 0;
  for (const relative of files) {
    throwIfAborted(signal);
    const fileHash = crypto.createHash('sha256');
    const data = await fsp.readFile(path.join(root, relative));
    fileHash.update(data);
    hash.update(relative);
    hash.update('\0');
    hash.update(fileHash.digest());
    totalBytes += data.length;
  }
  if (!Number.isSafeInteger(totalBytes)) throw seasonPackageError('historical content support is too large to measure.');
  return { files: files.length, sha256: hash.digest('hex'), totalBytes };
}

async function loadSupportModules(root) {
  const [capabilities, liveEvents, eventPlaylists, ltms] = await Promise.all([
    import(pathToFileURL(path.join(root, MODULE_CAPABILITIES)).href),
    import(pathToFileURL(path.join(root, MODULE_LIVE_EVENTS)).href),
    import(pathToFileURL(path.join(root, MODULE_EVENT_PLAYLISTS)).href),
    import(pathToFileURL(path.join(root, MODULE_LTMS)).href),
  ]);
  return { capabilities, liveEvents, eventPlaylists, ltms };
}

function validateSupportModules(season, modules) {
  const capability = modules.capabilities?.capabilityManifest;
  if (typeof capability !== 'function') throw seasonPackageError('the installed Engine cannot verify this exact build.');
  const manifest = capability(season.changelist);
  if (manifest?.manifestVersion !== 1 || manifest?.known !== true || manifest?.version !== season.version) {
    throw seasonPackageError(`Engine support for ${season.version} (CL-${season.changelist}) is unavailable.`);
  }
  if (manifest.era?.season !== season.eraSeason || manifest.build !== String(season.changelist)) {
    throw seasonPackageError('the Engine build identity does not match the selected season.');
  }
  if (manifest.seasonPackage !== undefined) {
    const declared = manifest.seasonPackage;
    if (declared?.contract !== FULL_SEASON_PACKAGE_CONTRACT
      || declared.id !== season.id
      || declared.liveEvent?.id !== season.liveEvent
      || declared.liveEvent?.name !== season.liveEventName
      || declared.ltm?.id !== season.ltm
      || declared.ltm?.event !== season.liveEvent) {
      throw seasonPackageError('the Engine full-season package identity does not match the selected season.');
    }
  }
  if (!['battleRoyale', 'matchmaking', 'bots'].every((name) => manifest.capabilities?.[name] === true)) {
    throw seasonPackageError('the exact build is missing required real gameplay support.');
  }
  if (typeof modules.liveEvents?.liveEventOf !== 'function') {
    throw seasonPackageError('the installed Engine cannot verify historical live events.');
  }
  const event = modules.liveEvents.liveEventOf(season.liveEvent, season.changelist);
  if (!event || event.own !== true || event.from !== season.changelist || event.to !== season.changelist) {
    throw seasonPackageError(`${season.liveEventName} support is missing from the installed Engine.`);
  }
  if (!Array.isArray(modules.eventPlaylists?.eventPlaylistEvents)) {
    throw seasonPackageError('the installed Engine cannot verify event playlists.');
  }
  const playlist = modules.eventPlaylists.eventPlaylistEvents.find((entry) => (
    entry.event === season.liveEvent && entry.build === season.changelist
  ));
  if (!playlist || playlist.ltm !== season.ltm || typeof modules.ltms?.hasLtm !== 'function' || !modules.ltms.hasLtm(season.ltm, season.changelist)) {
    throw seasonPackageError(`${season.liveEventName} or its limited-time mode support is incomplete.`);
  }
  return {
    liveEvent: { id: season.liveEvent, name: season.liveEventName },
    ltm: { id: season.ltm, event: season.liveEvent },
    capabilityManifestVersion: 1,
  };
}

async function verifySeasonPackageSupport(options) {
  const season = resolveSeasonPackage(options.season || options.expectedSeason);
  const engineRoot = options.enginePackageRoot || options.packageRoot;
  if (!engineRoot) throw seasonPackageError('the installed Engine location is required.');
  const root = path.join(path.resolve(engineRoot), 'backend', 'src');
  const support = await hashSeasonSupport(root, options.signal);
  const modules = options.loadSupportModules
    ? await options.loadSupportModules(root)
    : await loadSupportModules(root);
  const supportIdentity = validateSupportModules(season, modules);
  throwIfAborted(options.signal);
  return {
    contract: FULL_SEASON_PACKAGE_CONTRACT,
    changelist: season.changelist,
    ...supportIdentity,
    ...support,
    networkBytes: 0,
    ready: true,
  };
}

function noInternalPlan(plan) {
  return {
    contract: plan.contract,
    id: plan.id,
    label: plan.label,
    version: plan.version,
    changelist: plan.changelist,
    downloadBytes: plan.client.downloadBytes,
    intermediateBytes: plan.client.intermediateBytes,
    assemblyBytes: plan.client.assemblyBytes,
    installBytes: plan.client.installBytes,
    contentBytes: plan.content.totalBytes,
    completedBytes: plan.completedBytes,
    totalBytes: plan.totalBytes,
    includesHistoricalContent: true,
  };
}

async function planFullSeasonPackage(options = {}) {
  const season = resolveSeasonPackage(options.archiveBuild || options.build || options.manifest || options.expectedSeason);
  const kind = resolveClientKind(options, season);
  throwIfAborted(options.signal);
  const content = await verifySeasonPackageSupport({
    season,
    enginePackageRoot: options.enginePackageRoot || options.packageRoot,
    loadSupportModules: options.loadSupportModules,
    signal: options.signal,
  });
  let client;
  if (kind === 'archive') {
    const build = options.archiveBuild || options.build;
    if (!Number.isSafeInteger(build.size) || build.size <= 0 || !Number.isSafeInteger(build.installedSize) || build.installedSize < 0) {
      throw seasonPackageError('the season archive has invalid size metadata.');
    }
    if (!options.outputDir) throw seasonPackageError('an output directory is required.');
    const outputDir = path.resolve(options.outputDir);
    const status = await archiveStatus(outputDir, build);
    client = {
      kind, build, outputDir, archivePath: status.archive,
      installRoot: path.join(outputDir, 'Builds', 'Chapter 2 Season 2'),
      downloadBytes: build.size, intermediateBytes: build.size, assemblyBytes: 0, installBytes: build.installedSize,
      completedBytes: status.completedBytes,
    };
  } else {
    const plan = await planInstall(options);
    client = {
      kind, manifest: options.manifest, plan,
      outputDir: plan.outputDir, installRoot: plan.outputDir,
      downloadBytes: plan.downloadSize, intermediateBytes: 0,
      assemblyBytes: plan.installSize - plan.cachedFileObjectBytes - plan.fileObjectPartBytes,
      installBytes: plan.installSize - plan.outputPartBytes,
      completedBytes: 0,
    };
  }
  const totalBytes = client.downloadBytes + client.intermediateBytes + client.assemblyBytes + client.installBytes + content.totalBytes;
  const completedBytes = content.totalBytes + client.completedBytes;
  if (!Number.isSafeInteger(totalBytes) || !Number.isSafeInteger(completedBytes)) {
    throw seasonPackageError('the install plan is too large to measure.');
  }
  return {
    contract: FULL_SEASON_PACKAGE_CONTRACT,
    ...season,
    enginePackageRoot: options.enginePackageRoot || options.packageRoot,
    client,
    content,
    completedBytes,
    totalBytes,
    summary() { return noInternalPlan(this); },
  };
}

function createFullSeasonProgress(plan, onProgress) {
  if (!plan || plan.contract !== FULL_SEASON_PACKAGE_CONTRACT) throw new TypeError('A full season plan is required.');
  let downloadBytes = plan.client.completedBytes || 0;
  let intermediateBytes = 0;
  let assemblyBytes = 0;
  let materializedBytes = 0;
  let inFlightFileBytes = 0;
  let fileResumeBytes = 0;
  let materializeResumeBytes = 0;
  let networkBytes = 0;
  let completed = false;
  const supportBytes = plan.content.totalBytes;

  function snapshot(event = 'full-season-progress') {
    const inFlight = Math.min(
      Math.max(0, inFlightFileBytes - fileResumeBytes - materializeResumeBytes),
      Math.max(0, plan.client.installBytes + plan.client.assemblyBytes - assemblyBytes - materializedBytes),
    );
    const completedBytes = completed
      ? plan.totalBytes
      : Math.min(plan.totalBytes, supportBytes + downloadBytes + intermediateBytes + assemblyBytes + materializedBytes + inFlight);
    return {
      type: event === 'full-season-complete' ? event : 'full-season-progress',
      event: event === 'full-season-complete' ? 'install-complete' : event,
      id: plan.id,
      contract: plan.contract,
      stage: completed ? 'complete' : 'downloading-and-preparing',
      completedBytes,
      totalBytes: plan.totalBytes,
      networkBytes,
      completedContentBytes: supportBytes,
      contentBytes: supportBytes,
      completedClientBytes: Math.min(
        plan.client.downloadBytes + plan.client.intermediateBytes + plan.client.assemblyBytes + plan.client.installBytes,
        downloadBytes + intermediateBytes + assemblyBytes + materializedBytes + inFlight,
      ),
      clientBytes: plan.client.downloadBytes + plan.client.intermediateBytes + plan.client.assemblyBytes + plan.client.installBytes,
    };
  }

  function update(event) {
    const type = event?.type || 'progress';
    if (event?.completedBytes !== undefined && type !== 'archive-extract-progress' && type !== 'archive-extract-complete') {
      downloadBytes = event.completedBytes;
    }
    if (event?.intermediateBytes !== undefined) intermediateBytes = event.intermediateBytes;
    if (event?.materializedBytes !== undefined) materializedBytes = event.materializedBytes;
    if (event?.networkBytes !== undefined) networkBytes = event.networkBytes;
    if (type === 'file-start') {
      inFlightFileBytes = 0;
      fileResumeBytes = 0;
      materializeResumeBytes = 0;
    }
    if (type === 'file-progress') {
      inFlightFileBytes = event.completedFileBytes || 0;
      if (event.resumed) fileResumeBytes = inFlightFileBytes;
    }
    if (type === 'file-materialize-start') {
      assemblyBytes += Math.max(0, inFlightFileBytes - fileResumeBytes);
      inFlightFileBytes = 0;
      fileResumeBytes = 0;
      materializeResumeBytes = 0;
    }
    if (type === 'file-materialize-progress') {
      inFlightFileBytes = event.completedFileBytes || 0;
      if (event.resumed) materializeResumeBytes = inFlightFileBytes;
    }
    if (type === 'file-complete' || type === 'install-complete') {
      inFlightFileBytes = 0;
      fileResumeBytes = 0;
      materializeResumeBytes = 0;
    }
    const result = snapshot(type);
    onProgress?.(result);
    return result;
  }

  function start() {
    const result = snapshot('full-season-start');
    onProgress?.(result);
    return result;
  }

  function complete() {
    completed = true;
    const result = snapshot('full-season-complete');
    onProgress?.(result);
    return result;
  }

  return { start, update, complete, snapshot };
}

async function verifySeasonExecutable(installRoot, launchExe, signal) {
  throwIfAborted(signal);
  const executablePath = safeOutputPath(installRoot, launchExe);
  const stats = await fsp.lstat(executablePath).catch((error) => {
    if (error.code === 'ENOENT') return null;
    throw error;
  });
  if (!stats || !stats.isFile() || stats.isSymbolicLink() || stats.size <= 0) {
    throw seasonPackageError('the exact game executable is missing after installation.');
  }
  throwIfAborted(signal);
  return executablePath;
}

async function completeFullSeasonPackage(plan, options = {}) {
  throwIfAborted(options.signal);
  const support = await (options.verifySupport || verifySeasonPackageSupport)({
    season: plan,
    enginePackageRoot: options.enginePackageRoot || options.packageRoot || plan.enginePackageRoot,
    loadSupportModules: options.loadSupportModules,
    signal: options.signal,
  });
  if (support.sha256 !== plan.content.sha256 || support.changelist !== plan.changelist) {
    throw seasonPackageError('historical content support changed during installation. Verify or update the Engine, then retry.');
  }
  await verifySeasonExecutable(plan.client.installRoot, plan.launchExe, options.signal);
  const registration = {
    Changelist: plan.changelist,
    EraId: plan.eraId,
    Executable: plan.launchExe.replaceAll('/', '\\'),
    SeasonPackage: plan.contract,
    SeasonPackageContentSha256: support.sha256,
    LiveEvent: support.liveEvent.id,
    LiveEventPlaylist: support.ltm.id,
  };
  const marker = {
    contract: plan.contract,
    id: plan.id,
    label: plan.label,
    buildVersion: plan.client.manifest?.buildVersion || plan.version,
    changelist: plan.changelist,
    eraId: plan.eraId,
    launchExe: plan.launchExe,
    installedAt: options.completedAt || new Date().toISOString(),
    content: {
      contract: FULL_SEASON_PACKAGE_CONTRACT,
      sha256: support.sha256,
      liveEvent: support.liveEvent.id,
      ltm: support.ltm.id,
      totalBytes: support.totalBytes,
      networkBytes: 0,
    },
  };
  return {
    contract: plan.contract,
    id: plan.id,
    label: plan.label,
    changelist: plan.changelist,
    eraId: plan.eraId,
    registration,
    marker,
    content: support,
    ready: true,
  };
}

async function installFullSeasonPackage(options = {}) {
  const plan = options.plan || await planFullSeasonPackage(options);
  if (!plan || plan.contract !== FULL_SEASON_PACKAGE_CONTRACT) throw new TypeError('A full season plan is required.');
  const progress = createFullSeasonProgress(plan, options.onProgress);
  progress.start();
  let clientResult;
  if (plan.client.kind === 'archive') {
    const download = await downloadArchive({
      ...options,
      build: plan.client.build,
      outputDir: plan.client.outputDir,
      request: options.archiveRequest || options.request,
      onProgress: progress.update,
    });
    const extraction = await extractArchive({
      ...options,
      build: plan.client.build,
      outputDir: plan.client.outputDir,
      archivePath: plan.client.archivePath,
      runner: options.archiveRunner || options.runner,
      onProgress: progress.update,
    });
    clientResult = { download, extraction };
  } else {
    clientResult = await installBuild({
      ...options,
      manifest: plan.client.manifest,
      outputDir: plan.client.outputDir,
      cacheDir: plan.client.plan.cacheDir,
      onProgress: progress.update,
    });
  }
  const completion = await completeFullSeasonPackage(plan, options);
  progress.complete();
  return { ...completion, clientResult };
}

module.exports = {
  FULL_SEASON_PACKAGE_CONTRACT,
  SEASON_PACKAGES,
  resolveSeasonPackage,
  verifySeasonPackageSupport,
  planFullSeasonPackage,
  createFullSeasonProgress,
  completeFullSeasonPackage,
  installFullSeasonPackage,
  loadSupportModules,
  validateSupportModules,
};
