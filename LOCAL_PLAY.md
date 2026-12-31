# Rewynd Local Play

Rewynd uses a **local-first real-client bridge**. Chrome is the academic/control UI; the real `RewyndEngine.exe` remains a Windows/Unreal client running outside the browser sandbox.

## Why the client is not “WebAssembly in Chrome”

An ordinary web page cannot execute a Windows PE/Unreal client, its WPF launcher, Wine runtime, backend processes and local files as browser JavaScript. WebAssembly and WebGPU can run web-native code, but they do not supply Windows process, DLL, filesystem, registry, graphics-driver or interprocess behavior. Claiming otherwise would be a fake Engine.

The implemented path is:

```text
Chrome LocalPlay UI
  -> rewynd://play (OS protocol, native approval)
  -> Rewynd Electron launcher
  -> authenticated 127.0.0.1 bridge
  -> actual Rewynd Engine
       macOS: Rewynd Engine.app -> Wine + DXMT -> RewyndEngine.exe
       Windows: RewyndEngine.exe directly
```

If the local client is unavailable, **CloudPlay is an explicit fallback**. It runs the same real Engine on a remote GPU and streams it. Chrome never silently replaces it with an arena or another game.

## User flow

1. Install/open Rewynd Launcher. On macOS and Windows, use **Settings** for the one-click Engine installer; no Terminal or administrator password is required. Both paths verify the pinned package and signed files before marking it ready. Apple silicon needs macOS 14.6+ and Rosetta when prompted.
2. Return to Chrome and choose **Connect local Engine**. The browser invokes `rewynd://play`.
3. In the native Rewynd dialog, approve the exact website origin. This is required for every new pairing, not just a browser-generated “yes.”
4. Chrome receives a random session token and CSRF token. It can now show Engine installation/running status and detected local season builds.
5. Choose **Install the real Rewynd Engine**, **Download season + events**, or **Open the real Rewynd Engine** as appropriate. Packaged seasons use one combined client/events install and one progress/pause contract. Play waits for the exact build and its verified package receipt.
6. If this device cannot run the client, choose **Use a real GPU stream instead**.

The website does not invent command-line season flags. An era choice selects a real installed build before launch; missing builds must be installed in the Engine or season library. For 12.61 and 14.60, a client executable alone is not enough: the completion marker, exact build and current Engine event-support fingerprint must agree.

## Development launch

From the repository root:

```sh
npm install
npm --prefix launcher install
npm run dev
```

In another terminal:

```sh
npm --prefix launcher start
```

Open `http://127.0.0.1:5173` and use the local-play control; the website is public by default and Study is optional. The development launcher permits the Vite origins `127.0.0.1:5173`, `localhost:5173`, and preview ports 4173. Packaged builds permit `https://adiwaddy.github.io`; additional exact origins can be supplied as `REWYND_WEB_ORIGINS` (comma-separated).

For an isolated development profile while an existing Rewynd launcher is running:

```sh
npm --prefix launcher start -- --user-data-dir=/path/to/a/new/dev-profile
```

Do not reuse that disposable profile for normal career data.

An optional device smoke uses a development-only approval flag; production builds still require the native dialog:

```sh
REWYND_LOCAL_E2E=1 npm --prefix launcher start -- --user-data-dir=/path/to/a/new/dev-profile
# In another terminal, with the same profile path:
node local-bridge/device-smoke.cjs --profile /path/to/a/new/dev-profile --launch
```

Omit `--launch` to stop after authenticated Engine/season status. The smoke expects an installed Engine and launches the existing 1.8 build only when requested.

## Bridge security

