const { app, BrowserWindow, Menu, dialog, ipcMain, shell } = require('electron');
const path = require('node:path');
const fs = require('node:fs');
const { spawn, spawnSync } = require('node:child_process');
const { pathToFileURL } = require('node:url');
const { PRESETS: GRAPHICS_PRESETS, normalizePreset, applyGraphicsPreset, engineConfigPaths } = require('./engine/graphics.cjs');
const { inspectPackage, verifyPackage, compareVersions } = require('./engine/package-integrity.cjs');
const { EngineLaunchCoordinator, startEngineProcess } = require('./engine/launch-process.cjs');
const LOCAL_BRIDGE_DIR = app.isPackaged ? path.join(process.resourcesPath, 'local-bridge') : path.join(__dirname, '..', 'local-bridge');
const { LocalBridge, parseProtocolRequest, readSeasonLibrary, browserProtocolUrl, windowsExecutablePath } = require(path.join(LOCAL_BRIDGE_DIR, 'index.cjs'));
const { buildEraId, selectSeasonBuild } = require('./engine/seasons.cjs');
const { createNativeLocker } = require('./engine/native-locker.cjs');
const { readBuildCatalog } = require('./engine/archive-download.cjs');
const { hostPlayArguments, hostPlayResultPaths, selectHostBuild, waitForHostResult } = require('./engine/host-play.cjs');
const { readHostEvents, writeHostEvents } = require('./engine/host-events.cjs');
const { resolveHostBackend } = require('./engine/host-backend.cjs');
const { downloadEngineArchive, installEngineArchive, writeEngineVersion } = require('./engine/windows-bootstrap.cjs');
const { registerSeasonBuild } = require('./engine/season-registration.cjs');
const { inspectSeasonPackage, writeFileAtomic } = require('./engine/season-package-status.cjs');
const {
  parseChannelManifest,
  fetchBuildManifest,
  planFullSeasonPackage,
  installFullSeasonPackage,
  getCacheStats,
  cleanupCache,
  defaultCacheDir,
} = require('./engine/retrac-engine.cjs');

const ENGINE_VERSION = '1.1.0';
const ENGINE_DOWNLOAD_BYTES = 337712147;
const ENGINE_PACKAGE_SHA = '33f69958f75cd20fb348db1a3581631f45c4a1148a33be56629778277332ef05';
const ENGINE_INSTALLED_BYTES = 2064758695;
const PREVIEW = process.argv.includes('--preview');
const SMOKE = process.argv.includes('--smoke');
const DEFAULT_STATE = {
  callsign: 'Drifter-01',
  era: 14,
  outfitEra: 14,
  sound: true,
  focusOnBlur: true,
  seenIntro: false,
  profile: null,
  outfitId: null,
  outfitName: '',
  outfitImage: '',
  outfitStyleImage: '',
  nativeOutfit: null,
  graphicsPreset: 'smooth',
};

let launcherWin = null;
let localBridge = null;
const engineLaunch = new EngineLaunchCoordinator();
let protocolQueue = Promise.resolve();
const pendingProtocolUrls = [];
let statePath = '';
let state = { ...DEFAULT_STATE };

/* ------------------------------------------------------------------ */
/*  Persistent launcher state                                          */
/* ------------------------------------------------------------------ */

function loadState() {
  statePath = path.join(app.getPath('userData'), 'rewynd-launcher.json');
  try {
    const raw = fs.readFileSync(statePath, 'utf8');
    state = { ...DEFAULT_STATE, ...JSON.parse(raw) };
  } catch {
    state = { ...DEFAULT_STATE };
  }
}

function saveState() {
  try {
    fs.mkdirSync(path.dirname(statePath), { recursive: true });
    fs.writeFileSync(statePath, JSON.stringify(state, null, 2));
  } catch {
    /* read-only disk — keep going */
  }
}

/* ------------------------------------------------------------------ */
/*  Full outfit catalog: live refresh + bundled/offline fallback        */
/* ------------------------------------------------------------------ */

const COSMETICS_URL = process.env.REWYND_COSMETICS_URL || '';
const COSMETICS_REFRESH_MS = 12 * 60 * 60 * 1000;
let cosmeticsRefresh = null;

function cosmeticsCachePath() {
  return path.join(app.getPath('userData'), 'cosmetics-outfits-v1.json');
}

function validCatalog(catalog) {
  return catalog && Array.isArray(catalog.items) && catalog.items.length >= 100;
}

function readLocalCosmetics() {
  const cachePath = cosmeticsCachePath();
  try {
    const cached = JSON.parse(fs.readFileSync(cachePath, 'utf8'));
    if (validCatalog(cached.catalog)) return { ...cached.catalog, source: 'cache', downloadedAt: cached.downloadedAt };
  } catch {
    /* first launch or an expired cache */
  }
  try {
    const bundled = JSON.parse(fs.readFileSync(path.join(__dirname, 'renderer', 'cosmetics.json'), 'utf8'));
    if (validCatalog(bundled)) return { ...bundled, source: 'bundled', downloadedAt: bundled.generatedAt };
  } catch {
    /* a damaged package should not take the launcher down */
  }
  return { version: 1, total: 0, items: [], source: 'empty' };
}

function normalizeLiveCosmetics(raw) {
  const rows = Array.isArray(raw?.data) ? raw.data : [];
  const text = (value, fallback = '') => (typeof value === 'string' && value.trim() ? value.trim() : fallback);
  const items = rows
    .filter((item) => item && item.type?.value === 'outfit' && item.id && item.name)
    .map((item) => {
      const images = item.images || {};
      const introduction = item.introduction || {};
      const styles = (Array.isArray(item.variants) ? item.variants : []).flatMap((variant) => (
        Array.isArray(variant?.options)
          ? variant.options.filter((option) => option?.name && option?.image).map((option) => ({
            id: text(option.tag, text(option.name)),
            name: text(option.name),
            image: text(option.image),
          }))
          : []
      ));
      return {
        id: text(item.id),
        name: text(item.name),
        rarity: text(item.rarity?.displayValue, 'Common'),
        rarityId: text(item.rarity?.value, 'common'),
        series: text(item.series?.value),
        set: text(item.set?.value),
        chapter: text(introduction.chapter),
        season: text(introduction.season),
        added: text(item.added),
        icon: text(images.smallIcon) || text(images.icon) || text(images.featured),
        featured: text(images.featured) || text(images.icon) || text(images.smallIcon),
        styles,
      };
    })
    .filter((item) => item.icon || item.featured)
    .sort((a, b) => a.name.localeCompare(b.name) || a.id.localeCompare(b.id));
  return {
    version: 1,
    generatedAt: new Date().toISOString(),
    latestItemAt: items.reduce((value, item) => (item.added > value ? item.added : value), ''),
    total: items.length,
    items,
  };
}

async function refreshCosmetics() {
  if (!COSMETICS_URL) return { ...readLocalCosmetics(), source: 'bundled' };
  if (cosmeticsRefresh) return cosmeticsRefresh;
  cosmeticsRefresh = (async () => {
    const response = await fetch(COSMETICS_URL, {
      headers: { accept: 'application/json', 'user-agent': 'Rewynd/1.1' },
      signal: AbortSignal.timeout(45_000),
    });
    if (!response.ok) throw new Error(`Outfit refresh failed (${response.status})`);
    const catalog = normalizeLiveCosmetics(await response.json());
    if (!validCatalog(catalog)) throw new Error('Outfit refresh was incomplete');
    const downloadedAt = new Date().toISOString();
    try {
      fs.writeFileSync(cosmeticsCachePath(), JSON.stringify({ downloadedAt, catalog }));
    } catch {
      /* read-only installations can still use the bundled catalog */
    }
    broadcast('cosmetics:updated', { ...catalog, source: 'live', downloadedAt });
    return { ...catalog, source: 'live', downloadedAt };
  })();
  try {
    return await cosmeticsRefresh;
  } finally {
    cosmeticsRefresh = null;
  }
}

function getCosmetics() {
  const local = readLocalCosmetics();
  const downloadedAt = Date.parse(local.downloadedAt || local.generatedAt || '') || 0;
  if (COSMETICS_URL && Date.now() - downloadedAt > COSMETICS_REFRESH_MS) {
    refreshCosmetics().catch(() => undefined);
  }
  return local;
}

/* ------------------------------------------------------------------ */
/*  Real native locker: build support, OAuth, MCP and profile read-back */
/* ------------------------------------------------------------------ */

let nativeCatalogCache = null;
let nativeLockerInstance = null;
let nativeBackendPromise = null;
let nativeEquipJob = null;

