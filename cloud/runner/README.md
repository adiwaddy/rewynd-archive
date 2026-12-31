# Rewynd real-Engine cloud runner

A one-slot Windows GPU worker (with an explicit external-driver option for Wine) for the `cloud_nodes` / `cloud_sessions` control plane. It starts the **real `RewyndEngine.exe`**, automates the stock launcher where configured, and publishes a private Selkies URL only after real-game evidence exists.

The browser loads Selkies' actual client: WebRTC carries desktop H.264 and Opus audio with keyboard/mouse input, and its dual-mode client can use H.264/Opus over WebSockets when WebRTC is unavailable. The iframe is only the container. The real Engine stream never substitutes a Three.js arena, prerecorded footage, VNC substitution, synthetic audio, or launcher-process-only readiness.

## Battleworld browser experience

`?experience=battleworld` is a separately labeled, playable Three.js browser arena with its own weapons, loot, enemies, and boss encounters. It is not a native Engine era and does not allocate a cloud-runner/GPU session. This keeps the 15 real Engine eras and their cloud readiness contract unchanged; cloud play buttons for those eras continue to allocate verified Selkies sessions, while the Battleworld action opens the dedicated browser experience directly.

## Session flow

1. `cloud_allocate_session` authenticates the Supabase user, registers the installation's SHA-256 device hash, reserves daily/Plus time, and atomically assigns a queued session. Migration `0002_cloud_session_security.sql` returns a random owner capability once; only its SHA-256 hash is stored. Migration `0003_cloud_entitlements.sql` makes those reservations durable.
2. The runner changes `queued -> claimed -> starting`. In `wpf-host` mode it saves/restores the Engine settings, resolves the requested era's explicitly configured path to exactly one current WPF `Library` record with a positive changelist, selects its `BuildPath`, and passes that exact root/changelist plus a per-session result file to the Engine's `--host-play` handoff. The background host starts the real client without a second launcher window or UI Automation. Legacy `wpf-ui` mode retains the stock Play-button path.
3. `Start-RewyndSession.ps1` queries `/rewynd/api/capabilities/:build` and requires the requested era plus Battle Royale, matchmaking and bots before Play. For the exact 12.61 and 14.60 full-season packages it also binds The Device/Galactus and their event-only playlists into the plan, verifies the same package identity plus `/admin/api/launcher/events` cards/playlists before Play, and records that binding in readiness. This is event-support evidence, not event playback evidence. It configures one human + 50 bots in the local backend, finds the real client process, and waits for a responsive client window plus the named player's backend-online signal. It also requires `/admin/api/sessions` to show that player alone in exactly one real match with the requested `build` and `playlistName`, with no second online human. It writes a session-id/nonce/build/playlist-bound readiness document. `live` is impossible without that evidence.
4. The runner provisions one controller token through Selkies `POST /api/tokens`, sets `game_ready_at`, `client_seen_at`, and `stream_url=https://host/#token=...`, then changes the row to `live`.
5. The browser presents its owner capability on every poll, heartbeat, and cancellation. Heartbeats keep the browser-liveness timestamp fresh. Browser timeout, cancellation, process exit, TTL expiry, or failure revokes the token and stops the verified launcher/client process tree. The runner also caps TTL by the reservation's seconds.
6. Restart recovery validates persisted process creation identities before killing leftovers, restores the settings backup, closes stale rows, clears Selkies tokens, and only then advertises capacity. A database trigger settles actual live seconds and unused reservations in the same transaction as every `ended`/`failed` transition, including failed starts and restart recovery.

The Supabase service-role/secret key and Selkies master token **never enter the browser, database, Engine, or capture-process command line**. A browser gets a random session capability and Selkies token; anonymous table reads and `cloud_sessions` realtime publication are removed by migration 0002. The token table is empty between sessions.

## Host requirements

