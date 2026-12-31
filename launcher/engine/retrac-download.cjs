'use strict';

const fs = require('node:fs');
const fsp = fs.promises;
const path = require('node:path');
const os = require('node:os');
const crypto = require('node:crypto');

const {
  ManifestError,
  parseBuildManifest,
  buildManifestUrl,
  buildChunkUrl,
  normalizeMirror,
  safeOutputPath,
  decodeChunk,
  sha256,
} = require('./retrac-manifest.cjs');

class DownloadError extends Error {
  constructor(message, options) {
    super(message, options);
    this.name = 'DownloadError';
    this.code = 'ERR_DOWNLOAD';
  }
}

function defaultCacheDir() {
  if (process.env.REWYND_CACHE_DIR) return path.resolve(process.env.REWYND_CACHE_DIR);
  if (process.platform === 'darwin') return path.join(os.homedir(), 'Library', 'Application Support', 'Rewynd', 'chunk-cache');
  if (process.platform === 'win32') return path.join(process.env.LOCALAPPDATA || path.join(os.homedir(), 'AppData', 'Local'), 'Rewynd', 'chunk-cache');
  return path.join(process.env.XDG_CACHE_HOME || path.join(os.homedir(), '.cache'), 'rewynd', 'chunk-cache');
}

function objectPath(cacheDir, kind, sha1) {
  if (!/^[0-9a-f]{40}$/.test(sha1)) throw new DownloadError('A lowercase SHA-1 content key is required');
  return path.join(path.resolve(cacheDir), kind, sha1.slice(0, 2), `${sha1}${kind === 'chunks' ? '.chunk' : ''}`);
}

function chunkObjectPath(cacheDir, chunk) {
  return objectPath(cacheDir, 'chunks', chunk.sha1);
}

function fileObjectPath(cacheDir, file) {
  return objectPath(cacheDir, 'files', file.sha1);
}

const LOCK_HOST = encodeURIComponent(os.hostname() || 'unknown-host');

function newLockToken() {
  // Legacy: PID:created:nonce. Current: PID:encoded-host:created:nonce.
  return `${process.pid}:${LOCK_HOST}:${Date.now()}:${crypto.randomBytes(12).toString('hex')}`;
}

function parseLockToken(token) {
  if (typeof token !== 'string') return null;
  const fields = token.split(':');
  if (fields.length !== 3 && fields.length !== 4) return null;
  if (!/^\d+$/.test(fields[0])) return null;
  const pid = Number(fields[0]);
  if (!Number.isSafeInteger(pid) || pid < 1) return null;
  const legacy = fields.length === 3;
  const created = Number(fields[legacy ? 1 : 2]);
  if (!Number.isFinite(created) || created < 0) return null;
  return { pid, host: legacy ? null : fields[1], legacy };
}

function processOwnerState(pid) {
  try {
    process.kill(pid, 0);
    return 'live';
  } catch (error) {
    if (error.code === 'ESRCH') return 'dead';
    if (error.code === 'EPERM') return 'live';
    // PID-reuse, permissions, and platform behavior are handled conservatively.
    return 'unknown';
  }
}

async function lockOwnerState(lockPath) {
  const token = await fsp.readFile(lockPath, 'utf8');
  const owner = parseLockToken(token);
  if (!owner) return { state: 'unknown', token, owner: null };
  // A PID is meaningful only on its originating host. Legacy tokens predate the
  // hostname field, but can still use local PID liveness without guessing age.
  if (owner.host !== null && owner.host !== LOCK_HOST) {
    return { state: 'unknown', token, owner };
  }
  return { state: processOwnerState(owner.pid), token, owner };
}

async function recoverDeadLock(lockPath, expected) {
  // Revalidate both owner and token immediately before unlinking. This avoids
  // deleting a replacement lock if another process won an acquire/release race,
  // or if a PID was reused while we were inspecting the old lock.
  const stats = await fsp.lstat(lockPath);
  if (!stats.isFile() || stats.isSymbolicLink()) return false;
  const current = await lockOwnerState(lockPath);
  if (current.state !== 'dead' || current.token !== expected.token) return false;
  await fsp.rm(lockPath, { force: false });
  return true;
}

async function withObjectLock(objectPathValue, options, operation) {
  const lockPath = `${objectPathValue}.lock`;
  await fsp.mkdir(path.dirname(objectPathValue), { recursive: true });
  const token = newLockToken();
  const lockWaitMs = options.lockWaitMs ?? 15 * 60 * 1000;
  if (!Number.isFinite(lockWaitMs) || lockWaitMs < 0) throw new DownloadError('lockWaitMs must be a non-negative duration');
  const deadline = Date.now() + lockWaitMs;
  let handle;
  while (!handle) {
    throwIfAborted(options.signal);
    try {
      handle = await fsp.open(lockPath, 'wx', 0o600);
      try {
        await handle.writeFile(token, 'utf8');
      } catch (writeError) {
        await handle.close().catch(() => {});
        await fsp.rm(lockPath, { force: true });
        throw writeError;
      }
    } catch (error) {
      if (error.code !== 'EEXIST') throw error;
      try {
        const stats = await fsp.lstat(lockPath);
        if (!stats.isFile() || stats.isSymbolicLink()) throw new DownloadError(`Unsafe lock file: ${lockPath}`);
        const owner = await lockOwnerState(lockPath);
        if (owner.state === 'dead' && await recoverDeadLock(lockPath, owner)) continue;
        if (Date.now() >= deadline) {
          const detail = owner.owner?.pid ? ` (owner PID ${owner.owner.pid}, state ${owner.state})` : ` (owner state ${owner.state})`;
          throw new DownloadError(`Timed out waiting for object lock ${lockPath}${detail}`);
        }
        options.onProgress?.({
          type: 'object-lock-wait', path: objectPathValue, lockPath,
          ownerState: owner.state, ownerPid: owner.owner?.pid,
        });
      } catch (statError) {
        if (statError.code === 'ENOENT') continue;
        throw statError;
      }
      await sleep(Math.min(250, Math.max(0, deadline - Date.now())), options.signal);
    }
  }
  // The token avoids deleting a replacement lock if recovery ever races.
  try {
    return await operation();
  } finally {
    try { await handle.close(); } catch { /* already closed */ }
    try {
      if (await fsp.readFile(lockPath, 'utf8') === token) await fsp.rm(lockPath, { force: true });
    } catch (error) {
      if (error.code !== 'ENOENT') throw error;
    }
  }
}