function nativeCatalog() {
  if (nativeCatalogCache) return nativeCatalogCache;
  try {
    const parsed = JSON.parse(fs.readFileSync(path.join(__dirname, 'renderer', 'cosmetics-native.json'), 'utf8'));
    nativeCatalogCache = parsed?.items && typeof parsed.items === 'object' ? parsed : { version: 1, items: {} };
  } catch {
    nativeCatalogCache = { version: 1, items: {} };
  }
  return nativeCatalogCache;
}

async function nativeBackendModules(root) {
  if (nativeBackendPromise) return nativeBackendPromise;
  nativeBackendPromise = (async () => {
    const module = (relative) => import(pathToFileURL(path.join(root, 'backend', 'src', relative)).href);
    const [context, athena, custom, capabilities, variants] = await Promise.all([
      module('builds/context.js'),
      module('gamedata/athena.js'),
      module('gamedata/custom.js'),
      module('builds/capabilities.js'),
      module('profiles/variants.js'),
    ]);
    return { context, athena, custom, capabilities, variants };
  })();
  try { return await nativeBackendPromise; }
  catch (error) { nativeBackendPromise = null; throw error; }
}

function nativeBuildSupport(root) {
  return async (build, templateId) => {
    const modules = await nativeBackendModules(root);
    const manifest = modules.capabilities.capabilityManifest(build);
    if (manifest?.manifestVersion !== 1 || manifest.known !== true || manifest.capabilities?.locker !== true) return { known: false };
    return modules.context.inBuild(String(build), () => {
      const customId = modules.custom.customCosmeticId(templateId, String(build));
      if (customId) {
        const customItem = modules.custom.customCosmetics(String(build))[customId];
        const pack = modules.custom.customPacks()[customItem?.pack];
        return {
          known: true,
          templateId: customId,
          variants: modules.variants.dataStyleChannels(customId),
          custom: { id: customItem.pack, build: String(pack?.build || ''), everyone: pack?.everyone === true },
        };
      }
      const officialId = Object.keys(modules.athena.athenaCosmetics()).find((id) => id.toLowerCase() === String(templateId).toLowerCase());
      return {
        known: Boolean(officialId),
        templateId: officialId,
        variants: officialId ? modules.variants.dataStyleChannels(officialId) : [],
      };
    });
  };
}

function nativeLocker() {
  if (nativeLockerInstance) return nativeLockerInstance;
  const paths = enginePaths();
  const packageRoot = process.platform === 'win32' ? path.join(paths.dir, 'package') : path.join(paths.dir, 'prefix', 'drive_c', 'Rewynd');
  nativeLockerInstance = createNativeLocker({
    catalog: nativeCatalog(),
    settingsPath: engineSettingsPath(paths),
    hostingSettingsPath: hostLauncherSettingsPath(paths),
    platform: process.platform,
    prefixDir: path.join(paths.dir, 'prefix'),
    windowsPath: windowsExecutablePath,
    loadBuildSupport: nativeBuildSupport(packageRoot),
  });
  return nativeLockerInstance;
}

function nativeStatus(request) {
  return nativeLocker().status({ outfitId: request?.outfitId, styleIndex: request?.styleIndex ?? -1 });
}

async function nativeEquip(request) {
  if (nativeEquipJob) return { ok: false, playable: false, code: 'native-equip-busy', error: 'Finish the current native outfit change first.' };
  nativeEquipJob = (async () => {
    const outfitId = request?.outfitId;
    const outfit = readLocalCosmetics().items.find((item) => item.id === outfitId);
    if (!outfit) return { ok: false, playable: false, code: 'native-outfit-unknown', error: 'This outfit is not in the offline catalog.' };
    const result = await nativeLocker().equip({ outfitId, styleIndex: request?.styleIndex ?? -1 });
    if (!result.ok || result.confirmed !== true) return result;
    const style = result.styleIndex >= 0 ? outfit.styles?.[result.styleIndex] : null;
    state = {
      ...state,
      outfitId: outfit.id,
      outfitName: outfit.name,
      outfitImage: outfit.featured,
      outfitStyleImage: style?.image || outfit.featured,
      nativeOutfit: {
        templateId: result.templateId,
        build: result.build,
        styleIndex: result.styleIndex,
      },
    };
    saveState();
    broadcast('state:changed', state);
    return result;
  })();
  try { return await nativeEquipJob; }
  finally { nativeEquipJob = null; }
}

function broadcast(channel, payload) {
  if (launcherWin && !launcherWin.isDestroyed()) {
    launcherWin.webContents.send(channel, payload);
  }
}

/* ------------------------------------------------------------------ */
/*  Windows                                                            */
/* ------------------------------------------------------------------ */

function installAppMenu() {
  if (process.platform !== 'darwin') return;
  const template = [
    {
      label: 'Rewynd',
      submenu: [
        { role: 'about' },
        { type: 'separator' },
        { role: 'hide' },
        { role: 'hideOthers' },
        { role: 'unhide' },
        { type: 'separator' },
        { role: 'quit' },
      ],
    },
    { role: 'editMenu' },
    { role: 'viewMenu' },
    { role: 'windowMenu' },
    {
      role: 'help',
      submenu: [
        { label: 'Rewynd Website', click: () => shell.openExternal('https://adiwaddy.github.io/rewynd-archive/') },
      ],
    },
  ];
  Menu.setApplicationMenu(Menu.buildFromTemplate(template));
}

function createLauncherWindow() {
  const isMac = process.platform === 'darwin';
  launcherWin = new BrowserWindow({
    width: 1300,
    height: 840,
    minWidth: 1040,
    minHeight: 700,
    show: false,
    frame: isMac,
    titleBarStyle: isMac ? 'hiddenInset' : 'default',
    trafficLightPosition: isMac ? { x: 16, y: 17 } : undefined,
    backgroundColor: '#070e16',
    title: 'Rewynd',
    icon: path.join(__dirname, 'build', 'icon.png'),
    webPreferences: {
      preload: path.join(__dirname, 'preload.cjs'),
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: false,
    },
  });
  launcherWin.loadFile(path.join(__dirname, 'renderer', 'index.html'));
  launcherWin.once('ready-to-show', () => launcherWin.show());
  if (PREVIEW) {
    launcherWin.webContents.once('did-finish-load', () => {
      capturePreviews(launcherWin).catch(() => undefined).finally(() => app.quit());
    });
  }
  launcherWin.on('closed', () => {
    launcherWin = null;
  });
}

async function capturePreviews(win) {
  const outDir = process.env.REWYND_PREVIEW_DIR || path.join(__dirname, '..', 'public');
  const wait = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
  const targets = [
    ['home', 'launcher-preview.png'],
    ['events', 'launcher-events.png'],
    ['locker', 'launcher-locker.png'],
    ['settings', 'launcher-engine.png'],
  ];
  await wait(2000);
  for (const [tab, file] of targets) {
    await win.webContents.executeJavaScript(`document.querySelector('.nav-button[data-tab="${tab}"]').click(); true;`, true);
    await win.webContents.executeJavaScript('new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(resolve)))', true);
    win.webContents.invalidate();
    await wait(750);
    const image = await win.webContents.capturePage();
    fs.writeFileSync(path.join(outDir, file), image.toPNG());
  }
}

async function isGameWindowAlive() {
  return (await getEngineStatus()).running;
}

async function readGameProfile() {
  // The real Engine owns its career data; the launcher does not mirror it.
  return null;
}

function engineSettingsPath(paths = enginePaths()) {
  return process.platform === 'win32'
    ? path.join(paths.local, 'RewyndFN', 'settings.json')
    : path.join(paths.dir, 'prefix', 'drive_c', 'users', path.basename(paths.home), 'AppData', 'Local', 'RewyndFN', 'settings.json');
}

function hostLauncherSettingsPath(paths = enginePaths()) {
  return process.platform === 'win32'
    ? path.join(paths.local, 'RewyndHQ', 'Launcher', 'settings.json')
    : engineConfigPaths(paths.home).launcherSettings;
}

async function selectEngineSeason(eraId) {
  const paths = enginePaths();
  const status = await getEngineStatus();
  const selection = await selectSeasonBuild({
    eraId,
    settingsPath: engineSettingsPath(paths),
    platform: process.platform,
    prefixDir: path.join(paths.dir, 'prefix'),
    running: status.running,
    readLibrary: readSeasonLibrary,
    async loadCapabilities(build) {
      const modulePath = path.join(status.packageRoot, 'backend', 'src', 'builds', 'capabilities.js');
      const { capabilityManifest } = await import(pathToFileURL(modulePath).href);
      if (typeof capabilityManifest !== 'function') throw new Error('Engine capability module is invalid');
      return capabilityManifest(build.Changelist ?? build.changelist);
    },
  });
  if (selection.ok) broadcast('engine:status', await getEngineStatus());
  return selection;
}

