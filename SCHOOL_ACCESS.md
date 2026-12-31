# Web access and restrictive networks

Rewynd opens on a useful study workspace instead of showing the full game site immediately. Notes and
a study checklist work locally before unlock. This is a presentation and discoverability measure,
**not access control, a legal safe harbour or a guarantee that a network will allow the site**.

## Default access flow

1. Open the site and select **Session access**, or press **Shift+R** outside a text field.
2. Read the connection notes and type the instruction word shown there (`OPEN`). It is not a secret
   or a password.
3. Select **Unlock web access**. The full experience loads on demand and continues to CloudPlay.
4. CloudPlay allocates a real remote GPU session for the full Rewynd Engine and streams it into Chrome.
   If no cloud session is available, there is no lightweight browser-arena substitute.

The choice is stored in `localStorage` when the browser permits it. Choose **Index** in the unlocked
site header to clear that choice and return to the study workspace. Direct session links containing
`?play=1` or `?autoplay=1` open the same CloudPlay flow for launcher/deep-link compatibility.
A saved unlock does not start a new cloud session on every reload; allocation happens on the unlock
action or when the user selects CloudPlay.

The workspace uses neutral page/manifest metadata, `noindex, nofollow, noarchive`, and a `robots.txt`
that asks crawlers not to index the site. Search engines and takedown processes are outside the app's
control. Static JavaScript and files under `public/` remain addressable if someone knows their URLs;
review their names, imagery and third-party provenance before publishing. Do not describe the unlock
as private hosting or authentication.

## Loading and offline behaviour

- The full experience is a lazy chunk: its marketing and CloudPlay UI are not rendered on the locked page.
- Core fonts and era art are served with the site rather than loaded from a font or art CDN.
- The service worker caches the built HTML, JS and CSS shell. Era art and the unlocked chunk are cached
  when requested, so a first visit does not download every map and outfit in the background.
- Offline availability is limited to content that has actually been cached, and depends on browser,
  storage and device policy. A first successful connection is required.
- Live Engine play is never offline: runner allocation and the stream require working cloud connectivity.

Study notes and checklist state use separate local browser keys and are not sent to CloudPlay. Before
relying on offline study access, open the workspace once and test it on the same device and browser profile.

## Network requirements

| Feature | Required connectivity |
| --- | --- |
| Study workspace | HTTPS to the static site host; cached notes/workspace content may then work offline. |
| Cloud session allocation/status | HTTPS to the configured Supabase RPC endpoints; WebSocket access improves session updates but polling remains available. |
| Real-engine cloud stream | An available GPU runner plus reachable HTTPS signaling and WebRTC/stream endpoints. Restrictive networks may need a correctly configured TURN service, preferably over TLS/443. |
| Desktop downloads | HTTPS to GitHub's release/download hosts unless those URLs are moved. |

If Supabase, WebSockets, WebRTC or the stream host is blocked, CloudPlay cannot work. There is no local
website play path, and no front-end change can promise otherwise. Service workers also require a secure
context (HTTPS, or localhost during development).

## If the static host is blocked

The same `dist/` directory can be hosted on Cloudflare Pages, Netlify, Vercel, another GitHub Pages
repository or another static host. `vite.config.ts` uses `base: './'`, so root and sub-path deployments
both work. Desktop release links remain absolute and can be moved separately.

A mirror changes the static host only. It does not remove cloud/TURN requirements, grant permission
to use a network or make trademark concerns disappear. Follow the network owner's rules and ask the
network administrator about allowed hosts where appropriate. This project does not host a proxy,
VPN, DNS tunnel or other circumvention service.

For hosts that support response headers, also send `X-Robots-Tag: noindex, nofollow, noarchive` on the
HTML response. Keep a local copy of `dist/` and the desktop installers for recovery, and test every
deployment rather than claiming a site is permanently "unblocked."