- Windows 10/11 **x64** for `wpf-host` (or legacy `wpf-ui`), a GPU capable of running Rewynd, and a working display.
- A real signed-in, unlocked interactive desktop. Selkies uses Windows.Graphics.Capture, WASAPI, and `SendInput`; it cannot capture an RDP/session-0 service desktop. Keep the user signed in and the host awake.
- Desktop audio output. A machine without one needs a virtual sound device such as VB-CABLE.
- The real Rewynd Engine package kept together (including data/backend files). Do not point at the web build.
- An Engine account/build setup that already works manually. Complete sign-in and download/setup before running the node.
- Every advertised era mapped to its own real game build. Unsupported eras fail instead of silently selecting another season.
- Python 3.9+ and Node.js 22+ for the runner and offline build-registry checks, a server-only Supabase service-role/secret key, and migrations `0001_rewynd_cloud.sql`, `0002_cloud_session_security.sql`, then `0003_cloud_entitlements.sql` applied. Enable Supabase anonymous sign-ins (or provide a full account sign-in) so `auth.uid()` is present; an anonymous publishable-key allocation without an authenticated user is intentionally rejected.

Windows support is currently experimental in Selkies. `scripts/setup.ps1` pins verified pre-release `5747784` (2026-12-31), which contains Windows capture/audio/input and the secure token API; stable 2.3.2 does not provide the same Windows implementation.

## Windows setup

Run PowerShell in the interactive user's desktop (not an SSH/remote service session):

```powershell
cd <repo>\cloud\runner
Set-ExecutionPolicy -Scope Process Bypass
scripts\setup.ps1
```

This creates `.venv`, installs the dependency-free runner, downloads the Windows Selkies executable, and verifies its SHA-256 against the GitHub release asset. To use an existing installation, use `-SkipDownload` and set `SELKIES_EXECUTABLE`.

Edit `.env` (created from `.env.example`):

```dotenv
SUPABASE_URL=https://YOUR_PROJECT.supabase.co
SUPABASE_SERVICE_ROLE_KEY=server-only-secret-key
PUBLIC_STREAM_URL=https://stream.example.com
REWYND_WEB_ORIGINS=https://rewynd.example.com
REWYND_ENGINE_PATH=C:\Rewynd\package\RewyndEngine.exe
REWYND_GAME_DRIVER=wpf-host
REWYND_ENGINE_SETTINGS_FILE=C:\Users\YOUR_USER\AppData\Local\RewyndFN\settings.json
REWYND_ERA_BUILD_MAP_JSON={"1":"C:\\Rewynd\\builds\\1.8"}
```

Each mapped build must contain `FortniteGame\Binaries\Win64\FortniteClient-Win64-Shipping.exe` (or the Win32 equivalent) and exactly one matching current WPF `Library` record with the same `Root` and a positive integer `Changelist`. Add only eras that have actually been installed and tested on that host. Node metadata advertises that list so allocation does not choose a node missing the requested era.

Then run:

```powershell
scripts\run.ps1 -Check
scripts\run.ps1
```

`-Check` validates the Engine/Selkies executables, WPF helper, settings JSON, exact mapped build records/changelists, and readiness contract without starting Engine/Selkies processes or printing secrets. It also evaluates the installed backend's real `capabilityManifest(...)` with Node to reject unregistered builds, era mismatches, missing Battle Royale/matchmaking/bot capabilities, and missing exact 12.61/14.60 live-event package identities before advertising an era. This offline registry check starts no server and makes no network connection. It is a preflight, **not** a GPU/match test. `REWYND_WEB_ORIGINS` must exactly match the website origin. For GitHub Pages it is `https://adiwaddy.github.io` (no `/rewynd-archive` path). Add comma-separated production mirror/development origins as needed.

## Real-game launch and readiness

`wpf-host` requires an Engine that implements the `rewynd-host-play/v1` background handoff. The runner supplies `--host-play`, `--host-build=<exact Library Root>`, `--host-changelist=<same positive CL>`, and `--host-result=<session path>`; the result must reach `started` with the same root/changelist and a real client PID. `started` is process evidence only, never match readiness. Legacy `wpf-ui` uses the existing settings file and stock Play button. Both modes use the loopback admin API and restore settings after normal cleanup or verified restart recovery.

Default WPF settings are:

- requested `era`, `mode`, and `player_name` preserved for that session;
- one human + 50 bots;
- host server on, fullscreen client, 60 FPS cap;
- playlists `battle-royale`/`solo` -> `Playlist_DefaultSolo`, `duos` -> `Playlist_DefaultDuo`, `squads` -> `Playlist_DefaultSquad`.

