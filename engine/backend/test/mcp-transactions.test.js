import assert from "node:assert/strict";
import { once } from "node:events";
import express from "express";
import fs from "node:fs";
import { mkdtempSync, readFileSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";
import { inBuild } from "../src/builds/context.js";
import { grantItem } from "../src/profiles/items.js";
import { openSession } from "../src/profiles/session.js";
import { createProfileStore } from "../src/profiles/store.js";
import { profileRoutes } from "../src/services/mcp/profile.js";

const build = "12353830";
const accountId = "player";
const route = (command, profileId = "athena") => `/fortnite/api/game/v2/profile/${accountId}/client/${command}?profileId=${profileId}`;

function backend(dataDir) {
  const app = express();
  const profiles = createProfileStore(dataDir);
  app.use(express.json());
  app.use((req, res, next) => inBuild(build, next));
  app.use(profileRoutes({
    tokens: {
      find: () => ({ accountId, token: "test", clientId: "test" }),
      seen: () => {},
    },
    accounts: { get: () => ({ id: accountId, displayName: "Player" }) },
    profiles,
    dataDir,
  }));
  app.use((error, req, res, next) => {
    if (res.headersSent) return next(error);
    res.status(500).json({ error: "unexpected_test_error" });
  });
  const server = app.listen(0, "127.0.0.1");
  return {
    server,
    profiles,
    async close() {
      if (!server.listening) return;
      await new Promise((resolve) => server.close(resolve));
    },
  };
}

async function request(current, command, body = {}, profileId = "athena") {
  if (!current.server.listening) await once(current.server, "listening");
  const { port } = current.server.address();
  const response = await fetch(`http://127.0.0.1:${port}${route(command, profileId)}`, {
    method: "POST",
    headers: {
      authorization: "Bearer test",
      "content-type": "application/json",
    },
    body: JSON.stringify(body),
  });
  const text = await response.text();
  return { status: response.status, body: text ? JSON.parse(text) : null };
}

function fullProfile(response) {
  assert.equal(response.status, 200, JSON.stringify(response.body));
  return response.body.profileChanges[0].profile;
}

function cosmeticLocker(profile) {
  return Object.entries(profile.items).find(([, item]) => (
    item.templateId.toLowerCase() === "cosmeticlocker:cosmeticlocker_athena"
  ));
}

function profilePaths(dataDir) {
  const root = path.join(dataDir, "accounts", accountId, "profiles");
  return {
    athena: path.join(root, "athena.json"),
    profile0: path.join(root, "profile0.json"),
  };
}

function injectSecondWriteFailure(paths) {
  const renameSync = fs.renameSync;
  let attemptedWrites = 0;
  let injected = false;
  fs.renameSync = function (source, destination) {
    const isProfileCommit = String(source).endsWith(".tmp") && [paths.athena, paths.profile0].includes(String(destination));
    if (isProfileCommit && ++attemptedWrites === 2 && !injected) {
      injected = true;
      const error = new Error("injected second-profile rename failure");
      error.code = "EIO";
      throw error;
    }
    return renameSync.call(this, source, destination);
  };
  return {
    injected: () => injected,
    restore: () => {
      fs.renameSync = renameSync;
    },
  };
}

function grantCurrency(current, quantity) {
  inBuild(build, () => {
    const session = openSession(current.profiles, accountId);
    grantItem(session, "Currency:mtxcomplimentary", quantity);
    session.commit();
  });
}

function currencyBalance(profile) {
  return Object.values(profile.items)
    .filter(({ templateId }) => templateId.toLowerCase().startsWith("currency:mtx"))
    .reduce((total, { quantity }) => total + quantity, 0);
}

test("an invalid bulk equip entry cannot persist earlier locker changes", async (t) => {
  const dataDir = mkdtempSync(path.join(tmpdir(), "rewynd-mcp-malformed-test-"));
  t.after(() => rmSync(dataDir, { recursive: true, force: true }));
  const current = backend(dataDir);
  t.after(() => current.close());

  const queried = fullProfile(await request(current, "QueryProfile"));
  assert.equal(queried.stats.attributes.favorite_dance[1], "");
  const paths = profilePaths(dataDir);
  const before = readFileSync(paths.athena, "utf8");

  const response = await request(current, "BulkEquipBattleRoyaleCustomization", {
    loadoutData: [
      {
        slotName: "Dance",
        itemToSlot: "AthenaDance:eid_dancemoves",
        indexWithinSlot: 1,
      },
      { slotName: "NotARealSlot", itemToSlot: "" },
    ],
  });
  assert.equal(response.status, 400);
  assert.equal(response.body.errorCode, "errors.com.rewyndinc.rewyndhq.invalid_parameter");
  assert.equal(readFileSync(paths.athena, "utf8"), before);

  const reread = fullProfile(await request(current, "QueryProfile"));
  assert.equal(reread.stats.attributes.favorite_dance[1], "");
});

test("multi-profile locker writes roll back, retry and survive restart", async (t) => {
  const dataDir = mkdtempSync(path.join(tmpdir(), "rewynd-mcp-transaction-test-"));
  t.after(() => rmSync(dataDir, { recursive: true, force: true }));
  let current = backend(dataDir);
  t.after(async () => current.close());

  const initialAthenaResponse = await request(current, "QueryProfile");
  const initialAthena = fullProfile(initialAthenaResponse);
  const initialPublic = fullProfile(await request(current, "QueryProfile", {}, "common_public"));
  const [lockerItem] = cosmeticLocker(initialAthena);
  assert.equal(typeof lockerItem, "string");
  assert.equal(initialAthena.stats.attributes.banner_icon, "StandardBanner1");
  assert.equal(initialAthena.stats.attributes.banner_color, "DefaultColor1");
  assert.equal(initialPublic.stats.attributes.banner_icon, "StandardBanner1");
  assert.equal(initialPublic.stats.attributes.banner_color, "DefaultColor1");

  const paths = profilePaths(dataDir);
  const before = {
    athena: readFileSync(paths.athena, "utf8"),
    profile0: readFileSync(paths.profile0, "utf8"),
  };
  const failure = injectSecondWriteFailure(paths);
  let failed;
  try {
    failed = await request(current, "SetCosmeticLockerBanner", {
      lockerItem,
      bannerIconTemplateName: "StandardBanner2",
      bannerColorTemplateName: "DefaultColor2",
    });
  } finally {
    failure.restore();
  }
  assert.equal(failure.injected(), true);
  assert.equal(failed.status, 500);
  assert.equal(readFileSync(paths.athena, "utf8"), before.athena);
  assert.equal(readFileSync(paths.profile0, "utf8"), before.profile0);

  const afterFailure = fullProfile(await request(current, "QueryProfile"));
  assert.equal(afterFailure.stats.attributes.banner_icon, "StandardBanner1");
  assert.equal(afterFailure.stats.attributes.banner_color, "DefaultColor1");

  const retried = await request(current, "SetCosmeticLockerBanner", {
    lockerItem,
    bannerIconTemplateName: "StandardBanner2",
    bannerColorTemplateName: "DefaultColor2",
  });
  assert.equal(retried.status, 200);
  assert.equal(retried.body.profileRevision, initialAthenaResponse.body.profileRevision + 1);

  await current.close();
  current = backend(dataDir);
  const restoredAthena = fullProfile(await request(current, "QueryProfile"));
  const restoredPublic = fullProfile(await request(current, "QueryProfile", {}, "common_public"));
  assert.equal(restoredAthena.stats.attributes.banner_icon, "StandardBanner2");
  assert.equal(restoredAthena.stats.attributes.banner_color, "DefaultColor2");
  assert.equal(restoredPublic.stats.attributes.banner_icon, "StandardBanner2");
  assert.equal(restoredPublic.stats.attributes.banner_color, "DefaultColor2");
  const [restoredLocker, locker] = cosmeticLocker(restoredAthena);
  assert.equal(restoredLocker, lockerItem);
  assert.equal(locker.attributes.banner_icon_template, "StandardBanner2");
  assert.equal(locker.attributes.banner_color_template, "DefaultColor2");
});

test("Battle Pass purchase is atomic, debited once and replay-safe after restart", async (t) => {
  const dataDir = mkdtempSync(path.join(tmpdir(), "rewynd-battlepass-transaction-test-"));
  t.after(() => rmSync(dataDir, { recursive: true, force: true }));
  let current = backend(dataDir);
  t.after(async () => current.close());

  const initialAthena = fullProfile(await request(current, "QueryProfile"));
  assert.equal(initialAthena.stats.attributes.book_purchased, false);
  fullProfile(await request(current, "QueryProfile", {}, "common_core"));
  grantCurrency(current, 2_000);
  const funded = fullProfile(await request(current, "QueryProfile", {}, "common_core"));
  assert.equal(currencyBalance(funded), 2_000);

  const paths = profilePaths(dataDir);
  const before = {
    athena: readFileSync(paths.athena, "utf8"),
    profile0: readFileSync(paths.profile0, "utf8"),
  };
  const purchaseBody = {
    offerId: "89DED540434B169187E1D6A5C2086AA2",
    purchaseQuantity: 1,
    currency: "MtxCurrency",
    currencySubType: "",
    expectedPrice: 950,
  };
  const failure = injectSecondWriteFailure(paths);
  let failed;
  try {
    failed = await request(current, "PurchaseCatalogEntry", purchaseBody);
  } finally {
    failure.restore();
  }
  assert.equal(failure.injected(), true);
  assert.equal(failed.status, 500);
  assert.equal(readFileSync(paths.athena, "utf8"), before.athena);
  assert.equal(readFileSync(paths.profile0, "utf8"), before.profile0);

  const purchased = await request(current, "PurchaseCatalogEntry", purchaseBody);
  assert.equal(purchased.status, 200, JSON.stringify(purchased.body));
  const afterPurchase = {
    athena: readFileSync(paths.athena, "utf8"),
    profile0: readFileSync(paths.profile0, "utf8"),
  };
  const duplicate = await request(current, "PurchaseCatalogEntry", purchaseBody);
  assert.equal(duplicate.status, 400);
  assert.equal(duplicate.body.errorCode, "errors.com.rewyndinc.modules.gamesubcatalog.purchase_not_allowed");
  assert.equal(readFileSync(paths.athena, "utf8"), afterPurchase.athena);
  assert.equal(readFileSync(paths.profile0, "utf8"), afterPurchase.profile0);

  await current.close();
  current = backend(dataDir);
  const restoredAthena = fullProfile(await request(current, "QueryProfile"));
  const restoredCore = fullProfile(await request(current, "QueryProfile", {}, "common_core"));
  assert.equal(restoredAthena.stats.attributes.book_purchased, true);
  assert.equal(currencyBalance(restoredCore), 1_050);
});
