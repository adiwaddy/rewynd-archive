'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const { eventChange, readHostEvents, writeHostEvents } = require('./host-events.cjs');

function response(body, status = 200) {
  return { ok: status >= 200 && status < 300, status, text: async () => JSON.stringify(body) };
}

const thanos = {
  id: 'infinityGauntlet',
  name: 'Infinity Gauntlet',
  playlistId: 33,
  playlistName: 'Playlist_Carmine',
  canSet: true,
  enabled: false,
  eventOnly: false,
};

const galactus = {
  id: 'galactusEvent1460',
  name: 'The Devourer of Worlds (live event)',
  now: true,
  modes: ['off', 'dates', 'custom'],
};

function current(build = 4072250) {
  return {
    build,
    eventsOn: true,
    events: build === 14786821 ? [galactus] : [],
    ltms: {
      originalDates: false,
      allGameModes: false,
      list: build === 4072250 || build === 4053532 ? [thanos] : [],
    },
  };
}

test('event mutation is bound to exact build capabilities', () => {
  assert.deepEqual(eventChange({ build: 4072250, ltm: { id: 'infinityGauntlet', enabled: true } }, current()), {
    build: 4072250,
    ltm: { id: 'infinityGauntlet', enabled: true },
  });
  assert.throws(() => eventChange({ build: 14786821, ltm: { id: 'infinityGauntlet', enabled: true } }, current(14786821)), /not supported/);
  assert.throws(() => eventChange({ build: 4072250, ltm: { id: 'infinityGauntlet', enabled: 'yes' } }, current()), /true or false/);
  assert.throws(() => eventChange({ build: 4072250, ltm: { id: 'infinityGauntlet', enabled: true } }, {
    ...current(),
    ltms: { ...current().ltms, allGameModes: true, list: [{ ...thanos, canSet: false }] },
  }), /no effect/);
  assert.throws(() => eventChange({ build: 4072250, ltm: { id: 'infinityGauntlet', enabled: true } }, {
    ...current(),
    ltms: { ...current().ltms, list: [{ ...thanos, canSet: false, eventOnly: true }] },
  }), /event schedule/);
});

test('global LTM options are an explicit validated action', () => {
  assert.deepEqual(eventChange({ build: 4072250, ltmOptions: { originalDates: false, allGameModes: false } }, current()), {
    build: 4072250,
    ltmOptions: { originalDates: false, allGameModes: false },
  });
  assert.deepEqual(eventChange({ build: 4072250, ltmOptions: { originalDates: true } }, current()), {
    build: 4072250,
    ltmOptions: { originalDates: true },
  });
  for (const options of [null, [], {}, { other: false }, { originalDates: 'false' }]) {
    assert.throws(() => eventChange({ build: 4072250, ltmOptions: options }, current()), /LTM options|real LTM options/);
  }
  assert.throws(() => eventChange({
    build: 4072250,
    ltmOptions: { originalDates: false },
    ltm: { id: 'infinityGauntlet', enabled: true },
  }, current()), /exactly one/);
});

test('live event controls accept only advertised schedules', () => {
  assert.deepEqual(eventChange({ build: 14786821, event: 'galactusEvent1460', mode: 'now' }, current(14786821)), {
    build: 14786821,
    event: 'galactusEvent1460',
    mode: 'now',
  });
  assert.throws(() => eventChange({ build: 14786821, event: 'galactusEvent1460', mode: 'before' }, current(14786821)), /not supported/);
  assert.throws(() => eventChange({ build: 14786821, event: 'galactusEvent1460', mode: 'custom' }, current(14786821)), /valid event start time/);
  assert.throws(() => eventChange({ build: 14786821, event: 'theDevice1261', mode: 'dates' }, current(14786821)), /not supported/);
  assert.throws(() => eventChange({ build: 14786821, on: true, event: 'galactusEvent1460', mode: 'dates' }, current(14786821)), /exactly one/);
});

