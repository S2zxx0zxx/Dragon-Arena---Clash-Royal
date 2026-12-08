# Dragon Arena

**Current game:** Dragon Arena V5, a native Unity Android game. This repository contains original integration code, build and verification tools, and release evidence. The licensed base Unity project and Android signing material are kept on the private builder, not in GitHub.

## Start here

| Task | Entry point |
| --- | --- |
| Restore the private project and check its baseline | [V5 source recovery and native build checkpoint](docs/v5/EXECUTION_CHECKPOINT_002.md) and [Unity integration ledger](docs/V4_P11_EXECUTION.md) |
| Verify the current Android test build | [Android QA handoff](docs/v5/V5_32_TARGETED_QA_HANDOFF.md) and [latest UI scope](docs/v5/ANDROID_REFERENCE_UI_R3.md) |
| Prepare a Play Store build | [V5 production build and verification](docs/v5/V5_31_ANDROID_RELEASE_INTEGRATION.md), [production preflight](docs/v5/PLAY_STORE_PREFLIGHT_20261208.md), and [Play compliance register](docs/play-compliance/MASTER_REGISTER.md) |
| Work on the older browser or WebView preview | [Legacy v3 notes](docs/V3_MIGRATION_AUDIT.md) and [v3 README](https://github.com/S2zxx0zxx/Dragon-Arena---Clash-Royal/tree/cf5bbb961fb2119781312d2a2d72dcd6ae9ef8fd/README.md) |

### Private Unity QA

Use the supported Unity 6000.6.10f1 Android builder and the verified private project. Apply the repository overlay for the exact candidate commit. On the isolated QA copy, run `DragonArena.EditorTools.V5SelfTests.BuildV5QaApk` in batch mode with `DRAGON_ARENA_V5_QA_APK` set to an absolute output path. Verify the APK and its installed digest before sharing. The QA package `io.dragonarena.unityqa` is not a production package or a Play Store release.

The browser preview remains available for legacy save compatibility and regression checks (`npm test` and `python serve.py`). Its workflow still builds on eligible pushes and pull requests. Publication requires an explicit manual dispatch on main and never overwrites an existing release tag. This workflow does not publish the Unity game.

### Release status

Repository checks and isolated QA builds do not clear the production release hold. Physical-device acceptance, legacy save migration, live ads, billing and cloud flows, and the signed production candidate still require evidence. Preserve save and installer compatibility; do not delete an installed app to make an upgrade pass. Store submissions and public releases are separate from this cleanup.

### Archived material

The retired [v0.9.2 planning files](https://github.com/S2zxx0zxx/Dragon-Arena---Clash-Royal/tree/cf5bbb961fb2119781312d2a2d72dcd6ae9ef8fd/docs/legacy/v0.9.2) and the old [one-off agent handoff](https://github.com/S2zxx0zxx/Dragon-Arena---Clash-Royal/blob/cf5bbb961fb2119781312d2a2d72dcd6ae9ef8fd/docs/v5/GEMINI_FINAL_BUILD_HANDOFF.md) remain available at the immutable pre-cleanup commit. Current integration contracts, release checks, licensing records and audit ledgers stay in the working tree.
