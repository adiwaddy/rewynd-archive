import { buildVersions, versionOf } from "./detect.js";

const manifestVersion = 1;

// Capability support is opt-in per build. Adding a build to buildVersions is not
// enough: an era must be registered here before its gameplay features are reported.
const eras = [
  { season: 1, chapter: 1, firstBuild: 3724489, lastBuild: 3807424 },
  { season: 2, chapter: 1, firstBuild: 3825894, lastBuild: 3889387 },
  { season: 3, chapter: 1, firstBuild: 3901517, lastBuild: 4019403 },
  { season: 4, chapter: 1, firstBuild: 4039451, lastBuild: 4166199 },
  { season: 5, chapter: 1, firstBuild: 4204761, lastBuild: 4363240 },
  { season: 6, chapter: 1, firstBuild: 4395664, lastBuild: 4573279 },
  { season: 7, chapter: 1, firstBuild: 4629139, lastBuild: 5046157 },
  { season: 8, chapter: 1, firstBuild: 5203069, lastBuild: 6165369 },
  { season: 9, chapter: 1, firstBuild: 6337466, lastBuild: 7609292 },
  { season: 10, chapter: 1, firstBuild: 7658179, lastBuild: 9380822 },
  { season: 11, chapter: 2, firstBuild: 9562734, lastBuild: 11265652 },
  { season: 12, chapter: 2, firstBuild: 11556442, lastBuild: 13498980 },
  { season: 13, chapter: 2, firstBuild: 13649278, lastBuild: 14113327 },
  { season: 14, chapter: 2, firstBuild: 14211474, lastBuild: 14786821 },
];

const seasonPackageContract = "rewynd.full-season-package.v1";

// Full-season downloads are exact-build products. Other registered builds may
// support gameplay, but they must not silently claim these historical events.
const seasonPackages = [
  {
    changelist: 13498980,
    id: "chapter2-season2",
    liveEvent: { id: "theDevice1261", name: "The Device" },
    ltm: { id: "theDevice", event: "theDevice1261" },
  },
  {
    changelist: 14786821,
    id: "chapter2-season4",
    liveEvent: { id: "galactusEvent1460", name: "The Devourer of Worlds" },
    ltm: { id: "galactusEvent", event: "galactusEvent1460" },
  },
];

function seasonPackageManifest(build) {
  const key = String(build ?? "").replace(/^CL-/i, "");
  const descriptor = seasonPackages.find((entry) => String(entry.changelist) === key);
  if (!descriptor) return null;
  return {
    contract: seasonPackageContract,
    id: descriptor.id,
    liveEvent: { ...descriptor.liveEvent },
    ltm: { ...descriptor.ltm },
  };
}

const capabilityNames = [
  "authentication",
  "friends",
  "parties",
  "partyJoinConfirmation",
  "matchmaking",
  "battleRoyale",
  "careerXp",
  "persistentRewards",
  "battlePass",
  "customBattlePass",
  "locker",
  "savedLoadouts",
  "arena",
  "tournaments",
  "bots",
];

const unavailableCapabilities = () => Object.fromEntries(
  capabilityNames.map((name) => [name, false]),
);

const seasonName = (season) => season === 10
  ? "Season X"
  : season >= 11
    ? `Chapter 2 Season ${season - 10}`
    : `Season ${season}`;

function eraAt(build) {
  const version = versionOf(build);
  const season = version ? Number(version.split(".")[0]) : null;
  return eras.find((era) => era.season === season) ?? null;
}

function eraDetails(era) {
  if (!era) return null;
  const builds = Object.keys(buildVersions)
    .map(Number)
    .filter((build) => build >= era.firstBuild && build <= era.lastBuild)
    .sort((a, b) => a - b);
  return {
    chapter: era.chapter,
    season: era.season,
    name: seasonName(era.season),
    firstBuild: String(era.firstBuild),
    lastBuild: String(era.lastBuild),
    firstVersion: buildVersions[era.firstBuild],
    lastVersion: buildVersions[era.lastBuild],
    builds: builds.map(String),
  };
}

function capabilitiesFor(era, build = era?.firstBuild) {
  if (!era) return unavailableCapabilities();
  const season = era.season;
  const numericBuild = Number(build);
  return {
    authentication: true,
    friends: true,
    parties: true,
    partyJoinConfirmation: true,
    matchmaking: true,
    battleRoyale: true,
    careerXp: true,
    persistentRewards: true,
    battlePass: season >= 2,
    customBattlePass: true,
    locker: true,
    savedLoadouts: numericBuild >= 12353830,
    arena: season >= 9,
    tournaments: numericBuild >= 4072250,
    bots: true,
  };
}

function latestEra() {
  return eraDetails(eras.at(-1));
}

function capabilityManifest(build) {
  const key = String(build ?? "").replace(/^CL-/i, "");
  const version = versionOf(key);
  const era = eraAt(key);
  if (!version || !era) {
    return {
      manifestVersion,
      build: key,
      version: null,
      known: false,
      era: null,
      capabilities: unavailableCapabilities(),
      seasonPackage: null,
      note: "Unregistered build: no gameplay capabilities are claimed. The allow-list decision is separate.",
    };
  }
  return {
    manifestVersion,
    build: String(key),
    version,
    known: true,
    era: eraDetails(era),
    capabilities: capabilitiesFor(era, key),
    seasonPackage: seasonPackageManifest(key),
  };
}

function capabilityCatalog() {
  return {
    manifestVersion,
    latest: latestEra(),
    eras: eras.map((era) => ({
      ...eraDetails(era),
      capabilities: capabilitiesFor(era, era.lastBuild),
    })),
  };
}

export {
  capabilityCatalog,
  capabilityManifest,
  capabilityNames,
  eraDetails,
  latestEra,
  manifestVersion,
  seasonPackageContract,
  seasonPackageManifest,
};
