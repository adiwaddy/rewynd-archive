import assert from "node:assert/strict";
import { mkdtempSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";
import { createSessionStore } from "../src/matchmaking/sessions.js";

const sessionExpiryMs = 5 * 60 * 1000;

function withNow(value, run) {
  const original = Date.now;
  Date.now = () => value;
  try {
    return run();
  } finally {
    Date.now = original;
  }
}

function temporaryDirectory() {
  return mkdtempSync(path.join(tmpdir(), "rewynd-session-expiry-"));
}

function sessionFields() {
  return {
    ownerName: "Host",
    attributes: { GAMEMODE_s: "FORTATHENA" },
  };
}

test("an expired session does not reappear for five minutes after a backend restart", () => {
  const directory = temporaryDirectory();
  let id;
  try {
    withNow(1_000_000, () => {
      const store = createSessionStore({ dataDir: directory });
      const session = store.create(sessionFields(), "127.0.0.1", "host-account", { build: "3724489" });
      id = session.id;
      session.lastUpdated = new Date(1_000_000 - sessionExpiryMs - 1).toISOString();
      session.match = { parties: [], players: [], noFill: [], bucketId: "bucket:NA:Playlist_DefaultSolo" };
      store.flush();
    });

    withNow(1_001_000, () => {
      const restarted = createSessionStore({ dataDir: directory });
      assert.deepEqual(restarted.savedMatches(), []);
      assert.equal(restarted.get(id), undefined);
      assert.deepEqual(restarted.list(), []);
    });
  } finally {
    rmSync(directory, { recursive: true, force: true });
  }
});

test("a live session expires from its heartbeat, not from store creation or restart", () => {
  const directory = temporaryDirectory();
  let id;
  try {
    withNow(2_000_000, () => {
      const store = createSessionStore({ dataDir: directory });
      id = store.create(sessionFields(), "127.0.0.1", "host-account", { build: "3724489" }).id;
      store.flush();
    });

    withNow(2_000_000 + sessionExpiryMs - 1000, () => {
      const store = createSessionStore({ dataDir: directory });
      assert.equal(store.heartbeat(id)?.id, id);
      store.get(id).lastUpdated = new Date(2_000_000 + sessionExpiryMs - 1000).toISOString();
      store.flush();
    });

    withNow(2_000_000 + 2 * sessionExpiryMs - 2000, () => {
      const store = createSessionStore({ dataDir: directory });
      assert.equal(store.get(id)?.id, id);
    });

    withNow(2_000_000 + 2 * sessionExpiryMs, () => {
      const store = createSessionStore({ dataDir: directory });
      assert.equal(store.get(id), undefined);
    });
  } finally {
    rmSync(directory, { recursive: true, force: true });
  }
});

test("invalid persisted timestamps fail closed instead of leaving hidden sessions addressable", () => {
  const directory = temporaryDirectory();
  let id;
  try {
    withNow(3_000_000, () => {
      const store = createSessionStore({ dataDir: directory });
      id = store.create(sessionFields(), "127.0.0.1", "host-account", { build: "3724489" }).id;
      store.get(id).lastUpdated = "not-a-date";
      store.flush();
    });

    withNow(3_001_000, () => {
      const store = createSessionStore({ dataDir: directory });
      assert.deepEqual(store.list(), []);
      assert.equal(store.get(id), undefined);
      assert.deepEqual(store.savedMatches(), []);
    });
  } finally {
    rmSync(directory, { recursive: true, force: true });
  }
});
