using System;

namespace DragonArena.V5
{
    public enum ResultRoute { Replay, Home }

    // Immutable projection of the actual terminal match. Context/epoch are
    // in-process owner scopes. DurableMatchId must come from the actual
    // persistent match owner; never synthesize it from these counters.
    public sealed class FinalMatch
    {
        public long Context {get;}
        public long Match {get;}
        public long FinalRevision {get;}
        public string DurableMatchId {get;}
        public ModeCard Mode {get;}
        public long Score {get;}
        public int? Rank {get;}
        public long? Eliminations {get;}
        public FinalMatch(long context,long match,long revision,string durableMatchId,
            ModeCard mode,long score,int? rank,long? eliminations)
        {
            if(context<=0||match<=0||revision<0||string.IsNullOrWhiteSpace(durableMatchId)||
                !ModeSelectionCatalog.Valid(mode)||score<0||rank<=0||eliminations<0||
                (mode==ModeCard.BattleRoyale&&rank>RoyaleRules.Participants))
                throw new ArgumentException("Invalid terminal match projection.");
            Context=context;Match=match;FinalRevision=revision;DurableMatchId=durableMatchId;
            Mode=mode;Score=score;Rank=rank;Eliminations=eliminations;
        }
        public bool SameFinal(FinalMatch other)=>other!=null&&Context==other.Context&&Match==other.Match&&
            FinalRevision==other.FinalRevision&&DurableMatchId==other.DurableMatchId&&Mode==other.Mode&&
            Score==other.Score&&Rank==other.Rank&&Eliminations==other.Eliminations;

        // Use the existing observer's frozen result, not a fresh live sample.
        // The actual owner supplies context and durable identity.
        public static FinalMatch From(long c,string id,QuickPlayResult r)
        {
            if(r==null)throw new ArgumentNullException(nameof(r));
            return new FinalMatch(c,r.Match,r.Revision,id,ModeCard.QuickPlay,r.Score,r.Rank,r.Eliminations);
        }
        public static FinalMatch From(long c,string id,InfinityResult r)
        {
            if(r==null)throw new ArgumentNullException(nameof(r));
            return new FinalMatch(c,r.Final.Match,r.Final.Revision,id,ModeCard.Infinity,r.Final.Score,r.Rank,r.Eliminations);
        }
        public static FinalMatch From(long c,string id,RoyaleResult r)
        {
            if(r==null)throw new ArgumentNullException(nameof(r));
            return new FinalMatch(c,r.Final.Match,r.Final.Revision,id,ModeCard.BattleRoyale,r.Final.Score,r.Rank,r.Final.PlayerEliminations);
        }
        public static FinalMatch From(long c,string id,BossResult r)
        {
            if(r==null)throw new ArgumentNullException(nameof(r));
            return new FinalMatch(c,r.Final.Match,r.Final.Revision,id,ModeCard.BossHunt,r.Final.Score,r.Rank,r.Final.Eliminations);
        }
        public static FinalMatch From(long c,string id,GhettoResult r)
        {
            if(r==null)throw new ArgumentNullException(nameof(r));
            return new FinalMatch(c,r.Final.Match,r.Final.Revision,id,ModeCard.Ghetto,r.Final.Score,r.Rank,r.Final.Eliminations);
        }
    }

    // Actual durable owner supplies committed deltas and post-commit profile,
    // NOT a newly calculated reward schedule or proof of atomic disk writes.
    // No-award disposition is explicit; do not infer it from a zero balance.
    public sealed class MatchSettlementReceipt
    {
        public string ReceiptId {get;}
        public FinalMatch Final {get;}
        public ProfileSnapshot Profile {get;}
        public long CoinsAfter {get;}
        public long CoinAward {get;}
        public long XpAward {get;}
        public bool NewBest {get;}
        public bool NoAward {get;}
        public MatchSettlementReceipt(string receipt,FinalMatch final,ProfileSnapshot profile,
            long coinsAfter,long coinAward,long xpAward,bool newBest,bool noAward)
        {
            if(string.IsNullOrWhiteSpace(receipt)||final==null||profile==null||
                profile.Context!=final.Context||coinsAfter<0||coinAward<0||xpAward<0||
                (noAward&&(coinAward!=0||xpAward!=0)))
                throw new ArgumentException("Invalid committed result evidence.");
            ReceiptId=receipt;Final=final;Profile=profile;CoinsAfter=coinsAfter;
            CoinAward=coinAward;XpAward=xpAward;NewBest=newBest;NoAward=noAward;
        }
    }
    public sealed class ResultRouteRequest
    {
        public long Token {get;}
        public long Context {get;}
        public long Match {get;}
        public string ReceiptId {get;}
        public ResultRoute Route {get;}
        internal ResultRouteRequest(long token,MatchSettlementReceipt receipt,ResultRoute route)
        {Token=token;Context=receipt.Final.Context;Match=receipt.Final.Match;ReceiptId=receipt.ReceiptId;Route=route;}
    }

    // Presentation only. Never request settlement on opening, animation,
    // route retry, rendering, ad dismissal or replay. Main thread owner.
    public sealed class MatchResultState
    {
        private long context,match,generation;
        private bool replayReady,homeReady,retired;
        public long Context=>context;
        public long Match=>match;
        public FinalMatch Frozen {get;private set;}
        public MatchSettlementReceipt Committed {get;private set;}
        public ResultRouteRequest Pending {get;private set;}
        public bool Visible=>Committed!=null&&!retired;
        public bool SwitchContext(long next)
        {
            if(next<=context)return false;
            context=next;match=0;Clear();return true;
        }
        private void Clear()
        {Frozen=null;Committed=null;Pending=null;replayReady=homeReady=retired=false;}
        public bool BeginMatch(long next)
        {
            if(context<=0||next<=match||(match>0&&!retired))return false;
            match=next;Clear();return true;
        }
        // Actual owner confirms safe retirement of a match with no result
        // presentation (e.g. failed initialization). No settlement decision here.
        public bool RetireUnpresented(long ownerContext,long ownerMatch)
        {
            if(context!=ownerContext||match<=0||match!=ownerMatch||retired||Frozen!=null||Committed!=null)return false;
            retired=true;return true;
        }
        public bool Freeze(FinalMatch final)
        {
            if(retired||Frozen!=null||final==null||final.Context!=context||final.Match!=match)return false;
            Frozen=final;return true;
        }
        public bool ConfirmCommitted(MatchSettlementReceipt receipt)
        {
            if(retired||Committed!=null||Frozen==null||receipt==null||
                !Frozen.SameFinal(receipt.Final))return false;
            Committed=receipt;return true;
        }
        public void SetAvailability(bool replay,bool home)
        {replayReady=replay;homeReady=home;}
        public bool CanReplay=>Visible&&Pending==null&&replayReady;
        public bool CanHome=>Visible&&Pending==null&&homeReady;
        public ResultRouteRequest BeginRoute(ResultRoute route)
        {
            if(generation==long.MaxValue||!(route==ResultRoute.Replay?CanReplay:route==ResultRoute.Home&&CanHome))return null;
            Pending=new ResultRouteRequest(++generation,Committed,route);return Pending;
        }
        private bool Matches(long token,long c,long m)=>Pending!=null&&token>0&&
            Pending.Token==token&&Pending.Context==c&&context==c&&Pending.Match==m&&match==m;
        public bool CompleteRoute(long token,long c,long m)
        {
            if(!Matches(token,c,m))return false;
            Pending=null;retired=true;return true;
        }
        public bool CompleteRejected(long token,long c,long m)
        {
            if(!Matches(token,c,m))return false;
            Pending=null;return true;
        }
    }
}
