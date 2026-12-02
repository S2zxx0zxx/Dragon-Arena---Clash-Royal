using System;

namespace DragonArena.V5
{
    public enum BoosterOffer { Coin, Video }
    public enum BoosterShopAction { Buy, Watch, Shop, Back }

    // Presentation kinds are not the original saved inventory IDs.
    public static class BoosterShopCatalog
    {
        public const int KindCount=4, CardCount=8, GrantQuantity=1;
        public static bool Valid(HudBooster k)=>Enum.IsDefined(typeof(HudBooster),k);
        public static long? Price(HudBooster k)
        {
            switch(k)
            {
                case HudBooster.ZoomOut:return 500;
                case HudBooster.Magnet:return 750;
                case HudBooster.ScoreDouble:return 1000;
                case HudBooster.Speed:return null; // R2 unknown; fail closed.
                default:throw new ArgumentOutOfRangeException(nameof(k));
            }
        }
        public static string Title(HudBooster k)
        {
            switch(k)
            {
                case HudBooster.ZoomOut:return "Zoom Out";
                case HudBooster.Magnet:return "Magnet";
                case HudBooster.ScoreDouble:return "Score x2";
                case HudBooster.Speed:return "Extra Speed";
                default:throw new ArgumentOutOfRangeException(nameof(k));
            }
        }
        public static HudBooster KindAt(int index)
        {
            if(index<0||index>=CardCount)throw new ArgumentOutOfRangeException(nameof(index));
            return (HudBooster)(index/2);
        }
        public static BoosterOffer OfferAt(int index)
        {
            if(index<0||index>=CardCount)throw new ArgumentOutOfRangeException(nameof(index));
            return index%2==0?BoosterOffer.Coin:BoosterOffer.Video;
        }
    }

    public sealed class BoosterInventorySnapshot
    {
        private readonly long[] counts;
        public long Context {get;}
        public long Revision {get;}
        public long Coins {get;}
        public BoosterInventorySnapshot(long context,long revision,long coins,long zoom,long magnet,long score,long speed)
        {
            if(context<=0||revision<0||coins<0||zoom<0||magnet<0||score<0||speed<0)
                throw new ArgumentException("Invalid inventory projection.");
            Context=context;Revision=revision;Coins=coins;counts=new[]{zoom,magnet,score,speed};
        }
        public long Count(HudBooster k)
        {
            if(!BoosterShopCatalog.Valid(k))throw new ArgumentOutOfRangeException(nameof(k));
            return counts[(int)k];
        }
    }

    public sealed class BoosterShopRequest
    {
        public long Token {get;}
        public long Context {get;}
        public long BaseRevision {get;}
        public BoosterShopAction Action {get;}
        public HudBooster? Kind {get;}
        public long? Quote {get;}
        internal BoosterShopRequest(long token,BoosterInventorySnapshot s,BoosterShopAction action,HudBooster? kind,long? quote)
        {Token=token;Context=s.Context;BaseRevision=s.Revision;Action=action;Kind=kind;Quote=quote;}
    }

    // Evidence from the existing verified transaction owner, not an SDK event
    // or authorization. Actual durable receipt dedupe belongs to V5-26/28.
    public sealed class BoosterCommit
    {
        public string ReceiptId {get;}
        public long Context {get;}
        public long Token {get;}
        public long BaseRevision {get;}
        public BoosterShopAction Action {get;}
        public HudBooster Kind {get;}
        public long CoinDebit {get;}
        public int Granted {get;}
        public bool EarnedVideo {get;}
        public BoosterInventorySnapshot Snapshot {get;}
        public BoosterCommit(string receiptId,long context,long token,long baseRevision,
            BoosterShopAction action,HudBooster kind,long debit,int granted,bool earned,BoosterInventorySnapshot snapshot)
        {
            if(string.IsNullOrWhiteSpace(receiptId)||context<=0||token<=0||baseRevision<0||
                !BoosterShopCatalog.Valid(kind)||debit<0||granted<=0||snapshot==null||
                snapshot.Context!=context||snapshot.Revision<=baseRevision||
                (action!=BoosterShopAction.Buy&&action!=BoosterShopAction.Watch))
                throw new ArgumentException("Invalid owner commit evidence.");
            ReceiptId=receiptId;Context=context;Token=token;BaseRevision=baseRevision;Action=action;
            Kind=kind;CoinDebit=debit;Granted=granted;EarnedVideo=earned;Snapshot=snapshot;
        }
    }

