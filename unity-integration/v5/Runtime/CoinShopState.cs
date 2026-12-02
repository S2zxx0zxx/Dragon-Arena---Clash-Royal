using System;
using System.Collections.Generic;

namespace DragonArena.V5
{
    // Explicit owner-approved product mapping, not observed reference prices.
    public sealed class BillingProduct
    {
        public LogicalPaidOffer Offer {get;}
        public string ProductId {get;}
        public string LocalizedPrice {get;}
        public bool Available {get;}
        public BillingProduct(LogicalPaidOffer offer,string productId,bool consumable,string localizedPrice,bool available)
        {
            if(!Enum.IsDefined(typeof(LogicalPaidOffer),offer)||string.IsNullOrWhiteSpace(productId)||
                consumable!=ObservedPaidCatalog.Consumable(offer)||
                (available&&string.IsNullOrWhiteSpace(localizedPrice)))throw new ArgumentException("Invalid billing metadata.");
            Offer=offer;ProductId=productId;LocalizedPrice=localizedPrice;Available=available;
        }
    }
    public sealed class BillingCatalog
    {
        private readonly Dictionary<LogicalPaidOffer,BillingProduct> items=new Dictionary<LogicalPaidOffer,BillingProduct>();
        public BillingCatalog(IEnumerable<BillingProduct> products)
        {
            if(products==null)throw new ArgumentNullException(nameof(products));
            var ids=new HashSet<string>(StringComparer.Ordinal);
            foreach(var p in products)
            {
                if(p==null||items.ContainsKey(p.Offer)||!ids.Add(p.ProductId))
                    throw new ArgumentException("Duplicate billing mapping.");
                items.Add(p.Offer,p);
            }
            if(items.Count!=ObservedPaidCatalog.Count)throw new ArgumentException("Eight approved product mappings required.");
        }
        public BillingProduct Get(LogicalPaidOffer offer)=>items[offer];
    }
    public enum CoinShopAction { Buy, Restore, FreeCoins, Back }
    public enum OfferState { Unavailable, Available, Owned, Pending }
    public sealed class CoinShopRequest
    {
        public long Token {get;}
        public long Context {get;}
        public CoinShopAction Action {get;}
        public LogicalPaidOffer? Offer {get;}
        public string ProductId {get;}
        internal CoinShopRequest(long token,long context,CoinShopAction action,LogicalPaidOffer? offer,string id)
        {Token=token;Context=context;Action=action;Offer=offer;ProductId=id;}
    }

    // View only; the actual provider owner keeps pending purchases alive
    // outside this view, including after navigation, restart and profile changes.
    public sealed class CoinShopState
    {
        private readonly BillingCatalog catalog;
        private readonly HashSet<LogicalPaidOffer> owned=new HashSet<LogicalPaidOffer>();
        private readonly HashSet<LogicalPaidOffer> pending=new HashSet<LogicalPaidOffer>();
        private long context,revision=-1,sequence;
        private bool ready,billing,reward,navigation,restore;
        public long Context=>context;
        public BoosterInventorySnapshot Inventory {get;private set;}
        public CoinShopRequest Active {get;private set;}
        public CoinShopState(BillingCatalog catalog){this.catalog=catalog??throw new ArgumentNullException(nameof(catalog));}
        public bool SwitchContext(long next)
        {
            if(next<=context)return false;
            context=next;revision=-1;ready=billing=reward=navigation=restore=false;
            Inventory=null;Active=null;owned.Clear();pending.Clear();return true;
        }
        public bool Refresh(BoosterInventorySnapshot snapshot,IEnumerable<LogicalPaidOffer> actualOwned,
            IEnumerable<LogicalPaidOffer> actualPending)
        {
            if(snapshot==null||snapshot.Context!=context||context<=0||snapshot.Revision<=revision||
                actualOwned==null||actualPending==null)return false;
            var o=new HashSet<LogicalPaidOffer>();var p=new HashSet<LogicalPaidOffer>();
            foreach(var x in actualOwned)
                if(!Enum.IsDefined(typeof(LogicalPaidOffer),x)||ObservedPaidCatalog.Consumable(x)||!o.Add(x))return false;
            foreach(var x in actualPending)
                if(!Enum.IsDefined(typeof(LogicalPaidOffer),x)||!p.Add(x))return false;
            owned.Clear();owned.UnionWith(o);pending.Clear();pending.UnionWith(p);
            Inventory=snapshot;revision=snapshot.Revision;ready=true;return true;
        }
        public void SetAvailability(bool verifiedBilling,bool verifiedReward,bool navigationReady,bool restoreReady)
        {billing=verifiedBilling;reward=verifiedReward;navigation=navigationReady;restore=restoreReady;}
        public OfferState Status(LogicalPaidOffer offer)
        {
            if(!Enum.IsDefined(typeof(LogicalPaidOffer),offer)||!ready)return OfferState.Unavailable;
            if(pending.Contains(offer)||(Active!=null&&Active.Offer==offer))return OfferState.Pending;
            if(owned.Contains(offer))return OfferState.Owned;
            return billing&&catalog.Get(offer).Available?OfferState.Available:OfferState.Unavailable;
        }
        public string Price(LogicalPaidOffer offer)=>catalog.Get(offer).Available?catalog.Get(offer).LocalizedPrice:null;
        public bool CanBuy(LogicalPaidOffer offer)=>Active==null&&Status(offer)==OfferState.Available;
        public bool CanRestore=>Active==null&&ready&&billing&&restore;
        public bool CanReward=>Active==null&&ready&&reward;
        public bool CanBack=>Active==null&&navigation;
        public CoinShopRequest Begin(CoinShopAction action,LogicalPaidOffer? offer=null)
        {
            if(sequence==long.MaxValue||!Enum.IsDefined(typeof(CoinShopAction),action)||
                ((action==CoinShopAction.Buy)!=offer.HasValue))return null;
            bool allowed=action==CoinShopAction.Buy?CanBuy(offer.Value):
                action==CoinShopAction.Restore?CanRestore:action==CoinShopAction.FreeCoins?CanReward:CanBack;
            if(!allowed)return null;
            Active=new CoinShopRequest(++sequence,context,action,offer,offer.HasValue?catalog.Get(offer.Value).ProductId:null);
            return Active;
        }
        // Navigation/purchase-request completion only. No local grant or owned
        // state change. For pending payments owner refreshes pending projection
        // before releasing the UI request; actual receipt handling is separate.
        public bool Complete(long token,long ownerContext)
        {
            if(Active==null||Active.Token!=token||context!=ownerContext||Active.Context!=ownerContext)return false;
            Active=null;return true;
        }
    }
    // Shared R2 horizontal store reference geometry; actual scene layout
    // remains the original owner's responsibility.
    public static class CoinShopLayout
    {
        public const int Cards=9;
        public static HomeBounds Back=>BoosterShopLayout.Back;
        public static HomeBounds Title=>BoosterShopLayout.Title;
        public static HomeBounds Coins=>BoosterShopLayout.Coins;
        public static HomeBounds Inventory=>BoosterShopLayout.Inventory;
        public static HomeBounds Card=>BoosterShopLayout.Card;
        public static HomeBounds Artwork=>BoosterShopLayout.Artwork;
        public static HomeBounds Info1=>BoosterShopLayout.Info1;
        public static HomeBounds Info2=>BoosterShopLayout.Info2;
        public static HomeBounds Action=>BoosterShopLayout.Action;
        public static HomeBounds Scrollbar=>BoosterShopLayout.Scrollbar;
    }
}
