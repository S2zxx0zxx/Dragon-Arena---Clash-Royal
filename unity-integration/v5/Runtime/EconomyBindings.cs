using System;

namespace DragonArena.V5
{
    // The actual owner checks current profile/context and maps the UI revision
    // to the authoritative durable revision BEFORE constructing these commands.
    // IDs are assigned once by durable owner, reused on retry; never UI tokens.
    public static class EconomyBindings
    {
        public static EconomyCommand Mode(string profile,string id,long revision,ModeSelectionRequest r)
        {
            if(r==null||r.Route!=ModeRoute.Unlock||!r.Mode.HasValue)return null;
            return new EconomyCommand(profile,id,revision,EconomyOperation.UnlockMode,mode:r.Mode,quote:r.QuotedPrice);
        }
        public static EconomyCommand Skin(string profile,string id,long revision,SkinRequest r)
        {
            if(r==null||(r.Action!=SkinAction.Buy&&r.Action!=SkinAction.Equip))return null;
            return new EconomyCommand(profile,id,revision,r.Action==SkinAction.Buy?EconomyOperation.BuySkin:EconomyOperation.EquipSkin,
                skin:r.Id,quote:r.QuotedPrice);
        }
        public static EconomyCommand Booster(string profile,string id,long revision,BoosterShopRequest r)
        {
            if(r==null||!r.Kind.HasValue||(r.Action!=BoosterShopAction.Buy&&r.Action!=BoosterShopAction.Watch))return null;
            return new EconomyCommand(profile,id,revision,r.Action==BoosterShopAction.Buy?EconomyOperation.BuyBooster:EconomyOperation.EarnBooster,
                booster:r.Kind,quote:r.Quote);
        }
        public static EconomyCommand Wheel(string profile,string id,long revision,WheelRequest r)
        {
            if(r==null)return null;
            EconomyOperation op;
            switch(r.Action)
            {
                case WheelAction.FreeSpin:op=EconomyOperation.FreeSpin;break;
                case WheelAction.ExtraSpin:op=EconomyOperation.ExtraSpin;break;
                case WheelAction.Watch:op=EconomyOperation.EarnExtraSpin;break;
                default:return null;
            }
            return new EconomyCommand(profile,id,revision,op);
        }
        public static EconomyCommand Consume(string profile,string id,long revision,HudRequest r)
        {
            if(r==null||r.Action!=HudAction.ActivateBooster||!r.Booster.HasValue)return null;
            return new EconomyCommand(profile,id,revision,EconomyOperation.ConsumeBooster,booster:r.Booster);
        }
        public static EconomyCommand Match(string profile,long revision,FinalMatch final)
        {
            if(final==null)return null;
            return new EconomyCommand(profile,"match:"+final.DurableMatchId,revision,EconomyOperation.SettleMatch);
        }

        private static bool Committed(EconomyResult result,EconomyCommand expected)
        {
            return expected!=null&&result!=null&&
                (result.Status==EconomyStatus.Committed||result.Status==EconomyStatus.Duplicate)&&
                result.State!=null&&result.Receipt!=null&&result.Receipt.Command.SameIntent(expected)&&
                result.State.ProfileId==expected.ProfileId;
        }
        // Only call after verifying original request/context/profile mapping.
        // The new projection revision is not the durable revision.
        public static BoosterCommit BoosterReceipt(EconomyResult result,EconomyCommand expected,BoosterShopRequest r,long projectionRevision)
        {
            if(!Committed(result,expected)||r==null||!r.Kind.HasValue||
                !expected.SameIntent(Booster(expected.ProfileId,expected.Id,expected.ExpectedRevision,r))||
                projectionRevision<=r.BaseRevision)return null;
            return new BoosterCommit(expected.Id,r.Context,r.Token,r.BaseRevision,r.Action,r.Kind.Value,
                result.Receipt.CoinDebit,1,r.Action==BoosterShopAction.Watch,
                result.State.Boosters(r.Context,projectionRevision));
        }
        public static WheelCommit WheelReceipt(EconomyResult result,EconomyCommand expected,WheelRequest r,WheelSnapshot projection)
        {
            if(!Committed(result,expected)||r==null||projection==null||projection.Context!=r.Context||
                projection.Revision<=r.BaseRevision||
                !expected.SameIntent(Wheel(expected.ProfileId,expected.Id,expected.ExpectedRevision,r)))return null;
            var inv=projection.Inventory;var current=result.State;
            if(inv.Coins!=current.Coins||projection.ExtraSpins!=current.ExtraSpins)return null;
            foreach(HudBooster k in Enum.GetValues(typeof(HudBooster)))if(inv.Count(k)!=current.Count(k))return null;
            var receipt=result.Receipt;
            return new WheelCommit(expected.Id,r.Token,r.Context,r.BaseRevision,r.Action,receipt.Slot,receipt.Prize,
                receipt.Prize.HasValue?WheelCatalog.Amount(receipt.Prize.Value):0,
                r.Action==WheelAction.Watch?1:0,r.Action==WheelAction.ExtraSpin?1:0,
                r.Action==WheelAction.FreeSpin?WheelCatalog.CooldownSeconds:0,r.Action==WheelAction.Watch,projection);
        }
        // Level/fraction are computed by the existing XP owner from historical
        // XpAfter, not by this bridge. Nickname is an owner-provided display value.
        public static MatchSettlementReceipt MatchReceipt(EconomyResult result,EconomyCommand expected,
            FinalMatch final,ProfileSnapshot historicalProfile)
        {
            if(!Committed(result,expected)||final==null||historicalProfile==null||
                !expected.SameIntent(Match(expected.ProfileId,expected.ExpectedRevision,final)))return null;
            var receipt=result.Receipt;var award=receipt.MatchAward;
            if(award==null||award.MatchId!=final.DurableMatchId||award.Score!=final.Score||award.Mode!=final.Mode||award.Rank!=final.Rank||award.Eliminations!=final.Eliminations||
                historicalProfile.Context!=final.Context||historicalProfile.BestScore!=receipt.BestAfter||
                historicalProfile.GamesPlayed!=receipt.GamesAfter||historicalProfile.TotalPlaySeconds!=receipt.SecondsAfter||
                historicalProfile.Kills!=receipt.KillsAfter||historicalProfile.CollectedFood!=receipt.FoodAfter)return null;
            return new MatchSettlementReceipt(expected.Id,final,historicalProfile,receipt.CoinsAfter,
                receipt.CoinGrant,receipt.XpGrant,receipt.NewBest,award.NoAward);
        }
    }
}
