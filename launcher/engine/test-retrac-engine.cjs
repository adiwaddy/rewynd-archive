'use strict';

const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const fs = require('node:fs');
const fsp = fs.promises;
const http = require('node:http');
const os = require('node:os');
const path = require('node:path');
const zlib = require('node:zlib');

const {
  parseBuildManifest,
  parseChannelManifest,
  buildChunkUrl,
  buildManifestUrl,
  safeOutputPath,
  decodeChunk,
  fetchBuildManifest,
  downloadChunk,
  installBuild,
  chunkObjectPath,
  getCacheStats,
  cleanupCache,
  cleanupInstallParts,
  probeMaterialization,
} = require('./retrac-engine.cjs');

function encodeBytes(bytes) {
  return Array.from(Buffer.from(bytes), (byte) => String(byte).padStart(3, '0')).join('');
}

function encodeNumber(value, byteLength) {
  let remaining = BigInt(value);
  const bytes = Buffer.alloc(byteLength);
  for (let index = 0; index < byteLength; index += 1) {
    bytes[index] = Number(remaining & 255n);
    remaining >>= 8n;
  }
  assert.equal(remaining, 0n);
  return encodeBytes(bytes);
}

function sha1(value) {
  return crypto.createHash('sha1').update(value).digest();
}

function makeChunk(guid, hash, payload, compressed = false) {
  const stored = compressed ? zlib.deflateSync(payload) : payload;
  const header = Buffer.alloc(66);
  header.writeUInt32LE(0xB1FE3AA2, 0);
  header.writeUInt32LE(3, 4);
  header.writeUInt32LE(66, 8);
  header.writeUInt32LE(stored.length, 12);
  Buffer.from(guid, 'hex').copy(header, 16);
  header.writeBigUInt64LE(hash, 32);
  header[40] = compressed ? 1 : 0;
  sha1(payload).copy(header, 41);
  header[61] = 3;
  header.writeUInt32LE(payload.length, 62);
  return Buffer.concat([header, stored]);
}

function makeFixture() {
  const guidA = '00112233445566778899AABBCCDDEE01';
  const guidB = '00112233445566778899AABBCCDDEE02';
  const hashA = 0x0102030405060708n;
  const hashB = 0x1112131415161718n;
  const payloadA = Buffer.from('Hello ');
  const payloadB = Buffer.from('world!');
  const chunkA = makeChunk(guidA, hashA, payloadA, false);
  const chunkB = makeChunk(guidB, hashB, payloadB, true);
  const file1 = Buffer.concat([payloadA, payloadB]);
  const file2 = payloadA.subarray(1);
  const empty = Buffer.alloc(0);
  const raw = {
    ManifestFileVersion: encodeNumber(13, 4),
    AppNameString: 'TinyFixture',
    BuildVersionString: 'tiny-1',
    FileManifestList: [
      {
        Filename: 'docs/readme.txt', FileHash: encodeBytes(sha1(file1)),
        FileChunkParts: [
          { Guid: guidA, Offset: encodeNumber(0, 4), Size: encodeNumber(6, 4) },
          { Guid: guidB, Offset: encodeNumber(0, 4), Size: encodeNumber(6, 4) },
        ],
      },
      {
        Filename: 'docs/partial.txt', FileHash: encodeBytes(sha1(file2)),
        FileChunkParts: [{ Guid: guidA, Offset: encodeNumber(1, 4), Size: encodeNumber(5, 4) }],
      },
      { Filename: 'empty.txt', FileHash: encodeBytes(sha1(empty)), FileChunkParts: [] },
    ],
    ChunkHashList: { [guidA]: encodeNumber(hashA, 8), [guidB]: encodeNumber(hashB, 8) },
    ChunkShaList: { [guidA]: sha1(payloadA).toString('hex'), [guidB]: sha1(payloadB).toString('hex') },
    DataGroupList: { [guidA]: encodeNumber(7, 1), [guidB]: encodeNumber(8, 1) },
    ChunkFilesizeList: { [guidA]: encodeNumber(chunkA.length, 8), [guidB]: encodeNumber(chunkB.length, 8) },
  };
  const manifest = parseBuildManifest(JSON.stringify(raw));
  return { raw, manifest, guidA, guidB, chunkA, chunkB, file1, file2, empty };
}

async function withTemp(fn) {
  const directory = await fsp.mkdtemp(path.join(os.tmpdir(), 'rewynd-retrac-fixture-'));
  try {
    return await fn(directory);
  } finally {
    await fsp.rm(directory, { recursive: true, force: true });
  }
}

