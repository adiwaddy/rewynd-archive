'use strict';

function positiveInteger(value, maximum, label) {
  if (!Number.isSafeInteger(value) || value <= 0 || value > maximum) throw new Error(`${label} is invalid.`);
  return value;
}

function eventPort(value = 8640) {
  return positiveInteger(value, 65_535, 'The local backend port');
}

function eventBuild(value) {
  return positiveInteger(value, 2_147_483_647, 'The installed build changelist');
}

function eventChange(body, current) {
  if (!body || typeof body !== 'object' || Array.isArray(body)) throw new Error('Choose an event control.');
  const actions = ['on', 'event', 'ltm', 'ltmOptions'].filter((key) => body[key] !== undefined);
  if (actions.length !== 1) throw new Error('Choose exactly one event control.');
  const build = eventBuild(body.build);
  if (current.build !== build) throw new Error('The event answer belongs to a different build.');
  if (body.on !== undefined) {
    if (typeof body.on !== 'boolean') throw new Error('The event switch must be true or false.');
    return { build, on: body.on };
  }
  if (body.event !== undefined) {
    const event = current.events.find((entry) => entry?.id === body.event);
    if (!event) throw new Error('That event is not supported by this exact build.');
    if (typeof body.mode !== 'string') throw new Error('Choose an event schedule.');
    if (body.mode === 'now') {
      if (event.now !== true) throw new Error('This event cannot start now.');
    } else if (!Array.isArray(event.modes) || !event.modes.includes(body.mode)) {
      throw new Error('That schedule is not supported by this event.');
    }
    if (body.mode === 'custom' && !Number.isFinite(Date.parse(body.startAt))) throw new Error('Choose a valid event start time.');
    return {
      build,
      event: body.event,
      mode: body.mode,
      ...(body.startAt !== undefined ? { startAt: body.startAt } : {}),
    };
  }
  if (body.ltmOptions !== undefined) {
    const options = body.ltmOptions;
    if (!options || typeof options !== 'object' || Array.isArray(options)) throw new Error('Choose real LTM options.');
    const keys = Object.keys(options);
    if (!keys.length || keys.some((key) => !['originalDates', 'allGameModes'].includes(key)) || keys.some((key) => typeof options[key] !== 'boolean')) {
      throw new Error('LTM options must set originalDates or allGameModes to true or false.');
    }
    return { build, ltmOptions: Object.fromEntries(keys.map((key) => [key, options[key]])) };
  }
  if (!body.ltm || typeof body.ltm !== 'object' || Array.isArray(body.ltm)) throw new Error('Choose a real LTM.');
  const id = body.ltm.id;
  const mode = current.ltms.list.find((entry) => entry?.id === id);
  if (!mode) throw new Error('That LTM is not supported by this exact build.');
  if (typeof body.ltm.enabled !== 'boolean') throw new Error('The LTM switch must be true or false.');
  if (mode.canSet !== true) {
    throw new Error(mode.eventOnly === true
      ? 'This playlist follows its real event schedule.'
      : 'This switch has no effect while Original dates or All game modes is enabled.');
  }
  return { build, ltm: { id, enabled: body.ltm.enabled } };
}

async function eventResponse(response, build) {
  let body;
  try {
    const text = await response.text();
    if (text.length > 4_000_000) throw new Error('The event response is unexpectedly large.');
    body = JSON.parse(text);
  } catch (error) {
    return { ok: false, code: 'engine-event-response', error: `The local event service returned invalid data: ${error.message || error}` };
  }
  if (!response.ok) return { ok: false, code: 'engine-event-request', status: response.status, error: body?.errorMessage || body?.error || `The event service returned HTTP ${response.status}.` };
  if (body?.build !== build || !Array.isArray(body.events) || !Array.isArray(body.ltms?.list)
    || typeof body.ltms.originalDates !== 'boolean' || typeof body.ltms.allGameModes !== 'boolean') {
    return { ok: false, code: 'engine-event-contract-required', error: 'The installed Engine needs the build-scoped event contract. Verify or update it before changing events.' };
  }
  return { ok: true, data: body };
}

async function requestHostEvents({ port = 8640, build, body, fetchImpl = globalThis.fetch, signal }) {
  if (typeof fetchImpl !== 'function') throw new TypeError('requestHostEvents requires fetch');
  const requiredPort = eventPort(port);
  const requiredBuild = eventBuild(build);
  const url = `http://127.0.0.1:${requiredPort}/admin/api/launcher/events?build=${requiredBuild}`;
  let response;
  try {
    response = await fetchImpl(url, {
      method: body ? 'POST' : 'GET',
      headers: body ? { 'content-type': 'application/json', accept: 'application/json' } : { accept: 'application/json' },
      body: body ? JSON.stringify({ ...body, build: requiredBuild }) : undefined,
      signal,
    });
  } catch (error) {
    return {
      ok: false,
      code: signal?.aborted ? 'engine-events-cancelled' : 'engine-events-offline',
      error: `The local event service is unavailable: ${error?.message || error}`,
    };
  }
  return eventResponse(response, requiredBuild);
}

async function readHostEvents(options) {
  const result = await requestHostEvents({ ...options, body: undefined });
  return result.ok ? { ok: true, data: result.data } : result;
}

async function writeHostEvents({ change, ...options }) {
  const current = await readHostEvents(options);
  if (!current.ok) return current;
  let body;
  try {
    body = eventChange({ ...change, build: eventBuild(options.build) }, current.data);
  } catch (error) {
    return { ok: false, code: 'event-not-supported', error: error.message || String(error) };
  }
  return requestHostEvents({ ...options, body });
}

module.exports = {
  eventChange,
  readHostEvents,
  requestHostEvents,
  writeHostEvents,
};
