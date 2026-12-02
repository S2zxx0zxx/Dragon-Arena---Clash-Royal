using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SnakeWarzIO;
using UnityEngine;

namespace DragonArena.V5
{
    public sealed class V5EconomyStore : IEconomyStore, IEconomyEvidence, IRewardJournalStore
    {
        public const string DefaultProfileId = "local";
        private const string MetaKey = "V5EconomyMeta";
        private const string ModesKey = "V5ModeAccess";
        private const string JournalKey = "V5RewardJournal";

        [Serializable]
        private sealed class ReceiptDto
        {
            public string profile;
            public string id;
            public long expectedRevision;
            public int op;
            public string skin;
            public int hasMode;
            public int mode;
            public int hasBooster;
            public int booster;
            public int hasQuote;
            public long quote;
            public int hasPaidOffer;
            public int paidOffer;
            public long revision;
            public long debit;
            public long grant;
            public long xp;
            public int hasSlot;
            public int slot;
            public int prize;
            public string evidenceKey;
            public int hasMatch;
            public string matchId;
            public int matchMode;
            public int hasRank;
            public int rank;
            public int hasElim;
            public long elim;
            public long matchCoins;
            public long matchXp;
            public long matchScore;
            public long matchGames;
            public long matchSeconds;
            public long matchKills;
            public long matchFood;
            public int noAward;
            public int newBest;
            public long coinsAfter;
            public long xpAfter;
            public long bestAfter;
            public long gamesAfter;
            public long secondsAfter;
            public long killsAfter;
            public long foodAfter;
        }

        [Serializable]
        private sealed class MetaDto
        {
            public int schema = 1;
            public long revision;
            public long extraSpins;
            public int removeAds;
            public ReceiptDto[] receipts = Array.Empty<ReceiptDto>();
        }

        [Serializable]
        private sealed class JournalEntryDto
        {
            public string id;
            public string profile;
            public string placement;
            public int reward;
            public string eventId;
        }

        [Serializable]
        private sealed class JournalDto
        {
            public int schema = 1;
            public long revision;
            public JournalEntryDto[] entries = Array.Empty<JournalEntryDto>();
        }

        private readonly object gate = new object();
        private MatchAward pendingMatchAward;
        private string pendingMatchId;
        private int pendingWheelSlot = -1;
        private long pendingWheelUnix;
        private bool hasPendingWheel;

        public void StageWheelOutcome(int slot, long unixSeconds)
        {
            lock (gate)
            {
                pendingWheelSlot = slot;
                pendingWheelUnix = unixSeconds;
                hasPendingWheel = true;
            }
        }

        public void StageMatchAward(MatchAward award)
        {
            lock (gate)
            {
                pendingMatchAward = award ?? throw new ArgumentNullException(nameof(award));
                pendingMatchId = "match:" + award.MatchId;
            }
        }

