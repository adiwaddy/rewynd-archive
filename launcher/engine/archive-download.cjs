'use strict';

const fs = require('node:fs');
const fsp = require('node:fs/promises');
const path = require('node:path');
const https = require('node:https');
const zlib = require('node:zlib');
const { spawn } = require('node:child_process');
const { safeOutputPath } = require('./retrac-manifest.cjs');

const PIECE_SIZE = 4 * 1024 * 1024;
const CRC32_TABLE = (() => {
  const table = new Uint32Array(256);
  for (let index = 0; index < 256; index += 1) {
    let value = index;
    for (let bit = 0; bit < 8; bit += 1) value = (value >>> 1) ^ (value & 1 ? 0xedb88320 : 0);
    table[index] = value >>> 0;
  }
  return table;
})();

function crc32Update(crc, buffer) {
  let value = crc;
  for (const byte of buffer) value = (value >>> 8) ^ CRC32_TABLE[(value ^ byte) & 0xff];
  return value >>> 0;
}

function crc32(buffer) {
  return ((crc32Update(0xffffffff, buffer) ^ 0xffffffff) >>> 0).toString(16).padStart(8, '0');
}

function archiveCatalogFile(record) {
  const parts = String(record).split('|');
  if (parts.length !== 3) throw new Error('The season file catalog is invalid.');
  const size = Number(parts[0]);
  if (!Number.isSafeInteger(size) || size < 0 || !/^[0-9a-f]{8}$/i.test(parts[1])) {
    throw new Error('The season file catalog has invalid file metadata.');
  }
  return { size, crc: parts[1].toLowerCase(), relativePath: parts[2] };
}

async function verifyExtractedFiles(root, build, { signal, onProgress } = {}) {
  if (!Array.isArray(build?.files) || build.files.length === 0) {
    throw new Error('The season archive has no verifiable game-file catalog.');
  }
  const files = build.files.map(archiveCatalogFile);
  const expectedBytes = files.reduce((total, file) => total + file.size, 0);
  if (!Number.isSafeInteger(expectedBytes) || expectedBytes !== build.installedSize) {
    throw new Error('The season file catalog does not match its installed size.');
  }
  let verifiedBytes = 0;
  for (let index = 0; index < files.length; index += 1) {
    const file = files[index];
    if (signal?.aborted) throw Object.assign(new Error('Season preparation paused.'), { name: 'AbortError' });
    const target = safeOutputPath(root, file.relativePath);
    const stats = await fsp.lstat(target).catch((error) => {
      if (error.code === 'ENOENT') return null;
      throw error;
    });
    if (!stats || !stats.isFile() || stats.isSymbolicLink() || stats.size !== file.size) {
      throw new Error(`The downloaded season is missing or has the wrong size: ${file.relativePath}`);
    }
    let value = 0xffffffff;
    const stream = fs.createReadStream(target, { highWaterMark: 1024 * 1024 });
    for await (const chunk of stream) {
      if (signal?.aborted) throw Object.assign(new Error('Season preparation paused.'), { name: 'AbortError' });
      value = crc32Update(value, chunk);
    }
    const actualCrc = ((value ^ 0xffffffff) >>> 0).toString(16).padStart(8, '0');
    if (actualCrc !== file.crc) throw new Error(`The downloaded season failed its file integrity check: ${file.relativePath}`);
    verifiedBytes += file.size;
    await onProgress?.({
      type: 'archive-verify-progress', stage: 'verifying',
      verifiedFiles: index + 1, totalFiles: files.length,
      verifiedBytes, totalBytes: expectedBytes,
    });
  }
  return { verifiedFiles: files.length, verifiedBytes };
}

