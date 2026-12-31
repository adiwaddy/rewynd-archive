#!/usr/bin/env node
/**
 * Build the exact 8.51 custom outfit catalog and native equip manifest.
 *
 * Retrac's signed pak is the source of playable template IDs. Custom renders
 * come from Retrac's public cosmetic CDN when available; official outfit ports
 * fall back to their exact official catalog renders. Everything is mirrored
 * locally before the catalog is updated, so the launcher remains offline.
 */
import { createHash } from 'node:crypto';
import { existsSync } from 'node:fs';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import sharp from 'sharp';
import { nativeCatalogItem, nativeManifest, stableOutfitId, templateIdOf } from './cosmetics-native.mjs';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const publicCatalogPath = path.join(root, 'public', 'cosmetics', 'outfits.json');
const launcherCatalogPath = path.join(root, 'launcher', 'renderer', 'cosmetics.json');
const nativePath = path.join(root, 'launcher', 'renderer', 'cosmetics-native.json');
const packPath = path.join(root, 'engine', 'backend', 'gamedata', 'custom', 'retrac.json');
const atlasDir = path.join(root, 'public', 'cosmetics', 'atlas');
const cacheDir = process.env.REWYND_COSMETICS_CACHE || path.join(os.tmpdir(), 'rewynd-cosmetics-cache');
const endpoint = process.env.REWYND_COSMETICS_URL
  || 'https://fortnite-api.com/v2/cosmetics/br?language=en&responseOptions=ignore_none';
const inputIndex = process.argv.indexOf('--input');
const inputPath = inputIndex >= 0 ? process.argv[inputIndex + 1] : process.env.REWYND_COSMETICS_SOURCE;
const expectedOutfits = 41;

// These custom-only IDs have no official API record from which to recover case.
const customOnlyAssets = {
  'athenacharacter:cid_a_024_athena_commando_f_skirmish_retrac': 'CID_A_024_Athena_Commando_F_Skirmish_Retrac',
  'athenacharacter:cid_clubpengin_retrac': 'CID_ClubPengin_Retrac',
  'athenacharacter:cid_iza_retrac': 'CID_Iza_Retrac',
  'athenacharacter:cid_jurassicarchaeologysummer_retrac': 'CID_JurassicArchaeologySummer_Retrac',
  'athenacharacter:cid_mineluke_retrac': 'CID_MineLuke_Retrac',
  'athenacharacter:cid_obey_retrac': 'CID_Obey_Retrac',
  'athenacharacter:cid_petergriffin_retrac': 'CID_PeterGriffin_Retrac',
  'athenacharacter:cid_skeleton_retrac': 'CID_Skeleton_Retrac',
};

function assert(condition, message) {
  if (!condition) throw new Error(message);
}

async function loadOfficialSource() {
  if (inputPath) return JSON.parse(await readFile(path.resolve(inputPath), 'utf8'));
  const response = await fetch(endpoint, {
    headers: { accept: 'application/json', 'user-agent': 'Rewynd-Native-Cosmetics/1.0' },
    signal: AbortSignal.timeout(45_000),
  });
  assert(response.ok, `Official catalog request failed (${response.status})`);
  return response.json();
}

function sourceRows(raw) {
  const rows = Array.isArray(raw?.data) ? raw.data : Array.isArray(raw) ? raw : [];
  return rows.filter((item) => item?.type?.value === 'outfit' && item.id && item.name);
}

function canonicalCustomAsset(templateId, official) {
  if (official?.id) return `${official.id}_Retrac`;
  const asset = customOnlyAssets[templateId.toLowerCase()];
  assert(asset, `No exact custom render asset name for ${templateId}`);
  return asset;
}

function imageUrl(item, kind) {
  const images = item?.images || {};
  if (kind === 'featured') return images.featured || images.icon || images.smallIcon || '';
  return images.smallIcon || images.icon || images.featured || '';
}

async function downloadImage(url) {
  const key = createHash('sha1').update(url).digest('hex');
  const cached = path.join(cacheDir, `${key}.img`);
  if (existsSync(cached)) return readFile(cached);
  let lastError;
  for (let attempt = 0; attempt < 4; attempt += 1) {
    try {
      const response = await fetch(url, {
        headers: { accept: 'image/*', 'user-agent': 'Rewynd-Native-Cosmetics/1.0' },
        signal: AbortSignal.timeout(30_000),
      });
      assert(response.ok, `HTTP ${response.status}`);
      const buffer = Buffer.from(await response.arrayBuffer());
      assert(buffer.length > 32, 'empty image');
      await sharp(buffer).metadata();
      await mkdir(cacheDir, { recursive: true });
      await writeFile(cached, buffer);
      return buffer;
    } catch (error) {
      lastError = error;
      await new Promise((resolve) => setTimeout(resolve, 300 * (attempt + 1)));
    }
  }
  throw new Error(`Could not mirror ${url}: ${lastError?.message || lastError}`);
}

