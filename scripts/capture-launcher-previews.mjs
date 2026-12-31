#!/usr/bin/env node
// Headless capture of the launcher renderer for the website screenshots.
// Starts a tiny static server + headless Chrome (no visible window), stubs the
// preload bridge, and writes the five public/launcher-*.png images.
import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const RENDERER = path.join(ROOT, 'launcher', 'renderer');
const OUT = process.env.REWYND_PREVIEW_DIR || path.join(ROOT, 'public');
const CHROME = process.env.CHROME_PATH || '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome';

const MIME = {
  '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json',
  '.webp': 'image/webp', '.png': 'image/png', '.jpg': 'image/jpeg', '.jpeg': 'image/jpeg', '.svg': 'image/svg+xml',
  '.woff2': 'font/woff2', '.woff': 'font/woff', '.ttf': 'font/ttf',
};

const server = http.createServer((req, res) => {
  let p = decodeURIComponent(new URL(req.url, 'http://x').pathname);
  if (p === '/') p = '/index.html';
  const file = path.resolve(RENDERER, `.${p}`);
  if (!file.startsWith(RENDERER) || !fs.existsSync(file) || fs.statSync(file).isDirectory()) {
    res.writeHead(404); res.end('not found'); return;
  }
  res.writeHead(200, { 'content-type': MIME[path.extname(file)] || 'application/octet-stream' });
  fs.createReadStream(file).pipe(res);
});
await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
const port = server.address().port;

const profile = {
  debugPort: 9240 + Math.floor(Math.random() * 200),
};
const chrome = spawn(CHROME, [
  '--headless=new', `--remote-debugging-port=${profile.debugPort}`,
  `--user-data-dir=${path.join(process.env.TMPDIR || '/tmp', `rewynd-preview-chrome-${process.pid}`)}`,
  '--no-first-run', '--no-default-browser-check', '--hide-scrollbars',
  '--disable-background-networking', '--disable-component-update', '--force-color-profile=srgb',
  '--window-size=1300,840', 'about:blank',
], { stdio: 'ignore' });

const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
let debugTarget = null;
for (let i = 0; i < 80; i += 1) {
  try {
    const version = await fetch(`http://127.0.0.1:${profile.debugPort}/json/version`).then((r) => r.json());
    debugTarget = version.webSocketDebuggerUrl;
    break;
  } catch { await sleep(100); }
}
if (!debugTarget) throw new Error('Headless Chrome did not start');

