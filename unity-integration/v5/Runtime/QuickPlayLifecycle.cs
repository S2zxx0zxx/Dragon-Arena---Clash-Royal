using System;

namespace DragonArena.V5
{
    public static class QuickPlayRules
    {
        public const int DurationSeconds = 120;
        public const int InitialBots = 25;
        public const int InitialFood = 600;
        public static bool MatchesInitialSetup(int duration,int bots,int food) =>
            duration == DurationSeconds && bots == InitialBots && food == InitialFood;
    }

    public enum QuickPlayPhase { Initializing, Running, Paused, Finished, Aborted }
    public enum QuickPlayEnd { TimerExpired, OwnerEnded }

    // Frozen result supplied by the existing match owner, not a reward formula.
    public sealed class QuickPlayResult
    {
        public long Match { get; }
        public long Revision { get; }
        public QuickPlayEnd Reason { get; }
        public long Score { get; }
        public int? Rank { get; }
        public long? Eliminations { get; }

        public QuickPlayResult(long match,long revision,QuickPlayEnd reason,long score,
            int? rank,long? eliminations)
        {
            if(match<=0||revision<0||!Enum.IsDefined(typeof(QuickPlayEnd),reason)||
                score<0||rank<=0||eliminations<0)
                throw new ArgumentException("Invalid result projection.");
            Match=match;Revision=revision;Reason=reason;Score=score;
            Rank=rank;Eliminations=eliminations;
        }
    }

    // In-process observation / result handoff only. Existing GameController
    // owns match timing, initialization, collisions, terminal decisions and
    // the canonical durable settlement. No wall clock or save writes here.
    // All calls are serialized on the actual owner's Unity main thread.
    public sealed class QuickPlayLifecycle
    {
        private long match,revision=-1;
        private long score;
        private int seconds;
        private bool settlementConfirmed,resultTaken;
        public long Match=>match;
        public long Revision=>revision;
        public QuickPlayPhase Phase {get;private set;}=QuickPlayPhase.Aborted;
        public int RemainingSeconds=>seconds;
        public long Score=>score;
        public QuickPlayResult Result {get;private set;}
        public bool SettlementConfirmed=>settlementConfirmed;

        // The owner starts an epoch only after the previous actual operation
        // has safely retired. The view cannot create or restart a match.
        public bool Begin(long nextMatch)
        {
            if(nextMatch<=match || Phase==QuickPlayPhase.Initializing ||
                Phase==QuickPlayPhase.Running || Phase==QuickPlayPhase.Paused ||
                (Phase==QuickPlayPhase.Finished&&!settlementConfirmed))
                return false;
            match=nextMatch;revision=-1;score=0;seconds=QuickPlayRules.DurationSeconds;
            settlementConfirmed=false;resultTaken=false;Result=null;
            Phase=QuickPlayPhase.Initializing;return true;
        }

        private bool Fresh(long m,long r)=>m>0&&m==match&&r>=0&&r>revision;

        // Counts are actual completed initialization evidence, not configured
        // targets or current live counts sampled after gameplay starts.
        public bool ConfirmInitialized(long m,long r,int duration,int spawnedBots,int spawnedFood,long initialScore)
        {
            if(!Fresh(m,r)||Phase!=QuickPlayPhase.Initializing||initialScore<0||
                !QuickPlayRules.MatchesInitialSetup(duration,spawnedBots,spawnedFood))
                return false;
            revision=r;score=initialScore;seconds=duration;Phase=QuickPlayPhase.Running;
            return true;
        }

        // Owner confirms failed initialization / existing safe cleanup. No
        // inferred timeout threshold, reward or automatic lobby transition.
        public bool ConfirmInitializationAborted(long m,long r)
        {
            if(!Fresh(m,r)||Phase!=QuickPlayPhase.Initializing)return false;
            revision=r;Phase=QuickPlayPhase.Aborted;return true;
        }

        // Samples must use the owner's actual remaining whole seconds, with a
        // consistent rounding convention. Equal samples are allowed; the
        // observer does not count down or auto-finish when zero is observed.
        public bool ObserveRunning(long m,long r,int remaining,long currentScore)
        {
            if(!Fresh(m,r)||Phase!=QuickPlayPhase.Running||remaining<0||
                remaining>seconds||currentScore<0)return false;
            revision=r;seconds=remaining;score=currentScore;return true;
        }

        public bool ConfirmPaused(long m,long r,int remaining,long currentScore)
        {
            if(!Fresh(m,r)||Phase!=QuickPlayPhase.Running||remaining<0||
                remaining>seconds||currentScore<0)return false;
            revision=r;seconds=remaining;score=currentScore;Phase=QuickPlayPhase.Paused;
            return true;
        }

        public bool ObservePaused(long m,long r,int remaining,long currentScore)
        {
            if(!Fresh(m,r)||Phase!=QuickPlayPhase.Paused||remaining!=seconds||
                currentScore!=score)return false;
            revision=r;return true;
        }

        public bool ConfirmResumed(long m,long r,int remaining,long currentScore)
        {
            if(!Fresh(m,r)||Phase!=QuickPlayPhase.Paused||remaining!=seconds||
                currentScore!=score)return false;
            revision=r;Phase=QuickPlayPhase.Running;return true;
        }

        // Owner decides death, exit or any other existing terminal policy.
        // TimerExpired is accepted only with an authoritative zero clock.
        // Freeze one immutable result before result-panel presentation.
        public bool ConfirmFinished(QuickPlayResult result,int remaining)
        {
            if(result==null||!Fresh(result.Match,result.Revision)||
                (Phase!=QuickPlayPhase.Running&&Phase!=QuickPlayPhase.Paused)||
                remaining<0||remaining>seconds||
                (result.Reason==QuickPlayEnd.TimerExpired&&remaining!=0)||
                (Phase==QuickPlayPhase.Paused&&remaining!=seconds))
                return false;
            revision=result.Revision;seconds=remaining;score=result.Score;
            Result=result;Phase=QuickPlayPhase.Finished;return true;
        }

        // Owner reports an actual final disposition only AFTER reconciling
        // durable settlement (or its existing authoritative no-award policy).
        // This is not the transaction or proof of persistence by itself.
        public bool ConfirmSettlement(long m,long finalRevision)
        {
            if(m!=match||Phase!=QuickPlayPhase.Finished||Result==null||
                finalRevision!=Result.Revision||settlementConfirmed)return false;
            settlementConfirmed=true;return true;
        }

        // Once-only UI handoff within this observer instance. Re-rendering
        // Result is harmless; actual reward idempotency belongs to DurablePrefs.
        public bool TryTakeResult(long m,out QuickPlayResult result)
        {
            result=null;
            if(m!=match||Phase!=QuickPlayPhase.Finished||
                !settlementConfirmed||resultTaken)return false;
            resultTaken=true;result=Result;return true;
        }
    }
}
