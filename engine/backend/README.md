# Rewynd Engine backend

This is the real Engine HTTP backend. It is not the removed lightweight web arena and does not replace the native game client.

## Run and test

Requires Node.js 22 or newer.

```sh
npm install
npm start
npm test
```

The default HTTP port is `5595`; the local service is `http://127.0.0.1:5595`. Use `--port`, `--data`, or `config.json` for the existing configuration options. The default data directory is `data` relative to the backend working directory.

## Build capabilities

The backend exposes an opt-in capability manifest so launchers and bridges do not infer support merely from a recognized build number:

- `GET /rewynd/api/capabilities` returns the registered era catalog and latest registered era.
- `GET /rewynd/api/capabilities/:build` returns one build manifest. Both numeric builds and the `CL-` prefix are accepted.
- `GET /rewynd/api/status` includes `latestEra` alongside the existing status fields.

A build manifest has this shape:

```json
{
  "manifestVersion": 1,
  "build": "3724489",
  "version": "1.8",
  "known": true,
  "era": { "chapter": 1, "season": 1, "name": "Season 1" },
  "capabilities": {
    "parties": true,
    "partyJoinConfirmation": true,
    "battlePass": false
  }
}
```

The actual response includes the complete era metadata and every capability flag. Capability flags are deliberately explicit:

- Chapter 1 build 1.8 remains supported without claiming the later Battle Pass, saved-loadout, or Arena APIs.
- Mid-era flags such as tournaments and saved loadouts use the requesting build, not only its season.
- Season 3 begins at build `3901517`; that boundary is not accidentally classified as Season 2.
- An unregistered build returns `known: false`, `version: null`, `era: null`, and every capability as `false`. This is separate from the build allow-list decision.
- Chapter 2 Season 4 (`14.60`) is the latest registered era. Later eras must be implemented and registered before their capabilities are advertised.

The Electron launcher imports the installed backend's `capabilityManifest(...)` directly before selecting a build, so it does not maintain a second support registry. Unregistered builds and unavailable core gameplay capabilities leave `SelectedBuild` unchanged. For the cloud worker, `GET /admin/api/sessions` includes `build` (the session's `hostBuild`) and `playlistName`; these are loopback-admin evidence fields used to bind a ready match to the requested client and mode. They do not replace native-client or live-match verification.

## Matchmaking ticket security

Player and game-server matchmaking tickets keep the native `Epic-Signed` payload/signature format. The WebSocket upgrade now rejects malformed signed payloads and tickets five minutes or more after issue; timestamps more than 30 seconds in the future also fail closed. Ticket HMAC keys remain process-local and random, so tickets issued before a backend restart are rejected rather than treated as durable login credentials. Tickets are not persisted as an alternative to account authentication.

Game sessions also expire from their actual heartbeat timestamps. Restarting the backend does not grant an already-expired session another five minutes; expired or invalid persisted sessions are removed before saved matches are restored. Removal still leaves the existing tombstone so a later server report can recognize a previously known session.

Coverage includes valid player/server tickets, the exact ticket/session expiry boundaries, clock skew, malformed fields, bad signatures/kinds, real matchmaker integration, heartbeat extension, restart invalidation, and invalid persisted timestamps. These are protocol/store tests, not a native-client or live-match result.

## Full-season package identity

`capabilityManifest(build)` also exposes `seasonPackage`. It is non-null only for the exact downloadable full-season clients: 12.61 / CL-13498980 (`chapter2-season2`, The Device + `theDevice`) and 14.60 / CL-14786821 (`chapter2-season4`, The Devourer of Worlds + `galactusEvent`). The object uses contract `rewynd.full-season-package.v1` and binds the package ID, live-event ID/name and event LTM identity. Other and unknown builds return `seasonPackage: null`; ordinary gameplay support must not be presented as one of these packaged event downloads. `seasonPackageManifest(build)` exposes the same lookup for local installer validation.

## Launcher event capability contract

Electron can use the loopback admin endpoint without exposing the broader matchmaking overview:

```text
GET /admin/api/launcher/events?build=13498980
```

