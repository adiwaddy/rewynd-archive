import assert from "node:assert/strict";
import { mkdtempSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";
import { createArenaStore } from "../src/tournaments/arena.js";
import { arenaBoard } from "../src/tournaments/rivals.js";

const temporaryDirectory = () => mkdtempSync(path.join(tmpdir(), "rewynd-arena-test-"));

test("Arena Hype is persistent, idempotent and never negative", (t) => {
  const dataDir = temporaryDirectory();
  t.after(() => rmSync(dataDir, { recursive: true, force: true }));

  const store = createArenaStore(dataDir);
  const first = store.record("player-a", { matchId: "match-1", points: 100 }, 14);
  assert.equal(first.hype, 100);
  assert.equal(first.matches.length, 1);
  assert.equal(store.record("player-a", { matchId: "match-1", points: 100 }, 14), null);
  assert.equal(store.get("player-a", 14).hype, 100);

  const second = store.record("player-a", { matchId: "match-2", points: -150 }, 14);
  assert.equal(second.hype, 0);
  assert.equal(second.division, 0);
  assert.equal(second.matches.length, 2);

  const restarted = createArenaStore(dataDir);
  assert.equal(restarted.get("player-a", 14).hype, 0);
  assert.equal(restarted.get("player-a", 14).matches.length, 2);
  assert.equal(restarted.record("player-a", { matchId: "match-2", points: -150 }, 14), null);

  restarted.record("player-b", { matchId: "match-1", points: 500 }, 14);
  const board = arenaBoard("arena-test", restarted.list(14), new Date("2020-01-01T00:00:00.000Z"))
    .filter(({ bot }) => !bot);
  assert.deepEqual(board.map(({ accountId }) => accountId), ["player-b"]);
  assert.deepEqual(board.map(({ hype }) => hype), [500]);
  assert.equal(board[0].rank, 1);
});
