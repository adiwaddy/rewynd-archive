import assert from "node:assert/strict";
import test from "node:test";
import {
  capabilityCatalog,
  capabilityManifest,
  capabilityNames,
  seasonPackageContract,
  seasonPackageManifest,
} from "../src/builds/capabilities.js";

test("Chapter 1 build 1.8 exposes only its implemented era features", () => {
  const manifest = capabilityManifest("3724489");
  assert.equal(manifest.known, true);
  assert.equal(manifest.version, "1.8");
  assert.equal(manifest.era.chapter, 1);
  assert.equal(manifest.era.season, 1);
  assert.equal(manifest.era.name, "Season 1");
  assert.equal(manifest.capabilities.matchmaking, true);
  assert.equal(manifest.capabilities.parties, true);
  assert.equal(manifest.capabilities.careerXp, true);
  assert.equal(manifest.capabilities.customBattlePass, true);
  assert.equal(manifest.capabilities.battlePass, false);
  assert.equal(manifest.capabilities.arena, false);
  assert.equal(manifest.capabilities.savedLoadouts, false);
  assert.equal(manifest.capabilities.partyJoinConfirmation, true);
});

test("mid-era features use the requesting build, not the whole season", () => {
  assert.equal(capabilityManifest("4039451").capabilities.tournaments, false);
  assert.equal(capabilityManifest("4072250").capabilities.tournaments, true);
  assert.equal(capabilityManifest("11556442").capabilities.savedLoadouts, false);
  assert.equal(capabilityManifest("12353830").capabilities.savedLoadouts, true);
  assert.equal(capabilityManifest("6337466").capabilities.arena, true);
  assert.equal(capabilityManifest("3901517").era.season, 3);
  assert.equal(capabilityCatalog().eras.every((era) => (
    era.firstVersion && era.lastVersion && era.builds.length > 0
  )), true);
});

test("Chapter 2 Season 4 is the latest registered era", () => {
  const manifest = capabilityManifest("14786821");
  assert.equal(manifest.era.chapter, 2);
  assert.equal(manifest.era.season, 14);
  assert.equal(manifest.era.name, "Chapter 2 Season 4");
  assert.equal(manifest.capabilities.battlePass, true);
  assert.equal(manifest.capabilities.savedLoadouts, true);
  assert.equal(capabilityCatalog().latest.lastVersion, "14.60");
});

test("full-season packages bind exact clients to their real live events and LTMs", () => {
  assert.equal(seasonPackageContract, "rewynd.full-season-package.v1");
  assert.deepEqual(seasonPackageManifest("CL-13498980"), {
    contract: seasonPackageContract,
    id: "chapter2-season2",
    liveEvent: { id: "theDevice1261", name: "The Device" },
    ltm: { id: "theDevice", event: "theDevice1261" },
  });
  assert.deepEqual(capabilityManifest(14786821).seasonPackage, {
    contract: seasonPackageContract,
    id: "chapter2-season4",
    liveEvent: { id: "galactusEvent1460", name: "The Devourer of Worlds" },
    ltm: { id: "galactusEvent", event: "galactusEvent1460" },
  });
  assert.equal(seasonPackageManifest("13498981"), null);
  assert.equal(seasonPackageManifest("3724489"), null);
  assert.equal(seasonPackageManifest("not-a-build"), null);
  assert.equal(capabilityManifest("3724489").seasonPackage, null);
});

test("unregistered future builds claim no unsupported capabilities", () => {
  const manifest = capabilityManifest("99999999");
  assert.equal(manifest.known, false);
  assert.equal(manifest.version, null);
  assert.equal(manifest.era, null);
  assert.equal(manifest.seasonPackage, null);
  for (const name of capabilityNames) {
    assert.equal(manifest.capabilities[name], false, name);
  }
  assert.match(manifest.note, /allow-list decision is separate/i);
});