async function hostEventRequest(eraId, change) {
  const era = Number(eraId);
  let settings;
  try { settings = JSON.parse(fs.readFileSync(engineSettingsPath(), 'utf8')); }
  catch { return { ok: false, code: 'engine-events-required', error: 'The real game host settings are missing.' }; }
  const build = (settings.Library || []).find((entry) => buildEraId(entry) === era);
  const installed = (await getEngineStatus()).seasons.some((season) => season.eraId === era && season.installed);
  if (!build || !installed) return { ok: false, code: 'event-season-required', error: 'Install this season before loading its real event controls.' };
  let hosting = {};
  try { hosting = JSON.parse(fs.readFileSync(hostLauncherSettingsPath(), 'utf8')); } catch { /* current settings remain a valid fallback */ }
  try {
    return await resolveHostBackend({
      settings: { ...settings, Backend: hosting.Backend },
      run: (port) => {
        const options = { port, build: Number(build.Changelist) };
        return change === undefined ? readHostEvents(options) : writeHostEvents({ ...options, change });
      },
    });
  } catch {
    return { ok: false, code: 'engine-events-offline', error: 'Start the real game host, then reload these event controls. No browser-only event is substituted.' };
  }
}

async function openGame(eraId) {
  const era = Number.isInteger(eraId) ? eraId : state.era ?? 14;
  return engineLaunch.run(era, async () => {
    const selection = await selectEngineSeason(era);
    if (!selection.ok) return selection;
    if (state.era !== era) {
      state.era = era;
      saveState();
      broadcast('state:changed', state);
    }
    return launchEngine();
  });
}

/* ------------------------------------------------------------------ */
/*  Rewynd Engine (full local engine via Wine on Mac)                  */
/* ------------------------------------------------------------------ */

let engineInstalling = false;
let engineChild = null;
let engineSetupController = null;
let engineCancelRequested = false;
let engineVerifying = false;
let engineVerificationController = null;
let engineLastVerification = null;

function engineScriptPath() {
  const direct = path.join(__dirname, 'engine', 'install-mac.sh');
  if (fs.existsSync(direct)) return direct;
  const unpacked = direct.replace('app.asar', 'app.asar.unpacked');
  return unpacked;
}

function enginePaths() {
  const home = SMOKE ? path.join(app.getPath('userData'), 'home') : app.getPath('home');
  if (process.platform === 'win32') {
    const local = process.env.LOCALAPPDATA || path.join(home, 'AppData', 'Local');
    const dir = path.join(local, 'Rewynd', 'Engine');
    return { home, dir, executablePath: path.join(dir, 'package', 'RewyndEngine.exe'), local };
  }
  const dir = path.join(home, 'Library', 'Application Support', 'Rewynd', 'Engine');
  const engineApp = path.join(home, 'Applications', 'Rewynd Engine.app');
  return { home, dir, engineApp };
}

async function verifiedEngineSeasons(library, settingsPath, packageRoot, paths) {
  let settings = null;
  try { settings = JSON.parse(fs.readFileSync(settingsPath, 'utf8')); } catch { /* the path-free library already reported an empty state */ }
  const builds = Array.isArray(settings?.Library) ? settings.Library : Array.isArray(settings?.Builds) ? settings.Builds : [];
  return Promise.all(library.seasons.map(async (season, index) => {
    const build = builds[index];
    const descriptor = Object.values(SEASON_LIBRARIES).find((entry) => entry.changelist === season.changelist);
    if (!descriptor) return season;
    if (!season.installed || !build) return { ...season, packageReady: false };
    const root = build.Root || build.root || build.Path || build.path || '';
    const outputDir = windowsExecutablePath(root, { platform: process.platform, prefixDir: path.join(paths.dir, 'prefix') });
    if (!outputDir) return { ...season, installed: false, packageReady: false };
    const readiness = await inspectSeasonPackage({
      descriptor,
      markerPath: path.join(outputDir, '.rewynd-build.json'),
      outputDir,
      windowsRoot: root,
      settingsPath,
      enginePackageRoot: packageRoot,
    });
    return {
      ...season,
      installed: season.installed && readiness.installed,
      packageReady: readiness.installed,
      ...(readiness.content ? {
        liveEvent: readiness.content.liveEvent.id,
        ltm: readiness.content.ltm.id,
      } : {}),
    };
  }));
}

async function getEngineStatus() {
  const paths = enginePaths();
  const { dir } = paths;
  const engineApp = paths.engineApp || path.join(dir, 'Rewynd Engine.app');
  const packageRoot = process.platform === 'win32' ? path.join(dir, 'package') : path.join(dir, 'prefix', 'drive_c', 'Rewynd');
  const executablePath = paths.executablePath || path.join(packageRoot, 'RewyndEngine.exe');
  const versionFile = path.join(dir, 'version');
  let version = null;
  try { version = fs.readFileSync(versionFile, 'utf8').trim() || null; } catch { /* not installed */ }
  let installed = false;
  if (process.platform === 'win32') {
    installed = fs.existsSync(executablePath);
  } else {
    try { installed = Boolean(version) && fs.existsSync(executablePath) && fs.existsSync(engineApp) && fs.existsSync(path.join(dir, 'run.sh')); } catch { installed = false; }
  }
  const integrity = inspectPackage(packageRoot);
  if (installed && integrity.state === 'not-installed') installed = false;
  const comparison = version ? compareVersions(version, ENGINE_VERSION) : null;
  let running = false;
  try {
    if (process.platform === 'win32') {
      const result = spawnSync('tasklist', ['/FI', 'IMAGENAME eq RewyndEngine.exe', '/FO', 'CSV', '/NH'], { encoding: 'utf8' });
      running = result.status === 0 && /RewyndEngine\.exe/i.test(result.stdout || '');
    } else {
      running = spawnSync('pgrep', ['-f', 'RewyndEngine.exe'], { stdio: 'ignore' }).status === 0;
    }
  } catch { running = false; }
  let freeGb = null;
  let freeBytes = null;
  if (process.platform === 'darwin') {
    try {
      const out = spawnSync('df', ['-g', app.getPath('home')], { encoding: 'utf8' });
      const parts = (out.stdout || '').trim().split(/\s+/);
      if (parts.length >= 4) freeGb = Number(parts[3]);
      const exact = spawnSync('df', ['-k', app.getPath('home')], { encoding: 'utf8' });
      const blocks = (exact.stdout || '').trim().split(/\s+/);
      if (blocks.length >= 4 && Number.isFinite(Number(blocks[3]))) freeBytes = Number(blocks[3]) * 1024;
    } catch { /* ignore */ }
  }
  const settingsPath = engineSettingsPath(paths);
  const library = readSeasonLibrary({ settingsPath, platform: process.platform, prefixDir: path.join(dir, 'prefix') });
  const seasons = await verifiedEngineSeasons(library, settingsPath, packageRoot, paths);
  return {
    platform: process.platform,
    arch: process.arch,
    supported: process.platform === 'darwin' || process.platform === 'win32',
    installed,
    ready: installed && integrity.signed,
    installing: engineInstalling,
    verifying: engineVerifying,
    running,
    version,
    versionStatus: comparison === null ? 'missing' : comparison === 0 ? 'current' : comparison < 0 ? 'older' : 'newer',
    expectedVersion: ENGINE_VERSION,
    appPath: engineApp,
    appExists: fs.existsSync(engineApp),
    executablePath,
    packageRoot,
    dataDir: dir,
    freeGb,
    freeBytes,
    downloadBytes: ENGINE_DOWNLOAD_BYTES,
    installedBytes: ENGINE_INSTALLED_BYTES,
    scriptAvailable: fs.existsSync(engineScriptPath()),
    downloadUrl: `https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-Engine-${ENGINE_VERSION}.zip`,
    installMethod: process.platform === 'darwin' || process.platform === 'win32' ? 'one-click' : 'unavailable',
    integrity,
    verification: engineLastVerification,
    seasons: seasons.map((season) => ({ ...season, eraId: buildEraId(season) })),
    selectedSeason: library.selectedSeason,
    offlineReady: installed && integrity.signed && seasons.some((season) => season.installed),
    graphicsPreset: normalizePreset(state.graphicsPreset),
  };
}

