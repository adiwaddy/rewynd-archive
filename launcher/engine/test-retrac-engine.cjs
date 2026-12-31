'use strict';

const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const fs = require('node:fs');
const fsp = fs.promises;
const http = require('node:http');
const { spawn } = require('node:child_process');
const os = require('node:os');
const path = require('node:path');
const zlib = require('node:zlib');
const { pathToFileURL } = require('node:url');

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
  verifyFile,
  chunkObjectPath,
  fileObjectPath,
  getCacheStats,
  cleanupCache,
  cleanupInstallParts,
  probeMaterialization,
  FULL_SEASON_PACKAGE_CONTRACT,
  resolveSeasonPackage,
  planFullSeasonPackage,
  installFullSeasonPackage,
  completeFullSeasonPackage,
  validateSupportModules,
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
  // Epic writes FGuid as four little-endian uint32 values, not raw text hex.
  for (let index = 0; index < 4; index += 1) {
    header.writeUInt32LE(Number.parseInt(guid.slice(index * 8, index * 8 + 8), 16), 16 + index * 4);
  }
  header.writeBigUInt64LE(hash, 32);
  header[40] = compressed ? 1 : 0;
  sha1(payload).copy(header, 41);
  header[61] = 3;
  header.writeUInt32LE(payload.length, 62);
  return Buffer.concat([header, stored]);
}

