# Rewynd desktop launcher

A frameless Electron launcher for macOS and Windows. It manages the **real Rewynd Engine**, local services, seasons, graphics profiles and the outfit locker. There is no bundled browser arena.

## Development

```sh
npm install
npm run build --prefix ..   # only if website work also needs validation
npm start
```

- `main.cjs` owns Engine installation/launch, graphics configuration and IPC.
- `renderer/` contains the Mac-style launcher UI.
- `engine/graphics.cjs` applies Smooth/Balanced/Quality presets to the actual client config.
- `engine/retrac-*.cjs` implements verified, resumable, content-addressed season downloads.
- `scripts/sync-cosmetics.cjs` refreshes the local locker atlas used by development and release builds.

## Real Engine flow

Home/Era/Download Play actions open the real Engine. If it is not installed, the launcher asks the user to install it. On Mac, `engine/install-mac.sh` sets up Wine/DXMT without Terminal or an admin password; the Windows game runs under Wine/DXMT rather than being described as a native Unreal port.

Before launch the selected graphics profile is written to the real `GameUserSettings.ini`. Smooth Mac targets 60 FPS, disables motion blur and reduces the default local BR server count to one. The profile can be changed in Engine → Comfort & frame rate.

## Tests

```sh
npm test
npx electron . --preview
npx electron . --smoke
```

- Unit tests cover graphics config updates and the manifest/chunk downloader.
- Preview captures Home, Eras, Locker, Engine and Downloads.
- Smoke checks the bridge, navigation, locker search/style/equip flow and graphics presets without starting a substitute game.
- Cloud runner tests are under `../cloud/runner`.

## Packaging

```sh
npm run dist:mac
npm run dist:win
```

Electron Builder packages the launcher and unpacked Engine helpers. Build the current website separately when needed; no website/arena copy is included in the desktop app.

Release outputs belong in `release/` (ignored). Update public SHA-256 checksums and installer assets whenever Engine binaries or launcher files change.

## Current implementation notes

- 3,062-outfit catalog and local render atlas are available offline.
- Season manifests are hash-verified and downloaded into a shared content-addressed cache. APFS copy-on-write materialization is used where available.
- A complete 62 GB Chapter 2 Season 4 download is not required for development tests.
- Third-party manifests/CDNs are not automatically open-source grants. Review `engine/README-RETRAC.md` and project provenance before production use.