function abortError(reason) {
  if (reason instanceof Error && reason.name === 'AbortError') return reason;
  const error = new Error(reason instanceof Error ? reason.message : reason || 'The operation was cancelled');
  error.name = 'AbortError';
  error.code = 'ERR_ABORTED';
  return error;
}

function throwIfAborted(signal) {
  if (signal?.aborted) throw abortError(signal.reason);
}

function linkedSignal(signal, timeoutMs) {
  const controller = new AbortController();
  let timer;
  let onAbort;
  if (signal) {
    if (signal.aborted) controller.abort(signal.reason);
    else {
      onAbort = () => controller.abort(signal.reason);
      signal.addEventListener('abort', onAbort, { once: true });
    }
  }
  if (timeoutMs > 0 && Number.isFinite(timeoutMs)) {
    timer = setTimeout(() => {
      const error = new Error(`Request timed out after ${timeoutMs} ms`);
      error.name = 'TimeoutError';
      controller.abort(error);
    }, timeoutMs);
  }
  const cleanup = () => {
    if (timer) clearTimeout(timer);
    if (signal && onAbort) signal.removeEventListener('abort', onAbort);
  };
  return { signal: controller.signal, cleanup };
}

async function sleep(ms, signal) {
  throwIfAborted(signal);
  await new Promise((resolve, reject) => {
    let onAbort;
    const timer = setTimeout(() => {
      if (signal) signal.removeEventListener('abort', onAbort);
      resolve();
    }, ms);
    onAbort = () => {
      clearTimeout(timer);
      signal.removeEventListener('abort', onAbort);
      reject(abortError(signal.reason));
    };
    signal?.addEventListener('abort', onAbort, { once: true });
  });
}

function retrySettings(options, defaultRetries) {
  const retries = options.retries ?? defaultRetries;
  if (!Number.isInteger(retries) || retries < 0 || retries > 16) {
    throw new DownloadError('retries must be an integer from 0 to 16');
  }
  const delayMs = options.retryDelayMs ?? 500;
  if (!Number.isFinite(delayMs) || delayMs < 0) throw new DownloadError('retryDelayMs must be a non-negative duration');
  const maxDelayMs = options.retryMaxDelayMs ?? 30_000;
  if (!Number.isFinite(maxDelayMs) || maxDelayMs < 0) throw new DownloadError('retryMaxDelayMs must be a non-negative duration');
  return { retries, delayMs, maxDelayMs };
}

function retryAfterMs(response) {
  const value = response?.headers?.get?.('retry-after');
  if (!value) return 0;
  const trimmed = value.trim();
  let delay;
  if (/^\d+(?:\.\d+)?$/.test(trimmed)) delay = Number(trimmed) * 1000;
  else {
    const date = Date.parse(trimmed);
    delay = Number.isFinite(date) ? date - Date.now() : 0;
  }
  return Number.isFinite(delay) && delay > 0 ? delay : 0;
}

function nextRetryDelay(retry, attempt, retryAfter = 0) {
  const exponential = retry.delayMs * (2 ** Math.min(attempt, 30));
  return Math.min(retry.maxDelayMs, Math.max(exponential, retryAfter));
}

function retryEvent(type, attempt, delayMs) {
  return { type, attempt: attempt + 1, nextAttempt: attempt + 2, delayMs };
}

function rankedMirrors(mirrors, mirrorState) {
  const normalized = mirrors.map((mirror) => normalizeMirror(mirror));
  const originalOrder = new Map(normalized.map((mirror, index) => [mirror, index]));
  return normalized.sort((a, b) => {
    const failures = (mirrorState.failures.get(a) || 0) - (mirrorState.failures.get(b) || 0);
    return failures || originalOrder.get(a) - originalOrder.get(b);
  });
}

function recordMirrorSuccess(mirror, mirrorState) {
  const failures = mirrorState.failures.get(mirror) || 0;
  mirrorState.failures.set(mirror, Math.max(0, failures - 1));
}

function recordMirrorFailure(mirror, mirrorState) {
  mirrorState.failures.set(mirror, (mirrorState.failures.get(mirror) || 0) + 1);
}

async function readBody(response, { signal, maxBytes = Infinity, expectedSize } = {}) {
  const chunks = [];
  let length = 0;
  if (!response.body) return Buffer.alloc(0);
  for await (const piece of response.body) {
    throwIfAborted(signal);
    const buffer = Buffer.isBuffer(piece) ? piece : Buffer.from(piece);
    length += buffer.length;
    if (length > maxBytes) throw new DownloadError(`Response exceeds ${maxBytes} bytes`);
    if (expectedSize !== undefined && length > expectedSize) {
      throw new DownloadError(`Response exceeds expected size ${expectedSize}`);
    }
    chunks.push(buffer);
  }
  return Buffer.concat(chunks, length);
}

async function request(url, options) {
  const fetchImpl = options.fetchImpl || globalThis.fetch;
  if (typeof fetchImpl !== 'function') throw new DownloadError('Node 18+ global fetch (or options.fetchImpl) is required');
  const linked = linkedSignal(options.signal, options.timeoutMs ?? 60000);
  try {
    throwIfAborted(linked.signal);
    return {
      response: await fetchImpl(url, {
        method: options.method || 'GET',
        headers: options.headers || {},
        signal: linked.signal,
        redirect: 'follow',
      }),
      signal: linked.signal,
      cleanup: linked.cleanup,
    };
  } catch (error) {
    linked.cleanup();
    throw error;
  }
}

