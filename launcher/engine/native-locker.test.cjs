'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const {
  RETRAC_BUILD,
  createNativeLocker,
  selectedBuild,
  variantUpdatesFor,
  verifyPakFile,
} = require('./native-locker.cjs');

function response(body, status = 200) {
  return { ok: status >= 200 && status < 300, status, text: async () => JSON.stringify(body) };
}

function mcpProfile(profile) {
  return { profileChanges: [{ changeType: 'fullProfileUpdate', profile }] };
}

function fixture() {
  const itemId = 'native-item-guid';
  const templateId = 'AthenaCharacter:CID_095_Athena_Commando_M_Founder';
  const profile = {
    stats: { attributes: { favorite_character: '' } },
    items: {
      [itemId]: {
        templateId,
        attributes: {
          favorite: 0,
          variants: [{ channel: 'Material', active: 'Default', owned: ['Default', 'Gold'] }],
        },
      },
    },
  };
  const entry = {
    templateId,
    defaults: [{ channel: 'Material', active: 'Default', tags: ['Material.Default'] }],
    styles: [{ channel: 'Material', active: 'Gold', tags: ['Material.Gold'] }],
  };
  return { itemId, templateId, profile, entry };
}

async function makeContext(t, fixture, hosting = { Backend: { Port: 5595 } }) {
  const dir = await fs.promises.mkdtemp(path.join(os.tmpdir(), 'rewynd-native-locker-'));
  t.after(() => fs.rmSync(dir, { recursive: true, force: true }));
  const settingsPath = path.join(dir, 'settings.json');
  const hostingPath = path.join(dir, 'hosting.json');
  const buildRoot = path.join(dir, 'build');
  await fs.promises.mkdir(path.join(buildRoot, 'FortniteGame', 'Binaries', 'Win64'), { recursive: true });
  await fs.promises.writeFile(path.join(buildRoot, 'FortniteGame', 'Binaries', 'Win64', 'FortniteClient-Win64-Shipping.exe'), 'fixture');
  const settings = {
    PlayerName: 'Player One',
    BuildPath: 'C:\\build',
    Library: [{ Root: 'C:\\build', Version: '12.61', Changelist: 13498980 }],
    BackendPort: 8640,
  };
  await fs.promises.writeFile(settingsPath, JSON.stringify(settings));
  await fs.promises.writeFile(hostingPath, JSON.stringify(hosting));
  return { dir, settingsPath, hostingPath, buildRoot, settings };
}

test('catalog outfit/style maps to the real Athena item and confirms MCP read-back', async (t) => {
  const data = fixture();
  const { settingsPath, hostingPath, buildRoot } = await makeContext(t, data);
  const calls = [];
  const readBack = structuredClone(data.profile);
  readBack.stats.attributes.favorite_character = data.itemId;
  readBack.items[data.itemId].attributes.variants[0].active = 'Gold';
  const bodies = [
    { version: '1.1.0', port: 5595, dataDir: 'C:\\users\\test\\AppData\\Local\\RewyndFN\\BackendData' },
    { access_token: 'token-one', account_id: 'account-one' },
    mcpProfile(data.profile),
    {},
    mcpProfile(readBack),
  ];
  const fetchImpl = async (url, request) => {
    calls.push({ url, request });
    return response(bodies.shift());
  };
  const locker = createNativeLocker({
    catalog: { items: { 'rw-test': data.entry } },
    settingsPath,
    hostingSettingsPath: hostingPath,
    platform: 'darwin',
    prefixDir: '/prefix',
    hardwareId: 'a'.repeat(64),
    windowsPath: () => buildRoot,
    loadBuildSupport: async (build, templateId) => {
      assert.equal(build, '13498980');
      assert.equal(templateId, data.templateId);
      return { known: true, templateId: data.templateId };
    },
    fetch: fetchImpl,
  });
  const result = await locker.equip({ outfitId: 'rw-test', styleIndex: 0 });
  assert.equal(result.ok, true, JSON.stringify(result));
  assert.equal(result.confirmed, true);
  assert.equal(result.itemId, data.itemId);
  assert.equal(result.styleIndex, 0);
  assert.equal(result.templateId, data.templateId);
  assert.match(calls[0].url, /^http:\/\/127\.0\.0\.1:5595\/admin\/api\/overview$/);
  assert.equal(calls[0].url.includes(':8640'), false);
  assert.equal(calls[1].request.headers['x-rewyndhq-hardware-id'], 'a'.repeat(64));
  assert.match(calls[3].url, /client\/EquipBattleRoyaleCustomization\?profileId=athena&rvn=-1$/);
  assert.deepEqual(JSON.parse(calls[3].request.body), {
    slotName: 'Character',
    itemToSlot: data.itemId,
    indexWithinSlot: 0,
    variantUpdates: [{ channel: 'Material', active: 'Gold', tags: ['Material.Default', 'Material.Gold'] }],
  });
  assert.equal(calls.length, 5, 'overview, sign-in, profile, equip and independent profile read-back');
  assert.equal(JSON.stringify(result).includes('token-one'), false, 'OAuth tokens stay in the main process');
});

