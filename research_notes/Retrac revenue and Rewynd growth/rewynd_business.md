# Rewynd business position and a realistic path to recover value from the $450 spend

## Which proposed offers already exist in docs/code, and what is actually implemented?

### Takeaway

Rewynd has a substantial real-Engine technical foundation and a clearly written monetization hypothesis, but it does **not** yet have a validated commercial product or an accepted end-to-end paid-asset pipeline. The four current offers are Free Cloud Daily, Plus, Locker Upgrade, and original custom skins; only parts of the cloud quota system and native Locker mechanics exist in source, while payments, original-skin production, production cloud, and paid entitlements remain unfinished. The $450 is sunk spend and must not be treated as evidence of demand, asset ownership, or recoverable value.

### Cited Findings

- **Commercial status:** the monetization document explicitly calls the program “proposed,” states that no paid feature, payment processor, deployed migration, or GPU-host end-to-end proof is established, and says durable cloud quota/allocation code exists in the working tree. The current commercial hypothesis is a free daily cloud allowance, one Plus tier, a one-time Locker Upgrade, and original custom-skin sales. — [FEATURE_MONETIZATION.md:1–7](../../FEATURE_MONETIZATION.md)
- **Free Local:** local desktop play is intended to remain free and complete, without Plus or a cloud entitlement check. This is the trust anchor and the only offer with an implemented real-Engine foundation rather than a new billing dependency. — [FEATURE_MONETIZATION.md:9–17,297–304](../../FEATURE_MONETIZATION.md); [BUSINESS_ROADMAP.md:131–141](../../BUSINESS_ROADMAP.md)
- **Free Cloud Daily:** the proposed offer is **45 live minutes/account/device/UTC day**, a 45-minute session cap, five-minute idle timeout, no rollover, no card, and capacity-dependent availability. Source migration `0003` contains a 2,700-second daily usage bound, authenticated allocation, server-keyed device hashes, reservations, and settlement logic. This is implementation source, not production availability. — [FEATURE_MONETIZATION.md:305–312,533–571](../../FEATURE_MONETIZATION.md); [supabase/migrations/0003_cloud_entitlements.sql:1–4,60–106,315–351](../../supabase/migrations/0003_cloud_entitlements.sql)
- **Plus:** the pricing hypothesis is **$19.99/month**, with **6 additional cloud hours/month** beyond the daily allowance, a 60-minute session cap, queue priority, supporter conveniences, and opt-in additional time at **$2.25/hour**. SQL has a 21,600-second monthly Plus usage bound and a server-owned `plus_period`, but no processor creates that period or confirms payment. The documents explicitly mark Plus as proposed, not implemented billing. — [FEATURE_MONETIZATION.md:333–352](../../FEATURE_MONETIZATION.md); [supabase/migrations/0003_cloud_entitlements.sql:60–82,308–350](../../supabase/migrations/0003_cloud_entitlements.sql)
- **Locker Upgrade:** the proposed price is **$9.99 one time** for original custom-locker tools, original avatar customization, persistent custom loadouts, and Rewynd-owned styles after acceptance gates pass. There is no implemented paid Locker Upgrade or custom-skin entitlement ledger; existing local Locker/catalog functionality is not the paid upgrade. — [FEATURE_MONETIZATION.md:314–321,354–365](../../FEATURE_MONETIZATION.md)
- **Original custom skins:** the proposed price is **$7.99 per approved skin**, requiring the Locker Upgrade and including three bounded generation attempts. This is not an implemented AI generator, original-avatar pipeline, per-user asset service, payment flow, or sellable custom-asset pipeline. The first proposed vertical slice is one static Rewynd-owned avatar, without AI or checkout, through the existing exact-build custom-pack path. — [FEATURE_MONETIZATION.md:179–199,323–331,354–365](../../FEATURE_MONETIZATION.md)
- **Payments:** the Engine’s purchase page says “Simulated: no money changes hands,” while purchase-code functionality and simulated/free fulfillment exist. The monetization audit states there is no real subscription processor, webhook ledger, subscription, tax tooling, or billing entitlement implementation. Simulated checkout is therefore not evidence of payment readiness or revenue. — [engine/backend/src/services/arena/purchase.js:70–78,132](../../engine/backend/src/services/arena/purchase.js); [FEATURE_MONETIZATION.md:41,354–365,573–586](../../FEATURE_MONETIZATION.md)
- **Native Locker evidence:** authenticated Athena/MCP operations and independent profile read-back are implemented. Live evidence on exact CL-13498980 confirms official Rose Team Leader/Warpaint operations, but the documentation expressly says this is not proof of native match readiness, FPS, controller input, Windows behavior, custom-pak gameplay, or event playback. A UI/backend grant is not in-game custom-asset proof. — [launcher/engine/HOST_LOCKER.md:56–87](../../launcher/engine/HOST_LOCKER.md)
- **Retrac contract:** the native catalog contains 3,103 outfits, including **41 custom Retrac outfits**; tests require every custom entry to use pack `retrac` and exact build `6165369` (8.51). The native adapter requires the exact selected build, client executable, pak bytes, backend support, grant, MCP response, and independent Athena read-back. — [launcher/engine/native-locker.test.cjs:273–312,376–404](../../launcher/engine/native-locker.test.cjs); [launcher/engine/native-locker.cjs:339–383,434–498](../../launcher/engine/native-locker.cjs)
- **Retrac pak:** the native contract expects **903,420,629 bytes** and SHA-256 `553eaf81f383a1d30e27c30b032cc1e37cc7e0ce647cef33234e984fac0299ce`. The user-provided update says that pak has now been downloaded and SHA-256 verified, but exact 8.51 is not installed; the code separately checks for an installed client, so a verified pak alone does not satisfy acceptance. — [launcher/engine/native-locker.cjs:9–18,358–383](../../launcher/engine/native-locker.cjs)
- **Retrac is third-party technical content, not merchandise:** its metadata says the cosmetics belong to Project Retrac, only CL-6165369 knows them, users with the pak may enable them, and “the shop never sells them.” The monetization plan likewise prohibits selling Epic/Retrac/Omen assets or implying Rewynd ownership. — [engine/backend/gamedata/custom/retrac.json:1–7](../../engine/backend/gamedata/custom/retrac.json); [FEATURE_MONETIZATION.md:37,171–188,626–643](../../FEATURE_MONETIZATION.md)
- **Omen is a separate exact-build contract:** its metadata specifies only **CL-4019403 (3.6)**, two separate paks, verified-DEV access, and no shop sales. `native-locker.cjs` currently defines a native pack contract only for Retrac, so Retrac verification cannot be used as evidence that the separate Omen pack works or is accepted. — [engine/backend/gamedata/custom/omen.json:1–7](../../engine/backend/gamedata/custom/omen.json); [launcher/engine/native-locker.cjs:10–18,365–383](../../launcher/engine/native-locker.cjs)
- **Original skins are not accepted merely because concepts or catalog entries exist:** the roadmap’s unchecked work is to prove one original custom avatar, with documented mesh/rig/pak provenance and compatibility, through the real build-specific Locker. No repository evidence was found that the user-mentioned **300 original skins** have passed generation, preview, equip, restart, or in-game acceptance. — [BUSINESS_ROADMAP.md:280–293](../../BUSINESS_ROADMAP.md); [FEATURE_MONETIZATION.md:179–199](../../FEATURE_MONETIZATION.md)
- **Cloud production blockers:** the latest coordination log says production still needs migrations `0002` and `0003`, anonymous sign-in enabled, and a fresh GPU worker; previous live probes found legacy RPC signatures and zero fresh nodes/free slots. Production verification remains a failing prerequisite, not a launched cloud service. — [AGENT_BRIDGE.md:52–68,203,208,213](../../AGENT_BRIDGE.md)
- **Production migration status:** migration `0003` itself warns that no payment processor is enabled and must be applied after `0002`. Source migration tests are static contracts, not production SQL execution or GPU gameplay. — [supabase/migrations/0003_cloud_entitlements.sql:1–4](../../supabase/migrations/0003_cloud_entitlements.sql); [AGENT_BRIDGE.md:149–156,173–175](../../AGENT_BRIDGE.md)