The response contains `build`, `eventsOn`, the build-scoped `events` cards, `shop`, and `ltms`. Event cards expose `id`, `kind`, `name`, `about`, `flags`, current `mode`, allowed `modes`, `labels`, `live`, `now`, `span`, `startAt`, `endAt`, `tone`, and `text`. The `now` boolean separately advertises the Start now action even though `now` is not one of the persisted modes.

Write to the same path with JSON and one of these bodies:

- Global event switch: `{ "build": 13498980, "on": true }`.
- Event schedule: `{ "build": 13498980, "event": "theDevice1261", "mode": "dates" }`, or use `off`, `custom`, or `now` where accepted. A custom schedule supplies an ISO `startAt`; these two live events take a start time only. `now` schedules five minutes ahead to leave time to queue and land.

The verified live-event IDs are:

| Build | Event card | Event playlist | Support limit |
| --- | --- | --- | --- |
| 12.61 / CL-13498980 | `theDevice1261` — The Device | LTM `theDevice`, playlist 323 / `Playlist_Fritter_40` | The actual show and playlist are 12.61; 12.60 only has lobby lead-up support. |
| 14.60 / CL-14786821 | `galactusEvent1460` — The Devourer of Worlds | LTM `galactusEvent`, playlist 322 / `Playlist_Junior_32` | Real Galactus event support, not a generic Season 14 claim. |

`ltms.originalDates` and `ltms.allGameModes` describe the global switches. Each build-scoped `ltms.list` entry contains `id`, `name`, `name351`, `playlistId`, `playlistName`, `teams`, `playlistTeams`, `description`, `original`, `windows`, `inWindow`, `eventOnly`, effective `enabled`, and `canSet`. Entries absent from a build's list are not supported on that build and must not become decorative UI controls. Event-only playlists have `canSet: false` and follow their event schedule. Other LTMs have `canSet: false` while Original dates or All game modes makes an individual switch ineffective, and whenever the Engine's own build rule makes the switch a no-op. Event and LTM writes against the wrong build fail with 400 without changing settings.

For a regular LTM, write:

```json
{ "build": 4072250, "ltm": { "id": "infinityGauntlet", "enabled": true } }
```

The Infinity Gauntlet/Thanos contract is `infinityGauntlet`, playlist 33 / `Playlist_Carmine`, on **4.1 / CL-4053532 and 4.2 / CL-4072250 only**. It is not a 14.60 mode. Its description records the real behavior: the Gauntlet arrives by meteor, turns a player into Thanos, and drops when Thanos is eliminated. On 4.1 the Engine's `newIn` rule keeps it available (`enabled: true`, `canSet: false`), so a manual switch must not be rendered or written there. On 4.2 the manual switch is available after the global options below are disabled.

Before using manual per-mode switches, explicitly write `{ "build": 4072250, "ltmOptions": { "originalDates": false, "allGameModes": false } }` to `/admin/api/launcher/events`. These global options affect all modes; Electron must not silently apply them merely because someone clicked Thanos. The existing authenticated admin endpoint `POST /admin/api/matchmaking/config` uses the equivalent `{ "ltmOriginalDates": false, "allGameModes": false }` fields and exposes the same persisted state. The launcher LTM write returns 400 rather than silently changing a switch that would have no effect when either global option is on. Invalid `ltmOptions`, mode/build pairs and non-boolean `enabled` values also fail with 400 without changing settings.

## Party join confirmation

Party routes remain under `/party/api/v1/:namespace`, including the compatibility namespace used by existing clients.

Create or update a party with `config.join_confirmation: true` to require captain approval. A join then behaves as follows:

1. `POST /parties/:partyId/members/:accountId/join` creates one durable applicant and returns `{ "status": "PENDING", "party_id": "..." }` instead of adding a member.
2. Repeating that join is idempotent while the application is live; it does not duplicate the applicant or notification.
3. `GET /user/:accountId` includes the party in `pending`, while `current` remains empty until confirmation.
4. The captain receives `MEMBER_REQUIRE_CONFIRMATION`. Only the captain can call:
   - `POST /parties/:partyId/members/:accountId/confirm`
   - `POST /parties/:partyId/members/:accountId/reject`
