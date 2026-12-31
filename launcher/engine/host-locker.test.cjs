'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const {
  hardwareIdFromMachineGuid,
  hostHardwareId,
  hostUserAgent,
  lockerProjection,
  machineGuidFromRegistry,
  readHostLocker,
  writeHostLocker,
} = require('./host-locker.cjs');

function response(body, status = 200) {
  return { ok: status >= 200 && status < 300, status, text: async () => JSON.stringify(body) };
}

function fixture() {
  return {
    profileChanges: [{
      changeType: 'fullProfileUpdate',
      profile: {
        accountId: 'account-one',
        stats: { attributes: { favorite_character: 'item-one', loadouts: ['locker-current'] } },
        items: {
          'item-one': {
            templateId: 'AthenaCharacter:CID_ONE',
            attributes: {
              favorite: 0,
              variants: [{ channel: 'Material', active: 'Default', owned: ['Default', 'Gold'] }],
            },
          },
          'item-two': { templateId: 'AthenaCharacter:CID_TWO', attributes: { favorite: 1 } },
          'locker-current': { templateId: 'CosmeticLocker:cosmeticlocker_athena', attributes: {} },
          'locker-saved': { templateId: 'CosmeticLocker:cosmeticlocker_saved', attributes: {} },
        },
      },
    }],
  };
}

function auth() {
  return { access_token: 'token-one', account_id: 'account-one' };
}

const options = { port: 5595, build: 3724489, version: '1.8', player: 'Player One', hardwareId: 'a'.repeat(64) };

test('hardware identity matches the Engine compatibility algorithm on Mac and Windows', async () => {
  assert.equal(machineGuidFromRegistry('"MachineGuid"="ABC-DEF"'), 'ABC-DEF');
  assert.equal(machineGuidFromRegistry('    MachineGuid    REG_SZ    abc-def\n'), 'abc-def');
  const expected = crypto.createHash('sha256').update('RewyndHQLauncher-HWID:abc-def', 'utf8').digest('hex');
  assert.equal(hardwareIdFromMachineGuid(' ABC-DEF '), expected);
  assert.equal(await hostHardwareId({
    platform: 'darwin',
    prefixDir: '/prefix',
    readFileImpl: async (file) => {
      if (file === '/prefix/system.reg') return '"MachineGuid"="ABC-DEF"';
      throw Object.assign(new Error('not found'), { code: 'ENOENT' });
    },
  }), expected);
  const linuxIdentity = crypto.createHash('sha256').update('RewyndHQLauncher-HWID:linux:0123456789abcdef', 'utf8').digest('hex');
  assert.equal(await hostHardwareId({
    platform: 'darwin',
    prefixDir: '/prefix',
    readFileImpl: async (file) => {
      if (file === '/etc/machine-id') return '0123456789ABCDEF\n';
      throw Object.assign(new Error('not found'), { code: 'ENOENT' });
    },
  }), linuxIdentity);
  const win = await hostHardwareId({
    platform: 'win32',
    execFileSyncImpl(command, args) {
      assert.equal(command, 'reg');
      assert.deepEqual(args, ['query', 'HKLM\\SOFTWARE\\Microsoft\\Cryptography', '/v', 'MachineGuid', '/reg:64']);
      return 'MachineGuid    REG_SZ    ABC-DEF';
    },
  });
  assert.equal(win, expected);
  assert.equal(hostUserAgent('1.8', 3724489), 'Fortnite/++Fortnite+Release-1.8-CL-3724489 Windows/10.0.19045.1.256.64bit');
  assert.equal(hostUserAgent('++Fortnite+Release-14.60', 14786821), 'Fortnite/++Fortnite+Release-14.60-CL-14786821 Windows/10.0.19045.1.256.64bit');
});

test('Locker read authenticates and exposes real Athena item/style IDs', async () => {
  const calls = [];
  const fetchImpl = async (url, request) => {
    calls.push({ url, request });
    return response(calls.length === 1 ? auth() : fixture());
  };
  const result = await readHostLocker({ ...options, fetchImpl });
  assert.equal(result.ok, true);
  assert.equal(calls[0].url, 'http://127.0.0.1:5595/account/api/oauth/token');
  assert.equal(calls[0].request.headers['x-rewyndhq-hardware-id'], options.hardwareId);
  const form = new URLSearchParams(calls[0].request.body);
  assert.equal(form.get('grant_type'), 'password');
  assert.equal(form.get('username'), 'Player One');
  assert.equal(form.get('password'), 'RewyndFN');
  assert.equal(calls[1].url, 'http://127.0.0.1:5595/fortnite/api/game/v2/profile/account-one/client/QueryProfile?profileId=athena&rvn=-1');
  assert.equal(calls[1].request.headers.authorization, 'Bearer token-one');
  assert.equal(result.data.equippedItemId, 'item-one');
  assert.equal(result.data.lockerItemId, 'locker-current');
  assert.deepEqual(result.data.items.map((item) => item.itemId), ['item-one', 'item-two']);
  assert.deepEqual(result.data.items[0].variants, [{ channel: 'Material', active: 'Default', owned: ['Default', 'Gold'] }]);
  assert.equal(result.data.items[0].favorite, false);
  assert.equal(JSON.stringify(result).includes('token-one'), false, 'tokens stay in the main process and out of the result');
});