function readBuildCatalog(buffer) {
  let catalog;
  try { catalog = JSON.parse(zlib.gunzipSync(buffer).toString('utf8')); }
  catch (error) { throw new Error(`The season catalog is invalid: ${error.message || error}`); }
  if (!catalog || !Array.isArray(catalog.archives)) throw new Error('The season catalog has no archives.');
  return catalog.archives.map((build) => ({
    ...build,
    installedSize: (build.files || []).reduce((sum, file) => sum + (Number(String(file).split('|', 1)[0]) || 0), 0),
  }));
}

function archivePaths(outputDir, build) {
  const filename = decodeURIComponent(new URL(build.url).pathname.split('/').pop() || '');
  if (!filename || !/^windows-[a-z0-9.-]+\.zip$/i.test(filename)) throw new Error('The season archive name is invalid.');
  const downloads = path.join(outputDir, 'Downloads');
  const archive = path.join(downloads, filename);
  return { downloads, archive, part: `${archive}.part`, pieces: `${archive}.pieces` };
}

function pieceLength(build, index) {
  return Math.min(PIECE_SIZE, Number(build.size) - index * PIECE_SIZE);
}

function completedArchiveBytes(build, saved) {
  if (!saved || saved.Etag !== build.etag || saved.Size !== build.size || saved.PieceSize !== PIECE_SIZE || !Array.isArray(saved.Done)) return 0;
  const count = Math.ceil(build.size / PIECE_SIZE);
  if (saved.Done.length !== count) return 0;
  let bytes = 0;
  for (let index = 0; index < count; index += 1) {
    if (saved.Done[index] === 1 || saved.Done[index] === true) bytes += pieceLength(build, index);
  }
  return bytes;
}

async function savedArchivePieces(paths, build) {
  try {
    const saved = JSON.parse(await fsp.readFile(paths.pieces, 'utf8'));
    if (saved.Etag !== build.etag || saved.Size !== build.size || saved.PieceSize !== PIECE_SIZE || !Array.isArray(saved.Done)) return null;
    if (saved.Done.length !== Math.ceil(build.size / PIECE_SIZE)) return null;
    return saved;
  } catch { return null; }
}

async function archiveStatus(outputDir, build) {
  const paths = archivePaths(outputDir, build);
  let archiveComplete = false;
  try { archiveComplete = (await fsp.stat(paths.archive)).size === build.size; } catch { /* not downloaded */ }
  let saved = await savedArchivePieces(paths, build);
  let partial = false;
  try { partial = (await fsp.stat(paths.part)).size === build.size; } catch { /* no partial archive */ }
  const completedBytes = archiveComplete ? build.size : partial && saved ? completedArchiveBytes(build, saved) : 0;
  return { ...paths, archiveComplete, completedBytes, totalBytes: build.size, installedBytes: build.installedSize };
}

function requestRange(build, start, end, { signal, lookup, timeoutMs = 60_000 } = {}) {
  return new Promise((resolve, reject) => {
    let settled = false;
    const finish = (fn, value) => {
      if (settled) return;
      settled = true;
      signal?.removeEventListener('abort', abort);
      fn(value);
    };
    const abort = () => {
      request.destroy(Object.assign(new Error('Season download paused.'), { name: 'AbortError' }));
    };
    const request = https.request(build.url, {
      headers: { range: `bytes=${start}-${end}`, accept: '*/*', 'user-agent': 'Rewynd/1.1' },
      lookup,
      signal,
    }, (response) => {
      const chunks = [];
      let length = 0;
      response.on('data', (chunk) => {
        chunks.push(chunk);
        length += chunk.length;
        if (length > PIECE_SIZE + 1024) {
          request.destroy(new Error('Season server returned an oversized range.'));
          response.destroy();
        }
      });
      response.on('end', () => finish(resolve, {
        status: response.statusCode,
        headers: response.headers,
        data: Buffer.concat(chunks, length),
      }));
      response.on('error', (error) => finish(reject, error));
    });
    signal?.addEventListener('abort', abort, { once: true });
    request.setTimeout(timeoutMs, () => request.destroy(new Error('Season server timed out.')));
    request.on('error', (error) => finish(reject, error));
    request.end();
  });
}

