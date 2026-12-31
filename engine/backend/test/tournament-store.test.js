import assert from "node:assert/strict";
import { mkdtempSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";
import {
  createTournamentStore,
  defaultRuleset,
  leaderboardOf,
  tournamentPlaylists,
} from "../src/tournaments/store.js";

const temporaryDirectory = () => mkdtempSync(path.join(tmpdir(), "rewynd-tournament-test-"));

test("tournament results and leaderboard order survive restart and replay", (t) => {
  const dataDir = temporaryDirectory();
  t.after(() => rmSync(dataDir, { recursive: true, force: true }));
  const now = new Date("2020-01-01T12:00:00.000Z");

  const store = createTournamentStore(dataDir);
  const event = store.create({
    name: "Rewynd Test Cup",
    playlist: tournamentPlaylists[0].id,
    ruleset: defaultRuleset,
    startsAt: "2020-01-01T00:00:00.000Z",
    endsAt: "2020-01-02T00:00:00.000Z",
  }, now);

  const [scored] = store.recordResult("player-a", event.playlistId, {
    place: 1,
    kills: 3,
    matchId: "match-1",
    only: event.id,
  }, now);
  assert.equal(scored.eventId, event.id);
  assert.ok(scored.points > 0);
  assert.deepEqual(store.recordResult("player-a", event.playlistId, {
    place: 1,
    kills: 3,
    matchId: "match-1",
    only: event.id,
  }, now), []);

  store.recordResult("player-b", event.playlistId, {
    place: 2,
    kills: 1,
    matchId: "match-2",
    only: event.id,
  }, now);
  const leaderboard = leaderboardOf(event);
  assert.equal(leaderboard[0].accountId, "player-a");
  assert.equal(leaderboard[0].matches, 1);
  assert.equal(leaderboard[1].accountId, "player-b");

  const restarted = createTournamentStore(dataDir);
  const persisted = restarted.get(event.id);
  assert.equal(persisted.players["player-a"].matches.length, 1);
  assert.deepEqual(restarted.recordResult("player-a", event.playlistId, {
    place: 1,
    kills: 3,
    matchId: "match-1",
    only: event.id,
  }, now), []);
  assert.equal(leaderboardOf(persisted)[0].accountId, "player-a");
});
