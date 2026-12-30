# Rewynd

**Press play on the past.** Rewynd is a browser battle royale and interactive archive covering fifteen eras — from the very first landing through Chapter 2 Season 4 — plus a native desktop launcher for macOS and Windows.

- Live site: <https://adiwaddy.github.io/rewynd-archive/>
- Downloads: [GitHub Releases v1.0.0](https://github.com/adiwaddy/rewynd-archive/releases/tag/v1.0.0)

## What is in the box

| Piece | Location | Notes |
| --- | --- | --- |
| Marketing site + browser game | `src/` | Vite + React + TypeScript + Three.js |
| Public assets | `public/` | PWA icons, 15 island maps, 15 era outfits, service worker, previews |
| Desktop launcher | `launcher/` | Electron 45, frameless UI, bundles the built arena, macOS + Windows targets |
| Deployment workflow | `.github/workflows/deploy.yml` | Builds and deploys `dist/` to GitHub Pages |
| Release binaries | GitHub Releases | `.dmg`, `.exe`, `.zip` (too large for Pages) |

## Features

**Browser arena**
- Fifteen hand-tuned eras (ids `0–14`), each with its own palette, sky, loot rhythm, storm speed, bot count and signature perk.
- Third-person drop, 24-player bot lobbies, six storm phases, chests, pickups, three weapon classes with four rarities, harvesting, building and breaking walls.
- Each era uses its season's island map in the hero art, era card and the live in-game minimap.
- Locker of fifteen era outfits, career card with ranks and points, local-only profile.
- **Focus Mode** (`~` / backtick): swaps the arena for an academic study note, pauses on tab blur and reopens the note when you return. `Esc` closes it.
- PWA: service worker precaches the shell, maps and outfits for offline play after the first visit.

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
npm run launcher:dist:mac   # launcher/release/Rewynd-1.0.0-{arm64,x64}.{dmg,zip}
npm run launcher:dist:win   # launcher/release/Rewynd-Setup-1.0.0.exe + Rewynd-1.0.0-win-x64.zip
```

- Builds are unsigned (`identity: null`). macOS Gatekeeper and Windows SmartScreen will warn on first launch until the app is signed/notarized.
- Windows `nsis` packaging on Apple silicon needs Rosetta 2 (`softwareupdate --install-rosetta --agree-to-license`) because electron-builder invokes an x64 `makensis`.
- Rename the Windows zip to `Rewynd-Windows-1.0.0.zip` and installers are attached to a GitHub Release (see `DEPLOY.md`).

## Public downloads

The `LauncherSection` and footer on the site link to release assets:

```
https://github.com/adiwaddy/rewynd-archive/releases/download/v1.0.0/Rewynd-1.0.0-arm64.dmg
https://github.com/adiwaddy/rewynd-archive/releases/download/v1.0.0/Rewynd-1.0.0-x64.dmg
https://github.com/adiwaddy/rewynd-archive/releases/download/v1.0.0/Rewynd-Setup-1.0.0.exe
https://github.com/adiwaddy/rewynd-archive/releases/download/v1.0.0/Rewynd-Windows-1.0.0.zip
https://github.com/adiwaddy/rewynd-archive/releases/download/v1.0.0/SHA256SUMS.txt
```

`public/downloads/SHA256SUMS.txt` is also served from the site.

## Project layout

```
src/
  App.tsx                  page composition, hotkeys, URL params, career state
  components/              hero, era stage, locker, launcher section, game shell, Focus Mode
  data/eras.ts             the 15 eras and their tuning
  game/engine.ts           Three.js battle royale engine
  game/audio.ts            WebAudio synth score + effects
  lib/profile.ts           local profile + match rewards
  styles.css               site, HUD, Focus Mode and responsive styles
public/
  maps/era-{0..14}.jpg     season island maps
  skins/era-{0..14}.webp   era outfits
  icons/, sw.js, manifest, previews, robots.txt, sitemap.xml
launcher/
  main.cjs                 Electron main process + local vault server + IPC
  preload.cjs              contextBridge API
  renderer/                launcher UI (HTML/CSS/JS) and bundled era/map/skin data
  scripts/sync-game.cjs    copies dist/ into launcher/game
.github/workflows/deploy.yml
```

## Owner notes: provenance and legal

- The public brand is **Rewynd**. Shipped UI avoids naming other games or projects; keep that convention in public copy.
- Era maps, outfit renders and icons were assembled from publicly available community archives and cosmetic APIs (see below). The reference `Re:Tilted` release was inspected for features and layout inspiration; the site/game code is an independent implementation, and the launcher's news hero uses the reference release's `hero-s4.jpg` banner.
  - Island maps: `yaelbrinkert/fortnite-archives` (`chapter_1/*/…jpg`, `chapter_2/season_4/14_40/14_40.jpg`).
  - Outfit renders: `fortnite-api.com` cosmetic featured images.
- The source game franchise and its characters, locations and art are the intellectual property of Epic Games. The `Re:Tilted` release is proprietary (its license forbids copying, rebranding and AI reconstruction), so if you need to reduce takedown or license risk, treat Rewynd as a clean-room reimplementation and replace the bundled maps/renders with original or licensed art. This is not legal advice.
- "Unblocked" and "anonymous" cannot be guaranteed: school filters change, GitHub domains may be blocked, and assets can be traced back to the franchise. See `SCHOOL_ACCESS.md` for practical mitigations.