async function withServer(handler, fn) {
  const errors = [];
  const server = http.createServer((request, response) => {
    Promise.resolve(handler(request, response)).catch((error) => {
      errors.push(error);
      if (!response.headersSent) response.writeHead(500);
      response.end();
    });
  });
  await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
  const { port } = server.address();
  const base = `http://127.0.0.1:${port}`;
  try {
    const result = await fn(base);
    if (errors.length) throw errors[0];
    return result;
  } finally {
    server.closeAllConnections?.();
    await new Promise((resolve) => server.close(resolve));
  }
}

function chunkRequestHandler(fixture, prefix = '', options = {}) {
  const requests = [];
  const handler = (request, response) => {
    const pathname = new URL(request.url, 'http://fixture').pathname;
    requests.push({ pathname, range: request.headers.range });
    const relative = pathname.startsWith(prefix) ? pathname.slice(prefix.length).replace(/^\//, '') : null;
    const pathA = buildChunkUrl(fixture.manifest, fixture.guidA, 'http://unused');
    const pathB = buildChunkUrl(fixture.manifest, fixture.guidB, 'http://unused');
    const suffixA = new URL(pathA).pathname.slice(1);
    const suffixB = new URL(pathB).pathname.slice(1);
    const body = relative === suffixA ? fixture.chunkA : relative === suffixB ? fixture.chunkB : null;
    if (!body) {
      response.writeHead(404);
      response.end();
      return;
    }
    const range = request.headers.range;
    if (range) {
      const match = /^bytes=(\d+)-$/.exec(range);
      assert.ok(match, 'only open-ended resume ranges are expected');
      const start = Number(match[1]);
      if (options.rangeBehavior === '200') {
        response.writeHead(200, { 'Content-Length': body.length });
        response.end(body);
        return;
      }
      response.writeHead(206, {
        'Content-Length': body.length - start,
        'Content-Range': `bytes ${start}-${body.length - 1}/${body.length}`,
      });
      response.end(body.subarray(start));
      return;
    }
    response.writeHead(200, { 'Content-Length': body.length });
    if (options.stream) {
      response.write(body.subarray(0, 20));
      setTimeout(() => response.end(body.subarray(20)), 50);
    } else {
      response.end(body);
    }
  };
  handler.requests = requests;
  return handler;
}

const tests = [];
function test(name, fn) {
  tests.push({ name, fn });
}

test('parse manifest totals and standard chunk URLs', async () => {
  const fixture = makeFixture();
  assert.equal(fixture.manifest.featureLevel, 13);
  assert.equal(fixture.manifest.chunkFolder, 'ChunksV3');
  assert.equal(fixture.manifest.files.length, 3);
  assert.equal(fixture.manifest.chunks.size, 2);
  assert.equal(fixture.manifest.installSize, 17);
  assert.equal(fixture.manifest.downloadSize, fixture.chunkA.length + fixture.chunkB.length);
  const url = buildChunkUrl(fixture.manifest, fixture.guidA, 'https://cdn.example/root/');
  assert.equal(url, `https://cdn.example/root/ChunksV3/07/0102030405060708_${fixture.guidA}.chunk`);
  const parsed = parseBuildManifest(Buffer.from(JSON.stringify(fixture.raw)));
  assert.equal(parsed.installSize, 17);
});

test('parse channel reference and mirror manifest URL', async () => {
  const channel = parseChannelManifest({
    Game: {
      Manifest: 'Build++Tiny.manifest', Size: 123, Sha256: 'a'.repeat(64),
      DownloadSize: 456, InstallSize: 789,
    },
    Mirrors: ['https://one.example/', 'https://one.example'],
  });
  assert.equal(channel.game.size, 123);
  assert.equal(channel.game.downloadSize, 456);
  assert.equal(channel.mirrors.length, 1);
  assert.equal(buildManifestUrl(channel.game, channel.mirrors[0]), 'https://one.example/Build++Tiny.manifest');
});

test('reject malformed metadata and unsafe paths', async () => {
  const fixture = makeFixture();
  const malformed = JSON.parse(JSON.stringify(fixture.raw));
  delete malformed.ChunkShaList[fixture.guidA];
  assert.throws(() => parseBuildManifest(malformed), /missing hash, SHA-1/);
  const traversal = JSON.parse(JSON.stringify(fixture.raw));
  traversal.FileManifestList[0].Filename = '../escape.txt';
  assert.throws(() => parseBuildManifest(traversal), /relative|component/);
  const absolute = JSON.parse(JSON.stringify(fixture.raw));
  absolute.FileManifestList[0].Filename = '/absolute.txt';
  assert.throws(() => parseBuildManifest(absolute), /relative/);
});

test('safe output paths reject traversal and symlink components', async () => {
  await withTemp(async (root) => {
    assert.equal(safeOutputPath(root, 'folder/file.txt'), path.join(root, 'folder/file.txt'));
    assert.throws(() => safeOutputPath(root, '../file.txt'));
    assert.throws(() => safeOutputPath(root, 'C:\\file.txt'));
    const outside = path.join(root, 'outside');
    await fsp.mkdir(outside);
    await fsp.symlink(outside, path.join(root, 'link'));
    assert.throws(() => safeOutputPath(root, 'link/file.txt'), /symlink/);
  });
});

test('decode uncompressed/zlib chunks and enforce SHA-1', async () => {
  const fixture = makeFixture();
  assert.equal(decodeChunk(fixture.chunkA, fixture.manifest.chunks.get(fixture.guidA)).payload.toString(), 'Hello ');
  assert.equal(decodeChunk(fixture.chunkB, fixture.manifest.chunks.get(fixture.guidB)).payload.toString(), 'world!');
  const corrupt = Buffer.from(fixture.chunkA);
  corrupt[corrupt.length - 1] ^= 1;
  assert.throws(() => decodeChunk(corrupt, fixture.manifest.chunks.get(fixture.guidA)), /SHA-1|decompression|payload/);
});

test('mirror failover, validation, and chunk cache reuse', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    const goodHandler = chunkRequestHandler(fixture, '/good/');
    const goodRequests = goodHandler.requests;
    let badRequests = 0;
    await withServer(goodHandler, async (goodBase) => {
      await withServer((request, response) => {
        badRequests += 1;
        response.writeHead(404);
        response.end();
      }, async (badBase) => {
        const mirrors = [`${badBase}/bad`, `${goodBase}/good`];
        const cacheDir = path.join(root, 'cache');
        const result = await downloadChunk({
          manifest: fixture.manifest, chunk: fixture.guidA, mirrors, cacheDir,
          retries: 0, timeoutMs: 2000,
        });
        assert.equal(result.cached, false);
        assert.equal(result.networkBytes, fixture.chunkA.length);
        assert.ok(fs.existsSync(result.path));
        assert.equal(badRequests, 1);
        assert.equal(goodRequests.length, 1);
        const cached = await downloadChunk({ manifest: fixture.manifest, chunk: fixture.guidA, mirrors, cacheDir });
        assert.equal(cached.cached, true);
        assert.equal(cached.networkBytes, 0);
        assert.equal(goodRequests.length, 1);
      });
    });
  });
});