- Listens only on `127.0.0.1:41732`; there is no LAN/public listener.
- `/health` reveals only bridge/protocol metadata. Engine status requires a session.
- A new browser creates a 128-bit session ID and 256-bit pairing proof. The deep link binds them to the browser origin.
- Native launcher approval is mandatory. A random website cannot approve itself through Chrome. Only the isolated `--smoke` fixture and the explicit `REWYND_LOCAL_E2E=1` development flag automate approval; neither exception is enabled in packaged production builds.
- Pairing returns separate 256-bit bearer and CSRF tokens. Credentials are saved in browser storage when available and persist across restarts; the launcher persists the paired session in a user-only `0600` file (`0700` directory on macOS).
- Every request must have an exact allowed `Origin` and `Host: 127.0.0.1:<port>`; arbitrary Host headers/DNS rebinding are rejected.
- State-changing install/library-install/library-cancel/play/revoke calls require the CSRF token. CORS/preflight uses explicit headers and Private Network Access headers.
- API is bounded to health, pair, status, library status, install, library install/cancel, play, and revoke. Bodies are limited to 4096 bytes. Play accepts only `{ "eraId": 0..14 }`; library install accepts exactly `{ "eraId": 12 }` or `{ "eraId": 14 }`, and library cancel accepts an empty object. There is no command, executable path, URL, shell or arbitrary-download endpoint.
- Browser responses contain public status and season names/changelists, not local usernames or filesystem paths. Actions are serialized and rate-limited.
- Loopback HTTP is used because browsers support it without a private CA. It does not carry career data. A restrictive browser/network policy may still block loopback or Private Network Access; the native launcher remains available.

### Local endpoints

| Endpoint | Purpose | Authentication |
| --- | --- | --- |
| `GET /health` | Bridge discovery and `status.v1` / `library.v1` capability advertisement | Exact allowed origin/Host |
| `POST /v1/pair` | Exchange session + proof after native approval | Origin bound, short pairing window |
| `GET /v1/status` | Engine + detected season status | Bearer token |
| `GET /v1/library?eraId=12\|14` | Exact full-season install/progress status without local paths | Bearer token |
| `POST /v1/install` | Start the existing Engine installer/download | Bearer + CSRF |
| `POST /v1/library/install` | Start the selected full season + events package | Bearer + CSRF |
| `POST /v1/library/cancel` | Pause that package and keep verified progress | Bearer + CSRF |
| `POST /v1/play` | Open the real client for an era preference | Bearer + CSRF |
| `POST /v1/revoke` | Revoke the browser session | Bearer + CSRF |

## Offline and local data

- Career, locker, backend state, season builds and Engine settings stay in the real Engine's per-user files. The bridge does not mirror them into the website or Supabase.
- Once Engine setup, sign-in requirements and the required season data are satisfied, local play can operate without the cloud session service. The website itself must already be loaded/cached.
- Season detection reads the Engine's actual settings and checks whether each recorded executable exists. It is not a substitute for the Engine's full integrity verification.
- The shared Retrac downloader is reused rather than reimplemented in Chrome. Its content-addressed chunk/file objects, verified resume, per-content locks and reflink/hardlink/copy materialization prevent duplicate downloads where supported.
- Chapter 2 Season 2 (12.61 / CL-13498980) and Season 4 (14.60 / CL-14786821) use the shared verified downloader and full-season package contract. Their exact clients, live-event/event configuration and LTM support are installed together; no browser arena or separate event download is substituted. All other eras are reference only / not packaged, though an exact already-installed build may still open locally.
- Chrome negotiates features from `/health`. It calls `/v1/library` only when the bridge advertises `library.v1`; released v1.1.0 has no capability field, so absence means the full-season Library handoff stays in Launcher without a 404 probe. Existing status/install/play remains compatible. New bridges advertise `status.v1` and `library.v1`.
- While `library.v1` is available, Chrome polls `/v1/library` every 1.5 seconds only during an active package job and offers authenticated pause/resume. `wholeCompletedBytes`/`wholeTotalBytes` cover the complete client + event package; an unknown total is shown as “total pending,” never as a fabricated percentage. Additional builds are exposed only when their real manifests, storage needs and gameplay capabilities are known.

## Smooth Mac profile

Local launch applies the existing `smooth` profile before opening the app:

- 60 FPS target with VSync;
- motion blur off;
- lighter shadows/post-processing/effects/foliage;
- one Battle Royale server.

This is a target, not a hardware-independent FPS guarantee. The launch also fixed the home-directory input so the profile is written against the actual Engine configuration.

## Device compatibility matrix

