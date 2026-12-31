# Deploying Rewynd

Target: a neutral public GitHub repository **`adiwaddy/rewynd-archive`**, live at
<https://adiwaddy.github.io/rewynd-archive/>, with installers attached to a GitHub Release so the
site repository stays small (the DMGs are larger than GitHub's 100 MB per-file limit for normal git).

## 1. Build everything

```bash
cd "/Users/adrienreza/ar company inc/fn web"
npm install
npm run build

# Launcher installers (see launcher/README.md for details and caveats)
npm --prefix launcher install
npm --prefix launcher run dist:mac
npm --prefix launcher run dist:win
```

Expected artifacts in `launcher/release/`:

| Artifact | Public name |
| --- | --- |
| `Rewynd-1.1.0-arm64.dmg` | `Rewynd-1.1.0-arm64.dmg` |
| `Rewynd-1.1.0-x64.dmg` | `Rewynd-1.1.0-x64.dmg` |
| `Rewynd-Setup-1.1.0.exe` | `Rewynd-Setup-1.1.0.exe` |
| `Rewynd-1.1.0-win-x64.zip` | copy/rename to `Rewynd-Windows-1.1.0.zip` |
| `SHA256SUMS.txt` | generated checksums (see below) |

Generate checksums and keep a copy in the site:

```bash
cp launcher/release/Rewynd-1.1.0-win-x64.zip launcher/release/Rewynd-Windows-1.1.0.zip
(
  cd launcher/release
  shasum -a 256 Rewynd-1.1.0-arm64.dmg Rewynd-1.1.0-x64.dmg Rewynd-Setup-1.1.0.exe Rewynd-Windows-1.1.0.zip > SHA256SUMS.txt
)
(
  cd engine
  shasum -a 256 Rewynd-Engine-1.1.0.zip
) >> launcher/release/SHA256SUMS.txt
cp launcher/release/SHA256SUMS.txt public/downloads/SHA256SUMS.txt
npm run verify:release
```

The Engine ZIP is included in the same five-artifact manifest. Its SHA-256 must also match `PACKAGE_SHA` in both Mac installer copies and `ENGINE_PACKAGE_SHA` in `launcher/main.cjs`; `verify:release` checks those pins and fails on any mismatch.

## 2. Create the public repository and push

The GitHub CLI is already authenticated as `adiwaddy`.

```bash
cd "/Users/adrienreza/ar company inc/fn web"
git init -b main
git add .
git commit -m "Rewynd 1.1.0 — archive, real Engine CloudPlay and desktop launcher"
gh repo create adiwaddy/rewynd-archive --public --source=. --remote=origin --push
```

`.gitignore` excludes `node_modules/`, `dist/`, `launcher/node_modules/`, `launcher/release/` and
`launcher/game/`, so the repository is source-only and small.

## 3. Enable GitHub Pages (Actions workflow)

The workflow at `.github/workflows/deploy.yml` builds the site and deploys `dist/` whenever `main`
is pushed. Enable Pages with workflow builds:

```bash
gh api -X POST repos/adiwaddy/rewynd-archive/pages -f build_type=workflow
# if the pages site already exists, use:
# gh api -X PUT repos/adiwaddy/rewynd-archive/pages -f build_type=workflow
```

Then push (or re-run the workflow):

```bash
git push
gh run watch
```

Live URL: <https://adiwaddy.github.io/rewynd-archive/>

> If Pages refuses to enable from the API, open **Settings → Pages** in the repository and set
> **Source** to **GitHub Actions**, then re-run the `Deploy Rewynd to GitHub Pages` workflow.

Manual fallback (no Actions): build locally, push `dist/` to a `gh-pages` branch and set
**Source → Deploy from a branch → `gh-pages` / root**. Keep `.nojekyll` in the output (Vite copies
`public/.nojekyll` into `dist/`).

## 4. Publish the release assets

Create tag `v1.1.0` and attach the installers and checksums:

```bash
cd "/Users/adrienreza/ar company inc/fn web"
gh release create v1.1.0 \
  "launcher/release/Rewynd-1.1.0-arm64.dmg" \
  "launcher/release/Rewynd-1.1.0-x64.dmg" \
  "launcher/release/Rewynd-Setup-1.1.0.exe" \
  "launcher/release/Rewynd-Windows-1.1.0.zip" \
  "engine/Rewynd-Engine-1.1.0.zip" \
  "public/downloads/SHA256SUMS.txt" \
  "public/downloads/install-mac.sh" \
  --repo adiwaddy/rewynd-archive \
  --title "Rewynd 1.1.0" \
  --notes "Rewynd 1.1.0 — fifteen eras, Focus Mode, and the Rewynd Launcher for macOS (Apple silicon + Intel) and Windows."
```

The site links use the stable asset URL pattern:

```
https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/<filename>
```

Verify each link with `curl -sIL` and confirm all return `200`.

## 5. Post-deploy verification

```bash
npm run verify:release -- --remote
curl -sI https://adiwaddy.github.io/rewynd-archive/ | head -5
curl -s https://adiwaddy.github.io/rewynd-archive/robots.txt
curl -sI https://adiwaddy.github.io/rewynd-archive/sw.js | head -3
```

Open the live URL and check:
- the real website appears by default with no account, keyword, saved-access flag, or metadata delay,
- **Study** opens the optional notes/checklist workspace; **Open Rewynd** or **Shift+R** returns to the public site,
- local notes and checklist actions persist without an account,
- Home → Season → Download/Play → Locker describes one full-season install at a time,
- era 12 shows `12.61 / CL-13498980`, era 14 shows `14.60 / CL-14786821`, and every other era is Reference only with no full-season download; exact installed builds still offer local Play,
- direct `?play=1` and site play actions open the same real Engine connector; no Battleworld or web-arena route exists,
- local Play uses the installed real build; explicit GPU fallback allocates only when a runner is available, otherwise offers retry/close,
- Battle Royale, Arena and tournament copy follows real build capabilities; Thanos is never presented as playable without exact Engine support,
- `~` opens Focus Mode and `Esc` closes it; ending a CloudPlay session remains a separate action,
- all four download buttons resolve to the release assets,
- cached content works offline only after it has been loaded in that browser.

Also review `SCHOOL_ACCESS.md`. Cloud play requires configured Supabase access, an available runner and
reachable stream/WebRTC (and, where needed, TURN) endpoints; the study workspace does not change those
requirements. Do not add an `X-Robots-Tag: noindex` header or an HTML login rule to the public site.

## 6. Optional mirrors for school access

If the static host is blocked, the same `dist/` folder can be deployed unchanged to
Cloudflare Pages, Netlify or Vercel (static, no routing rules needed), subject to the network owner's
rules. This is ordinary static hosting, not a proxy or circumvention service. The site uses relative
asset paths (`base: './'`), so it runs at a domain root or any sub-path. Update the single
`RELEASE`/`DOWNLOAD_BASE` constants in `src/components/LauncherSection.tsx` and
`launcher/renderer/app.js` only if you change release hosts. See `SCHOOL_ACCESS.md`.

## Updating a release

1. Bump `version` in `package.json` and `launcher/package.json`.
2. Rebuild site and launchers.
3. Update the `RELEASE` URL constants (`v1.1.0` → new tag) in `LauncherSection.tsx`, `App.tsx` footer and `launcher/renderer/app.js`.
4. Commit, push, then `gh release create vX.Y.Z …`.
