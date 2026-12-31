import { spawn, spawnSync } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { createServer } from 'node:http';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(fileURLToPath(new URL('..', import.meta.url)));
const ownerToken = 'a'.repeat(96);
const lateOwnerToken = 'c'.repeat(96);
const streamToken = 'b'.repeat(48);
const sessionId = '123e4567-e89b-42d3-a456-426614174000';
const lateSessionId = '123e4567-e89b-42d3-a456-426614174010';
const invalidSessionId = '123e4567-e89b-42d3-a456-426614174020';
const invalidOwnerToken = 'd'.repeat(96);
const calls = [];
const streamRequests = [];

function json(response, value, status = 200) {
  const body = JSON.stringify(value);
  response.writeHead(status, { 'Content-Type': 'application/json', 'Content-Length': Buffer.byteLength(body) });
  response.end(body);
}

function session(status, streamUrl = null, id = sessionId) {
  return {
    id,
    status,
    stream_url: streamUrl,
    error: null,
    era: 1,
    mode: 'battle-royale',
    player_name: 'Cloud Acceptance',
    node_id: '123e4567-e89b-42d3-a456-426614174001',
    node_name: 'Acceptance Node',
    node_region: 'local',
    created_at: new Date().toISOString(),
    started_at: null,
    expires_at: new Date(Date.now() + 240000).toISOString(),
  };
}

async function bodyOf(request) {
  const chunks = [];
  for await (const chunk of request) chunks.push(chunk);
  const text = Buffer.concat(chunks).toString('utf8');
  try { return JSON.parse(text || '{}'); } catch { return {}; }
}

const webServer = createServer(async (request, response) => {
  const pathname = new URL(request.url, 'http://127.0.0.1').pathname;
  if (pathname.startsWith('/auth/') || pathname.startsWith('/rest/')) {
    const body = await bodyOf(request);
    calls.push({ pathname, body, headers: request.headers });
    if (pathname === '/auth/v1/signup') {
      return json(response, {
        access_token: 'acceptance-auth-token',
        token_type: 'bearer',
        expires_in: 3600,
        refresh_token: 'acceptance-refresh-token',
        user: {
          id: '123e4567-e89b-42d3-a456-426614174002',
          aud: 'authenticated',
          role: 'authenticated',
        },
      });
    }
    if (pathname === '/rest/v1/rpc/cloud_status') {
      return json(response, { online: 1, freeSlots: 1, activeSessions: 0, nodes: [] });
    }
    if (pathname === '/rest/v1/rpc/cloud_allocate_session') {
      const allocationNumber = calls.filter((call) => call.pathname === pathname).length;
      const late = allocationNumber === 2;
      if (late) await new Promise((done) => setTimeout(done, 400));
      const ids = [sessionId, lateSessionId, invalidSessionId];
      const tokens = [ownerToken, lateOwnerToken, invalidOwnerToken];
      return json(response, {
        ok: true,
        access_token: tokens[allocationNumber - 1],
        session: session('queued', null, ids[allocationNumber - 1]),
        node: { id: sessionId, name: 'Acceptance Node', region: 'local', version: '1.1.0' },
      });
    }
    if (pathname === '/rest/v1/rpc/cloud_session_get') {
      if (body.p_id === invalidSessionId && body.p_access_token === invalidOwnerToken) {
        return json(response, session('live', `http://stream.example.com/#token=${streamToken}`, invalidSessionId));
      }
      if (body.p_id !== sessionId || body.p_access_token !== ownerToken) return json(response, null);
      const gets = calls.filter((call) => call.pathname === pathname && call.body.p_id === sessionId).length;
      const liveUrl = `http://127.0.0.1:${streamServer.address().port}/#token=${streamToken}`;
      return json(response, session(gets === 1 ? 'starting' : 'live', gets === 1 ? null : liveUrl));
    }
    if (pathname === '/rest/v1/rpc/cloud_session_heartbeat') {
      return json(response, body.p_id === sessionId && body.p_access_token === ownerToken);
    }
    if (pathname === '/rest/v1/rpc/cloud_cancel_session') {
      return json(response, body.p_id === sessionId && body.p_access_token === ownerToken);
    }
    return json(response, { message: 'unexpected acceptance route', code: 'PGRST202' }, 404);
  }

  if (request.method !== 'GET' && request.method !== 'HEAD') {
    response.writeHead(405).end();
    return;
  }
  const requested = pathname === '/' ? '/index.html' : pathname;
  const file = resolve(root, 'dist', `.${requested}`);
  if (!file.startsWith(resolve(root, 'dist')) || !existsSync(file)) {
    response.writeHead(404).end('not found');
    return;
  }
  const types = {
    '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json',
    '.png': 'image/png', '.jpg': 'image/jpeg', '.webp': 'image/webp', '.svg': 'image/svg+xml',
    '.woff': 'font/woff', '.woff2': 'font/woff2', '.ttf': 'font/ttf',
  };
  const extension = file.slice(file.lastIndexOf('.'));
  const contents = readFileSync(file);
  response.writeHead(200, { 'Content-Type': types[extension] ?? 'application/octet-stream' });
  response.end(contents);
});

