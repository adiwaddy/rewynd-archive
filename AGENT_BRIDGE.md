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

## Active priority — launcher, Engine and cloud only

- **User directive (Dec 31 2026):** pause general website, marketing and side-feature work. Every available chat is assigned to launcher usability/performance, real Engine input/reliability, or the real cloud-to-Chrome path. Backend changes are allowed only when needed by those vertical slices.
- **ROOT:** one-step installed Season → Play, verified Engine repair/update, and honest huge-download/storage UX. Season-selection fixtures and isolated smoke are passing; published Engine package verification passed 4,486 files and the standalone/package executables now both match signed release hash `87ea011b…`.
- **WPF:** real keyboard/mouse/controller audit plus smooth runtime behavior. Do not claim hardware or FPS results without measurements.
- **CLOUD/WEB QA:** finish real-game startup, secure sessions and browser diagnostics. Cloud remains unavailable until a real Windows GPU host completes a match; mocked runner tests are not cloud availability.

## Workstreams

### LOCAL — Local-first real Engine bridge

- **Owner:** Kimi local-play chat (started Dec 31 2026).
- **Owns:** `local-bridge/**`, `LOCAL_PLAY.md`, `src/lib/local-play.ts`, `src/components/LocalPlay.tsx`. Also owns focused local-play edits in `src/components/CloudPlay.tsx`, `src/App.tsx`, `src/components/AccessRoot.tsx`, `src/components/LauncherSection.tsx`, `src/components/FaqSection.tsx`, `launcher/main.cjs`, `launcher/preload.cjs`, `launcher/package.json`, `launcher/README.md`, and the local-play block in `src/styles.css`; do not rewrite these shared files or unrelated ROOT/CLOUD behavior.
- **Status:** Implemented the native-approved `rewynd://play` + authenticated loopback bridge, local-first Chrome pairing/status/install/play UI, path-free season status, and explicit GPU-stream fallback. The bridge reuses the real Engine adapter and shared downloader; there is no browser-arena substitute. Real-device launch evidence is complete for the installed Mac 1.8 build.
- **Evidence:** `a54eaa9` (LOCAL browser/bridge/docs milestone) — `npm run build`, `node --check launcher/main.cjs`, diff checks and the combined 22-test bridge/graphics/integrity/season/downloader suite pass. The isolated Electron `--smoke` now also covers the actual main-process bridge on a random port: deep-link pairing, authenticated path-free status, invalid Play rejection and revocation all pass without launching a game. Current launcher/downloader tests pass 22/22, cloud runner tests 58/58 and Engine backend tests 22/22. Real Electron device smoke paired an isolated development profile, returned Engine 1.1.0 + RewyndHQ 1.8 (`CL-3724489`) status without local paths, accepted `/v1/play`, and the real Wine Engine process was observed. Chromium pairing survived reload, Play kept its success message across polling, and a missing era failed closed. The live config showed 60 FPS/VSync, motion blur off, lighter effects, one BR server and the 1.8 build selected. Automation used `REWYND_LOCAL_E2E=1`; the production native dialog was reached but not clicked by automation. The in-app browser did not dispatch the custom scheme, so its exact deep link was forwarded externally to Electron. Details and limits are in `LOCAL_PLAY.md`.
- **Next:** ROOT retains the already staged shared launcher/package integration for its commit; then verify a separate desktop Chrome OS-protocol dispatch, production dialog approval, packaged protocol resources, Windows direct launch and a real match. Do not represent launch/configuration evidence as measured gameplay or a GPU-host test.

### ROOT — Mac launcher + integration

- **Owner:** main integration chat.
- **Owns:** `launcher/main.cjs`, `launcher/preload.cjs`, `launcher/renderer/**`, final integration and release.
- **Status:** Mac UI and Smooth Mac graphics preferences landed; Retrac UI integration and release validation continue.
- **Launch reliability slice:** `ed404f4` and `57b81c9` add an OS spawn/error acknowledgement adapter, real success/failure process fixtures, and duplicate-launch coordination. Desktop/local Play waits for the actual spawn result, identical in-flight requests share one start, and conflicting season launches fail closed. All 7 focused launch tests, 29 launcher tests, 20 downloader fixtures, 6 local-bridge tests, and the isolated Electron smoke pass; 58/58 cloud runner tests also pass. This proves process creation behavior only—not a responsive Engine window, native match, or Windows device run.
- **Next:** integrate season library/download status, validate real gameplay after restart, package current builds.

