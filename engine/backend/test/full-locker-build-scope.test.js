import assert from "node:assert/strict";
import { mkdtempSync, readFileSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";
import { inBuild } from "../src/builds/context.js";
import { grantFullLocker } from "../src/profiles/athena.js";
import { openSession } from "../src/profiles/session.js";
import { createProfileStore } from "../src/profiles/store.js";

test("full locker grants a native cosmetic even when another build's custom pack uses its template", (t) => {
  const dataDir = mkdtempSync(path.join(tmpdir(), "rewynd-full-locker-scope-test-"));
  t.after(() => rmSync(dataDir, { recursive: true, force: true }));

  inBuild("14786821", () => {
    const session = openSession(createProfileStore(dataDir), "player");
    grantFullLocker(session, { keepLevel: true });
    session.commit();
  });

  const profile = JSON.parse(readFileSync(path.join(dataDir, "accounts", "player", "profiles", "athena.json"), "utf8"));
  const items = Object.values(profile.items).map(({ templateId }) => templateId.toLowerCase());
  assert.ok(items.includes("athenadance:eid_playereleven"));
  assert.ok(profile.coreGrantedCosmetics.some((templateId) => templateId.toLowerCase() === "athenadance:eid_playereleven"));
});