### Inferences

- Rewynd is at the **pre-commercial validation** stage, not the scale/marketing stage. The core proof is fragmented across builds: real 1.8 match evidence, official-Locker evidence on 12.61, host/event evidence on later builds, and an unaccepted Retrac custom path on 8.51. There is no evidence of one reliable flow covering install → real match → original custom asset → payment. The roadmap’s phased gates support keeping paid launch closed until those slices pass. — [AGENT_BRIDGE.md:16–24,202–213](../../AGENT_BRIDGE.md); [BUSINESS_ROADMAP.md:210–249](../../BUSINESS_ROADMAP.md)
- The existing 41 Retrac outfits are useful as a technical fixture for exact-build compatibility. They are not a Rewynd-owned product and should not be counted as paid inventory. The verified Retrac pak is a meaningful prerequisite completed, but 8.51 installation and native custom acceptance are still required. — [engine/backend/gamedata/custom/retrac.json:1–7](../../engine/backend/gamedata/custom/retrac.json); [launcher/engine/native-locker.cjs:358–383](../../launcher/engine/native-locker.cjs)
- The native-client instability supplied in the audit brief is a launch blocker, not a cosmetic issue. Native Locker operations are deliberately not represented as match-readiness evidence; reliability must be measured before charging. — [launcher/engine/HOST_LOCKER.md:79–87](../../launcher/engine/HOST_LOCKER.md)
- SQL entitlements and official-Locker code are reusable foundations. Neither establishes that users will pay, that cloud is available, or that an original skin can be equipped. — [supabase/migrations/0003_cloud_entitlements.sql:1–4,60–106](../../supabase/migrations/0003_cloud_entitlements.sql); [FEATURE_MONETIZATION.md:5,41](../../FEATURE_MONETIZATION.md)

