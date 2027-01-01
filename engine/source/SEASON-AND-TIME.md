# Season selection and time controls in WPF

These are different mechanisms. The launcher must not present one as another.

## Chapter / season / build

A chapter-season choice identifies an installed game build. Picking it updates the WPF library/selected build; pressing Play launches that build. A running Fortnite process cannot be hot-swapped to another chapter or season: close it, pick the displayed `Chapter N · Season N` build, and launch again.

The ROOT Electron season-library IPC can register/select the same real build before WPF opens. It does not make a live process support another build.

## Island time of day — supported

WPF now has one-click `Auto`, `8 AM`, `Noon`, `6 PM`, and `Midnight` choices under Mods → Match → Time of day. The in-game Event Menu (`F2` by default) still supports any hour from 0 to 23, plus natural/frozen/fast day pacing.

This uses the real host-control path:

1. WPF calls `POST /admin/api/launcher/host-controls` with `hour` (or `hour: null` for the game's own value).
2. The backend returns `hostHour` in matchmaking/session data; its `speed` value similarly becomes `hostSpeed`.
3. The Rewynd client/server code applies the value. `GameLink.SetEventMenu` supplies the value to the injected client for supported live updates.
4. `Settings.MatchHour` persists the chosen hour. `-1` means the game's own time. On a new game, WPF reapplies the saved hour after the backend's normal host-control reset so the choice is not lost.

If a build cannot refresh live, the choice applies to the next match. Joining someone else's match does not allow the local launcher to control the host's island time.

## Historical season/event time — supported per event

The Events area in Mods is the other, separate time control. It calls `EventsApi.SetAsync`, which uses `/admin/api/launcher/events` with a real build, event ID and mode.

- `now` starts an event now where the backend supports it.
- `dates` follows the original event schedule where offered by the API.
- `custom` with `startAt`/`endAt` handles supported scheduled or accelerated events.
- Some events have no mode choices and run by themselves.

Use each event's one-click choices. There is no safe universal "set the season to an arbitrary date" API. A build's version or file timestamp is only metadata and changes nothing in game.

## Storm clock — not time of day

The Event Menu's storm hold calls the same host-controls endpoint with `stormPaused`. That pauses or resumes the storm. It does not set the sun, island hour, historical event schedule, season number, or build date.

Do not add a cosmetic slider that merely changes Windows time, a build timestamp, or storm countdown text and call it season time.
