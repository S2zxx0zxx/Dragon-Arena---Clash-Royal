# Dragon Arena V5 — Gemini CLI final execution handoff
Owner directive 2026-12-02 (IST). Implementation-first. This is a completion handoff, not a new feature proposal or another audit phase.

## Mission and exact checkpoint
Finish the original working Dragon Arena V4/P13 R4 game with the owner-approved V5 R2 upgrade, using the actual existing private Unity project. Integrate the existing code, scene/prefab/controller/SDK bindings, fix real defects, build and deliver a fresh installable V5 Android QA APK, push actual authorized changes and verified evidence to GitHub, and safely merge into main only after actual acceptance. The owner has requested final merge after verification. No release signing, Play upload, public publication, or private licensed source redistribution is authorized by that request. Use only owned or licensed code, art, branding and services; reference geometry and behavior are requirements, not permission to copy third-party protected assets/code. No new features, invented screens, prices, rules, SDK identifiers, credentials, fake test evidence, or cosmetic-only completion.

- Repository: S2zxx0zxx/Dragon-Arena---Clash-Royal; draft/open/unmerged PR #6.
- Development branch: feat/dragon-arena-v5-major-upgrade.
- Verified pre-handoff implementation HEAD: 08fe288a91522ae6aecbd58f27e0f12a8389b4f3; 238 commits, 177 changed files. New handoff-only commits may follow. Fetch actual HEAD before writing, reconcile safely; never reset/force-push someone else's changes.
- Protected baseline main: b6d130742a87c11840e77510f2744eeaf4672da8; PR4 head a9e2efe3e7cf1ab852e18b68f553a64021b87497; PR5 head c318902ed8e30ff9e17a1ad9e5aeedafbb8de445 (current PR6 base). Do not modify PR4/PR5 branches; main only via owner-authorized final verified merge. If concurrent main changes, conflicts, new protected ref changes or unexpected inherited PR4/5 changes occur, reconcile and verify before merge, never silently overwrite.
- At pre-handoff HEAD, 32/32 workflow runs completed successfully. Targeted QA run 46703636378; original schema1 and schema2 test steps passed. At implementation commit 59df5e99ea4b7dd4b50ac8b8f546e787c4fc492e, run 46703381704/job 142842757898 logs verified 9/9 + 23/23 synthetic fixture tests. Not 32 native gameplay tests. The legacy V3 web-game Android preview is NOT the desired Unity V5 APK.
- 30 active V5 tasks: V5-00 owner-local accepted historically; 29 public contract implementations partial; zero independently accepted complete native V5 tasks. V5-15/16/17 deferred owner. All 31 remediation IDs must remain traceable. F01 blocked by ChatGPT byte-access runtime failure; F02 verifier implementation and fixture acceptance passed, native application pending; F03–F11 not started. Do not re-create existing contracts or repeat unchanged successful test cycles. This handoff itself does not change any implementation status.