function makeFullSeasonFixture() {
  const fixture = makeFixture();
  const raw = JSON.parse(JSON.stringify(fixture.raw));
  raw.BuildVersionString = '++Fortnite+Release-14.60-CL-14786821-0012-Windows';
  raw.LaunchExeString = 'FortniteGame/Binaries/Win64/FortniteLauncher.exe';
  const launch = JSON.parse(JSON.stringify(raw.FileManifestList[0]));
  launch.Filename = raw.LaunchExeString;
  raw.FileManifestList.push(launch);
  return { ...fixture, raw, manifest: parseBuildManifest(raw) };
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

test('decode Epic little-endian FGuid without weakening integrity checks', async () => {
  const guid = 'FA6F4C10437ECCD485CBF4931F3D471F';
  const payload = Buffer.from('real-guid-fixture');
  const raw = makeChunk(guid, 0xE792D5C0A77BB256n, payload, false);
  assert.equal(raw.subarray(16, 32).toString('hex'), '104c6ffad4cc7e4393f4cb851f473d1f');
  const expected = {
    guid,
    hashHex: 'E792D5C0A77BB256',
    sha1: sha1(payload).toString('hex'),
    fileSize: raw.length,
  };
  const decoded = decodeChunk(raw, expected);
  assert.equal(decoded.guid, guid);
  assert.equal(decoded.payload.toString(), 'real-guid-fixture');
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

test('failed mirrors are not retried before every later chunk', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    const goodHandler = chunkRequestHandler(fixture, '/good/');
    let badRequests = 0;
    await withServer(goodHandler, async (goodBase) => {
      await withServer((request, response) => {
        badRequests += 1;
        response.writeHead(404);
        response.end();
      }, async (badBase) => {
        const result = await installBuild({
          manifest: fixture.manifest,
          mirrors: [`${badBase}/bad`, `${goodBase}/good`],
          outputDir: path.join(root, 'output'),
          cacheDir: path.join(root, 'cache'),
          concurrency: 1,
          materialize: 'copy',
        });
        assert.equal(result.downloadedChunks, 2);
        assert.equal(badRequests, 1, 'only the first chunk should need to discover the bad mirror');
        assert.equal(goodHandler.requests.length, 2);
        assert.notEqual(goodHandler.requests[0].pathname, goodHandler.requests[1].pathname);
        assert.ok(goodHandler.requests.every((request) => request.pathname.startsWith('/good/ChunksV3/')));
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

test('bounded retry resumes partial responses and preserves the verified cache', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    const requests = [];
    await withServer((request, response) => {
      requests.push({ range: request.headers.range, url: request.url });
      if (requests.length === 1) {
        response.writeHead(200, { 'Content-Length': fixture.chunkA.length });
        response.write(fixture.chunkA.subarray(0, 20));
        setTimeout(() => response.socket.destroy(), 5);
        return;
      }
      const start = requests.length === 2 ? 20 : 30;
      assert.equal(request.headers.range, `bytes=${start}-`);
      response.writeHead(206, {
        'Content-Length': fixture.chunkA.length - start,
        'Content-Range': `bytes ${start}-${fixture.chunkA.length - 1}/${fixture.chunkA.length}`,
      });
      if (requests.length === 2) {
        response.write(fixture.chunkA.subarray(start, 30));
        setTimeout(() => response.socket.destroy(), 5);
      } else {
        response.end(fixture.chunkA.subarray(start));
      }
    }, async (base) => {
      const cacheDir = path.join(root, 'cache');
      const events = [];
      const result = await downloadChunk({
        manifest: fixture.manifest, chunk: fixture.guidA, mirrors: [base], cacheDir,
        retries: 2, retryDelayMs: 1, retryMaxDelayMs: 1,
        onProgress: (event) => events.push(event),
      });
      assert.equal(result.cached, false);
      assert.equal(result.networkBytes, fixture.chunkA.length);
      assert.equal(events.reduce((total, event) => total + (event.networkDelta || 0), 0), fixture.chunkA.length);
      assert.deepEqual(requests.map((request) => request.range), [undefined, 'bytes=20-', 'bytes=30-']);
      assert.equal(events.filter((event) => event.type === 'chunk-retry').length, 2);
      assert.ok(events.filter((event) => event.type === 'chunk-retry').every((event) => event.delayMs === 1));
      assert.deepEqual(await fsp.readFile(result.path), fixture.chunkA);
      assert.equal(fs.existsSync(`${result.path}.part`), false);
      const cached = await downloadChunk({ manifest: fixture.manifest, chunk: fixture.guidA, mirrors: [base], cacheDir });
      assert.equal(cached.cached, true);
      assert.equal(cached.networkBytes, 0);
      assert.equal(requests.length, 3, 'verified content must not be downloaded again');
    });
  });
});

test('install network accounting includes failed chunk bytes exactly once', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    const handler = chunkRequestHandler(fixture);
    let first = true;
    await withServer((request, response) => {
      if (first) {
        first = false;
        response.writeHead(200, { 'Content-Length': fixture.chunkA.length });
        response.write(fixture.chunkA.subarray(0, 20));
        setTimeout(() => response.socket.destroy(), 5);
      } else handler(request, response);
    }, async (base) => {
      const events = [];
      const result = await installBuild({
        manifest: fixture.manifest,
        mirrors: [base],
        outputDir: path.join(root, 'output'),
        cacheDir: path.join(root, 'cache'),
        concurrency: 1,
        retries: 1,
        retryDelayMs: 1,
        onProgress: (event) => events.push(event),
      });
      assert.equal(result.downloadedChunks, 2);
      assert.equal(result.networkBytes, fixture.manifest.downloadSize);
      assert.equal(events.reduce((total, event) => total + (event.networkDelta || 0), 0), result.networkBytes);
      assert.equal(events.at(-1).networkBytes, result.networkBytes);
      assert.ok(events.every((event, index) => index === 0 || event.networkBytes >= events[index - 1].networkBytes));
    });
  });
});

test('retry delay is capped, honors Retry-After, and rejects unbounded settings', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    let requests = 0;
    const events = [];
    await assert.rejects(downloadChunk({
      manifest: fixture.manifest,
      chunk: fixture.guidA,
      mirrors: ['https://unused.example'],
      cacheDir: path.join(root, 'retry-after'),
      retries: 1,
      retryDelayMs: 1,
      retryMaxDelayMs: 4,
      fetchImpl: async () => {
        requests += 1;
        return new Response('temporarily unavailable', { status: 503, headers: { 'retry-after': '0.005' } });
      },
      onProgress: (event) => events.push(event),
    }), /failed on every mirror/);
    assert.equal(requests, 2);
    const retry = events.find((event) => event.type === 'chunk-retry');
    assert.equal(retry.delayMs, 4);
    assert.equal(retry.attempt, 1);
    assert.equal(retry.nextAttempt, 2);

    requests = 0;
    await assert.rejects(downloadChunk({
      manifest: fixture.manifest,
      chunk: fixture.guidA,
      mirrors: ['https://unused.example'],
      cacheDir: path.join(root, 'invalid-retry'),
      retries: 17,
      fetchImpl: async () => { requests += 1; throw new Error('must not run'); },
    }), /0 to 16/);
    assert.equal(requests, 0);
  });
});

