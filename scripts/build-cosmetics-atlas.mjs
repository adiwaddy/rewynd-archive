#!/usr/bin/env node
/**
 * Mirror every outfit render into Rewynd-owned WebP sprite sheets.
 *
 * The input catalog is public/cosmetics/outfits.json produced by
 * scripts/sync-cosmetics.mjs. Once this script finishes, both the public and
 * launcher catalogs point at local sprite locators such as
 * "sprite:featured-0#512,256" and no longer reference a third-party image host.
 */
import { createHash } from 'node:crypto';
import { existsSync } from 'node:fs';
import { mkdir, readFile, readdir, unlink, writeFile } from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import sharp from 'sharp';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const publicCatalogPath = path.join(root, 'public', 'cosmetics', 'outfits.json');
const launcherCatalogPath = path.join(root, 'launcher', 'renderer', 'cosmetics.json');
const atlasDir = path.join(root, 'public', 'cosmetics', 'atlas');
const cacheDir = process.env.REWYND_COSMETICS_CACHE
  || path.join(os.tmpdir(), 'rewynd-cosmetics-cache');

const KINDS = {
  icon: { tile: 128, cols: 40, rows: 39, quality: 78 },
  featured: { tile: 256, cols: 22, rows: 23, quality: 80 },
  style: { tile: 96, cols: 48, rows: 36, quality: 75 },
};

const CONCURRENCY = Math.max(4, Math.min(40, Number(process.env.REWYND_COSMETICS_CONCURRENCY) || 28));
const MAX_PIXELS = 33_554_432;

function sha1(value) {
  return createHash('sha1').update(value).digest('hex');
}

function isRemoteUrl(value) {
  return typeof value === 'string' && /^https?:\/\//i.test(value);
}

