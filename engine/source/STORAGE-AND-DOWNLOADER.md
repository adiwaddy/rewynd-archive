# Engine build storage and downloader hand-off

This records the actual WPF behavior, the standalone Retrac-compatible downloader's current capabilities, and the integration work still missing. A WPF full install must not be described as deduplicated merely because the standalone downloader exists.

## WPF launcher behavior

- Catalog rows, download confirmations and active downloads show chapter/season, game version and changelist.
- Archive downloads resume in 4 MiB pieces with state beside the partial archive.
- The full archive is unpacked into staging, repaired if needed, and moved into the selected build folder. The archive is then removed.
- Download and installed sizes are visible. The confirmation reports current free space and the temporary remaining-archive-plus-unpacked working space.
- `DiskSpace.Need` reserves another 1 GiB before an install starts.
- Verification hashes the full embedded file list; repair downloads only damaged or missing files.
- Builds can be unlinked or permanently deleted after a guarded size measurement. Paused downloads can be cancelled to remove temporary files.

These are independent full installs. The WPF path has no shared object store, copy-on-write materialization or component selection. Its embedded manifests mainly contain size/CRC32, with SHA-256 only on program files; CRC32 alone must never become a content identity.

## Standalone downloader that exists now

`launcher/engine/retrac-engine.cjs` and `launcher/engine/retrac-cli.cjs` implement Epic/Retrac manifests and chunk downloads. `launcher/engine/README-RETRAC.md` is their API/CLI reference.

Implemented and covered by local tests:

- SHA-256 verification of channel-selected manifests with mirror failover.
- Manifest SHA-1 file identity and manifest SHA-1 verification of uncompressed chunk payloads.
- A persistent cache shared by every manifest/era, containing raw chunks and assembled files under content hashes.
- Reuse across manifests even when equal chunk content has different GUIDs.
- Per-content locks, resumable `.part` files, atomic completed-object commits, cancellation and corrupt-cache revalidation.
- Planning before download: pending files/chunks, uncached download bytes, cache hits and materialization size.
- APFS copy-on-write materialization in `auto`/`reflink` modes, with an honest copy fallback in `auto`; hardlink and independent-copy modes are explicit options.
- Cache statistics including logical and filesystem-allocated bytes.
- Cleanup of stale temporary files and manifest-listed install `.part` files.
- Materialization capability probing using tiny files on the target volumes.

The downloader does not execute or bundle Retrac itself.

### Actual CLI

```sh
node launcher/engine/retrac-cli.cjs inspect BUILD_MANIFEST
node launcher/engine/retrac-cli.cjs inspect-channel CHANNEL_V2
node launcher/engine/retrac-cli.cjs plan BUILD_MANIFEST OUTPUT_DIR --cache SHARED_CACHE
node launcher/engine/retrac-cli.cjs download BUILD_MANIFEST OUTPUT_DIR --yes \
  --channel CHANNEL_V2 --cache SHARED_CACHE --materialize auto
node launcher/engine/retrac-cli.cjs stats --cache SHARED_CACHE
node launcher/engine/retrac-cli.cjs cleanup --cache SHARED_CACHE --dry-run
node launcher/engine/retrac-cli.cjs cleanup-install BUILD_MANIFEST OUTPUT_DIR --dry-run
node launcher/engine/retrac-cli.cjs probe OUTPUT_DIR --cache SHARED_CACHE
```

Run its offline fixtures with:

```sh
node launcher/engine/retrac-cli.cjs test
# or, from launcher/: graphics and downloader tests
npm test
```

## Storage facts and limitations

The default shared cache is `~/Library/Application Support/Rewynd/chunk-cache` on macOS. Keep it and the builds on the same APFS volume for copy-on-write output. Different volumes or unsupported filesystems use verified copies in `auto` mode; that is not space-free deduplication.

A first era can retain both unique raw chunks and unique assembled files. The cache reduces later downloads and output allocation; it is not a magical compression format. Objects are not evicted automatically. Deleting an installed era does not garbage-collect shared objects, and the current cleanup command intentionally does not delete completed cache objects.

The WPF archive downloader is not connected to this cache. Electron/WPF integration must call the documented downloader API/CLI rather than inventing a second store or pointing WPF at the cache layout without conversion. Until that hand-off is present, the WPF path remains the conservative full-install fallback.

## Work still required

1. **Catalog hand-off:** map WPF/Electron chapter-season-version-changelist identities to channel v2 manifest references. Fetch and verify those manifests before planning; do not hard-code a pretend catalog in the UI.
2. **WPF integration:** either drive the standalone CLI and consume its progress/results, or leave WPF on its full-install path. An install made through WPF is not yet a Retrac-cache install.
3. **UI planning:** render the real plan—network bytes after cache reuse, materialized output, cache/file-object hits and current free space. Report reflink versus copied bytes only from actual results.
4. **Selective install:** not implemented by the standalone downloader. It needs explicit component groups, dependencies and matching verify/launch behavior. Arbitrarily omitting files from a complete manifest would produce an unplayable build.
5. **Reclaimable-space collection:** completed objects currently have no reference graph or garbage-collection command. Add build references, locking, dry-run reclaimable-byte reporting and orphan collection before offering full cache reclamation.
6. **Process coordination:** do not clean parts or mutate output during an install, repair or game launch. The downloader's per-content locks prevent duplicate object downloads; they are not a general WPF/Electron process-lock protocol.

On a 512 GB Mac, plan first, keep the shared cache on the build volume, inspect actual cache allocation, and avoid representing logical deduplicated bytes as physical savings.