### CLOUD — Real Engine in Chrome

- **Owner:** Cloud chat (prompt 1), refreshed Dec 31 2026 after coordination read.
- **Owns:** `cloud/**`, `supabase/**`, `src/lib/cloud.ts`, and focused cloud-stream edits in `src/components/CloudPlay.tsx`; coordinate before broader `src/**` changes.
- **Status:** Implemented the stock-WPF/local-backend launch driver, explicit era→build/name/mode settings, nonce-bound real-client readiness, verified process-tree recovery, browser heartbeat expiry, owner-capability RPC hardening, atomic capacity allocation, and a real host preflight. `live` no longer has a launcher-process-alive fallback. Readiness now also requires `/admin/api/sessions` to show the named player alone in exactly one real match and `/admin/api/overview` to show no second online human. Chrome has origin/source-checked Selkies telemetry, transport/RTT/role/codec/pipeline diagnostics, WebRTC fallback advice, reload-safe listeners, honest cross-origin fallback text, and browser fullscreen. These diagnostics use the pinned Selkies message and same-origin diagnostics APIs and never fabricate a telemetry sample. **Cloud is not available yet:** production still needs migration 0002 and an actual GPU worker.
- **Evidence:** `a708190` (`Harden real Engine cloud session lifecycle`), `5a2d745` (`Add Chrome stream diagnostics and fullscreen`), `a59b242` (`Complete Selkies transport diagnostics`), `6f2c593` (`Require one-human match evidence for cloud readiness`), `0ab6eef` (`Close stale cloud sessions after transition races`) — `npm run build` passes; the current 58-test runner suite passes, including readiness contracts, migration contracts, real child-process cleanup, and the new claimed→starting / starting→live conflict tests. Failed state transitions now close the active row so stale capacity is not held until expiry. Launcher tests (22 plus 18 downloader fixtures), 22 backend tests, and 6 local-bridge tests also pass. The known branding audit still reports six ROOT runtime-filename findings documented below. The WPF match-evidence addition is a static/mocked contract, not a Windows UI Automation or native-match run. Migration tests are static contracts, not a Supabase execution. No Windows UI Automation run, native match, GPU capture, Chrome WebRTC/WebSocket connection, or telemetry sample has been performed or claimed.
- **Production blockers measured Dec 31 2026 16:41:58 UTC:** authenticated-with-publishable-key `cloud_status` returned HTTP 200 with `online: 0`, `freeSlots: 0`, `activeSessions: 0`, `nodes: []`. The only `cloud_nodes` row is stale `test-node` (`last_seen_at` 11:15:12 UTC, placeholder endpoint `https://example.com/stream`). The production schema still exposes legacy `cloud_session_get(p_id)` (HTTP 200), while required `cloud_session_get(p_id, p_access_token)` returns HTTP 404/PGRST202. Therefore migration 0002 is not active in the PostgREST schema cache. This is independent of the missing GPU host.
- **Next:** apply migration 0002 and validate the new RPC, then execute `scripts\run.ps1 -Check` on a Windows GPU host. Prove a real streamed match, Selkies/WebRTC diagnostics, WebSocket fallback, fullscreen, cancel/timeout cleanup, and restart recovery on that host before calling cloud available.
- **Web arena decision:** public flow must use the real Engine; lightweight arena is not a substitute. WEB owns arena-removal callers; CLOUD will not reintroduce it.

#### Required production migration and GPU-host runbook

