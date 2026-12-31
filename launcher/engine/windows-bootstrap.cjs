'use strict';

const crypto = require('node:crypto');
const fs = require('node:fs');
const fsp = require('node:fs/promises');
const path = require('node:path');
const { spawn } = require('node:child_process');
const { sevenZipExecutable, directoryBytes } = require('./archive-download.cjs');
const { verifyPackage } = require('./package-integrity.cjs');

const DEFAULT_ATTEMPTS = 4;

function abortError(message = 'Engine setup paused. Verified downloads are kept for resume.') {
  return Object.assign(new Error(message), { name: 'AbortError' });
}

function throwIfAborted(signal) {
  if (signal?.aborted) throw abortError();
}

async function fileSize(file) {
  try {
    const stats = await fsp.stat(file);
    return stats.isFile() ? stats.size : 0;
  } catch (error) {
    if (error?.code === 'ENOENT') return 0;
    throw error;
  }
}

async function hashFile(file, signal) {
  const hash = crypto.createHash('sha256');
  const stream = fs.createReadStream(file, { highWaterMark: 4 * 1024 * 1024 });
  for await (const chunk of stream) {
    throwIfAborted(signal);
    hash.update(chunk);
  }
  throwIfAborted(signal);
  return hash.digest('hex');
}

async function removeFile(file) {
  await fsp.rm(file, { force: true });
}

async function verifyArchive(file, expectedSha256, expectedBytes, signal) {
  throwIfAborted(signal);
  const size = await fileSize(file);
  if (!size) return null;
  if (expectedBytes && size !== expectedBytes) return null;
  const digest = await hashFile(file, signal);
  if (digest !== String(expectedSha256 || '').toLowerCase()) return null;
  return { archivePath: file, completedBytes: size, totalBytes: size, networkBytes: 0, reused: true };
}

function headerNumber(response, name) {
  const raw = response.headers.get(name);
  if (raw === null || raw === '') return null;
  const value = Number(raw);
  return Number.isSafeInteger(value) && value >= 0 ? value : null;
}

function contentRange(response, offset) {
  const value = response.headers.get('content-range') || '';
  const match = /^bytes\s+(\d+)-(\d+)\/(\d+|\*)$/i.exec(value.trim());
  if (!match) throw new Error('The Engine server returned an invalid resume range.');
  const start = Number(match[1]);
  const end = Number(match[2]);
  if (start !== offset || end < start) throw new Error('The Engine server resumed at the wrong byte.');
  return { start, end, total: match[3] === '*' ? null : Number(match[3]) };
}

async function discardResponse(response) {
  try { await response.body?.cancel(); } catch { /* the response is already closed */ }
}

async function streamResponse(response, partialPath, offset, context) {
  const { signal, onProgress, state } = context;
  const output = await fsp.open(partialPath, offset > 0 ? 'a' : 'w');
  const write = async (chunk) => {
    throwIfAborted(signal);
    let written = 0;
    while (written < chunk.length) {
      const result = await output.write(chunk, written, chunk.length - written);
      if (!result.bytesWritten) throw new Error('The Engine download could not write to its cache.');
      written += result.bytesWritten;
    }
    state.completedBytes += chunk.length;
    state.networkBytes += chunk.length;
    await onProgress?.({
      stage: 'downloading',
      completedBytes: state.completedBytes,
      totalBytes: state.totalBytes,
      networkBytes: state.networkBytes,
    });
  };
  try {
    for await (const chunk of response.body) await write(chunk);
    throwIfAborted(signal);
  } finally {
    // Every yielded chunk is durable before a retry measures the resume prefix.
    await output.close();
  }
}

function retryDelay(attempt, signal) {
  const milliseconds = Math.min(8000, 500 * (2 ** attempt));
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => {
      signal?.removeEventListener('abort', aborted);
      resolve();
    }, milliseconds);
    const aborted = () => {
      clearTimeout(timer);
      reject(abortError());
    };
    signal?.addEventListener('abort', aborted, { once: true });
  });
}

