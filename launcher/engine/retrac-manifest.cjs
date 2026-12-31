'use strict';

const crypto = require('node:crypto');
const path = require('node:path');
const fs = require('node:fs');

class ManifestError extends Error {
  constructor(message, options) {
    super(message, options);
    this.name = 'ManifestError';
    this.code = 'ERR_MANIFEST';
  }
}

function fail(message, options) {
  throw new ManifestError(message, options);
}

function parseJson(input, label) {
  if (input && typeof input === 'object' && !Buffer.isBuffer(input)) return input;
  try {
    const text = Buffer.isBuffer(input) ? input.toString('utf8') : input;
    if (typeof text !== 'string') fail(`${label} must be JSON text, a Buffer, or an object`);
    return JSON.parse(text.replace(/^\uFEFF/, ''));
  } catch (error) {
    if (error instanceof ManifestError) throw error;
    fail(`${label} is not valid JSON`, { cause: error });
  }
}

function objectField(value, field, label) {
  const object = value && typeof value === 'object' && !Array.isArray(value) ? value[field] : undefined;
  if (!object || typeof object !== 'object' || Array.isArray(object)) {
    fail(`${label}.${field} must be an object`);
  }
  return object;
}

function decodeBlobBytes(value, label, expectedLength) {
  if (Buffer.isBuffer(value) || value instanceof Uint8Array) {
    if (expectedLength !== undefined && value.length !== expectedLength) {
      fail(`${label} must contain ${expectedLength} bytes`);
    }
    return Buffer.from(value);
  }
  if (typeof value !== 'string' || !/^[0-9]+$/.test(value) || value.length % 3 !== 0) {
    fail(`${label} must be three decimal digits per byte`);
  }
  if (expectedLength !== undefined && value.length / 3 !== expectedLength) {
    fail(`${label} must contain ${expectedLength} bytes`);
  }
  const bytes = Buffer.alloc(value.length / 3);
  for (let index = 0; index < value.length; index += 3) {
    const byte = Number(value.slice(index, index + 3));
    if (byte > 255) fail(`${label} contains a byte larger than 255`);
    bytes[index / 3] = byte;
  }
  return bytes;
}

function bytesToBigInt(bytes) {
  let value = 0n;
  for (let index = bytes.length - 1; index >= 0; index -= 1) {
    value = (value << 8n) | BigInt(bytes[index]);
  }
  return value;
}

function numberFromValue(value, label, expectedBytes) {
  if (typeof value === 'number' || typeof value === 'bigint') {
    const bigint = BigInt(value);
    if (bigint < 0n || (typeof value === 'number' && !Number.isSafeInteger(value))) {
      fail(`${label} must be a non-negative safe integer`);
    }
    return bigint;
  }
  return bytesToBigInt(decodeBlobBytes(value, label, expectedBytes));
}

function safeNumber(bigint, label) {
  if (bigint < 0n || bigint > BigInt(Number.MAX_SAFE_INTEGER)) {
    fail(`${label} exceeds JavaScript's safe integer range`);
  }
  return Number(bigint);
}

function guidKey(value, label) {
  if (typeof value !== 'string' || !/^[0-9a-fA-F]{32}$/.test(value)) {
    fail(`${label} must be a 32-character hexadecimal GUID`);
  }
  return value.toUpperCase();
}

function normalizeSha(value, label, bytes = 32) {
  if (typeof value !== 'string' || !/^[0-9a-fA-F]+$/.test(value) || value.length !== bytes * 2) {
    fail(`${label} must be a ${bytes === 32 ? 'SHA-256' : 'SHA-1'} hexadecimal digest`);
  }
  return value.toLowerCase();
}

function normalizeReference(reference, label) {
  if (!reference || typeof reference !== 'object' || Array.isArray(reference)) {
    fail(`${label} must be an object`);
  }
  if (typeof reference.Manifest !== 'string' || !reference.Manifest.trim()) {
    fail(`${label}.Manifest must be a non-empty string`);
  }
  const manifest = reference.Manifest;
  const size = safeNumber(numberFromValue(reference.Size, `${label}.Size`), `${label}.Size`);
  const sha256 = normalizeSha(reference.Sha256, `${label}.Sha256`);
  return {
    manifest,
    size,
    sha256,
    downloadSize: reference.DownloadSize === undefined ? undefined : safeNumber(numberFromValue(reference.DownloadSize, `${label}.DownloadSize`), `${label}.DownloadSize`),
    installSize: reference.InstallSize === undefined ? undefined : safeNumber(numberFromValue(reference.InstallSize, `${label}.InstallSize`), `${label}.InstallSize`),
    frontend: reference.Frontend === undefined ? undefined : reference.Frontend,
  };
}