test('catalog mapping validates defaults and a selected style by channel', () => {
  const { entry } = fixture();
  assert.deepEqual(variantUpdatesFor(entry, 0), {
    styleIndex: 0,
    updates: [{ channel: 'Material', active: 'Gold', tags: ['Material.Default', 'Material.Gold'] }],
    selected: entry.styles[0],
  });
  assert.equal(variantUpdatesFor(entry, -1).updates[0].active, 'Default');
  assert.throws(() => variantUpdatesFor(entry, 1), /valid outfit style/);
});

test('unowned or invalid styles cannot become a local Equipped claim', async (t) => {
  const data = fixture();
  const { settingsPath, hostingPath, buildRoot } = await makeContext(t, data);
  let calls = 0;
  const locker = createNativeLocker({
    catalog: { items: { 'rw-test': data.entry } },
    settingsPath,
    hostingSettingsPath: hostingPath,
    platform: 'darwin',
    prefixDir: '/prefix',
    hardwareId: 'a'.repeat(64),
    windowsPath: () => buildRoot,
    loadBuildSupport: async () => ({ known: true, templateId: data.templateId }),
    fetch: async (url) => {
      calls += 1;
      if (url.endsWith('/admin/api/overview')) return response({ version: '1.1.0', port: 5595, dataDir: 'C:\\RewyndFN\\BackendData' });
      if (url.endsWith('/account/api/oauth/token')) return response({ access_token: 'token-one', account_id: 'account-one' });
      return response(mcpProfile({ stats: { attributes: { favorite_character: '' } }, items: {} }));
    },
  });
  const result = await locker.equip({ outfitId: 'rw-test', styleIndex: 0 });
  assert.equal(result.ok, false);
  assert.equal(result.code, 'outfit-not-owned');
  assert.equal(result.confirmed, undefined);
  assert.equal(calls, 3, 'equip MCP is never called when the outfit is not owned');
});

test('a failed MCP mutation returns an honest failure and never claims confirmation', async (t) => {
  const data = fixture();
  const { settingsPath, hostingPath, buildRoot } = await makeContext(t, data);
  const bodies = [
    { version: '1.1.0', port: 5595, dataDir: 'C:\\RewyndFN\\BackendData' },
    { access_token: 'token-one', account_id: 'account-one' },
    mcpProfile(data.profile),
    { errorMessage: 'injected MCP rejection' },
  ];
  const locker = createNativeLocker({
    catalog: { items: { 'rw-test': data.entry } },
    settingsPath,
    hostingSettingsPath: hostingPath,
    platform: 'darwin',
    prefixDir: '/prefix',
    hardwareId: 'a'.repeat(64),
    windowsPath: () => buildRoot,
    loadBuildSupport: async () => ({ known: true, templateId: data.templateId }),
    fetch: async () => response(bodies.shift()),
  });
  const result = await locker.equip({ outfitId: 'rw-test', styleIndex: 0 });
  assert.equal(result.ok, false);
  assert.equal(result.code, 'native-request-failed');
  assert.equal(result.error, 'injected MCP rejection');
  assert.equal(result.confirmed, undefined);
  assert.equal(bodies.length, 0, 'the failed command is not followed by a success read-back');
});