async function downloadArchive({ build, outputDir, signal, onProgress, concurrency = 8, request = requestRange }) {
  if (!build || !Number.isSafeInteger(build.size) || build.size <= 0 || typeof build.etag !== 'string') throw new Error('The season archive manifest is invalid.');
  if (signal?.aborted) throw Object.assign(new Error('Season download paused.'), { name: 'AbortError' });
  const paths = archivePaths(outputDir, build);
  await fsp.mkdir(paths.downloads, { recursive: true });
  let status = await archiveStatus(outputDir, build);
  if (!status.archiveComplete) {
    const probe = await request(build, 0, 0, { signal });
    if (probe.status !== 206) throw new Error(`Season server did not honor Range: HTTP ${probe.status}`);
    if (!(probe.headers['content-range'] || '').endsWith(`/${build.size}`)) throw new Error('Season archive size changed on the server.');
    const etag = String(probe.headers.etag || '').trim().replaceAll('"', '');
    if (etag && etag !== build.etag) throw new Error('Season archive changed on the server.');

    const saved = await savedArchivePieces(paths, build);
    let done = new Uint8Array(Math.ceil(build.size / PIECE_SIZE));
    if (saved) done = Uint8Array.from(saved.Done, (value) => value === 1 || value === true ? 1 : 0);
    const handle = await fsp.open(paths.part, fs.existsSync(paths.part) ? 'r+' : 'w+');
    let networkBytes = 0;
    let next = 0;
    let failure = null;
    let lastSaved = 0;
    let lastProgress = 0;
    const save = async () => {
      const temporary = `${paths.pieces}.${process.pid}.tmp`;
      await fsp.writeFile(temporary, `${JSON.stringify({ Etag: build.etag, Size: build.size, PieceSize: PIECE_SIZE, Done: Array.from(done) })}\n`, 'utf8');
      await fsp.rename(temporary, paths.pieces);
    };
    const report = async (force = false) => {
      const now = Date.now();
      if (!force && now - lastProgress < 300) return;
      lastProgress = now;
      await onProgress?.({
        type: 'archive-progress',
        completedBytes: completedArchiveBytes(build, { Etag: build.etag, Size: build.size, PieceSize: PIECE_SIZE, Done: Array.from(done) }),
        totalBytes: build.size,
        networkBytes,
      });
    };
    const fetchPiece = async (index) => {
      const start = index * PIECE_SIZE;
      const end = start + pieceLength(build, index) - 1;
      let lastError;
      for (let attempt = 0; attempt < 9; attempt += 1) {
        if (signal?.aborted) throw Object.assign(new Error('Season download paused.'), { name: 'AbortError' });
        try {
          const response = await request(build, start, end, { signal });
          if (response.status !== 206) throw new Error(`Season range returned HTTP ${response.status}`);
          if (!(response.headers['content-range'] || '').startsWith(`bytes ${start}-${end}/${build.size}`)) throw new Error('Season server returned the wrong byte range.');
          const etag = String(response.headers.etag || '').trim().replaceAll('"', '');
          if (etag && etag !== build.etag) throw new Error('Season archive changed during the download.');
          if (response.data.length !== pieceLength(build, index)) throw new Error('Season server returned an incomplete range.');
          await handle.write(response.data, 0, response.data.length, start);
          done[index] = 1;
          networkBytes += response.data.length;
          if (Date.now() - lastSaved > 3000) { lastSaved = Date.now(); await save(); }
          await report();
          return;
        } catch (error) {
          if (error?.name === 'AbortError' || signal?.aborted) throw Object.assign(new Error('Season download paused.'), { name: 'AbortError' });
          lastError = error;
          await new Promise((resolve, reject) => {
            const timer = setTimeout(() => {
              signal?.removeEventListener('abort', abort);
              resolve();
            }, Math.min((attempt + 1) * 1500, 12_000));
            timer.unref?.();
            const abort = () => {
              clearTimeout(timer);
              signal?.removeEventListener('abort', abort);
              reject(Object.assign(new Error('Season download paused.'), { name: 'AbortError' }));
            };
            signal?.addEventListener('abort', abort, { once: true });
          });
        }
      }
      throw lastError;
    };
    const worker = async () => {
      while (!failure) {
        const index = next++;
        if (index >= done.length) return;
        if (done[index]) continue;
        try { await fetchPiece(index); } catch (error) { failure = error; }
      }
    };
    try {
      await handle.truncate(build.size);
      await report(true);
      await Promise.all(Array.from({ length: Math.max(1, Math.min(16, concurrency)) }, worker));
      if (failure) throw failure;
      if (done.some((value) => value === 0)) throw new Error('Season download ended before every piece was verified.');
      await save();
      await handle.sync();
      await handle.close();
      await fsp.rename(paths.part, paths.archive);
      await fsp.rm(paths.pieces, { force: true });
      await report(true);
    } catch (error) {
      try { await save(); } catch { /* preserve the download error */ }
      await handle.close().catch(() => {});
      throw error;
    }
  }
  status = await archiveStatus(outputDir, build);
  return { ...status, completedBytes: build.size };
}

