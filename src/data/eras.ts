export type PerkKind =
  | 'shieldStart'
  | 'woodStart'
  | 'buildTough'
  | 'lowGravity'
  | 'speedBoost'
  | 'doubleJump'
  | 'lootRich'
  | 'shieldRegen'
  | 'stormSlow'
  | 'goldRush'
  | 'fireRate';

export interface EraPerk {
  name: string;
  desc: string;
  kinds: PerkKind[];
  /** Numeric strength where relevant (0–1). */
  strength?: number;
}

export interface Era {
  id: number;
  code: string;
  chapter: 0 | 1 | 2;
  season: number;
  label: string;
  name: string;
  subtitle: string;
  description: string;
  released: string;
  mapName: string;
  pois: string[];
  accent: string;
  accent2: string;
  bg: string;
  panel: string;
  skyTop: string;
  skyBottom: string;
  fog: string;
  ground: string;
  ground2: string;
  foliage: string;
  foliage2: string;
  water: string;
  sun: string;
  night: boolean;
  loot: number;
  storm: number;
  bots: number;
  sizeMB: number;
  build: string;
  perk: EraPerk;
  headline: string;
  /** Optional remote pack art; falls back to the bundled /maps and /skins files. */
  mapUrl?: string;
  skinUrl?: string;
}

