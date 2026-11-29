using System;
using System.Collections.Generic;

namespace DragonArena.V5
{
    public static class GhettoRules
    {
        public const int InitialFood=300;
        public const int ReplenishmentSpawns=0;
    }
    public enum GhettoPhase { Initializing, Running, Paused, Finished, Aborted }

    // Actual owner-supplied stable IDs for initial ordinary food only.
    // Do not classify death drops or other objects without source evidence.
    public sealed class GhettoSample
    {
        private readonly HashSet<long> remaining;
        public long Match {get;}
        public long Revision {get;}
        public long Score {get;}
        public bool PlayerAlive {get;}
        public long ReplenishmentSpawns {get;}
        public long? Eliminations {get;}
        public HudClock Clock {get;}
        public long Seconds {get;}
        public int RemainingInitialFood=>remaining.Count;
        public int RemovedInitialFood=>GhettoRules.InitialFood-remaining.Count;

        public GhettoSample(long match,long revision,long score,bool playerAlive,
            IEnumerable<long> remainingInitialFood,long replenishmentSpawns,
            HudClock clock,long seconds,long? eliminations=null)
        {
            if(match<=0||revision<0||score<0||remainingInitialFood==null||
                replenishmentSpawns<0||seconds<0||eliminations<0||
                !Enum.IsDefined(typeof(HudClock),clock)||(clock==HudClock.None&&seconds!=0))
                throw new ArgumentException("Invalid Ghetto observation.");
            remaining=new HashSet<long>();
            foreach(long id in remainingInitialFood)
                if(id<=0||!remaining.Add(id)||remaining.Count>GhettoRules.InitialFood)
                    throw new ArgumentException("Invalid initial food roster.");
            Match=match;Revision=revision;Score=score;PlayerAlive=playerAlive;
            ReplenishmentSpawns=replenishmentSpawns;Clock=clock;Seconds=seconds;
            Eliminations=eliminations;
        }
        internal bool IsSubsetOf(GhettoSample prior)=>remaining.IsSubsetOf(prior.remaining);
        internal bool SameRoster(GhettoSample prior)=>remaining.SetEquals(prior.remaining);
        public bool ContainsInitialFood(long id)=>remaining.Contains(id);
    }

    public sealed class GhettoResult
    {
        public GhettoSample Final {get;}
        public int? Rank {get;}
        public GhettoResult(GhettoSample final,int? rank=null)
        {
            if(final==null||rank<=0)throw new ArgumentException("Invalid Ghetto result.");
            Final=final;Rank=rank;
        }
    }

    // Bounded diagnostic observer; never spawns food, grants points, runs a
    // clock, chooses terminal outcomes or writes a save. Main thread only.
    public sealed class GhettoLifecycle
    {
        private long match,revision=-1;
        private long? lastKills,pausedKills;
        private bool dispositionConfirmed,resultTaken;
        public long Match=>match;
        public long Revision=>revision;
        public GhettoPhase Phase {get;private set;}=GhettoPhase.Aborted;
        public GhettoSample Current {get;private set;}
        public GhettoResult Result {get;private set;}

