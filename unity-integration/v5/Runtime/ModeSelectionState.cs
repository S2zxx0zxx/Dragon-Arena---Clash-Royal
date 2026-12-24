using System;
using System.Collections.Generic;

namespace DragonArena.V5
{
    // Presentation IDs only. Map to original GameController IDs in the private adapter.
    public enum ModeCard { QuickPlay, Infinity, BossHunt, Ghetto, BattleRoyale }
    public enum ModeRoute { Play, Unlock, Shop, Back }

    public static class ModeSelectionCatalog
    {
        public const int Count = 5;
        public static int Price(ModeCard mode)
        {
            switch (mode)
            {
                case ModeCard.QuickPlay: case ModeCard.Infinity: return 0;
                case ModeCard.BossHunt: return 500;
                case ModeCard.Ghetto: return 800;
                case ModeCard.BattleRoyale: return 1200;
                default: throw new ArgumentOutOfRangeException(nameof(mode));
            }
        }
        public static string Title(ModeCard mode)
        {
            switch (mode)
            {
                case ModeCard.QuickPlay: return "Quick Play";
                case ModeCard.Infinity: return "Infinity";
                case ModeCard.BossHunt: return "Boss Hunt";
                case ModeCard.Ghetto: return "Ghetto";
                case ModeCard.BattleRoyale: return "Battle Royale";
                default: throw new ArgumentOutOfRangeException(nameof(mode));
            }
        }
        public static bool Valid(ModeCard mode) => Enum.IsDefined(typeof(ModeCard), mode);
    }

    // Availability is a rollout policy, not a mutation of historical ownership.
    public static class ModeReleasePolicy
    {
        public static bool IsPlayable(ModeCard mode) =>
            mode == ModeCard.QuickPlay || mode == ModeCard.BattleRoyale;
    }

    public static class ModeSelectionLayout
    {
        // Five-card reference: three upper, two lower; header/footer retain their safe areas.
        public static HomeBounds Card(ModeCard mode)
        {
            switch (mode)
            {
                case ModeCard.QuickPlay: return CardPixels(40,150,556,510);
                case ModeCard.Infinity: return CardPixels(132,536,824,884);
                case ModeCard.BossHunt: return CardPixels(578,150,1094,510);
                case ModeCard.Ghetto: return CardPixels(1116,150,1632,510);
                case ModeCard.BattleRoyale: return CardPixels(848,536,1540,884);
                default: throw new ArgumentOutOfRangeException(nameof(mode));
            }
        }
        private static HomeBounds CardPixels(float x0,float y0,float x1,float y1) =>
            new HomeBounds(x0/1672f,1f-y1/941f,x1/1672f,1f-y0/941f);
        private static HomeBounds Pixels(float x0,float y0,float x1,float y1) =>
            new HomeBounds(x0/1536f,1f-y1/597f,x1/1536f,1f-y0/597f);
        public static HomeBounds Back => Pixels(11,14,171,70);
        public static HomeBounds Title => Pixels(587,12,949,80);
        public static HomeBounds Coins => Pixels(1315,26,1500,77);
        public static HomeBounds Scrollbar => Pixels(0,566,1536,578);
    }

    // Immutable projection; the existing durable economy is the sole owner.
    public sealed class ModeAccessSnapshot
    {
        private readonly HashSet<ModeCard> accessible;
        public long Context { get; }
        public long Revision { get; }
        public long Coins { get; }
        public ModeAccessSnapshot(long context,long revision,long coins,IEnumerable<ModeCard> access)
        {
            if (context<=0 || revision<0 || coins<0 || access==null)
                throw new ArgumentException("Invalid access projection.");
            accessible=new HashSet<ModeCard>();
            foreach(var mode in access)
                if (!ModeSelectionCatalog.Valid(mode) || !accessible.Add(mode))
                    throw new ArgumentException("Invalid or duplicate mode access.");
            if (!accessible.Contains(ModeCard.QuickPlay) || !accessible.Contains(ModeCard.Infinity))
                throw new ArgumentException("Required free modes missing; reconcile real save.");
            Context=context; Revision=revision; Coins=coins;
        }
        public bool CanPlay(ModeCard mode) => accessible.Contains(mode);
    }

    public sealed class ModeSelectionRequest
    {
        public long Token { get; }
        public long Context { get; }
        public long BaseRevision { get; }
        public ModeRoute Route { get; }
        public ModeCard? Mode { get; }
        public int QuotedPrice { get; }
        internal ModeSelectionRequest(long token,ModeAccessSnapshot snapshot,
            ModeRoute route,ModeCard? mode,int price)
        {
            Token=token; Context=snapshot.Context; BaseRevision=snapshot.Revision;
            Route=route; Mode=mode; QuotedPrice=price;
        }
    }