export const ERAS: Era[] = [
  {
    id: 0,
    code: '00',
    chapter: 0,
    season: 0,
    label: 'PRE-SEASON',
    name: 'First Light',
    subtitle: 'Where it all began.',
    description:
      'Bare-bones, bright-eyed and a little chaotic. One island, a handful of named stops and a storm that nobody fully understood yet.',
    headline: 'The drop that started everything.',
    released: 'Sep 2017',
    mapName: 'The Old Island',
    pois: ['Sundial Yard', 'Mossy Mile', 'Old Pier', 'Cedar Ridge', 'Hilltop'],
    accent: '#ffd166',
    accent2: '#ff6b35',
    bg: '#2a160a',
    panel: '#3b2110',
    skyTop: '#ff9a52',
    skyBottom: '#ffe9c9',
    fog: '#ffd7b0',
    ground: '#8fae4f',
    ground2: '#708b3d',
    foliage: '#4e7a2d',
    foliage2: '#e09a3b',
    water: '#4ea5c9',
    sun: '#ffd27a',
    night: false,
    loot: 1,
    storm: 1.1,
    bots: 17,
    sizeMB: 2.1,
    build: 'v1.7 · 2017',
    perk: {
      name: 'Pioneer',
      desc: 'Begin every drop with 50 extra shield. A gentle landing for the very first era.',
      kinds: ['shieldStart'],
      strength: 0.5,
    },
  },
  {
    id: 1,
    code: '01',
    chapter: 1,
    season: 1,
    label: 'C1 · S1',
    name: 'New Ground',
    subtitle: 'A map starts to take shape.',
    description:
      'The island grows up. More cover, more choices and a full stack of materials to build your first masterpiece.',
    headline: 'Land, loot, build something unreasonable.',
    released: 'Oct 2017',
    mapName: 'Harbor Heights',
    pois: ['Anchor Bay', 'Timber Town', 'Sunset Strip', 'Quarry Row', 'Lakeside'],
    accent: '#93a8ff',
    accent2: '#ffd84d',
    bg: '#0c1230',
    panel: '#141d44',
    skyTop: '#4f8fe8',
    skyBottom: '#def3ff',
    fog: '#c7e1fb',
    ground: '#7dbd55',
    ground2: '#5c9e42',
    foliage: '#357f48',
    foliage2: '#8fc95e',
    water: '#44b2e6',
    sun: '#fff0be',
    night: false,
    loot: 1.05,
    storm: 1.05,
    bots: 19,
    sizeMB: 2.4,
    build: 'v1.8 · 2017',
    perk: {
      name: 'Master Builder',
      desc: 'Start with a full stack of 90 wood and put a wall up before the first shot lands.',
      kinds: ['woodStart', 'buildTough'],
      strength: 0.9,
    },
  },
  {
    id: 2,
    code: '02',
    chapter: 1,
    season: 2,
    label: 'C1 · S2',
    name: 'Knightfall',
    subtitle: 'A little medieval trouble.',
    description:
      'Stone towers on the skyline and a storm with somewhere to be. Fortify your position — walls stand twice as strong here.',
    headline: 'Build it twice as tall.',
    released: 'Dec 2017',
    mapName: 'Crownlands',
    pois: ['Crown Keep', 'Banner Borough', 'Stonewatch', 'Millbrook', 'Shield Hill'],
    accent: '#7aa7ff',
    accent2: '#f4c95d',
    bg: '#0e1729',
    panel: '#17243e',
    skyTop: '#52648e',
    skyBottom: '#cfdaee',
    fog: '#aebbd4',
    ground: '#68855a',
    ground2: '#536f4c',
    foliage: '#365d48',
    foliage2: '#7ea05d',
    water: '#5a8db8',
    sun: '#ffe6a8',
    night: false,
    loot: 1.1,
    storm: 1.0,
    bots: 20,
    sizeMB: 2.7,
    build: 'v2.5 · 2018',
    perk: {
      name: 'Fortify',
      desc: 'Walls you build have double health. Hold the line, then make your move.',
      kinds: ['buildTough'],
      strength: 1,
    },
  },
  {
    id: 3,
    code: '03',
    chapter: 1,
    season: 3,
    label: 'C1 · S3',
    name: 'Falling Sky',
    subtitle: 'Look up. Then keep looking.',
    description:
      'Dust hangs in the air and the horizon glows orange. Gravity is a little looser here, so jump higher and see more of the island.',
    headline: 'Jump first. Worry later.',
    released: 'Mar 2018',
    mapName: 'Crater Flats',
    pois: ['Meteor Ridge', 'Dustbowl', 'Cinder Camp', 'Canyon End', 'Dry Gulch'],
    accent: '#ff8a3d',
    accent2: '#ffd166',
    bg: '#241108',
    panel: '#361c0d',
    skyTop: '#e97345',
    skyBottom: '#ffe0a8',
    fog: '#f4b783',
    ground: '#9b8349',
    ground2: '#7e6c3f',
    foliage: '#a5572d',
    foliage2: '#d99243',
    water: '#c9784e',
    sun: '#ffb357',
    night: false,
    loot: 1.15,
    storm: 0.98,
    bots: 20,
    sizeMB: 2.9,
    build: 'v3.5 · 2018',
    perk: {
      name: 'Low Gravity',
      desc: 'Jump higher and hang in the air longer. Great for sightseeing. Less great for hiding.',
      kinds: ['lowGravity'],
      strength: 0.85,
    },
  },
  {
    id: 4,
    code: '04',
    chapter: 1,
    season: 4,
    label: 'C1 · S4',
    name: 'Impact',
    subtitle: 'Afterburn on everything.',
    description:
      'The island is warmer, louder and faster. Keep moving — this era rewards players who never sit still.',
    headline: 'Catch the afterburn.',
    released: 'May 2018',
    mapName: 'Ember Isle',
    pois: ['Crashsite', 'Vault Yard', 'Dustyard', 'Lava Line', 'Twin Farms'],
    accent: '#ff5a3c',
    accent2: '#ffd23f',
    bg: '#250b09',
    panel: '#3a1510',
    skyTop: '#ff7456',
    skyBottom: '#ffe0ad',
    fog: '#ffc09e',
    ground: '#78974c',
    ground2: '#5f803f',
    foliage: '#3d7a44',
    foliage2: '#e07136',
    water: '#2d9b9f',
    sun: '#ffcf76',
    night: false,
    loot: 1.2,
    storm: 0.95,
    bots: 21,
    sizeMB: 3.2,
    build: 'v4.5 · 2018',
    perk: {
      name: 'Afterburn',
      desc: 'Move 18% faster on foot. Rotations feel quick and third-parties feel quicker.',
      kinds: ['speedBoost'],
      strength: 0.18,
    },
  },
  {
    id: 5,
    code: '05',
    chapter: 1,
    season: 5,
    label: 'C1 · S5',
    name: 'Worlds Collide',
    subtitle: 'Reality takes a coffee break.',
    description:
      'Desert heat, jungle green and a rift humming overhead. Tap jump again in mid-air to cross the island in ways that feel faintly illegal.',
    headline: 'One jump is never enough.',
    released: 'Jul 2018',
    mapName: 'Rift Basin',
    pois: ['Rift Gate', 'Oasis Row', 'Lagoon', 'Sun Town', 'Dune Market'],
    accent: '#b48cff',
    accent2: '#5ef2d6',
    bg: '#150a2b',
    panel: '#201040',
    skyTop: '#5845b7',
    skyBottom: '#f2c8ff',
    fog: '#cfb0f2',
    ground: '#7a6ba5',
    ground2: '#61538c',
    foliage: '#443185',
    foliage2: '#c68b56',
    water: '#43c8ff',
    sun: '#ffd4a0',
    night: false,
    loot: 1.25,
    storm: 0.95,
    bots: 21,
    sizeMB: 3.4,
    build: 'v5.10 · 2018',
    perk: {
      name: 'Rift Hop',
      desc: 'Double jump. Press Space again in mid-air to bounce off the atmosphere.',
      kinds: ['doubleJump'],
      strength: 1,
    },
  },
  {
    id: 6,
    code: '06',
    chapter: 1,
    season: 6,
    label: 'C1 · S6',
    name: 'Afterdark',
    subtitle: 'The island gets strange after sunset.',
    description:
      'Neon mist, violet trees and a sky full of stars. Chests are everywhere and they are feeling generous.',
    headline: 'Stay out past the streetlights.',
    released: 'Sep 2018',
    mapName: 'Nocturne',
    pois: ['Gloam Grove', 'Hollow Hill', 'Moonlit Mall', 'Lantern Lake', 'Hexwood'],
    accent: '#c48cff',
    accent2: '#ff5ec4',
    bg: '#0c0920',
    panel: '#171136',
    skyTop: '#090a22',
    skyBottom: '#37246f',
    fog: '#24214f',
    ground: '#2b3453',
    ground2: '#202945',
    foliage: '#3b2f7d',
    foliage2: '#b05bd1',
    water: '#2f50a1',
    sun: '#dfc5ff',
    night: true,
    loot: 1.55,
    storm: 0.95,
    bots: 22,
    sizeMB: 3.6,
    build: 'v6.20 · 2018',
    perk: {
      name: 'Night Owl',
      desc: 'Far more chests and a better shot at rare loot. The island is dark — your enemies are too.',
      kinds: ['lootRich'],
      strength: 0.55,
    },
  },
  {
    id: 7,
    code: '07',
    chapter: 1,
    season: 7,
    label: 'C1 · S7',
    name: "Winter's Edge",
    subtitle: 'Snowed in. Power plays only.',
    description:
      'A fresh coat of snow, pine green everywhere and a full shield before you even touch down. Bundle up and take the high ground.',
    headline: 'Cold hands. Full shield.',
    released: 'Dec 2018',
    mapName: 'Frostholm',
    pois: ['Frozen Lodge', 'Pinecrest', 'Snowmelt', 'Igloo Point', 'Aurora Peak'],
    accent: '#7de3ff',
    accent2: '#ffffff',
    bg: '#0b1a25',
    panel: '#112838',
    skyTop: '#82add4',
    skyBottom: '#eef8ff',
    fog: '#d7e8f5',
    ground: '#e7f1f6',
    ground2: '#cbdde8',
    foliage: '#2e5d55',
    foliage2: '#eaf6fb',
    water: '#76c5e6',
    sun: '#fff4dd',
    night: false,
    loot: 1.35,
    storm: 1.0,
    bots: 22,
    sizeMB: 3.8,
    build: 'v7.40 · 2018',
    perk: {
      name: 'Winter Coat',
      desc: 'Start every drop with a full 100 shield. No potion required.',
      kinds: ['shieldStart'],
      strength: 1,
    },
  },
  {
    id: 8,
    code: '08',
    chapter: 1,
    season: 8,
    label: 'C1 · S8',
    name: 'Gold Rush',
    subtitle: 'X marks every single spot.',
    description:
      'Jungle canopy, buried treasure and a sun that makes everything look expensive. Harvesting and chests both pay double.',
    headline: 'There is gold in them there trees.',
    released: 'Feb 2019',
    mapName: 'Isla Dorada',
    pois: ['Sunken Plaza', 'Goldmine', 'Canopy Camp', 'Caldera', 'Treasure Cove'],
    accent: '#ffcf3f',
    accent2: '#ff6b2c',
    bg: '#1a1004',
    panel: '#2a1c0a',
    skyTop: '#f2a24a',
    skyBottom: '#ffe8ad',
    fog: '#f4d08c',
    ground: '#7e9b3f',
    ground2: '#657f35',
    foliage: '#2e6c3e',
    foliage2: '#dba42e',
    water: '#2fa7a0',
    sun: '#ffcf5f',
    night: false,
    loot: 1.55,
    storm: 0.98,
    bots: 22,
    sizeMB: 4.0,
    build: 'v8.50 · 2019',
    perk: {
      name: 'Prospector',
      desc: 'Harvest and chest materials pay double. Build freely — the island is your lumberyard.',
      kinds: ['goldRush', 'lootRich'],
      strength: 0.65,
    },
  },
  {
    id: 9,
    code: '09',
    chapter: 1,
    season: 9,
    label: 'C1 · S9',
    name: 'Future Tense',
    subtitle: 'The skyline got an upgrade.',
    description:
      'Slipstreams of cyan and hot pink, glass towers and a weapon that fires faster than your brain can keep up with.',
    headline: 'Fire rate: yes.',
    released: 'May 2019',
    mapName: 'Neo Arcade',
    pois: ['Neo Tower', 'Mega Mall', 'Data Docks', 'Skyline', 'Volt Park'],
    accent: '#5ef2ff',
    accent2: '#ff4fd8',
    bg: '#100a2f',
    panel: '#1a1148',
    skyTop: '#12083a',
    skyBottom: '#6a1fae',
    fog: '#3b1f78',
    ground: '#242c62',
    ground2: '#1b224d',
    foliage: '#34309c',
    foliage2: '#ff48cb',
    water: '#10d7ff',
    sun: '#8ff3ff',
    night: true,
    loot: 1.45,
    storm: 0.95,
    bots: 23,
    sizeMB: 4.2,
    build: 'v9.40 · 2019',
    perk: {
      name: 'Overclock',
      desc: 'Every weapon fires 20% faster. Reloads stay the same. Good luck affording ammo.',
      kinds: ['fireRate'],
      strength: 0.2,
    },
  },
  {
    id: 10,
    code: '10',
    chapter: 1,
    season: 10,
    label: 'C1 · S10',
    name: 'Out of Time',
    subtitle: 'One last lap around the sun.',
    description:
      'A victory-lap era with a golden storm and a sky caught between dusk and dawn. Time moves slower here — literally.',
    headline: 'The long way home.',
    released: 'Aug 2019',
    mapName: 'Meridian',
    pois: ['Clocktower', 'Gearworks', 'Ancient Arch', 'Tidal Town', 'Spire'],
    accent: '#ffd35c',
    accent2: '#a77bff',
    bg: '#1d0c2b',
    panel: '#2c1640',
    skyTop: '#4a2b7a',
    skyBottom: '#ffb25e',
    fog: '#c08ca8',
    ground: '#75647c',
    ground2: '#5e4f67',
    foliage: '#8f4e55',
    foliage2: '#d7a353',
    water: '#5a7fdb',
    sun: '#ffd27d',
    night: false,
    loot: 1.5,
    storm: 1.25,
    bots: 23,
    sizeMB: 4.4,
    build: 'v10.40 · 2019',
    perk: {
      name: 'Time Dilation',
      desc: 'The storm moves 20% slower and you can double jump. Breathe. You have time.',
      kinds: ['doubleJump', 'stormSlow'],
      strength: 0.6,
    },
  },
  {
    id: 11,
    code: '11',
    chapter: 2,
    season: 1,
    label: 'C2 · S1',
    name: 'First Wave',
    subtitle: 'New water. New rules.',
    description:
      'A brand-new shoreline, a brighter sun and a slower storm. Take a breath between fights — your shield comes back when you do.',
    headline: 'A fresh coast and a calm tide.',
    released: 'Oct 2019',
    mapName: 'Coral Cay',
    pois: ['Sandy Steps', 'Bayside', 'Marina', 'Coral Castle', 'Palm Point'],
    accent: '#17c8c8',
    accent2: '#ffb45e',
    bg: '#04202a',
    panel: '#093442',
    skyTop: '#2fb0e2',
    skyBottom: '#e7fbff',
    fog: '#bfeaf4',
    ground: '#e3d39c',
    ground2: '#cebb82',
    foliage: '#2ba07a',
    foliage2: '#7fc78d',
    water: '#16a6d9',
    sun: '#fff0c0',
    night: false,
    loot: 1.4,
    storm: 1.25,
    bots: 23,
    sizeMB: 4.6,
    build: 'v11.00 · 2019',
    perk: {
      name: 'Calm Tide',
      desc: 'Shield regenerates at 3 per second after 5 seconds without taking damage. A slower storm, too.',
      kinds: ['shieldRegen', 'stormSlow'],
      strength: 0.45,
    },
  },
  {
    id: 12,
    code: '12',
    chapter: 2,
    season: 2,
    label: 'C2 · S2',
    name: 'Undercover',
    subtitle: 'Trust nobody. Loot everything.',
    description:
      'Shadows, secrets and shiny gold trim. Begin with a little shield and a nose for the good chests — this era rewards the nosy.',
    headline: 'A little intel goes a long way.',
    released: 'Feb 2020',
    mapName: 'Sable Point',
    pois: ['Bureau Row', 'Yacht Club', 'Salt Springs', 'Hideout', 'Rig'],
    accent: '#e8c45a',
    accent2: '#f5f1e8',
    bg: '#14161d',
    panel: '#1f232e',
    skyTop: '#535d73',
    skyBottom: '#dfe4ec',
    fog: '#b7c0cf',
    ground: '#7f8d78',
    ground2: '#68765f',
    foliage: '#3e5a4b',
    foliage2: '#8e9e73',
    water: '#4e7197',
    sun: '#fff1ca',
    night: false,
    loot: 1.65,
    storm: 1.05,
    bots: 23,
    sizeMB: 4.8,
    build: 'v12.50 · 2020',
    perk: {
      name: 'Inside Info',
      desc: 'Start with 50 shield and find noticeably better loot in every chest.',
      kinds: ['shieldStart', 'lootRich'],
      strength: 0.8,
    },
  },
  {
    id: 13,
    code: '13',
    chapter: 2,
    season: 3,
    label: 'C2 · S3',
    name: 'High Tide',
    subtitle: 'The whole island is a water park.',
    description:
      'Turquoise water, bright coral and a slippery turn of speed. Shield trickles back while you move, so keep your feet wet.',
    headline: 'Make waves.',
    released: 'Jun 2020',
    mapName: 'Lagoona',
    pois: ['Flooded Flats', 'Hydro Hub', 'Dockyard', 'Whirlpool', 'Swift Shore'],
    accent: '#3cf2d0',
    accent2: '#ff8d5c',
    bg: '#042026',
    panel: '#0a3540',
    skyTop: '#1a7f9f',
    skyBottom: '#c3fff4',
    fog: '#93e4e6',
    ground: '#3f9078',
    ground2: '#327866',
    foliage: '#28b58c',
    foliage2: '#ffa25e',
    water: '#1fb6d1',
    sun: '#ccfff4',
    night: false,
    loot: 1.6,
    storm: 1.1,
    bots: 24,
    sizeMB: 5.0,
    build: 'v13.40 · 2020',
    perk: {
      name: 'Undertow',
      desc: 'Move 12% faster and regenerate shield at 1.5 per second after 5 seconds out of combat.',
      kinds: ['speedBoost', 'shieldRegen'],
      strength: 0.12,
    },
  },
  {
    id: 14,
    code: '14',
    chapter: 2,
    season: 4,
    label: 'C2 · S4',
    name: 'Nexus Rising',
    subtitle: 'Every timeline. One final drop.',
    description:
      'The finale, and the full show. Cosmic sky, mythic chests, regenerating shield and faster fire. Everything the island learned, in one match.',
    headline: 'The last drop is the biggest one.',
    released: 'Aug 2020',
    mapName: 'Nexus Prime',
    pois: ['Nexus Core', 'Helix Plaza', 'Umbra Wood', 'Skyridge', 'Vault Zero'],
    accent: '#ffd447',
    accent2: '#ff5c8a',
    bg: '#13082d',
    panel: '#1e1044',
    skyTop: '#160836',
    skyBottom: '#c1438f',
    fog: '#5c2a83',
    ground: '#40327c',
    ground2: '#322764',
    foliage: '#7045d4',
    foliage2: '#ffcf5a',
    water: '#556cff',
    sun: '#ffd978',
    night: true,
    loot: 1.95,
    storm: 1.0,
    bots: 24,
    sizeMB: 5.4,
    build: 'v14.60 · 2020',
    perk: {
      name: 'Nexus Surge',
      desc: 'Mythic odds, regenerating shield, 10% faster fire. The complete arsenal for the final era.',
      kinds: ['lootRich', 'shieldRegen', 'fireRate'],
      strength: 1,
    },
  },
];