## Authoritative input pack (keep exact original files)
Locate the actual files in the existing private Windows workspace, Downloads, owner's authorized local storage, or already-authorized private file handoff. The owner may place these files in a single private input directory. Never assume a ChatGPT Library file ID is a local path or a usable download URL. Do not use the older Dragon_Arena_V5_Final_Build_Plan.zip in place of locked R2.
1. Dragon_Arena_V5_Private_Source_Handoff.zip — 454113112 bytes reported by Library; expected owner-recorded SHA-256 bfda5392c0fd787712f90515954c20aa3995bf0abd387cba6fe8cbdbedb9aad5. Library root filename, id file_0000000052d881fa857c51d93eb3bf1e. Previously materialized but no independent byte verification because container/Python ClientError. Independently compute digest and size, inspect real manifest format and validate every entry and membership, CRC, safe paths, duplicate names, Windows case collisions, links and extraction bounds. Do not invent manifest counts/schema; historical owner reports are not proof.
2. Dragon_Arena_V5_R2_Final_Locked_Build_Plan.zip — 41644 bytes reported; Library root filename, id file_000000006fa481faae59a4ad2096c3dc. Original authoritative plan; actual archive checksum not independently verified. Read all eight required members: DRAGON_ARENA_V5_MASTER_BUILD_PLAN.md, README.md, V5_ASSET_NAME_REVIEW.csv, V5_CATALOG.csv, V5_EXECUTION_LEDGER.csv, V5_REFERENCE_CAPTURE_MANIFEST.csv, V5_SCREEN_GEOMETRY.csv, V5_TYPE_METHOD_FIELD_MAP.csv. Check actual member paths, bytes and content. Preserve these originals; no generated substitute.
3. Ten owner-provided reference captures (1536×702): 94857.jpg, 94860.jpg, 94861.jpg, 94862.jpg, 94863.jpg, 94865.jpg, 94866.jpg, 94864.jpg, 94856.jpg, 94868.jpg. Match exact names/encoded hashes using the authoritative manifest; locate originals instead of generating substitutes. Five observed screen families only: Home, Modes, Main Shop, Boosters, Skins. Original reference ad begins near y597; exclude ad creative/reserved space; normalize game content to 1536×597. Reference measurements approximate manual boxes, not exported RectTransforms.
4. Historical original QA APK Dragon-Arena-v4-P13-R4-20261126-140737.apk, 40293307 bytes, expected SHA-256 a81a1544f97b59e75b25f455ee91a6eb875bb3fb5bd09aa52361c8f6964e257f; io.dragonarena.unityqa, version 4.0.0/code16, min26/target36, ARM64+ARMv7. Owner-reported prior 20/20 five-mode soak is historical only. Never deliver that APK as V5.
5. Existing Windows private workspace C:\DA4\v5-build\UnityProject; original C:\DA4\build-002\QA\UnityProject; overlay C:\DA4\P13_R4_OVERLAY. Unity 6000.6.10f1 (look for actual Unity executable, including C:\Unity). Verify Unity Android modules and actual SDK/NDK/JDK paths. Do not assume a path exists; recover from original archive when needed. Preserve originals, use a disposable sibling worktree/private build project, not destructive overwrite.

## Source-of-truth precedence and memory
Use original owner-approved R2 ZIP + locked scope for features; actual original private project and manifests for exact source behavior/asset identity; current Git branch implementations for new logic; master remediation ledger for outstanding work. If sources conflict, do not invent a resolution or silently change requirements: preserve the verified original, document conflict and use the approved R2 rule where supported. Read the following repo files and their referenced actual source modules in full before corresponding changes:
- docs/v5/MAJOR_UPGRADE_SCOPE_LOCK.md
- docs/v5/EXECUTION_LEDGER_R2.md
- docs/v5/CONSOLIDATED_FULL_AUDIT_REPORT.md
- docs/v5/CONSOLIDATED_FULL_AUDIT_LEDGER.json (33 scope IDs, 31 remediation records, 11 batches, source line references)
- docs/v5/F01_F02_FIX_IT_EXECUTION.md
- docs/v5/V5_31_ANDROID_RELEASE_INTEGRATION.md
- docs/v5/V5_32_TARGETED_QA_HANDOFF.md
- docs/v5/REFERENCE_CAPTURE_MANIFEST.csv
- docs/play-compliance/MASTER_REGISTER.md (40 controls)
- all relevant docs/v5, unity-integration/v5/Runtime and Editor, tools/v5 and workflows in the actual checkout.
Project context GEMINI.md must remain scoped to this repository. Record durable recovery decisions and latest verified refs in project-specific memory, not global personal memory. Maintain one private working checkpoint/evidence file and update the existing tracked ledger once after real implementation progress; never include credentials, private assets, screenshots, personal data, raw private logs or machine-specific secrets in GitHub. Do not treat a writing-only handoff as a built game.