async function fetchBuildManifest(options) {
  const reference = options.reference?.game || options.reference;
  if (!reference?.manifest || reference.size === undefined || !reference.sha256) {
    throw new DownloadError('fetchBuildManifest requires a parsed channel reference (or channel.game)');
  }
  const mirrors = options.mirrors || options.reference?.mirrors;
  if (!Array.isArray(mirrors) || mirrors.length === 0) throw new DownloadError('At least one mirror is required');
  const retry = retrySettings(options, 1);
  const errors = [];
  for (let attempt = 0; attempt <= retry.retries; attempt += 1) {
    let retryAfter = 0;
    for (const mirrorValue of mirrors) {
      const mirror = normalizeMirror(mirrorValue);
      const url = buildManifestUrl(reference, mirror);
      let cleanup;
      let response;
      try {
        throwIfAborted(options.signal);
        options.onProgress?.({ type: 'manifest-start', url, mirror, attempt: attempt + 1 });
        const requested = await request(url, { ...options, timeoutMs: options.timeoutMs ?? 60000 });
        cleanup = requested.cleanup;
        response = requested.response;
        if (!response.ok) {
          try { await response.body?.cancel(); } catch { /* discard the error response */ }
          const error = new DownloadError(`HTTP ${response.status} ${response.statusText || ''}`.trim());
          error.retryAfterMs = retryAfterMs(response);
          throw error;
        }
        const body = await readBody(response, {
          signal: requested.signal,
          maxBytes: options.maxManifestBytes ?? Math.max(reference.size, 256 * 1024 * 1024),
          expectedSize: reference.size,
        });
        if (body.length !== reference.size) throw new DownloadError(`Manifest size ${body.length} does not match ${reference.size}`);
        const digest = sha256(body);
        if (digest !== reference.sha256) throw new DownloadError(`Manifest SHA-256 mismatch (${digest})`);
        const manifest = parseBuildManifest(body);
        if (reference.downloadSize !== undefined && manifest.downloadSize !== reference.downloadSize) {
          throw new DownloadError(`Manifest download total ${manifest.downloadSize} does not match channel ${reference.downloadSize}`);
        }
        if (reference.installSize !== undefined && manifest.installSize !== reference.installSize) {
          throw new DownloadError(`Manifest install total ${manifest.installSize} does not match channel ${reference.installSize}`);
        }
        options.onProgress?.({ type: 'manifest-complete', url, mirror, bytes: body.length, sha256: digest });
        return { manifest, bytes: body, sha256: digest, url, mirror };
      } catch (error) {
        try { if (response?.body) await response.body.cancel(); } catch { /* body already consumed or locked */ }
        if (options.signal?.aborted) throwIfAborted(options.signal);
        retryAfter = Math.max(retryAfter, error.retryAfterMs || 0);
        errors.push(new Error(`${url}: ${error.message}`, { cause: error }));
        options.onProgress?.({ type: 'manifest-error', url, mirror, error });
      } finally {
        cleanup?.();
      }
    }
    if (attempt < retry.retries) {
      const delayMs = nextRetryDelay(retry, attempt, retryAfter);
      options.onProgress?.(retryEvent('manifest-retry', attempt, delayMs));
      await sleep(delayMs, options.signal);
    }
  }
  throw new DownloadError(`No mirror supplied a valid build manifest: ${errors.map((error) => error.message).join('; ')}`, {
    cause: new AggregateError(errors),
    errors,
  });
}

async function fileExists(filePath) {
  try {
    await fsp.access(filePath, fs.constants.F_OK);
    return true;
  } catch {
    return false;
  }
}

async function validateCachedChunk(cachePath, chunk) {
  try {
    const buffer = await fsp.readFile(cachePath);
    const decoded = decodeChunk(buffer);
    if (decoded.sha1 !== chunk.sha1) throw new ManifestError(`Cached chunk ${chunk.sha1} has the wrong content SHA-1`);
    return true;
  } catch (error) {
    if (error.code === 'ENOENT') return false;
    error.badChunk = true;
    throw error;
  }
}

async function commitPart(partPath, cachePath, chunk) {
  try {
    const buffer = await fsp.readFile(partPath);
    decodeChunk(buffer, chunk);
    await fsp.rename(partPath, cachePath);
    return buffer;
  } catch (error) {
    error.badChunk = true;
    throw error;
  }
}

async function writeAll(handle, buffer, position) {
  let written = 0;
  while (written < buffer.length) {
    const result = await handle.write(buffer, written, buffer.length - written, position + written);
    if (!result.bytesWritten) throw new DownloadError('Could not write downloaded bytes');
    written += result.bytesWritten;
  }
  return written;
}