async function verifyEngine({ action = 'verify', notify = true } = {}) {
  const status = await getEngineStatus();
  if (!status.installed) return { ok: false, state: 'not-installed', message: 'Install Rewynd Engine before verifying it.' };
  if (engineInstalling || engineVerifying) return { ok: false, state: 'busy', message: 'Finish or stop the current Engine task first.' };
  engineVerifying = true;
  engineVerificationController = new AbortController();
  engineLastVerification = null;
  broadcast('engine:log', { line: `Checking ${status.integrity.fileCount.toLocaleString('en-US')} signed Engine files…`, tone: 'info' });
  broadcast('engine:status', await getEngineStatus());
  try {
    const result = await verifyPackage({
      root: status.packageRoot,
      signal: engineVerificationController.signal,
      onProgress(progress) {
        broadcast('engine:progress', { action, ...progress });
      },
    });
    engineLastVerification = { ...result, action, checkedAt: new Date().toISOString() };
    broadcast('engine:log', { line: result.message, tone: result.ok ? 'ok' : 'err' });
    if (notify) broadcast('engine:done', { ...result, action });
    return result;
  } catch (error) {
    const cancelled = error?.name === 'AbortError';
    const result = {
      ok: false,
      state: cancelled ? 'cancelled' : 'error',
      action,
      cancelled,
      message: cancelled ? 'Engine verification stopped. No files were changed.' : String(error?.message || error),
    };
    engineLastVerification = result;
    broadcast('engine:log', { line: result.message, tone: cancelled ? 'out' : 'err' });
    if (notify) broadcast('engine:done', result);
    return result;
  } finally {
    engineVerifying = false;
    engineVerificationController = null;
    engineCancelRequested = false;
    broadcast('engine:status', await getEngineStatus());
  }
}

async function installWindowsEngine() {
  if (engineInstalling || engineVerifying) return { ok: true, already: true };
  const before = await getEngineStatus();
  if (before.running) return { ok: false, error: 'Close Rewynd Engine before installing or repairing it.' };
  if (before.versionStatus === 'newer') {
    return { ok: false, error: `This PC already has Rewynd Engine ${before.version}. The ${ENGINE_VERSION} package will not replace a newer install.` };
  }
  const action = before.installed ? 'repair' : 'install';
  engineInstalling = true;
  engineCancelRequested = false;
  engineLastVerification = null;
  const controller = new AbortController();
  engineSetupController = controller;
  broadcast('engine:status', await getEngineStatus());
  broadcast('engine:log', { line: before.installed ? '$ Verifying and repairing Rewynd Engine. Builds, settings and career data are kept.' : '$ Installing Rewynd Engine on this PC…', tone: 'info' });
  broadcast('engine:progress', { action, stage: 'preparing', completedBytes: 0, totalBytes: ENGINE_DOWNLOAD_BYTES });
  (async () => {
    let result;
    try {
      const download = await downloadEngineArchive({
        url: process.env.REWYND_ENGINE_URL || `https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-Engine-${ENGINE_VERSION}.zip`,
        expectedSha256: process.env.REWYND_ENGINE_SHA || ENGINE_PACKAGE_SHA,
        expectedBytes: ENGINE_DOWNLOAD_BYTES,
        cachePath: path.join(before.dataDir, 'downloads', `Rewynd-Engine-${ENGINE_VERSION}.zip`),
        signal: controller.signal,
        onProgress: (progress) => broadcast('engine:progress', { action, ...progress }),
      });
      const installed = await installEngineArchive({
        archivePath: download.archivePath,
        packageRoot: before.packageRoot,
        installedBytes: ENGINE_INSTALLED_BYTES,
        signal: controller.signal,
        onProgress: (progress) => broadcast('engine:progress', { action, ...progress }),
      });
      writeEngineVersion(path.join(before.dataDir, 'version'), ENGINE_VERSION);
      engineLastVerification = { ...installed.verification, action, checkedAt: new Date().toISOString() };
      const status = await getEngineStatus();
      if (!status.installed || !status.ready || status.versionStatus !== 'current') throw new Error('The installed Engine did not pass its final signed-file and version checks.');
      result = { ok: true, action, verification: engineLastVerification };
      broadcast('engine:log', { line: `✓ Rewynd Engine ${ENGINE_VERSION} is verified and ready.`, tone: 'ok' });
    } catch (error) {
      const cancelled = error?.name === 'AbortError' || engineCancelRequested;
      result = {
        ok: false,
        action,
        cancelled,
        error: cancelled ? 'Engine setup paused. Verified downloads are kept for a safe resume.' : String(error?.message || error),
      };
      broadcast('engine:log', { line: result.error, tone: cancelled ? 'out' : 'err' });
    } finally {
      engineInstalling = false;
      engineSetupController = null;
      engineCancelRequested = false;
      broadcast('engine:status', await getEngineStatus());
      broadcast('engine:done', result);
    }
  })().catch((error) => {
    engineInstalling = false;
    engineSetupController = null;
    broadcast('engine:done', { ok: false, action, error: String(error?.message || error) });
  });
  return { ok: true, started: true, action };
}

