# Rewynd standalone Retrac-compatible build engine

CommonJS, Node 18+, **Node built-ins only**. It does not execute, rename, copy, or
bundle any Retrac executable. `launcher/main.cjs`, the preload bridge, and the UI
have not been changed.

## Quick integration

```js
const {
  parseChannelManifest,
  parseBuildManifest,
  fetchBuildManifest,
  installBuild,
  planInstall,
  getCacheStats,
} = require('./engine/retrac-engine.cjs');

const channel = parseChannelManifest(channelV2Bytes);

// Online, SHA-256-checked manifest retrieval with mirror failover:
const { manifest } = await fetchBuildManifest({ reference: channel });
// Or parse a local verified manifest:
// const manifest = parseBuildManifest(localManifestBytes);

const plan = await planInstall({ manifest, outputDir });
console.log(plan.missingChunkBytes, plan.cachedFileObjectBytes);

await installBuild({
  manifest,
  mirrors: channel.mirrors,
  outputDir,
  // Keep this persistent and identical for every era. This is the default.
  // cacheDir: '/same/APFS/volume/Rewynd/chunk-cache',
  materialize: 'auto', // real APFS reflink, with honest copy fallback
  signal: abortController.signal,
  onProgress(event) { /* send event to the UI */ },
});
```

`planInstall`, inspection, URL construction, statistics, and tests do not start a
build download. `installBuild` is the only API that downloads chunks.

## Full season package contract

For the product-level 12.61 and 14.60 installers, use `planFullSeasonPackage` and
`installFullSeasonPackage` (exported here and implemented in `season-package.cjs`).
The contract binds the exact client to its historical live-event/LTM support in the
installed Engine. There is no separate event download. Completion verifies the exact
client executable and support fingerprint before returning registration/marker data;
unified progress includes client download, extraction/materialization and local
content preparation. See [`FULL_SEASON_PACKAGE.md`](FULL_SEASON_PACKAGE.md) for the
API, byte accounting and ROOT main-process handoff.

## Storage model (important for multiple eras)

A single persistent cache contains two kinds of content-addressed objects:

```text
<cacheDir>/chunks/aa/<uncompressed-payload-sha1>.chunk   # raw CDN chunk
<cacheDir>/files/aa/<file-sha1>                          # assembled file
```

* The same `cacheDir` **must** be used for every manifest/era. Objects are shared by
  content SHA-1, not by era, manifest filename, or output directory.
* Raw chunk cache entries and assembled file objects are both verified before use.
  A second manifest can use a chunk object even if its GUID differs, provided the
  uncompressed SHA-1 matches.
* Per-content `.lock` files coordinate simultaneous installers. The second process
  waits and revalidates the cache instead of downloading the same object twice.
  Host-aware owner tokens let a same-host process reclaim a confirmed dead PID
  immediately after interruption. Legacy local tokens remain supported. Lock
  acquisition never deletes live, remote-host, malformed, reused-PID, or otherwise
  uncertain owners; uncertain waits have a finite timeout.
* Existing installed files are SHA-1-verified and skipped. Existing assembled file
  objects avoid both chunk downloads and file reconstruction.
* `.part` files persist across interruption. Completed cache objects are committed
  by rename. A server that ignores `Range` causes a partial download to restart;
  its bytes are never appended to a partial file. Partial file-object assembly and
  streamed output copies resume after cancellation: existing prefixes are hashed,
  only remaining bytes are written, and final file SHA-1 checks still run. Output
  `.part` files are renamed only after verification. Invalid or unsafe partial
  objects fail closed instead of being trusted.
* Objects are **not** evicted automatically. Deleting the cache is allowed but loses
  the no-redownload benefit. Cache accounting is explicit through `getCacheStats`.

`defaultCacheDir()` resolves to:

* macOS: `~/Library/Application Support/Rewynd/chunk-cache`
* Windows: `%LOCALAPPDATA%/Rewynd/chunk-cache` (with a home-directory fallback)
* other platforms: `$XDG_CACHE_HOME/rewynd/chunk-cache` or `~/.cache/rewynd/chunk-cache`

