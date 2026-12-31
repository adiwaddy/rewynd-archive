'use strict';

const crypto = require('node:crypto');
const fs = require('node:fs');
const { execFileSync } = require('node:child_process');
const path = require('node:path');

const COMPATIBILITY_CLIENT = 'ec684b8caddf4013849166972d1ca549:e1f31c211f28413186262d37a13fc1d0';
const COMPATIBILITY_PASSWORD = 'RewyndFN';
const HARDWARE_PREFIX = 'RewyndHQLauncher-HWID:';

function integer(value, maximum, label) {
  if (!Number.isSafeInteger(value) || value <= 0 || value > maximum) throw new Error(`${label} is invalid.`);
  return value;
}

function hardwareIdFromMachineGuid(machineGuid) {
  const value = String(machineGuid ?? '').trim().toLowerCase();
  if (!value) throw new Error('The Engine hardware identity is unavailable.');
  return crypto.createHash('sha256').update(`${HARDWARE_PREFIX}${value}`, 'utf8').digest('hex');
}

function machineGuidFromRegistry(value) {
  const text = String(value ?? '');
  const match = /"MachineGuid"\s*=\s*"([^"]+)"|MachineGuid\s+REG_SZ\s+(\S+)/i.exec(text);
  return (match?.[1] || match?.[2] || '').trim() || null;
}

async function hostHardwareId({ platform = process.platform, prefixDir, readFileImpl = fs.promises.readFile, execFileSyncImpl = execFileSync } = {}) {
  let machineGuid;
  if (platform === 'darwin') {
    if (typeof prefixDir !== 'string' || !prefixDir) throw new Error('The Wine prefix is required for the Engine hardware identity.');
    for (const identityPath of ['/etc/machine-id', '/var/lib/dbus/machine-id']) {
      try {
        const identity = String(await readFileImpl(identityPath, 'utf8')).trim().toLowerCase();
        if (identity.length >= 16) {
          machineGuid = `linux:${identity}`;
          break;
        }
      } catch { /* MachineIdentity.Read falls through to the Wine registry. */ }
    }
    if (!machineGuid) {
      const registry = await readFileImpl(path.join(prefixDir, 'system.reg'), 'utf8');
      if (Buffer.byteLength(registry) > 32_000_000) throw new Error('The Wine registry is unexpectedly large.');
      machineGuid = machineGuidFromRegistry(registry);
    }
  } else if (platform === 'win32') {
    const output = execFileSyncImpl('reg', ['query', 'HKLM\\SOFTWARE\\Microsoft\\Cryptography', '/v', 'MachineGuid', '/reg:64'], {
      encoding: 'utf8',
      timeout: 10_000,
    });
    machineGuid = machineGuidFromRegistry(output);
  } else {
    throw new Error('The Engine hardware identity is available on macOS and Windows.');
  }
  if (!machineGuid) throw new Error('The Engine hardware identity is unavailable.');
  return hardwareIdFromMachineGuid(machineGuid);
}

function profileOf(body) {
  const changes = [...(Array.isArray(body?.profileChanges) ? body.profileChanges : []), ...(Array.isArray(body?.multiUpdate) ? body.multiUpdate : [])];
  for (const change of changes) {
    if (change?.profile?.items && change.profile.stats?.attributes) return change.profile;
  }
  throw new Error('The Athena profile was not present in the MCP response.');
}

function lockerProjection(profile, build) {
  const attributes = profile.stats.attributes;
  const items = Object.entries(profile.items).filter(([, item]) => /^AthenaCharacter:/i.test(String(item?.templateId))).map(([itemId, item]) => ({
    itemId,
    templateId: item.templateId,
    favorite: item.attributes?.favorite === 1 || item.attributes?.favorite === true,
    variants: Array.isArray(item.attributes?.variants)
      ? item.attributes.variants.filter((entry) => entry && typeof entry.channel === 'string' && typeof entry.active === 'string' && Array.isArray(entry.owned)).map((entry) => ({
        channel: entry.channel,
        active: entry.active,
        owned: entry.owned.filter((value) => typeof value === 'string'),
      }))
      : [],
  }));
  let lockerItemId = null;
  if (typeof attributes.loadouts?.[0] === 'string') lockerItemId = attributes.loadouts[0];
  if (!lockerItemId || !/^CosmeticLocker:/i.test(String(profile.items[lockerItemId]?.templateId))) {
    lockerItemId = Object.keys(profile.items).find((itemId) => /^CosmeticLocker:cosmeticlocker_athena$/i.test(String(profile.items[itemId]?.templateId))) || null;
  }
  const lockerItemIdIsValid = lockerItemId !== null && /^CosmeticLocker:/i.test(String(profile.items[lockerItemId]?.templateId));
  return {
    build,
    accountId: profile.accountId,
    equippedItemId: typeof attributes.favorite_character === 'string' ? attributes.favorite_character : '',
    lockerItemId: lockerItemIdIsValid ? lockerItemId : null,
    items,
  };
}