### Gaps

- The repository does not provide an invoice or asset inventory explaining what the **$450** purchased, what can be used commercially, or what deliverables/source files were received. That inventory is necessary to decide whether any value can be recovered from the spend.
- No repository evidence was found for actual sales, paying users, payment credentials, original-skin acceptance, generation cost, refunds, or demand. The user-provided statement that 300 original skins are not accepted should be preserved as the current status; no acceptance report was available in the audited files.
- Current native-client crash/instability logs, crash-free hours, affected builds, and failure rates were not available in the monetization documents. Treat them as required evidence rather than assuming stability from mocked tests.
- No live Retrac custom outfit grant/equip/read-back/in-game appearance result was found. The current source and status say the exact 8.51 client still needs to be installed and tested. — [AGENT_BRIDGE.md:158–166](../../AGENT_BRIDGE.md); [launcher/engine/HOST_LOCKER.md:79–87](../../launcher/engine/HOST_LOCKER.md)

## What should be validated before more spending?

### Takeaway

Stop discretionary spending until the project proves (1) what was bought and what rights exist, (2) a stable real local product, (3) one original avatar on one exact build, and (4) willingness to pay. Cloud and AI expansion should come only after measured unit economics and real-user evidence.

### Cited Findings

- The paid-cloud gates require a real GPU-hosted match with video/audio/input/cleanup/reconnect, measured capacity, startup/FPS/bitrate/dropped frames/idle/egress/session cost, authenticated and idempotent allocation, safe failure credits, idempotent billing webhooks, and legal/provenance review. — [FEATURE_MONETIZATION.md:69–78](../../FEATURE_MONETIZATION.md)
- The original-skin gates require one original avatar that can be generated, previewed, equipped on a verified build, restored after restart, and revoked/refunded safely; they also require tests for failed generation, duplicate checkout, source deletion, moderation rejection, and incompatible builds. — [FEATURE_MONETIZATION.md:179–199](../../FEATURE_MONETIZATION.md)
- The private-alpha plan is **25–50 invited users**, free local play, manual/limited cloud, and telemetry for FPS, join success, latency, storage, and crashes. Its exit gate is **95% successful local launches**, **>90% successful streamed joins**, and no critical data loss. — [BUSINESS_ROADMAP.md:221–230](../../BUSINESS_ROADMAP.md)
- The closed-beta plan is 250–500 users, metered daily cloud capacity, social/progression slices, and **one** original custom-avatar generate/preview/equip prototype with no AI checkout. Paid cloud and paid Locker are later phases, after documented costs and compatibility evidence. — [BUSINESS_ROADMAP.md:231–249](../../BUSINESS_ROADMAP.md)
- The roadmap requires real match success, retention, support burden, cloud contribution, Locker conversion, custom-skin generation/equip success, regeneration cost, and refunds as business metrics. Successful real matches per user per week is the core product metric, not page views or asset count. — [BUSINESS_ROADMAP.md:264–278,295–305](../../BUSINESS_ROADMAP.md)
- Production Supabase needs `0002` then `0003`, anonymous sign-in enabled, actual PostgREST/RLS/RPC verification, and a Windows GPU host with a manually tested real client. A runner preflight is explicitly not gameplay proof. — [AGENT_BRIDGE.md:56–93](../../AGENT_BRIDGE.md)
- Asset/legal provenance is a release gate: original does not mean an AI image is legally safe, and third-party manifests/mirrors/paks do not automatically grant redistribution or commercial-use permission. — [BUSINESS_ROADMAP.md:69–88,120–129](../../BUSINESS_ROADMAP.md); [FEATURE_MONETIZATION.md:626–654](../../FEATURE_MONETIZATION.md)