test('completed but corrupt .part data is retried immediately', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    const handler = chunkRequestHandler(fixture);
    await withServer(handler, async (base) => {
      const cacheDir = path.join(root, 'cache');
      const chunk = fixture.manifest.chunks.get(fixture.guidA);
      const partPath = `${chunkObjectPath(cacheDir, chunk)}.part`;
      await fsp.mkdir(path.dirname(partPath), { recursive: true });
      const corrupt = Buffer.from(fixture.chunkA);
      corrupt[corrupt.length - 1] ^= 1;
      await fsp.writeFile(partPath, corrupt);
      const result = await downloadChunk({
        manifest: fixture.manifest, chunk: fixture.guidA, mirrors: [base], cacheDir, retries: 0,
      });
      assert.equal(result.cached, false);
      assert.equal(handler.requests.length, 1);
      assert.equal(handler.requests[0].range, undefined);
      assert.deepEqual(await fsp.readFile(result.path), fixture.chunkA);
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

test('14.60 full season package binds exact client and historical content completion', async () => {
  const fixture = makeFullSeasonFixture();
  assert.equal(resolveSeasonPackage('12.61').changelist, 13498980);
  assert.equal(resolveSeasonPackage('14.60').changelist, 14786821);
  assert.equal(resolveSeasonPackage(13498980).version, '12.61');
  assert.equal(resolveSeasonPackage(14786821).version, '14.60');
  assert.equal(resolveSeasonPackage(fixture.manifest).changelist, 14786821);
  assert.throws(() => resolveSeasonPackage('++Fortnite+Release-14.60-CL-13498980-Windows'), /does not match/);
  const sourceRoot = path.join(__dirname, '..', '..', 'engine', 'backend', 'src');
  const modules = {};
  for (const [key, file] of Object.entries({
    capabilities: 'builds/capabilities.js',
    liveEvents: 'events/liveevents.js',
    eventPlaylists: 'events/eventplaylists.js',
    ltms: 'events/ltms.js',
  })) modules[key] = await import(pathToFileURL(path.join(sourceRoot, file)).href);
  const season = resolveSeasonPackage('14.60');
  assert.equal(validateSupportModules(season, modules).liveEvent.id, 'galactusEvent1460');
  assert.throws(() => validateSupportModules(season, {
    ...modules,
    capabilities: {
      ...modules.capabilities,
      capabilityManifest(build) {
        const manifest = modules.capabilities.capabilityManifest(build);
        return { ...manifest, seasonPackage: { ...manifest.seasonPackage, id: 'wrong-package' } };
      },
    },
  }), /package identity does not match/);
  await withTemp(async (root) => {
    const handler = chunkRequestHandler(fixture);
    await withServer(handler, async (base) => {
      const plan = await planFullSeasonPackage({
        manifest: fixture.manifest,
        outputDir: path.join(root, 'output'),
        cacheDir: path.join(root, 'cache'),
        enginePackageRoot: path.join(__dirname, '..', '..', 'engine', 'package'),
      });
      assert.equal(plan.contract, FULL_SEASON_PACKAGE_CONTRACT);
      assert.equal(plan.content.liveEvent.id, 'galactusEvent1460');
      assert.equal(plan.content.ltm.id, 'galactusEvent');
      assert.equal(plan.content.networkBytes, 0);
      assert.equal(plan.client.assemblyBytes, plan.client.installBytes);
      assert.equal(plan.totalBytes, plan.client.downloadBytes + plan.client.assemblyBytes + plan.client.installBytes + plan.content.totalBytes);
      const events = [];
      const result = await installFullSeasonPackage({
        plan,
        mirrors: [base],
        materialize: 'copy',
        concurrency: 2,
        onProgress: (event) => events.push(event),
      });
      assert.equal(result.ready, true);
      assert.equal(result.registration.Changelist, 14786821);
      assert.equal(result.registration.EraId, 14);
      assert.equal(result.registration.LiveEvent, 'galactusEvent1460');
      assert.equal(result.registration.LiveEventPlaylist, 'galactusEvent');
      assert.equal(result.registration.SeasonPackageContentSha256, plan.content.sha256);
      assert.equal(result.marker.buildVersion, fixture.manifest.buildVersion);
      assert.equal(result.marker.content.ltm, 'galactusEvent');
      assert.equal(result.clientResult.materializedBytes, plan.client.installBytes);
      assert.equal(result.clientResult.materializedCopiedBytes, plan.client.installBytes);
      assert.ok(events.some((event) => event.event === 'file-materialize-start'));
      assert.ok(events.some((event) => event.event === 'file-materialize-progress'));
      assert.equal(events.at(-1).type, 'full-season-complete');
      assert.equal(events.at(-1).completedBytes, plan.totalBytes);
      assert.equal(events.at(-1).totalBytes, plan.totalBytes);
      assert.ok(events.every((event) => event.totalBytes === plan.totalBytes));
      assert.ok(events.every((event, index) => index === 0 || event.completedBytes >= events[index - 1].completedBytes));
      assert.equal(handler.requests.length, 2);
      assert.equal((await fsp.stat(path.join(plan.client.outputDir, fixture.manifest.launchExe))).size > 0, true);
      const resumed = await planFullSeasonPackage({
        manifest: fixture.manifest,
        outputDir: plan.client.outputDir,
        cacheDir: plan.client.plan.cacheDir,
        enginePackageRoot: plan.enginePackageRoot,
      });
      assert.equal(resumed.client.installBytes, 0);
      assert.equal(resumed.client.assemblyBytes, 0);
      assert.equal(resumed.totalBytes, resumed.content.totalBytes);
      assert.equal(resumed.completedBytes, resumed.totalBytes);
      const resumedResult = await installFullSeasonPackage({ plan: resumed, mirrors: [base] });
      assert.equal(resumedResult.ready, true);
      assert.equal(resumedResult.clientResult.verifiedFiles, 4);
      assert.equal(handler.requests.length, 2, 'verified install and content require no more network');
    });
  });
});

test('14.60 full season resume keeps partial assembly progress monotonic', async () => {
  const fixture = makeFullSeasonFixture();
  await withTemp(async (root) => {
    const handler = chunkRequestHandler(fixture);
    await withServer(handler, async (base) => {
      const outputDir = path.join(root, 'output');
      const cacheDir = path.join(root, 'cache');
      const enginePackageRoot = path.join(__dirname, '..', '..', 'engine', 'package');
      const initial = await planFullSeasonPackage({ manifest: fixture.manifest, outputDir, cacheDir, enginePackageRoot });
      const controller = new AbortController();
      await assert.rejects(installFullSeasonPackage({
        plan: initial,
        mirrors: [base],
        signal: controller.signal,
        onProgress(event) {
          if (event.event === 'file-progress') controller.abort();
        },
      }), (error) => error.name === 'AbortError');
      const requests = handler.requests.length;
      const plan = await planFullSeasonPackage({ manifest: fixture.manifest, outputDir, cacheDir, enginePackageRoot });
      assert.equal(plan.client.plan.resumedFileObjects, 1);
      assert.equal(plan.client.plan.fileObjectPartBytes, 6);
      assert.equal(plan.client.assemblyBytes, initial.client.assemblyBytes - 6);
      const events = [];
      const result = await installFullSeasonPackage({
        plan,
        mirrors: [base],
        materialize: 'copy',
        onProgress: (event) => events.push(event),
      });
      assert.equal(result.ready, true);
      assert.equal(result.clientResult.resumedAssemblyBytes, 6);
      assert.equal(events.at(-1).type, 'full-season-complete');
      assert.equal(events.at(-1).completedBytes, plan.totalBytes);
      assert.ok(events.every((event, index) => index === 0 || event.completedBytes >= events[index - 1].completedBytes));
      assert.equal(handler.requests.length, requests, 'resume reuses verified chunks and partial assembly');
    });
  });
});

test('14.60 full season resume keeps partial materialization progress monotonic', async () => {
  const fixture = makeFullSeasonFixture();
  await withTemp(async (root) => {
    const handler = chunkRequestHandler(fixture);
    await withServer(handler, async (base) => {
      const outputDir = path.join(root, 'output');
      const cacheDir = path.join(root, 'cache');
      const enginePackageRoot = path.join(__dirname, '..', '..', 'engine', 'package');
      const initial = await planFullSeasonPackage({ manifest: fixture.manifest, outputDir, cacheDir, enginePackageRoot, materialize: 'copy' });
      const controller = new AbortController();
      await assert.rejects(installFullSeasonPackage({
        plan: initial,
        mirrors: [base],
        materialize: 'copy',
        signal: controller.signal,
        onProgress(event) {
          if (event.event === 'file-materialize-progress') controller.abort();
        },
      }), (error) => error.name === 'AbortError');
      const requests = handler.requests.length;
      const plan = await planFullSeasonPackage({ manifest: fixture.manifest, outputDir, cacheDir, enginePackageRoot, materialize: 'copy' });
      assert.equal(plan.client.plan.outputPartBytes, fixture.file1.length);
      assert.equal(plan.client.installBytes, initial.client.installBytes - fixture.file1.length);
      const events = [];
      const result = await installFullSeasonPackage({
        plan,
        mirrors: [base],
        materialize: 'copy',
        onProgress: (event) => events.push(event),
      });
      assert.equal(result.ready, true);
      assert.equal(result.clientResult.resumedMaterializationBytes, fixture.file1.length);
      assert.equal(events.at(-1).type, 'full-season-complete');
      assert.equal(events.at(-1).completedBytes, plan.totalBytes);
      assert.ok(events.every((event, index) => index === 0 || event.completedBytes >= events[index - 1].completedBytes));
      assert.equal(handler.requests.length, requests, 'resume reuses verified content and partial output');
    });
  });
});

test('full season completion fails closed if historical content changes', async () => {
  const fixture = makeFullSeasonFixture();
  await withTemp(async (root) => {
    const plan = await planFullSeasonPackage({
      manifest: fixture.manifest,
      outputDir: path.join(root, 'output'),
      cacheDir: path.join(root, 'cache'),
      enginePackageRoot: path.join(__dirname, '..', '..', 'engine', 'package'),
    });
    await assert.rejects(
      completeFullSeasonPackage(plan, {
        verifySupport: async () => ({ ...plan.content, sha256: '0'.repeat(64) }),
      }),
      /support changed during installation/,
    );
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
      assert.equal(first.materializedBytes, 17);
      assert.equal(first.materializedSharedBytes + first.materializedCopiedBytes, 17);
      const capabilities = await probeMaterialization({ cacheDir: common.cacheDir, outputDir });
      if (capabilities.reflink) {
        assert.equal(first.materializedMethods.reflink, 3);
        assert.equal(first.materializedSharedBytes, 17);
      } else {
        assert.equal(first.materializedMethods.copy, 3);
        assert.equal(first.materializedCopiedBytes, 17);
      }
      const stats = await getCacheStats({ cacheDir: common.cacheDir });
      assert.equal(stats.chunkObjects, 2);
      assert.equal(stats.fileObjects, 3);
      assert.equal(stats.chunkBytes, fixture.manifest.downloadSize);
      assert.equal(stats.fileBytes, 17);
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
      const copied = await installBuild({ ...common, outputDir: path.join(root, 'copy-output'), materialize: 'copy' });
      assert.equal(copied.totalChunks, 0);
      assert.equal(copied.fileObjectHits, 3);
      assert.equal(copied.materializedMethods.copy, 3);
      assert.equal(copied.materializedCopiedBytes, 17);
      assert.equal(handler.requests.length, requestsAfterInstall);
      assert.deepEqual(await fsp.readFile(path.join(root, 'copy-output/docs/readme.txt')), fixture.file1);
      const controller = new AbortController();
      controller.abort();
      await assert.rejects(
        verifyFile(path.join(outputDir, 'docs/readme.txt'), fixture.manifest.files[0], { signal: controller.signal }),
        (error) => error.name === 'AbortError',
      );
    });
  });
});

test('cancelled file assembly resumes its verified partial object without network', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    const handler = chunkRequestHandler(fixture);
    await withServer(handler, async (base) => {
      const outputDir = path.join(root, 'output');
      const cacheDir = path.join(root, 'cache');
      const controller = new AbortController();
      await assert.rejects(installBuild({
        manifest: fixture.manifest,
        mirrors: [base],
        outputDir,
        cacheDir,
        signal: controller.signal,
        onProgress(event) {
          if (event.type === 'file-progress') controller.abort();
        },
      }), (error) => error.name === 'AbortError');
      const partial = `${fileObjectPath(cacheDir, fixture.manifest.files[0])}.part`;
      assert.equal((await fsp.stat(partial)).size, fixture.manifest.files[0].parts[0].size);
      const requests = handler.requests.length;
      const events = [];
      const resumed = await installBuild({
        manifest: fixture.manifest, mirrors: [base], outputDir, cacheDir,
        onProgress: (event) => events.push(event),
      });
      assert.equal(resumed.resumedFileObjects, 1);
      assert.equal(resumed.resumedAssemblyBytes, fixture.manifest.files[0].parts[0].size);
      assert.equal(resumed.fileObjectAssembled, 3);
      assert.ok(events.some((event) => event.type === 'file-progress' && event.resumed && event.completedFileBytes === 6));
      assert.equal(handler.requests.length, requests, 'partial assembly and cached chunks require no more network');
      assert.deepEqual(await fsp.readFile(path.join(outputDir, 'docs/readme.txt')), fixture.file1);
      assert.deepEqual(await fsp.readFile(path.join(outputDir, 'docs/partial.txt')), fixture.file2);
      assert.equal(fs.existsSync(partial), false);
    });
  });
});

