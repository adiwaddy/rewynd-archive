# Rewynd feature and monetization program

**Date:** 2026-12-31  
**Source audit:** working tree observed through `b7d7652`, including uncommitted parallel work
**Status:** proposed commercial program; durable cloud quota/allocation code exists in the working tree, but no paid feature, payment processor, deployed migration, or GPU-host end-to-end proof is established by this document

This is the actionable feature/pricing backlog behind `BUSINESS_ROADMAP.md`. The current commercial hypothesis is a **free daily cloud allowance**, one **Plus subscription**, a one-time **Locker Upgrade**, and original custom-skin sales. There is still only one subscription tier. The locker/custom-skin products are proposed monetization, not implemented AI, payment, asset-generation, or legal-clearance claims. Starter plans and unrelated supporter packs remain later experiments rather than additional launch tiers. Implementation claims here are time-stamped evidence, not promises about other lanes' eventual commits.

## 1. Decisions

1. **The real Rewynd Engine is the only game.** The Three.js arena, its local career system, and its fallback callers should be removed rather than renamed. A lightweight browser game must not become the product again.
2. **Local desktop play is free and complete.** Mac and Windows get the real Engine, local matchmaking, the verified 1.8 match, career, locker, graphics profiles, and storage tools without a subscription. Existing installed local builds remain usable without cloud entitlement checks.
3. **Browser play is real Engine access, not a browser substitute.** Offer the existing cloud runner after real GPU-host validation; add the local helper as a second real-Engine path. CloudPlay must never silently fall back to the arena.
4. **Prove before charging.** Do not take payment until there is a real streamed match, measured live-session/egress metering, authenticated entitlements, a cancellation/refund policy, and asset/trademark review. Migration 0003 adds authenticated quota reservations and settlement in source, but it is not deployed or a sellable service yet.
5. **Do not sell Epic's items or imply ownership.** Sell convenience and infrastructure, not Epic cosmetics, V-Bucks, or proprietary downloads. Any custom reward must be Rewynd-owned and technically supported by the selected build.
6. **Capabilities are per build and per verification.** A party route or asset existing in the backend does not prove a feature works in Chapter 1 build 1.8. Unknown eras are unavailable until explicitly described, downloaded, and verified.
7. **No pay-to-win.** XP rates, matchmaking rank, opponent selection, bot difficulty, teams, FOV, graphics settings, and competitive rewards must be identical between free and paid players. Paid cosmetics have no stat effects; cloud queue priority is a convenience, never an in-match advantage.

## 2. Implemented reality

The following labels are used throughout:

- **Proven:** demonstrated in the current product or covered by local tests; platform limits are stated.
- **Implemented, not proven here:** source exists, but this audit did not establish a real-device/live-match proof.
- **Proposed:** integration work still required.

| Area | Current reality | Product implication |
| --- | --- | --- |
| Current real match | **Proven in the bridge:** Chapter 1 build 1.8, real backend, matchmaking, one human + 50 bots. | Keep this as the compatibility anchor while adding social and persistent features. |
| Desktop | Electron launcher recognizes macOS and Windows for real Engine status/launch. Mac install is automated through Wine; Windows now has a pinned, resumable, signed-file-verified one-click Engine setup in source and mocked tests. Three graphics presets exist, but this audit did not establish a real Windows-device run. | Keep both platforms first-class in UX and tests; complete Windows-device setup verification rather than claiming native Mac or proven Windows parity. |
| Local helper | **Implemented, not proven here:** uncommitted LOCAL-lane `local-bridge/` code provides origin-bound pairing, CSRF tokens, restricted status/install/play routes, and six passing mocked/local tests. | Integrate with the native approval UI and prove a browser-to-local real match; no arbitrary web commands or paths belong in this contract. |
| Cloud | A one-slot runner, Selkies lifecycle, private tokens, 16 Mbps default video, 128 kbps audio, WebSocket fallback, and mocked tests exist. Migration 0003 plus focused browser/runner changes add authenticated daily/Plus reservations, server-keyed device hashes, hard reservation TTL caps, and close-time settlement in source. | Real GPU-host E2E, production migration/RLS execution, measured egress/session costs, idempotent request replay, registration limits, and billing remain. The current `cloud_nodes.capacity` schema can be 1–8, but the runner itself is one Engine/desktop/session. |
| Website | CloudPlay uses real streamed Engine URLs. Parallel WEB changes in the observed tree delete `GameShell` and arena callers; those changes were not yet the committed baseline. | Finish and commit the removal, then re-audit production. There must be no lightweight fallback if cloud/local play is unavailable. |
| Backend parties/friends | Party, friend, XMPP, voice, bot-squad, and matchmaking code exists. Party invites/join/persistence are present; the capability catalog deliberately reports join confirmation false. | Extend and verify on the current build; do not rebuild an unrelated web party system. |
| Arena/tournaments | Arena scoring, tournament event definitions, MMR, entries, leaderboards, result deduplication, and admin controls exist. Capability metadata says Arena starts at Season 9 and tournaments require build 4072250+. | Current 1.8 cannot advertise these as working features. Use capability-gated UI and live-match tests. |
| Progression | Athena profile, career XP, challenges, quests, Battle Pass, rewards, and match reports exist. Results are keyed by match ID for idempotency. | Make rewards authoritative and test reconnect/retry behavior. Browser `localStorage` career points are not the real career. |
| Locker | Full outfit catalog, saved loadouts (build-gated), variants/styles, loadout logic, per-build custom-cosmetic metadata, `grantCustomLocker`, and WPF custom-pak install/remove code exist. Existing Omen/Retrac packs are curated/third-party foundations, not Rewynd ownership proof or paid products. There is no implemented paid Locker Upgrade or custom-skin entitlement ledger. | Reuse the build-gated pack/manifest path for one original avatar; do not sell existing Epic/Retrac/Omen assets or grant arbitrary user uploads. |
| AI custom skins | **Proposed only:** original avatar + AI-assisted texture/material generation, real-person consent, moderation, and signed Engine-compatible assets. Existing custom-pack code is not an AI generator, NSFW pipeline, or per-user asset service. | An AI image is not a game-ready skin. Prove original mesh/rig compatibility and generate-to-equip before charging. |
| Build capabilities | `/rewynd/api/capabilities[/build]` exposes registered eras and capability booleans. Unknown builds return `known: false`. | Expand to honest verification/provenance/download metadata. Existing booleans need not be treated as live-match evidence. |
| Downloads/storage | Retrac-compatible parsing, verified chunks, resume, content-addressed shared cache, resume locks, reflink/hardlink/copy materialization, cache stats, and temporary-file cleanup exist. | Integrate the UI and manage installed builds/cache by references; never auto-download every era. |
| Store/purchases | Engine purchase code is simulated/free or code-redeemed; checkout pages say no money changes hands. There is no real subscription processor. | Separate new billing from Engine currency. Never enable a card charge against the simulated purchase flow. |
| Security | Local account/token storage, scrypt passwords, signed package integrity, result validation, reports, bans, and some anti-cheat hooks exist. | Security is progressive. Do not advertise cheat-free competition or trusted custom-server results. |