async function downloadChunkUnlocked(options) {
  const { manifest, mirrors } = options;
  const chunk = typeof options.chunk === 'string' ? manifest.chunks.get(options.chunk) : options.chunk;
  if (!manifest?.chunks || !chunk) throw new DownloadError('A parsed manifest and valid chunk are required');
  if (!Array.isArray(mirrors) || mirrors.length === 0) throw new DownloadError('At least one mirror is required');
  if (!options.cacheDir) throw new DownloadError('cacheDir is required');
  const retry = retrySettings(options, 6);
  const mirrorState = options.mirrorState || { failures: new Map() };
  await fsp.mkdir(path.dirname(chunkObjectPath(options.cacheDir, chunk)), { recursive: true });
  const cachePath = chunkObjectPath(options.cacheDir, chunk);
  const partPath = `${cachePath}.part`;

  try {
    if (await validateCachedChunk(cachePath, chunk)) {
      options.onProgress?.({ type: 'chunk-cached', guid: chunk.guid, bytes: chunk.fileSize });
      return { guid: chunk.guid, path: cachePath, cached: true, networkBytes: 0 };
    }
  } catch (error) {
    if (options.signal?.aborted) throwIfAborted(options.signal);
    await fsp.rm(cachePath, { force: true });
    options.onProgress?.({ type: 'chunk-cache-invalid', guid: chunk.guid, error });
  }

  const errors = [];
  let totalNetworkBytes = 0;
  for (let attempt = 0; attempt <= retry.retries; attempt += 1) {
    let retryAfter = 0;
    for (const mirror of rankedMirrors(mirrors, mirrorState)) {
      const url = buildChunkUrl(manifest, chunk, mirror);
      let handle;
      let cleanup;
      let response;
      try {
        throwIfAborted(options.signal);
        let partSize = 0;
        try {
          const partStat = await fsp.lstat(partPath);
          if (!partStat.isFile() || partStat.isSymbolicLink()) throw new DownloadError('Unsafe .part file: expected a regular file, not a symlink');
          partSize = partStat.size;
          if (!Number.isSafeInteger(partSize) || partSize < 0) throw new DownloadError('Invalid .part file size');
        } catch (error) {
          if (error.code !== 'ENOENT') throw error;
        }
        if (partSize === chunk.fileSize) {
          let committed;
          try {
            committed = await commitPart(partPath, cachePath, chunk);
          } catch (error) {
            if (!error.badChunk) throw error;
            // A completed part can outlive a process crash or disk error. Remove
            // invalid data and retry this mirror immediately instead of failing
            // the entire resume before issuing a request.
            await fsp.rm(partPath, { force: true });
            partSize = 0;
            options.onProgress?.({ type: 'chunk-part-invalid', guid: chunk.guid, error });
          }
          if (committed) {
            recordMirrorSuccess(mirror, mirrorState);
            options.onProgress?.({ type: 'chunk-complete', guid: chunk.guid, bytes: chunk.fileSize, chunkNetworkBytes: 0, resumed: true, mirror });
            return { guid: chunk.guid, path: cachePath, cached: false, resumed: true, networkBytes: 0, bytes: committed.length };
          }
        }
        if (partSize > chunk.fileSize) {
          await fsp.rm(partPath, { force: true });
          partSize = 0;
        }

        const headers = partSize > 0 ? { Range: `bytes=${partSize}-` } : {};
        options.onProgress?.({ type: 'chunk-start', guid: chunk.guid, url, mirror, attempt: attempt + 1, resumedBytes: partSize });
        const requested = await request(url, { ...options, headers, timeoutMs: options.timeoutMs ?? 60000 });
        cleanup = requested.cleanup;
        response = requested.response;
        if (response.status === 416 && partSize > 0) {
          await response.body?.cancel();
          await fsp.rm(partPath, { force: true });
          throw new DownloadError('HTTP 416: discarding unusable .part file');
        }
        if (!response.ok) {
          await response.body?.cancel();
          const error = new DownloadError(`HTTP ${response.status} ${response.statusText || ''}`.trim());
          error.retryAfterMs = retryAfterMs(response);
          throw error;
        }

        let start = 0;
        if (response.status === 206) {
          const contentRange = response.headers.get('content-range');
          const match = /^bytes (\d+)-(\d+)\/(\d+|\*)$/i.exec(contentRange || '');
          if (!match) throw new DownloadError('HTTP 206 is missing a valid Content-Range header');
          start = Number(match[1]);
          const end = Number(match[2]);
          const total = match[3] === '*' ? null : Number(match[3]);
          if (!Number.isSafeInteger(start) || !Number.isSafeInteger(end) || end < start || start !== partSize) {
            throw new DownloadError(`Content-Range start does not match .part size ${partSize}`);
          }
          if (total !== null && total !== chunk.fileSize) throw new DownloadError(`Content-Range total ${total} does not match ${chunk.fileSize}`);
        } else if (response.status === 200) {
          // A mirror that ignores Range must never cause a partial file to be appended.
          start = 0;
          if (partSize > 0) {
            await fsp.truncate(partPath, 0);
            partSize = 0;
          }
        } else {
          throw new DownloadError(`Unexpected HTTP status ${response.status}`);
        }
        if (!response.body) throw new DownloadError('Response has no body');
        handle = await fsp.open(partPath, partSize > 0 ? 'r+' : 'w');
        let bytes = partSize;
        let networkBytes = 0;
        for await (const piece of response.body) {
          throwIfAborted(requested.signal);
          const buffer = Buffer.isBuffer(piece) ? piece : Buffer.from(piece);
          if (bytes + buffer.length > chunk.fileSize) throw new DownloadError(`Chunk ${chunk.guid} exceeds manifest size ${chunk.fileSize}`);
          await writeAll(handle, buffer, bytes);
          bytes += buffer.length;
          networkBytes += buffer.length;
          totalNetworkBytes += buffer.length;
          options.onProgress?.({
            type: 'chunk-progress', guid: chunk.guid, chunkBytes: bytes, networkDelta: buffer.length,
            networkChunkBytes: networkBytes, mirror, url,
          });
        }
        if (bytes !== chunk.fileSize) throw new DownloadError(`Chunk ${chunk.guid} ended at ${bytes} bytes; expected ${chunk.fileSize}`);
        await handle.close();
        handle = null;
        await commitPart(partPath, cachePath, chunk);
        recordMirrorSuccess(mirror, mirrorState);
        options.onProgress?.({ type: 'chunk-complete', guid: chunk.guid, bytes, chunkNetworkBytes: networkBytes, mirror, url });
        return { guid: chunk.guid, path: cachePath, cached: false, networkBytes: totalNetworkBytes };
      } catch (error) {
        try { if (response?.body) await response.body.cancel(); } catch { /* body already consumed or locked */ }
        if (handle) {
          try { await handle.close(); } catch { /* preserve the original error */ }
        }
        if (options.signal?.aborted) throwIfAborted(options.signal);
        retryAfter = Math.max(retryAfter, error.retryAfterMs || 0);
        recordMirrorFailure(mirror, mirrorState);
        if (error.badChunk) await fsp.rm(partPath, { force: true });
        errors.push(new Error(`${url}: ${error.message}`, { cause: error }));
        options.onProgress?.({ type: 'chunk-error', guid: chunk.guid, url, mirror, error });
      } finally {
        cleanup?.();
      }
    }
    if (attempt < retry.retries) {
      const delayMs = nextRetryDelay(retry, attempt, retryAfter);
      options.onProgress?.({ ...retryEvent('chunk-retry', attempt, delayMs), guid: chunk.guid });
      await sleep(delayMs, options.signal);
    }
  }
  throw new DownloadError(`Chunk ${chunk.guid} failed on every mirror: ${errors.map((error) => error.message).join('; ')}`, {
    cause: new AggregateError(errors),
    errors,
  });
}

async function downloadChunk(options) {
  const chunk = typeof options.chunk === 'string' ? options.manifest?.chunks.get(options.chunk) : options.chunk;
  if (!options.manifest?.chunks || !chunk) throw new DownloadError('A parsed manifest and valid chunk are required');
  const cacheDir = options.cacheDir || defaultCacheDir();
  const object = chunkObjectPath(cacheDir, chunk);
  const mirrorState = options.mirrorState || { failures: new Map() };
  return withObjectLock(object, options, () => downloadChunkUnlocked({ ...options, cacheDir, chunk, mirrorState }));
}

async function verifyFile(filePath, expected, options = {}) {
  try {
    throwIfAborted(options.signal);
    const stats = await fsp.lstat(filePath);
    if (!stats.isFile() || stats.isSymbolicLink() || stats.size !== expected.size) return false;
    const hash = crypto.createHash('sha1');
    const stream = fs.createReadStream(filePath);
    for await (const buffer of stream) {
      throwIfAborted(options.signal);
      hash.update(buffer);
    }
    throwIfAborted(options.signal);
    return hash.digest('hex') === expected.sha1;
  } catch (error) {
    if (error.code === 'ENOENT') return false;
    throw error;
  }
}