test('cancelled materialization resumes partial output without network', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    const handler = chunkRequestHandler(fixture);
    await withServer(handler, async (base) => {
      const outputDir = path.join(root, 'output');
      const cacheDir = path.join(root, 'cache');
      const controller = new AbortController();
      await assert.rejects(installBuild({
        manifest: fixture.manifest,
        mirrors: [base],
        outputDir,
        cacheDir,
        materialize: 'copy',
        signal: controller.signal,
        onProgress(event) {
          if (event.type === 'file-materialize-progress') controller.abort();
        },
      }), (error) => error.name === 'AbortError');
      const outputPart = path.join(outputDir, 'docs/readme.txt.part');
      assert.equal((await fsp.stat(outputPart)).size, fixture.file1.length);
      assert.equal(await verifyFile(fileObjectPath(cacheDir, fixture.manifest.files[0]), fixture.manifest.files[0]), true);
      const requests = handler.requests.length;
      const events = [];
      const resumed = await installBuild({
        manifest: fixture.manifest, mirrors: [base], outputDir, cacheDir, materialize: 'copy',
        onProgress: (event) => events.push(event),
      });
      assert.equal(resumed.resumedMaterializationBytes, fixture.file1.length);
      assert.equal(resumed.materializedBytes, fixture.manifest.installSize - fixture.file1.length);
      assert.equal(resumed.materializedCopiedBytes, resumed.materializedBytes);
      assert.equal(resumed.fileObjectHits, 1);
      assert.ok(events.some((event) => event.type === 'file-materialize-progress' && event.resumed && event.completedFileBytes === fixture.file1.length));
      assert.equal(handler.requests.length, requests, 'partial output and verified content require no more network');
      assert.deepEqual(await fsp.readFile(path.join(outputDir, 'docs/readme.txt')), fixture.file1);
      assert.deepEqual(await fsp.readFile(path.join(outputDir, 'docs/partial.txt')), fixture.file2);
      assert.equal((await fsp.stat(path.join(outputDir, 'empty.txt'))).size, 0);
      assert.equal(fs.existsSync(outputPart), false);
    });
  });
});