1. **Activate session security first.** In Supabase project `iuytztzcjvechrnfmjox`, execute `supabase/migrations/0002_cloud_session_security.sql` in the SQL editor. The legacy ID-only RPC proves 0001 is already present, so do **not** rerun 0001 afterward. For a fresh database, apply 0001 then 0002. The migration fails existing active rows closed, removes anonymous session-row/realtime access, creates hashed owner capabilities and heartbeat RPCs, and reloads PostgREST. Verify two-argument `cloud_session_get` accepts `(p_id, p_access_token)` and the old one-argument form no longer exists. Never use the service-role/secret key from browser code.
2. **Prepare the actual host.** Use Windows 10/11 x64, a GPU/display/audio device, and an unlocked interactive desktop (not RDP/session 0/Task Scheduler/SSH). Keep the complete real Engine package together. Sign in, download a build, and enter a local match manually first. Every advertised era must map to an installed, manually tested real client under `FortniteGame\Binaries\Win64` (or Win32); unsupported eras fail closed.
3. **Install the runner.** From `cloud\runner` in interactive PowerShell: `Set-ExecutionPolicy -Scope Process Bypass`, then `scripts\setup.ps1`. This creates `.venv`, installs the runner, and SHA-256-verifies the pinned Windows Selkies executable.
4. **Create `cloud\runner\.env`** (it is gitignored; replace only bracketed secrets/paths):

   ```dotenv
   SUPABASE_URL=https://iuytztzcjvechrnfmjox.supabase.co
   SUPABASE_SERVICE_ROLE_KEY=[Dashboard service_role/secret key]
   PUBLIC_STREAM_URL=https://[stream DNS name]
   REWYND_WEB_ORIGINS=https://adiwaddy.github.io
   REWYND_ENGINE_PATH=C:\Rewynd\package\RewyndEngine.exe
   REWYND_GAME_DRIVER=wpf-ui
   REWYND_ENGINE_SETTINGS_FILE=C:\Users\[WINDOWS_USER]\AppData\Local\RewyndFN\settings.json
   REWYND_ERA_BUILD_MAP_JSON={"1":"C:\\Rewynd\\builds\\1.8"}
   REWYND_ENGINE_BACKEND_URL=http://127.0.0.1:8640
   REWYND_ENGINE_READY_FILE={session_dir}/game-ready.json
   REWYND_ENGINE_READY_TIMEOUT_SECONDS=180
   REWYND_BROWSER_TIMEOUT_SECONDS=75
   REWYND_MAX_SESSION_SECONDS=1800
   SELKIES_WEBRTC_UDP_MUX_PORT=59000
   SELKIES_WEBRTC_TCP_MUX_PORT=59000
   ```

   Adjust the era map/path to the actual installed build; do not advertise era 1 unless that exact client works. Use a server-only service-role/secret key, not the publishable key. Keep `SELKIES_MANAGED=true` and its local URL defaults so the runner generates the node identity/master token outside the repository.
