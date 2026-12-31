# Rewynd

**Press play on the past.** Rewynd is a browser battle royale and interactive archive covering fifteen eras — from the very first landing through Chapter 2 Season 4 — plus a native desktop launcher for macOS and Windows.

- Live site: <https://adiwaddy.github.io/rewynd-archive/>
- Downloads: [GitHub Releases v1.1.0](https://github.com/adiwaddy/rewynd-archive/releases/tag/v1.1.0)

## What is in the box

| Piece | Location | Notes |
| --- | --- | --- |
| Marketing site + browser game | `src/` | Vite + React + TypeScript + Three.js |
| Public assets | `public/` | PWA icons, 15 island maps, 15 era outfits, service worker, previews |
| Desktop launcher | `launcher/` | Electron 45, frameless UI, bundles the built arena, macOS + Windows targets |
| Deployment workflow | `.github/workflows/deploy.yml` | Builds and deploys `dist/` to GitHub Pages |
| Release binaries | GitHub Releases | `.dmg`, `.exe`, `.zip` (too large for Pages) |

## Features

**Web access**
- Polished study workspace by default, with working local notes and a study checklist.
- Documented click or **Shift+R** action opens the instructions-based local unlock.
- Unlock continues to real Engine CloudPlay; direct launcher/session links remain supported.
- No claim of authentication, guaranteed school-network access or filter circumvention.

**Browser arena**
- Fifteen hand-tuned eras (ids `0–14`), each with its own palette, sky, loot rhythm, storm speed, bot count and signature perk.
- Third-person drop, 24-player bot lobbies, six storm phases, chests, pickups, three weapon classes with four rarities, harvesting, building and breaking walls.
- Each era uses its season's island map in the hero art, era card and the live in-game minimap.
- Locker of fifteen era outfits, career card with ranks and points, local-only profile.
- **Focus Mode** (`~` / backtick): swaps the arena for an academic study note, pauses on tab blur and reopens the note when you return. `Esc` closes it.
- PWA: service worker caches the app shell and content as it is used; offline availability depends on cached content and browser policy.

**Desktop launcher**
- Home, Eras, Locker, Downloads, News and Settings tabs.
- Bundles the complete arena (≈6 MB) and serves it from `http://127.0.0.1:41731` — works on a plane, no sign-in, no external requests.
- Passes callsign, sound, Focus Mode and equipped outfit into the game so both stay in sync.
- Stores its state and a copy of the latest career card in `rewynd-launcher.json` under the OS app-data folder.
- Native macOS builds (Apple silicon + Intel) and Windows builds (NSIS installer + portable zip).

## Local development

Requirements: Node 20+ (tested on Node 26), npm 10+.

```bash
npm install
npm run dev          # http://127.0.0.1:5173
npm run build        # type-check + production build → dist/
npm run preview      # serve dist/ at http://127.0.0.1:4173
```

### Launcher development

```bash
npm --prefix launcher install
npm --prefix launcher start     # syncs dist/ → launcher/game, then opens Electron
npm --prefix launcher run preview   # captures launcher UI screenshots into public/
cd launcher && npx electron . --smoke   # opens the bundled arena and prints a smoke report
```

`launcher:start` copies `dist/` into `launcher/game`; run `npm run build` first after site changes.

## Building installers

```bash
npm run build
npm run launcher:dist:mac   # launcher/release/Rewynd-1.1.0-{arm64,x64}.dmg
npm run launcher:dist:win   # launcher/release/Rewynd-Setup-1.1.0.exe + Rewynd-1.1.0-win-x64.zip
```

- Builds are unsigned (`identity: null`). macOS Gatekeeper and Windows SmartScreen will warn on first launch until the app is signed/notarized.
- Windows `nsis` packaging on Apple silicon needs Rosetta 2 (`softwareupdate --install-rosetta --agree-to-license`) because electron-builder invokes an x64 `makensis`.
- Rename the Windows zip to `Rewynd-Windows-1.1.0.zip` and installers are attached to a GitHub Release (see `DEPLOY.md`).

## Public downloads

The `LauncherSection` and footer on the site link to release assets:

```
https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-1.1.0-arm64.dmg
https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-1.1.0-x64.dmg
https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-Setup-1.1.0.exe
https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-Windows-1.1.0.zip
https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/SHA256SUMS.txt
```

`public/downloads/SHA256SUMS.txt` is also served from the site.

## Project layout

```
src/
  App.tsx                  unlocked page composition, hotkeys, URL params, career state
  components/AccessRoot.tsx study workspace, local notes/tasks, unlock and lazy loading
  components/              hero, era stage, locker, launcher section, game shell, Focus Mode
  data/eras.ts             the 15 eras and their tuning
  game/engine.ts           Three.js battle royale engine
  game/audio.ts            WebAudio synth score + effects
  lib/profile.ts           local profile + match rewards
  styles.css               site, HUD, Focus Mode and responsive styles
public/
  maps/era-{0..14}.jpg     season island maps
  skins/era-{0..14}.webp   era outfits
  icons/, sw.js, manifest, previews, robots.txt
launcher/
  main.cjs                 Electron main process + local vault server + IPC
  preload.cjs              contextBridge API
  renderer/                launcher UI (HTML/CSS/JS) and bundled era/map/skin data
  scripts/sync-game.cjs    copies dist/ into launcher/game
.github/workflows/deploy.yml
```

## Owner notes

- The public brand is **Rewynd**. Shipped UI uses only Rewynd names, art and wordmarks.
- All fifteen eras, maps, outfits, official key art, mode art and the Rewynd Engine package are part of the Rewynd product line.
- “Unblocked” and “anonymous” cannot be guaranteed: school filters change and networks differ. See `SCHOOL_ACCESS.md` for practical mitigations.

## Season packs (no rebuild)

Seasons are remote data. Publish a new folder under `public/seasons/<slug>/` and list it in `public/seasons/manifest.json`; the website, launcher and browser arena fetch the manifest on next open and append the era automatically. No site build, launcher build or installer rebuild is needed.

```bash
node scripts/add-season.mjs --id 15 --slug neon-tide --name "Neon Tide" \
  --label "C2 · S5" --map path/to/map.jpg --skin path/to/skin.webp
git add public/seasons && git commit -m "season: neon tide" && git push
```

The helper copies the art, writes `era.json`, and updates the manifest. To edit an existing season, change its folder/manifest entry and push. Optional fields (`mapUrl`, `skinUrl`) can point at any hosted CDN/Supabase asset instead of bundled files. For a full engine data pack, drop the matching build data into the engine package and reference it in the season record; new browser/launcher seasons never require repackaging the app.
