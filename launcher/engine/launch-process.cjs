'use strict';

const { spawn } = require('node:child_process');

function startFailure(error) {
  return {
    ok: false,
    code: 'engine-start-failed',
    error: `The real Engine could not start: ${String(error?.message || error)}`,
  };
}

/** Resolve only after the operating system accepts the real launcher process. */
function startEngineProcess({ command, args = [], options = {}, spawnImpl = spawn }) {
  return new Promise((resolve) => {
    let child;
    let settled = false;
    const finish = (result) => {
      if (settled) return;
      settled = true;
      resolve(result);
    };
    try {
      child = spawnImpl(command, args, options);
    } catch (error) {
      finish(startFailure(error));
      return;
    }
    if (!child || typeof child.once !== 'function') {
      finish(startFailure(new Error('the process launcher returned no child process')));
      return;
    }
    // A synchronous try/catch does not catch ENOENT and other asynchronous
    // spawn failures. Waiting for spawn/error keeps Play and the local bridge honest.
    child.once('spawn', () => {
      try {
        if (typeof child.unref === 'function') child.unref();
        finish({ ok: true, started: true });
      } catch (error) {
        finish(startFailure(error));
      }
    });
    child.once('error', (error) => finish(startFailure(error)));
  });
}

/** Share identical in-flight Play requests; reject a conflicting era instead of racing settings. */
class EngineLaunchCoordinator {
  constructor() {
    this.pending = null;
    this.eraId = null;
  }

  run(eraId, task) {
    if (this.pending) {
      if (this.eraId !== eraId) {
        return Promise.resolve({
          ok: false,
          code: 'engine-launch-busy',
          error: 'Another season is already opening. Wait for it to finish before changing seasons.',
        });
      }
      return this.pending;
    }
    this.eraId = eraId;
    let tracked;
    tracked = Promise.resolve()
      .then(task)
      .finally(() => {
        if (this.pending === tracked) {
          this.pending = null;
          this.eraId = null;
        }
      });
    this.pending = tracked;
    return tracked;
  }
}

module.exports = {
  EngineLaunchCoordinator,
  startEngineProcess,
};