### Immediate truth fixes

- Finish landing the parallel removal of `GameShell`, arena career, multiplayer room, and “offline arena” callers; re-audit the built site rather than treating deletions in a worktree as a release.
- Keep the arena out of the Electron package and stop describing the launcher as an offline vault for it.
- Replace claims such as “15 eras online,” “100% free forever,” and “5 sec to first drop” with availability-aware, measured language. Real downloads and cloud capacity are not guaranteed.
- Do not present the old arena's 24-player lobby, local ranks, Focus Mode, or points as real Engine functionality.
- Do not claim native Mac gameplay. The current Mac path uses Wine, and cloud capture uses an actual remote Windows/Wine desktop.
- Keep `BUSINESS_ROADMAP.md` aligned with the single-tier decision here when its pricing table is next edited; do not present all historical experiments as simultaneously approved products.

## 3. MVP and release gates

### MVP: “Real Engine, together, with progress”

The smallest useful commercial-ready core is:

1. Real Engine desktop on Mac and Windows; real Engine browser by cloud or consented local helper.
2. Two players can form a party, enter one current 1.8 match as teammates, and have bots fill the remaining lobby.
3. Server-verified match results update career XP and persistent rewards exactly once.
4. A player can equip a compatible locker loadout and keep it across restarts.
5. The UI tells the user which build, features, download size, install size, and compatibility status are real.
6. Basic performance presets and an honest storage manager work on both desktop platforms.
7. Cloud is either proven and metered or clearly marked unavailable. Payments stay disabled until the launch gates below pass.

Arena, tournaments, custom Battle Pass, original cosmetic rewards, and private-server conveniences can follow the MVP; they should not delay a reliable party match.

### Gates for any paid cloud launch

- A live GPU host completes a real match with video, audio, input, cleanup, and reconnect behavior.
- Windows host capacity is measured; no multi-session sharing of an interactive desktop.
- p95 startup, frame rate, bitrate, dropped frames, idle duration, egress bytes, and session cost are recorded.
- Quota allocation is authenticated, atomic, and idempotent. The browser cannot grant itself hours.
- Startup failures charge zero included minutes. Infrastructure failures grant a clearly reported time credit.
- Billing webhooks are idempotent; successful checkout never depends on the success-page redirect.
- Free local play remains unaffected by cloud downtime, quota exhaustion, cancellation, or payment refusal.
- Legal/provenance review covers Epic assets, third-party manifests/mirrors, trademarks, payment terms, privacy, and refunds.

## 4. Prioritized roadmap

### P0 — Product truth and real-Engine continuity

**Value:** eliminates the most damaging confusion and makes later work testable.

- Remove the lightweight arena and all fallback paths.
- Preserve local play through the real Engine even when the website or cloud is offline.
- Finish Windows install/launch integration and Mac current-build regression tests.
- Return truthful CloudPlay errors with two real options: retry cloud or use a locally installed Engine/helper.
- Add real-build capability status to the launcher and website; unknown builds are not playable by assumption.

**Exit criteria:** a clean checkout starts a real 1.8 match on Mac and Windows, while the website has no Three.js arena path and no misleading fallback claims.

### P1 — Parties/squads, Arena, tournaments, leaderboards

#### 1A. Parties and squads first

**Backend:** extend `services/party`, friend/XMPP, partyPlayerIds, session, and matchmaking code; use the existing persistent party store.

**Engine UI:** party roster, invite/invite code, join/leave, captain handoff, ready state, and a build-appropriate team selection.

**Website:** optional invite sharing and account status. A web link may open the native party flow, but the website must not maintain a separate lobby.

**Local bridge:** open the real Engine with a short-lived, single-use party invite; never accept arbitrary command-line arguments from the website.

**Acceptance tests:**

- Two signed-in accounts join the same party, enter the same 1.8 match, remain on the same team, and see 50 bots.
- Party privacy is enforced; an invite cannot be used twice or by a different account.
- Leader leaves, member leaves, reconnect, party restore, and cancel-queue do not orphan slots.
- Match join rejection does not cause duplicate members or a fake team assignment.
- Join confirmation stays hidden until implemented and tested.

#### 1B. Arena, scheduled tournaments, and leaderboards

**Backend:** use existing Arena Hype, tournament windows/scoring, MMR, result deduplication, and leaderboard stores. Publish only official-server results.

**Engine UI:** capability-gated Arena playlist, tournament schedule/details, points, division, and leaderboard.

**Website:** read-only schedules and leaderboards. Tournament creation stays behind authenticated admin roles.

**Local bridge:** none beyond opening the Engine.

**Acceptance tests:**

- Arena UI is hidden on 1.8 and enabled only on a tested compatible build.
- Tournament UI is hidden on 1.8 and enabled only after a compatible test event.
- Retrying `recordresults` does not double-award points, XP, Hype, or prizes.
- Official and custom matches are separated. Custom matches are unranked by default.
- Leaderboard ranking is computed on the server, with pagination and privacy opt-out.
- No paid entry, cash-prize tournament, or paid payout is enabled until a legal/payment review is complete.

### P2 — Career XP, challenges, custom Battle Pass, persistent rewards

**Value:** gives every match a purpose and supports long-term retention.

**Backend:** data-driven career/challenge definitions, server-side grants, idempotent match processing, entitlement ledger, and rollback-safe reward transactions.

**Engine UI:** career summary, challenge progress, Battle Pass levels/rewards, and a useful post-match breakdown.

**Website:** read-only progress, challenges, and reward history. No self-reported browser career data.

**Local bridge:** cache public art and optionally open the native career view; do not sign or invent progress.

**MVP reward loop:**

- Match completion grants XP once.
- Challenges update from authoritative match events.
- Level-up grants a persistent cosmetic or profile reward.
- The player can see why a reward was granted or why it did not apply.