### Inferences

1. **Asset-and-rights inventory first (no new spend).** For every item purchased with the $450, record source, author, invoice/deliverable, source file, license/permission, commercial-use rights, redistribution rights, model/provider terms, asset hash, exact game build, and acceptance status. Separate Retrac/Omen third-party content from claimed original Rewynd assets. This is the documented provenance process, not an optional administrative task. — [BUSINESS_ROADMAP.md:69–88](../../BUSINESS_ROADMAP.md)
2. **Stabilize native play before monetization.** Track install success, launch success, time to first match, match completion, crash-free hours, restart persistence, and client/backend failure causes. The current instability must be reproduced and measured on exact builds; do not count launcher process creation, backend grants, screenshots, or mocked tests as a successful match. The roadmap’s suggested private-alpha gate is 95% successful local launches. — [BUSINESS_ROADMAP.md:212–230,264–278](../../BUSINESS_ROADMAP.md)
3. **Finish the Retrac acceptance fixture.** Install exact 8.51/CL-6165369, retain the verified pak hash, then test one custom outfit and then the 41-item set: build detection, pak verification, grant, Athena ownership, MCP equip, independent read-back, native in-game appearance, and restart persistence. Record failures individually rather than claiming all 41 from catalog metadata. Omen needs an independent 3.6/CL-4019403 test with its own paks and access semantics. — [launcher/engine/native-locker.cjs:339–383,434–498](../../launcher/engine/native-locker.cjs); [engine/backend/gamedata/custom/omen.json:1–7](../../engine/backend/gamedata/custom/omen.json)
4. **Prove one Rewynd-owned avatar, not 300.** Use an original base avatar/mesh/rig/materials, then prove preview → equip → native appearance → restart → revocation on one exact build. Do not generate a large catalog until that asset passes and its provenance is recorded. Paid assets also need item-level entitlements; granting an entire third-party pack is not a sufficient paid-skin product. — [FEATURE_MONETIZATION.md:179–199,682–690](../../FEATURE_MONETIZATION.md)
5. **Validate demand before building more content.** Use the existing 25–50-user private-alpha cohort. Give users a working free local build, observe a real match, and test the proposed prices with clearly labeled no-charge reservations/price pages. Track how many qualified users complete a match, return, and request the paid Locker/custom-skin product. Simulated checkout can test UI comprehension, but it cannot establish payment conversion. — [BUSINESS_ROADMAP.md:221–230,264–278](../../BUSINESS_ROADMAP.md)
6. **Validate real payments only when the paid asset works.** Before charging, use a real processor in a controlled test/sandbox and then a small production pilot: credentials, server-owned product IDs, signed webhooks, idempotent ledger entries, cancellation/refunds, payment clearing, chargebacks, and refund policies. No real payment credentials are confirmed in this audit; no real charge should be enabled against the simulated Engine flow. — [FEATURE_MONETIZATION.md:69–78,573–586,603–612](../../FEATURE_MONETIZATION.md)
7. **Validate cloud only with an on-demand, capped pilot.** Apply production migrations, enable auth, complete a real GPU match, and measure actual live/allocated/warm hours, actual video/audio/protocol traffic, TURN/direct transport, p95 startup, and cost per live hour. Keep the existing local game free and do not buy a fleet or commit to an always-on region before this evidence exists. — [FEATURE_MONETIZATION.md:367–474](../../FEATURE_MONETIZATION.md); [AGENT_BRIDGE.md:65–93](../../AGENT_BRIDGE.md)

