'use strict';

const crypto = require('node:crypto');
const fs = require('node:fs');
const path = require('node:path');
const { hostHardwareId } = require('./host-locker.cjs');
const { hostBackendOverview, hostBackendPortCandidates } = require('./host-backend.cjs');

const OAUTH_CLIENT = 'ec684b8caddf4013849166972d1ca549:e1f31c211f28413186262d37a13fc1d0';
const RETRAC_BUILD = '6165369';
const RETRAC_PAK = Object.freeze({
  fileName: 'pakchunkRewyndHQRetrac-WindowsClient_P.pak',
  size: 903420629,
  sha256: '553eaf81f383a1d30e27c30b032cc1e37cc7e0ce647cef33234e984fac0299ce',
});
const PACK_CONTRACTS = Object.freeze({
  retrac: Object.freeze({ ...RETRAC_PAK, build: RETRAC_BUILD }),
});
const CLIENT_EXECUTES = [
  'FortniteLauncher.exe',
  'FortniteClient-Win64-Shipping.exe',
  '../Win32/FortniteClient-Win32-Shipping.exe',
];

function failure(code, error, details = {}) {
  return { ok: false, playable: false, code, error, ...details };
}

function sameRoot(left, right) {
  return String(left || '').replaceAll('/', '\\').replace(/\\+$/, '').toLowerCase()
    === String(right || '').replaceAll('/', '\\').replace(/\\+$/, '').toLowerCase();
}

function selectedBuild(settings) {
  if (!settings || typeof settings !== 'object' || Array.isArray(settings)) return null;
  const current = Array.isArray(settings.Library);
  const builds = current ? settings.Library : Array.isArray(settings.Builds) ? settings.Builds : [];
  const selected = current
    ? builds.find((entry) => sameRoot(entry?.Root || entry?.root || entry?.Path || entry?.path, settings.BuildPath))
    : builds.find((entry) => entry?.Name === settings.SelectedBuild || sameRoot(entry?.Path || entry?.Root, settings.BuildPath));
  if (!selected) return null;
  const root = selected.Root || selected.root || selected.Path || selected.path || '';
  const changelist = Number(selected.Changelist ?? selected.changelist);
  if (!root || !Number.isSafeInteger(changelist) || changelist <= 0) return null;
  return {
    root,
    changelist: String(changelist),
    version: String(selected.Version || selected.version || ''),
    selected: selected,
  };
}

function variantUpdatesFor(entry, styleIndex = -1, buildVariants) {
  if (!entry || !/^AthenaCharacter:/i.test(String(entry.templateId || ''))) throw new Error('Native outfit metadata is invalid.');
  const styles = Array.isArray(entry.styles) ? entry.styles : [];
  const knownBuildStyles = Array.isArray(buildVariants);
  const defaults = (Array.isArray(entry.defaults) ? entry.defaults : []).filter((update) => {
    if (!knownBuildStyles) return true;
    const contract = buildVariants.find((variant) => String(variant?.channel || '').toLowerCase() === String(update?.channel || '').toLowerCase());
    const values = [contract?.default, ...(Array.isArray(contract?.options) ? contract.options : [])].map((value) => String(value || '').toLowerCase());
    return contract && values.includes(String(update?.active || '').toLowerCase());
  });
  if (!Number.isInteger(styleIndex) || styleIndex < -1 || styleIndex >= styles.length) {
    throw new Error('Choose a valid outfit style.');
  }
  const chosen = styleIndex >= 0 ? styles[styleIndex] : null;
  if (chosen && knownBuildStyles) {
    const contract = buildVariants.find((variant) => String(variant?.channel || '').toLowerCase() === String(chosen.channel || '').toLowerCase());
    const values = [contract?.default, ...(Array.isArray(contract?.options) ? contract.options : [])].map((value) => String(value || '').toLowerCase());
    if (!contract || !values.includes(String(chosen.active || '').toLowerCase())) throw new Error('This style is preview-only on the selected game build.');
  }
  const updates = [...defaults, ...(chosen ? [chosen] : [])].map((update) => ({
    channel: String(update?.channel || ''),
    tags: Array.isArray(update?.tags) ? update.tags.map(String) : [],
    active: String(update?.active || ''),
  }));
  const hasBadUpdate = updates.some((update) => (
    !/^[A-Za-z0-9_]{1,64}$/.test(update.channel)
    || !/^[A-Za-z0-9_.-]{1,160}$/.test(update.active)
    || !update.tags.length
    || update.tags.length > 64
    || update.tags.some((tag) => !/^[A-Za-z0-9_.-]{1,160}$/.test(tag))
  ));
  if (hasBadUpdate || updates.length > 16) throw new Error('Native style metadata is invalid.');
  // Updates are addressed by channel. Later entries win, just as they do in MCP.
  const canonical = new Map();
  for (const update of updates) {
    const key = update.channel.toLowerCase();
    const prior = canonical.get(key);
    canonical.set(key, {
      channel: update.channel,
      tags: [...new Set([...(prior?.tags || []), ...update.tags])],
      active: update.active,
    });
  }
  // Some native channels have several independent public choices. Preserve the
  // selected tag while keeping every default tag owned by the profile.
  if (chosen && canonical.has(chosen.channel.toLowerCase())) {
    const merged = canonical.get(chosen.channel.toLowerCase());
    merged.active = chosen.active;
    merged.tags = [...new Set([...merged.tags, ...chosen.tags])];
  }
  return { styleIndex, updates: [...canonical.values()], selected: chosen };
}

