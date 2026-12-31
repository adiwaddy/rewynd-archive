import { createClient, type SupabaseClient } from '@supabase/supabase-js';

const url = (import.meta.env.VITE_SUPABASE_URL as string | undefined) ?? '';
const key =
  (import.meta.env.VITE_SUPABASE_PUBLISHABLE_KEY as string | undefined) ??
  (import.meta.env.VITE_SUPABASE_ANON_KEY as string | undefined) ??
  '';

export const cloudConfigured = Boolean(url && key);

export const supabase: SupabaseClient | null = cloudConfigured
  ? createClient(url, key, {
      // Keep the authenticated quota identity across reloads. This is normal
      // Supabase auth storage, not a hardware fingerprint or an account password.
      auth: { persistSession: true, autoRefreshToken: true, detectSessionInUrl: false },
    })
  : null;

export interface CloudNodeInfo {
  id: string;
  name: string;
  region: string;
  version: string;
  capacity: number;
  free_slots: number;
  active_sessions: number;
  last_seen_at: string;
}

export interface CloudStatus {
  online: number;
  freeSlots: number;
  activeSessions: number;
  nodes: CloudNodeInfo[];
}

export type CloudSessionStatus = 'queued' | 'claimed' | 'starting' | 'live' | 'ended' | 'failed';

export interface CloudSession {
  id: string;
  status: CloudSessionStatus;
  stream_url: string | null;
  error: string | null;
  era: number;
  mode: string;
  player_name: string;
  node_id: string | null;
  node_name: string | null;
  node_region: string | null;
  created_at: string;
  started_at: string | null;
  expires_at: string;
}

export interface CloudEntitlement {
  quotaDate: string;
  freeDailySecondsRemaining: number;
  plusMonthlySecondsRemaining: number;
  plusPeriod: string | null;
  reservedSeconds: number;
}

export interface AllocationResult {
  ok: boolean;
  reason?: 'no_nodes' | 'busy' | string;
  status?: CloudStatus;
  entitlement?: CloudEntitlement;
  /** Raw bearer capability returned once; never read back from a table row. */
  access_token?: string;
  session?: CloudSession;
  node?: { id: string; name: string; region: string; version: string };
}

const EMPTY_STATUS: CloudStatus = { online: 0, freeSlots: 0, activeSessions: 0, nodes: [] };

export async function fetchCloudStatus(): Promise<CloudStatus> {
  if (!supabase) return EMPTY_STATUS;
  try {
    const { data, error } = await supabase.rpc('cloud_status');
    if (error) throw error;
    const raw = (data ?? {}) as Partial<CloudStatus>;
    return {
      online: Number(raw.online ?? 0),
      freeSlots: Number(raw.freeSlots ?? 0),
      activeSessions: Number(raw.activeSessions ?? 0),
      nodes: Array.isArray(raw.nodes) ? (raw.nodes as CloudNodeInfo[]) : [],
    };
  } catch {
    return EMPTY_STATUS;
  }
}

const INSTALLATION_STORAGE_KEY = 'rewynd.cloud.installation.v1';
let volatileInstallationId: string | null = null;

function newInstallationId(): string {
  const id = globalThis.crypto.randomUUID();
  if (!/^[0-9a-f-]{36}$/i.test(id)) throw new Error('device_unavailable');
  return id;
}

async function cloudDeviceHash(): Promise<string> {
  // A random installation UUID is registered locally and only its SHA-256 hash
  // reaches the quota service. No MAC address, serial number or fingerprint is read.
  let installationId: string | null = null;
  try {
    installationId = window.localStorage.getItem(INSTALLATION_STORAGE_KEY);
    if (!installationId) {
      installationId = newInstallationId();
      window.localStorage.setItem(INSTALLATION_STORAGE_KEY, installationId);
    }
  } catch {
    volatileInstallationId ??= newInstallationId();
    installationId = volatileInstallationId;
  }
  if (!/^[0-9a-f-]{36}$/i.test(installationId)) throw new Error('device_unavailable');
  const digest = await globalThis.crypto.subtle.digest('SHA-256', new TextEncoder().encode(installationId));
  return Array.from(new Uint8Array(digest), (byte) => byte.toString(16).padStart(2, '0')).join('');
}

async function ensureCloudIdentity(): Promise<void> {
  const client = supabase;
  if (!client) throw new Error('not-configured');
  const { data: existing, error: sessionError } = await client.auth.getSession();
  if (sessionError) throw new Error('authentication_required');
  if (existing.session) return;
  const { data, error } = await client.auth.signInAnonymously();
  if (error || !data.session) throw new Error('authentication_required');
}

export async function allocateCloudSession(
  era: number,
  playerName: string,
  mode = 'battle-royale',
): Promise<AllocationResult> {
  if (!supabase) return { ok: false, reason: 'not-configured' };
  try {
    await ensureCloudIdentity();
    const deviceHash = await cloudDeviceHash();
    const { data, error } = await supabase.rpc('cloud_allocate_session', {
      p_era: era,
      p_player_name: playerName,
      p_mode: mode,
      p_device_hash: deviceHash,
    });
    if (error) throw error;
    return (data ?? { ok: false, reason: 'empty' }) as AllocationResult;
  } catch (err) {
    return { ok: false, reason: err instanceof Error ? err.message : 'network' };
  }
}

export async function getCloudSession(id: string, accessToken: string): Promise<CloudSession | null> {
  if (!supabase || !accessToken) return null;
  try {
    const { data, error } = await supabase.rpc('cloud_session_get', {
      p_id: id,
      p_access_token: accessToken,
    });
    if (error) throw error;
    return (data as CloudSession | null) ?? null;
  } catch {
    return null;
  }
}

export async function heartbeatCloudSession(id: string, accessToken: string): Promise<boolean> {
  if (!supabase || !accessToken) return false;
  try {
    const { data, error } = await supabase.rpc('cloud_session_heartbeat', {
      p_id: id,
      p_access_token: accessToken,
    });
    if (error) throw error;
    return data === true;
  } catch {
    return false;
  }
}

export async function endCloudSession(id: string, accessToken: string): Promise<boolean> {
  if (!supabase || !accessToken) return false;
  try {
    const { data, error } = await supabase.rpc('cloud_end_session', {
      p_id: id,
      p_access_token: accessToken,
    });
    if (error) throw error;
    return Boolean(data);
  } catch {
    return false;
  }
}

export async function cancelCloudSession(id: string, accessToken: string): Promise<boolean> {
  if (!supabase || !accessToken) return false;
  try {
    const { data, error } = await supabase.rpc('cloud_cancel_session', {
      p_id: id,
      p_access_token: accessToken,
    });
    if (error) throw error;
    return Boolean(data);
  } catch {
    return false;
  }
}

export function isSafeStreamUrl(value: string | null | undefined): value is string {
  if (!value || value.length > 8192) return false;
  try {
    const parsed = new URL(value);
    const local = ['127.0.0.1', 'localhost', '::1'].includes(parsed.hostname);
    const secureTransport = parsed.protocol === 'https:' || (parsed.protocol === 'http:' && local);
    const sessionFragment = parsed.hash.startsWith('#token=') && parsed.hash.slice(7).length >= 32;
    return secureTransport && sessionFragment && !parsed.username && !parsed.password;
  } catch {
    return false;
  }
}