## Locked design and functionality
- Retain original snake and 13 head/body skin pairs, 6 food themes/67 graphics, 8 arenas/pits, 4 scenes and existing GUIDs. Keep the original game engine, P13 safe area/scroll/AI/collision/pool/80-bot spawn fixes; no new combat mechanics, no split or drain button. Never import reference dragon heads/bodies/noses/horns/branding/ad art or unlicensed code.
- Home: exact R2 anchors, 17 regions, top-left profile/name/edit, left audio/wheel/remove ads/help/settings previews, bottom-left shop/boosters/skins, central original logo/animated snake, right coins/best/free coins, oversized Play on right. Preserve adaptive landscape safe-area and input hitboxes. Use approved geometry CSV, not invented centered generic layout.
- Five modes: Quick Play 120s, 25 bots, 600 initial food; Infinity endless; Battle Royale 80 bots, 500 initial food, distributed spawn, original rank/no-respawn rules; Boss Hunt 100 initial body parts and zero ordinary food; Ghetto 300 unique nonreplenishing food. Preserve original timers, AI, scoring and reward formulas from actual source. Fresh unlock costs Quick Play 0, Infinity 0, Boss Hunt 500, Ghetto 800, Royale 1200; grandfather prior access and preserve IDs. Five-card two-row mosaic with original reference styling, locked/dim/lock/buy states and scroll versus tap guard. No Fish.io, Mass/Agar, Horn/Mosquito functionality, cards, tutorials, offers, assets or extra code in new release.
- Settings: actual original food/pit choices, durable preview/selection, audio/privacy routes; unseen interiors keep original behavior/geometry unless approved evidence says otherwise. Profile: actual nickname validation, XP, rank and statistics, persistent values. Tutorial: five modes, own diagrams, actual first-run/back policy. HUD: original input, pause, leaderboard/minimap, booster activation, resume/home.
- Skin selector: own 13 IDs, selected blue Purchased/In Use, owned green Purchased/Use, locked purple price/Buy; full animated original snake preview, no buy on drag. Reference prices are not approved own catalog prices. Read actual source.
- Boosters: four counters; Zoom Out 500, Magnet 750, Score x2 1000 coin reference rules; Speed price unknown: use existing authoritative own catalog or explicitly block activation pending approval, never invent a price. Alternating coin purchase/rewarded video cards, no reward before actual earned event; preserve timers/multipliers. Wheel: original 16 ordered slots, 3600-second cooldown, approved optional earned extra spin only, actual time/recovery handling.
- Main shop: Free Coins followed by Remove Ads, Coin Pack 1/2/3, Booster Pack, All Skins, All Modes, Full Unlock; 8 paid offers + free. Rewarded video grants 100 coins or one corresponding booster, only on verified earned event. Coin packs 5000/10000/15000; booster pack 20 each of 4. Play localized approved prices, SKU/types verified; INR observations are not production prices. Remaining eligible own skins and three locked modes computed dynamically, no reference counts. Exactly once fulfillment, durable confirmation/acknowledgement outbox, refund/restore and overlapping entitlements per real approved policy. No fake billing or provider IDs.
- One economy authority: existing P07 two-generation durable save, compare-and-swap whole-state + receipts, non-destructive migrations, all old writers and cloud writers unified, original profile partitioning, global provider-event/transaction deduplication, checked arithmetic, atomic debit/grant, idempotent match settlement. Never reset balances, ownership, XP or saves.
- Ads/consent: original approved provider config and test ads, UMP/consent, explicit rewarded opt-in, no mid-match ads, no overlap, preserve audio pause/resume, failure/no-fill/late and duplicate event handling. PGS v2 auto auth and guest offline fallback, conflict isolation, real deletion and separate billing authority; no mandatory login.
- Native Android: Unity 6000.6.10f1, QA installable APK, minSdk26/targetSdk36, ARM64 and preserve ARMv7, correct IL2CPP/native libraries, four original scenes. Release readiness: approved production package and version code >16 and actual highest Console code, 16KB alignment and 40 policy controls. Never assume release signer authorization or expose signing credentials; actual signed AAB is a separate gate.

## BUILD-01 through BUILD-09 — continuous execution, not nine separate conversations
Start from the latest safe development branch and do the remaining actual native work. No additional phases, feature creep, artificial progress checkpoints, or repeated requests for START. Stage statuses must reflect evidence, not merely files created. If one independent item is blocked, continue other genuinely independent approved work; do not bypass mandatory dependencies.

### BUILD-01 — recover private source (F01 / R001)
Find actual original archives and verify whole archive size/hash, every manifest entry/path/size/hash, archive membership/CRC, safe extraction, actual original baseline vs reproduced project. Run tools/v5/verify_r4_baseline.py on distinct original/reproduction projects and historical APK: both 1078-file asset trees, six critical file anchors plus unique SkinItem prefab hash, Unity version and APK identity. Verify GUIDs/scene/prefab mappings, Packages/ProjectSettings, rights/ownership and authentic R2 plan/captures using tools/v5/verify_r2_inputs.py. Establish safe isolated worktree and private Unity workspace. F01 cannot pass on metadata or owner report alone. Do not proceed into native-dependent integration unless actual input integrity is established. If original reference captures or licensing evidence still genuinely unavailable, record exact item and limit work to safe independent tasks.