async function installEngine() {
  if (process.platform === 'win32') return installWindowsEngine();
  if (process.platform !== 'darwin') return { ok: false, error: 'Rewynd Engine setup requires macOS or Windows.' };
  if (engineInstalling || engineVerifying) return { ok: true, already: true };
  const before = await getEngineStatus();
  if (before.running) return { ok: false, error: 'Close Rewynd Engine before installing or repairing it.' };
  if (before.versionStatus === 'newer') {
    return { ok: false, error: `This Mac already has Rewynd Engine ${before.version}. The ${ENGINE_VERSION} package will not replace a newer install.` };
  }
  const script = engineScriptPath();
  if (!fs.existsSync(script)) return { ok: false, error: 'The Mac engine installer is missing from this build.' };
  engineInstalling = true;
  engineCancelRequested = false;
  engineLastVerification = null;
  broadcast('engine:status', await getEngineStatus());
  broadcast('engine:log', { line: before.installed ? '$ Verifying and repairing Rewynd Engine. Builds, settings and career data are kept.' : '$ Installing Rewynd Engine on this Mac…', tone: 'info' });
  engineChild = spawn('/bin/bash', before.installed ? [script, '--repair'] : [script], {
    env: {
      ...process.env,
      REWYND_AUTO_YES: '1',
      REWYND_PROGRESS: '0',
      REWYND_ENGINE_URL: process.env.REWYND_ENGINE_URL || `https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-Engine-${ENGINE_VERSION}.zip`,
    },
    detached: true,
    stdio: ['ignore', 'pipe', 'pipe'],
  });
  const forward = (chunk, tone) => {
    const text = chunk.toString();
    for (const rawLine of text.split(/\r?\n/)) {
      const line = rawLine.replace(/\x1b\[[0-9;]*m/g, '').trimEnd();
      if (line) broadcast('engine:log', { line, tone });
    }
  };
  engineChild.stdout.on('data', (chunk) => forward(chunk, 'out'));
  engineChild.stderr.on('data', (chunk) => forward(chunk, 'err'));
  engineChild.on('error', async (error) => {
    engineInstalling = false;
    engineChild = null;
    broadcast('engine:log', { line: String(error.message || error), tone: 'err' });
    broadcast('engine:status', await getEngineStatus());
    broadcast('engine:done', { ok: false, error: String(error.message || error) });
  });
  engineChild.on('close', async (code, signal) => {
    engineChild = null;
    let cancelled = engineCancelRequested || code === 130 || code === 143 || signal === 'SIGINT' || signal === 'SIGTERM';
    engineInstalling = false;
    let verification = null;
    if (code === 0 && !cancelled) {
      verification = await verifyEngine({ action: before.installed ? 'repair' : 'install', notify: false });
    }
    cancelled = cancelled || verification?.cancelled === true || engineCancelRequested;
    const status = await getEngineStatus();
    const ok = code === 0 && !cancelled && status.installed && status.versionStatus === 'current' && verification?.ok === true;
    broadcast('engine:log', {
      line: ok ? `✓ Rewynd Engine ${ENGINE_VERSION} is verified and ready.` : cancelled ? 'Engine setup cancelled. Partial downloads are kept for a safe resume.' : `Installer exited with code ${code ?? 'unknown'}. The installed Engine was not marked ready.`,
      tone: ok ? 'ok' : cancelled ? 'out' : 'err',
    });
    broadcast('engine:status', status);
    broadcast('engine:done', { ok, code: code || 0, cancelled, action: before.installed ? 'repair' : 'install', verification });
    engineCancelRequested = false;
  });
  return { ok: true, started: true, action: before.installed ? 'repair' : 'install' };
}

function cancelEngineWork() {
  if (engineSetupController) {
    engineCancelRequested = true;
    engineSetupController.abort();
    return { ok: true, action: 'install' };
  }
  if (engineChild) {
    engineCancelRequested = true;
    try { process.kill(-engineChild.pid, 'SIGINT'); }
    catch { engineChild.kill('SIGINT'); }
    return { ok: true, action: 'install' };
  }
  if (engineVerificationController) {
    engineCancelRequested = true;
    engineVerificationController.abort();
    return { ok: true, action: 'verify' };
  }
  return { ok: false, error: 'No Engine setup or verification is running.' };
}

async function hostPlayLaunch(status) {
  let settings;
  try { settings = JSON.parse(fs.readFileSync(engineSettingsPath(), 'utf8')); }
  catch { return { ok: false, code: 'engine-settings-required', error: 'The game host settings are missing. Finish setup before playing.' }; }
  const eraId = Number(state.era);
  const build = selectHostBuild(settings, eraId, buildEraId);
  if (!build) return { ok: false, code: 'season-not-installed', error: 'Install and select this season before playing.' };
  const descriptor = SEASON_LIBRARIES[eraId];
  if (descriptor) {
    if (libraryJob?.eraId === eraId) return { ok: false, code: 'season-install-active', error: 'Finish or pause the full-season install before playing.' };
    const outputDir = windowsExecutablePath(build.Root, { platform: process.platform, prefixDir: path.join(enginePaths().dir, 'prefix') });
    const inspection = outputDir ? await inspectSeasonPackage({
      descriptor,
      markerPath: path.join(outputDir, '.rewynd-build.json'),
      outputDir,
      windowsRoot: build.Root,
      settingsPath: engineSettingsPath(),
      enginePackageRoot: status.packageRoot,
    }) : { installed: false };
    if (!inspection.installed) return { ok: false, code: 'full-season-required', error: 'Finish the one season download. The exact client and its events must be ready together before Play.' };
  }
  const { resultPath, hostResultPath } = hostPlayResultPaths({
    userData: app.getPath('userData'),
    packageRoot: status.packageRoot,
    fileName: `${Date.now()}-${process.pid}.json`,
  });
  fs.mkdirSync(path.dirname(resultPath), { recursive: true });
  const hostArgs = hostPlayArguments({ root: build.Root, changelist: Number(build.Changelist), resultPath: hostResultPath });
  const args = process.platform === 'darwin' ? ['-na', status.appPath, '--args', ...hostArgs] : hostArgs;
  const started = await startEngineProcess({
    command: process.platform === 'darwin' ? 'open' : status.executablePath,
    args,
    options: { detached: true, stdio: 'ignore', ...(process.platform === 'win32' ? { cwd: path.dirname(status.executablePath) } : {}) },
  });
  if (!started.ok) return started;
  const result = await waitForHostResult(resultPath);
  if (!result.ok) return { ...result, code: 'host-play-failed', resultPath };
  return { ok: true, hostPlay: true, processId: result.processId, state: result.state };
}

async function launchEngine() {
  const status = await getEngineStatus();
  if (!status.supported) return { ok: false, error: 'Local Engine launch is supported on macOS and Windows.' };
  if (status.installing || status.verifying) return { ok: false, error: 'Finish or stop the current Engine task before playing.' };
  if (!status.installed) return { ok: false, error: 'Install Rewynd Engine first.' };
  if (!status.integrity.signed) return { ok: false, code: 'engine-repair-required', error: 'The Engine file list is missing or changed. Verify and repair the Engine before playing.' };
  if (status.versionStatus === 'older') return { ok: false, code: 'engine-update-required', error: `Engine ${status.version} needs the ${ENGINE_VERSION} update before playing.` };
  if (status.verification && !status.verification.ok && ['repair-needed', 'invalid-manifest', 'error'].includes(status.verification.state)) {
    return { ok: false, code: 'engine-repair-required', error: 'Engine verification found damaged files. Repair the Engine before playing.' };
  }
  if (status.running) return { ok: true, focused: true };
  if (process.platform === 'darwin') {
    try {
      const result = applyGraphicsPreset({ homeDir: enginePaths().home, preset: state.graphicsPreset });
      state.graphicsPreset = result.preset;
      saveState();
      broadcast('engine:log', { line: `✓ ${GRAPHICS_PRESETS[result.preset].label} graphics profile applied.`, tone: 'ok' });
    } catch (error) {
      broadcast('engine:log', { line: `Graphics profile could not be written: ${error.message || error}`, tone: 'err' });
    }
  }
  return hostPlayLaunch(status);
}

async function revealEngine() {
  const status = await getEngineStatus();
  if (process.platform === 'darwin' || process.platform === 'win32') {
    const target = process.platform === 'win32'
      ? (fs.existsSync(status.executablePath) ? status.executablePath : status.dataDir)
      : (fs.existsSync(status.appPath) ? status.appPath : status.dataDir);
    if (fs.existsSync(target)) shell.showItemInFolder(target);
    else shell.openExternal('https://github.com/adiwaddy/rewynd-archive/releases/tag/v1.1.0');
    return { ok: true };
  }
  return { ok: false };
}

/* ------------------------------------------------------------------ */
/*  Season library: verified manifests + shared content storage         */
/* ------------------------------------------------------------------ */

const SEASON_LIBRARIES = {
  12: { id: 'chapter2-season2', label: 'Chapter 2 · Season 2', version: '12.61', folder: 'Chapter 2 Season 2', changelist: 13498980, kind: 'archive' },
  14: { id: 'chapter2-season4', label: 'Chapter 2 · Season 4', version: '14.60', folder: 'Chapter 2 Season 4', changelist: 14786821, kind: 'retrac' },
};
const CHANNEL_URL = process.env.REWYND_BUILD_CHANNEL_URL || 'https://launcher-service-prod.retr.ac/manifest/v2';
let seasonCatalog = null;
function seasonLibrary(eraId) {
  const descriptor = SEASON_LIBRARIES[Number(eraId)];
  if (!descriptor) throw new Error('This season is not available for one-click installation yet.');
  return descriptor;
}
function readSeasonCatalog() {
  if (!seasonCatalog) {
    const file = app.isPackaged
      ? path.join(process.resourcesPath, 'app.asar.unpacked', 'engine', 'build-files.json.gz')
      : path.join(__dirname, 'engine', 'build-files.json.gz');
    seasonCatalog = readBuildCatalog(fs.readFileSync(file));
  }
  return seasonCatalog;
}
let libraryPrepared = null;
let libraryJob = null;
let libraryController = null;
let libraryLastResult = null;

function libraryPaths(eraId = 14) {
  const engine = enginePaths();
  const descriptor = seasonLibrary(eraId);
  const { home } = engine;
  const isWindows = process.platform === 'win32';
  const prefix = isWindows ? '' : path.join(engine.dir, 'prefix', 'drive_c');
  const dataRoot = isWindows
    ? path.join(engine.local, 'RewyndFN')
    : path.join(prefix, 'users', path.basename(home), 'AppData', 'Local', 'RewyndFN');
  const outputDir = path.join(dataRoot, 'Builds', descriptor.folder);
  return {
    descriptor,
    dataRoot,
    home,
    prefix,
    outputDir,
    cacheDir: defaultCacheDir(),
    marker: path.join(outputDir, '.rewynd-build.json'),
    launcherSettings: engineSettingsPath(engine),
    hostLauncherSettings: hostLauncherSettingsPath(engine),
  };
}

function libraryJobState() {
  if (!libraryJob) return { active: false, stage: 'idle', lastResult: libraryLastResult };
  const { promise, controller, ...summary } = libraryJob;
  return { active: true, ...summary };
}

async function prepareLibrary(eraId = 14, signal) {
  const descriptor = seasonLibrary(eraId);
  const paths = libraryPaths(Number(eraId));
  const enginePackageRoot = (await getEngineStatus()).packageRoot;
  if (descriptor.kind === 'archive') {
    const archiveBuild = readSeasonCatalog().find((entry) => entry.changelist === descriptor.changelist);
    if (!archiveBuild) throw new Error('The full Season 2 package is missing from the verified catalog.');
    const packagePlan = await planFullSeasonPackage({
      archiveBuild,
      outputDir: paths.dataRoot,
      enginePackageRoot,
      signal,
    });
    libraryPrepared = { descriptor, packagePlan, paths, preparedAt: Date.now() };
    return libraryPrepared;
  }
  const response = await fetch(CHANNEL_URL, {
    headers: { accept: 'application/json', 'user-agent': 'Rewynd/1.1' },
    signal: signal || AbortSignal.timeout(45_000),
  });
  if (!response.ok) throw new Error(`Season channel returned ${response.status}`);
  const raw = await response.text();
  if (raw.length > 256_000) throw new Error('Season channel response is unexpectedly large');
  const channel = parseChannelManifest(raw);
  const { manifest } = await fetchBuildManifest({ reference: channel, signal });
  const packagePlan = await planFullSeasonPackage({
    manifest,
    expectedSeason: descriptor.changelist,
    outputDir: paths.outputDir,
    cacheDir: paths.cacheDir,
    enginePackageRoot,
    signal,
  });
  libraryPrepared = { descriptor, channel, manifest, packagePlan, paths, preparedAt: Date.now() };
  return libraryPrepared;
}

function libraryPlanSummary(plan) {
  const client = plan.client;
  const manifestPlan = client.plan || {};
  return {
    verifiedFiles: Array.isArray(manifestPlan.verifiedFiles) ? manifestPlan.verifiedFiles.length : 0,
    pendingFiles: Array.isArray(manifestPlan.pendingFiles) ? manifestPlan.pendingFiles.length : 0,
    neededChunks: manifestPlan.neededChunks?.size || 0,
    downloadBytes: client.downloadBytes,
    intermediateBytes: client.intermediateBytes,
    installBytes: client.installBytes,
    contentBytes: plan.content.totalBytes,
    completedBytes: plan.completedBytes,
    totalBytes: plan.totalBytes,
    cachedChunkBytes: manifestPlan.cachedChunkBytes || client.completedBytes || 0,
    missingChunkBytes: manifestPlan.missingChunkBytes || Math.max(0, client.downloadBytes - (client.completedBytes || 0)),
    cachedFileObjects: manifestPlan.cachedFileObjects || 0,
    cachedFileObjectBytes: manifestPlan.cachedFileObjectBytes || 0,
    includesHistoricalContent: true,
  };
}

function toWindowsPath(prefix, target) {
  if (process.platform === 'win32') return path.resolve(target);
  const relative = path.relative(prefix, target);
  if (relative.startsWith('..') || path.isAbsolute(relative)) throw new Error('Build path is outside the Rewynd Windows prefix');
  return `C:\\${relative.split(path.sep).join('\\')}`;
}

function registerLibraryBuild(completion, paths) {
  const { descriptor } = paths;
  return registerSeasonBuild({
    settingsPath: paths.launcherSettings,
    hostSettingsPath: paths.hostLauncherSettings,
    root: toWindowsPath(paths.prefix, paths.outputDir),
    changelist: completion.changelist,
    eraId: completion.eraId,
    version: descriptor.version,
    label: descriptor.label,
    launchExe: completion.marker.launchExe,
    packageFields: {
      SeasonPackage: completion.registration.SeasonPackage,
      SeasonPackageContentSha256: completion.registration.SeasonPackageContentSha256,
      LiveEvent: completion.registration.LiveEvent,
      LiveEventPlaylist: completion.registration.LiveEventPlaylist,
    },
  });
}

async function libraryStatus(eraId = 14) {
  const descriptor = seasonLibrary(eraId);
  const paths = libraryPaths(Number(eraId));
  const inspection = await inspectSeasonPackage({
    descriptor,
    markerPath: paths.marker,
    outputDir: paths.outputDir,
    windowsRoot: toWindowsPath(paths.prefix, paths.outputDir),
    settingsPath: paths.launcherSettings,
    enginePackageRoot: (await getEngineStatus()).packageRoot,
  });
  const build = inspection.build || {
    id: descriptor.id,
    label: descriptor.label,
    buildVersion: descriptor.version,
    changelist: descriptor.changelist,
    eraId: Number(eraId),
    launchExe: 'FortniteGame/Binaries/Win64/FortniteLauncher.exe',
  };
  const cache = await getCacheStats({ cacheDir: paths.cacheDir });
  return {
    id: descriptor.id,
    label: descriptor.label,
    eraId: Number(eraId),
    installed: inspection.installed,
    build,
    outputDir: paths.outputDir,
    cacheDir: paths.cacheDir,
    cache,
    job: libraryJobState(),
  };
}

/* ------------------------------------------------------------------ */
/*  Local-first Chrome pairing and bounded loopback bridge             */
/* ------------------------------------------------------------------ */

function focusLauncherWindow() {
  if (!launcherWin || launcherWin.isDestroyed()) return;
  if (launcherWin.isMinimized()) launcherWin.restore();
  launcherWin.show();
  launcherWin.focus();
}

async function handleProtocolRequest(request) {
  if (request.kind === 'open') {
    focusLauncherWindow();
    return;
  }
  if (!localBridge) return;
  let record;
  try {
    record = localBridge.beginPair(request);
  } catch (error) {
    console.error('[local bridge] pairing rejected', error.message || error);
    return;
  }
  focusLauncherWindow();
  if (record.status !== 'pending') return;
  const action = request.intent === 'install' ? 'install the real Engine or' : request.intent === 'play' ? 'open the real Engine or' : 'see installation status and';
  const automatedApproval = !app.isPackaged && (SMOKE || process.env.REWYND_LOCAL_E2E === '1');
  const answer = automatedApproval ? { response: 0 } : await dialog.showMessageBox(launcherWin, {
    type: 'question',
    title: 'Rewynd Local Play',
    message: `Allow ${request.origin} to ${action} check seasons?`,
    detail: 'Approve only if you just clicked local play in Chrome. This grants a per-origin session token. The website can ask this launcher for status, install and play; it cannot supply commands, file paths or remote connections.',
    buttons: ['Allow local play', 'Not now'],
    defaultId: 0,
    cancelId: 1,
    noLink: true,
  });
  localBridge.settlePair(request.session, answer.response === 0);
}

function queueProtocolUrl(value) {
  const request = parseProtocolRequest(value);
  if (!request) return;
  if (!localBridge) {
    if (pendingProtocolUrls.length < 4) pendingProtocolUrls.push(value);
    return;
  }
  protocolQueue = protocolQueue
    .then(() => handleProtocolRequest(request))
    .catch((error) => console.error('[local bridge] protocol request failed', error));
}

app.on('open-url', (event, url) => {
  event.preventDefault();
  queueProtocolUrl(url);
});

/* ------------------------------------------------------------------ */
/*  IPC                                                                */
/* ------------------------------------------------------------------ */

ipcMain.handle('app:info', () => ({
  version: app.getVersion(),
  platform: process.platform,
  arch: process.arch,
  website: 'https://adiwaddy.github.io/rewynd-archive/',
  downloadPage: 'https://adiwaddy.github.io/rewynd-archive/#launcher',
  engineVersion: ENGINE_VERSION,
}));

ipcMain.handle('engine:status', () => getEngineStatus());
ipcMain.handle('engine:install', () => installEngine());
ipcMain.handle('engine:verify', () => verifyEngine());
ipcMain.handle('engine:cancel', () => cancelEngineWork());
ipcMain.handle('engine:launch', () => openGame(state.era));
ipcMain.handle('engine:season:select', (_event, eraId) => selectEngineSeason(Number(eraId)));
ipcMain.handle('engine:events:get', (_event, eraId) => hostEventRequest(Number(eraId)));
ipcMain.handle('engine:events:set', (_event, eraId, change) => hostEventRequest(Number(eraId), change));
ipcMain.handle('engine:reveal', () => revealEngine());
ipcMain.handle('engine:graphics:get', () => ({
  preset: normalizePreset(state.graphicsPreset),
  presets: Object.entries(GRAPHICS_PRESETS).map(([id, preset]) => ({ id, label: preset.label, description: preset.description })),
}));
ipcMain.handle('engine:graphics:set', (_event, requested) => {
  const preset = normalizePreset(requested);
  state.graphicsPreset = preset;
  saveState();
  const result = applyGraphicsPreset({ homeDir: app.getPath('home'), preset });
  broadcast('state:changed', state);
  return { ok: true, ...result };
});
ipcMain.handle('library:status', (_event, eraId = 14) => libraryStatus(Number(eraId)));
ipcMain.handle('library:plan', async (_event, eraId = 14) => {
  const descriptor = seasonLibrary(Number(eraId));
  const prepared = await prepareLibrary(Number(eraId));
  return {
    id: descriptor.id,
    label: descriptor.label,
    eraId: Number(eraId),
    buildVersion: prepared.packagePlan.version,
    plan: libraryPlanSummary(prepared.packagePlan),
  };
});
function installSeasonLibrary(eraId = 14) {
  const requestedEra = Number(eraId);
  const descriptor = seasonLibrary(requestedEra);
  if (libraryJob) {
    if (libraryJob.id === descriptor.id) return { ok: true, already: true };
    return { ok: false, error: 'Finish or pause the current season before starting another one.' };
  }
  libraryController = new AbortController();
  libraryLastResult = null;
  const job = {
    id: descriptor.id,
    eraId: requestedEra,
    label: descriptor.label,
    stage: 'preparing',
    completedBytes: 0,
    totalBytes: 0,
    wholeCompletedBytes: 0,
    wholeTotalBytes: 0,
    networkBytes: 0,
    controller: libraryController,
  };
  libraryJob = job;
  broadcast('library:status', libraryJobState());
  libraryJob.promise = (async () => {
    let lastProgress = 0;
    try {
      const prepared = libraryPrepared?.descriptor.id === descriptor.id
        ? libraryPrepared
        : await prepareLibrary(requestedEra, libraryController.signal);
      job.stage = 'downloading-and-preparing';
      job.totalBytes = prepared.packagePlan.totalBytes;
      job.completedBytes = prepared.packagePlan.completedBytes;
      job.wholeTotalBytes = prepared.packagePlan.totalBytes;
      job.wholeCompletedBytes = prepared.packagePlan.completedBytes;
      fs.rmSync(prepared.paths.marker, { force: true });
      broadcast('library:status', libraryJobState());
      const result = await installFullSeasonPackage({
        plan: prepared.packagePlan,
        mirrors: prepared.channel?.mirrors || [],
        materialize: 'auto',
        concurrency: 4,
        signal: libraryController.signal,
        onProgress(event) {
          const now = Date.now();
          if (now - lastProgress < 250 && event.type !== 'full-season-complete') return;
          lastProgress = now;
          if (libraryJob !== job) return;
          job.completedBytes = event.completedBytes ?? job.completedBytes;
          job.wholeCompletedBytes = event.completedBytes ?? job.wholeCompletedBytes;
          job.totalBytes = event.totalBytes ?? job.totalBytes;
          job.wholeTotalBytes = event.totalBytes ?? job.wholeTotalBytes;
          job.networkBytes = event.networkBytes ?? job.networkBytes;
          job.stage = event.stage || job.stage;
          broadcast('library:progress', { id: descriptor.id, eraId: requestedEra, ...libraryJobState(), event: event.event || event.type });
        },
      });
      job.stage = 'finalizing';
      broadcast('library:status', libraryJobState());
      // Persist the complete marker before registration. If either write fails,
      // status still requires both sides and cannot call a client-only install complete.
      writeFileAtomic(prepared.paths.marker, result.marker);
      const registered = registerLibraryBuild(result, prepared.paths);
      libraryLastResult = {
        ok: true,
        id: descriptor.id,
        eraId: requestedEra,
        label: descriptor.label,
        registeredName: registered.name,
        networkBytes: job.networkBytes,
        contentBytes: result.content.totalBytes,
        liveEvent: result.content.liveEvent.id,
        ltm: result.content.ltm.id,
      };
      broadcast('library:done', libraryLastResult);
    } catch (error) {
      libraryLastResult = {
        ok: false,
        id: descriptor.id,
        eraId: requestedEra,
        cancelled: error?.name === 'AbortError',
        error: error?.name === 'AbortError' ? 'Download paused. Verified data is kept for the next resume.' : String(error?.message || error),
      };
      broadcast('library:done', libraryLastResult);
    } finally {
      libraryJob = null;
      libraryController = null;
      libraryPrepared = null;
    }
  })();
  return { ok: true, started: true };
}
ipcMain.handle('library:install', (_event, eraId = 14) => installSeasonLibrary(eraId));
function cancelSeasonLibrary() {
  if (!libraryController) return { ok: false, error: 'No active season download.' };
  libraryController.abort();
  return { ok: true };
}
ipcMain.handle('library:cancel', () => cancelSeasonLibrary());
ipcMain.handle('library:cleanup', async () => {
  if (libraryJob) throw new Error('Finish or cancel the active download before cleanup.');
  const eraId = SEASON_LIBRARIES[state.era] ? state.era : 14;
  return cleanupCache({ cacheDir: libraryPaths(eraId).cacheDir, olderThanMs: 24 * 60 * 60 * 1000 });
});
ipcMain.handle('library:clear-cache', async () => {
  if (libraryJob) throw new Error('Finish or cancel the active download before clearing the cache.');
  const eraId = SEASON_LIBRARIES[state.era] ? state.era : 14;
  const paths = libraryPaths(eraId);
  await fs.promises.rm(paths.cacheDir, { recursive: true, force: true });
  return { ok: true, cacheDir: paths.cacheDir };
});
ipcMain.handle('library:reveal', () => {
  const eraId = SEASON_LIBRARIES[state.era] ? state.era : 14;
  const paths = libraryPaths(eraId);
  if (fs.existsSync(paths.outputDir)) shell.showItemInFolder(paths.outputDir);
  return { ok: fs.existsSync(paths.outputDir) };
});
ipcMain.handle('cosmetics:get', () => getCosmetics());
ipcMain.handle('cosmetics:refresh', () => refreshCosmetics());
ipcMain.handle('locker:native-status', (_event, request) => nativeStatus(request));
ipcMain.handle('locker:native-equip', (_event, request) => nativeEquip(request));

ipcMain.handle('state:get', () => state);
ipcMain.handle('state:set', (_event, patch) => {
  if (patch && typeof patch === 'object') {
    const next = { ...patch };
    // The whole native outfit projection is main-owned. Otherwise a renderer
    // could reuse one valid receipt while changing outfitId to another item.
    for (const key of ['outfitId', 'outfitName', 'outfitImage', 'outfitStyleImage', 'nativeOutfit']) delete next[key];
    state = { ...state, ...next };
    saveState();
    broadcast('state:changed', state);
  }
  return state;
});

ipcMain.handle('game:play', (_event, eraId) => openGame(eraId));
ipcMain.handle('game:profile', () => readGameProfile());
ipcMain.handle('game:is-open', () => isGameWindowAlive());
ipcMain.handle('game:open-external', (_event, url) => {
  if (typeof url === 'string' && /^https:\/\//.test(url)) shell.openExternal(url);
  return true;
});

ipcMain.handle('window:minimize', () => {
  if (launcherWin) launcherWin.minimize();
});
ipcMain.handle('window:toggle-maximize', () => {
  if (!launcherWin) return false;
  if (launcherWin.isMaximized()) launcherWin.unmaximize();
  else launcherWin.maximize();
  return launcherWin.isMaximized();
});
ipcMain.handle('window:close', () => {
  if (launcherWin) launcherWin.close();
});

/* ------------------------------------------------------------------ */
/*  Smoke test: launcher UI, locker and real-Engine bridge              */
/* ------------------------------------------------------------------ */

function prepareSmokeProfile() {
  const userData = fs.mkdtempSync(path.join(require('node:os').tmpdir(), 'rewynd-smoke-'));
  app.setPath('userData', userData);
  process.env.REWYND_CACHE_DIR = path.join(userData, 'chunk-cache');
  const paths = enginePaths();
  fs.mkdirSync(paths.engineApp, { recursive: true });
  fs.mkdirSync(paths.dir, { recursive: true });
  fs.writeFileSync(path.join(paths.dir, 'version'), `${ENGINE_VERSION}\n`);
  fs.writeFileSync(path.join(paths.dir, 'run.sh'), '#!/bin/sh\n');
  const packageRoot = path.join(paths.dir, 'prefix', 'drive_c', 'Rewynd');
  fs.mkdirSync(packageRoot, { recursive: true });
  for (const name of ['integrity.json', 'integrity.json.sig']) {
    fs.copyFileSync(path.join(__dirname, '..', 'engine', 'package', name), path.join(packageRoot, name));
  }
  const capabilityDir = path.join(packageRoot, 'backend', 'src', 'builds');
  fs.mkdirSync(capabilityDir, { recursive: true });
  for (const name of ['capabilities.js', 'detect.js']) {
    fs.copyFileSync(path.join(__dirname, '..', 'engine', 'backend', 'src', 'builds', name), path.join(capabilityDir, name));
  }
  for (const name of ['ReTilted-Public.exe', 'RewyndEngine.exe', 'dlls/RewyndHQClient.dll', 'dlls/RewyndHQRedirect.dll', 'dlls/RewyndHQServer.dll']) {
    const target = path.join(packageRoot, ...name.split('/'));
    fs.mkdirSync(path.dirname(target), { recursive: true });
    fs.writeFileSync(target, 'smoke fixture');
  }
  const executableRelative = path.join('rewynd-smoke', 'FortniteGame', 'Binaries', 'Win64', 'FortniteClient-Win64-Shipping.exe');
  const executable = path.join(paths.dir, 'prefix', 'drive_c', executableRelative);
  fs.mkdirSync(path.dirname(executable), { recursive: true });
  fs.writeFileSync(executable, 'smoke fixture');
  const settingsPath = engineSettingsPath(paths);
  fs.mkdirSync(path.dirname(settingsPath), { recursive: true });
  const name = 'Chapter 1 · Season 2 · 1.8';
  fs.writeFileSync(settingsPath, `${JSON.stringify({
    Version: 3,
    SelectedBuild: name,
    Builds: [{
      Name: name,
      Path: 'C:\\rewynd-smoke',
      Changelist: 3724489,
      ExecutablePath: `C:\\${executableRelative.split(path.sep).join('\\')}`,
    }],
  }, null, 2)}\n`);
}

async function checkLocalBridgeSmoke() {
  if (!localBridge?.server) return { ok: false, error: 'The isolated bridge did not start.' };
  const origin = 'http://127.0.0.1:5173';
  const base = `http://127.0.0.1:${localBridge.address().port}`;
  const session = '1'.repeat(32);
  const proof = 'p'.repeat(43);
  const request = async (route, options = {}) => {
    const response = await fetch(`${base}${route}`, {
      ...options,
      headers: { Origin: origin, ...(options.headers || {}) },
    });
    return { status: response.status, body: await response.json() };
  };
  const unauthorized = await request('/v1/status');
  queueProtocolUrl(browserProtocolUrl({ session, proof, origin, intent: 'connect' }));
  let credentials = null;
  for (let attempt = 0; attempt < 40 && !credentials; attempt += 1) {
    const result = await request('/v1/pair', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ session, proof }),
    });
    if (result.status === 200) credentials = result.body;
    else await new Promise((resolve) => setTimeout(resolve, 50));
  }
  if (!credentials) return { ok: false, error: 'The isolated native-approved pairing did not complete.' };
  const auth = {
    Authorization: `Bearer ${credentials.token}`,
    'X-Rewynd-CSRF': credentials.csrfToken,
    'Content-Type': 'application/json',
  };
  const status = await request('/v1/status', { headers: auth });
  const invalidPlay = await request('/v1/play', {
    method: 'POST', headers: auth, body: JSON.stringify({ eraId: 15 }),
  });
  const revoked = await request('/v1/revoke', { method: 'POST', headers: auth, body: '{}' });
  const afterRevoke = await request('/v1/status', { headers: auth });
  const engine = status.body.engine || {};
  return {
    ok: unauthorized.status === 401
      && status.status === 200
      && engine.installed === true
      && engine.offlineReady === true
      && !('appPath' in engine)
      && !('dataDir' in engine)
      && !('executablePath' in engine)
      && invalidPlay.status === 400
      && revoked.status === 200
      && afterRevoke.status === 401,
    unauthenticatedStatus: unauthorized.status,
    installed: engine.installed,
    offlineReady: engine.offlineReady,
    seasons: engine.seasons?.length || 0,
    publicFieldsOnly: !('appPath' in engine) && !('dataDir' in engine) && !('executablePath' in engine),
    invalidPlayStatus: invalidPlay.status,
    revoked: revoked.status === 200 && afterRevoke.status === 401,
  };
}

