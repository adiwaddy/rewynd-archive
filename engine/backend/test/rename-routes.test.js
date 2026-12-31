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
  return { accounts, server };
}

async function rename(server, body) {
  const { port } = server.address();
  const response = await fetch(`http://127.0.0.1:${port}/rewynd/api/account/rename`, {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: JSON.stringify(body),
  });
  const text = await response.text();
  let parsed;
  try { parsed = JSON.parse(text); } catch { parsed = text; }
  return { status: response.status, body: parsed };
}

function onlineMode(t) {
  const localPlay = process.env.REWYND_LOCAL_PLAY;
  const hostKey = process.env.REWYND_HOST_KEY;
  process.env.REWYND_LOCAL_PLAY = "0";
  delete process.env.REWYND_HOST_KEY;
  t.after(() => {
    if (localPlay === undefined) delete process.env.REWYND_LOCAL_PLAY;
    else process.env.REWYND_LOCAL_PLAY = localPlay;
    if (hostKey === undefined) delete process.env.REWYND_HOST_KEY;
    else process.env.REWYND_HOST_KEY = hostKey;
  });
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