/** Download one immutable Engine archive, retaining verified resume bytes. */
async function downloadEngineArchive(options) {
  const {
    url,
    expectedSha256,
    expectedBytes = null,
    cachePath,
    signal,
    request = globalThis.fetch,
    onProgress,
    attempts = DEFAULT_ATTEMPTS,
    wait = retryDelay,
  } = options;
  if (typeof request !== 'function') throw new TypeError('An HTTP client is required.');
  if (!/^https:\/\//i.test(String(url || '')) && !String(url || '').startsWith('http://127.0.0.1')) {
    throw new Error('The Engine archive URL must use HTTPS.');
  }
  if (!/^[a-f0-9]{64}$/i.test(String(expectedSha256 || ''))) throw new Error('The Engine archive checksum is missing.');
  if (expectedBytes !== null && (!Number.isSafeInteger(expectedBytes) || expectedBytes <= 0)) throw new Error('The Engine archive size is invalid.');
  const partialPath = `${cachePath}.partial`;
  await fsp.mkdir(path.dirname(cachePath), { recursive: true });

  const cached = await verifyArchive(cachePath, expectedSha256, expectedBytes, signal).catch((error) => {
    if (error?.name === 'AbortError') throw error;
    return null;
  });
  if (cached) {
    await onProgress?.({ stage: 'downloading', ...cached });
    return cached;
  }

  const state = { completedBytes: 0, totalBytes: expectedBytes, networkBytes: 0 };
  let lastError = null;
  for (let attempt = 0; attempt < attempts; attempt += 1) {
    throwIfAborted(signal);
    let offset = await fileSize(partialPath);
    if (expectedBytes && offset > expectedBytes) {
      await removeFile(partialPath);
      offset = 0;
    }
    if (expectedBytes && offset === expectedBytes) {
      const complete = await verifyArchive(partialPath, expectedSha256, expectedBytes, signal);
      if (complete) {
        await fsp.rename(partialPath, cachePath);
        return { ...complete, reused: false, networkBytes: state.networkBytes };
      }
      // A complete but unverified partial must never be resumed into itself forever.
      await removeFile(partialPath);
      offset = 0;
      state.completedBytes = 0;
    } else if (offset === 0) {
      state.completedBytes = 0;
    } else {
      state.completedBytes = offset;
    }

    let response;
    let failure = null;
    try {
      const headers = {
        accept: 'application/octet-stream',
        'accept-encoding': 'identity',
        'user-agent': 'Rewynd/1.1',
        ...(offset > 0 ? { range: `bytes=${offset}-` } : {}),
      };
      response = await request(url, { headers, signal, redirect: 'follow' });
      if (!response || typeof response.status !== 'number') throw new Error('The Engine server returned no response.');

      if (response.status === 416 && offset > 0) {
        await discardResponse(response);
        if (!expectedBytes || offset !== expectedBytes) {
          await removeFile(partialPath);
          state.completedBytes = 0;
          state.totalBytes = expectedBytes;
          lastError = new Error('The Engine server could not resume the partial archive.');
          continue;
        }
        const complete = await verifyArchive(partialPath, expectedSha256, expectedBytes, signal);
        if (!complete) {
          await removeFile(partialPath);
          state.completedBytes = 0;
          lastError = new Error('The resumed Engine archive failed verification.');
          continue;
        }
        await fsp.rename(partialPath, cachePath);
        return { ...complete, reused: false, networkBytes: state.networkBytes };
      }

      if (!response.ok) {
        await discardResponse(response);
        const error = new Error(`The Engine download returned HTTP ${response.status}.`);
        error.retryable = response.status === 429 || response.status >= 500;
        throw error;
      }

      let total = null;
      if (response.status === 206) {
        const range = contentRange(response, offset);
        total = range.total;
        if (total === null && headerNumber(response, 'content-length') !== null) {
          total = offset + headerNumber(response, 'content-length');
        }
      } else {
        if (response.status !== 200) throw new Error('The Engine server did not provide a downloadable archive.');
        // A 200 response to a Range request means the server ignored resume.
        // Restart the local file so bytes from different archive versions never mix.
        if (offset > 0) {
          offset = 0;
          state.completedBytes = 0;
        }
        total = headerNumber(response, 'content-length');
      }
      if (expectedBytes && total !== null && total !== expectedBytes) {
        await discardResponse(response);
        throw new Error(`The Engine archive size changed. Expected ${expectedBytes} bytes, received ${total}.`);
      }
      state.totalBytes = expectedBytes || total;
      await streamResponse(response, partialPath, offset, { signal, onProgress, state });
      if (state.totalBytes !== null && state.completedBytes !== state.totalBytes) {
        throw new Error(`The Engine download ended at ${state.completedBytes} of ${state.totalBytes} bytes.`);
      }
      if (state.completedBytes <= 0) throw new Error('The Engine archive is empty.');
      const digest = await hashFile(partialPath, signal);
      if (digest !== String(expectedSha256).toLowerCase()) {
        await removeFile(partialPath);
        state.completedBytes = 0;
        throw new Error('The Engine archive checksum did not match. Nothing was installed.');
      }
      await fsp.rename(partialPath, cachePath);
      const result = {
        archivePath: cachePath,
        completedBytes: state.completedBytes,
        totalBytes: state.totalBytes || state.completedBytes,
        networkBytes: state.networkBytes,
        reused: false,
      };
      await onProgress?.({ stage: 'downloading', ...result });
      return result;
    } catch (error) {
      if (error?.name === 'AbortError' || signal?.aborted) throw abortError();
      failure = error;
      if (failure.retryable === false || (failure.retryable === undefined && /^The Engine (server|archive|download)/.test(failure.message))) {
        // Transport interruptions and explicitly retryable HTTP responses use the bounded retry loop.
        // Other protocol errors fail without hiding the real cause behind a generic message.
        if (!/HTTP (?:429|5\d\d)/.test(failure.message) && !/ended at|checksum|resume|range/.test(failure.message)) {
          // Network errors have varied platform messages and are also safe to retry.
          if (failure.code || failure.cause || /fetch|network|socket|timeout|abort/i.test(failure.message)) failure.retryable = true;
        }
      }
      lastError = failure;
      if (attempt + 1 >= attempts) break;
      const retryable = failure.retryable !== false;
      if (!retryable) break;
      await wait(attempt, signal);
    }
  }
  throw lastError || new Error('The Engine archive download failed.');
}

