'use strict';

const fs = require('node:fs');
const path = require('node:path');
const {
  parseBuildManifest,
  parseChannelManifest,
  buildChunkUrl,
  planInstall,
  installBuild,
  getCacheStats,
  cleanupCache,
  cleanupInstallParts,
  probeMaterialization,
  sha256,
  defaultCacheDir,
} = require('./retrac-engine.cjs');

function usage() {
  return `Rewynd standalone Retrac-compatible engine (no Retrac executable)

Commands:
  test
      Run tiny local HTTP/parser/installer fixtures; no Internet requests.
  inspect <build-manifest.json>
      Validate a build manifest and print file/chunk/byte totals.
  inspect-channel <channel-v2.json>
      Validate Game/Launcher references and mirrors.
  url <build-manifest.json> [guid] --mirror <url>
      Print a chunk URL (first chunk when guid is omitted).
  plan <build-manifest.json> <output-dir> [--cache <dir>]
      Inspect existing output/shared cache. No downloads.
  download <build-manifest.json> <output-dir> --yes [--channel <v2.json>]
           [--mirror <url>] [--cache <dir>] [--concurrency <1..64>]
           [--materialize auto|reflink|copy|hardlink]
      Explicitly download and install. --yes is required because this can be 60+ GB.
      Mirrors come from --channel and/or repeated --mirror options.
  stats [--cache <dir>]
      Show shared-cache object counts, logical bytes, and allocated blocks.
  cleanup [--cache <dir>] [--older-than-hours <n>] [--dry-run]
      Remove only stale .part/.lock/.tmp files, never completed content objects.
  cleanup-install <build-manifest.json> <output-dir> [--older-than-hours <n>] [--dry-run]
      Remove stale manifest-listed output .part files.
  probe <output-dir> [--cache <dir>]
      Test reflink/hardlink support using tiny temporary files.

Storage is shared across manifests/eras. The default cache is platform-specific;
override it with --cache or REWYND_CACHE_DIR. Keep cache and output on one APFS
volume to get copy-on-write materialization. No command downloads a full manifest set.`;
}

function parseArgs(argv) {
  const positional = [];
  const flags = {};
  for (let index = 0; index < argv.length; index += 1) {
    const arg = argv[index];
    if (!arg.startsWith('--')) {
      positional.push(arg);
      continue;
    }
    const key = arg.slice(2);
    if (key === 'yes' || key === 'dry-run') {
      flags[key] = true;
      continue;
    }
    if (index + 1 >= argv.length) throw new Error(`--${key} needs a value`);
    const value = argv[++index];
    if (key === 'mirror') {
      flags.mirror ||= [];
      flags.mirror.push(value);
    } else {
      if (flags[key] !== undefined) throw new Error(`--${key} was supplied more than once`);
      flags[key] = value;
    }
  }
  return { positional, flags };
}

function manifestSummary(manifest) {
  return {
    buildVersion: manifest.buildVersion,
    appName: manifest.appName,
    featureLevel: manifest.featureLevel,
    chunkFolder: manifest.chunkFolder,
    files: manifest.files.length,
    uniqueChunkObjects: new Set([...manifest.chunks.values()].map((chunk) => chunk.sha1)).size,
    manifestChunkEntries: manifest.chunks.size,
    referencedChunkEntries: manifest.referencedChunks.size,
    downloadBytes: manifest.downloadSize,
    installBytes: manifest.installSize,
    launchExe: manifest.launchExe,
  };
}

function planSummary(plan) {
  return {
    outputDir: plan.outputDir,
    cacheDir: plan.cacheDir,
    verifiedFiles: plan.verifiedFiles.length,
    pendingFiles: plan.pendingFiles.length,
    pendingChunkObjects: plan.neededChunks.size,
    downloadBytesNeededBeforeCache: plan.downloadSize,
    cachedChunkBytes: plan.cachedChunkBytes,
    missingChunkBytes: plan.missingChunkBytes,
    installBytesToMaterialize: plan.installSize,
    cachedFileObjects: plan.cachedFileObjects,
    cachedFileObjectBytes: plan.cachedFileObjectBytes,
  };
}

