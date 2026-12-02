using System;

namespace DragonArena.V5
{
    public static class BossHuntRules
    {
        public const int InitialBodyParts=100;
        public const int InitialOrdinaryFood=0;
        public static bool ValidSetup(int bodyParts,int ordinaryFood)=>
            bodyParts==InitialBodyParts&&ordinaryFood==InitialOrdinaryFood;
    }
    public enum BossPhase { Initializing, Running, Paused, Finished, Aborted }

    // Observe real player body count, not score or snake length converted
    // using an invented ratio. Ordinary food excludes elimination drops
    // only if the original source explicitly distinguishes those categories.
    public sealed class BossSample
    {
        public long Match {get;}
        public long Revision {get;}
        public long Score {get;}
        public int BodyParts {get;}
        public bool PlayerAlive {get;}
        public long OrdinaryFoodSpawned {get;}
        public long? Eliminations {get;}
        public long? EliminationGrowthParts {get;}
        public HudClock Clock {get;}
        public long Seconds {get;}
        public BossSample(long match,long revision,long score,int bodyParts,bool alive,
            long ordinaryFoodSpawned,HudClock clock,long seconds,
            long? eliminations=null,long? eliminationGrowthParts=null)
        {
            if(match<=0||revision<0||score<0||bodyParts<0||ordinaryFoodSpawned<0||
                eliminations<0||eliminationGrowthParts<0||seconds<0||
                !Enum.IsDefined(typeof(HudClock),clock)||(clock==HudClock.None&&seconds!=0))
                throw new ArgumentException("Invalid Boss Hunt observation.");
            Match=match;Revision=revision;Score=score;BodyParts=bodyParts;PlayerAlive=alive;
            OrdinaryFoodSpawned=ordinaryFoodSpawned;Clock=clock;Seconds=seconds;
            Eliminations=eliminations;EliminationGrowthParts=eliminationGrowthParts;
        }
    }

    public sealed class BossResult
    {
        public BossSample Final {get;}
        public int? Rank {get;}
        public BossResult(BossSample final,int? rank=null)
        {
            if(final==null||rank<=0)throw new ArgumentException("Invalid Boss Hunt result.");
            Final=final;Rank=rank;
        }
    }

    // Diagnostic observer, not an engine. Owner retains clock, growth,
    // elimination arbitration, termination, persistence and reward authority.
    // All calls serialized on main thread. Counter values are match-local.
    public sealed class BossHuntLifecycle
    {
        private long match,revision=-1;
        private long? lastKills,lastGrowth,pausedKills,pausedGrowth;
        private bool dispositionConfirmed,resultTaken;
        public long Match=>match;
        public long Revision=>revision;
        public BossPhase Phase {get;private set;}=BossPhase.Aborted;
        public BossSample Current {get;private set;}
        public BossResult Result {get;private set;}

        public bool Begin(long next)
        {
            if(next<=match||Phase==BossPhase.Initializing||Phase==BossPhase.Running||
                Phase==BossPhase.Paused||(Phase==BossPhase.Finished&&!dispositionConfirmed))
                return false;
            match=next;revision=-1;Current=null;Result=null;
            lastKills=null;lastGrowth=null;pausedKills=null;pausedGrowth=null;
            dispositionConfirmed=false;resultTaken=false;Phase=BossPhase.Initializing;
            return true;
        }
        private bool Fresh(long m,long r)=>m>0&&m==match&&r>=0&&r>revision;
        private bool Valid(BossSample s,bool frozen)
        {
            if(s==null||!Fresh(s.Match,s.Revision)||s.OrdinaryFoodSpawned!=0)return false;
            if(Current!=null&&(s.Clock!=Current.Clock||
                (s.Clock==HudClock.Countdown&&s.Seconds>Current.Seconds)||
                (s.Clock==HudClock.Elapsed&&s.Seconds<Current.Seconds)||
                (!Current.PlayerAlive&&s.PlayerAlive)))return false;
            if(s.Eliminations.HasValue&&lastKills.HasValue&&s.Eliminations<lastKills)return false;
            if(s.EliminationGrowthParts.HasValue&&lastGrowth.HasValue&&s.EliminationGrowthParts<lastGrowth)return false;
            if(frozen&&(s.Seconds!=Current.Seconds||s.Score!=Current.Score||
                s.BodyParts!=Current.BodyParts||s.PlayerAlive!=Current.PlayerAlive||
                (s.Eliminations.HasValue&&pausedKills.HasValue&&s.Eliminations!=pausedKills)||
                (s.EliminationGrowthParts.HasValue&&pausedGrowth.HasValue&&s.EliminationGrowthParts!=pausedGrowth)))
                return false;
            return true;
        }
        private void Accept(BossSample s)
        {
            Current=s;revision=s.Revision;
            if(s.Eliminations.HasValue)lastKills=s.Eliminations;
            if(s.EliminationGrowthParts.HasValue)lastGrowth=s.EliminationGrowthParts;
        }

