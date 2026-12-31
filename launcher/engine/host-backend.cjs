'use strict';

const DEFAULT_BACKEND_PORTS = [5595, 5605, 15595, 25595];

function validPort(value) {
  const port = Number(value);
  return Number.isSafeInteger(port) && port > 0 && port <= 65_535 ? port : null;
}

function hostBackendPortCandidates(settings = {}) {
  return [...new Set([
    validPort(settings?.Backend?.Port),
    validPort(settings?.BackendPort),
    ...DEFAULT_BACKEND_PORTS,
  ].filter(Boolean))];
}

async function hostBackendOverview(port, { fetchImpl = globalThis.fetch, signal } = {}) {
  port = validPort(port);
  if (!port) return null;
  let response;
  let text;
  try {
    response = await fetchImpl(`http://127.0.0.1:${port}/admin/api/overview`, {
      headers: { accept: 'application/json' },
      signal,
    });
    text = await response.text();
  } catch {
    return null;
  }
  if (!response.ok || text.length > 1_000_000) return null;
  let body;
  try { body = JSON.parse(text); } catch { return null; }
  if (!body || typeof body.version !== 'string' || !body.version || validPort(body.port) !== port || typeof body.dataDir !== 'string' || !/RewyndFN/i.test(body.dataDir)) return null;
  return {
    port,
    version: body.version,
    startedAt: typeof body.startedAt === 'string' ? body.startedAt : null,
  };
}

async function resolveHostBackend({ settings = {}, run, fetchImpl = globalThis.fetch, signal } = {}) {
  if (run !== undefined && typeof run !== 'function') throw new TypeError('resolveHostBackend requires an operation.');
  const attempted = [];
  for (const port of hostBackendPortCandidates(settings)) {
    if (signal?.aborted) return { ok: false, code: 'engine-backend-cancelled', error: 'The local Engine request was cancelled.' };
    attempted.push(port);
    const overview = await hostBackendOverview(port, { fetchImpl, signal });
    if (!overview) continue;
    if (!run) return { ok: true, ...overview };
    const result = await run(port, overview);
    return { ...result, port };
  }
  return {
    ok: false,
    code: signal?.aborted ? 'engine-backend-cancelled' : 'engine-backend-offline',
    attempted,
    error: 'The real Engine backend is not running. Start the game host, then retry. No launcher-local game state is substituted.',
  };
}

module.exports = {
  DEFAULT_BACKEND_PORTS,
  hostBackendOverview,
  hostBackendPortCandidates,
  resolveHostBackend,
};