**Custom Battle Pass design:**

- Free track for all players, with early access to meaningful cosmetics.
- Custom Battle Pass content is versioned per era; unsupported capabilities are hidden rather than granted invisibly.
- Paid rewards, when introduced, are original Rewynd rewards disclosed as part of the Locker Upgrade or Plus; custom AI skins are separate purchases. There is no V-Bucks purchase or separate premium Battle Pass tier.
- Existing Epic catalog items remain available through the existing local entitlement rules; they are not sold as Rewynd products.

### P3 — Locker loadouts, styles, and custom variants

**Value:** expression and persistence without affecting gameplay.

**Backend:** entitlement and saved-loadout records; styles include ownership, active variant, source, compatibility, and grant origin.

**Engine UI:** saved loadouts, searchable catalog, style selection, random-loadout behavior, and a useful unsupported-style explanation.

**Website:** catalog preview and shareable loadout (signed or server-side ID), never a separate cosmetic inventory.

**Local bridge:** cache art, verify downloaded custom assets, and preserve real profile data.

**Custom variant rules:**

- Rewynd-created variants are original art, an original profile theme, or a legal custom pak. Recoloring an existing proprietary item does not establish ownership.
- “OG” describes an era/style preference, not permission to sell Epic's OG skins. Original OG-inspired designs must be independently created rather than confusing copies. Existing Epic catalog items remain usable only under existing local rules and are not included as merchandise in the Locker Upgrade.
- Paid rewards do not change hitboxes, rarity effects, damage, XP, visibility advantages, or bot behavior.
- Unsupported variants cannot be equipped silently across an incompatible build.
- Unlocking is deterministic: no lootboxes, random pulls, lootbox gambling, or paid random rewards.

### Custom AI skin pipeline — proposed, after the basic locker works

**First vertical slice:** one static Rewynd-owned avatar through the existing per-build `customCosmetics`/custom-pak/`grantCustomLocker` path, without AI or checkout. Existing Omen (3.6) and Retrac (8.51) support does not prove Chapter 1 build 1.8 compatibility; verify the chosen build explicitly. A pack can contain many items, but a paid custom skin needs an item-level entitlement rather than granting the entire pack.

1. Use a **Rewynd-owned base avatar, mesh, rig, and materials**. Do not repackage an Epic skin and call the output original.
2. Generate concepts with a commercially licensed model/provider. Record model/provider version, input consent, output hash, asset license, and generation cost.
3. Turn approved concepts into a server-built, size-limited custom asset. Users never upload an executable, arbitrary pak, script, or Engine path.
4. Check the exact Engine build and render the result in the native locker. Unsupported builds show `unavailable`, not a fake successful equip.
5. Let the user preview and approve a deterministic result before the entitlement is finalized. Failed generation/moderation gets a retry or refund rather than an unusable surprise purchase.
6. Sign the asset manifest and grant the purchase in the entitlement ledger. Other players see the custom asset only after receiving the signed content; otherwise they see a neutral fallback avatar.

**Real-person and mature-content rules:**

- Market this as “yourself or a consenting adult,” not literally “anyone.” The uploader must own the input image or have permission from the depicted person; celebrity/publicity, copyright, privacy, and publicity rights still apply.
- AI output does not eliminate IP risk. Review the model's commercial terms, output license, source-image rights, and confusingly similar output.
- A possible nude/NSFW mode is **post-MVP, 18+, off by default, and private by default**. Start with fictional adult avatars. No minors, no real-person nude/sexual output without documented adult consent, and no public sharing until moderation/takedown tools exist.
- Do not imply an age checkbox proves age. Apply applicable law, payment-processor/platform rules, regional restrictions, retention limits, and deletion/revocation controls before enabling mature content.
- Ranked/public sessions use safe-for-work assets by default. Mature custom assets are visible only to opted-in adult participants in appropriate private sessions and never become a competitive advantage.
- No mature content belongs on the academic public surface. Store minimal source data, delete rejected/source uploads on a stated schedule, and provide account deletion and report/takedown paths.

**Acceptance gates:** one original avatar can be generated, previewed, paid for once, equipped on a verified build, restored after restart, and revoked/refunded without corrupting the local profile. Test failed generation, duplicate checkout, source deletion, moderation rejection, and incompatible-build behavior before offering sales.

### P4 — FOV, graphics/performance, and MacBook Air storage

**Value:** improves playability and reduces the storage burden of multiple eras.

**Backend:** publish capability metadata and verified settings support. Do not write user settings from the website.

**Engine UI:** apply only known-safe FOV/graphics options; show the active preset and any settings that could affect performance.

**Website:** recommend settings and explain expected bandwidth/storage; no unverified performance promises.

**Local bridge:** own platform paths, backup/restore of config, preset application, installed-build registry, free-space checks, cache stats, and safe cleanup.

**Performance profile requirements:**

- Keep Smooth Mac, Balanced, and Quality presets; expand the actual Windows paths rather than claiming the Mac-only code covers Windows.
- Expose FOV only when the selected Engine build supports it; show that value to all players.
- Frame-rate targets, motion blur, and quality choices are local and free.
- Allow existing installs to work offline after installation.

**Storage manager requirements:**

- Show current download size, installed size, shared-cache savings, free disk space, and space needed for temporary files.
- Require consent to delete anything. Show a dry-run summary of reclaimable space.
- Reference-count cached objects across installed builds; deleting an era cannot break another era.
- Preserve pinned/current builds, in-progress downloads, and files actively being used.
- On MacBook Air, default to one pinned current build plus an optional existing build. Never download all eras on first launch.
- Use the existing content-addressed cache/reflink support to avoid duplicate downloads and copies.

### P5 — Private matches, custom servers, and social sharing

**Value:** groups can play together without relying on public matchmaking capacity.

**Backend:** custom-key reservation, account allowlists, server registration, unranked result policy, expiration, moderation, and audit logs.

**Engine UI:** private key/custom options, start-match flow, lobby privacy, and clear server region/capability status.

**Website:** invite links, share cards, and setup instructions. Never expose a persistent server secret in a public URL.

**Local bridge:** optional port/UPnP setup with explicit consent, existing-file checks, and cleanup. Do not silently open router ports or execute commands from the website.

**Trust model:** community/custom matches are unranked unless an official trusted server signs the results. Custom hosts can be convenient, but a host-controlled result cannot become a global competitive record.

### P6 — Creator/community features that are feasible

