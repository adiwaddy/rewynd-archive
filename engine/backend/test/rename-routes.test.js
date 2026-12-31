import assert from "node:assert/strict";
import { once } from "node:events";
import { mkdtempSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";
import express from "express";
import { createAccountStore } from "../src/accounts/store.js";
import { renameRoutes } from "../src/services/rewynd/rename.js";

const owner = "a".repeat(32);

async function backend(t) {
  const dataDir = mkdtempSync(path.join(tmpdir(), "rewynd-rename-test-"));
  const accounts = createAccountStore(dataDir);
  const app = express();
  app.use(renameRoutes({ accounts, dataDir, profiles: {}, stats: {} }));
  const server = app.listen(0, "127.0.0.1");
  await once(server, "listening");
  t.after(async () => {
    await new Promise((resolve) => server.close(resolve));
    rmSync(dataDir, { recursive: true, force: true });
  });
  return { accounts, server, dataDir };
}

async function restartBackend(t, dataDir, previousServer) {
  await new Promise((resolve) => previousServer.close(resolve));
  const accounts = createAccountStore(dataDir);
  const app = express();
  app.use(renameRoutes({ accounts, dataDir, profiles: {}, stats: {} }));
  const server = app.listen(0, "127.0.0.1");
  await once(server, "listening");
  t.after(async () => {
    await new Promise((resolve) => server.close(resolve));
  });
  return { accounts, server };
}

async function rename(server, body, headers = {}) {
  const { port } = server.address();
  const response = await fetch(`http://127.0.0.1:${port}/rewynd/api/account/rename`, {
    method: "POST",
    headers: { "content-type": "application/json", ...headers },
    body: JSON.stringify(body),
  });
  const text = await response.text();
  let parsed;
  try { parsed = JSON.parse(text); } catch { parsed = text; }
  return { status: response.status, body: parsed };
}

function accountMode(t, local = false) {
  const localPlay = process.env.REWYND_LOCAL_PLAY;
  const hostKey = process.env.REWYND_HOST_KEY;
  process.env.REWYND_LOCAL_PLAY = local ? "1" : "0";
  if (local) process.env.REWYND_HOST_KEY = "test-host-key";
  else delete process.env.REWYND_HOST_KEY;
  t.after(() => {
    if (localPlay === undefined) delete process.env.REWYND_LOCAL_PLAY;
    else process.env.REWYND_LOCAL_PLAY = localPlay;
    if (hostKey === undefined) delete process.env.REWYND_HOST_KEY;
    else process.env.REWYND_HOST_KEY = hostKey;
  });
}

function onlineMode(t) {
  accountMode(t);
}

test("online rename route creates a missing profile only for an explicit valid create", async (t) => {
  onlineMode(t);
  const { accounts, server } = await backend(t);

  const invalid = await rename(server, {
    from: "InvalidPlayer",
    to: "InvalidPlayer",
    owner,
    slot: "another-owner:slot",
    create: true,
    accountId: null,
  });
  assert.equal(invalid.status, 400);
  assert.equal(accounts.findByName("InvalidPlayer"), undefined);

  const created = await rename(server, {
    from: "NewPlayer",
    to: "NewPlayer",
    owner,
    slot: owner,
    create: true,
    accountId: null,
  });
  assert.equal(created.status, 200);
  assert.equal(created.body.renamed, true);
  assert.match(created.body.accountId, /^[a-f0-9]{32}$/);
  assert.equal(created.body.displayName, "NewPlayer");
  assert.equal(accounts.get(created.body.accountId).displayName, "NewPlayer");
});

test("online resume of a missing profile fails closed without creating an account", async (t) => {
  onlineMode(t);
  const { accounts, server } = await backend(t);

  const resumed = await rename(server, {
    from: "MissingPlayer",
    to: "MissingPlayer",
    owner,
    slot: owner,
    accountId: null,
    resumeName: true,
  });
  assert.equal(resumed.status, 409);
  assert.equal(resumed.body.renamed, false);
  assert.equal(resumed.body.reason, "The original profile is missing from this backend");
  assert.equal(accounts.list().length, 0);
});

test("an explicitly created online account survives a backend store restart without duplication", async (t) => {
  onlineMode(t);
  const { server, dataDir } = await backend(t);

  const created = await rename(server, {
    from: "PersistentPlayer",
    to: "PersistentPlayer",
    owner,
    slot: owner,
    create: true,
    accountId: null,
  });
  assert.equal(created.status, 200);

  const { accounts: restarted, server: restartedServer } = await restartBackend(t, dataDir, server);
  const persisted = restarted.get(created.body.accountId);
  assert.equal(persisted.displayName, "PersistentPlayer");
  assert.equal(restarted.findByName("PersistentPlayer").id, created.body.accountId);
  assert.equal(restarted.list().length, 1);

  const duplicate = await rename(restartedServer, {
    from: "PersistentPlayer",
    to: "PersistentPlayer",
    owner,
    slot: owner,
    create: true,
    accountId: null,
  });
  assert.equal(duplicate.status, 409);
  assert.equal(restarted.list().length, 1);
});

test("local-host account creation, binding and duplicate protection survive restart", async (t) => {
  accountMode(t, true);
  const { accounts, server, dataDir } = await backend(t);
  const body = {
    from: "LocalPlayer",
    to: "LocalPlayer",
    owner,
    slot: owner,
    create: true,
    accountId: null,
  };

  const browserAttempt = await rename(server, body, {
    "x-rewynd-host": "test-host-key",
    origin: "https://example.invalid",
  });
  assert.equal(browserAttempt.status, 403);
  assert.equal(accounts.findByName("LocalPlayer"), undefined);

  const created = await rename(server, body, { "x-rewynd-host": "test-host-key" });
  assert.equal(created.status, 200);
  assert.equal(created.body.renamed, true);

  const { accounts: restarted, server: restartedServer } = await restartBackend(t, dataDir, server);
  const persisted = restarted.get(created.body.accountId);
  assert.equal(persisted.displayName, "LocalPlayer");
  assert.equal(persisted.launcherSlot, owner);
  assert.equal(restarted.list().find((account) => account.launcherSlot === owner).id, created.body.accountId);
  assert.equal(restarted.list().length, 1);

  const duplicate = await rename(restartedServer, body, { "x-rewynd-host": "test-host-key" });
  assert.equal(duplicate.status, 409);
  assert.equal(restarted.list().length, 1);
});
