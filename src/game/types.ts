export type GameStatus = 'ready' | 'playing' | 'paused' | 'dead' | 'victory' | 'map';

export interface WeaponSnapshot {
  id: string;
  name: string;
  shortName: string;
  rarity: string;
  rarityColor: string;
  ammo: number;
  magazine: number;
  reserve: number;
  selected: boolean;
  reloading: boolean;
}

export interface GameSnapshot {
  status: GameStatus;
  health: number;
  shield: number;
  healthMax: number;
  shieldMax: number;
  level: number;
  eliminations: number;
  killsToLevel: number;
  weapons: WeaponSnapshot[];
  selectedWeapon: number;
  interaction: string;
  objective: string;
  objectiveProgress: number;
  doomHealth: number;
  doomActive: boolean;
  doomPhase: number;
  heraldHealth: number;
  heraldActive: boolean;
  commanderHealth: number;
  commanderActive: boolean;
  feed: string[];
  notification: string;
  notificationId: number;
  bossDefeated: number;
  defeatedIds: string[];
  openedCaches: number;
  totalCaches: number;
  playerX: number;
  playerZ: number;
  playerYaw: number;
  playerHealthChanged: number;
  gameTime: number;
}

export interface GameCallbacks {
  onSnapshot: (snapshot: GameSnapshot) => void;
  onPause: () => void;
  onMap: () => void;
  onLockError: () => void;
}

export interface MapMarker {
  id: string;
  label: string;
  subtitle: string;
  x: number;
  z: number;
  color: string;
  kind: 'boss' | 'loot' | 'city' | 'player';
}
