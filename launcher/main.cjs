const { app, BrowserWindow, Menu, dialog, ipcMain, shell } = require('electron');
const path = require('node:path');
const fs = require('node:fs');
const { spawn, spawnSync } = require('node:child_process');
const { pathToFileURL } = require('node:url');
const { PRESETS: GRAPHICS_PRESETS, normalizePreset, applyGraphicsPreset, engineConfigPaths } = require('./engine/graphics.cjs');
const { inspectPackage, verifyPackage, compareVersions } = require('./engine/package-integrity.cjs');
const { EngineLaunchCoordinator, startEngineProcess } = require('./engine/launch-process.cjs');
const LOCAL_BRIDGE_DIR = app.isPackaged ? path.join(process.resourcesPath, 'local-bridge') : path.join(__dirname, '..', 'local-bridge');
const { LocalBridge, parseProtocolRequest, readSeasonLibrary, browserProtocolUrl } = require(path.join(LOCAL_BRIDGE_DIR, 'index.cjs'));
const { buildEraId, selectSeasonBuild } = require('./engine/seasons.cjs');
const {
  parseChannelManifest,
  fetchBuildManifest,
  planInstall,
  installBuild,
  getCacheStats,
  cleanupCache,
  defaultCacheDir,
} = require('./engine/retrac-engine.cjs');

const ENGINE_VERSION = '1.1.0';
const ENGINE_DOWNLOAD_BYTES = 337427857;
const ENGINE_INSTALLED_BYTES = 2064664988;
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
    ['eras', 'launcher-eras.png'],
    ['locker', 'launcher-locker.png'],
    ['engine', 'launcher-engine.png'],
    ['downloads', 'launcher-downloads.png'],
  ];
  await wait(2000);
  for (const [tab, file] of targets) {
    await win.webContents.executeJavaScript(`document.querySelector('.nav-item[data-tab="${tab}"]').click(); true;`, true);
    await win.webContents.executeJavaScript('new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(resolve)))', true);
    win.webContents.invalidate();
    await wait(750);
    const image = await win.webContents.capturePage();
    fs.writeFileSync(path.join(outDir, file), image.toPNG());
  }
}

function isGameWindowAlive() {
  return getEngineStatus().running;
}

async function readGameProfile() {
  // The real Engine owns its career data; the launcher does not mirror it.
  return null;
}

function engineSettingsPath(paths = enginePaths()) {
  return process.platform === 'win32'
    ? path.join(paths.local, 'RewyndHQ', 'Launcher', 'settings.json')
    : engineConfigPaths(paths.home).launcherSettings;
}

async function selectEngineSeason(eraId) {
  const paths = enginePaths();
  const status = getEngineStatus();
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
  if (selection.ok) broadcast('engine:status', getEngineStatus());
  return selection;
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

function getEngineStatus() {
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
  const settingsPath = process.platform === 'win32'
    ? path.join(paths.local, 'RewyndHQ', 'Launcher', 'settings.json')
    : engineConfigPaths(paths.home).launcherSettings;
  const library = readSeasonLibrary({ settingsPath, platform: process.platform, prefixDir: path.join(dir, 'prefix') });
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
    installMethod: process.platform === 'darwin' ? 'one-click' : process.platform === 'win32' ? 'guided' : 'unavailable',
    integrity,
    verification: engineLastVerification,
    seasons: library.seasons.map((season) => ({ ...season, eraId: buildEraId(season) })),
    selectedSeason: library.selectedSeason,
    offlineReady: installed && integrity.signed && library.offlineReady,
    graphicsPreset: normalizePreset(state.graphicsPreset),
  };
}

