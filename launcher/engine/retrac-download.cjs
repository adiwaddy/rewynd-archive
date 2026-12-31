'use strict';

const fs = require('node:fs');
const fsp = fs.promises;
const path = require('node:path');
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
    const timer = setTimeout(resolve, ms);
    const onAbort = () => {
      clearTimeout(timer);
      reject(abortError(signal.reason));
    };
    signal?.addEventListener('abort', onAbort, { once: true });
    if (!signal) return;
    // Node's timers are sufficient here; the listener is cleaned on normal completion.
    const originalResolve = resolve;
    resolve = (value) => {
      signal.removeEventListener('abort', onAbort);
      originalResolve(value);
    };
  });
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
  const retries = options.retries ?? 1;
  if (!Number.isInteger(retries) || retries < 0) throw new DownloadError('retries must be a non-negative integer');
  const errors = [];
  for (let attempt = 0; attempt <= retries; attempt += 1) {
    for (const mirrorValue of mirrors) {
      const mirror = normalizeMirror(mirrorValue);
      const url = buildManifestUrl(reference, mirror);
      let cleanup;
      try {
        throwIfAborted(options.signal);
        options.onProgress?.({ type: 'manifest-start', url, mirror, attempt: attempt + 1 });
        const requested = await request(url, { ...options, timeoutMs: options.timeoutMs ?? 60000 });
        cleanup = requested.cleanup;
        const response = requested.response;
        if (!response.ok) throw new DownloadError(`HTTP ${response.status} ${response.statusText || ''}`.trim());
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
        if (options.signal?.aborted) throwIfAborted(options.signal);
        errors.push(new Error(`${url}: ${error.message}`, { cause: error }));
        options.onProgress?.({ type: 'manifest-error', url, mirror, error });
      } finally {
        cleanup?.();
      }
    }
    if (attempt < retries) await sleep((options.retryDelayMs ?? 500) * (2 ** attempt), options.signal);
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
    decodeChunk(buffer, chunk);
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

async function downloadChunk(options) {
  const { manifest, mirrors } = options;
  const chunk = typeof options.chunk === 'string' ? manifest.chunks.get(options.chunk) : options.chunk;
  if (!manifest?.chunks || !chunk) throw new DownloadError('A parsed manifest and valid chunk are required');
  if (!Array.isArray(mirrors) || mirrors.length === 0) throw new DownloadError('At least one mirror is required');
  if (!options.cacheDir) throw new DownloadError('cacheDir is required');
  const retries = options.retries ?? 2;
  if (!Number.isInteger(retries) || retries < 0) throw new DownloadError('retries must be a non-negative integer');
  await fsp.mkdir(options.cacheDir, { recursive: true });
  const cachePath = path.join(options.cacheDir, `${chunk.guid}.chunk`);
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
  for (let attempt = 0; attempt <= retries; attempt += 1) {
    for (const mirrorValue of mirrors) {
      const mirror = normalizeMirror(mirrorValue);
      const url = buildChunkUrl(manifest, chunk, mirror);
      let handle;
      let cleanup;
      try {
        throwIfAborted(options.signal);
        let partSize = 0;
        try {
          partSize = (await fsp.stat(partPath)).size;
          if (!Number.isSafeInteger(partSize) || partSize < 0) throw new DownloadError('Invalid .part file size');
        } catch (error) {
          if (error.code !== 'ENOENT') throw error;
        }
        if (partSize === chunk.fileSize) {
          const buffer = await commitPart(partPath, cachePath, chunk);
          options.onProgress?.({ type: 'chunk-complete', guid: chunk.guid, bytes: chunk.fileSize, chunkNetworkBytes: 0, resumed: true, mirror });
          return { guid: chunk.guid, path: cachePath, cached: false, resumed: true, networkBytes: 0, bytes: buffer.length };
        }
        if (partSize > chunk.fileSize) {
          await fsp.rm(partPath, { force: true });
          partSize = 0;
        }

        const headers = partSize > 0 ? { Range: `bytes=${partSize}-` } : {};
        options.onProgress?.({ type: 'chunk-start', guid: chunk.guid, url, mirror, attempt: attempt + 1, resumedBytes: partSize });
        const requested = await request(url, { ...options, headers, timeoutMs: options.timeoutMs ?? 60000 });
        cleanup = requested.cleanup;
        const response = requested.response;
        if (response.status === 416 && partSize > 0) {
          await response.body?.cancel();
          await fsp.rm(partPath, { force: true });
          throw new DownloadError('HTTP 416: discarding unusable .part file');
        }
        if (!response.ok) {
          await response.body?.cancel();
          throw new DownloadError(`HTTP ${response.status} ${response.statusText || ''}`.trim());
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
          options.onProgress?.({
            type: 'chunk-progress', guid: chunk.guid, chunkBytes: bytes, networkDelta: buffer.length,
            networkChunkBytes: networkBytes, mirror, url,
          });
        }
        if (bytes !== chunk.fileSize) throw new DownloadError(`Chunk ${chunk.guid} ended at ${bytes} bytes; expected ${chunk.fileSize}`);
        await handle.close();
        handle = null;
        await commitPart(partPath, cachePath, chunk);
        options.onProgress?.({ type: 'chunk-complete', guid: chunk.guid, bytes, chunkNetworkBytes: networkBytes, mirror, url });
        return { guid: chunk.guid, path: cachePath, cached: false, networkBytes };
      } catch (error) {
        if (handle) {
          try { await handle.close(); } catch { /* preserve the original error */ }
        }
        if (options.signal?.aborted) throwIfAborted(options.signal);
        if (error.badChunk) await fsp.rm(partPath, { force: true });
        errors.push(new Error(`${url}: ${error.message}`, { cause: error }));
        options.onProgress?.({ type: 'chunk-error', guid: chunk.guid, url, mirror, error });
      } finally {
        cleanup?.();
      }
    }
    if (attempt < retries) await sleep((options.retryDelayMs ?? 500) * (2 ** attempt), options.signal);
  }
  throw new DownloadError(`Chunk ${chunk.guid} failed on every mirror: ${errors.map((error) => error.message).join('; ')}`, {
    cause: new AggregateError(errors),
    errors,
  });
}

async function verifyFile(filePath, expected) {
  try {
    const stats = await fsp.stat(filePath);
    if (!stats.isFile() || stats.size !== expected.size) return false;
    const hash = crypto.createHash('sha1');
    const stream = fs.createReadStream(filePath);
    for await (const buffer of stream) hash.update(buffer);
    return hash.digest('hex') === expected.sha1;
  } catch (error) {
    if (error.code === 'ENOENT') return false;
    throw error;
  }
}

async function planInstall(options) {
  const { manifest } = options;
  if (!manifest?.files || !manifest?.chunks) throw new DownloadError('A parsed build manifest is required');
  if (!options.outputDir) throw new DownloadError('outputDir is required');
  const outputDir = path.resolve(options.outputDir);
  await fsp.mkdir(outputDir, { recursive: true });
  const pendingFiles = [];
  const verifiedFiles = [];
  for (const file of manifest.files) {
    throwIfAborted(options.signal);
    const outputPath = safeOutputPath(outputDir, file.relativePath);
    // safeOutputPath also rejects an existing symlink at the destination.
    const outputPart = safeOutputPath(outputDir, `${file.relativePath}.part`);
    const verified = options.verifyExisting === false ? false : await verifyFile(outputPath, file);
    if (verified) verifiedFiles.push(file);
    else pendingFiles.push({ file, outputPath, outputPart });
  }
  const neededChunks = new Set();
  for (const { file } of pendingFiles) for (const part of file.parts) neededChunks.add(part.guid);
  let downloadSize = 0;
  for (const guid of neededChunks) downloadSize += manifest.chunks.get(guid).fileSize;
  let installSize = 0;
  for (const { file } of pendingFiles) installSize += file.size;
  return { outputDir, pendingFiles, verifiedFiles, neededChunks, downloadSize, installSize };
}

async function installBuild(options) {
  const { manifest, mirrors } = options;
  if (!Array.isArray(mirrors) || mirrors.length === 0) throw new DownloadError('At least one mirror is required');
  const plan = await planInstall(options);
  const cacheDir = path.resolve(options.cacheDir || path.join(plan.outputDir, '.rewynd', 'chunks'));
  await fsp.mkdir(cacheDir, { recursive: true });
  const queue = [...plan.neededChunks];
  const totalChunks = queue.length;
  const totalBytes = plan.downloadSize;
  const state = {
    completedChunks: 0,
    completedBytes: 0,
    downloadedChunks: 0,
    cachedChunks: 0,
    networkBytes: 0,
  };
  const emit = (event) => options.onProgress?.({ ...event, ...state, totalChunks, totalBytes });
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
      const guid = queue[index];
      try {
        const result = await downloadChunk({
          ...options,
          mirrors,
          signal: controller.signal,
          chunk: guid,
          cacheDir,
          onProgress: emit,
        });
        state.completedChunks += 1;
        state.completedBytes += manifest.chunks.get(guid).fileSize;
        state.networkBytes += result.networkBytes;
        if (result.cached) state.cachedChunks += 1;
        else state.downloadedChunks += 1;
        emit({ type: 'chunk-settled', guid });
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

  const finalState = { ...state };
  let assembledFiles = 0;
  for (const { file, outputPath, outputPart } of plan.pendingFiles) {
    throwIfAborted(options.signal);
    await fsp.mkdir(path.dirname(outputPath), { recursive: true });
    safeOutputPath(plan.outputDir, file.relativePath);
    safeOutputPath(plan.outputDir, `${file.relativePath}.part`);
    emit({ type: 'file-start', filename: file.relativePath, fileBytes: file.size });
    let handle;
    const hash = crypto.createHash('sha1');
    let completed = 0;
    let lastGuid = null;
    let lastPayload = null;
    try {
      handle = await fsp.open(outputPart, 'w');
      for (const part of file.parts) {
        throwIfAborted(options.signal);
        if (part.guid !== lastGuid) {
          const buffer = await fsp.readFile(path.join(cacheDir, `${part.guid}.chunk`));
          const decoded = decodeChunk(buffer, manifest.chunks.get(part.guid));
          lastPayload = decoded.payload;
          lastGuid = part.guid;
        }
        if (part.offset + part.size > lastPayload.length) {
          throw new ManifestError(`Chunk part ${part.guid}:${part.offset}+${part.size} exceeds decoded data ${lastPayload.length} for ${file.relativePath}`);
        }
        const data = lastPayload.subarray(part.offset, part.offset + part.size);
        await writeAll(handle, data, completed);
        hash.update(data);
        completed += part.size;
        emit({ type: 'file-progress', filename: file.relativePath, fileBytes: file.size, completedFileBytes: completed });
      }
      if (completed !== file.size || hash.digest('hex') !== file.sha1) {
        throw new DownloadError(`File ${file.relativePath} failed its SHA-1 check`);
      }
      await handle.sync();
      await handle.close();
      handle = null;
      await fsp.rm(outputPath, { force: true });
      await fsp.rename(outputPart, outputPath);
      assembledFiles += 1;
      emit({ type: 'file-complete', filename: file.relativePath, fileBytes: file.size });
    } catch (error) {
      if (handle) {
        try { await handle.close(); } catch { /* preserve original error */ }
      }
      await fsp.rm(outputPart, { force: true });
      throw error;
    }
  }
  const result = {
    outputDir: plan.outputDir,
    cacheDir,
    verifiedFiles: plan.verifiedFiles.length,
    assembledFiles,
    totalChunks,
    totalBytes,
    ...finalState,
  };
  options.onProgress?.({ type: 'install-complete', ...result });
  return result;
}

module.exports = {
  DownloadError,
  abortError,
  fetchBuildManifest,
  downloadChunk,
  verifyFile,
  planInstall,
  installBuild,
};
