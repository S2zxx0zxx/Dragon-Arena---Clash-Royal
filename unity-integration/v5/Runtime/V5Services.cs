using System;
using System.Collections.Generic;
using System.Globalization;
using SnakeWarzIO;
using UnityEngine;

namespace DragonArena.V5
{
    internal sealed class FailClosedRewardVerifier : IRewardProofVerifier
    {
        public bool TryVerify(string opaqueProof, out VerifiedEarnedEvent earned)
        {
            earned = null;
            return false; // No AdMob SDK / SSV configured in QA build.
        }
    }

    public static class V5Services
    {
        private static readonly DateTime WheelBaseTime = new DateTime(1970, 1, 1, 8, 0, 0, DateTimeKind.Utc);
        private static V5EconomyStore store;
        private static EconomyAuthority authority;
        private static RewardJournal journal;
        private static SkinCatalog skinCatalog;
        private static WheelCatalog wheelCatalog;
        private static SettingsCatalog settingsCatalog;
        private static BillingCatalog billingCatalog;
        private static CloudSyncState cloudSync;
        private static AdsLifecycle adsLifecycle;
        private static long profileContext = 1;
        private static long projectionRevision = 1;
        private static long matchEpoch = 1;
        private static bool initialized;

        public static long ProfileContext => profileContext;
        public static bool AdsConfigured => false;
        public static bool BillingConfigured => false;
        public static bool PgsConfigured => false;

        public static long NextProjectionRevision() => ++projectionRevision;
        public static long NextMatchEpoch() => ++matchEpoch;

        public static void EnsureInitialized(WheelCatalog overrideWheel = null)
        {
            if (initialized && (overrideWheel == null || wheelCatalog != null)) return;
            DurablePrefs.Initialize();

            if (skinCatalog == null)
            {
                var defs = new List<SkinDefinition>(SkinManager.SkinCount);
                for (int i = 0; i < SkinManager.SkinCount; i++)
                {
                    defs.Add(new SkinDefinition("skin_" + i, "head_" + i, "body_" + i, SkinManager.SkinPrice(i)));
                }
                skinCatalog = new SkinCatalog(defs);
            }

            if (overrideWheel != null) wheelCatalog = overrideWheel;
            else if (wheelCatalog == null)
            {
                // Matches Menu.unity 16-slot WheelBody order.
                wheelCatalog = new WheelCatalog(new[]
                {
                    WheelPrize.NoPrize, WheelPrize.ZoomOut, WheelPrize.Magnet, WheelPrize.ScoreDouble,
                    WheelPrize.Speed, WheelPrize.Coins100, WheelPrize.Coins250, WheelPrize.Coins1000,
                    WheelPrize.NoPrize, WheelPrize.ZoomOut, WheelPrize.Magnet, WheelPrize.ScoreDouble,
                    WheelPrize.Speed, WheelPrize.Coins100, WheelPrize.Coins250, WheelPrize.Coins1000
                });
            }

            if (settingsCatalog == null)
            {
                settingsCatalog = new SettingsCatalog(
                    new[] { "food_0", "food_1", "food_2", "food_3", "food_4", "food_5" },
                    new[] { "pit_0", "pit_1", "pit_2", "pit_3", "pit_4", "pit_5", "pit_6", "pit_7" });
            }

            if (billingCatalog == null)
            {
                var products = new List<BillingProduct>();
                foreach (LogicalPaidOffer offer in Enum.GetValues(typeof(LogicalPaidOffer)))
                {
                    products.Add(new BillingProduct(
                        offer,
                        "unconfigured." + ObservedPaidCatalog.Key(offer),
                        ObservedPaidCatalog.Consumable(offer),
                        null,
                        false));
                }
                billingCatalog = new BillingCatalog(products);
            }

            if (store == null) store = new V5EconomyStore();
            if (journal == null) journal = new RewardJournal(store, new FailClosedRewardVerifier());
            authority = new EconomyAuthority(
                V5EconomyStore.DefaultProfileId,
                store,
                new RewardEconomyEvidence(journal, store),
                skinCatalog,
                wheelCatalog);

            if (cloudSync == null)
            {
                cloudSync = new CloudSyncState();
                cloudSync.SwitchProfile(profileContext, V5EconomyStore.DefaultProfileId, null, false);
            }

            if (adsLifecycle == null)
            {
                adsLifecycle = new AdsLifecycle();
                adsLifecycle.SwitchContext(profileContext);
                adsLifecycle.SetProvider(false, false, false);
            }

            initialized = true;
        }

        public static SkinCatalog Skins { get { EnsureInitialized(); return skinCatalog; } }
        public static WheelCatalog Wheel { get { EnsureInitialized(); return wheelCatalog; } }
        public static SettingsCatalog Settings { get { EnsureInitialized(); return settingsCatalog; } }
        public static BillingCatalog Billing { get { EnsureInitialized(); return billingCatalog; } }
        public static CloudSyncState Cloud { get { EnsureInitialized(); return cloudSync; } }
        public static AdsLifecycle Ads { get { EnsureInitialized(); return adsLifecycle; } }

