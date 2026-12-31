const { app, BrowserWindow, Menu, ipcMain, shell } = require('electron');
const path = require('node:path');
const fs = require('node:fs');
const { spawn, spawnSync } = require('node:child_process');
const { PRESETS: GRAPHICS_PRESETS, normalizePreset, applyGraphicsPreset } = require('./engine/graphics.cjs');
const { EngineLaunchCoordinator, startEngineProcess } = require('./engine/launch-process.cjs');

const ENGINE_VERSION = '1.1.0';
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
const engineLaunch = new EngineLaunchCoordinator();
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

async function openGame(eraId) {
  const era = Number.isInteger(eraId) ? eraId : state.era ?? 14;
  return engineLaunch.run(era, async () => {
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

function engineScriptPath() {
  const direct = path.join(__dirname, 'engine', 'install-mac.sh');
  if (fs.existsSync(direct)) return direct;
  const unpacked = direct.replace('app.asar', 'app.asar.unpacked');
  return unpacked;
}

function enginePaths() {
  const home = app.getPath('home');
  const dir = path.join(home, 'Library', 'Application Support', 'Rewynd', 'Engine');
  const engineApp = path.join(home, 'Applications', 'Rewynd Engine.app');
  return { home, dir, engineApp };
}

function getEngineStatus() {
  const { dir, engineApp } = enginePaths();
  const versionFile = path.join(dir, 'version');
  let version = null;
  try { version = fs.readFileSync(versionFile, 'utf8').trim() || null; } catch { /* not installed */ }
  let installed = false;
  try { installed = Boolean(version) && fs.existsSync(engineApp) && fs.existsSync(path.join(dir, 'run.sh')); } catch { installed = false; }
  let running = false;
  try { running = spawnSync('pgrep', ['-f', 'RewyndEngine.exe'], { stdio: 'ignore' }).status === 0; } catch { running = false; }
  let freeGb = null;
  try {
    const out = spawnSync('df', ['-g', app.getPath('home')], { encoding: 'utf8' });
    const parts = (out.stdout || '').trim().split(/\s+/);
    if (parts.length >= 4) freeGb = Number(parts[3]);
  } catch { /* ignore */ }
  return {
    platform: process.platform,
    arch: process.arch,
    supported: process.platform === 'darwin',
    installed,
    installing: engineInstalling,
    running,
    version,
    expectedVersion: ENGINE_VERSION,
    appPath: engineApp,
    appExists: fs.existsSync(engineApp),
    dataDir: dir,
    freeGb,
    scriptAvailable: fs.existsSync(engineScriptPath()),
    downloadUrl: `https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-Engine-${ENGINE_VERSION}.zip`,
  };
}

function installEngine() {
  if (process.platform !== 'darwin') {
    shell.openExternal('https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-Engine-1.1.0.zip');
    return { ok: true, openedDownload: true };
  }
  if (engineInstalling) return { ok: true, already: true };
  const script = engineScriptPath();
  if (!fs.existsSync(script)) return { ok: false, error: 'The Mac engine installer is missing from this build.' };
  engineInstalling = true;
  broadcast('engine:status', getEngineStatus());
  broadcast('engine:log', { line: '$ Installing Rewynd Engine on this Mac…', tone: 'info' });
  engineChild = spawn('/bin/bash', [script], {
    env: {
      ...process.env,
      REWYND_AUTO_YES: '1',
      REWYND_PROGRESS: '0',
      REWYND_ENGINE_URL: process.env.REWYND_ENGINE_URL || `https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-Engine-${ENGINE_VERSION}.zip`,
    },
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
  engineChild.on('close', (code) => {
    engineInstalling = false;
    engineChild = null;
    const status = getEngineStatus();
    broadcast('engine:log', {
      line: code === 0 ? `✓ Rewynd Engine ${ENGINE_VERSION} is ready.` : `Installer exited with code ${code}.`,
      tone: code === 0 ? 'ok' : 'err',
    });
    broadcast('engine:status', status);
    broadcast('engine:done', { ok: code === 0 && status.installed, code: code || 0 });
  });
  return { ok: true, started: true };
}

async function launchEngine() {
  const status = getEngineStatus();
  if (process.platform === 'darwin') {
    if (!status.installed) return { ok: false, error: 'Install Rewynd Engine first.' };
    try {
      const result = applyGraphicsPreset({ homeDir: status.home, preset: state.graphicsPreset });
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
  return { ok: false, error: 'Rewynd Engine is available for Mac from this launcher. On Windows, download it from the release page.' };
}

function revealEngine() {
  const status = getEngineStatus();
  if (process.platform === 'darwin') {
    const target = fs.existsSync(status.appPath) ? status.appPath : status.dataDir;
    if (fs.existsSync(target)) shell.showItemInFolder(target);
    else shell.openExternal('https://github.com/adiwaddy/rewynd-archive/releases/tag/v1.1.0');
    return { ok: true };
  }
  return { ok: false };
}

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
ipcMain.handle('engine:launch', () => launchEngine());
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
    return {
      ok: status.supported && Array.isArray(presets.presets) && presets.presets.length === 3,
      installed: status.installed,
      running: status.running,
      graphicsPresets: presets.presets.map((preset) => preset.id),
    };
  })()`, true);
  const result = { ok: lockerReport.ok && engineReport.ok && ui.hasApi, ui, locker: lockerReport, engine: engineReport };
  console.log('[smoke] result', JSON.stringify(result));
  app.exit(result.ok ? 0 : 2);
}

/* ------------------------------------------------------------------ */
/*  Lifecycle                                                          */
/* ------------------------------------------------------------------ */

const gotLock = app.requestSingleInstanceLock();
if (!gotLock) {
  app.quit();
} else {
  app.on('second-instance', () => {
    if (launcherWin) {
      if (launcherWin.isMinimized()) launcherWin.restore();
      launcherWin.show();
      launcherWin.focus();
    }
  });

  app.whenReady().then(async () => {
    loadState();
    installAppMenu();
    createLauncherWindow();
    if (SMOKE) runSmoke().catch((error) => { console.error('[smoke]', error); app.exit(1); });
    app.on('activate', () => {
      if (BrowserWindow.getAllWindows().length === 0) createLauncherWindow();
    });
  });

  app.on('window-all-closed', () => {
    if (process.platform !== 'darwin') app.quit();
  });
}