        public bool Begin(long next)
        {
            if(next<=match||Phase==GhettoPhase.Initializing||Phase==GhettoPhase.Running||
                Phase==GhettoPhase.Paused||(Phase==GhettoPhase.Finished&&!dispositionConfirmed))
                return false;
            match=next;revision=-1;Current=null;Result=null;lastKills=null;pausedKills=null;
            dispositionConfirmed=false;resultTaken=false;Phase=GhettoPhase.Initializing;
            return true;
        }
        private bool Fresh(long m,long r)=>m>0&&m==match&&r>=0&&r>revision;
        private bool Valid(GhettoSample s,bool frozen)
        {
            if(s==null||!Fresh(s.Match,s.Revision)||s.ReplenishmentSpawns!=GhettoRules.ReplenishmentSpawns)
                return false;
            if(Current!=null&&(!s.IsSubsetOf(Current)||s.Clock!=Current.Clock||
                (s.Clock==HudClock.Countdown&&s.Seconds>Current.Seconds)||
                (s.Clock==HudClock.Elapsed&&s.Seconds<Current.Seconds)||
                (!Current.PlayerAlive&&s.PlayerAlive)))return false;
            if(s.Eliminations.HasValue&&lastKills.HasValue&&s.Eliminations<lastKills)return false;
            if(frozen&&(!s.SameRoster(Current)||s.Seconds!=Current.Seconds||
                s.Score!=Current.Score||s.PlayerAlive!=Current.PlayerAlive||
                (s.Eliminations.HasValue&&pausedKills.HasValue&&s.Eliminations!=pausedKills)))
                return false;
            return true;
        }
        private void Accept(GhettoSample s)
        {
            Current=s;revision=s.Revision;
            if(s.Eliminations.HasValue)lastKills=s.Eliminations;
        }
        public bool ConfirmInitialized(GhettoSample s)
        {
            if(Phase!=GhettoPhase.Initializing||!Valid(s,false)||
                s.RemainingInitialFood!=GhettoRules.InitialFood||!s.PlayerAlive||
                (s.Eliminations.HasValue&&s.Eliminations!=0))return false;
            Accept(s);Phase=GhettoPhase.Running;return true;
        }
        public bool ConfirmInitializationAborted(long m,long r)
        {
            if(Phase!=GhettoPhase.Initializing||!Fresh(m,r))return false;
            revision=r;Phase=GhettoPhase.Aborted;return true;
        }
        public bool ObserveRunning(GhettoSample s)
        {
            if(Phase!=GhettoPhase.Running||!Valid(s,false)||!s.PlayerAlive)return false;
            Accept(s);return true;
        }
        public bool ConfirmPaused(GhettoSample s)
        {
            if(Phase!=GhettoPhase.Running||!Valid(s,false)||!s.PlayerAlive)return false;
            Accept(s);pausedKills=s.Eliminations;Phase=GhettoPhase.Paused;return true;
        }
        public bool ObservePaused(GhettoSample s)
        {
            if(Phase!=GhettoPhase.Paused||!Valid(s,true))return false;
            Accept(s);if(s.Eliminations.HasValue)pausedKills=s.Eliminations;return true;
        }
        public bool ConfirmResumed(GhettoSample s)
        {
            if(Phase!=GhettoPhase.Paused||!Valid(s,true))return false;
            Accept(s);pausedKills=null;Phase=GhettoPhase.Running;return true;
        }
        // Neither food depletion nor zero clock is an invented terminal rule.
        public bool ConfirmFinished(GhettoResult result)
        {
            if(result==null||(Phase!=GhettoPhase.Running&&Phase!=GhettoPhase.Paused)||
                !Valid(result.Final,Phase==GhettoPhase.Paused))return false;
            Accept(result.Final);Result=result;Phase=GhettoPhase.Finished;return true;
        }
        public bool ConfirmDisposition(long m,long finalRevision)
        {
            if(m!=match||Phase!=GhettoPhase.Finished||Result==null||
                finalRevision!=Result.Final.Revision||dispositionConfirmed)return false;
            dispositionConfirmed=true;return true;
        }
        public bool TryTakeResult(long m,out GhettoResult result)
        {
            result=null;
            if(m!=match||Phase!=GhettoPhase.Finished||!dispositionConfirmed||resultTaken)return false;
            resultTaken=true;result=Result;return true;
        }
    }

    public static class GhettoHudProjection
    {
        public static bool Matches(GhettoLifecycle lifecycle,HudSnapshot snapshot)
        {
            if(lifecycle==null||lifecycle.Current==null||snapshot==null||
                snapshot.Match!=lifecycle.Match||snapshot.Revision!=lifecycle.Revision||
                snapshot.Mode!=ModeCard.Ghetto||snapshot.Score!=lifecycle.Current.Score||
                snapshot.Clock!=lifecycle.Current.Clock||snapshot.Seconds!=lifecycle.Current.Seconds||
                snapshot.Eliminations!=lifecycle.Current.Eliminations)return false;
            // Food is not RemainingEnemies. No new HUD metric invented.
            switch(lifecycle.Phase)
            {
                case GhettoPhase.Running:return snapshot.Phase==HudPhase.Running;
                case GhettoPhase.Paused:return snapshot.Phase==HudPhase.Paused;
                case GhettoPhase.Finished:return snapshot.Phase==HudPhase.Finished&&snapshot.Rank==lifecycle.Result.Rank;
                default:return false;
            }
        }
    }
}