async function fileObjectResumeBytes(fileObject, expected, options = {}) {
  if (options.verifyExisting === false) return 0;
  throwIfAborted(options.signal);
  try {
    const stats = await fsp.lstat(`${fileObject}.part`);
    if (!stats.isFile() || stats.isSymbolicLink()) {
      throw new DownloadError('Unsafe file object .part: expected a regular file, not a symlink');
    }
    if (!Number.isSafeInteger(stats.size) || stats.size < 0 || stats.size > expected.size) {
      throw new DownloadError(`Partial file object for ${expected.relativePath} has an invalid size`);
    }
    return stats.size;
  } catch (error) {
    if (error.code === 'ENOENT') return 0;
    throw error;
  }
}

async function outputPartResumeBytes(outputPart, expected, options = {}) {
  if (options.verifyExisting === false) return 0;
  throwIfAborted(options.signal);
  try {
    const stats = await fsp.lstat(outputPart);
    if (!stats.isFile() || stats.isSymbolicLink()) {
      throw new DownloadError('Unsafe output .part: expected a regular file, not a symlink');
    }
    if (!Number.isSafeInteger(stats.size) || stats.size < 0 || stats.size > expected.size) {
      throw new DownloadError(`Partial output for ${expected.relativePath} has an invalid size`);
    }
    return stats.size;
  } catch (error) {
    if (error.code === 'ENOENT') return 0;
    throw error;
  }
}

async function planInstall(options) {
  const { manifest } = options;
  if (!manifest?.files || !manifest?.chunks) throw new DownloadError('A parsed build manifest is required');
  if (!options.outputDir) throw new DownloadError('outputDir is required');
  const outputDir = path.resolve(options.outputDir);
  const cacheDir = path.resolve(options.cacheDir || defaultCacheDir());
  await fsp.mkdir(outputDir, { recursive: true });
  const pendingFiles = [];
  const verifiedFiles = [];
  for (const file of manifest.files) {
    throwIfAborted(options.signal);
    const outputPath = safeOutputPath(outputDir, file.relativePath);
    // safeOutputPath also rejects an existing symlink at the destination.
    const outputPart = safeOutputPath(outputDir, `${file.relativePath}.part`);
    const fileObject = fileObjectPath(cacheDir, file);
    const verified = options.verifyExisting === false ? false : await verifyFile(outputPath, file, options);
    if (verified) verifiedFiles.push(file);
    else {
      const fileObjectCached = options.verifyExisting === false ? false : await verifyFile(fileObject, file, options);
      pendingFiles.push({ file, outputPath, outputPart, fileObject, fileObjectCached });
    }
  }
  let outputPartBytes = 0;
  for (const entry of pendingFiles) {
    const resumableCopy = (options.materialize || 'auto') === 'auto' || options.materialize === 'copy';
    entry.outputResumeBytes = resumableCopy
      ? await outputPartResumeBytes(entry.outputPart, entry.file, options)
      : 0;
    outputPartBytes += entry.outputResumeBytes;
  }
  const neededChunks = new Map();
  const resumedObjects = new Set();
  let fileObjectPartBytes = 0;
  for (const entry of pendingFiles) {
    if (entry.fileObjectCached) continue;
    entry.resumeBytes = await fileObjectResumeBytes(entry.fileObject, entry.file, options);
    if (entry.resumeBytes > 0 && !resumedObjects.has(entry.file.sha1)) {
      resumedObjects.add(entry.file.sha1);
      fileObjectPartBytes += entry.resumeBytes;
    }
    let partStart = 0;
    for (const part of entry.file.parts) {
      const chunk = manifest.chunks.get(part.guid);
      if (partStart + part.size > entry.resumeBytes && !neededChunks.has(chunk.sha1)) {
        neededChunks.set(chunk.sha1, chunk);
      }
      partStart += part.size;
    }
  }
  let downloadSize = 0;
  let cachedChunkBytes = 0;
  let missingChunkBytes = 0;
  for (const chunk of neededChunks.values()) {
    downloadSize += chunk.fileSize;
    try {
      const stats = await fsp.stat(chunkObjectPath(cacheDir, chunk));
      if (stats.isFile()) cachedChunkBytes += chunk.fileSize;
      else missingChunkBytes += chunk.fileSize;
    } catch (error) {
      if (error.code !== 'ENOENT') throw error;
      missingChunkBytes += chunk.fileSize;
    }
  }
  let installSize = 0;
  let cachedFileObjectBytes = 0;
  for (const entry of pendingFiles) {
    installSize += entry.file.size;
    if (entry.fileObjectCached) cachedFileObjectBytes += entry.file.size;
  }
  return {
    outputDir, cacheDir, pendingFiles, verifiedFiles, neededChunks, downloadSize, installSize,
    cachedChunkBytes, missingChunkBytes, cachedFileObjectBytes, fileObjectPartBytes, outputPartBytes,
    cachedFileObjects: pendingFiles.filter((entry) => entry.fileObjectCached).length,
    resumedFileObjects: resumedObjects.size,
  };
}