export const DEFAULT_ERA_ID = 14;

export function getEra(id: number): Era {
  return ERAS.find((era) => era.id === id) ?? ERAS[ERAS.length - 1];
}

export const TOTAL_BOTS = ERAS[ERAS.length - 1].bots;

/* ------------------------------------------------------------------ */
/*  Remote season packs                                                */
/* ------------------------------------------------------------------ */
/*  A season is data, not code. Publish new season JSON + art under    */
/*  /seasons/<slug>/ and list it in /seasons/manifest.json. Every web   */
/*  and launcher client picks it up on next open — no app rebuild.      */

function absoluteAsset(manifestUrl: string, value: unknown): string | undefined {
  if (typeof value !== 'string' || !value.trim()) return undefined;
  try {
    return new URL(value, manifestUrl).href;
  } catch {
    return undefined;
  }
}

function normalizeRemoteEra(raw: Record<string, unknown>, manifestUrl: string, base: Era): Era | null {
  const id = Number(raw.id);
  if (!Number.isInteger(id) || id < 0) return null;
  const text = (key: keyof Era, fallback: string) =>
    typeof raw[key] === 'string' && String(raw[key]).trim() ? String(raw[key]) : fallback;
  const num = (key: keyof Era, fallback: number) => {
    const value = Number(raw[key]);
    return Number.isFinite(value) ? value : fallback;
  };
  const perkRaw = (raw.perk && typeof raw.perk === 'object' ? raw.perk : {}) as Record<string, unknown>;
  const kinds = Array.isArray(perkRaw.kinds) ? perkRaw.kinds.filter((k): k is PerkKind => typeof k === 'string') : [];
  return {
    id,
    code: text('code', String(id).padStart(2, '0')),
    chapter: num('chapter', base.chapter) as Era['chapter'],
    season: num('season', id),
    label: text('label', `ERA ${id + 1}`),
    name: text('name', `Rewynd Era ${id + 1}`),
    subtitle: text('subtitle', 'A new chapter of Rewynd.'),
    description: text('description', 'A new era has arrived on the island.'),
    headline: text('headline', 'A new era has arrived.'),
    released: text('released', ''),
    mapName: text('mapName', 'Rewynd Island'),
    pois: Array.isArray(raw.pois) ? raw.pois.filter((p): p is string => typeof p === 'string') : base.pois,
    accent: text('accent', base.accent),
    accent2: text('accent2', base.accent2),
    bg: text('bg', base.bg),
    panel: text('panel', base.panel),
    skyTop: text('skyTop', base.skyTop),
    skyBottom: text('skyBottom', base.skyBottom),
    fog: text('fog', base.fog),
    ground: text('ground', base.ground),
    ground2: text('ground2', base.ground2),
    foliage: text('foliage', base.foliage),
    foliage2: text('foliage2', base.foliage2),
    water: text('water', base.water),
    sun: text('sun', base.sun),
    night: Boolean(raw.night),
    loot: num('loot', base.loot),
    storm: num('storm', base.storm),
    bots: Math.max(4, Math.round(num('bots', base.bots))),
    sizeMB: num('sizeMB', 0),
    build: text('build', 'Rewynd Engine'),
    perk: {
      name: typeof perkRaw.name === 'string' ? perkRaw.name : 'New Era',
      desc: typeof perkRaw.desc === 'string' ? perkRaw.desc : 'A fresh perk for a fresh era.',
      kinds: kinds.length ? kinds : base.perk.kinds,
      strength: Number.isFinite(Number(perkRaw.strength)) ? Number(perkRaw.strength) : base.perk.strength,
    },
    mapUrl: absoluteAsset(manifestUrl, raw.map ?? raw.mapUrl) ?? base.mapUrl,
    skinUrl: absoluteAsset(manifestUrl, raw.skin ?? raw.skinUrl) ?? base.skinUrl,
  };
}