test('current and legacy build selections are exact', () => {
  assert.equal(selectedBuild({
    BuildPath: 'C:\\Game\\',
    Library: [{ Root: 'c:\\game', Changelist: 6165369 }],
  }).changelist, '6165369');
  assert.equal(selectedBuild({
    SelectedBuild: 'Build One',
    Builds: [{ Name: 'Build One', Path: 'C:\\game', Changelist: 3724489 }],
  }).changelist, '3724489');
  assert.equal(selectedBuild({ Library: [], BuildPath: '' }), null);
});

test('later-era style metadata does not leak into an earlier build', () => {
  const entry = {
    templateId: 'AthenaCharacter:CID_TEST',
    defaults: [
      { channel: 'Material', tags: ['Default'], active: 'Default' },
      { channel: 'Parts', tags: ['Stage1'], active: 'Stage1' },
    ],
    styles: [{ channel: 'Parts', tags: ['Stage2'], active: 'Stage2' }],
  };
  const earlyBuild = [{ channel: 'Material', default: 'Default', options: ['Default', 'Gold'] }];
  assert.deepEqual(variantUpdatesFor(entry, -1, earlyBuild).updates, [
    { channel: 'Material', tags: ['Default'], active: 'Default' },
  ]);
  assert.throws(() => variantUpdatesFor(entry, 0, earlyBuild), /preview-only/);
});

const customEntry = {
  templateId: 'AthenaCharacter:cid_skeleton_retrac',
  pack: 'retrac',
  build: RETRAC_BUILD,
  styles: [],
  defaults: [],
};
const customSupport = {
  known: true,
  templateId: customEntry.templateId,
  custom: { id: 'retrac', build: RETRAC_BUILD, everyone: true },
};

async function customContext(t, { build = RETRAC_BUILD, support = customSupport, profiles = [], verifyPak, entry = customEntry, packContracts } = {}) {
  const dir = await fs.promises.mkdtemp(path.join(os.tmpdir(), 'rewynd-custom-locker-'));
  t.after(() => fs.rmSync(dir, { recursive: true, force: true }));
  const settingsPath = path.join(dir, 'settings.json');
  const hostingSettingsPath = path.join(dir, 'hosting.json');
  const buildRoot = path.join(dir, 'build');
  await fs.promises.mkdir(path.join(buildRoot, 'FortniteGame', 'Binaries', 'Win64'), { recursive: true });
  await fs.promises.writeFile(path.join(buildRoot, 'FortniteGame', 'Binaries', 'Win64', 'FortniteLauncher.exe'), 'fixture');
  await fs.promises.writeFile(settingsPath, JSON.stringify({
    PlayerName: 'Player One', BackendPort: 8640, BuildPath: 'C:\\build',
    Library: [{ Root: 'C:\\build', Changelist: Number(build), Version: build === RETRAC_BUILD ? '8.51' : '1.8' }],
  }));
  await fs.promises.writeFile(hostingSettingsPath, JSON.stringify({ Backend: { Port: 5595 } }));
  const calls = [];
  const bodies = [...profiles];
  const locker = createNativeLocker({
    catalog: { items: { 'rw-custom': entry } },
    settingsPath,
    hostingSettingsPath,
    platform: 'darwin',
    prefixDir: path.join(dir, 'prefix'),
    hardwareId: 'a'.repeat(64),
    windowsPath: () => buildRoot,
    loadBuildSupport: async () => support,
    verifyPak: verifyPak || (async () => ({ ok: true })),
    ...(packContracts ? { packContracts } : {}),
    fetch: async (url, request) => {
      calls.push({ url, request });
      const parsed = new URL(url);
      if (parsed.pathname === '/admin/api/overview') return response({ version: '1.1.0', port: 5595, dataDir: 'C:\\RewyndFN\\BackendData' });
      if (parsed.pathname === '/account/api/oauth/token') return response({ access_token: 'token-one', account_id: 'account-one' });
      if (parsed.pathname.includes('/locker/pack/')) return response({ custom: 1 });
      if (parsed.pathname.includes('/client/QueryProfile')) return response(bodies.shift() || mcpProfile({ stats: { attributes: {} }, items: {} }));
      return response({});
    },
  });
  return { calls, locker };
}

