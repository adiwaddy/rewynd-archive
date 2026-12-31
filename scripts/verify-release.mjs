#!/usr/bin/env node
/**
 * Release QA for Rewynd downloads.
 *
 * Checks that the checksum manifests shipped on the site and beside the
 * launcher artifacts agree, that every local artifact matches its SHA-256, and
 * (with --remote) that the GitHub release assets have the same size and digest.
 *
 * Usage:
 *   node scripts/verify-release.mjs [--remote] [--tag v1.1.0]
 */
import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { createReadStream } from 'node:fs';
import { readFile, stat } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const checkRemote = args.includes('--remote');
const tagIndex = args.indexOf('--tag');
const packageJson = JSON.parse(await readFile(path.join(root, 'package.json'), 'utf8'));
const tag = tagIndex >= 0 && args[tagIndex + 1] ? args[tagIndex + 1] : `v${packageJson.version}`;

const manifests = [
  path.join(root, 'public', 'downloads', 'SHA256SUMS.txt'),
  path.join(root, 'launcher', 'release', 'SHA256SUMS.txt'),
];

// Artifacts live in different output folders: launcher builds are in
// launcher/release, while the engine package zip is built in engine/.
const searchDirs = [
  path.join(root, 'launcher', 'release'),
  path.join(root, 'engine'),
];
const EXPECTED = [
  `Rewynd-${packageJson.version}-arm64.dmg`,
  `Rewynd-${packageJson.version}-x64.dmg`,
  `Rewynd-Setup-${packageJson.version}.exe`,
  `Rewynd-Windows-${packageJson.version}.zip`,
  `Rewynd-Engine-${packageJson.version}.zip`,
];

function parseSums(text) {
  const entries = new Map();
  for (const rawLine of text.split(/\r?\n/)) {
    const line = rawLine.trim();
    if (!line) continue;
    const match = /^([0-9a-f]{64})\s+\*?(.+)$/i.exec(line);
    if (!match) throw new Error(`Malformed checksum line: ${rawLine}`);
    entries.set(match[2].trim(), match[1].toLowerCase());
  }
  return entries;
}

async function sha256(file) {
  const hash = createHash('sha256');
  await new Promise((resolve, reject) => {
    const stream = createReadStream(file);
    stream.on('data', (chunk) => hash.update(chunk));
    stream.on('error', reject);
    stream.on('end', resolve);
  });
  return hash.digest('hex');
}

async function findArtifact(name) {
  for (const dir of searchDirs) {
    const candidate = path.join(dir, name);
    try {
      const info = await stat(candidate);
      if (info.isFile()) return candidate;
    } catch {
      /* try next */
    }
  }
  return null;
}

function fail(message) {
  console.error(`[release] ERROR: ${message}`);
  process.exitCode = 1;
}

const [siteText, releaseText] = await Promise.all(manifests.map((file) => readFile(file, 'utf8')));
if (siteText !== releaseText) fail('public/downloads/SHA256SUMS.txt and launcher/release/SHA256SUMS.txt differ');

const sums = parseSums(siteText);
for (const name of EXPECTED) {
  if (!sums.has(name)) fail(`Missing checksum entry for ${name}`);
}
for (const name of sums.keys()) {
  if (!EXPECTED.includes(name)) fail(`Unexpected checksum entry ${name}`);
}

const local = new Map();
for (const [name, expected] of sums) {
  const file = await findArtifact(name);
  if (!file) {
    fail(`Missing local artifact ${name}`);
    continue;
  }
  const info = await stat(file);
  const digest = await sha256(file);
  local.set(name, { size: info.size, digest });
  if (digest !== expected) fail(`${name} sha256 mismatch: local=${digest} manifest=${expected}`);
  else console.log(`[release] local  ${name.padEnd(32)} ${String(info.size).padStart(11)} bytes ${digest}`);
}

// The Mac setup script is attached to the release and pins the Engine ZIP hash.
const installScriptPath = path.join(root, 'public', 'downloads', 'install-mac.sh');
const installScript = await readFile(installScriptPath, 'utf8');
const bundledInstallScript = await readFile(path.join(root, 'launcher', 'engine', 'install-mac.sh'), 'utf8');
if (bundledInstallScript !== installScript) fail('public and bundled install-mac.sh files differ');
const engineName = `Rewynd-Engine-${packageJson.version}.zip`;
const pinnedSha = /^PACKAGE_SHA="\$\{REWYND_ENGINE_SHA:-([0-9a-f]{64})\}"$/m.exec(installScript)?.[1]?.toLowerCase();
if (!pinnedSha) fail('Could not find PACKAGE_SHA in public/downloads/install-mac.sh');
else if (sums.has(engineName) && pinnedSha !== sums.get(engineName)) {
  fail(`install-mac.sh PACKAGE_SHA differs from ${engineName}: script=${pinnedSha} manifest=${sums.get(engineName)}`);
} else {
  console.log(`[release] script install-mac.sh pins ${engineName} ${pinnedSha}`);
}
const installInfo = await stat(installScriptPath);
const installDigest = await sha256(installScriptPath);

