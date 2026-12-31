# Combined Rewynd UI: real event/LTM bridge

Electron can use the existing loopback backend directly; no WPF window and no decorative event card is needed. `host-events.cjs` is the small adapter for ROOT's main-process integration.

```js
const { readHostEvents, writeHostEvents } = require('./engine/host-events.cjs');

const current = await readHostEvents({ port: hosting.Backend?.Port || settings.BackendPort || 8640, build: selected.Changelist });
```

`port` is the live hosting `Backend.Port`, with the current `BackendPort` as fallback (the live session measured during this work used 5595 while `BackendPort` remained 8640). `host-backend.cjs` can validate/discover that service from `/admin/api/overview`. The adapter always calls `http://127.0.0.1`, never a remote server. It validates the response's exact `build`, `events[]`, and `ltms.list[]`. An older Engine response without `ltms.list` returns `engine-event-contract-required`; do not show LTM controls from assumptions or from an era label.

## Writes

Pass the current build and one change. The adapter reads fresh capabilities, validates the change against them, and only then sends the loopback POST:

```js
await writeHostEvents({
  port,
  build: selected.Changelist,
  change: { event: 'galactusEvent1460', mode: 'now' },
});

await writeHostEvents({
  port,
  build: selected.Changelist,
  change: { ltm: { id: 'infinityGauntlet', enabled: true } },
});
```

Other accepted changes are `{ on: boolean }`, event `{ event, mode, startAt? }`, and LTM `{ ltm: { id, enabled } }`. Invalid build/event/LTM pairs fail before the POST. `canSet: false` also fails closed; event-only playlists follow their event schedule. The backend remains the final authority if state changes between the read and write.

## Support truth

- Infinity Gauntlet/Thanos: `infinityGauntlet`, playlist 33 / `Playlist_Carmine`, only on CL 4053532 and 4072250 (4.1/4.2). Enabling it does not auto-select the playlist; use the game's mode list.
- Endgame: real Endgame LTM support on CL 6058028–6165369; the regular mode is `Playlist_Ashton_Sm`. Only expose what `ltms.list` returns for the selected exact build.
- The Device: `theDevice1261` on CL 13498980; event LTM `theDevice`, playlist 323 / `Playlist_Fritter_40`.
- Galactus: `galactusEvent1460` on CL 14786821; event LTM `galactusEvent`, playlist 322 / `Playlist_Junior_32`.

## Evidence and limits (Dec 31 2026)

- Event/LTM tests now include global options and 8 event-adapter tests; the full backend suite passes 40/40, including real Infinity Gauntlet enable/disable on 4.1/4.2 and rejection on 14.60.
- Source, package and installed `admin/routes.js` are byte-identical. A live CL 13498980 read on port 5595 exposed the current `ltms.list` contract and The Device with `canSet:false`, without mutating event configuration.
- These are API/contract tests, not a claim that Thanos, The Device, or Galactus was played in a native match.