async function runSmoke() {
  const wait = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
  await wait(2200);
  const ui = await launcherWin.webContents.executeJavaScript(`({
    hasApi: Boolean(window.rewynd),
    eras: Array.isArray(window.REWYND_ERAS) ? window.REWYND_ERAS.length : 0,
    nav: document.querySelectorAll('.nav-button').length,
    seasonTitle: document.querySelector('#season-title')?.textContent || '',
    seasonOptions: document.querySelector('#season-select')?.options.length || 0,
    packageTitle: document.querySelector('#package-title')?.textContent || '',
    eventCards: document.querySelectorAll('#home-event-grid .event-card').length,
    activeTab: document.querySelector('.page.active')?.id || '',
  })`, true);
  const lockerReport = await launcherWin.webContents.executeJavaScript(`(async () => {
    document.querySelector('.nav-button[data-tab="locker"]').click();
    const input = document.querySelector('#locker-search');
    input.value = 'Solid Snake';
    input.dispatchEvent(new Event('input', { bubbles: true }));
    const count = document.querySelector('#locker-count').textContent;
    const first = document.querySelector('[data-outfit]');
    if (!first) return { ok: false, count };
    first.click();
    const detailName = document.querySelector('#cosmetic-name').textContent;
    const modalOpen = document.querySelector('#cosmetic-modal').classList.contains('open');
    const equip = document.querySelector('#cosmetic-equip');
    for (let attempt = 0; attempt < 100 && equip.textContent.includes('Checking'); attempt += 1) {
      await new Promise((resolve) => setTimeout(resolve, 50));
    }
    const before = await window.rewynd.getState();
    equip.click();
    const after = await window.rewynd.setState({
      outfitId: first.dataset.outfit,
      outfitName: 'Renderer-forged outfit',
      outfitImage: 'forged.webp',
      outfitStyleImage: 'forged-style.webp',
      nativeOutfit: { templateId: 'AthenaCharacter:renderer_forged', build: '3724489', styleIndex: -1 },
    });
    const previewOnly = equip.disabled && equip.textContent.includes('Preview only');
    const nativeNote = document.querySelector('#cosmetic-native-note').textContent;
    document.querySelector('.nav-button[data-tab="home"]').click();
    return {
      ok: modalOpen && detailName === 'Solid Snake' && previewOnly && !after.nativeOutfit
        && after.outfitId === before.outfitId && after.outfitName === before.outfitName
        && after.outfitImage === before.outfitImage && after.outfitStyleImage === before.outfitStyleImage,
      count,
      detailName,
      previewOnly,
      nativeNote,
      nativeOutfit: after.nativeOutfit || null,
      hasRender: Boolean(document.querySelector('#profile-art img, #profile-art svg')),
    };
  })()`, true);
  const engineReport = await launcherWin.webContents.executeJavaScript(`(async () => {
    const status = await window.rewynd.engineStatus();
    const presets = await window.rewynd.getGraphicsPresets();
    const season = await window.rewynd.selectSeason(1);
    return {
      ok: status.supported && status.installed && status.ready && Array.isArray(presets.presets) && presets.presets.length === 3 && season.ok,
      installed: status.installed,
      ready: status.ready,
      integrity: status.integrity,
      running: status.running,
      selectedSeason: status.selectedSeason,
      seasons: status.seasons,
      seasonSelection: season,
      graphicsPresets: presets.presets.map((preset) => preset.id),
    };
  })()`, true);
  const packageReport = await launcherWin.webContents.executeJavaScript(`(async () => {
    const [season2, season4] = await Promise.all([
      window.rewynd.getLibraryStatus(12),
      window.rewynd.getLibraryStatus(14),
    ]);
    return {
      ok: season2.id === 'chapter2-season2' && season4.id === 'chapter2-season4'
        && season2.eraId === 12 && season4.eraId === 14
        && season2.installed === false && season4.installed === false,
      season2: { id: season2.id, eraId: season2.eraId, installed: season2.installed },
      season4: { id: season4.id, eraId: season4.eraId, installed: season4.installed },
      packageTitle: await (async () => {
        const select = document.querySelector('#season-select');
        select.value = '14';
        select.dispatchEvent(new Event('change', { bubbles: true }));
        await new Promise((resolve) => setTimeout(resolve, 200));
        return document.querySelector('#package-title')?.textContent || '';
      })(),
      eventCards: document.querySelectorAll('#home-event-grid .event-card').length,
    };
  })()`, true);
  const bridgeReport = await checkLocalBridgeSmoke();
  await localBridge?.stop();
  const result = { ok: lockerReport.ok && engineReport.ok && packageReport.ok && packageReport.packageTitle.includes('One install') && packageReport.eventCards > 0 && bridgeReport.ok && ui.hasApi && ui.nav === 4 && ui.seasonOptions === 15, ui, locker: lockerReport, engine: engineReport, package: packageReport, bridge: bridgeReport };
  console.log('[smoke] result', JSON.stringify(result));
  app.exit(result.ok ? 0 : 2);
}

