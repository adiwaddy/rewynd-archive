'use strict';

const http = require('node:http');
const { SessionStore } = require('./sessions.cjs');
const { parseOrigin } = require('./protocol.cjs');

const DEFAULT_PORT = 41732;
const API_VERSION = 1;
const MAX_BODY_BYTES = 4096;
const DEFAULT_ORIGINS = ['https://adiwaddy.github.io'];
const DEVELOPMENT_ORIGINS = ['http://127.0.0.1:5173', 'http://localhost:5173', 'http://127.0.0.1:4173', 'http://localhost:4173'];

class HttpError extends Error {
  constructor(statusCode, code, message) {
    super(message);
    this.statusCode = statusCode;
    this.code = code;
  }
}

function allowedOrigins(environment = process.env, development = false) {
  const configured = String(environment.REWYND_WEB_ORIGINS || '')
    .split(',')
    .map((origin) => origin.trim())
    .filter(Boolean);
  const candidates = [...DEFAULT_ORIGINS, ...(development ? DEVELOPMENT_ORIGINS : []), ...configured];
  const origins = new Set();
  for (const candidate of candidates) {
    const origin = parseOrigin(candidate);
    if (origin) origins.add(origin);
  }
  return origins;
}

function publicEngineStatus(status = {}) {
  const result = {
    platform: String(status.platform || 'unknown'),
    arch: String(status.arch || 'unknown'),
    supported: Boolean(status.supported),
    installed: Boolean(status.installed),
    installing: Boolean(status.installing),
    running: Boolean(status.running),
    version: typeof status.version === 'string' ? status.version : null,
    expectedVersion: typeof status.expectedVersion === 'string' ? status.expectedVersion : null,
    offlineReady: Boolean(status.offlineReady),
    graphicsPreset: status.graphicsPreset === 'smooth' ? 'smooth' : undefined,
    installMethod: status.installMethod === 'one-click' ? 'one-click' : status.installMethod === 'guided' ? 'guided' : 'unavailable',
    seasons: Array.isArray(status.seasons) ? status.seasons.slice(0, 64).map((season) => ({
      name: String(season.name || 'Installed build').slice(0, 120),
      changelist: Number.isSafeInteger(season.changelist) ? season.changelist : null,
      eraId: Number.isInteger(season.eraId) && season.eraId >= 0 && season.eraId <= 14 ? season.eraId : null,
      installed: Boolean(season.installed),
      selected: Boolean(season.selected),
      packageRequired: Boolean(season.packageRequired),
      packageReady: season.packageRequired ? season.packageReady === true : null,
    })) : [],
  };
  if (Number.isFinite(status.freeGb)) result.freeGb = Number(status.freeGb);
  return result;
}

function publicLibraryStatus(status = {}) {
  const number = (value) => Number.isFinite(Number(value)) ? Number(value) : 0;
  const job = status.job || {};
  const lastResult = job.lastResult || {};
  return {
    id: String(status.id || '').slice(0, 80),
    label: String(status.label || 'Season package').slice(0, 120),
    eraId: Number.isInteger(status.eraId) ? status.eraId : null,
    installed: Boolean(status.installed),
    build: status.build ? {
      buildVersion: String(status.build.buildVersion || '').slice(0, 80),
      changelist: Number.isSafeInteger(status.build.changelist) ? status.build.changelist : null,
      eraId: Number.isInteger(status.build.eraId) ? status.build.eraId : null,
    } : null,
    cache: {
      logicalBytes: number(status.cache?.logicalBytes),
      allocatedBytes: number(status.cache?.allocatedBytes),
      chunkBytes: number(status.cache?.chunkBytes),
      fileBytes: number(status.cache?.fileBytes),
      chunkObjects: number(status.cache?.chunkObjects),
      fileObjects: number(status.cache?.fileObjects),
    },
    job: {
      active: Boolean(job.active),
      stage: String(job.stage || 'idle').slice(0, 80),
      completedBytes: number(job.completedBytes),
      totalBytes: number(job.totalBytes),
      wholeCompletedBytes: number(job.wholeCompletedBytes),
      wholeTotalBytes: number(job.wholeTotalBytes),
      networkBytes: number(job.networkBytes),
      lastResult: job.lastResult ? {
        ok: Boolean(lastResult.ok), cancelled: Boolean(lastResult.cancelled),
        error: lastResult.error ? String(lastResult.error).slice(0, 300) : undefined,
      } : undefined,
    },
  };
}

