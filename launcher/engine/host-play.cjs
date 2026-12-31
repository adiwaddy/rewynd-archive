'use strict';

const fs = require('node:fs/promises');
const path = require('node:path');

function hostPlayResultPaths({ platform = process.platform, userData, packageRoot, fileName }) {
  if (typeof fileName !== 'string' || !/^[\w.-]+\.json$/.test(fileName) || path.basename(fileName) !== fileName) throw new Error('The host result filename is invalid.');
  if (platform === 'darwin') {
    if (typeof packageRoot !== 'string' || !path.posix.isAbsolute(packageRoot)) throw new Error('The Wine package path is invalid.');
    return {
      resultPath: path.posix.join(packageRoot, 'host-play', fileName),
      hostResultPath: path.win32.join('C:\\Rewynd', 'host-play', fileName),
    };
  }
  const native = platform === 'win32' ? path.win32 : path;
  if (typeof userData !== 'string' || !native.isAbsolute(userData)) throw new Error('The launcher data path is invalid.');
  const resultPath = native.join(userData, 'host-play', fileName);
  return { resultPath, hostResultPath: resultPath };
}

function selectHostBuild(settings, eraId, buildEraId) {
  if (typeof buildEraId !== 'function') throw new TypeError('selectHostBuild requires buildEraId');
  if (!settings || !Array.isArray(settings.Library) || typeof settings.BuildPath !== 'string') return null;
  return settings.Library.find((entry) => settings.BuildPath === entry?.Root && buildEraId(entry) === eraId) || null;
}

function hostPlayArguments({ root, changelist, resultPath }) {
  if (typeof root !== 'string' || root.length < 3 || root.length > 4096 || /[\0\r\n]/.test(root)) throw new Error('The installed season path is invalid.');
  if (!Number.isSafeInteger(changelist) || changelist <= 0 || changelist > 2_147_483_647) throw new Error('The installed season changelist is invalid.');
  if (typeof resultPath !== 'string' || (!path.win32.isAbsolute(resultPath) && !path.posix.isAbsolute(resultPath)) || resultPath.includes('\0')) throw new Error('The host result path is invalid.');
  return ['--host-play', `--host-build=${root}`, `--host-changelist=${changelist}`, `--host-result=${resultPath}`];
}

async function waitForHostResult(resultPath, { timeoutMs = 180_000, pollMs = 250, signal } = {}) {
  const startedAt = Date.now();
  while (Date.now() - startedAt <= timeoutMs) {
    if (signal?.aborted) return { ok: false, state: 'cancelled', error: 'Season launch was cancelled.' };
    let result;
    try {
      result = JSON.parse(await fs.readFile(resultPath, 'utf8'));
    } catch { /* the host atomically creates/replaces the result */ }
    if (result?.protocol === 'rewynd-host-play/v1' && typeof result.state === 'string') {
      if (result.state === 'started' && Number.isSafeInteger(result.processId) && result.processId > 0) return { ok: true, ...result };
      if (result.state === 'failed' || result.state === 'exited') {
        return { ok: false, ...result, error: result.error || (result.state === 'exited' ? 'The game closed before startup finished.' : 'The game host could not start this season.') };
      }
    }
    await new Promise((resolve) => setTimeout(resolve, pollMs));
  }
  return { ok: false, state: 'timeout', error: 'The game host did not report a started game in time. Check the host result before trying again.' };
}

module.exports = {
  hostPlayArguments,
  hostPlayResultPaths,
  selectHostBuild,
  waitForHostResult,
};