function profileFromMcp(answer) {
  if (!answer || typeof answer !== 'object') return null;
  if (answer.errorCode || answer.errorMessage) return null;
  const changes = Array.isArray(answer.profileChanges) ? answer.profileChanges : [];
  for (const change of changes) {
    const profile = change?.profile;
    if (profile && typeof profile === 'object' && profile.items && profile.stats?.attributes) return profile;
  }
  // Some MCP responses return the profile at the top level after a command.
  if (answer.profile?.items && answer.profile?.stats?.attributes) return answer.profile;
  return null;
}

function profileItem(profile, templateId) {
  if (!profile?.items) return null;
  const wanted = String(templateId || '').toLowerCase();
  for (const [itemId, item] of Object.entries(profile.items)) {
    if (String(item?.templateId || '').toLowerCase() === wanted) return { itemId, item };
  }
  return null;
}

function profileConfirmation(profile, entry, expected) {
  const found = profileItem(profile, entry.templateId);
  if (!found) return { confirmed: false, reason: 'owned' };
  const favorite = profile.stats.attributes.favorite_character;
  const favoriteItem = typeof favorite === 'string'
    ? Object.entries(profile.items).find(([itemId]) => itemId.toLowerCase() === favorite.toLowerCase())?.[1]
    : null;
  if (!favoriteItem || String(favoriteItem.templateId || '').toLowerCase() !== String(entry.templateId).toLowerCase()) {
    return { confirmed: false, reason: 'favorite', itemId: found.itemId };
  }
  const variants = Array.isArray(found.item.attributes?.variants) ? found.item.attributes.variants : [];
  for (const expectedUpdate of expected.updates) {
    const actual = variants.find((variant) => String(variant?.channel || '').toLowerCase() === expectedUpdate.channel.toLowerCase());
    if (!actual || String(actual.active || '').toLowerCase() !== expectedUpdate.active.toLowerCase()) {
      return { confirmed: false, reason: 'style', itemId: found.itemId };
    }
  }
  return { confirmed: true, itemId: found.itemId };
}

function selectedStyleOwned(profile, entry, expected) {
  const found = profileItem(profile, entry.templateId);
  if (expected.styleIndex < 0 && expected.updates.length === 0) return { owned: Boolean(found), playable: true };
  if (!found) return { owned: false, playable: false };
  if (expected.updates.length === 0) return { owned: true, playable: true };
  const item = found.item;
  const variants = Array.isArray(item.attributes?.variants) ? item.attributes.variants : [];
  for (const update of expected.updates) {
    const current = variants.find((variant) => String(variant?.channel || '').toLowerCase() === update.channel.toLowerCase());
    if (!current) return { owned: true, playable: false, reason: 'style' };
    const owned = Array.isArray(current.owned) ? current.owned : [];
    const values = [current.active, ...owned].map((value) => String(value || '').toLowerCase());
    if (!values.includes(update.active.toLowerCase())) return { owned: true, playable: false, reason: 'style' };
  }
  return { owned: true, playable: true };
}