function actionResult(result) {
  if (!result || typeof result !== 'object') return { ok: false, error: 'The launcher did not answer.' };
  return {
    ok: Boolean(result.ok),
    ...(result.started === true ? { started: true } : {}),
    ...(result.already === true ? { already: true } : {}),
    ...(result.openedDownload === true ? { openedDownload: true } : {}),
    ...(result.error ? { error: String(result.error).slice(0, 300) } : {}),
  };
}

function readBody(request) {
  return new Promise((resolve, reject) => {
    let bytes = 0;
    const chunks = [];
    let settled = false;
    const fail = (error) => {
      if (settled) return;
      settled = true;
      request.removeAllListeners('data');
      request.removeAllListeners('end');
      request.removeAllListeners('error');
      reject(error);
    };
    request.on('data', (chunk) => {
      bytes += chunk.length;
      if (bytes > MAX_BODY_BYTES) {
        fail(new HttpError(413, 'body_too_large', 'Request body is too large.'));
        request.resume();
        return;
      }
      chunks.push(chunk);
    });
    request.on('end', () => {
      if (settled) return;
      settled = true;
      const text = Buffer.concat(chunks).toString('utf8');
      if (!text) return resolve({});
      try {
        const value = JSON.parse(text);
        if (!value || typeof value !== 'object' || Array.isArray(value)) throw new Error('object required');
        resolve(value);
      } catch {
        reject(new HttpError(400, 'invalid_json', 'A small JSON object is required.'));
      }
    });
    request.on('error', (error) => fail(error));
  });
}

class LocalBridge {
  constructor(options) {
    if (!options?.stateDir) throw new Error('LocalBridge requires stateDir');
    if (typeof options.getEngineStatus !== 'function' || typeof options.installEngine !== 'function' || typeof options.launchEngine !== 'function') {
      throw new Error('LocalBridge requires the real Engine status/install/launch adapter');
    }
    this.store = options.store || new SessionStore({ stateDir: options.stateDir, now: options.now });
    this.getEngineStatus = options.getEngineStatus;
    this.installEngine = options.installEngine;
    this.getLibraryStatus = options.getLibraryStatus;
    this.installLibrary = options.installLibrary;
    this.cancelLibrary = options.cancelLibrary;
    this.launchEngine = options.launchEngine;
    this.allowedOrigins = options.allowedOrigins || allowedOrigins(options.environment, options.development);
    this.port = options.port ?? Number(options.environment?.REWYND_BRIDGE_PORT || DEFAULT_PORT);
    this.host = '127.0.0.1';
    this.server = null;
    this.actionInProgress = null;
    this.actionTimes = [];
    this.now = options.now || (() => Date.now());
  }

  beginPair(request) {
    if (!this.allowedOrigins.has(request.origin)) throw new Error('This website origin is not allowed to pair with Rewynd Local.');
    return this.store.beginPair(request);
  }

  settlePair(session, approved) {
    return this.store.settlePair(session, approved);
  }

  async start() {
    if (this.server) return this.address();
    const server = http.createServer((request, response) => {
      this.handle(request, response).catch((error) => {
        const status = error.statusCode || 500;
        let headers = {};
        try { headers = this.baseHeaders(request); } catch { /* Invalid origins must not gain CORS access. */ }
        this.send(response, status, {
          ok: false,
          error: status === 500 ? 'The local bridge could not complete the request.' : error.message,
          code: error.code || 'internal_error',
        }, headers);
      });
    });
    server.requestTimeout = 10_000;
    server.headersTimeout = 11_000;
    server.keepAliveTimeout = 5_000;
    server.maxRequestsPerSocket = 100;
    this.server = server;
    await new Promise((resolve, reject) => {
      const onError = (error) => {
        this.server = null;
        reject(error);
      };
      server.once('error', onError);
      server.listen(this.port, this.host, () => {
        server.removeListener('error', onError);
        resolve();
      });
    });
    return this.address();
  }

  address() {
    const address = this.server?.address();
    return address && typeof address === 'object' ? { host: this.host, port: address.port } : null;
  }

