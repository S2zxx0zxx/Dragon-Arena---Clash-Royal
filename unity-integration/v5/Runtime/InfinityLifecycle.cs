using System;

namespace DragonArena.V5
{
    public enum InfinityPhase { Initializing, Running, Paused, Finished, Aborted }

    // Optional actual population/cumulative observations. Null means unavailable,
    // never zero. Counts are not spawn targets or a new replenishment scheduler.
    public sealed class InfinitySample
    {
        public long Match { get; }
        public long Revision { get; }
        public long ElapsedSeconds { get; }
        public long Score { get; }
        public int? LiveBots { get; }
        public int? LiveFood { get; }
        public long? CompletedBotRespawns { get; }
        public long? CompletedFoodReplenishments { get; }
        public InfinitySample(long match,long revision,long elapsedSeconds,long score,
            int? liveBots=null,int? liveFood=null,long? completedBotRespawns=null,
            long? completedFoodReplenishments=null)
        {
            if(match<=0||revision<0||elapsedSeconds<0||score<0||liveBots<0||liveFood<0||
                completedBotRespawns<0||completedFoodReplenishments<0)
                throw new ArgumentException("Invalid Infinity observation.");
            Match=match;Revision=revision;ElapsedSeconds=elapsedSeconds;Score=score;
            LiveBots=liveBots;LiveFood=liveFood;
            CompletedBotRespawns=completedBotRespawns;
            CompletedFoodReplenishments=completedFoodReplenishments;
        }
    }

    public sealed class InfinityResult
    {
        public InfinitySample Final { get; }
        public int? Rank { get; }
        public long? Eliminations { get; }
        public InfinityResult(InfinitySample final,int? rank=null,long? eliminations=null)
        {
            if(final==null||rank<=0||eliminations<0)
                throw new ArgumentException("Invalid Infinity result.");
            Final=final;Rank=rank;Eliminations=eliminations;
        }
    }

    // Existing GameController is the sole simulation/clock/spawn/termination
    // authority. This bounded observer does not schedule, spawn, kill, tick,
    // settle or write saves. Use one instance per actual owner, main thread.
    public sealed class InfinityLifecycle
    {
        private long match,revision=-1;
        private long? lastRespawns,lastReplenishments,pausedRespawns,pausedReplenishments;
        private int? pausedBots,pausedFood;
        private bool dispositionConfirmed,resultTaken;
        public long Match=>match;
        public long Revision=>revision;
        public InfinityPhase Phase {get;private set;}=InfinityPhase.Aborted;
        public InfinitySample Current {get;private set;}
        public InfinityResult Result {get;private set;}
        public bool DispositionConfirmed=>dispositionConfirmed;

        public bool Begin(long next)
        {
            if(next<=match||Phase==InfinityPhase.Initializing||
                Phase==InfinityPhase.Running||Phase==InfinityPhase.Paused||
                (Phase==InfinityPhase.Finished&&!dispositionConfirmed))return false;
            match=next;revision=-1;Current=null;Result=null;
            lastRespawns=null;lastReplenishments=null;ClearPauseBaseline();
            dispositionConfirmed=false;resultTaken=false;Phase=InfinityPhase.Initializing;
            return true;
        }
        private bool Fresh(long m,long r)=>m>0&&m==match&&r>=0&&r>revision;
        private bool Valid(InfinitySample s,bool frozen)
        {
            if(s==null||!Fresh(s.Match,s.Revision))return false;
            if(Current!=null&&(s.ElapsedSeconds<Current.ElapsedSeconds||
                (frozen&&(s.ElapsedSeconds!=Current.ElapsedSeconds||s.Score!=Current.Score))))
                return false;
            if(s.CompletedBotRespawns.HasValue&&lastRespawns.HasValue&&
                s.CompletedBotRespawns.Value<lastRespawns.Value)return false;
            if(s.CompletedFoodReplenishments.HasValue&&lastReplenishments.HasValue&&
                s.CompletedFoodReplenishments.Value<lastReplenishments.Value)return false;
            // Pause checks apply only to observations with comparable values.
            // An omitted metric never manufactures a count.
            if(frozen&&((s.LiveBots.HasValue&&pausedBots.HasValue&&s.LiveBots!=pausedBots)||
                (s.LiveFood.HasValue&&pausedFood.HasValue&&s.LiveFood!=pausedFood)||
                (s.CompletedBotRespawns.HasValue&&pausedRespawns.HasValue&&s.CompletedBotRespawns!=pausedRespawns)||
                (s.CompletedFoodReplenishments.HasValue&&pausedReplenishments.HasValue&&s.CompletedFoodReplenishments!=pausedReplenishments)))
                return false;
            return true;
        }
        private void Accept(InfinitySample s)
        {
            Current=s;revision=s.Revision;
            if(s.CompletedBotRespawns.HasValue)lastRespawns=s.CompletedBotRespawns;
            if(s.CompletedFoodReplenishments.HasValue)lastReplenishments=s.CompletedFoodReplenishments;
        }

