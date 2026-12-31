export type GamePhase = 'dropping' | 'playing' | 'paused' | 'victory' | 'eliminated';

export interface WeaponView {
  slot: number;
  name: string;
  kind: 'ar' | 'shotgun' | 'sniper';
  rarity: string;
  rarityColor: string;
  mag: number;
  magSize: number;
  reserve: number;
  active: boolean;
}

export interface FeedItem {
  id: number;
  text: string;
  tone: 'you' | 'info' | 'danger';
}

export interface DamagePopup {
  id: number;
  x: number;
  y: number;
  amount: number;
  kind: 'hit' | 'kill' | 'shield';
}

export interface HudState {
  phase: GamePhase;
  alive: number;
  total: number;
  kills: number;
  health: number;
  shield: number;
  maxShield: number;
  wood: number;
  reloading: number;
  reloadTotal: number;
  stormLabel: string;
  stormTime: number;
  stormOutside: boolean;
  stormPhase: number;
  weapons: WeaponView[];
  prompt: { key: string; label: string } | null;
  feed: FeedItem[];
  popups: DamagePopup[];
  hitSeq: number;
  hurtSeq: number;
  killSeq: number;
  dropProgress: number;
  placement: number;
  matchTime: number;
  muted: boolean;
  /** Active renderer backend, e.g. "WebGPU" or "WebGL2". */
  backend: string;
  /** Smoothed frames per second (for the performance chip). */
  fps: number;
}

export interface MatchResult {
  eraId: number;
  placement: number;
  kills: number;
  damage: number;
  won: boolean;
}

export interface EngineOptions {
  onState: (state: HudState) => void;
  onEnd: (result: MatchResult) => void;
  onToast?: (message: string) => void;
  muted: boolean;
  /* Optional multiplayer hooks. The arena falls back to solo play when unset. */
  onHumanShot?: (targetId: string, damage: number) => void;
  onBotShot?: (botId: number, damage: number) => void;
  onBotDamageHuman?: (targetId: string, damage: number, botName: string) => void;
  onBotKilled?: (info: { botId: number; botName: string; tier: string; killerId: string; killerName: string }) => void;
  onLocalDeath?: (killer: { id: string; name: string } | null) => void;
}

export interface RemoteHuman {
  id: string;
  name: string;
  x: number;
  z: number;
  yaw: number;
  targetX: number;
  targetZ: number;
  targetYaw: number;
  alive: boolean;
  group: import('three').Group;
  label?: import('three').Mesh;
  color: string;
}

export interface BotSnapshot {
  id: number;
  x: number;
  z: number;
  yaw: number;
  h: number;
  s: number;
  alive: boolean;
}

export interface StormSnapshot {
  phase: number;
  mode: 'wait' | 'shrink' | 'final';
  timer: number;
  radius: number;
  cx: number;
  cz: number;
  fromX: number;
  fromZ: number;
  fromR: number;
  toX: number;
  toZ: number;
  toR: number;
  dps: number;
  duration: number;
  warned: boolean;
}

export interface WorldSnapshot {
  storm: StormSnapshot;
  bots: BotSnapshot[];
}
