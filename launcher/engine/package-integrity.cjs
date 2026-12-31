'use strict';

const crypto = require('node:crypto');
const fs = require('node:fs');
const path = require('node:path');

const PUBLIC_KEY = 'MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE/4RUaf18XmFmst4JSPPv7syT7KuBnzWCSSuTbOTzRD+zZiH/QH4qo1c30oCCm4Vj+g661Fizaa80hwfxSiQm9g==';
const REQUIRED_FILES = ['ReTilted-Public.exe', 'dlls/RewyndHQClient.dll', 'dlls/RewyndHQRedirect.dll', 'dlls/RewyndHQServer.dll'];

class IntegrityError extends Error {
  constructor(message, code = 'ERR_ENGINE_INTEGRITY') {
    super(message);
    this.name = 'IntegrityError';
    this.code = code;
  }
}

function publicKeyPem(key = PUBLIC_KEY) {
  return `-----BEGIN PUBLIC KEY-----\n${key}\n-----END PUBLIC KEY-----\n`;
}

function packageFile(root, relative) {
  if (typeof relative !== 'string' || !relative || relative.includes('\0') || relative.includes('\\')) {
    throw new IntegrityError('The signed file list has an invalid path.');
  }
  const parts = relative.split('/');
  if (parts.some((part) => !part || part === '.' || part === '..' || part.includes(':'))) {
    throw new IntegrityError('The signed file list has an unsafe path.');
  }
  const target = path.resolve(root, ...parts);
  const base = `${path.resolve(root)}${path.sep}`;
  if (!target.startsWith(base)) throw new IntegrityError('The signed file list leaves the Engine folder.');
  return target;
}

function readSignedManifest(root, key = PUBLIC_KEY) {
  const manifestPath = path.join(root, 'integrity.json');
  const signaturePath = `${manifestPath}.sig`;
  const data = fs.readFileSync(manifestPath);
  if (data.length > 4 * 1024 * 1024) throw new IntegrityError('The signed file list is unexpectedly large.');
  const signature = fs.readFileSync(signaturePath, 'utf8').trim();
  const signatureValid = crypto.verify('sha256', data, { key: publicKeyPem(key), dsaEncoding: 'ieee-p1363' }, Buffer.from(signature, 'base64'));
  if (!signatureValid) throw new IntegrityError('The Engine file list signature is invalid.', 'ERR_ENGINE_SIGNATURE');
  let files;
  try {
    files = JSON.parse(data.toString('utf8'));
  } catch {
    throw new IntegrityError('The Engine file list is not readable.', 'ERR_ENGINE_MANIFEST');
  }
  if (!files || Array.isArray(files) || typeof files !== 'object') {
    throw new IntegrityError('The Engine file list is not a file map.', 'ERR_ENGINE_MANIFEST');
  }
  const entries = Object.entries(files);
  if (!entries.length || entries.length > 10000) throw new IntegrityError('The Engine file list is incomplete.', 'ERR_ENGINE_MANIFEST');
  for (const [relative, expected] of entries) {
    packageFile(root, relative);
    if (!/^[a-f0-9]{64}$/i.test(expected)) throw new IntegrityError(`The signed hash for ${relative} is invalid.`);
  }
  for (const required of REQUIRED_FILES) {
    if (!Object.hasOwn(files, required)) throw new IntegrityError(`${required} is missing from the signed file list.`, 'ERR_ENGINE_MANIFEST');
  }
  return { files, entries, manifestBytes: data.length, signatureValid };
}

function inspectPackage(root, key = PUBLIC_KEY) {
  const result = {
    state: 'not-installed',
    signed: false,
    fileCount: 0,
    message: 'Engine files are not installed.',
  };
  try {
    const manifest = readSignedManifest(root, key);
    const missing = [...REQUIRED_FILES, 'RewyndEngine.exe'].filter((relative) => !fs.existsSync(packageFile(root, relative)));
    if (missing.length) {
      return { ...result, state: 'incomplete', signed: true, fileCount: manifest.entries.length, missing, message: `${missing[0]} is missing. Repair the Engine.` };
    }
    return {
      state: 'signed',
      signed: true,
      fileCount: manifest.entries.length,
      manifestBytes: manifest.manifestBytes,
      message: `Signed file list verified. ${manifest.entries.length.toLocaleString('en-US')} files can be checked on demand.`,
    };
  } catch (error) {
    const code = error?.code || '';
    const notInstalled = code === 'ENOENT' && !fs.existsSync(path.join(root, 'ReTilted-Public.exe'));
    return {
      ...result,
      state: notInstalled ? 'not-installed' : 'invalid-manifest',
      code: code || 'ERR_ENGINE_MANIFEST',
      message: notInstalled ? 'Engine files are not installed.' : `${error.message || error} Repair the Engine.`,
    };
  }
}