function jsonResponse(response) {
  return response.text().then(async (text) => {
    if (text.length > 16_000_000) return { ok: false, code: 'engine-locker-response', error: 'The Locker response is unexpectedly large.' };
    let body;
    try { body = JSON.parse(text); } catch (error) {
      return { ok: false, code: 'engine-locker-response', error: `The Locker service returned invalid data: ${error.message || error}` };
    }
    if (!response.ok) return { ok: false, code: 'engine-locker-request', status: response.status, error: body?.errorMessage || body?.error || `The Locker service returned HTTP ${response.status}.` };
    return { ok: true, data: body };
  });
}

async function fetchHostJson({ port, route, method = 'POST', headers = {}, body, fetchImpl, signal }) {
  try {
    const response = await fetchImpl(`http://127.0.0.1:${port}${route}`, {
      method,
      headers,
      body: body === undefined ? undefined : typeof body === 'string' ? body : JSON.stringify(body),
      signal,
    });
    return await jsonResponse(response);
  } catch (error) {
    return {
      ok: false,
      code: signal?.aborted ? 'engine-locker-cancelled' : 'engine-locker-offline',
      error: `The local Locker service is unavailable: ${error?.message || error}`,
    };
  }
}

async function hostLockerSession(options) {
  let port;
  let build;
  let player;
  let hardwareId;
  try {
    port = integer(options.port ?? 8640, 65_535, 'The local backend port');
    build = integer(options.build, 2_147_483_647, 'The installed build changelist');
    player = String(options.player ?? '').trim();
    if (!player || player.length > 64) throw new Error('The saved Engine player is invalid.');
    hardwareId = options.hardwareId || await hostHardwareId(options);
  } catch (error) {
    return { ok: false, code: 'engine-locker-identity', error: error.message || String(error) };
  }
  const auth = await fetchHostJson({
    port,
    route: '/account/api/oauth/token',
    headers: {
      authorization: `Basic ${Buffer.from(COMPATIBILITY_CLIENT, 'utf8').toString('base64')}`,
      'content-type': 'application/x-www-form-urlencoded',
      'x-rewyndhq-hardware-id': hardwareId,
      'user-agent': hostUserAgent(options.version || options.branch, build),
      accept: 'application/json',
    },
    body: new URLSearchParams({ grant_type: 'password', username: player, password: COMPATIBILITY_PASSWORD }).toString(),
    fetchImpl: options.fetchImpl || globalThis.fetch,
    signal: options.signal,
  });
  if (!auth.ok) return auth;
  const token = auth.data?.access_token;
  const accountId = auth.data?.account_id;
  if (typeof token !== 'string' || !token || typeof accountId !== 'string' || !accountId) return { ok: false, code: 'engine-locker-auth', error: 'The local account sign-in did not return a usable session.' };
  return { ok: true, session: { ...options, port, build, token, accountId } };
}

function hostUserAgent(version, build) {
  const raw = String(version ?? '').replace(/\+\+Fortnite\+/gi, '').replace(/[\r\n]/g, '').slice(0, 80);
  const branch = raw ? raw.startsWith('Release-') ? raw : `Release-${raw}` : 'Cert';
  return `Fortnite/++Fortnite+${branch}-CL-${build} Windows/10.0.19045.1.256.64bit`;
}

async function queryHostLocker(session) {
  const result = await fetchHostJson({
    ...session,
    route: `/fortnite/api/game/v2/profile/${encodeURIComponent(session.accountId)}/client/QueryProfile?profileId=athena&rvn=-1`,
    headers: {
      authorization: `Bearer ${session.token}`,
      'user-agent': hostUserAgent(session.version || session.branch, session.build),
      'content-type': 'application/json',
      accept: 'application/json',
    },
    body: '{}',
    fetchImpl: session.fetchImpl || globalThis.fetch,
  });
  if (!result.ok) return result;
  try {
    const profile = profileOf(result.data);
    return { ok: true, data: { ...lockerProjection(profile, session.build), accountId: session.accountId } };
  } catch (error) {
    return { ok: false, code: 'engine-locker-profile', error: error.message || String(error) };
  }
}

