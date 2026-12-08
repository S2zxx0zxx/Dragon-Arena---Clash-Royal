using System;
using System.Collections.Generic;

namespace DragonArena.V5
{
    public enum WheelPrize { ZoomOut, Magnet, ScoreDouble, Speed, Coins100, Coins250, Coins1000, NoPrize }
    public enum WheelAction { FreeSpin, ExtraSpin, Watch, Back }

    // Actual existing ordered slot mapping, not new weights or RNG.
    public sealed class WheelCatalog
    {
        public const int Slots=16, CooldownSeconds=3600;
        private readonly WheelPrize[] slots=new WheelPrize[Slots];
        public WheelCatalog(IEnumerable<WheelPrize> ordered)
        {
            if(ordered==null)throw new ArgumentNullException(nameof(ordered));
            var counts=new int[8];int i=0;
            foreach(var prize in ordered)
            {
                if(i>=Slots||!Enum.IsDefined(typeof(WheelPrize),prize))
                    throw new ArgumentException("Invalid slot mapping.");
                slots[i++]=prize;counts[(int)prize]++;
            }
            if(i!=Slots)throw new ArgumentException("Expected sixteen slots.");
            foreach(var n in counts)if(n!=2)throw new ArgumentException("Expected two slots per prize.");
        }
        public WheelPrize At(int slot)
        {
            if(slot<0||slot>=Slots)throw new ArgumentOutOfRangeException(nameof(slot));
            return slots[slot];
        }
        public static int Amount(WheelPrize prize)
        {
            switch(prize)
            {
                case WheelPrize.ZoomOut:case WheelPrize.Magnet:case WheelPrize.ScoreDouble:case WheelPrize.Speed:return 1;
                case WheelPrize.Coins100:return 100;
                case WheelPrize.Coins250:return 250;
                case WheelPrize.Coins1000:return 1000;
                case WheelPrize.NoPrize:return 0;
                default:throw new ArgumentOutOfRangeException(nameof(prize));
            }
        }
    }

    // Project actual durable cooldown/entitlements. Unknown time is null.
    // The existing owner resolves time anomalies; no DateTime or local clock
    // arithmetic, no claim of trusted offline time.
    public sealed class WheelSnapshot
    {
        public BoosterInventorySnapshot Inventory {get;}
        public long Context=>Inventory.Context;
        public long Revision=>Inventory.Revision;
        public long? RemainingSeconds {get;}
        public bool FreeEligible {get;}
        public long ExtraSpins {get;}
        public WheelSnapshot(BoosterInventorySnapshot inventory,long? remainingSeconds,bool freeEligible,long extraSpins)
        {
            if(inventory==null||remainingSeconds<0||extraSpins<0||
                (freeEligible&&remainingSeconds!=0))
                throw new ArgumentException("Invalid wheel projection.");
            Inventory=inventory;RemainingSeconds=remainingSeconds;FreeEligible=freeEligible;ExtraSpins=extraSpins;
        }
    }
    public sealed class WheelRequest
    {
        public long Token {get;}
        public long Context {get;}
        public long BaseRevision {get;}
        public WheelAction Action {get;}
        internal WheelRequest(long token,WheelSnapshot snapshot,WheelAction action)
        {Token=token;Context=snapshot.Context;BaseRevision=snapshot.Revision;Action=action;}
    }

    // A receipt projection from the verified durable owner. Does not itself
    // authenticate an SDK callback, RNG outcome, receipt uniqueness or save.
    public sealed class WheelCommit
    {
        public string ReceiptId {get;}
        public long Token {get;}
        public long Context {get;}
        public long BaseRevision {get;}
        public WheelAction Action {get;}
        public int? Slot {get;}
        public WheelPrize? Prize {get;}
        public int PrizeAmount {get;}
        public int ExtraGranted {get;}
        public int ExtraConsumed {get;}
        public int FreeCooldownStartedSeconds {get;}
        public bool EarnedVideo {get;}
        public WheelSnapshot Snapshot {get;}
        public WheelCommit(string receipt,long token,long context,long baseRevision,WheelAction action,
            int? slot,WheelPrize? prize,int prizeAmount,int extraGranted,int extraConsumed,
            int freeCooldownStartedSeconds,bool earnedVideo,WheelSnapshot snapshot)
        {
            if(string.IsNullOrWhiteSpace(receipt)||token<=0||context<=0||baseRevision<0||
                snapshot==null||snapshot.Context!=context||snapshot.Revision<=baseRevision||
                (action!=WheelAction.FreeSpin&&action!=WheelAction.ExtraSpin&&action!=WheelAction.Watch)||
                slot<0||slot>=WheelCatalog.Slots||(prize.HasValue&&!Enum.IsDefined(typeof(WheelPrize),prize.Value))||
                prizeAmount<0||extraGranted<0||extraConsumed<0||freeCooldownStartedSeconds<0)
                throw new ArgumentException("Invalid wheel commit.");
            ReceiptId=receipt;Token=token;Context=context;BaseRevision=baseRevision;Action=action;
            Slot=slot;Prize=prize;PrizeAmount=prizeAmount;ExtraGranted=extraGranted;
            ExtraConsumed=extraConsumed;FreeCooldownStartedSeconds=freeCooldownStartedSeconds;
            EarnedVideo=earnedVideo;Snapshot=snapshot;
        }
    }

