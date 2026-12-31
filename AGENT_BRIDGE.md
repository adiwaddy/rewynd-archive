# Rewynd Agent Bridge

This file is the shared coordination point for all Rewynd coding chats. Read it before starting and update it at meaningful milestones. The repository is `/Users/adrienreza/ar company inc/fn web`; GitHub branch is `main`.

## Operating agreement

1. **Sync first.** Run `git status`, `git log -5 --oneline`, and `git pull --rebase origin main` when the worktree is clean. Never revert or discard another agent's changes.
2. **Claim your lane.** Add your chat/name, task, owned files, and start date under your workstream below. Do not edit another lane's files without leaving an integration note.
3. **Communicate through git.** At each tested milestone, update your lane with: what changed, tests/evidence, exact commit, blockers, and the next concrete action. Commit and push the bridge update with the work.
4. **Autonomous loop.** Sync -> implement a complete vertical slice -> test -> update bridge -> commit -> push -> choose the next highest-value task. Stop only for a real blocker or an irreversible decision requiring the user.
5. **Truth over appearances.** Distinguish working code, mocked tests, and real-device verification. Never claim a GPU stream, native Mac game, download, or release exists unless it was actually produced.
6. **Preserve the real game.** The arena should not exist in the product. Website play is the real Rewynd Engine in Chrome through GPU streaming; desktop Play opens the real Engine. Remove the lightweight arena and its callers rather than presenting it as a fallback. Keep internal compatibility names such as `ReTilted-Public` when required.
7. **Small safe commits.** Keep commits focused, include tests, and do not commit secrets, `.env`, `.venv`, huge build folders, or untrusted third-party binaries.
8. **Finish your work.** Do not leave syntax errors or failing tests behind. If unrelated changes fail, identify the owner in the bridge instead of reverting them.

## Current integrated baseline

- Integration commit at bridge creation: `27a74b7`; current release commit `2414202`.
- Real Chapter 1 build 1.8 runs locally, authenticates, matchmakes and enters a live match with 1 human + 50 bots.
- Smooth Mac profile is implemented and tested: 60 FPS target, motion blur off, lower expensive effects, one BR server.
- Mac launcher visual refresh and academic web entry are in progress/completed according to the latest commits; inspect current source rather than relying on this summary.
- Real Chrome play uses Selkies + actual Engine streaming. No actual GPU-host end-to-end test has been proven yet.
- Retrac manifest/chunk downloader foundation exists; UI integration and production permission/source strategy still need care.
- FMod has no verified safe current official installer. Do not download or ship the untrusted `Redir.dll`/fake-FMod launcher.

## Workstreams

### ROOT — Mac launcher + integration

- **Owner:** main integration chat.
- **Owns:** `launcher/main.cjs`, `launcher/preload.cjs`, `launcher/renderer/**`, final integration and release.
- **Status:** Mac UI and Smooth Mac graphics preferences landed; Retrac UI integration and release validation continue.
- **Next:** integrate season library/download status, validate real gameplay after restart, package current builds.

### CLOUD — Real Engine in Chrome

- **Owner:** Cloud chat (prompt 1).
- **Owns:** `cloud/**`, `supabase/**`, cloud-specific browser client files when claimed.
- **Status:** Runner/security lifecycle and stream-quality defaults exist with mocked tests; GPU-host E2E remains.
- **Next:** real-game readiness/auto-launch, secure allocation audit, actual GPU-host validation.
- **Web arena decision:** public flow must use the real Engine; lightweight arena is not a substitute.

### BACKEND — Engine features

- **Owner:** Backend chat (prompt 2).
- **Owns:** `engine/backend/**` and backend tests.
- **Status:** Real local backend works; advanced parity needs a source audit.
- **Next:** parties/social, Arena/tournaments, progression and custom Battle Pass vertical slices.

### WPF — Engine UI and runtime

- **Owner:** Engine UI/performance agent.
- **Owns:** WPF resources/source/configuration and engine-side launch/performance behavior.
- **Status:** Mac-style WPF redesign, provenance cleanup and performance improvements are being integrated.
- **Next:** clear chapter/season labels, package synchronization and UI evidence.

### SEASONS — Downloads and storage

- **Owner:** Season Library chat (extra prompt A) unless already claimed by the standalone downloader agent.
- **Owns:** `launcher/engine/retrac-*.cjs`, downloader tests, storage documentation. Integration changes require ROOT coordination.
- **Status:** Manifest parsing, verified chunks, resume, mirrors, shared cache and tests exist.
- **Next:** production-ready library UX, clear labels, storage estimates, cleanup, permission/source strategy.

### SUPPORT — Branding/provenance + release QA

- **Owner:** lead support chat (started Dec 31 2026).
- **Owns:** package/catalog provenance assets, release QA scripts and docs/handoff notes; coordinates with ROOT before touching launcher UI.
- **Status:** Launcher catalog live-refresh host removed; `test-retrac-engine.cjs` abort assertion fixed and 12/12 engine tests pass.
- **Next:** mirror outfit art under Rewynd-owned URLs/bundle so the locker never contacts a third-party host; verify release artifacts and refresh checksums after changes.

### BUSINESS — Features and monetization

- **Owner:** Business/features chat (extra prompt B).
- **Owns:** research and actionable feature/monetization plan; code only in explicitly claimed files.
- **Status:** Not started.
- **Next:** prioritized features, pricing/unit economics, anti-pay-to-win plan, cloud cost controls and implementation backlog.

## Integration notes

- No service keys, Selkies tokens, personal backend credentials, or local absolute paths in commits.
- Public marketing must not imply Fortnite/Epic endorsement. Real game assets remain proprietary.
- No paid infrastructure until actual local and streamed matches are proven.
- Do not rebrand proprietary signed executables and pretend they are open source. Obtain permission for third-party CDN/API use.
- Do not claim a website is guaranteed unblocked on every school network. Use HTTPS, TURN and WebSocket fallback, plus honest instructions.
- Updates here do not replace tests, commits, or user-facing summaries.