async function ensureFileObject(entry, manifest, cacheDir, options) {
  const { file, fileObject } = entry;
  return withObjectLock(fileObject, options, async () => {
    if (await verifyFile(fileObject, file, options)) return { assembled: false };
    await fsp.rm(fileObject, { force: true });
    const fileObjectPart = `${fileObject}.part`;
    let handle;
    const hash = crypto.createHash('sha1');
    let resumeBytes = 0;
    let completed = 0;
    let lastChunkSha = null;
    let lastPayload = null;
    try {
      resumeBytes = await fileObjectResumeBytes(fileObject, file, options);
      completed = resumeBytes;
      handle = await fsp.open(fileObjectPart, resumeBytes > 0 ? 'r+' : 'w');
      const readBuffer = Buffer.allocUnsafe(Math.min(1024 * 1024, Math.max(1, resumeBytes)));
      let position = 0;
      while (position < resumeBytes) {
        throwIfAborted(options.signal);
        const buffer = readBuffer.subarray(0, Math.min(readBuffer.length, resumeBytes - position));
        const { bytesRead } = await handle.read(buffer, 0, buffer.length, position);
        if (!bytesRead) throw new DownloadError('Partial file object changed while it was being verified');
        hash.update(buffer.subarray(0, bytesRead));
        position += bytesRead;
      }
      if (resumeBytes > 0) {
        options.onProgress?.({
          type: 'file-progress', filename: file.relativePath, fileBytes: file.size,
          completedFileBytes: completed, resumed: true,
        });
      }
      let partStart = 0;
      for (const part of file.parts) {
        throwIfAborted(options.signal);
        const partEnd = partStart + part.size;
        if (partEnd <= resumeBytes) {
          partStart = partEnd;
          continue;
        }
        const chunk = manifest.chunks.get(part.guid);
        if (chunk.sha1 !== lastChunkSha) {
          const buffer = await fsp.readFile(chunkObjectPath(cacheDir, chunk));
          const decoded = decodeChunk(buffer);
          if (decoded.sha1 !== chunk.sha1) throw new ManifestError(`Cached chunk ${chunk.sha1} failed content SHA-1 verification`);
          lastPayload = decoded.payload;
          lastChunkSha = chunk.sha1;
        }
        if (part.offset + part.size > lastPayload.length) {
          throw new ManifestError(`Chunk part ${part.guid}:${part.offset}+${part.size} exceeds decoded data ${lastPayload.length} for ${file.relativePath}`);
        }
        const sourceOffset = Math.max(0, resumeBytes - partStart);
        const data = lastPayload.subarray(part.offset + sourceOffset, part.offset + part.size);
        await writeAll(handle, data, completed);
        hash.update(data);
        completed += data.length;
        partStart = partEnd;
        options.onProgress?.({ type: 'file-progress', filename: file.relativePath, fileBytes: file.size, completedFileBytes: completed });
      }
      if (completed !== file.size || hash.digest('hex') !== file.sha1) {
        throw new DownloadError(`File ${file.relativePath} failed its SHA-1 check`);
      }
      await handle.sync();
      await handle.close();
      handle = null;
      await fsp.rename(fileObjectPart, fileObject);
      return { assembled: true, resumedBytes: resumeBytes };
    } catch (error) {
      if (handle) {
        try { await handle.close(); } catch { /* preserve original error */ }
      }
      // A partial assembly is useful only after cancellation or a process crash.
      // Validation/disk errors remove it so the next attempt cannot resume bad data.
      if (error.name !== 'AbortError') await fsp.rm(fileObjectPart, { force: true });
      throw error;
    }
  });
}

async function copyFileVerified(source, destination, expected, options) {
  let sourceHandle;
  let destinationHandle;
  let resumeBytes = 0;
  try {
    sourceHandle = await fsp.open(source, 'r');
    resumeBytes = await outputPartResumeBytes(destination, expected, options);
    destinationHandle = await fsp.open(destination, resumeBytes > 0 ? 'r+' : 'w');
    const hash = crypto.createHash('sha1');
    const buffer = Buffer.allocUnsafe(Math.min(1024 * 1024, Math.max(1, expected.size)));
    let position = 0;
    while (position < resumeBytes) {
      throwIfAborted(options.signal);
      const readBuffer = buffer.subarray(0, Math.min(buffer.length, resumeBytes - position));
      const { bytesRead } = await destinationHandle.read(readBuffer, 0, readBuffer.length, position);
      if (!bytesRead) throw new DownloadError('Partial output changed while it was being verified');
      hash.update(readBuffer.subarray(0, bytesRead));
      position += bytesRead;
    }
    if (resumeBytes > 0) {
      options.onProgress?.({
        type: 'file-materialize-progress', filename: expected.relativePath,
        fileBytes: expected.size, completedFileBytes: resumeBytes, resumed: true,
      });
    }
    while (position < expected.size) {
      throwIfAborted(options.signal);
      const readBuffer = buffer.subarray(0, Math.min(buffer.length, expected.size - position));
      const { bytesRead } = await sourceHandle.read(readBuffer, 0, readBuffer.length, position);
      if (!bytesRead) throw new DownloadError('Cached file changed while it was being copied');
      await writeAll(destinationHandle, readBuffer.subarray(0, bytesRead), position);
      hash.update(readBuffer.subarray(0, bytesRead));
      position += bytesRead;
      options.onProgress?.({
        type: 'file-materialize-progress', filename: expected.relativePath,
        fileBytes: expected.size, completedFileBytes: position,
      });
    }
    throwIfAborted(options.signal);
    if (hash.digest('hex') !== expected.sha1) throw new DownloadError('Materialized file failed SHA-1 verification');
    await destinationHandle.sync();
    await destinationHandle.close();
    destinationHandle = null;
    await sourceHandle.close();
    sourceHandle = null;
    return resumeBytes;
  } finally {
    if (destinationHandle) await destinationHandle.close().catch(() => {});
    if (sourceHandle) await sourceHandle.close().catch(() => {});
  }
}

async function materializeFile(entry, mode, options) {
  const { file, outputPath, outputPart, fileObject } = entry;
  options.onProgress?.({ type: 'file-materialize-start', filename: file.relativePath, fileBytes: file.size });
  throwIfAborted(options.signal);
  await fsp.mkdir(path.dirname(outputPath), { recursive: true });
  safeOutputPath(options.outputDir, file.relativePath);
  safeOutputPath(options.outputDir, `${file.relativePath}.part`);
  const outputResumeBytes = mode === 'copy' || mode === 'auto'
    ? await outputPartResumeBytes(outputPart, file, options)
    : 0;
  if (mode === 'hardlink' || mode === 'reflink') await fsp.rm(outputPart, { force: true });
  let method;
  let verified = false;
  let copyResumedBytes = 0;
  if (mode === 'hardlink') {
    await fsp.link(fileObject, outputPart);
    method = 'hardlink';
  } else if (mode === 'copy') {
    copyResumedBytes = await copyFileVerified(fileObject, outputPart, file, options);
    method = 'copy';
    verified = true;
  } else if (mode === 'reflink') {
    await fsp.copyFile(fileObject, outputPart, fs.constants.COPYFILE_FICOW_FORCE);
    method = 'reflink';
  } else if (outputResumeBytes > 0) {
    copyResumedBytes = await copyFileVerified(fileObject, outputPart, file, options);
    method = 'copy';
    verified = true;
  } else {
    try {
      await fsp.copyFile(fileObject, outputPart, fs.constants.COPYFILE_FICOW_FORCE);
      method = 'reflink';
    } catch {
      copyResumedBytes = await copyFileVerified(fileObject, outputPart, file, options);
      method = 'copy';
      verified = true;
    }
  }
  throwIfAborted(options.signal);
  if (!verified && !await verifyFile(outputPart, file, options)) throw new DownloadError(`Materialized file ${file.relativePath} failed SHA-1 verification`);
  throwIfAborted(options.signal);
  await fsp.rm(outputPath, { force: true });
  await fsp.rename(outputPart, outputPath);
  const logicalBytes = method === 'copy' ? file.size - copyResumedBytes : file.size;
  return { method, logicalBytes, allocatedOutputBytes: method === 'copy' ? logicalBytes : 0, resumedBytes: copyResumedBytes };
}

