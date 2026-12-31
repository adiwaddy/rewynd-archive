import type { RealtimeChannel } from '@supabase/supabase-js';
import { cloudConfigured, supabase } from '../lib/cloud';
import type { RewyndGame } from './engine';
import type { WorldSnapshot } from './types';

/* ------------------------------------------------------------------ */
/*  Rewynd Arena multiplayer                                           */
/*  Supabase Realtime is the relay: presence for the lobby, broadcasts */
/*  for movement, PvP, shared bots and the storm. The first player in  */
/*  the room is the simulation host; if they leave, the next player    */
/*  takes over from the last snapshot.                                 */
/* ------------------------------------------------------------------ */

export interface PeerInfo {
  id: string;
  name: string;
  joinedAt: number;
  kills: number;
  alive: boolean;
  isHost: boolean;
  isSelf: boolean;
}

export interface RoomInfo {
  code: string;
  online: number;
  connected: boolean;
  isHost: boolean;
  configured: boolean;
}

interface PeerState {
  id: string;
  name: string;
  joinedAt: number;
  kills: number;
  alive: boolean;
  x: number;
  z: number;
  yaw: number;
}

interface MovePayload extends PeerState {}
interface HelloPayload extends PeerState {}
interface DamagePayload { fromId: string; fromName: string; toId: string; amount: number; kind?: string }
interface BotDamagePayload { fromId: string; fromName: string; botId: number; amount: number }
interface BotKillPayload { botId: number; botName: string; tier: string; killerId: string; killerName: string }
interface HumanDeathPayload { victimId: string; victimName: string; killerId: string; killerName: string }
interface MatchEndPayload { winnerId: string; winnerName: string }

interface NetworkCallbacks {
  onPeers?: (peers: PeerInfo[], info: RoomInfo) => void;
  onStatus?: (info: RoomInfo) => void;
  onError?: (message: string) => void;
}

export function sanitizeRoom(raw: string | null | undefined, eraId: number): string {
  const clean = (raw ?? '').toLowerCase().replace(/[^a-z0-9-]/g, '').slice(0, 14);
  return clean || `era${eraId}`;
}

export function roomFromLocation(eraId: number): string {
  try {
    const params = new URLSearchParams(window.location.search);
    return sanitizeRoom(params.get('room'), eraId);
  } catch {
    return `era${eraId}`;
  }
}

export function inviteUrl(roomCode: string, eraId: number): string {
  try {
    const url = new URL(window.location.href);
    url.searchParams.set('era', String(eraId));
    url.searchParams.set('play', '1');
    url.searchParams.set('room', roomCode);
    return url.toString();
  } catch {
    return `?era=${eraId}&play=1&room=${encodeURIComponent(roomCode)}`;
  }
}

export function makePlayerId(): string {
  try {
    const existing = sessionStorage.getItem('rewynd.playerId');
    if (existing) return existing;
    const id = `p-${Math.random().toString(36).slice(2, 10)}${Date.now().toString(36).slice(-4)}`;
    sessionStorage.setItem('rewynd.playerId', id);
    return id;
  } catch {
    return `p-${Math.random().toString(36).slice(2, 12)}`;
  }
}

export class ArenaNetwork {
  private engine: RewyndGame;
  private room: string;
  private self: { id: string; name: string; joinedAt: number };
  private cb: NetworkCallbacks;
  private channel: RealtimeChannel | null = null;
  private timers: number[] = [];
  private peers: PeerInfo[] = [];
  private isHost = false;
  private presenceSynced = false;
  private connected = false;
  private outcomeSent = false;
  private lastPeerRefresh = 0;
  private peerKills = new Map<string, number>();
  private peerAlive = new Map<string, boolean>();
  private destroyed = false;

  constructor(engine: RewyndGame, room: string, self: { id: string; name: string }, callbacks: NetworkCallbacks) {
    this.engine = engine;
    this.room = room;
    this.self = { ...self, joinedAt: Date.now() };
    this.cb = callbacks;
  }