export function eraMapUrl(era: Era): string {
  return era.mapUrl || `./maps/era-${era.id}.jpg`;
}

export function eraSkinUrl(era: Era): string {
  return era.skinUrl || `./skins/era-${era.id}.webp`;
}

let remoteSeasonsLoaded: Promise<void> | null = null;

export function loadRemoteSeasons(): Promise<void> {
  if (remoteSeasonsLoaded) return remoteSeasonsLoaded;
  remoteSeasonsLoaded = (async () => {
    if (typeof window === 'undefined' || typeof fetch !== 'function') return;
    const controller = new AbortController();
    const timer = window.setTimeout(() => controller.abort(), 2200);
    try {
      const manifestUrl = new URL('./seasons/manifest.json', document.baseURI).href;
      const response = await fetch(manifestUrl, { signal: controller.signal, cache: 'no-store' });
      if (!response.ok) return;
      const manifest = (await response.json()) as { seasons?: unknown[] };
      const entries = Array.isArray(manifest.seasons) ? manifest.seasons : [];
      const base = ERAS[ERAS.length - 1];
      for (const entry of entries) {
        if (!entry || typeof entry !== 'object') continue;
        const era = normalizeRemoteEra(entry as Record<string, unknown>, manifestUrl, base);
        if (!era) continue;
        const existing = ERAS.findIndex((item) => item.id === era.id);
        if (existing >= 0) ERAS[existing] = era;
        else ERAS.push(era);
      }
      ERAS.sort((a, b) => a.id - b.id);
    } catch {
      /* offline: bundled seasons still work */
    } finally {
      window.clearTimeout(timer);
    }
  })();
  return remoteSeasonsLoaded;
}