  async stop() {
    if (!this.server) return;
    const server = this.server;
    this.server = null;
    server.closeAllConnections?.();
    await new Promise((resolve) => server.close(resolve));
  }

  originFor(request) {
    const origin = request.headers.origin;
    if (typeof origin !== 'string' || !this.allowedOrigins.has(origin)) {
      throw new HttpError(403, 'origin_denied', 'This website origin is not allowed to use Rewynd Local.');
    }
    const expectedHost = `127.0.0.1:${this.address().port}`;
    if (request.headers.host !== expectedHost) {
      throw new HttpError(403, 'host_denied', 'The local Host header is invalid.');
    }
    return origin;
  }

  baseHeaders(request) {
    const origin = this.originFor(request);
    return {
      'Access-Control-Allow-Origin': origin,
      'Access-Control-Allow-Methods': 'GET, POST, OPTIONS',
      'Access-Control-Allow-Headers': 'Authorization, Content-Type, X-Rewynd-CSRF',
      'Access-Control-Allow-Private-Network': 'true',
      'Access-Control-Max-Age': '300',
      'Cache-Control': 'no-store',
      'Content-Security-Policy': "default-src 'none'; frame-ancestors 'none'",
      'Vary': 'Origin',
      'X-Content-Type-Options': 'nosniff',
    };
  }

  send(response, statusCode, body, headers = {}) {
    if (response.headersSent || response.destroyed) return;
    const text = body === null ? '' : JSON.stringify(body);
    response.writeHead(statusCode, {
      ...headers,
      ...(body === null ? {} : { 'Content-Type': 'application/json; charset=utf-8' }),
      ...(body === null ? {} : { 'Content-Length': Buffer.byteLength(text) }),
    });
    response.end(text);
  }

  authenticate(request, requireCsrf = false) {
    const authorization = request.headers.authorization;
    if (typeof authorization !== 'string' || !authorization.startsWith('Bearer ')) {
      throw new HttpError(401, 'session_required', 'Pair this browser with Rewynd Launcher first.');
    }
    const record = this.store.authenticate(authorization.slice(7));
    if (!record || record.origin !== this.originFor(request)) {
      throw new HttpError(401, 'session_required', 'The local session is missing, expired, or belongs to another origin.');
    }
    if (requireCsrf && !this.store.authorize(record, request.headers['x-rewynd-csrf'])) {
      throw new HttpError(403, 'csrf_denied', 'The local CSRF token is missing or invalid.');
    }
    this.store.touch(record);
    return record;
  }

  guardAction() {
    const now = this.now();
    this.actionTimes = this.actionTimes.filter((time) => now - time < 60_000);
    if (this.actionTimes.length >= 8) throw new HttpError(429, 'busy', 'Too many local actions. Wait a minute and try again.');
    this.actionTimes.push(now);
    if (this.actionInProgress) throw new HttpError(409, 'busy', 'Another local Engine action is already in progress.');
  }

  async runAction(callback) {
    this.guardAction();
    this.actionInProgress = Promise.resolve().then(callback);
    try {
      return actionResult(await this.actionInProgress);
    } finally {
      this.actionInProgress = null;
    }
  }

