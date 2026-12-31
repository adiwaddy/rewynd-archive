# Rewynd Launcher

Electron launcher for the **real Rewynd Engine** on macOS and Windows. It installs/opens the actual Windows client and exposes a native-approved local bridge for Chrome. There is no lightweight arena or substitute game.

## Run from source

```sh
npm install                 # repository root
npm --prefix launcher install
npm run build               # repository root: production website in dist/
npm --prefix launcher start
```

For browser integration, also run `npm run dev` in the repository root and open `http://127.0.0.1:5173`. See [`../LOCAL_PLAY.md`](../LOCAL_PLAY.md) for the exact local-first flow, security model, compatibility matrix and test commands.

## What it does

- Home/Eras/Library controls open the real Engine; they do not open a browser game window.
- On macOS, **Install Engine** downloads the pinned Wine/Sikarugir, DXMT and Engine packages, verifies their SHA-256 values, and creates `~/Applications/Rewynd Engine.app`. No Terminal or administrator password is required.
- On Windows, **Install Engine** downloads the immutable SHA-256-pinned Engine archive with verified resume, extracts it with the bundled 7-Zip executable, verifies every signed file, and swaps the package into place without touching adjacent account/build data. An installed `RewyndEngine.exe` then launches directly from its package directory.
- The Smooth Mac profile targets 60 FPS, disables motion blur, lowers expensive effects and uses one Battle Royale server.
- Launcher state and cosmetic catalog stay in per-user storage. Engine career, locker, backend and build data remain in the real Engine.
- The `rewynd://play` protocol starts/focuses the launcher. Native approval binds a Chrome origin to a session token.
- The bridge listens on `127.0.0.1:41732` and exposes only health, pairing, Engine/season status, install, play and revoke. Bearer + CSRF authentication, exact origins/Host, body/action limits and path-free responses are mandatory.

## Local Chrome flow

1. Start the launcher and website.
2. Click **Connect local Engine** in Chrome.
3. Approve the exact origin in the native Rewynd dialog.
4. Chrome shows installed/running status and detected local builds; choose Install or Play.
5. If the device cannot run the real client, explicitly choose the real GPU-stream fallback.

The website era choice is validated against the installed build list and applied before the Engine opens; it never becomes arbitrary executable arguments. Missing builds must be installed first. Before changing `SelectedBuild`, the launcher imports the installed backend's own `capabilityManifest(...)` for the exact changelist and requires the matching era plus Battle Royale, matchmaking and bots. Unregistered builds, module-load failures and unsupported capabilities fail closed without changing settings. In the Engine, **Mods → Match → Time of day** controls the island hour; historical event schedules are separate per-event controls.

## Tests and packaging

```sh
node --test ../local-bridge/test.cjs
npm test
npx electron . --smoke
npm run dist:mac            # arm64 + x64 DMG → ./release
npm run dist:win            # NSIS + portable ZIP → ./release
```

- `--smoke` uses an isolated Engine fixture and a random loopback port. It checks navigation/locker/graphics/season state plus deep-link pairing, authenticated path-free status, invalid Play rejection and session revocation; it never starts the real game or writes the normal career profile.
- `scripts/sync-game.cjs` copies `../dist` into `game/` for legacy bundled assets; it does not make an arena.
- `local-bridge/` is included through `extraResources`, and `protocols` registers `rewynd://play` in packaged builds.
- macOS/Windows artifacts are currently unsigned. Users may need Right-click → Open on macOS or More info → Run anyway under SmartScreen. A signed/notarized release is still required before calling the deployed helper signed.
- Windows packaging pins electron-builder's NSIS 1.2.1 toolset, whose native `makensis` entrypoint avoids the legacy Rosetta `makensis` stall on Apple silicon.

## Layout

```text
main.cjs               Electron lifecycle, real Engine adapter, protocol + local bridge
preload.cjs            Narrow contextBridge API for launcher UI
renderer/              Launcher UI and mirrored offline cosmetic assets
engine/                Installer, graphics profile and shared Retrac downloader
../local-bridge/       Origin-bound sessions, loopback API, deep links and tests
scripts/               Website/cosmetic synchronization
release/               Generated installers (git-ignored)
```
