import assert from "node:assert/strict";
import { once } from "node:events";
import express from "express";
import fs from "node:fs";
import { mkdtempSync, readFileSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";
import { dedicatedServerClient } from "../src/accounts/clients.js";
import { inBuild } from "../src/builds/context.js";
import { battleRoyaleRoutes } from "../src/services/arena/battleroyale.js";
import { profileRoutes } from "../src/services/mcp/profile.js";
import { createTournamentEntries } from "../src/tournaments/entries.js";
import { createTournamentStore } from "../src/tournaments/store.js";
import { createProfileStore } from "../src/profiles/store.js";
import { createStatsStore } from "../src/stats/store.js";

const build = "12353830";
const accountId = "player";
const matchId = "match-reward-transaction-1";
const recordResultsPath = "/fortnite/api/game/v2/battleroyale/recordresults";

function backend(dataDir, eventId) {
  const app = express();
  const profiles = createProfileStore(dataDir);
  const stats = createStatsStore(dataDir);
  const tournaments = createTournamentStore(dataDir);
  const context = {
    tokens: {
      find: (token) => token === "server"
        ? { token, clientId: dedicatedServerClient.id }
        : { token, accountId, clientId: "test" },
      seen: () => {},
    },
    accounts: { get: () => ({ id: accountId, displayName: "Player" }) },
    sessions: { hostedBy: () => [], list: () => [] },
    profiles,
    stats,
    tournaments,
    tournamentEntries: createTournamentEntries({ tournaments }),
    settings: { get: () => ({}) },
    dataDir,
  };
  app.use(express.json({ limit: "1mb" }));
  app.use((req, res, next) => inBuild(build, next));
  app.use(profileRoutes(context));
  app.use(battleRoyaleRoutes(context));
  app.use((error, req, res, next) => {
    if (res.headersSent) return next(error);
    res.status(500).json({ error: "unexpected_test_error" });
  });
  const server = app.listen(0, "127.0.0.1");
  return {
    server,
    tournaments,
    stats,
    eventId,
    async close() {
      if (!server.listening) return;
      await new Promise((resolve) => {
        server.close(resolve);
        server.closeAllConnections();
      });
    },
  };
}

async function request(current, route, body, token = "server") {
  if (!current.server.listening) await once(current.server, "listening");
  const { port } = current.server.address();
  const response = await fetch(`http://127.0.0.1:${port}${route}`, {
    method: "POST",
    headers: {
      authorization: `Bearer ${token}`,
      "content-type": "application/json",
    },
    body: JSON.stringify(body),
  });
  const text = await response.text();
  return { status: response.status, body: text ? JSON.parse(text) : null };
}

async function queryProfile(current, profileId = "athena") {
  return request(current, `/fortnite/api/game/v2/profile/${accountId}/client/QueryProfile?profileId=${profileId}`, {}, "player");
}

function resultBody() {
  return {
    playlistId: 58082,
    playlistName: "Playlist_ShowdownTournament_Solo",
    build,
    matchId,
    results: [{ accountId, place: 1, kills: 2, secondsAlive: 600 }],
  };
}

function statePaths(dataDir) {
  const account = path.join(dataDir, "accounts", accountId);
  return {
    athena: path.join(account, "profiles", "athena.json"),
    profile0: path.join(account, "profiles", "profile0.json"),
    stats: path.join(account, "stats.json"),
    tournaments: path.join(dataDir, "tournaments.json"),
  };
}

function snapshot(paths) {
  return Object.fromEntries(Object.entries(paths).map(([name, file]) => [name, readFileSync(file, "utf8")]));
}

test("match rewards recover from a failed tournament write and replay exactly once", async (t) => {
  const dataDir = mkdtempSync(path.join(tmpdir(), "rewynd-match-result-test-"));
  t.after(() => rmSync(dataDir, { recursive: true, force: true }));
  let current;
  const eventId = inBuild(build, () => {
    const tournaments = createTournamentStore(dataDir);
    return tournaments.create({ playlist: "tournamentS12Solo", startsAt: null, endsAt: null }).id;
  });
  current = backend(dataDir, eventId);
  t.after(async () => current.close());

  const queried = await queryProfile(current);
  assert.equal(queried.status, 200, JSON.stringify(queried.body));
  const queriedCore = await queryProfile(current, "common_core");
  assert.equal(queriedCore.status, 200, JSON.stringify(queriedCore.body));
  const paths = statePaths(dataDir);
  const tournamentBefore = readFileSync(paths.tournaments, "utf8");
  const renameSync = fs.renameSync;
  let injected = false;
  fs.renameSync = function (source, destination) {
    if (!injected && String(source).endsWith(".tmp") && String(destination) === paths.tournaments) {
      injected = true;
      const error = new Error("injected tournament rename failure");
      error.code = "EIO";
      throw error;
    }
    return renameSync.call(this, source, destination);
  };

  let failed;
  try {
    failed = await request(current, recordResultsPath, resultBody());
  } finally {
    fs.renameSync = renameSync;
  }
  assert.equal(injected, true);
  assert.equal(failed.status, 500);
  assert.equal(readFileSync(paths.tournaments, "utf8"), tournamentBefore);

  const recorded = await request(current, recordResultsPath, resultBody());
  assert.equal(recorded.status, 200, JSON.stringify(recorded.body));
  assert.equal(recorded.body.results.length, 1);
  assert.ok(recorded.body.results[0].totalSeasonXpGained > 0);
  assert.equal(current.tournaments.get(eventId).players[accountId].matches.length, 1);
  assert.equal(current.stats.playlists(accountId)?.["58082"]?.matchesplayed, 1);

  const beforeReplay = snapshot(paths);
  const replayed = await request(current, recordResultsPath, resultBody());
  assert.equal(replayed.status, 200, JSON.stringify(replayed.body));
  assert.deepEqual(replayed.body, recorded.body);
  assert.deepEqual(snapshot(paths), beforeReplay);

  await current.close();
  current = backend(dataDir, eventId);
  assert.equal(current.tournaments.get(eventId).players[accountId].matches.length, 1);
  assert.equal(current.stats.playlists(accountId)?.["58082"]?.matchesplayed, 1);

  const restored = await queryProfile(current);
  assert.equal(restored.status, 200, JSON.stringify(restored.body));
  const tournamentPlayer = current.tournaments.get(eventId).players[accountId];
  assert.equal(tournamentPlayer.matches.length, 1);
  assert.equal(tournamentPlayer.matches[0].matchId, matchId);

  const afterRestart = await request(current, recordResultsPath, resultBody());
  assert.equal(afterRestart.status, 200, JSON.stringify(afterRestart.body));
  assert.deepEqual(afterRestart.body, recorded.body);
  assert.deepEqual(snapshot(paths), beforeReplay);
});
