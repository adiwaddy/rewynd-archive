import * as THREE from 'three';
import type { GameCallbacks, GameSnapshot, GameStatus, MapMarker } from './types';

const clamp = THREE.MathUtils.clamp;
export const WORLD_SIZE = 240;

export const MAP_MARKERS: MapMarker[] = [
  { id: 'doom', label: 'Doomstadt Citadel', subtitle: 'God Emperor Doom', x: 0, z: 0, color: '#9dff6d', kind: 'boss' },
  { id: 'herald', label: 'Celestial Fall', subtitle: 'The Herald', x: 54, z: 32, color: '#c19aff', kind: 'boss' },
  { id: 'commander', label: 'Kingdom of Manhattan', subtitle: 'Doom Commander', x: -56, z: -31, color: '#ffaf54', kind: 'boss' },
  { id: 'academy', label: 'X-Academy', subtitle: 'Legendary cache', x: -6, z: -66, color: '#f4e86c', kind: 'loot' },
  { id: 'wakanda', label: 'Wakandan Reach', subtitle: 'Supply caches', x: 61, z: 58, color: '#8bc8ff', kind: 'city' },
  { id: 'raft', label: 'The Raft', subtitle: 'High-tier loot', x: -70, z: 44, color: '#8bc8ff', kind: 'city' },
  { id: 'sanctum', label: 'Sanctum Sanctorum', subtitle: 'Mystic supplies', x: 12, z: 69, color: '#d5a7ff', kind: 'loot' },
];

const WEAPONS = [
  { id: 'doom-rifle', name: 'Doomsday Rifle', shortName: 'DOOM RIFLE', rarity: 'Legendary', rarityColor: '#ffc64b', magazine: 30, reserve: 150, fireRate: 0.115, reloadTime: 1.7, damage: 19, pellets: 1, spread: 0.006, auto: true },
  { id: 'stark-smg', name: 'Stark Repeater', shortName: 'STARK REPEATER', rarity: 'Epic', rarityColor: '#b57cff', magazine: 42, reserve: 168, fireRate: 0.073, reloadTime: 1.4, damage: 10, pellets: 1, spread: 0.013, auto: true },
  { id: 'asgard-shotgun', name: 'Asgardian Scattergun', shortName: 'ASGARD SCATTERGUN', rarity: 'Epic', rarityColor: '#68baff', magazine: 6, reserve: 36, fireRate: 0.78, reloadTime: 2.1, damage: 12, pellets: 8, spread: 0.047, auto: false },
];

interface WeaponState {
  ammo: number;
  reserve: number;
  reloading: number;
}

interface Enemy {
  id: string;
  name: string;
  kind: 'bot' | 'doom' | 'herald' | 'commander';
  group: THREE.Group;
  pos: THREE.Vector3;
  health: number;
  maxHealth: number;
  cooldown: number;
  phase: number;
  active: boolean;
  alive: boolean;
  home: THREE.Vector3;
}

interface Projectile {
  mesh: THREE.Mesh;
  velocity: THREE.Vector3;
  life: number;
  damage: number;
}

interface Particle {
  mesh: THREE.Mesh;
  velocity: THREE.Vector3;
  life: number;
  maxLife: number;
}

interface DamageText {
  sprite: THREE.Sprite;
  life: number;
}

interface Pickup {
  id: string;
  kind: 'ammo' | 'shield' | 'health' | 'upgrade';
  mesh: THREE.Group;
  pos: THREE.Vector3;
}

interface Cache {
  id: string;
  group: THREE.Group;
  pos: THREE.Vector3;
  opened: boolean;
}

function terrainHeight(x: number, z: number): number {
  const base = (Math.sin(x * 0.067) * 0.8 + Math.cos(z * 0.058) * 0.7 + Math.sin((x + z) * 0.034) * 0.65);
  const centerFlatten = clamp(Math.hypot(x, z) / 35, 0, 1);
  const mountains = z < -48 ? Math.max(0, Math.sin((x + 30) * 0.04) * 3 + Math.cos(z * 0.11) * 2) : 0;
  return base * centerFlatten + mountains;
}

function seededRandom(seed: number) {
  let value = seed >>> 0;
  return () => {
    value = (value * 1664525 + 1013904223) >>> 0;
    return value / 4294967296;
  };
}

export class BattleworldGame {
  private container: HTMLElement;
  private callbacks: GameCallbacks;
  private renderer: THREE.WebGLRenderer;
  private scene = new THREE.Scene();
  private camera = new THREE.PerspectiveCamera(67, 1, 0.1, 600);
  private player = new THREE.Group();
  private playerPos = new THREE.Vector3(0, 0, 78);
  private playerVelocity = new THREE.Vector3();
  private playerYaw = 0;
  private cameraPitch = 0.08;
  private cameraRecoil = 0;
  private verticalVelocity = 0;
  private jumpHeight = 0;
  private keys = new Set<string>();
  private status: GameStatus = 'ready';
  private locked = false;
  private firing = false;
  private lastShot = 0;
  private selectedWeapon = 0;
  private weapons: WeaponState[] = [];
  private enemies: Enemy[] = [];
  private projectiles: Projectile[] = [];
  private particles: Particle[] = [];
  private damageTexts: DamageText[] = [];
  private pickups: Pickup[] = [];
  private caches: Cache[] = [];
  private colliders: Array<{ x: number; z: number; r: number }> = [];
  private health = 100;
  private shield = 75;
  private level = 1;
  private eliminations = 0;
  private bossDefeated = 0;
  private defeatedIds: string[] = [];
  private openedCaches = 0;
  private interaction = '';
  private feed: string[] = [];
  private notification = '';
  private notificationId = 0;
  private gameTime = 0;
  private lastSnapshot = 0;
  private lastDamageAt = 0;
  private lastPlayerHit = -10;
  private audio?: AudioContext;
  private animationFrame = 0;
  private lastTime = performance.now();
  private elapsed = 0;
  private rifleBonus = 0;
  private disposed = false;
  private pointerLockFailed = false;