### Gaps

- There is no measured cloud invoice, live-hour cost, warm-host cost, support cost, generation cost, moderation rejection rate, or support/refund burden to validate final prices.
- There is no confirmed threshold for how many users will pay. Any conversion target is a hypothesis to test, not a forecast.
- There is no accepted original-avatar asset or per-item paid entitlement to anchor the paid Locker/custom-skin launch.

## How can the user test whether the $450 becomes a viable product, with break-even scenarios rather than guarantees?

### Takeaway

Treat recovery as **future contribution**, not revenue and not recovered automatically. A realistic experiment is to sell a small, working original-Locker product, measure actual contribution, and stop if demand or reliability is absent. The figures below are arithmetic scenarios using the repository’s proposed prices and planning inputs—not forecasts, vendor quotes, or promises.

### Cited Findings

- The repository’s processor-fee scenarios leave **$9.40** from a $9.99 Locker Upgrade and **$7.46** from a $7.99 custom skin, before delivery, AI generation, moderation, storage, support, refunds, and compatibility work. — [FEATURE_MONETIZATION.md:455–457](../../FEATURE_MONETIZATION.md)
- Plus at $19.99 has an approximately **$0.88** card fee. Six one-hour sessions at the planning assumptions cost about **$7.76 at 8 Mbps** or **$9.70 at 16 Mbps**, leaving about **$11.36** or **$9.41**, respectively, before warm capacity, support, taxes, and chargebacks. — [FEATURE_MONETIZATION.md:404–437](../../FEATURE_MONETIZATION.md)
- The proposed daily allowance is not free infrastructure. At the planning assumptions, thirty daily 45-minute sessions cost **$29.93 at 8 Mbps** or **$37.22 at 16 Mbps**; six Plus hours plus thirty daily sessions cost **$37.69** or **$46.92**, excluding warm capacity, TURN, support, payment fees, and abuse. Full daily use can therefore make Plus contribution negative. — [FEATURE_MONETIZATION.md:439–453](../../FEATURE_MONETIZATION.md)
- One ready VM provides one interactive Engine session, not unlimited shared sessions. An always-on node at the placeholder assumptions would cost **$620.50/month after compute and fixed allocation**, before TURN/control/support and before accounting for unsalable idle/startup time. — [FEATURE_MONETIZATION.md:418–427](../../FEATURE_MONETIZATION.md)
- The detailed roadmap calls for at least **35% contribution margin on Plus at full monthly allowance**, followed by validation of the complete blended offer including daily use. It does not claim current profitability. — [FEATURE_MONETIZATION.md:429–437](../../FEATURE_MONETIZATION.md); [BUSINESS_ROADMAP.md:181–208](../../BUSINESS_ROADMAP.md)