Ship in this order:

1. Share a real match/loadout/tournament result.
2. Curated community island links with allowlists, reports, and revocation.
3. Community tournaments with original cosmetic rewards.
4. Server-side curated custom content, with signed manifests and provenance.
5. Creator submissions only when review, malware scanning, file-size limits, and takedown tools exist.

Do not build an in-game editor, arbitrary executable uploads, a public pak-hosting marketplace, or an open custom-server network before moderation and trust controls exist. Creator payouts are later and require legal/tax/payment tooling.

### P7 — Anti-cheat, account/security, moderation

**Value:** makes competitive features credible and protects persistent rewards. This is a cross-cutting workstream, not permission to postpone identity, entitlement, or result-validation controls until every earlier feature is built.

- **Backend:** authoritative result validation, match membership, idempotency, replay protection, rate limits, signed official results, privacy controls, bans, and audit logs.
- **Engine UI:** secure account sign-in, session refresh, clear ban/report state, and local package verification.
- **Website:** account security, session management, report status, and privacy controls; no admin service key in browser code.
- **Local bridge:** package integrity, safe local pairing, least-privilege file access, and signed updates.

**Security backlog:**

- Protect token files with least-privilege permissions and use hashed refresh tokens where practical. Local JSON is acceptable for a local-first product, but hosted/cloud identity needs a proper database and secret-management strategy.
- Require HTTPS and sane token lifetimes; no service-role keys, personal credentials, or secrets in the website.
- Add login/session revocation and meaningful account activity history.
- Use report, ban, moderator-role, and audit-log tools for tournaments and custom content.
- Do not claim anti-cheat based on package hashes alone. Treat client reports as untrusted and official-match results as the only ranked records.

## 5. Features users will value versus features that merely sound impressive

This is a hypothesis to validate, not invented user research.

| High-value feature | User value | Evidence to gather |
| --- | --- | --- |
| Reliable real match | The actual game is the product | Match start success, match completion, crash-free hours |
| Parties/squads | Players play with friends | Invite conversion, two-player match completion, retention |
| Persistent career/locker | Progress survives restarts | Reward grant success, returning users, support tickets |
| Original custom locker/skins | Personal expression and a non-cloud revenue source | Preview-to-equip success, purchase conversion, refunds, repeat customization |
| Private matches | Groups can play immediately | Private lobby count, invite success, custom-server reliability |
| Performance/storage | Makes the game viable on real hardware | FPS, startup time, disk savings, successful downloads |
| Real browser play | Less installation friction | Stream startup success, playable latency, session hours |
| Tournaments/leaderboards | Creates goals and social status | Participation, returning competitors, tournament completion |
| Creator/community | Gives content and social reach | Published content, playtime, moderation volume |

### Later or avoid

- More browser-arena eras, a 3D lobby, another virtual currency, generic daily-login rewards, AI-generated bot personalities, or a map editor. These sound impressive but do not improve the real Engine experience by themselves.
- Public global leaderboards before official match results are trustworthy.
- Premium Battle Pass before original rewards and entitlements exist.
- Cloud subscriptions before real GPU-host proof and measured costs.
- Arbitrary creator uploads before moderation and malware/provenance review.
- Every-era downloads before deduplication, install size, permissions, and storage controls exist.

## 6. Free and paid products

### Free Local — implemented foundation

- Unlimited real desktop play, local matchmaking, existing career/locker features, performance presets, and storage tools.
- All core local gameplay features available for the selected build; no gameplay advantage from paying. Optional paid cosmetics are additive, not a reason to gate existing local gameplay.
- Local-only use does not require an account or Plus.

### Free Cloud Daily — proposed

- **45 live cloud minutes per day per account/device pair**, when regional capacity is available. One 45-minute session cap, 5-minute idle timeout, no rollover, reset at 00:00 UTC, and no card required.
- The daily allowance is also available to Plus users; the **6 Plus hours are additional monthly time**. Debit free daily time first, Plus monthly time second, and explicitly enabled overage last.
- Cloud requires an authenticated account. Register a random installation UUID as the device identifier; the browser sends only its SHA-256 hash and Supabase re-hashes it with the account and server-only key. Never use a MAC address, hardware serial, invasive fingerprint, or student's personal data. This is an accounting/anti-abuse partition, **not proof of a physical device**.
- Add registration limits, revocation, and abuse monitoring so reinstalling or creating VMs cannot mint unlimited quota. One active cloud session per account at a time.
- A retry uses the same daily entitlement and cannot reset the timer. Startup/queue time and failed starts consume zero live minutes.
- If daily quota or capacity is exhausted, local play remains available. No arena fallback and no promise that every device always receives a session.

### Locker Upgrade — pricing hypothesis, not implemented

**$9.99 one-time**, with no recurring subscription required:

- Unlocks the original custom locker, original OG-inspired avatar customization, persistent custom loadouts, and starter Rewynd-owned styles after those features pass the P3 acceptance gates.
- Does **not** sell Epic OG skins or claim Epic catalog items are Rewynd-owned. Existing local catalog access is unchanged.
- Does not include unlimited AI generation. Generation has real compute/moderation costs and is sold with a bounded custom-skin purchase below.
- Users keep the upgrade and their original cosmetics without Plus; there is no gameplay power bonus.

### Original AI Custom Skins — pricing hypothesis, not implemented

**$7.99 per approved custom skin**, requiring the Locker Upgrade and including **three generation attempts**:

- Uses original base avatars, signed assets, commercial model licensing, and the consent/provenance rules in P3. Era/OG-inspired outputs must be independently designed, not copied Epic skins.
- Shows the price and attempt allowance before checkout. Failed generation/moderation receives a retry or refund; never charge for an ungenerated asset.
- Additional attempts/revisions are optional, disclosed purchases, not lootboxes or recurring surprise charges.
- A nude/NSFW mode is a later gated variant, not included in the initial sale promise. It requires the mature-content safeguards, processor approval where needed, and legal review before being offered.
- A custom skin is not a cloud-hour purchase and does not affect local matchmaking or gameplay stats.

### Rewynd Plus — pricing hypothesis, not implemented

**$19.99/month**, cancel anytime, includes:

- **6 additional cloud hours/month**, beyond the daily free allowance, with no queue/startup charges and no rollover.
- **60-minute session cap**, priority queue, and 5-minute idle timeout.
- Additional cloud time **off by default**, then opt-in at **$2.25/hour** with a user-set spending cap. Aggregate overage into a monthly invoice rather than paying a fixed card fee for every hour. Existing local play continues if quota is exhausted; never surprise-charge an account.
- Queue priority for Plus and honest regional capacity. Included hours are not a reservation of a dedicated GPU.
- Original Rewynd supporter rewards when complete: profile theme, original cosmetic variants, and a supporter badge. These are not Epic items and do not change gameplay. Custom AI skins remain separately disclosed purchases.
- Priority/support conveniences for private cloud lobbies, within the same included-hour quota.

**Pricing rationale:** price cloud time for infrastructure and cosmetics for original work, not proprietary Epic items. The daily free allowance is an acquisition cost; total paid-product revenue must cover both daily usage and monthly Plus hours. Change allowances only after real metering. Do not launch unlimited cloud play, sell unfinished AI skins, or silently lower quality to make the allowance profitable.

**Refund/cancellation approach:**

- Cancellation stops renewal; Plus benefits continue to the end of the paid period. Locker Upgrade does not renew.
- A failed cloud startup credits the user's time automatically.
- A goodwill full Plus refund is available within 7 days if no more than 15 minutes of **paid** cloud usage has occurred; otherwise handle the current billing period through support and applicable consumer law.
- Failed AI jobs receive a retry or refund. Approved custom skins have a documented revision/refund process, and all custom-reward entitlements follow payment clearing, chargeback, and deletion rules.
- Users see daily/monthly time remaining, session time, regional availability, custom-skin attempts, and every charge before purchase.

### Current versus proposed monetization

| Feature | Current implementation | Proposed implementation |
| --- | --- | --- |
| Engine checkout | Simulated/free or promo-code flow | Keep separate from cloud billing |
| Cloud allocation | Anonymous RPC, node capacity, TTL | Authenticated entitlement-aware allocation |
| Cloud session | TTL/max duration and cleanup | Meter live seconds, idle, bitrate, egress, and cost |
| Supporter rewards | No payment entitlement system | Original rewards granted after payment |
| Locker Upgrade | Existing local locker only; no paid upgrade | One-time original custom-locker entitlement after P3 proof |
| AI custom skins | No generator, custom-asset pipeline, or skin-sale ledger | Original AI-assisted custom skins with fixed attempts, consent, moderation, and refunds |
| Billing | No processor, webhook, subscription, or tax tool | Processor checkout, webhook ledger, one-time products, subscription, cancellation/refund |
| Local play | Real Engine local play | Remains free and does not require Plus or Locker Upgrade |

## 7. Cloud unit economics

### Formula

For each session, measure:

- `b_video`: actual average video Mbps, not the configured ceiling.
- `b_audio`: actual average audio Mbps, currently 128 kbps ceiling.
- `b_protocol`: actual average protocol overhead in Mbps.
- `h_live`: hours with a usable live stream.
- `h_allocated`: instance/VM hours from startup through live use, session-idle time, and cleanup.
- `h_warm`: the session's allocated share of hours when a regional host is running without a session.
- `r`: host cost per hour including GPU, VM, Windows licensing, and disk.
- `g`: egress price per GB.
- `f`: other allocated host-hour costs (control plane, database, logs, and storage).
- `c_relay`: actual per-session relay cost; a separate TURN provider can add its own traffic bill.

Use decimal GB for network billing:

```text
GB per live hour    = (b_video + b_audio + b_protocol) * 0.45
Session egress cost = GB per live hour * h_live * g
Session cost        = (r + f) * h_allocated + session egress cost + c_relay
Effective cost/hour = [session cost + (r + f) * h_warm] / h_live
```

The warm/idle allocation prevents an always-on regional node from disappearing from the unit economics. Subscription contribution also subtracts payment fees, taxes where applicable, support, and chargebacks. Measure these rather than baking them into an optimistic GPU-only rate.

The existing runner starts at 16 Mbps video and 128 kbps audio. At 8 Mbps and 16 Mbps video:

| Video setting | Approximate data/hour including 128 kbps audio | Egress at $0.09/GB | Existing default? |
| --- | ---: | ---: | --- |
| 8 Mbps | 3.6576 GB/h | $0.329/h | Proposed balanced preset |
| 16 Mbps | 7.2576 GB/h | $0.653/h | Existing runner default |

Data calculations exclude protocol overhead; actual egress must include it. TURN can double upstream provider egress when a separate relay is used, so model relayed sessions separately.

### Worked scenario — assumptions, not profitability claims

This example uses explicit planning inputs:

- one interactive desktop and one live session per VM;
- one **60-minute live session** plus 8 allocated non-live minutes (startup, the idle tail, and cleanup);
- compute cost `r = $0.75/instance-hour` (placeholder until a specific instance/region quote is used);
- fixed cost allocation `f = $0.10/host-hour` (placeholder until actual disk/control-plane bills exist);
- egress `g = $0.09/GB`;
- `b_protocol = 0` only for this simplified calculation; production must measure it;
- 8 Mbps balanced video, or 16 Mbps high-quality video.

These inputs are not vendor quotes. Actual instance, Windows, disk, TURN, and regional prices belong in `cost_daily` before changing them.

| Scenario | Live-hour network cost | Base compute/fixed per live hour | 8-minute overhead | Cost per one-hour session |
| --- | ---: | ---: | ---: | ---: |
| 8 Mbps balanced | $0.329 | $0.850 | $0.113 | **$1.293** |
| 16 Mbps high quality | $0.653 | $0.850 | $0.113 | **$1.617** |

*Arithmetic: base `0.85 + egress`, plus `0.85 * 8/60` for non-live overhead. Warm hosts, TURN, support, taxes, payment fees, and chargebacks are additional.*

An always-on regional node costs **$547.50/month for compute** at the placeholder rate, or **$620.50/month after the $0.10/hr placeholder fixed cost** (730 hours), before actual TURN/control/support costs. One ready node provides **one concurrent session**; two ready nodes provide two, and everyone else queues. A 730-hour node-month is an absolute upper bound, not 730 salable live hours, because startup, idle, maintenance, warm capacity, and peak concurrency consume it. Allocate `h_warm` across billed sessions and only add a region when its p95 queue and measured margin justify it.

Official reference pricing makes the distinction clear: Google lists an NVIDIA T4 at **$0.35/GPU-hour** in eligible listed regions, but that excludes the VM, Windows, disk, and networking; prices vary by region and T4 has a published August 2027 support transition. AWS documents **$0.09/GB** for initial internet-egress tiers in common regions and 100 GB/month aggregate free egress, subject to current terms. These are reference inputs, not a claim that either provider or GPU has been provisioned. Sources below.