function runProcess(command, args, { signal, onOutput } = {}) {
  return new Promise((resolve, reject) => {
    const child = spawn(command, args, { stdio: ['ignore', 'pipe', 'pipe'] });
    let text = '';
    const collect = (chunk) => {
      text = `${text}${chunk}`.slice(-32_000);
      onOutput?.(String(chunk));
    };
    child.stdout.on('data', collect);
    child.stderr.on('data', collect);
    const abort = () => child.kill('SIGTERM');
    signal?.addEventListener('abort', abort, { once: true });
    child.on('error', reject);
    child.on('close', (code, codeSignal) => {
      signal?.removeEventListener('abort', abort);
      if (signal?.aborted) return reject(Object.assign(new Error('Season preparation paused.'), { name: 'AbortError' }));
      if (code === 0) return resolve();
      reject(new Error(`Season archive could not be unpacked (${code ?? codeSignal}). ${text.trim().slice(-1000)}`));
    });
  });
}

async function directoryBytes(root) {
  let bytes = 0;
  const walk = async (dir) => {
    let entries;
    try { entries = await fsp.readdir(dir, { withFileTypes: true }); } catch { return; }
    for (const entry of entries) {
      const target = path.join(dir, entry.name);
      if (entry.isDirectory()) await walk(target);
      else {
        try { bytes += (await fsp.stat(target)).size; } catch { /* file may be in flight */ }
      }
    }
  };
  await walk(root);
  return bytes;
}

function sevenZipExecutable(resourcesPath = process.resourcesPath) {
  const family = process.platform === 'darwin' ? 'mac' : process.platform === 'win32' ? 'win' : null;
  if (family && resourcesPath) {
    const executable = path.join(resourcesPath, '7zip-bin', family, process.arch, process.platform === 'win32' ? '7za.exe' : '7za');
    if (fs.existsSync(executable)) {
      if (process.platform !== 'win32') fs.chmodSync(executable, 0o755);
      return executable;
    }
  }
  const executable = require('7zip-bin').path7za;
  if (process.platform !== 'win32') fs.chmodSync(executable, 0o755);
  return executable;
}