### Inferences

Use this formula with real invoices and real payments:

```text
Contribution per order = cash price - processor fee - variable service cost
                       - support/refund/chargeback allocation
Break-even units       = ceil((450 + future fixed costs) / contribution per order)
```

The repository only supplies the first fee/fee-plus-cloud scenarios, so these are **lower-bound recovery scenarios**:

| Scenario | Contribution assumption | Units needed for ~$450 contribution | Arithmetic / interpretation |
| --- | ---: | ---: | --- |
| Locker Upgrade | $9.99 − ~$0.59 fees = **$9.40** | **48 upgrades** | 48 × $9.40 = $451.20 before delivery/support/refunds/compatibility costs. Gross sales = $479.52. — [FEATURE_MONETIZATION.md:455–457](../../FEATURE_MONETIZATION.md) |
| Custom skin, for users who already own the upgrade | $7.99 − ~$0.53 fees = **$7.46** | **61 skins** | 61 × $7.46 = $455.06 before three generation attempts, moderation, storage, support, and refunds. Gross sales = $487.39. — [FEATURE_MONETIZATION.md:323–331,455–457](../../FEATURE_MONETIZATION.md) |
| New buyer purchasing Locker Upgrade + first custom skin | ($9.40 + $7.46) = **$16.86** | **27 paired buyers** | 27 × $16.86 = $455.22 before all service costs. Gross sales = $485.46. This is not a guarantee that buyers will purchase both. — [FEATURE_MONETIZATION.md:314–331,455–457](../../FEATURE_MONETIZATION.md) |
| Plus, 8 Mbps, full six-hour allowance | $19.99 − $0.88 − $7.76 = **$11.36** | **40 subscriber-months** | 40 × $11.36 = $454.40 before daily-free usage, warm hosts, support, taxes, and chargebacks. Requires real cloud, which is not yet available. — [FEATURE_MONETIZATION.md:429–437](../../FEATURE_MONETIZATION.md) |
| Plus, 16 Mbps, full six-hour allowance | $19.99 − $0.88 − $9.70 = **$9.41** | **48 subscriber-months** | 48 × $9.41 = $451.68 before the same additional costs. This is a scenario, not a forecast. — [FEATURE_MONETIZATION.md:429–437](../../FEATURE_MONETIZATION.md) |

The break-even scenarios are deliberately **not** profitability claims:

- If each order has positive variable costs, more than 48 Locker sales, 61 custom sales, 27 paired buyers, 40 low-bitrate Plus subscriber-months, or 48 high-bitrate Plus subscriber-months will be needed. If contribution is zero or negative, no volume alone recovers the $450. The actual formula must use actual costs, not the placeholder scenario. — [FEATURE_MONETIZATION.md:367–393,455–457](../../FEATURE_MONETIZATION.md)
- Plus should not be the first recovery experiment: it requires an unavailable cloud service and can carry a large daily-free acquisition cost. A paid Locker product can be tested without selling cloud time, provided the original asset and payment gates pass. — [FEATURE_MONETIZATION.md:333–344,439–453](../../FEATURE_MONETIZATION.md)
- A 300-skin collection is not worth $2,397 merely because 300 × $7.99 equals that amount. Only accepted, legally usable, paid assets sold to real customers count toward recovery. Producing 300 before proving one would increase risk rather than validate the business. — [FEATURE_MONETIZATION.md:179–199,323–331](../../FEATURE_MONETIZATION.md)

**A focused $450 recovery experiment:**