  info(): RoomInfo {
    return {
      code: this.room,
      online: Math.max(1, this.peers.length),
      connected: this.connected,
      isHost: this.isHost,
      configured: cloudConfigured,
    };
  }

  private emitPeers() {
    const now = Date.now();
    if (now - this.lastPeerRefresh < 350) return;
    this.lastPeerRefresh = now;
    const peers: PeerInfo[] = [
      { id: this.self.id, name: this.self.name, joinedAt: this.self.joinedAt, kills: this.engine.getLocalKills(), alive: true, isHost: this.isHost, isSelf: true },
      ...[...this.peerKills.entries()].map(([id, kills]) => {
        const base = this.peers.find((p) => p.id === id);
        return {
          id,
          name: base?.name ?? 'Player',
          joinedAt: base?.joinedAt ?? 0,
          kills,
          alive: this.peerAlive.get(id) ?? true,
          isHost: false,
          isSelf: false,
        };
      }),
    ];
    peers.sort((a, b) => Number(b.isHost) - Number(a.isHost) || b.kills - a.kills || a.name.localeCompare(b.name));
    this.cb.onPeers?.(peers, this.info());
  }

  private presencePayload(): PeerState {
    const transform = this.engine.getPlayerTransform();
    return {
      id: this.self.id,
      name: this.self.name,
      joinedAt: this.self.joinedAt,
      kills: this.engine.getLocalKills(),
      alive: transform.alive,
      x: transform.x,
      z: transform.z,
      yaw: transform.yaw,
    };
  }

  start() {
    if (!supabase) {
      this.cb.onStatus?.(this.info());
      this.cb.onPeers?.([{ id: this.self.id, name: this.self.name, joinedAt: this.self.joinedAt, kills: 0, alive: true, isHost: true, isSelf: true }], this.info());
      return;
    }
    const self = this.self;
    const channel = supabase.channel(`rewynd:room:${this.room}`, {
      config: { broadcast: { self: false, ack: false }, presence: { key: self.id } },
    });
    this.channel = channel;

    channel
      .on('broadcast', { event: 'hello' }, ({ payload }) => this.handlePeerPayload(payload as HelloPayload))
      .on('broadcast', { event: 'move' }, ({ payload }) => this.handlePeerPayload(payload as MovePayload))
      .on('broadcast', { event: 'damage' }, ({ payload }) => this.handleDamage(payload as DamagePayload))
      .on('broadcast', { event: 'botDamage' }, ({ payload }) => this.handleBotDamage(payload as BotDamagePayload))
      .on('broadcast', { event: 'botKill' }, ({ payload }) => this.engine.applyBotKill(payload as BotKillPayload))
      .on('broadcast', { event: 'humanDeath' }, ({ payload }) => {
        const p = payload as HumanDeathPayload;
        this.engine.registerHumanDeath(p.victimId, p.victimName, p.killerId, p.killerName);
        if (p.victimId !== self.id) {
          this.peerAlive.set(p.victimId, false);
          this.engine.markRemoteHumanDead(p.victimId);
        }
      })
      .on('broadcast', { event: 'world' }, ({ payload }) => {
        if (!this.isHost) this.engine.applyWorldSnapshot(payload as WorldSnapshot);
      })
      .on('broadcast', { event: 'matchEnd' }, ({ payload }) => {
        const p = payload as MatchEndPayload;
        if (p.winnerId === self.id) this.engine.forceMatchEnd(true);
        else this.engine.forceMatchEnd(false);
      })
      .on('presence', { event: 'sync' }, () => this.applyPresence())
      .on('presence', { event: 'join' }, () => this.applyPresence())
      .on('presence', { event: 'leave' }, () => this.applyPresence())
      .subscribe((status) => {
        if (this.destroyed) return;
        if (status === 'SUBSCRIBED') {
          this.connected = true;
          void channel.track(this.presencePayload());
          void channel.send({ type: 'broadcast', event: 'hello', payload: this.presencePayload() });
          this.cb.onStatus?.(this.info());
        } else if (status === 'CHANNEL_ERROR' || status === 'TIMED_OUT') {
          this.connected = false;
          this.cb.onError?.(status === 'TIMED_OUT' ? 'Arena relay timed out — playing solo.' : 'Arena relay unavailable — playing solo.');
          this.cb.onStatus?.(this.info());
        }
      });

    // Movement ping.
    this.timers.push(window.setInterval(() => {
      if (!this.connected || !this.channel) return;
      const payload = { ...this.presencePayload(), ...this.engine.getPlayerTransform(), kills: this.engine.getLocalKills() };
      void this.channel.send({ type: 'broadcast', event: 'move', payload });
    }, 95));

    // Host broadcasts the shared bot and storm simulation.
    this.timers.push(window.setInterval(() => {
      if (!this.connected || !this.channel || !this.isHost || !this.presenceSynced) return;
      void this.channel.send({ type: 'broadcast', event: 'world', payload: this.engine.getWorldSnapshot() });
      if (!this.outcomeSent && this.peers.length > 1) {
        const outcome = this.engine.getNetworkOutcome();
        if (outcome) {
          this.outcomeSent = true;
          void this.channel.send({
            type: 'broadcast',
            event: 'matchEnd',
            payload: { winnerId: outcome.winnerId, winnerName: outcome.winnerName } as MatchEndPayload,
          });
          this.engine.forceMatchEnd(outcome.winnerId === this.self.id);
        }
      }
    }, 110));

    // Presence heartbeat keeps the lobby and lobby list fresh.
    this.timers.push(window.setInterval(() => {
      if (!this.connected || !this.channel) return;
      void this.channel.track(this.presencePayload());
      this.emitPeers();
    }, 1000));
  }