### What this means for Plus

At $19.99, Stripe-style domestic card fees of 2.9% + $0.30 are about **$0.88** before any other billing fees.

- Six one-hour sessions at 8 Mbps cost about **$7.76** with the stated overhead; about **$11.36** remains after session costs and the card fee, before warm regional capacity, support, taxes, and chargebacks.
- The same allowance at 16 Mbps costs about **$9.70**, leaving about **$9.41** before those same additional costs.
- These are scenarios, not a forecast. The monthly Plus allowance launches only if its p95 blended cost—including a fair share of warm regional capacity—leaves at least **35% contribution margin at full monthly allowance usage**, with a goal of at least 45% once operations are stable. The separate daily allowance must then fit the blended product economics below. Otherwise reduce hours/capacity or change pricing; never degrade gameplay silently.

At $2.25/hour, overage is billed in aggregate to avoid a $0.30 fixed payment fee per hour. Its margin also needs measurement at both bitrates. No overage is enabled by default, and the spending cap is enforced server-side.

### Daily free allowance economics

Using the same 8-minute non-live overhead per session, one 45-minute daily session costs:

```text
45-minute session cost = 0.85 * (45/60 + 8/60)
                       + (live-hour egress cost * 45/60)
```

| Scenario | Cost per daily 45-minute session | Cost at one session/day for 30 days | Plus 6 hours + 30 daily sessions |
| --- | ---: | ---: | ---: |
| 8 Mbps balanced | **$0.998** | **$29.93** | **$37.69** |
| 16 Mbps high quality | **$1.241** | **$37.22** | **$46.92** |

This excludes warm regional capacity, TURN, support, payment fees, and abuse. Therefore **the daily allowance is a measurable acquisition expense, not “free infrastructure.”** If a subscriber uses all daily and monthly time, direct costs exceed the $19.99 subscription price at these inputs. Plus cannot be called profitable by itself; the launch gate requires positive blended contribution across Plus, Locker Upgrades, custom skins, and actual—not hypothetical—usage. Set a regional daily capacity budget and queue honestly. If blended economics remain negative, reduce free capacity/usage or change pricing rather than hiding the loss.

### Locker/custom-skin economics

Stripe-style domestic card fees are approximately **$0.59 on $9.99** and **$0.53 on $7.99**, leaving $9.40 and $7.46 respectively before service costs. Locker Upgrade costs include signed-asset delivery, storage, support, refunds, and ongoing compatibility work. Each custom-skin sale must additionally cover three bounded AI generation attempts, moderation, source/output storage, and support. Record actual provider cost and rejection/regeneration rates before confirming either price. NSFW moderation/legal/processor overhead is separate; never assume mature content is higher margin without measuring it.

### Cost controls

- One active Engine/desktop per VM; no overcommitting GPU sessions.
- Prefer on-demand capacity until utilization justifies reserved capacity. Shut down idle hosts.
- Make the proposed balanced 8 Mbps mode the default only after A/B quality testing; the current runner remains 16 Mbps until CLOUD changes it. Offer 16 Mbps as an explicit quality choice when connection and capacity allow.
- Five-minute idle timeout, 45-minute daily-free/60-minute Plus session caps, and process cleanup are required.
- Enforce the daily quota by account/device/date and cap regional free-tier capacity; retries and reinstalls must not reset usage.
- Queue users only when capacity exists; regional capacity is explicit.
- Use regional nodes with actual capacity, then queue instead of oversubscribing.
- Keep local desktop free so cloud costs are not forced onto every player.
- Measure relayed versus direct transport; avoid a separate TURN relay when a direct WebSocket path works.
- Alert when a session's cost exceeds the included-hour rate or when regional utilization creates an always-on bill.

### Data needed before launch

Instrument actual live seconds, instance seconds, startup seconds, idle seconds, egress bytes, video/audio bitrate, direct/TURN transport, instance type/region, and cost allocation. The launch decision uses p50/p95 values plus real invoices, not estimates from marketing capacity.

## 8. Feature ownership and integration contracts

### Component ownership

| Feature | Backend | Engine UI | Website | Local bridge |
| --- | --- | --- | --- | --- |
| Identity | Auth, token, account security | Native sign-in | Optional account/link status | Secure local account linkage |
| Parties | Party/friend/XMPP/matchmaking | Party roster/ready/invite | Invite/status share | Secure party-launch handoff |
| Arena/tournaments | Scoring, events, leaderboards | Native playlist/event view | Read-only schedules/leaderboards | None |
| Career/challenges | Authoritative results/grants | Native career/challenge UI | Read-only progress/history | Local cache/open view |
| Locker | Entitlements/loadouts/variants, AI job attempts, consent, signed assets | Native custom preview/equip, mature-content state | Upgrade/custom-skin checkout, private preview | Cache and verify original art/assets |
| Performance/storage | Capability metadata | Native settings | Guidance | Local config/storage manager |
| Cloud | Entitlements, session, metering | Real Engine already runs | Cloud player, usage, checkout | Real local Engine helper |
| Private servers | Reservations, allowlists, trust | Native custom lobby | Invites/setup | Router/file setup |
| Creator | Review, manifests, moderation | Curated content | Submission/status | Verified local assets |
| Security | Auth, bans, audit, reports | Native verification | Account/security views | Integrity/pairing |

### API additions (proposed)

#### Build metadata

Extend `GET /rewynd/api/capabilities/:build` with:

```json
{
  "known": true,
  "build": "3724489",
  "version": "1.8",
  "era": { "chapter": 1, "season": 1 },
  "capabilities": { "parties": true },
  "featureStatus": {
    "parties": {
      "status": "partial",
      "verificationLevel": "code-and-mocked-tests",
      "realMatchVerified": false,
      "verifiedBuild": null,
      "notes": "Join confirmation unavailable"
    }
  },
  "distribution": {
    "manifestSha256": "...",
    "downloadSizeBytes": 0,
    "installSizeBytes": 0,
    "sourcePermission": "unknown"
  }
}
```

Rules:

- Preserve existing boolean `capabilities` for compatibility; add the evidence in `featureStatus` rather than silently changing field types.
- `realMatchVerified` means real-device/live-match evidence, not mocked tests; `verifiedBuild` identifies exactly what was tested.
- Capability status is `implemented`, `partial`, `unavailable`, or `unverified`.
- `downloadSizeBytes` and `installSizeBytes` come from manifests, not marketing.
- Source permission/provenance is explicit. A manifest existing is not permission to redistribute a build.
- Feature-gated UI should have a single source of truth across website, launcher, and Engine.

