# Kitekiln • Android architecture and MVP roadmap

**Scope.** The first slice runs locally on Sunbell Haven with simulated rivals. The server, cloud saves, live events, purchases and advertisements below are proposed production work. Keep local test balances isolated from live accounts.

## Technology choices

| Layer | Recommendation | Why |
| --- | --- | --- |
| Android client | Unity 6.3 LTS, C#, portrait, built-in renderer for the prototype | Curved flight paths and layered islands suit 3D. A small scene keeps early testing practical on lower-end phones. |
| Rules | Pure C# library shared by local simulation and server | One set of route, pricing and reward rules can run deterministic tests without rendering. |
| Identity | Firebase Authentication, guest account followed by account linking | Let players try the game quickly and link before using paid or social features. |
| API | ASP.NET Core on Cloud Run, colocated with Firestore | C# supports shared rules. Stateless request handlers suit asynchronous turns. |
| Durable state | Cloud Firestore in Native mode | Transactions can reserve resources, settle two-player encounters and record a receipt together. |
| Scheduled work | Cloud Scheduler and Cloud Tasks | Close events, expire encounters and retry external work with idempotent jobs. |
| Live operations | Versioned server rules in Firestore, Firebase Remote Config for presentation | Clients can update event banners independently. The API selects active rules and rewards. |
| Store and ads | Unity IAP with Google Play Billing, Google Mobile Ads SDK for AdMob | Use Play purchase verification and rewarded ad server-side verification before granting value. |

Keep the mobile client behind a session interface. Its local adapter computes a result directly. Its online adapter sends a command, then renders the accepted route and resource deltas. If a request times out, show a pending state and retry with the same command ID. Allow offline practice on a separate profile. Only the server can advance a live account.

## Player data

[Example player profile](player-profile.json) shows an in-progress API response. It combines the private player record and one Atlas set. Use UTC ISO 8601 on the wire and Firestore timestamps in storage. Store currency in whole units and validate all balance changes with checked integer arithmetic.

| Firestore path | Fields and constraints |
| --- | --- |
| `players/{uid}` | Schema version, monotonic revision, wallet, Breeze, board and node, five Skywork levels, ward count, daily claim day and update time. Use the verified identity as the key. |
| `players/{uid}/atlas/{setId}` | Map of discovery ID to count. Missing means zero. Three copies make two available to trade. Track completion claims separately. |
| `players/{uid}/islands/{boardId}` | Completed Skyworks and decorations for revisits. Archive and advance in one transaction. |
| `players/{uid}/commands/{id}` | Request fingerprint, resulting revision, response, rules version and server time. |
| `players/{uid}/ledger/{entryId}` | Append-only deltas, reason and source command or entitlement ID. Never store payment credentials here. |
| `encounters/{id}` | Attacker, defender, type, expiry, reserved risk, challenge state and result. Restrict reads to the API. |
| `events/{id}/entries/{uid}` | Division, score, time the score was reached and public alias. Query by division, then score descending, time ascending and UID for stable ties. |
| `rules/{version}` | Immutable routes, costs, reward tables, event windows and client compatibility. Pin a version for each active event. |

Use separate public projections for display names, cosmetics and scores. Deny direct mobile reads and writes to private Firestore data. Grant only the service identities the permissions they need. Handle schema migrations explicitly and reject writes from unsupported client versions.

## First island economy

- Begin at Launch Dock, node 0 on `sunbell-haven`, with 120 Sunshards, zero Prismstones and one Wind Ward. Cap wards at three.
- Regenerate one Breeze every 300 seconds up to 60. At capacity clear the timer. Spending from full starts a new interval. Below capacity preserve partial intervals, including after a reconnect. Use server time online.
- Sail Power costs 1, 2 or 5 Breeze. One launch draws a single flight distance. Distances 1–6 have weights 10, 15, 25, 25, 15 and 10 percent. The mean is 3.5 nodes. Display the eligible multiplied payouts before launch.
- An upgrade from level `L` costs `100 + 50 × L` Sunshards for levels 0–4. Each Skywork costs 1,000 to finish. Five cost 5,000, leaving 4,880 to earn after starting funds.

Before tuning prices, simulate each route policy and Sail Power across many seeds. Measure median and 90th-percentile Breeze spent to awaken the island, time to the first upgrade, free refills and duplicate rates. Check whether a single route dominates. A full refill takes five hours, so monitor how often players leave without a meaningful next action.

## Authoritative turn and social settlement

1. Send `POST /v1/launch` with a command ID, expected revision, legal route preference and Sail Power. Verify the Firebase ID token, rate-limit requests and use Play Integrity signals for risk assessment. Ignore client claims about rewards, time, opponents or rolls.
2. Check the receipt **before** the revision. Return the recorded result for an identical retry. Reject reuse with a different payload. On a stale new command return a conflict and refresh the profile.
3. In one transaction, read all affected records, regenerate Breeze, validate the route and cost, and resolve the turn. Generate random draws on the server and keep them stable across transaction retries. Record the route, landing, resource changes, event points, revision and receipt atomically. Never send notifications inside a retriable transaction.
4. Animate the returned path. After a disconnect, recover by command ID or load the latest profile. Use separate commands for upgrades and daily claims. Key the latter by UID and UTC day to prevent double grants.

