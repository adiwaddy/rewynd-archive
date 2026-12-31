const { app, BrowserWindow, Menu, ipcMain, shell } = require('electron');
const path = require('node:path');
const fs = require('node:fs');
const http = require('node:http');
const { spawn, spawnSync } = require('node:child_process');
const { PRESETS: GRAPHICS_PRESETS, normalizePreset, applyGraphicsPreset } = require('./engine/graphics.cjs');

const GAME_PORT = 41731;
const ENGINE_VERSION = '1.1.0';
const PREVIEW = process.argv.includes('--preview');
const SMOKE = process.argv.includes('--smoke');
const MIME = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.mjs': 'text/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.webmanifest': 'application/manifest+json; charset=utf-8',
  '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg',
  '.png': 'image/png',
  '.webp': 'image/webp',
  '.svg': 'image/svg+xml',
  '.ico': 'image/x-icon',
  '.woff2': 'font/woff2',
  '.woff': 'font/woff',
  '.ttf': 'font/ttf',
  '.txt': 'text/plain; charset=utf-8',
};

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
let gameWin = null;
let gamePort = GAME_PORT;
let gameServer = null;
let statePath = '';
let state = { ...DEFAULT_STATE };

/* ------------------------------------------------------------------ */
/*  Tiny local vault server for the bundled arena                      */
/* ------------------------------------------------------------------ */

function startGameServer() {
  const root = path.join(__dirname, 'game');
  const server = http.createServer((req, res) => {
    let pathname = '/index.html';
    try {
      pathname = decodeURIComponent(new URL(req.url, 'http://127.0.0.1').pathname);
    } catch {
      /* keep default */
    }
    if (pathname === '/' || pathname === '') pathname = '/index.html';
    const resolved = path.normalize(path.join(root, pathname));
    if (!resolved.startsWith(root)) {
      res.writeHead(403);
      res.end('Forbidden');
      return;
    }
    fs.readFile(resolved, (error, data) => {
      if (!error) {
        res.writeHead(200, {
          'Content-Type': MIME[path.extname(resolved).toLowerCase()] || 'application/octet-stream',
          'Cache-Control': 'no-cache',
        });
        res.end(data);
        return;
      }
      // Single-page fallback.
      fs.readFile(path.join(root, 'index.html'), (fallbackError, html) => {
        if (fallbackError) {
          res.writeHead(404);
          res.end('Not found');
          return;
        }
        res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8', 'Cache-Control': 'no-cache' });
        res.end(html);
      });
    });
  });

  gameServer = server;
  return new Promise((resolve) => {
    const listen = (port, isFallback) => {
      server.once('error', (error) => {
        if (!isFallback && error.code === 'EADDRINUSE') {
          listen(0, true);
        } else {
          resolve(null);
        }
      });
      server.listen(port, '127.0.0.1', () => resolve(server.address().port));
    };
    listen(GAME_PORT, false);
  });
}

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
  return Boolean(gameWin && !gameWin.isDestroyed());
}

async function readGameProfile() {
  if (!isGameWindowAlive()) return null;
  try {
    const raw = await gameWin.webContents.executeJavaScript("window.localStorage.getItem('rewynd.profile.v2')", true);
    if (!raw) return null;
    return JSON.parse(raw);
  } catch {
    return null;
  }
}

