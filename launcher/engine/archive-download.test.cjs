'use strict';

const assert = require('node:assert/strict');
const fs = require('node:fs/promises');
const os = require('node:os');
const path = require('node:path');
const zlib = require('node:zlib');
const test = require('node:test');

const {
  PIECE_SIZE,
  readBuildCatalog,
  archivePaths,
  completedArchiveBytes,
  archiveStatus,
  downloadArchive,
  extractArchive,
  sevenZipExecutable,
  crc32,
  verifyExtractedFiles,
} = require('./archive-download.cjs');
const {
  FULL_SEASON_PACKAGE_CONTRACT,
  planFullSeasonPackage,
  installFullSeasonPackage,
} = require('./season-package.cjs');

async function temporary(run) {
  const dir = await fs.mkdtemp(path.join(os.tmpdir(), 'rewynd-archive-test-'));
  try { return await run(dir); }
  finally { await fs.rm(dir, { recursive: true, force: true }); }
}

function rangeResponse(build, start, end, data) {
  return {
    status: 206,
    headers: { etag: build.etag, 'content-range': `bytes ${start}-${end}/${build.size}` },
    data,
  };
}

test('reads the signed Engine catalog shape and computes honest installed sizes', () => {
  const builds = readBuildCatalog(zlib.gzipSync(JSON.stringify({ archives: [{ changelist: 13498980, files: ['12|crc|a', '7|crc|b'] }] })));
  assert.equal(builds[0].changelist, 13498980);
  assert.equal(builds[0].installedSize, 19);
});

test('piece progress is exact and tied to archive identity', () => {
  const build = { size: PIECE_SIZE + 11, etag: 'one' };
  const saved = { Etag: 'one', Size: build.size, PieceSize: PIECE_SIZE, Done: [1, 0] };
  assert.equal(completedArchiveBytes(build, saved), PIECE_SIZE);
  assert.equal(completedArchiveBytes(build, { ...saved, Done: [1, 1] }), build.size);
  assert.equal(completedArchiveBytes(build, { ...saved, Etag: 'changed' }), 0);
  assert.equal(completedArchiveBytes(build, { ...saved, Done: [1] }), 0);
});

test('archive download resumes completed ranges after interruption', async () => {
  await temporary(async (dir) => {
    const build = { url: 'https://builds.example/windows-12.61.zip', size: PIECE_SIZE + 3, etag: 'archive-one' };
    const first = Buffer.alloc(PIECE_SIZE, 1);
    const second = Buffer.alloc(3, 2);
    const controller = new AbortController();
    let calls = 0;
    const request = async (_build, start, end) => {
      calls += 1;
      if (start === 0 && end === 0) return rangeResponse(build, 0, 0, Buffer.alloc(1));
      if (start === 0) return rangeResponse(build, start, end, first);
      controller.abort();
      throw Object.assign(new Error('paused'), { name: 'AbortError' });
    };
    await assert.rejects(downloadArchive({ build, outputDir: dir, signal: controller.signal, request, concurrency: 1 }), { name: 'AbortError' });
    const status = await archiveStatus(dir, build);
    assert.equal(status.completedBytes, PIECE_SIZE);

    const callsAfterResume = [];
    const resumed = await downloadArchive({
      build,
      outputDir: dir,
      concurrency: 1,
      request: async (_build, start, end) => {
        callsAfterResume.push([start, end]);
        if (start === 0 && end === 0) return rangeResponse(build, 0, 0, Buffer.alloc(1));
        return rangeResponse(build, start, end, start === 0 ? first : second);
      },
    });
    assert.equal(resumed.completedBytes, build.size);
    assert.equal(resumed.archiveComplete, true);
    assert.equal(callsAfterResume.filter(([start]) => start === 0).length, 1, 'only the probe should revisit byte zero');
    const archive = await fs.readFile(archivePaths(dir, build).archive);
    assert.deepEqual(archive, Buffer.concat([first, second]));
    assert.equal(calls > 2, true);
  });
});