For Mischief Gust and Cloud Salvage, choose eligible targets server-side with cooldowns and a maximum offline loss budget. Return a short-lived encounter ID and limited public details. Validate player input against the stored challenge and consume the encounter once. A gust consumes one available ward or applies temporary disruption. A salvage debit cannot exceed reserved cargo. Release reservations on expiry. Update both affected accounts, receipts and activity histories atomically. Block self-targeting, repeated harassment and loss of permanent building levels.

For tournaments, derive points from settled actions only. At close, freeze standings, paginate by the ranking index and award once per event and player. Use the same claim pattern for Atlas sets and partner rewards. Track retry rates, stuck reservations, balance mismatches and ungranted purchases.

## Delivery milestones

| Milestone | Work | Acceptance checks |
| --- | --- | --- |
| 1 · Core prototype | Flight splines, branches, weighted distance, Sail Power, tile triggers, Breeze, Skyworks and local persistence. | Test every roll boundary, route wrap and fork. Reject unaffordable actions. Verify one payout per landing, pause and resume, and all 25 upgrades on an Android device. |
| 2 · Social and collections | Link accounts, move live saves to the API, enable asynchronous gust and salvage challenges, wards, Sky Atlas UI, duplicate exchange and daily rewards. | Two devices converge after a lost response. Concurrent attacks cannot spend one ward twice. Expired challenges release cargo. A daily or collection reward grants once. |
| 3 · Monetization and LiveOps | Google Play purchases, optional rewarded video, event configuration, milestone tracks and ranked divisions. | Test licensed purchases, pending orders, refunds, duplicate callbacks and unavailable ads. Verify event close, ranking ties, claim retries and config rollback in staging. |

### Commercial safeguards

Verify package, product and purchase state through the [Google Play Developer API](https://developer.android.com/google/play/billing/security). Grant only purchased orders, once per purchase token across accounts. Commit the entitlement and queue consumption or acknowledgement together. Retry until confirmed, and reconcile refunds and revocations. Keep server credentials out of the app.

Offer **+10 Breeze** only when at least ten units fit under the cap. Bind the [AdMob verification callback](https://developers.google.com/admob/android/ssv) to a single-use player offer and deduplicate transaction IDs. If energy refills during the ad, hold the full grant for later claim. Use test ads until release. A failed ad must leave play available.

Validate event start and end times, reward budgets and supported app versions before activation. Roll out in stages. Keep a last-known-good version and a server switch to stop new entries while honoring earned claims.

## Google Play release gate

- Install the matching Unity Android Build Support, SDK, NDK and OpenJDK. Choose a permanent application ID, increment version codes, build an IL2CPP ARM64 Android App Bundle and enroll in Play App Signing. Keep the upload key outside source control.
- Check current [target API requirements](https://developer.android.com/google/play/requirements/target-sdk), [16 KB page support](https://developer.android.com/guide/practices/page-sizes) across native plugins and [Billing Library deadlines](https://developer.android.com/google/play/billing/deprecation-faq) before submission.
- Profile real low- and mid-range devices, including thermal behavior, startup, frame pacing, safe areas, suspend, network loss and recovery. Run internal testing, the Play pre-launch report and any required closed test before staged release.
- Clear the working title and asset rights. Complete privacy policy, Data safety, audience, advertising consent, content rating and account deletion requirements. Document actual SDK data collection. Verify store screenshots and purchase disclosures against the release build.

## Initial pacing results

The headless simulation uses 1,000 seeds per combination, a full initial tank, four simulated rivals and perfect cargo recall. It holds the route and multiplier fixed and advances time only to refill when blocked. Each run stops once the player can afford the entire island. These are simulated outcomes, with no player telemetry.

| Current | Power | Mean launches | Mean wait (minutes) | Finished without waiting |
| --- | ---: | ---: | ---: | ---: |
| Gold | 1 | 60.1 | 0.0 | 100.0% |
| Gold | 2 | 30.9 | 0.3 | 97.2% |
| Gold | 5 | 13.0 | 15.1 | 48.1% |
| Azure | 1 | 68.2 | 0.0 | 100.0% |
| Azure | 2 | 35.1 | 0.7 | 95.5% |
| Azure | 5 | 14.7 | 32.3 | 24.4% |

Breeze pickups return up to three units regardless of power. At ×5 these pickups offset a smaller share of the cost, and fewer launches increase variance. Keep ×1 as the initial setting. In playtests compare switching back to ×1 when low with a larger refill on Azure. Track collection completion alongside building speed before changing the rewards.
