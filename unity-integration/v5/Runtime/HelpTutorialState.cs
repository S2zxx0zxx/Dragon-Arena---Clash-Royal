using System;

namespace DragonArena.V5
{
    // Presentation identifiers only; never use these as existing game mode IDs.
    public enum HelpTopic { Controls, QuickPlay, Infinity, BattleRoyale, BossHunt, Ghetto }
    public enum HelpEntry { FirstRun, Manual }
    public enum HelpExit { Finish, Back }

    public sealed class HelpPage
    {
        public HelpTopic Topic { get; }
        public string Title { get; }
        public string Instructions { get; }
        internal HelpPage(HelpTopic topic, string title, string instructions)
        {
            Topic = topic; Title = title; Instructions = instructions;
        }
    }

    // Independently authored instructional copy, limited to R2/P03/P13 rules.
    public static class HelpContent
    {
        public const int Count = 6;
        private static readonly HelpPage[] Pages =
        {
            new HelpPage(HelpTopic.Controls, "How to play",
                "Use the joystick to steer and the boost control to accelerate. Avoid collisions. Collect food where the mode provides it. Use available boosters and pause when needed."),
            new HelpPage(HelpTopic.QuickPlay, "Quick Play",
                "Play a 120-second round with 25 bots and 600 food at the start. Collect food, survive and improve your score before the timer ends."),
            new HelpPage(HelpTopic.Infinity, "Infinity",
                "Play without a fixed round time. Food replenishes and bots respawn. Keep growing and improving your score."),
            new HelpPage(HelpTopic.BattleRoyale, "Battle Royale",
                "Start against 80 bots with 500 food. Eliminated opponents do not respawn. Aim to survive as the last remaining snake."),
            new HelpPage(HelpTopic.BossHunt, "Boss Hunt",
                "Start with 100 body parts. Ordinary food does not spawn. Grow through eliminations and play by the mode's existing rules."),
            new HelpPage(HelpTopic.Ghetto, "Ghetto",
                "Start with 300 food. Food does not replenish. Make the most of the limited resources and survive.")
        };
        public static HelpPage Get(int index)
        {
            if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
            return Pages[index];
        }
    }

    public sealed class HelpExitRequest
    {
        public long Token { get; }
        public long Context { get; }
        public long Session { get; }
        public HelpEntry Entry { get; }
        public HelpExit Exit { get; }
        // A first-run finish is a request to the existing completion owner,
        // not evidence that tutorial completion has persisted.
        public bool RequestsFirstRunCompletion => Entry == HelpEntry.FirstRun && Exit == HelpExit.Finish;
        internal HelpExitRequest(long token, long context, long session, HelpEntry entry, HelpExit exit)
        {
            Token = token; Context = context; Session = session; Entry = entry; Exit = exit;
        }
    }

    // All operations occur on the Unity main thread. No save writes, login,
    // reward, scene load or actual first-run decision is performed here.
    public sealed class HelpViewState
    {
        private long generation, context, session;
        private bool backAllowed;
        public long Context => context;
        public long Session => session;
        public HelpEntry Entry { get; private set; }
        public int Index { get; private set; }
        public bool IsOpen { get; private set; }
        public HelpExitRequest Pending { get; private set; }
        public bool CanPrevious => IsOpen && Pending == null && Index > 0;
        public bool CanNext => IsOpen && Pending == null && Index < HelpContent.Count - 1;
        public bool CanFinish => IsOpen && Pending == null && Index == HelpContent.Count - 1;
        public bool CanBack => IsOpen && Pending == null && backAllowed;

        public bool SwitchContext(long next)
        {
            if (next <= context) return false;
            context = next;
            IsOpen = false; session = 0; Index = 0; Pending = null; backAllowed = false;
            return true;
        }

        // Existing HelpPanel/boot owner decides whether first-run or manual
        // help is appropriate, and whether early back navigation is permitted.
        public bool Open(HelpEntry entry, bool allowBack)
        {
            if (context <= 0 || IsOpen || Pending != null ||
                !Enum.IsDefined(typeof(HelpEntry), entry) || generation == long.MaxValue)
                return false;
            session = ++generation;
            Entry = entry; Index = 0; IsOpen = true; backAllowed = allowBack;
            return true;
        }

        public bool Next()
        {
            if (!CanNext) return false;
            Index++; return true;
        }

        public bool Previous()
        {
            if (!CanPrevious) return false;
            Index--; return true;
        }

        public HelpExitRequest BeginExit(HelpExit exit)
        {
            if (generation == long.MaxValue ||
                (exit == HelpExit.Finish ? !CanFinish :
                exit == HelpExit.Back ? !CanBack : true))
                return null;
            Pending = new HelpExitRequest(++generation, context, session, Entry, exit);
            return Pending;
        }

        private bool Matches(long token, long ownerContext, long ownerSession) =>
            Pending != null && token > 0 && token == Pending.Token &&
            ownerContext == context && ownerSession == session &&
            Pending.Context == ownerContext && Pending.Session == ownerSession;

        // For first-run finish, owner confirms existing completion persistence
        // before acknowledging. For manual/back, this is navigation only.
        public bool CompleteExit(long token, long ownerContext, long ownerSession,
            bool firstRunCompletionCommitted)
        {
            if (!Matches(token, ownerContext, ownerSession) ||
                (Pending.RequestsFirstRunCompletion != firstRunCompletionCommitted))
                return false;
            Pending = null; IsOpen = false; Index = 0; session = 0; backAllowed = false;
            return true;
        }

        public bool CompleteRejected(long token, long ownerContext, long ownerSession)
        {
            if (!Matches(token, ownerContext, ownerSession)) return false;
            Pending = null;
            return true;
        }
    }
}