async function installBuild(options) {
  const { manifest, mirrors } = options;
  if (!Array.isArray(mirrors) || mirrors.length === 0) throw new DownloadError('At least one mirror is required');
  const plan = await planInstall(options);
  const cacheDir = plan.cacheDir;
  await fsp.mkdir(cacheDir, { recursive: true });
  const queue = [...plan.neededChunks.values()];
  const totalChunks = queue.length;
  const totalBytes = plan.downloadSize;
  const materialize = options.materialize || 'auto';
  if (!['auto', 'reflink', 'copy', 'hardlink'].includes(materialize)) {
    throw new DownloadError('materialize must be auto, reflink, copy, or hardlink');
  }
  const mirrorState = options.mirrorState || { failures: new Map() };
  const state = {
    completedChunks: 0,
    completedBytes: 0,
    downloadedChunks: 0,
    cachedChunks: 0,
    networkBytes: 0,
    fileObjectHits: 0,
    fileObjectAssembled: 0,
    materializedBytes: 0,
    materializedSharedBytes: 0,
    materializedCopiedBytes: 0,
    materializedMethods: { reflink: 0, hardlink: 0, copy: 0 },
  };
  const emit = (event) => {
    if (event.type === 'chunk-progress') state.networkBytes += event.networkDelta || 0;
    options.onProgress?.({ ...event, ...state, totalChunks, totalBytes });
  };
  emit({ type: 'install-start', files: plan.pendingFiles.length, skippedFiles: plan.verifiedFiles.length });

  let nextIndex = 0;
  let failure;
  const controller = new AbortController();
  const signal = options.signal;
  let onExternalAbort;
  if (signal) {
    onExternalAbort = () => controller.abort(signal.reason);
    if (signal.aborted) controller.abort(signal.reason);
    else signal.addEventListener('abort', onExternalAbort, { once: true });
  }

  const worker = async () => {
    while (true) {
      if (failure) return;
      throwIfAborted(controller.signal);
      const index = nextIndex++;
      if (index >= queue.length) return;
      const chunk = queue[index];
      try {
        const result = await downloadChunk({
          ...options,
          mirrors,
          signal: controller.signal,
          chunk,
          cacheDir,
          mirrorState,
          onProgress: emit,
        });
        state.completedChunks += 1;
        state.completedBytes += chunk.fileSize;
        if (result.cached) state.cachedChunks += 1;
        else state.downloadedChunks += 1;
        emit({ type: 'chunk-settled', guid: chunk.guid, sha1: chunk.sha1 });
      } catch (error) {
        if (!failure) {
          failure = error;
          controller.abort(error);
        }
        return;
      }
    }
  };

  const concurrency = options.concurrency ?? 4;
  if (!Number.isInteger(concurrency) || concurrency < 1 || concurrency > 64) {
    throw new DownloadError('concurrency must be an integer from 1 to 64');
  }
  const workerCount = Math.min(concurrency, Math.max(1, queue.length));
  const workers = Array.from({ length: workerCount }, worker);
  try {
    await Promise.all(workers);
    if (failure) throw failure;
    throwIfAborted(controller.signal);
  } finally {
    if (signal && onExternalAbort) signal.removeEventListener('abort', onExternalAbort);
  }

  let assembledFiles = 0;
  for (const entry of plan.pendingFiles) {
    throwIfAborted(options.signal);
    const { file } = entry;
    emit({ type: 'file-start', filename: file.relativePath, fileBytes: file.size });
    try {
      const objectResult = await ensureFileObject(entry, manifest, cacheDir, {
        ...options, outputDir: plan.outputDir, onProgress: emit,
      });
      if (objectResult.assembled) state.fileObjectAssembled += 1;
      else state.fileObjectHits += 1;
      const materialized = await materializeFile(entry, materialize, {
        ...options, outputDir: plan.outputDir, onProgress: emit,
      });
      state.materializedBytes += materialized.logicalBytes;
      if (materialized.method === 'copy') state.materializedCopiedBytes += materialized.logicalBytes;
      else state.materializedSharedBytes += materialized.logicalBytes;
      state.materializedMethods[materialized.method] += 1;
      assembledFiles += 1;
      emit({ type: 'file-complete', filename: file.relativePath, fileBytes: file.size, materialize: materialized.method });
    } catch (error) {
      if (error.name !== 'AbortError') await fsp.rm(entry.outputPart, { force: true });
      throw error;
    }
  }
  const finalState = { ...state };
  const result = {
    outputDir: plan.outputDir,
    cacheDir,
    verifiedFiles: plan.verifiedFiles.length,
    assembledFiles,
    totalChunks,
    totalBytes,
    cachedChunkBytes: plan.cachedChunkBytes,
    missingChunkBytes: plan.missingChunkBytes,
    cachedFileObjectBytes: plan.cachedFileObjectBytes,
    cachedFileObjects: plan.cachedFileObjects,
    resumedAssemblyBytes: plan.fileObjectPartBytes,
    resumedMaterializationBytes: plan.outputPartBytes,
    resumedFileObjects: plan.resumedFileObjects,
    ...finalState,
  };
  options.onProgress?.({ type: 'install-complete', ...result });
  return result;
}