        public EconomyState Read(string profile)
        {
            lock (gate)
            {
                if (string.IsNullOrWhiteSpace(profile)) throw new ArgumentException("Missing profile.");
                DurablePrefs.Initialize();
                if (DurablePrefs.IsBlocked) throw new InvalidOperationException("DurablePrefs blocked.");

                long coins = Math.Max(0L, (long)DurablePrefs.GetInt("PlayerCoins", 0));
                long xp = Math.Max(0L, (long)DurablePrefs.GetInt("PlayerCurrentXP", 0));
                long best = Math.Max(0L, (long)DurablePrefs.GetInt("SavedBestScore", 0));
                long games = Math.Max(0L, (long)DurablePrefs.GetInt("GamesPlayed", 0));
                long seconds = Math.Max(0L, (long)DurablePrefs.GetInt("TotalPlayTime", 0));
                long kills = Math.Max(0L, (long)DurablePrefs.GetInt("TotalKills", 0));
                long food = Math.Max(0L, (long)DurablePrefs.GetInt("CollectedFood", 0));

                var ownedSkins = new List<string>();
                for (int i = 0; i < SkinManager.SkinCount; i++)
                {
                    if (SkinManager.IsOwned(i)) ownedSkins.Add("skin_" + i);
                }
                int selectedSkin = SkinManager.SelectedSkin();
                string equipped = "skin_" + selectedSkin;
                if (!ownedSkins.Contains(equipped))
                {
                    equipped = "skin_0";
                    if (!ownedSkins.Contains(equipped)) ownedSkins.Insert(0, equipped);
                }

                var stock = new long[4];
                for (int i = 0; i < 4; i++)
                    stock[i] = Math.Max(0L, (long)DurablePrefs.GetInt("AvailableBoosterByID" + i, 0));

                long lastSpin = DurablePrefs.GetLong("LastSpinTime64", DurablePrefs.GetInt("LastSpinTime", 0));
                long nextFree = lastSpin <= 0 ? 0L : checked(lastSpin + WheelCatalog.CooldownSeconds);

                var modes = ReadOrMigrateModes(games, xp, best);
                var meta = ReadMeta();
                var receipts = new List<EconomyReceipt>();
                if (meta.receipts != null)
                {
                    foreach (var dto in meta.receipts)
                    {
                        if (dto != null && dto.profile == profile)
                            receipts.Add(FromDto(dto));
                    }
                }

                return new EconomyState(
                    profile, meta.revision, coins, xp, best, games, seconds, kills, food,
                    modes, ownedSkins, equipped, stock, nextFree, meta.extraSpins,
                    meta.removeAds != 0, receipts);
            }
        }

        public SaveOutcome TryCommit(EconomyState expected, EconomyState candidate)
        {
            lock (gate)
            {
                if (expected == null || candidate == null) return SaveOutcome.Conflict;
                try
                {
                    DurablePrefs.Initialize();
                    if (DurablePrefs.IsBlocked) return SaveOutcome.Unknown;

                    var current = Read(expected.ProfileId);
                    if (current.Revision != expected.Revision) return SaveOutcome.Conflict;

                    DurablePrefs.SetInt("PlayerCoins", (int)Math.Min(int.MaxValue, candidate.Coins));
                    DurablePrefs.SetInt("PlayerCurrentXP", (int)Math.Min(int.MaxValue, candidate.Xp));
                    DurablePrefs.SetInt("SavedBestScore", (int)Math.Min(int.MaxValue, candidate.BestScore));
                    DurablePrefs.SetInt("GamesPlayed", (int)Math.Min(int.MaxValue, candidate.Games));
                    DurablePrefs.SetInt("TotalPlayTime", (int)Math.Min(int.MaxValue, candidate.Seconds));
                    DurablePrefs.SetInt("TotalKills", (int)Math.Min(int.MaxValue, candidate.Kills));
                    DurablePrefs.SetInt("CollectedFood", (int)Math.Min(int.MaxValue, candidate.Food));

                    for (int i = 0; i < SkinManager.SkinCount; i++)
                    {
                        bool owned = candidate.Owns("skin_" + i);
                        if (i >= 3 || owned)
                            DurablePrefs.SetInt("Skin_" + i + "_IsPurchased", owned ? 1 : 0);
                    }
                    int eq = ParseSkinIndex(candidate.Equipped);
                    DurablePrefs.SetInt("SelectedSkinID", eq);

                    var stock = candidate.CopyStock();
                    for (int i = 0; i < 4; i++)
                        DurablePrefs.SetInt("AvailableBoosterByID" + i, (int)Math.Min(int.MaxValue, stock[i]));

                    long lastSpin = candidate.NextFreeSpinUnix <= 0
                        ? 0L
                        : Math.Max(0L, candidate.NextFreeSpinUnix - WheelCatalog.CooldownSeconds);
                    DurablePrefs.SetLong("LastSpinTime64", lastSpin);
                    DurablePrefs.SetInt("LastSpinTime", (int)Math.Min(int.MaxValue, lastSpin));

                    var modeList = candidate.CopyModes().Select(m => ModeToInt(m).ToString(CultureInfo.InvariantCulture));
                    DurablePrefs.SetString(ModesKey, string.Join(",", modeList));

                    var meta = new MetaDto
                    {
                        schema = 1,
                        revision = candidate.Revision,
                        extraSpins = candidate.ExtraSpins,
                        removeAds = candidate.RemoveAds ? 1 : 0,
                        receipts = candidate.CopyReceipts().OrderBy(r => r.Revision).Select(ToDto).ToArray()
                    };
                    DurablePrefs.SetString(MetaKey, JsonUtility.ToJson(meta));
                    DurablePrefs.Save();
                    return DurablePrefs.IsBlocked ? SaveOutcome.Unknown : SaveOutcome.Committed;
                }
                catch (Exception)
                {
                    return SaveOutcome.Unknown;
                }
            }
        }

