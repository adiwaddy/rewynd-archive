import * as THREE from 'three';
import { eraMapUrl, type Era } from '../data/eras';
import { GameAudio } from './audio';
import { rollBotTier, type BotTier } from './bots';
import type { DamagePopup, EngineOptions, FeedItem, GamePhase, HudState, MatchResult, RemoteHuman, StormSnapshot, WeaponView, WorldSnapshot } from './types';

interface GameRenderer {
  domElement: HTMLCanvasElement;
  shadowMap: { enabled: boolean; type?: THREE.ShadowMapType };
  outputColorSpace: THREE.ColorSpace;
  toneMapping: THREE.ToneMapping;
  toneMappingExposure: number;
  setPixelRatio(value: number): void;
  setSize(width: number, height: number, updateStyle?: boolean): void;
  render(scene: THREE.Scene, camera: THREE.Camera): void;
  dispose(): void;
}

/* ------------------------------------------------------------------ */
/*  Helpers & small data structures                                    */
/* ------------------------------------------------------------------ */

const TAU = Math.PI * 2;
const clamp = (v: number, lo: number, hi: number) => Math.max(lo, Math.min(hi, v));
const lerp = (a: number, b: number, t: number) => a + (b - a) * t;
const easeInOut = (t: number) => (t < 0.5 ? 2 * t * t : 1 - Math.pow(-2 * t + 2, 2) / 2);
const easeOut = (t: number) => 1 - Math.pow(1 - t, 3);

