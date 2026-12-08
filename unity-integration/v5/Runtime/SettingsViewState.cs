using System;
using System.Collections.Generic;

namespace DragonArena.V5
{
    public enum SettingsAction
    {
        SelectFood, SelectPit, SetAudio, PrivacyPolicy, CloudBackup, DeleteProgress, Help
    }

    // Real owner-supplied stable IDs, not array indexes or invented save keys.
    public sealed class SettingsCatalog
    {
        private readonly HashSet<string> food, pits;
        public const int FoodCount = 6;
        public const int PitCount = 8;
        public SettingsCatalog(IEnumerable<string> foodIds, IEnumerable<string> pitIds)
        {
            food = Read(foodIds, FoodCount);
            pits = Read(pitIds, PitCount);
        }

        private static HashSet<string> Read(IEnumerable<string> ids, int count)
        {
            if (ids == null) throw new ArgumentNullException(nameof(ids));
            var result = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in ids)
                if (string.IsNullOrWhiteSpace(id) || !result.Add(id))
                    throw new ArgumentException("Invalid or duplicate selection ID.");
            if (result.Count != count) throw new ArgumentException("Unexpected catalog count.");
            return result;
        }

        public bool Contains(SettingsAction action, string id)
        {
            if (id == null) return false;
            if (action == SettingsAction.SelectFood) return food.Contains(id);
            if (action == SettingsAction.SelectPit) return pits.Contains(id);
            return false;
        }
    }

    public sealed class SettingsSnapshot
    {
        public long Context { get; }
        public long Revision { get; }
        public string FoodId { get; }
        public string PitId { get; }
        public bool AudioEnabled { get; }

        public SettingsSnapshot(long context, long revision, string foodId, string pitId, bool audioEnabled)
        {
            if (context <= 0 || revision < 0 || string.IsNullOrWhiteSpace(foodId) ||
                string.IsNullOrWhiteSpace(pitId)) throw new ArgumentException("Invalid settings projection.");
            Context = context; Revision = revision; FoodId = foodId;
            PitId = pitId; AudioEnabled = audioEnabled;
        }
    }

    public sealed class SettingsRequest
    {
        public long Token { get; }
        public long Context { get; }
        public long BaseRevision { get; }
        public SettingsAction Action { get; }
        public string SelectionId { get; }
        public bool AudioEnabled { get; }
        public bool IsMutation => Action == SettingsAction.SelectFood ||
            Action == SettingsAction.SelectPit || Action == SettingsAction.SetAudio;

        internal SettingsRequest(long token, SettingsSnapshot snapshot,
            SettingsAction action, string id, bool audio)
        {
            Token = token; Context = snapshot.Context; BaseRevision = snapshot.Revision;
            Action = action; SelectionId = id; AudioEnabled = audio;
        }

        public bool MatchesValue(SettingsSnapshot snapshot)
        {
            if (snapshot == null) return false;
            switch (Action)
            {
                case SettingsAction.SelectFood: return snapshot.FoodId == SelectionId;
                case SettingsAction.SelectPit: return snapshot.PitId == SelectionId;
                case SettingsAction.SetAudio: return snapshot.AudioEnabled == AudioEnabled;
                default: return false;
            }
        }
    }

    // In-process UI guards only. Existing SkinManager, MusicPlayer, DurablePrefs
    // and privacy/deletion owner remain authoritative. Main thread only.
    public sealed class SettingsViewState
    {
        private readonly SettingsCatalog catalog;
        private readonly HashSet<SettingsAction> available = new HashSet<SettingsAction>();
        private long generation, context;
        public long Context => context;
        public SettingsSnapshot Current { get; private set; }
        public SettingsRequest Pending { get; private set; }

        public SettingsViewState(SettingsCatalog catalog)
        {
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        public bool SwitchContext(long next)
        {
            if (next <= context) return false;
            context = next; Current = null; Pending = null; available.Clear();
            return true;
        }

        public void SetAvailable(SettingsAction action, bool enabled)
        {
            if (!Enum.IsDefined(typeof(SettingsAction), action)) return;
            if (enabled) available.Add(action); else available.Remove(action);
        }

        private bool Valid(SettingsSnapshot snapshot) => snapshot != null && context > 0 &&
            snapshot.Context == context && catalog.Contains(SettingsAction.SelectFood, snapshot.FoodId) &&
            catalog.Contains(SettingsAction.SelectPit, snapshot.PitId);

        public bool Refresh(SettingsSnapshot snapshot)
        {
            if (!Valid(snapshot) || (Current != null && snapshot.Revision <= Current.Revision))
                return false;
            Current = snapshot;
            return true;
        }

        public bool CanRequest(SettingsAction action) =>
            Current != null && Pending == null && available.Contains(action);

        public bool CanSelect(SettingsAction action, string id) =>
            CanRequest(action) && catalog.Contains(action, id) &&
            ((action == SettingsAction.SelectFood && Current.FoodId != id) ||
             (action == SettingsAction.SelectPit && Current.PitId != id));

        public SettingsRequest BeginSelection(SettingsAction action, string id)
        {
            if (!CanSelect(action, id)) return null;
            return Start(action, id, false);
        }

        public SettingsRequest BeginAudio(bool enabled)
        {
            if (!CanRequest(SettingsAction.SetAudio) || Current.AudioEnabled == enabled) return null;
            return Start(SettingsAction.SetAudio, null, enabled);
        }

        // Only a request to open a verified existing route. Never a consent
        // decision, destructive deletion command, network request or sync grant.
        public SettingsRequest BeginRoute(SettingsAction action)
        {
            if (!CanRequest(action) || (action != SettingsAction.PrivacyPolicy &&
                action != SettingsAction.CloudBackup && action != SettingsAction.DeleteProgress &&
                action != SettingsAction.Help)) return null;
            return Start(action, null, false);
        }

        private SettingsRequest Start(SettingsAction action, string id, bool audio)
        {
            if (generation == long.MaxValue) return null;
            Pending = new SettingsRequest(++generation, Current, action, id, audio);
            return Pending;
        }

        private bool Matches(long token, long ownerContext) => Pending != null &&
            token > 0 && token == Pending.Token && ownerContext == context &&
            ownerContext == Pending.Context;

        public bool CompleteCommitted(long token, long ownerContext, SettingsSnapshot committed)
        {
            if (!Matches(token, ownerContext) || !Pending.IsMutation || !Valid(committed) ||
                committed.Revision <= Pending.BaseRevision || !Pending.MatchesValue(committed))
                return false;
            if (Current != null && committed.Revision <= Current.Revision)
            {
                if (!Pending.MatchesValue(Current)) return false;
            }
            else Current = committed;
            Pending = null;
            return true;
        }

        public bool CompleteRoute(long token, long ownerContext)
        {
            if (!Matches(token, ownerContext) || Pending.IsMutation) return false;
            Pending = null; return true;
        }

        public bool CompleteRejected(long token, long ownerContext)
        {
            if (!Matches(token, ownerContext)) return false;
            Pending = null; return true;
        }
    }
}