function customProfile(owned, favorite = owned) {
  return {
    stats: { attributes: { favorite_character: favorite ? 'item-one' : '' } },
    items: owned ? { 'item-one': { templateId: customEntry.templateId, attributes: {} } } : {},
  };
}

test('custom Retrac outfit grants only after build/pak checks, then confirms MCP and profile', async (t) => {
  const { calls, locker } = await customContext(t, {
    profiles: [mcpProfile(customProfile(false)), mcpProfile(customProfile(true, false)), mcpProfile(customProfile(true))],
  });
  const result = await locker.equip({ outfitId: 'rw-custom', styleIndex: -1 });
  assert.equal(result.ok, true, JSON.stringify(result));
  assert.equal(result.granted, true);
  assert.equal(result.templateId, customEntry.templateId);
  const routes = calls.map(({ url }) => new URL(url).pathname);
  assert.deepEqual(routes, [
    '/admin/api/overview',
    '/account/api/oauth/token',
    '/fortnite/api/game/v2/profile/account-one/client/QueryProfile',
    '/admin/api/accounts/account-one/locker/pack/retrac',
    '/fortnite/api/game/v2/profile/account-one/client/QueryProfile',
    '/fortnite/api/game/v2/profile/account-one/client/EquipBattleRoyaleCustomization',
    '/fortnite/api/game/v2/profile/account-one/client/QueryProfile',
  ]);
  const oauth = calls[1].request;
  assert.equal(oauth.headers['x-rewyndhq-hardware-id'], 'a'.repeat(64));
  assert.equal(new URLSearchParams(oauth.body).get('username'), 'Player One');
  assert.equal(new URLSearchParams(oauth.body).get('password'), 'RewyndFN');
  assert.deepEqual(JSON.parse(calls[5].request.body), {
    slotName: 'Character', itemToSlot: 'item-one', indexWithinSlot: 0, variantUpdates: [],
  });
});

test('custom Retrac outfits reject other builds and invalid paks before network', async (t) => {
  const wrongBuild = await customContext(t, { build: '3724489', support: { known: true, templateId: customEntry.templateId } });
  const wrongResult = await wrongBuild.locker.equip({ outfitId: 'rw-custom', styleIndex: -1 });
  assert.equal(wrongResult.code, 'custom-build-required');
  assert.equal(wrongBuild.calls.length, 0);

  const badPak = await customContext(t, {
    verifyPak: async () => ({ ok: false, code: 'custom-pak-invalid', error: 'bad pak' }),
  });
  const pakResult = await badPak.locker.equip({ outfitId: 'rw-custom', styleIndex: -1 });
  assert.equal(pakResult.code, 'custom-pak-invalid');
  assert.equal(badPak.calls.length, 0);
});

test('additional custom packs use their own exact build and pak contract', async (t) => {
  const build = '14456520';
  const entry = {
    templateId: 'AthenaCharacter:CID_RewyndKimNude_Custom',
    pack: 'nudecelebrities',
    build,
    styles: [],
    defaults: [],
  };
  const support = {
    known: true,
    templateId: entry.templateId,
    custom: { id: entry.pack, build, everyone: true },
  };
  const contract = {
    fileName: 'pakchunkRewyndNudeCelebrities-WindowsClient_P.pak',
    size: 12345,
    sha256: 'b'.repeat(64),
    build,
  };
  let checked = null;
  const { calls, locker } = await customContext(t, {
    build,
    entry,
    support,
    packContracts: { nudecelebrities: contract },
    verifyPak: async (file, received) => {
      checked = { file, contract: received };
      return { ok: true };
    },
  });
  const result = await locker.prepare({ outfitId: 'rw-custom', styleIndex: -1 }, false);
  assert.equal(result.ok, true, JSON.stringify(result));
  assert.equal(checked.contract, contract);
  assert.match(checked.file, /Paks[\\/]pakchunkRewyndNudeCelebrities-WindowsClient_P\.pak$/);
  assert.equal(calls.length, 0, 'pack verification completes before any backend traffic');
});