function mulberry32(seed: number) {
  let a = seed >>> 0;
  return () => {
    a |= 0;
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function disposeObject(root: THREE.Object3D) {
  root.traverse((child) => {
    const mesh = child as THREE.Mesh;
    if (mesh.geometry) mesh.geometry.dispose();
    const mat = mesh.material as THREE.Material | THREE.Material[] | undefined;
    if (Array.isArray(mat)) mat.forEach((m) => m.dispose());
    else if (mat) mat.dispose();
  });
}

interface CircleCollider { x: number; z: number; r: number; tree?: TreeObj }
interface BoxCollider { x: number; z: number; hx: number; hz: number; wall?: WallObj }
interface TreeObj { group: THREE.Group; x: number; z: number; alive: boolean; phase: number }
interface ChestObj {
  id: number; group: THREE.Group; lid: THREE.Group; beam: THREE.Mesh; x: number; z: number;
  opened: boolean; opening: number; phase: number;
}
type PickupKind = 'weapon' | 'shield' | 'med' | 'wood' | 'ammo';
type WeaponKind = 'ar' | 'shotgun' | 'sniper';
interface PickupObj {
  id: number; kind: PickupKind; group: THREE.Group; inner: THREE.Object3D; beam: THREE.Mesh;
  x: number; z: number; age: number; weaponKind?: WeaponKind; rarityIdx?: number; amount?: number;
  phase: number; collected: boolean;
}
interface WallObj {
  group: THREE.Group; material: THREE.MeshStandardMaterial; x: number; z: number; hx: number; hz: number;
  hp: number; maxHp: number; born: number;
}
interface WeaponBase {
  kind: WeaponKind; name: string; damage: number; mag: number; reserveMax: number; startReserve: number;
  reload: number; interval: number; spread: number; pellets: number; range: number; auto: boolean;
  falloff: boolean; ammoBox: number;
}
interface WeaponState {
  base: WeaponBase; rarityIdx: number; mag: number; reserve: number;
}
interface Tracer { line: THREE.Line; mat: THREE.LineBasicMaterial; life: number; max: number }
interface PopupInternal extends DamagePopup { t: number }
interface Bot {
  id: number; name: string; group: THREE.Group; bodyMat: THREE.MeshStandardMaterial; x: number; z: number;
  yaw: number; health: number; maxHealth: number; shield: number; maxShield: number; alive: boolean;
  target: number; // -1 none, 0 player, id+1 bot
  nextThink: number; nextShot: number; waypointX: number; waypointZ: number; waypointAt: number;
  speed: number; accuracy: number; damage: number; fireGap: number; range: number; strafe: number;
  forced: boolean; hitFlash: number; phase: number;
  tier: BotTier; label?: THREE.Mesh; nextBuildAt: number; lastHitAt: number;
  netX: number; netZ: number; netYaw: number;
}
interface CloudObj { group: THREE.Group; speed: number; baseX: number; span: number }

const WEAPON_BASE: WeaponBase[] = [
  {
    kind: 'ar', name: 'Pulse Rifle', damage: 19, mag: 30, reserveMax: 270, startReserve: 150, reload: 1.55,
    interval: 0.105, spread: 0.034, pellets: 1, range: 48, auto: true, falloff: false, ammoBox: 24,
  },
  {
    kind: 'shotgun', name: 'Scatter Cannon', damage: 11, mag: 6, reserveMax: 54, startReserve: 24, reload: 1.85,
    interval: 0.72, spread: 0.115, pellets: 7, range: 20, auto: false, falloff: true, ammoBox: 7,
  },
  {
    kind: 'sniper', name: 'Longshot', damage: 72, mag: 4, reserveMax: 32, startReserve: 12, reload: 2.1,
    interval: 1.1, spread: 0.006, pellets: 1, range: 78, auto: false, falloff: false, ammoBox: 4,
  },
];
const RARITY_NAMES = ['Common', 'Rare', 'Epic', 'Legendary'];
const RARITY_COLORS = ['#c3ccd4', '#4da3ff', '#b56bff', '#ffc83d'];
const RARITY_MULT = [1, 1.1, 1.22, 1.38];
const BOT_NAMES = [
  'kestrel', 'mossy', 'northstar', 'pebble', 'vaporwave', 'juniper', 'echoes', 'lowkey', 'sundial', 'tangerine',
  'quietfox', 'riven', 'halcyon', 'dusk', 'clover', 'orbit', 'moth', 'cobalt', 'saffron', 'pilot',
  'wavelength', 'ember', 'nimbus', 'rewind', 'comet', 'bramble', 'indigo', 'monsoon', 'pixel', 'solstice',
  'drift', 'aurelia', 'fable', 'koda', 'lumen', 'nyx', 'polaris', 'quill', 'rook', 'sonder', 'tundra', 'umbra',
];

export class RewyndGame {
  private readonly container: HTMLElement;
  private readonly era: Era;
  private readonly opts: EngineOptions;
  private readonly audio = new GameAudio();
  private readonly rng: () => number;
  private readonly lowPower: boolean;

  private renderer!: GameRenderer;
  private gpuMod: typeof import('three/webgpu') | null = null;
  private backend = 'WebGL2';
  private fps = 60;
  private fpsFrames = 0;
  private fpsTime = 0;
  private qualityLevel = 0;
  private basePixelRatio = 1.2;
  private grassMesh?: THREE.InstancedMesh;
  private scene!: THREE.Scene;
  private camera!: THREE.PerspectiveCamera;
  private raf = 0;
  private lastFrame = 0;
  private disposed = false;
  private resizeObserver?: ResizeObserver;

  /* match state */
  private phase: GamePhase = 'dropping';
  private phaseBeforePause: GamePhase = 'dropping';
  private dropT = 0;
  private readonly dropDuration = 2.3;
  private matchTime = 0;
  private kills = 0;
  private damageDealt = 0;
  private placement = 99;
  private aliveBots = 0;
  private ended = false;

  /* input */
  private keys = new Set<string>();
  private mouseNdc = new THREE.Vector2(0, -0.1);
  private aimPoint = new THREE.Vector3(0, 0, -8);
  private firing = false;
  private mouseDownAt = 0;

  /* player */
  private playerGroup!: THREE.Group;
  private playerGlider!: THREE.Group;
  private gunPivot!: THREE.Group;
  private muzzle!: THREE.Mesh;
  private muzzleTimer = 0;
  private px = 0;
  private pz = 0;
  private py = 0;
  private vy = 0;
  private grounded = true;
  private usedDoubleJump = false;
  private playerYaw = 0;
  private health = 100;
  private shield = 0;
  private maxShield = 100;
  private wood = 0;
  private lastDamageAt = -99;
  private weapons: WeaponState[] = [];
  private activeSlot = 0;
  private nextShotAt = 0;
  private reloadUntil = 0;
  private reloadStart = 0;
  private reloadTotal = 0;

  /* world */
  private buildingCols: BoxCollider[] = [];
  private wallCols: BoxCollider[] = [];
  private circleCols: CircleCollider[] = [];
  private walls: WallObj[] = [];
  private trees: TreeObj[] = [];
  private chests: ChestObj[] = [];
  private pickups: PickupObj[] = [];
  private bots: Bot[] = [];
  private tracers: Tracer[] = [];
  private clouds: CloudObj[] = [];
  private landmarkRing?: THREE.Mesh;
  private waterMat?: THREE.MeshStandardMaterial;
  private chestBeamMat!: THREE.MeshBasicMaterial;
  private woodBaseColor?: THREE.Color;
  private wallBaseColor!: THREE.Color;

  /* storm */
  private stormPhaseIdx = 0;
  private stormMode: 'wait' | 'shrink' | 'final' = 'wait';
  private stormTimer = 14;
  private stormRadius = 82;
  private stormCenterX = 0;
  private stormCenterZ = 0;
  private stormFromX = 0;
  private stormFromZ = 0;
  private stormFromR = 82;
  private stormToX = 0;
  private stormToZ = 0;
  private stormToR = 58;
  private stormDps = 1;
  private stormDuration = 13;
  private stormWall?: THREE.Mesh;
  private stormRing?: THREE.Mesh;
  private stormWarned = false;

  /* hud */
  private lastEmit = 0;
  private feed: Array<FeedItem & { t: number }> = [];
  private popups: PopupInternal[] = [];
  private feedSeq = 0;
  private popupSeq = 0;
  private hitSeq = 0;
  private hurtSeq = 0;
  private killSeq = 0;
  private muted: boolean;

  /* authentic season minimap */
  private minimapImage?: HTMLImageElement;

  /* multiplayer */
  private netClient = false;
  private localPlayerId = '';
  private localPlayerName = 'Player';
  private remoteHumans: RemoteHuman[] = [];
  private pendingKiller: { id: string; name: string } | null = null;

  /* camera fx */
  private shake = 0;
  private camPos = new THREE.Vector3();
  private camLook = new THREE.Vector3();
  private tmpV1 = new THREE.Vector3();
  private tmpV2 = new THREE.Vector3();
  private tmpV3 = new THREE.Vector3();
  private tmpColor = new THREE.Color();

  /** Creates the game and negotiates the best renderer (WebGPU first). */
  static async create(container: HTMLElement, era: Era, opts: EngineOptions): Promise<RewyndGame> {
    let renderer: GameRenderer | null = null;
    let backend = 'WebGL2';
    let gpuModule: typeof import('three/webgpu') | null = null;
    if (typeof navigator !== 'undefined' && 'gpu' in navigator) {
      try {
        const mod = await import('three/webgpu');
        const gpuRenderer = new mod.WebGPURenderer({ antialias: true, powerPreference: 'high-performance' });
        await gpuRenderer.init();
        const gpuBackend = gpuRenderer.backend as { isWebGPUBackend?: boolean } | undefined;
        renderer = gpuRenderer as unknown as GameRenderer;
        backend = gpuBackend?.isWebGPUBackend === false ? 'WebGL2' : 'WebGPU';
        gpuModule = mod;
      } catch (error) {
        console.warn('[Rewynd] WebGPU unavailable, falling back to WebGL2', error);
        renderer = null;
        gpuModule = null;
      }
    }
    if (!renderer) {
      renderer = new THREE.WebGLRenderer({ antialias: true, powerPreference: 'high-performance' }) as unknown as GameRenderer;
      backend = 'WebGL2';
    }
    return new RewyndGame(container, era, opts, renderer, backend, gpuModule);
  }

  constructor(container: HTMLElement, era: Era, opts: EngineOptions, renderer: GameRenderer, backend: string, gpuMod: typeof import('three/webgpu') | null = null) {
    this.container = container;
    this.era = era;
    this.opts = opts;
    this.muted = opts.muted;
    this.renderer = renderer;
    this.backend = backend;
    this.gpuMod = gpuMod;
    this.rng = mulberry32(9173 + era.id * 7919);
    const cores = navigator.hardwareConcurrency ?? 8;
    const memory = (navigator as Navigator & { deviceMemory?: number }).deviceMemory;
    this.lowPower = cores <= 8 || (memory !== undefined && memory <= 8);
    this.audio.setMuted(this.muted);
    const minimap = new Image();
    minimap.decoding = 'async';
    minimap.src = new URL(eraMapUrl(era), document.baseURI).href;
    this.minimapImage = minimap;
    this.buildScene();
    this.buildTerrain();
    this.buildWorld();
    this.buildPlayer();
    this.buildStorm();
    this.attachInput();
    this.emitHud(true);
  }

  /* ------------------------------------------------------------------ */
  /*  Public API                                                         */
  /* ------------------------------------------------------------------ */

  start() {
    if (this.phase === 'dropping') {
      this.audio.startAmbient();
      this.lastFrame = performance.now();
      this.camPos.set(this.px + 3.5, this.py + 11, this.pz + 13);
      this.camLook.set(this.px, this.py + 2, this.pz - 2);
      this.camera.position.copy(this.camPos);
      const loop = (now: number) => {
        if (this.disposed) return;
        this.raf = requestAnimationFrame(loop);
        const dt = Math.min(0.05, Math.max(0.001, (now - this.lastFrame) / 1000));
        this.lastFrame = now;
        this.frame(dt, now);
      };
      this.raf = requestAnimationFrame(loop);
    }
  }

  setPaused(paused: boolean) {
    if (paused) {
      if (this.phase === 'playing' || this.phase === 'dropping') {
        this.phaseBeforePause = this.phase;
        this.phase = 'paused';
        this.pausedAt = performance.now();
        this.keys.clear();
        this.firing = false;
        this.emitHud(true);
      }
    } else if (this.phase === 'paused') {
      const now = performance.now();
      const pauseMs = Math.max(0, now - this.pausedAt);
      this.phase = this.phaseBeforePause;
      this.lastFrame = now;
      if (this.reloadUntil > 0) this.reloadUntil += pauseMs;
      if (this.nextShotAt > 0) this.nextShotAt += pauseMs;
      const pauseSec = pauseMs / 1000;
      for (const bot of this.bots) {
        bot.nextThink += pauseSec;
        bot.nextShot += pauseSec;
        bot.waypointAt += pauseSec;
      }
      this.emitHud(true);
    }
  }

  private pausedAt = 0;

  isPaused() {
    return this.phase === 'paused';
  }

  setMuted(muted: boolean) {
    this.muted = muted;
    this.audio.setMuted(muted);
    this.emitHud(true);
  }

  getPhase() {
    return this.phase;
  }

  /** Rendered on a 2D canvas HUD element — cheap, crisp, and separate from WebGL. */
  drawMinimap(canvas: HTMLCanvasElement) {
    const ctx = canvas.getContext('2d');
    if (!ctx) return;
    const w = canvas.width;
    const h = canvas.height;
    const cx = w / 2;
    const cy = h / 2;
    const mapR = w * 0.47;
    const scale = mapR / 82;
    const X = (x: number) => cx + x * scale;
    const Y = (z: number) => cy + z * scale;
    ctx.clearRect(0, 0, w, h);
    ctx.save();
    ctx.beginPath();
    ctx.arc(cx, cy, mapR, 0, TAU);
    ctx.clip();
    ctx.fillStyle = '#0a2b39';
    ctx.fillRect(0, 0, w, h);
    const mapImg = this.minimapImage;
    if (mapImg && mapImg.complete && mapImg.naturalWidth > 0) {
      // The season's real island art, aligned to the playable area.
      ctx.drawImage(mapImg, cx - mapR, cy - mapR, mapR * 2, mapR * 2);
      const vignette = ctx.createRadialGradient(cx, cy, mapR * 0.58, cx, cy, mapR);
      vignette.addColorStop(0, 'rgba(0, 0, 0, 0)');
      vignette.addColorStop(1, 'rgba(0, 0, 0, 0.42)');
      ctx.fillStyle = vignette;
      ctx.fillRect(0, 0, w, h);
    } else {
      ctx.fillStyle = 'rgba(54, 120, 142, 0.6)';
      ctx.beginPath();
      ctx.arc(cx, cy, 86 * scale, 0, TAU);
      ctx.fill();
      ctx.fillStyle = this.era.ground;
      ctx.beginPath();
      ctx.arc(cx, cy, 81 * scale, 0, TAU);
      ctx.fill();
      ctx.fillStyle = 'rgba(0,0,0,0.16)';
      for (const p of this.poiPositions) {
        ctx.beginPath();
        ctx.arc(X(p.x), Y(p.z), 12 * scale, 0, TAU);
        ctx.fill();
      }
    }
    // Storm shading outside the playable circle.
    if (this.stormRadius > 0.6) {
      ctx.fillStyle = 'rgba(142, 72, 255, 0.42)';
      ctx.beginPath();
      ctx.rect(0, 0, w, h);
      ctx.arc(X(this.stormCenterX), Y(this.stormCenterZ), Math.max(0.5, this.stormRadius * scale), 0, TAU, true);
      ctx.fill('evenodd');
      ctx.strokeStyle = '#e3b4ff';
      ctx.lineWidth = 2.5;
      ctx.beginPath();
      ctx.arc(X(this.stormCenterX), Y(this.stormCenterZ), Math.max(0.5, this.stormRadius * scale), 0, TAU);
      ctx.stroke();
    }
    // Next safe zone.
    ctx.setLineDash([5, 5]);
    ctx.strokeStyle = this.era.accent2;
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.arc(X(this.stormToX), Y(this.stormToZ), Math.max(1, this.stormToR * scale), 0, TAU);
    ctx.stroke();
    ctx.setLineDash([]);
    // Chests.
    for (const chest of this.chests) {
      if (chest.opened) continue;
      ctx.fillStyle = this.era.accent2;
      ctx.beginPath();
      ctx.arc(X(chest.x), Y(chest.z), 2.6, 0, TAU);
      ctx.fill();
    }
    // Rivals, coloured by skill tier.
    for (const bot of this.bots) {
      if (!bot.alive) continue;
      ctx.fillStyle = bot.tier.color;
      ctx.beginPath();
      ctx.arc(X(bot.x), Y(bot.z), 3.1, 0, TAU);
      ctx.fill();
      ctx.strokeStyle = 'rgba(7,15,24,0.8)';
      ctx.lineWidth = 1;
      ctx.stroke();
    }
    // Online players.
    for (const human of this.remoteHumans) {
      if (!human.alive) continue;
      ctx.fillStyle = '#94deff';
      ctx.beginPath();
      ctx.arc(X(human.x), Y(human.z), 4, 0, TAU);
      ctx.fill();
      ctx.strokeStyle = '#071018';
      ctx.lineWidth = 1.5;
      ctx.stroke();
    }
    // Player arrow.
    const px = X(this.px);
    const py = Y(this.pz);
    const dx = Math.sin(this.playerYaw);
    const dy = Math.cos(this.playerYaw);
    const rx = -dy;
    const ry = dx;
    ctx.fillStyle = '#ff5368';
    ctx.strokeStyle = '#0b0d0c';
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.moveTo(px + dx * 10, py + dy * 10);
    ctx.lineTo(px - dx * 6 + rx * 6, py - dy * 6 + ry * 6);
    ctx.lineTo(px - dx * 3, py - dy * 3);
    ctx.lineTo(px - dx * 6 - rx * 6, py - dy * 6 - ry * 6);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();
    // Player sight line.
    ctx.strokeStyle = 'rgba(255,83,104,0.35)';
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    ctx.moveTo(px, py);
    ctx.lineTo(px + (this.aimPoint.x - this.px) * scale, py + (this.aimPoint.z - this.pz) * scale);
    ctx.stroke();
    ctx.restore();
    ctx.strokeStyle = 'rgba(255,255,255,0.28)';
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.arc(cx, cy, mapR, 0, TAU);
    ctx.stroke();
  }

  dispose() {
    if (this.disposed) return;
    this.disposed = true;
    cancelAnimationFrame(this.raf);
    this.audio.stopAmbient();
    window.removeEventListener('keydown', this.onKeyDown);
    window.removeEventListener('keyup', this.onKeyUp);
    window.removeEventListener('mousemove', this.onMouseMove);
    window.removeEventListener('resize', this.onResize);
    const canvas = this.renderer?.domElement;
    if (canvas) {
      canvas.removeEventListener('mousedown', this.onMouseDown);
      canvas.removeEventListener('mouseup', this.onMouseUp);
      canvas.removeEventListener('wheel', this.onWheel);
      canvas.removeEventListener('contextmenu', this.onContextMenu);
    }
    this.resizeObserver?.disconnect();
    if (this.scene) disposeObject(this.scene);
    this.renderer?.dispose();
    if (canvas?.parentElement === this.container) this.container.removeChild(canvas);
  }

  /* ------------------------------------------------------------------ */
  /*  Perks                                                              */
  /* ------------------------------------------------------------------ */

  private has(kind: Era['perk']['kinds'][number]) {
    return this.era.perk.kinds.includes(kind);
  }
  private lootLuck() {
    const map: Record<number, number> = { 0: 0, 1: 0.02, 2: 0.04, 3: 0.06, 4: 0.08, 5: 0.1, 6: 0.55, 7: 0.14, 8: 0.65, 9: 0.22, 10: 0.25, 11: 0.18, 12: 0.8, 13: 0.3, 14: 1 };
    return map[this.era.id] ?? 0;
  }
  private speedMult() {
    if (this.era.id === 4) return 1.18;
    if (this.era.id === 13) return 1.12;
    return 1;
  }
  private fireRateMult() {
    if (this.era.id === 9) return 1.2;
    if (this.era.id === 14) return 1.1;
    return 1;
  }
  private stormScale() {
    if (this.era.id === 10) return 1.2;
    if (this.era.id === 11) return 1.25;
    return 1;
  }
  private shieldRegenRate() {
    if (this.era.id === 11 || this.era.id === 14) return 3;
    if (this.era.id === 13) return 1.5;
    return 0;
  }
  private buildMult() {
    return this.has('buildTough') ? 2 : 1;
  }
  private woodMult() {
    return this.has('goldRush') ? 2 : 1;
  }
  private doubleJump() {
    return this.has('doubleJump');
  }
  private lowGravity() {
    return this.has('lowGravity');
  }

  /* ------------------------------------------------------------------ */
  /*  Small utilities                                                    */
  /* ------------------------------------------------------------------ */

  private addFeed(text: string, tone: FeedItem['tone']) {
    this.feedSeq += 1;
    this.feed.push({ id: this.feedSeq, text, tone, t: performance.now() });
    if (this.feed.length > 6) this.feed.shift();
  }

  private toast(message: string) {
    this.opts.onToast?.(message);
  }

  private projectToScreen(x: number, y: number, z: number): { x: number; y: number } {
    this.tmpV1.set(x, y, z).project(this.camera);
    return { x: (this.tmpV1.x * 0.5 + 0.5) * 100, y: (-this.tmpV1.y * 0.5 + 0.5) * 100 };
  }

  private addPopup(x: number, y: number, z: number, amount: number, kind: DamagePopup['kind']) {
    const screen = this.projectToScreen(x, y, z);
    this.popupSeq += 1;
    this.popups.push({ id: this.popupSeq, x: screen.x + (this.rng() - 0.5) * 3, y: screen.y, amount, kind, t: performance.now() });
    if (this.popups.length > 10) this.popups.shift();
  }

  private addTracer(from: THREE.Vector3, to: THREE.Vector3, color: string | number, life = 0.11, width = 1) {
    const geo = new THREE.BufferGeometry().setFromPoints([from.clone(), to.clone()]);
    const mat = new THREE.LineBasicMaterial({ color, transparent: true, opacity: 0.95, linewidth: width });
    const line = new THREE.Line(geo, mat);
    line.frustumCulled = false;
    this.scene.add(line);
    this.tracers.push({ line, mat, life: 0, max: life });
  }

  private shockwave(x: number, z: number, color: string) {
    const geo = new THREE.RingGeometry(0.3, 0.55, 24);
    const mat = new THREE.MeshBasicMaterial({ color, transparent: true, opacity: 0.8, side: THREE.DoubleSide, depthWrite: false });
    const mesh = new THREE.Mesh(geo, mat);
    mesh.rotation.x = -Math.PI / 2;
    mesh.position.set(x, 0.12, z);
    this.scene.add(mesh);
    const started = performance.now();
    const tick = () => {
      if (this.disposed) return;
      const p = (performance.now() - started) / 380;
      if (p >= 1) {
        this.scene.remove(mesh);
        geo.dispose();
        mat.dispose();
        return;
      }
      const s = 1 + p * 3.5;
      mesh.scale.setScalar(s);
      mat.opacity = 0.8 * (1 - p);
      requestAnimationFrame(tick);
    };
    requestAnimationFrame(tick);
  }

  /* ------------------------------------------------------------------ */
  /*  Scene, sky, terrain                                                */
  /* ------------------------------------------------------------------ */

  private buildScene() {
    const width = this.container.clientWidth || window.innerWidth;
    const height = this.container.clientHeight || window.innerHeight;
    this.basePixelRatio = Math.min(window.devicePixelRatio || 1, this.lowPower ? 1 : 1.25);
    this.renderer.setPixelRatio(this.basePixelRatio);
    this.renderer.setSize(width, height);
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = this.era.night ? 1.2 : 1.06;
    try {
      this.renderer.shadowMap.enabled = true;
      this.renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    } catch {
      /* WebGPU picks its own shadow mode */
    }
    const canvas = this.renderer.domElement;
    canvas.style.display = 'block';
    canvas.style.width = '100%';
    canvas.style.height = '100%';
    canvas.style.cursor = 'none';
    canvas.style.touchAction = 'none';
    canvas.setAttribute('aria-label', `${this.era.name} battle royale arena`);
    this.container.appendChild(canvas);

    this.scene = new THREE.Scene();
    this.scene.fog = new THREE.Fog(new THREE.Color(this.era.fog), 62, 185);
    this.camera = new THREE.PerspectiveCamera(55, width / height, 0.1, 520);
    this.scene.add(this.camera);
  }

  private buildSky() {
    const { era } = this;
    // Vertex-coloured dome: works identically on WebGPU and WebGL2.
    const skyGeo = new THREE.SphereGeometry(330, 28, 16);
    const skyTop = new THREE.Color(era.skyTop);
    const skyBottom = new THREE.Color(era.skyBottom);
    const skyTint = new THREE.Color();
    const skyPos = skyGeo.attributes.position;
    const skyColors = new Float32Array(skyPos.count * 3);
    for (let i = 0; i < skyPos.count; i++) {
      const h = Math.max(0, skyPos.getY(i) / 330);
      const t = Math.pow(h, 0.72);
      skyTint.copy(skyBottom).lerp(skyTop, t);
      skyColors[i * 3] = skyTint.r;
      skyColors[i * 3 + 1] = skyTint.g;
      skyColors[i * 3 + 2] = skyTint.b;
    }
    skyGeo.setAttribute('color', new THREE.BufferAttribute(skyColors, 3));
    const skyMat = new THREE.MeshBasicMaterial({ vertexColors: true, side: THREE.BackSide, depthWrite: false, fog: false });
    const sky = new THREE.Mesh(skyGeo, skyMat);
    sky.renderOrder = -10;
    this.scene.add(sky);

    // Sun / moon disc with a soft halo.
    const sunDir = new THREE.Vector3(era.night ? -0.45 : 0.55, era.night ? 0.62 : 0.48, -0.62).normalize();
    const sunPos = sunDir.clone().multiplyScalar(300);
    const sun = new THREE.Mesh(
      new THREE.SphereGeometry(era.night ? 9 : 13, 20, 16),
      new THREE.MeshBasicMaterial({ color: era.sun, fog: false }),
    );
    sun.position.copy(sunPos);
    this.scene.add(sun);
    const halo = new THREE.Mesh(
      new THREE.SphereGeometry(era.night ? 18 : 26, 20, 16),
      new THREE.MeshBasicMaterial({ color: era.sun, transparent: true, opacity: 0.14, fog: false, depthWrite: false }),
    );
    halo.position.copy(sunPos);
    this.scene.add(halo);

    if (era.night) {
      const starGeo = new THREE.BufferGeometry();
      const positions: number[] = [];
      for (let i = 0; i < 380; i++) {
        const theta = this.rng() * TAU;
        const h = 0.12 + this.rng() * 0.88;
        const r = Math.sqrt(1 - h * h);
        const radius = 280;
        positions.push(Math.cos(theta) * r * radius, h * radius, Math.sin(theta) * r * radius);
      }
      starGeo.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
      const stars = new THREE.Points(
        starGeo,
        new THREE.PointsMaterial({ color: '#ffffff', size: 1.7, sizeAttenuation: true, transparent: true, opacity: 0.78, fog: false, depthWrite: false }),
      );
      this.scene.add(stars);
    }

    // WebGPURenderer matches lights by constructor, so when WebGPU is active
    // the lights come from the same module as the renderer.
    const LightLib = (this.gpuMod as unknown as typeof THREE | null) ?? THREE;
    const hemi = new LightLib.HemisphereLight(new THREE.Color(era.skyBottom), new THREE.Color(era.ground2), era.night ? 1.35 : 1.55);
    this.scene.add(hemi);
    const amb = new LightLib.AmbientLight(new THREE.Color(era.fog), era.night ? 0.45 : 0.25);
    this.scene.add(amb);

    const sunLight = new LightLib.DirectionalLight(new THREE.Color(era.night ? '#cfd8ff' : era.sun), era.night ? 2.2 : 2.9);
    sunLight.position.set(sunDir.x * 70, 72, sunDir.z * 70);
    sunLight.castShadow = true;
    const mapSize = this.lowPower ? 1024 : 2048;
    sunLight.shadow.mapSize.set(mapSize, mapSize);
    sunLight.shadow.camera.left = -82;
    sunLight.shadow.camera.right = 82;
    sunLight.shadow.camera.top = 82;
    sunLight.shadow.camera.bottom = -82;
    sunLight.shadow.camera.near = 5;
    sunLight.shadow.camera.far = 190;
    sunLight.shadow.bias = -0.0006;
    sunLight.shadow.normalBias = 0.03;
    this.scene.add(sunLight);
    // Soft rim light from the opposite side keeps characters readable at night.
    const rim = new LightLib.DirectionalLight(new THREE.Color(era.accent), era.night ? 0.9 : 0.4);
    rim.position.set(-sunDir.x * 50, 26, -sunDir.z * 50);
    this.scene.add(rim);
  }

  private buildTerrain() {
    const { era } = this;
    this.buildSky();

    const water = new THREE.Mesh(
      new THREE.PlaneGeometry(620, 620, 1, 1),
      new THREE.MeshStandardMaterial({ color: era.water, roughness: 0.22, metalness: 0.35, emissive: new THREE.Color(era.water), emissiveIntensity: 0.12 }),
    );
    water.rotation.x = -Math.PI / 2;
    water.position.y = -0.62;
    water.receiveShadow = false;
    this.waterMat = water.material as THREE.MeshStandardMaterial;
    this.scene.add(water);

    // Shallow-water halo around the island.
    const shallow = new THREE.Mesh(
      new THREE.RingGeometry(83, 98, 72),
      new THREE.MeshBasicMaterial({ color: new THREE.Color(era.water).lerp(new THREE.Color('#ffffff'), 0.35), transparent: true, opacity: 0.55, side: THREE.DoubleSide }),
    );
    shallow.rotation.x = -Math.PI / 2;
    shallow.position.y = -0.56;
    this.scene.add(shallow);

    // Beach ring.
    const beach = new THREE.Mesh(
      new THREE.CircleGeometry(86, 72),
      new THREE.MeshStandardMaterial({ color: new THREE.Color(era.ground2).lerp(new THREE.Color('#f1dfae'), 0.55), roughness: 1 }),
    );
    beach.rotation.x = -Math.PI / 2;
    beach.position.y = -0.28;
    beach.receiveShadow = true;
    this.scene.add(beach);

    // Main island disc with subtle flat-shaded patchwork for depth.
    const land = new THREE.Mesh(
      new THREE.CircleGeometry(82, 64),
      new THREE.MeshStandardMaterial({ color: era.ground, roughness: 0.96 }),
    );
    land.rotation.x = -Math.PI / 2;
    land.position.y = 0;
    land.receiveShadow = true;
    this.scene.add(land);

    // Gentle concentric colour bands keep the ground from looking flat.
    const bandColors = [era.ground2, new THREE.Color(era.ground).lerp(new THREE.Color(era.foliage), 0.25).getStyle(), era.ground, era.ground2];
    for (let i = 0; i < 18; i++) {
      const angle = this.rng() * TAU;
      const radius = 16 + this.rng() * 56;
      const patch = new THREE.Mesh(
        new THREE.CircleGeometry(3 + this.rng() * 7, 7),
        new THREE.MeshStandardMaterial({ color: bandColors[i % bandColors.length], roughness: 1, transparent: true, opacity: 0.42, depthWrite: false }),
      );
      patch.rotation.x = -Math.PI / 2;
      patch.rotation.z = this.rng() * TAU;
      patch.position.set(Math.cos(angle) * radius, 0.012, Math.sin(angle) * radius);
      patch.receiveShadow = true;
      this.scene.add(patch);
    }

    // Distant mountain silhouettes.
    const mountainMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color(era.fog).lerp(new THREE.Color(era.ground2), 0.45),
      roughness: 1,
      flatShading: true,
    });
    for (let i = 0; i < 14; i++) {
      const angle = (i / 14) * TAU + (this.rng() - 0.5) * 0.22;
      const dist = 128 + this.rng() * 48;
      const height = 18 + this.rng() * 34;
      const radius = 15 + this.rng() * 15;
      const mountain = new THREE.Mesh(new THREE.ConeGeometry(radius, height, 5 + Math.floor(this.rng() * 2)), mountainMat);
      mountain.position.set(Math.cos(angle) * dist, height / 2 - 2.5, Math.sin(angle) * dist);
      mountain.rotation.y = this.rng() * TAU;
      this.scene.add(mountain);
      if (this.rng() > 0.45) {
        const cap = new THREE.Mesh(
          new THREE.ConeGeometry(radius * 0.34, height * 0.3, 5),
          new THREE.MeshStandardMaterial({ color: era.night ? era.accent : '#f4f8fb', roughness: 1, flatShading: true }),
        );
        cap.position.set(mountain.position.x, height * 0.85 - 2.5, mountain.position.z);
        cap.rotation.y = mountain.rotation.y;
        this.scene.add(cap);
      }
    }

    // Low-poly cloud clusters.
    const cloudMat = new THREE.MeshStandardMaterial({ color: era.night ? '#8c86c9' : '#ffffff', roughness: 1, transparent: true, opacity: era.night ? 0.28 : 0.55, flatShading: true, fog: false });
    for (let i = 0; i < 9; i++) {
      const group = new THREE.Group();
      const puffs = 3 + Math.floor(this.rng() * 3);
      for (let p = 0; p < puffs; p++) {
        const puff = new THREE.Mesh(new THREE.DodecahedronGeometry(1, 0), cloudMat);
        puff.position.set((p - puffs / 2) * 4.6 + this.rng() * 1.4, this.rng() * 1.4, this.rng() * 2.2);
        puff.scale.set(5 + this.rng() * 3.5, 2.1 + this.rng() * 1.3, 3.2 + this.rng() * 1.8);
        group.add(puff);
      }
      const bx = -120 + this.rng() * 240;
      group.position.set(bx, 34 + this.rng() * 18, -110 + this.rng() * 200);
      this.scene.add(group);
      this.clouds.push({ group, speed: 0.7 + this.rng() * 1.1, baseX: bx, span: 260 });
    }

    // Sparse low-poly grass tufts add life without hurting frame rate.
    // Uses its own RNG so the shared bot roster stays identical on every device.
    const grassRng = mulberry32(4301 + era.id * 131);
    const grassCount = this.lowPower ? 240 : 520;
    const grassGeo = new THREE.ConeGeometry(0.11, 0.62, 3);
    const grassMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color(era.foliage2).lerp(new THREE.Color(era.ground), 0.35),
      roughness: 1,
      flatShading: true,
    });
    const grass = new THREE.InstancedMesh(grassGeo, grassMat, grassCount);
    const dummy = new THREE.Object3D();
    let placed = 0;
    for (let i = 0; i < grassCount * 2 && placed < grassCount; i++) {
      const angle = grassRng() * TAU;
      const radius = Math.sqrt(grassRng()) * 74;
      const gx = Math.cos(angle) * radius;
      const gz = Math.sin(angle) * radius;
      if (Math.hypot(gx, gz) < 9) continue;
      dummy.position.set(gx, 0.28, gz);
      dummy.rotation.set((grassRng() - 0.5) * 0.25, grassRng() * TAU, (grassRng() - 0.5) * 0.25);
      const s = 0.65 + grassRng() * 0.85;
      dummy.scale.set(s, s * (0.8 + grassRng() * 0.7), s);
      dummy.updateMatrix();
      grass.setMatrixAt(placed, dummy.matrix);
      placed++;
    }
    grass.instanceMatrix.needsUpdate = true;
    grass.frustumCulled = false;
    this.grassMesh = grass;
    this.scene.add(grass);
  }

  /* ------------------------------------------------------------------ */
  /*  World generation                                                   */
  /* ------------------------------------------------------------------ */

  private poiPositions: Array<{ x: number; z: number; name: string }> = [];
  private playerSpawn = { x: 0, z: 24 };

  private buildWorld() {
    const { era, rng } = this;
    this.woodBaseColor = new THREE.Color(era.id === 7 ? '#8c6849' : '#b6844b');
    this.wallBaseColor = this.woodBaseColor.clone();

    this.chestBeamMat = new THREE.MeshBasicMaterial({ color: era.accent2, transparent: true, opacity: 0.24, depthWrite: false, side: THREE.DoubleSide });

    // POI layout: one civic centre and four outer settlements.
    const startAngle = (era.id * 1.37 + 0.4) % TAU;
    this.poiPositions = [{ x: 0, z: 0, name: era.pois[0] }];
    for (let i = 1; i < 5; i++) {
      const angle = startAngle + ((i - 1) / 4) * TAU + (rng() - 0.5) * 0.35;
      const dist = 42 + (rng() - 0.5) * 5;
      this.poiPositions.push({ x: Math.cos(angle) * dist, z: Math.sin(angle) * dist, name: era.pois[i] });
    }

    // Player lands in the quiet ring between the centre and the outer settlements.
    const spawnAngle = startAngle + Math.PI / 4 + 0.2;
    this.playerSpawn = { x: Math.cos(spawnAngle) * 26, z: Math.sin(spawnAngle) * 26 };

    const centre = this.poiPositions[0];
    this.buildCentrePoi(centre.x, centre.z);
    for (let i = 1; i < this.poiPositions.length; i++) {
      const p = this.poiPositions[i];
      this.buildOuterPoi(p.x, p.z, i);
    }

    // Rocks.
    let rockTries = 0;
    while (this.circleCols.length < 24 && rockTries < 220) {
      rockTries += 1;
      const angle = rng() * TAU;
      const dist = 14 + rng() * 58;
      const x = Math.cos(angle) * dist;
      const z = Math.sin(angle) * dist;
      if (this.nearPoi(x, z, 12.5) || this.insideAnyBox(x, z, 2.2)) continue;
      if (Math.hypot(x - this.playerSpawn.x, z - this.playerSpawn.z) < 5) continue;
      const scale = 0.75 + rng() * 0.75;
      const rock = new THREE.Mesh(
        new THREE.DodecahedronGeometry(1.25 * scale, 0),
        new THREE.MeshStandardMaterial({
          color: new THREE.Color(era.fog).lerp(new THREE.Color(era.ground2), 0.5 + rng() * 0.25),
          roughness: 1,
          flatShading: true,
        }),
      );
      rock.scale.set(1, 0.72 + rng() * 0.25, 0.86 + rng() * 0.22);
      rock.rotation.set(rng() * 0.4, rng() * TAU, rng() * 0.25);
      rock.position.set(x, 0.72 * scale, z);
      rock.castShadow = true;
      rock.receiveShadow = true;
      this.scene.add(rock);
      this.circleCols.push({ x, z, r: 1.05 * scale });
    }

    // Trees fill the green belts between settlements.
    let treeTries = 0;
    const targetTrees = this.lowPower ? 72 : 98;
    while (this.trees.length + this.circleCols.length < 24 + targetTrees && treeTries < 1800) {
      treeTries += 1;
      const angle = rng() * TAU;
      const dist = 11 + Math.sqrt(rng()) * 63;
      const x = Math.cos(angle) * dist;
      const z = Math.sin(angle) * dist;
      if (Math.hypot(x, z) > 75.5) continue;
      if (this.nearPoi(x, z, 14.5)) continue;
      if (Math.hypot(x - this.playerSpawn.x, z - this.playerSpawn.z) < 8) continue;
      if (this.insideAnyBox(x, z, 2.2)) continue;
      if (this.circleCols.some((c) => Math.hypot(c.x - x, c.z - z) < 2.4)) continue;
      if (this.chests.some((c) => Math.hypot(c.x - x, c.z - z) < 2.2)) continue;
      this.addTree(x, z, 0.86 + rng() * 0.42);
    }

    // Extra chests for generous eras spawn around settlements in open ground.
    let extraChests = Math.round((era.loot - 1) * 6);
    let extraTries = 0;
    while (extraChests > 0 && extraTries < 120) {
      extraTries += 1;
      const p = this.poiPositions[Math.floor(rng() * this.poiPositions.length)];
      const angle = rng() * TAU;
      const radius = 8.5 + rng() * 1.8;
      const x = p.x + Math.cos(angle) * radius;
      const z = p.z + Math.sin(angle) * radius;
      if (Math.hypot(x, z) > 77 || this.insideAnyBox(x, z, 1.4)) continue;
      if (this.chests.some((c) => Math.hypot(c.x - x, c.z - z) < 3)) continue;
      if (this.circleCols.some((c) => Math.hypot(c.x - x, c.z - z) < 2)) continue;
      this.addChest(x, z);
      extraChests -= 1;
    }
  }

  private nearPoi(x: number, z: number, dist: number) {
    return this.poiPositions.some((p) => Math.hypot(p.x - x, p.z - z) < dist);
  }

  private insideAnyBox(x: number, z: number, pad = 0) {
    return this.buildingCols.some((b) => Math.abs(x - b.x) < b.hx + pad && Math.abs(z - b.z) < b.hz + pad);
  }

  private mixColor(hex: string, target: string, t: number) {
    return new THREE.Color(hex).lerp(new THREE.Color(target), t);
  }

  private addBuilding(x: number, z: number, w: number, h: number, d: number, rotated: boolean, style: number) {
    const { era } = this;
    const group = new THREE.Group();
    group.position.set(x, 0, z);
    if (rotated) group.rotation.y = Math.PI / 2;
    const palette = [
      this.mixColor(era.accent, '#f3e9d6', 0.72),
      this.mixColor(era.ground2, '#caa879', 0.58),
      this.mixColor(era.fog, '#d9d2c5', 0.55),
    ];
    const wallColor = palette[style % palette.length];
    const trimmed = new THREE.Color(wallColor).multiplyScalar(era.night ? 0.66 : 0.93);
    const body = new THREE.Mesh(
      new THREE.BoxGeometry(w, h, d),
      new THREE.MeshStandardMaterial({ color: wallColor, roughness: 0.9 }),
    );
    body.position.y = h / 2;
    body.castShadow = true;
    body.receiveShadow = true;
    group.add(body);

    const roofColor = this.mixColor(era.accent2, era.panel, 0.42);
    const roofH = 1.45 + (style % 2) * 0.5;
    const roof = new THREE.Mesh(
      new THREE.ConeGeometry(Math.hypot(w, d) * 0.535, roofH, 4),
      new THREE.MeshStandardMaterial({ color: roofColor, roughness: 0.82, flatShading: true }),
    );
    roof.rotation.y = Math.PI / 4;
    roof.position.y = h + roofH / 2 - 0.04;
    roof.castShadow = true;
    group.add(roof);

    const trim = new THREE.Mesh(
      new THREE.BoxGeometry(w + 0.16, 0.22, d + 0.16),
      new THREE.MeshStandardMaterial({ color: trimmed, roughness: 0.9 }),
    );
    trim.position.y = h - 0.11;
    group.add(trim);

    const door = new THREE.Mesh(
      new THREE.BoxGeometry(0.95, 1.75, 0.08),
      new THREE.MeshStandardMaterial({ color: trimmed.clone().multiplyScalar(0.55), roughness: 0.9 }),
    );
    door.position.set(0, 0.875, d / 2 + 0.045);
    group.add(door);

    const windowMat = new THREE.MeshStandardMaterial({
      color: era.night ? era.accent2 : era.accent,
      emissive: new THREE.Color(era.night ? era.accent2 : era.accent),
      emissiveIntensity: era.night ? 2.2 : 0.35,
      roughness: 0.35,
    });
    for (const side of [-1, 1]) {
      const win = new THREE.Mesh(new THREE.BoxGeometry(0.9, 0.95, 0.06), windowMat);
      win.position.set(side * (w * 0.3), h * 0.58, d / 2 + 0.05);
      group.add(win);
    }
    // A small awning adds silhouette variety.
    const awning = new THREE.Mesh(
      new THREE.BoxGeometry(Math.min(w * 0.8, 3.2), 0.12, 0.95),
      new THREE.MeshStandardMaterial({ color: new THREE.Color(roofColor).lerp(new THREE.Color('#ffffff'), 0.25), roughness: 0.8 }),
    );
    awning.position.set(0, 2.35, d / 2 + 0.48);
    awning.rotation.x = 0.18;
    group.add(awning);

    this.scene.add(group);
    this.buildingCols.push({
      x, z, hx: rotated ? d / 2 : w / 2, hz: rotated ? w / 2 : d / 2,
    });
  }

  private buildCentrePoi(cx: number, cz: number) {
    const { era } = this;
    const pad = new THREE.Mesh(
      new THREE.CircleGeometry(14.5, 36),
      new THREE.MeshStandardMaterial({ color: era.ground2, roughness: 1, transparent: true, opacity: 0.86, depthWrite: false }),
    );
    pad.rotation.x = -Math.PI / 2;
    pad.position.set(cx, 0.018, cz);
    pad.receiveShadow = true;
    this.scene.add(pad);

    // The Era Spire: a glowing landmark visible from anywhere on the island.
    const spireX = cx;
    const spireZ = cz;
    const base = new THREE.Mesh(
      new THREE.BoxGeometry(5.4, 13.5, 5.4),
      new THREE.MeshStandardMaterial({ color: new THREE.Color(era.panel).lerp(new THREE.Color(era.accent), 0.2), roughness: 0.65, metalness: 0.15 }),
    );
    base.position.set(spireX, 6.75, spireZ);
    base.castShadow = true;
    base.receiveShadow = true;
    this.scene.add(base);
    for (let i = 0; i < 4; i++) {
      const band = new THREE.Mesh(
        new THREE.BoxGeometry(5.66, 0.22, 5.66),
        new THREE.MeshStandardMaterial({ color: era.accent, emissive: new THREE.Color(era.accent), emissiveIntensity: 1.6 }),
      );
      band.position.set(spireX, 2.2 + i * 3.3, spireZ);
      this.scene.add(band);
    }
    const crown = new THREE.Mesh(
      new THREE.OctahedronGeometry(2.2, 0),
      new THREE.MeshStandardMaterial({ color: era.accent2, emissive: new THREE.Color(era.accent2), emissiveIntensity: 1.25, roughness: 0.25, flatShading: true }),
    );
    crown.position.set(spireX, 17.3, spireZ);
    crown.castShadow = true;
    this.scene.add(crown);
    this.landmarkRing = crown as unknown as THREE.Mesh;
    const orbit = new THREE.Mesh(
      new THREE.TorusGeometry(3.5, 0.12, 8, 48),
      new THREE.MeshStandardMaterial({ color: era.accent, emissive: new THREE.Color(era.accent), emissiveIntensity: 1.5 }),
    );
    orbit.position.set(spireX, 17.3, spireZ);
    orbit.rotation.x = Math.PI / 2.35;
    orbit.name = 'era-orbit';
    this.scene.add(orbit);
    this.landmarkRing = orbit;
    this.buildingCols.push({ x: spireX, z: spireZ, hx: 2.7, hz: 2.7 });

    this.addBuilding(cx - 8.2, cz - 3.8, 5.2, 3.7, 4.6, false, 0);
    this.addBuilding(cx + 7.6, cz + 5.4, 4.6, 4.5, 5.6, true, 1);
    this.addBuilding(cx + 7.4, cz - 6.6, 4.4, 3.2, 4.2, false, 2);
    this.addChest(cx - 7.6, cz + 6.6);
    this.addChest(cx - 10.8, cz + 2.6);

    // Decorative banners flanking the spire.
    for (const side of [-1, 1]) {
      const pole = new THREE.Mesh(new THREE.CylinderGeometry(0.08, 0.1, 5.6, 6), new THREE.MeshStandardMaterial({ color: '#d8d4c8', metalness: 0.4, roughness: 0.5 }));
      pole.position.set(spireX + side * 4.8, 2.8, spireZ + 4.4);
      this.scene.add(pole);
      const flag = new THREE.Mesh(
        new THREE.PlaneGeometry(1.6, 2.1),
        new THREE.MeshStandardMaterial({ color: side < 0 ? era.accent : era.accent2, side: THREE.DoubleSide, roughness: 0.8, emissive: new THREE.Color(side < 0 ? era.accent : era.accent2), emissiveIntensity: 0.25 }),
      );
      flag.position.set(spireX + side * 4.8 + 0.82, 4.45, spireZ + 4.4);
      this.scene.add(flag);
    }
  }

  private buildOuterPoi(cx: number, cz: number, seed: number) {
    const { era, rng } = this;
    const pad = new THREE.Mesh(
      new THREE.CircleGeometry(13.2, 32),
      new THREE.MeshStandardMaterial({ color: era.ground2, roughness: 1, transparent: true, opacity: 0.84, depthWrite: false }),
    );
    pad.rotation.x = -Math.PI / 2;
    pad.position.set(cx, 0.018, cz);
    pad.receiveShadow = true;
    this.scene.add(pad);

    // Local frame rotated toward the centre keeps every settlement legible from the middle.
    const toward = Math.atan2(-cx, -cz);
    const cos = Math.cos(toward);
    const sin = Math.sin(toward);
    const place = (lx: number, lz: number) => ({ x: cx + lx * cos + lz * sin, z: cz - lx * sin + lz * cos });

    const b1 = place(-5.6, -4.6);
    this.addBuilding(b1.x, b1.z, 5.6, 3.8 + (seed % 2) * 0.5, 4.6, false, seed);
    const b2 = place(5.4, -4.2);
    this.addBuilding(b2.x, b2.z, 4.6, 4.4, 5.4, true, seed + 1);
    const b3 = place(-0.5, 5.3);
    this.addBuilding(b3.x, b3.z, 4.8, 3.3, 4.2, false, seed + 2);

    const c1 = place(0.3, -8.3);
    this.addChest(c1.x, c1.z);
    const c2 = place(8.2, 0.2);
    this.addChest(c2.x, c2.z);

    // Market stalls / crates for a lived-in feel.
    for (let i = 0; i < 3; i++) {
      const pos = place(7.2 + (rng() - 0.5) * 2.4, 6.2 + (rng() - 0.5) * 2.4);
      const crate = new THREE.Mesh(
        new THREE.BoxGeometry(1.1, 1.0, 1.1),
        new THREE.MeshStandardMaterial({ color: this.mixColor(era.ground2, '#c8955a', 0.5), roughness: 0.9 }),
      );
      crate.position.set(pos.x, 0.5, pos.z);
      crate.rotation.y = rng() * TAU;
      crate.castShadow = true;
      crate.receiveShadow = true;
      this.scene.add(crate);
    }
  }

  private addChest(x: number, z: number) {
    const { era } = this;
    const group = new THREE.Group();
    group.position.set(x, 0, z);

    const bodyMat = new THREE.MeshStandardMaterial({ color: era.accent2, roughness: 0.45, metalness: 0.35, emissive: new THREE.Color(era.accent2), emissiveIntensity: 0.35 });
    const trimMat = new THREE.MeshStandardMaterial({ color: '#3b2a1c', roughness: 0.55, metalness: 0.3 });
    const ironMat = new THREE.MeshStandardMaterial({ color: '#f0e6c9', roughness: 0.3, metalness: 0.6 });

    const base = new THREE.Mesh(new THREE.BoxGeometry(1.15, 0.6, 0.78), bodyMat);
    base.position.y = 0.34;
    base.castShadow = true;
    group.add(base);
    for (const side of [-1, 1]) {
      const strap = new THREE.Mesh(new THREE.BoxGeometry(0.14, 0.62, 0.82), trimMat);
      strap.position.set(side * 0.36, 0.34, 0);
      group.add(strap);
    }
    const lid = new THREE.Group();
    lid.position.set(0, 0.64, -0.39);
    const lidMesh = new THREE.Mesh(new THREE.BoxGeometry(1.18, 0.32, 0.8), bodyMat);
    lidMesh.position.set(0, 0.14, 0.4);
    lidMesh.castShadow = true;
    lid.add(lidMesh);
    const latch = new THREE.Mesh(new THREE.BoxGeometry(0.22, 0.26, 0.1), ironMat);
    latch.position.set(0, 0.04, 0.82);
    lid.add(latch);
    group.add(lid);

    const ring = new THREE.Mesh(
      new THREE.RingGeometry(0.85, 1.0, 28),
      new THREE.MeshBasicMaterial({ color: era.accent2, transparent: true, opacity: 0.55, side: THREE.DoubleSide, depthWrite: false }),
    );
    ring.rotation.x = -Math.PI / 2;
    ring.position.y = 0.035;
    group.add(ring);

    const beam = new THREE.Mesh(new THREE.CylinderGeometry(0.38, 0.6, 3.2, 12, 1, true), this.chestBeamMat);
    beam.position.y = 2.3;
    group.add(beam);

    this.scene.add(group);
    this.chests.push({ id: this.chests.length + 1, group, lid, beam, x, z, opened: false, opening: 0, phase: this.rng() * TAU });
  }

  private addTree(x: number, z: number, scale: number) {
    const { era } = this;
    const group = new THREE.Group();
    group.position.set(x, 0, z);
    group.scale.setScalar(scale);

    const trunkMat = new THREE.MeshStandardMaterial({ color: this.mixColor(era.ground2, '#6d4b33', 0.66), roughness: 1 });
    const trunk = new THREE.Mesh(new THREE.CylinderGeometry(0.3, 0.46, 2.5, 6), trunkMat);
    trunk.position.y = 1.25;
    trunk.castShadow = true;
    trunk.receiveShadow = true;
    group.add(trunk);

    const leafA = new THREE.MeshStandardMaterial({ color: era.foliage, roughness: 0.95, flatShading: true });
    const leafB = new THREE.MeshStandardMaterial({ color: era.foliage2, roughness: 0.95, flatShading: true });
    const snowy = era.id === 7;
    if (snowy) {
      for (let i = 0; i < 3; i++) {
        const cone = new THREE.Mesh(new THREE.ConeGeometry(2.15 - i * 0.45, 2.2, 7), i === 2 ? leafB : leafA);
        cone.position.y = 2.9 + i * 1.28;
        cone.castShadow = true;
        group.add(cone);
      }
    } else {
      const crown = new THREE.Mesh(new THREE.IcosahedronGeometry(2.0, 0), leafA);
      crown.position.y = 3.85;
      crown.rotation.set(this.rng() * 0.5, this.rng() * TAU, this.rng() * 0.35);
      crown.castShadow = true;
      group.add(crown);
      const crownB = new THREE.Mesh(new THREE.IcosahedronGeometry(1.25, 0), leafB);
      crownB.position.set(0.95, 4.65, 0.25);
      crownB.rotation.set(this.rng(), this.rng() * TAU, this.rng());
      crownB.castShadow = true;
      group.add(crownB);
      if (era.id >= 9) {
        const crownC = new THREE.Mesh(new THREE.IcosahedronGeometry(0.9, 0), leafB);
        crownC.position.set(-1.0, 4.25, -0.35);
        group.add(crownC);
      }
    }
    this.scene.add(group);
    const tree: TreeObj = { group, x, z, alive: true, phase: this.rng() * TAU };
    this.trees.push(tree);
    this.circleCols.push({ x, z, r: 0.62 * scale, tree });
  }

  private makeNameplate(name: string, sub: string, color: string) {
    const canvas = document.createElement('canvas');
    canvas.width = 512;
    canvas.height = 128;
    const ctx = canvas.getContext('2d');
    if (ctx) {
      ctx.clearRect(0, 0, 512, 128);
      ctx.fillStyle = 'rgba(7, 15, 24, 0.78)';
      ctx.beginPath();
      ctx.roundRect(16, 22, 480, 84, 20);
      ctx.fill();
      ctx.strokeStyle = color;
      ctx.lineWidth = 4;
      ctx.stroke();
      ctx.fillStyle = color;
      ctx.beginPath();
      ctx.roundRect(34, 40, 10, 48, 5);
      ctx.fill();
      ctx.fillStyle = '#f2f8ff';
      ctx.font = '700 38px Inter, Arial, sans-serif';
      ctx.textBaseline = 'middle';
      ctx.textAlign = 'left';
      const label = name.length > 13 ? name.slice(0, 12) + '…' : name;
      ctx.fillText(label, 66, 62);
      const nameWidth = Math.min(230, ctx.measureText(label).width);
      ctx.font = '700 26px Inter, Arial, sans-serif';
      ctx.fillStyle = color;
      ctx.fillText(sub.toUpperCase(), Math.min(430, 76 + nameWidth), 63);
    }
    const texture = new THREE.CanvasTexture(canvas);
    texture.colorSpace = THREE.SRGBColorSpace;
    const material = new THREE.MeshBasicMaterial({ map: texture, transparent: true, depthWrite: false, fog: false, toneMapped: false });
    const mesh = new THREE.Mesh(new THREE.PlaneGeometry(3.5, 0.875), material);
    mesh.renderOrder = 5;
    return mesh;
  }

  private makeCharacter(outfit: string, trousers: string, accent: string, accent2: string, skin: string, hero = false) {
    const group = new THREE.Group();
    const cloth = new THREE.MeshStandardMaterial({ color: outfit, roughness: 0.8 });
    const pants = new THREE.MeshStandardMaterial({ color: trousers, roughness: 0.95 });
    const skinMat = new THREE.MeshStandardMaterial({ color: skin, roughness: 0.85 });
    const trim = new THREE.MeshStandardMaterial({ color: accent, roughness: 0.6 });
    const pop = new THREE.MeshStandardMaterial({ color: accent2, roughness: 0.55, emissive: new THREE.Color(accent2), emissiveIntensity: 0.22 });
    const bootMat = new THREE.MeshStandardMaterial({ color: '#2b2b33', roughness: 0.9 });

    for (const side of [-1, 1]) {
      const leg = new THREE.Mesh(new THREE.BoxGeometry(0.23, 0.64, 0.26), pants);
      leg.position.set(side * 0.16, 0.38, 0);
      leg.castShadow = true;
      group.add(leg);
      const boot = new THREE.Mesh(new THREE.BoxGeometry(0.27, 0.22, 0.38), bootMat);
      boot.position.set(side * 0.16, 0.11, 0.05);
      boot.castShadow = true;
      group.add(boot);
      const arm = new THREE.Mesh(new THREE.BoxGeometry(0.18, 0.62, 0.2), cloth);
      arm.position.set(side * 0.4, 1.04, 0.06);
      arm.rotation.x = -0.22;
      arm.castShadow = true;
      group.add(arm);
    }
    const torso = new THREE.Mesh(new THREE.BoxGeometry(0.6, 0.7, 0.34), cloth);
    torso.position.y = 1.03;
    torso.castShadow = true;
    group.add(torso);
    const belt = new THREE.Mesh(new THREE.BoxGeometry(0.64, 0.12, 0.38), trim);
    belt.position.y = 0.72;
    group.add(belt);
    const stripe = new THREE.Mesh(new THREE.BoxGeometry(0.16, 0.64, 0.36), pop);
    stripe.position.y = 1.04;
    group.add(stripe);
    const head = new THREE.Mesh(new THREE.BoxGeometry(0.44, 0.44, 0.42), skinMat);
    head.position.y = 1.64;
    head.castShadow = true;
    group.add(head);
    const hair = new THREE.Mesh(new THREE.BoxGeometry(0.48, 0.16, 0.46), new THREE.MeshStandardMaterial({ color: hero ? accent2 : '#2b2220', roughness: 0.95 }));
    hair.position.set(0, 1.9, -0.02);
    hair.castShadow = true;
    group.add(hair);
    const visor = new THREE.Mesh(new THREE.BoxGeometry(0.36, 0.1, 0.045), new THREE.MeshStandardMaterial({ color: '#e9f8ff', emissive: new THREE.Color('#bdefff'), emissiveIntensity: 0.6, roughness: 0.3 }));
    visor.position.set(0, 1.67, 0.225);
    group.add(visor);
    if (hero) {
      const backpack = new THREE.Mesh(new THREE.BoxGeometry(0.46, 0.5, 0.22), trim);
      backpack.position.set(0, 1.08, -0.28);
      backpack.castShadow = true;
      group.add(backpack);
      const cape = new THREE.Mesh(new THREE.PlaneGeometry(0.64, 0.88), new THREE.MeshStandardMaterial({ color: accent2, side: THREE.DoubleSide, roughness: 0.8 }));
      cape.position.set(0, 1.14, -0.4);
      cape.rotation.x = 0.14;
      group.add(cape);
    }
    const gunPivot = new THREE.Group();
    gunPivot.position.set(0.37, 1.02, 0.16);
    const gunBody = new THREE.Mesh(new THREE.BoxGeometry(0.11, 0.16, 0.62), new THREE.MeshStandardMaterial({ color: '#22252d', roughness: 0.45, metalness: 0.5 }));
    gunBody.position.z = 0.3;
    gunBody.castShadow = true;
    gunPivot.add(gunBody);
    const gunAccent = new THREE.Mesh(new THREE.BoxGeometry(0.13, 0.07, 0.26), pop);
    gunAccent.position.set(0, 0.08, 0.3);
    gunPivot.add(gunAccent);
    const barrel = new THREE.Mesh(new THREE.BoxGeometry(0.07, 0.08, 0.46), new THREE.MeshStandardMaterial({ color: '#d7dbe2', roughness: 0.3, metalness: 0.7 }));
    barrel.position.set(0, 0.02, 0.76);
    gunPivot.add(barrel);
    group.add(gunPivot);
    if (hero) {
      const ring = new THREE.Mesh(
        new THREE.RingGeometry(0.72, 0.86, 40),
        new THREE.MeshBasicMaterial({ color: accent2, transparent: true, opacity: 0.72, side: THREE.DoubleSide, depthWrite: false }),
      );
      ring.rotation.x = -Math.PI / 2;
      ring.position.y = 0.045;
      group.add(ring);
    }
    return { group, gunPivot };
  }

  /* ------------------------------------------------------------------ */
  /*  Player & storm setup                                               */
  /* ------------------------------------------------------------------ */

  private pickupSeq = 0;
  private botSeq = 0;

  private buildPlayer() {
    const { era } = this;
    this.px = this.playerSpawn.x;
    this.pz = this.playerSpawn.z;
    this.py = 0;
    this.maxShield = this.era.id === 0 || this.era.id === 12 ? 150 : 100;
    this.shield = this.era.id === 7 ? 100 : this.era.id === 0 || this.era.id === 12 ? 50 : 0;
    this.wood = this.has('woodStart') ? 90 : 0;
    this.health = 100;

    this.weapons = WEAPON_BASE.map((base) => ({
      base,
      rarityIdx: 0,
      mag: base.mag,
      reserve: base.startReserve,
    }));

    const built = this.makeCharacter(era.accent, this.mixColor(era.ground2, '#1f2430', 0.62).getStyle(), era.accent2, '#fff3c4', '#f2c39f', true);
    this.playerGroup = built.group;
    this.gunPivot = built.gunPivot;
    this.playerGroup.position.set(this.px, 60, this.pz);
    this.scene.add(this.playerGroup);

    // Glider shown only during the opening drop.
    this.playerGlider = new THREE.Group();
    const wingMat = new THREE.MeshStandardMaterial({ color: era.accent2, roughness: 0.55, emissive: new THREE.Color(era.accent2), emissiveIntensity: 0.25, side: THREE.DoubleSide });
    const wing = new THREE.Mesh(new THREE.BoxGeometry(4.4, 0.1, 1.5), wingMat);
    wing.position.y = 3.2;
    this.playerGlider.add(wing);
    for (const side of [-1, 1]) {
      const tip = new THREE.Mesh(new THREE.ConeGeometry(0.6, 1.4, 4), new THREE.MeshStandardMaterial({ color: era.accent, roughness: 0.5, side: THREE.DoubleSide }));
      tip.rotation.z = side * Math.PI / 2;
      tip.position.set(side * 2.7, 3.2, 0);
      this.playerGlider.add(tip);
    }
    const strutMat = new THREE.MeshStandardMaterial({ color: '#2b2c36', roughness: 0.7 });
    for (const side of [-1, 1]) {
      const strut = new THREE.Mesh(new THREE.BoxGeometry(0.06, 1.5, 0.06), strutMat);
      strut.position.set(side * 0.65, 2.4, 0);
      strut.rotation.z = side * -0.35;
      this.playerGlider.add(strut);
    }
    this.playerGroup.add(this.playerGlider);

    const muzzleMat = new THREE.MeshBasicMaterial({ color: era.accent2 });
    this.muzzle = new THREE.Mesh(new THREE.OctahedronGeometry(0.22, 0), muzzleMat);
    this.muzzle.visible = false;
    this.muzzle.position.set(0, 1.04, 1.08);
    this.playerGroup.add(this.muzzle);

    // Land the player at the end of the intro; start high above the island.
    this.py = 44;
    this.playerGroup.position.y = this.py;
    this.camPos.set(this.px + 4, this.py + 9, this.pz + 13);

    // Spawn rivals on solid ground, spread around all five settlements.
    const totalBots = Math.max(1, era.bots - 1);
    const usedNames = new Set<string>();
    for (let i = 0; i < totalBots; i++) {
      let bx = 0;
      let bz = 0;
      for (let tries = 0; tries < 60; tries++) {
        const p = this.poiPositions[Math.floor(this.rng() * this.poiPositions.length)];
        const angle = this.rng() * TAU;
        const radius = 3 + this.rng() * 9.5;
        bx = p.x + Math.cos(angle) * radius;
        bz = p.z + Math.sin(angle) * radius;
        if (Math.hypot(bx, bz) > 74) continue;
        if (this.insideAnyBox(bx, bz, 0.9)) continue;
        if (Math.hypot(bx - this.px, bz - this.pz) < 19) continue;
        if (this.bots.some((b) => Math.hypot(b.x - bx, b.z - bz) < 1.8)) continue;
        break;
      }
      let name = BOT_NAMES[Math.floor(this.rng() * BOT_NAMES.length)];
      let guard = 0;
      while (usedNames.has(name) && guard < 50) {
        name = BOT_NAMES[(BOT_NAMES.indexOf(name) + 1 + guard) % BOT_NAMES.length];
        guard += 1;
      }
      usedNames.add(name);

      const tier = rollBotTier(this.rng, era.id, i, totalBots);
      const botOutfits = ['#ff6b6b', '#5dd6ff', '#ffd166', '#9b7bff', '#49d69b', '#ff8f4d', '#ff7bd5', '#6d9cff', '#d4e05a'];
      const botSkin = ['#f2c39f', '#c98f68', '#8f5f43', '#f6d7bd', '#a9744f'][Math.floor(this.rng() * 5)];
      const builtBot = this.makeCharacter(
        botOutfits[Math.floor(this.rng() * botOutfits.length)],
        this.mixColor(era.ground2, '#1f2430', 0.58).getStyle(),
        tier.color,
        botOutfits[Math.floor(this.rng() * botOutfits.length)],
        botSkin,
      );
      builtBot.group.position.set(bx, 0, bz);
      builtBot.group.rotation.y = this.rng() * TAU;
      const label = this.makeNameplate(name, tier.name, tier.color);
      label.position.set(0, 2.72, 0);
      builtBot.group.add(label);
      this.scene.add(builtBot.group);
      const bodyMat = (builtBot.group.children.find((c) => (c as THREE.Mesh).geometry?.type === 'BoxGeometry' && (c as THREE.Mesh).position.y > 0.9 && (c as THREE.Mesh).position.y < 1.2) as THREE.Mesh)?.material as THREE.MeshStandardMaterial;
      const shieldScale = era.id >= 10 ? 1 : era.id >= 5 ? 0.7 : 0.5;
      const tierShield = Math.round(tier.shield * shieldScale);
      const spawnYaw = builtBot.group.rotation.y;
      this.bots.push({
        id: this.botSeq++,
        name,
        group: builtBot.group,
        bodyMat,
        x: bx,
        z: bz,
        yaw: spawnYaw,
        health: 100,
        maxHealth: 100,
        shield: tierShield,
        maxShield: tierShield,
        alive: true,
        target: -1,
        nextThink: 1 + this.rng() * 2,
        nextShot: 1.5 + this.rng() * 2,
        waypointX: bx,
        waypointZ: bz,
        waypointAt: 0,
        speed: 3.15 * tier.speed,
        accuracy: tier.accuracy + era.id * 0.003,
        damage: tier.damage * (era.id >= 10 ? 1.08 : 1),
        fireGap: tier.fireGap,
        range: tier.range + era.id * 0.15,
        strafe: this.rng() > 0.5 ? 1 : -1,
        forced: false,
        hitFlash: 0,
        phase: this.rng() * TAU,
        tier,
        label,
        nextBuildAt: 0,
        lastHitAt: 0,
        netX: bx,
        netZ: bz,
        netYaw: spawnYaw,
      });
    }
    this.aliveBots = this.bots.length;

    this.dropT = 0;
    this.phase = 'dropping';
  }

  private buildStorm() {
    const source = new THREE.CylinderGeometry(1, 1, 72, 96, 1, true);
    const mat = new THREE.MeshBasicMaterial({
      color: '#9a4dff', transparent: true, opacity: 0.2, side: THREE.DoubleSide, depthWrite: false, blending: THREE.AdditiveBlending,
    });
    this.stormWall = new THREE.Mesh(source, mat);
    this.stormWall.position.set(0, 29, 0);
    this.stormWall.renderOrder = 4;
    this.scene.add(this.stormWall);

    this.stormRing = new THREE.Mesh(
      new THREE.RingGeometry(0.976, 1, 144),
      new THREE.MeshBasicMaterial({ color: '#d3a1ff', transparent: true, opacity: 0.9, side: THREE.DoubleSide, depthWrite: false }),
    );
    this.stormRing.rotation.x = -Math.PI / 2;
    this.stormRing.position.y = 0.14;
    this.stormRing.renderOrder = 3;
    this.scene.add(this.stormRing);

    const radii = [58, 40, 26, 15, 5, 0];
    const waits = [14, 12, 10, 9, 8, 6];
    const shrinks = [13, 12, 11, 10, 10, 14];
    const scale = this.stormScale();
    this.stormPhaseIdx = 0;
    this.stormMode = 'wait';
    this.stormTimer = waits[0] * scale;
    this.stormRadius = 82;
    this.stormCenterX = 0;
    this.stormCenterZ = 0;
    this.stormDps = 1;
    const target = this.pickStormTarget(82, 0, 0, radii[0]);
    this.stormToX = target.x;
    this.stormToZ = target.z;
    this.stormToR = radii[0];
    this.stormFromX = 0;
    this.stormFromZ = 0;
    this.stormFromR = 82;
    this.stormWarned = false;
    this.updateStormVisual();
    // Keep the tuning arrays local to every call so restarts are deterministic.
    void waits;
    void shrinks;
  }

  private pickStormTarget(fromR: number, fromX: number, fromZ: number, toR: number) {
    const maxOffset = Math.max(0, (fromR - toR) * 0.72);
    const radius = toR >= 58 ? fromR - toR : maxOffset * (0.35 + this.rng() * 0.65);
    const angle = this.rng() * TAU;
    return { x: fromX + Math.cos(angle) * radius, z: fromZ + Math.sin(angle) * radius };
  }

  private updateStormVisual() {
    if (!this.stormWall || !this.stormRing) return;
    const r = Math.max(0.01, this.stormRadius);
    this.stormWall.scale.set(r, 1, r);
    this.stormWall.position.set(this.stormCenterX, 29, this.stormCenterZ);
    this.stormRing.scale.set(r, r, 1);
    this.stormRing.position.set(this.stormCenterX, 0.14, this.stormCenterZ);
    const visible = this.stormRadius > 1.5 && this.phase !== 'dropping';
    this.stormWall.visible = visible;
    this.stormRing.visible = visible;
  }

  /* ------------------------------------------------------------------ */
  /*  Input                                                              */
  /* ------------------------------------------------------------------ */

  private onContextMenu = (e: Event) => e.preventDefault();

  private onMouseMove = (e: MouseEvent) => {
    this.mouseNdc.x = (e.clientX / window.innerWidth) * 2 - 1;
    this.mouseNdc.y = -(e.clientY / window.innerHeight) * 2 + 1;
  };

  private onMouseDown = (e: MouseEvent) => {
    if (this.phase !== 'playing') return;
    if (e.button !== 0) return;
    e.preventDefault();
    this.audio.resume();
    this.firing = true;
    this.mouseDownAt = performance.now();
    this.tryFire();
  };

  private onMouseUp = (e: MouseEvent) => {
    if (e.button === 0) this.firing = false;
  };

  private onWheel = (e: WheelEvent) => {
    if (this.phase !== 'playing') return;
    e.preventDefault();
    const dir = e.deltaY > 0 ? 1 : -1;
    this.switchWeapon((this.activeSlot + dir + this.weapons.length) % this.weapons.length);
  };

  private onKeyDown = (e: KeyboardEvent) => {
    if (this.phase !== 'playing') return;
    const code = e.code;
    if (['Space', 'KeyW', 'KeyA', 'KeyS', 'KeyD', 'KeyE', 'KeyF', 'KeyQ', 'KeyR', 'Digit1', 'Digit2', 'Digit3', 'ShiftLeft', 'ShiftRight', 'Tab'].includes(code)) {
      e.preventDefault();
    }
    if (e.repeat) {
      if (code === 'KeyW' || code === 'KeyA' || code === 'KeyS' || code === 'KeyD' || code.startsWith('Shift')) this.keys.add(code);
      return;
    }
    this.keys.add(code);
    this.audio.resume();
    if (code === 'Space') this.tryJump();
    if (code === 'KeyR') this.startReload();
    if (code === 'KeyE') this.tryInteract();
    if (code === 'KeyF') this.tryHarvest();
    if (code === 'KeyQ') this.tryBuild();
    if (code === 'Digit1') this.switchWeapon(0);
    if (code === 'Digit2') this.switchWeapon(1);
    if (code === 'Digit3') this.switchWeapon(2);
    if (code === 'Tab') this.switchWeapon((this.activeSlot + 1) % this.weapons.length);
  };

  private onKeyUp = (e: KeyboardEvent) => {
    this.keys.delete(e.code);
  };

  private onResize = () => {
    const width = this.container.clientWidth || window.innerWidth;
    const height = this.container.clientHeight || window.innerHeight;
    this.camera.aspect = width / height;
    this.camera.updateProjectionMatrix();
    this.renderer.setSize(width, height);
  };

  private attachInput() {
    window.addEventListener('keydown', this.onKeyDown);
    window.addEventListener('keyup', this.onKeyUp);
    window.addEventListener('mousemove', this.onMouseMove);
    window.addEventListener('resize', this.onResize);
    const canvas = this.renderer.domElement;
    canvas.addEventListener('mousedown', this.onMouseDown);
    window.addEventListener('mouseup', this.onMouseUp);
    canvas.addEventListener('wheel', this.onWheel, { passive: false });
    canvas.addEventListener('contextmenu', this.onContextMenu);
    if (typeof ResizeObserver !== 'undefined') {
      this.resizeObserver = new ResizeObserver(() => this.onResize());
      this.resizeObserver.observe(this.container);
    }
  }

  /* ------------------------------------------------------------------ */
  /*  Collision helpers                                                  */
  /* ------------------------------------------------------------------ */

  private resolveCircle(x: number, z: number, radius: number, includeCircles = true, ignorePlayerWall?: WallObj) {
    let nx = x;
    let nz = z;
    // Island boundary: keep every character on the playable grass.
    const d = Math.hypot(nx, nz);
    const limit = 78 - radius;
    if (d > limit) {
      nx = (nx / d) * limit;
      nz = (nz / d) * limit;
    }
    for (let pass = 0; pass < 2; pass++) {
      for (const box of [...this.buildingCols, ...this.wallCols]) {
        if (box.wall && box.wall === ignorePlayerWall) continue;
        const minX = box.x - box.hx;
        const maxX = box.x + box.hx;
        const minZ = box.z - box.hz;
        const maxZ = box.z + box.hz;
        const cx = clamp(nx, minX, maxX);
        const cz = clamp(nz, minZ, maxZ);
        let dx = nx - cx;
        let dz = nz - cz;
        const distSq = dx * dx + dz * dz;
        if (distSq > radius * radius) continue;
        if (distSq > 1e-8) {
          const dist = Math.sqrt(distSq);
          nx = cx + (dx / dist) * radius;
          nz = cz + (dz / dist) * radius;
        } else {
          // Centre is inside the box: pop out through the nearest face.
          const left = nx - minX;
          const right = maxX - nx;
          const top = nz - minZ;
          const bottom = maxZ - nz;
          const m = Math.min(left, right, top, bottom);
          if (m === left) nx = minX - radius;
          else if (m === right) nx = maxX + radius;
          else if (m === top) nz = minZ - radius;
          else nz = maxZ + radius;
        }
      }
      if (includeCircles) {
        for (const c of this.circleCols) {
          if (c.tree && !c.tree.alive) continue;
          const dx = nx - c.x;
          const dz = nz - c.z;
          const minD = radius + c.r;
          const distSq = dx * dx + dz * dz;
          if (distSq < minD * minD) {
            const dist = Math.sqrt(distSq) || 0.001;
            nx = c.x + (dx / dist) * minD;
            nz = c.z + (dz / dist) * minD;
          }
        }
      }
    }
    const d2 = Math.hypot(nx, nz);
    if (d2 > limit) {
      nx = (nx / d2) * limit;
      nz = (nz / d2) * limit;
    }
    return { x: nx, z: nz };
  }

  private segmentBoxT(x1: number, z1: number, x2: number, z2: number, box: BoxCollider): number | null {
    const minX = box.x - box.hx;
    const maxX = box.x + box.hx;
    const minZ = box.z - box.hz;
    const maxZ = box.z + box.hz;
    const dx = x2 - x1;
    const dz = z2 - z1;
    let tmin = 0;
    let tmax = 1;
    if (Math.abs(dx) < 1e-8) {
      if (x1 < minX || x1 > maxX) return null;
    } else {
      let t1 = (minX - x1) / dx;
      let t2 = (maxX - x1) / dx;
      if (t1 > t2) [t1, t2] = [t2, t1];
      tmin = Math.max(tmin, t1);
      tmax = Math.min(tmax, t2);
      if (tmin > tmax) return null;
    }
    if (Math.abs(dz) < 1e-8) {
      if (z1 < minZ || z1 > maxZ) return null;
    } else {
      let t1 = (minZ - z1) / dz;
      let t2 = (maxZ - z1) / dz;
      if (t1 > t2) [t1, t2] = [t2, t1];
      tmin = Math.max(tmin, t1);
      tmax = Math.min(tmax, t2);
      if (tmin > tmax) return null;
    }
    return tmin;
  }

  private raycastObstacles(ox: number, oz: number, dx: number, dz: number, range: number): { dist: number; wall?: WallObj } | null {
    let bestDist = range;
    let bestWall: WallObj | undefined;
    let found = false;
    const ex = ox + dx * range;
    const ez = oz + dz * range;
    for (const box of [...this.buildingCols, ...this.wallCols]) {
      const t = this.segmentBoxT(ox, oz, ex, ez, box);
      if (t !== null && t > 0.02) {
        const dist = t * range;
        if (dist < bestDist) {
          bestDist = dist;
          bestWall = box.wall;
          found = true;
        }
      }
    }
    for (const c of this.circleCols) {
      if (c.tree && !c.tree.alive) continue;
      const fx = ox - c.x;
      const fz = oz - c.z;
      const b = fx * dx + fz * dz;
      const cc = fx * fx + fz * fz - c.r * c.r;
      const disc = b * b - cc;
      if (disc < 0) continue;
      const t = -b - Math.sqrt(disc);
      if (t > 0.05 && t < bestDist) {
        bestDist = t;
        bestWall = undefined;
        found = true;
      }
    }
    return found ? { dist: bestDist, wall: bestWall } : null;
  }

  private lineOfSight(x1: number, z1: number, x2: number, z2: number): { blocked: 'building' | 'wall' | 'none'; wall?: WallObj } {
    let bestT = 1;
    let kind: 'building' | 'wall' | 'none' = 'none';
    let wall: WallObj | undefined;
    for (const box of this.buildingCols) {
      const t = this.segmentBoxT(x1, z1, x2, z2, box);
      if (t !== null && t > 0.02 && t < bestT) {
        bestT = t;
        kind = 'building';
        wall = undefined;
      }
    }
    for (const box of this.wallCols) {
      const t = this.segmentBoxT(x1, z1, x2, z2, box);
      if (t !== null && t > 0.02 && t < bestT) {
        bestT = t;
        kind = 'wall';
        wall = box.wall;
      }
    }
    return { blocked: kind, wall };
  }

  /* ------------------------------------------------------------------ */
  /*  Player actions                                                     */
  /* ------------------------------------------------------------------ */

  private tryJump() {
    if (!this.grounded) {
      if (this.doubleJump() && !this.usedDoubleJump) {
        this.vy = this.lowGravity() ? 8.6 : 8.4;
        this.usedDoubleJump = true;
        this.grounded = false;
        this.audio.click();
        this.addFeed('Rift hop', 'info');
      }
      return;
    }
    this.vy = this.lowGravity() ? 11.2 : 8.6;
    this.grounded = false;
  }

  private switchWeapon(slot: number) {
    if (slot === this.activeSlot) return;
    this.activeSlot = slot;
    this.reloadUntil = 0;
    this.reloadTotal = 0;
    this.nextShotAt = Math.min(this.nextShotAt, performance.now() + 0.18);
    this.audio.click();
    this.emitHudSoon();
  }

  private startReload() {
    const now = performance.now();
    const w = this.weapons[this.activeSlot];
    if (this.reloadUntil > now || w.mag >= w.base.mag || w.reserve <= 0) return;
    this.reloadStart = now;
    this.reloadTotal = w.base.reload;
    this.reloadUntil = now + w.base.reload * 1000;
    this.firing = false;
    this.audio.click();
    this.emitHudSoon();
  }

  private finishReload() {
    const w = this.weapons[this.activeSlot];
    const need = w.base.mag - w.mag;
    const take = Math.min(need, w.reserve);
    w.mag += take;
    w.reserve -= take;
    this.reloadUntil = 0;
    this.reloadTotal = 0;
    this.audio.pickup();
    this.emitHudSoon();
  }

  private updateAim() {
    const ray = new THREE.Raycaster();
    ray.setFromCamera(this.mouseNdc, this.camera);
    const origin = ray.ray.origin;
    const dir = ray.ray.direction;
    let point: THREE.Vector3;
    if (dir.y < -0.015) {
      const t = (1.05 - origin.y) / dir.y;
      point = origin.clone().addScaledVector(dir, t);
    } else {
      const len = Math.hypot(dir.x, dir.z) || 1;
      point = new THREE.Vector3(this.px + (dir.x / len) * 30, 1.05, this.pz + (dir.z / len) * 30);
    }
    const dx = point.x - this.px;
    const dz = point.z - this.pz;
    const dist = Math.hypot(dx, dz);
    if (dist > 46) {
      point.x = this.px + (dx / dist) * 46;
      point.z = this.pz + (dz / dist) * 46;
    }
    this.aimPoint.copy(point);
    this.playerYaw = Math.atan2(point.x - this.px, point.z - this.pz);
  }

  private tryFire() {
    if (this.phase !== 'playing') return;
    const now = performance.now();
    const w = this.weapons[this.activeSlot];
    if (this.reloadUntil > now) return;
    if (now < this.nextShotAt) return;
    if (w.mag <= 0) {
      if (w.reserve > 0) this.startReload();
      else {
        this.nextShotAt = now + 0.25;
        this.audio.click();
      }
      return;
    }
    const base = w.base;
    const rarityMult = RARITY_MULT[w.rarityIdx];
    const interval = base.interval / this.fireRateMult();
    this.nextShotAt = now + interval * 1000;
    w.mag -= 1;

    const origin = this.tmpV1.set(this.px, 1.08, this.pz);
    const aim = this.tmpV2.set(this.aimPoint.x - this.px, 0, this.aimPoint.z - this.pz);
    aim.normalize();
    const movingPenalty = this.keys.has('ShiftLeft') || this.keys.has('ShiftRight') ? 0.012 : 0;
    const totalSpread = base.spread + movingPenalty;
    let hitAnything = false;
    let anyKill = false;
    let totalDamage = 0;
    const humanHits = new Map<string, number>();
    const botHits = new Map<number, number>();

    for (let p = 0; p < base.pellets; p++) {
      const angle = Math.atan2(aim.x, aim.z) + (this.rng() - 0.5) * totalSpread * 2;
      const dirX = Math.sin(angle);
      const dirZ = Math.cos(angle);
      const worldHit = this.raycastObstacles(this.px, this.pz, dirX, dirZ, base.range);
      const maxDist = worldHit ? worldHit.dist : base.range;

      // Find the closest bot or online human along this pellet's path.
      let bestBot: Bot | null = null;
      let bestHuman: RemoteHuman | null = null;
      let bestDist = maxDist;
      for (const bot of this.bots) {
        if (!bot.alive) continue;
        const ex = bot.x - this.px;
        const ez = bot.z - this.pz;
        const along = ex * dirX + ez * dirZ;
        if (along < 0.6 || along > bestDist) continue;
        const perp = Math.abs(ex * dirZ - ez * dirX);
        if (perp < 0.82) {
          bestDist = along;
          bestBot = bot;
          bestHuman = null;
        }
      }
      for (const human of this.remoteHumans) {
        if (!human.alive) continue;
        const ex = human.x - this.px;
        const ez = human.z - this.pz;
        const along = ex * dirX + ez * dirZ;
        if (along < 0.6 || along > bestDist) continue;
        const perp = Math.abs(ex * dirZ - ez * dirX);
        if (perp < 0.95) {
          bestDist = along;
          bestHuman = human;
          bestBot = null;
        }
      }
      // Chests can be shot open.
      let hitChest: ChestObj | null = null;
      if (!bestBot && !bestHuman) {
        let chestDist = bestDist;
        for (const chest of this.chests) {
          if (chest.opened) continue;
          const ex = chest.x - this.px;
          const ez = chest.z - this.pz;
          const along = ex * dirX + ez * dirZ;
          if (along < 0.6 || along > chestDist) continue;
          const perp = Math.abs(ex * dirZ - ez * dirX);
          if (perp < 1.05) {
            chestDist = along;
            hitChest = chest;
          }
        }
      }

      const endDist = bestBot || bestHuman ? bestDist : hitChest ? Math.min(bestDist, Math.hypot(hitChest.x - this.px, hitChest.z - this.pz)) : worldHit ? Math.min(worldHit.dist, bestDist) : base.range;
      const end = this.tmpV3.set(this.px + dirX * endDist, 1.12, this.pz + dirZ * endDist);
      const tracerColor = base.kind === 'sniper' ? this.era.accent2 : base.kind === 'shotgun' ? '#ffe7a3' : this.era.accent;
      this.addTracer(origin, end, tracerColor, base.kind === 'sniper' ? 0.22 : 0.1);
      if (base.kind === 'sniper') this.spawnBeam(origin, end, tracerColor);

      if (bestHuman) {
        let dmg = base.damage * rarityMult;
        if (base.falloff) {
          const falloff = clamp(1 - Math.max(0, bestDist - 7) / 18, 0.32, 1);
          dmg *= falloff;
        }
        humanHits.set(bestHuman.id, (humanHits.get(bestHuman.id) ?? 0) + dmg);
        hitAnything = true;
        totalDamage += dmg;
      } else if (bestBot) {
        let dmg = base.damage * rarityMult;
        if (base.falloff) {
          const falloff = clamp(1 - Math.max(0, bestDist - 7) / 18, 0.32, 1);
          dmg *= falloff;
        }
        if (this.netClient) {
          // The host owns bot health; this client just reports the hit.
          bestBot.hitFlash = 0.12;
          botHits.set(bestBot.id, (botHits.get(bestBot.id) ?? 0) + dmg);
          hitAnything = true;
          totalDamage += dmg;
        } else {
          const killed = this.damageBot(bestBot, dmg, 0);
          hitAnything = true;
          totalDamage += dmg;
          anyKill = anyKill || killed;
        }
      } else if (hitChest) {
        this.openChest(hitChest);
      } else if (worldHit) {
        if (worldHit.wall) this.damageWall(worldHit.wall, base.damage * rarityMult * 0.7);
        if (base.kind === 'sniper') this.shockwave(this.px + dirX * endDist, this.pz + dirZ * endDist, this.era.accent2);
      }
    }

    for (const [targetId, dmg] of humanHits) this.opts.onHumanShot?.(targetId, dmg);
    for (const [botId, dmg] of botHits) this.opts.onBotShot?.(botId, dmg);

    if (hitAnything) {
      this.hitSeq += 1;
      this.audio.hit(false);
      const frontBot = this.bots.find((b) => b.alive && Math.hypot(b.x - this.aimPoint.x, b.z - this.aimPoint.z) < 3.2);
      this.addPopup(frontBot?.x ?? this.aimPoint.x, 2.2, frontBot?.z ?? this.aimPoint.z, Math.round(totalDamage), 'hit');
      void anyKill;
      this.emitHudSoon();
    }

    this.muzzle.visible = true;
    this.muzzle.rotation.set(this.rng() * TAU, this.rng() * TAU, 0);
    this.muzzle.scale.setScalar(base.kind === 'shotgun' ? 1.6 : base.kind === 'sniper' ? 1.9 : 1);
    this.muzzleTimer = 0.055;
    this.shake = Math.max(this.shake, base.kind === 'sniper' ? 0.3 : base.kind === 'shotgun' ? 0.22 : 0.05);
    this.audio.shoot(base.kind);

    if (w.mag <= 0 && w.reserve > 0 && this.reloadUntil === 0) {
      window.setTimeout(() => {
        if (this.disposed || this.activeSlot !== this.weapons.indexOf(w)) return;
        if (this.phase === 'playing' && w.mag <= 0) this.startReload();
      }, 240);
    }
    this.emitHudSoon();
  }

  private spawnBeam(from: THREE.Vector3, to: THREE.Vector3, color: string) {
    const mid = from.clone().add(to).multiplyScalar(0.5);
    const len = from.distanceTo(to);
    const geo = new THREE.CylinderGeometry(0.055, 0.055, len, 5, 1, true);
    const mat = new THREE.MeshBasicMaterial({ color, transparent: true, opacity: 0.55, depthWrite: false });
    const beam = new THREE.Mesh(geo, mat);
    beam.position.copy(mid);
    beam.lookAt(to);
    beam.rotateX(Math.PI / 2);
    this.scene.add(beam);
    window.setTimeout(() => {
      if (beam.parent) beam.parent.remove(beam);
      geo.dispose();
      mat.dispose();
    }, 170);
  }

  private damageBot(bot: Bot, amount: number, _fromBotId: number, killerIsPlayer = true): boolean {
    if (!bot.alive) return false;
    let remaining = amount;
    if (bot.shield > 0) {
      const absorbed = Math.min(bot.shield, remaining);
      bot.shield -= absorbed;
      remaining -= absorbed;
    }
    bot.health -= remaining;
    bot.hitFlash = 0.14;
    const nowSec = performance.now() / 1000;
    bot.lastHitAt = nowSec;
    bot.nextThink = Math.min(bot.nextThink, nowSec + 0.1);
    if (killerIsPlayer) {
      bot.target = 0;
      this.damageDealt += amount;
    }
    if (bot.health <= 0) {
      this.eliminateBot(bot, killerIsPlayer ? 'player' : _fromBotId);
      return true;
    }
    // Higher tiers throw up a wall when they get shot.
    if (bot.tier.buildChance > 0 && nowSec >= bot.nextBuildAt && this.rng() < bot.tier.buildChance) {
      let ax = this.px;
      let az = this.pz;
      if (_fromBotId > 0) {
        const attacker = this.bots.find((b) => b.id === _fromBotId - 1);
        if (attacker) {
          ax = attacker.x;
          az = attacker.z;
        }
      }
      this.botBuildCover(bot, ax, az);
    }
    return false;
  }

  private eliminateBot(bot: Bot, killer: 'player' | 'storm' | number) {
    if (!bot.alive) return;
    bot.alive = false;
    bot.health = 0;
    this.aliveBots = Math.max(0, this.aliveBots - 1);
    const pos = { x: bot.x, z: bot.z };
    bot.group.visible = false;
    this.shockwave(pos.x, pos.z, killer === 'player' ? this.era.accent2 : '#ffffff');
    // Rivals drop a little wood for the winner of the fight.
    this.spawnPickup('wood', pos.x + (this.rng() - 0.5) * 1.4, pos.z + (this.rng() - 0.5) * 1.4, undefined, 25);
    if (killer === 'player') {
      this.kills += 1;
      this.killSeq += 1;
      this.addFeed(`You eliminated ${bot.name} · ${bot.tier.name}`, 'you');
      this.addPopup(pos.x, 2.5, pos.z, 0, 'kill');
      const w = this.weapons[this.activeSlot];
      w.reserve = Math.min(w.base.reserveMax, w.reserve + 6);
      this.audio.hit(true);
      this.opts.onBotKilled?.({
        botId: bot.id,
        botName: bot.name,
        tier: bot.tier.name,
        killerId: this.localPlayerId,
        killerName: this.localPlayerName,
      });
      this.emitHudSoon();
    } else if (killer !== 'storm') {
      const killerBot = this.bots.find((b) => b.id === killer);
      if (killerBot?.alive) {
        killerBot.target = -1;
        if (this.rng() < 0.65) this.addFeed(`${killerBot.name} · ${killerBot.tier.name} eliminated ${bot.name}`, 'info');
      }
    }
    if (this.aliveBots <= 0 && this.health > 0 && this.remoteAliveCount() === 0) this.finishMatch(true);
  }

  private damagePlayer(amount: number, source: 'bot' | 'storm' = 'bot') {
    if (this.phase !== 'playing' || this.health <= 0) return;
    if (source === 'storm') {
      this.health -= amount;
    } else {
      let remaining = amount;
      if (this.shield > 0) {
        const absorbed = Math.min(this.shield, remaining);
        this.shield -= absorbed;
        remaining -= absorbed;
      }
      this.health -= remaining;
      this.lastDamageAt = this.matchTime;
      this.hurtSeq += 1;
      this.shake = Math.max(this.shake, 0.34);
      this.audio.hurt();
    }
    if (this.health <= 0) {
      this.health = 0;
      this.finishMatch(false);
    }
  }

  private finishMatch(won: boolean) {
    if (this.phase === 'victory' || this.phase === 'eliminated') return;
    this.placement = won ? 1 : 1 + this.aliveBots + this.remoteAliveCount();
    this.phase = won ? 'victory' : 'eliminated';
    this.firing = false;
    this.keys.clear();
    if (!won && this.pendingKiller) {
      this.addFeed(`${this.pendingKiller.name} eliminated you`, 'danger');
    }
    const killer = this.pendingKiller;
    this.pendingKiller = null;
    const result: MatchResult = {
      eraId: this.era.id,
      placement: this.placement,
      kills: this.kills,
      damage: Math.round(this.damageDealt),
      won,
    };
    if (won) this.audio.victory();
    else this.audio.eliminated();
    this.emitHud(true);
    this.opts.onEnd(result);
    if (!won) this.opts.onLocalDeath?.(killer);
  }

  /* ------------------------------------------------------------------ */
  /*  Multiplayer bridge                                                 */
  /* ------------------------------------------------------------------ */

  setLocalIdentity(id: string, name: string) {
    this.localPlayerId = id;
    this.localPlayerName = name;
  }

  setNetRole(role: 'host' | 'client') {
    this.netClient = role === 'client';
  }

  isNetClient() {
    return this.netClient;
  }

  remoteAliveCount() {
    let n = 0;
    for (const human of this.remoteHumans) if (human.alive) n += 1;
    return n;
  }

  getPlayerTransform() {
    return {
      x: Math.round(this.px * 100) / 100,
      z: Math.round(this.pz * 100) / 100,
      yaw: Math.round(this.playerYaw * 100) / 100,
      alive: this.phase === 'playing' || this.phase === 'dropping' ? this.health > 0 : this.phase === 'victory',
    };
  }

  getLocalKills() {
    return this.kills;
  }

  private remoteColor(id: string) {
    let hash = 0;
    for (let i = 0; i < id.length; i++) hash = (hash * 31 + id.charCodeAt(i)) >>> 0;
    const palette = ['#ff6b6b', '#5dd6ff', '#ffd166', '#9b7bff', '#49d69b', '#ff8f4d', '#ff7bd5', '#6d9cff'];
    return palette[hash % palette.length];
  }

  upsertRemoteHuman(info: { id: string; name: string; x: number; z: number; yaw: number; alive: boolean }) {
    let human = this.remoteHumans.find((h) => h.id === info.id);
    if (!human) {
      const color = this.remoteColor(info.id);
      const built = this.makeCharacter(
        color,
        this.mixColor(this.era.ground2, '#1f2430', 0.62).getStyle(),
        this.era.accent,
        color,
        '#f2c39f',
        true,
      );
      built.group.position.set(info.x, 0, info.z);
      built.group.rotation.y = info.yaw;
      const label = this.makeNameplate(info.name, 'PLAYER', '#94deff');
      label.position.set(0, 2.72, 0);
      built.group.add(label);
      built.group.visible = info.alive;
      this.scene.add(built.group);
      human = {
        id: info.id,
        name: info.name,
        x: info.x,
        z: info.z,
        yaw: info.yaw,
        targetX: info.x,
        targetZ: info.z,
        targetYaw: info.yaw,
        alive: info.alive,
        group: built.group,
        label,
        color,
      };
      this.remoteHumans.push(human);
    } else {
      human.name = info.name;
      human.targetX = info.x;
      human.targetZ = info.z;
      human.targetYaw = info.yaw;
      if (Math.hypot(info.x - human.x, info.z - human.z) > 8) {
        human.x = info.x;
        human.z = info.z;
        human.yaw = info.yaw;
      }
      if (human.alive !== info.alive) {
        human.alive = info.alive;
        human.group.visible = info.alive;
        if (!info.alive) this.shockwave(human.x, human.z, '#ff6b6b');
      }
    }
    human.group.position.set(human.x, 0, human.z);
    human.group.rotation.y = human.yaw;
  }

  updateRemoteHuman(id: string, x: number, z: number, yaw: number, alive: boolean) {
    const human = this.remoteHumans.find((h) => h.id === id);
    if (!human) return;
    human.targetX = x;
    human.targetZ = z;
    human.targetYaw = yaw;
    if (human.alive !== alive) {
      human.alive = alive;
      human.group.visible = alive;
      if (!alive) this.shockwave(human.x, human.z, '#ff6b6b');
    }
  }

  hasRemoteHuman(id: string) {
    return this.remoteHumans.some((h) => h.id === id);
  }

  getRemoteHumanIds() {
    return this.remoteHumans.map((h) => h.id);
  }

  markRemoteHumanDead(id: string) {
    const human = this.remoteHumans.find((h) => h.id === id);
    if (!human) return;
    human.alive = false;
    human.targetX = human.x;
    human.targetZ = human.z;
    human.group.visible = false;
  }

  removeRemoteHuman(id: string) {
    const idx = this.remoteHumans.findIndex((h) => h.id === id);
    if (idx < 0) return;
    const [human] = this.remoteHumans.splice(idx, 1);
    if (human.group.parent) human.group.parent.remove(human.group);
    disposeObject(human.group);
  }

  clearRemoteHumans() {
    for (const human of [...this.remoteHumans]) this.removeRemoteHuman(human.id);
  }

  addNetworkFeed(text: string, tone: FeedItem['tone'] = 'info') {
    this.addFeed(text, tone);
    this.emitHudSoon();
  }

  private creditKill(killerId: string, killerName: string, victimName: string, tier?: string) {
    const suffix = tier ? ` · ${tier}` : '';
    if (killerId === this.localPlayerId && killerId !== '') {
      this.kills += 1;
      this.killSeq += 1;
      this.addFeed(`You eliminated ${victimName}${suffix}`, 'you');
      this.audio.hit(true);
      this.emitHudSoon();
    } else {
      this.addFeed(`${killerName} eliminated ${victimName}${suffix}`, 'info');
      this.emitHudSoon();
    }
  }

  /** Host applies damage reported by a client. */
  applyBotDamage(botId: number, amount: number, killerId: string, killerName: string) {
    const bot = this.bots.find((b) => b.id === botId);
    if (!bot || !bot.alive) return;
    let remaining = amount;
    if (bot.shield > 0) {
      const absorbed = Math.min(bot.shield, remaining);
      bot.shield -= absorbed;
      remaining -= absorbed;
    }
    bot.health -= remaining;
    bot.hitFlash = 0.14;
    bot.lastHitAt = performance.now() / 1000;
    if (bot.health <= 0) {
      this.eliminateBotForNetwork(bot, killerId, killerName);
      return;
    }
    this.emitHudSoon();
  }

  private eliminateBotForNetwork(bot: Bot, killerId: string, killerName: string) {
    if (!bot.alive) return;
    bot.alive = false;
    bot.health = 0;
    this.aliveBots = Math.max(0, this.aliveBots - 1);
    const pos = { x: bot.x, z: bot.z };
    bot.group.visible = false;
    this.shockwave(pos.x, pos.z, this.era.accent2);
    this.spawnPickup('wood', pos.x + (this.rng() - 0.5) * 1.4, pos.z + (this.rng() - 0.5) * 1.4, undefined, 25);
    this.creditKill(killerId, killerName, bot.name, bot.tier.name);
    this.opts.onBotKilled?.({
      botId: bot.id,
      botName: bot.name,
      tier: bot.tier.name,
      killerId,
      killerName,
    });
  }

  /** Client receives a host-authoritative kill event. */
  applyBotKill(info: { botId: number; botName: string; tier: string; killerId: string; killerName: string }) {
    const bot = this.bots.find((b) => b.id === info.botId);
    if (bot?.alive) {
      bot.alive = false;
      bot.health = 0;
      bot.group.visible = false;
      this.aliveBots = Math.max(0, this.aliveBots - 1);
      this.shockwave(bot.x, bot.z, this.era.accent2);
      this.spawnPickup('wood', bot.x + (this.rng() - 0.5) * 1.4, bot.z + (this.rng() - 0.5) * 1.4, undefined, 25);
    }
    this.creditKill(info.killerId, info.killerName, info.botName, info.tier);
  }

  /** All clients hear about a human death so credits and feed stay in sync. */
  registerHumanDeath(victimId: string, victimName: string, killerId: string, killerName: string) {
    if (victimId === this.localPlayerId) return;
    const human = this.remoteHumans.find((h) => h.id === victimId);
    if (human && human.alive) {
      human.alive = false;
      human.group.visible = false;
      this.shockwave(human.x, human.z, '#ff6b6b');
    }
    if (killerId === victimId) return;
    this.creditKill(killerId, killerName, victimName);
  }

  /** Client takes PvP damage from another human. */
  receiveDamageFromPlayer(amount: number, killerId: string, killerName: string) {
    if (this.phase !== 'playing' || this.health <= 0) return;
    this.pendingKiller = { id: killerId, name: killerName };
    this.damagePlayer(amount, 'bot');
    this.emitHudSoon();
  }

  /** Client takes damage from a bot on the host. */
  receiveDamage(amount: number, fromName: string) {
    if (this.phase !== 'playing' || this.health <= 0) return;
    this.pendingKiller = { id: 'bot', name: fromName };
    this.damagePlayer(amount, 'bot');
    this.emitHudSoon();
  }

  getWorldSnapshot(): WorldSnapshot {
    const storm: StormSnapshot = {
      phase: this.stormPhaseIdx,
      mode: this.stormMode,
      timer: Math.round(this.stormTimer * 100) / 100,
      radius: Math.round(this.stormRadius * 100) / 100,
      cx: Math.round(this.stormCenterX * 100) / 100,
      cz: Math.round(this.stormCenterZ * 100) / 100,
      fromX: Math.round(this.stormFromX * 100) / 100,
      fromZ: Math.round(this.stormFromZ * 100) / 100,
      fromR: Math.round(this.stormFromR * 100) / 100,
      toX: Math.round(this.stormToX * 100) / 100,
      toZ: Math.round(this.stormToZ * 100) / 100,
      toR: Math.round(this.stormToR * 100) / 100,
      dps: this.stormDps,
      duration: Math.round(this.stormDuration * 100) / 100,
      warned: this.stormWarned,
    };
    return {
      storm,
      bots: this.bots.map((bot) => ({
        id: bot.id,
        x: Math.round(bot.x * 100) / 100,
        z: Math.round(bot.z * 100) / 100,
        yaw: Math.round(bot.yaw * 100) / 100,
        h: Math.round(bot.health),
        s: Math.round(bot.shield),
        alive: bot.alive,
      })),
    };
  }

  applyWorldSnapshot(snapshot: WorldSnapshot) {
    if (!this.netClient) return;
    const storm = snapshot.storm;
    if (storm) {
      this.stormPhaseIdx = storm.phase;
      this.stormMode = storm.mode;
      this.stormTimer = storm.timer;
      this.stormRadius = storm.radius;
      this.stormCenterX = storm.cx;
      this.stormCenterZ = storm.cz;
      this.stormFromX = storm.fromX;
      this.stormFromZ = storm.fromZ;
      this.stormFromR = storm.fromR;
      this.stormToX = storm.toX;
      this.stormToZ = storm.toZ;
      this.stormToR = storm.toR;
      this.stormDps = storm.dps;
      this.stormDuration = storm.duration;
      this.stormWarned = storm.warned;
      this.updateStormVisual();
    }
    let alive = 0;
    for (const snap of snapshot.bots ?? []) {
      const bot = this.bots.find((b) => b.id === snap.id);
      if (!bot) continue;
      bot.netX = snap.x;
      bot.netZ = snap.z;
      bot.netYaw = snap.yaw;
      if (Math.hypot(snap.x - bot.x, snap.z - bot.z) > 14) {
        bot.x = snap.x;
        bot.z = snap.z;
      }
      if (bot.alive !== snap.alive) {
        if (!snap.alive) {
          bot.alive = false;
          bot.health = 0;
          bot.group.visible = false;
          this.shockwave(bot.x, bot.z, this.era.accent2);
        } else {
          bot.alive = true;
          bot.group.visible = true;
        }
      }
      if (snap.alive) {
        bot.health = snap.h;
        bot.shield = snap.s;
        alive += 1;
      }
    }
    this.aliveBots = alive;
  }

  getNetworkOutcome(): { winnerId: string; winnerName: string } | null {
    if (this.netClient || this.aliveBots > 0) return null;
    const aliveRemotes = this.remoteHumans.filter((h) => h.alive);
    const localAlive = this.phase === 'playing' && this.health > 0;
    if (aliveRemotes.length === 0) {
      return localAlive ? { winnerId: this.localPlayerId, winnerName: this.localPlayerName } : null;
    }
    if (!localAlive && aliveRemotes.length === 1) {
      return { winnerId: aliveRemotes[0].id, winnerName: aliveRemotes[0].name };
    }
    return null;
  }

  forceMatchEnd(won: boolean) {
    if (this.phase === 'victory' || this.phase === 'eliminated') return;
    this.finishMatch(won);
  }

  private updateRemoteHumans(dt: number, nowSec: number) {
    const k = 1 - Math.exp(-dt * 14);
    for (const human of this.remoteHumans) {
      if (!human.alive) continue;
      human.x = lerp(human.x, human.targetX, k);
      human.z = lerp(human.z, human.targetZ, k);
      let diff = human.targetYaw - human.yaw;
      while (diff > Math.PI) diff -= TAU;
      while (diff < -Math.PI) diff += TAU;
      human.yaw += diff * Math.min(1, dt * 12);
      const bob = Math.abs(Math.sin(nowSec * 8.5 + human.x)) * 0.045;
      human.group.position.set(human.x, bob, human.z);
      human.group.rotation.y = human.yaw;
      if (human.label) {
        const camAngle = Math.atan2(this.camera.position.x - human.x, this.camera.position.z - human.z);
        human.label.rotation.y = camAngle - human.yaw;
      }
    }
  }

  private updateBotsClient(dt: number, nowSec: number) {
    const k = 1 - Math.exp(-dt * 16);
    for (const bot of this.bots) {
      if (!bot.alive) continue;
      bot.x = lerp(bot.x, bot.netX, k);
      bot.z = lerp(bot.z, bot.netZ, k);
      let diff = bot.netYaw - bot.yaw;
      while (diff > Math.PI) diff -= TAU;
      while (diff < -Math.PI) diff += TAU;
      bot.yaw += diff * Math.min(1, dt * 10);
      bot.group.position.set(bot.x, Math.abs(Math.sin(nowSec * 8.5 + bot.phase)) * 0.045, bot.z);
      bot.group.rotation.y = bot.yaw;
      bot.group.rotation.z = Math.sin(nowSec * 8.5 + bot.phase) * 0.02;
      if (bot.label) {
        const camAngle = Math.atan2(this.camera.position.x - bot.x, this.camera.position.z - bot.z);
        bot.label.rotation.y = camAngle - bot.yaw;
      }
      if (bot.hitFlash > 0) {
        bot.hitFlash = Math.max(0, bot.hitFlash - dt);
        bot.bodyMat.emissive.setRGB(1, 1, 1);
        bot.bodyMat.emissiveIntensity = bot.hitFlash * 5;
      } else if (bot.bodyMat.emissiveIntensity !== 0) {
        bot.bodyMat.emissiveIntensity = 0;
      }
    }
  }

  private tryInteract() {
    if (this.phase !== 'playing') return;
    let best: ChestObj | null = null;
    let bestD = 3.0;
    for (const chest of this.chests) {
      if (chest.opened) continue;
      const d = Math.hypot(chest.x - this.px, chest.z - this.pz);
      if (d < bestD) {
        bestD = d;
        best = chest;
      }
    }
    if (best) this.openChest(best);
  }

  private openChest(chest: ChestObj) {
    if (chest.opened) return;
    chest.opened = true;
    chest.opening = 0;
    chest.beam.visible = false;
    this.audio.chest();
    this.shockwave(chest.x, chest.z, this.era.accent2);
    this.addFeed('Chest opened', 'info');

    const rollRarity = () => {
      const luck = this.lootLuck();
      const r = this.rng();
      if (r < 0.03 + luck * 0.08) return 3;
      if (r < 0.13 + luck * 0.27) return 2;
      if (r < 0.4 + luck * 0.35) return 1;
      return 0;
    };
    const scatter = (i: number) => {
      const angle = this.rng() * TAU;
      const radius = 1.3 + this.rng() * 0.5;
      let x = chest.x + Math.cos(angle) * radius;
      let z = chest.z + Math.sin(angle) * radius;
      const fixed = this.resolveCircle(x, z, 0.35, false);
      x = fixed.x;
      z = fixed.z;
      void i;
      return { x, z };
    };
    const kinds: WeaponKind[] = ['ar', 'shotgun', 'sniper'];
    const wKind = kinds[Math.floor(this.rng() * kinds.length)];
    const wPos = scatter(0);
    this.spawnPickup('weapon', wPos.x, wPos.z, wKind, rollRarity());
    const extraPos = scatter(1);
    const roll = this.rng();
    const extraAmount = 30 * this.woodMult();
    if (roll < 0.34) this.spawnPickup('shield', extraPos.x, extraPos.z, undefined, 35);
    else if (roll < 0.54) this.spawnPickup('med', extraPos.x, extraPos.z, undefined, 35);
    else if (roll < 0.8) this.spawnPickup('wood', extraPos.x, extraPos.z, undefined, extraAmount);
    else this.spawnPickup('ammo', extraPos.x, extraPos.z);
    const thirdPos = scatter(2);
    this.spawnPickup('wood', thirdPos.x, thirdPos.z, undefined, extraAmount);
    this.emitHudSoon();
  }

  private spawnPickup(kind: PickupKind, x: number, z: number, weaponKind?: WeaponKind, rarityOrAmount?: number) {
    const { era } = this;
    this.pickupSeq += 1;
    const group = new THREE.Group();
    group.position.set(x, 0, z);
    const inner = new THREE.Group();
    let beamColor = '#d7dce2';

    if (kind === 'weapon') {
      const rIdx = rarityOrAmount ?? 0;
      beamColor = RARITY_COLORS[rIdx];
      const mat = new THREE.MeshStandardMaterial({ color: beamColor, emissive: new THREE.Color(beamColor), emissiveIntensity: 1.1, roughness: 0.35, metalness: 0.35 });
      const gun = new THREE.Mesh(new THREE.BoxGeometry(1.0, 0.18, 0.2), mat);
      gun.rotation.z = 0.12;
      inner.add(gun);
      const stock = new THREE.Mesh(new THREE.BoxGeometry(0.32, 0.14, 0.28), mat);
      stock.position.set(-0.48, -0.05, 0);
      stock.rotation.z = -0.48;
      inner.add(stock);
      const scope = new THREE.Mesh(new THREE.BoxGeometry(0.24, 0.15, 0.16), new THREE.MeshStandardMaterial({ color: '#22252d', roughness: 0.5 }));
      scope.position.set(0.08, 0.16, 0);
      inner.add(scope);
      inner.position.y = 0.72;
    } else if (kind === 'shield') {
      beamColor = '#4aa8ff';
      const mat = new THREE.MeshStandardMaterial({ color: '#4aa8ff', emissive: new THREE.Color('#2b7bff'), emissiveIntensity: 1.2, roughness: 0.25, metalness: 0.2 });
      const cyl = new THREE.Mesh(new THREE.CylinderGeometry(0.22, 0.27, 0.58, 8), mat);
      inner.add(cyl);
      inner.position.y = 0.7;
    } else if (kind === 'med') {
      beamColor = '#6bf0a8';
      const box = new THREE.Mesh(new THREE.BoxGeometry(0.46, 0.46, 0.3), new THREE.MeshStandardMaterial({ color: '#f4f8f5', roughness: 0.5 }));
      inner.add(box);
      for (const horizontal of [true, false]) {
        const cross = new THREE.Mesh(new THREE.BoxGeometry(horizontal ? 0.32 : 0.1, horizontal ? 0.1 : 0.32, 0.33), new THREE.MeshStandardMaterial({ color: '#22c97a', emissive: new THREE.Color('#22c97a'), emissiveIntensity: 0.5 }));
        inner.add(cross);
      }
      inner.position.y = 0.72;
    } else if (kind === 'wood') {
      beamColor = '#e2b06e';
      const mat = new THREE.MeshStandardMaterial({ color: this.woodBaseColor ?? '#b6844b', roughness: 0.95 });
      for (let i = 0; i < 2; i++) {
        const log = new THREE.Mesh(new THREE.CylinderGeometry(0.15, 0.15, 0.72, 7), mat);
        log.rotation.z = Math.PI / 2;
        log.position.set(0, i === 0 ? 0 : 0.29, i === 0 ? -0.12 : 0.16);
        inner.add(log);
      }
      inner.position.y = 0.62;
    } else {
      beamColor = '#ffd166';
      const box = new THREE.Mesh(new THREE.BoxGeometry(0.62, 0.4, 0.42), new THREE.MeshStandardMaterial({ color: '#c5a14a', roughness: 0.6, metalness: 0.25 }));
      inner.add(box);
      const band = new THREE.Mesh(new THREE.BoxGeometry(0.66, 0.12, 0.46), new THREE.MeshStandardMaterial({ color: era.accent2, emissive: new THREE.Color(era.accent2), emissiveIntensity: 0.6 }));
      inner.add(band);
      inner.position.y = 0.66;
    }
    group.add(inner);
    const beam = new THREE.Mesh(
      new THREE.CylinderGeometry(0.07, 0.16, 2.8, 8, 1, true),
      new THREE.MeshBasicMaterial({ color: beamColor, transparent: true, opacity: 0.34, depthWrite: false, blending: THREE.AdditiveBlending }),
    );
    beam.position.y = 1.7;
    group.add(beam);
    const ring = new THREE.Mesh(
      new THREE.RingGeometry(0.55, 0.68, 24),
      new THREE.MeshBasicMaterial({ color: beamColor, transparent: true, opacity: 0.65, side: THREE.DoubleSide, depthWrite: false }),
    );
    ring.rotation.x = -Math.PI / 2;
    ring.position.y = 0.04;
    group.add(ring);
    this.scene.add(group);

    this.pickups.push({
      id: this.pickupSeq,
      kind,
      group,
      inner,
      beam,
      x,
      z,
      age: 0,
      weaponKind,
      rarityIdx: kind === 'weapon' ? rarityOrAmount ?? 0 : undefined,
      amount: kind === 'wood' || kind === 'shield' || kind === 'med' ? rarityOrAmount ?? 30 : undefined,
      phase: this.rng() * TAU,
      collected: false,
    });
  }

  private collectPickup(p: PickupObj): boolean {
    if (p.kind === 'weapon') {
      const base = WEAPON_BASE.find((b) => b.kind === p.weaponKind) ?? WEAPON_BASE[0];
      const slot = WEAPON_BASE.indexOf(base);
      const w = this.weapons[slot];
      const rIdx = p.rarityIdx ?? 0;
      const rarityName = RARITY_NAMES[rIdx];
      if (rIdx > w.rarityIdx) {
        w.rarityIdx = rIdx;
        w.reserve = Math.min(base.reserveMax + 30, w.reserve + 30);
        this.muzzle.material = new THREE.MeshBasicMaterial({ color: RARITY_COLORS[rIdx] });
        this.toast(`${rarityName} ${base.name} equipped`);
        this.addFeed(`Found ${rarityName.toLowerCase()} ${base.name}`, 'you');
      } else {
        w.reserve = Math.min(base.reserveMax + 30, w.reserve + base.ammoBox);
        if (rIdx > 0) this.addFeed(`${rarityName} ${base.name} → ammo`, 'info');
      }
      this.audio.pickup();
      return true;
    }
    if (p.kind === 'shield') {
      if (this.shield >= this.maxShield) return false;
      this.shield = Math.min(this.maxShield, this.shield + (p.amount ?? 35));
      this.audio.pickup();
      this.toast(`Shield +${p.amount ?? 35}`);
      return true;
    }
    if (p.kind === 'med') {
      if (this.health >= 100) return false;
      this.health = Math.min(100, this.health + (p.amount ?? 35));
      this.audio.pickup();
      this.toast(`Health +${p.amount ?? 35}`);
      return true;
    }
    if (p.kind === 'wood') {
      this.wood += p.amount ?? 30;
      this.audio.pickup();
      this.toast(`Wood +${p.amount ?? 30}`);
      return true;
    }
    if (p.kind === 'ammo') {
      this.weapons.forEach((w) => {
        w.reserve = Math.min(w.base.reserveMax, w.reserve + w.base.ammoBox);
      });
      this.audio.pickup();
      this.toast('Ammo restocked');
      return true;
    }
    return true;
  }

  private tryHarvest() {
    if (this.phase !== 'playing') return;
    let best: TreeObj | null = null;
    let bestD = 3.4;
    for (const tree of this.trees) {
      if (!tree.alive) continue;
      const d = Math.hypot(tree.x - this.px, tree.z - this.pz);
      if (d < bestD) {
        bestD = d;
        best = tree;
      }
    }
    if (!best) return;
    const amount = 40 * this.woodMult();
    best.alive = false;
    best.group.visible = false;
    this.wood += amount;
    this.audio.build();
    this.shockwave(best.x, best.z, '#e4b676');
    this.toast(`Wood +${amount}`);
    this.emitHudSoon();
  }

  private tryBuild() {
    if (this.phase !== 'playing') return;
    const cost = 30;
    if (this.wood < cost) {
      this.toast('Need 30 wood — harvest a tree with F');
      return;
    }
    const snapped = Math.round(this.playerYaw / (Math.PI / 2)) * (Math.PI / 2);
    const fx = Math.sin(snapped);
    const fz = Math.cos(snapped);
    const cx = this.px + fx * 2.85;
    const cz = this.pz + fz * 2.85;
    const hx = Math.abs(fz) > 0.5 ? 2.25 : 0.3;
    const hz = Math.abs(fz) > 0.5 ? 0.3 : 2.25;
    if (Math.hypot(cx, cz) > 79) {
      this.toast('Too close to the shoreline');
      return;
    }
    const collides = [...this.buildingCols, ...this.wallCols].some((b) => Math.abs(cx - b.x) < hx + b.hx + 0.05 && Math.abs(cz - b.z) < hz + b.hz + 0.05);
    if (collides) {
      this.toast('No room to build there');
      return;
    }
    // The player should never be trapped inside a freshly placed wall.
    const playerInside = Math.abs(this.px - cx) < hx + 0.48 && Math.abs(this.pz - cz) < hz + 0.48;
    if (playerInside) {
      this.toast('Step back and try again');
      return;
    }
    this.wood -= cost;
    const wall = this.spawnWall(cx, cz, snapped, 140 * this.buildMult());
    if (!wall) {
      this.wood += cost;
      return;
    }
    this.audio.build();
    this.shockwave(cx, cz, this.era.accent2);
    this.emitHudSoon();
  }

  private spawnWall(cx: number, cz: number, snapped: number, maxHp: number): WallObj | null {
    if (Math.hypot(cx, cz) > 79) return null;
    const fx = Math.sin(snapped);
    const fz = Math.cos(snapped);
    const hx = Math.abs(fz) > 0.5 ? 2.25 : 0.3;
    const hz = Math.abs(fz) > 0.5 ? 0.3 : 2.25;
    const collides = [...this.buildingCols, ...this.wallCols].some((b) => Math.abs(cx - b.x) < hx + b.hx + 0.05 && Math.abs(cz - b.z) < hz + b.hz + 0.05);
    if (collides) return null;
    void fx;

    const group = new THREE.Group();
    group.position.set(cx, 1.62, cz);
    group.rotation.y = snapped;
    const mat = new THREE.MeshStandardMaterial({ color: this.wallBaseColor, roughness: 0.9 });
    const panel = new THREE.Mesh(new THREE.BoxGeometry(4.5, 3.24, 0.3), mat);
    panel.castShadow = true;
    panel.receiveShadow = true;
    group.add(panel);
    const darkWood = new THREE.MeshStandardMaterial({ color: this.wallBaseColor.clone().multiplyScalar(0.72), roughness: 0.95 });
    for (let i = -1; i <= 1; i += 2) {
      const rib = new THREE.Mesh(new THREE.BoxGeometry(0.22, 3.24, 0.38), darkWood);
      rib.position.x = i * 1.35;
      group.add(rib);
    }
    for (let i = -1; i <= 1; i += 2) {
      const beam = new THREE.Mesh(new THREE.BoxGeometry(4.56, 0.26, 0.4), darkWood);
      beam.position.y = i * 1.18;
      group.add(beam);
    }
    const emblemMat = new THREE.MeshStandardMaterial({ color: this.era.accent2, emissive: new THREE.Color(this.era.accent2), emissiveIntensity: 0.6 });
    const emblem = new THREE.Mesh(new THREE.BoxGeometry(0.56, 0.56, 0.36), emblemMat);
    emblem.rotation.z = Math.PI / 4;
    emblem.position.y = 0.05;
    group.add(emblem);
    this.scene.add(group);

    const wall: WallObj = { group, material: mat, x: cx, z: cz, hx, hz, hp: maxHp, maxHp, born: performance.now() };
    const col: BoxCollider = { x: cx, z: cz, hx, hz, wall };
    this.walls.push(wall);
    this.wallCols.push(col);
    if (this.walls.length > 22) {
      const oldest = this.walls.shift();
      if (oldest) this.removeWall(oldest);
    }
    return wall;
  }

  private botBuildCover(bot: Bot, attackerX: number, attackerZ: number) {
    const nowSec = performance.now() / 1000;
    if (nowSec < bot.nextBuildAt || !bot.alive) return;
    const ang = Math.atan2(attackerX - bot.x, attackerZ - bot.z);
    const snapped = Math.round(ang / (Math.PI / 2)) * (Math.PI / 2);
    const cx = bot.x + Math.sin(snapped) * 2.65;
    const cz = bot.z + Math.cos(snapped) * 2.65;
    const wall = this.spawnWall(cx, cz, snapped, 88 + bot.tier.buildChance * 110);
    if (!wall) return;
    bot.nextBuildAt = nowSec + 5.5 + this.rng() * 2.5;
    this.shockwave(cx, cz, bot.tier.color);
  }

  private damageWall(wall: WallObj, amount: number) {
    if (!this.walls.includes(wall)) return;
    wall.hp -= amount;
    const ratio = clamp(wall.hp / wall.maxHp, 0, 1);
    wall.material.color.copy(this.wallBaseColor).lerp(new THREE.Color('#5f3b2a'), 1 - ratio);
    if (wall.hp <= 0) this.removeWall(wall);
  }

  private removeWall(wall: WallObj) {
    const idx = this.walls.indexOf(wall);
    if (idx >= 0) this.walls.splice(idx, 1);
    const cidx = this.wallCols.findIndex((c) => c.wall === wall);
    if (cidx >= 0) this.wallCols.splice(cidx, 1);
    if (wall.group.parent) wall.group.parent.remove(wall.group);
    disposeObject(wall.group);
  }

  /* ------------------------------------------------------------------ */
  /*  Rival AI                                                           */
  /* ------------------------------------------------------------------ */

  private getEntityPos(id: number): { x: number; z: number; alive: boolean } {
    if (id === 0) return { x: this.px, z: this.pz, alive: this.health > 0 && (this.phase === 'playing' || this.phase === 'paused' || this.phase === 'victory') };
    if (id >= 1000) {
      const human = this.remoteHumans[id - 1000];
      return human ? { x: human.x, z: human.z, alive: human.alive } : { x: 0, z: 0, alive: false };
    }
    const bot = this.bots.find((b) => b.id === id - 1);
    return bot ? { x: bot.x, z: bot.z, alive: bot.alive } : { x: 0, z: 0, alive: false };
  }

  private pickBotTarget(bot: Bot, nowSec: number) {
    let bestId = -1;
    let bestScore = bot.range + 3;
    const candidates: Array<{ id: number; x: number; z: number; health: number }> = [{ id: 0, x: this.px, z: this.pz, health: this.health }];
    if (this.health <= 0) candidates.length = 0;
    for (const other of this.bots) {
      if (other.id !== bot.id && other.alive) candidates.push({ id: other.id + 1, x: other.x, z: other.z, health: other.health });
    }
    for (let i = 0; i < this.remoteHumans.length; i++) {
      const human = this.remoteHumans[i];
      if (human.alive) candidates.push({ id: 1000 + i, x: human.x, z: human.z, health: 100 });
    }
    for (const c of candidates) {
      const d = Math.hypot(c.x - bot.x, c.z - bot.z);
      if (d > bot.range + 3) continue;
      // Better tiers pick weakened or closer targets; rookies just take the nearest.
      const score = d - (100 - c.health) * (bot.tier.key === 'rookie' ? 0 : 0.06);
      if (score < bestScore) {
        bestScore = score;
        bestId = c.id;
      }
    }
    bot.target = bestId;
    void nowSec;
  }

  private updateBots(dt: number, nowSec: number) {
    const safeR = this.stormRadius;
    const cx = this.stormCenterX;
    const cz = this.stormCenterZ;

    for (const bot of this.bots) {
      if (!bot.alive) continue;
      if (bot.hitFlash > 0) {
        bot.hitFlash = Math.max(0, bot.hitFlash - dt);
        bot.bodyMat.emissive.setRGB(1, 1, 1);
        bot.bodyMat.emissiveIntensity = bot.hitFlash * 5;
      } else if (bot.bodyMat.emissiveIntensity !== 0) {
        bot.bodyMat.emissiveIntensity = 0;
      }

      // Veteran+ rivals patch themselves up (and recharge shields at Elite+).
      if (bot.tier.regen > 0 && nowSec - bot.lastHitAt > 4) {
        if (bot.health < 100) bot.health = Math.min(100, bot.health + bot.tier.regen * dt);
        if (bot.shield < bot.maxShield && (bot.tier.key === 'elite' || bot.tier.key === 'champion')) {
          bot.shield = Math.min(bot.maxShield, bot.shield + bot.tier.regen * 0.6 * dt);
        }
      }

      const distC = Math.hypot(bot.x - cx, bot.z - cz);
      const outside = distC > Math.max(0.4, safeR - 1.4);

      if (nowSec >= bot.nextThink) {
        bot.nextThink = nowSec + bot.tier.reaction * (0.85 + this.rng() * 0.3);
        if (bot.target !== -1) {
          const tp = this.getEntityPos(bot.target);
          if (!tp.alive || Math.hypot(tp.x - bot.x, tp.z - bot.z) > bot.range + 5) bot.target = -1;
        }
        if (bot.target === -1 && this.rng() < 0.85) this.pickBotTarget(bot, nowSec);
        if (bot.target === -1 && (nowSec >= bot.waypointAt || Math.hypot(bot.waypointX - bot.x, bot.waypointZ - bot.z) < 2)) {
          const bound = Math.max(1.5, safeR * 0.72);
          const angle = this.rng() * TAU;
          const r = Math.sqrt(this.rng()) * bound;
          bot.waypointX = cx + Math.cos(angle) * r;
          bot.waypointZ = cz + Math.sin(angle) * r;
          bot.waypointAt = nowSec + 4 + this.rng() * 4;
        }
      }

      let moveX = 0;
      let moveZ = 0;
      let moveSpeed = bot.speed;
      const target = bot.target !== -1 ? this.getEntityPos(bot.target) : null;
      const td = target ? Math.hypot(target.x - bot.x, target.z - bot.z) : 0;

      if (outside || safeR <= 0.8) {
        // Storm priority: head for the middle of the next safe circle.
        const angle = safeR <= 0.8 ? bot.phase : bot.phase + nowSec * 0.12;
        const tx = cx + Math.cos(angle) * safeR * 0.45;
        const tz = cz + Math.sin(angle) * safeR * 0.45;
        moveX = tx - bot.x;
        moveZ = tz - bot.z;
        moveSpeed = bot.speed * 1.25;
      } else if (target && td > 0.1) {
        const dx = (target.x - bot.x) / td;
        const dz = (target.z - bot.z) / td;
        const preferred = bot.tier.preferredRange;
        if (td > preferred + 2.5) {
          moveX = dx;
          moveZ = dz;
        } else if (td < preferred - 3) {
          moveX = -dx;
          moveZ = -dz;
        } else {
          moveX = -dz * bot.strafe;
          moveZ = dx * bot.strafe;
        }
        moveSpeed = bot.speed * 1.1;
      } else {
        const dx = bot.waypointX - bot.x;
        const dz = bot.waypointZ - bot.z;
        if (Math.hypot(dx, dz) > 1.4) {
          moveX = dx;
          moveZ = dz;
        }
        moveSpeed = bot.speed;
      }

      if (Math.abs(moveX) + Math.abs(moveZ) > 0.001) {
        const len = Math.hypot(moveX, moveZ) || 1;
        const nx = bot.x + (moveX / len) * moveSpeed * dt;
        const nz = bot.z + (moveZ / len) * moveSpeed * dt;
        const resolved = this.resolveCircle(nx, nz, 0.42, true);
        bot.x = resolved.x;
        bot.z = resolved.z;
      }

      // Face the target when fighting, otherwise face the direction of travel.
      let faceX = moveX;
      let faceZ = moveZ;
      if (target && bot.target !== -1) {
        faceX = target.x - bot.x;
        faceZ = target.z - bot.z;
      }
      if (Math.abs(faceX) + Math.abs(faceZ) > 0.001) {
        const goal = Math.atan2(faceX, faceZ);
        let diff = goal - bot.yaw;
        while (diff > Math.PI) diff -= TAU;
        while (diff < -Math.PI) diff += TAU;
        bot.yaw += diff * Math.min(1, dt * 9);
      }
      bot.group.rotation.y = bot.yaw;
      bot.group.position.set(bot.x, Math.abs(Math.sin(nowSec * 8.5 + bot.phase)) * 0.045, bot.z);
      bot.group.rotation.z = Math.sin(nowSec * 8.5 + bot.phase) * 0.02;

      // Fire at the current target.
      if (target && bot.target !== -1 && target.alive && td < bot.range && nowSec >= bot.nextShot) {
        bot.nextShot = nowSec + bot.fireGap * (0.85 + this.rng() * 0.3);
        const tx = target.x + (this.rng() - 0.5) * 0.9;
        const tz = target.z + (this.rng() - 0.5) * 0.9;
        const from = this.tmpV1.set(bot.x, 1.15, bot.z);
        const los = this.lineOfSight(bot.x, bot.z, target.x, target.z);
        const remoteIdx = bot.target >= 1000 ? bot.target - 1000 : -1;
        const targetIsPlayer = bot.target === 0 || remoteIdx >= 0;

        if (targetIsPlayer) {
          if (los.blocked === 'wall' && los.wall) {
            const end = this.tmpV2.set(los.wall.x, 1.4, los.wall.z);
            this.addTracer(from, end, '#ff8a7a', 0.1);
            this.damageWall(los.wall, 18);
          } else {
            const hitChance = bot.accuracy * clamp(1 - td / 46, 0.35, 1);
            const willHit = this.rng() < hitChance;
            const endX = willHit ? target.x : target.x + (this.rng() - 0.5) * 6;
            const endZ = willHit ? target.z : target.z + (this.rng() - 0.5) * 6;
            const end = this.tmpV2.set(endX, willHit ? 1.2 : 0.9 + this.rng() * 2, endZ);
            this.addTracer(from, end, '#ffad7d', 0.13);
            if (willHit) {
              const falloff = clamp(1 - td / 48, 0.55, 1);
              if (remoteIdx >= 0) {
                const human = this.remoteHumans[remoteIdx];
                if (human?.alive) this.opts.onBotDamageHuman?.(human.id, bot.damage * falloff, bot.name);
              } else {
                this.damagePlayer(bot.damage * falloff);
                this.emitHud(true);
                if (this.phase !== 'playing') break;
              }
            }
          }
        } else {
          if (los.blocked === 'building') {
            this.addTracer(from, this.tmpV2.set(tx, 1.3, tz), '#ffad7d', 0.1);
          } else {
            const willHit = this.rng() < 0.42;
            const end = this.tmpV2.set(willHit ? tx : tx + (this.rng() - 0.5) * 4, 1.2, willHit ? tz : tz + (this.rng() - 0.5) * 4);
            this.addTracer(from, end, '#ffad7d', 0.1);
            if (willHit) {
              const targetBot = this.bots.find((b) => b.id === bot.target - 1);
              if (targetBot) {
                const killed = this.damageBot(targetBot, bot.damage * 0.95, bot.id, false);
                if (killed) this.addFeed(`${bot.name} eliminated ${targetBot.name}`, 'info');
              }
            }
          }
        }
      }
    }

    // Soft separation keeps bots from stacking on the same tile.
    for (let i = 0; i < this.bots.length; i++) {
      const a = this.bots[i];
      if (!a.alive) continue;
      for (let j = i + 1; j < this.bots.length; j++) {
        const b = this.bots[j];
        if (!b.alive) continue;
        const dx = b.x - a.x;
        const dz = b.z - a.z;
        const d = Math.hypot(dx, dz);
        if (d > 0.01 && d < 1.25) {
          const push = (1.25 - d) * 0.5;
          const ux = dx / d;
          const uz = dz / d;
          const ra = this.resolveCircle(a.x - ux * push, a.z - uz * push, 0.42, true);
          a.x = ra.x;
          a.z = ra.z;
          const rb = this.resolveCircle(b.x + ux * push, b.z + uz * push, 0.42, true);
          b.x = rb.x;
          b.z = rb.z;
        }
      }
    }
  }

  /* ------------------------------------------------------------------ */
  /*  Storm                                                              */
  /* ------------------------------------------------------------------ */

  private updateStorm(dt: number) {
    if (this.stormMode === 'final') {
      this.stormDps = 12;
      return;
    }
    this.stormTimer -= dt;
    if (this.stormMode === 'wait') {
      if (this.stormTimer <= 0) {
        this.stormMode = 'shrink';
        const scale = this.stormScale();
        const shrinkBase = [13, 12, 11, 10, 10, 14][Math.min(this.stormPhaseIdx, 5)];
        this.stormTimer = shrinkBase * scale;
        this.stormDuration = this.stormTimer;
        this.stormFromX = this.stormCenterX;
        this.stormFromZ = this.stormCenterZ;
        this.stormFromR = this.stormRadius;
        this.stormDps = [1, 2, 3, 4, 6, 10][Math.min(this.stormPhaseIdx, 5)];
        this.addFeed('The storm is closing in', 'danger');
        this.audio.storm();
      }
    } else {
      const progress = clamp(1 - this.stormTimer / Math.max(0.01, this.stormDuration), 0, 1);
      const e = easeInOut(progress);
      this.stormRadius = lerp(this.stormFromR, this.stormToR, e);
      this.stormCenterX = lerp(this.stormFromX, this.stormToX, e);
      this.stormCenterZ = lerp(this.stormFromZ, this.stormToZ, e);
      if (this.stormTimer <= 0) {
        this.stormRadius = this.stormToR;
        this.stormCenterX = this.stormToX;
        this.stormCenterZ = this.stormToZ;
        this.stormPhaseIdx += 1;
        if (this.stormPhaseIdx >= 6) {
          this.stormMode = 'final';
          this.stormTimer = 0;
          this.stormDps = 12;
          this.stormRadius = 0;
          this.addFeed('Final storm — nowhere left to hide', 'danger');
          this.audio.storm();
        } else {
          this.stormMode = 'wait';
          const scale = this.stormScale();
          const waitBase = [14, 12, 10, 9, 8, 6][Math.min(this.stormPhaseIdx, 5)];
          this.stormTimer = waitBase * scale;
          this.stormDps = [1, 2, 3, 4, 6, 10][Math.min(this.stormPhaseIdx, 5)];
          const radii = [58, 40, 26, 15, 5, 0];
          const nextR = radii[Math.min(this.stormPhaseIdx, 5)];
          const target = this.pickStormTarget(this.stormRadius, this.stormCenterX, this.stormCenterZ, nextR);
          this.stormToX = target.x;
          this.stormToZ = target.z;
          this.stormToR = nextR;
        }
      }
    }
    this.updateStormVisual();
  }

  private updateStormDamage(dt: number) {
    const pxOut = this.stormRadius <= 0.6 || Math.hypot(this.px - this.stormCenterX, this.pz - this.stormCenterZ) > this.stormRadius;
    if (pxOut && this.phase === 'playing') {
      this.damagePlayer(this.stormDps * dt, 'storm');
    }
    for (const bot of this.bots) {
      if (!bot.alive) continue;
      const out = this.stormRadius <= 0.6 || Math.hypot(bot.x - this.stormCenterX, bot.z - this.stormCenterZ) > this.stormRadius;
      if (out) {
        bot.health -= this.stormDps * 0.72 * dt;
        if (bot.health <= 0) {
          this.eliminateBot(bot, 'storm');
          this.addFeed(`The storm took ${bot.name}`, 'info');
        }
      }
    }
  }

  /* ------------------------------------------------------------------ */
  /*  Simulation & rendering                                             */
  /* ------------------------------------------------------------------ */

  private updateDrop(dt: number) {
    this.dropT = Math.min(1, this.dropT + dt / this.dropDuration);
    const t = easeInOut(this.dropT);
    this.py = lerp(44, 0, t);
    this.playerGroup.position.set(this.px, this.py, this.pz);
    this.playerGroup.rotation.y = this.playerYaw + (1 - t) * 2.4;
    this.playerGroup.rotation.z = Math.sin(this.dropT * Math.PI) * 0.16 * (1 - this.dropT * 0.5);
    this.playerGlider.visible = this.dropT < 0.96;
    this.playerGlider.scale.setScalar(0.55 + t * 0.55);
    if (this.dropT >= 1) {
      this.py = 0;
      this.playerGroup.position.y = 0;
      this.playerGroup.rotation.z = 0;
      this.playerGlider.visible = false;
      this.grounded = true;
      this.phase = 'playing';
      this.lastFrame = performance.now();
      this.nextShotAt = 0;
      this.addFeed('Touchdown — stay inside the ring', 'you');
      this.toast('Touchdown. Loot chests, build walls and outlast the storm.');
      this.audio.pickup();
      this.emitHud(true);
    }
  }

  private updatePlayer(dt: number, nowMs: number) {
    this.matchTime += dt;
    const forward = (this.keys.has('KeyW') ? 1 : 0) - (this.keys.has('KeyS') ? 1 : 0);
    const strafe = (this.keys.has('KeyD') ? 1 : 0) - (this.keys.has('KeyA') ? 1 : 0);
    const sprinting = (this.keys.has('ShiftLeft') || this.keys.has('ShiftRight')) && (forward !== 0 || strafe !== 0);
    if (forward !== 0 || strafe !== 0) {
      const len = Math.hypot(forward, strafe);
      const speed = 7.0 * this.speedMult() * (sprinting ? 1.4 : 1);
      const fx = strafe / len;
      const fz = -forward / len;
      const resolved = this.resolveCircle(this.px + fx * speed * dt, this.pz + fz * speed * dt, 0.46, true);
      this.px = resolved.x;
      this.pz = resolved.z;
    }
    const gravity = this.lowGravity() ? 17.5 : 27;
    if (!this.grounded || this.py > 0) {
      this.vy -= gravity * dt;
      this.py += this.vy * dt;
      if (this.py <= 0) {
        this.py = 0;
        this.vy = 0;
        this.grounded = true;
        this.usedDoubleJump = false;
      }
    }
    const bob = this.grounded && (forward !== 0 || strafe !== 0) ? Math.abs(Math.sin(nowMs * 0.011)) * 0.045 : 0;
    this.playerGroup.position.set(this.px, this.py + bob, this.pz);
    this.playerGroup.rotation.y = this.playerYaw;
    this.playerGroup.rotation.z = lerp(this.playerGroup.rotation.z, strafe * -0.045, Math.min(1, dt * 10));
    this.gunPivot.rotation.x = lerp(this.gunPivot.rotation.x, this.firing ? -0.05 : 0, Math.min(1, dt * 14));

    // Weapon timers.
    if (this.reloadUntil > 0 && nowMs >= this.reloadUntil) this.finishReload();
    if (this.firing) {
      const w = this.weapons[this.activeSlot];
      if (w.base.auto) this.tryFire();
    }

    // Shield regeneration
    const regen = this.shieldRegenRate();
    if (regen > 0 && this.shield < this.maxShield && this.matchTime - this.lastDamageAt > 5) {
      this.shield = Math.min(this.maxShield, this.shield + regen * dt);
    }
  }

  private updatePickups(dt: number) {
    for (const p of this.pickups) {
      if (p.collected) continue;
      p.age += dt;
      p.group.position.y = Math.sin(p.age * 3 + p.phase) * 0.075 + 0.02;
      p.inner.rotation.y += dt * 1.5;
      (p.beam.material as THREE.MeshBasicMaterial).opacity = 0.26 + Math.sin(p.age * 4 + p.phase) * 0.1;
      if (p.age > 0.45 && Math.hypot(p.x - this.px, p.z - this.pz) < 1.9) {
        if (this.collectPickup(p)) {
          p.collected = true;
          this.scene.remove(p.group);
          disposeObject(p.group);
          this.emitHudSoon();
        }
      }
    }
    if (this.pickups.some((p) => p.collected)) this.pickups = this.pickups.filter((p) => !p.collected);
  }

  private updateAmbient(dt: number, nowSec: number) {
    if (this.waterMat) this.waterMat.emissiveIntensity = 0.11 + Math.sin(nowSec * 0.8) * 0.035;
    for (const cloud of this.clouds) {
      cloud.group.position.x += cloud.speed * dt;
      if (cloud.group.position.x > 140) cloud.group.position.x = -140;
    }
    if (this.landmarkRing) this.landmarkRing.rotation.z = nowSec * 0.22;
    if (this.stormWall) {
      (this.stormWall.material as THREE.MeshBasicMaterial).opacity = 0.17 + Math.sin(nowSec * 2.1) * 0.035;
    }
    for (const chest of this.chests) {
      if (chest.opened) {
        if (chest.opening < 1) {
          chest.opening = Math.min(1, chest.opening + dt * 2.6);
          chest.lid.rotation.x = -easeOut(chest.opening) * 1.85;
        }
      } else {
        chest.beam.rotation.y += dt * 0.5;
        (chest.beam.material as THREE.MeshBasicMaterial).opacity = this.chestBeamMat.opacity;
      }
    }
    for (const p of this.pickups) {
      if (p.collected) continue;
      p.group.position.y = Math.sin(p.age * 3 + p.phase) * 0.075 + 0.02;
      p.inner.rotation.y += dt * 1.5;
      (p.beam.material as THREE.MeshBasicMaterial).opacity = 0.26 + Math.sin(p.age * 4 + p.phase) * 0.1;
    }
    for (let i = this.tracers.length - 1; i >= 0; i--) {
      const tr = this.tracers[i];
      tr.life += dt;
      tr.mat.opacity = Math.max(0, 1 - tr.life / tr.max);
      if (tr.life >= tr.max) {
        this.scene.remove(tr.line);
        tr.line.geometry.dispose();
        tr.mat.dispose();
        this.tracers.splice(i, 1);
      }
    }
    if (this.muzzleTimer > 0) {
      this.muzzleTimer -= dt;
      if (this.muzzleTimer <= 0) this.muzzle.visible = false;
    }
    for (const tree of this.trees) {
      if (tree.alive) tree.group.rotation.z = Math.sin(nowSec * 1.3 + tree.phase) * 0.012;
    }
    // Keep rival nameplates facing the camera.
    for (const bot of this.bots) {
      if (bot.alive && bot.label) {
        const camAngle = Math.atan2(this.camera.position.x - bot.x, this.camera.position.z - bot.z);
        bot.label.rotation.y = camAngle - bot.yaw;
      }
    }
  }

  private adaptQuality() {
    if (this.fps <= 0) return;
    if (this.fps < 44 && this.qualityLevel < 2) {
      this.qualityLevel += 1;
      const ratio = Math.max(0.72, this.basePixelRatio - 0.25 * this.qualityLevel);
      this.renderer.setPixelRatio(ratio);
      const width = this.container.clientWidth || window.innerWidth;
      const height = this.container.clientHeight || window.innerHeight;
      this.renderer.setSize(width, height, false);
      const canvas = this.renderer.domElement;
      canvas.style.width = '100%';
      canvas.style.height = '100%';
      if (this.qualityLevel >= 2 && this.grassMesh) this.grassMesh.visible = false;
    }
  }

  private updateCamera(dt: number, nowSec: number) {
    const desiredPos = this.tmpV1;
    const desiredLook = this.tmpV2;
    if (this.phase === 'dropping') {
      desiredPos.set(this.px + 4, this.py + 9.5, this.pz + 13);
      desiredLook.set(this.px, this.py + 2.2, this.pz - 2.5);
    } else if (this.phase === 'victory') {
      const angle = nowSec * 0.22;
      desiredPos.set(this.px + Math.sin(angle) * 11, 6.4, this.pz + Math.cos(angle) * 11);
      desiredLook.set(this.px, 1.5 + this.py, this.pz);
    } else {
      const shakeX = (this.rng() - 0.5) * 2 * this.shake;
      const shakeY = (this.rng() - 0.5) * 2 * this.shake;
      desiredPos.set(this.px + shakeX, 11.9 + this.py * 0.24 + shakeY, this.pz + 13.4);
      desiredLook.set(this.px + (this.aimPoint.x - this.px) * 0.07 + shakeX * 0.4, 1.7 + this.py * 0.32, this.pz - 2.6 + shakeY * 0.4);
    }
    const follow = this.phase === 'dropping' ? 4.2 : this.phase === 'victory' ? 2.2 : 8.5;
    const k = 1 - Math.exp(-dt * follow);
    this.camPos.lerp(desiredPos, k);
    this.camLook.lerp(desiredLook, k);
    this.camera.position.copy(this.camPos);
    this.camera.lookAt(this.camLook);
    this.shake = Math.max(0, this.shake - dt * 1.9);
    if (this.phase === 'playing') this.camera.lookAt(this.camLook);
  }

  private frame(dt: number, nowMs: number) {
    const nowSec = nowMs / 1000;
    this.fpsFrames += 1;
    this.fpsTime += dt;
    if (this.fpsTime >= 0.5) {
      this.fps = Math.round(this.fpsFrames / this.fpsTime);
      this.fpsFrames = 0;
      this.fpsTime = 0;
      this.adaptQuality();
    }
    this.updateAmbient(dt, nowSec);

    if (this.phase === 'paused') {
      this.renderer.render(this.scene, this.camera);
      return;
    }
    if (this.phase === 'dropping') {
      this.updateDrop(dt);
    } else if (this.phase === 'playing') {
      this.updateAim();
      if (!this.netClient) this.updateStorm(dt);
      this.updatePlayer(dt, nowMs);
      if (this.phase === 'playing') {
        this.updatePickups(dt);
        this.updateStormDamage(dt);
      }
      if (this.phase === 'playing') {
        if (this.netClient) this.updateBotsClient(dt, nowSec);
        else this.updateBots(dt, nowSec);
      }
    } else if (!this.netClient && this.phase === 'eliminated' && this.remoteAliveCount() > 0) {
      // The host keeps the shared storm and bots running after being knocked out.
      this.updateStorm(dt);
      this.updateStormDamage(dt);
      this.updateBots(dt, nowSec);
    }
    if (this.netClient && this.phase === 'eliminated') this.updateBotsClient(dt, nowSec);
    this.updateRemoteHumans(dt, nowSec);
    this.updateStormVisual();
    this.updateCamera(dt, nowSec);
    this.renderer.render(this.scene, this.camera);
    if (this.phase === 'playing') this.emitHud(false);
  }

  private emitHudSoon() {
    if (this.phase === 'playing') this.emitHud(false);
    else this.emitHud(true);
  }

  private emitHud(force = false) {
    const now = performance.now();
    if (!force && now - this.lastEmit < 85) return;
    this.lastEmit = now;

    const weapons: WeaponView[] = this.weapons.map((w, i) => ({
      slot: i + 1,
      name: `${w.rarityIdx === 0 ? '' : RARITY_NAMES[w.rarityIdx] + ' '}${w.base.name}`,
      kind: w.base.kind,
      rarity: RARITY_NAMES[w.rarityIdx],
      rarityColor: RARITY_COLORS[w.rarityIdx],
      mag: w.mag,
      magSize: w.base.mag,
      reserve: w.reserve,
      active: i === this.activeSlot,
    }));

    let prompt: HudState['prompt'] = null;
    if (this.phase === 'playing') {
      let nearChest = false;
      let nearTree = false;
      for (const c of this.chests) {
        if (!c.opened && Math.hypot(c.x - this.px, c.z - this.pz) < 3.0) {
          nearChest = true;
          break;
        }
      }
      if (!nearChest) {
        for (const t of this.trees) {
          if (t.alive && Math.hypot(t.x - this.px, t.z - this.pz) < 3.4) {
            nearTree = true;
            break;
          }
        }
      }
      const w = this.weapons[this.activeSlot];
      if (nearChest) prompt = { key: 'E', label: 'Open chest' };
      else if (nearTree) prompt = { key: 'F', label: 'Harvest wood' };
      else if (w.mag <= 0 && w.reserve > 0 && this.reloadUntil === 0) prompt = { key: 'R', label: 'Reload' };
    }

    let stormLabel = 'Storm closes in';
    let stormTime = Math.ceil(Math.max(0, this.stormTimer));
    if (this.phase === 'dropping') {
      stormLabel = 'Drop in progress';
      stormTime = 0;
    } else if (this.stormMode === 'shrink') {
      stormLabel = 'Storm closing';
    } else if (this.stormMode === 'final') {
      stormLabel = 'Final storm';
      stormTime = 0;
    }

    const stormOutside = this.phase === 'playing' && (this.stormRadius <= 0.6 || Math.hypot(this.px - this.stormCenterX, this.pz - this.stormCenterZ) > this.stormRadius);
    const reloadRemaining = this.reloadUntil > now ? (this.reloadUntil - now) / 1000 : 0;
    const playerAlive = this.phase !== 'eliminated' && this.health > 0;
    const remoteCount = this.remoteHumans.length;
    const remoteAlive = this.remoteAliveCount();
    const alive = this.phase === 'victory' ? 1 : this.aliveBots + (playerAlive ? 1 : 0) + remoteAlive;
    const totalPlayers = this.era.bots + remoteCount;

    const state: HudState = {
      phase: this.phase,
      alive: this.phase === 'dropping' ? totalPlayers : alive,
      total: totalPlayers,
      kills: this.kills,
      health: Math.max(0, Math.ceil(this.health)),
      shield: Math.max(0, Math.ceil(this.shield)),
      maxShield: this.maxShield,
      wood: this.wood,
      reloading: reloadRemaining,
      reloadTotal: reloadRemaining > 0 ? this.reloadTotal : 0,
      stormLabel,
      stormTime,
      stormOutside,
      stormPhase: Math.min(6, this.stormPhaseIdx + 1),
      weapons,
      prompt,
      feed: this.feed.filter((f) => now - f.t < 5200).map(({ id, text, tone }) => ({ id, text, tone })),
      popups: this.popups.filter((p) => now - p.t < 800).map(({ id, x, y, amount, kind }) => ({ id, x, y, amount, kind })),
      hitSeq: this.hitSeq,
      hurtSeq: this.hurtSeq,
      killSeq: this.killSeq,
      dropProgress: this.dropT,
      placement: this.placement,
      matchTime: this.matchTime,
      muted: this.muted,
      backend: this.backend,
      fps: this.fps,
    };
    this.opts.onState(state);
  }
}