function runProcess(command, args, { signal, onOutput } = {}) {
  return new Promise((resolve, reject) => {
    const child = spawn(command, args, { stdio: ['ignore', 'pipe', 'pipe'] });
    let output = '';
    const collect = (chunk) => {
      output = `${output}${chunk}`.slice(-16_000);
      onOutput?.(String(chunk));
    };
    child.stdout.on('data', collect);
    child.stderr.on('data', collect);
    const abort = () => child.kill('SIGTERM');
    signal?.addEventListener('abort', abort, { once: true });
    child.on('error', reject);
    child.on('close', (code, codeSignal) => {
      signal?.removeEventListener('abort', abort);
      if (signal?.aborted) return reject(abortError());
      if (code === 0) return resolve();
      reject(new Error(`Engine archive extraction failed (${code ?? codeSignal}). ${output.trim().slice(-800)}`));
    });
  });
}

/** Extract, verify and atomically swap the Windows Engine without touching user data. */
async function installEngineArchive(options) {
  const {
    archivePath,
    packageRoot,
    signal,
    installedBytes = null,
    onProgress,
    runner = runProcess,
    sevenZipPath,
    verify = verifyPackage,
  } = options;
  const parent = path.dirname(packageRoot);
  const staging = path.join(parent, `setup-${process.pid}`);
  const previous = path.join(parent, `previous-${process.pid}`);
  await fsp.rm(staging, { recursive: true, force: true });
  // A process interruption between the two atomic renames can leave only the
  // previous verified Engine. Restore it before discarding any backup bytes.
  if (!fs.existsSync(packageRoot) && fs.existsSync(previous)) {
    await fsp.rename(previous, packageRoot);
  }
  await fsp.rm(previous, { recursive: true, force: true });
  await fsp.mkdir(staging, { recursive: true });
  const executable = sevenZipPath || sevenZipExecutable();
  if (process.platform !== 'win32' && executable !== 'runner') await fsp.chmod(executable, 0o755).catch(() => {});
  await onProgress?.({ stage: 'extracting', completedBytes: 0, totalBytes: installedBytes });
  const monitor = setInterval(() => {
    directoryBytes(staging).then((bytes) => {
      onProgress?.({
        stage: 'extracting',
        completedBytes: installedBytes ? Math.min(bytes, installedBytes) : bytes,
        totalBytes: installedBytes,
      });
    }).catch(() => undefined);
  }, 1000);
  monitor.unref?.();
  let verification = null;
  try {
    await runner(executable, ['x', archivePath, `-o${staging}`, '-y'], { signal });
    clearInterval(monitor);
    throwIfAborted(signal);
    verification = await verify({
      root: staging,
      signal,
      onProgress: (progress) => onProgress?.({ stage: 'verifying', ...progress }),
    });
    throwIfAborted(signal);
    if (!verification?.ok) throw new Error(verification?.message || 'The extracted Engine failed signed-file verification.');
    await onProgress?.({ stage: 'installing', completedBytes: installedBytes, totalBytes: installedBytes });
    const existed = fs.existsSync(packageRoot);
    if (existed) await fsp.rename(packageRoot, previous);
    try {
      await fsp.rename(staging, packageRoot);
    } catch (error) {
      if (existed && fs.existsSync(previous)) await fsp.rename(previous, packageRoot).catch(() => undefined);
      throw error;
    }
    await fsp.rm(previous, { recursive: true, force: true });
    await onProgress?.({ stage: 'complete', completedBytes: installedBytes, totalBytes: installedBytes });
    return { ok: true, packageRoot, verification };
  } catch (error) {
    if (error?.name !== 'AbortError') await fsp.rm(staging, { recursive: true, force: true }).catch(() => undefined);
    throw error;
  } finally {
    clearInterval(monitor);
  }
}

/** Record the public Engine version only after its signed files are installed. */
function writeEngineVersion(file, version) {
  const value = String(version || '').trim();
  if (!value || value.length > 64 || /[\r\n]/.test(value)) throw new Error('The installed Engine version is invalid.');
  const temporary = `${file}.${process.pid}.${Date.now()}.tmp`;
  try {
    fs.mkdirSync(path.dirname(file), { recursive: true });
    fs.writeFileSync(temporary, `${value}\n`, 'utf8');
    fs.renameSync(temporary, file);
  } catch (error) {
    try { fs.rmSync(temporary, { force: true }); } catch { /* preserve the original error */ }
    throw error;
  }
}

module.exports = {
  downloadEngineArchive,
  installEngineArchive,
  writeEngineVersion,
  verifyArchive,
  hashFile,
  abortError,
};