### BUILD-02 — durable economy and save (F03 / R024; retain F02)
Integrate existing EconomyAuthority.cs and EconomyBindings.cs with actual P07 save owner. Inspect actual legacy writers and schema, migrate non-destructively, use concrete whole-state CAS and receipts, preserve all grants/coins/inventory/XP/ownership/settings, handle interrupted saves and retry/replay, bind provider proof contracts. Implement actual source code, not parallel fake stores. Ensure match result settlement shares same authority. Preserve F02 verify_qa_v2.py + its 23 tests and schema1 9 fixtures, workflow and release hold; no reimplementation.

### BUILD-03 — real scenes, UI, navigation (F04 / R003–R009)
Import and integrate existing V5 runtime components into original Unity project and actual Init/Menu/Skins/Game scenes as applicable. Map actual GameObjects, serialized fields, GUIDs, CanvasScaler, safe-area anchors, masks, event listeners, profile and inventory data. Reuse original scene/controller authority: InitManager/InitLoader, MenuManager/DemoSnake, NicknameController/XpManager, MusicPlayer, settings and GameController where confirmed by source. Bind real routes, no fake UI or duplicate buttons, original Help/Settings policies. Complete Splash, Loading, Home, Profile, Settings, Help, ModeSelection. Resolve visual placement with original five-family captures. Coordinate final resource/privacy routes with BUILD-05/06.

### BUILD-04 — real gameplay and settlement (F05 / R010–R016, R021)
Connect original five mode owners, actual game clock, spawns, food, input and collision to existing lifecycle/HUD and result components. Preserve original P13 movement/AI/spawn pooling and behavior. Bind durable match award first, then actual match finish/retry/rematch, rank/score/XP and navigation. Do not re-create working gameplay unnecessarily. Ensure no new deferred mechanics. Record real source-backed changes and eventual final native smoke/regression evidence.

### BUILD-05 — resources, shops, wheel, effects, audio (F06 / R017–R020, R022–R023)
Use original resource IDs and assets/rights; bind 13 skins, six themes/67 graphics, eight pits, selected previews, pool appearance, original art and pricing. Connect BoosterShop, SkinShop, LuckyWheel, motion and audio to actual inventory/transactions/time/cues. Use existing V5 adapters. Correct touch scroll/drag and durable equip/use. Complete ad-dependent final reward/extra-spin activation in BUILD-06 after verified callbacks. Unknown Speed price or own skin price must remain sourced or blocked, not guessed.

### BUILD-06 — approved real services (F07/F08 / R025–R028)
Connect actual owned ads/UMP, verified rewarded callbacks and globally durable journal, real Google Play Billing SKU/product/price/proof/restore/refund/ack flows, PGS v2 SDK/Console and durable cloud conflict/deletion. Use approved config in authorized environment, no credentials in Git and no paid live purchases for testing. Preserve offline guest play; never claim live service acceptance without actual provider evidence. If credentials/rights/approved products genuinely unavailable, isolate that feature safely and report it unresolved; do not call the full approved V5 complete.

### BUILD-07 — compile and build the real APK (F09/F10 preparation)
After integration, run actual Unity compilation in the private workspace; fix real errors and missing references, validate actual scenes, build one fresh Unity QA APK. Use existing verified private QA entrypoint only after checking real method signature and settings. Use approved QA identity; verify actual APK min26/target36, ABI, manifest, native Unity libraries, certificate/debug state, zipalign, size and SHA-256 with actual Android tools. Do not use the legacy web preview workflow or previous R4 APK as a substitute. Preserve original release engineering verifier and 40-control register; prepare AAB readiness without production signing. Keep private artifacts out of public Git.