test('favorite mutation uses the Athena item ID and confirms the committed profile', async () => {
  const next = fixture();
  next.profileChanges[0].profile.items['item-one'].attributes.favorite = 1;
  const bodies = [auth(), fixture(), {}, next];
  const calls = [];
  const fetchImpl = async (url, request) => {
    calls.push({ url, request });
    return response(bodies.shift());
  };
  const result = await writeHostLocker({
    ...options,
    change: { action: 'favorite', itemId: 'item-one', favorite: true },
    fetchImpl,
  });
  assert.equal(result.ok, true);
  assert.equal(result.data.items[0].favorite, true);
  assert.match(calls[2].url, /client\/SetItemFavoriteStatus\?/);
  assert.deepEqual(JSON.parse(calls[2].request.body), { targetItemId: 'item-one', bFavorite: true });
  assert.equal(calls.length, 4);
});

test('an Athena profile key can equal its template ID on real builds', async () => {
  const initial = fixture();
  const profile = initial.profileChanges[0].profile;
  const realId = 'AthenaCharacter:cid_095_athena_commando_m_founder';
  profile.items[realId] = profile.items['item-one'];
  profile.items[realId].templateId = realId;
  delete profile.items['item-one'];
  profile.stats.attributes.favorite_character = realId;
  const next = structuredClone(initial);
  next.profileChanges[0].profile.items[realId].attributes.favorite = 1;
  const bodies = [auth(), initial, {}, next];
  const result = await writeHostLocker({
    ...options,
    change: { action: 'favorite', itemId: realId, favorite: true },
    fetchImpl: async () => response(bodies.shift()),
  });
  assert.equal(result.ok, true);
  assert.equal(result.data.items.find((item) => item.itemId === realId).favorite, true);
});

test('equip uses the current cosmetic locker and only owned styles', async () => {
  const next = fixture();
  next.profileChanges[0].profile.stats.attributes.favorite_character = 'item-two';
  const bodies = [auth(), fixture(), {}, next];
  const calls = [];
  const fetchImpl = async (url, request) => {
    calls.push({ url, request });
    return response(bodies.shift());
  };
  const result = await writeHostLocker({
    ...options,
    change: { action: 'equip', itemId: 'item-two' },
    fetchImpl,
  });
  assert.equal(result.ok, true);
  assert.match(calls[2].url, /client\/SetCosmeticLockerSlot\?/);
  assert.deepEqual(JSON.parse(calls[2].request.body), {
    lockerItem: 'locker-current',
    category: 'Character',
    itemToSlot: 'item-two',
    slotIndex: 0,
    variantUpdates: [],
  });
  assert.equal(result.data.equippedItemId, 'item-two');
});

test('legacy equip and canonical owned style selection use real MCP payloads', async () => {
  const initial = fixture();
  delete initial.profileChanges[0].profile.stats.attributes.loadouts;
  delete initial.profileChanges[0].profile.items['locker-current'];
  const next = structuredClone(initial);
  next.profileChanges[0].profile.items['item-one'].attributes.variants[0].active = 'Gold';
  const bodies = [auth(), initial, {}, next];
  const calls = [];
  const fetchImpl = async (url, request) => {
    calls.push({ url, request });
    return response(bodies.shift());
  };
  const result = await writeHostLocker({
    ...options,
    change: { action: 'equip', itemId: 'item-one', variants: [{ channel: 'Material', active: 'gold' }] },
    fetchImpl,
  });
  assert.equal(result.ok, true);
  assert.match(calls[2].url, /client\/EquipBattleRoyaleCustomization\?/);
  assert.deepEqual(JSON.parse(calls[2].request.body), {
    slotName: 'Character',
    itemToSlot: 'item-one',
    indexWithinSlot: 0,
    variantUpdates: [{ channel: 'Material', active: 'Gold' }],
  });
});

test('catalog IDs and unowned styles fail before any game mutation', async () => {
  for (const change of [
    { action: 'equip', itemId: 'AthenaCharacter:CID_UNOWNED' },
    { action: 'equip', itemId: 'rw-1234567890abcdef' },
    { action: 'equip', itemId: 'item-one', variants: [{ channel: 'Material', active: 'Invented' }] },
  ]) {
    let calls = 0;
    const result = await writeHostLocker({
      ...options,
      change,
      fetchImpl: async () => {
        calls += 1;
        return response(calls === 1 ? auth() : fixture());
      },
    });
    assert.equal(result.ok, false);
    assert.equal(result.code, 'engine-locker-change');
    assert.equal(calls, 2, 'only sign-in and QueryProfile run');
  }
});

test('failed mutations or uncommitted state are not reported as equipped', async () => {
  const offline = await readHostLocker({
    ...options,
    fetchImpl: async () => { throw new Error('connect ECONNREFUSED'); },
  });
  assert.equal(offline.code, 'engine-locker-offline');

  const bodies = [auth(), fixture(), {}, fixture()];
  const result = await writeHostLocker({
    ...options,
    change: { action: 'equip', itemId: 'item-two' },
    fetchImpl: async () => response(bodies.shift()),
  });
  assert.equal(result.ok, false);
  assert.equal(result.code, 'engine-locker-not-committed');
});

test('locker projection requires real profile data', () => {
  const projected = lockerProjection(fixture().profileChanges[0].profile, 3724489);
  assert.equal(projected.items.length, 2);
  assert.equal(projected.accountId, 'account-one');
});