  private handlePeerPayload(payload: PeerState) {
    if (!payload?.id || payload.id === this.self.id) return;
    if (!this.engine.hasRemoteHuman(payload.id)) {
      this.engine.upsertRemoteHuman({ id: payload.id, name: payload.name, x: payload.x, z: payload.z, yaw: payload.yaw, alive: payload.alive });
    } else {
      this.engine.updateRemoteHuman(payload.id, payload.x, payload.z, payload.yaw, payload.alive);
    }
    this.peerKills.set(payload.id, payload.kills ?? 0);
    this.peerAlive.set(payload.id, payload.alive);
    let peer = this.peers.find((p) => p.id === payload.id);
    if (!peer) {
      peer = { id: payload.id, name: payload.name, joinedAt: payload.joinedAt, kills: payload.kills ?? 0, alive: payload.alive, isHost: false, isSelf: false };
      this.peers.push(peer);
      this.emitPeers();
    } else {
      peer.name = payload.name;
      peer.kills = payload.kills ?? peer.kills;
      peer.alive = payload.alive;
    }
  }

  private applyPresence() {
    const channel = this.channel;
    if (!channel) return;
    const raw = channel.presenceState() as Record<string, PeerState[]>;
    const found: PeerState[] = [];
    for (const key of Object.keys(raw)) {
      for (const item of raw[key]) {
        if (item && item.id) found.push(item);
      }
    }
    if (!found.some((item) => item.id === this.self.id)) {
      found.push(this.presencePayload());
    }
    found.sort((a, b) => (a.joinedAt ?? 0) - (b.joinedAt ?? 0) || a.id.localeCompare(b.id));
    const hostId = found[0]?.id ?? this.self.id;
    const nextIsHost = hostId === this.self.id;
    if (nextIsHost !== this.isHost || !this.presenceSynced) {
      this.isHost = nextIsHost;
      this.presenceSynced = true;
      this.engine.setNetRole(this.isHost ? 'host' : 'client');
    }
    const nextPeers: PeerInfo[] = [];
    for (const state of found) {
      if (state.id === this.self.id) {
        nextPeers.push({
          id: state.id, name: this.self.name, joinedAt: state.joinedAt, kills: this.engine.getLocalKills(),
          alive: true, isHost: this.isHost, isSelf: true,
        });
        continue;
      }
      if (!this.engine.hasRemoteHuman(state.id)) {
        this.engine.upsertRemoteHuman({ id: state.id, name: state.name, x: state.x ?? 0, z: state.z ?? 0, yaw: state.yaw ?? 0, alive: state.alive ?? true });
      } else {
        this.engine.updateRemoteHuman(state.id, state.x ?? 0, state.z ?? 0, state.yaw ?? 0, state.alive ?? true);
      }
      this.peerKills.set(state.id, state.kills ?? 0);
      this.peerAlive.set(state.id, state.alive ?? true);
      nextPeers.push({
        id: state.id, name: state.name, joinedAt: state.joinedAt, kills: state.kills ?? 0,
        alive: state.alive ?? true, isHost: state.id === hostId, isSelf: false,
      });
    }
    // Drop avatars for players who left the room.
    const ids = new Set(found.map((s) => s.id));
    for (const id of this.engine.getRemoteHumanIds()) {
      if (!ids.has(id)) {
        this.engine.removeRemoteHuman(id);
        this.peerKills.delete(id);
        this.peerAlive.delete(id);
      }
    }
    this.peers = nextPeers.filter((p) => !p.isSelf).sort((a, b) => Number(b.isHost) - Number(a.isHost) || b.kills - a.kills || a.name.localeCompare(b.name));
    this.cb.onStatus?.(this.info());
    this.cb.onPeers?.([
      { id: this.self.id, name: this.self.name, joinedAt: this.self.joinedAt, kills: this.engine.getLocalKills(), alive: true, isHost: this.isHost, isSelf: true },
      ...this.peers,
    ], this.info());
    this.lastPeerRefresh = Date.now();
  }