async function hashFile(file) {
  const hash = crypto.createHash('sha256');
  const stream = fs.createReadStream(file, { highWaterMark: 1024 * 1024 });
  for await (const chunk of stream) hash.update(chunk);
  return hash.digest('hex');
}

async function verifyPakFile(file, contract = RETRAC_PAK) {
  let stat;
  try { stat = await fs.promises.stat(file); }
  catch { return { ok: false, code: 'custom-pak-required', error: 'Enable the verified custom pak in the real Engine, then retry.' }; }
  if (!stat.isFile() || stat.size !== contract.size) {
    return { ok: false, code: 'custom-pak-invalid', error: 'The custom pak is missing or has the wrong size. Verify it in the real Engine.' };
  }
  let digest;
  try { digest = await hashFile(file); }
  catch { return { ok: false, code: 'custom-pak-unreadable', error: 'The custom pak could not be read. Verify it in the real Engine.' }; }
  if (digest.toLowerCase() !== contract.sha256.toLowerCase()) {
    return { ok: false, code: 'custom-pak-invalid', error: 'The custom pak failed its SHA-256 check. Verify it in the real Engine.' };
  }
  return { ok: true, size: stat.size, sha256: digest.toLowerCase(), mtimeMs: stat.mtimeMs, ctimeMs: stat.ctimeMs };
}

function errorMessage(body, fallback) {
  if (body && typeof body === 'object') {
    const value = body.errorMessage || body.error || body.message;
    if (typeof value === 'string' && value.trim()) return value.trim().slice(0, 500);
  }
  return fallback;
}