function parseChannelManifest(input) {
  const document = parseJson(input, 'Channel manifest');
  if (!document || typeof document !== 'object' || Array.isArray(document)) fail('Channel manifest must be an object');
  if (!Array.isArray(document.Mirrors) || document.Mirrors.length === 0) fail('Channel manifest.Mirrors must be a non-empty array');
  const mirrors = document.Mirrors.map((mirror, index) => normalizeMirror(mirror, `Channel manifest.Mirrors[${index}]`));
  return {
    game: normalizeReference(document.Game, 'Channel manifest.Game'),
    launcher: document.Launcher === undefined ? null : normalizeReference(document.Launcher, 'Channel manifest.Launcher'),
    mirrors: [...new Set(mirrors)],
  };
}

function normalizeMirror(mirror, label = 'Mirror') {
  if (typeof mirror !== 'string' || !mirror.trim()) fail(`${label} must be a non-empty URL`);
  let url;
  try {
    url = new URL(mirror);
  } catch (error) {
    fail(`${label} must be an absolute HTTP(S) URL`, { cause: error });
  }
  if (url.protocol !== 'https:' && url.protocol !== 'http:') fail(`${label} must use HTTP(S)`);
  if (url.username || url.password) fail(`${label} must not contain credentials`);
  return mirror.replace(/\/+$/, '');
}

function chunkFolder(featureLevel) {
  if (featureLevel >= 22) return 'ChunksV5';
  if (featureLevel >= 15) return 'ChunksV4';
  if (featureLevel >= 6) return 'ChunksV3';
  if (featureLevel >= 3) return 'ChunksV2';
  return 'Chunks';
}