#### Cloud allocation and billing

Migration 0003 now implements the core authenticated reservation/settlement contract in Supabase RPC form. The path below remains the logical future API rather than a claim that this HTTP route exists; request-id idempotency, registration limits, measured egress, and paid checkout are still open:

Add an authenticated, entitlement-aware server/RPC operation alongside the existing cloud session lifecycle:

```text
POST /cloud/entitlement/allocate
Authorization: Bearer <user JWT>
Idempotency-Key: <uuid>
{ "build": "3724489", "region": "us-east", "partyId": null, "deviceInstallId": "uuid" }
```

Example result:

```json
{
  "status": "allocated",
  "reason": null,
  "sessionId": "uuid",
  "entitlement": {
    "kind": "free_daily",
    "quotaDate": "2026-12-31",
    "freeDailySecondsRemaining": 2700,
    "plusMonthlySecondsRemaining": 0,
    "overageEnabled": false,
    "spendingCapCents": 0
  }
}
```

- `status` is `allocated`, `queued`, or `denied`. A denial `reason` is one of `quota_exhausted`, `payment_required`, `spending_cap`, `queue_full`, `capacity_unavailable`, `no_nodes`, `not_configured`, or `build_unavailable`; successful results have `reason: null`.
- Entitlement `kind` is `free_daily` or `plus`; billing state is separately `trialing`, `active`, `past_due`, `cancelled`, `refunded`, or `expired`. Do not encode billing state as a gameplay rank or mix it into allocation status.
- `quotaDate` is the UTC quota day. Free quota is keyed by `(account_id, device_install_id_hash, quota_date)` and Plus quota by `(account_id, billing_period)`. Debit daily free time, then monthly Plus time, then opted-in overage.
- A `deviceInstallId` is a registered random UUID, not a hardware attestation. Store only a keyed hash and registration/revocation metadata; apply account registration limits so cloned/reset IDs cannot create unbounded quota.
- The browser uses only its user JWT. A service role, if needed by a broker, remains server-side and is never a browser alternative to authentication.
- Allocate entitlement and session in one database transaction. Enforce a unique `(user_id, idempotency_key)` and revalidate quota inside the transaction; retries return the original result instead of creating another session.
- Store `user_id`, `entitlement_id`, `idempotency_key`, `live_at`, `ended_at`, `last_heartbeat`, `usage_seconds`, `egress_bytes`, `region`, `instance_id`, `startup_seconds`, and `cleanup_seconds`. Store separate actual average video/audio/protocol bitrates rather than one ambiguous `bitrate` field.
- Overage requires explicit opt-in, an active Plus entitlement, and sufficient remaining spending cap. Otherwise it is denied without breaking local play.

#### Billing

- `POST /billing/checkout`: server creates checkout; no frontend price calculation.
- `POST /billing/webhook`: processor webhook, signature verification, idempotent event handling.
- `GET /billing/usage`: current period, included minutes, used minutes, extra charge, and spending cap.
- `POST /billing/cancel`: cancellation without affecting local play.
- `POST /billing/refund`: support/admin operation with reason and current-period usage.

Implementation notes:

- Billing ledger stores processor event IDs, payment IDs, payment status, usage minutes, and original custom-reward entitlements.
- Feature availability never depends on a client-side payment-success page.
- Failed sessions credit minutes in the usage ledger; failed sessions do not need a payment refund.
- Checkout uses a server-owned product ID (`locker_upgrade`, `custom_skin`, or `plus`) and idempotency key. The browser never supplies a price or grants its own entitlement.

#### Locker purchase and custom-skin generation

```text
POST /locker/custom-skin-jobs
Authorization: Bearer <user JWT>
Idempotency-Key: <uuid>
{ "orderId": "paid-order-id", "baseAvatarId": "rewynd-base-v1", "sourceImageId": "private-upload-id", "realPersonConsent": true, "matureMode": false }
```

- Verify a paid order, Locker Upgrade, owned private upload, remaining attempt allowance, and compatible base avatar before starting work.
- Job state is `awaiting_payment`, `generating`, `moderating`, `ready`, `failed`, `refunded`, or `equipped`. A successful response includes `jobId`, `attemptsRemaining`, and the server-assigned model/pipeline version; it never exposes source uploads publicly.
- Model/provider, asset manifest, source/output hashes, content decision, deletion schedule, and generation cost are server records. The user approves the result before equip; duplicate job/approve calls cannot double-charge or create duplicate skins.
- Initial launch uses `matureMode: false`. Enabling mature mode requires a separate policy/capability flag, adult/private-session checks, and processor/legal approval; it is not a client-controlled boolean that bypasses review.
- Grant custom-skin ownership only after payment and successful generation. Failed jobs restore the attempt or refund the order, and revoking/deleting a source image does not silently destroy unrelated local cosmetics.

### Acceptance gates for the integration-ready slice

1. Capability manifest returns a build's supported features and honest verification status.
2. Cloud meter records actual seconds and bytes; repeated heartbeat data does not double-count.
3. Entitlement is checked before allocation and cannot go negative; parallel requests and retries cannot create duplicate sessions or double-consume minutes.
4. Overage is off by default, the server enforces its spending cap, and failed starts restore any reserved minutes.
5. Daily quota is exactly 2,700 live seconds per account/device/UTC day, resets only at midnight UTC, and cannot be reset by retry/reinstall; monthly Plus time is additional and metered separately.
6. A generated custom skin uses an original base avatar, passes moderation and build-compatibility checks, and can be previewed/equipped/restored before its sale is enabled.
7. Local helper only opens the real Engine; no arbitrary command or website-controlled executable path.
8. Payment-disabled deployments cannot expose a paywall or claim they have paid features.

## 9. School-network acceptable use

School networks are not a product feature or a marketing trick.

- Follow the school/network owner's acceptable-use policy. A study workspace is presentation, not access control or a filter bypass.
- Do not promise unblocked, anonymous, or unblocked-forever access.
- Streaming requires HTTPS to the control plane, stream host, and (if needed) TURN. WebRTC/TURN/WebSocket fallback can still fail on restrictive networks.
- Use TURN over TLS/443 for restrictive networks when required; self-hosted or approved infrastructure is preferred.
- Do not encourage students to bypass managed-device rules, use proxies, or violate policy.
- High-bitrate streaming can be bandwidth-heavy; show data usage and let users choose lower quality.
- Avoid collecting student information. A locally installed Engine can be used without an account, and no notes/task content should be sent to cloud services.

