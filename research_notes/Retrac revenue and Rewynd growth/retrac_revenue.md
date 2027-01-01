# Project Retrac monetization, community evidence, and lessons for Rewynd

## What exact paid products/tiers and prices are publicly documented, and at what dates?

### Takeaway
Retrac's live public store API, checked on **2027-01-01**, listed nine available one-time donation offers priced from **£10 to £100**. A separate archived Retrac storefront documents five packages in February 2025; later Discord topic summaries supply approximate, conflicting prices and contents, so they should not be treated as an authoritative price history.

### Cited Findings

**Authoritative live offer (snapshot: 2027-01-01).** The public endpoint returned `available: true`, `type: "single"`, and `multiPurchase: false` for all nine products. Prices below are GBP; the store's own UI describes these as one-time donations, not subscriptions. — [Live product catalog](https://fiscal-service-prod.retr.ac/api/store/products); [store UI](https://retrac.site/store)

| Product | Live price | Publicly listed rewards/details | Primary source |
| --- | ---: | --- | --- |
| Ultimate Tier (`package.ultimate`) | £100 | “Ultimate Locker!” and custom Discord role | [Live product record](https://fiscal-service-prod.retr.ac/api/store/product/package.ultimate) |
| Fire Tier (`package.ruby`) | £15 | Exclusive cosmetics, priority support, custom Discord role; description says remixed versions of popular custom cosmetics | [Live product record](https://fiscal-service-prod.retr.ac/api/store/product/package.ruby) |
| Crystal Tier (`package.crystal`) | £35 | Crystal Locker, OG Styles, private-channel access, custom Discord role; tagged “Only available for a limited time!” | [Live product record](https://fiscal-service-prod.retr.ac/api/store/product/package.crystal) |
| Champion Tier (`package.fncs`) | £20 | Champion cosmetics, axe, dances, “Leave your mark!”, custom Discord role | [Live product record](https://fiscal-service-prod.retr.ac/api/store/product/package.fncs) |
| Gamer Tier (`package.gamer`) | £15 | Gaming skins, priority support, custom Discord role | [Live product record](https://fiscal-service-prod.retr.ac/api/store/product/package.gamer) |
| Music Tier (`package.carti`) | £15 | Music skins, Music dances, custom Discord role | [Live product record](https://fiscal-service-prod.retr.ac/api/store/product/package.carti) |
| Television Series Tier (`package.tv`) | £15 | Popular outfits + 1,500 currency, private-test access, custom Discord role; API also lists a recurring “Fortnightly Currency” reward every 14 days | [Live product record](https://fiscal-service-prod.retr.ac/api/store/product/package.tv) |
| Glorious Gliders Tier (`package.gliders`) | £10 | Popular gliders + 5,000 currency, custom Discord role | [Live product record](https://fiscal-service-prod.retr.ac/api/store/product/package.gliders) |
| OG Tier (`package.og`) | £20 | OG skins, pickaxes, dances, custom Discord role; API also lists recurring 1,500 currency every 14 days | [Live product record](https://fiscal-service-prod.retr.ac/api/store/product/package.og) |

- The live storefront code renders `type: "single"` as “One time donation” and “once”; recurring rewards are a separate display from recurring billing. Thus the 14-day currency grants above are not, by themselves, evidence of a recurring charge. — [Product-page implementation](https://retrac.site/assets/page-BIX8kSjW.js)
- **Archived official storefront, 2025-02-10/11:** the five packages shown were Crystal **£35** (also displayed with a £65 struck-through price), FNCS **£20**, OG **£20**, Carti **£15**, and Gamer **£15**. This is a dated snapshot, not proof that those offers or prices remained unchanged afterward. — [Wayback snapshot, 2025-02-10](https://web.archive.org/web/20250210131302id_/https://shop.retrac.site/); [second snapshot, 2025-02-11](https://web.archive.org/web/20250211235638id_/https://shop.retrac.site/)
- The 2025 names “FNCS” and “Carti” differ from the current display names “Champion” and “Music,” although the current underlying IDs remain `package.fncs` and `package.carti`. Current names/prices should be used for the live offer; historical names should remain attached to the 2025 snapshot. — [2025 archived catalog](https://web.archive.org/web/20250210131302id_/https://shop.retrac.site/); [current Champion record](https://fiscal-service-prod.retr.ac/api/store/product/package.fncs); [current Music record](https://fiscal-service-prod.retr.ac/api/store/product/package.carti)

**Discord summaries — useful leads, not verified official announcements.** Every page says “Summarized from recent messages, might be inaccurate.” The relative dates below are what Discord displayed when the pages were retrieved on 2027-01-01; they do not provide exact message dates or verbatim speaker context.

- “Retrac subscription tiers and perks” (displayed **2mo ago**) said Fire was needed for a skeleton skin, Ultimate included around 70 custom Retrac-made skins, and Crystal unlocked cosmetics from Chapter 1 Season 1 through Chapter 2 Season 4. — [Discord summary](https://discord.com/topics/1245422202480758889/1568581892305846385)
- “Retrac tiers and dev locker” (displayed **1mo ago**) said a Dev Locker required a **$1,000 donation** or creator qualifications; it described Ultimate as roughly 70 skins, over 300 emotes, 3–4 pickaxes, 2 backblings, 1 glider, and select custom-series items. The current public store has no separate Dev Locker product, so this remains an unverified community-summary claim rather than a confirmed live offer. — [Discord summary](https://discord.com/topics/1245422202480758889/1576106808559534151); [live catalog for comparison](https://fiscal-service-prod.retr.ac/api/store/products)
- “How to buy skin packs” (displayed **2mo ago**) said full locker cost around **125** (no currency stated), purchases were made through launcher donations, and rewards applied automatically; it also said “custom skins are not currently available or supported,” which conflicts with other summaries and the live Fire/ Ultimate descriptions. — [Discord summary](https://discord.com/topics/1245422202480758889/1571320424258609214)
- “Retrac locker pack breakdown” (displayed **3w ago**) said Ultimate cost around **€25**, contained nearly everything except developer items, and Crystal contained everything except the Retrac series. That price conflicts with both the live £100 Ultimate price and other Discord summaries. — [Discord summary](https://discord.com/topics/1245422202480758889/1581995652777250877)
- “Retrac donations & vbucks” (displayed **3mo ago**) said there was no full locker, Crystal cost approximately **€43**, and Ultimate approximately **€120**; “Unlocking items in Retrac” (displayed **2w ago**) said Crystal cost **€35 or $44** and players started with an empty locker. These are approximate community-summary figures, not authoritative multi-currency prices. — [Donations/V-Bucks summary](https://discord.com/topics/1245422202480758889/1558487514023596286); [Unlocking-items summary](https://discord.com/topics/1245422202480758889/1584043991974944880)

### Inferences
- Retrac monetized a free game through **paid bundles of cosmetics, in-game currency, Discord roles, support/private access, and other perks**, rather than charging for the launcher itself. This is an inference from the free-play FAQ and live offer contents. — [Free-play FAQ](https://retrac.site/); [live catalog](https://fiscal-service-prod.retr.ac/api/store/products)
- The only exact, current prices that should be quoted without caveats are the live API prices. The 2025 archive is exact for that archived date; Discord figures are approximate and often contradictory. — [Live catalog](https://fiscal-service-prod.retr.ac/api/store/products); [2025 archive](https://web.archive.org/web/20250210131302id_/https://shop.retrac.site/)

### Gaps
- No authoritative public source was found giving the complete item-by-item contents of each current locker/tier. The store exposes detailed reward tiles after account authentication; the public product record mostly lists bundle headings. — [Product-page reward-loading implementation](https://retrac.site/assets/page-BIX8kSjW.js)
- No reliable public changelog of price changes was found. Do not infer that the current £10–£100 prices applied in 2025, or that archived prices still apply now.
- The supposed $1,000 Dev Locker is not corroborated by the live public catalog and should not be presented as a current standard tier. — [Discord Dev Locker summary](https://discord.com/topics/1245422202480758889/1576106808559534151); [live catalog](https://fiscal-service-prod.retr.ac/api/store/products)

## How did cosmetic entitlements, donations, checkout, and free-versus-paid access work?

### Takeaway
Retrac combined a completely free launcher/account/game with optional paid digital rewards. Its legal terms call payments voluntary donations rather than purchases, but also describe immediate delivery of account-linked digital assets, invoices, refunds, gifts, coupons, and revocable item licenses.

### Cited Findings

**Free versus paid — official documentation**

- Retrac states that downloading the launcher, creating an account, and playing on its servers are all free. The paid products are therefore optional, not the price of admission. — [Official homepage/FAQ](https://retrac.site/)
- The official site identifies the supported version as Fortnite Chapter 2 Season 4 / 14.60, with dedicated servers; it also says Retrac is not affiliated with or endorsed by Epic Games. — [Official homepage/FAQ](https://retrac.site/); [official OG page](https://retrac.site/og-fortnite)
- What is **not** established by the free-play FAQ is that every cosmetic or every game feature is free. The current paid catalog explicitly sells lockers, skins, dances, currency, and other perks. — [Free-play FAQ](https://retrac.site/); [live catalog](https://fiscal-service-prod.retr.ac/api/store/products)

**Donation and entitlement mechanics — official documentation**

- Terms effective **2026-12-29** define a donation as a voluntary contribution toward running Retrac, not a purchase of goods/services. They say donations have no real-world value and “do not entitle you to anything,” while the Service Agreement says Retrac may add digital assets as a thank-you at its discretion. — [Terms §5](https://retrac.site/terms); [Service Agreement §2](https://retrac.site/service-agreement)
- The Service Agreement says digital assets are licensed to the account on a limited, personal, non-exclusive, non-transferable, revocable basis. They cannot be cashed out or transferred outside the service; Retrac can remove assets for refunds, chargebacks, enforcement, modification, or discontinuation. — [Service Agreement §2](https://retrac.site/service-agreement)
- Assets are added once the payment provider confirms payment. The agreement also says the donor requests immediate delivery and receives an invoice; payment details are handled by the provider rather than stored by Retrac. — [Service Agreement §3](https://retrac.site/service-agreement)
- The account is Discord-linked. Checkout asks the user to sign in before paying, and the payment flow posts product IDs to Retrac's checkout endpoint before redirecting to the payment provider. — [Official account FAQ](https://retrac.site/); [checkout implementation](https://retrac.site/assets/page-BIX8kSjW.js)
- The current product API lists `allowedPaymentProviders: ["paypal"]`, while the legal terms say PayPal and Polar.sh process donations and the storefront code supports “Debit & Credit Cards” through Polar. At the 2027-01-01 snapshot, the live allowed-provider field only enabled PayPal; it would be incorrect to claim card checkout was necessarily available to every user then. — [Live catalog](https://fiscal-service-prod.retr.ac/api/store/products); [Terms §5](https://retrac.site/terms); [checkout implementation](https://retrac.site/assets/page-BIX8kSjW.js)
- All nine live offers were one-time products. The site and terms nevertheless contain subscription machinery: recurring billing, cancellation from a transaction page or PayPal, and benefits lasting through the paid period. That establishes capability, not the existence of a current subscription offer. — [Live catalog](https://fiscal-service-prod.retr.ac/api/store/products); [Terms §5](https://retrac.site/terms); [Service Agreement §4](https://retrac.site/service-agreement)
- The refund rule in the 2026-12-29 terms is restrictive: a donation is eligible only if requested within **7 days** and the user has **not played more than 10 matches using cosmetics/items granted with the donation**. Refunds/reversals remove the associated items, currency, and benefits. — [Terms §5](https://retrac.site/terms); [Service Agreement §5](https://retrac.site/service-agreement)
- The cart supports coupons and “Send as a gift”; the latter produces a code to share after payment. It also handles already-owned, non-multi-purchase products as gifts. — [Cart implementation](https://retrac.site/assets/page-BskZmDrd.js)

**Discord summaries — community claims, not official proof**

- One summary says purchased tiers automatically deliver content to the account; another says items usually appear instantly but may require a game restart or launcher re-login. These broadly agree with the official statement that assets follow provider confirmation, but they are not independent transaction evidence. — [Purchase summary](https://discord.com/topics/1245422202480758889/1571320424258609214); [delivery summary](https://discord.com/topics/1245422202480758889/1576106808559534151)
- One summary claims V-Bucks could be earned from kills, while another describes an initially empty locker. These claims were not corroborated by an official FAQ or earn-rate table during this research. — [Donations/V-Bucks summary](https://discord.com/topics/1245422202480758889/1558487514023596286); [empty-locker summary](https://discord.com/topics/1245422202480758889/1584043991974944880)

### Inferences
- Despite the “donation” wording, the commercial mechanism is a **free-to-play service with paid supporter tiers and account-delivered digital rewards**. Calling it a donation does not erase the reward-based value proposition. — [Service Agreement §§2–3](https://retrac.site/service-agreement); [live catalog](https://fiscal-service-prod.retr.ac/api/store/products)
- Retrac's model blends cosmetic revenue with community perks (roles, private channels, priority support, private tests), rather than relying only on individual skin sales. — [Live catalog](https://fiscal-service-prod.retr.ac/api/store/products)
- Retrac's paid custom cosmetics are their own product content. They are not evidence that Rewynd owns the Retrac assets already present in Rewynd's repository. Rewynd's audit explicitly calls the Retrac/Omen packs curated third-party foundations and says they are not paid products. — [Rewynd FEATURE_MONETIZATION.md §2, Locker row](../../FEATURE_MONETIZATION.md)

### Gaps
- No official source found here specifies exact free-cosmetic inventory, currency earn rates, or which gameplay features are available at each free/paid level.
- No public evidence was found of the complete entitlement ledger, grant logic, or transaction ledger; the live site exposes only the public product/checkout interface. No transaction was performed during this research.
- The legal terms describe a discretionary, revocable license. They do not prove that Retrac owns every Epic or third-party asset distributed through the game. — [Service Agreement §2](https://retrac.site/service-agreement)

## What is actually known about Retrac's community, distribution, and commercial scale?

### Takeaway
Retrac has unusually large public Discord counters and storefront sales/buyer counters, but none of those metrics is a verified active-player count or a revenue statement. Sales/buyer counters are more meaningful than member counts, yet still lack an audited methodology, timeframe, refunds, or revenue figures.

### Cited Findings

**Distribution and community surface**

- Retrac distributes through its official website and Discord, warns that downloads elsewhere are unofficial, and requires Discord sign-in. Its official launcher is for 64-bit Windows 10/11; the FAQ says no Epic account is needed. — [Official homepage/FAQ](https://retrac.site/)
- The official site links Discord, TikTok, X/Twitter, and YouTube accounts, and provides public player statistics, leaderboards, tournaments, and skin-usage trackers. These are real distribution/retention surfaces, but their existence alone does not establish total users. — [Official site](https://retrac.site/); [public tracker](https://retrac.site/tracker)

**Public metrics, with limitations**

- Discord's public Retrac topics pages displayed **1,319,574 members** and **129,481 online** when retrieved on 2027-01-01. These are Discord-displayed server metrics, not a count of active Retrac players, concurrent game players, or paying customers. — [Discord topics page showing server metrics](https://discord.com/topics/1245422202480758889/1571320424258609214)
- An archived official Retrac storefront dated **2025-02-10** displayed **181 sales, 147 buyers, and a 4.90 rating**. This is direct evidence that the project had paying customers at that time; it is not evidence of profit or revenue. — [Wayback storefront snapshot](https://web.archive.org/web/20250210131302id_/https://shop.retrac.site/)
- A web-search index result for `shop.retrac.site`, retrieved on 2027-01-01, displayed **11.9K sales, 8.86K buyers, and 4.96 rating**. The host did not resolve during direct retrieval, so these should be labeled **search-indexed storefront counters**, not live audited totals. — [Retrac storefront](https://shop.retrac.site/); [reviews page](https://shop.retrac.site/feedback)
- The storefront counters are more commercially relevant than the Discord member count, but the public pages do not define whether sales include repeat purchases, gifts, subscriptions, refunded transactions, or all historical storefront activity. — [2025 storefront counter](https://web.archive.org/web/20250210131302id_/https://shop.retrac.site/); [current indexed storefront](https://shop.retrac.site/)

### Inferences
- Retrac's distribution strategy appears to combine free access, a central Discord community, creator/social content, and account-linked rewards. Discord summaries also claim creators could receive Ultimate/Dev Locker access for streaming or meeting view thresholds, but because that claim is only in auto-generated summaries it should be treated as a possible creator program, not confirmed policy. — [Official site](https://retrac.site/); [Discord creator/Dev Locker summary](https://discord.com/topics/1245422202480758889/1576106808559534151)
- The sales/buyer counters indicate commercial adoption; however, multiplying either counter by a current tier price would be invalid. Prices, discounts, product mix, repeat purchases, gifts, refunds, and the counters' time window are unknown. — [2025 archived storefront](https://web.archive.org/web/20250210131302id_/https://shop.retrac.site/); [live prices](https://fiscal-service-prod.retr.ac/api/store/products)

### Gaps
- No reliable public disclosure of **gross revenue, net revenue, profit, costs, refunds, processor fees, or revenue by tier** was found. No revenue/profit figure should be invented from these counters.
- No verified DAU, MAU, concurrent-player count, registered-player count, paid conversion rate, retention, or churn data was found.
- The sales/buyer counters do not disclose methodology. Even the later counter should not be represented as independently audited or as a number of unique current players.

## Which methods are legitimately reusable by Rewynd without copying third-party assets or implying Epic endorsement?

### Takeaway
Rewynd can reuse the business mechanics—free baseline, account-linked entitlements, original supporter cosmetics, tiered perks, gifts/coupons, and community-led distribution—while keeping all Retrac/Omen/Epic assets outside its paid products. The safest application is original content plus clear build compatibility and provenance, not cloning Retrac's catalog or branding.

### Cited Findings

- Rewynd's own roadmap already adopts a free local experience and says paid features should fund convenience/infrastructure, not power. It also requires an independent brand and prohibits “official,” “endorsed by,” Retrac-powered, FMod-powered, or confusingly similar branding. — [BUSINESS_ROADMAP.md §§2–5](../../BUSINESS_ROADMAP.md)
- Rewynd's current commercial hypothesis is free local play plus daily free cloud time, one Plus subscription, a proposed Locker Upgrade, and original custom skins. The prices—Plus **$19.99/month**, Locker Upgrade **$9.99 one-time**, and original AI-assisted custom skin **$7.99**—are explicitly hypotheses, not live products or evidence of completed checkout. — [BUSINESS_ROADMAP.md §5](../../BUSINESS_ROADMAP.md); [FEATURE_MONETIZATION.md opening decisions](../../FEATURE_MONETIZATION.md)
- The Rewynd repository has **41 exact-build Retrac custom outfits** in addition to **3,062 official outfits**. The same audit says Retrac customs require exact **CL-6165369 (8.51)** and a verified custom pak; they are third-party content and not evidence of Rewynd ownership or compatibility with Chapter 1 build 1.8. — [AGENT_BRIDGE.md native-integration notes, lines 162–166](../../AGENT_BRIDGE.md)
- The Rewynd monetization audit is explicit that existing Omen/Retrac packs are third-party foundations, that there is no implemented paid Locker Upgrade or custom-skin entitlement ledger, and that existing Epic/Retrac/Omen assets must not be sold. — [FEATURE_MONETIZATION.md §2, Locker row](../../FEATURE_MONETIZATION.md)
- Rewynd's proposed custom-cosmetic path requires original Rewynd-owned art, an original base avatar/mesh/rig/materials, build-specific verification, signed assets, and item-level entitlements. Recoloring an Epic item or placing an existing custom pak in the launcher does not establish ownership. — [FEATURE_MONETIZATION.md §§P3 and custom-skin pipeline](../../FEATURE_MONETIZATION.md)
- Retrac's public checkout mechanics that could be reused include account-linked delivery, one-time products, gift codes, coupons, invoices, and a clear cancellation/refund policy. Reusing those mechanics does not require copying Retrac code, art, tier names, pak files, or reward assets. — [Retrac Service Agreement](https://retrac.site/service-agreement); [Retrac cart implementation](https://retrac.site/assets/page-BskZmDrd.js); [Rewynd provenance requirements](../../BUSINESS_ROADMAP.md)

### Inferences

**Recommended application for Rewynd**

1. **Reuse the free-to-paid funnel, not Retrac's catalog.** Keep local desktop play useful and free; charge only for validated cloud convenience and Rewynd-owned cosmetics/perks. This follows both Retrac's free-to-paid structure and Rewynd's local-first strategy. — [Retrac free-play FAQ](https://retrac.site/); [Rewynd BUSINESS_ROADMAP.md](../../BUSINESS_ROADMAP.md)
2. **Separate the 41 Retrac customs from paid merchandise.** They may remain clearly labeled third-party compatibility content where permitted, but they must not be marketed as Rewynd-owned skins or bundled into a Locker Upgrade for sale. — [AGENT_BRIDGE.md lines 162–166](../../AGENT_BRIDGE.md); [FEATURE_MONETIZATION.md Locker row](../../FEATURE_MONETIZATION.md)
3. **Prove one original cosmetic before offering packs.** Retrac demonstrates the appeal of bundles; Rewynd first needs one original avatar, exact-build equip/persistence, and an item-level entitlement ledger. Only then is a paid custom skin or locker bundle technically honest. — [FEATURE_MONETIZATION.md custom-skin pipeline and Locker row](../../FEATURE_MONETIZATION.md)
4. **Use community perks carefully.** Discord roles, private tests, supporter recognition, and early access are Retrac mechanics that Rewynd can adapt; however, perks should not imply paid gameplay advantages or falsely suggest that cloud capacity exists. — [Retrac live catalog](https://fiscal-service-prod.retr.ac/api/store/products); [Rewynd cloud/proof requirements](../../FEATURE_MONETIZATION.md)
5. **Build distribution before broad paid acquisition.** Retrac's official-site/Discord/social surfaces are reusable patterns. Rewynd's own plan is closed invites, real development videos, a community hub, and creator early access. Those methods can be adopted without using Fortnite/Epic imagery or claiming endorsement. — [Retrac official site](https://retrac.site/); [Rewynd community-distribution plan](../../BUSINESS_ROADMAP.md)
6. **Do not copy Retrac's pricing or legal wording blindly.** Rewynd has different costs and products. Its pricing should be validated against measured cloud cost and actual asset-generation cost, with professional review of game-file distribution, custom cosmetics, trademarks, payments, refunds, and asset licenses. — [Rewynd pricing/legal roadmap](../../BUSINESS_ROADMAP.md)

### Gaps
- Retrac's permission, asset ownership, and exact licensing terms for its custom cosmetics are not public in the sources reviewed. Seeing those assets in Rewynd's repository does not grant resale rights. — [Rewynd asset/provenance rules](../../BUSINESS_ROADMAP.md)
- Rewynd still needs an original-asset/provenance review, build compatibility proof, and an item-level entitlement ledger before monetizing custom cosmetics. The 41 Retrac outfits are neither a substitute for original art nor proof of 1.8 compatibility. — [FEATURE_MONETIZATION.md custom-skin pipeline](../../FEATURE_MONETIZATION.md); [AGENT_BRIDGE.md lines 162–166](../../AGENT_BRIDGE.md)
- Retrac's public metrics cannot validate Rewynd's pricing, margins, or launch readiness. Rewynd needs measured demand and cost data rather than extrapolating from Discord members or storefront counters. — [Rewynd pricing/economics roadmap](../../BUSINESS_ROADMAP.md); [Retrac counter sources](https://shop.retrac.site/)
