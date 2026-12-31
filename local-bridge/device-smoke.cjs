'use strict';

/* Optional real-device smoke: start the dev launcher with REWYND_LOCAL_E2E=1 and
 * pass an isolated --profile. Production pairing still requires the native dialog. */
const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const path = require('node:path');
const { spawn } = require('node:child_process');
const { browserProtocolUrl } = require('./protocol.cjs');

const profile = process.argv[process.argv.indexOf('--profile') + 1];
if (!profile || process.argv.includes('--help')) {
  console.error('Usage: node local-bridge/device-smoke.cjs --profile /path/to/dev-profile [--launch]');
  process.exit(2);
}
const launch = process.argv.includes('--launch');
const origin = 'http://127.0.0.1:5173';
const base = 'http://127.0.0.1:41732';
const session = crypto.randomBytes(16).toString('hex');
const proof = crypto.randomBytes(32).toString('base64url');
const url = browserProtocolUrl({ session, proof, origin, intent: launch ? 'play' : 'connect' });

async function request(route, options = {}) {
  const response = await fetch(`${base}${route}`, {
    ...options,
    headers: { Origin: origin, ...(options.headers || {}) },
  });
  const body = await response.json();
  return { status: response.status, body };
}

async function pairedCredentials() {
  const electron = path.join(__dirname, '..', 'launcher', 'node_modules', '.bin', 'electron');
  const child = spawn(electron, [path.join(__dirname, '..', 'launcher'), `--user-data-dir=${profile}`, url], {
    stdio: 'ignore',
    cwd: path.join(__dirname, '..'),
  });
  child.unref();
  const deadline = Date.now() + 20_000;
  while (Date.now() < deadline) {
    try {
      const result = await request('/v1/pair', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ session, proof }),
      });
      if (result.status === 200) return result.body;
      if (![202, 404].includes(result.status)) throw new Error(JSON.stringify(result.body));
    } catch (error) {
      if (error.name !== 'TypeError') throw error;
    }
    await new Promise((resolve) => setTimeout(resolve, 300));
  }
  throw new Error('Timed out waiting for native-approved pairing');
}

async function main() {
  const credentials = await pairedCredentials();
  assert.equal(typeof credentials.token, 'string');
  assert.equal(typeof credentials.csrfToken, 'string');
  const auth = {
    Authorization: `Bearer ${credentials.token}`,
    'X-Rewynd-CSRF': credentials.csrfToken,
    'Content-Type': 'application/json',
  };
  const status = await request('/v1/status', { headers: auth });
  assert.equal(status.status, 200);
  const engine = status.body.engine;
  assert.equal(engine.supported, true);
  assert.equal(engine.installed, true);
  assert.equal('appPath' in engine, false);
  assert.equal('dataDir' in engine, false);
  const report = {
    pairing: 'approved in the isolated development profile',
    engine: {
      platform: engine.platform,
      arch: engine.arch,
      installed: engine.installed,
      running: engine.running,
      version: engine.version,
      offlineReady: engine.offlineReady,
      seasons: engine.seasons,
    },
  };
  if (launch) {
    const played = await request('/v1/play', {
      method: 'POST', headers: auth, body: JSON.stringify({ eraId: 1 }),
    });
    assert.equal(played.status, 200, JSON.stringify(played.body));
    assert.equal(played.body.ok, true);
    report.launch = 'accepted by the real launcher';
  }
  console.log(JSON.stringify(report, null, 2));
}

main().catch((error) => {
  console.error(error.stack || error);
  process.exitCode = 1;
});