const streamServer = createServer((request, response) => {
  streamRequests.push({ url: request.url, headers: request.headers });
  const html = `<!doctype html><html><body><h1>Selkies acceptance fixture</h1><script>
    window.addEventListener('message', (event) => {
      if (event.data?.type !== 'getStats') return;
      window.parent.postMessage({
        type: 'stats',
        data: {
          clientFps: 59.6,
          encoderName: 'H.264 acceptance encoder',
          isVideoPipelineActive: true,
          isAudioPipelineActive: true,
          video_fullcolor: true
        }
      }, event.origin);
    });
  </script></body></html>`;
  response.writeHead(200, { 'Content-Type': 'text/html', 'Content-Length': Buffer.byteLength(html) });
  response.end(html);
});

function listen(server) {
  return new Promise((resolveListen) => server.listen(0, '127.0.0.1', resolveListen));
}

function chromeExecutable() {
  const configured = process.env.CHROME_PATH || process.env.CHROME;
  const candidates = configured ? [configured] : [];
  if (process.platform === 'darwin') candidates.push('/Applications/Google Chrome.app/Contents/MacOS/Google Chrome');
  if (process.platform === 'win32') {
    candidates.push(
      join(process.env.PROGRAMFILES || 'C:\\Program Files', 'Google', 'Chrome', 'Application', 'chrome.exe'),
      join(process.env['PROGRAMFILES(X86)'] || 'C:\\Program Files (x86)', 'Google', 'Chrome', 'Application', 'chrome.exe'),
      join(process.env.LOCALAPPDATA || '', 'Google', 'Chrome', 'Application', 'chrome.exe'),
    );
  }
  if (process.platform === 'linux') candidates.push('/usr/bin/google-chrome', '/usr/bin/chromium');
  const executable = candidates.find((candidate) => candidate && existsSync(candidate));
  if (!executable) throw new Error('Chrome was not found. Set CHROME_PATH to a real Chrome executable.');
  return executable;
}

class Cdp {
  constructor(url) {
    this.socket = new WebSocket(url);
    this.nextId = 1;
    this.pending = new Map();
    this.exceptions = [];
    this.socket.addEventListener('message', (event) => {
      const message = JSON.parse(event.data);
      if (message.id && this.pending.has(message.id)) {
        const { resolve: done, reject } = this.pending.get(message.id);
        this.pending.delete(message.id);
        if (message.error) reject(new Error(JSON.stringify(message.error)));
        else done(message.result);
        return;
      }
      if (message.method === 'Runtime.exceptionThrown') this.exceptions.push(message.params);
    });
    this.ready = new Promise((done) => this.socket.addEventListener('open', done, { once: true }));
  }

  async call(method, params = {}) {
    await this.ready;
    const id = this.nextId++;
    const result = new Promise((done, reject) => this.pending.set(id, { resolve: done, reject }));
    this.socket.send(JSON.stringify({ id, method, params }));
    return result;
  }

  async evaluate(expression) {
    const result = await this.call('Runtime.evaluate', {
      expression,
      awaitPromise: true,
      returnByValue: true,
      userGesture: true,
    });
    if (result.exceptionDetails) throw new Error(JSON.stringify(result.exceptionDetails));
    return result.result?.value;
  }

  async click(selector) {
    const point = await this.evaluate(`(() => {
      const element = document.querySelector(${JSON.stringify(selector)});
      if (!element) return null;
      const rect = element.getBoundingClientRect();
      return { x: rect.x + rect.width / 2, y: rect.y + rect.height / 2 };
    })()`);
    if (!point) throw new Error(`No clickable element for ${selector}`);
    await this.call('Input.dispatchMouseEvent', { type: 'mousePressed', ...point, button: 'left', clickCount: 1 });
    await this.call('Input.dispatchMouseEvent', { type: 'mouseReleased', ...point, button: 'left', clickCount: 1 });
  }

  close() { this.socket.close(); }
}