`REWYND_CACHE_DIR` overrides the default. Callers should pass their Electron
`userData`-owned cache path if they prefer application-managed storage.

### Materialization modes

| `materialize` | Behavior | Storage/mutation semantics |
| --- | --- | --- |
| `auto` (default) | `COPYFILE_FICOW_FORCE`, then ordinary copy only if reflink fails | APFS outputs share copy-on-write blocks when possible; result reports whether each file was `reflink` or `copy` |
| `reflink` | Require a true reflink/COW clone; throw if unsupported | Best for mutable game files on APFS; later writes allocate new blocks |
| `copy` | Always copy bytes from the shared file object | Independent files, but full output disk usage |
| `hardlink` | Require a hardlink to the shared file object | No extra blocks, but **not COW**: modifying an output changes that inode in the cache and every other linked era. Opt in only for immutable/read-only workflows. |

Keep `cacheDir` and `outputDir` on the same APFS volume for reflink/hardlink sharing.
Different volumes or unsupported filesystems fall back to `copy` only in `auto` mode.
The result fields `materializedMethods`, `materializedSharedBytes`, and
`materializedCopiedBytes` show what actually happened. Shared bytes are logical
bytes whose initial output allocation is shared; future COW writes can increase disk
usage. `getCacheStats` reports cache logical bytes and filesystem allocated blocks
separately; it does not pretend logical bytes equal physical usage.

A first era can legitimately retain both raw chunks and assembled file objects.
This makes later eras cheap and avoids reconstructing unchanged files. The cache is
not a magic compression format: unique raw chunk bytes plus unique assembled file
bytes still consume disk. On a 512 GB machine, inspect the plan/cache before starting
large operations.

## API

All functions below are exported by `retrac-engine.cjs` unless noted otherwise.
Errors are `ManifestError` for invalid formats/paths and `DownloadError` for
transport/install failures. Cancellation produces an error named `AbortError`.

### Parsing and validation

#### `parseChannelManifest(input)`

`input` is JSON text, a `Buffer`, or an already parsed channel v2 object. It
validates `Game`, `Launcher`, `Mirrors`, `Size`, and `Sha256`.

Returns:

```js
{
  game: {
    manifest, size, sha256,
    downloadSize,       // undefined if absent
    installSize,        // undefined if absent
    frontend            // original metadata or undefined
  },
  launcher: { manifest, size, sha256, downloadSize, installSize, frontend } | null,
  mirrors: [/* normalized, deduplicated HTTP(S) base URLs */]
}
```

#### `parseBuildManifest(input)`

Parses the Epic/Retrac JSON fields and decimal-byte encoding. It validates all
chunk maps, file hashes, chunk references, sizes, and filenames. Returns:

```js
{
  featureLevel,
  chunkFolder,          // Chunks, ChunksV2, ChunksV3, or ChunksV4
  buildVersion, appName, launchExe, launchCommand,
  files: [{
    filename, relativePath, sha1, size,
    parts: [{ guid, offset, size }]
  }],
  chunks: Map<guidUppercase, {
    guid, hashBytes, hashHex, sha1, group, fileSize
  }>,
  downloadSize,
  installSize,
  referencedChunks: Set<guidUppercase>
}
```

The maps and sets are not JSON-serializable without conversion; use the CLI
`inspect` summary or convert them explicitly. Numbers outside the safe integer
range are rejected rather than rounded.

JSON `ChunksV5`/feature level 22+ is rejected because the newer URL scheme needs
additional metadata. Encrypted chunks are also rejected. No unverified payload is
reported as a successful installation.

#### Low-level helpers

* `decodeBlobBytes(value, label, expectedLength?)` -> `Buffer`
* `bytesToBigInt(buffer)` -> `BigInt`
* `numberFromValue(value, label, expectedBytes?)` -> `BigInt`
* `safeNumber(bigint, label)` -> `number`
* `guidKey(value, label?)` -> uppercase GUID
* `normalizeSha(value, label, bytes?)` -> lowercase digest
* `sha256(buffer)` -> lowercase SHA-256
* `normalizeMirror(url)` -> normalized mirror URL; HTTP(S) only
* `normalizeManifestPath(filename, label?)` -> safe slash-separated relative path
* `safeOutputPath(root, relativePath)` -> resolved output path; rejects traversal,
  absolute/drive paths, unsafe Windows components, and symlink path components