async function verifyEngine({ action = 'verify', notify = true } = {}) {
  const status = getEngineStatus();
  if (!status.installed) return { ok: false, state: 'not-installed', message: 'Install Rewynd Engine before verifying it.' };
  if (engineInstalling || engineVerifying) return { ok: false, state: 'busy', message: 'Finish or stop the current Engine task first.' };
  engineVerifying = true;
  engineVerificationController = new AbortController();
  engineLastVerification = null;
  broadcast('engine:log', { line: `Checking ${status.integrity.fileCount.toLocaleString('en-US')} signed Engine files…`, tone: 'info' });
  broadcast('engine:status', getEngineStatus());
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
    broadcast('engine:status', getEngineStatus());
  }
}

function installEngine() {
  if (process.platform !== 'darwin') {
    shell.openExternal('https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-Engine-1.1.0.zip');
    return { ok: true, openedDownload: true };
  }
  if (engineInstalling || engineVerifying) return { ok: true, already: true };
  const before = getEngineStatus();
  if (before.running) return { ok: false, error: 'Close Rewynd Engine before installing or repairing it.' };
  if (before.versionStatus === 'newer') {
    return { ok: false, error: `This Mac already has Rewynd Engine ${before.version}. The ${ENGINE_VERSION} package will not replace a newer install.` };
  }
  const script = engineScriptPath();
  if (!fs.existsSync(script)) return { ok: false, error: 'The Mac engine installer is missing from this build.' };
  engineInstalling = true;
  engineCancelRequested = false;
  engineLastVerification = null;
  broadcast('engine:status', getEngineStatus());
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
  engineChild.on('error', (error) => {
    engineInstalling = false;
    engineChild = null;
    broadcast('engine:log', { line: String(error.message || error), tone: 'err' });
    broadcast('engine:status', getEngineStatus());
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
    const status = getEngineStatus();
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

async function launchEngine() {
  const status = getEngineStatus();
  if (!status.supported) return { ok: false, error: 'Local Engine launch is supported on macOS and Windows.' };
  if (status.installing || status.verifying) return { ok: false, error: 'Finish or stop the current Engine task before playing.' };
  if (!status.installed) return { ok: false, error: 'Install Rewynd Engine first.' };
  if (!status.integrity.signed) return { ok: false, code: 'engine-repair-required', error: 'The Engine file list is missing or changed. Verify and repair the Engine before playing.' };
  if (status.versionStatus === 'older') return { ok: false, code: 'engine-update-required', error: `Engine ${status.version} needs the ${ENGINE_VERSION} update before playing.` };
  if (status.verification && !status.verification.ok && ['repair-needed', 'invalid-manifest', 'error'].includes(status.verification.state)) {
    return { ok: false, code: 'engine-repair-required', error: 'Engine verification found damaged files. Repair the Engine before playing.' };
  }
  if (process.platform === 'darwin') {
    try {
      const result = applyGraphicsPreset({ homeDir: enginePaths().home, preset: state.graphicsPreset });
      state.graphicsPreset = result.preset;
      saveState();
      broadcast('engine:log', { line: `✓ ${GRAPHICS_PRESETS[result.preset].label} graphics profile applied.`, tone: 'ok' });
    } catch (error) {
      broadcast('engine:log', { line: `Graphics profile could not be written: ${error.message || error}`, tone: 'err' });
    }
    return startEngineProcess({
      command: 'open',
      args: [status.appPath],
      options: { detached: true, stdio: 'ignore' },
    });
  }
  return startEngineProcess({
    command: status.executablePath,
    args: [],
    options: {
      cwd: path.dirname(status.executablePath),
      detached: true,
      stdio: 'ignore',
    },
  });
}

function revealEngine() {
  const status = getEngineStatus();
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

const LIBRARY_ID = 'chapter2-season4';
const LIBRARY_LABEL = 'Chapter 2 · Season 4';
const CHANNEL_URL = process.env.REWYND_BUILD_CHANNEL_URL || 'https://launcher-service-prod.retr.ac/manifest/v2';
let libraryPrepared = null;
let libraryJob = null;
let libraryController = null;
let libraryLastResult = null;

function libraryPaths() {
  const engine = enginePaths();
  const { home } = engine;
  const isWindows = process.platform === 'win32';
  const prefix = isWindows ? '' : path.join(engine.dir, 'prefix', 'drive_c');
  const outputDir = isWindows
    ? path.join(engine.local, 'RewyndFN', 'Builds', 'Chapter 2 Season 4')
    : path.join(prefix, 'users', path.basename(home), 'AppData', 'Local', 'RewyndFN', 'Builds', 'Chapter 2 Season 4');
  return {
    home,
    prefix,
    outputDir,
    cacheDir: defaultCacheDir(),
    marker: path.join(outputDir, '.rewynd-build.json'),
    launcherSettings: engineSettingsPath(engine),
  };
}

function libraryJobState() {
  if (!libraryJob) return { active: false, stage: 'idle', lastResult: libraryLastResult };
  const { promise, controller, ...summary } = libraryJob;
  return { active: true, ...summary };
}

async function prepareLibrary(signal) {
  const response = await fetch(CHANNEL_URL, {
    headers: { accept: 'application/json', 'user-agent': 'Rewynd/1.1' },
    signal: signal || AbortSignal.timeout(45_000),
  });
  if (!response.ok) throw new Error(`Season channel returned ${response.status}`);
  const raw = await response.text();
  if (raw.length > 256_000) throw new Error('Season channel response is unexpectedly large');
  const channel = parseChannelManifest(raw);
  const { manifest } = await fetchBuildManifest({ reference: channel, signal });
  const paths = libraryPaths();
  const plan = await planInstall({ manifest, outputDir: paths.outputDir, cacheDir: paths.cacheDir, signal });
  libraryPrepared = { channel, manifest, plan, paths, preparedAt: Date.now() };
  return libraryPrepared;
}

function libraryPlanSummary(plan) {
  return {
    verifiedFiles: plan.verifiedFiles.length,
    pendingFiles: plan.pendingFiles.length,
    neededChunks: plan.neededChunks.size,
    downloadBytes: plan.downloadSize,
    installBytes: plan.installSize,
    cachedChunkBytes: plan.cachedChunkBytes,
    missingChunkBytes: plan.missingChunkBytes,
    cachedFileObjects: plan.cachedFileObjects,
    cachedFileObjectBytes: plan.cachedFileObjectBytes,
  };
}

function toWindowsPath(prefix, target) {
  if (process.platform === 'win32') return path.resolve(target);
  const relative = path.relative(prefix, target);
  if (relative.startsWith('..') || path.isAbsolute(relative)) throw new Error('Build path is outside the Rewynd Windows prefix');
  return `C:\\${relative.split(path.sep).join('\\')}`;
}

function registerLibraryBuild(manifest, paths) {
  let settings = {};
  try { settings = JSON.parse(fs.readFileSync(paths.launcherSettings, 'utf8')); } catch { settings = {}; }
  settings.Builds = Array.isArray(settings.Builds) ? settings.Builds : [];
  const executable = String(manifest.launchExe || 'FortniteGame/Binaries/Win64/FortniteLauncher.exe').replace(/\//g, '\\');
  const windowsOutput = toWindowsPath(paths.prefix, paths.outputDir);
  const changelist = Number(/CL-(\d+)/i.exec(manifest.buildVersion || '')?.[1] || 0);
  const clientArguments = `-epicapp=Fortnite -epicenv=Prod -epicportal -SkipPatchCheck${manifest.launchCommand ? ` ${String(manifest.launchCommand).trim()}` : ''}`;
  const record = {
    Name: `${LIBRARY_LABEL}${changelist ? ` (CL-${changelist})` : ''}`,
    Path: windowsOutput,
    Changelist: changelist,
    EraId: 14,
    Executable: executable,
    ClientArguments: clientArguments,
    ServerArguments: '-epicapp=Fortnite -epicenv=Prod -epicportal -SkipPatchCheck -nullrhi -nosplash -nosound -McpRegion=NA',
    UseHttpProxy: true,
    ClientDlls: ['Redirect', 'Client'],
    ServerDlls: ['Redirect', 'Server'],
    ReTiltedDefaultsAdded: false,
    ExtraServers: 0,
    ExecutablePath: `${windowsOutput}\\${executable}`,
  };
  const existing = settings.Builds.findIndex((build) => build.Path === windowsOutput || build.Changelist === record.Changelist);
  if (existing >= 0) settings.Builds[existing] = { ...settings.Builds[existing], ...record };
  else settings.Builds.push(record);
  fs.mkdirSync(path.dirname(paths.launcherSettings), { recursive: true });
  const temporary = `${paths.launcherSettings}.${process.pid}.tmp`;
  fs.writeFileSync(temporary, `${JSON.stringify(settings, null, 2)}\n`, 'utf8');
  fs.renameSync(temporary, paths.launcherSettings);
  return record;
}

async function libraryStatus() {
  const paths = libraryPaths();
  let installed = false;
  let build = null;
  try {
    build = JSON.parse(fs.readFileSync(paths.marker, 'utf8'));
    installed = build.id === LIBRARY_ID && fs.existsSync(path.join(paths.outputDir, build.launchExe));
  } catch { /* not installed */ }
  const cache = await getCacheStats({ cacheDir: paths.cacheDir });
  return {
    id: LIBRARY_ID,
    label: LIBRARY_LABEL,
    installed,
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
ipcMain.handle('library:status', () => libraryStatus());
ipcMain.handle('library:plan', async () => {
  const prepared = await prepareLibrary();
  return {
    id: LIBRARY_ID,
    label: LIBRARY_LABEL,
    buildVersion: prepared.manifest.buildVersion,
    plan: libraryPlanSummary(prepared.plan),
  };
});
ipcMain.handle('library:install', () => {
  if (libraryJob) return { ok: true, already: true };
  libraryController = new AbortController();
  libraryLastResult = null;
  libraryJob = {
    id: LIBRARY_ID,
    stage: 'preparing',
    completedBytes: 0,
    totalBytes: 0,
    networkBytes: 0,
    controller: libraryController,
  };
  broadcast('library:status', libraryJobState());
  libraryJob.promise = (async () => {
    let lastProgress = 0;
    try {
      const prepared = libraryPrepared || await prepareLibrary(libraryController.signal);
      libraryJob.stage = 'downloading';
      libraryJob.totalBytes = prepared.plan.downloadSize;
      broadcast('library:status', libraryJobState());
      const result = await installBuild({
        manifest: prepared.manifest,
        mirrors: prepared.channel.mirrors,
        outputDir: prepared.paths.outputDir,
        cacheDir: prepared.paths.cacheDir,
        materialize: 'auto',
        concurrency: 4,
        signal: libraryController.signal,
        onProgress(event) {
          const now = Date.now();
          if (now - lastProgress < 250 && event.type !== 'install-complete') return;
          lastProgress = now;
          if (!libraryJob) return;
          libraryJob.completedBytes = event.completedBytes ?? libraryJob.completedBytes;
          libraryJob.networkBytes = event.networkBytes ?? libraryJob.networkBytes;
          libraryJob.completedChunks = event.completedChunks ?? libraryJob.completedChunks;
          libraryJob.totalChunks = event.totalChunks ?? libraryJob.totalChunks;
          libraryJob.totalBytes = event.totalBytes ?? libraryJob.totalBytes;
          libraryJob.currentFile = event.filename || libraryJob.currentFile;
          broadcast('library:progress', { id: LIBRARY_ID, ...libraryJobState(), event: event.type });
        },
      });
      libraryJob.stage = 'finalizing';
      broadcast('library:status', libraryJobState());
      const registered = registerLibraryBuild(prepared.manifest, prepared.paths);
      const build = {
        id: LIBRARY_ID,
        label: LIBRARY_LABEL,
        buildVersion: prepared.manifest.buildVersion,
        launchExe: prepared.manifest.launchExe,
        installedAt: new Date().toISOString(),
        materializedMethods: result.materializedMethods,
      };
      fs.writeFileSync(prepared.paths.marker, `${JSON.stringify(build, null, 2)}\n`, 'utf8');
      libraryLastResult = {
        ok: true,
        label: LIBRARY_LABEL,
        registeredName: registered.Name,
        networkBytes: result.networkBytes,
        materializedSharedBytes: result.materializedSharedBytes,
        materializedCopiedBytes: result.materializedCopiedBytes,
        materializedMethods: result.materializedMethods,
      };
      broadcast('library:done', libraryLastResult);
    } catch (error) {
      libraryLastResult = {
        ok: false,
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
});
ipcMain.handle('library:cancel', () => {
  if (!libraryController) return { ok: false, error: 'No active season download.' };
  libraryController.abort();
  return { ok: true };
});
ipcMain.handle('library:cleanup', async () => {
  if (libraryJob) throw new Error('Finish or cancel the active download before cleanup.');
  return cleanupCache({ cacheDir: libraryPaths().cacheDir, olderThanMs: 24 * 60 * 60 * 1000 });
});
ipcMain.handle('library:clear-cache', async () => {
  if (libraryJob) throw new Error('Finish or cancel the active download before clearing the cache.');
  const paths = libraryPaths();
  await fs.promises.rm(paths.cacheDir, { recursive: true, force: true });
  return { ok: true, cacheDir: paths.cacheDir };
});
ipcMain.handle('library:reveal', () => {
  const paths = libraryPaths();
  if (fs.existsSync(paths.outputDir)) shell.showItemInFolder(paths.outputDir);
  return { ok: fs.existsSync(paths.outputDir) };
});
ipcMain.handle('cosmetics:get', () => getCosmetics());
ipcMain.handle('cosmetics:refresh', () => refreshCosmetics());

ipcMain.handle('state:get', () => state);
ipcMain.handle('state:set', (_event, patch) => {
  if (patch && typeof patch === 'object') {
    state = { ...state, ...patch };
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
    nav: document.querySelectorAll('.nav-item').length,
    heroTitle: document.querySelector('#home-hero-title')?.textContent || '',
    lockerCards: document.querySelectorAll('.locker-card').length,
    eraRows: document.querySelectorAll('.era-row').length,
    battleworldTile: document.querySelector('[data-battleworld]')?.textContent.includes('Battleworld') || false,
    battleworldUrl: new URL('?experience=battleworld', 'https://adiwaddy.github.io/rewynd-archive/').href,
    activeTab: document.querySelector('.tab-panel.active')?.id || '',
  })`, true);
  const lockerReport = await launcherWin.webContents.executeJavaScript(`(async () => {
    document.querySelector('.nav-item[data-tab="locker"]').click();
    const input = document.querySelector('#locker-search-input');
    input.value = 'Solid Snake';
    input.dispatchEvent(new Event('input', { bubbles: true }));
    const count = document.querySelector('#locker-count').textContent;
    const first = document.querySelector('[data-cosmetic]');
    if (!first) return { ok: false, count };
    first.click();
    const detailName = document.querySelector('#cosmetic-detail-name').textContent;
    const modalOpen = document.querySelector('#cosmetic-modal').classList.contains('open');
    document.querySelector('#cosmetic-equip').click();
    const equipped = await window.rewynd.getState();
    document.querySelector('.nav-item[data-tab="home"]').click();
    return {
      ok: modalOpen && detailName === 'Solid Snake' && equipped.outfitName === 'Solid Snake',
      count,
      detailName,
      equipped: equipped.outfitName,
      hasRender: Boolean(document.querySelector('#user-avatar.custom-cosmetic')),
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
  const bridgeReport = await checkLocalBridgeSmoke();
  await localBridge?.stop();
  const result = { ok: lockerReport.ok && engineReport.ok && bridgeReport.ok && ui.hasApi && ui.battleworldTile && ui.battleworldUrl === 'https://adiwaddy.github.io/rewynd-archive/?experience=battleworld', ui, locker: lockerReport, engine: engineReport, bridge: bridgeReport };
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
