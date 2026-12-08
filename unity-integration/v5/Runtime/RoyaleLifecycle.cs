using System;
using System.Collections.Generic;

namespace DragonArena.V5
{
    public static class RoyaleRules
    {
        public const int InitialBots=80;
        public const int InitialFood=500;
        public const int Participants=InitialBots+1;
        public static bool ValidSetup(int bots,int food)=>bots==InitialBots&&food==InitialFood;
    }

    public enum RoyalePhase { Initializing, Running, Paused, Finished, Aborted }
    public enum RoyaleEnd { Victory, PlayerEliminated, OwnerExit }

    // Owner-supplied unique match-local bot identities; not Unity object IDs
    // invented by this observer. Use stable identities through pooling.
    public sealed class RoyaleSample
    {
        private readonly HashSet<long> live;
        public long Match {get;}
        public long Revision {get;}
        public long Score {get;}
        public bool PlayerAlive {get;}
        public long? PlayerEliminations {get;}
        public int RemainingEnemies=>live.Count;
        public int EliminatedEnemies=>RoyaleRules.InitialBots-live.Count;

        public RoyaleSample(long match,long revision,long score,bool playerAlive,
            IEnumerable<long> liveBots,long? playerEliminations=null)
        {
            if(match<=0||revision<0||score<0||liveBots==null||playerEliminations<0)
                throw new ArgumentException("Invalid Royale observation.");
            live=new HashSet<long>();
            foreach(long id in liveBots)
                if(id<=0||!live.Add(id)||live.Count>RoyaleRules.InitialBots)
                    throw new ArgumentException("Invalid live roster.");
            if(playerEliminations>RoyaleRules.InitialBots-live.Count)
                throw new ArgumentException("Player eliminations exceed eliminated enemies.");
            Match=match;Revision=revision;Score=score;PlayerAlive=playerAlive;
            PlayerEliminations=playerEliminations;
        }
        internal bool IsSubsetOf(RoyaleSample prior)=>live.IsSubsetOf(prior.live);
        internal bool SameRoster(RoyaleSample prior)=>live.SetEquals(prior.live);
        public bool IsLive(long id)=>live.Contains(id);
    }

    public sealed class RoyaleResult
    {
        public RoyaleSample Final {get;}
        public RoyaleEnd Reason {get;}
        public int? Rank {get;}
        public RoyaleResult(RoyaleSample final,RoyaleEnd reason,int? rank)
        {
            if(final==null||!Enum.IsDefined(typeof(RoyaleEnd),reason)||rank<=0||
                rank>RoyaleRules.Participants)
                throw new ArgumentException("Invalid Royale result.");
            if(reason==RoyaleEnd.Victory&&(!final.PlayerAlive||final.RemainingEnemies!=0||rank!=1))
                throw new ArgumentException("Victory requires sole survivor and rank one.");
            if(reason==RoyaleEnd.PlayerEliminated&&(final.PlayerAlive||!rank.HasValue||rank==1))
                throw new ArgumentException("Elimination requires actual death and nonwinning owner rank.");
            // Early exit is an opaque existing owner policy; do not synthesize a
            // rank from final roster or award a win on departure.
            if(reason==RoyaleEnd.OwnerExit&&rank==1)
                throw new ArgumentException("Exit cannot declare a win.");
            Final=final;Reason=reason;Rank=rank;
        }
    }

    // Bounded observer: no spawning, collision arbitration, rank calculation,
    // game clock, economy write, or scene transitions. Main thread only.
    public sealed class RoyaleLifecycle
    {
        private long match,revision=-1;
        private long? lastPlayerEliminations,pausedPlayerEliminations;
        private bool dispositionConfirmed,resultTaken;
        public long Match=>match;
        public long Revision=>revision;
        public RoyalePhase Phase {get;private set;}=RoyalePhase.Aborted;
        public RoyaleSample Current {get;private set;}
        public RoyaleResult Result {get;private set;}