async function hashFile(file, signal) {
  const hash = crypto.createHash('sha256');
  const stream = fs.createReadStream(file, { highWaterMark: 1024 * 1024 });
  stream.on('error', () => undefined);
  for await (const chunk of stream) {
    if (signal?.aborted) {
      stream.destroy();
      throw new DOMException('Engine verification was cancelled.', 'AbortError');
    }
    hash.update(chunk);
  }
  if (signal?.aborted) throw new DOMException('Engine verification was cancelled.', 'AbortError');
  return hash.digest('hex').toUpperCase();
}

async function verifyPackage({ root, publicKey = PUBLIC_KEY, signal, onProgress } = {}) {
  let manifest;
  try {
    manifest = readSignedManifest(root, publicKey);
  } catch (error) {
    return {
      ok: false,
      state: 'invalid-manifest',
      signed: false,
      checkedFiles: 0,
      totalFiles: 0,
      changed: [{ file: 'integrity.json', kind: error.code === 'ENOENT' ? 'missing' : 'invalid' }],
      message: error.message || String(error),
    };
  }
  const entries = Object.hasOwn(manifest.files, 'RewyndEngine.exe')
    ? manifest.entries
    : [...manifest.entries, ['RewyndEngine.exe', manifest.files['ReTilted-Public.exe']]];
  const changed = [];
  let checkedBytes = 0;
  for (let index = 0; index < entries.length; index += 1) {
    if (signal?.aborted) throw new DOMException('Engine verification was cancelled.', 'AbortError');
    const [relative, expected] = entries[index];
    const target = packageFile(root, relative);
    try {
      const stat = await fs.promises.stat(target);
      if (!stat.isFile()) throw new IntegrityError('not a regular file', 'ERR_ENGINE_FILE');
      const actual = await hashFile(target, signal);
      if (actual !== expected.toUpperCase()) changed.push({ file: relative, kind: 'changed' });
      checkedBytes += stat.size;
    } catch (error) {
      if (error?.name === 'AbortError') throw error;
      changed.push({ file: relative, kind: error?.code === 'ENOENT' ? 'missing' : 'unreadable' });
    }
    if (onProgress && (index % 64 === 0 || index === entries.length - 1)) {
      onProgress({
        stage: 'verifying',
        checkedFiles: index + 1,
        totalFiles: entries.length,
        checkedBytes,
        currentFile: relative,
      });
    }
  }
  return {
    ok: changed.length === 0,
    state: changed.length ? 'repair-needed' : 'verified',
    signed: true,
    checkedFiles: entries.length,
    totalFiles: entries.length,
    checkedBytes,
    changed,
    message: changed.length
      ? `${changed.length.toLocaleString('en-US')} Engine file${changed.length === 1 ? '' : 's'} need repair. Your builds, settings and career data are kept.`
      : `Verified ${entries.length.toLocaleString('en-US')} Engine files. No repair is needed.`,
  };
}

function compareVersions(left, right) {
  const parse = (value) => String(value || '0').trim().replace(/^v/i, '').split(/[.-]/).map((part) => Number.parseInt(part, 10) || 0);
  const a = parse(left);
  const b = parse(right);
  for (let index = 0; index < Math.max(a.length, b.length); index += 1) {
    const difference = (a[index] || 0) - (b[index] || 0);
    if (difference) return difference < 0 ? -1 : 1;
  }
  return 0;
}

module.exports = {
  PUBLIC_KEY,
  IntegrityError,
  inspectPackage,
  readSignedManifest,
  verifyPackage,
  hashFile,
  compareVersions,
};