  async handle(request, response) {
    const headers = this.baseHeaders(request);
    if (request.method === 'OPTIONS') {
      const requestedMethod = request.headers['access-control-request-method'];
      if (!['GET', 'POST'].includes(requestedMethod)) {
        this.send(response, 405, { ok: false, error: 'Unsupported preflight method.' }, headers);
        return;
      }
      this.send(response, 204, null, headers);
      return;
    }

    const requestUrl = new URL(request.url, 'http://127.0.0.1');
    const pathname = requestUrl.pathname;
    if (request.method === 'GET' && pathname === '/health') {
      this.send(response, 200, {
        ok: true,
        bridge: 'rewynd-local',
        apiVersion: API_VERSION,
        capabilities: [
          'status.v1',
          ...(typeof this.getLibraryStatus === 'function'
            && typeof this.installLibrary === 'function'
            && typeof this.cancelLibrary === 'function' ? ['library.v1'] : []),
        ],
        protocol: 'rewynd://play',
        pairingRequired: true,
      }, headers);
      return;
    }

    if (request.method === 'POST' && pathname === '/v1/pair') {
      const body = await readBody(request);
      if (Object.keys(body).some((key) => !['session', 'proof'].includes(key)) || typeof body.session !== 'string' || typeof body.proof !== 'string') {
        throw new HttpError(400, 'invalid_pair', 'Only a pairing session and proof are accepted.');
      }
      const completed = this.store.completePair(body.session, body.proof);
      if (!completed) throw new HttpError(404, 'pair_not_found', 'Ask Rewynd Launcher to approve this browser.');
      if (completed.expired) throw new HttpError(410, 'pair_expired', 'The pairing attempt expired. Start again.');
      if (completed.token) {
        const record = this.store.sessions.get(body.session);
        if (record.origin !== this.originFor(request)) throw new HttpError(403, 'origin_denied', 'The pairing origin does not match.');
        this.send(response, 200, { ok: true, token: completed.token, csrfToken: completed.csrfToken, apiVersion: API_VERSION }, headers);
        return;
      }
      if (completed.status === 'denied') throw new HttpError(403, 'pair_denied', 'Local play was not approved in Rewynd Launcher.');
      this.send(response, 202, { ok: false, status: 'pending' }, headers);
      return;
    }

    if (request.method === 'GET' && pathname === '/v1/status') {
      this.authenticate(request);
      const status = await this.getEngineStatus();
      this.send(response, 200, { ok: true, engine: publicEngineStatus(status) }, headers);
      return;
    }

    if (request.method === 'GET' && pathname === '/v1/library') {
      this.authenticate(request);
      const eraId = Number(requestUrl.searchParams.get('eraId'));
      if (![12, 14].includes(eraId) || Array.from(requestUrl.searchParams.keys()).length !== 1 || typeof this.getLibraryStatus !== 'function') {
        throw new HttpError(400, 'invalid_era', 'Choose a full Season 2 or Season 4 package.');
      }
      const library = await this.getLibraryStatus(eraId);
      this.send(response, 200, { ok: true, library: publicLibraryStatus(library) }, headers);
      return;
    }

    if (request.method === 'POST' && ['/v1/install', '/v1/play', '/v1/revoke', '/v1/library/install', '/v1/library/cancel'].includes(pathname)) {
      const record = this.authenticate(request, true);
      const body = await readBody(request);
      if (pathname === '/v1/revoke') {
        if (Object.keys(body).length !== 0) throw new HttpError(400, 'invalid_request', 'Revoke accepts an empty JSON object.');
        this.store.revoke(record.id);
        this.send(response, 200, { ok: true }, headers);
        return;
      }
      if (pathname === '/v1/library/install') {
        if (Object.keys(body).length !== 1 || ![12, 14].includes(body.eraId) || typeof this.installLibrary !== 'function') {
          throw new HttpError(400, 'invalid_era', 'Choose a full Season 2 or Season 4 package.');
        }
        this.send(response, 200, await this.runAction(() => this.installLibrary(body.eraId)), headers);
        return;
      }
      if (pathname === '/v1/library/cancel') {
        if (Object.keys(body).length !== 0 || typeof this.cancelLibrary !== 'function') throw new HttpError(400, 'invalid_request', 'Pause accepts an empty JSON object.');
        this.send(response, 200, await this.runAction(this.cancelLibrary), headers);
        return;
      }
      if (pathname === '/v1/install') {
        if (Object.keys(body).length !== 0) throw new HttpError(400, 'invalid_request', 'Install accepts an empty JSON object.');
        this.send(response, 200, await this.runAction(this.installEngine), headers);
        return;
      }
      if (Object.keys(body).length !== 1 || !Number.isInteger(body.eraId) || body.eraId < 0 || body.eraId > 14) {
        throw new HttpError(400, 'invalid_era', 'Play requires one eraId from 0 through 14.');
      }
      this.send(response, 200, await this.runAction(() => this.launchEngine(body.eraId)), headers);
      return;
    }

    throw new HttpError(404, 'not_found', 'This local API endpoint does not exist.');
  }
}

module.exports = {
  API_VERSION,
  DEFAULT_ORIGINS,
  DEFAULT_PORT,
  DEVELOPMENT_ORIGINS,
  HttpError,
  LocalBridge,
  MAX_BODY_BYTES,
  allowedOrigins,
  publicEngineStatus,
  publicLibraryStatus,
};