    // Existing owner exclusively selects slot, writes reward/cooldown and
    // consumes entitlement. UI result acknowledgment never grants anything.
    public sealed class WheelViewState
    {
        private readonly WheelCatalog catalog;
        private long context,generation;
        private bool economy,video,navigation,animationTaken,animationFinished;
        public long Context=>context;
        public WheelSnapshot Current {get;private set;}
        public WheelRequest Pending {get;private set;}
        public WheelCommit Result {get;private set;}
        public bool ResultVisible=>Result!=null&&animationFinished;
        public WheelViewState(WheelCatalog catalog)
        {this.catalog=catalog??throw new ArgumentNullException(nameof(catalog));}
        public bool SwitchContext(long next)
        {
            if(next<=context)return false;
            context=next;Current=null;Pending=null;Result=null;
            economy=video=navigation=animationTaken=animationFinished=false;return true;
        }
        public void SetAvailability(bool verifiedEconomy,bool verifiedVideo,bool navigationReady)
        {economy=verifiedEconomy;video=verifiedVideo;navigation=navigationReady;}
        private bool Valid(WheelSnapshot s)=>s!=null&&context>0&&s.Context==context;
        public bool Refresh(WheelSnapshot s)
        {
            if(!Valid(s)||(Current!=null&&s.Revision<=Current.Revision))return false;
            Current=s;return true;
        }
        private bool Idle=>Current!=null&&Pending==null&&Result==null;
        public bool CanFreeSpin=>Idle&&economy&&Current.FreeEligible&&Current.RemainingSeconds==0;
        public bool CanExtraSpin=>Idle&&economy&&Current.ExtraSpins>0;
        public bool CanWatch=>Idle&&economy&&video&&Current.ExtraSpins<long.MaxValue;
        public bool CanBack=>Idle&&navigation;
        public WheelRequest Begin(WheelAction action)
        {
            bool allowed=action==WheelAction.FreeSpin?CanFreeSpin:
                action==WheelAction.ExtraSpin?CanExtraSpin:
                action==WheelAction.Watch?CanWatch:action==WheelAction.Back&&CanBack;
            if(!allowed||generation==long.MaxValue)return null;
            Pending=new WheelRequest(++generation,Current,action);return Pending;
        }
        private bool Matches(long token,long ownerContext)=>Pending!=null&&token>0&&
            Pending.Token==token&&context==ownerContext&&Pending.Context==ownerContext;
        public bool CompleteCommitted(WheelCommit c)
        {
            if(c==null||!Matches(c.Token,c.Context)||c.Action!=Pending.Action||
                c.BaseRevision!=Pending.BaseRevision||!Valid(c.Snapshot))return false;
            if(c.Action==WheelAction.Watch)
            {
                if(!c.EarnedVideo||c.ExtraGranted!=1||c.ExtraConsumed!=0||
                    c.Slot.HasValue||c.Prize.HasValue||c.PrizeAmount!=0||c.FreeCooldownStartedSeconds!=0)
                    return false;
            }
            else if(c.Action==WheelAction.FreeSpin||c.Action==WheelAction.ExtraSpin)
            {
                if(c.EarnedVideo||c.ExtraGranted!=0||!c.Slot.HasValue||!c.Prize.HasValue||
                    catalog.At(c.Slot.Value)!=c.Prize.Value||
                    WheelCatalog.Amount(c.Prize.Value)!=c.PrizeAmount)return false;
                if(c.Action==WheelAction.FreeSpin&&(c.ExtraConsumed!=0||
                    c.FreeCooldownStartedSeconds!=WheelCatalog.CooldownSeconds))return false;
                if(c.Action==WheelAction.ExtraSpin&&(c.ExtraConsumed!=1||
                    c.FreeCooldownStartedSeconds!=0))return false;
            }
            else return false;
            if(c.Snapshot.Revision>Current.Revision)Current=c.Snapshot;
            Pending=null;
            if(c.Action!=WheelAction.Watch)
            {Result=c;animationTaken=false;animationFinished=false;}
            return true;
        }
        public bool CompleteBack(long token,long ownerContext)
        {
            if(!Matches(token,ownerContext)||Pending.Action!=WheelAction.Back)return false;
            Pending=null;return true;
        }
        public bool CompleteRejected(long token,long ownerContext)
        {if(!Matches(token,ownerContext))return false;Pending=null;return true;}
        public bool TryTakeAnimation(long ownerContext,out WheelCommit result)
        {
            result=null;
            if(context!=ownerContext||Result==null||animationTaken||animationFinished)return false;
            animationTaken=true;result=Result;return true;
        }
        // Owner confirms actual animation completion OR explicit recovery to
        // the committed result. No animation callback grants a prize.
        public bool CompletePresentation(long token,long ownerContext)
        {
            if(context!=ownerContext||Result==null||Result.Token!=token||animationFinished)return false;
            animationFinished=true;return true;
        }
        public bool DismissResult(long token,long ownerContext)
        {
            if(context!=ownerContext||!ResultVisible||Result.Token!=token)return false;
            Result=null;animationTaken=animationFinished=false;return true;
        }
    }
}