async function until(check, timeout = 15000, label = 'browser condition') {
  const deadline = Date.now() + timeout;
  let last;
  while (Date.now() < deadline) {
    try { last = await check(); } catch (error) { last = undefined; }
    if (last) return last;
    await new Promise((done) => setTimeout(done, 100));
  }
  throw new Error(`Timed out waiting for ${label}`);
}

let chrome;
let profile;
let cdp;
let webPort;
try {
  await listen(webServer);
  await listen(streamServer);
  webPort = webServer.address().port;
  const npm = process.platform === 'win32' ? 'npm.cmd' : 'npm';
  const build = spawnSync(npm, ['run', 'build'], {
    cwd: root,
    env: {
      ...process.env,
      VITE_SUPABASE_URL: `http://127.0.0.1:${webPort}`,
      VITE_SUPABASE_PUBLISHABLE_KEY: 'acceptance-browser-key',
    },
    stdio: 'inherit',
  });
  if (build.status !== 0) throw new Error('Production web build failed');

  const target = `http://127.0.0.1:${webPort}/?era=12&callsign=Cloud%20Acceptance`;
  const headed = process.env.CLOUD_CHROME_HEADED === '1';
  profile = mkdtempSync(join(tmpdir(), 'rewynd-cloud-chrome-'));
  const args = [
    ...(headed ? [] : ['--headless=new']),
    '--no-first-run',
    '--no-default-browser-check',
    '--disable-gpu',
    '--disable-dev-shm-usage',
    '--remote-debugging-port=0',
    `--user-data-dir=${profile}`,
    target,
  ];
  if (process.platform === 'win32') args.unshift('--no-sandbox');
  else if (process.getuid?.() === 0) args.unshift('--no-sandbox');
  chrome = spawn(chromeExecutable(), args, { stdio: ['ignore', 'ignore', 'pipe'] });
  const targetInfo = await until(async () => {
    const portFile = join(profile, 'DevToolsActivePort');
    if (!existsSync(portFile)) return null;
    const port = readFileSync(portFile, 'utf8').split(/\r?\n/)[0].trim();
    if (!port) return null;
    const targets = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json();
    const page = targets.find((entry) => entry.type === 'page' && entry.url.startsWith('http://127.0.0.1'));
    if (!page) return null;
    cdp = new Cdp(page.webSocketDebuggerUrl);
    return page;
  }, 20000, 'Chrome DevTools target');
  if (!targetInfo) throw new Error('Chrome page target was not created');
  await cdp.call('Runtime.enable');
  await cdp.call('Page.bringToFront');
  await until(() => cdp.evaluate(`(() => {
    const button = document.querySelector('.local-cloud-choice');
    if (!button) return false;
    button.click();
    return true;
  })()`), 15000, 'CloudPlay fallback button');
  await until(() => cdp.evaluate(`!!document.querySelector('.cloud-stream iframe')`), 15000, 'live cloud iframe');
  await until(() => cdp.evaluate(`document.querySelector('.cloud-diagnostics').textContent.includes('60 FPS rendered')`), 10000, 'cross-origin Selkies stats');
  if (headed) {
    await cdp.click('.cloud-live-actions button');
    await until(() => cdp.evaluate(`document.fullscreenElement === document.querySelector('.cloud-modal')`), 5000, 'CloudPlay fullscreen entry');
    await cdp.click('.cloud-live-actions button');
    await until(() => cdp.evaluate(`document.fullscreenElement === null`), 5000, 'CloudPlay fullscreen exit');
  } else {
    console.log('NOTE: fullscreen API acceptance requires CLOUD_CHROME_HEADED=1; this headless run does not claim it.');
  }

  const allocation = calls.find((call) => call.pathname === '/rest/v1/rpc/cloud_allocate_session');
  if (!allocation) throw new Error('Cloud allocation was not called');
  if (allocation.body.p_era !== 12 || allocation.body.p_mode !== 'battle-royale' || allocation.body.p_player_name !== 'Cloud Acceptance') {
    throw new Error(`Unexpected allocation season/mode/player: ${JSON.stringify(allocation.body)}`);
  }
  if (!/^[0-9a-f]{64}$/.test(allocation.body.p_device_hash || '')) throw new Error('Device hash was not SHA-256');
  if (allocation.headers.authorization !== 'Bearer acceptance-auth-token') throw new Error('Authenticated allocation did not use its anonymous session token');
  const heartbeats = calls.filter((call) => call.pathname === '/rest/v1/rpc/cloud_session_heartbeat');
  if (!heartbeats.length || heartbeats.some((call) => call.body.p_id !== sessionId || call.body.p_access_token !== ownerToken)) {
    throw new Error('Owner-capability heartbeat contract was not exercised');
  }
  if (!streamRequests.length) throw new Error('Selkies iframe did not load');
  for (const request of streamRequests) {
    if (request.url.includes(streamToken) || (request.headers.referer || '').includes(streamToken)) {
      throw new Error('Fragment stream token leaked into an HTTP request or Referer');
    }
  }

  await cdp.evaluate(`Array.from(document.querySelectorAll('.cloud-live-actions button')).find((button) => button.textContent === 'End session').click(); true`);
  await until(() => calls.some((call) => call.pathname === '/rest/v1/rpc/cloud_cancel_session'), 5000, 'session cancellation');
  const cancel = calls.find((call) => call.pathname === '/rest/v1/rpc/cloud_cancel_session');
  if (cancel.body.p_id !== sessionId || cancel.body.p_access_token !== ownerToken) {
    throw new Error('Cancellation did not use the owner capability');
  }
  await until(() => cdp.evaluate(`!document.querySelector('.cloud-overlay')`), 5000, 'cloud modal close');

  await cdp.evaluate(`document.querySelector('.local-cloud-choice').click(); true`);
  await until(() => calls.filter((call) => call.pathname === '/rest/v1/rpc/cloud_allocate_session').length === 2, 5000, 'delayed cloud allocation');
  await cdp.evaluate(`document.querySelector('.cloud-close').click(); true`);
  await until(() => calls.some((call) => call.pathname === '/rest/v1/rpc/cloud_cancel_session' && call.body.p_id === lateSessionId && call.body.p_access_token === lateOwnerToken), 5000, 'late allocation cancellation');

  await cdp.evaluate(`document.querySelector('.local-cloud-choice').click(); true`);
  await until(() => cdp.evaluate(`document.querySelector('.cloud-modal')?.textContent.includes('invalid stream address')`), 5000, 'invalid stream failure');
  if (await cdp.evaluate(`!!document.querySelector('.cloud-stream iframe')`)) throw new Error('Invalid stream URL created an iframe');
  await until(() => calls.some((call) => call.pathname === '/rest/v1/rpc/cloud_cancel_session' && call.body.p_id === invalidSessionId && call.body.p_access_token === invalidOwnerToken), 5000, 'invalid stream session cleanup');
  const invalidTraffic = () => calls.filter((call) => (
    (call.pathname === '/rest/v1/rpc/cloud_session_get' || call.pathname === '/rest/v1/rpc/cloud_session_heartbeat')
    && call.body.p_id === invalidSessionId
  )).length;
  const trafficAtCleanup = invalidTraffic();
  await new Promise((done) => setTimeout(done, 1800));
  if (invalidTraffic() !== trafficAtCleanup) throw new Error('Invalid stream polling or heartbeat continued after failure');
  for (const call of calls.filter((entry) => entry.pathname.startsWith('/rest/v1/rpc/cloud_session_'))) {
    if (!call.body.p_id || !call.body.p_access_token) throw new Error(`Session RPC lost its owner capability: ${call.pathname}`);
  }
  await cdp.evaluate(`document.querySelector('.cloud-close').click(); true`);
  await until(() => cdp.evaluate(`!document.querySelector('.cloud-overlay')`), 5000, 'invalid stream modal close');
  if (cdp.exceptions.length) throw new Error(`Browser runtime exceptions: ${JSON.stringify(cdp.exceptions)}`);
  console.log(`PASS: real Chrome CloudPlay allocation, owner-token polling/heartbeat/cancel, late-allocation and invalid-stream cleanup, iframe load, cross-origin stats${headed ? ', and fullscreen entry/exit' : ''}.`);
  console.log('NOTE: control plane and Selkies page were local acceptance fixtures; no GPU-host match was claimed.');
} finally {
  if (cdp) {
    try { await cdp.call('Browser.close'); } catch { /* Browser may already be closed. */ }
    cdp.close();
  }
  if (chrome) {
    const exited = new Promise((done) => {
      if (chrome.exitCode !== null || chrome.signalCode) return done();
      chrome.once('exit', done);
      setTimeout(done, 2000);
    });
    if (!chrome.killed) chrome.kill();
    await exited;
  }
  webServer.close();
  streamServer.close();
  if (profile) {
    try { rmSync(profile, { recursive: true, force: true, maxRetries: 5, retryDelay: 100 }); }
    catch { /* Chrome can retain a crash-report file briefly on some hosts. */ }
  }
}
