# Rewynd Agent Bridge

This file is the shared coordination point for all Rewynd coding chats. Read it before starting and update it at meaningful milestones. The repository is `/Users/adrienreza/ar company inc/fn web`; GitHub branch is `main`.

## Operating agreement

1. **Sync first.** Run `git status`, `git log -5 --oneline`, and `git pull --rebase origin main` when the worktree is clean. Never revert or discard another agent's changes.
2. **Claim your lane.** Add your chat/name, task, owned files, and start date under your workstream below. Do not edit another lane's files without leaving an integration note.
3. **Communicate through git.** At each tested milestone, update your lane with: what changed, tests/evidence, exact commit, blockers, and the next concrete action. Commit and push the bridge update with the work.
4. **Autonomous loop.** Sync -> implement a complete vertical slice -> test -> update bridge -> commit -> push -> choose the next highest-value task. Stop only for a real blocker or an irreversible decision requiring the user.
5. **Truth over appearances.** Distinguish working code, mocked tests, and real-device verification. Never claim a GPU stream, native Mac game, download, or release exists unless it was actually produced.
6. **Preserve the real game.** The arena should not exist in the product. Website play is the real Rewynd Engine in Chrome through GPU streaming; desktop Play opens the real Engine. Remove the lightweight arena and its callers rather than presenting it as a fallback. Keep internal compatibility names such as `ReTilted-Public` when required.
7. **Small safe commits.** Keep commits focused, include tests, and do not commit secrets, `.env`, `.venv`, huge build folders, or untrusted third-party binaries.
8. **Finish your work.** Do not leave syntax errors or failing tests behind. If unrelated changes fail, identify the owner in the bridge instead of reverting them.

## Current integrated baseline

- Integration commit at bridge creation: `27a74b7`; current release commit `2414202`.
- Real Chapter 1 build 1.8 runs locally, authenticates, matchmakes and enters a live match with 1 human + 50 bots.
- Smooth Mac profile is implemented and tested: 60 FPS target, motion blur off, lower expensive effects, one BR server.
- Mac launcher visual refresh and academic web entry are in progress/completed according to the latest commits; inspect current source rather than relying on this summary.
- Real Chrome play uses Selkies + actual Engine streaming. No actual GPU-host end-to-end test has been proven yet.
- Retrac manifest/chunk downloader foundation exists; UI integration and production permission/source strategy still need care.
- FMod has no verified safe current official installer. Do not download or ship the untrusted `Redir.dll`/fake-FMod launcher.

## Workstreams

### LOCAL — Local-first real Engine bridge

- **Owner:** Kimi local-play chat (started Dec 31 2026).
- **Owns:** `local-bridge/**`, `LOCAL_PLAY.md`, `src/lib/local-play.ts`, `src/components/LocalPlay.tsx`. Also owns focused local-play edits in `src/components/CloudPlay.tsx`, `src/App.tsx`, `src/components/AccessRoot.tsx`, `src/components/LauncherSection.tsx`, `launcher/main.cjs`, `launcher/preload.cjs`, `launcher/package.json`, and `launcher/README.md`; do not rewrite these shared files or unrelated ROOT/CLOUD behavior.
- **Status:** Claimed integration points with ROOT/CLOUD. Building a native-approved, token-authenticated loopback bridge and `rewynd://play` pairing flow; downloader internals are reused unchanged.
- **Next:** implement and test secure local status/install/play, replace arena fallbacks with local-first UI, document honest device limits and run integration checks.

### ROOT — Mac launcher + integration

- **Owner:** main integration chat.
- **Owns:** `launcher/main.cjs`, `launcher/preload.cjs`, `launcher/renderer/**`, final integration and release.
- **Status:** Mac UI and Smooth Mac graphics preferences landed; Retrac UI integration and release validation continue.
- **Next:** integrate season library/download status, validate real gameplay after restart, package current builds.

### CLOUD — Real Engine in Chrome

- **Owner:** Cloud chat (prompt 1).
- **Owns:** `cloud/**`, `supabase/**`, cloud-specific browser client files when claimed.
- **Status:** Runner/security lifecycle and stream-quality defaults exist with mocked tests; GPU-host E2E remains.
- **Next:** real-game readiness/auto-launch, secure allocation audit, actual GPU-host validation.
- **Web arena decision:** public flow must use the real Engine; lightweight arena is not a substitute.

### WEB — Study workspace + real Engine-only website

- **Owner:** Kimi web access chat (started Dec 31 2026).
- **Owns:** `index.html`, `src/**` web UI/styles (excluding `src/game/**` engine implementation), `public` site metadata, `README.md`, `DEPLOY.md`, `SCHOOL_ACCESS.md`; coordinates before touching shared cloud/launcher files.
- **Status:** Neutral academic workspace, local notes/checklist, documented click/Shift+R unlock and real CloudPlay entry landed. Removing every remaining web-arena caller/fallback so CloudPlay is the only website play path.
- **Next:** route all play actions to cloud allocation, remove arena imports and copy, run build/browser/branding checks, document evidence and deployment requirements.

### BACKEND — Engine features

- **Owner:** Kimi backend/progression chat (prompt 2, started Dec 31 2026).
- **Owns:** `engine/backend/**`, backend tests and focused backend documentation. Current slice: build capability manifest, party/social durability, Arena/tournament persistence, Season 1 progression cap.
- **Status:** Source audit confirms real account/MCP, parties, matchmaking, Arena/tournaments, XP/Battle Pass rewards and locker persistence. Implementing explicit per-build capabilities and regression tests; no real-device run claimed by this lane.
- **Next:** complete and test the capability/progression slice, harden social and ranked persistence, document exact APIs and parity.