// The Windows one-click setup has an independent immutable pin. Keep it in
// lockstep with the exact archive rather than downloading a changed release.
const launcherMain = await readFile(path.join(root, 'launcher', 'main.cjs'), 'utf8');
const windowsSha = /^const ENGINE_PACKAGE_SHA = '([0-9a-f]{64})';$/m.exec(launcherMain)?.[1]?.toLowerCase();
const windowsBytes = Number(/^const ENGINE_DOWNLOAD_BYTES = (\d+);$/m.exec(launcherMain)?.[1]);
if (!windowsSha) fail('Could not find ENGINE_PACKAGE_SHA in launcher/main.cjs');
else if (sums.has(engineName) && windowsSha !== sums.get(engineName)) {
  fail(`launcher/main.cjs ENGINE_PACKAGE_SHA differs from ${engineName}: main=${windowsSha} manifest=${sums.get(engineName)}`);
} else {
  console.log(`[release] main Windows setup pins ${engineName} ${windowsSha}`);
}
const engineLocal = local.get(engineName);
if (engineLocal && windowsBytes !== engineLocal.size) {
  fail(`launcher/main.cjs ENGINE_DOWNLOAD_BYTES differs from ${engineName}: main=${windowsBytes} archive=${engineLocal.size}`);
}

if (checkRemote) {
  let assets;
  try {
    const raw = execFileSync(
      'gh',
      ['release', 'view', tag, '--repo', 'adiwaddy/rewynd-archive', '--json', 'assets'],
      { encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'] },
    );
    assets = JSON.parse(raw).assets || [];
  } catch (error) {
    fail(`Could not read GitHub release ${tag}: ${error.message}`);
  }
  if (assets) {
    const byName = new Map(assets.map((asset) => [asset.name, asset]));
    for (const [name, expected] of sums) {
      const remote = byName.get(name);
      if (!remote) {
        fail(`Remote release is missing ${name}`);
        continue;
      }
      const remoteDigest = String(remote.digest || '').replace(/^sha256:/, '').toLowerCase();
      const expectedSize = remote.size;
      if (remoteDigest && remoteDigest !== expected) {
        fail(`Remote ${name} digest differs: remote=${remoteDigest} manifest=${expected}`);
      }
      const mine = local.get(name);
      if (mine && expectedSize !== mine.size) {
        fail(`Remote ${name} size differs: remote=${expectedSize} local=${mine.size}`);
      }
      if (!remote.url) fail(`Remote ${name} has no download URL`);
      console.log(`[release] remote ${name.padEnd(32)} ${String(expectedSize).padStart(11)} bytes ${remoteDigest || '(no digest)'}`);
    }
    const remoteSums = byName.get('SHA256SUMS.txt');
    if (!remoteSums) fail('Remote release is missing SHA256SUMS.txt');
    else {
      const digest = createHash('sha256').update(siteText).digest('hex');
      const remoteDigest = String(remoteSums.digest || '').replace(/^sha256:/, '').toLowerCase();
      if (remoteDigest && remoteDigest !== digest) fail('Remote SHA256SUMS.txt differs from local file');
      console.log(`[release] remote SHA256SUMS.txt            ${String(remoteSums.size).padStart(11)} bytes ${digest}`);
    }
    const remoteInstall = byName.get('install-mac.sh');
    if (!remoteInstall) fail('Remote release is missing install-mac.sh');
    else {
      const remoteDigest = String(remoteInstall.digest || '').replace(/^sha256:/, '').toLowerCase();
      if (remoteDigest && remoteDigest !== installDigest) fail('Remote install-mac.sh differs from local file');
      if (remoteInstall.size !== installInfo.size) fail('Remote install-mac.sh size differs from local file');
      console.log(`[release] remote install-mac.sh             ${String(remoteInstall.size).padStart(11)} bytes ${installDigest}`);
    }
  }
}

if (!process.exitCode) {
  console.log(`[release] OK — ${sums.size} artifacts verified${checkRemote ? ` against ${tag}` : ''}`);
}