Useful timeouts and paths:

```dotenv
REWYND_ENGINE_READY_TIMEOUT_SECONDS=180
REWYND_ENGINE_STOP_TIMEOUT_SECONDS=10
REWYND_BROWSER_TIMEOUT_SECONDS=75
# wpf-host and wpf-ui supply this default automatically:
REWYND_ENGINE_READY_FILE={session_dir}/game-ready.json
# Optional only when a real helper implements the same evidence contract:
# REWYND_ENGINE_READY_URL=http://127.0.0.1:7777/ready
```

Readiness responses are JSON and must contain `ready: true`, the exact `session_id`, the per-launch `ready_nonce`, exact `player_name`, `era`, `mode`, `playlist`, a live real-client `game_pid`, `backend_online: true`, `match_online: true`, `human_count: 1`, and `bot_count: 50`. When the plan has an exact `build` (always the case for `wpf-host` and `wpf-ui`), the readiness response must echo that changelist too. The WPF helper derives the match/human evidence from `/admin/api/overview` and `/admin/api/sessions`; other drivers must prove the same contract rather than manufacturing constants. HTTP pollers must return the nonce; the runner never fills it in from its own plan. See `%LOCALAPPDATA%\RewyndCloudRunner\sessions\<id>\engine.log`, `game-driver.log`, `game-plan.json`, and `active.json` for diagnostics.

### External/Wine driver

`external` is an integration contract, not a lightweight-game fallback. It starts the configured Engine and then `REWYND_GAME_LAUNCH_COMMAND_JSON`, if supplied. Command entries support `{plan_path}`, `{launcher_pid}`, `{session_id}`, `{session_dir}`, `{era}`, `{mode}`, `{player_name}`, and `{ready_nonce}`. The plan contains the build/match expectations. The external helper must launch the actual game and emit the full evidence document; merely exiting successfully or keeping the launcher alive does nothing.

```dotenv
REWYND_GAME_DRIVER=external
REWYND_ENGINE_COMMAND_JSON=["wine","/opt/rewynd/package/RewyndEngine.exe"]
REWYND_GAME_LAUNCH_COMMAND_JSON=["/opt/rewynd/launch-real-game","--plan={plan_path}"]
REWYND_ENGINE_READY_FILE={session_dir}/game-ready.json
```

On Linux use a real GPU/X11 or Wayland desktop and a Windows build known to work under Wine/Proton. Both stock WPF drivers are Windows-only; do not describe `wpf-host` or `wpf-ui` as working on macOS or Wine.

## HTTPS, WebRTC, TURN, and restrictive networks

Recommended deployment: Caddy on the host (`Caddyfile.example`) forwarding to `127.0.0.1:8080`. Set `PUBLIC_STREAM_URL` to its HTTPS origin and keep `SELKIES_URL` local. A direct public Selkies HTTPS listener is also possible with valid certificate settings.

Open/forward:

- TCP 443 to Caddy/Selkies for the page, WebSocket transport, and WebRTC signaling;
- UDP 59000 to the host for WebRTC's shared mux port;
- optionally TCP 59000 directly to the host for ICE-TCP (not through the HTTP reverse proxy).

Set `SELKIES_WEBRTC_PUBLIC_IP` behind static 1:1 NAT. For UDP-blocking or restrictive NAT networks, configure TURN with the documented `SELKIES_TURN_*` settings. Use a trusted TURN service with TCP/TLS support where required; a relay does not guarantee that every school or corporate firewall will permit the site. WebSocket/H.264 fallback uses the HTTPS TCP path and does not need TURN, but network policy can still block it.

Defaults target 60 FPS, full-color H.264, 128 kbps Opus, adaptive congestion control, and video up to 16 Mbps. Hardware encoding is used where Selkies and the GPU/driver support it (NVENC or Windows Media Foundation); software encoding is available. WebRTC statistics and Selkies connection controls are enabled for diagnosis. `SELKIES_VIDEO_BITRATE=8000,100-16000` is an example constrained-link override, not a guarantee of throughput. No Chrome/GPU measurement has been performed by the mocked test suite.

## Browser and GPU acceptance procedure