test('content-addressed cache is shared by different manifests', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    const guidC = '00112233445566778899AABBCCDDEE03';
    const hashA = 0x0102030405060708n;
    const chunkC = makeChunk(guidC, hashA, Buffer.from('Hello '), false);
    const raw2 = JSON.parse(JSON.stringify(fixture.raw));
    raw2.FileManifestList = [{
      Filename: 'era-two/partial.txt',
      FileHash: raw2.FileManifestList[1].FileHash,
      FileChunkParts: [{ Guid: guidC, Offset: encodeNumber(1, 4), Size: encodeNumber(5, 4) }],
    }];
    raw2.ChunkHashList = { [guidC]: encodeNumber(hashA, 8) };
    raw2.ChunkShaList = { [guidC]: fixture.raw.ChunkShaList[fixture.guidA] };
    raw2.DataGroupList = { [guidC]: encodeNumber(9, 1) };
    raw2.ChunkFilesizeList = { [guidC]: encodeNumber(chunkC.length, 8) };
    const manifest2 = parseBuildManifest(raw2);
    let requests = 0;
    await withServer((request, response) => {
      requests += 1;
      response.writeHead(200);
      response.end(request.url.includes(guidC) ? chunkC : fixture.chunkA);
    }, async (base) => {
      const cacheDir = path.join(root, 'shared-cache');
      await downloadChunk({ manifest: fixture.manifest, chunk: fixture.guidA, mirrors: [base], cacheDir, retries: 0 });
      const second = await downloadChunk({ manifest: manifest2, chunk: guidC, mirrors: [base], cacheDir, retries: 0 });
      assert.equal(second.cached, true);
      assert.equal(second.networkBytes, 0);
      assert.equal(requests, 1, 'same SHA-1 must not be downloaded again for another era');
    });
  });
});