async function extractArchive({ build, outputDir, archivePath, signal, onProgress, runner = runProcess, sevenZipPath }) {
  const staging = path.join(outputDir, 'Downloads', `unpacking-${build.changelist}`);
  const target = path.join(outputDir, 'Builds', 'Chapter 2 Season 2');
  await fsp.rm(staging, { recursive: true, force: true });
  await fsp.mkdir(staging, { recursive: true });
  let timer;
  let stage = 'outer';
  let gameBaseBytes = 0;
  const monitor = async () => {
    const bytes = await directoryBytes(staging);
    await onProgress?.({
      type: 'archive-extract-progress',
      stage,
      intermediateBytes: stage === 'outer' ? Math.min(build.size, bytes) : build.size,
      materializedBytes: stage === 'game' ? Math.max(0, Math.min(build.installedSize, bytes - gameBaseBytes)) : 0,
    });
  };
  timer = setInterval(() => { monitor().catch(() => {}); }, 1500);
  timer.unref?.();
  try {
    if (!['darwin', 'win32'].includes(process.platform)) throw new Error('Season installation is supported on macOS and Windows.');
    const executable = sevenZipPath || sevenZipExecutable();
    if (process.platform !== 'win32') await fsp.chmod(executable, 0o755).catch(() => {});
    await onProgress?.({ type: 'archive-extract-start', stage, intermediateBytes: 0, materializedBytes: 0 });
    if (process.platform === 'darwin') {
      // macOS unzip handles this ZIP64 archive correctly; older p7zip builds
      // reject its extended local header before reaching the nested 7z.
      await runner('/usr/bin/unzip', ['-q', archivePath, '-d', staging], { signal });
    } else {
      await runner(executable, ['x', archivePath, `-o${staging}`, '-y'], { signal });
    }
    await monitor();
    const extractedRoot = path.join(staging, ...String(build.root || '').split('/').filter(Boolean));
    if (!fs.existsSync(path.join(extractedRoot, 'FortniteGame'))) {
      const entries = await fsp.readdir(staging, { withFileTypes: true });
      const nested = entries.filter((entry) => entry.isFile() && /\.(?:7z|rar|zip)$/i.test(entry.name));
      if (nested.length !== 1) throw new Error('The season archive does not contain its game archive.');
      const nestedPath = path.join(staging, nested[0].name);
      gameBaseBytes = await directoryBytes(staging);
      stage = 'game';
      await onProgress?.({ type: 'archive-extract-start', stage, intermediateBytes: build.size, materializedBytes: 0 });
      await runner(executable, ['x', nestedPath, `-o${staging}`, '-y'], { signal });
      await fsp.rm(nestedPath, { force: true });
      gameBaseBytes = 0;
    }
    stage = 'game';
    await monitor();
    if (!fs.existsSync(path.join(extractedRoot, 'FortniteGame')) || !fs.existsSync(path.join(extractedRoot, 'Engine'))) {
      throw new Error('The downloaded season does not contain a complete game client.');
    }
    stage = 'verifying';
    await verifyExtractedFiles(extractedRoot, build, { signal, onProgress });
    await fsp.mkdir(path.dirname(target), { recursive: true });
    const previous = `${target}.previous-${process.pid}`;
    await fsp.rm(previous, { recursive: true, force: true });
    if (fs.existsSync(target)) await fsp.rename(target, previous);
    try { await fsp.rename(extractedRoot, target); }
    catch (error) {
      if (fs.existsSync(previous)) await fsp.rename(previous, target).catch(() => {});
      throw error;
    }
    await fsp.rm(previous, { recursive: true, force: true });
    await fsp.rm(staging, { recursive: true, force: true });
    await onProgress?.({ type: 'archive-extract-complete', materializedBytes: build.installedSize });
    return { target, installBytes: build.installedSize };
  } catch (error) {
    if (error?.name !== 'AbortError') await fsp.rm(staging, { recursive: true, force: true }).catch(() => {});
    throw error;
  } finally {
    clearInterval(timer);
  }
}

module.exports = {
  PIECE_SIZE,
  readBuildCatalog,
  archivePaths,
  completedArchiveBytes,
  archiveStatus,
  downloadArchive,
  extractArchive,
  sevenZipExecutable,
  directoryBytes,
  archiveCatalogFile,
  crc32,
  verifyExtractedFiles,
};
