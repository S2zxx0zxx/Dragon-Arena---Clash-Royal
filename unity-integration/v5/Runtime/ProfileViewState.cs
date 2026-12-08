using System;

namespace DragonArena.V5
{
    // Projection of the existing local profile. Context and revision are
    // monotonic owner-supplied presentation epochs, not PGS IDs or save keys.
    public sealed class ProfileSnapshot
    {
        public long Context { get; }
        public long Revision { get; }
        public string Nickname { get; }
        public int Level { get; }
        public float XpFraction { get; }
        public long BestScore { get; }
        public long? GamesPlayed { get; }
        public long? TotalPlaySeconds { get; }
        public long? Kills { get; }
        public long? CollectedFood { get; }

        public ProfileSnapshot(long context, long revision, string nickname,
            int level, float xpFraction, long bestScore, long? gamesPlayed = null,
            long? totalPlaySeconds = null, long? kills = null, long? collectedFood = null)
        {
            if (context <= 0 || revision < 0 || nickname == null || level < 0 ||
                float.IsNaN(xpFraction) || float.IsInfinity(xpFraction) ||
                xpFraction < 0f || xpFraction > 1f || bestScore < 0 ||
                gamesPlayed < 0 || totalPlaySeconds < 0 || kills < 0 || collectedFood < 0)
                throw new ArgumentOutOfRangeException("profile");
            Context = context; Revision = revision; Nickname = nickname;
            Level = level; XpFraction = xpFraction; BestScore = bestScore;
            GamesPlayed = gamesPlayed; TotalPlaySeconds = totalPlaySeconds;
            Kills = kills; CollectedFood = collectedFood;
        }
    }

    public sealed class RenameRequest
    {
        public long Token { get; }
        public long Context { get; }
        public long BaseRevision { get; }
        public string Nickname { get; }
        internal RenameRequest(long token, ProfileSnapshot snapshot, string nickname)
        {
            Token = token; Context = snapshot.Context;
            BaseRevision = snapshot.Revision; Nickname = nickname;
        }
    }

    // Main-thread presentation contract only. Never calculates or grants XP,
    // creates accounts, writes prefs, or claims persistence without owner evidence.
    public sealed class ProfileViewState
    {
        private long context;
        private long generation;
        public ProfileSnapshot Current { get; private set; }
        public RenameRequest Pending { get; private set; }
        public long Context => context;

        // The real profile owner must advance this epoch before changing context.
        // Old callbacks are rejected, including after a return to a previous account.
        public bool SwitchContext(long next)
        {
            if (next <= context) return false;
            context = next;
            Current = null;
            Pending = null;
            return true;
        }

        public bool Refresh(ProfileSnapshot snapshot)
        {
            if (snapshot == null || context <= 0 || snapshot.Context != context ||
                (Current != null && snapshot.Revision <= Current.Revision))
                return false;
            Current = snapshot;
            return true;
        }

        // Candidate must be validated/canonicalized by the actual existing nickname
        // authority. Do not truncate, normalize, or impose a new length policy here.
        public RenameRequest BeginRename(string validatedCandidate)
        {
            if (Current == null || Pending != null ||
                string.IsNullOrWhiteSpace(validatedCandidate) ||
                string.Equals(validatedCandidate, Current.Nickname, StringComparison.Ordinal) ||
                generation == long.MaxValue)
                return null;
            Pending = new RenameRequest(++generation, Current, validatedCandidate);
            return Pending;
        }

        private bool Matches(long token, long ownerContext)
        {
            return Pending != null && token > 0 && Pending.Token == token &&
                ownerContext == context && Pending.Context == ownerContext;
        }

        // Owner may report success only after the real durable local transaction
        // commits. An already-observed newer projection of the same nickname can
        // acknowledge that result without rolling back statistics or progression.
        public bool CompleteCommitted(long token, long ownerContext, ProfileSnapshot committed)
        {
            if (!Matches(token, ownerContext) || committed == null ||
                committed.Context != context || committed.Revision <= Pending.BaseRevision ||
                !string.Equals(committed.Nickname, Pending.Nickname, StringComparison.Ordinal))
                return false;
            if (Current != null && committed.Revision <= Current.Revision)
            {
                if (!string.Equals(Current.Nickname, committed.Nickname, StringComparison.Ordinal))
                    return false;
            }
            else
            {
                Current = committed;
            }
            Pending = null;
            return true;
        }

        public bool CompleteRejected(long token, long ownerContext)
        {
            if (!Matches(token, ownerContext)) return false;
            Pending = null;
            return true;
        }

        public static string FormatDuration(long seconds)
        {
            if (seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            // No TimeSpan overflow for long counters. Actual unit mapping is owned
            // by the existing profile adapter; this method accepts whole seconds.
            return (seconds / 3600).ToString() + ":" +
                ((seconds / 60) % 60).ToString("D2") + ":" +
                (seconds % 60).ToString("D2");
        }
    }
}