* `decodeChunk(buffer, expectedChunk?)` -> `{ guid, payload, sha1, headerSize,
  version, storedAs }`. `payload` is uncompressed and SHA-1-verified. When
  `expectedChunk` is supplied, file size, canonical GUID, rolling hash, and
  manifest SHA-1 are checked too. Epic's binary header stores `FGuid` as four
  little-endian `uint32` values; the decoder converts that representation to the
  canonical GUID used by the manifest and CDN URL.

### URLs and manifest retrieval

#### `buildManifestUrl(referenceOrName, mirror)`

Returns `<mirror>/<manifest-name>`, preserving mirror path/query information.
Manifest names are checked for path traversal.

#### `buildChunkUrl(manifest, chunkOrGuid, mirror)`

Returns:

```text
<mirror>/<Chunks|ChunksV2|ChunksV3|ChunksV4>/<decimal-group-padded-2>/
<rolling-hash-uppercase-hex-16>_<GUID-uppercase>.chunk
```

For the supplied 14.60 manifest, the first URL is:

```text
https://cloud-chunks-v3.retrac-cdn-mirror.com/ChunksV3/23/E792D5C0A77BB256_FA6F4C10437ECCD485CBF4931F3D471F.chunk
```

#### `fetchBuildManifest(options)`

```js
await fetchBuildManifest({
  reference: channel, // or channel.game, or {manifest,size,sha256,...}
  mirrors,            // optional when reference=channel
  signal,
  timeoutMs = 60000,
  retries = 1,            // 0..16 additional attempts per mirror round
  retryDelayMs = 500,
  retryMaxDelayMs = 30000,
  maxManifestBytes,
  fetchImpl,          // optional test/custom fetch
  onProgress,
});
```

Tries every mirror with retries, checks response size and SHA-256, then parses the
build manifest. Failed mirrors are ranked behind healthy mirrors for subsequent
chunks in the same install, so a dead first mirror is not retried 65,591 times.
If channel totals exist, they must match the computed totals.
Returns `{ manifest, bytes, sha256, url, mirror }`. Malformed responses and hash
mismatches fail over; no mirror is trusted merely because HTTP returned 200.

#### `downloadChunk(options)`

```js
await downloadChunk({
  manifest,
  chunk,              // GUID string or parsed chunk object
  mirrors,
  cacheDir,           // defaults to defaultCacheDir()
  signal,
  timeoutMs = 60000,
  retries = 6,            // 0..16 additional attempts per mirror round
  retryDelayMs = 500,
  retryMaxDelayMs = 30000,
  lockWaitMs = 15 * 60 * 1000,
  fetchImpl,
  onProgress,
});
```

Returns at least `{ guid, path, cached, networkBytes }`; resumed completed parts
may also have `resumed: true`. The returned `path` is the shared chunk object.
Per-content locking plus SHA verification prevents duplicate/corrupt cache hits.

### Installation

#### `planInstall(options)`

```js
await planInstall({
  manifest,
  outputDir,
  cacheDir,            // optional shared cache
  verifyExisting = true,
  signal,
});
```

Returns `{ outputDir, cacheDir, pendingFiles, verifiedFiles, neededChunks,
downloadSize, installSize, cachedChunkBytes, missingChunkBytes,
cachedFileObjectBytes, cachedFileObjects }`.

* `neededChunks` is a `Map<uncompressedSha1, chunk>` after file-object reuse.
* `downloadSize` is raw chunk bytes needed before considering raw-cache hits.
* `cachedChunkBytes`/`missingChunkBytes` are planning estimates based on existing
  object paths. Corrupt cache entries are detected during install and can increase
  actual network use.
* `cachedFileObjectBytes` counts assembled objects that avoid chunk work.