    // No wallet writes, SDK calls, local grant, ad impression reward or effect
    // execution. Owner must reconcile accepted operations before cancellation.
    public sealed class BoosterShopState
    {
        private long context,generation;
        private bool navigation,economy,video,shop;
        public long Context=>context;
        public BoosterInventorySnapshot Current {get;private set;}
        public BoosterShopRequest Pending {get;private set;}
        public bool SwitchContext(long next)
        {
            if(next<=context)return false;
            context=next;Current=null;Pending=null;navigation=economy=video=shop=false;return true;
        }
        public void SetAvailability(bool navigationReady,bool verifiedEconomy,bool verifiedRewardedVideo,bool shopReady)
        {navigation=navigationReady;economy=verifiedEconomy;video=verifiedRewardedVideo;shop=shopReady;}
        private bool Valid(BoosterInventorySnapshot s)=>s!=null&&context>0&&s.Context==context;
        public bool Refresh(BoosterInventorySnapshot s)
        {
            if(!Valid(s)||(Current!=null&&s.Revision<=Current.Revision))return false;
            Current=s;return true;
        }
        private bool Idle=>Current!=null&&Pending==null;
        public bool CanBuy(HudBooster k)
        {
            if(!Idle||!economy||!BoosterShopCatalog.Valid(k)||Current.Count(k)==long.MaxValue)return false;
            var price=BoosterShopCatalog.Price(k);
            return price.HasValue&&(Current.Coins>=price.Value||shop);
        }
        public bool CanWatch(HudBooster k)=>Idle&&economy&&video&&BoosterShopCatalog.Valid(k)&&
            Current.Count(k)<long.MaxValue;
        public bool CanShop=>Idle&&shop;
        public bool CanBack=>Idle&&navigation;
        private BoosterShopRequest Begin(BoosterShopAction action,HudBooster? k,long? price)
        {
            if(generation==long.MaxValue)return null;
            Pending=new BoosterShopRequest(++generation,Current,action,k,price);return Pending;
        }
        public BoosterShopRequest BeginBuy(HudBooster k)
        {
            if(!CanBuy(k))return null;
            long p=BoosterShopCatalog.Price(k).Value;
            return Begin(Current.Coins>=p?BoosterShopAction.Buy:BoosterShopAction.Shop,k,p);
        }
        public BoosterShopRequest BeginWatch(HudBooster k)=>CanWatch(k)?Begin(BoosterShopAction.Watch,k,null):null;
        public BoosterShopRequest BeginShop()=>CanShop?Begin(BoosterShopAction.Shop,null,null):null;
        public BoosterShopRequest BeginBack()=>CanBack?Begin(BoosterShopAction.Back,null,null):null;
        private bool Matches(long token,long ownerContext)=>Pending!=null&&token>0&&
            Pending.Token==token&&context==ownerContext&&Pending.Context==ownerContext;
        public bool CompleteCommitted(BoosterCommit c)
        {
            if(c==null||!Matches(c.Token,c.Context)||c.BaseRevision!=Pending.BaseRevision||
                c.Action!=Pending.Action||c.Kind!=Pending.Kind||c.Granted!=BoosterShopCatalog.GrantQuantity||
                !Valid(c.Snapshot))return false;
            if(c.Action==BoosterShopAction.Buy)
            {
                if(c.EarnedVideo||c.CoinDebit!=Pending.Quote)return false;
            }
            else if(c.Action==BoosterShopAction.Watch)
            {
                if(!c.EarnedVideo||c.CoinDebit!=0)return false;
            }
            else return false;
            // Receipt scope/delta evidence supplied by actual durable owner.
            // Later legitimate spending may change counts; never infer receipt
            // from balance delta or roll back a more recent projection.
            if(c.Snapshot.Revision>Current.Revision)Current=c.Snapshot;
            Pending=null;return true;
        }
        public bool CompleteRoute(long token,long ownerContext)
        {
            if(!Matches(token,ownerContext)||(Pending.Action!=BoosterShopAction.Shop&&Pending.Action!=BoosterShopAction.Back))return false;
            Pending=null;return true;
        }
        public bool CompleteRejected(long token,long ownerContext)
        {if(!Matches(token,ownerContext))return false;Pending=null;return true;}
    }

    public static class BoosterShopLayout
    {
        public const int CardWidth=216,CardHeight=353,CardPitch=228;
        private static HomeBounds P(float x0,float y0,float x1,float y1)=>
            new HomeBounds(x0/1536f,1f-y1/597f,x1/1536f,1f-y0/597f);
        public static HomeBounds Back=>P(11,14,171,70);
        public static HomeBounds Title=>P(626,20,908,84);
        public static HomeBounds Coins=>P(1315,26,1500,77);
        public static HomeBounds Inventory=>P(610,112,930,179);
        public static HomeBounds Card=>P(22,210,238,563);
        public static HomeBounds Artwork=>P(37,226,222,428);
        public static HomeBounds Info1=>P(39,435,221,467);
        public static HomeBounds Info2=>P(39,474,221,506);
        public static HomeBounds Action=>P(30,514,229,558);
        public static HomeBounds Scrollbar=>P(0,580,1536,585);
    }
}