    // No grants, wallet mutations, persistence or scene loads.
    // All methods are serialized on the original view's main thread.
    public sealed class ModeSelectionState
    {
        private long context,generation;
        private bool navigationReady,economyReady,shopReady;
        private readonly bool enforceReleasePolicy;

        public ModeSelectionState(bool enforceReleasePolicy=false)
        {
            this.enforceReleasePolicy=enforceReleasePolicy;
        }
        public long Context => context;
        public ModeAccessSnapshot Current { get; private set; }
        public ModeSelectionRequest Pending { get; private set; }

        public bool SwitchContext(long next)
        {
            if(next<=context)return false;
            context=next; Current=null; Pending=null;
            navigationReady=economyReady=shopReady=false;
            return true;
        }
        public void SetAvailability(bool navigation,bool verifiedEconomy,bool shop)
        {
            navigationReady=navigation; economyReady=verifiedEconomy; shopReady=shop;
        }
        public bool Refresh(ModeAccessSnapshot snapshot)
        {
            if(snapshot==null || context<=0 || snapshot.Context!=context ||
                (Current!=null && snapshot.Revision<=Current.Revision))return false;
            Current=snapshot; return true;
        }
        public bool IsAvailable(ModeCard mode) => Current!=null &&
            (enforceReleasePolicy?ModeReleasePolicy.IsPlayable(mode):Current.CanPlay(mode));
        public bool CanPlay(ModeCard mode) =>
            Pending==null && navigationReady && IsAvailable(mode);
        public bool CanBuy(ModeCard mode) =>
            !enforceReleasePolicy && Current!=null && Pending==null && economyReady && ModeSelectionCatalog.Valid(mode) &&
            !Current.CanPlay(mode) && ModeSelectionCatalog.Price(mode)>0 &&
            (Current.Coins>=ModeSelectionCatalog.Price(mode) || shopReady);
        public bool CanShop => Current!=null && Pending==null && shopReady;
        public bool CanBack => Current!=null && Pending==null && navigationReady;

        private ModeSelectionRequest Begin(ModeRoute route,ModeCard? mode,int price)
        {
            if(generation==long.MaxValue)return null;
            Pending=new ModeSelectionRequest(++generation,Current,route,mode,price);
            return Pending;
        }
        public ModeSelectionRequest BeginPlay(ModeCard mode) =>
            CanPlay(mode)?Begin(ModeRoute.Play,mode,0):null;
        public ModeSelectionRequest BeginBuy(ModeCard mode)
        {
            if(!CanBuy(mode))return null;
            int price=ModeSelectionCatalog.Price(mode);
            return Begin(Current.Coins>=price?ModeRoute.Unlock:ModeRoute.Shop,mode,price);
        }
        public ModeSelectionRequest BeginShop() => CanShop?Begin(ModeRoute.Shop,null,0):null;
        public ModeSelectionRequest BeginBack() => CanBack?Begin(ModeRoute.Back,null,0):null;
        private bool Matches(long token,long ownerContext) => Pending!=null &&
            token>0 && token==Pending.Token && ownerContext==context && Pending.Context==ownerContext;

        // An unlock success is accepted only from a newer authoritative durable
        // projection containing the requested access. Never debit UI state.
        // Real transaction verifies quote, receipt, idempotence and concurrent balance.
        public bool CompleteUnlock(long token,long ownerContext,ModeAccessSnapshot committed)
        {
            if(!Matches(token,ownerContext) || Pending.Route!=ModeRoute.Unlock ||
                committed==null || committed.Context!=context ||
                committed.Revision<=Pending.BaseRevision ||
                !committed.CanPlay(Pending.Mode.Value))return false;
            if(Current!=null && committed.Revision<=Current.Revision)
            {
                if(!Current.CanPlay(Pending.Mode.Value))return false;
            }
            else Current=committed;
            Pending=null; return true;
        }
        public bool CompleteRoute(long token,long ownerContext)
        {
            if(!Matches(token,ownerContext) || Pending.Route==ModeRoute.Unlock)return false;
            Pending=null; return true;
        }
        public bool CompleteRejected(long token,long ownerContext)
        {
            if(!Matches(token,ownerContext))return false;
            Pending=null; return true;
        }
    }
}