async function main(argv = process.argv.slice(2)) {
  const command = argv[0];
  if (!command || command === 'help' || command === '--help' || command === '-h') {
    console.log(usage());
    return;
  }
  const { positional, flags } = parseArgs(argv.slice(1));
  const cacheDir = flags.cache ? path.resolve(flags.cache) : defaultCacheDir();
  const olderThanMs = flags['older-than-hours'] === undefined
    ? undefined
    : Number(flags['older-than-hours']) * 60 * 60 * 1000;
  if (olderThanMs !== undefined && (!Number.isFinite(olderThanMs) || olderThanMs < 0)) throw new Error('--older-than-hours must be non-negative');

  if (command === 'test') {
    await require('./test-retrac-engine.cjs').run();
    return;
  }
  if (command === 'inspect') {
    const manifest = parseBuildManifest(fs.readFileSync(positional[0]));
    console.log(JSON.stringify(manifestSummary(manifest), null, 2));
    return;
  }
  if (command === 'inspect-channel') {
    const channel = parseChannelManifest(fs.readFileSync(positional[0]));
    console.log(JSON.stringify(channel, null, 2));
    return;
  }
  if (command === 'url') {
    const manifest = parseBuildManifest(fs.readFileSync(positional[0]));
    const guid = positional[1] || manifest.chunks.keys().next().value;
    if (!flags.mirror?.length) throw new Error('url requires --mirror <url>');
    console.log(buildChunkUrl(manifest, guid, flags.mirror[0]));
    return;
  }
  if (command === 'plan') {
    const manifest = parseBuildManifest(fs.readFileSync(positional[0]));
    if (!positional[1]) throw new Error('plan requires an output directory');
    const plan = await planInstall({ manifest, outputDir: positional[1], cacheDir });
    console.log(JSON.stringify(planSummary(plan), null, 2));
    return;
  }
  if (command === 'stats') {
    console.log(JSON.stringify(await getCacheStats({ cacheDir }), null, 2));
    return;
  }
  if (command === 'cleanup') {
    console.log(JSON.stringify(await cleanupCache({ cacheDir, olderThanMs, dryRun: flags['dry-run'] }), null, 2));
    return;
  }
  if (command === 'cleanup-install') {
    const manifest = parseBuildManifest(fs.readFileSync(positional[0]));
    if (!positional[1]) throw new Error('cleanup-install requires an output directory');
    console.log(JSON.stringify(await cleanupInstallParts({
      manifest, outputDir: positional[1], olderThanMs, dryRun: flags['dry-run'],
    }), null, 2));
    return;
  }
  if (command === 'probe') {
    if (!positional[0]) throw new Error('probe requires an output directory');
    console.log(JSON.stringify(await probeMaterialization({ cacheDir, outputDir: positional[0] }), null, 2));
    return;
  }
  if (command === 'download') {
    if (!flags.yes) throw new Error('download requires --yes; inspection and tests never start a 60+ GB download');
    const raw = fs.readFileSync(positional[0]);
    const manifest = parseBuildManifest(raw);
    if (!positional[1]) throw new Error('download requires an output directory');
    const mirrors = [...(flags.mirror || [])];
    if (flags.channel) {
      const channel = parseChannelManifest(fs.readFileSync(flags.channel));
      mirrors.push(...channel.mirrors);
      if (raw.length !== channel.game.size || sha256(raw) !== channel.game.sha256) throw new Error('Local manifest fails the channel Size/SHA-256 reference');
      if (manifest.downloadSize !== channel.game.downloadSize || manifest.installSize !== channel.game.installSize) throw new Error('Local manifest totals fail the channel reference');
    }
    if (!mirrors.length) throw new Error('download requires --channel or at least one --mirror');
    let lastProgress = 0;
    const result = await installBuild({
      manifest,
      mirrors: [...new Set(mirrors)],
      outputDir: positional[1],
      cacheDir,
      concurrency: flags.concurrency === undefined ? 4 : Number(flags.concurrency),
      materialize: flags.materialize || 'auto',
      onProgress(event) {
        if (event.type === 'chunk-complete' || event.type === 'chunk-cached' || event.type === 'file-complete') {
          const now = Date.now();
          if (now - lastProgress > 1000 || event.type === 'file-complete') {
            lastProgress = now;
            const label = event.filename || event.guid;
            process.stderr.write(`[rewynd] ${event.type} ${label || ''}\n`);
          }
        }
      },
    });
    console.log(JSON.stringify(result, null, 2));
    return;
  }
  throw new Error(`Unknown command: ${command}\n\n${usage()}`);
}

if (require.main === module) {
  main().catch((error) => {
    console.error(`[rewynd-engine] ${error.message}`);
    if (error.errors) for (const detail of error.errors) console.error(`  ${detail.message}`);
    process.exitCode = 1;
  });
}

module.exports = { main, usage, manifestSummary, planSummary };
