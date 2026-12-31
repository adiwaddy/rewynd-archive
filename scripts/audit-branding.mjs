#!/usr/bin/env node
/**
 * Branding/provenance guard for the public Rewynd product surfaces.
 *
 * The Engine's internal assembly names and Unreal asset paths are allowed to
 * keep engine identifiers; this audit covers what a player reads or downloads
 * from the website, launcher chrome, bundled catalog and docs.
 */
import { readFile, readdir } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const TEXT_EXTENSIONS = new Set(['.html', '.js', '.cjs', '.mjs', '.ts', '.tsx', '.css', '.json', '.webmanifest', '.txt', '.md', '.sh', '.svg']);
const FORBIDDEN = [
  { name: 'Re:Tilted', pattern: /re[:\s-]?tilted/i },
  { name: 'Fortnite', pattern: /fortnite/i },
  { name: 'PongooDev/Core credits', pattern: /pongoodev|corev2|discord\.gg\/coreuni/i },
  { name: 'RebootFN host', pattern: /rebootfn/i },
  { name: 'Yadiel worker host', pattern: /yadielnegron/i },
  { name: 'RewyndHQ suffix', pattern: /rewyndhq/i },
];

const roots = [
  'src',
  'public',
  'dist',
  'launcher/renderer',
  'README.md',
  'DEPLOY.md',
  'SCHOOL_ACCESS.md',
];
const singleFiles = [
  'index.html',
  'launcher/main.cjs',
  'launcher/preload.cjs',
  'launcher/package.json',
];
const skip = [
  /^public\/cosmetics\/atlas\//,
  /^dist\/cosmetics\/atlas\//,
  /^dist\/assets\//,
  /^launcher\/renderer\/cosmetics\/atlas\//,
  /^launcher\/renderer\/cosmetics\.json$/,
  /^public\/cosmetics\/outfits\.json$/,
  /^launcher\/renderer\/assets\//,
  /^public\/icons\//,
];

const files = new Set(singleFiles);
async function walk(rel) {
  let entries;
  try {
    entries = await readdir(path.join(root, rel), { withFileTypes: true });
  } catch {
    return;
  }
  for (const entry of entries) {
    if (entry.name === 'node_modules' || entry.name.startsWith('.')) continue;
    const child = path.posix.join(rel, entry.name);
    if (skip.some((pattern) => pattern.test(child))) continue;
    if (entry.isDirectory()) await walk(child);
    else if (TEXT_EXTENSIONS.has(path.extname(entry.name).toLowerCase())) files.add(child);
  }
}
for (const rel of roots) await walk(rel);

const problems = [];
for (const rel of [...files].sort()) {
  let text;
  try {
    text = await readFile(path.join(root, rel), 'utf8');
  } catch {
    continue;
  }
  for (const { name, pattern } of FORBIDDEN) {
    // A Markdown mention in docs is surface too, so scan every line.
    const lines = text.split(/\r?\n/);
    lines.forEach((line, index) => {
      if (pattern.test(line)) problems.push(`${rel}:${index + 1} contains ${name}: ${line.trim().slice(0, 140)}`);
    });
  }
}

for (const rel of ['public/cosmetics/outfits.json', 'launcher/renderer/cosmetics.json']) {
  let text;
  try {
    text = await readFile(path.join(root, rel), 'utf8');
  } catch {
    continue;
  }
  if (/\bhttps?:\/\//i.test(text)) problems.push(`${rel} still contains a remote image URL`);
  if (/fortnite|retilted|athena_commando|cid_/i.test(text)) problems.push(`${rel} still contains third-party catalog identifiers`);
}

if (problems.length) {
  console.error(`[branding] ${problems.length} provenance issue(s):`);
  for (const problem of problems) console.error(`  - ${problem}`);
  process.exitCode = 1;
} else {
  console.log(`[branding] OK — ${files.size} public text files and 2 catalogs are provenance-clean`);
}
