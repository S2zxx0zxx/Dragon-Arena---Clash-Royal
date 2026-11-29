using System;
using System.Collections.Generic;

namespace DragonArena.V5
{
    public enum HudPhase { Loading, Running, Paused, Finished }
    public enum HudClock { None, Countdown, Elapsed }
    public enum HudBooster { ZoomOut, Magnet, ScoreDouble, Speed }
    public enum HudAction { Pause, Resume, Home, ActivateBooster }

    public sealed class HudRankRow
    {
        public int Rank { get; }
        public string Name { get; }
        public long Score { get; }
        public HudRankRow(int rank,string name,long score)
        {
            if(rank<=0 || name==null || score<0)throw new ArgumentException("Invalid leaderboard row.");
            Rank=rank; Name=name; Score=score;
        }
    }

    public sealed class HudBoosterState
    {
        public HudBooster Kind { get; }
        public long Count { get; }
        public bool CanActivate { get; }
        public float ActiveFraction { get; }
        public HudBoosterState(HudBooster kind,long count,bool canActivate,float activeFraction)
        {
            if(!Enum.IsDefined(typeof(HudBooster),kind) || count<0 ||
                float.IsNaN(activeFraction)||float.IsInfinity(activeFraction)||
                activeFraction<0||activeFraction>1||(canActivate&&count==0))
                throw new ArgumentException("Invalid booster projection.");
            Kind=kind; Count=count; CanActivate=canActivate; ActiveFraction=activeFraction;
        }
    }

    // Actual GameController/leaderboard/booster projections; no simulation clock.
    public sealed class HudSnapshot
    {
        private readonly HudBoosterState[] boosters=new HudBoosterState[4];
        private readonly HudRankRow[] rows;
        public long Match { get; }
        public long Revision { get; }
        public ModeCard Mode { get; }
        public HudPhase Phase { get; }
        public long Score { get; }
        public HudClock Clock { get; }
        public long Seconds { get; }
        public int? RemainingEnemies { get; }
        public int? Rank { get; }
        public long? Eliminations { get; }
        public bool MovementAllowed { get; }
        public bool BoostAllowed { get; }
        public int RowCount => rows.Length;

        public HudSnapshot(long match,long revision,ModeCard mode,HudPhase phase,long score,
            HudClock clock,long seconds,int? remainingEnemies,int? rank,long? eliminations,
            bool movementAllowed,bool boostAllowed,IEnumerable<HudRankRow> leaderboard,
            IEnumerable<HudBoosterState> inventory)
        {
            if(match<=0||revision<0||!ModeSelectionCatalog.Valid(mode)||
                !Enum.IsDefined(typeof(HudPhase),phase)||!Enum.IsDefined(typeof(HudClock),clock)||
                score<0||seconds<0||remainingEnemies<0||rank<=0||eliminations<0||
                (clock==HudClock.None&&seconds!=0)||(phase!=HudPhase.Running&&(movementAllowed||boostAllowed))||
                (boostAllowed&&!movementAllowed)||leaderboard==null||inventory==null)
                throw new ArgumentException("Invalid HUD projection.");
            var list=new List<HudRankRow>();
            int previous=0;
            foreach(var row in leaderboard)
            {
                if(row==null||row.Rank<=previous||list.Count>=10)
                    throw new ArgumentException("Expected ordered, bounded leaderboard rows.");
                previous=row.Rank; list.Add(row);
            }
            foreach(var item in inventory)
            {
                if(item==null||boosters[(int)item.Kind]!=null)
                    throw new ArgumentException("Duplicate or missing booster.");
                boosters[(int)item.Kind]=item;
            }
            foreach(var item in boosters)if(item==null)throw new ArgumentException("Four booster projections required.");
            rows=list.ToArray();
            Match=match;Revision=revision;Mode=mode;Phase=phase;Score=score;
            Clock=clock;Seconds=seconds;RemainingEnemies=remainingEnemies;Rank=rank;Eliminations=eliminations;
            MovementAllowed=movementAllowed;BoostAllowed=boostAllowed;
        }
        public HudRankRow Row(int index)=>rows[index];
        public HudBoosterState Booster(HudBooster kind)
        {
            if(!Enum.IsDefined(typeof(HudBooster),kind))throw new ArgumentOutOfRangeException(nameof(kind));
            return boosters[(int)kind];
        }
        public static string FormatClock(long seconds)
        {
            if(seconds<0)throw new ArgumentOutOfRangeException(nameof(seconds));
            return seconds/60+":"+(seconds%60).ToString("D2");
        }
    }

    public sealed class HudRequest
    {
        public long Token { get; }
        public long Match { get; }
        public long BaseRevision { get; }
        public HudAction Action { get; }
        public HudBooster? Booster { get; }
        internal HudRequest(long token,HudSnapshot s,HudAction action,HudBooster? booster)
        {Token=token;Match=s.Match;BaseRevision=s.Revision;Action=action;Booster=booster;}
    }

