# Working on Rewynd

## Shared repository

Clone the same project used by the team:

```bash
git clone https://github.com/adiwaddy/rewyndfn.git
cd rewyndfn
```

This includes the website, launcher, Engine source/runtime mirror, backend, game data, assets, tests and research. Large compiled installers and the Engine distribution are attached to [GitHub Releases](https://github.com/adiwaddy/rewyndfn/releases). Full Fortnite installations are downloaded through the launcher's verified installer rather than committed to Git.

## One-time setup

Requirements: Node 22+, npm 10+, Git. Native Engine development also needs its Windows/.NET or configured Wine environment.

```bash
npm ci
npm --prefix engine/backend ci
npm --prefix launcher ci
```

Run the web app with `npm run dev`. Launcher development uses `npm --prefix launcher start`; the backend starts with `npm --prefix engine/backend start` after its local data configuration is supplied.

Never commit `.env`, local account databases, private access/signing keys, `node_modules`, Wine prefixes or generated release folders. Public browser configuration in `.env.production` is intentionally different from private local secrets.

## Editing and handoff

1. `git pull --ff-only origin main`
2. Create a branch such as `partner/locker-acceptance`.
3. Make focused changes and run the checks in `AGENTS.md`.
4. Commit, push the branch, and open a pull request into `main`.
5. Record verified results and unfinished limitations in the PR. Update `REWYND_STATUS.md` when acceptance changes.

Use Issues to assign tasks and communicate between human collaborators and AI agents. A PR is the handoff boundary: it contains the code, tests, evidence and review history, so another AI can continue without relying on one computer's chat history.

## Required checks

```bash
npm run build
npm --prefix engine/backend test
cd launcher && node --test engine/*.test.cjs
```

Native claims require native acceptance on the exact build; automated tests alone are not enough.
