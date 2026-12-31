const LOCAL_BASE = 'http://127.0.0.1:41732';
const CREDENTIAL_KEY = 'rewynd.localBridge.v1';
const PAIR_WINDOW_MS = 90_000;

export interface LocalSeasonStatus {
  name: string;
  changelist: number | null;
  eraId?: number | null;
  installed: boolean;
  selected: boolean;
  packageRequired?: boolean;
  packageReady?: boolean | null;
}

export interface LocalLibraryStatus {
  id: string;
  label: string;
  eraId: number | null;
  installed: boolean;
  build?: {
    buildVersion: string;
    changelist: number | null;
    eraId: number | null;
  } | null;
  cache?: {
    logicalBytes: number;
    allocatedBytes: number;
    chunkBytes: number;
    fileBytes: number;
    chunkObjects: number;
    fileObjects: number;
  };
  job: {
    active: boolean;
    stage: string;
    completedBytes: number;
    totalBytes: number;
    wholeCompletedBytes: number;
    wholeTotalBytes: number;
    networkBytes: number;
    lastResult?: { ok: boolean; cancelled: boolean; error?: string };
  };
}

export interface LocalEngineStatus {
  platform: string;
  arch: string;
  supported: boolean;
  installed: boolean;
  installing: boolean;
  running: boolean;
  version: string | null;
  expectedVersion: string | null;
  offlineReady: boolean;
  graphicsPreset?: 'smooth';
  installMethod: 'one-click' | 'guided' | 'unavailable';
  freeGb?: number;
  seasons: LocalSeasonStatus[];
}

export interface LocalActionResult {
  ok: boolean;
  started?: boolean;
  already?: boolean;
  openedDownload?: boolean;
  error?: string;
}

interface LocalCredentials {
  token: string;
  csrfToken: string;
}

let volatileCredentials: LocalCredentials | null = null;

export class LocalPlayError extends Error {
  status: number;
  code: string;

  constructor(message: string, status = 0, code = 'local_error') {
    super(message);
    this.name = 'LocalPlayError';
    this.status = status;
    this.code = code;
  }
}

function randomBytes(count: number): Uint8Array {
  const bytes = new Uint8Array(count);
  window.crypto.getRandomValues(bytes);
  return bytes;
}

function randomHex(count: number): string {
  return [...randomBytes(count)].map((value) => value.toString(16).padStart(2, '0')).join('');
}

function randomProof(): string {
  const binary = [...randomBytes(32)].map((value) => String.fromCharCode(value)).join('');
  return window.btoa(binary).replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', '');
}

function loadCredentials(): LocalCredentials | null {
  try {
    const stored = window.localStorage.getItem(CREDENTIAL_KEY);
    if (!stored) return volatileCredentials;
    const parsed = JSON.parse(stored) as Partial<LocalCredentials>;
    if (typeof parsed.token !== 'string' || parsed.token.length !== 43 || typeof parsed.csrfToken !== 'string' || parsed.csrfToken.length !== 43) {
      window.localStorage.removeItem(CREDENTIAL_KEY);
      return null;
    }
    return { token: parsed.token, csrfToken: parsed.csrfToken };
  } catch {
    return volatileCredentials;
  }
}

function saveCredentials(credentials: LocalCredentials) {
  volatileCredentials = credentials;
  try { window.localStorage.setItem(CREDENTIAL_KEY, JSON.stringify(credentials)); } catch { /* Keep them for this tab. */ }
}

function clearCredentials() {
  volatileCredentials = null;
  try { window.localStorage.removeItem(CREDENTIAL_KEY); } catch { /* Storage can be unavailable. */ }
}

async function requestLocal(path: string, init: RequestInit = {}, timeoutMs = 3000): Promise<Record<string, unknown>> {
  const controller = new AbortController();
  const external = init.signal;
  const onAbort = () => controller.abort(external?.reason);
  if (external?.aborted) onAbort();
  else external?.addEventListener('abort', onAbort, { once: true });
  const timer = window.setTimeout(() => controller.abort(), timeoutMs);
  try {
    const response = await fetch(`${LOCAL_BASE}${path}`, {
      ...init,
      cache: 'no-store',
      signal: controller.signal,
    });
    const body = await response.json() as Record<string, unknown>;
    if (!response.ok && response.status !== 202) {
      throw new LocalPlayError(
        typeof body.error === 'string' ? body.error : `Local bridge returned HTTP ${response.status}.`,
        response.status,
        typeof body.code === 'string' ? body.code : 'http_error',
      );
    }
    return { ...body, _status: response.status };
  } catch (error) {
    if (error instanceof LocalPlayError) throw error;
    if (external?.aborted) throw new LocalPlayError('Local connection cancelled.', 0, 'cancelled');
    throw new LocalPlayError('Rewynd Launcher is not reachable on this device.', 0, 'launcher_unavailable');
  } finally {
    window.clearTimeout(timer);
    external?.removeEventListener('abort', onAbort);
  }
}

function authenticated(init: RequestInit = {}): RequestInit {
  const credentials = loadCredentials();
  if (!credentials) throw new LocalPlayError('Pair this browser with Rewynd Launcher first.', 401, 'session_required');
  return {
    ...init,
    headers: {
      ...init.headers,
      Authorization: `Bearer ${credentials.token}`,
      'X-Rewynd-CSRF': credentials.csrfToken,
      ...(init.body === undefined ? {} : { 'Content-Type': 'application/json' }),
    },
  };
}