        public static EconomyState ReadState()
        {
            EnsureInitialized();
            return store.Read(V5EconomyStore.DefaultProfileId);
        }

        private static bool IsQaModeFixtureActive()
        {
#if DRAGON_ARENA_QA_FIXTURE
            if (Application.identifier != "io.dragonarena.unityqa") return false;
            try
            {
                return System.IO.File.Exists(System.IO.Path.Combine(Application.persistentDataPath, "qa_unlock_modes.flag"));
            }
            catch
            {
                return false;
            }
#else
            return false;
#endif
        }

        public static bool CanPlayMode(int gameModeId)
        {
            if (gameModeId < 0 || gameModeId > 4) return false;
            if (IsQaModeFixtureActive()) return true;
            var s = ReadState();
            return s.Owns(V5EconomyStore.IntToMode(gameModeId));
        }

        public static HomeSnapshot GetHomeSnapshot()
        {
            var s = ReadState();
            int xp = (int)Math.Min(int.MaxValue, s.Xp);
            int level = XpManager.instance ? XpManager.instance.GetLevelByXP(xp) : 1;
            float frac = XpManager.instance ? XpManager.instance.GetLevelProgress(xp) : 0f;
            string name = DurablePrefs.GetString("PlayerName", "You");
            bool audio = DurablePrefs.GetInt("SoundState", 1) != 0 || DurablePrefs.GetInt("MusicState", 1) != 0;
            return new HomeSnapshot(name, s.Coins, s.BestScore, level, frac, audio, s.RemoveAds);
        }

        public static ProfileSnapshot GetProfileSnapshot()
        {
            var s = ReadState();
            int xp = (int)Math.Min(int.MaxValue, s.Xp);
            int level = XpManager.instance ? XpManager.instance.GetLevelByXP(xp) : 1;
            float frac = XpManager.instance ? XpManager.instance.GetLevelProgress(xp) : 0f;
            string name = DurablePrefs.GetString("PlayerName", "You");
            return new ProfileSnapshot(
                profileContext, NextProjectionRevision(), name, level, frac, s.BestScore,
                s.Games, s.Seconds, s.Kills, s.Food);
        }

        public static SettingsSnapshot GetSettingsSnapshot()
        {
            EnsureInitialized();
            int f = SkinManager.SelectedFood();
            int p = SkinManager.SelectedPit();
            bool audio = DurablePrefs.GetInt("SoundState", 1) != 0;
            return new SettingsSnapshot(profileContext, NextProjectionRevision(), "food_" + f, "pit_" + p, audio);
        }

        public static ModeAccessSnapshot GetModeSnapshot()
        {
            var baseSnap = ReadState().Modes(profileContext, NextProjectionRevision());
            if (!IsQaModeFixtureActive()) return baseSnap;
            return new ModeAccessSnapshot(
                baseSnap.Context,
                baseSnap.Revision,
                baseSnap.Coins,
                new[] { ModeCard.QuickPlay, ModeCard.Infinity, ModeCard.BossHunt, ModeCard.Ghetto, ModeCard.BattleRoyale });
        }

        public static SkinSnapshot GetSkinSnapshot()
        {
            return ReadState().Skins(Skins, profileContext, NextProjectionRevision());
        }

        public static BoosterInventorySnapshot GetBoosterSnapshot()
        {
            return ReadState().Boosters(profileContext, NextProjectionRevision());
        }

        public static WheelSnapshot GetWheelSnapshot()
        {
            var s = ReadState();
            long now = CurrentWheelSeconds();
            long remaining = s.NextFreeSpinUnix <= 0 || now >= s.NextFreeSpinUnix ? 0L : s.NextFreeSpinUnix - now;
            return new WheelSnapshot(s.Boosters(profileContext, NextProjectionRevision()), remaining, remaining == 0, s.ExtraSpins);
        }

        public static long CurrentWheelSeconds()
        {
            return Math.Max(0L, (long)(DateTime.UtcNow - WheelBaseTime).TotalSeconds);
        }

        public static EconomyResult ExecuteUnlockMode(ModeCard mode, string txId = null)
        {
            var s = ReadState();
            long price = ModeSelectionCatalog.Price(mode);
            string id = string.IsNullOrEmpty(txId) ? "mode:" + mode + ":" + Guid.NewGuid().ToString("N") : txId;
            return authority.Execute(new EconomyCommand(
                V5EconomyStore.DefaultProfileId, id, s.Revision, EconomyOperation.UnlockMode,
                mode: mode, quote: price));
        }

        public static EconomyResult ExecuteBuySkin(int skinId)
        {
            var s = ReadState();
            string id = "skin_" + skinId;
            long price = SkinManager.SkinPrice(skinId);
            return authority.Execute(new EconomyCommand(
                V5EconomyStore.DefaultProfileId, "buy:" + id + ":" + Guid.NewGuid().ToString("N"),
                s.Revision, EconomyOperation.BuySkin, skin: id, quote: price));
        }