#### `installBuild(options)`

```js
await installBuild({
  manifest,
  mirrors,
  outputDir,
  cacheDir,
  materialize = 'auto',
  concurrency = 4,     // integer 1..64
  verifyExisting = true,
  signal,
  timeoutMs = 60000,
  retries = 6,            // 0..16 additional attempts per mirror round
  retryDelayMs = 500,
  retryMaxDelayMs = 30000,
  lockWaitMs,
  fetchImpl,
  onProgress,
});
```

Downloads only content required by uncached file objects, assembles and verifies
file objects, then materializes and SHA-1-verifies each output atomically. Results
include:

```js
{
  outputDir, cacheDir,
  verifiedFiles, assembledFiles,
  totalChunks, totalBytes,
  completedChunks, completedBytes,
  downloadedChunks, cachedChunks, networkBytes,
  fileObjectHits, fileObjectAssembled,
  materializedBytes, materializedSharedBytes, materializedCopiedBytes,
  materializedMethods: { reflink, hardlink, copy },
  cachedChunkBytes, missingChunkBytes,
  cachedFileObjects, cachedFileObjectBytes,
  resumedFileObjects, resumedAssemblyBytes, resumedMaterializationBytes
}
```

### Progress/cancellation

Pass an `AbortSignal` as `signal`. `onProgress` receives:

* Manifest: `manifest-start`, `manifest-complete`, `manifest-error`, `manifest-retry`
* Lock: `object-lock-wait`
* Chunks: `chunk-cached`, `chunk-cache-invalid`, `chunk-start`, `chunk-progress`,
  `chunk-complete`, `chunk-error`, `chunk-retry`, `chunk-settled`
* Files/install: `install-start`, `file-start`, `file-progress`,
  `file-materialize-start`, `file-materialize-progress`, `file-complete`,
  `install-complete`

Install events also carry cumulative `completedChunks`, `completedBytes`,
`networkBytes`, materialization counters, `totalChunks`, and `totalBytes`.
Cumulative network bytes include chunk body bytes received on both failed and
successful attempts exactly once; local resume/cache work adds no network bytes.
`chunk-progress` includes `chunkBytes`, `networkDelta`, and `networkChunkBytes`.
A resumed `file-progress` or `file-materialize-progress` has `resumed: true` and
reports the existing prefix in `completedFileBytes`; later events remain cumulative
for that file. `file-materialize-progress` includes the output `filename` and
`fileBytes` during verified streaming copies. The full-season progress adapter
combines file assembly and materialization without charging resumed cached file
objects or existing partial prefixes twice.
Retry delays use capped exponential backoff (`retryDelayMs * 2^attempt`, bounded by
`retryMaxDelayMs`). HTTP `Retry-After` seconds/date values are honored within that
same cap. `manifest-retry` and `chunk-retry` report the completed attempt, next
attempt and exact delay. `timeoutMs` covers request/body completion, not only
connection establishment. Failed response bytes stay in `.part` files and later
attempts resume with `Range`; verified cache objects are never replaced by a retry.

### Cache accounting, probing, and cleanup

#### `defaultCacheDir()`

Returns the persistent shared default described above.

#### `chunkObjectPath(cacheDir, chunk)` / `fileObjectPath(cacheDir, file)`

Return the canonical object paths. Useful for diagnostics, not for bypassing
validation.

#### `getCacheStats({ cacheDir })`

Returns `{ cacheDir, files, chunkObjects, fileObjects, temporaryFiles, lockFiles,
logicalBytes, allocatedBytes, chunkBytes, fileBytes, temporaryBytes }`.
Filesystem symlinks are never followed during the recursive walk.

#### `cleanupCache({ cacheDir, olderThanMs = 24h, dryRun = false, signal })`

Removes only stale `.part`, `.lock`, and `.tmp` files. Completed content objects are
never deleted. Dry run reports candidates without deleting them. Returns
`{ cacheDir, dryRun, scannedFiles, candidateFiles, removedFiles, logicalBytes,
allocatedBytes }`. Do not run this with `olderThanMs: 0` while installers are
active; a real resumable part file is meant to survive interruption.