function scrubBrand(value) {
  return String(value || '')
    .replace(/Fortnite's/g, "Rewynd's")
    .replace(/Fortnite Fever/g, 'Arena Fever')
    .replace(/Fortnite Football Club/g, 'Rewynd Football Club')
    .replace(/FORTNITEMARE/g, 'REWYNDMARE')
    .replace(/Fortnite/g, 'Rewynd')
    .replace(/FORTNITE/g, 'REWYND');
}

function collectUrls(catalog) {
  const urls = new Map();
  const add = (url, kind) => {
    if (!isRemoteUrl(url)) return;
    let entry = urls.get(url);
    if (!entry) {
      entry = { url, kinds: new Set() };
      urls.set(url, entry);
    }
    entry.kinds.add(kind);
  };
  for (const item of catalog.items) {
    add(item.icon, 'icon');
    add(item.featured, 'featured');
    for (const style of item.styles || []) add(style.image, 'style');
  }
  return urls;
}

async function fetchImage(url) {
  const cachePath = path.join(cacheDir, `${sha1(url)}.img`);
  if (existsSync(cachePath)) return readFile(cachePath);
  let lastError;
  for (let attempt = 0; attempt < 4; attempt += 1) {
    try {
      const response = await fetch(url, {
        headers: { accept: 'image/*', 'user-agent': 'Rewynd-Cosmetics-Mirror/1.1' },
        signal: AbortSignal.timeout(30_000),
      });
      if (!response.ok) throw new Error(`HTTP ${response.status}`);
      const buffer = Buffer.from(await response.arrayBuffer());
      if (!buffer.length) throw new Error('empty response');
      await mkdir(cacheDir, { recursive: true });
      await writeFile(cachePath, buffer);
      return buffer;
    } catch (error) {
      lastError = error;
      await new Promise((resolve) => setTimeout(resolve, 250 * (attempt + 1)));
    }
  }
  throw new Error(`Could not download ${url}: ${lastError?.message || lastError}`);
}

async function downloadAll(urls) {
  const entries = [...urls.entries()];
  const buffers = new Map();
  let cursor = 0;
  let done = 0;
  const workers = Array.from({ length: Math.min(CONCURRENCY, entries.length) }, async () => {
    while (cursor < entries.length) {
      const index = cursor;
      cursor += 1;
      const [url] = entries[index];
      buffers.set(url, await fetchImage(url));
      done += 1;
      if (done % 500 === 0 || done === entries.length) {
        process.stdout.write(`[cosmetics] downloaded ${done.toLocaleString()} / ${entries.length.toLocaleString()}\r`);
      }
    }
  });
  await Promise.all(workers);
  process.stdout.write('\n');
  return buffers;
}

function desiredSheetCount(count, options) {
  return Math.max(1, Math.ceil(count / (options.cols * options.rows)));
}

async function buildKindSheets(kind, requests, buffers) {
  const options = KINDS[kind];
  const sheetCount = desiredSheetCount(requests.length, options);
  const sheets = {};
  for (let sheetIndex = 0; sheetIndex < sheetCount; sheetIndex += 1) {
    const start = sheetIndex * options.cols * options.rows;
    const batch = requests.slice(start, start + options.cols * options.rows);
    const usedCols = Math.min(options.cols, Math.max(1, batch.length));
    const usedRows = Math.ceil(batch.length / options.cols);
    const width = usedCols * options.tile;
    const height = usedRows * options.tile;
    if (width * height > MAX_PIXELS) throw new Error(`${kind}-${sheetIndex} exceeds the WebP pixel budget`);
    const canvas = Buffer.alloc(width * height * 4);
    for (let index = 0; index < batch.length; index += 1) {
      const request = batch[index];
      const source = buffers.get(request.url);
      let tile;
      try {
        tile = await sharp(source)
          .resize(options.tile, options.tile, { fit: 'contain', background: { r: 0, g: 0, b: 0, alpha: 0 } })
          .ensureAlpha()
          .raw()
          .toBuffer();
      } catch (error) {
        throw new Error(`Could not process ${request.url}: ${error.message || error}`);
      }
      const col = index % options.cols;
      const row = Math.floor(index / options.cols);
      for (let y = 0; y < options.tile; y += 1) {
        const from = y * options.tile * 4;
        const to = ((row * options.tile + y) * width + col * options.tile) * 4;
        tile.copy(canvas, to, from, from + options.tile * 4);
      }
    }
    const fileName = `${kind}-${sheetIndex}.webp`;
    await sharp(canvas, { raw: { width, height, channels: 4 } })
      .webp({ quality: options.quality, effort: 4, alphaQuality: 82 })
      .toFile(path.join(atlasDir, fileName));
    sheets[`${kind}-${sheetIndex}`] = {
      file: fileName,
      tile: options.tile,
      width,
      height,
    };
    process.stdout.write(`[cosmetics] wrote ${fileName} (${width}x${height}, ${batch.length} tiles)\n`);
  }
  return sheets;
}

try {
  const catalog = JSON.parse(await readFile(publicCatalogPath, 'utf8'));
  if (!Array.isArray(catalog.items) || catalog.items.length < 100) {
    throw new Error('The outfit catalog is missing or incomplete. Run scripts/sync-cosmetics.mjs first.');
  }
  const urls = collectUrls(catalog);
  if (!urls.size) {
    throw new Error('The catalog already uses local sprites. Run scripts/sync-cosmetics.mjs first to refresh.');
  }

  const buffers = await downloadAll(urls);
  await mkdir(atlasDir, { recursive: true });
  for (const name of await readdir(atlasDir)) {
    if (/^(?:icon|featured|style)-\d+\.webp$/.test(name)) await unlink(path.join(atlasDir, name));
  }

  const requestsByKind = { icon: [], featured: [], style: [] };
  const customSheets = Object.fromEntries(Object.entries(catalog.sprites?.sheets || {})
    .filter(([id]) => id.startsWith('custom-')));
  for (const item of catalog.items) {
    if (item.custom) continue;
    if (!isRemoteUrl(item.icon)) throw new Error(`Outfit ${item.id} has no source icon URL`);
    requestsByKind.icon.push({ url: item.icon });
    requestsByKind.featured.push({ url: item.featured || item.icon });
    for (const style of item.styles || []) {
      if (isRemoteUrl(style.image)) requestsByKind.style.push({ url: style.image });
    }
  }

  const sheets = { ...customSheets };
  for (const kind of ['icon', 'featured', 'style']) {
    Object.assign(sheets, await buildKindSheets(kind, requestsByKind[kind], buffers));
  }

  let iconIndex = 0;
  let featuredIndex = 0;
  let styleIndex = 0;
  for (const item of catalog.items) {
    if (item.custom) continue;
    item.name = scrubBrand(item.name);
    item.rarity = scrubBrand(item.rarity);
    item.series = scrubBrand(item.series);
    item.set = scrubBrand(item.set);
    for (const style of item.styles || []) style.name = scrubBrand(style.name);
    const icon = KINDS.icon;
    const iconSheet = Math.floor(iconIndex / (icon.cols * icon.rows));
    const iconCell = iconIndex % (icon.cols * icon.rows);
    item.icon = `sprite:icon-${iconSheet}#${(iconCell % icon.cols) * icon.tile},${Math.floor(iconCell / icon.cols) * icon.tile}`;
    iconIndex += 1;

    const featured = KINDS.featured;
    const featuredSheet = Math.floor(featuredIndex / (featured.cols * featured.rows));
    const featuredCell = featuredIndex % (featured.cols * featured.rows);
    item.featured = `sprite:featured-${featuredSheet}#${(featuredCell % featured.cols) * featured.tile},${Math.floor(featuredCell / featured.cols) * featured.tile}`;
    featuredIndex += 1;

    for (const style of item.styles || []) {
      if (!isRemoteUrl(style.image) && !String(style.image || '').startsWith('http')) {
        // Keep fallback values intact if a future source omits an image.
        if (!style.image) style.image = item.featured;
        continue;
      }
      const options = KINDS.style;
      const sheet = Math.floor(styleIndex / (options.cols * options.rows));
      const cell = styleIndex % (options.cols * options.rows);
      style.image = `sprite:style-${sheet}#${(cell % options.cols) * options.tile},${Math.floor(cell / options.cols) * options.tile}`;
      styleIndex += 1;
    }
  }

  catalog.sprites = {
    base: './cosmetics/atlas/',
    sheets,
  };
  catalog.mirroredAt = new Date().toISOString();
  const json = `${JSON.stringify(catalog)}\n`;
  await Promise.all([
    writeFile(publicCatalogPath, json),
    mkdir(path.dirname(launcherCatalogPath), { recursive: true }).then(() => writeFile(launcherCatalogPath, json)),
  ]);

  let bytes = 0;
  for (const sheet of Object.values(sheets)) {
    const info = await sharp(path.join(atlasDir, sheet.file)).metadata();
    if (!info.width || !info.height) throw new Error(`Could not verify ${sheet.file}`);
  }
  // Summary uses the files on disk (declared sizes line up with the generated sheets).
  const { readdir, stat } = await import('node:fs/promises');
  for (const name of await readdir(atlasDir)) bytes += (await stat(path.join(atlasDir, name))).size;
  console.log(`[cosmetics] mirrored ${urls.size.toLocaleString()} images into ${Object.keys(sheets).length} sheets (${(bytes / 1024 / 1024).toFixed(1)} MB)`);
  console.log(`[cosmetics] updated ${path.relative(root, publicCatalogPath)} and ${path.relative(root, launcherCatalogPath)}`);
} catch (error) {
  console.error(`[cosmetics] ${error instanceof Error ? error.message : error}`);
  process.exitCode = 1;
}