test('archive download rejects a changed server archive instead of mixing bytes', async () => {
  await temporary(async (dir) => {
    const build = { url: 'https://builds.example/windows-12.61.zip', size: 4, etag: 'expected' };
    await assert.rejects(downloadArchive({
      build,
      outputDir: dir,
      request: async () => ({ status: 206, headers: { etag: 'different', 'content-range': 'bytes 0-0/4' }, data: Buffer.alloc(1) }),
    }), /changed on the server/);
    assert.equal((await archiveStatus(dir, build)).completedBytes, 0);
  });
});

test('packaged extraction uses the real unpacked 7zip executable', async () => {
  await temporary(async (dir) => {
    const family = process.platform === 'darwin' ? 'mac' : process.platform === 'win32' ? 'win' : null;
    assert.ok(family, 'the release test runs on a supported desktop platform');
    const executable = path.join(dir, '7zip-bin', family, process.arch, process.platform === 'win32' ? '7za.exe' : '7za');
    await fs.mkdir(path.dirname(executable), { recursive: true });
    await fs.writeFile(executable, 'fixture');
    assert.equal(sevenZipExecutable(dir), executable);
    assert.ok((await fs.stat(executable)).mode & 0o100, 'the packaged extractor is executable');
    assert.equal(sevenZipExecutable(path.join(dir, 'missing')), require('7zip-bin').path7za);
    if (process.platform !== 'win32') assert.ok((await fs.stat(require('7zip-bin').path7za)).mode & 0o100, 'the development extractor is executable');
  });
});

test('archive preparation moves only a complete game client into the season library', async () => {
  await temporary(async (dir) => {
    const build = {
      changelist: 13498980, root: '12.61-CL-13498980/Fortnite/', installedSize: 12, size: 1,
      files: [`12|${crc32(Buffer.alloc(12))}|FortniteGame/client.bin`],
    };
    let calls = 0;
    const result = await extractArchive({
      build,
      outputDir: dir,
      archivePath: archivePaths(dir, { ...build, url: 'https://builds.example/windows-12.61.zip' }).archive,
      sevenZipPath: path.join(dir, 'missing-7za'),
      runner: async (_command, _args, { signal }) => {
        calls += 1;
        assert.equal(signal?.aborted, undefined);
        if (calls === 1) {
          await fs.writeFile(path.join(dir, 'Downloads', 'unpacking-13498980', 'outer.7z'), Buffer.alloc(1));
          return;
        }
        const root = path.join(dir, 'Downloads', 'unpacking-13498980', '12.61-CL-13498980', 'Fortnite');
        await fs.mkdir(path.join(root, 'FortniteGame'), { recursive: true });
        await fs.mkdir(path.join(root, 'Engine'), { recursive: true });
        await fs.writeFile(path.join(root, 'FortniteGame', 'client.bin'), Buffer.alloc(12));
      },
    });
    assert.equal(calls, 2, 'nested season archives are unpacked in the same install task');
    assert.equal(result.target, path.join(dir, 'Builds', 'Chapter 2 Season 2'));
    assert.equal((await fs.stat(path.join(result.target, 'FortniteGame', 'client.bin'))).size, 12);
    assert.equal(result.installBytes, 12);
  });
});

test('archive preparation refuses an incomplete extraction', async () => {
  await temporary(async (dir) => {
    const build = {
      changelist: 13498980, root: '12.61-CL-13498980/Fortnite/', installedSize: 1,
      files: ['1|00000000|FortniteGame/client.bin'],
    };
    await assert.rejects(extractArchive({
      build,
      outputDir: dir,
      archivePath: path.join(dir, 'archive.zip'),
      runner: async () => {},
    }), /game archive|complete game client/);
    assert.equal(await fs.stat(path.join(dir, 'Builds', 'Chapter 2 Season 2')).catch(() => null), null);
  });
});

