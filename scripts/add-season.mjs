#!/usr/bin/env node
/*
 * Add a Rewynd season without rebuilding the site, launcher or installers.
 *
 *   node scripts/add-season.mjs --id 15 --slug neon-tide --name "Neon Tide" \
 *     --label "C2 · S5" --map path/to/map.jpg --skin path/to/skin.webp \
 *     --era path/to/era.json
 *
 * The era JSON is served from public/seasons/<slug>/era.json and listed in
 * public/seasons/manifest.json. Web and launcher clients fetch the manifest
 * when they open, so the new season is live as soon as the site deploys.
 */
import fs from 'node:fs';
import path from 'node:path';

const args = Object.fromEntries(
  process.argv.slice(2).reduce((pairs, arg, index, list) => {
    if (arg.startsWith('--')) pairs.push([arg.slice(2), list[index + 1] && !list[index + 1].startsWith('--') ? list[index + 1] : 'true']);
    return pairs;
  }, []),
);

const id = Number(args.id);
if (!Number.isInteger(id) || id < 0) {
  console.error('Usage: node scripts/add-season.mjs --id <number> --slug <slug> [--name ...] [--label ...] [--era era.json] [--map map.jpg] [--skin skin.webp]');
  process.exit(1);
}
const slug = String(args.slug || `era-${id}`).toLowerCase().replace(/[^a-z0-9-]+/g, '-').replace(/^-|-$/g, '');
if (!slug) {
  console.error('Invalid --slug');
  process.exit(1);
}

const root = path.resolve(path.dirname(new URL(import.meta.url).pathname), '..');
const seasonsDir = path.join(root, 'public', 'seasons');
const manifestPath = path.join(seasonsDir, 'manifest.json');
const folder = path.join(seasonsDir, slug);
fs.mkdirSync(folder, { recursive: true });

let era = {};
if (args.era) {
  era = JSON.parse(fs.readFileSync(path.resolve(args.era), 'utf8'));
} else {
  era = {
    id,
    code: String(id).padStart(2, '0'),
    chapter: Number(args.chapter ?? 2),
    season: Number(args.season ?? id),
    label: args.label || `ERA ${id + 1}`,
    name: args.name || `Rewynd Era ${id + 1}`,
    subtitle: args.subtitle || 'A new chapter of Rewynd.',
    description: args.description || 'A new era has arrived on the island. Loot, build and outlast the storm.',
    headline: args.headline || 'A new era has arrived.',
    released: args.released || new Date().toISOString().slice(0, 10),
    mapName: args.mapName || 'Rewynd Island',
    accent: args.accent || '#ff5c3d',
    accent2: args.accent2 || '#ffd447',
    headlineColor: args.headlineColor,
    loot: Number(args.loot ?? 1.35),
    storm: Number(args.storm ?? 1),
    bots: Number(args.bots ?? 24),
    build: args.build || 'Rewynd Engine',
    perk: { name: args.perk || 'Fresh Drop', desc: args.perkDesc || 'A new perk for a new era.', kinds: ['shieldStart'], strength: 0.5 },
  };
}
era.id = id;

const copy = (source, destName) => {
  if (!source) return undefined;
  const dest = path.join(folder, destName);
  fs.copyFileSync(path.resolve(source), dest);
  return `./${slug}/${destName}`;
};
const map = copy(args.map, 'map.jpg');
const skin = copy(args.skin, 'skin.webp');
if (map) era.map = map;
if (skin) era.skin = skin;

fs.writeFileSync(path.join(folder, 'era.json'), JSON.stringify(era, null, 2) + '\n');

const manifest = fs.existsSync(manifestPath)
  ? JSON.parse(fs.readFileSync(manifestPath, 'utf8'))
  : { version: 1, seasons: [] };
manifest.updated = new Date().toISOString().slice(0, 10);
manifest.seasons = (manifest.seasons || []).filter((item) => Number(item.id) !== id);
manifest.seasons.push({ ...era, map: map ? `./${slug}/map.jpg` : era.map, skin: skin ? `./${slug}/skin.webp` : era.skin });
manifest.seasons.sort((a, b) => Number(a.id) - Number(b.id));
fs.writeFileSync(manifestPath, JSON.stringify(manifest, null, 2) + '\n');

console.log(`Season ${id} (${era.name}) written to public/seasons/${slug} and manifest.json.`);
console.log('Commit + push (or upload public/seasons) and every web/launcher client picks it up on next open.');
