# Combined Rewynd UI: background Engine handoff

Electron is the only visible launcher interface. `RewyndEngine.exe` can run as a background host that selects one installed build and starts the real game without constructing the WPF launcher, sign-in window, or splash screen.

## Command contract

Pass all four arguments to the installed `RewyndEngine.exe`:

```text
--host-play
--host-build=<exact Settings.Library Root>
--host-changelist=<the same entry's positive Changelist>
--host-result=<absolute writable JSON result path>
```

The root must use the Engine's Windows path form (for example `C:\\...` in the Wine prefix), not an arbitrary executable. The host accepts only a root/changelist pair present together in `Settings.Library`; it detects the executable and changelist again before launch. A missing, changed, unsupported, or mismatched build fails closed.

On macOS, ROOT can pass the same arguments after `open -na "<installed Rewynd Engine.app>" --args`. The result path must be a writable **Wine Windows path**, and ROOT reads the corresponding file in the prefix. For example, `--host-result=C:\\Rewynd\\host-play.json` is read at `<Engine>/prefix/drive_c/Rewynd/host-play.json`; do not pass a macOS `/Users/...` path. On Windows, invoke the executable directly with an absolute result path. The parent must quote each argument as an individual argv value; do not concatenate a shell command.

## Result file

The host atomically replaces the result file with `rewynd-host-play/v1` JSON:

```json
{
  "protocol": "rewynd-host-play/v1",
  "state": "starting-game",
  "changelist": 3724489,
  "root": "C:\\installed\\build",
  "processId": null,
  "error": null,
  "at": "2026-12-31T00:00:00.0000000Z"
}
```

States in order, as applicable:

- `validating`: arguments and Library entry are being checked.
- `starting-backend`: the exact build is valid; the existing local backend/account pipeline is starting.
- `starting-game`: account sync, host build selection, and match-mod enforcement succeeded.
- `started`: the real game client process exists; `processId` is set. This is process-start evidence, not a claim that a match is ready.
- `exited`: that client exited; the background host shuts down. A nonzero exit code is included in `error`.
- `failed`: validation, account, backend, or game start failed; `error` explains why and the host exits with code 2.

Treat only `started` as successful process handoff. Use the real backend's session/capability endpoints for subsequent match-readiness evidence.

## Boundaries of this first slice

- A saved local player or verified account is required. Host mode never opens a duplicate sign-in UI; it fails with an actionable error instead.
- Only one background host can run at a time. Single-instance contention returns `failed` when the result path is writable. Do not kill an existing Engine/game to force a handoff; keep the current session alive and report that it is already running.
- The host owns the real game/backend lifetime and exits after the game exits. Do not kill the game or backend when reading the result.
- Existing account, build, server, bot, graphics, playlist, and event configuration is retained. Legacy `Builds`/`SelectedBuild` records are preserved when the current `Library`/`BuildPath` view is saved. This is not a web arena or a simulated game.
- This slice does not add a second events/Locker dashboard or a general remote API. Those operations can be added through the existing local backend after this handoff is integrated.
- Thanos remains the build's real limited-time mode (`Infinity Gauntlet`, `Playlist_Carmine`, on supported CL 4053532–4072250 / 4.1–4.2 builds; `Endgame`, `Playlist_Ashton_Sm`, on supported CL 6058028–6165369 / 8.50–8.51 builds). Enabling an LTM does not auto-select its playlist; the player selects it in the game's own mode list. It is not represented as a decorative button or mocked arena.

## Verification (Dec 31 2026)

- Release publish succeeded: `ReTilted-Public.exe`, 213,547,747 bytes, SHA-256 `cc84c00987d81e858a384d5a09d9eedab5f3274cc5dca1f5d50b10ee2b92418b`.
- A single-file Windows harness ran under the installed Wine runtime and printed `HOSTPLAY_CONTRACT_OK`. It exercised valid/invalid argument parsing, legacy `Builds`/`SelectedBuild` migration and save preservation, and the atomic `rewynd-host-play/v1` failure result.
- The actual published Engine was also invoked with host arguments. It returned a `failed` result for the existing single instance while the running Engine and real game processes remained alive. The result is retained under the opencode temp `rewynd-hostplay-harness` directory.
- The initial checks proved the CLI/result and settings contracts before installed synchronization.
- **Installed handoff completed:** the published binary was synchronized to both names in `engine/package` and the installed `C:\\Rewynd` tree. All four executables have SHA-256 `cc84c00987d81e858a384d5a09d9eedab5f3274cc5dca1f5d50b10ee2b92418b`; both signed trees verify 4,487/4,487 files.
- ROOT then invoked the installed host on the exact CL 13498980 Library entry. The result reached `started`, and the real `FortniteClient-Win64-Shipping.exe` process 11088 was observed before it later exited cleanly. A later handoff attempt correctly returned `failed` for an already-open visible Engine instance rather than replacing it. This is process-handoff evidence, not match-readiness, FPS, or Windows-device evidence.
