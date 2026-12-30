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
}