function createNativeLocker(options) {
  const {
    settingsPath,
    hostingSettingsPath = '',
    platform = process.platform,
    prefixDir = '',
    windowsPath,
    loadBuildSupport,
    fetch: fetchImpl = globalThis.fetch,
    timeoutMs = 20_000,
    verifyPak = verifyPakFile,
    packContracts = PACK_CONTRACTS,
  } = options || {};
  if (!settingsPath || typeof loadBuildSupport !== 'function' || typeof windowsPath !== 'function' || typeof fetchImpl !== 'function') {
    throw new TypeError('Native locker requires settings, a build-support adapter, Windows paths and fetch.');
  }
  const pakCache = new Map();
  let signIn = null;

  function context() {
    let settings;
    try { settings = JSON.parse(fs.readFileSync(settingsPath, 'utf8')); }
    catch { return failure('engine-settings-required', 'Sign in to the real game host before using the native locker.'); }
    const login = typeof settings.PlayerName === 'string' ? settings.PlayerName.trim() : '';
    if (!login) return failure('engine-profile-required', 'Sign in to the real game host before using the native locker.');
    const build = selectedBuild(settings);
    if (!build) return failure('selected-build-required', 'Select an installed game build in the real Engine before using the native locker.');
    let hosting = {};
    if (hostingSettingsPath) {
      try { hosting = JSON.parse(fs.readFileSync(hostingSettingsPath, 'utf8')); }
      catch { /* the current settings and Engine fallback ports remain valid */ }
    }
    const portCandidates = hostBackendPortCandidates({ ...settings, Backend: hosting.Backend });
    return { ok: true, settings, login, build, portCandidates };
  }

  async function requestJson(baseUrl, route, { method = 'GET', token = '', body = null, headers = {} } = {}) {
    let response;
    try {
      response = await fetchImpl(`${baseUrl}${route}`, {
        method,
        headers: {
          accept: 'application/json',
          ...(token ? { authorization: `Bearer ${token}` } : {}),
          ...(body !== null ? { 'content-type': 'application/json' } : {}),
          ...headers,
        },
        body: body !== null ? JSON.stringify(body) : undefined,
        signal: AbortSignal.timeout(timeoutMs),
      });
    } catch (error) {
      const failureError = new Error(`The real game host is not responding. Start Rewynd Engine and retry. ${error?.name === 'TimeoutError' ? 'The request timed out.' : ''}`.trim());
      failureError.code = 'native-backend-offline';
      throw failureError;
    }
    const text = await response.text();
    let answer = null;
    if (text) {
      try { answer = JSON.parse(text); }
      catch { throw Object.assign(new Error('The real game host returned an unreadable response.'), { code: 'native-response-invalid' }); }
    }
    if (!response.ok || answer?.errorCode || answer?.errorMessage) {
      const error = new Error(errorMessage(answer, `The real game host answered HTTP ${response.status}.`));
      error.code = response.status === 401 ? 'native-auth-expired' : 'native-request-failed';
      error.status = response.status;
      throw error;
    }
    return answer;
  }

  async function resolveBackend(ctx) {
    if (ctx.baseUrl) return;
    for (const port of ctx.portCandidates) {
      const overview = await hostBackendOverview(port, {
        fetchImpl,
        signal: AbortSignal.timeout(timeoutMs),
      });
      if (overview) {
        ctx.baseUrl = `http://127.0.0.1:${port}`;
        ctx.backend = overview;
        return;
      }
    }
    throw Object.assign(new Error('The real game host backend is not running. Start Rewynd Engine, then retry.'), { code: 'native-backend-offline' });
  }

  async function authenticated(ctx) {
    const key = `${ctx.baseUrl}\n${ctx.login}\n${ctx.build.changelist}`;
    if (signIn?.key === key) return signIn;
    const userAgent = `Fortnite/++Fortnite+Release-${ctx.build.version || 'Cert'}-CL-${ctx.build.changelist} Windows/10.0.19045.1.256.64bit`;
    const hardwareId = options.hardwareId || await hostHardwareId({ platform, prefixDir });
    if (!/^[a-f0-9]{64}$/i.test(String(hardwareId))) throw Object.assign(new Error('The Engine hardware identity is invalid.'), { code: 'native-hardware-invalid' });
    const params = new URLSearchParams({ grant_type: 'password', username: ctx.login, password: 'RewyndFN' });
    let response;
    try {
      response = await fetchImpl(`${ctx.baseUrl}/account/api/oauth/token`, {
        method: 'POST',
        headers: {
          accept: 'application/json',
          authorization: `Basic ${Buffer.from(OAUTH_CLIENT).toString('base64')}`,
          'content-type': 'application/x-www-form-urlencoded',
          'user-agent': userAgent,
          'x-rewyndhq-hardware-id': String(hardwareId),
        },
        body: params.toString(),
        signal: AbortSignal.timeout(timeoutMs),
      });
    } catch {
      throw Object.assign(new Error('Start the real game host and its local backend, then retry.'), { code: 'native-backend-offline' });
    }
    const text = await response.text();
    let answer = null;
    try { answer = text ? JSON.parse(text) : null; }
    catch { throw Object.assign(new Error('The game host sign-in response was unreadable.'), { code: 'native-response-invalid' }); }
    if (!response.ok || !answer?.access_token || !answer?.account_id) {
      throw Object.assign(new Error(errorMessage(answer, 'The real game host refused the profile sign-in.')), {
        code: response.ok ? 'native-response-invalid' : 'native-sign-in-failed',
        status: response.status,
      });
    }
    signIn = { key, token: String(answer.access_token), accountId: String(answer.account_id), userAgent };
    return signIn;
  }

  async function queryProfile(ctx, retry = true) {
    const auth = await authenticated(ctx);
    const route = `/fortnite/api/game/v2/profile/${encodeURIComponent(auth.accountId)}/client/QueryProfile?profileId=athena&rvn=-1`;
    try {
      const answer = await requestJson(ctx.baseUrl, route, {
        method: 'POST', token: auth.token, body: {}, headers: { 'user-agent': auth.userAgent },
      });
      const profile = profileFromMcp(answer);
      if (!profile) throw Object.assign(new Error('The Athena profile was missing from the game host response.'), { code: 'native-profile-required' });
      return profile;
    } catch (error) {
      if (retry && error.status === 401) {
        signIn = null;
        return queryProfile(ctx, false);
      }
      throw error;
    }
  }

  async function prepare(request, includeProfile = true) {
    const outfitId = typeof request?.outfitId === 'string' ? request.outfitId : '';
    const entry = options.catalog?.items?.[outfitId];
    if (!entry) return failure('native-outfit-unknown', 'This catalog entry has no verified native outfit. It remains preview-only.', { outfitId });
    const requestedStyle = request?.styleIndex ?? -1;
    try { variantUpdatesFor(entry, requestedStyle); }
    catch (error) { return failure('native-style-invalid', error.message || 'Choose a valid style.', { outfitId }); }
    const ctx = context();
    if (!ctx.ok) return { ...ctx, outfitId };
    let support;
    try { support = await loadBuildSupport(ctx.build.changelist, entry.templateId); }
    catch { return failure('native-build-support-required', 'The installed Engine cannot verify this outfit on the selected build. Verify or update the Engine.', { outfitId, build: ctx.build.changelist }); }
    const supportedId = support?.templateId;
    if (!support?.known || !supportedId || String(supportedId).toLowerCase() !== String(entry.templateId).toLowerCase()) {
      return failure('outfit-build-unsupported', 'This outfit is preview-only on the selected game build.', { outfitId, build: ctx.build.changelist });
    }
    let expected;
    try { expected = variantUpdatesFor(entry, requestedStyle, support.variants); }
    catch (error) { return failure('native-style-invalid', error.message || 'This style is not available on the selected build.', { outfitId, build: ctx.build.changelist }); }
    const nativeRoot = windowsPath(ctx.build.root, { platform, prefixDir });
    if (!nativeRoot) return failure('selected-build-path-invalid', 'The selected build path is not available on this device.', { outfitId, build: ctx.build.changelist });
    const executableExists = CLIENT_EXECUTES.some((relative) => {
      try { return fs.statSync(path.join(nativeRoot, 'FortniteGame', 'Binaries', 'Win64', relative)).isFile(); }
      catch { return false; }
    });
    if (!executableExists) return failure('selected-build-not-installed', 'The selected game build needs its client files before native equip can run.', { outfitId, build: ctx.build.changelist });
    if (entry.pack) {
      const pack = String(entry.pack);
      const contract = packContracts?.[pack];
      if (!contract || String(entry.build) !== String(contract.build) || ctx.build.changelist !== String(contract.build)
        || support.custom?.id !== pack || String(support.custom?.build) !== String(contract.build) || support.custom?.everyone !== true) {
        return failure('custom-build-required', 'This custom outfit requires its exact game build and verified pack support. Select the matching build in the real Engine.', { outfitId, build: ctx.build.changelist, pack });
      }
      const file = path.join(nativeRoot, 'FortniteGame', 'Content', 'Paks', contract.fileName);
      let verified;
      const cached = pakCache.get(file);
      try {
        const stat = await fs.promises.stat(file);
        if (cached && cached.size === stat.size && cached.mtimeMs === stat.mtimeMs && cached.ctimeMs === stat.ctimeMs) verified = cached;
      } catch { /* verifyPak returns the honest missing-pak result */ }
      if (!verified) {
        verified = await verifyPak(file, contract);
        if (verified.ok) pakCache.set(file, verified);
      }
      if (!verified.ok) return { ...verified, outfitId, build: ctx.build.changelist };
    } else if (support.custom) {
      return failure('native-pack-provenance-invalid', 'Native pack provenance does not match this catalog entry.', { outfitId, build: ctx.build.changelist });
    }
    if (!includeProfile) return { ok: true, playable: true, outfitId, build: ctx.build.changelist, entry, expected, ctx, support };
    let profile;
    try {
      await resolveBackend(ctx);
      profile = await queryProfile(ctx);
    }
    catch (error) { return failure(error.code || 'native-profile-failed', error.message || 'The native profile could not be read.', { outfitId, build: ctx.build.changelist }); }
    const ownedItem = profileItem(profile, entry.templateId);
    const style = selectedStyleOwned(profile, entry, expected);
    return {
      ok: true,
      playable: style.playable && (Boolean(ownedItem) || Boolean(entry.pack)),
      owned: Boolean(ownedItem),
      canGrant: Boolean(entry.pack && !ownedItem),
      outfitId,
      build: ctx.build.changelist,
      entry,
      expected,
      ctx,
      support,
      profile,
      ownedItem,
      styleReason: style.reason,
    };
  }

  async function status(request) {
    const prepared = await prepare(request);
    if (!prepared.ok) return prepared;
    const playable = prepared.playable;
    return {
      ok: true,
      playable,
      owned: prepared.owned,
      canGrant: prepared.canGrant,
      outfitId: prepared.outfitId,
      build: prepared.build,
      styleIndex: prepared.expected.styleIndex,
      ...(playable ? {} : {
        code: prepared.styleReason === 'style' ? 'style-not-owned' : 'outfit-not-owned',
        error: prepared.styleReason === 'style'
          ? 'This style is not owned on the native profile. The outfit remains preview-only.'
          : 'This outfit is not owned on the native profile. It remains preview-only.',
      }),
    };
  }

  async function equip(request) {
    const prepared = await prepare(request);
    if (!prepared.ok) return prepared;
    if (!prepared.playable) {
      return failure(
        prepared.styleReason === 'style' ? 'style-not-owned' : 'outfit-not-owned',
        prepared.styleReason === 'style' ? 'The selected style is not owned on the native profile.' : 'The outfit is not owned on the native profile.',
        { outfitId: prepared.outfitId, build: prepared.build },
      );
    }
    const { ctx, entry, expected, support } = prepared;
    let profile = prepared.profile;
    let ownedItem = prepared.ownedItem;
    let granted = false;
    try {
      const auth = await authenticated(ctx);
      if (!ownedItem && entry.pack) {
        await requestJson(ctx.baseUrl, `/admin/api/accounts/${encodeURIComponent(auth.accountId)}/locker/pack/${encodeURIComponent(entry.pack)}`, {
          method: 'POST', body: {}, headers: { 'user-agent': auth.userAgent },
        });
        granted = true;
        profile = await queryProfile(ctx);
        ownedItem = profileItem(profile, entry.templateId);
        if (!ownedItem) return failure('custom-grant-readback-failed', 'The custom pack was granted, but the outfit was not present in the Athena profile read-back.', { outfitId: entry ? request.outfitId : '', build: ctx.build.changelist });
      }
      const answer = await requestJson(ctx.baseUrl, `/fortnite/api/game/v2/profile/${encodeURIComponent(auth.accountId)}/client/EquipBattleRoyaleCustomization?profileId=athena&rvn=-1`, {
        method: 'POST',
        token: auth.token,
        body: {
          slotName: 'Character',
          itemToSlot: ownedItem.itemId,
          indexWithinSlot: 0,
          variantUpdates: expected.updates,
        },
        headers: { 'user-agent': auth.userAgent },
      });
      // A successful MCP command is necessary but not sufficient: read the
      // durable profile separately and confirm both the outfit and style.
      if (!answer || typeof answer !== 'object') throw Object.assign(new Error('MCP returned no profile response.'), { code: 'native-response-invalid' });
      const readBack = await queryProfile(ctx);
      const confirmation = profileConfirmation(readBack, entry, expected);
      if (!confirmation.confirmed) {
        const messages = {
          owned: 'The equipped outfit was not present in the Athena profile read-back.',
          favorite: 'The Athena favorite_character did not confirm the equipped outfit.',
          style: 'The equipped style was not confirmed by the Athena profile read-back.',
        };
        return failure(`equip-readback-${confirmation.reason}`, messages[confirmation.reason] || 'The native profile did not confirm this equip.', {
          outfitId: request.outfitId,
          build: ctx.build.changelist,
          granted,
        });
      }
      return {
        ok: true,
        playable: true,
        confirmed: true,
        outfitId: request.outfitId,
        build: ctx.build.changelist,
        styleIndex: expected.styleIndex,
        templateId: supportedCanonicalId(entry, support),
        granted,
        itemId: confirmation.itemId,
        variantUpdates: expected.updates,
      };
    } catch (error) {
      return failure(error.code || 'native-equip-failed', error.message || 'The native equip failed.', {
        outfitId: request.outfitId,
        build: ctx.build.changelist,
        granted,
      });
    }
  }

  function supportedCanonicalId(entry, support) {
    return support.templateId || entry.templateId;
  }

  return { status, equip, prepare };
}

module.exports = {
  RETRAC_BUILD,
  RETRAC_PAK,
  CLIENT_EXECUTES,
  createNativeLocker,
  selectedBuild,
  variantUpdatesFor,
  profileFromMcp,
  profileItem,
  profileConfirmation,
  selectedStyleOwned,
  verifyPakFile,
};