async function walkCacheFiles(root, relative = '') {
  const directory = path.join(root, relative);
  let entries;
  try {
    entries = await fsp.readdir(directory, { withFileTypes: true });
  } catch (error) {
    if (error.code === 'ENOENT') return [];
    throw error;
  }
  const result = [];
  for (const entry of entries) {
    const rel = relative ? path.join(relative, entry.name) : entry.name;
    const full = path.join(root, rel);
    if (entry.isSymbolicLink()) {
      result.push({ path: full, relativePath: rel, symlink: true });
    } else if (entry.isDirectory()) {
      result.push(...await walkCacheFiles(root, rel));
    } else if (entry.isFile()) {
      result.push({ path: full, relativePath: rel, symlink: false });
    }
  }
  return result;
}

async function getCacheStats(options = {}) {
  const cacheDir = path.resolve(options.cacheDir || defaultCacheDir());
  const files = await walkCacheFiles(cacheDir);
  const stats = {
    cacheDir,
    files: files.length,
    chunkObjects: 0,
    fileObjects: 0,
    temporaryFiles: 0,
    lockFiles: 0,
    logicalBytes: 0,
    allocatedBytes: 0,
    chunkBytes: 0,
    fileBytes: 0,
    temporaryBytes: 0,
  };
  for (const file of files) {
    const stat = await fsp.lstat(file.path);
    const logical = stat.size;
    const allocated = stat.blocks === undefined ? logical : stat.blocks * 512;
    stats.logicalBytes += logical;
    stats.allocatedBytes += allocated;
    const temporary = /\.(part|lock|tmp)$/.test(file.path);
    if (temporary) {
      stats.temporaryFiles += 1;
      stats.temporaryBytes += logical;
    }
    if (/\.lock$/.test(file.path)) stats.lockFiles += 1;
    const components = file.relativePath.split(path.sep);
    const basename = path.basename(file.path);
    if (components[0] === 'chunks' && /^[0-9a-f]{40}\.chunk$/.test(basename)) {
      stats.chunkObjects += 1;
      stats.chunkBytes += logical;
    } else if (components[0] === 'files' && /^[0-9a-f]{40}$/.test(basename)) {
      stats.fileObjects += 1;
      stats.fileBytes += logical;
    }
  }
  return stats;
}

async function cleanupCache(options = {}) {
  const cacheDir = path.resolve(options.cacheDir || defaultCacheDir());
  const olderThanMs = options.olderThanMs ?? 24 * 60 * 60 * 1000;
  if (!Number.isFinite(olderThanMs) || olderThanMs < 0) throw new DownloadError('olderThanMs must be a non-negative duration');
  const cutoff = Date.now() - olderThanMs;
  const result = { cacheDir, dryRun: Boolean(options.dryRun), scannedFiles: 0, candidateFiles: 0, removedFiles: 0, logicalBytes: 0, allocatedBytes: 0 };
  const files = await walkCacheFiles(cacheDir);
  for (const file of files) {
    throwIfAborted(options.signal);
    result.scannedFiles += 1;
    if (!/\.(part|lock|tmp)$/.test(file.path)) continue;
    const stat = await fsp.lstat(file.path);
    if (stat.mtimeMs > cutoff) continue;
    result.candidateFiles += 1;
    result.logicalBytes += stat.size;
    result.allocatedBytes += stat.blocks === undefined ? stat.size : stat.blocks * 512;
    if (!options.dryRun) {
      await fsp.rm(file.path, { force: true });
      result.removedFiles += 1;
    }
  }
  return result;
}

async function cleanupInstallParts(options = {}) {
  if (!options.manifest?.files || !options.outputDir) throw new DownloadError('manifest and outputDir are required');
  const outputDir = path.resolve(options.outputDir);
  const olderThanMs = options.olderThanMs ?? 24 * 60 * 60 * 1000;
  if (!Number.isFinite(olderThanMs) || olderThanMs < 0) throw new DownloadError('olderThanMs must be a non-negative duration');
  const cutoff = Date.now() - olderThanMs;
  const result = { outputDir, dryRun: Boolean(options.dryRun), scannedFiles: 0, candidateFiles: 0, removedFiles: 0, logicalBytes: 0 };
  for (const file of options.manifest.files) {
    throwIfAborted(options.signal);
    const part = safeOutputPath(outputDir, `${file.relativePath}.part`);
    result.scannedFiles += 1;
    let stat;
    try {
      stat = await fsp.lstat(part);
    } catch (error) {
      if (error.code === 'ENOENT') continue;
      throw error;
    }
    if (stat.mtimeMs > cutoff || (!stat.isFile() && !stat.isSymbolicLink())) continue;
    result.candidateFiles += 1;
    result.logicalBytes += stat.size;
    if (!options.dryRun) {
      await fsp.rm(part, { force: true });
      result.removedFiles += 1;
    }
  }
  return result;
}

async function probeMaterialization(options = {}) {
  if (!options.outputDir) throw new DownloadError('outputDir is required');
  const cacheDir = path.resolve(options.cacheDir || defaultCacheDir());
  const outputDir = path.resolve(options.outputDir);
  await fsp.mkdir(cacheDir, { recursive: true });
  await fsp.mkdir(outputDir, { recursive: true });
  const token = `${process.pid}-${Date.now()}-${crypto.randomBytes(8).toString('hex')}`;
  const source = path.join(cacheDir, `.probe-${token}.tmp`);
  const destination = path.join(outputDir, `.rewynd-probe-${token}.tmp`);
  const result = { reflink: false, hardlink: false, copy: true };
  try {
    await fsp.writeFile(source, Buffer.alloc(4096, 0x52));
    try {
      await fsp.copyFile(source, destination, fs.constants.COPYFILE_FICOW_FORCE);
      result.reflink = true;
      await fsp.rm(destination, { force: true });
    } catch {
      result.reflink = false;
      await fsp.rm(destination, { force: true });
    }
    try {
      await fsp.link(source, destination);
      const [a, b] = await Promise.all([fsp.stat(source), fsp.stat(destination)]);
      result.hardlink = a.dev === b.dev && a.ino === b.ino;
    } catch {
      result.hardlink = false;
    }
    return result;
  } finally {
    await fsp.rm(destination, { force: true });
    await fsp.rm(source, { force: true });
  }
}

module.exports = {
  DownloadError,
  abortError,
  defaultCacheDir,
  chunkObjectPath,
  fileObjectPath,
  fetchBuildManifest,
  downloadChunk,
  verifyFile,
  planInstall,
  installBuild,
  getCacheStats,
  cleanupCache,
  cleanupInstallParts,
  probeMaterialization,
};
