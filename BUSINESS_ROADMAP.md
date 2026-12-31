# Rewynd Business, Marketing and Monetization Roadmap

Status: working strategy, 31 December 2026. This is a product/business plan, not legal advice or a promise that every item is already implemented. The authoritative technical workstreams are in [AGENT_BRIDGE.md](AGENT_BRIDGE.md).

## 1. Business thesis

Rewynd can become a premium revival platform for people who want the real game experience on Mac, Windows and Chrome.

The product is not a lightweight browser arena. The arena should not exist in the product. The value is:

1. Real client/server gameplay and progression.
2. A polished Mac/Windows launcher with simple season management.
3. A real local Engine where the device supports it.
4. The same real Engine in Chrome through a local helper or GPU streaming.
5. Storage-efficient seasons, full locker/cosmetics, and social/competitive features.

The local desktop experience must remain useful for free. Paid features should fund convenience and infrastructure, not sell power or make the base game artificially worse.

## 2. Principles that protect the business

- **Independent brand.** Rewynd is not Epic, Fortnite, Retrac or FMod. No “official,” “endorsed by,” or confusingly similar branding.
- **Real evidence.** Never advertise native Unreal-on-Mac, browser-native Unreal, guaranteed school-WiFi access, or a particular remote GPU unless it is actually provided and measured.
- **Local first.** Free local play is the trust anchor. Cloud is optional.
- **No pay-to-win.** Paid items cannot change damage, speed, matchmaking rank or competitive fairness.
- **No sales before readiness.** Do not charge for an actual streamed match, automatic season downloads or social features until they work end to end.
- **Own the service.** Use Rewynd accounts/backend/game servers. Do not quietly depend on Epic/Re:Tilted infrastructure.
- **Respect third-party rights.** Public installers/manifests are not automatically open source or permission to operate a third-party service.

## 3. Marketing without unnecessary legal/IP exposure

“Low attention” must not mean hiding infringement. It means reducing avoidable trademark/asset exposure while building a legitimate independent product.

### Public surface

- Use the academic/study workspace as the default public surface, with a specific documented action to enter the application.
- Keep Fortnite/Epic/Re:Tilted/FMod names out of public title tags, metadata, sitemap, screenshots and marketing copy unless an accurate integration/provenance note is necessary.
- Do not put copyrighted key art, Epic logos, Fortnite fonts, official season cards or other protected assets on the public academic page.
- Use original Rewynd artwork, typography, iconography and copy.
- Keep product routes understandable and accessible. Do not use the academic design to bypass a school’s acceptable-use policy or claim a network is unblocked.
- Provide an honest access/connection guide, including TURN/WebSocket limitations and desktop alternatives.

### Marketing language

Use:
- “Real revival Engine.”
- “Mac and Windows.”
- “Local play, optional cloud play.”
- “Season library with shared downloads.”
- “Independent community project.”

Avoid until true/authorized:
- “Fortnite in every browser.”
- “Native Fortnite on Mac.”
- “Unblocked everywhere.”
- “Official Epic files.”
- “Retrac-powered,” “FMod-powered,” or “powered by Re:Tilted.”
- “The full Chapter 2 Season 4 game on every device.”

### Community-first distribution

1. Closed waitlist and small invite batches.
2. Short development videos showing actual gameplay, settings and benchmarks.
3. Community Discord/community hub with clear rules and no misleading download mirrors.
4. Invite referral only after account/security and anti-abuse systems exist.
5. Creators receive early test access, not claims that cloud exists if it does not.
6. Publish useful technical posts about Wine/DXMT performance, storage savings and real GPU streaming. Technical credibility is safer than broad trademark-heavy advertising.
7. Do not run broad search ads containing Epic/Fortnite trademarks without legal review.

### Asset and code provenance

Maintain a provenance file for external code, game files, manifests, assets and APIs. Record URL, author, license, downloaded SHA-256 and permitted use.

- Retrac: request written permission before production use of its channel/mirror or redistribution. If permission is unavailable, offer the official installer link or use our own authorized manifests/CDN.
- FMod: do not use historical/untrusted binaries. No current official safe installer was verified. The fake-FMod launcher and `Redir.dll` are not valid sources.
- Epic/game builds: permission from Retrac would not grant Epic’s proprietary asset rights. Seek legal counsel on distribution versus user-supplied builds.
- Open-source dependencies: preserve licenses and source obligations. Avoid unknown binaries.
- Preserve third-party licenses in releases and document unsigned installers until signing is available.