async function customRenderSource(templateId, official) {
  const asset = canonicalCustomAsset(templateId, official);
  const url = `https://storage-prod-cdn.retr.ac/assets/cosmetics/${encodeURIComponent(asset)}.png`;
  try {
    const response = await fetch(url, { method: 'HEAD', signal: AbortSignal.timeout(20_000) });
    if (response.ok) return { url, kind: 'custom' };
  } catch { /* Try the exact official outfit render below. */ }
  const urlOfficial = imageUrl(official, 'featured');
  assert(/^https:\/\//.test(urlOfficial), `No exact custom or official render for ${templateId}`);
  return { url: urlOfficial, kind: 'official' };
}

async function buildSheet(requests, buffers, { tile, prefix }) {
  const cols = 7;
  const rows = Math.ceil(requests.length / cols);
  const width = cols * tile;
  const height = rows * tile;
  const canvas = Buffer.alloc(width * height * 4);
  for (let index = 0; index < requests.length; index += 1) {
    const source = buffers.get(requests[index].url);
    const tileBuffer = await sharp(source)
      .resize(tile, tile, { fit: 'contain', background: { r: 0, g: 0, b: 0, alpha: 0 } })
      .ensureAlpha()
      .raw()
      .toBuffer();
    const col = index % cols;
    const row = Math.floor(index / cols);
    for (let y = 0; y < tile; y += 1) {
      const from = y * tile * 4;
      const to = ((row * tile + y) * width + col * tile) * 4;
      tileBuffer.copy(canvas, to, from, from + tile * 4);
    }
  }
  const file = `${prefix}-0.webp`;
  await sharp(canvas, { raw: { width, height, channels: 4 } })
    .webp({ quality: tile === 128 ? 82 : 86, effort: 4, alphaQuality: 90 })
    .toFile(path.join(atlasDir, file));
  const metadata = await sharp(path.join(atlasDir, file)).metadata();
  assert(metadata.width === width && metadata.height === height, `${file} dimensions are invalid`);
  return {
    id: `${prefix}-0`,
    metadata: { file, tile, width, height },
  };
}

try {
  const [catalog, pack, officialRaw] = await Promise.all([
    readFile(publicCatalogPath, 'utf8').then(JSON.parse),
    readFile(packPath, 'utf8').then(JSON.parse),
    loadOfficialSource(),
  ]);
  assert(Array.isArray(catalog.items) && catalog.items.length >= 100, 'Build the official outfit catalog first');
  const officialRows = sourceRows(officialRaw);
  assert(officialRows.length >= 100, 'Official catalog source is incomplete');
  const officialById = new Map(officialRows.map((item) => [String(item.id).toLowerCase(), item]));
  const officialByPublicId = new Map(officialRows.map((item) => [stableOutfitId(item.id), item]));

  const officialIds = new Set(catalog.items.filter((item) => !item.custom).map((item) => item.id));
  const nativeItems = {};
  for (const id of officialIds) {
    const official = officialByPublicId.get(id);
    assert(official, `Native template provenance is missing for ${id}`);
    nativeItems[id] = nativeCatalogItem(official);
  }

  const customRows = Object.entries(pack.cosmetics)
    .filter(([templateId]) => templateId.toLowerCase().startsWith('athenacharacter:'))
    .map(([templateId, value]) => ({ templateId, name: value.name, rarity: value.rarity }));
  assert(customRows.length === expectedOutfits, `Expected ${expectedOutfits} custom outfits, found ${customRows.length}`);
  assert(pack.build === '6165369', `Unexpected custom pack build ${pack.build}`);

  let cursor = 0;
  const renderSources = [];
  const sourceWorkers = Array.from({ length: 6 }, async () => {
    while (cursor < customRows.length) {
      const row = customRows[cursor];
      cursor += 1;
      const bare = row.templateId.split(':')[1].replace(/_retrac$/i, '');
      const official = officialById.get(bare.toLowerCase()) || null;
      renderSources.push({ ...row, official, ...(await customRenderSource(row.templateId, official)) });
    }
  });
  await Promise.all(sourceWorkers);
  renderSources.sort((a, b) => a.name.localeCompare(b.name) || a.templateId.localeCompare(b.templateId));

  const buffers = new Map();
  cursor = 0;
  const downloadWorkers = Array.from({ length: 6 }, async () => {
    while (cursor < renderSources.length) {
      const source = renderSources[cursor];
      cursor += 1;
      buffers.set(source.url, await downloadImage(source.url));
    }
  });
  await Promise.all(downloadWorkers);
  await mkdir(atlasDir, { recursive: true });

  const iconRequests = renderSources.map((source) => {
    const url = source.kind === 'custom' ? source.url : imageUrl(source.official, 'icon');
    return { ...source, url };
  });
  const featuredRequests = renderSources.map((source) => ({ ...source, url: source.url }));
  // Mirror official icon/featured URLs too when they differ from the custom CDN choice.
  for (const request of [...iconRequests, ...featuredRequests]) {
    if (!buffers.has(request.url)) buffers.set(request.url, await downloadImage(request.url));
  }

  const [iconSheet, featuredSheet] = await Promise.all([
    buildSheet(iconRequests, buffers, { tile: 128, prefix: 'custom-icon' }),
    buildSheet(featuredRequests, buffers, { tile: 256, prefix: 'custom-featured' }),
  ]);

  const customItems = renderSources.map((source, index) => {
    const templateId = source.templateId;
    const id = stableOutfitId(templateId);
    const rarity = source.official?.rarity || {};
    nativeItems[id] = {
      templateId,
      pack: 'retrac',
      build: pack.build,
      renderSource: source.url,
      renderKind: source.kind,
      styles: [],
      defaults: [],
    };
    const locator = (sheet, tile) => {
      const col = index % 7;
      const row = Math.floor(index / 7);
      return `sprite:${sheet.id}#${col * tile},${row * tile}`;
    };
    return {
      id,
      name: source.name,
      rarity: source.official?.rarity?.displayValue || 'Custom',
      rarityId: rarity.value || 'custom',
      series: '',
      set: 'Project Retrac · Custom for 8.51',
      chapter: '1',
      season: '8',
      added: source.official?.added || '',
      icon: locator(iconSheet, 128),
      featured: locator(featuredSheet, 256),
      styles: [],
      custom: true,
      pack: 'retrac',
      build: pack.build,
    };
  });

  const items = [...catalog.items.filter((item) => !item.custom), ...customItems]
    .sort((a, b) => a.name.localeCompare(b.name) || a.id.localeCompare(b.id));
  assert(items.length === catalog.items.filter((item) => !item.custom).length + expectedOutfits,
    'Custom catalog count changed unexpectedly');
  assert(new Set(items.map((item) => item.id)).size === items.length, 'Duplicate public outfit ID');
  for (const item of customItems) assert(nativeItems[item.id]?.templateId, `Missing native ID for ${item.name}`);

  catalog.items = items;
  catalog.total = items.length;
  catalog.customTotal = expectedOutfits;
  catalog.sprites = catalog.sprites || {};
  catalog.sprites.sheets = Object.fromEntries(Object.entries(catalog.sprites.sheets || {})
    .filter(([id]) => !id.startsWith('custom-')));
  catalog.sprites.sheets[iconSheet.id] = iconSheet.metadata;
  catalog.sprites.sheets[featuredSheet.id] = featuredSheet.metadata;
  const json = `${JSON.stringify(catalog)}\n`;
  await Promise.all([
    writeFile(publicCatalogPath, json),
    writeFile(launcherCatalogPath, json),
    writeFile(nativePath, `${JSON.stringify(nativeManifest(nativeItems))}\n`),
  ]);

  const officialCount = items.length - customItems.length;
  console.log(`[cosmetics] ${officialCount.toLocaleString()} official + ${customItems.length} custom outfits`);
  console.log(`[cosmetics] ${renderSources.filter((source) => source.kind === 'custom').length} exact custom renders; ${renderSources.filter((source) => source.kind === 'official').length} exact official-port renders`);
  console.log(`[cosmetics] native template/style manifest: ${Object.keys(nativeItems).length.toLocaleString()} entries`);
} catch (error) {
  console.error(`[cosmetics] ${error instanceof Error ? error.message : error}`);
  process.exitCode = 1;
}
