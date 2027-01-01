# Rewynd AI collaboration contract

Every AI working in this repository shares GitHub as the source of truth.

## Start every task

1. Read `REWYND_STATUS.md` and the relevant files under `reports/` or `research_notes/`.
2. Run `git fetch origin` and inspect the current branch plus working tree before editing. Preserve other people's uncommitted work.
3. Create a focused branch from the current `origin/main`; never reset or discard a collaborator's changes.
4. Treat local profiles, credentials, signing keys, Wine prefixes and installed game files as machine state, not source to delete or overwrite.

## Definition of done

- Implement the real behavior, not a catalog entry, placeholder, screenshot or button that implies support.
- Bind cosmetic/native claims to the exact build, verified assets and durable MCP/profile read-back.
- Keep the visible flow honest: season -> full-season install -> Play -> Locker, with accurate byte progress and cancellation/resume behavior.
- Preserve `adrienreza2012`, version 1.8, installed builds and both Engine settings schemas when changing registration.
- Run relevant tests. At minimum use the web build and the launcher/backend tests affected by the change.
- Put acceptance evidence, limitations and remaining work in the PR. Update `REWYND_STATUS.md` when verified status changes.
- Do not claim Omen, payments, streaming, original skins or visual/native acceptance without independent evidence.

## AI-to-AI handoff

Use GitHub Issues for tasks and open questions, and Pull Requests for code handoff. A handoff must include:

- exact build(s) and feature(s) changed;
- files and decisions involved;
- commands/tests run and their result;
- native/runtime evidence when applicable;
- known failures and the next concrete action.

For a new task, an AI should pull the latest `main`, read the relevant Issue/PR discussion, and continue from that recorded state. Do not maintain a second hidden copy of project decisions.

## Validation commands

```bash
npm ci
npm run build
npm --prefix engine/backend ci
npm --prefix engine/backend test
npm --prefix launcher ci
cd launcher && node --test engine/*.test.cjs
```

Local native acceptance may additionally require the full season package, Wine/runtime configuration and an interactive client/server. Record that evidence separately from automated tests.