async function mcpHostLocker(session, command, body) {
  return fetchHostJson({
    ...session,
    route: `/fortnite/api/game/v2/profile/${encodeURIComponent(session.accountId)}/client/${command}?profileId=athena&rvn=-1`,
    headers: {
      authorization: `Bearer ${session.token}`,
      'user-agent': hostUserAgent(session.version || session.branch, session.build),
      'content-type': 'application/json',
      accept: 'application/json',
    },
    body,
    fetchImpl: session.fetchImpl || globalThis.fetch,
  });
}

function ownedOutfit(projected, itemId) {
  if (typeof itemId !== 'string' || !itemId || itemId.length > 200 || itemId.startsWith('rw-')) {
    throw new Error('Use the Athena item ID from the Locker read, not a catalog ID.');
  }
  const item = projected.items.find((entry) => entry.itemId === itemId);
  if (!item) throw new Error('That outfit is not owned by this account on this exact build.');
  return item;
}

function ownedVariantUpdates(item, requested) {
  if (requested === undefined) return [];
  if (!Array.isArray(requested) || requested.length > 32) throw new Error('The style list is invalid.');
  return requested.map((update) => {
    const current = item.variants.find((entry) => entry.channel === update?.channel);
    if (!current) throw new Error('That style channel is not owned by this outfit.');
    if (typeof update.active !== 'string' || !current.owned.some((value) => value.toLowerCase() === update.active.toLowerCase())) throw new Error('That style is not owned by this outfit.');
    return {
      channel: current.channel,
      active: current.owned.find((value) => value.toLowerCase() === update.active.toLowerCase()),
    };
  });
}

async function readHostLocker(options) {
  const session = await hostLockerSession(options);
  if (!session.ok) return session;
  return queryHostLocker(session.session);
}

async function writeHostLocker({ change, ...options }) {
  const session = await hostLockerSession(options);
  if (!session.ok) return session;
  const current = await queryHostLocker(session.session);
  if (!current.ok) return current;
  let command;
  let body;
  let verify;
  try {
    if (!change || typeof change !== 'object' || Array.isArray(change)) throw new Error('Choose a Locker action.');
    const item = ownedOutfit(current.data, change.itemId);
    if (change.action === 'favorite') {
      if (typeof change.favorite !== 'boolean') throw new Error('The favorite switch must be true or false.');
      command = 'SetItemFavoriteStatus';
      body = { targetItemId: item.itemId, bFavorite: change.favorite };
      verify = (next) => next.items.find((entry) => entry.itemId === item.itemId)?.favorite === change.favorite;
    } else if (change.action === 'equip') {
      const variants = ownedVariantUpdates(item, change.variants);
      if (current.data.lockerItemId) {
        command = 'SetCosmeticLockerSlot';
        body = { lockerItem: current.data.lockerItemId, category: 'Character', itemToSlot: item.itemId, slotIndex: 0, variantUpdates: variants };
      } else {
        command = 'EquipBattleRoyaleCustomization';
        body = { slotName: 'Character', itemToSlot: item.itemId, indexWithinSlot: 0, variantUpdates: variants };
      }
      verify = (next) => next.equippedItemId === item.itemId
        && variants.every((update) => next.items.find((entry) => entry.itemId === item.itemId)?.variants.find((entry) => entry.channel === update.channel)?.active === update.active);
    } else {
      throw new Error('Choose favorite or equip.');
    }
  } catch (error) {
    return { ok: false, code: 'engine-locker-change', error: error.message || String(error) };
  }
  const mutation = await mcpHostLocker(session.session, command, body);
  if (!mutation.ok) return mutation;
  const next = await queryHostLocker(session.session);
  if (!next.ok) return next;
  if (!verify(next.data)) return { ok: false, code: 'engine-locker-not-committed', error: 'The game did not confirm the Locker change. Refresh and try again.' };
  return { ok: true, data: next.data };
}

module.exports = {
  hardwareIdFromMachineGuid,
  hostHardwareId,
  hostUserAgent,
  lockerProjection,
  machineGuidFromRegistry,
  readHostLocker,
  writeHostLocker,
};
