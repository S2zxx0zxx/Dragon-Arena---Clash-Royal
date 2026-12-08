# V5-30 — Independent concurrent-checkpoint review

Reviewed checkpoint: 4453f02cc235d6f3173c4b1ce14d274b23879e33, relative to c7b9d3a2adaf35b04a70d3c6bf8553d6ef30e8a2. During this execution the branch advanced independently and CloudSyncState.cs and CloudRestoreGuard.cs already existed. Do not replace concurrent source or infer its author's verification. This additive review preserves prior execution ledger and source. No merge, main/PR5 modification or native data operation.

## Verified code at reviewed checkpoint
- CloudCopy checks bounded bytes, schema/revision and SHA-256, copies payload defensively; actual canonical parser and embedded identity validation remain required.
- CloudSyncState separates local profile and platform scope, supports scoped read, confirmed missing, upload, explicit divergent-save choice and restore, rejects fresh local upload, guards stale local generation and checks upload readback.
- PlatformAuthState scopes automatic-auth completion. CloudRestoreGuard requires exact retained local receipt history and trusted reconciliation before commit. No max/sum merge or billing proof from PGS.
- Existing deletion barrier is a presentation/sync gate only. Actual durable coordinator, tombstone and scoped erasure remain authoritative.

## Additional release-blocking acceptance findings (preserve with existing remediation)
CLOUD-A01: Last-common-backup lineage. ObserveLocal invalidates remote observation, and Conflict currently flags any two different nonfresh copies; normal local-only progress after successful backup may repeatedly prompt for a conflict rather than coalesced backup. Persist validated last-common backup version/digest per actual partition; distinguish proven unilateral changes from divergence, using explicit choice where ancestry is unknown. Never infer ancestry from higher balance/revision/score.
CLOUD-A02: Unexpected absence/recreation. BeginUploadMissing permits a nonfresh local copy whenever provider confirms absence. Absence after a previously backed-up or deleted snapshot needs durable tombstone/last-common history reconciliation before upload; never resurrect deleted progress or a remotely revoked backup.
CLOUD-A03: In-flight scope and deletion. SwitchProfile and EnterDeletionHold invalidate local tickets but do not cancel actual provider operations. Before account switch, deletion or further writes, native owner must drain/reconcile in-flight operations using captured authenticated partition and provider version; never publish stale data or mark unknown completion successful. Persist deletion hold across restart/account context and block recreation until actual owner authorizes it.
CLOUD-A04: Restore reconciliation. CompleteRestore trusts owner verifiedCommit and a newer profile-matched copy, not equivalence to selected snapshot. Actual canonical payload and allowed reconciliation delta must be verified under same durable CAS, preserve both originals until confirmed, retain exact receipts and validate all imported provider entitlements. Check envelope summaries against decoded content; checksum is corruption detection, not authorization. CloudRestoreGuard is conservative and may block divergent receipt histories; no receipt truncation or automatic economic merge to force acceptance.
CLOUD-A05: Native provider. Actual SDK and Console project/package/signing configuration, manual conflict callback/metadata preconditions, offline/local two-generation store, receipt/purchase separation, deletion coordinator, privacy routes, bounded retry and reinstall/account-switch device acceptance not verified. No new backend/account identity design authorized. Private source execution remains blocked by ClientError; direct deletion-contract path attempts returned 404 and exact coordinator source has not been reopened. Preserve existing PR5 deletion flow; no claim of deletion success.

## Evidence
V5-29 d4cab3ce: all 29 workflow runs succeeded. At 4453f02c, 28 success and one pending, no cloud-specific workflow returned. These runs are not V5-30 native verification. R2 V5-30 and docs/V4_PLAY_GAMES_CLOUD_SAVE_CONTRACT.md reopened. Official PGS v2 automatic auth and Saved Games manual conflict APIs reviewed:
https://developer.android.com/games/pgs/unity/migrate-to-v2
https://developer.android.com/games/pgs/unity/saved-games
https://developer.android.com/games/services/unity/v2/api/interface/google-play-games/basic-api/saved-game/i-conflict-resolver

Status: REVIEWED_PARTIAL_CONCURRENT_IMPLEMENTATION; reconcile actual latest V5-30 tests and ledger before advancing. All previous remediation remains open; no production SDK or save mutation performed.