    // Tokens are ephemeral UI guards, not durable reward/debit authorization.
    public sealed class HudViewState
    {
        private long match,generation;
        private bool authorityReady,retired;
        public HudSnapshot Current { get; private set; }
        public HudRequest Pending { get; private set; }
        public long Match=>match;
        public bool SwitchMatch(long next)
        {
            if(next<=match)return false;
            match=next; Current=null;Pending=null;authorityReady=false;retired=false;return true;
        }
        public void SetAuthorityReady(bool ready){authorityReady=ready;}
        public bool Refresh(HudSnapshot snapshot)
        {
            if(retired||snapshot==null||match<=0||snapshot.Match!=match||
                (Current!=null&&(snapshot.Revision<=Current.Revision||snapshot.Mode!=Current.Mode||
                (Current.Phase==HudPhase.Finished&&snapshot.Phase!=HudPhase.Finished))))return false;
            Current=snapshot;return true;
        }
        public bool AllowsMovement=>authorityReady&&(Pending==null||Pending.Action==HudAction.ActivateBooster)&&Current!=null&&
            Current.Phase==HudPhase.Running&&Current.MovementAllowed;
        public bool AllowsBoost=>AllowsMovement&&Current.BoostAllowed;
        public bool CanRequest(HudAction action,HudBooster? kind=null)
        {
            if(!authorityReady||Current==null||Pending!=null)return false;
            switch(action)
            {
                case HudAction.Pause:return !kind.HasValue&&Current.Phase==HudPhase.Running;
                case HudAction.Resume:return !kind.HasValue&&Current.Phase==HudPhase.Paused;
                case HudAction.Home:return !kind.HasValue&&Current.Phase==HudPhase.Paused;
                case HudAction.ActivateBooster:return Current.Phase==HudPhase.Running&&kind.HasValue&&
                    Enum.IsDefined(typeof(HudBooster),kind.Value)&&Current.Booster(kind.Value).CanActivate;
                default:return false;
            }
        }
        public HudRequest Begin(HudAction action,HudBooster? kind=null)
        {
            if(!CanRequest(action,kind)||generation==long.MaxValue)return null;
            Pending=new HudRequest(++generation,Current,action,kind);return Pending;
        }
        private bool Matches(long token,long ownerMatch)=>Pending!=null&&token>0&&
            Pending.Token==token&&ownerMatch==match&&Pending.Match==ownerMatch;
        // Owner acknowledges only after real pause/resume or booster activation.
        // A newer observed state must not be rolled back by a late callback.
        public bool CompleteApplied(long token,long ownerMatch,HudSnapshot snapshot)
        {
            if(!Matches(token,ownerMatch)||Pending.Action==HudAction.Home||snapshot==null||
                snapshot.Match!=match||snapshot.Mode!=Current.Mode||
                snapshot.Revision<=Pending.BaseRevision)return false;
            if(Pending.Action==HudAction.Pause&&snapshot.Phase!=HudPhase.Paused)return false;
            if(Pending.Action==HudAction.Resume&&snapshot.Phase!=HudPhase.Running)return false;
            if(Pending.Action==HudAction.ActivateBooster&&snapshot.Phase!=HudPhase.Running)return false;
            if(snapshot.Revision>Current.Revision&&!Refresh(snapshot))return false;
            Pending=null;return true;
        }
        // Owner confirms actual safe exit/settlement. View never settles rewards.
        public bool CompleteHome(long token,long ownerMatch)
        {
            if(!Matches(token,ownerMatch)||Pending.Action!=HudAction.Home)return false;
            Pending=null;Current=null;authorityReady=false;retired=true;return true;
        }
        public bool CompleteRejected(long token,long ownerMatch)
        {
            if(!Matches(token,ownerMatch))return false;
            Pending=null;return true;
        }
    }

    // Independent pointer ownership. No steering calculation or movement writes.
    public sealed class HudPointerGate
    {
        private int? steering,boost;
        public bool HasSteering=>steering.HasValue;
        public bool HasBoost=>boost.HasValue;
        public bool BeginSteering(int id)=>Acquire(ref steering,boost,id);
        public bool BeginBoost(int id)=>Acquire(ref boost,steering,id);
        private static bool Acquire(ref int? slot,int? other,int id)
        {
            if(slot.HasValue||other==id)return false;
            slot=id;return true;
        }
        public bool OwnsSteering(int id)=>steering==id;
        public bool OwnsBoost(int id)=>boost==id;
        public bool EndSteering(int id)=>Release(ref steering,id);
        public bool EndBoost(int id)=>Release(ref boost,id);
        private static bool Release(ref int? slot,int id)
        {
            if(slot!=id)return false;
            slot=null;return true;
        }
        public void Clear(){steering=null;boost=null;}
    }
}