test('per-content locks prevent parallel duplicate downloads', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    let requests = 0;
    await withServer((request, response) => {
      requests += 1;
      response.writeHead(200);
      response.end(fixture.chunkA);
    }, async (base) => {
      const cacheDir = path.join(root, 'cache');
      const options = { manifest: fixture.manifest, chunk: fixture.guidA, mirrors: [base], cacheDir, retries: 0 };
      const [a, b] = await Promise.all([downloadChunk(options), downloadChunk(options)]);
      assert.equal([a.cached, b.cached].filter((cached) => !cached).length, 1);
      assert.equal([a.cached, b.cached].filter(Boolean).length, 1);
      assert.equal(requests, 1);
      assert.equal(fs.existsSync(`${chunkObjectPath(cacheDir, fixture.manifest.chunks.get(fixture.guidA))}.lock`), false);
    });
  });
});

test('dead-owner locks recover promptly in legacy and host-aware formats', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    let requests = 0;
    await withServer((request, response) => {
      requests += 1;
      response.writeHead(200);
      response.end(fixture.chunkA);
    }, async (base) => {
      for (const legacy of [true, false]) {
        const child = spawn(process.execPath, ['-e', 'process.exit(0)'], { stdio: 'ignore' });
        await new Promise((resolve, reject) => {
          child.once('error', reject);
          child.once('exit', (code) => code === 0 ? resolve() : reject(new Error(`child exited ${code}`)));
        });
        const variantRoot = path.join(root, legacy ? 'legacy' : 'host-aware');
        const cacheDir = path.join(variantRoot, 'cache');
        const lockPath = `${chunkObjectPath(cacheDir, fixture.manifest.chunks.get(fixture.guidA))}.lock`;
        await fsp.mkdir(path.dirname(lockPath), { recursive: true });
        const host = encodeURIComponent(os.hostname() || 'unknown-host');
        const token = legacy
          ? `${child.pid}:${Date.now()}:interrupted-owner`
          : `${child.pid}:${host}:${Date.now()}:interrupted-owner`;
        await fsp.writeFile(lockPath, token);
        const started = Date.now();
        const result = await downloadChunk({
          manifest: fixture.manifest, chunk: fixture.guidA, mirrors: [base], cacheDir,
          retries: 0, lockWaitMs: 3000,
        });
        assert.ok(Date.now() - started < 3000, 'dead owner should be recovered without a stale-age wait');
        assert.equal(result.cached, false);
        assert.deepEqual(await fsp.readFile(result.path), fixture.chunkA);
        assert.equal(fs.existsSync(lockPath), false);
      }
      assert.equal(requests, 2);
    });
  });
});