test('resume a .part file with an HTTP Range request', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    const handler = chunkRequestHandler(fixture);
    await withServer(handler, async (base) => {
      const cacheDir = path.join(root, 'cache');
      await fsp.mkdir(cacheDir);
      const partPath = `${chunkObjectPath(cacheDir, fixture.manifest.chunks.get(fixture.guidA))}.part`;
      await fsp.mkdir(path.dirname(partPath), { recursive: true });
      const split = Math.floor(fixture.chunkA.length / 2);
      await fsp.writeFile(partPath, fixture.chunkA.subarray(0, split));
      const result = await downloadChunk({ manifest: fixture.manifest, chunk: fixture.guidA, mirrors: [base], cacheDir, retries: 0 });
      assert.equal(result.resumed, undefined);
      assert.equal(handler.requests.length, 1);
      assert.equal(handler.requests[0].range, `bytes=${split}-`);
      assert.deepEqual(await fsp.readFile(result.path), fixture.chunkA);
      assert.equal(await fsp.stat(partPath).catch(() => null), null);
    });
  });
});

test('truncate a .part file when a mirror ignores Range', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    const handler = chunkRequestHandler(fixture, '', { rangeBehavior: '200' });
    await withServer(handler, async (base) => {
      const cacheDir = path.join(root, 'cache');
      await fsp.mkdir(cacheDir);
      const partPath = `${chunkObjectPath(cacheDir, fixture.manifest.chunks.get(fixture.guidA))}.part`;
      await fsp.mkdir(path.dirname(partPath), { recursive: true });
      await fsp.writeFile(partPath, fixture.chunkA.subarray(0, 20));
      const result = await downloadChunk({ manifest: fixture.manifest, chunk: fixture.guidA, mirrors: [base], cacheDir, retries: 0 });
      assert.deepEqual(await fsp.readFile(result.path), fixture.chunkA);
      assert.equal(result.networkBytes, fixture.chunkA.length);
    });
  });
});

test('corrupt mirror data fails without a success file', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    await withServer((request, response) => {
      const corrupt = Buffer.from(fixture.chunkA);
      corrupt[corrupt.length - 1] ^= 1;
      response.writeHead(200, { 'Content-Length': corrupt.length });
      response.end(corrupt);
    }, async (base) => {
      const cacheDir = path.join(root, 'cache');
      await assert.rejects(
        downloadChunk({ manifest: fixture.manifest, chunk: fixture.guidA, mirrors: [base], cacheDir, retries: 0 }),
        /SHA-1|failed on every mirror/,
      );
      assert.equal(fs.existsSync(chunkObjectPath(cacheDir, fixture.manifest.chunks.get(fixture.guidA))), false);
      assert.equal(fs.existsSync(`${chunkObjectPath(cacheDir, fixture.manifest.chunks.get(fixture.guidA))}.part`), false);
    });
  });
});

