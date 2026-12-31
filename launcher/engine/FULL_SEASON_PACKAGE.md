# Full season package contract

`rewynd.full-season-package.v1` is the shared installer contract for the two currently supported season packages:

| Season | Exact client | Transport | Historical content that must be present |
| --- | --- | --- | --- |
| Chapter 2 · Season 2 | 12.61, `CL-13498980` | Ranged archive download and nested-archive extraction | The Device (`theDevice1261`), its event playlist/LTM (`theDevice`), and the exact-build gameplay capabilities |
| Chapter 2 · Season 4 | 14.60, `CL-14786821` | Verified manifest/chunk download | The Devourer of Worlds (`galactusEvent1460`), its event playlist/LTM (`galactusEvent`), and the exact-build gameplay capabilities |

A full package means **game client + historical live events, LTM configuration and content support in one install plan**. There is no separate event download and no second event dashboard. The content ships in the installed Engine. An Engine that cannot prove the exact build and its event/LTM support fails closed before the client download and again before registration.

## API

The functions are exported by `retrac-engine.cjs`; they can also be loaded directly from `season-package.cjs`.

```js
const {
  planFullSeasonPackage,
  installFullSeasonPackage,
} = require('./engine/retrac-engine.cjs');

const enginePackageRoot = getEngineStatus().packageRoot;

// 12.61: paths.dataRoot is the RewyndFN data root, not the Builds folder.
const archivePlan = await planFullSeasonPackage({
  archiveBuild: buildFromTheVerifiedCatalog,
  outputDir: paths.dataRoot,
  enginePackageRoot,
});

// 14.60: outputDir is the exact build directory.
const manifestPlan = await planFullSeasonPackage({
  manifest,
  outputDir: paths.outputDir,
  cacheDir: paths.cacheDir,
  enginePackageRoot,
});

const completion = await installFullSeasonPackage({
  plan: manifestPlan,
  mirrors: channel.mirrors,
  materialize: 'auto',
  concurrency: 4,
  signal,
  onProgress(event) {
    // One whole-season value; do not overwrite this with a chunk/archive total.
    job.completedBytes = event.completedBytes;
    job.totalBytes = event.totalBytes;
    job.networkBytes = event.networkBytes;
  },
});
```

Use `archiveBuild` (or the existing `build` option) for 12.61 and `manifest` for 14.60. Passing one with the other season fails rather than installing or registering a different build. `plan.summary()` returns the UI-safe byte summary without internal file lists.

`installFullSeasonPackage` accepts an already prepared plan and the existing transport options. Archive test/customization hooks are `archiveRequest`, `archiveRunner` and `sevenZipPath`; normal production callers need none of them.

## Historical content verification

`verifySeasonPackageSupport` loads the installed Engine's own modules, not a second support registry:

- `backend/src/builds/capabilities.js`
- `backend/src/events/liveevents.js`
- `backend/src/events/eventplaylists.js`
- `backend/src/events/ltms.js`

The exact changelist must report a known matching version/era, real Battle Royale, matchmaking and bot support. The expected live event must own that exact build, its event-playlist entry must match, and the LTM must be available on that build.

The support fingerprint covers the Engine's `builds/**/*.js`, `events/**/*.js` and `store/itemshop.js` replay clock. The byte count is measured local preparation work; `content.networkBytes` is always zero. The fingerprint is checked during planning and again during completion so a changed/partial Engine cannot be registered as a complete package. If the Engine changes, repair or update it and retry; do not bypass this check or silently download a different event configuration.

## Unified progress

The whole total is fixed by the plan:

- **12.61:** archive download bytes + archive extraction bytes + installed client bytes + measured historical-content preparation bytes.
- **14.60:** manifest download bytes + pending file-assembly bytes + pending materialization bytes + measured historical-content preparation bytes. Cached assembled files and verified partial-object prefixes remove their assembly bytes from the plan, so resume does not charge that work twice. Shared file objects are counted once even when several output files have the same SHA-1.

This intentionally differs from the low-level `event.totalBytes` on archive/chunk events. Those low-level totals describe only one transport stage.

`createFullSeasonProgress` (used by `installFullSeasonPackage`) reports `full-season-progress` and `full-season-complete` with:

```js
{
  completedBytes,             // whole package, never per-chunk-only
  totalBytes,                 // whole package, fixed for the plan
  networkBytes,               // actual network in this run, not fabricated resumed/support bytes
  completedClientBytes,
  clientBytes,
  completedContentBytes,
  contentBytes,
  stage,
}
```

Completed work includes content preflight, verified archive resume ranges, file assembly, output materialization, and extraction. On 14.60, `file-progress` contributes only the current file's in-flight assembly bytes; a `resumed` event establishes the existing prefix as a baseline rather than new work. `file-materialize-start` settles those bytes before output copying starts, while `file-materialize-progress` reports the streamed copy. `file-complete` does not add in-flight bytes again because they are already in the cumulative counters. On 12.61, `intermediateBytes` accounts for nested/outer extraction separately from the final game files.

The final event occurs only after the client installer, exact executable and historical-content fingerprint all pass. A zero-work plan reports complete only at actual completion.

## Completion and ROOT main integration

A successful completion returns:

- `registration`: exact `Changelist`, `EraId`, `Executable`, package contract, support SHA-256, live-event ID and live-event playlist ID. Merge these into the existing Engine build record; do not derive a different build from renderer input.
- `marker`: exact build identity, launch executable and the same content fingerprint. Persist this as `.rewynd-build.json` along with any existing storage/materialization diagnostics.
- `content`: verified live-event/LTM identity and local preparation accounting.
- `clientResult`: the underlying archive or manifest installer result for diagnostics.

ROOT should replace parallel archive/retrac plan-and-progress calculations with the shared plan above. In particular:

1. Store `packagePlan` in `libraryPrepared`.
2. Set the job's initial whole totals from `packagePlan`; do not set `libraryJob.totalBytes = prepared.plan.downloadSize`.
3. Call `installFullSeasonPackage({ plan: packagePlan, ... })` for either transport.
4. Consume only the unified event totals in launcher/bridge status.
5. Register from `completion.registration` and persist `completion.marker`; never report success before both installer and support verification finish.
6. On status/resume/repair, require the marker contract, exact changelist, launch executable and matching `content.sha256`. Re-run `verifySeasonPackageSupport` and compare the fingerprint before treating an existing installation as complete. A missing/changed fingerprint means verify or repair, not a silently client-only installation.

`launcher/main.cjs`, renderer files and WPF resources are intentionally not changed by the downloader contract.

## Test evidence

Tiny local fixtures exercise both transports without downloading a real season:

- 12.61 archive download/extraction, exact client registration, event/LTM presence, zero separate content network bytes, and unified progress.
- 14.60 manifest/chunk installation, exact client registration, event/LTM presence, monotonic unified progress, and launch-executable verification.
- Completion rejection when the historical-content fingerprint changes after planning.
- Cancellation during file assembly preserves the partial object, resumes it without additional network and keeps unified progress monotonic.
- Cancellation during streamed materialization preserves assembled data, removes the incomplete output and resumes with no additional network.
- Existing archive resume/range/nested-extraction and all downloader/cache/cancellation/lock tests remain in force.
