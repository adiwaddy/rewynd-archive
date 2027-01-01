# Rewynd

**Press play on the past.** Rewynd is one real Engine with a simple Home → Season → Download/Play → Locker flow. Install one full season at a time on macOS or Windows, with conditional GPU streaming as the other real-Engine path.

- Live site: <https://adiwaddy.github.io/rewyndfn/>
- Downloads: [GitHub Releases v1.1.0](https://github.com/adiwaddy/rewyndfn/releases/tag/v1.1.0)
- Partner/AI handoff: [Verified status](REWYND_STATUS.md), [contribution setup](CONTRIBUTING.md), [AI contract](AGENTS.md)

## What is in the box

| Piece | Location | Notes |
| --- | --- | --- |
| Study workspace + CloudPlay site | `src/` | Vite + React + TypeScript; real Engine only, no lightweight web arena |
| Public assets | `public/` | PWA icons, 15 island maps, 15 era outfits, service worker, previews |
| Desktop launcher | `launcher/` | Electron desktop UI and real Engine launch/install integration |
| Native Engine + backend | `engine/` | Engine source, native compatibility, runtime mirror, backend, exact-build game data and tests |
| Team/AI collaboration | `AGENTS.md`, `CONTRIBUTING.md` | Shared setup, acceptance rules, GitHub Issues/PR handoff |
| Deployment workflow | `.github/workflows/` | Builds/deploys the site and verifies the web, backend and launcher |
| Release binaries | GitHub Releases | `.dmg`, `.exe`, `.zip` (too large for Pages) |

## Features

**Web access**
- The real website is public by default: no keyword, account, saved-access flag, or remote-metadata wait blocks entry.
- **Study** opens the optional notes/checklist workspace; **Shift+R** from that view returns to the public site. Notes remain local.
- Direct launcher/session links and the local-first real Engine connector remain supported; GPU fallback is explicit and conditional.
- No claim of authentication, guaranteed school-network access or filter circumvention.

**Real Engine paths**
- Fifteen season references (ids `0–14`) provide archive context. Only era 12 (`12.61` / `CL-13498980`) and era 14 (`14.60` / `CL-14786821`) have full-season packages; every other era is marked **Reference only · Not packaged** with no full-season download, while exact installed builds can still use local Play.
- Local Play pairs Chrome with Rewynd Launcher and opens the installed Engine on the same Mac or PC. Supported full-season packages expose real whole-package progress and pause/resume through the authenticated local bridge.
- When a real GPU runner is available, CloudPlay can allocate the full Engine and stream it into Chrome. This is conditional infrastructure, not a claim that cloud is currently available.
- Session allocation, capability-aware polling, secure owner capabilities, live iframe streaming, cancellation and retry remain in `CloudPlay.tsx`; there is no Battleworld or lightweight arena fallback.
- Battle Royale, Arena and tournaments follow real build capabilities. Best-of-season live events, including Thanos, are offered only when the exact real build and playlist support them.
- **Focus Mode** (`~` / backtick): opens an academic study note without presenting itself as a cloud-session controller. `Esc` closes it.
- PWA: service worker caches the public app shell and loaded content; offline access depends on cached content and browser policy. GPU play always needs cloud connectivity; local play needs its full season package.

**Desktop launcher**
- Simple Home → Season → Download/Play → Locker flow, with one full-season install at a time.
- Desktop Play targets the real Engine; the macOS Engine tab manages the selected full-season installation.
- Stores launcher state in `rewynd-launcher.json` under the OS app-data folder.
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
npm --prefix launcher start     # opens Electron
npm --prefix launcher run preview   # captures launcher UI screenshots
cd launcher && npx electron . --smoke   # runs the launcher smoke checks
```

## Building installers

```bash
npm run build
npm run launcher:dist:mac   # launcher/release/Rewynd-1.1.0-{arm64,x64}.dmg
npm run launcher:dist:win   # launcher/release/Rewynd-Setup-1.1.0.exe + Rewynd-1.1.0-win-x64.zip
```

- Builds are unsigned (`identity: null`). macOS Gatekeeper and Windows SmartScreen will warn on first launch until the app is signed/notarized.
- Windows packaging pins electron-builder's NSIS 1.2.1 toolset, whose native `makensis` entrypoint avoids the legacy Rosetta `makensis` stall on Apple silicon.
- Rename the Windows zip to `Rewynd-Windows-1.1.0.zip` and installers are attached to a GitHub Release (see `DEPLOY.md`).

## Public downloads

The `LauncherSection` and footer on the site link to release assets:

```
https://github.com/adiwaddy/rewyndfn/releases/download/v1.1.0/Rewynd-1.1.0-arm64.dmg
https://github.com/adiwaddy/rewyndfn/releases/download/v1.1.0/Rewynd-1.1.0-x64.dmg
https://github.com/adiwaddy/rewyndfn/releases/download/v1.1.0/Rewynd-Setup-1.1.0.exe
https://github.com/adiwaddy/rewyndfn/releases/download/v1.1.0/Rewynd-Windows-1.1.0.zip
https://github.com/adiwaddy/rewyndfn/releases/download/v1.1.0/SHA256SUMS.txt
```

`public/downloads/SHA256SUMS.txt` is also served from the site.

## Project layout

```
src/
  App.tsx                  public page composition and play launch requests
  components/AccessRoot.tsx public entry plus optional Study notes/tasks
  components/CloudPlay.tsx  real cloud allocation, session lifecycle and stream UI
  components/              era stage, launcher section, Focus Mode and shared UI
  data/eras.ts             era selectors and remote season metadata
  lib/profile.ts           local callsign and saved preferences
  styles.css               site, cloud player, study workspace and responsive styles
public/
  maps/era-{0..14}.jpg     season island maps
  skins/era-{0..14}.webp   era outfits
  icons/, sw.js, manifest, previews, robots.txt
launcher/
  main.cjs                 Electron main process + local services + IPC
  preload.cjs              contextBridge API
  renderer/                launcher UI (HTML/CSS/JS) and local catalog data
.github/workflows/deploy.yml
```

## Owner notes

- The public brand is **Rewynd**. Shipped UI uses only Rewynd names, art and wordmarks.
- Fifteen season references, maps and Locker art provide selection context; the product flow is one full season per install, not fifteen simultaneous game installations.
- “Unblocked” and “anonymous” cannot be guaranteed: school filters change and networks differ. See `SCHOOL_ACCESS.md` for practical mitigations.

## Season packs (no rebuild)

Seasons are remote data. Publish a new folder under `public/seasons/<slug>/` and list it in `public/seasons/manifest.json`; the website and desktop launcher read the manifest on next open and append the era selector automatically. Engine builds and streamed content must still exist for any era offered through CloudPlay.

```bash
node scripts/add-season.mjs --id 15 --slug neon-tide --name "Neon Tide" \
  --label "C2 · S5" --map path/to/map.jpg --skin path/to/skin.webp
git add public/seasons && git commit -m "season: neon tide" && git push
```

The helper copies the art, writes `era.json`, and updates the manifest. To edit an existing season, change its folder/manifest entry and push. Optional fields (`mapUrl`, `skinUrl`) can point at any hosted CDN/Supabase asset instead of bundled files. For a full engine data pack, drop the matching build data into the engine package and reference it in the season record; new site/launcher seasons must still be packaged for the real Engine where required.