const stub = `
window.rewynd = {
  info: async () => ({version:'1.1.0',platform:'darwin',arch:'arm64',engineVersion:'1.1.0'}),
  getState: async () => ({callsign:'Drifter-01',era:14,outfitEra:14,sound:true,focusOnBlur:true,graphicsPreset:'smooth'}),
  setState: async (p) => p,
  getProfile: async () => ({callsign:'Drifter-01',drops:128,wins:7,kills:342,points:1820}),
  isGameOpen: async () => false,
  play: async () => ({ok:true,focused:true}),
  engineStatus: async () => ({platform:'darwin',arch:'arm64',supported:true,installed:true,ready:true,installing:false,verifying:false,running:false,version:'1.1.0',versionStatus:'current',expectedVersion:'1.1.0',appPath:'',appExists:true,dataDir:'',freeGb:120,freeBytes:128849018880,downloadBytes:337712147,installedBytes:2064758695,scriptAvailable:true,seasons:[{eraId:14,changelist:14786821,name:'Chapter 2 Season 4',installed:true,selected:true}],integrity:{state:'signed',signed:true,fileCount:4487,message:'Signed file list verified. 4,487 files can be checked on demand.'},verification:{ok:true,state:'verified',checkedFiles:4487,totalFiles:4487}}),
  getGraphicsPresets: async () => ({preset:'smooth',presets:[{id:'smooth',label:'Smooth Mac',detail:'Balanced for Apple silicon',recommended:true},{id:'quality',label:'Performance',detail:'Higher visual detail'}]}),
  setGraphicsPreset: async (preset) => ({preset}),
  getHostEvents: async () => ({ok:true,data:{build:14786821,eventsOn:true,events:[{id:'galactusEvent1460',kind:'Live event · 14.60',name:'The Devourer of Worlds',about:'Galactus arrives. Schedule the real Season 4 finale included with this exact build.',mode:'dates',modes:['dates','custom','off'],now:true,live:false}],ltms:{list:[{id:'galactusEvent',name:'The Devourer of Worlds',description:'The event playlist follows the live event schedule.',enabled:false,canSet:false,eventOnly:true}]}}}),
  setHostEvent: async () => ({ok:true,data:{eventsOn:true,events:[],ltms:{list:[]}}}),
  getLibraryStatus: async () => ({id:'chapter2-season4',installed:true,job:{active:false},cache:{chunkObjects:412,fileObjects:182,logicalBytes:18000000000,allocatedBytes:17200000000}}),
  planLibrary: async () => ({ok:true}), installLibrary: async () => ({ok:true}), cancelLibrary: async () => ({ok:true}),
  cleanupLibrary: async () => ({ok:true}), clearLibraryCache: async () => ({ok:true}), revealLibrary: async () => ({ok:true}),
  onLibraryStatus: () => () => {}, onLibraryProgress: () => () => {}, onLibraryDone: () => () => {},
  getCosmetics: async () => fetch('./cosmetics.json').then((r) => r.json()),
  refreshCosmetics: async () => ({...await fetch('./cosmetics.json').then((r) => r.json()), source:'bundled'}),
  installEngine: async () => ({ok:true}), verifyEngine: async () => ({ok:true,state:'verified'}), cancelEngineWork: async () => ({ok:true}), launchEngine: async () => ({ok:true}), revealEngine: async () => ({ok:true}),
  openExternal: async () => true, minimize: async()=>{}, toggleMaximize: async()=>{}, close: async()=>{},
  onStateChanged: () => () => {}, onProfile: () => () => {}, onCosmeticsUpdated: () => () => {}, onGameClosed: () => () => {},
  onEngineStatus: () => () => {}, onEngineLog: () => () => {}, onEngineProgress: () => () => {}, onEngineDone: () => () => {},
};
`;

const target = await (await fetch(
  `http://127.0.0.1:${profile.debugPort}/json/new?${encodeURIComponent(`http://127.0.0.1:${port}/index.html`)}`,
  { method: 'PUT' },
)).json();
const ws = new WebSocket(target.webSocketDebuggerUrl);
await new Promise((resolve) => ws.addEventListener('open', resolve, { once: true }));
let nextId = 1;
const pending = new Map();
ws.addEventListener('message', (event) => {
  const msg = JSON.parse(event.data);
  if (!msg.id || !pending.has(msg.id)) return;
  const { resolve, reject } = pending.get(msg.id);
  pending.delete(msg.id);
  if (msg.error) reject(new Error(JSON.stringify(msg.error))); else resolve(msg.result);
});
const send = (method, params = {}) => new Promise((resolve, reject) => {
  const id = nextId++;
  pending.set(id, { resolve, reject });
  ws.send(JSON.stringify({ id, method, params }));
});

await send('Page.enable');
await send('Runtime.enable');
await send('Emulation.setDeviceMetricsOverride', { width: 1300, height: 840, deviceScaleFactor: 2, mobile: false });
await send('Page.addScriptToEvaluateOnNewDocument', { source: stub });

const targets = [
  ['home', 'launcher-preview.png'],
  ['events', 'launcher-events.png'],
  ['locker', 'launcher-locker.png'],
  ['settings', 'launcher-engine.png'],
];
await send('Page.navigate', { url: `http://127.0.0.1:${port}/index.html` });
await sleep(2600);
const evalJs = async (expression) => (await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true })).result.value;

for (const [tab, filename] of targets) {
  await evalJs(`document.querySelector('.nav-button[data-tab="${tab}"]').click(); true;`);
  await sleep(tab === 'locker' ? 1100 : 650);
  await evalJs(`Promise.all(Array.from(document.images).map((img) => img.complete ? 0 : new Promise((r) => { img.onload = r; img.onerror = r; }))).then(() => true)`);
  await sleep(250);
  const shot = await send('Page.captureScreenshot', { format: 'png', captureBeyondViewport: false });
  const file = path.join(OUT, filename);
  fs.writeFileSync(file, Buffer.from(shot.data, 'base64'));
  console.log(`captured ${filename}`);
}

ws.close();
chrome.kill();
server.close();
