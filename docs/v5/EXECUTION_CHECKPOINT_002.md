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
  - `verify_ai_movement_preservation.py`: `7/8` protected scripts byte-identical (`BotController.cs`, `BotSensorController.cs`, `BotSpawner.cs`, `Snake.cs`, `BodypartController.cs`, `PlayerController.cs`, `FoodController.cs`), `historical_anchors_ok: true`, `GameController.cs` modified solely for Quick Play 25-bot/600-food caps and pause/resume lifecycle (`REVIEW_REQUIRED` flag preserved honestly).
  - Deferred owner tasks `V5-15` (Fish.io), `V5-16` (Dragon Mass/Agar), `V5-17` (Horn/Mosquito) remain strictly excluded (`DEFERRED_OWNER`).

## Native Android QA APK Deliverable (BUILD-07)
- Filename: `Dragon-Arena-v5-QA.apk` (archived copy: `Dragon-Arena-v5-QA-20261202.apk`)
- Locations:
  - `C:\DA4\artifacts\Dragon-Arena-v5-QA.apk`
  - `C:\DA4\artifacts\Dragon-Arena-v5-QA-20261202.apk`
  - `C:\DA4\v5-work\Dragon-Arena-v5-QA.apk`
- Size: `40,824,797` bytes
- SHA-256: `c4b19e04e435660a16edb3d40ae36f80575c9a9cd0aa1be696f1732ed76d9439`
- Package identity: `io.dragonarena.unityqa`, `versionName='5.0.0-qa'`, `versionCode='17'`
- Android SDK & ABIs: `minSdkVersion='26'`, `targetSdkVersion='36'`, `native-code: 'arm64-v8a' 'armeabi-v7a'`, `launchable-activity='io.dragonarena.platform.MigrationActivity'`
- Packaging & Signing: `zipalign -c -v 4` passed (`Verification successful`); `apksigner` verified using APK Signature Scheme v2 (`CN=Android Debug`, SHA-256 cert digest `d23d1c4ab4f4feae36a428b4c059ebe9a2ad48b1c03c3f19c8ff5b2bf5803902`); `verify_android_artifact.inspect_zip(release=True)` confirmed all three 64-bit native libraries (`libil2cpp.so`, `libmain.so`, `libunity.so`) pass 16 KB ELF `PT_LOAD` page-alignment checks.

## Honest Verification & Remaining Blockers
- Repository & compliance tests passed after V5 integration sync:
  - `tools/v5` (`test_*.py`): `28` passed
  - `tools/v5/qa` (`verify_qa.py` `9` passed, `test_verify_qa_v2.py` `23` passed)
  - `tools/v5/release` (`test_*.py` with OpenJDK `keytool`): `13` passed
  - `unity-integration` (`test_*.py`): `11` passed; `unity-integration/android` (`test_verify_android.py`): `11` passed; `tools/play_compliance` (`test_*.py`): `4` passed
- Remaining blockers before `main` merge / production release (`V5-R001`..`V5-R031`):
  1. Missing external owner inputs: `Dragon_Arena_V5_R2_Final_Locked_Build_Plan.zip`, the `10` full-res `1536x702` screenshots, AdMob/Play Billing/PGS v2 Unity packages & Console credentials, and Speed booster coin price (`null`/blocked). Ads, Billing, and PGS operate fail-closed / offline guest fallback.
  2. Live Android emulator interactive 34-case walkthrough & 5-mode runtime capture matrix (16:9 & 20:9) was halted at launch (16:9 `DragonArena_QA_API36` hit leftover R4 `u0_a218` `/sdcard/Android/data` permissions + SystemUI ANR/surface stall; 20:9 `Medium_Phone_API_36.1` hit `gfxstream` `EGL_BAD_SURFACE` + SystemUI ANR dialog on top of `UnityPlayerActivity`, after which the owner instructed to stop emulator testing and publish/deliver immediately).
  3. Production signing, Play Store AAB build, and `main` merge remain held pending resolution of (1) and (2).
