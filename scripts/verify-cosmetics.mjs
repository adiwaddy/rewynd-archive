#!/usr/bin/env node
/**
 * Verify the mirrored outfit catalog and sprite sheets before a release.
 * Fails if any locator escapes its sheet, a sheet is missing, the public and
 * launcher catalogs drift, or a third-party image URL remains in the catalog.
 */
import { access, readFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import sharp from 'sharp';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const catalogPaths = [
  path.join(root, 'public', 'cosmetics', 'outfits.json'),
  path.join(root, 'launcher', 'renderer', 'cosmetics.json'),
];
const atlasDir = path.join(root, 'public', 'cosmetics', 'atlas');
const LOCATOR = /^sprite:([^#]+)#(\d+),(\d+)$/;

function assert(condition, message) {
  if (!condition) throw new Error(message);
}

const [publicText, launcherText] = await Promise.all(catalogPaths.map((file) => readFile(file, 'utf8')));
assert(publicText === launcherText, 'Public and launcher outfit catalogs differ. Run launcher/scripts/sync-cosmetics.cjs.');
const catalog = JSON.parse(publicText);
assert(Array.isArray(catalog.items) && catalog.items.length >= 100, 'Outfit catalog is incomplete');
const sheets = catalog.sprites?.sheets || {};
assert(Object.keys(sheets).length > 0, 'Catalog has no sprite sheet metadata');

for (const [id, sheet] of Object.entries(sheets)) {
  assert(sheet?.file && Number.isInteger(sheet.tile) && Number.isInteger(sheet.width) && Number.isInteger(sheet.height), `Bad sheet metadata for ${id}`);
  assert(sheet.width % sheet.tile === 0 && sheet.height % sheet.tile === 0, `Sheet ${id} is not tile aligned`);
  const file = path.join(atlasDir, sheet.file);
  await access(file);
  const metadata = await sharp(file).metadata();
  assert(metadata.width === sheet.width && metadata.height === sheet.height, `Sheet ${id} dimensions do not match its metadata`);
}

function checkLocator(locator, label) {
  const match = LOCATOR.exec(String(locator || ''));
  assert(match, `${label} has an invalid sprite locator: ${locator}`);
  const sheet = sheets[match[1]];
  assert(sheet, `${label} points at missing sheet ${match[1]}`);
  const x = Number(match[2]);
  const y = Number(match[3]);
  assert(x % sheet.tile === 0 && y % sheet.tile === 0, `${label} is not tile aligned`);
  assert(x >= 0 && y >= 0 && x + sheet.tile <= sheet.width && y + sheet.tile <= sheet.height, `${label} falls outside ${match[1]}`);
}

let locators = 0;
for (const item of catalog.items) {
  assert(/^rw-[0-9a-f]{16}$/.test(item.id), `Unclean outfit id: ${item.id}`);
  checkLocator(item.icon, `${item.id}.icon`);
  checkLocator(item.featured, `${item.id}.featured`);
  locators += 2;
  for (const style of item.styles || []) {
    checkLocator(style.image, `${item.id}.style`);
    locators += 1;
  }
}

const shippedText = publicText.toLowerCase();
for (const token of ['fortnite-api', 'athena', 'commando_c', 'https://']) {
  assert(!shippedText.includes(token), `Catalog still contains third-party token: ${token}`);
}
console.log(`[cosmetics] verified ${catalog.items.length.toLocaleString()} outfits, ${locators.toLocaleString()} sprite locators, ${Object.keys(sheets).length} sheets`);