## 10. Epic/Fortnite asset and trademark risk

This is not legal advice; the project needs legal/provenance review before monetization.

Epic's Fan Content Policy describes personal, non-commercial fan content and permits only certain fan-created usage. It does not grant permission to sell proprietary items or pretend they are Rewynd products. Monetized infrastructure and original supporter rewards still require a careful review of how Epic IP appears on the site, in the Engine, and in marketing. **Selling OG or AI skins is not a lawsuit shield.** Original assets reduce one category of risk but leave model licensing, publicity/privacy, consent, platform, and look-alike output risks.

Required actions:

- Display the current Epic Fan Content Policy disclaimer where appropriate: “Portions of the materials used are trademarks and/or copyrighted works of Epic Games, Inc. All rights reserved by Epic. This material is not official and is not endorsed by Epic.”
- Keep the public Rewynd brand separate from Epic branding. Do not imply affiliation, endorsement, or official status.
- Do not sell Epic items, V-Bucks, proprietary downloads, or catalog items as Rewynd-owned products.
- Verify permission for third-party mirrors, manifests, build packages, art, and CDN use.
- Custom variants and supporter rewards need original provenance, compatibility metadata, and an entitlement ledger.
- Do not market Epic's OG catalog skins as paid Locker Upgrade contents. The upgrade contains only Rewynd-owned tools/styles; existing Epic catalog behavior stays separate.
- AI providers must permit commercial use of inputs/outputs. Record model terms, source rights/consent, generated hashes, takedown requests, and deletion; review outputs that resemble protected characters or logos.
- A real person's likeness needs documented permission. For mature output, require adult consent and applicable age/content compliance; default to fictional adult avatars and disallow minors.
- Verify hosting, payment-processor, and app-platform rules before any NSFW product. If those parties do not permit it, keep the custom locker safe-for-work.
- If legal review says paid cloud features create a commercial objective that conflicts with the Fan Content Policy, keep cloud billing separate from the fan-content site and use original/owned assets for the paid experience.

Sources:

- Epic Fan Content Policy: <https://legal.epicgames.com/epicgames/fan-art-policy>
- Epic support: <https://www.epicgames.com/help/en-US/c-202300000001619/c-202300000001672/a202300000017076>
- AWS on-demand pricing / data transfer: <https://aws.amazon.com/ec2/pricing/on-demand/#Data_Transfer>
- Google GPU pricing: <https://cloud.google.com/products/compute/gpus-pricing>
- Google T4 support transition: <https://docs.cloud.google.com/compute/docs/eol/t4-eos>
- Stripe US payments pricing: <https://stripe.com/payments/pricing?country=US>

Pricing and legal sources were checked on 2026-12-31 and must be rechecked at launch. They do not establish infrastructure availability or legal clearance.

## 11. Next actions by owner

### LOCAL

- Implement the secure local helper and real-Engine browser-launch path.
- Complete the Windows desktop flow; use only the real Engine.
- Add platform-aware settings/storage work after the current Mac path is tested.

### ROOT

- Remove remaining arena packaging/career code and update docs/marketing.
- Keep `BUSINESS_ROADMAP.md` synchronized with the free daily allowance, one Plus subscription, Locker Upgrade, and original custom-skin hypotheses; do not publish them as implemented features.
- Finish the real-Engine Windows and Mac release integration; avoid presenting the launcher as a generic arena wrapper.

### CLOUD

- Execute migrations 0002/0003, verify RLS/RPC behavior, and complete real GPU-host validation and measured live-session/egress metering before paid launch.
- The source now reserves the 45-minute account/device/UTC-day quota and separate 6-hour Plus quota in order; test UTC reset, daily exhaustion, Plus ordering, spending caps, and failed-start settlement on actual PostgREST.
- Keep startup/idle cleanup and one-slot capacity honest. Budget the daily free allowance by region instead of assuming unlimited free capacity.
- Finish idempotent request replay, installation registration limits/revocation, and billing entitlement checks; authenticated browser allocation and reservation-cap handling exist in source but are not production proof.

### BACKEND

- Implement the current 1.8 party/squad vertical slice and prove it in a real match.
- Use capability metadata to gate unsupported Arena/tournament features.
- Verify match-result idempotency and persistent career rewards.
- Prove one original avatar through existing customCosmetics/custom-pak/locker grants on a verified build; add item-level purchase grants rather than granting an entire pack.
- Add Locker Upgrade/custom-skin orders, bounded generation attempts, consent/provenance, moderation states, and refund-safe entitlements before sales.
- Build custom Battle Pass only after the reward and entitlement ledgers are ready.

### WPF

- Add the native party/challenge/career views with build-specific labels.
- Prove original custom-avatar preview/equip/persistence before adding checkout; do not show Epic OG catalog items as paid Rewynd products.
- Keep mature custom content off until consent, privacy, moderation, and private-session controls exist. Do not show a modern feature on a build that cannot support it.

### SEASONS

- Integrate storage stats, dry-run cleanup, and capability/download metadata.
- Keep the shared cache efficient across eras.

### SUPPORT

- Review provenance, permissions, release claims, and legal language before paid features.
- Verify commercial AI model terms, real-person consent/deletion, mature-content rules, processor/platform acceptability, and refund disclosures. “AI-generated” and “sold as a skin” are not legal clearance.

## 12. Success metrics

Measure after each milestone:

- match start success and match completion;
- two-player party success and reconnect success;
- challenge/reward grant success and duplicate grants;
- cloud startup success, p95 startup, p95 in-game FPS, dropped frames, input latency, live minutes, and cost per live hour;
- daily free sessions per account/device, monthly Plus minutes, quota-reset abuse, daily acquisition cost, and blended contribution;
- custom-skin generation success, attempts/output cost, moderation rejection/regeneration rate, preview-to-equip success, and source deletion;
- current build download size, shared-cache savings, and disk-space failures;
- Locker Upgrade/custom-skin purchases and refunds, then conversion from free to Plus only after cloud proof; failed sessions and chargebacks.

A good program improves the real Engine's social, progression, performance, and storage experience. It does not make the lightweight arena a product, turn the game into pay-to-win, or charge for unfinished functionality.
