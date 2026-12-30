# School access, stealth and staying up

Rewynd is built to be quiet on school networks and hard to lose. Nothing here is a guarantee —
filters and device policies change — but these are the concrete measures already in the build and
the playbook if a school blocks the main URL.

## Built-in stealth

- **Neutral surface**: the page title is `Rewynd — Interactive Archive`, the icon is an abstract
  lime rewind mark, and the hero copy talks about “eras” and an “archive.” Game words live mostly
  inside the arena and further down the page.
- **PWA install**: after one full visit the service worker (`public/sw.js`) precaches the shell,
  scripts, fonts, all 15 maps and all 15 outfits. Installed, it opens with no network request.
- **Zero third-party requests**: fonts are bundled (`@fontsource`), maps/outfits are local, audio is
  synthesised with WebAudio. Nothing calls a CDN, analytics service or ad network.
- **Focus Mode**: `~` (backtick) swaps the arena for a convincing study note, pauses the match and
  changes the window title to `Rewynd Academic Archive — …`. `Esc` closes it. When the tab/window
  loses focus the game pauses and opens the note; closing the note resumes the match.
- **Cheap to load**: the site is a few MB static files on GitHub Pages; the full first load also
  caches the map/outfit art in the background.
- **Relative paths**: the build uses `base: './'`, so the same `dist/` works at a domain root, a
  project sub-path or any mirror.

## Before class (2 minutes at home)

1. Open <https://adiwaddy.github.io/rewynd-archive/> and wait for the era map and locker to appear.
2. Install it as an app: Chrome/Edge address-bar install icon, or Safari **Share → Add to Home
   Screen** (Mac: **File → Add to Dock**).
3. Open the installed app once to confirm the arena starts without a network connection.
4. Optional: copy your callsign/era link. Direct links like `?era=4&play=1` launch straight into a
   match (the launcher uses this too).

## If a school blocks GitHub Pages (`github.io`)

The whole site is static and can be mirrored in under five minutes. Rebuild or reuse `dist/` from
the repository; all paths are relative.

| Host | Steps | Catch |
| --- | --- | --- |
| **Cloudflare Pages** | Dashboard → Workers & Pages → Create → Pages → Connect to Git → `adiwaddy/rewynd-archive`; build command `npm run build`, output `dist` | Needs a Cloudflare account; gives a free `*.pages.dev` URL |
| **Netlify** | Add new site → Import from Git → `adiwaddy/rewynd-archive`; build `npm run build`, publish `dist` | Free `*.netlify.app` URL |
| **Vercel** | Import `adiwaddy/rewynd-archive`; framework Vite, output `dist` | Free `*.vercel.app` URL |
| **Another GitHub account / org** | Fork the repo and enable Pages the same way | New `username.github.io/<repo>/` URL |
| **Any static host / USB** | Upload `dist/` anywhere; run `python3 -m http.server` on a laptop for a local hotspot | Only helps on the same network |

Because the site hard-codes a few absolute URLs (download buttons, `robots.txt` sitemap), a mirror
still works; only desktop-download buttons continue to point at the GitHub Release. The game, PWA
and Focus Mode do not depend on the host.

Quick mirror without Git integration (example with Wrangler):

```bash
npm run build
npx wrangler pages deploy dist --project-name rewynd-archive
```

## What is deliberately *not* hidden

- The word “battle royale,” island map art and the outfit renders make the theme obvious to anyone
  looking at the page. Hiding the theme further would hurt the experience; the stealth is aimed at
  URL/title/filters and a teacher glancing at the screen.
- Release downloads come from `github.com` / `objects.githubusercontent.com`; if a school blocks
  those, downloads will not work there but the web game will.
- The installers are unsigned, so macOS Gatekeeper / Windows SmartScreen may show a warning.

## If something gets blocked or taken down

- The repo is static: move `dist/` to another host (above), or buy a short custom domain and point
  it at Pages/Cloudflare.
- The game is fully client-side; there is no server to ban or overload.
- Renaming: the brand string lives in `Brand.tsx`, `index.html`, `manifest.webmanifest`, and the
  launcher. Changing it does not touch gameplay.
- Keep a local copy of `dist/` and the release installers so the game survives any host outage.
