# Dragon Arena V5 — gameplay-first release scope (2026-12-24)

Owner direction: release existing playable game, not a new feature programme. Preserve the private Unity source, original snake, five mode implementations, local progress and historical entitlements. Only Quick Play and Battle Royale are intended to launch. Boss Hunt, Ghetto and Infinity stay locked. No purchases, skin/booster store navigation, coin shop, Remove Ads, cloud/PGS or unverified Lucky Spin in this candidate. No false purchase, reward or restore success. Re-enable in a separate future change only after native proof. Do not market locked features as available.

## User-perspective source audit and acceptance
- Home: prominent PLAY, readable fonts, real padlock graphics on deferred tiles; no dead tap, misleading price, accidental store route, layout overlap or obsolete placeholder. Check legacy routes and Android back from every reachable screen.
- First launch, tutorial, settings, audio, gameplay controls, pause/resume, collision, death-food, boost, restart, exit, score, coins, XP and local persistence: verify actual behavior on a fresh source-bound APK. No new mechanics or destructive save resets. Fix only defects demonstrated by evidence.
- Verify all known and private legacy entry points to deferred screens (including results, gameplay HUD, direct scene loads, alternate menu callbacks). Preserve existing inventory/entitlements; do not enable debit/reward operations through locked UI. Free spin is conservatively deferred pending native proof.
- Use 16:9 and 20:9, real touch, small and large displays, low/mid-range device, offline/online, background/foreground, Android back, repeated launch and sustained matches. Record APK hash, source hash, expected/observed behavior, screenshot and logs. Existing V5 schema-v2 QA and 40-control compliance register remain binding; genuinely inapplicable IAP/cloud cases need explicit evidence, not blanket PASS. Validate that no unconfigured SDK or hidden legacy feature remains exposed.

## Ads-only launch
Default to interstitials solely after a settled match at an expected natural transition, never during gameplay, on pause, on entry to a match, or at initial splash. Start conservatively: no first-match ad, at least two completed matches and at least 120 seconds since the previous forced ad (proposed product cap, not a Google policy threshold). Skip on no-fill, no network, denied consent, invalid configuration, existing Remove Ads entitlement or pending overlay. No app-open, banner, or forced rewarded placement in first release. Optional rewarded ads only after genuine earned callback and durable exactly-once reward verification; leave reward buttons locked otherwise. No ad click reward, incentivized clicks, self-clicks or artificial traffic. Use official test IDs/test devices until live configuration approved.
Current V5Services AdsConfigured remains false; no SDK installed or live ad traffic verified in this change. Integrate actual compatible Google Mobile Ads Unity + UMP in authorized private project, inspect merged manifest and transitive SDKs, map real result/navigation/audio lifecycle to AdsLifecycle. Update UMP each launch; only request eligible ads, expose privacy options when required, correctly handle withdrawal/error. Determine actual audience and distribution region before selecting age/consent flags. Verify ad content appropriateness and Families controls if applicable.

## Policy and release gates
- Privacy policy: use gameplay-first draft; complete verified publisher name, support email, retention, audience, installed SDK data inventory and rights process. Publish a functional non-editable public HTTPS page, assign its exact URL to V5MenuHost.privacyPolicyUrl on the regenerated private Menu scene and Play listing; verify on device. Existing PGS-era draft is historical, not accurate for this release. Privacy link must never be locked. Implement accessible UMP privacy choices where required.
- Data Safety: disclose actual SDK collection/sharing, advertising ID, diagnostics, network data, approximate location if applicable, encryption, deletion and any additional SDKs; do not declare no collection merely because guest saves are local. Declare Contains ads, target audience, content rating, actual permissions and no available purchases if true. If no account creation exists, verify account deletion rule applicability; local data removal and legacy backup behavior still require review.
- IP: verify commercial Android distribution rights for purchased Unity template, all sprites, fonts, sounds, plugins, and original artwork; retain receipts/license evidence privately. Do not use third-party game names, competitor images, logos, fake gameplay captures or misleading multiplayer claims. Clear Dragon Arena consumer brand before submission; repo slug is not store title.
- Verify Android API 36+, ARM64, IL2CPP, 16 KB compatibility, signed AAB, actual package and upload certificate, unique versionCode, Play-delivered split QA. Check applicable new personal account closed-testing rule (12 genuine opted-in testers continuously for 14 days before applying for production access).
- No production submission until actual private native acceptance, accurate live policy, license/rights review, approved AdMob configuration, signed AAB and Play Console checks. No signing credentials in Git. No merge/upload here.

Official sources checked 2026-12-24:
- https://support.google.com/googleplay/android-developer/answer/9857753
- https://support.google.com/googleplay/android-developer/answer/12271244
- https://support.google.com/admob/answer/6201362
- https://developers.google.com/admob/unity/quick-start
- https://developers.google.com/admob/unity/privacy
- https://developers.google.com/admob/unity/privacy/play-data-disclosure
- https://support.google.com/googleplay/android-developer/answer/10144311
- https://support.google.com/googleplay/android-developer/answer/9859455
- https://support.google.com/googleplay/android-developer/answer/9893335
- https://support.google.com/googleplay/android-developer/answer/9888072
- https://developer.android.com/google/play/requirements/target-sdk
- https://developer.android.com/guide/practices/page-sizes
- https://support.google.com/googleplay/android-developer/answer/14151465

Status: source locks implemented on separate draft branch; private scene regeneration, Unity compile, actual device testing, SDK configuration, policy publication and production acceptance remain open. No claim of full legal compliance or guaranteed Play approval.
