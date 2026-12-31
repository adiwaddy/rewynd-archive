'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const { hostBackendOverview, hostBackendPortCandidates, resolveHostBackend } = require('./host-backend.cjs');

function response(body, status = 200) {
  return { ok: status >= 200 && status < 300, status, text: async () => typeof body === 'string' ? body : JSON.stringify(body) };
}

function overview(port) {
  return { version: '1.1.0', port, dataDir: 'C:\\users\\test\\AppData\\Local\\RewyndFN\\BackendData', startedAt: '2026-12-31T00:00:00.000Z' };
}

test('port candidates retain saved and Engine fallback ports without duplicates', () => {
  assert.deepEqual(hostBackendPortCandidates({ BackendPort: 8640 }), [8640, 5595, 5605, 15595, 25595]);
  assert.deepEqual(hostBackendPortCandidates({ Backend: { Port: 5605 }, BackendPort: 5595 }), [5605, 5595, 15595, 25595]);
  assert.deepEqual(hostBackendPortCandidates({ BackendPort: -1 }), [5595, 5605, 15595, 25595]);
});

test('overview accepts only the loopback Engine on the requested port', async () => {
  const result = await hostBackendOverview(5595, { fetchImpl: async () => response(overview(5595)) });
  assert.equal(result.port, 5595);
  assert.equal(result.version, '1.1.0');
  assert.equal(await hostBackendOverview(5595, { fetchImpl: async () => response(overview(5605)) }), null);
  assert.equal(await hostBackendOverview(5595, { fetchImpl: async () => response({ ...overview(5595), dataDir: '/tmp/other' }) }), null);
  assert.equal(await hostBackendOverview(5595, { fetchImpl: async () => response('not json') }), null);
});

test('resolution skips offline/wrong servers and runs against the actual Engine port', async () => {
  const calls = [];
  const result = await resolveHostBackend({
    settings: { BackendPort: 8640 },
    fetchImpl: async (url) => {
      calls.push(url);
      if (url.includes(':8640/')) throw new Error('connect ECONNREFUSED');
      if (url.includes(':5595/')) return response({ ...overview(5595), version: '' });
      return response(overview(5605));
    },
    run: async (port) => ({ ok: true, build: 13498980, operationPort: port }),
  });
  assert.equal(result.ok, true);
  assert.equal(result.port, 5605);
  assert.equal(result.operationPort, 5605);
  assert.equal(calls.length, 3);
});

test('operation failures are returned rather than hidden by another backend', async () => {
  const result = await resolveHostBackend({
    fetchImpl: async () => response(overview(5595)),
    run: async () => ({ ok: false, code: 'engine-locker-auth', error: 'sign-in failed' }),
  });
  assert.equal(result.ok, false);
  assert.equal(result.code, 'engine-locker-auth');
  assert.equal(result.port, 5595);
});

test('no live backend fails honestly and cancellation does not probe more ports', async () => {
  const result = await resolveHostBackend({ fetchImpl: async () => { throw new Error('offline'); } });
  assert.equal(result.ok, false);
  assert.equal(result.code, 'engine-backend-offline');
  assert.deepEqual(result.attempted, [5595, 5605, 15595, 25595]);
  let calls = 0;
  const controller = new AbortController();
  controller.abort();
  const cancelled = await resolveHostBackend({
    signal: controller.signal,
    fetchImpl: async () => { calls += 1; return response(overview(5595)); },
  });
  assert.equal(cancelled.code, 'engine-backend-cancelled');
  assert.equal(calls, 0);
});