1. **No-spend gate:** inventory the $450 deliverables/rights and stabilize native play. Do not commission more skins. — [BUSINESS_ROADMAP.md:280–293,295–305](../../BUSINESS_ROADMAP.md)
2. **Prototype gate:** prove one original avatar on one exact build, with preview/equip/restart/revocation. Do not include Epic, Retrac, Omen, or unaccepted AI output as merchandise. — [FEATURE_MONETIZATION.md:179–199](../../FEATURE_MONETIZATION.md)
3. **Demand gate:** recruit the 25–50-user private-alpha cohort, provide free local play, and measure real matches, retention, and stated purchase intent at $9.99/$7.99. Simulated checkout can test the flow but not payment demand. — [BUSINESS_ROADMAP.md:221–230,264–278](../../BUSINESS_ROADMAP.md)
4. **Payment gate:** after acceptance, enable a capped real-payment pilot with the real processor, webhook ledger, refund policy, and support process. Cap the number of orders so failures are affordable; do not promise recovery or unlimited availability. — [FEATURE_MONETIZATION.md:573–612](../../FEATURE_MONETIZATION.md)
5. **Recovery decision:** track actual contribution, refunds, generation/support time, and conversion. Compare actual results to the 48-upgrade / 27-paired-buyer recovery scenarios. If the prototype cannot retain users or produce positive contribution, stop rather than spending to “recover” sunk costs. — [BUSINESS_ROADMAP.md:295–305](../../BUSINESS_ROADMAP.md)
6. **Cloud decision:** run the GPU pilot only after the local/Locker evidence justifies it. Price/change Plus after actual costs and daily usage show positive blended contribution; $19.99 is not yet a validated price. — [FEATURE_MONETIZATION.md:429–474](../../FEATURE_MONETIZATION.md)

### Gaps

- The actual contribution margin cannot be calculated from the repository because AI/provider costs, support time, refunds, generation failures, infrastructure invoices, and payment credentials are unknown.
- The 48/61/27-unit scenarios assume the proposed prices are accepted by customers. No sales evidence establishes that.
- The $450 may not be recoverable even with a working product; recovery requires sufficient future sales and positive contribution. The sunk cost should not dictate another round of spending.

## What should be cut, kept, and shipped first?

### Takeaway

Cut breadth, keep the real-Engine/local-first foundation, and ship the smallest original-Locker product before cloud subscriptions or a large skin catalog. The first commercial slice should be original, verifiable, and paid only after native acceptance; Plus should remain disabled until cloud exists and its measured economics work.

### Cited Findings

- The product decision is that the real Rewynd Engine is the only game; the browser arena and fallbacks should not become the product. Local desktop play remains free, and paid products cannot create gameplay advantages. — [FEATURE_MONETIZATION.md:9–17,272–295](../../FEATURE_MONETIZATION.md)
- The “do not build too early” list includes a generic browser battle game, loot boxes, complex creator economy, a large cloud fleet before a real streamed match, custom cosmetics sold as Epic assets, AI skin sales before an original avatar works, mature content before safeguards, and unmetered/unlimited cloud. — [BUSINESS_ROADMAP.md:120–129](../../BUSINESS_ROADMAP.md)
- The detailed backlog also defers extra browser-arena eras, 3D lobby work, virtual currency, generic daily rewards, AI bot personalities, map editing, premium Battle Pass, arbitrary uploads, and every-era downloads. — [FEATURE_MONETIZATION.md:288–295](../../FEATURE_MONETIZATION.md)
- The immediate rollout starts with free Local, metered daily cloud capacity, and an original custom-Locker prototype. Plus, Locker Upgrade, and AI-skin checkout require separate proof/economics gates. — [BUSINESS_ROADMAP.md:172–179,210–249](../../BUSINESS_ROADMAP.md)
- The priority for original customization is one static original avatar through the existing exact-build path, without AI or checkout. Existing packs do not prove 1.8 compatibility or Rewynd ownership. — [FEATURE_MONETIZATION.md:179–188](../../FEATURE_MONETIZATION.md)

### Inferences

**Cut from the current launch scope (not necessarily delete from the repository):**