function parseBuildManifest(input) {
  const document = parseJson(input, 'Build manifest');
  if (!document || typeof document !== 'object' || Array.isArray(document)) fail('Build manifest must be an object');
  if (document.ManifestFileVersion === undefined) fail('Build manifest.ManifestFileVersion is required');
  const featureLevel = safeNumber(numberFromValue(document.ManifestFileVersion, 'ManifestFileVersion'), 'ManifestFileVersion');
  if (!Number.isInteger(featureLevel) || featureLevel < 0 || featureLevel >= 22) {
    fail(`Manifest feature level ${featureLevel} is unsupported (JSON ChunksV5 manifests are not supported)`);
  }

  const rawHashes = objectField(document, 'ChunkHashList', 'Build manifest');
  const rawShas = objectField(document, 'ChunkShaList', 'Build manifest');
  const rawGroups = objectField(document, 'DataGroupList', 'Build manifest');
  const rawSizes = objectField(document, 'ChunkFilesizeList', 'Build manifest');
  const rawFiles = document.FileManifestList;
  if (!Array.isArray(rawFiles)) fail('Build manifest.FileManifestList must be an array');

  function normalizeDictionary(dictionary, name) {
    const result = new Map();
    for (const [key, value] of Object.entries(dictionary)) {
      const guid = guidKey(key, `${name} key`);
      if (result.has(guid)) fail(`Duplicate chunk GUID ${guid} in ${name}`);
      result.set(guid, { key, value });
    }
    return result;
  }
  const hashes = normalizeDictionary(rawHashes, 'ChunkHashList');
  const shas = normalizeDictionary(rawShas, 'ChunkShaList');
  const groups = normalizeDictionary(rawGroups, 'DataGroupList');
  const sizes = normalizeDictionary(rawSizes, 'ChunkFilesizeList');
  const allGuids = new Set([...hashes.keys(), ...shas.keys(), ...groups.keys(), ...sizes.keys()]);

  const chunks = new Map();
  for (const guid of allGuids) {
    const hashEntry = hashes.get(guid);
    const shaEntry = shas.get(guid);
    const groupEntry = groups.get(guid);
    const sizeEntry = sizes.get(guid);
    if (!hashEntry || !shaEntry || !groupEntry || !sizeEntry) {
      fail(`Chunk ${guid} is missing hash, SHA-1, data group, or file size metadata`);
    }
    const hashKey = hashEntry.key;
    const groupKey = groupEntry.key;
    const sizeKey = sizeEntry.key;
    const hashBytes = decodeBlobBytes(hashEntry.value, `ChunkHashList.${hashKey}`, 8);
    const group = safeNumber(numberFromValue(groupEntry.value, `DataGroupList.${groupKey}`, 1), `DataGroupList.${groupKey}`);
    if (group > 255) fail(`DataGroupList.${groupKey} must fit in one byte`);
    const fileSize = safeNumber(numberFromValue(sizeEntry.value, `ChunkFilesizeList.${sizeKey}`, 8), `ChunkFilesizeList.${sizeKey}`);
    if (fileSize < 41) fail(`ChunkFilesizeList.${sizeKey} is smaller than a chunk header`);
    chunks.set(guid, {
      guid,
      hashBytes: hashBytes.toString('hex'),
      hashHex: bytesToBigInt(hashBytes).toString(16).toUpperCase().padStart(16, '0'),
      sha1: normalizeSha(shaEntry.value, `ChunkShaList.${shaEntry.key}`, 20),
      group,
      fileSize,
    });
  }

  const files = [];
  const seenFilenames = new Set();
  let installSize = 0;
  for (let index = 0; index < rawFiles.length; index += 1) {
    const entry = rawFiles[index];
    const label = `FileManifestList[${index}]`;
    if (!entry || typeof entry !== 'object' || Array.isArray(entry)) fail(`${label} must be an object`);
    if (typeof entry.Filename !== 'string' || !entry.Filename) fail(`${label}.Filename must be a non-empty string`);
    const relativePath = normalizeManifestPath(entry.Filename, `${label}.Filename`);
    const filenameKey = process.platform === 'win32' ? relativePath.toLowerCase() : relativePath;
    if (seenFilenames.has(filenameKey)) fail(`${label}.Filename duplicates ${relativePath}`);
    seenFilenames.add(filenameKey);
    const fileHash = decodeBlobBytes(entry.FileHash, `${label}.FileHash`, 20);
    if (!Array.isArray(entry.FileChunkParts)) fail(`${label}.FileChunkParts must be an array`);
    const parts = [];
    let fileSize = 0;
    for (let partIndex = 0; partIndex < entry.FileChunkParts.length; partIndex += 1) {
      const part = entry.FileChunkParts[partIndex];
      const partLabel = `${label}.FileChunkParts[${partIndex}]`;
      if (!part || typeof part !== 'object' || Array.isArray(part)) fail(`${partLabel} must be an object`);
      const guid = guidKey(part.Guid, `${partLabel}.Guid`);
      if (!chunks.has(guid)) fail(`${partLabel}.Guid ${guid} is absent from chunk metadata`);
      const offset = safeNumber(numberFromValue(part.Offset, `${partLabel}.Offset`, 4), `${partLabel}.Offset`);
      const size = safeNumber(numberFromValue(part.Size, `${partLabel}.Size`, 4), `${partLabel}.Size`);
      if (offset + size > 0xffffffff + 1) fail(`${partLabel} extends past the 32-bit chunk window`);
      if (offset + size > Number.MAX_SAFE_INTEGER) fail(`${partLabel} exceeds safe integer range`);
      parts.push({ guid, offset, size });
      fileSize += size;
      if (!Number.isSafeInteger(fileSize)) fail(`${label}.Filename size exceeds safe integer range`);
    }
    installSize += fileSize;
    if (!Number.isSafeInteger(installSize)) fail('Install size exceeds safe integer range');
    files.push({
      filename: entry.Filename,
      relativePath,
      sha1: fileHash.toString('hex'),
      size: fileSize,
      parts,
    });
  }

  const downloadSize = [...chunks.values()].reduce((total, chunk) => {
    const next = total + chunk.fileSize;
    if (!Number.isSafeInteger(next)) fail('Download size exceeds safe integer range');
    return next;
  }, 0);

  return {
    featureLevel,
    chunkFolder: chunkFolder(featureLevel),
    buildVersion: typeof document.BuildVersionString === 'string' ? document.BuildVersionString : '',
    appName: typeof document.AppNameString === 'string' ? document.AppNameString : '',
    launchExe: typeof document.LaunchExeString === 'string' ? document.LaunchExeString : '',
    launchCommand: typeof document.LaunchCommand === 'string' ? document.LaunchCommand : '',
    files,
    chunks,
    downloadSize,
    installSize,
    referencedChunks: (() => {
      const guids = new Set();
      for (const file of files) for (const part of file.parts) guids.add(part.guid);
      return guids;
    })(),
  };
}