export interface LocalBridgeCapabilities {
  /** True only when the Launcher advertises the authenticated full-season API. */
  library: boolean;
}

export interface LocalBridgeDetection {
  paired: boolean;
  engine: LocalEngineStatus | null;
  capabilities: LocalBridgeCapabilities;
}

export async function detectLocalBridge(): Promise<LocalBridgeDetection> {
  const health = await requestLocal('/health');
  if (health.bridge !== 'rewynd-local' || health.apiVersion !== 1) throw new LocalPlayError('This is not a compatible Rewynd local bridge.', 0, 'bridge_mismatch');
  // Released v1.1.0 has no capabilities field. It still supports status/install/play;
  // absence means no library calls, rather than probing endpoints that return 404.
  const advertised = Array.isArray(health.capabilities) ? health.capabilities : [];
  const capabilities = { library: advertised.includes('library.v1') };
  if (!loadCredentials()) return { paired: false, engine: null, capabilities };
  try {
    const status = await requestLocal('/v1/status', authenticated());
    return { paired: true, engine: status.engine as unknown as LocalEngineStatus, capabilities };
  } catch (error) {
    if (error instanceof LocalPlayError && error.status === 401) {
      clearCredentials();
      return { paired: false, engine: null, capabilities };
    }
    throw error;
  }
}

export function pairingDeepLink(session: string, proof: string, intent: 'connect' | 'install' | 'play'): string {
  return `rewynd://play?${new URLSearchParams({ v: '1', session, proof, origin: window.location.origin, intent }).toString()}`;
}

function wait(ms: number, signal: AbortSignal): Promise<void> {
  return new Promise((resolve, reject) => {
    const timer = window.setTimeout(resolve, ms);
    const onAbort = () => {
      window.clearTimeout(timer);
      reject(new LocalPlayError('Local connection cancelled.', 0, 'cancelled'));
    };
    signal.addEventListener('abort', onAbort, { once: true });
  });
}

export async function connectLocalBridge(intent: 'connect' | 'install' | 'play', signal: AbortSignal): Promise<LocalEngineStatus> {
  const session = randomHex(16);
  const proof = randomProof();
  const link = pairingDeepLink(session, proof, intent);
  // A real OS protocol launch is required. WebAssembly/WebGPU cannot execute the Windows client.
  window.location.href = link;
  const deadline = Date.now() + PAIR_WINDOW_MS;
  while (!signal.aborted && Date.now() < deadline) {
    try {
      const result = await requestLocal('/v1/pair', {
        method: 'POST',
        signal,
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ session, proof }),
      });
      if (result._status === 200) {
        if (typeof result.token !== 'string' || typeof result.csrfToken !== 'string') throw new LocalPlayError('The launcher returned an invalid pairing response.');
        saveCredentials({ token: result.token, csrfToken: result.csrfToken });
        const status = await requestLocal('/v1/status', authenticated({ signal }));
        return status.engine as unknown as LocalEngineStatus;
      }
    } catch (error) {
      if (!(error instanceof LocalPlayError)) throw error;
      if (error.code === 'launcher_unavailable' || error.status === 404) {
        // The OS may still be starting the launcher. Keep polling the same proof.
      } else {
        throw error;
      }
    }
    await wait(750, signal);
  }
  throw new LocalPlayError('Local pairing was not approved in time. Click connect and approve it in Rewynd Launcher.', 0, 'pair_timeout');
}

async function localAction(path: '/v1/install' | '/v1/play' | '/v1/library/install' | '/v1/library/cancel', eraId?: number): Promise<LocalActionResult> {
  const body = path === '/v1/play' || path === '/v1/library/install' ? { eraId } : {};
  const result = await requestLocal(path, authenticated({
    method: 'POST',
    body: JSON.stringify(body),
  }), 15_000) as unknown as LocalActionResult;
  if (!result.ok) throw new LocalPlayError(result.error || 'The local Engine action was not accepted.', 200, 'action_failed');
  return result;
}

export function installLocalEngine(): Promise<LocalActionResult> {
  return localAction('/v1/install');
}

function packageEra(eraId: number): number {
  if (![12, 14].includes(eraId)) throw new LocalPlayError('Choose a packaged Season 2 or Season 4 build.');
  return eraId;
}

export async function getLocalLibraryStatus(eraId: number): Promise<LocalLibraryStatus> {
  const requested = packageEra(eraId);
  const result = await requestLocal(`/v1/library?eraId=${requested}`, authenticated()) as { library?: LocalLibraryStatus };
  if (!result.library || result.library.eraId !== requested) throw new LocalPlayError('The launcher returned the wrong season package status.');
  return result.library;
}

export function installLocalSeason(eraId: number): Promise<LocalActionResult> {
  return localAction('/v1/library/install', packageEra(eraId));
}

export function cancelLocalSeason(): Promise<LocalActionResult> {
  return localAction('/v1/library/cancel');
}

export function playLocalEngine(eraId: number): Promise<LocalActionResult> {
  if (!Number.isInteger(eraId) || eraId < 0 || eraId > 14) return Promise.reject(new LocalPlayError('Choose a valid Rewynd era.'));
  return localAction('/v1/play', eraId);
}

export async function revokeLocalBridge(): Promise<void> {
  try {
    if (loadCredentials()) await requestLocal('/v1/revoke', authenticated({ method: 'POST', body: '{}' }));
  } finally {
    clearCredentials();
  }
}