### BUILD-08 — one consolidated final native verification, fix, push and merge (F09/F10/F11 / R002,R029,R030,R031)
Minimize wasted testing: during integration do only necessary targeted compile checks for changed dependencies; at final candidate run ONE consolidated acceptance pass, re-test only affected failing paths after fixes and final build identity. No repeated full unrelated R4 soak, no new audit program. Use actual install/launch, 5 modes, changed screens, scroll/tap/back/safe-area, offline/relaunch/save migration and recovery, atomic transactions and exactly-once settlement, provider test callbacks/no-fill/fail/refund/restore/conflict, original asset/scene/GUID preservation and scope exclusion. Existing schema2 gate requires 34 primary + 12 secondary rows (46) with 16:9 and 20:9, primary ARM64, real logs, distinct screenshots of five reference families, actual APK/source manifest identity. It remains a structural evidence gate; human/agent review of real results required. Actual runtime tests, mandatory privacy/rights/security and compliance cannot be skipped or faked merely to save time. Record any failures and fix them, don't discard unresolved records.
Push authorized integration code, reproducible import/patch scripts and sanitized evidence to existing PR6 branch. No private vendor source/raw restricted assets/secrets in Git; if native project cannot legally be committed, ensure a reproducible authorized patch/import against the immutable private inputs and preserve owner-accessible private source handoff. Fetch actual remote HEAD and verify pushed file/commit identities and final CI; reuse unchanged successful checks, reconcile latest required checks. Before merge inspect stacked PR ancestry and full main diff: PR6 currently targets PR5; do not merge into PR5 or mutate PR4/5. If all actual approved V5 implementation and native QA gates pass, safely retarget PR6 to main, check inherited PR4/5 scope and conflicts and verify actual required merge checks; merge only the verified approved diff to main per owner final merge authorization. Do not bypass branch protection, force push, change PR4/5 refs or publish. If required native/SDK/rights evidence or merge checks remain blocked, leave PR open and report exact blocker, not a fabricated completion. Production signing and Play publication are still not authorized.

### BUILD-09 — deliver actual installable APK and final checkpoint
Deliver the real verified final V5 QA APK via owner-authorized private delivery/local path; no fabricated download link, no public release or arbitrary third-party upload. Include actual filename, bytes, SHA-256, package, version/code, min/target SDK, ABI, Unity version, candidate/source hash, actual runtime results, final PR/main commit and merge outcome, all remediation dispositions, and any remaining blocked production-only item. Update existing ledgers with exact evidence and preserve IDs. If permitted to create owner-private deliverables, provide sanitized final report and private source/patch handoff as separate from APK. No additional features, audit-only output or claims of an AAB/signed release without evidence. The goal is the finished original V5 game, not a plan.

## Persistent status handling
Only move records from OPEN to accepted when actual integration and corresponding acceptance evidence exist. Keep all 33 scope IDs and 31 remediation IDs; the three deferred modes remain DEFERRED_OWNER. Preserve F02 evidence and distinguish implementation/fixture pass from native acceptance. If blocked, document the precise missing source/credential/rights/device and what independent work was completed; do not spend repeated cycles reattempting the same unavailable dependency. Continue safe independent implementation until no meaningful work remains. No need for separate owner START messages between batches.

## Exact preserved scope snapshot (from remote master ledger)
| ID | Task | Status at pre-handoff checkpoint |
|---|---|---|
| V5-00 | Recover exact private baseline | OWNER_LOCAL_ACCEPTED_INDEPENDENT_VERIFICATION_BLOCKED |
| V5-01 | Asset and screenshot mapping | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-26 | Economy foundation | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-02 | Splash | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-03 | Loading | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-04 | Home layout | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-05 | Profile | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-06 | Settings | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-07 | Help | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-08 | Mode selector | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-09 | Gameplay HUD | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-10 | Quick Play | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-11 | Infinity | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-12 | Battle Royale | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-13 | Boss Hunt | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-14 | Ghetto | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-18 | AI and movement | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-19 | Food and pits | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-20 | Skin selection | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-21 | Booster shop | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-22 | Wheel | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-23 | Result | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-24 | Motion and VFX | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-25 | Audio | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-27 | Ads and consent | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-28 | Rewarded videos | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-29 | IAP shop | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-30 | Play Games | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-31 | Release engineering | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-32 | Targeted QA | PUBLIC_CONTRACT_IMPLEMENTATION_PRESENT_NATIVE_ACCEPTANCE_OPEN |
| V5-15 | Fish.io | DEFERRED_OWNER |
| V5-16 | Dragon Mass IO/Agar | DEFERRED_OWNER |
| V5-17 | Horn IO/Mosquito | DEFERRED_OWNER |