function normalizeManifestPath(filename, label = 'Manifest filename') {
  if (typeof filename !== 'string' || !filename || filename.includes('\0')) fail(`${label} is invalid`);
  if (filename.length > 4096) fail(`${label} is too long`);
  const normalized = filename.replace(/\\/g, '/');
  if (normalized.startsWith('/') || /^[A-Za-z]:\//.test(normalized) || normalized.startsWith('//')) {
    fail(`${label} must be relative, not absolute: ${filename}`);
  }
  if (/^[A-Za-z]:/.test(normalized)) fail(`${label} contains a drive prefix`);
  const components = normalized.split('/');
  if (components.some((component) => !component || component === '.' || component === '..')) {
    fail(`${label} contains an empty, current, or parent path component`);
  }
  if (components.some((component) => /[\u0000-\u001f\u007f]/.test(component))) {
    fail(`${label} contains control characters`);
  }
  if (components.some((component) => /[<>:"|?*]/.test(component) || /[. ]$/.test(component) || /^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)/i.test(component))) {
    fail(`${label} contains an unsafe Windows path component`);
  }
  return components.join('/');
}

function safeOutputPath(root, relativePath, fsImpl = fs) {
  const normalized = normalizeManifestPath(relativePath, 'Output path');
  const resolvedRoot = path.resolve(root);
  const resolved = path.resolve(resolvedRoot, ...normalized.split('/'));
  const relative = path.relative(resolvedRoot, resolved);
  if (!relative || relative === '..' || relative.startsWith(`..${path.sep}`) || path.isAbsolute(relative)) {
    fail(`Output path escapes its destination: ${relativePath}`);
  }
  const relativeComponents = relative.split(path.sep);
  let current = resolvedRoot;
  // Do not follow symlinks in the destination path. Root itself is allowed to be a symlink.
  for (const component of relativeComponents.slice(0, -1)) {
    current = path.join(current, component);
    try {
      const stats = fsImpl.lstatSync(current);
      if (stats.isSymbolicLink()) fail(`Output path contains a symlink: ${path.relative(resolvedRoot, current)}`);
      if (!stats.isDirectory()) fail(`Output path component is not a directory: ${path.relative(resolvedRoot, current)}`);
    } catch (error) {
      if (error instanceof ManifestError) throw error;
      if (error.code !== 'ENOENT') throw error;
    }
  }
  try {
    const stats = fsImpl.lstatSync(resolved);
    if (stats.isSymbolicLink() || !stats.isFile()) fail(`Output target must be a regular file, not a symlink: ${relativePath}`);
  } catch (error) {
    if (error instanceof ManifestError) throw error;
    if (error.code !== 'ENOENT') throw error;
  }
  return resolved;
}

function buildChunkUrl(manifest, chunkOrGuid, mirror) {
  if (!manifest || !manifest.chunks || !manifest.chunkFolder) fail('A parsed build manifest is required');
  const guid = typeof chunkOrGuid === 'string' ? guidKey(chunkOrGuid, 'Chunk GUID') : chunkOrGuid.guid;
  const chunk = typeof chunkOrGuid === 'object' ? chunkOrGuid : manifest.chunks.get(guid);
  if (!chunk) fail(`Unknown chunk ${guid}`);
  const base = normalizeMirror(mirror);
  const url = new URL(base);
  const relative = `${manifest.chunkFolder}/${String(chunk.group).padStart(2, '0')}/${chunk.hashHex}_${chunk.guid}.chunk`;
  url.pathname = `${url.pathname.replace(/\/+$/, '')}/${relative}`;
  return url.toString();
}

function buildManifestUrl(referenceOrName, mirror) {
  const manifestName = typeof referenceOrName === 'string' ? referenceOrName : referenceOrName?.manifest;
  if (typeof manifestName !== 'string' || !manifestName) fail('Manifest name is required');
  normalizeManifestPath(manifestName, 'Manifest name');
  const base = normalizeMirror(mirror);
  const url = new URL(base);
  const existing = url.pathname.replace(/\/+$/, '');
  url.pathname = `${existing}/${manifestName}`;
  return url.toString();
}

function decodeChunkData(buffer, expected) {
  if (!Buffer.isBuffer(buffer)) buffer = Buffer.from(buffer);
  if (expected && buffer.length !== expected.fileSize) {
    fail(`Chunk ${expected.guid} has ${buffer.length} bytes; manifest expects ${expected.fileSize}`);
  }
  if (buffer.length < 41) fail('Invalid chunk: file is shorter than its header');
  const magic = buffer.readUInt32LE(0);
  if (magic !== 0xB1FE3AA2) fail('Invalid chunk: bad magic');
  const version = buffer.readUInt32LE(4);
  if (version < 1 || version > 3) fail(`Invalid chunk: unsupported header version ${version}`);
  const headerSize = buffer.readUInt32LE(8);
  const minimumHeader = version === 1 ? 41 : version === 2 ? 62 : 66;
  if (headerSize < minimumHeader || headerSize > buffer.length) fail('Invalid chunk: invalid header size');
  const storedSize = buffer.readUInt32LE(12);
  if (storedSize !== buffer.length - headerSize) fail('Invalid chunk: payload size does not match header');
  // Unreal FGuid is serialized as four little-endian uint32 values. Its
  // canonical text form (and the CDN URL) prints each uint32 as eight hex digits.
  const guid = [16, 20, 24, 28]
    .map((offset) => buffer.readUInt32LE(offset).toString(16).toUpperCase().padStart(8, '0'))
    .join('');
  const rollingHash = buffer.readBigUInt64LE(32).toString(16).toUpperCase().padStart(16, '0');
  if (expected) {
    if (guid !== expected.guid) fail(`Chunk ${expected.guid} header GUID is ${guid}`);
    if (rollingHash !== expected.hashHex) fail(`Chunk ${expected.guid} header rolling hash does not match manifest`);
  }
  const storedAs = buffer[40];
  if (storedAs & ~3) fail(`Invalid chunk: unknown storage flags ${storedAs}`);
  if (storedAs & 2) fail('Invalid chunk: encrypted chunks are not supported');
  if (version >= 2) {
    const headerSha = buffer.subarray(41, 61).toString('hex');
    if (expected && headerSha !== expected.sha1) fail(`Chunk ${expected.guid} header SHA-1 does not match manifest`);
  }
  const payloadStored = buffer.subarray(headerSize);
  let payload;
  try {
    payload = storedAs & 1 ? require('node:zlib').inflateSync(payloadStored) : payloadStored;
  } catch (error) {
    fail('Invalid chunk: zlib decompression failed', { cause: error });
  }
  if (version >= 3) {
    const uncompressedSize = buffer.readUInt32LE(62);
    if (payload.length !== uncompressedSize) fail(`Invalid chunk: expected ${uncompressedSize} uncompressed bytes, got ${payload.length}`);
  }
  const sha1 = crypto.createHash('sha1').update(payload).digest('hex');
  if (expected && sha1 !== expected.sha1) fail(`Chunk ${expected.guid} SHA-1 mismatch`);
  if (!expected && version >= 2) {
    const headerSha = buffer.subarray(41, 61).toString('hex');
    if (sha1 !== headerSha) fail('Invalid chunk: payload SHA-1 does not match header');
  }
  return { guid, payload, sha1, headerSize, version, storedAs };
}

function sha256(buffer) {
  return crypto.createHash('sha256').update(buffer).digest('hex');
}

module.exports = {
  ManifestError,
  parseChannelManifest,
  parseBuildManifest,
  normalizeMirror,
  normalizeManifestPath,
  safeOutputPath,
  buildChunkUrl,
  buildManifestUrl,
  decodeChunk: decodeChunkData,
  decodeBlobBytes,
  bytesToBigInt,
  numberFromValue,
  safeNumber,
  guidKey,
  normalizeSha,
  sha256,
};
