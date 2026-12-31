# Combined Rewynd UI: real native Locker bridge

The Electron Locker uses the saved Engine account and the loopback backend's authenticated MCP profile. It does not treat a catalog selection, `rw-*` ID, localStorage favorite, or launcher-local outfit as proof of a game equip.

## Active backend discovery

`host-backend.cjs` discovers the real Engine backend without guessing from an era card:

```js
const { resolveHostBackend } = require('./engine/host-backend.cjs');

const result = await resolveHostBackend({
  settings: { ...currentSettings, Backend: hostingSettings.Backend },
  run: (port) => readHostLocker({ port, build, player, version, prefixDir }),
});
```

The hosting `Backend.Port` is preferred, then the current `BackendPort` and the Engine's known fallback ports. `/admin/api/overview` must identify the RewyndFN backend on the requested loopback port. The visible hosting setting can differ from `BackendPort`; CL 13498980 used hosting port **5595** while `BackendPort` remained 8640. The separate legacy backend on 5605 is not accepted as the current RewyndFN profile service.

## Hardware identity and authentication

`host-locker.cjs` implements the Engine's existing identity, without changing it:

- Read the same Wine `/etc/machine-id` or `/var/lib/dbus/machine-id` when present, using `linux:<lowercase id>`.
- Otherwise read `MachineGuid` from the active Wine registry (macOS) or the 64-bit Windows registry.
- SHA-256 `RewyndHQLauncher-HWID:<identity>` as lowercase hex and send `x-rewyndhq-hardware-id` during the Engine password grant.

`readHostLocker({ port, build, player, version, branch, prefixDir })` signs in with the saved player and returns only a profile projection: real Athena `itemId`/`templateId`, favorite state, owned style channels, current outfit, and active locker item. OAuth tokens stay inside the main-process adapter. An Athena item ID can equal its template ID on some builds; the profile key returned by the read is authoritative.

## Generic Locker mutations

```js
await writeHostLocker({
  port,
  build,
  player,
  version,
  prefixDir,
  change: { action: 'favorite', itemId, favorite: true },
});

await writeHostLocker({
  port,
  build,
  player,
  version,
  prefixDir,
  change: {
    action: 'equip',
    itemId,
    variants: [{ channel: 'Material', active: 'Gold' }],
  },
});
```

Every write re-reads the Athena profile, requires the actual owned item ID and owned style values, calls authenticated MCP, then performs another `QueryProfile` and verifies the committed state. It uses `SetItemFavoriteStatus`, `SetCosmeticLockerSlot` when an active cosmetic locker exists, or legacy `EquipBattleRoyaleCustomization`. Catalog-only IDs, unowned styles, HTTP failures, and failed read-back are errors rather than success.

## Catalog-aware native equip

`native-locker.cjs` is the adapter used by ROOT's `locker:native-status` and `locker:native-equip` IPC:

```js
const locker = createNativeLocker({
  catalog: nativeCatalog,
  settingsPath: engineSettingsPath(paths),
  hostingSettingsPath: hostLauncherSettingsPath(paths),
  platform: process.platform,
  prefixDir: path.join(paths.dir, 'prefix'),
  windowsPath: windowsExecutablePath,
  loadBuildSupport: nativeBuildSupport(packageRoot),
});

await locker.status({ outfitId, styleIndex });
await locker.equip({ outfitId, styleIndex });
```

It maps the catalog's `rw-*` entry to native `templateId` metadata, verifies exact-build support and available style channels, finds the actual Athena `itemId`, and sends owned variant updates through `EquipBattleRoyaleCustomization`. Custom Retrac entries additionally require exact CL 6165369, the verified pak, and the real local pack grant. `confirmed:true` is returned only after an independent Athena read-back matches the outfit and every selected style. ROOT updates launcher outfit state only after that result; the renderer also requires `confirmed === true`.

## Evidence and limits (Dec 31 2026)

- Full launcher suite: 85 reported tests plus 29 local downloader fixtures. Backend: 40/40. Local bridge: 8/8.
- Live CL 13498980 account operations succeeded through authenticated MCP:
  - favorite `true`, then restored to `false`, for `AthenaCharacter:cid_095_athena_commando_m_founder`;
  - equip that founder outfit with profile read-back;
  - catalog `rw-722f273364cfed7f` equipped Rose Team Leader, then `rw-09f6027295c48058` restored Warpaint, both with real item-ID mapping and Athena read-back confirmation.
- The live calls used the real Engine hardware identity and hosting port 5595. The running Engine/backend processes were not interrupted.
- These are durable Locker operations, not a claim of native match readiness, FPS, controller input, Windows-device behavior, custom-pak gameplay, or successful event playback.