| Device | Real local client | Install path | Status/limits |
| --- | --- | --- | --- |
| Apple silicon Mac, macOS 14.6+ | Yes: Wine + DXMT + Rosetta | One-click in launcher | Primary supported Mac path. Bridge code and installed Engine can be exercised on Mac. |
| Intel Mac | Intended, not verified | Guided by launcher | The Engine installer warns that Apple silicon is the expected runtime. No Intel-device claim. |
| Windows 10/11 x64 | Yes: direct executable | One-click signed-file Engine setup; per-user launcher install needs no admin | Archive/setup fixtures are verified; direct launch still must be verified on a Windows device. |
| Windows ARM | Not currently promised | x64 Windows package | No ARM package or emulation verification. |
| Linux | Not currently | None | Cloud fallback only unless a future native helper is integrated; no local success claim. |
| ChromeOS / iOS / iPadOS / Android | No Windows/Unreal client | None | Use the explicit real GPU-stream fallback. No browser-arena substitute. |

## Release and signing limits

The source registers the `rewynd` protocol and packages `local-bridge/` as launcher resources. Public artifacts are unsigned (`identity: null`); source changes still require a fresh build before users receive them. A signed/notarized release is required before calling the deployed helper signed. Never claim code signing merely because protocol metadata exists.

## Tests and evidence

Run:

```sh
node --test local-bridge/test.cjs
node --test local-bridge/test.cjs launcher/engine/graphics.test.cjs launcher/engine/package-integrity.test.cjs launcher/engine/seasons.test.cjs launcher/engine/test-retrac-engine.cjs
npm run build
node --check launcher/main.cjs
./launcher/node_modules/.bin/electron launcher --smoke
git diff --check
```

The automated suite exercises strict deep-link parsing, origin/Host defenses, CORS/PNA preflight (including error responses), native-approval state transitions, token persistence, CSRF, authenticated full-season status/install/pause, path-free progress responses, bounded actions, invalid eras/bodies, revocation and real-file package-receipt fixtures. The isolated Electron smoke runs the actual main-process adapter on a random loopback port and verifies pairing, authenticated path-free status, invalid Play rejection and revocation without launching a game. Downloader fixtures prove shared chunks across manifests and per-content locking; no production download is claimed by those tests.

A production-browser contract test also mocked authenticated Season 4 library responses and verified 50% whole-package progress, bearer + CSRF pause/resume calls, honest unknown totals, accessible progress markup and zero axe violations. This is browser/API evidence, not a claim that a real multi-gigabyte production download completed.

Live-site compatibility tests covered both generations: a released-style v1.1.0 `/health` response without `capabilities` preserved authenticated Play, made zero `/v1/library` requests and showed the Launcher Library handoff; a `library.v1` response retained the full progress/pause/resume flow. The same suite checked all 13 reference-only eras for package truth, verified exact 12.61/14.60 package labels, and passed axe after waiting for the entry animation to settle.

### Real-device smoke — Dec 31 2026

- On an Apple silicon Mac, the real Electron development launcher exposed the loopback bridge, detected Engine 1.1.0 and the installed RewyndHQ 1.8 (`CL-3724489`) build, and accepted authenticated `/v1/play`. The actual Wine/`RewyndEngine.exe` process was observed. This was launch evidence, not a claim that a match was played.
- `local-bridge/device-smoke.cjs` paired through the real Electron process using the explicit development-only approval flag. The production native-dialog branch was also reached, but its button was not clicked by automation.
- The Chromium local-play UI completed origin pairing, showed the installed build/offline status, and retained its bearer + CSRF credentials across a full reload without another pairing. Play for installed era 1 displayed the real-Engine confirmation and kept it after a 20-second status poll. An uninstalled era correctly returned an install-from-library error instead of opening or inventing a build.
- The in-app test browser did not dispatch the external `rewynd://` scheme, so its exact session/proof deep link was forwarded to the running Electron instance externally. A separate up-to-date desktop Chrome OS-protocol test remains useful; no browser JavaScript Engine substitute was used.
- After launch, the real config contained `FrameRateLimit=60.000000`, `bUseVSync=True`, `bMotionBlur=False`, shadow/post-process/effects quality 1, one BR server, and the 1.8 build selected. These are configuration checks, not measured FPS.

Release packaging and GPU-host verification remain recorded separately in `AGENT_BRIDGE.md`. Windows direct launch, Intel Mac behavior, a production signed/notarized helper and a real streamed match are not claimed by this smoke.

## Next integration task

Verify a two-season shared-storage install on macOS and Windows, then complete a real Windows GPU-hosted browser match. Keep WPF/backend behavior unchanged and report physical controller, network and frame-pacing results only after measurement.