        public bool CanConsumeBooster(EconomyCommand command, EconomyState current)
        {
            if (command == null || current == null || !command.Booster.HasValue) return false;
            return !DurablePrefs.IsBlocked &&
                GameController.isGameStarted && !GameController.isGameFinished &&
                current.Count(command.Booster.Value) > 0;
        }

        public bool TryEarned(EconomyCommand command, out string verifiedEventId)
        {
            verifiedEventId = null;
            return false; // Routed through RewardEconomyEvidence when rewarded SDK is configured.
        }

        public bool TryWheel(EconomyCommand command, EconomyState current, out int slot, out long unixSeconds)
        {
            lock (gate)
            {
                slot = -1;
                unixSeconds = 0;
                if (!hasPendingWheel || pendingWheelSlot < 0 || pendingWheelSlot >= WheelCatalog.Slots)
                    return false;
                slot = pendingWheelSlot;
                unixSeconds = pendingWheelUnix;
                return true;
            }
        }

        public bool TryMatch(EconomyCommand command, out MatchAward award)
        {
            lock (gate)
            {
                award = null;
                if (command == null || pendingMatchAward == null || command.Id != pendingMatchId)
                    return false;
                award = pendingMatchAward;
                return true;
            }
        }

        RewardJournalState IRewardJournalStore.Read()
        {
            lock (gate)
            {
                DurablePrefs.Initialize();
                if (DurablePrefs.IsBlocked) throw new InvalidOperationException("DurablePrefs blocked.");
                string raw = DurablePrefs.GetString(JournalKey, string.Empty);
                if (string.IsNullOrWhiteSpace(raw)) return new RewardJournalState(0, Array.Empty<RewardJournalEntry>());
                var dto = JsonUtility.FromJson<JournalDto>(raw);
                if (dto == null || dto.schema != 1 || dto.revision < 0)
                    throw new InvalidOperationException("Invalid reward journal.");
                var list = new List<RewardJournalEntry>();
                if (dto.entries != null)
                {
                    foreach (var e in dto.entries)
                    {
                        if (e == null) continue;
                        var attempt = new RewardAttempt(e.id, e.profile, e.placement, (AdReward)e.reward);
                        list.Add(new RewardJournalEntry(attempt, string.IsNullOrWhiteSpace(e.eventId) ? null : e.eventId));
                    }
                }
                return new RewardJournalState(dto.revision, list);
            }
        }