/* ------------------------------------------------------------------ */
/*  Lifecycle                                                          */
/* ------------------------------------------------------------------ */

if (SMOKE) prepareSmokeProfile();

if (app.isPackaged) app.setAsDefaultProtocolClient('rewynd');
else app.setAsDefaultProtocolClient('rewynd', process.execPath, [path.resolve(__dirname)]);

const gotLock = app.requestSingleInstanceLock();
if (!gotLock) {
  app.quit();
} else {
  app.on('second-instance', (_event, argv) => {
    focusLauncherWindow();
    for (const value of argv) if (String(value).startsWith('rewynd://')) queueProtocolUrl(String(value));
  });

  app.whenReady().then(async () => {
    loadState();
    installAppMenu();
    createLauncherWindow();
    {
      localBridge = new LocalBridge({
        stateDir: path.join(app.getPath('userData'), 'local-bridge'),
        development: !app.isPackaged,
        port: SMOKE ? 0 : undefined,
        getEngineStatus,
        installEngine,
        getLibraryStatus: (eraId) => libraryStatus(eraId),
        installLibrary: (eraId) => installSeasonLibrary(eraId),
        cancelLibrary: () => cancelSeasonLibrary(),
        launchEngine: (eraId) => openGame(eraId),
      });
      try {
        await localBridge.start();
      } catch (error) {
        console.error(`[local bridge] unavailable on 127.0.0.1: ${error.message || error}`);
      }
      for (const value of process.argv.slice(1)) if (String(value).startsWith('rewynd://')) queueProtocolUrl(String(value));
      while (pendingProtocolUrls.length) queueProtocolUrl(pendingProtocolUrls.shift());
    }
    if (SMOKE) runSmoke().catch((error) => { console.error('[smoke]', error); app.exit(1); });
    app.on('activate', () => {
      if (BrowserWindow.getAllWindows().length === 0) createLauncherWindow();
    });
  });

  app.on('before-quit', () => {
    void localBridge?.stop();
  });

  app.on('window-all-closed', () => {
    if (process.platform !== 'darwin') app.quit();
  });
}