No Windows GPU host has been validated by this repository's development checks. `npm run accept:cloud-chrome` builds the actual site and exercises CloudPlay in installed Chrome with explicit local control-plane/Selkies fixtures: selected season/player allocation, authenticated device hash, owner-capability get/heartbeat/cancel, late-allocation cancellation, invalid-stream rejection/cleanup, terminal polling shutdown, iframe loading, fragment-token handling, and cross-origin stats. It is browser integration evidence, not a native match or GPU stream. Run it with `CLOUD_CHROME_HEADED=1` (`$env:CLOUD_CHROME_HEADED='1'` in PowerShell) to add real fullscreen entry/exit assertions; the normal headless run explicitly does not claim fullscreen.

`npm run verify:cloud-production` makes read-only public RPC/auth checks against `.env.production` (or matching environment variables). It reports the 0002/0003 RPC contract, legacy RPC removal, anonymous sign-in, and fresh worker capacity separately, and never creates an auth user, session, or node. A nonzero exit is expected until every prerequisite is ready.

Before calling cloud play production-ready or paying for hosting:

1. Apply all three migrations in order, enable authenticated cloud sign-in, and run `scripts\run.ps1 -Check` on the intended host.
2. Start the runner, then request the mapped era from a separate up-to-date Chrome browser. Confirm the requested name/mode and 50 bots in the actual game.
3. In the local backend, confirm `/admin/api/overview` reports that player online and `/admin/api/sessions` shows the player in the real match. Confirm the readiness file, `game_ready_at`, and browser heartbeats.
4. Play an actual match through Chrome. Verify live game video, audio, keyboard/mouse input, 60 FPS behavior, fullscreen, WebRTC stats, and WebSocket fallback. Record browser console/network results and Selkies stats; a black iframe or backend-only check is not success.
5. Close Chrome abruptly and separately use Cancel. Confirm heartbeat timeout/cancellation ends the session, stream tokens are revoked, the game/server process tree exits, and settings are restored.
6. Restart the runner during a session and confirm verified recovery leaves no game processes or stale live rows. Inspect the quota reservation/receipt: startup failures consume zero seconds, normal close bills only seconds after `game_ready_at`, and unused reservations return to the same account/device/UTC-day ledger.
7. Retry allocation on the same identity and device, exhaust the 45-minute allowance, and verify a retry cannot reset usage. Plus/overage checks require a server-owned entitlement fixture; the browser cannot grant itself paid time.

Until those steps are executed, describe the code and mocked tests as implemented but the GPU stream and streamed match as unverified.

## Configuration/security notes

- One process handles **one** Engine/desktop/session. Scaling requires isolated Windows VMs or isolated desktop containers with separate displays, Selkies servers, and node identities.
- `SELKIES_MASTER_TOKEN` and `REWYND_NODE_ID` are optional for managed Selkies; a persistent identity is generated outside the repository. Supply both when attaching to an existing secure server.
- Remote commands, clipboard, file transfer, printing, microphone, and webcam are disabled by default. Basic auth is disabled in favor of per-session tokens.
- `PUBLIC_STREAM_URL` must be HTTPS except localhost. Supabase keys must never be prefixed `VITE_` or committed.
- Limit NTFS access to the state directory and `.env` to the interactive user/SYSTEM/Administrators. Never reuse the anon key or share the master token.
- Browser abandonment is bounded by heartbeats, `REWYND_MAX_SESSION_SECONDS` (30 minutes by default), process monitoring, and token revocation. Browser heartbeat timestamps are fail-closed after `live`.
- `cloud_allocate_session` capacity selection is serialized with a PostgreSQL advisory transaction lock. Session rows cannot be selected anonymously, and RPCs require the raw owner capability issued at allocation.

## Tests

From `cloud/runner` with Python 3.9+ (no installation needed):

```sh
python3 -m unittest discover -s tests -v
```

The suite covers configuration/preflight, PostgREST lifecycle requests, owner-capability migration contracts, browser heartbeat expiry, launch/readiness validation, per-session token provisioning/revocation, settings preservation, process-tree restart recovery, and real child-process cleanup fixtures. HTTP/Selkies and most orchestration tests are mocks. These tests do **not** execute the Windows WPF helper, enter a native game match, capture a GPU desktop, or establish a Chrome WebRTC/WebSocket stream.