        private void ClearPauseBaseline()
        {
            pausedBots=null;pausedFood=null;pausedRespawns=null;pausedReplenishments=null;
        }
        private void ObservePauseBaseline(InfinitySample s)
        {
            if(s.LiveBots.HasValue)pausedBots=s.LiveBots;
            if(s.LiveFood.HasValue)pausedFood=s.LiveFood;
            if(s.CompletedBotRespawns.HasValue)pausedRespawns=s.CompletedBotRespawns;
            if(s.CompletedFoodReplenishments.HasValue)pausedReplenishments=s.CompletedFoodReplenishments;
        }

        // Actual owner confirms completed initialization. No guessed population
        // size, spawn interval or mandatory clock origin is imposed.
        public bool ConfirmInitialized(InfinitySample s)
        {
            if(Phase!=InfinityPhase.Initializing||!Valid(s,false))return false;
            Accept(s);Phase=InfinityPhase.Running;return true;
        }
        public bool ConfirmInitializationAborted(long m,long r)
        {
            if(Phase!=InfinityPhase.Initializing||!Fresh(m,r))return false;
            revision=r;Phase=InfinityPhase.Aborted;return true;
        }
        public bool ObserveRunning(InfinitySample s)
        {
            if(Phase!=InfinityPhase.Running||!Valid(s,false))return false;
            Accept(s);return true;
        }
        public bool ConfirmPaused(InfinitySample s)
        {
            if(Phase!=InfinityPhase.Running||!Valid(s,false))return false;
            Accept(s);ClearPauseBaseline();ObservePauseBaseline(s);Phase=InfinityPhase.Paused;return true;
        }
        public bool ObservePaused(InfinitySample s)
        {
            if(Phase!=InfinityPhase.Paused||!Valid(s,true))return false;
            Accept(s);ObservePauseBaseline(s);return true;
        }
        public bool ConfirmResumed(InfinitySample s)
        {
            if(Phase!=InfinityPhase.Paused||!Valid(s,true))return false;
            Accept(s);ClearPauseBaseline();Phase=InfinityPhase.Running;return true;
        }

        // There is no timer-expiry transition. Only the existing owner can
        // report an actual terminal decision (death, exit, or existing policy).
        public bool ConfirmFinished(InfinityResult result)
        {
            if(result==null||(Phase!=InfinityPhase.Running&&Phase!=InfinityPhase.Paused)||
                !Valid(result.Final,Phase==InfinityPhase.Paused))return false;
            Accept(result.Final);Result=result;Phase=InfinityPhase.Finished;return true;
        }
        // Confirm only after existing durable settlement or no-award policy.
        public bool ConfirmDisposition(long m,long finalRevision)
        {
            if(m!=match||Phase!=InfinityPhase.Finished||Result==null||
                finalRevision!=Result.Final.Revision||dispositionConfirmed)return false;
            dispositionConfirmed=true;return true;
        }
        public bool TryTakeResult(long m,out InfinityResult result)
        {
            result=null;
            if(m!=match||Phase!=InfinityPhase.Finished||!dispositionConfirmed||resultTaken)return false;
            resultTaken=true;result=Result;return true;
        }
    }

    public static class InfinityHudProjection
    {
        public static bool Matches(InfinityLifecycle lifecycle,HudSnapshot snapshot)
        {
            if(lifecycle==null||lifecycle.Current==null||snapshot==null||
                snapshot.Match!=lifecycle.Match||snapshot.Revision!=lifecycle.Revision||
                snapshot.Mode!=ModeCard.Infinity||snapshot.Clock!=HudClock.Elapsed||
                snapshot.Seconds!=lifecycle.Current.ElapsedSeconds||snapshot.Score!=lifecycle.Current.Score)
                return false;
            switch(lifecycle.Phase)
            {
                case InfinityPhase.Running:return snapshot.Phase==HudPhase.Running;
                case InfinityPhase.Paused:return snapshot.Phase==HudPhase.Paused;
                case InfinityPhase.Finished:return snapshot.Phase==HudPhase.Finished;
                default:return false;
            }
        }
    }
}
