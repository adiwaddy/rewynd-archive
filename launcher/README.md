# Rewynd Launcher

A small frameless Electron app for macOS and Windows that bundles the entire Rewynd arena and serves
it locally, so the game starts instantly and works offline.

## Quick start

```bash
npm install                 # once, in this folder
npm run build               # only needed in the repo root first (creates ../dist)
npm start                   # syncs ../dist → ./game, then opens Electron
```

## What each tab does

| Tab | What it does |
| --- | --- |
| **Home** | Hero banner, featured drop with the selected era's island map and perk, career card (drops, wins, eliminations, points, rank), quick drops. |
| **Eras** | All 15 eras; row click previews, play button or **Drop into …** opens the arena in a game window for that era. |
| **Locker** | All 15 era outfits; picking one equips it as the launcher avatar and passes it to the arena. |
| **Downloads** | Offline vault status, plus buttons that open the public release downloads for macOS (arm64/x64), Windows installer and Windows portable zip. |
| **News** | Release notes and shortcut to drop into Era 15. |
| **Settings** | Callsign, default era, sound, Focus Mode on tab switch, keyboard reference, version/platform info. |

## How it works

- `main.cjs` starts a tiny static HTTP server on `127.0.0.1:41731` (falls back to an ephemeral port
  if 41731 is taken) serving `game/` — a copy of the production site build.
- **Play** opens a separate 1440×900 game window at
  `http://127.0.0.1:<port>/index.html?era=<id>&play=1&callsign=…&sound=…&camo=…&outfit=…`.
  The arena applies those params to its local profile at startup, so launcher and game stay in sync.
- When the game window closes, the main process reads the arena's `rewynd.profile.v2` from
  `localStorage`, saves it as the launcher's cached career card and notifies the launcher UI.
- Launcher state lives in `<userData>/rewynd-launcher.json` (`~/Library/Application Support/Rewynd`
  on macOS, `%APPDATA%\Rewynd` on Windows).
- `F11` toggles fullscreen in the game window; `Alt+F12` toggles devtools.
- Renderer is sandboxed with `contextIsolation: true`; the only bridge is `preload.cjs`.

### Career persistence note

The arena's `localStorage` is keyed by origin (`http://127.0.0.1:<port>`). The launcher tries to
reuse port `41731` every time so career progress in the arena's own storage persists between
launches. If that port is busy for a whole session, that session's arena uses a different port and
starts from the launcher-cached career card instead.

## Preview and smoke tests

```bash
npm run preview     # opens the UI, captures Home/Eras/Locker/Downloads PNGs into ../public, quits
npx electron . --smoke   # clicks Home → Play, waits for the bundled arena, prints a report, quits
```

`--preview` writes `launcher-preview.png`, `launcher-eras.png`, `launcher-locker.png` and
`launcher-downloads.png` (set `REWYND_PREVIEW_DIR` to redirect). `--smoke` also recaptures
`game-preview.png` and exits non-zero unless the arena canvas and HUD are present.

## Building installers

```bash
npm run dist:mac    # arm64 + x64 DMG and ZIP → ./release
npm run dist:win    # NSIS installer + portable ZIP (x64) → ./release
npm run dist        # both
```

- `predist:*` runs `scripts/sync-game.cjs`, which copies `../dist` into `./game`. Build the site
  first (`npm run build` in the repo root).
- macOS builds are unsigned (`identity: null`), so first launch needs **Right-click → Open** (or
  System Settings → Privacy & Security → Open Anyway).
- Windows builds are unsigned; SmartScreen may show “More info → Run anyway.”
- On Apple silicon, the Windows NSIS step needs Rosetta 2 because electron-builder downloads an x64
  `makensis`:
  `softwareupdate --install-rosetta --agree-to-license`.
- `Rewynd-1.0.0-win-x64.zip` is the portable build; copy it as `Rewynd-Windows-1.0.0.zip` for the
  public release name.

## Layout

```
main.cjs               Electron main process, vault server, IPC, preview + smoke modes
preload.cjs            contextBridge API exposed as window.rewynd
renderer/
  index.html           launcher shell + all six tab panels
  styles.css           launcher theme (bundled fonts, dark + lime)
  app.js               state, rendering, navigation, actions
  eras.js / eras.json  15 era definitions generated from src/data/eras.ts
  assets/              maps/, skins/, fonts/, season-hero.jpg
scripts/sync-game.cjs  copies ../dist → ./game
build/icon.svg|png     app icon used for macOS/Windows packaging
game/                  generated copy of the arena (git-ignored)
release/               generated installers (git-ignored)
```
