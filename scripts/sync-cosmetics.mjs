#!/usr/bin/env node
/**
 * Build the compact Rewynd outfit catalog used by the website and launcher.
 * Only public display metadata and render URLs are retained; engine internals,
 * source attribution and unused cosmetic categories are deliberately omitted.
 */
import { readFile, writeFile, mkdir } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const inputIndex = args.indexOf('--input');
const inputPath = inputIndex >= 0 ? args[inputIndex + 1] : process.env.REWYND_COSMETICS_SOURCE;
const endpoint = process.env.REWYND_COSMETICS_URL
  || 'https://fortnite-api.com/v2/cosmetics/br?language=en&responseOptions=ignore_none';

async function loadSource() {
  if (inputPath) {
    const resolved = path.resolve(inputPath);
    return JSON.parse(await readFile(resolved, 'utf8'));
  }
  const response = await fetch(endpoint, {
    headers: { accept: 'application/json', 'user-agent': 'Rewynd-Catalog-Sync/1.1' },
    signal: AbortSignal.timeout(45_000),
  });
  if (!response.ok) throw new Error(`Catalog request failed (${response.status})`);
  return response.json();
}

function text(value, fallback = '') {
  return typeof value === 'string' && value.trim() ? value.trim() : fallback;
}

function normalize(raw) {
  const source = Array.isArray(raw?.data) ? raw.data : Array.isArray(raw) ? raw : [];
  const items = source
    .filter((item) => item && item.type?.value === 'outfit' && item.id && item.name)
    .map((item) => {
      const images = item.images || {};
      const introduction = item.introduction || {};
      const variants = Array.isArray(item.variants) ? item.variants : [];
      const styles = variants.flatMap((variant) => (
        Array.isArray(variant?.options)
          ? variant.options.filter((option) => option?.name && option?.image).map((option) => ({
            id: text(option.tag, text(option.name)),
            name: text(option.name),
            image: text(option.image),
          }))
          : []
      ));
      return {
        id: text(item.id),
        name: text(item.name),
        rarity: text(item.rarity?.displayValue, 'Common'),
        rarityId: text(item.rarity?.value, 'common'),
        series: text(item.series?.value),
        set: text(item.set?.value),
        chapter: text(introduction.chapter),
        season: text(introduction.season),
        added: text(item.added),
        icon: text(images.smallIcon) || text(images.icon) || text(images.featured),
        featured: text(images.featured) || text(images.icon) || text(images.smallIcon),
        styles,
      };
    })
    .filter((item) => item.icon || item.featured)
    .sort((a, b) => a.name.localeCompare(b.name) || a.id.localeCompare(b.id));

  const latest = items.reduce((value, item) => (item.added > value ? item.added : value), '');
  return {
    version: 1,
    generatedAt: new Date().toISOString(),
    latestItemAt: latest || null,
    total: items.length,
    items,
  };
}

async function writeCatalog(catalog) {
  const json = `${JSON.stringify(catalog)}\n`;
  const destinations = [
    path.join(root, 'launcher', 'renderer', 'cosmetics.json'),
    path.join(root, 'public', 'cosmetics', 'outfits.json'),
  ];
  await Promise.all(destinations.map(async (destination) => {
    await mkdir(path.dirname(destination), { recursive: true });
    await writeFile(destination, json);
  }));
  return destinations;
}

try {
  const catalog = normalize(await loadSource());
  if (catalog.total < 100) throw new Error(`Refusing to write an incomplete catalog (${catalog.total} outfits)`);
  const destinations = await writeCatalog(catalog);
  console.log(`Rewynd catalog: ${catalog.total.toLocaleString()} outfits, latest item ${catalog.latestItemAt || 'unknown'}`);
  for (const destination of destinations) console.log(path.relative(root, destination));
} catch (error) {
  console.error(error instanceof Error ? error.message : error);
  process.exitCode = 1;
}