### Legal/operational setup before paid launch

- Entity, ownership and contributor agreements.
- Terms of Service, Privacy Policy, refund/cancellation policy and acceptable-use rules.
- Copyright/DMCA contact and takedown process.
- Age/payment requirements; no child-targeted payment flow.
- Privacy/data retention schedule and account deletion.
- Payment processor, taxes, receipts and fraud controls.
- Security review for localhost bridge, session broker and backend.
- Professional legal review of game-file distribution, custom cosmetics and public marketing.

## 4. Feature roadmap

### Foundation: must be excellent

- Real Engine lobby, match, movement, landing and interactive gameplay.
- Smooth Mac defaults, understandable graphics presets, FOV where the client permits it.
- One-click Mac install; first-class Windows install.
- Clear “Chapter · Season · build” labels.
- Shared content-addressed chunks, resume, verification, repair, selective seasons and cleanup.
- Automatic login/season selection where supported, with honest readiness signals.
- Real local matchmaking and bots.

### Social and progression

- Persistent profiles, career XP, challenges and rewards.
- Parties/squads, friends, invites and private matches.
- Arena points, tournaments and leaderboards.
- Custom Battle Pass progression using original reward tracks.
- Locker loadouts, style variants and original custom cosmetics.
- Moderation, reporting, bans and anti-abuse.

### Platform

- Secure localhost/Chrome bridge for local play.
- Real WebRTC cloud play plus WebSocket fallback on restrictive networks.
- Per-session isolation, expiry, cancellation, recovery and usage metering.
- Cloud saves and cross-device settings when accounts are ready.
- Capability metadata for future seasons beyond Chapter 2 Season 4.

### Do not build too early

- A generic browser battle game.
- Loot boxes or pay-to-win boosts.
- Complex creator economy before users exist.
- Large cloud fleet before one real streamed match is proven.
- Custom cosmetics sold as Epic-owned assets.
- Unlimited cloud subscriptions without measured margins.

## 5. Monetization model

### A. Rewynd Local — free

- Desktop launcher and local backend.
- One-click setup and graphics profiles.
- Season library and shared chunk cache.
- Local multiplayer/bots and core progression when implemented.
- Core locker and user-supplied local builds where supported.

Purpose: user trust, zero-cloud-cost usage, and a reason the product remains useful when no GPU node is available.

### B. Rewynd Cloud — paid convenience

Proposed experiments, not live pricing:

| Plan | Hypothesis | Included value |
| --- | --- | --- |
| Trial | Free, limited by device/account | Short real-Engine streamed session, adaptive quality, no card required |
| Starter | $9.99/month | 4 cloud hours/month, queue priority, cloud saves, priority support |
| Plus | $19.99/month | 12 cloud hours/month, HD/60 FPS options, more concurrent social features |
| Extra time | $1.25–$1.75/hour target | Pay-as-you-go time after plan allowance |

Pricing must be validated against measured cost. Do not offer unlimited cloud play without a fair-use/cost model. Meter seconds, stop idle sessions, and show remaining time before joining.

### C. Original cosmetics/supporter packs

- Founder supporter pack, target $5–$8, containing original banners, launcher themes, noncompetitive cosmetics and early customization features.
- Original Battle Pass track only after progression works; include a free track.
- Supporter tier may include cloud time, never both unlimited time and unlimited cosmetics without unit economics.
- Do not sell Epic’s proprietary catalog. Official catalog items remain usable in the real game as implemented, not merchandise.

### D. Hosted social/private servers

- Optional hosted parties/private matches when capacity exists.
- Charge for hosting convenience, regions and persistence—not basic party functionality.
- Use quotas, idle shutdown and resource limits.

### E. Future revenue

- Managed groups/clubs and tournament operations.
- Original cosmetic designer/creator revenue share.
- Hosted tournament tools for communities.
- Enterprise/community licenses if real demand exists.

Do not add all of these at once. Start with Local + Cloud Starter + original supporter pack.

## 6. Cloud unit economics

At 16 Mbps, one streamed hour is approximately:

```
16 megabits/sec × 3600 sec ÷ 8 = 7,200 MB ≈ 7.2 GB/hour
```

At 8 Mbps it is approximately 3.6 GB/hour.

