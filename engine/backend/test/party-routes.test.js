import assert from "node:assert/strict";
import express from "express";
import { once } from "node:events";
import { mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";
import { createPartyStore, partyRoutes } from "../src/services/party/parties.js";

const accounts = {
  one: { id: "one", displayName: "One" },
  two: { id: "two", displayName: "Two" },
  three: { id: "three", displayName: "Three" },
};

function backend(dataDir) {
  const app = express();
  const notifications = [];
  const parties = createPartyStore(dataDir);
  app.use(express.json());
  app.use(partyRoutes({
    tokens: {
      find(token) {
      return token === "one" || token === "two" || token === "three"
        ? { token, accountId: token, clientId: "test", expiresAt: Date.now() + 60_000 }
        : null;
      },
      lastSeen: () => Date.now(),
      seen: () => {},
    },
    accounts: { get: (id) => accounts[id] },
    parties,
    xmpp: {
      notifyRaw(accountId, body) {
        notifications.push({ accountId, body });
      },
      isOnline: () => true,
    },
  }));
  const server = app.listen(0, "127.0.0.1");
  return {
    parties,
    notifications,
    server,
    async close() {
      parties.flush();
      await new Promise((resolve) => server.close(resolve));
    },
  };
}

async function request(server, method, route, token, body) {
  if (!server.listening) await once(server, "listening");
  const address = server.address();
  const response = await fetch(`http://127.0.0.1:${address.port}${route}`, {
    method,
    headers: {
      authorization: `Bearer ${token}`,
      "content-type": "application/json",
    },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  const text = await response.text();
  return {
    status: response.status,
    body: text ? JSON.parse(text) : null,
  };
}

const joinInfo = {
  connection: { id: "jid", meta: {} },
  meta: { "urn:epic:member:dn_s": "Player" },
};

test("party invites validate accounts and party membership survives restart", async (t) => {
  const dataDir = mkdtempSync(path.join(tmpdir(), "rewynd-party-test-"));
  t.after(() => rmSync(dataDir, { recursive: true, force: true }));

  let current = backend(dataDir);
  t.after(async () => current.close());
  const base = "/party/api/v1/RewyndHQ";
  const created = await request(current.server, "POST", `${base}/parties`, "one", {
    config: { joinability: "INVITE_ONLY", max_size: 2 },
    join_info: joinInfo,
  });
  assert.equal(created.status, 200);
  const partyId = created.body.id;

  const missingInvite = await request(current.server, "POST", `${base}/parties/${partyId}/invites/missing`, "one", {});
  assert.equal(missingInvite.status, 404);
  const missingPing = await request(current.server, "POST", `${base}/user/two/pings/missing`, "two", {});
  assert.equal(missingPing.status, 404);

  const invited = await request(current.server, "POST", `${base}/parties/${partyId}/invites/two`, "one", {});
  assert.equal(invited.status, 204);
  const pending = await request(current.server, "GET", `${base}/user/two`, "two");
  assert.equal(pending.body.invites.length, 1);

  const joined = await request(current.server, "POST", `${base}/parties/${partyId}/members/two/join`, "two", joinInfo);
  assert.equal(joined.status, 200);
  assert.deepEqual(joined.body, { status: "JOINED", party_id: partyId });
  assert.ok(current.notifications.some(({ body }) => body.type.endsWith(".MEMBER_JOINED")));
  assert.equal(current.parties.get(partyId).members.length, 2);

  await current.close();
  current = backend(dataDir);
  const restored = await request(current.server, "GET", `${base}/parties/${partyId}`, "one");
  assert.equal(restored.status, 200);
  assert.deepEqual(restored.body.members.map(({ account_id }) => account_id).sort(), ["one", "two"]);
});

const base = "/party/api/v1/RewyndHQ";

async function createParty(current, config = {}) {
  const response = await request(current.server, "POST", `${base}/parties`, "one", {
    config: { joinability: "OPEN", max_size: 2, ...config },
    join_info: joinInfo,
  });
  assert.equal(response.status, 200);
  return response.body.id;
}

test("join confirmation is durable, idempotent and captain-only", async (t) => {
  const dataDir = mkdtempSync(path.join(tmpdir(), "rewynd-party-confirmation-test-"));
  t.after(() => rmSync(dataDir, { recursive: true, force: true }));
  let current = backend(dataDir);
  t.after(async () => current.close());
  const partyId = await createParty(current, { join_confirmation: true });

  const applied = await request(current.server, "POST", `${base}/parties/${partyId}/members/two/join`, "two", joinInfo);
  assert.equal(applied.status, 200);
  assert.deepEqual(applied.body, { status: "PENDING", party_id: partyId });
  assert.equal(current.parties.get(partyId).members.length, 1);
  assert.equal(current.parties.get(partyId).applicants.length, 1);

  const duplicate = await request(current.server, "POST", `${base}/parties/${partyId}/members/two/join`, "two", joinInfo);
  assert.deepEqual(duplicate.body, { status: "PENDING", party_id: partyId });
  assert.equal(current.parties.get(partyId).applicants.length, 1);
  assert.equal(current.notifications.filter(({ body }) => body.type.endsWith(".MEMBER_REQUIRE_CONFIRMATION")).length, 1);

  const pending = await request(current.server, "GET", `${base}/user/two`, "two");
  assert.equal(pending.body.current.length, 0);
  assert.equal(pending.body.pending.length, 1);
  assert.equal(pending.body.pending[0].id, partyId);

  await current.close();
  current = backend(dataDir);
  const restored = await request(current.server, "GET", `${base}/parties/${partyId}`, "one");
  assert.equal(restored.body.applicants.length, 1);
  assert.equal(restored.body.applicants[0].account_id, "two");

  const notCaptain = await request(current.server, "POST", `${base}/parties/${partyId}/members/two/confirm`, "two", {});
  assert.equal(notCaptain.status, 403);
  assert.equal(notCaptain.body.errorCode, "errors.com.rewyndinc.social.party.not_leader");
  const confirmed = await request(current.server, "POST", `${base}/parties/${partyId}/members/two/confirm`, "one", {});
  assert.equal(confirmed.status, 204);
  assert.equal(current.parties.get(partyId).members.length, 2);
  assert.equal(current.parties.get(partyId).applicants.length, 0);
  assert.ok(current.notifications.some(({ body }) => body.type.endsWith(".MEMBER_JOINED") && body.account_id === "two"));

  const repeated = await request(current.server, "POST", `${base}/parties/${partyId}/members/two/confirm`, "one", {});
  assert.equal(repeated.status, 404);
  assert.equal(repeated.body.errorCode, "errors.com.rewyndinc.social.party.applicant_not_found");

  await current.close();
  current = backend(dataDir);
  const afterRestart = await request(current.server, "GET", `${base}/parties/${partyId}`, "one");
  assert.deepEqual(afterRestart.body.members.map(({ account_id }) => account_id).sort(), ["one", "two"]);
});

test("reject and expiry consume applications without adding members", async (t) => {
  const dataDir = mkdtempSync(path.join(tmpdir(), "rewynd-party-reject-test-"));
  t.after(() => rmSync(dataDir, { recursive: true, force: true }));
  const current = backend(dataDir);
  t.after(() => current.close());
  const partyId = await createParty(current, { join_confirmation: true });

  const missing = await request(current.server, "POST", `${base}/parties/${partyId}/members/three/reject`, "one", {});
  assert.equal(missing.status, 404);
  assert.equal(missing.body.errorCode, "errors.com.rewyndinc.social.party.applicant_not_found");

  const applied = await request(current.server, "POST", `${base}/parties/${partyId}/members/two/join`, "two", joinInfo);
  assert.equal(applied.body.status, "PENDING");
  const rejected = await request(current.server, "POST", `${base}/parties/${partyId}/members/two/reject`, "one", {});
  assert.equal(rejected.status, 204);
  assert.equal(current.parties.get(partyId).applicants.length, 0);
  assert.equal(current.parties.get(partyId).members.length, 1);
  const repeated = await request(current.server, "POST", `${base}/parties/${partyId}/members/two/reject`, "one", {});
  assert.equal(repeated.status, 404);

  const again = await request(current.server, "POST", `${base}/parties/${partyId}/members/two/join`, "two", joinInfo);
  assert.equal(again.body.status, "PENDING");
  assert.equal(current.parties.get(partyId).applicants.length, 1);

  current.parties.get(partyId).applicants[0].expires_at = new Date(Date.now() - 1).toISOString();
  const expiredPending = await request(current.server, "GET", `${base}/user/two`, "two");
  assert.deepEqual(expiredPending.body.pending, []);
  const expired = await request(current.server, "POST", `${base}/parties/${partyId}/members/two/confirm`, "one", {});
  assert.equal(expired.status, 404);
  assert.equal(expired.body.errorCode, "errors.com.rewyndinc.social.party.applicant_not_found");
  assert.equal(current.parties.get(partyId).applicants.length, 0);
  assert.equal(current.parties.get(partyId).members.length, 1);
});

test("party snapshot normalization and damaged-file recovery keep the API available", async (t) => {
  const dataDir = mkdtempSync(path.join(tmpdir(), "rewynd-party-recovery-test-"));
  t.after(() => rmSync(dataDir, { recursive: true, force: true }));
  let current = backend(dataDir);
  t.after(async () => current.close());
  const partyId = await createParty(current, { join_confirmation: true });
  const applied = await request(current.server, "POST", `${base}/parties/${partyId}/members/two/join`, "two", joinInfo);
  assert.equal(applied.body.status, "PENDING");
  await current.close();

  const snapshotPath = path.join(dataDir, "party", "parties.json");
  const snapshot = JSON.parse(readFileSync(snapshotPath, "utf8"));
  snapshot.parties[0].applicants = {};
  snapshot.parties[0].invites = {};
  writeFileSync(snapshotPath, JSON.stringify(snapshot));
  current = backend(dataDir);
  const normalized = await request(current.server, "GET", `${base}/parties/${partyId}`, "one");
  assert.equal(normalized.status, 200);
  assert.deepEqual(normalized.body.applicants, []);
  assert.deepEqual(normalized.body.invites, []);
  await current.close();

  writeFileSync(snapshotPath, "{not-json");
  current = backend(dataDir);
  const recovered = await request(current.server, "GET", `${base}/user/one`, "one");
  assert.equal(recovered.status, 200);
  assert.deepEqual(recovered.body.current, []);
  assert.deepEqual(recovered.body.pending, []);
  assert.ok(readdirSync(path.dirname(snapshotPath)).some((name) => name.startsWith("parties.json.unreadable-")));
});
