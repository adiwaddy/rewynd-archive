# Web access and restrictive networks

The Rewynd website opens directly on the real season/download experience. There is no keyword,
account, saved-access flag, or login wall. The optional Study view keeps notes and a checklist locally;
it is not access control, a legal safe harbour or a guarantee that a network will allow the site.

## Public entry flow

1. Open the site root. The public experience appears without waiting for remote season metadata.
2. Choose **Study** only if you want the notes/checklist workspace. **Open Rewynd**, **Rewynd home**, or
   **Shift+R** outside a text field returns to the public site.
3. Choose packaged era 12 (`12.61` / `CL-13498980`) or era 14 (`14.60` / `CL-14786821`), then Download/Play or Locker.
   Other eras are Reference only · Not packaged, but an exact already-installed build can still open locally. An explicit
   GPU stream requires an available remote runner. No cloud availability is promised.

Direct session links containing `?play=1` or `?autoplay=1` open the same real Engine connector for
launcher/deep-link compatibility. Merely loading or revisiting the public site does not start local Play
or allocate a GPU session; those actions happen only when requested.

The site and manifest use normal public metadata, `index, follow`, and a `robots.txt` that allows crawling.
Static JavaScript and files under `public/` remain publicly addressable. Search engines, network policy
and takedown processes are outside the app's control. Review imagery and third-party provenance before publishing.

## Loading and offline behaviour

- The public experience and optional Study view share the same app shell; neither needs an account or unlock.
- Core fonts and season art are served with the site rather than loaded from a font or art CDN.
- The service worker caches the built HTML, JS and CSS shell. Season art is cached when requested,
  so a first visit does not download every map and outfit in the background.
- Offline availability is limited to content that has actually been cached, and depends on browser,
  storage and device policy. A first successful connection is required.
- Local Play can work after the complete selected season is installed; GPU runner allocation and streaming always need working cloud connectivity.

Study notes and checklist state use separate local browser keys and are not sent to CloudPlay. Before
relying on offline study access, open the workspace once and test it on the same device and browser profile.

## Network requirements

| Feature | Required connectivity |
| --- | --- |
| Study workspace | HTTPS to the static site host; cached notes/workspace content may then work offline. |
| Local Engine status and Play | Loopback access to an approved Rewynd Launcher plus the complete selected season package; browser/launcher pairing may also need OS protocol permission. |
| Cloud session allocation/status | HTTPS to the configured Supabase RPC endpoints; WebSocket access improves session updates but polling remains available. |
| Real-engine cloud stream | An available GPU runner plus reachable HTTPS signaling and WebRTC/stream endpoints. Restrictive networks may need a correctly configured TURN service, preferably over TLS/443. |
| Desktop downloads | HTTPS to GitHub's release/download hosts unless those URLs are moved. |

If Supabase, WebSockets, WebRTC or the stream host is blocked, GPU CloudPlay cannot work. Local real-Engine
play is a separate path and still requires an approved launcher and its full season package. No front-end
change can promise network access. Service workers also require a secure context (HTTPS, or localhost during development).

## If the static host is blocked

The same `dist/` directory can be hosted on Cloudflare Pages, Netlify, Vercel, another GitHub Pages
repository or another static host. `vite.config.ts` uses `base: './'`, so root and sub-path deployments
both work. Desktop release links remain absolute and can be moved separately.

A mirror changes the static host only. It does not remove cloud/TURN requirements, grant permission
to use a network or make trademark concerns disappear. Follow the network owner's rules and ask the
network administrator about allowed hosts where appropriate. This project does not host a proxy,
VPN, DNS tunnel or other circumvention service.

Do not add a restrictive `X-Robots-Tag` or authentication rule to the public HTML response. Keep a local
copy of `dist/` and the desktop installers for recovery, and test every deployment rather than claiming a
site is permanently "unblocked."