test('extracted season files must all match the catalog, not only the launcher executable', async () => {
  await temporary(async (dir) => {
    const relative = 'FortniteGame/Binaries/Win64/FortniteLauncher.exe';
    const executable = path.join(dir, relative);
    await fs.mkdir(path.dirname(executable), { recursive: true });
    await fs.writeFile(executable, 'tiny');
    const build = { installedSize: 4, files: [`4|${crc32(Buffer.from('tiny'))}|${relative}`] };
    const progress = [];
    const verified = await verifyExtractedFiles(dir, build, { onProgress: (event) => progress.push(event) });
    assert.deepEqual(verified, { verifiedFiles: 1, verifiedBytes: 4 });
    assert.equal(progress.at(-1).type, 'archive-verify-progress');

    await fs.writeFile(executable, 'tiny'.padStart(5, 'x'));
    await assert.rejects(verifyExtractedFiles(dir, build), /wrong size/);
    await fs.writeFile(executable, 'Tiny');
    await assert.rejects(verifyExtractedFiles(dir, build), /integrity check/);
    await fs.rm(executable);
    await assert.rejects(verifyExtractedFiles(dir, build), /missing/);
  });
});

test('12.61 full season package includes client and historical content in one plan', async () => {
  await temporary(async (dir) => {
    const build = {
      url: 'https://builds.example/windows-12.61.zip', size: 4, etag: 'tiny',
      changelist: 13498980, root: '12.61-CL-13498980/Fortnite/', installedSize: 4,
      files: [`4|${crc32(Buffer.from('tiny'))}|FortniteGame/Binaries/Win64/FortniteLauncher.exe`],
    };
    const plan = await planFullSeasonPackage({
      archiveBuild: build,
      outputDir: dir,
      enginePackageRoot: path.join(__dirname, '..', '..', 'engine', 'package'),
    });
    assert.equal(plan.contract, FULL_SEASON_PACKAGE_CONTRACT);
    assert.equal(plan.changelist, 13498980);
    assert.equal(plan.content.liveEvent.id, 'theDevice1261');
    assert.equal(plan.content.ltm.id, 'theDevice');
    assert.equal(plan.content.networkBytes, 0, 'historical content must not be a separate download');
    assert.equal(plan.totalBytes, build.size + build.size + build.installedSize + plan.content.totalBytes);
    assert.equal(plan.completedBytes, plan.content.totalBytes);

    const events = [];
    const result = await installFullSeasonPackage({
      plan,
      concurrency: 1,
      archiveRequest: async (_build, start, end) => rangeResponse(build, start, end, Buffer.from([1, 2, 3, 4]).subarray(start, end + 1)),
      archiveRunner: async () => {
        const root = path.join(dir, 'Downloads', 'unpacking-13498980', '12.61-CL-13498980', 'Fortnite');
        await fs.mkdir(path.join(root, 'FortniteGame', 'Binaries', 'Win64'), { recursive: true });
        await fs.mkdir(path.join(root, 'Engine'));
        await fs.writeFile(path.join(root, 'FortniteGame', 'Binaries', 'Win64', 'FortniteLauncher.exe'), 'tiny');
      },
      onProgress: (event) => events.push(event),
    });
    assert.equal(result.ready, true);
    assert.equal(result.registration.Changelist, 13498980);
    assert.equal(result.registration.EraId, 12);
    assert.equal(result.registration.LiveEvent, 'theDevice1261');
    assert.equal(result.registration.LiveEventPlaylist, 'theDevice');
    assert.equal(result.registration.SeasonPackageContentSha256, plan.content.sha256);
    assert.equal(result.marker.changelist, 13498980);
    assert.equal(result.marker.content.ltm, 'theDevice');
    assert.equal(events.at(-1).type, 'full-season-complete');
    assert.equal(events.at(-1).completedBytes, plan.totalBytes);
    assert.equal(events.at(-1).networkBytes, 4);
    assert.ok(events.every((event) => event.totalBytes === plan.totalBytes));
    assert.ok(events.every((event, index) => index === 0 || event.completedBytes >= events[index - 1].completedBytes));
    assert.equal(await fs.stat(path.join(result.clientResult.extraction.target, plan.launchExe)).then((stats) => stats.size > 0), true);
  });
});