5. **Preflight/start.** Run `scripts\run.ps1 -Check`, fix every reported host/configuration error, then `scripts\run.ps1`. Preflight is not gameplay proof. `cloud_status` must show a fresh node and one free slot; otherwise the browser will still return `no_nodes`.
6. **Network.** Put Caddy/HTTPS in front of loopback Selkies (`cloud/runner/Caddyfile.example`), open TCP 443 and UDP 59000; optionally open TCP 59000 directly for ICE-TCP. Set `SELKIES_WEBRTC_PUBLIC_IP` behind static 1:1 NAT and `SELKIES_TURN_*` for restrictive networks. WebSocket/H.264 fallback uses the HTTPS path.
7. **Acceptance, not mocked success.** From separate up-to-date Chrome, allocate each mapped era. Confirm requested era/mode/name, one human + 50 bots, a responsive real game window, backend-online player, exactly one named player alone in `/admin/api/sessions`, nonce-bound `game-ready.json`, `game_ready_at`, and browser heartbeats. Play a match with real video/audio/keyboard/mouse; inspect WebRTC stats and test WebSocket fallback. Exercise the browser Fullscreen button and verify the origin/source-checked connection details show a real telemetry sample when available. Test Cancel and abrupt browser close: within the 75-second heartbeat bound, the session must close, Selkies tokens must be revoked, launcher/client trees must exit, and settings must restore. Restart the runner mid-session and verify identity-checked recovery before capacity returns. Collect browser console/network, Selkies stats, and `%LOCALAPPDATA%\RewyndCloudRunner\sessions\<id>\` logs. Only after this host E2E may cloud be called available.

### WEB — Study workspace + real Engine-only website

- **Owner:** Kimi web access chat (started Dec 31 2026).
- **Owns:** `index.html`, `src/**` web UI/styles (excluding `src/game/**` engine implementation), `public` site metadata, `README.md`, `DEPLOY.md`, `SCHOOL_ACCESS.md`; coordinates before touching shared cloud/launcher files.
- **Status:** Web arena removal is complete. This lane is now limited to CloudPlay browser-integration QA; no general website side features. The current zero-runner failure path opens CloudPlay, stops before allocation and offers retry/close. No CloudPlay/LocalPlay UI change was needed for this condition.
- **Evidence:** Arena-removal build/branding/browser checks passed for `d50f85f`. Cloud QA at 2026-12-31 16:58 UTC confirmed the deployed bundle has the configured public Supabase URL/publishable key and no embedded service-role/JWT secret. Production `cloud_status` returned HTTP 200 with `online: 0`, `freeSlots: 0`, `activeSessions: 0`, `nodes: []`; Chrome made only status calls before showing unavailable. The legacy `cloud_session_get(p_id)` returned HTTP 200 while the required `(p_id, p_access_token)` form returned HTTP 404/PGRST202, confirming migration 0002 is still inactive. Isolated `HEAD` build and `npm run audit:branding` passed; the full working-tree build is separately blocked by an untracked `src/game/BattleworldGame.ts:1247` syntax error outside this slice.
- **Commit:** `d50f85f` — cloud-only staged tree; LOCAL's uncommitted local-bridge integration was deliberately left in the working tree and excluded.
- **Next:** CLOUD must activate migration 0002 and provide a fresh GPU worker before browser allocation can succeed; then run the real Chrome/host acceptance checks. Preserve LOCAL/CLOUD/ROOT work. The owner of the untracked `src/game` work must fix its syntax error and must not reintroduce the removed web arena.

### BACKEND — Engine features

- **Owner:** Kimi backend/progression chat (prompt 2, started Dec 31 2026).
- **Owns:** `engine/backend/**`, backend tests and focused backend documentation. Current slices: build capability manifest, party/social durability, MCP locker/Battle Pass transaction recovery, real match-result reward recovery, Arena/tournament persistence, Season 1 progression cap.
- **Status:** Landed capability/party/progression, MCP transaction, and match-result recovery milestones. Capability APIs report opt-in build truth; party confirmation is durable and captain-only; Season 1 honors its native cap; locker/Battle Pass multi-profile failures roll back and purchases debit once. The real `recordresults` regression found and fixed a tournament-store bug: failed JSON writes previously left a memory-only match that a retry treated as a persisted duplicate. `recordResult` now restores pre-request state on write failure, so retry records tournament points, XP/Battle Pass progress, stats, and the original answer exactly once before and after restart. Arena Solo failure injection at `arena.json`, `athena.json`, and `stats.json` also recovers exactly once through retry and restart without duplicate Hype, XP, or stats.
- **Evidence:** `npm test` passes 22/22; syntax checks pass for changed backend modules/tests. Coverage includes capability HTTP routes, party authorization/replay/expiry/restart/recovery, Season 1 caps, MCP route failure injection, real Season 12 `recordresults` tournament-write failure/retry/replay/restart, all three Arena cross-store failure points, Arena Hype replay/restart, and tournament replay/restart. Exact routes, snapshot compatibility, transaction behavior, and parity limits are in `engine/backend/README.md`. No native-client, real-device, or live-match run was performed or claimed.
- **Commits:** `954c1af` (capability/party/progression), `6147e69` (MCP transaction recovery), `07e7a26` (match-result write recovery), `ea601bc` (Arena recovery verification).
- **Next:** audit matchmaking ticket/session expiry, malformed requests, and restart behavior, then verify party/progression on a native client. Keep future-era capabilities gated until their vertical slices exist.

### WPF — Engine UI and runtime

- **Owner:** Kimi WPF/UI agent (started Dec 31 2026).
- **Owns:** `engine/source/**` WPF resources/source/configuration, engine-side launch/performance behavior, and focused Engine repair/update integration in `launcher/main.cjs`, `launcher/preload.cjs`, and `launcher/renderer/**` after the coordination note below.
- **Status:** Implemented focused Engine version/integrity/repair IPC and UI, public update metadata, both shipped/legacy install markers, both executable hashes, 1.1.0 file metadata, and Play/Server navigation labels while preserving Harbor. Installer repair is non-destructive, cache-resumable, cancellable, and downgrade-safe. Package, installed Engine and extracted rebuilt ZIP each verify all 4,486 signed files (2,064,768,420 bytes). A real corruption fixture was detected and restored; 2,185 settings/career files remained byte-identical. `npm --prefix launcher test` passes 22 tests plus 18 Retrac fixtures, Electron `--smoke` passes, and `npm run build` / local `verify:release` pass. Final Electron artifacts are rebuilding. `c654420` adds the missing six-size Rewynd ICO and source-aware WPF resource checks; source-only checks skip explicitly when the local release-build source tree is absent.
- **Next:** finish native WPF screen evidence and packaged-artifact/remote-release verification, then commit only the focused launcher/WPF/test/coordination changes. Existing ROOT/LOCAL/CLOUD/SEASONS work must remain untouched. Wine UI Automation is not reliable on this Mac, so native window captures are used and no native FPS or gameplay result is claimed.

### SEASONS — Downloads and storage

- **Owner:** Season Library chat (extra prompt A) unless already claimed by the standalone downloader agent.
- **Owns:** `launcher/engine/retrac-*.cjs`, downloader tests, storage documentation. Integration changes require ROOT coordination.
- **Status:** Manifest parsing, verified chunks, resume, mirrors, shared cache and tests exist.
- **Next:** production-ready library UX, clear labels, storage estimates, cleanup, permission/source strategy.

### SUPPORT — Branding/provenance + release QA

- **Owner:** lead support chat (started Dec 31 2026).
- **Owns:** package/catalog provenance assets, release QA scripts and docs/handoff notes; coordinates with ROOT before touching launcher UI.
- **Status:** Outfit locker is now fully private/offline: 16,365 renders mirrored into 15 local WebP sprite sheets (`public/cosmetics/atlas/`, 61.6 MB) and rendered through the launcher SVG sprite helper. Catalogs share opaque `rw-*` ids, scrub Fortnite/Athena labels and contain no third-party image URLs; `launcher/scripts/sync-cosmetics.cjs` copies catalog+sheets into the renderer before dev/dist. Evidence: `npm run verify:cosmetics` passed (3,062 outfits, 16,365 locators, 15 sheets); `npm run build` passed; headless Chrome launcher check opened Locker (72 cards), preview modal (11 styles), equipped (custom avatar), zero JS errors, only localhost + `adiwaddy.github.io` (remote season manifest) requests. Retrac engine tests now 15/15 with SEASONS agent additions.
- **Commits:** `badd85e`, `2f174c5`, `6b866ba`, `7582682`, `e83a0de`, `edef760`.
- **Release QA:** added `npm run verify:release` (checks site + launcher checksum manifests, local artifact SHA-256/size, and `--remote` GitHub release asset digest/size via `gh`) and `npm run audit:branding` (scans public site source, dist, launcher renderer/main and both catalogs for Re:Tilted/Fortnite/PongooDev/Core/RebootFN/Yadiel/RewyndHQ; runtime-only Engine launch args/AppData paths are allowed in main.cjs; currently passes 42 text files + 2 catalogs). Added `npm run preview:launcher` (`scripts/capture-launcher-previews.mjs`) which captures all five `public/launcher-*.png` screenshots with headless Chrome, no visible window, including the real-Engine season-library state. Refreshed screenshots and committed them.
- **v1.1.0 release refreshed (16:51 CET):** rebuilt Electron launcher after arena removal + offline cosmetics atlas + LOCAL local-bridge integration, verified packaged `app.asar` matches working `main.cjs`/`preload.cjs`/`renderer/*`, local-bridge resources included in mac+win packages, `launcher/game` absent. Uploaded and remotely verified:
  - `Rewynd-1.1.0-arm64.dmg` 181,462,968 bytes `845e1241183c6cd6b6c60f17fcab6e1fbb495e6f6438c8cc529e79a96c7482e1`
  - `Rewynd-1.1.0-x64.dmg` 184,771,712 bytes `e29a2e943a3b1306222833c6e4ece4439fc22b8b52d4a46d15050da34005afa2`
  - `Rewynd-Setup-1.1.0.exe` 191,578,950 bytes `db00fa09b92b1710c8e0e6d657e10710bde1752b928287a02116306da30fe6e0`
  - `Rewynd-Windows-1.1.0.zip` 223,235,009 bytes `b77ae2d4870abb605efc4253262a383eefa19bcb5843398cc75d1626d7a543ab`
  - `Rewynd-Engine-1.1.0.zip` refreshed 17:16 CET: 337,754,474 bytes `6bc0ca0609a67f9571e0eda863969b72fceb00c2be9c0119540216c0a9a1a55c` (WPF exe `87ea011b…`, visible About/creator/Core credits and Discord presence rebranded to RewyndFN/website, backend capability files synced, integrity manifest 4,485 entries re-signed); setup script `PACKAGE_SHA` updated and uploaded; `verify:release -- --remote` now also checks script pin + remote install-mac.sh and passes.
  - `SHA256SUMS.txt` updated locally/site/release; `npm run verify:release -- --remote` passes 5/5.
- **Backend package sync (17:06 CET):** copied `engine/backend/src` capabilities/party/athena/status files into both `engine/package/backend/src` and the installed Wine Engine dir; added `backend/src/builds/capabilities.js` to both signed integrity manifests and re-signed. Windows/mac launcher Electron artifacts above were built before WPF's later 17:04+ launcher edits; rebuild once WPF commits.
- **WPF provenance cleanup (17:16 CET):** patched `MainWindow.xaml` (creator card SACT → REWYND/wordmark, Core credit card → Rewynd team/website), `MainWindow.xaml.cs` (website links), `Services/DiscordPresence.cs` (RewyndFN + website) and equal-length strings in `references/ReTilted.Hosting.dll` (`Join RewyndHQ`→`Join RewyndFN`, `discord.gg/rewyndhq`→website); rebuilt exe is `87ea011b…` and shipped in the refreshed Engine ZIP. Remaining packaged string provenance: `github.com/PongooDev/Core-ServerAssets` manifest URLs and `fortnite-api.com` fallback icon strings (functional/third-party asset hosts).
- **Provenance findings for other lanes (left untouched):**
  - WPF source/provenance cleanup is claimed by the WPF lane; `engine/package/RewyndEngine.exe` still embeds `github.com/PongooDev/Core-ServerAssets` manifest URLs unless mirrored.
  - `engine/package/backend/src` still has 403 `cdn2.unrealengine.com` content URLs and visible `RewyndHQ` labels; BACKEND lane owns.
  - `public/game-preview.png` was deleted by WEB with the arena removal; launcher screenshots are now current (server-library state shown).
- **Next:** push site/release commits and confirm Pages deploy; if WPF later updates launcher renderer/main or engine package, rebuild Electron assets and re-sign/re-upload the engine ZIP, then refresh checksums + screenshots again.

### BUSINESS — Features and monetization

- **Owner:** Kimi business/features chat (started Dec 31 2026).
- **Owns:** `FEATURE_MONETIZATION.md`, focused reconciliation in `BUSINESS_ROADMAP.md`, and the additive cloud entitlement reference files `cloud/runner/ENTITLEMENTS.md`, `cloud/runner/rewynd_runner/entitlements.py`, `cloud/runner/tests/test_entitlements.py`; integration notes below define CLOUD/ROOT boundaries.
- **Status:** Completed the monetization roadmap and an isolated cloud entitlement reference for 45 live minutes/account/device/UTC day, 6 additional Plus hours, optional capped overage, one active account session, and failed-start reservation restoration. This is not wired to the runner/browser/Supabase and is not cloud availability. Custom-locker work remains at the static-original-avatar specification stage during the active Engine/launcher/cloud priority.
- **Evidence:** `python3 -m unittest discover -s tests -v` passes 58/58, including 13 new entitlement tests for quota order, UTC reset/offset, idempotency, concurrency, live metering, overage caps, and failed starts. `npm run build` passes; launcher/Engine checks pass 11 integrity/season + 18 Retrac + 6 local-bridge tests. Backend previously passed 17/17. Daily arithmetic remains $29.93/$37.22 per device-month at 30 daily sessions and $37.69/$46.92 when stacked with 6 Plus hours (8/16 Mbps). No real GPU-host E2E, durable SQL entitlements, custom-skin implementation, payment, or legal clearance is claimed.
- **Commits:** `a98fe7f`, `797f5bf`, `55db96a`, `f82e23e` (cloud entitlement reference/tests).
- **Next:** CLOUD should port these transaction semantics into authenticated Supabase allocation while completing the real host path. Continue Engine/launcher reliability rather than checkout UI. Paid launch remains blocked on a real streamed match, durable metering/entitlements, measured blended margins, model/asset provenance, consent/moderation, and legal review.

## Integration notes

- Launch reliability coordination (Dec 31 2026): BUSINESS completed `launcher/engine/launch-process.cjs` and tests plus focused `openGame`/`launchEngine` integration in `launcher/main.cjs` (`ed404f4`, `57b81c9`). This covers spawn-event acknowledgement, asynchronous start failures and duplicate Play requests for desktop/local Chrome. Preserve all ROOT/WPF/LOCAL changes; WPF source and cloud runner files were not changed in this slice.
- LOCAL verification handoff (Dec 31 2026): `npm run audit:branding` currently reports six provenance findings in ROOT's staged installer/main compatibility lines (`Re:Tilted` runtime filenames and the `RewyndHQ` suffix). These are outside LOCAL's browser/bridge commit; preserve ROOT's work and resolve the audit/allowlist with ROOT rather than reverting runtime compatibility.
- CLOUD entitlement reference (Dec 31 2026): BUSINESS added only `cloud/runner/ENTITLEMENTS.md`, `rewynd_runner/entitlements.py`, and `tests/test_entitlements.py`; existing runner/browser/schema files were not changed. CLOUD owns the authenticated Supabase transaction and must not treat the in-memory reference as deployed billing enforcement.
- BUSINESS reconciliation (Dec 31 2026): BUSINESS made focused pricing/monetization/rollout edits in ROOT's `BUSINESS_ROADMAP.md`, replacing obsolete Starter/12-hour/trial experiments with the current offer. Existing Omen/Retrac custom packs remain third-party/curated foundations, not products to sell or proof of 1.8 compatibility; BACKEND/WPF own any custom-avatar implementation.
- Engine icon handoff (`c654420`): the six-size Rewynd ICO is a source-build input, not a claim that the installed/signed executable changed. WPF/ROOT must include it in the next Engine rebuild, then re-verify the signed file list and refresh executable/package checksums; the current installed binary and package were left untouched.
- WPF integration (Dec 31 2026): WPF claims focused Engine version/integrity/repair IPC and status presentation in `launcher/main.cjs`, `launcher/preload.cjs`, and `launcher/renderer/**`; preserve ROOT graphics/local-play behavior and LOCAL bridge contracts. Retrac manifest/chunk internals remain with SEASONS and will not be changed without a new coordination note. Package executable/ZIP/checksum synchronization is claimed with SUPPORT/ROOT for this release milestone.
- CLOUD integration: WPF source inspection shows no supported cloud auto-play/era flags. The cloud bridge configures only explicit era→build paths, invokes the existing Play UI, and requires real game-client/backend-online evidence before `live`; WPF files remain untouched. Migration 0002 keeps the RPC names but `cloud_session_get`, `cloud_session_heartbeat`, `cloud_end_session`, and `cloud_cancel_session` now require `(p_id, p_access_token)` using the capability returned by `cloud_allocate_session`. Anonymous `cloud_sessions` row reads and realtime publication are revoked so stream tokens cannot be enumerated. LOCAL's focused `CloudPlay.tsx` edits remain uncommitted and must preserve this cloud capability/heartbeat contract.
- No service keys, Selkies tokens, personal backend credentials, or local absolute paths in commits.
- Public marketing must not imply Fortnite/Epic endorsement. Real game assets remain proprietary.
- No paid infrastructure until actual local and streamed matches are proven.
- Do not rebrand proprietary signed executables and pretend they are open source. Obtain permission for third-party CDN/API use.
- Do not claim a website is guaranteed unblocked on every school network. Use HTTPS, TURN and WebSocket fallback, plus honest instructions.
- Updates here do not replace tests, commits, or user-facing summaries.
- SUPPORT handoff (16:52 CET): v1.1.0 launcher artifacts uploaded and remote-verified (`verify:release -- --remote` passes); screenshots refreshed headlessly via `npm run preview:launcher`. Note for WPF/ROOT: further edits to `launcher/main.cjs`, `preload.cjs`, `renderer/*`, or `engine/package/**` require another dist rebuild/checksum refresh; SUPPORT can rerun this on request.
- WPF/launcher release milestone (18:10 CET): rebuilt Engine ZIP is 337,510,400 bytes, SHA-256 `4ed7504ed1f3a88843ccd4f2aa67430a641931764205cbb12c043c3dd8034aed`; WPF exe is `78cd2238b3c9af647fae9b51b8cb0d438886478e11f68442d827f32c7367d592`. `PACKAGE_SHA`, exact UI estimates and both checksum manifests are synchronized locally; upload/remote verification remains after Electron dist completes. Real Engine window evidence is under the opencode temp `rewynd-wpf-evidence` directory.
- Cloud coordination note (WPF lane, user-requested cross-lane check): corrected the untracked BUSINESS entitlement retry test to assert that the retry is the one active session, then finalize it before asserting cleanup; initialized the receipt map used by `EntitlementStore.finish`. The suite at that checkpoint passed 52/52. This changes only the in-memory reference/test oracle, not runner/browser/Supabase integration, and makes no cloud availability claim.