        SaveOutcome IRewardJournalStore.TryCommit(RewardJournalState expected, RewardJournalState candidate)
        {
            lock (gate)
            {
                if (expected == null || candidate == null) return SaveOutcome.Conflict;
                try
                {
                    var current = ((IRewardJournalStore)this).Read();
                    if (current.Revision != expected.Revision) return SaveOutcome.Conflict;
                    var dto = new JournalDto
                    {
                        schema = 1,
                        revision = candidate.Revision,
                        entries = candidate.CopyEntries().Select(e => new JournalEntryDto
                        {
                            id = e.Attempt.Id,
                            profile = e.Attempt.Profile,
                            placement = e.Attempt.Placement,
                            reward = (int)e.Attempt.Reward,
                            eventId = e.EventId ?? string.Empty
                        }).ToArray()
                    };
                    DurablePrefs.SetString(JournalKey, JsonUtility.ToJson(dto));
                    DurablePrefs.Save();
                    return DurablePrefs.IsBlocked ? SaveOutcome.Unknown : SaveOutcome.Committed;
                }
                catch (Exception)
                {
                    return SaveOutcome.Unknown;
                }
            }
        }

        private static List<ModeCard> ReadOrMigrateModes(long games, long xp, long best)
        {
            string raw = DurablePrefs.GetString(ModesKey, string.Empty);
            var set = new HashSet<ModeCard> { ModeCard.QuickPlay, ModeCard.Infinity };
            if (!string.IsNullOrWhiteSpace(raw))
            {
                foreach (var part in raw.Split(','))
                {
                    if (int.TryParse(part.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) &&
                        id >= 0 && id <= 4)
                    {
                        set.Add(IntToMode(id));
                    }
                }
                return set.ToList();
            }

            // Grandfather existing / migrated saves without losing previously accessible modes.
            bool existingSave = games > 0 || xp > 0 || best > 0 ||
                DurablePrefs.GetInt("TutorialIsShown", 0) == 1 ||
                DurablePrefs.GetInt("GameModeID", 0) >= 2 ||
                DurablePrefs.HasKey("MigrationSource") ||
                DurablePrefs.HasKey("LegacyV3Envelope");
            if (existingSave)
            {
                set.Add(ModeCard.BossHunt);
                set.Add(ModeCard.Ghetto);
                set.Add(ModeCard.BattleRoyale);
            }
            DurablePrefs.SetString(ModesKey, string.Join(",", set.Select(m => ModeToInt(m).ToString(CultureInfo.InvariantCulture))));
            DurablePrefs.Save();
            return set.ToList();
        }

        private static MetaDto ReadMeta()
        {
            string raw = DurablePrefs.GetString(MetaKey, string.Empty);
            if (string.IsNullOrWhiteSpace(raw)) return new MetaDto();
            var dto = JsonUtility.FromJson<MetaDto>(raw);
            if (dto == null || dto.schema != 1 || dto.revision < 0 || dto.extraSpins < 0)
                throw new InvalidOperationException("Corrupt V5 economy metadata.");
            return dto;
        }

        public static int ModeToInt(ModeCard mode)
        {
            switch (mode)
            {
                case ModeCard.QuickPlay: return 0;
                case ModeCard.Infinity: return 1;
                case ModeCard.BossHunt: return 2;
                case ModeCard.Ghetto: return 3;
                case ModeCard.BattleRoyale: return 4;
                default: throw new ArgumentOutOfRangeException(nameof(mode));
            }
        }

        public static ModeCard IntToMode(int id)
        {
            switch (id)
            {
                case 0: return ModeCard.QuickPlay;
                case 1: return ModeCard.Infinity;
                case 2: return ModeCard.BossHunt;
                case 3: return ModeCard.Ghetto;
                case 4: return ModeCard.BattleRoyale;
                default: throw new ArgumentOutOfRangeException(nameof(id));
            }
        }

