import assert from "node:assert/strict";
import test from "node:test";
import { sessionAdminSummary } from "../src/matchmaking/sessions.js";

test("loopback admin sessions expose the exact build and playlist without host internals", () => {
  const summary = sessionAdminSummary({
    id: "session-1",
    hostBuild: "12353830",
    hostAddress: "192.0.2.1",
    playlistName: "Playlist_DefaultDuo",
    publicPlayers: ["player"],
    privatePlayers: [],
    maxPublicPlayers: 1,
    maxPrivatePlayers: 0,
    started: true,
    lastUpdated: new Date(0).toISOString(),
  });
  assert.equal(summary.build, "12353830");
  assert.equal(summary.playlistName, "Playlist_DefaultDuo");
  assert.equal(summary.currentPlayers, 1);
  assert.equal("hostBuild" in summary, false);
  assert.equal("hostAddress" in summary, false);
});

test("loopback admin sessions fail closed when build or playlist is absent", () => {
  const summary = sessionAdminSummary({
    id: "session-2",
    publicPlayers: [],
    privatePlayers: [],
    maxPublicPlayers: 0,
    maxPrivatePlayers: 0,
  });
  assert.equal(summary.build, null);
  assert.equal(summary.playlistName, null);
});
