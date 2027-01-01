# Rewynd implementation status

This is the shared implementation snapshot for Rewynd partners. It separates verified work from features that still need implementation or independent acceptance.

## Verified

- Native 8.51 / CL-6165369 launched successfully with AVX advertising disabled and reached the lobby and real Solo matches.
- Two real matches were recorded by the native server: 40/51 with 10 season XP, then 25/51 with four kills and 285 additional XP. The saved profile reached 295 season XP and level 5.
- Matchmaking completed ticket, queue, session assignment, join and match loading; the Battle Bus phase completed and the player exited the aircraft.
- All 150 Retrac cosmetics were granted and read back on the supported 8.51 build: 41 outfits, 90 emotes, 8 music tracks, 6 back blings and 5 pickaxes.
- Brilliant Bomber was equipped and its TechLlama assets were confirmed by both the client and native match server. Locker changes, including two Retrac emotes, persisted.
- The 903,420,629-byte Retrac pak and 13,786-entry signature were verified; all 401 files / 50,371,849,178 installed bytes of 8.51 were verified.
- Full Locker verification passed on 12.61 (3,227 items / 579 styles) and 14.60 (3,930 items / 767 styles), with later-build-only items hidden on 12.61.
- The RewyndPlayer profile has the Engine maximum of 999,999 V-Bucks. Existing account/progression data is local runtime state, not a file to commit.
- The Engine zip and launcher installers are preserved in GitHub Releases so collaborators can obtain the compiled distributions without putting large binary outputs in Git history.

## Current code and research

- `engine/source/`: native launcher/Engine source, Retrac support, installation, grants and compatibility work.
- `engine/backend/`: account/profile, matchmaking, gameplay services, game data and tests.
- `engine/package/`: distributable Engine runtime mirror and integrity manifests; compiled executables are Release assets.
- `launcher/`: Electron launcher, native installation/Locker integration, catalog data and assets.
- `src/`, `public/`, `cloud/`, `supabase/`: website, Battleworld work, assets, cloud runner and database work.
- `reports/` and `research_notes/`: Retrac revenue, growth strategy and acceptance evidence.

## Not yet accepted as complete

- Omen requires its original `pakchunk2000` and `pakchunk2001` assets plus independent 3.6 / CL-4019403 native testing. Catalog registration alone is not delivery.
- Stock 14.60 still has a `Corrupt pak PrimaryIndex detected!` issue; verified paks and keys must remain intact.
- Direct visual review of the equipped in-match avatar remains separate from asset-load evidence.
- Production payments, migrations, anonymous sign-in, GPU streaming availability, the original 300-skin asset set, Locker redesign, emote-wheel correction and season isolation require their own implementation and acceptance.
- Real purchases, original cosmetic assets and native/cloud play must not be described as complete based only on UI or catalog entries.

## Local-only material

Installed game builds, Wine prefixes, account profiles, access keys, signing keys, environment secrets and generated dependency folders stay on each developer's machine. This protects credentials and player data. All Rewynd source, tests, manifests, game data, research and distributable artifacts are represented in this repository or its Releases.
