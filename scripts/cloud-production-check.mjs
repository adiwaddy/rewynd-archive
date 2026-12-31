import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(fileURLToPath(new URL('..', import.meta.url)));
const fileEnv = {};
try {
  const contents = readFileSync(resolve(root, '.env.production'), 'utf8');
  for (const line of contents.split(/\r?\n/)) {
    const match = line.match(/^\s*([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*?)\s*$/);
    if (!match || line.trimStart().startsWith('#')) continue;
    fileEnv[match[1]] = match[2].replace(/^(["'])(.*)\1$/, '$2');
  }
} catch {
  // Environment variables can provide the public configuration instead.
}

const url = (process.env.VITE_SUPABASE_URL ?? fileEnv.VITE_SUPABASE_URL ?? '').replace(/\/$/, '');
const key = process.env.VITE_SUPABASE_PUBLISHABLE_KEY
  ?? process.env.VITE_SUPABASE_ANON_KEY
  ?? fileEnv.VITE_SUPABASE_PUBLISHABLE_KEY
  ?? fileEnv.VITE_SUPABASE_ANON_KEY
  ?? '';
if (!url || !key) {
  console.error('Public Supabase configuration is missing. Set VITE_SUPABASE_URL and VITE_SUPABASE_PUBLISHABLE_KEY.');
  process.exit(1);
}

const absentId = '00000000-0000-0000-0000-000000000000';
const absentToken = '0'.repeat(96);
const allocation = {
  p_era: 1,
  p_player_name: 'Readiness check',
  p_mode: 'battle-royale',
  p_device_hash: '0'.repeat(64),
};

async function rpc(name, body) {
  const response = await fetch(`${url}/rest/v1/rpc/${name}`, {
    method: 'POST',
    headers: {
      apikey: key,
      Authorization: `Bearer ${key}`,
      'Content-Type': 'application/json',
    },
    body: JSON.stringify(body),
    signal: AbortSignal.timeout(20000),
  });
  const text = await response.text();
  let data;
  try { data = JSON.parse(text || 'null'); } catch { data = text; }
  return { status: response.status, body: data };
}

function isMissingFunction(result) {
  return result.status === 404 && result.body?.code === 'PGRST202';
}

function acceptsFunction(result) {
  // 0003 grants session RPCs only to authenticated users. A permission error
  // for this publishable-key-only probe therefore proves the function exists;
  // it does not prove authenticated execution or GPU gameplay.
  return [200, 401, 403].includes(result.status) && !isMissingFunction(result);
}

function summarize(result) {
  const body = result.body && typeof result.body === 'object' ? result.body : {};
  const detail = body.reason ?? body.code ?? body.message ?? (typeof result.body === 'string' ? result.body : 'response');
  return `HTTP ${result.status} (${String(detail).slice(0, 180)})`;
}

function report(label, ok, result) {
  console.log(`${ok ? 'PASS' : 'BLOCKED'} ${label}: ${summarize(result)}`);
  return ok;
}

console.log(`Rewynd Cloud production readiness ${new Date().toISOString()}`);
console.log('Read-only public probes: no auth user, cloud session, or node is created.');
console.log(`Project ${url}`);

try {
  const status = await rpc('cloud_status', {});
  const statusReady = status.status === 200
    && status.body !== null
    && typeof status.body === 'object'
    && Number.isFinite(Number(status.body.online))
    && Number.isFinite(Number(status.body.freeSlots));
  report('cloud_status contract', statusReady, status);

  const allocator = await rpc('cloud_allocate_session', allocation);
  report('0003 four-argument allocator', acceptsFunction(allocator), allocator);

  const legacyAllocator = await rpc('cloud_allocate_session', {
    p_era: allocation.p_era,
    p_player_name: allocation.p_player_name,
    p_mode: allocation.p_mode,
  });
  const legacyAllocatorGone = isMissingFunction(legacyAllocator);
  report('legacy three-argument allocator removed', legacyAllocatorGone, legacyAllocator);

  const sessionResults = [];
  const secureSessionRpcs = ['cloud_session_get', 'cloud_session_heartbeat', 'cloud_end_session', 'cloud_cancel_session'];
  for (const name of secureSessionRpcs) {
    const result = await rpc(name, { p_id: absentId, p_access_token: absentToken });
    sessionResults.push(report(`0002/0003 ${name}(p_id,p_access_token)`, acceptsFunction(result), result));
  }

  const legacyResults = [];
  for (const name of ['cloud_session_get', 'cloud_end_session', 'cloud_cancel_session']) {
    const result = await rpc(name, { p_id: absentId });
    legacyResults.push(report(`legacy ${name}(p_id) removed`, isMissingFunction(result), result));
  }

  const authResponse = await fetch(`${url}/auth/v1/settings`, {
    headers: { apikey: key },
    signal: AbortSignal.timeout(20000),
  });
  const authBody = await authResponse.json().catch(() => ({}));
  const anonymousEnabled = authResponse.status === 200 && authBody.external?.anonymous_users === true;
  console.log(`${anonymousEnabled ? 'PASS' : 'BLOCKED'} Supabase anonymous sign-in enabled: ${anonymousEnabled} (HTTP ${authResponse.status})`);

  const freshWorker = statusReady && Number(status.body.online) > 0 && Number(status.body.freeSlots) > 0;
  console.log(`${freshWorker ? 'PASS' : 'BLOCKED'} fresh GPU worker with a free slot: ${freshWorker ? 'available' : 'none'}`);

  const ready = statusReady
    && acceptsFunction(allocator)
    && legacyAllocatorGone
    && sessionResults.every(Boolean)
    && legacyResults.every(Boolean)
    && anonymousEnabled
    && freshWorker;
  if (!ready) {
    console.log('NOT READY: apply 0002 then 0003, enable anonymous sign-in, and connect a real GPU runner as indicated above.');
    console.log('No GPU-host match, WebRTC/WebSocket transport, audio/input, or restart recovery is claimed by this check.');
    process.exitCode = 1;
  } else {
    console.log('PUBLIC PREREQUISITES READY: run the real Chrome/GPU-host acceptance procedure next.');
  }
} catch (error) {
  console.error(`Production readiness request failed: ${error instanceof Error ? error.message : String(error)}`);
  process.exitCode = 1;
}
