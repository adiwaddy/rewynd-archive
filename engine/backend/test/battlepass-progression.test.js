import assert from "node:assert/strict";
import test from "node:test";
import { configureBattlePass } from "../src/battlepass/season1.js";
import { inBuild } from "../src/builds/context.js";
import { maxSeasonLevel, nextSeasonXp } from "../src/profiles/athena.js";

const inSeasonOne = (callback) => inBuild("3724489", callback);

test("Season 1 honors the custom maximum level without inventing levels", () => {
  configureBattlePass({ maxSeasonLevel: 10 });
  try {
    inSeasonOne(() => {
      assert.equal(maxSeasonLevel(), 10);
      assert.deepEqual(nextSeasonXp({ level: 9, xp: 0 }, 1_000_000), {
        level: 10,
        xp: 0,
      });
      assert.deepEqual(nextSeasonXp({ level: 10, xp: 50 }, 100), {
        level: 10,
        xp: 0,
      });
    });
  } finally {
    configureBattlePass(null);
  }
});

test("Season 1 defaults retain the native level table", () => {
  inSeasonOne(() => {
    assert.equal(maxSeasonLevel(), 99);
    const result = nextSeasonXp({ level: 1, xp: 0 }, 1);
    assert.equal(result.level, 1);
    assert.equal(result.xp, 1);
  });
});
