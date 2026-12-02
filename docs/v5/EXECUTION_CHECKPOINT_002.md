# V5 execution checkpoint 002 — BUILD-01..BUILD-07 & QA APK Delivery

Date: 2026-12-02
Branch: `feat/dragon-arena-v5-major-upgrade` (PR `#6`; protected `main`, PR `#4`, PR `#5` untouched)
Unity Editor: `6000.6.10f1 (40e81493c67d)`

## Verified Recoveries (BUILD-01)
- Independently verified `Dragon_Arena_V5_Private_Source_Handoff.zip`:
  - Size: `454,113,112` bytes
  - SHA-256: `bfda5392c0fd787712f90515954c20aa3995bf0abd387cba6fe8cbdbedb9aad5`
  - ZIP integrity (`testzip()`): `None` (`1,825` entries; `1,824/1,824` `SHA256_MANIFEST.txt` entries matched; `0` mismatches, `0` unsafe paths, `0` duplicates).
  - `01_UnityProject/` matches `C:\DA4\v5-build\UnityProject` `1,105/1,105` files with `0` diffs.
- Ran `tools/v5/verify_r4_baseline.py` against `C:\DA4\v5-build\UnityProject`, `C:\DA4\build-002\QA\UnityProject`, and `C:\DA4\artifacts\Dragon-Arena-v4-P13-R4-20261126-140737.apk`: `status = R4_HASH_CHECKS_PASS` (`1,078/1,078` Assets equal, `7/7` checks `true`).
- Ran `tools/v5/verify_r2_inputs.py`: `BLOCKED_INPUTS` (`Dragon_Arena_V5_R2_Final_Locked_Build_Plan.zip` and the `10` full-resolution `1536x702` reference JPGs are not present on disk; `55` normalized geometry coordinates in `unity-integration/v5/REFERENCE_LAYOUT_R2.json` and `docs/v5/` are retained).

## Private Unity Integration & Editor Verification (BUILD-02..BUILD-06)
- Public integration adapters synced under `unity-integration/v5/`:
  - Runtime: `V5EconomyStore.cs`, `V5Services.cs`, `V5ScrollTapGuard.cs`, `V5MenuHost.cs`, `V5GameHost.cs`
  - Editor: `V5SceneIntegrator.cs`, `V5SelfTests.cs`
  - Private vendor template files (`Assets/SnakeWarzIO/**`) and APKs remain strictly outside public Git.
- Verified in isolated workspace `C:\DA4\v5-work\UnityProject`:
  - `V5SceneIntegrator.ApplyAll()` + `V5SelfTests.RunEconomyIntegrationTest()` + `DurablePrefs.RunIsolatedSelfTest()` + `PreviewBuild.ValidateQA()` exited `0` (`V5_INTEGRATION_AND_VALIDATE_QA_PASS`).
  - `verify_ai_movement_preservation.py`: `historical_anchors_ok: true`, all `8` protected GUIDs/metas preserved, `BotController.cs` / `BotSensorController.cs` / `PlayerController.cs` byte-identical; `BotSpawner.cs`, `Snake.cs`, `BodypartController.cs`, `FoodController.cs`, and `GameController.cs` scoped to batched spawn/UI frame pacing, Quick Play `25`-bot/`600`-food caps, and pause/resume lifecycle (`REVIEW_REQUIRED` flag preserved honestly).
  - Deferred owner tasks `V5-15` (Fish.io), `V5-16` (Dragon Mass/Agar), `V5-17` (Horn/Mosquito) remain strictly excluded (`DEFERRED_OWNER`).

## Native Android QA APK Deliverable (BUILD-07)
- Filename: `Dragon-Arena-v5-QA.apk` (archived copy: `Dragon-Arena-v5-QA-20261202.apk`)
- Locations:
  - `C:\DA4\artifacts\Dragon-Arena-v5-QA.apk`
  - `C:\DA4\artifacts\Dragon-Arena-v5-QA-20261202.apk`