#### `cleanupInstallParts({ manifest, outputDir, olderThanMs = 24h, dryRun = false, signal })`

Cleans only stale `<manifest-filename>.part` paths supplied by the manifest.
Returns `{ outputDir, dryRun, scannedFiles, candidateFiles, removedFiles,
logicalBytes }`.

#### `probeMaterialization({ cacheDir, outputDir })`

Creates tiny temporary files and returns `{ reflink, hardlink, copy: true }`.
It tests the actual volumes/filesystem instead of assuming macOS means reflink.
Temporary probe files are removed in `finally`.

## CLI

```sh
node launcher/engine/retrac-cli.cjs test
node launcher/engine/retrac-cli.cjs inspect /tmp/retrac-14.60.manifest
node launcher/engine/retrac-cli.cjs inspect-channel /tmp/retrac-manifest-v2.json
node launcher/engine/retrac-cli.cjs url /tmp/retrac-14.60.manifest \
  FA6F4C10437ECCD485CBF4931F3D471F \
  --mirror https://cloud-chunks-v3.retrac-cdn-mirror.com
```

Explicitly planning/installing:

```sh
# No downloads:
node launcher/engine/retrac-cli.cjs plan MANIFEST OUTPUT --cache SHARED_CACHE

# Required --yes prevents accidentally starting a 60+ GB operation:
node launcher/engine/retrac-cli.cjs download MANIFEST OUTPUT --yes \
  --channel CHANNEL_V2 --cache SHARED_CACHE --materialize auto

node launcher/engine/retrac-cli.cjs stats --cache SHARED_CACHE
node launcher/engine/retrac-cli.cjs cleanup --cache SHARED_CACHE --dry-run
node launcher/engine/retrac-cli.cjs probe OUTPUT --cache SHARED_CACHE
```

## Provenance and licensing constraints

* Inputs supplied for this task: `/tmp/retrac-manifest-v2.json` (1,095 bytes,
  SHA-256 `09bee4eeb88075cb2fb15f87536d29149a6836916e07d3120dd4d6f2ed2383a4`)
  and `/tmp/retrac-14.60.manifest` (22,502,249 bytes, SHA-256
  `5da1cbc3c8f8bcee5f482298e3bc4ed691bdba3ef2187c166600432b4a635b85`).
  The latter matches the channel reference byte-for-byte. They are **not vendored**
  into this module.
* Installed Retrac service binary strings were inspected. They exposed
  `{}/{:02}/{:016X}_{}.chunk`, `ChunksV4`, `ChunksV3`, `ChunksV2`, the channel
  endpoint, and the mirror. No executable was copied or run by this module.
* Public format references consulted included Retrac's public `retracmp/chunker`
  repository, `Fobal/fab-downloader` (GPL-3.0-only format implementation),
  `Zyhloh/Unofficial-EGL-Documentation`, and standard Epic manifest/chunk
  documentation/source. This is an original JavaScript implementation; no upstream
  source file, binary, or license-incompatible dependency is vendored.
* The public Retrac repositories inspected exposed no `LICENSE` file. Public source
  availability is **not** blanket permission to copy/rebrand code. Do not paste
  upstream implementation into these files without checking its license and
  attribution obligations. The Epic/Fortnite content has separate Epic rights and
  CDN/service terms; this module grants no rights to that content.
* The real first manifest and first chunk URL were checked with HTTP `HEAD`
  (22,502,249 and 407,085 bytes respectively). No full chunk set, full manifest set,
  or 62 GB build was downloaded.

The tiny fixture generator uses synthetic files only. Tests exercise local HTTP
servers, including the real Epic little-endian `FGuid` representation, a different
manifest/GUID sharing the same SHA-1, parallel installers, sticky mirror failover,
Range resume, corrupt completed parts, cancellation-aware verification/copying,
and cleanup. The first real 407,085-byte chunk was also fetched independently and
passed full GUID/size/SHA-1 validation; no 62 GB build was downloaded.