        public static int ParseSkinIndex(string skinId)
        {
            if (string.IsNullOrEmpty(skinId) || !skinId.StartsWith("skin_", StringComparison.Ordinal))
                return 0;
            return int.TryParse(skinId.Substring(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) &&
                SkinManager.IsSkinId(id) ? id : 0;
        }

        private static ReceiptDto ToDto(EconomyReceipt r)
        {
            var c = r.Command;
            var m = r.MatchAward;
            return new ReceiptDto
            {
                profile = c.ProfileId,
                id = c.Id,
                expectedRevision = c.ExpectedRevision,
                op = (int)c.Operation,
                skin = c.Skin ?? string.Empty,
                hasMode = c.Mode.HasValue ? 1 : 0,
                mode = c.Mode.HasValue ? (int)c.Mode.Value : 0,
                hasBooster = c.Booster.HasValue ? 1 : 0,
                booster = c.Booster.HasValue ? (int)c.Booster.Value : 0,
                hasQuote = c.Quote.HasValue ? 1 : 0,
                quote = c.Quote ?? 0,
                hasPaidOffer = c.PaidOffer.HasValue ? 1 : 0,
                paidOffer = c.PaidOffer.HasValue ? (int)c.PaidOffer.Value : 0,
                revision = r.Revision,
                debit = r.CoinDebit,
                grant = r.CoinGrant,
                xp = r.XpGrant,
                hasSlot = r.Slot.HasValue ? 1 : 0,
                slot = r.Slot ?? 0,
                prize = r.Prize.HasValue ? (int)r.Prize.Value : 0,
                evidenceKey = r.EvidenceKey ?? string.Empty,
                hasMatch = m != null ? 1 : 0,
                matchId = m?.MatchId ?? string.Empty,
                matchMode = m != null ? (int)m.Mode : 0,
                hasRank = m?.Rank.HasValue == true ? 1 : 0,
                rank = m?.Rank ?? 0,
                hasElim = m?.Eliminations.HasValue == true ? 1 : 0,
                elim = m?.Eliminations ?? 0,
                matchCoins = m?.Coins ?? 0,
                matchXp = m?.Xp ?? 0,
                matchScore = m?.Score ?? 0,
                matchGames = m?.Games ?? 0,
                matchSeconds = m?.Seconds ?? 0,
                matchKills = m?.Kills ?? 0,
                matchFood = m?.Food ?? 0,
                noAward = m != null && m.NoAward ? 1 : 0,
                newBest = r.NewBest ? 1 : 0,
                coinsAfter = r.CoinsAfter,
                xpAfter = r.XpAfter,
                bestAfter = r.BestAfter,
                gamesAfter = r.GamesAfter,
                secondsAfter = r.SecondsAfter,
                killsAfter = r.KillsAfter,
                foodAfter = r.FoodAfter
            };
        }

        private static EconomyReceipt FromDto(ReceiptDto d)
        {
            var cmd = new EconomyCommand(
                d.profile,
                d.id,
                d.expectedRevision,
                (EconomyOperation)d.op,
                string.IsNullOrEmpty(d.skin) ? null : d.skin,
                d.hasMode != 0 ? (ModeCard?)d.mode : null,
                d.hasBooster != 0 ? (HudBooster?)d.booster : null,
                d.hasQuote != 0 ? (long?)d.quote : null,
                d.hasPaidOffer != 0 ? (LogicalPaidOffer?)d.paidOffer : null);
            MatchAward award = d.hasMatch != 0
                ? new MatchAward(
                    d.matchId, d.matchCoins, d.matchXp, d.matchScore, d.matchGames,
                    d.matchSeconds, d.matchKills, d.matchFood, d.noAward != 0,
                    (ModeCard)d.matchMode, d.hasRank != 0 ? (int?)d.rank : null,
                    d.hasElim != 0 ? (long?)d.elim : null)
                : null;
            return new EconomyReceipt(
                cmd, d.revision, d.debit, d.grant, d.xp,
                d.hasSlot != 0 ? (int?)d.slot : null,
                d.hasSlot != 0 ? (WheelPrize?)d.prize : null,
                string.IsNullOrEmpty(d.evidenceKey) ? null : d.evidenceKey,
                award, d.newBest != 0,
                d.coinsAfter, d.xpAfter, d.bestAfter, d.gamesAfter, d.secondsAfter, d.killsAfter, d.foodAfter);
        }
    }
}