- **300 original skins as a launch deliverable.** Cut the batch to one original avatar; expand only after accepted assets and measured sales. — [FEATURE_MONETIZATION.md:179–199](../../FEATURE_MONETIZATION.md)
- **A full AI/NSFW pipeline, creator economy, premium Battle Pass, additional subscription tiers, hosted-server products, and broad marketing.** These add legal, moderation, payment, and support complexity before product value is proven. — [FEATURE_MONETIZATION.md:190–199,243–253,288–295](../../FEATURE_MONETIZATION.md)
- **Cloud fleet/always-on capacity and unlimited cloud.** Keep cloud off or tightly capped until actual GPU/session/egress costs are known. — [FEATURE_MONETIZATION.md:418–474,461–470](../../FEATURE_MONETIZATION.md)
- **Paid access to existing Epic/Retrac/Omen content.** These assets remain outside the paid product and require provenance/permission review. — [FEATURE_MONETIZATION.md:37,171–188,626–643](../../FEATURE_MONETIZATION.md)
- **The lightweight arena/fallback as a product.** It should not consume launch effort or become a substitute for the real Engine. — [FEATURE_MONETIZATION.md:9–17,44–51](../../FEATURE_MONETIZATION.md)

**Keep:**

- Free local real-Engine play, truthful build capabilities, exact-build gating, the shared downloader/cache, and native MCP/Athena read-back. These are the most valuable existing foundations and avoid forcing every user into cloud cost. — [FEATURE_MONETIZATION.md:27–42,297–304,459–470](../../FEATURE_MONETIZATION.md)
- The verified Retrac pak and its 41-item catalog as an **acceptance fixture**, not a product for sale. Install 8.51 and complete the native custom acceptance test. — [launcher/engine/native-locker.test.cjs:376–404](../../launcher/engine/native-locker.test.cjs); [AGENT_BRIDGE.md:158–166](../../AGENT_BRIDGE.md)
- Omen as a separate 3.6 acceptance task, with no assumption that Retrac evidence transfers. — [engine/backend/gamedata/custom/omen.json:1–7](../../engine/backend/gamedata/custom/omen.json)
- Migration `0003` and the browser/runner entitlement work as source foundations, while keeping production cloud and paid billing disabled until deployment/GPU/payment gates pass. — [AGENT_BRIDGE.md:149–156,173–175](../../AGENT_BRIDGE.md)

**Ship in this order:**

1. **Free local reliability + product truth.** Stabilize native launches/matches, remove misleading fallback claims, and show exact build/compatibility/storage status. This is the useful product even if paid features never launch. — [FEATURE_MONETIZATION.md:53–67,82–92](../../FEATURE_MONETIZATION.md)
2. **One original custom avatar + Locker vertical slice.** Prove original provenance, exact-build native appearance, persistence, and revocation. Keep existing local Locker behavior free; paid value must be additive. — [FEATURE_MONETIZATION.md:133–199,297–304](../../FEATURE_MONETIZATION.md)
3. **The $9.99 Locker Upgrade, only after the above works and real billing is ready.** This is the first plausible recovery offer because it does not require cloud availability and has a known fee-only recovery target of 48 sales before other costs. — [FEATURE_MONETIZATION.md:314–321,455–457](../../FEATURE_MONETIZATION.md)
4. **The $7.99 custom skin as a bounded concierge pilot.** Measure three-attempt costs, moderation, support, refunds, and item-level entitlements. The 27 paired-buyer scenario is a recovery target, not a promise. — [FEATURE_MONETIZATION.md:323–331,455–457](../../FEATURE_MONETIZATION.md)
5. **Metered cloud/Plus last.** Finish production migrations and GPU acceptance, measure actual costs, then test the daily allowance and $19.99 Plus in a small cohort. Change price/allowances if positive blended contribution cannot be achieved. — [FEATURE_MONETIZATION.md:333–344,367–474](../../FEATURE_MONETIZATION.md)

### Gaps

- A launch decision still requires native stability evidence, exact 8.51 installation, original-avatar acceptance, real payment credentials, and legal/provenance review.
- The proposed order is a business recommendation based on implementation evidence and unit-economics scenarios; there is no guarantee that the Locker Upgrade will sell or that $450 will be recovered.