## Exact master remediation closure register (from remote ledger)
| ID | Task | Existing FIX IT batch | Required closure | Current status |
|---|---|---|---|---|
| V5-R001 | V5-00/V5-01 | F01 | Actual ZIP SHA-256, manifest path/size/hash parity, asset/GUID/scene inventory, licenses and safe disposable workspace. | OPEN_BLOCKED_PRIVATE_ARCHIVE_BYTE_ACCESS |
| V5-R002 | ALL | F11 | Reconcile historical and final exact-head CI, keep 32 checkpoint successes, verify any new/changed workflows and actual native results; no silent cancellation or inferred PASS. | CHECKPOINT_CI_PASS_FINAL_RECHECK_OPEN |
| V5-R003 | V5-02 | F04 | Actual Init binding, original licensed cues, compile and cold start/skip/offline. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R004 | V5-03 | F04 | Native loader readiness/activation, retry and offline no-stall evidence. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R005 | V5-04 | F04 | Exact 17-region home, all real actions, values, previews and safe areas. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R006 | V5-05 | F04 | Original name validation, XP/profile identity and durable rename on relaunch. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R007 | V5-06 | F04 | Actual settings binding, verified catalog, durable audio/selection/privacy routes. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R008 | V5-07 | F04 | Original first-run/back policy, own art, five modes only, persisted completion. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R009 | V5-08 | F04 | Native layout, original GameController dispatch, exact lock costs and grandfathering, drag protection. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R010 | V5-09 | F05 | Original HUD input, pause, booster lifecycle, leaderboard/minimap and device checks. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R011 | V5-10 | F05 | Actual 120s/25 bots/600 food, pause, end and idempotent settlement. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R012 | V5-11 | F05 | Actual endless spawning, lifecycle/performance and durable settlement. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R013 | V5-12 | F05 | 80 bots/500 food, distributed spawn, no respawn, terminal/rank rules and settlement. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R014 | V5-13 | F05 | Source definition of 100 parts, no ordinary food, growth credit and end. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R015 | V5-14 | F05 | 300 unique nonreplenishing food, claim/end/HUD and settlement. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R016 | V5-18 | F05 | Compare actual R4/V5 and original AI, movement/collision/pools; native 25/80-bot regressions. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R017 | V5-19 | F06 | Actual six themes/67 graphics and eight pits, licensed IDs/previews/pooling/persistence. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R018 | V5-20 | F06 | 13 original head/body pairs, actual prices/ownership, scroll and durable buy/equip. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R019 | V5-21 | F06 | Approved speed price, original inventory/activation, atomic purchase and earned ad; final closure after F07. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R020 | V5-22 | F06 | Real slots/cooldown/time anomalies, animation and recovery; earned extra spin closure after F07. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R021 | V5-23 | F05 | Real rank/XP/results and exactly-once durable receipt before route; implement before gameplay settlement checks. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R022 | V5-24 | F06 | Licensed effects, camera/pool cleanup, no deferred mechanics. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R023 | V5-25 | F06 | Own licensed cues, mute/pause/ad interruption native verification. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R024 | V5-26 | F03 | Concrete existing P07 whole-state CAS, all legacy/cloud writers, migration, global event IDs, process death/disk faults and exact receipts. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R025 | V5-27 | F07 | Actual owned SDK/UMP/consent configuration, surface/host/audio/frequency and no-fill tests. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R026 | V5-28 | F07 | Verified provider earned events, globally durable journal, recovery and negative/duplicate events. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R027 | V5-29 | F07 | Approved Play products/localized prices, proof and global tokens, durable confirmation outbox, refund/restore and entitlements. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R028 | V5-30 | F08 | Actual PGS SDK/Console, offline save, full parser/CAS, conflicts/deletion/partition and billing separation. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R029 | V5-31 | F10 | Approved production identity/version, native build compatibility, actual manifest/dependencies, ARM64/16KB, 40-control policy, real screenshots/Console; signed artifact remains blocked without separate owner authorization. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R030 | V5-32 | F09 | Actual source-bound QA APK, 34 cases, five screenshot families, real logs/devices and reproducibility. | OPEN_NATIVE_OR_INDEPENDENT_EVIDENCE_PENDING |
| V5-R031 | V5-32 | F02 | Add versioned structured native evidence contract and negative tests: case-specific evidence, observed/expected, device/OS/aspect/ABI, execution date, candidate/manifest binding, media decode/signature validation and explicit coverage matrix; keep human review and release hold. No claim that a false release was permitted. | SCHEMA2_IMPLEMENTED_FIXTURE_CI_PASS_NATIVE_REVIEW_PENDING |
