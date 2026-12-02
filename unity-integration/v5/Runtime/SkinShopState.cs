using System;
using System.Collections.Generic;

namespace DragonArena.V5
{
    public enum SkinCardStatus { Unknown, Equipped, Owned, Locked }
    public enum SkinAction { Equip, Buy, Shop, Back }

    // Opaque existing catalog identities; unknown price is not a free grant.
    public sealed class SkinDefinition
    {
        public string Id {get;}
        public string Head {get;}
        public string Body {get;}
        public long? Price {get;}
        public SkinDefinition(string id,string head,string body,long? price)
        {
            if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(head)||
                string.IsNullOrWhiteSpace(body)||price<0)
                throw new ArgumentException("Invalid skin definition.");
            Id=id;Head=head;Body=body;Price=price;
        }
    }
    public sealed class SkinCatalog
    {
        public const int Count=13;
        private readonly Dictionary<string,SkinDefinition> entries=
            new Dictionary<string,SkinDefinition>(StringComparer.Ordinal);
        private readonly List<SkinDefinition> order=new List<SkinDefinition>();
        public SkinCatalog(IEnumerable<SkinDefinition> skins)
        {
            if(skins==null)throw new ArgumentNullException(nameof(skins));
            var heads=new HashSet<string>(StringComparer.Ordinal);
            var bodies=new HashSet<string>(StringComparer.Ordinal);
            foreach(var skin in skins)
            {
                if(skin==null||entries.Count>=Count||entries.ContainsKey(skin.Id)||
                    !heads.Add(skin.Head)||!bodies.Add(skin.Body))
                    throw new ArgumentException("Duplicate or invalid skin pair.");
                entries.Add(skin.Id,skin);order.Add(skin);
            }
            if(entries.Count!=Count)throw new ArgumentException("Expected 13 original skins.");
        }
        public SkinDefinition At(int index)=>order[index];
        public bool TryGet(string id,out SkinDefinition entry)
        {entry=null;return id!=null&&entries.TryGetValue(id,out entry);}
    }
    public sealed class SkinSnapshot
    {
        private readonly HashSet<string> owned=new HashSet<string>(StringComparer.Ordinal);
        public long Context {get;}
        public long Revision {get;}
        public long Coins {get;}
        public string EquippedId {get;}
        public SkinSnapshot(SkinCatalog catalog,long context,long revision,long coins,
            string equipped,IEnumerable<string> ownership)
        {
            if(catalog==null||context<=0||revision<0||coins<0||ownership==null)
                throw new ArgumentException("Invalid skin snapshot.");
            foreach(var id in ownership)
                if(!catalog.TryGet(id,out _)||!owned.Add(id))
                    throw new ArgumentException("Unknown or duplicate ownership.");
            if(!owned.Contains(equipped))throw new ArgumentException("Equipped skin must be owned.");
            Context=context;Revision=revision;Coins=coins;EquippedId=equipped;
        }
        public bool Owns(string id)=>id!=null&&owned.Contains(id);
        internal bool ValidFor(SkinCatalog catalog)
        {
            foreach(var id in owned)if(!catalog.TryGet(id,out _))return false;
            return owned.Contains(EquippedId);
        }
    }
    public sealed class SkinRequest
    {
        public long Token {get;}
        public long Context {get;}
        public long BaseRevision {get;}
        public SkinAction Action {get;}
        public string Id {get;}
        public long? QuotedPrice {get;}
        internal SkinRequest(long token,SkinSnapshot s,SkinAction action,string id,long? price)
        {Token=token;Context=s.Context;BaseRevision=s.Revision;Action=action;Id=id;QuotedPrice=price;}
    }

    // Presentation gate only. Existing durable economy owns all actual writes.
    // Never infer grants, debit, auto-equip or receipts from UI tokens.
    public sealed class SkinShopState
    {
        private readonly SkinCatalog catalog;
        private long context,generation;
        private bool navigationReady,equipReady,economyReady,shopReady;
        public SkinSnapshot Current {get;private set;}
        public SkinRequest Pending {get;private set;}
        public long Context=>context;
        public SkinShopState(SkinCatalog catalog)
        {this.catalog=catalog??throw new ArgumentNullException(nameof(catalog));}
        public bool SwitchContext(long next)
        {
            if(next<=context)return false;
            context=next;Current=null;Pending=null;
            navigationReady=equipReady=economyReady=shopReady=false;return true;
        }
        public void SetAvailability(bool navigation,bool equip,bool verifiedEconomy,bool shop)
        {navigationReady=navigation;equipReady=equip;economyReady=verifiedEconomy;shopReady=shop;}
        private bool Valid(SkinSnapshot s)=>s!=null&&context>0&&s.Context==context&&s.ValidFor(catalog);
        public bool Refresh(SkinSnapshot s)
        {
            if(!Valid(s)||(Current!=null&&s.Revision<=Current.Revision))return false;
            Current=s;return true;
        }
        public SkinCardStatus Status(string id)
        {
            if(Current==null||!catalog.TryGet(id,out _))return SkinCardStatus.Unknown;
            if(Current.EquippedId==id)return SkinCardStatus.Equipped;
            return Current.Owns(id)?SkinCardStatus.Owned:SkinCardStatus.Locked;
        }
        public bool CanEquip(string id)=>Pending==null&&equipReady&&Status(id)==SkinCardStatus.Owned;
        public bool CanBuy(string id)=>Pending==null&&economyReady&&Status(id)==SkinCardStatus.Locked&&
            catalog.TryGet(id,out var skin)&&skin.Price.HasValue&&
            (Current.Coins>=skin.Price.Value||shopReady);
        public bool CanShop=>Current!=null&&Pending==null&&shopReady;
        public bool CanBack=>Current!=null&&Pending==null&&navigationReady;
        private SkinRequest Begin(SkinAction action,string id,long? price)
        {
            if(generation==long.MaxValue)return null;
            Pending=new SkinRequest(++generation,Current,action,id,price);return Pending;
        }
        public SkinRequest BeginEquip(string id)=>CanEquip(id)?Begin(SkinAction.Equip,id,null):null;
        public SkinRequest BeginBuy(string id)
        {
            if(!CanBuy(id))return null;
            catalog.TryGet(id,out var skin);
            return Begin(Current.Coins>=skin.Price.Value?SkinAction.Buy:SkinAction.Shop,id,skin.Price);
        }
        public SkinRequest BeginShop()=>CanShop?Begin(SkinAction.Shop,null,null):null;
        public SkinRequest BeginBack()=>CanBack?Begin(SkinAction.Back,null,null):null;
        private bool Matches(long token,long ownerContext)=>Pending!=null&&token>0&&
            token==Pending.Token&&ownerContext==context&&Pending.Context==ownerContext;
        private bool MatchesMutation(SkinSnapshot s)=>Pending.Action==SkinAction.Equip?
            s.EquippedId==Pending.Id:Pending.Action==SkinAction.Buy&&s.Owns(Pending.Id);
        public bool CompleteCommitted(long token,long ownerContext,SkinSnapshot committed)
        {
            if(!Matches(token,ownerContext)||!Valid(committed)||
                committed.Revision<=Pending.BaseRevision||!MatchesMutation(committed))return false;
            if(committed.Revision<=Current.Revision)
            {if(!MatchesMutation(Current))return false;}
            else Current=committed;
            Pending=null;return true;
        }
        public bool CompleteRoute(long token,long ownerContext)
        {
            if(!Matches(token,ownerContext)||(Pending.Action!=SkinAction.Shop&&Pending.Action!=SkinAction.Back))
                return false;
            Pending=null;return true;
        }
        public bool CompleteRejected(long token,long ownerContext)
        {if(!Matches(token,ownerContext))return false;Pending=null;return true;}
        public bool TryGetEquipped(out SkinDefinition skin)
        {skin=null;return Current!=null&&catalog.TryGet(Current.EquippedId,out skin);}
    }

    // Screenshot-derived coordinates, not extracted Unity transforms.
    // Apply fixed regions separately from scroll content. Card width/pitch
    // reference units; original P13 padding/price width wins on conflicts.
    public static class SkinShopLayout
    {
        public const int CardWidth=176,CardPitch=189,CardHeight=236;
        private static HomeBounds P(float x0,float y0,float x1,float y1)=>
            new HomeBounds(x0/1536f,1f-y1/597f,x1/1536f,1f-y0/597f);
        public static HomeBounds Back=>P(11,14,171,70);
        public static HomeBounds Title=>P(626,10,908,74);
        public static HomeBounds Coins=>P(1315,13,1520,61);
        public static HomeBounds Scrollbar=>P(0,95,1536,102);
        public static HomeBounds FirstCard=>P(15,110,191,346);
        public static HomeBounds Artwork=>P(27,118,177,243);
        public static HomeBounds Ownership=>P(25,248,181,299);
        public static HomeBounds Action=>P(25,300,181,336);
        public static HomeBounds Preview=>P(450,412,1040,560);
    }
}