  constructor(container: HTMLElement, callbacks: GameCallbacks) {
    this.container = container;
    this.callbacks = callbacks;
    this.renderer = new THREE.WebGLRenderer({ antialias: true, powerPreference: 'high-performance' });
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.65));
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = 1.08;
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    this.renderer.domElement.className = 'battleworld-canvas';
    this.renderer.domElement.setAttribute('aria-label', 'Playable 3D Battleworld island');
    container.appendChild(this.renderer.domElement);

    this.addWorld();
    this.createPlayer();
    this.resetRun();
    this.bindEvents();
    this.resize();
    this.updateCamera(0);
    this.emit();
    this.animate = this.animate.bind(this);
    this.animationFrame = requestAnimationFrame(this.animate);
  }

  private mat(color: string, options: Partial<THREE.MeshStandardMaterialParameters> = {}) {
    return new THREE.MeshStandardMaterial({ color, roughness: 0.82, metalness: 0.03, flatShading: true, ...options });
  }

  private mesh(geometry: THREE.BufferGeometry, material: THREE.Material, cast = true) {
    const result = new THREE.Mesh(geometry, material);
    result.castShadow = cast;
    result.receiveShadow = true;
    return result;
  }

  private addWorld() {
    this.scene.background = new THREE.Color('#85bdd1');
    this.scene.fog = new THREE.FogExp2('#91c4d2', 0.0042);
    const hemisphere = new THREE.HemisphereLight('#d9f3ff', '#526c45', 2.1);
    this.scene.add(hemisphere);
    const sun = new THREE.DirectionalLight('#fff4d1', 3.3);
    sun.position.set(-65, 90, 45);
    sun.castShadow = true;
    sun.shadow.mapSize.set(2048, 2048);
    sun.shadow.camera.left = -105;
    sun.shadow.camera.right = 105;
    sun.shadow.camera.top = 105;
    sun.shadow.camera.bottom = -105;
    sun.shadow.camera.near = 5;
    sun.shadow.camera.far = 260;
    sun.shadow.bias = -0.0008;
    this.scene.add(sun);

    const skyGeometry = new THREE.SphereGeometry(350, 24, 16);
    const skyMaterial = new THREE.ShaderMaterial({
      side: THREE.BackSide,
      depthWrite: false,
      uniforms: {
        top: { value: new THREE.Color('#357ea9') },
        horizon: { value: new THREE.Color('#c9e7e7') },
      },
      vertexShader: 'varying vec3 vPos; void main(){ vPos=position; gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0); }',
      fragmentShader: 'varying vec3 vPos; uniform vec3 top; uniform vec3 horizon; void main(){ float h=normalize(vPos).y; vec3 c=mix(horizon,top,smoothstep(-0.08,0.68,h)); gl_FragColor=vec4(c,1.0); }',
    });
    this.scene.add(new THREE.Mesh(skyGeometry, skyMaterial));

    const ocean = this.mesh(new THREE.PlaneGeometry(720, 720, 1, 1), this.mat('#4d9bb6', { roughness: 0.35, metalness: 0.15 }), false);
    ocean.rotation.x = -Math.PI / 2;
    ocean.position.y = -2.6;
    this.scene.add(ocean);

    const terrainGeometry = new THREE.PlaneGeometry(260, 260, 130, 130);
    terrainGeometry.rotateX(-Math.PI / 2);
    const positions = terrainGeometry.attributes.position;
    const colors: number[] = [];
    const color = new THREE.Color();
    for (let i = 0; i < positions.count; i += 1) {
      const x = positions.getX(i);
      const z = positions.getZ(i);
      const r = Math.hypot(x, z);
      const angle = Math.atan2(z, x);
      const edge = 119 + Math.sin(angle * 5) * 5 + Math.sin(angle * 9) * 2;
      let y = terrainHeight(x, z);
      if (r > edge) y = -4 - (r - edge) * 0.35;
      else if (r > edge - 5) y -= (r - (edge - 5)) * 0.5;
      positions.setY(i, y);
      const variation = Math.sin(x * 0.7 + z * 0.5) * 0.035;
      if (r > edge - 5) color.set('#c4c29a');
      else if (x < -30 && z > 34) color.set('#bdad73');
      else if (z < -48 && x > -42) color.set('#d7e5df');
      else if (x > 38 && z < 16) color.set('#9eaa70');
      else color.set('#7f9e66');
      color.offsetHSL(variation, 0, variation * 0.65);
      colors.push(color.r, color.g, color.b);
    }
    terrainGeometry.setAttribute('color', new THREE.Float32BufferAttribute(colors, 3));
    terrainGeometry.computeVertexNormals();
    const terrain = this.mesh(terrainGeometry, this.mat('#ffffff', { vertexColors: true, roughness: 1 }), false);
    terrain.receiveShadow = true;
    this.scene.add(terrain);

    this.addRoad(0, 79, 0, 8, 5.5);
    this.addRoad(0, 8, -56, -31, 4.5);
    this.addRoad(0, 8, 54, 32, 4.5);
    this.addRoad(-4, -6, -6, -66, 4);
    this.addRoad(4, 12, 61, 58, 4);
    this.addRoad(-4, 14, -70, 44, 3.8);

    this.addTrees();
    this.addRocksAndGrass();
    this.addClouds();
    this.addSettlements();
  }

  private addRoad(x1: number, z1: number, x2: number, z2: number, width: number) {
    const length = Math.hypot(x2 - x1, z2 - z1);
    const road = this.mesh(new THREE.BoxGeometry(width, 0.12, length), this.mat('#a9a18a', { roughness: 1 }), false);
    road.position.set((x1 + x2) / 2, terrainHeight((x1 + x2) / 2, (z1 + z2) / 2) + 0.11, (z1 + z2) / 2);
    road.rotation.y = Math.atan2(x2 - x1, z2 - z1);
    this.scene.add(road);
  }

  private addTrees() {
    const random = seededRandom(4921);
    const count = 250;
    const trunkGeometry = new THREE.CylinderGeometry(0.13, 0.24, 1.8, 5);
    const crownGeometry = new THREE.IcosahedronGeometry(1, 0);
    const pineGeometry = new THREE.ConeGeometry(1, 2.4, 6);
    const trunk = new THREE.InstancedMesh(trunkGeometry, this.mat('#6b5540'), count);
    const crowns = new THREE.InstancedMesh(crownGeometry, this.mat('#3f7450'), count);
    const pines = new THREE.InstancedMesh(pineGeometry, this.mat('#557c74'), count);
    const matrix = new THREE.Matrix4();
    const dummy = new THREE.Object3D();
    let placed = 0;
    let guard = 0;
    while (placed < count && guard < 2000) {
      guard += 1;
      const angle = random() * Math.PI * 2;
      const radius = 20 + random() * 94;
      const x = Math.cos(angle) * radius + (random() - 0.5) * 15;
      const z = Math.sin(angle) * radius + (random() - 0.5) * 15;
      if (Math.hypot(x, z) < 25 || Math.hypot(x, z - 78) < 12) continue;
      if (Math.abs(x) < 5 && z > 0) continue;
      const y = terrainHeight(x, z);
      const scale = 0.75 + random() * 1.2;
      dummy.position.set(x, y + 0.9 * scale, z);
      dummy.scale.set(scale, scale, scale);
      dummy.rotation.set(0, random() * Math.PI, 0);
      dummy.updateMatrix();
      trunk.setMatrixAt(placed, dummy.matrix);
      const isSnow = z < -48 && x > -42;
      if (isSnow) {
        dummy.position.y = y + 2.1 * scale;
        dummy.scale.set(scale, scale * 1.2, scale);
        dummy.updateMatrix();
        pines.setMatrixAt(placed, dummy.matrix);
        dummy.scale.set(0, 0, 0);
        dummy.updateMatrix();
        crowns.setMatrixAt(placed, dummy.matrix);
        pines.setColorAt(placed, new THREE.Color('#6b8f8a'));
      } else {
        dummy.position.y = y + 2.05 * scale;
        dummy.scale.set(scale * 1.1, scale * 1.35, scale * 1.1);
        dummy.updateMatrix();
        crowns.setMatrixAt(placed, dummy.matrix);
        dummy.scale.set(0, 0, 0);
        dummy.updateMatrix();
        pines.setMatrixAt(placed, dummy.matrix);
        const tint = new THREE.Color(x > 35 ? '#98834f' : '#4f7d51');
        tint.offsetHSL((random() - 0.5) * 0.08, 0, (random() - 0.5) * 0.16);
        crowns.setColorAt(placed, tint);
      }
      placed += 1;
    }
    trunk.count = placed;
    crowns.count = placed;
    pines.count = placed;
    trunk.castShadow = true;
    crowns.castShadow = true;
    pines.castShadow = true;
    this.scene.add(trunk, crowns, pines);
  }

  private addRocksAndGrass() {
    const random = seededRandom(9817);
    const rockCount = 100;
    const rocks = new THREE.InstancedMesh(new THREE.DodecahedronGeometry(0.65, 0), this.mat('#7c827b'), rockCount);
    const grass = new THREE.InstancedMesh(new THREE.ConeGeometry(0.13, 0.8, 3), this.mat('#658850'), 500);
    const dummy = new THREE.Object3D();
    for (let i = 0; i < rockCount; i += 1) {
      const angle = random() * Math.PI * 2;
      const radius = 25 + random() * 90;
      const x = Math.cos(angle) * radius;
      const z = Math.sin(angle) * radius;
      dummy.position.set(x, terrainHeight(x, z) + 0.2, z);
      dummy.scale.set(0.5 + random(), 0.45 + random(), 0.5 + random());
      dummy.rotation.set(random(), random() * 6, random());
      dummy.updateMatrix();
      rocks.setMatrixAt(i, dummy.matrix);
    }
    for (let i = 0; i < 500; i += 1) {
      const angle = random() * Math.PI * 2;
      const radius = 12 + random() * 105;
      const x = Math.cos(angle) * radius;
      const z = Math.sin(angle) * radius;
      dummy.position.set(x, terrainHeight(x, z) + 0.35, z);
      dummy.scale.set(0.5 + random(), 0.5 + random() * 0.8, 0.5 + random());
      dummy.rotation.set(0, random() * 6, 0);
      dummy.updateMatrix();
      grass.setMatrixAt(i, dummy.matrix);
    }
    rocks.castShadow = true;
    grass.castShadow = false;
    this.scene.add(rocks, grass);
  }

  private addClouds() {
    const cloudMat = this.mat('#f2f6ed', { transparent: true, opacity: 0.76, depthWrite: false });
    const random = seededRandom(722);
    for (let i = 0; i < 20; i += 1) {
      const group = new THREE.Group();
      const count = 3 + Math.floor(random() * 4);
      for (let j = 0; j < count; j += 1) {
        const puff = this.mesh(new THREE.IcosahedronGeometry(3 + random() * 3, 1), cloudMat, false);
        puff.position.set(j * 4 - count * 2, random() * 2, (random() - 0.5) * 5);
        puff.scale.y = 0.55;
        group.add(puff);
      }
      group.position.set((random() - 0.5) * 360, 48 + random() * 35, (random() - 0.5) * 360);
      group.scale.setScalar(1 + random() * 1.7);
      this.scene.add(group);
    }
  }

  private addSettlements() {
    this.addCitadel();
    this.addVillage(-6, -66, 'academy');
    this.addCity(-56, -31, '#677b79', '#b6d7c8');
    this.addCity(61, 58, '#b7954d', '#1e665f');
    this.addVillage(-70, 44, 'raft');
    this.addVillage(12, 69, 'sanctum');
    this.addVillage(54, 32, 'celestial');
    this.addVillage(-32, 60, 'village');
    this.addVillage(35, -54, 'village');
  }

  private addCitadel() {
    const stone = this.mat('#737c76');
    const dark = this.mat('#293b35');
    const green = this.mat('#276753', { metalness: 0.25 });
    const gold = this.mat('#d0a858', { metalness: 0.45 });
    const baseY = terrainHeight(0, 0);
    const platform = this.mesh(new THREE.CylinderGeometry(24, 26, 1.2, 12), stone);
    platform.position.set(0, baseY + 0.1, 0);
    this.scene.add(platform);
    const keep = this.mesh(new THREE.BoxGeometry(15, 10, 13), dark);
    keep.position.set(0, baseY + 5.5, -11);
    this.scene.add(keep);
    const roof = this.mesh(new THREE.ConeGeometry(11, 5, 4), green);
    roof.position.set(0, baseY + 13, -11);
    roof.rotation.y = Math.PI / 4;
    this.scene.add(roof);
    const spire = this.mesh(new THREE.CylinderGeometry(2.2, 3.8, 21, 8), stone);
    spire.position.set(0, baseY + 14, -13);
    this.scene.add(spire);
    const crown = this.mesh(new THREE.OctahedronGeometry(2.4), gold);
    crown.position.set(0, baseY + 25.5, -13);
    this.scene.add(crown);
    for (const [x, z] of [[-18, -10], [18, -10], [-17, 14], [17, 14]]) {
      const tower = this.mesh(new THREE.CylinderGeometry(3.4, 4, 10, 8), stone);
      tower.position.set(x, baseY + 5.4, z);
      this.scene.add(tower);
      const cap = this.mesh(new THREE.ConeGeometry(4.5, 5, 8), green);
      cap.position.set(x, baseY + 12.5, z);
      this.scene.add(cap);
      this.colliders.push({ x, z, r: 3.8 });
    }
    const wallPositions = [[-10, 17, 12, 2.4], [10, 17, 12, 2.4], [-22, 2, 2.4, 18], [22, 2, 2.4, 18]];
    wallPositions.forEach(([x, z, w, d]) => {
      const wall = this.mesh(new THREE.BoxGeometry(w, 5.5, d), stone);
      wall.position.set(x, baseY + 3, z);
      this.scene.add(wall);
    });
    const glow = new THREE.PointLight('#79ff8a', 20, 42, 2);
    glow.position.set(0, 9, 0);
    this.scene.add(glow);
    this.colliders.push({ x: 0, z: -11, r: 9 });
  }

  private addVillage(x: number, z: number, type: string) {
    const random = seededRandom(Math.round((x + 100) * 11 + (z + 100) * 7));
    const wallColor = type === 'academy' ? '#a15d45' : type === 'sanctum' ? '#805976' : '#b9aa87';
    for (let i = 0; i < 5; i += 1) {
      const bx = x + (random() - 0.5) * 26;
      const bz = z + (random() - 0.5) * 22;
      if (Math.hypot(bx - x, bz - z) < 3) continue;
      const y = terrainHeight(bx, bz);
      const w = 4 + random() * 3;
      const h = 3.3 + random() * 2.5;
      const building = this.mesh(new THREE.BoxGeometry(w, h, 5 + random() * 2), this.mat(wallColor));
      building.position.set(bx, y + h / 2, bz);
      building.rotation.y = random() * Math.PI;
      this.scene.add(building);
      const roof = this.mesh(new THREE.ConeGeometry(w * 0.78, 2.6, 4), this.mat(type === 'academy' ? '#364d5c' : '#466854'));
      roof.position.set(bx, y + h + 1.3, bz);
      roof.rotation.y = Math.PI / 4 + building.rotation.y;
      this.scene.add(roof);
      const door = this.mesh(new THREE.BoxGeometry(1.1, 2, 0.25), this.mat('#3d342c'));
      door.position.set(bx, y + 1, bz + 2.6);
      this.scene.add(door);
      this.colliders.push({ x: bx, z: bz, r: w * 0.58 });
    }
  }

  private addCity(x: number, z: number, wallColor: string, roofColor: string) {
    const random = seededRandom(Math.round((x + 100) * 31 + (z + 100) * 13));
    for (let i = 0; i < 8; i += 1) {
      const bx = x + (random() - 0.5) * 34;
      const bz = z + (random() - 0.5) * 32;
      const y = terrainHeight(bx, bz);
      const w = 4 + random() * 4;
      const h = 7 + random() * 15;
      const building = this.mesh(new THREE.BoxGeometry(w, h, w), this.mat(wallColor, { metalness: 0.12 }));
      building.position.set(bx, y + h / 2, bz);
      this.scene.add(building);
      const cap = this.mesh(new THREE.ConeGeometry(w * 0.8, 3.2, 4), this.mat(roofColor));
      cap.position.set(bx, y + h + 1.6, bz);
      cap.rotation.y = Math.PI / 4;
      this.scene.add(cap);
      for (let floor = 1; floor < Math.floor(h / 3); floor += 1) {
        const band = this.mesh(new THREE.BoxGeometry(w + 0.12, 0.22, w + 0.12), this.mat(roofColor, { emissive: roofColor, emissiveIntensity: 0.15 }));
        band.position.set(bx, y + floor * 3, bz);
        this.scene.add(band);
      }
      this.colliders.push({ x: bx, z: bz, r: w * 0.64 });
    }
  }

  private createPlayer() {
    const suit = this.mat('#334c4c');
    const vest = this.mat('#182d2c');
    const skin = this.mat('#d9ad8b');
    const dark = this.mat('#172523');
    const legs: THREE.Group[] = [];
    for (const x of [-0.25, 0.25]) {
      const legGroup = new THREE.Group();
      const leg = this.mesh(new THREE.BoxGeometry(0.34, 1.05, 0.4), suit);
      leg.position.y = -0.5;
      legGroup.add(leg);
      legGroup.position.set(x, 1.05, 0);
      this.player.add(legGroup);
      legs.push(legGroup);
    }
    const body = this.mesh(new THREE.BoxGeometry(1, 1.25, 0.55), suit);
    body.position.y = 1.85;
    this.player.add(body);
    const vestMesh = this.mesh(new THREE.BoxGeometry(1.06, 0.9, 0.62), vest);
    vestMesh.position.y = 1.85;
    this.player.add(vestMesh);
    const head = this.mesh(new THREE.SphereGeometry(0.38, 10, 8), skin);
    head.position.y = 2.9;
    this.player.add(head);
    const hair = this.mesh(new THREE.SphereGeometry(0.4, 10, 6, 0, Math.PI * 2, 0, Math.PI * 0.52), dark);
    hair.position.y = 2.97;
    this.player.add(hair);
    const backpack = this.mesh(new THREE.BoxGeometry(0.75, 0.9, 0.4), dark);
    backpack.position.set(0, 1.9, 0.44);
    this.player.add(backpack);
    for (const x of [-0.67, 0.67]) {
      const arm = this.mesh(new THREE.BoxGeometry(0.32, 1.1, 0.35), suit);
      arm.position.set(x, 1.8, -0.05);
      this.player.add(arm);
    }
    const gun = new THREE.Group();
    gun.name = 'player-weapon';
    const receiver = this.mesh(new THREE.BoxGeometry(0.23, 0.28, 1.2), this.mat('#2f4c40', { metalness: 0.55 }));
    receiver.position.z = -0.35;
    gun.add(receiver);
    const barrel = this.mesh(new THREE.CylinderGeometry(0.07, 0.07, 0.8, 8), this.mat('#1c2925'));
    barrel.rotation.x = Math.PI / 2;
    barrel.position.z = -1.25;
    gun.add(barrel);
    const core = this.mesh(new THREE.BoxGeometry(0.15, 0.16, 0.48), this.mat('#a6ff72', { emissive: '#5cff51', emissiveIntensity: 1.5 }));
    core.position.set(0, 0.2, -0.25);
    gun.add(core);
    gun.position.set(0.66, 2.03, -0.42);
    this.player.add(gun);
    this.player.userData.legs = legs;
    this.player.userData.weapon = gun;
    this.scene.add(this.player);
  }

  private resetRun() {
    this.enemies.forEach((enemy) => this.scene.remove(enemy.group));
    this.caches.forEach((cache) => this.scene.remove(cache.group));
    this.pickups.forEach((pickup) => this.scene.remove(pickup.mesh));
    this.projectiles.forEach((projectile) => this.scene.remove(projectile.mesh));
    this.particles.forEach((particle) => this.scene.remove(particle.mesh));
    this.damageTexts.forEach((text) => this.scene.remove(text.sprite));
    this.enemies = [];
    this.caches = [];
    this.pickups = [];
    this.projectiles = [];
    this.particles = [];
    this.damageTexts = [];
    this.weapons = WEAPONS.map((weapon) => ({ ammo: weapon.magazine, reserve: weapon.reserve, reloading: 0 }));
    this.selectedWeapon = 0;
    this.health = 100;
    this.shield = 75;
    this.level = 1;
    this.eliminations = 0;
    this.bossDefeated = 0;
    this.defeatedIds = [];
    this.openedCaches = 0;
    this.feed = [];
    this.gameTime = 0;
    this.rifleBonus = 0;
    this.playerPos.set(0, terrainHeight(0, 78), 78);
    this.playerYaw = 0;
    this.cameraPitch = 0.08;
    this.verticalVelocity = 0;
    this.jumpHeight = 0;
    this.firing = false;
    this.lastDamageAt = 0;
    this.lastPlayerHit = -10;

    const botSpawns = [
      [-8, 49], [10, 45], [-15, 35], [18, 32], [-34, -18], [-58, -14], [-46, -43],
      [-4, -52], [10, -68], [-17, -71], [42, 24], [58, 21], [66, 39], [53, 61],
      [-62, 48], [-77, 36], [26, 67], [7, 71], [25, -35], [-26, -48], [38, -53],
    ];
    botSpawns.forEach(([x, z], index) => this.addEnemy(`bot-${index}`, 'Doombot', 'bot', x, z, 65));
    this.addEnemy('doom', 'God Emperor Doom', 'doom', 0, 4, 1500);
    this.addEnemy('herald', 'The Herald', 'herald', 54, 32, 450);
    this.addEnemy('commander', 'Doom Commander', 'commander', -56, -31, 550);

    const cacheSpawns = [
      [5, 67], [-8, 65], [-55, -23], [-63, -38], [-6, -59], [3, -70], [56, 40],
      [61, 63], [-68, 48], [15, 69], [54, 30], [38, -49], [-32, 62], [22, -16],
    ];
    cacheSpawns.forEach(([x, z], index) => this.addCache(index, x, z));
    this.notify('WELCOME TO BATTLEWORLD • FOLLOW THE ROAD TO DOOMSTADT');
  }

  private addEnemy(id: string, name: string, kind: Enemy['kind'], x: number, z: number, health: number) {
    const group = new THREE.Group();
    const isBoss = kind !== 'bot';
    const scale = kind === 'doom' ? 1.55 : kind === 'herald' ? 1.35 : kind === 'commander' ? 1.3 : 1;
    const metal = this.mat(kind === 'herald' ? '#5f4776' : '#76817d', { metalness: 0.6, roughness: 0.4 });
    const dark = this.mat('#1c2c29');
    const accent = this.mat(kind === 'doom' ? '#d3b458' : '#51d989', { emissive: kind === 'doom' ? '#7c5a12' : '#2dff75', emissiveIntensity: 0.65, metalness: 0.3 });
    if (kind === 'doom') {
      const cloak = this.mesh(new THREE.ConeGeometry(1.25, 3, 7), this.mat('#e8e7d6'));
      cloak.position.y = 1.5;
      group.add(cloak);
    } else {
      for (const lx of [-0.24, 0.24]) {
        const leg = this.mesh(new THREE.BoxGeometry(0.35, 1.05, 0.38), dark);
        leg.position.set(lx, 0.55, 0);
        group.add(leg);
      }
    }
    const torso = this.mesh(new THREE.BoxGeometry(kind === 'bot' ? 0.95 : 1.2, 1.25, 0.65), metal);
    torso.position.y = 1.9;
    group.add(torso);
    const core = this.mesh(new THREE.BoxGeometry(0.38, 0.4, 0.1), accent);
    core.position.set(0, 1.95, 0.38);
    group.add(core);
    const head = this.mesh(new THREE.SphereGeometry(kind === 'bot' ? 0.37 : 0.46, 10, 8), kind === 'doom' ? this.mat('#b8beb9', { metalness: 0.65 }) : metal);
    head.position.y = 2.85;
    group.add(head);
    const eyes = this.mesh(new THREE.BoxGeometry(0.42, 0.08, 0.09), this.mat('#70ff79', { emissive: '#52ff69', emissiveIntensity: 3 }));
    eyes.position.set(0, 2.9, 0.38);
    group.add(eyes);
    for (const ax of [-0.75, 0.75]) {
      const shoulder = this.mesh(new THREE.SphereGeometry(0.34, 6, 5), accent);
      shoulder.position.set(ax, 2.3, 0);
      group.add(shoulder);
      const arm = this.mesh(new THREE.BoxGeometry(0.35, 1.05, 0.4), metal);
      arm.position.set(ax, 1.55, 0);
      group.add(arm);
    }
    if (isBoss) {
      const ring = this.mesh(new THREE.TorusGeometry(1.45, 0.06, 8, 36), this.mat('#72ff86', { emissive: '#43ff65', emissiveIntensity: 2, transparent: true, opacity: 0.8 }), false);
      ring.position.y = 0.25;
      ring.rotation.x = Math.PI / 2;
      ring.name = 'boss-ring';
      group.add(ring);
      const light = new THREE.PointLight('#68ff8c', 8, 13, 2);
      light.position.y = 2;
      group.add(light);
    }
    group.scale.setScalar(scale);
    const y = terrainHeight(x, z);
    group.position.set(x, y, z);
    this.scene.add(group);
    this.enemies.push({ id, name, kind, group, pos: new THREE.Vector3(x, y, z), health, maxHealth: health, cooldown: 1 + Math.random(), phase: 1, active: false, alive: true, home: new THREE.Vector3(x, y, z) });
  }

  private addCache(index: number, x: number, z: number) {
    const group = new THREE.Group();
    const body = this.mesh(new THREE.BoxGeometry(1.5, 0.85, 1), this.mat('#8b6030'));
    body.position.y = 0.45;
    group.add(body);
    const lid = this.mesh(new THREE.BoxGeometry(1.56, 0.4, 1.04), this.mat('#b37d37'));
    lid.name = 'lid';
    lid.position.y = 1.03;
    group.add(lid);
    const band = this.mesh(new THREE.BoxGeometry(0.28, 1.12, 1.08), this.mat('#f2c355', { metalness: 0.5 }));
    band.position.y = 0.7;
    group.add(band);
    const glow = new THREE.PointLight('#ffd86a', 4, 5, 2);
    glow.position.y = 1.4;
    group.add(glow);
    const y = terrainHeight(x, z);
    group.position.set(x, y, z);
    this.scene.add(group);
    this.caches.push({ id: `cache-${index}`, group, pos: new THREE.Vector3(x, y, z), opened: false });
  }

  private addPickup(id: string, kind: Pickup['kind'], x: number, z: number) {
    const group = new THREE.Group();
    const colors = { ammo: '#c9efff', shield: '#58bfff', health: '#79ef96', upgrade: '#c47aff' };
    const glowColor = colors[kind];
    let item: THREE.Mesh;
    if (kind === 'health') {
      item = this.mesh(new THREE.BoxGeometry(0.9, 0.8, 0.45), this.mat('#ecede3'));
      const cross1 = this.mesh(new THREE.BoxGeometry(0.45, 0.18, 0.05), this.mat('#eb5757'));
      const cross2 = this.mesh(new THREE.BoxGeometry(0.18, 0.45, 0.05), this.mat('#eb5757'));
      cross1.position.z = 0.26;
      cross2.position.z = 0.26;
      group.add(cross1, cross2);
    } else if (kind === 'shield') {
      item = this.mesh(new THREE.CylinderGeometry(0.38, 0.3, 0.95, 8), this.mat('#4e9ac7', { emissive: '#257dbb', emissiveIntensity: 0.8 }));
    } else if (kind === 'upgrade') {
      item = this.mesh(new THREE.OctahedronGeometry(0.55), this.mat('#d28bff', { emissive: '#9c50ff', emissiveIntensity: 1.8 }));
    } else {
      item = this.mesh(new THREE.BoxGeometry(0.85, 0.6, 0.65), this.mat('#668e94'));
    }
    item.position.y = 0.55;
    group.add(item);
    const ring = this.mesh(new THREE.RingGeometry(0.7, 0.83, 24), new THREE.MeshBasicMaterial({ color: glowColor, transparent: true, opacity: 0.65, side: THREE.DoubleSide }), false);
    ring.rotation.x = -Math.PI / 2;
    ring.position.y = 0.04;
    group.add(ring);
    const y = terrainHeight(x, z);
    group.position.set(x, y, z);
    this.scene.add(group);
    this.pickups.push({ id, kind, mesh: group, pos: new THREE.Vector3(x, y, z) });
  }

  private bindEvents() {
    window.addEventListener('keydown', this.onKeyDown);
    window.addEventListener('keyup', this.onKeyUp);
    window.addEventListener('mousemove', this.onMouseMove);
    window.addEventListener('mousedown', this.onMouseDown);
    window.addEventListener('mouseup', this.onMouseUp);
    window.addEventListener('resize', this.resize);
    window.addEventListener('blur', this.onBlur);
    document.addEventListener('pointerlockchange', this.onLockChange);
    document.addEventListener('pointerlockerror', this.onLockError);
  }

  private onKeyDown = (event: KeyboardEvent) => {
    const target = event.target instanceof HTMLElement ? event.target : null;
    if (target?.closest('input, textarea, button') && this.status !== 'playing') return;
    this.keys.add(event.code);
    if (event.code === 'KeyM' && (this.status === 'playing' || this.status === 'map')) {
      event.preventDefault();
      this.callbacks.onMap();
      return;
    }
    if (event.code === 'Escape' && this.status === 'playing') {
      this.pause();
      return;
    }
    if (this.status !== 'playing') return;
    if (event.code === 'Digit1' || event.code === 'Digit2' || event.code === 'Digit3') {
      this.selectWeapon(Number(event.code.slice(-1)) - 1);
    }
    if (event.code === 'KeyR') this.startReload();
    if (event.code === 'KeyE') this.interact();
    if (event.code === 'Space' && this.jumpHeight <= 0.02) {
      this.verticalVelocity = 7.5;
      event.preventDefault();
    }
  };

  private onKeyUp = (event: KeyboardEvent) => {
    this.keys.delete(event.code);
  };

  private onMouseMove = (event: MouseEvent) => {
    if (this.status !== 'playing' || (!this.locked && !this.pointerLockFailed)) return;
    this.playerYaw -= event.movementX * 0.00215;
    this.cameraPitch = clamp(this.cameraPitch + event.movementY * 0.0018, -0.32, 0.78);
  };

  private onMouseDown = (event: MouseEvent) => {
    if (event.button !== 0) return;
    if (this.audio?.state === 'suspended') void this.audio.resume();
    if (this.status === 'playing') {
      if (!this.locked && !this.pointerLockFailed) this.requestLock();
      else this.firing = true;
    }
  };

  private onMouseUp = () => {
    this.firing = false;
  };

  private onBlur = () => {
    this.keys.clear();
    this.firing = false;
    if (this.status === 'playing') this.pause();
  };

  private onLockChange = () => {
    this.locked = document.pointerLockElement === this.renderer.domElement;
    if (!this.locked && this.status === 'playing') {
      this.pause();
    }
  };

  private onLockError = () => {
    this.pointerLockFailed = true;
    this.callbacks.onLockError();
  };

  private resize = () => {
    const width = this.container.clientWidth || window.innerWidth;
    const height = this.container.clientHeight || window.innerHeight;
    this.renderer.setSize(width, height, false);
    this.camera.aspect = width / height;
    this.camera.updateProjectionMatrix();
  };

  private requestLock() {
    try {
      const promise = this.renderer.domElement.requestPointerLock();
      if (promise && typeof promise.then === 'function') promise.catch(() => this.onLockError());
    } catch {
      this.onLockError();
    }
  }

  start() {
    this.audio = new AudioContext();
    this.resetRun();
    this.status = 'playing';
    this.keys.clear();
    if (navigator.userActivation && !navigator.userActivation.hasBeenActive) this.pointerLockFailed = true;
    else this.requestLock();
    this.emit();
  }

  restart() {
    this.start();
  }

  pause() {
    if (this.status !== 'playing') return;
    this.status = 'paused';
    this.firing = false;
    this.keys.clear();
    if (document.pointerLockElement) document.exitPointerLock();
    this.callbacks.onPause();
    this.emit();
  }

  resume() {
    if (this.status !== 'paused') return;
    this.status = 'playing';
    this.keys.clear();
    this.requestLock();
    this.emit();
  }

  openMap() {
    if (this.status !== 'playing') return;
    this.status = 'map';
    this.firing = false;
    this.keys.clear();
    if (document.pointerLockElement) document.exitPointerLock();
    this.emit();
  }

  closeMap() {
    if (this.status !== 'map') return;
    this.status = 'playing';
    this.requestLock();
    this.emit();
  }

  selectWeapon(index: number) {
    if (index < 0 || index >= WEAPONS.length) return;
    this.selectedWeapon = index;
    this.weapons.forEach((weapon) => { weapon.reloading = 0; });
    this.firing = false;
    this.lastShot = this.elapsed - 0.15;
    this.updateWeaponModel();
    this.emit();
  }

  private updateWeaponModel() {
    const gun = this.player.userData.weapon as THREE.Group;
    const colors = ['#a6ff72', '#b07cff', '#64cfff'];
    const core = gun.children[2] as THREE.Mesh;
    core.material = this.mat(colors[this.selectedWeapon], { emissive: colors[this.selectedWeapon], emissiveIntensity: 1.6 });
    gun.scale.setScalar(this.selectedWeapon === 2 ? 1.18 : this.selectedWeapon === 1 ? 0.9 : 1);
  }

  private startReload() {
    const state = this.weapons[this.selectedWeapon];
    const definition = WEAPONS[this.selectedWeapon];
    if (state.reloading > 0 || state.ammo === definition.magazine || state.reserve <= 0) return;
    state.reloading = definition.reloadTime;
    this.playSound('reload');
  }

  private interact() {
    let nearestCache: Cache | undefined;
    let cacheDistance = 3.3;
    for (const cache of this.caches) {
      if (cache.opened) continue;
      const distance = cache.pos.distanceTo(this.playerPos);
      if (distance < cacheDistance) {
        nearestCache = cache;
        cacheDistance = distance;
      }
    }
    if (nearestCache) {
      nearestCache.opened = true;
      const lid = nearestCache.group.getObjectByName('lid');
      if (lid) {
        lid.rotation.x = -0.8;
        lid.position.z = -0.45;
        lid.position.y = 1.2;
      }
      this.openedCaches += 1;
      const kinds: Array<Pickup['kind']> = ['shield', 'ammo', 'health'];
      const kind = kinds[(this.openedCaches - 1) % kinds.length];
      const lootName = kind === 'shield' ? 'SHIELD POTION' : kind === 'ammo' ? 'AMMO CACHE' : 'MEDKIT';
      this.addPickup(`drop-${this.openedCaches}`, kind, nearestCache.pos.x + 1.5, nearestCache.pos.z + 0.5);
      this.notify('SUPPLY CACHE OPENED • ' + lootName);
      this.feed.unshift('Cache opened • ' + lootName.toLowerCase());
      this.feed = this.feed.slice(0, 4);
      this.playSound('cache');
      return;
    }
    for (let i = 0; i < this.pickups.length; i += 1) {
      const pickup = this.pickups[i];
      if (pickup.pos.distanceTo(this.playerPos) > 3.2) continue;
      if (pickup.kind === 'health') {
        this.health = Math.min(100, this.health + 50);
        this.notify('MEDKIT • +50 HEALTH');
      } else if (pickup.kind === 'shield') {
        this.shield = Math.min(100, this.shield + 50);
        this.notify('SHIELD POTION • +50 SHIELD');
      } else if (pickup.kind === 'upgrade') {
        this.rifleBonus += 7;
        this.weapons.forEach((state, index) => { state.reserve += WEAPONS[index].magazine * 2; });
        this.notify('CELESTIAL SHARD • WEAPONS UPGRADED');
      } else {
        this.weapons.forEach((state, index) => { state.reserve += WEAPONS[index].magazine * 2; });
        this.notify('AMMO COLLECTED');
      }
      this.scene.remove(pickup.mesh);
      this.pickups.splice(i, 1);
      this.playSound('pickup');
      break;
    }
  }

  private update(delta: number) {
    this.gameTime += delta;
    this.elapsed += delta;
    this.updatePlayer(delta);
    this.updateWeapons(delta);
    this.updateEnemies(delta);
    this.updateProjectiles(delta);
    this.updateParticles(delta);
    this.updateDamageTexts(delta);
    this.updatePickups(delta);
    this.updateInteraction();
    this.updateCamera(delta);
    if (this.elapsed - this.lastDamageAt > 8 && this.shield < 100 && this.shield > 0) {
      this.shield = Math.min(100, this.shield + delta * 2.5);
    }
    this.lastSnapshot += delta;
    if (this.lastSnapshot > 0.075) {
      this.emit();
      this.lastSnapshot = 0;
    }
  }

  private updatePlayer(delta: number) {
    const forward = new THREE.Vector3(-Math.sin(this.playerYaw), 0, -Math.cos(this.playerYaw));
    const right = new THREE.Vector3(Math.cos(this.playerYaw), 0, -Math.sin(this.playerYaw));
    const direction = new THREE.Vector3();
    if (this.keys.has('KeyW') || this.keys.has('ArrowUp')) direction.add(forward);
    if (this.keys.has('KeyS') || this.keys.has('ArrowDown')) direction.sub(forward);
    if (this.keys.has('KeyD') || this.keys.has('ArrowRight')) direction.add(right);
    if (this.keys.has('KeyA') || this.keys.has('ArrowLeft')) direction.sub(right);
    if (direction.lengthSq() > 0) direction.normalize();
    const sprint = this.keys.has('ShiftLeft') || this.keys.has('ShiftRight');
    const speed = sprint ? 11.5 : 7.4;
    direction.multiplyScalar(speed);
    this.playerVelocity.x = THREE.MathUtils.damp(this.playerVelocity.x, direction.x, 10, delta);
    this.playerVelocity.z = THREE.MathUtils.damp(this.playerVelocity.z, direction.z, 10, delta);
    const previous = this.playerPos.clone();
    this.playerPos.x += this.playerVelocity.x * delta;
    this.playerPos.z += this.playerVelocity.z * delta;
    const radial = Math.hypot(this.playerPos.x, this.playerPos.z);
    if (radial > 118) {
      this.playerPos.x *= 118 / radial;
      this.playerPos.z *= 118 / radial;
    }
    for (const obstacle of this.colliders) {
      const dx = this.playerPos.x - obstacle.x;
      const dz = this.playerPos.z - obstacle.z;
      const distance = Math.hypot(dx, dz);
      if (distance < obstacle.r + 0.55) {
        const safe = obstacle.r + 0.58;
        if (distance > 0.01) {
          this.playerPos.x = obstacle.x + (dx / distance) * safe;
          this.playerPos.z = obstacle.z + (dz / distance) * safe;
        } else {
          this.playerPos.x = previous.x;
          this.playerPos.z = previous.z;
        }
      }
    }
    this.verticalVelocity -= delta * 19;
    this.jumpHeight += this.verticalVelocity * delta;
    if (this.jumpHeight <= 0) {
      this.jumpHeight = 0;
      this.verticalVelocity = 0;
    }
    this.playerPos.y = terrainHeight(this.playerPos.x, this.playerPos.z) + this.jumpHeight;
    this.player.position.copy(this.playerPos);
    this.player.rotation.y = this.playerYaw;
    const walking = direction.length() > 0.1;
    const legs = this.player.userData.legs as THREE.Group[];
    legs.forEach((leg, index) => {
      leg.rotation.x = walking ? Math.sin(this.elapsed * 12 + index * Math.PI) * 0.5 : THREE.MathUtils.damp(leg.rotation.x, 0, 10, delta);
    });
  }

  private updateCamera(delta: number) {
    const distance = this.status === 'ready' ? 12 : 8.5;
    const yaw = this.status === 'ready' ? -0.35 + Math.sin(this.elapsed * 0.12) * 0.12 : this.playerYaw;
    const pitch = this.status === 'ready' ? 0.32 : this.cameraPitch + this.cameraRecoil;
    const target = this.playerPos.clone().add(new THREE.Vector3(0, 2.35, 0));
    const offset = new THREE.Vector3(Math.sin(yaw) * distance, 3.8 + Math.sin(pitch) * 5.5, Math.cos(yaw) * distance);
    const cameraTarget = target.clone().add(offset);
    if (this.status === 'ready') {
      this.camera.position.lerp(cameraTarget, 0.02);
    } else {
      this.camera.position.copy(cameraTarget);
    }
    this.camera.lookAt(target);
    this.cameraRecoil = THREE.MathUtils.damp(this.cameraRecoil, 0, 15, delta || 1);
  }

  private updateWeapons(delta: number) {
    for (let i = 0; i < this.weapons.length; i += 1) {
      const state = this.weapons[i];
      if (state.reloading > 0) {
        state.reloading -= delta;
        if (state.reloading <= 0) {
          const amount = Math.min(WEAPONS[i].magazine - state.ammo, state.reserve);
          state.ammo += amount;
          state.reserve -= amount;
          state.reloading = 0;
          if (i === this.selectedWeapon) this.playSound('reload-done');
        }
      }
    }
    if (this.firing && (this.locked || this.pointerLockFailed) && this.status === 'playing') {
      const definition = WEAPONS[this.selectedWeapon];
      if (this.elapsed - this.lastShot >= definition.fireRate) this.fireWeapon();
      if (!definition.auto) this.firing = false;
    }
  }

  private fireWeapon() {
    const definition = WEAPONS[this.selectedWeapon];
    const state = this.weapons[this.selectedWeapon];
    if (state.reloading > 0) return;
    if (state.ammo <= 0) {
      this.startReload();
      return;
    }
    state.ammo -= 1;
    this.lastShot = this.elapsed;
    this.cameraRecoil = Math.min(this.cameraRecoil + (this.selectedWeapon === 2 ? 0.065 : 0.015), 0.12);
    this.playSound(this.selectedWeapon === 2 ? 'shotgun' : 'shot');
    const gun = this.player.userData.weapon as THREE.Group;
    const muzzle = new THREE.Mesh(new THREE.SphereGeometry(0.16, 6, 5), new THREE.MeshBasicMaterial({ color: '#caff83' }));
    muzzle.position.set(0, 0, -1.7);
    gun.add(muzzle);
    setTimeout(() => {
      if (gun) {
        gun.remove(muzzle);
        muzzle.geometry.dispose();
        (muzzle.material as THREE.Material).dispose();
      }
    }, 45);

    const direction = new THREE.Vector3(-Math.sin(this.playerYaw), -Math.sin(this.cameraPitch) * 0.22, -Math.cos(this.playerYaw)).normalize();
    const origin = this.playerPos.clone().add(new THREE.Vector3(0, 2.35, 0));
    const right = new THREE.Vector3().setFromMatrixColumn(this.camera.matrixWorld, 0);
    const up = new THREE.Vector3().setFromMatrixColumn(this.camera.matrixWorld, 1);
    for (let pellet = 0; pellet < definition.pellets; pellet += 1) {
      const spread = definition.spread;
      const shotDirection = direction.clone()
        .addScaledVector(right, (Math.random() - 0.5) * spread * 2)
        .addScaledVector(up, (Math.random() - 0.5) * spread * 2)
        .normalize();
      const hit = this.findHitEnemy(origin, shotDirection);
      const distance = hit ? hit.distance : 120;
      const end = origin.clone().addScaledVector(shotDirection, distance);
      this.addTracer(origin.clone().addScaledVector(shotDirection, 0.8), end, this.selectedWeapon);
      if (hit) {
        let damage = definition.damage;
        if (this.selectedWeapon === 0) damage += this.rifleBonus;
        if (this.selectedWeapon === 1 && hit.enemy.kind !== 'bot') damage += 2;
        this.damageEnemy(hit.enemy, damage, hit.point);
      }
    }
    if (state.ammo <= 0) this.startReload();
    this.emit();
  }

  private findHitEnemy(origin: THREE.Vector3, direction: THREE.Vector3): { enemy: Enemy; point: THREE.Vector3; distance: number } | null {
    const candidates: Array<{ enemy: Enemy; point: THREE.Vector3; distance: number }> = [];
    for (const enemy of this.enemies) {
      if (!enemy.alive) continue;
      const center = enemy.pos.clone().add(new THREE.Vector3(0, enemy.kind === 'bot' ? 1.7 : 2.1, 0));
      const toEnemy = center.sub(origin);
      const along = toEnemy.dot(direction);
      if (along < 2 || along > 140) continue;
      const nearest = origin.clone().addScaledVector(direction, along);
      const distance = nearest.distanceTo(enemy.pos.clone().add(new THREE.Vector3(0, enemy.kind === 'bot' ? 1.7 : 2.1, 0)));
      const radius = enemy.kind === 'doom' ? 1.65 : enemy.kind === 'bot' ? 0.85 : 1.15;
      if (distance < radius) candidates.push({ enemy, point: nearest, distance: along });
    }
    candidates.sort((a, b) => a.distance - b.distance);
    return candidates[0] ?? null;
  }

  private addTracer(start: THREE.Vector3, end: THREE.Vector3, weapon: number) {
    const delta = end.clone().sub(start);
    const geometry = new THREE.CylinderGeometry(weapon === 2 ? 0.025 : 0.017, 0.017, delta.length(), 5);
    const material = new THREE.MeshBasicMaterial({ color: weapon === 1 ? '#c78dff' : '#ccff89', transparent: true, opacity: 0.65 });
    const tracer = new THREE.Mesh(geometry, material);
    tracer.position.copy(start).add(end).multiplyScalar(0.5);
    tracer.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), delta.normalize());
    this.scene.add(tracer);
    this.particles.push({ mesh: tracer, velocity: new THREE.Vector3(), life: 0.07, maxLife: 0.07 });
  }

  private damageEnemy(enemy: Enemy, damage: number, point: THREE.Vector3) {
    enemy.health -= damage;
    this.addDamageText(point, Math.round(damage));
    this.playSound('hit');
    if (enemy.health > 0) return;
    enemy.alive = false;
    this.defeatedIds.push(enemy.id);
    this.feed.unshift(`${enemy.name} eliminated`);
    this.feed = this.feed.slice(0, 4);
    this.eliminations += enemy.kind === 'bot' ? 1 : 0;
    this.level = 1 + Math.floor(this.eliminations / 3);
    this.bossDefeated += enemy.kind !== 'bot' ? 1 : 0;
    this.scene.remove(enemy.group);
    this.explode(enemy.pos.clone().add(new THREE.Vector3(0, 1.7, 0)), enemy.kind === 'doom' ? 30 : 14, '#7bff87');
    if (enemy.kind === 'commander') {
      this.rifleBonus += 5;
      this.addPickup(`commander-upgrade-${this.elapsed}`, 'upgrade', enemy.pos.x + 1, enemy.pos.z + 1);
      this.notify('DOOM COMMANDER DOWN • DOOMSDAY RIFLE UPGRADED');
    } else if (enemy.kind === 'herald') {
      this.addPickup(`herald-upgrade-${this.elapsed}`, 'upgrade', enemy.pos.x + 1, enemy.pos.z + 1);
      this.notify('HERALD DOWN • DOOM’S SHIELD HAS WEAKENED');
    } else if (enemy.kind === 'doom') {
      this.notify('VICTORY • THE GOD EMPEROR HAS FALLEN');
      this.status = 'victory';
      this.firing = false;
      if (document.pointerLockElement) document.exitPointerLock();
    } else {
      this.notify('DOOMBOT ELIMINATED');
      if (Math.random() > 0.45) this.addPickup(`bot-drop-${this.eliminations}-${this.elapsed}`, Math.random() > 0.5 ? 'ammo' : 'health', enemy.pos.x, enemy.pos.z);
    }
    this.emit();
  }

  private explode(position: THREE.Vector3, count: number, color: string) {
    for (let i = 0; i < count; i += 1) {
      const mesh = new THREE.Mesh(new THREE.IcosahedronGeometry(0.16 + Math.random() * 0.18, 0), new THREE.MeshBasicMaterial({ color }));
      mesh.position.copy(position);
      const velocity = new THREE.Vector3((Math.random() - 0.5) * 12, Math.random() * 10, (Math.random() - 0.5) * 12);
      this.scene.add(mesh);
      this.particles.push({ mesh, velocity, life: 1.2, maxLife: 1.2 });
    }
  }

  private addDamageText(position: THREE.Vector3, damage: number) {
    const canvas = document.createElement('canvas');
    canvas.width = 128;
    canvas.height = 64;
    const context = canvas.getContext('2d');
    if (!context) return;
    context.font = 'bold 42px Arial Black, sans-serif';
    context.textAlign = 'center';
    context.textBaseline = 'middle';
    context.fillStyle = '#ffffff';
    context.strokeStyle = '#25352b';
    context.lineWidth = 5;
    context.strokeText(String(damage), 64, 34);
    context.fillText(String(damage), 64, 34);
    const texture = new THREE.CanvasTexture(canvas);
    const sprite = new THREE.Sprite(new THREE.SpriteMaterial({ map: texture, depthTest: false, transparent: true }));
    sprite.position.copy(position).add(new THREE.Vector3(0, 0.8, 0));
    sprite.scale.set(1.8, 0.9, 1);
    this.scene.add(sprite);
    this.damageTexts.push({ sprite, life: 0.8 });
  }

  private updateEnemies(delta: number) {
    for (const enemy of this.enemies) {
      if (!enemy.alive) continue;
      const distance = enemy.pos.distanceTo(this.playerPos);
      const activation = enemy.kind === 'doom' ? 43 : enemy.kind === 'bot' ? 62 : 48;
      if (distance < activation && !enemy.active) {
        enemy.active = true;
        if (enemy.kind === 'doom') {
          this.feed.unshift('God Emperor Doom entered the fight');
          this.notify('GOD EMPEROR DOOM • BREAK HIS REIGN');
          this.playSound('boss');
        } else if (enemy.kind === 'herald') {
          this.notify('THE HERALD • CHALLENGER APPROACHING');
        } else if (enemy.kind === 'commander') {
          this.notify('DOOM COMMANDER • ELITE GUARD');
        }
      }
      if (!enemy.active) continue;
      enemy.cooldown -= delta;
      if (enemy.kind === 'doom') {
        enemy.phase = enemy.health < 500 ? 3 : enemy.health < 1000 ? 2 : 1;
        enemy.group.position.y = enemy.pos.y + 0.75 + Math.sin(this.elapsed * 2.2) * 0.35;
        const ring = enemy.group.getObjectByName('boss-ring');
        if (ring) {
          ring.rotation.z += delta * (enemy.phase * 0.7);
          ring.scale.setScalar(1 + Math.sin(this.elapsed * 2) * 0.12);
        }
        if (distance > 10 && distance < 42) {
          enemy.pos.lerp(new THREE.Vector3(this.playerPos.x, enemy.pos.y, this.playerPos.z), delta * 0.08);
        }
      } else if (distance > (enemy.kind === 'bot' ? 9 : 13) && distance < 60) {
        const direction = this.playerPos.clone().sub(enemy.pos).setY(0).normalize();
        const speed = enemy.kind === 'bot' ? 1.75 : 2.1;
        enemy.pos.addScaledVector(direction, delta * speed);
        enemy.pos.y = terrainHeight(enemy.pos.x, enemy.pos.z);
      }
      enemy.group.position.x = enemy.pos.x;
      enemy.group.position.z = enemy.pos.z;
      if (enemy.kind !== 'doom') enemy.group.position.y = enemy.pos.y;
      enemy.group.lookAt(this.playerPos.x, enemy.group.position.y + 1.5, this.playerPos.z);
      if (distance < 55 && enemy.cooldown <= 0) {
        this.enemyAttack(enemy);
      }
    }
  }

  private enemyAttack(enemy: Enemy) {
    const origin = enemy.pos.clone().add(new THREE.Vector3(0, enemy.kind === 'doom' ? 3.2 : 2.3, 0));
    const target = this.playerPos.clone().add(new THREE.Vector3(0, 1.2, 0));
    const direction = target.sub(origin).normalize();
    const speed = enemy.kind === 'bot' ? 12 : 17;
    const cooldown = enemy.kind === 'doom' ? (enemy.phase === 3 ? 0.85 : 1.3) : enemy.kind === 'bot' ? 3.1 : 1.7;
    enemy.cooldown = cooldown;
    if (enemy.kind === 'doom' && enemy.phase >= 2) {
      for (let i = -2; i <= 2; i += 1) {
        const shot = direction.clone().applyAxisAngle(new THREE.Vector3(0, 1, 0), i * 0.16);
        this.spawnProjectile(origin, shot, speed, enemy.phase === 3 ? 15 : 11);
      }
    } else if (enemy.kind === 'herald') {
      for (let i = -1; i <= 1; i += 1) {
        const shot = direction.clone().applyAxisAngle(new THREE.Vector3(0, 1, 0), i * 0.22);
        this.spawnProjectile(origin, shot, speed + 2, 14);
      }
    } else if (enemy.kind === 'commander') {
      for (let i = -1; i <= 1; i += 1) {
        const shot = direction.clone().applyAxisAngle(new THREE.Vector3(0, 1, 0), i * 0.1);
        this.spawnProjectile(origin, shot, speed + 2, 11);
      }
    } else {
      this.spawnProjectile(origin, direction, speed, 5);
    }
    this.playSound('enemy-shot');
  }

  private spawnProjectile(origin: THREE.Vector3, direction: THREE.Vector3, speed: number, damage: number) {
    const mesh = this.mesh(new THREE.SphereGeometry(0.22, 8, 6), this.mat('#5dff78', { emissive: '#35ff68', emissiveIntensity: 3 }), false);
    mesh.position.copy(origin);
    this.scene.add(mesh);
    this.projectiles.push({ mesh, velocity: direction.multiplyScalar(speed), life: 5, damage });
  }

  private updateProjectiles(delta: number) {
    for (let i = this.projectiles.length - 1; i >= 0; i -= 1) {
      const projectile = this.projectiles[i];
      projectile.mesh.position.addScaledVector(projectile.velocity, delta);
      projectile.life -= delta;
      const distance = projectile.mesh.position.distanceTo(this.playerPos.clone().add(new THREE.Vector3(0, 1.1, 0)));
      if (distance < 0.72) {
        this.damagePlayer(projectile.damage);
        projectile.life = 0;
      }
      if (projectile.life <= 0) {
        this.scene.remove(projectile.mesh);
        projectile.mesh.geometry.dispose();
        (projectile.mesh.material as THREE.Material).dispose();
        this.projectiles.splice(i, 1);
      }
    }
  }

  private damagePlayer(damage: number) {
    if (this.elapsed - this.lastPlayerHit < 0.28) return;
    this.lastPlayerHit = this.elapsed;
    const shieldDamage = Math.min(this.shield, damage);
    this.shield -= shieldDamage;
    this.health -= Math.max(0, damage - shieldDamage);
    this.lastDamageAt = this.elapsed;
    this.cameraRecoil = 0.04;
    this.playSound('player-hit');
    if (this.health <= 0) {
      this.health = 0;
      this.status = 'dead';
      this.firing = false;
      if (document.pointerLockElement) document.exitPointerLock();
      this.notify('YOU WERE ELIMINATED • THE REIGN CONTINUES');
    }
    this.emit();
  }

  private updateParticles(delta: number) {
    for (let i = this.particles.length - 1; i >= 0; i -= 1) {
      const particle = this.particles[i];
      particle.life -= delta;
      particle.mesh.position.addScaledVector(particle.velocity, delta);
      if (particle.velocity.lengthSq() > 0) {
        particle.velocity.y -= delta * 9;
        particle.mesh.rotation.x += delta * 5;
      }
      const material = particle.mesh.material as THREE.Material;
      if ('opacity' in material) {
        material.opacity = clamp(particle.life / particle.maxLife, 0, 1);
        material.transparent = true;
      }
      if (particle.life <= 0) {
        this.scene.remove(particle.mesh);
        particle.mesh.geometry.dispose();
        material.dispose();
        this.particles.splice(i, 1);
      }
    }
  }

  private updateDamageTexts(delta: number) {
    for (let i = this.damageTexts.length - 1; i >= 0; i -= 1) {
      const text = this.damageTexts[i];
      text.life -= delta;
      text.sprite.position.y += delta * 1.4;
      text.sprite.material.opacity = clamp(text.life * 1.8, 0, 1);
      if (text.life <= 0) {
        this.scene.remove(text.sprite);
        text.sprite.material.map?.dispose();
        text.sprite.material.dispose();
        this.damageTexts.splice(i, 1);
      }
    }
  }

  private updatePickups(delta: number) {
    for (const pickup of this.pickups) {
      pickup.mesh.rotation.y += delta * 0.8;
      pickup.mesh.position.y = pickup.pos.y + Math.sin(this.elapsed * 2 + pickup.pos.x) * 0.13;
    }
  }

  private updateInteraction() {
    this.interaction = '';
    for (const cache of this.caches) {
      if (!cache.opened && cache.pos.distanceTo(this.playerPos) < 3.3) {
        this.interaction = 'OPEN SUPPLY CACHE';
        return;
      }
    }
    for (const pickup of this.pickups) {
      if (pickup.pos.distanceTo(this.playerPos) < 3.2) {
        this.interaction = pickup.kind === 'shield' ? 'TAKE SHIELD POTION' : pickup.kind === 'health' ? 'TAKE MEDKIT' : pickup.kind === 'upgrade' ? 'TAKE CELESTIAL UPGRADE' : 'COLLECT AMMO';
        return;
      }
    }
  }

  private updateCameraAfterStatus() {
    this.updateCamera(0);
  }

  private notify(message: string) {
    this.notification = message;
    this.notificationId += 1;
  }

  private playSound(type: string) {
    if (!this.audio || this.audio.state === 'closed') return;
    const context = this.audio;
    const now = context.currentTime;
    const oscillator = context.createOscillator();
    const gain = context.createGain();
    const frequencies: Record<string, [number, number]> = {
      shot: [180, 90], shotgun: [120, 55], hit: [560, 380], 'enemy-shot': [260, 170],
      reload: [320, 220], 'reload-done': [520, 660], pickup: [480, 760], cache: [220, 880],
      'player-hit': [95, 60], boss: [90, 260],
    };
    const frequency = frequencies[type] ?? [300, 400];
    oscillator.type = type === 'hit' || type === 'cache' ? 'sine' : 'sawtooth';
    oscillator.frequency.setValueAtTime(frequency[0], now);
    oscillator.frequency.exponentialRampToValueAtTime(Math.max(20, frequency[1]), now + 0.08);
    gain.gain.setValueAtTime(type === 'shotgun' ? 0.13 : 0.055, now);
    gain.gain.exponentialRampToValueAtTime(0.001, now + (type === 'cache' ? 0.35 : 0.12));
    oscillator.connect(gain);
    gain.connect(context.destination);
    oscillator.start(now);
    oscillator.stop(now + (type === 'cache' ? 0.36 : 0.13));
  }

  private emit() {
    const doom = this.enemies.find((enemy) => enemy.kind === 'doom');
    const herald = this.enemies.find((enemy) => enemy.kind === 'herald');
    const commander = this.enemies.find((enemy) => enemy.kind === 'commander');
    const snapshot: GameSnapshot = {
      status: this.status,
      health: this.health,
      shield: this.shield,
      healthMax: 100,
      shieldMax: 100,
      level: this.level,
      eliminations: this.eliminations,
      killsToLevel: this.level * 3 - this.eliminations,
      weapons: this.weapons.map((state, index) => ({
        id: WEAPONS[index].id,
        name: WEAPONS[index].name,
        shortName: WEAPONS[index].shortName,
        rarity: WEAPONS[index].rarity,
        rarityColor: WEAPONS[index].rarityColor,
        ammo: state.ammo,
        magazine: WEAPONS[index].magazine,
        reserve: state.reserve,
        selected: index === this.selectedWeapon,
        reloading: state.reloading > 0,
      })),
      selectedWeapon: this.selectedWeapon,
      interaction: this.interaction,
      objective: this.defeatedIds.includes('doom') ? 'Battleworld liberated' : 'Defeat the God Emperor',
      objectiveProgress: this.bossDefeated,
      doomHealth: Math.max(0, doom?.health ?? 0),
      doomActive: doom?.active ?? false,
      doomPhase: doom?.phase ?? 1,
      heraldHealth: Math.max(0, herald?.health ?? 0),
      heraldActive: herald?.active ?? false,
      commanderHealth: Math.max(0, commander?.health ?? 0),
      commanderActive: commander?.active ?? false,
      feed: [...this.feed],
      notification: this.notification,
      notificationId: this.notificationId,
      bossDefeated: this.bossDefeated,
      defeatedIds: [...this.defeatedIds],
      openedCaches: this.openedCaches,
      totalCaches: this.caches.length,
      playerX: this.playerPos.x,
      playerZ: this.playerPos.z,
      playerYaw: this.playerYaw,
      playerHealthChanged: this.lastDamageAt,
      gameTime: this.gameTime,
    };
    this.callbacks.onSnapshot(snapshot);
  }

  private animate() {
    if (this.disposed) return;
    const now = performance.now();
    const delta = Math.min(0.05, (now - this.lastTime) / 1000);
    this.lastTime = now;
    if (this.status === 'playing') this.update(delta);
    else {
      this.elapsed += delta;
      this.updateCameraAfterStatus();
      this.updatePickups(delta);
    }
    this.renderer.render(this.scene, this.camera);
    this.animationFrame = requestAnimationFrame(this.animate);
  }

  dispose() {
    this.disposed = true;
    cancelAnimationFrame(this.animationFrame);
    window.removeEventListener('keydown', this.onKeyDown);
    window.removeEventListener('keyup', this.onKeyUp);
    window.removeEventListener('mousemove', this.onMouseMove);
    window.removeEventListener('mousedown', this.onMouseDown);
    window.removeEventListener('mouseup', this.onMouseUp);
    window.removeEventListener('resize', this.resize);
    window.removeEventListener('blur', this.onBlur);
    document.removeEventListener('pointerlockchange', this.onLockChange);
    document.removeEventListener('pointerlockerror', this.onLockError);
    if (document.pointerLockElement) document.exitPointerLock();
    this.scene.traverse((object) => {
      const mesh = object as THREE.Mesh;
      if (mesh.geometry) mesh.geometry.dispose();
      if (mesh.material) {
        const materials = Array.isArray(mesh.material) ? mesh.material : [mesh.material];
        materials.forEach((material) => material.dispose());
      }
    });
    this.renderer.dispose();
    this.renderer.domElement.remove();
    if (this.audio) this.audio.close();
  }
}