async function openGame(eraId) {
  if (isGameWindowAlive()) {
    gameWin.focus();
    return { ok: true, focused: true };
  }
  if (!gamePort) return { ok: false, error: 'Local vault is unavailable.' };

  const era = Number.isInteger(eraId) ? eraId : state.era ?? 14;
  if (state.era !== era) {
    state.era = era;
    saveState();
    broadcast('state:changed', state);
  }

  gameWin = new BrowserWindow({
    width: 1440,
    height: 900,
    minWidth: 960,
    minHeight: 600,
    show: false,
    backgroundColor: '#070e16',
    title: 'Rewynd Arena',
    icon: path.join(__dirname, 'build', 'icon.png'),
    autoHideMenuBar: true,
    webPreferences: {
      contextIsolation: true,
      nodeIntegration: false,
      backgroundThrottling: false,
    },
  });

  gameWin.once('ready-to-show', () => {
    if (isGameWindowAlive()) gameWin.show();
  });
  gameWin.webContents.setWindowOpenHandler(({ url }) => {
    if (/^https?:\/\//.test(url)) shell.openExternal(url);
    return { action: 'deny' };
  });
  gameWin.webContents.on('before-input-event', (event, input) => {
    if (input.type !== 'keyDown') return;
    if (input.key === 'F11') {
      gameWin.setFullScreen(!gameWin.isFullScreen());
      event.preventDefault();
    }
    if (input.key === 'F12' && input.alt) {
      gameWin.webContents.toggleDevTools();
      event.preventDefault();
    }
  });

  let closing = false;
  gameWin.on('close', (event) => {
    if (closing) return;
    event.preventDefault();
    closing = true;
    const finish = () => {
      if (gameWin && !gameWin.isDestroyed()) gameWin.destroy();
      broadcast('game:closed', null);
    };
    readGameProfile()
      .then((profile) => {
        if (profile) {
          state.profile = profile;
          if (profile.callsign) state.callsign = profile.callsign;
          saveState();
          broadcast('profile:updated', profile);
        }
      })
      .catch(() => undefined)
      .finally(finish);
  });
  gameWin.on('closed', () => {
    gameWin = null;
  });

  const params = new URLSearchParams({
    era: String(era),
    play: '1',
    callsign: state.callsign || 'Drifter-01',
    sound: state.sound === false ? '0' : '1',
    camo: state.focusOnBlur === false ? '0' : '1',
    outfit: String(Number.isInteger(state.outfitEra) ? state.outfitEra : era),
  });
  const url = `http://127.0.0.1:${gamePort}/index.html?${params.toString()}`;
  gameWin.loadURL(url).catch(() => undefined);
  return { ok: true };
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

function launchEngine() {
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
    const child = spawn('open', [status.appPath], { detached: true, stdio: 'ignore' });
    child.unref();
    return { ok: true };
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
  gamePort,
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
ipcMain.handle('game:close', () => {
  if (isGameWindowAlive()) gameWin.close();
  return true;
});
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
/*  Smoke test: opens the arena through the real local vault           */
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
  await launcherWin.webContents.executeJavaScript("document.querySelector('#hero-play').click(); true;", true);
  for (let i = 0; i < 60 && !isGameWindowAlive(); i += 1) await wait(200);
  const result = { ok: isGameWindowAlive() && lockerReport.ok, ui, locker: lockerReport };
  await wait(4200);
  const report = await gameWin.webContents.executeJavaScript(`(() => {
    const shell = document.querySelector('.game-shell');
    const canvas = document.querySelector('.game-shell canvas');
    const minimap = document.querySelector('.minimap-card canvas');
    return {
      title: document.title,
      href: location.href,
      hasShell: Boolean(shell),
      hasCanvas: Boolean(canvas),
      canvasSize: canvas ? [canvas.width, canvas.height] : null,
      hasMinimap: Boolean(minimap),
      bodyClass: document.body.className,
      shellText: shell ? shell.innerText.replace(/\\s+/g, ' ').slice(0, 180) : '',
    };
  })()`, true).catch((error) => ({ error: String(error) }));
  const profile = await readGameProfile();
  const previewDir = process.env.REWYND_PREVIEW_DIR || path.join(__dirname, '..', 'public');
  try {
    const shot = await gameWin.webContents.capturePage();
    fs.writeFileSync(path.join(previewDir, 'game-preview.png'), shot.toPNG());
  } catch (error) {
    report.screenshotError = String(error);
  }
  console.log('[smoke] result', JSON.stringify(result));
  console.log('[smoke] report', JSON.stringify(report));
  console.log('[smoke] profile', JSON.stringify(profile));
  await wait(300);
  app.exit(report.hasShell && report.hasCanvas ? 0 : 2);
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
    gamePort = (await startGameServer()) || 0;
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