test('event read uses loopback and rejects an older incomplete contract', async () => {
  const calls = [];
  const fetchImpl = async (url, options) => {
    calls.push({ url, options });
    return response(current());
  };
  const result = await readHostEvents({ port: 5595, build: 4072250, fetchImpl });
  assert.equal(result.ok, true);
  assert.equal(result.data.ltms.list[0].playlistName, 'Playlist_Carmine');
  assert.equal(calls[0].url, 'http://127.0.0.1:5595/admin/api/launcher/events?build=4072250');
  assert.equal(calls[0].options.method, 'GET');
  assert.equal(calls[0].options.body, undefined);

  const old = await readHostEvents({
    build: 3724489,
    fetchImpl: async () => response({ build: 3724489, events: [] }),
  });
  assert.equal(old.ok, false);
  assert.equal(old.code, 'engine-event-contract-required');

  const oldOptions = await readHostEvents({
    build: 4072250,
    fetchImpl: async () => response({ ...current(), ltms: { list: current().ltms.list } }),
  });
  assert.equal(oldOptions.ok, false);
  assert.equal(oldOptions.code, 'engine-event-contract-required');

  const wrongBuild = await readHostEvents({ build: 4072250, fetchImpl: async () => response(current(14786821)) });
  assert.equal(wrongBuild.code, 'engine-event-contract-required');
});

test('LTM write validates first and sends the real build-scoped payload', async () => {
  const calls = [];
  const fetchImpl = async (url, options) => {
    calls.push({ url, options });
    return response(current());
  };
  const result = await writeHostEvents({
    port: 5595,
    build: 4072250,
    change: { ltm: { id: 'infinityGauntlet', enabled: true } },
    fetchImpl,
  });
  assert.equal(result.ok, true);
  assert.equal(calls.length, 2);
  assert.equal(calls[0].options.method, 'GET');
  assert.equal(calls[1].options.method, 'POST');
  assert.deepEqual(JSON.parse(calls[1].options.body), {
    build: 4072250,
    ltm: { id: 'infinityGauntlet', enabled: true },
  });
});

test('global LTM options write separately before a manual mode can be used', async () => {
  const calls = [];
  const fetchImpl = async (url, options) => {
    calls.push({ url, options });
    if (options.method === 'GET') return response({ ...current(), ltms: { ...current().ltms, originalDates: true, allGameModes: true } });
    return response(current());
  };
  const result = await writeHostEvents({
    port: 5595,
    build: 4072250,
    change: { ltmOptions: { originalDates: false, allGameModes: false } },
    fetchImpl,
  });
  assert.equal(result.ok, true);
  assert.equal(calls.length, 2);
  assert.equal(calls[0].options.method, 'GET');
  assert.equal(calls[1].options.method, 'POST');
  assert.deepEqual(JSON.parse(calls[1].options.body), {
    build: 4072250,
    ltmOptions: { originalDates: false, allGameModes: false },
  });
  assert.equal(Object.hasOwn(JSON.parse(calls[1].options.body), 'ltm'), false);
});

test('event service failures return an honest offline result', async () => {
  const result = await readHostEvents({
    build: 4072250,
    fetchImpl: async () => { throw new Error('connect ECONNREFUSED'); },
  });
  assert.equal(result.ok, false);
  assert.equal(result.code, 'engine-events-offline');
  assert.match(result.error, /ECONNREFUSED/);
});

test('an unsupported Thanos button never reaches the write endpoint', async () => {
  let calls = 0;
  const result = await writeHostEvents({
    build: 14786821,
    change: { ltm: { id: 'infinityGauntlet', enabled: true } },
    fetchImpl: async () => {
      calls += 1;
      return response(current(14786821));
    },
  });
  assert.equal(result.ok, false);
  assert.equal(result.code, 'event-not-supported');
  assert.match(result.error, /not supported/);
  assert.equal(calls, 1, 'only the read request runs');
});