- Size: `40,828,817` bytes
- SHA-256: `9bf3dc213664e9c07541bccdac38566aff331fe5d9b3db7ef6e9d0b52755e101`
- Package identity: `io.dragonarena.unityqa`, `versionName='5.0.0-qa'`, `versionCode='17'`
- Android SDK & ABIs: `minSdkVersion='26'`, `targetSdkVersion='36'`, `native-code: 'arm64-v8a' 'armeabi-v7a'`, `launchable-activity='io.dragonarena.platform.MigrationActivity'`
- Packaging & Signing: `verify_android_artifact.py --track qa --qa-generation v5 --qa-target-sdk 36 --package io.dragonarena.unityqa --version 5.0.0-qa --code 17` -> `ARTIFACT_CHECKS_PASS`; APK Signature Scheme v2 (`CN=Android Debug`, SHA-256 cert digest `d23d1c4ab4f4feae36a428b4c059ebe9a2ad48b1c03c3f19c8ff5b2bf5803902`); all four 64-bit ELF `PT_LOAD` segments across `libil2cpp.so`, `libmain.so`, and `libunity.so` aligned (`6` total libraries).

## Honest Verification, Runtime Acceptance & Remaining Blockers
- Repository, CI & compliance tests:
  - WebGL2 CI smoke fix (`app/src/render/webgl_engine.js`, `app/src/main.js` resolving Run `46772721701`): `npm test`, `tools/validate_aaa.py`, `tools/browser_smoke_aaa.py` verified.
  - `tools/v5` (`test_*.py`): `28` passed
  - `tools/v5/qa` (`verify_qa.py` `9` passed, `test_verify_qa_v2.py` `23` passed)
  - `tools/v5/release` (`test_*.py` with OpenJDK `keytool`): `13` passed
  - `unity-integration` (`test_*.py`): `11` passed; `unity-integration/android` (`test_verify_android.py`): `13` passed; `tools/play_compliance` (`test_*.py`): `4` passed
- Dual-aspect native emulator acceptance (`API 36`, `arm64-v8a`, private `C:\DA4\v5-work\qa_evidence_v2` verified via `tools/v5/qa/verify_qa_v2.py`):
  - `20:9` (`Medium_Phone_API_36.1`, `2400x1080`) + `16:9` (`DragonArena_QA_API36`, `1280x720`): `46` required Schema-2 rows checked (`32` `PASS`, `0` `FAIL`, `14` `BLOCKED`).
  - Verified live runtime flows on final APK: cold offline launch, Home (`257` coins, `6` best score, `60/200` XP persisted across relaunch), Settings (`6` food themes, `PITS` tab, privacy/delete), Mode Selector (`5` cards `0/0/500/800/1200`), Coin Shop (fail-closed Paid Offers), Boosters (Zoom Out coin purchase `x1->x2`, Extra Speed `Price unavailable`), Skin Selection (cow/ninja live preview, `13` skins), Quick Play (`25` bots / `600` food, HUD steering/pause/resume, result settlement & XP/coin persistence), and Infinity (`37` snakes, live food pickup/score/timer, death settlement on `16:9`).
- Remaining external blockers before `main` merge / production release (`V5-R001`..`V5-R031`):
  1. Missing external owner inputs: `Dragon_Arena_V5_R2_Final_Locked_Build_Plan.zip` (`41,644` bytes), the `10` full-res `1536x702` reference JPGs, AdMob / Play Billing / Play Games v2 Unity packages & Console credentials, and Extra Speed booster coin price (`null`/blocked). `V5Services` operates fail-closed / offline guest fallback.
  2. Unexecuted / gated interactive cases in Schema-2 (`14` `BLOCKED`): `BOSS_HUNT` (`500`c), `GHETTO` (`800`c), `ROYALE` (`1,200`c) locked on `257`-coin QA save; `ADS`, `REWARDED`, `IAP`, `CLOUD` blocked on external SDKs/creds; `AUDIO` physical playback (`-no-audio` AVD); `PROFILE` rename flow; `WHEEL` spin flow; post-rebuild 6-slide `HELP` swipe capture.
  3. Production signing, Play Store AAB build, and `main` merge remain held pending resolution of (1) and (2). Protected `main`, PR `#4`, and PR `#5` remain untouched.
