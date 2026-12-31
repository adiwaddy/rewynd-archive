# Rewynd real-Engine cloud runner

A one-slot Windows/Wine GPU worker for the existing `cloud_nodes` / `cloud_sessions` schema. It launches the **actual `RewyndEngine.exe`**, then publishes a private Selkies URL in `cloud_sessions.stream_url`.

The browser page is Selkies' real client: WebRTC carries desktop H.264 and Opus audio, keyboard/mouse go over its authenticated data channel, and its dual-mode client can fall back to H.264/Opus over WebSockets when WebRTC is unavailable. The site iframe is only the container for that client; it is not being presented as a WebRTC implementation itself.

No Three.js/browser demo, prerecorded frames, VNC page, synthetic audio, or fake readiness is involved.

## Flow

1. `cloud_allocate_session` assigns a queued session to this node.
2. The runner atomically changes `queued -> claimed`, then `claimed -> starting`.
3. It starts the configured Engine executable and waits for a ready file/HTTP check, or for the process-alive delay.
4. It provisions a one-session controller token through Selkies `POST /api/tokens`, changes the row to `live`, and sets `stream_url=https://host/#token=...`.
5. Node heartbeats and live-session TTL updates continue. Browser cancellation, process exit, expiry, or failure revokes the token, stops the Engine process tree, and updates `ended`/`failed`.
6. On restart, stale `claimed`/`starting`/`live` rows are failed so they do not leak capacity.

The Supabase service-role/secret key and Selkies master token **never enter the database or browser**. A browser gets only its random session token in the URL fragment, which is not sent in request lines or Referer headers. The token table is empty between sessions.

## Host requirements

- Windows 10/11 **x64**, a GPU capable of running Rewynd, and a working display.
- A real signed-in, unlocked Windows desktop. Selkies uses Windows.Graphics.Capture, WASAPI, and `SendInput`; it cannot capture an RDP/session-0 service desktop. Keep the user signed in and the host awake.
- Desktop audio output. A machine without one needs a virtual sound device such as VB-CABLE.
- The real Rewynd Engine package kept together (including its data/backend files). Do not point at the web build.
- Python 3.9+ and the migration in `supabase/migrations/0001_rewynd_cloud.sql` already applied.
- A Supabase **service_role/secret** key stored only on this host.

Windows support is currently experimental in Selkies. The setup script pins verified pre-release `5747784` (2026-12-31), which has the Windows capture/audio/input implementation and secure token API; stable 2.3.2 does **not** have Windows support.

## Windows setup

Run PowerShell in the interactive user's desktop (not an SSH/remote service session):

```powershell
cd <repo>\cloud\runner
Set-ExecutionPolicy -Scope Process Bypass
scripts\setup.ps1
```

This creates `.venv`, installs the dependency-free runner, downloads the Windows Selkies executable, and verifies its SHA-256 against the GitHub release asset. To use an MSI/system installation instead, use `-SkipDownload` and set `SELKIES_EXECUTABLE`.

Edit `.env`:

```dotenv
SUPABASE_URL=https://YOUR_PROJECT.supabase.co
SUPABASE_SERVICE_ROLE_KEY=server-only-secret-key
PUBLIC_STREAM_URL=https://stream.example.com
REWYND_WEB_ORIGINS=https://rewynd.example.com
REWYND_ENGINE_PATH=C:\Rewynd\package\RewyndEngine.exe
```

Then:

```powershell
scripts\run.ps1 -Check   # validates configuration without starting processes
scripts\run.ps1
```

The site already accepts the resulting `stream_url`; no frontend or schema change is required. `REWYND_WEB_ORIGINS` must exactly match the website origin. For GitHub Pages, that is `https://adiwaddy.github.io` (no `/rewynd-archive` path). Add comma-separated origins for any production mirror and local development.

### Engine launch and readiness

`REWYND_ENGINE_PATH` starts the executable with no shell. `REWYND_ENGINE_ARGS_JSON` is a JSON string array, not shell text. Alternatively, `REWYND_ENGINE_COMMAND_JSON` replaces the executable and its base arguments. Values can include `{session_id}`, `{era}`, `{mode}`, `{player_name}`, and `{session_dir}`; the same values are also provided as `REWYND_*` process environment variables.

The packaged Engine currently documents running `RewyndEngine.exe`, signing in/downloading a build, and pressing Play. The runner does **not** invent unsupported season flags or claim to automate that UI. On first use, complete Engine sign-in/build setup in the streamed desktop. If the deployed Engine build has auto-play arguments or a readiness signal, configure them explicitly:

```dotenv
REWYND_ENGINE_ARGS_JSON=["--era={era}","--player={player_name}"]
# Prefer one of these when available:
REWYND_ENGINE_READY_FILE=C:\Rewynd\sessions\{session_id}\ready.txt
REWYND_ENGINE_READY_URL=http://127.0.0.1:7777/ready
```

Without an explicit readiness signal, `live` means the real process stayed alive for `REWYND_ENGINE_LIVE_DELAY_SECONDS` (default 2). Startup arguments containing unsupported flags are only examples: remove them if your Engine build does not support them. Logs are under `%LOCALAPPDATA%\RewyndCloudRunner\sessions\<id>\engine.log`; Selkies logs are in the same state directory.

## HTTPS, WebRTC and fallback

Recommended deployment: Caddy on the host (see `Caddyfile.example`) forwarding to `127.0.0.1:8080`. Set `PUBLIC_STREAM_URL` to the HTTPS origin and leave `SELKIES_URL` local. For a direct public listener, use `SELKIES_PUBLIC=true`, `SELKIES_ENABLE_HTTPS=true`, and valid certificate settings instead.

Open/forward:

- TCP 443 to Caddy/Selkies (page, WebSocket and WebRTC signaling).
- UDP 59000 to the host for WebRTC (configured as the shared mux port in `.env.example`).
- Optionally TCP 59000 to the host for ICE-TCP. It is not forwarded by the HTTP reverse proxy.

Set `SELKIES_WEBRTC_PUBLIC_IP` for static 1:1 NAT. For restrictive NAT/school networks, configure a nearby TURN service using the `SELKIES_TURN_*` variables. Self-hosted coTURN and Selkies' documented TURN containers work; public Open Relay is only a test fallback.

Selkies starts in WebRTC with H.264 hardware encoding where the GPU/driver supports it (NVENC or Windows Media Foundation), with software encoding available. The Rewynd defaults target 60 FPS, full-color video, 128 kbps Opus audio and up to 16 Mbps video; congestion control can lower that rate to suit the connection. Set `SELKIES_VIDEO_BITRATE=8000,100-16000` (or another Selkies-supported range) on a constrained school/home link. H.264 also decodes efficiently on a MacBook Air. Its **Streaming Mode** control switches the live client to the WebSocket/H.264 transport if ICE fails; both transports carry real game audio and input. WebSocket uses only the HTTPS TCP path and requires no TURN server.

## Linux + Wine

Use a real GPU/X11 or Wayland session and a Windows build that is known to work under Wine/Proton:

```sh
cd cloud/runner
chmod +x scripts/setup.sh scripts/run.sh
scripts/setup.sh
```

Install Selkies separately as printed by the script, then set:

```dotenv
SELKIES_EXECUTABLE=/opt/selkies/selkies
REWYND_ENGINE_COMMAND_JSON=["wine","/opt/rewynd/package/RewyndEngine.exe"]
```

The same lifecycle and stream security apply. Do not run a Windows game on macOS through the runner.

## Configuration/security notes

- One process handles **one** Engine/desktop/session. Scaling requires isolated Windows VMs (or isolated Linux desktop containers), each with its own display, Selkies server and node identity; two Engine processes cannot share one mouse/desktop safely.
- `SELKIES_MASTER_TOKEN` and `REWYND_NODE_ID` are optional when the runner manages Selkies. A persistent identity is generated in the per-user state directory. Supply both when attaching to an existing server with `SELKIES_MANAGED=false`.
- Remote command execution, clipboard, file transfer, printing, microphone and webcam are disabled by default. Basic auth is disabled because secure per-session tokens are used.
- `PUBLIC_STREAM_URL` must be HTTPS except localhost. Supabase keys must never be prefixed `VITE_` or committed.
- Limit NTFS access to the state directory and `.env` to the interactive user/SYSTEM/Administrators. Never reuse the anon key or share the master token.
- Browser-close calls the existing cancel RPC. Abruptly abandoned sessions are bounded by `REWYND_MAX_SESSION_SECONDS` (default 30 minutes) and normal process monitoring.
- Restarting the runner closes previous live rows and clears all Selkies session tokens. Existing unattached Engine processes are not adopted; run the runner under a supervisor and use the ready file/URL for the strongest recovery semantics.

## Tests

From `cloud/runner` with Python 3.9+ (no installation needed):

```sh
python3 -m unittest discover -s tests -v
```

The suite covers configuration, PostgREST request/claim/lifecycle behavior, per-session token provisioning/revocation, startup/cancel/expiry/failure cleanup, placeholders, and a real child-process readiness/shutdown fixture. Tests use mock HTTP/Selkies objects; they do not claim that Windows Rewynd Engine or GPU capture was launched locally.