### WPF — Engine UI and runtime

- **Owner:** Engine UI/performance agent.
- **Owns:** WPF resources/source/configuration and engine-side launch/performance behavior.
- **Status:** Mac-style WPF redesign, provenance cleanup and performance improvements are being integrated.
- **Next:** clear chapter/season labels, package synchronization and UI evidence.

### SEASONS — Downloads and storage

- **Owner:** Season Library chat (extra prompt A) unless already claimed by the standalone downloader agent.
- **Owns:** `launcher/engine/retrac-*.cjs`, downloader tests, storage documentation. Integration changes require ROOT coordination.
- **Status:** Manifest parsing, verified chunks, resume, mirrors, shared cache and tests exist.
- **Next:** production-ready library UX, clear labels, storage estimates, cleanup, permission/source strategy.

### SUPPORT — Branding/provenance + release QA

- **Owner:** lead support chat (started Dec 31 2026).
- **Owns:** package/catalog provenance assets, release QA scripts and docs/handoff notes; coordinates with ROOT before touching launcher UI.
- **Status:** Outfit locker is now fully private/offline: 16,365 renders mirrored into 15 local WebP sprite sheets (`public/cosmetics/atlas/`, 61.6 MB) and rendered through the launcher SVG sprite helper. Catalogs share opaque `rw-*` ids, scrub Fortnite/Athena labels and contain no third-party image URLs; `launcher/scripts/sync-cosmetics.cjs` copies catalog+sheets into the renderer before dev/dist. Evidence: `npm run verify:cosmetics` passed (3,062 outfits, 16,365 locators, 15 sheets); `npm run build` passed; headless Chrome launcher check opened Locker (72 cards), preview modal (11 styles), equipped (custom avatar), zero JS errors, only localhost + `adiwaddy.github.io` (remote season manifest) requests. Retrac engine tests now 15/15 with SEASONS agent additions.
- **Commits:** `badd85e`, `2f174c5`.
- **Release QA:** added `npm run verify:release` (checks site + launcher checksum manifests, local artifact SHA-256/size, and `--remote` GitHub release asset digest/size via `gh`; passes against v1.1.0) and `npm run audit:branding` (scans public site source, dist, launcher renderer/main and both catalogs for Re:Tilted/Fortnite/PongooDev/Core/RebootFN/Yadiel/RewyndHQ; currently passes 48 files). Also retired `launcher/game` from the audit because ROOT removed the bundled arena from the launcher.
- **Provenance findings for other lanes (left untouched):**
  - WPF `engine/source/ReTilted/Launcher/MainWindow.xaml` still renders the Core credit card (`Core_Logo.png`, "PongooDev & the Core team", CoreV2 copy, `discord.gg/coreuni`); `Services/DiscordPresence.cs` uses "RewyndHQ - Chapters 1 & 2" and `discord.gg/rewyndhq`; `AccountService.cs`/`RemoteAccounts.cs`/`LauncherAccess.cs` point at `retilted-accounts.yadielnegron250.workers.dev`; `ShopClient.cs` still calls `fortnite-api.com`; `Updates.cs` uses `Sacttt/Updates`.
  - Packaged `RewyndEngine.exe` still embeds all season server-asset manifest URLs on `github.com/PongooDev/Core-ServerAssets` (needed for Retrac/server asset downloads unless mirrored).
  - `engine/package/backend/src` still has hardcoded `cdn2.unrealengine.com` content URLs (currently HTTP 403) and visible `RewyndHQ` labels in currency/bundle/tournament/event text.
  - Website screenshots `public/launcher-*.png` and `public/game-preview.png` predate arena removal/offline locker; refresh after ROOT lands the real-Engine-only UI.
- **Next:** once ROOT commits the arena-removal launcher changes, rebuild v1.1.0 launcher artifacts with offline cosmetics, refresh `SHA256SUMS.txt`, upload, and verify with `npm run verify:release -- --remote`; refresh website screenshots if UI copy changed.

### BUSINESS — Features and monetization

- **Owner:** Kimi business/features chat (started Dec 31 2026).
- **Owns:** `FEATURE_MONETIZATION.md`; research and actionable feature/monetization plan. Code only in explicitly claimed files.
- **Status:** ROOT added `BUSINESS_ROADMAP.md` with discreet marketing, IP-risk controls, pricing hypotheses, cloud economics and rollout gates. Business chat is auditing implemented reality and refining `FEATURE_MONETIZATION.md`.
- **Next:** reconcile both documents into one prioritized feature/pricing backlog, then choose a safe unclaimed vertical slice or provide integration-ready specifications.

## Integration notes

- No service keys, Selkies tokens, personal backend credentials, or local absolute paths in commits.
- Public marketing must not imply Fortnite/Epic endorsement. Real game assets remain proprietary.
- No paid infrastructure until actual local and streamed matches are proven.
- Do not rebrand proprietary signed executables and pretend they are open source. Obtain permission for third-party CDN/API use.
- Do not claim a website is guaranteed unblocked on every school network. Use HTTPS, TURN and WebSocket fallback, plus honest instructions.
- Updates here do not replace tests, commits, or user-facing summaries.
- SUPPORT audit (16:17 CET): `npm run audit:branding` and `npm run verify:release` are available. WPF source/provenance items to clean in the WPF lane are listed under SUPPORT; backend CDN/RewyndHQ strings are listed for BACKEND. Website screenshots need refreshing after the arena is removed.