        // Initial count is the actual completed player initialization before
        // simulation; do not infer other snakes' counts or timer duration.
        public bool ConfirmInitialized(BossSample s)
        {
            if(Phase!=BossPhase.Initializing||!Valid(s,false)||!s.PlayerAlive||
                !BossHuntRules.ValidSetup(s.BodyParts,(int)s.OrdinaryFoodSpawned)||
                (s.Eliminations.HasValue&&s.Eliminations!=0)||
                (s.EliminationGrowthParts.HasValue&&s.EliminationGrowthParts!=0))return false;
            Accept(s);Phase=BossPhase.Running;return true;
        }
        public bool ConfirmInitializationAborted(long m,long r)
        {
            if(Phase!=BossPhase.Initializing||!Fresh(m,r))return false;
            revision=r;Phase=BossPhase.Aborted;return true;
        }
        public bool ObserveRunning(BossSample s)
        {
            if(Phase!=BossPhase.Running||!Valid(s,false)||!s.PlayerAlive)return false;
            Accept(s);return true;
        }
        public bool ConfirmPaused(BossSample s)
        {
            if(Phase!=BossPhase.Running||!Valid(s,false)||!s.PlayerAlive)return false;
            Accept(s);pausedKills=s.Eliminations;pausedGrowth=s.EliminationGrowthParts;
            Phase=BossPhase.Paused;return true;
        }
        public bool ObservePaused(BossSample s)
        {
            if(Phase!=BossPhase.Paused||!Valid(s,true))return false;
            Accept(s);
            if(s.Eliminations.HasValue)pausedKills=s.Eliminations;
            if(s.EliminationGrowthParts.HasValue)pausedGrowth=s.EliminationGrowthParts;
            return true;
        }
        public bool ConfirmResumed(BossSample s)
        {
            if(Phase!=BossPhase.Paused||!Valid(s,true))return false;
            Accept(s);pausedKills=null;pausedGrowth=null;Phase=BossPhase.Running;return true;
        }
        // No auto-finish at zero and no assumed death/tie/exit policy.
        public bool ConfirmFinished(BossResult result)
        {
            if(result==null||(Phase!=BossPhase.Running&&Phase!=BossPhase.Paused)||
                !Valid(result.Final,Phase==BossPhase.Paused))return false;
            Accept(result.Final);Result=result;Phase=BossPhase.Finished;return true;
        }
        public bool ConfirmDisposition(long m,long finalRevision)
        {
            if(m!=match||Phase!=BossPhase.Finished||Result==null||
                finalRevision!=Result.Final.Revision||dispositionConfirmed)return false;
            dispositionConfirmed=true;return true;
        }
        public bool TryTakeResult(long m,out BossResult result)
        {
            result=null;
            if(m!=match||Phase!=BossPhase.Finished||!dispositionConfirmed||resultTaken)return false;
            resultTaken=true;result=Result;return true;
        }
    }

    public static class BossHudProjection
    {
        public static bool Matches(BossHuntLifecycle lifecycle,HudSnapshot snapshot)
        {
            if(lifecycle==null||lifecycle.Current==null||snapshot==null||
                snapshot.Match!=lifecycle.Match||snapshot.Revision!=lifecycle.Revision||
                snapshot.Mode!=ModeCard.BossHunt||snapshot.Score!=lifecycle.Current.Score||
                snapshot.Clock!=lifecycle.Current.Clock||snapshot.Seconds!=lifecycle.Current.Seconds||
                snapshot.Eliminations!=lifecycle.Current.Eliminations)return false;
            switch(lifecycle.Phase)
            {
                case BossPhase.Running:return snapshot.Phase==HudPhase.Running;
                case BossPhase.Paused:return snapshot.Phase==HudPhase.Paused;
                case BossPhase.Finished:return snapshot.Phase==HudPhase.Finished&&snapshot.Rank==lifecycle.Result.Rank;
                default:return false;
            }
        }
    }
}