        public static EconomyResult ExecuteEquipSkin(int skinId)
        {
            var s = ReadState();
            string id = "skin_" + skinId;
            return authority.Execute(new EconomyCommand(
                V5EconomyStore.DefaultProfileId, "equip:" + id + ":" + Guid.NewGuid().ToString("N"),
                s.Revision, EconomyOperation.EquipSkin, skin: id));
        }

        public static EconomyResult ExecuteBuyBooster(HudBooster kind, string txId = null)
        {
            var s = ReadState();
            long? price = BoosterShopCatalog.Price(kind);
            if (!price.HasValue) return new EconomyResult(EconomyStatus.Rejected, s);
            string id = string.IsNullOrEmpty(txId) ? "booster:" + kind + ":" + Guid.NewGuid().ToString("N") : txId;
            return authority.Execute(new EconomyCommand(
                V5EconomyStore.DefaultProfileId, id, s.Revision, EconomyOperation.BuyBooster,
                booster: kind, quote: price.Value));
        }

        public static EconomyResult ExecuteConsumeBooster(HudBooster kind)
        {
            var s = ReadState();
            return authority.Execute(new EconomyCommand(
                V5EconomyStore.DefaultProfileId, "consume:" + kind + ":" + Guid.NewGuid().ToString("N"),
                s.Revision, EconomyOperation.ConsumeBooster, booster: kind));
        }

        public static EconomyResult ExecuteFreeSpin(int slot, long unixSeconds)
        {
            var s = ReadState();
            store.StageWheelOutcome(slot, unixSeconds);
            return authority.Execute(new EconomyCommand(
                V5EconomyStore.DefaultProfileId, "freespin:" + unixSeconds + ":" + Guid.NewGuid().ToString("N"),
                s.Revision, EconomyOperation.FreeSpin));
        }

        public static EconomyResult ExecuteExtraSpin(int slot, long unixSeconds)
        {
            var s = ReadState();
            store.StageWheelOutcome(slot, unixSeconds);
            return authority.Execute(new EconomyCommand(
                V5EconomyStore.DefaultProfileId, "extraspin:" + unixSeconds + ":" + Guid.NewGuid().ToString("N"),
                s.Revision, EconomyOperation.ExtraSpin));
        }

        public static EconomyResult ExecuteSettleMatch(
            string matchId, ModeCard mode, int score, int? rank, long? eliminations,
            int coins, int xp, int kills, int food, int playSeconds)
        {
            var s = ReadState();
            var award = new MatchAward(
                matchId,
                Math.Max(0, coins),
                Math.Max(0, xp),
                Math.Max(0, score),
                1,
                Math.Max(0, playSeconds),
                Math.Max(0, kills),
                Math.Max(0, food),
                false,
                mode,
                rank,
                eliminations);
            store.StageMatchAward(award);
            return authority.Execute(new EconomyCommand(
                V5EconomyStore.DefaultProfileId, "match:" + matchId, s.Revision, EconomyOperation.SettleMatch));
        }

        public static string ValidateNickname(string candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate)) return "You";
            string trimmed = candidate.Trim();
            return trimmed.Length > 18 ? trimmed.Substring(0, 18) : trimmed;
        }

        public static bool CommitNickname(string validatedName)
        {
            if (string.IsNullOrWhiteSpace(validatedName)) return false;
            EnsureInitialized();
            DurablePrefs.SetString("PlayerName", validatedName);
            DurablePrefs.Save();
            return !DurablePrefs.IsBlocked;
        }

        public static bool CommitSettings(SettingsRequest req)
        {
            if (req == null || !req.IsMutation) return false;
            EnsureInitialized();
            if (req.Action == SettingsAction.SelectFood && req.SelectionId != null && req.SelectionId.StartsWith("food_", StringComparison.Ordinal))
            {
                if (!int.TryParse(req.SelectionId.Substring(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) ||
                    id < 0 || id >= SkinManager.FoodThemeCount) return false;
                DurablePrefs.SetInt("SelectedFoodSkinID", id);
                DurablePrefs.Save();
                return !DurablePrefs.IsBlocked;
            }
            if (req.Action == SettingsAction.SelectPit && req.SelectionId != null && req.SelectionId.StartsWith("pit_", StringComparison.Ordinal))
            {
                if (!int.TryParse(req.SelectionId.Substring(4), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) ||
                    id < 0 || id >= SkinManager.PitCount) return false;
                DurablePrefs.SetInt("SelectedPitSkinID", id);
                DurablePrefs.Save();
                return !DurablePrefs.IsBlocked;
            }
            if (req.Action == SettingsAction.SetAudio)
            {
                DurablePrefs.SetInt("SoundState", req.AudioEnabled ? 1 : 0);
                DurablePrefs.Save();
                if (MusicPlayer.instance) MusicPlayer.instance.ToggleSound();
                return !DurablePrefs.IsBlocked;
            }
            return false;
        }
    }
}