test('live-owner lock is preserved and lock wait is bounded', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    let requests = 0;
    await withServer((request, response) => {
      requests += 1;
      response.writeHead(200);
      response.end(fixture.chunkA);
    }, async (base) => {
      const cacheDir = path.join(root, 'cache');
      const lockPath = `${chunkObjectPath(cacheDir, fixture.manifest.chunks.get(fixture.guidA))}.lock`;
      await fsp.mkdir(path.dirname(lockPath), { recursive: true });
      const host = encodeURIComponent(os.hostname() || 'unknown-host');
      const token = `${process.pid}:${host}:${Date.now()}:live-owner`;
      await fsp.writeFile(lockPath, token);
      const started = Date.now();
      await assert.rejects(
        downloadChunk({
          manifest: fixture.manifest, chunk: fixture.guidA, mirrors: [base], cacheDir,
          retries: 0, lockWaitMs: 150,
        }),
        /Timed out waiting for object lock.*state live/,
      );
      assert.ok(Date.now() - started < 2000, 'live-owner wait must respect its deadline');
      assert.equal(await fsp.readFile(lockPath, 'utf8'), token, 'live lock must not be deleted');
      assert.equal(requests, 0, 'waiting must not start a duplicate download');
    });
  });
});

test('cache statistics and safe temporary-file cleanup', async () => {
  const fixture = makeFixture();
  await withTemp(async (root) => {
    const cacheDir = path.join(root, 'cache');
    const outputDir = path.join(root, 'output');
    const chunkPath = chunkObjectPath(cacheDir, fixture.manifest.chunks.get(fixture.guidA));
    const filePath = fileObjectPath(cacheDir, fixture.manifest.files[0]);
    await fsp.mkdir(path.dirname(chunkPath), { recursive: true });
    await fsp.mkdir(path.dirname(filePath), { recursive: true });
    await fsp.writeFile(chunkPath, fixture.chunkA);
    await fsp.writeFile(filePath, fixture.file1);
    await fsp.writeFile(`${chunkPath}.part`, Buffer.from('partial'));
    await fsp.writeFile(`${chunkPath}.lock`, Buffer.from('lock'));
    const past = new Date(Date.now() - 5000);
    await fsp.utimes(`${chunkPath}.part`, past, past);
    await fsp.utimes(`${chunkPath}.lock`, past, past);
    const stats = await getCacheStats({ cacheDir });
    assert.equal(stats.chunkObjects, 1);
    assert.equal(stats.fileObjects, 1);
    assert.equal(stats.temporaryFiles, 2);
    const dryRun = await cleanupCache({ cacheDir, olderThanMs: 0, dryRun: true });
    assert.equal(dryRun.candidateFiles, 2);
    assert.equal(dryRun.removedFiles, 0);
    assert.equal(fs.existsSync(`${chunkPath}.part`), true);
    const cleaned = await cleanupCache({ cacheDir, olderThanMs: 0 });
    assert.equal(cleaned.removedFiles, 2);
    assert.equal(fs.existsSync(chunkPath), true);
    assert.equal(fs.existsSync(filePath), true);
    const outputPart = path.join(outputDir, 'docs/readme.txt.part');
    await fsp.mkdir(path.dirname(outputPart), { recursive: true });
    await fsp.writeFile(outputPart, 'partial');
    await fsp.utimes(outputPart, past, past);
    const outputCleanup = await cleanupInstallParts({ manifest: fixture.manifest, outputDir, olderThanMs: 0 });
    assert.equal(outputCleanup.removedFiles, 1);
    assert.equal(fs.existsSync(outputPart), false);
    const probe = await probeMaterialization({ cacheDir, outputDir });
    assert.equal(typeof probe.reflink, 'boolean');
    assert.equal(typeof probe.hardlink, 'boolean');
    assert.equal(probe.copy, true);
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