5. Confirmation rechecks party capacity, removes the applicant, adds the member, and emits `MEMBER_JOINED`. Reject removes the applicant without adding a member. Both return `204` on success.
6. Confirming or rejecting an applicant that no longer exists returns `404` with `errors.com.rewyndinc.social.party.applicant_not_found`. Expired applications cannot be confirmed and disappear from pending results. A fresh join may be made after rejection or expiry.

Applications use the party's `invite_ttl` lifetime. Applicants, invites, members, and expiry timestamps are stored together in `party/parties.json` beneath the configured data directory.

### Snapshot compatibility

No migration script is required. Older party snapshots without `applicants` load with an empty applicant list. Malformed member/applicant/invite collections are normalized during restore. Expired applicants and invites are omitted when snapshots are written. Damaged JSON is set aside using the existing `.unreadable-<timestamp>` recovery behavior rather than preventing the party API from starting.

## Season 1 progression cap

Season 1 retains its native level table, whose maximum level is 99. The effective cap is the lower of that native maximum and the configured Battle Pass `maxSeasonLevel`.

For example, with `maxSeasonLevel: 10`, XP cannot advance the profile beyond level 10 and excess XP at that cap is cleared. The default configuration does not invent levels beyond the native table. The internal `nextSeasonXp` and `maxSeasonLevel` helpers share this rule with match progression.

## MCP profile transaction durability

Profiles are stored in `accounts/<accountId>/profiles/*.json`. A multi-profile MCP session commits through `writeJsonFiles`: if replacing a later profile fails, already-replaced files are restored from their original bytes. The route-level tests inject a failure on the second profile write and verify all of the following:

- A `SetCosmeticLockerBanner` update touching `athena` and the shared profile leaves both files unchanged on failure, returns the old state on reread, and succeeds on retry and after a full store restart.
- A malformed late entry in `BulkEquipBattleRoyaleCustomization` does not persist earlier valid entries from the same request.
- A `PurchaseCatalogEntry` Battle Pass purchase does not debit currency or grant ownership when the second write fails. A retry debits exactly 950 V-Bucks once; a repeated purchase is rejected without changing either profile, and ownership plus the remaining balance survive restart.

No profile schema or storage migration is introduced for this transaction coverage.

## Match-result reward recovery

The dedicated-server `POST /fortnite/api/game/v2/battleroyale/recordresults` path is covered with a real Season 12 tournament Solo result. `createTournamentStore.recordResult` now snapshots its pre-request state and restores it if the tournament JSON write fails. This prevents a failed write from leaving a memory-only match that a retry mistakes for a persisted duplicate.

The regression test fails the tournament rename once, retries the same match, and then replays it after recreating every store. Tournament points, Season XP/Battle Pass progress, stats, and the original answer are preserved; the match is recorded exactly once and replaying it does not change the tournament, Athena, shared-profile, or stats files. This is recovery through the existing match ID deduplication flow, not a claim of a single atomic transaction across all backend stores.

Arena Solo results use the same route-level checks with failures injected separately at `arena.json`, `athena.json`, and `stats.json`. Retry and post-restart replay preserve one Hype award, one XP award, one stats match, and the original answer without changing those files or the tournament/shared-profile state.

## Ranked and tournament persistence

- Arena Hype is stored per account in `accounts/<accountId>/arena.json`; match IDs are deduplicated and Hype cannot become negative.
- Arena store listing is not a leaderboard. `arenaBoard` supplies ranked ordering and synthetic rivals where enabled.
- Tournament results and leaderboard state are stored in `tournaments.json`; recording the same match result again does not award duplicate points.
- Existing account/MCP progression, locker, matchmaking, Battle Bus/warmup, and bot behavior remain in the real backend. Compatibility identifiers such as `ReTilted-Public` are unchanged.

## Verification and parity limits

`npm test` runs the Node test suite for capability routes, party lifecycle/restart recovery, Season 1 progression, MCP locker/Battle Pass transaction recovery, real match-result reward recovery, Arena persistence, and tournament replay/restart behavior. These are route-level and in-process persistence tests, not proof of a native-client match.

This milestone does **not** claim a real-device/native-client end-to-end run, a GPU stream, or complete Retrac/FModS feature parity. Launcher/UI work, client-specific behavior, and future-era support require their own integration and verification.