  private send(event: string, payload: unknown) {
    if (!this.channel || !this.connected) return;
    void this.channel.send({ type: 'broadcast', event, payload });
  }

  sendHumanDamage(targetId: string, damage: number) {
    const rounded = Math.round(damage * 10) / 10;
    if (rounded <= 0) return;
    this.send('damage', {
      fromId: this.self.id, fromName: this.self.name, toId: targetId, amount: rounded, kind: 'human',
    } satisfies DamagePayload);
  }

  sendBotDamageHuman(targetId: string, damage: number, botName: string) {
    const rounded = Math.round(damage * 10) / 10;
    if (rounded <= 0) return;
    this.send('damage', {
      fromId: 'bot', fromName: botName, toId: targetId, amount: rounded, kind: 'bot',
    } satisfies DamagePayload);
  }

  sendBotDamage(botId: number, damage: number) {
    const rounded = Math.round(damage * 10) / 10;
    if (rounded <= 0) return;
    this.send('botDamage', {
      fromId: this.self.id, fromName: this.self.name, botId, amount: rounded,
    } satisfies BotDamagePayload);
  }

  broadcastBotKill(info: { botId: number; botName: string; tier: string; killerId: string; killerName: string }) {
    this.send('botKill', info satisfies BotKillPayload);
  }

  broadcastLocalDeath(killer: { id: string; name: string } | null) {
    const payload: HumanDeathPayload = {
      victimId: this.self.id,
      victimName: this.self.name,
      killerId: killer?.id ?? 'storm',
      killerName: killer?.name ?? 'The storm',
    };
    this.send('humanDeath', payload);
    void this.channel?.track({ ...this.presencePayload(), alive: false });
  }

  private handleDamage(payload: DamagePayload) {
    if (!payload || payload.toId !== this.self.id || payload.fromId === this.self.id) return;
    if (payload.kind === 'bot') this.engine.receiveDamage(payload.amount, payload.fromName);
    else this.engine.receiveDamageFromPlayer(payload.amount, payload.fromId, payload.fromName);
  }

  private handleBotDamage(payload: BotDamagePayload) {
    if (!this.isHost || !payload) return;
    this.engine.applyBotDamage(payload.botId, payload.amount, payload.fromId, payload.fromName);
  }

  disconnect() {
    this.destroyed = true;
    for (const timer of this.timers) window.clearInterval(timer);
    this.timers = [];
    if (this.channel && supabase) {
      void this.channel.untrack();
      void supabase.removeChannel(this.channel);
    }
    this.channel = null;
    this.connected = false;
  }
}