For each region and host, measure:

```
Cost/hour = (GPU host hourly cost × host utilization factor)
          + (cloud egress $/GB × streamed GB/hour)
          + control plane + storage + support + payment fees
```

Example scenario only, not a vendor quote:

- Host: $0.70/hour.
- Stream: 7.2 GB/hour at $0.08/GB = $0.576/hour.
- Indicative infrastructure cost: $1.276/hour before support/payment/overhead.

At 12 Starter hours or heavy Plus use, costs become substantial. Therefore:

1. Measure actual GPU and egress costs in each region.
2. Cap bitrate appropriately for the connection while preserving quality.
3. Stop idle sessions quickly and make idle shutdown behavior clear.
4. Prefer owned/discounted GPUs only after utilization justifies them.
5. Require cloud gross margin >45% at expected usage, with a goal of <35% infrastructure cost per dollar revenue.
6. Keep the trial small and deter account abuse without collecting unnecessary personal data.

## 7. Phased business rollout

### Phase 0 — Proof, current

- Real local match and real client.
- Smooth Mac preset and launcher redesign.
- Academic web access and real cloud runner.
- Shared downloader architecture.

Exit gate: interactive local match, verified landing/gameplay, one actual GPU-hosted browser match, clean build/tests, current installers.

### Phase 1 — Private alpha

- 25–50 invited users.
- Local play free.
- Manual cloud session setup and limited support hours.
- Collect FPS, join success, latency, storage and crash data.
- No paid cloud plan until real streamed play is proven.

Exit gate: 95% successful local launches; >90% successful streamed joins in test population; no critical data loss.

### Phase 2 — Closed beta

- 250–500 users.
- Cloud trial and metered sessions.
- Shared season downloads and automatic repair.
- Social/progression vertical slices.
- Founder supporter pack if original content is ready.

Exit gate: launch success >97%, join success >95%, manageable support burden, documented cloud costs.

### Phase 3 — Paid cloud beta

- Start Starter/Plus pricing experiments.
- Add billing, entitlements, usage metering, cancellation/refunds.
- Add regional nodes only when utilization justifies them.
- Maintain free local experience.

Exit gate: positive unit contribution after payment fees and expected cloud usage; acceptable support/cancellation rates.

### Phase 4 — Expansion

- Additional seasons beyond Chapter 2 Season 4 when capability data and download sizes are known.
- Parties, Arena/tournaments, Battle Pass and custom cosmetics in real vertical slices.
- Private hosted matches.

### Phase 5 — Scale

- Capacity planning, regions, redundancy, moderation and incident response.
- Creator/community programs if they serve the core game.
- Enterprise/community offerings if demand is validated.

## 8. Marketing funnel and metrics

Track:
- Waitlist → install → first real match.
- Install success by OS/chip.
- Time to first match.
- Real FPS/frame-time and stream latency.
- Season download size saved through cache reuse.
- Crash-free sessions and resume/repair success.
- Cloud trial → paid conversion, played hours and contribution margin.
- Retention at 7/30 days.
- Support tickets per 100 sessions.

Do not optimize page views at the expense of game success. The core metric is **successful real matches per user per week**.

## 9. Immediate backlog

- [ ] Remove arena callers/assets and ensure desktop Play opens the real Engine.
- [ ] Complete the WPF Mac-style redesign and clear season labels.
- [ ] Test Smooth Mac on a fresh launch and record frame-time/FPS evidence.
- [ ] Complete season download UI, storage accounting and cache cleanup.
- [ ] Obtain or design around Retrac permission requirements; keep FMod out until safe sources exist.
- [ ] Run one real GPU-hosted browser match and benchmark it.
- [ ] Build the local Chrome bridge with strict security.
- [ ] Finish local match movement/interaction verification.
- [ ] Implement social/progression features behind real backend tests.
- [ ] Validate pricing with a small invited user group before enabling payments.

## 10. Decision rules

- If a real local client works well, do not force cloud on that user.
- If a season duplicates hundreds of gigabytes, stop and fix cache/materialization before adding more.
- If cloud margins are poor, limit hours rather than degrade the game silently.
- If permission for a third-party channel cannot be obtained, do not ship unauthorized production dependency.
- If a feature is not implemented, label it as planned and never show fake progress.
- If the public site must change to remain compliant, keep the local desktop launcher usable and all source/releases synchronized on GitHub.