test('manifest download verifies SHA-256 and fails over mirrors', async () => {
  const fixture = makeFixture();
  const body = Buffer.from(JSON.stringify(fixture.raw));
  const reference = {
    manifest: 'Tiny.manifest', size: body.length,
    sha256: crypto.createHash('sha256').update(body).digest('hex'),
    downloadSize: fixture.manifest.downloadSize,
    installSize: fixture.manifest.installSize,
  };
  await withTemp(async () => {
    await withServer(async (request, response) => {
      if (request.url.startsWith('/bad/')) {
        response.writeHead(200);
        response.end(Buffer.alloc(body.length, 32));
      } else {
        response.writeHead(200);
        response.end(body);
      }
    }, async (base) => {
      const result = await fetchBuildManifest({ reference, mirrors: [`${base}/bad`, `${base}/good`], retries: 0 });
      assert.equal(result.manifest.installSize, 17);
      assert.match(result.url, /^http:\/\/[^/]+\/good\/Tiny\.manifest$/);
    });
  });
});

test('install assembles files, verifies SHA-1, and skips verified files', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    const handler = chunkRequestHandler(fixture);
    await withServer(handler, async (base) => {
      const outputDir = path.join(root, 'output');
      const common = { manifest: fixture.manifest, mirrors: [base], outputDir, cacheDir: path.join(root, 'cache'), concurrency: 2 };
      const first = await installBuild(common);
      assert.equal(first.totalChunks, 2);
      assert.equal(first.downloadedChunks, 2);
      assert.equal(first.assembledFiles, 3);
      assert.deepEqual(await fsp.readFile(path.join(outputDir, 'docs/readme.txt')), fixture.file1);
      assert.deepEqual(await fsp.readFile(path.join(outputDir, 'docs/partial.txt')), fixture.file2);
      assert.equal((await fsp.stat(path.join(outputDir, 'empty.txt'))).size, 0);
      const requestsAfterInstall = handler.requests.length;
      const second = await installBuild(common);
      assert.equal(second.verifiedFiles, 3);
      assert.equal(second.assembledFiles, 0);
      assert.equal(second.totalChunks, 0);
      assert.equal(handler.requests.length, requestsAfterInstall);
      await fsp.writeFile(path.join(outputDir, 'docs/readme.txt'), 'tampered');
      const third = await installBuild(common);
      assert.equal(third.verifiedFiles, 2);
      assert.equal(third.assembledFiles, 1);
      assert.equal(third.totalChunks, 0);
      assert.equal(third.fileObjectHits, 1);
      assert.equal(handler.requests.length, requestsAfterInstall);
      assert.deepEqual(await fsp.readFile(path.join(outputDir, 'docs/readme.txt')), fixture.file1);
    });
  });
});

test('AbortSignal cancels an in-flight chunk and leaves .part data', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    const handler = chunkRequestHandler(fixture, '', { stream: true });
    await withServer(handler, async (base) => {
      const controller = new AbortController();
      const cacheDir = path.join(root, 'cache');
      await assert.rejects(downloadChunk({
        manifest: fixture.manifest, chunk: fixture.guidA, mirrors: [base], cacheDir,
        retries: 0, signal: controller.signal,
        onProgress(event) {
          if (event.type === 'chunk-progress') controller.abort();
        },
      }), (error) => error.name === 'AbortError');
      const partPath = `${chunkObjectPath(cacheDir, fixture.manifest.chunks.get(fixture.guidA))}.part`;
      const stat = await fsp.stat(partPath);
      assert.ok(stat.size > 0 && stat.size < fixture.chunkA.length);
      assert.equal(fs.existsSync(chunkObjectPath(cacheDir, fixture.manifest.chunks.get(fixture.guidA))), false);
    });
  });
});

async function run() {
  let passed = 0;
  for (const { name, fn } of tests) {
    try {
      await fn();
      passed += 1;
      console.log(`ok ${passed} - ${name}`);
    } catch (error) {
      console.error(`not ok ${passed + 1} - ${name}`);
      console.error(error.stack || error);
      throw error;
    }
  }
  console.log(`# ${passed}/${tests.length} tests passed; all fixtures stayed local and tiny`);
  return passed;
}

if (require.main === module) {
  run().catch(() => { process.exitCode = 1; });
}

module.exports = { run, makeFixture };