test('an MCP response without favorite_character read-back is not success', async (t) => {
  const { locker } = await customContext(t, {
    profiles: [mcpProfile(customProfile(true)), mcpProfile(customProfile(true, false))],
  });
  const result = await locker.equip({ outfitId: 'rw-custom', styleIndex: -1 });
  assert.equal(result.ok, false);
  assert.equal(result.code, 'equip-readback-favorite');
});

test('pak verification hashes exact bytes rather than trusting its filename', async (t) => {
  const dir = await fs.promises.mkdtemp(path.join(os.tmpdir(), 'rewynd-pak-check-'));
  t.after(() => fs.rmSync(dir, { recursive: true, force: true }));
  const file = path.join(dir, 'pak.pak');
  const bytes = Buffer.from('verified pak bytes');
  const contract = { size: bytes.length, sha256: crypto.createHash('sha256').update(bytes).digest('hex') };
  await fs.promises.writeFile(file, bytes);
  assert.equal((await verifyPakFile(file, contract)).ok, true);
  await fs.promises.writeFile(file, 'changed pak bytes');
  assert.equal((await verifyPakFile(file, contract)).code, 'custom-pak-invalid');
  await fs.promises.writeFile(file, Buffer.concat([bytes, Buffer.from('x')]));
  assert.equal((await verifyPakFile(file, contract)).code, 'custom-pak-invalid');
  assert.equal((await verifyPakFile(path.join(dir, 'missing.pak'), contract)).code, 'custom-pak-required');
});

test('all public outfits have aligned native provenance and all custom entries are exact 8.51', () => {
  const catalog = JSON.parse(fs.readFileSync(path.join(__dirname, '..', 'renderer', 'cosmetics.json'), 'utf8'));
  const native = JSON.parse(fs.readFileSync(path.join(__dirname, '..', 'renderer', 'cosmetics-native.json'), 'utf8'));
  assert.equal(catalog.items.length, 3103);
  assert.equal(native.total, 3103);
  assert.equal(Object.keys(native.items).length, 3103);
  let custom = 0;
  let styles = 0;
  for (const item of catalog.items) {
    const entry = native.items[item.id];
    assert.ok(entry, `${item.id} has no native provenance`);
    assert.match(entry.templateId, /^AthenaCharacter:/i);
    assert.equal(entry.styles.length, item.styles.length, `${item.id} style index drift`);
    for (let index = 0; index < entry.styles.length; index += 1) {
      const result = variantUpdatesFor(entry, index);
      assert.equal(result.selected.active, entry.styles[index].active);
    }
    styles += entry.styles.length;
    if (item.custom) {
      custom += 1;
      assert.equal(item.pack, 'retrac');
      assert.equal(entry.pack, 'retrac');
      assert.equal(entry.build, RETRAC_BUILD);
      assert.equal(entry.build, item.build);
    }
  }
  assert.equal(custom, 41);
  assert.equal(styles, 10241);
});

test('main and renderer require native confirmation and protect its receipt', () => {
  const main = fs.readFileSync(path.join(__dirname, '..', 'main.cjs'), 'utf8');
  const preload = fs.readFileSync(path.join(__dirname, '..', 'preload.cjs'), 'utf8');
  const ui = fs.readFileSync(path.join(__dirname, '..', 'renderer', 'merged-ui.js'), 'utf8');
  assert.match(main, /if \(!result\.ok \|\| result\.confirmed !== true\) return result;/);
  assert.match(main, /for \(const key of \['outfitId', 'outfitName', 'outfitImage', 'outfitStyleImage', 'nativeOutfit'\]\) delete next\[key\];/);
  assert.match(main, /ipcMain\.handle\('locker:native-status'/);
  assert.match(main, /ipcMain\.handle\('locker:native-equip'/);
  assert.match(preload, /locker:native-status/);
  assert.match(preload, /locker:native-equip/);
  assert.match(ui, /result\.confirmed !== true/);
});