        public bool Begin(long next)
        {
            if(next<=match||Phase==RoyalePhase.Initializing||
                Phase==RoyalePhase.Running||Phase==RoyalePhase.Paused||
                (Phase==RoyalePhase.Finished&&!dispositionConfirmed))return false;
            match=next;revision=-1;Current=null;Result=null;
            lastPlayerEliminations=null;pausedPlayerEliminations=null;
            dispositionConfirmed=false;resultTaken=false;Phase=RoyalePhase.Initializing;
            return true;
        }
        private bool Fresh(long m,long r)=>m>0&&m==match&&r>=0&&r>revision;
        private bool Valid(RoyaleSample sample,bool frozen)
        {
            if(sample==null||!Fresh(sample.Match,sample.Revision))return false;
            if(Current!=null&&(!sample.IsSubsetOf(Current)||
                (!Current.PlayerAlive&&sample.PlayerAlive)))return false;
            if(sample.PlayerEliminations.HasValue&&lastPlayerEliminations.HasValue&&
                sample.PlayerEliminations.Value<lastPlayerEliminations.Value)return false;
            if(frozen&&(!sample.SameRoster(Current)||sample.Score!=Current.Score||
                sample.PlayerAlive!=Current.PlayerAlive||
                (sample.PlayerEliminations.HasValue&&pausedPlayerEliminations.HasValue&&
                 sample.PlayerEliminations!=pausedPlayerEliminations)))return false;
            return true;
        }
        private void Accept(RoyaleSample sample)
        {
            Current=sample;revision=sample.Revision;
            if(sample.PlayerEliminations.HasValue)lastPlayerEliminations=sample.PlayerEliminations;
        }
        public bool ConfirmInitialized(RoyaleSample sample,int initialFood)
        {
            if(Phase!=RoyalePhase.Initializing||!Valid(sample,false)||
                !RoyaleRules.ValidSetup(sample.RemainingEnemies,initialFood)||
                !sample.PlayerAlive||(sample.PlayerEliminations.HasValue&&sample.PlayerEliminations!=0))
                return false;
            Accept(sample);Phase=RoyalePhase.Running;return true;
        }
        public bool ConfirmInitializationAborted(long m,long r)
        {
            if(Phase!=RoyalePhase.Initializing||!Fresh(m,r))return false;
            revision=r;Phase=RoyalePhase.Aborted;return true;
        }
        public bool ObserveRunning(RoyaleSample sample)
        {
            if(Phase!=RoyalePhase.Running||!Valid(sample,false)||!sample.PlayerAlive)return false;
            Accept(sample);return true;
        }
        public bool ConfirmPaused(RoyaleSample sample)
        {
            if(Phase!=RoyalePhase.Running||!Valid(sample,false)||!sample.PlayerAlive)return false;
            Accept(sample);pausedPlayerEliminations=sample.PlayerEliminations;
            Phase=RoyalePhase.Paused;return true;
        }
        public bool ObservePaused(RoyaleSample sample)
        {
            if(Phase!=RoyalePhase.Paused||!Valid(sample,true))return false;
            Accept(sample);
            if(sample.PlayerEliminations.HasValue)pausedPlayerEliminations=sample.PlayerEliminations;
            return true;
        }
        public bool ConfirmResumed(RoyaleSample sample)
        {
            if(Phase!=RoyalePhase.Paused||!Valid(sample,true))return false;
            Accept(sample);pausedPlayerEliminations=null;Phase=RoyalePhase.Running;return true;
        }
        public bool ConfirmFinished(RoyaleResult result)
        {
            if(result==null||(Phase!=RoyalePhase.Running&&Phase!=RoyalePhase.Paused)||
                !Valid(result.Final,Phase==RoyalePhase.Paused))return false;
            Accept(result.Final);Result=result;Phase=RoyalePhase.Finished;return true;
        }
        public bool ConfirmDisposition(long m,long finalRevision)
        {
            if(m!=match||Phase!=RoyalePhase.Finished||Result==null||
                finalRevision!=Result.Final.Revision||dispositionConfirmed)return false;
            dispositionConfirmed=true;return true;
        }
        public bool TryTakeResult(long m,out RoyaleResult result)
        {
            result=null;
            if(m!=match||Phase!=RoyalePhase.Finished||!dispositionConfirmed||resultTaken)return false;
            resultTaken=true;result=Result;return true;
        }
    }

    public static class RoyaleHudProjection
    {
        public static bool Matches(RoyaleLifecycle lifecycle,HudSnapshot snapshot)
        {
            if(lifecycle==null||lifecycle.Current==null||snapshot==null||
                snapshot.Match!=lifecycle.Match||snapshot.Revision!=lifecycle.Revision||
                snapshot.Mode!=ModeCard.BattleRoyale||snapshot.Score!=lifecycle.Current.Score||
                snapshot.RemainingEnemies!=lifecycle.Current.RemainingEnemies||
                snapshot.Eliminations!=lifecycle.Current.PlayerEliminations)return false;
            switch(lifecycle.Phase)
            {
                case RoyalePhase.Running:return snapshot.Phase==HudPhase.Running;
                case RoyalePhase.Paused:return snapshot.Phase==HudPhase.Paused;
                case RoyalePhase.Finished:return snapshot.Phase==HudPhase.Finished&&
                    snapshot.Rank==lifecycle.Result.Rank;
                default:return false;
            }
        }
    }
}
