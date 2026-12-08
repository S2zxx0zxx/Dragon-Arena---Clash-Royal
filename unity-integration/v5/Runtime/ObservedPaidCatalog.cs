using System;

namespace DragonArena.V5
{
    // R2 logical offer keys, not Play Billing product IDs. Quantities and
    // reference INR prices are observations, not an enabled purchase catalog.
    // V5-29 must provide owner-approved SKU/type/quantity and verified receipt.
    public enum LogicalPaidOffer { RemoveAds, Coins1, Coins2, Coins3, BoosterPack, AllSkins, AllModes, FullUnlock }
    public static class ObservedPaidCatalog
    {
        public const int Count=8;
        public static string Key(LogicalPaidOffer offer)
        {
            switch(offer)
            {
                case LogicalPaidOffer.RemoveAds:return "remove_ads";
                case LogicalPaidOffer.Coins1:return "coins1";
                case LogicalPaidOffer.Coins2:return "coins2";
                case LogicalPaidOffer.Coins3:return "coins3";
                case LogicalPaidOffer.BoosterPack:return "boost_pack";
                case LogicalPaidOffer.AllSkins:return "skins_all";
                case LogicalPaidOffer.AllModes:return "modes_all";
                case LogicalPaidOffer.FullUnlock:return "full_unlock";
                default:throw new ArgumentOutOfRangeException(nameof(offer));
            }
        }
        public static bool Consumable(LogicalPaidOffer offer)
        {
            Key(offer);
            return offer==LogicalPaidOffer.Coins1||offer==LogicalPaidOffer.Coins2||
                offer==LogicalPaidOffer.Coins3||offer==LogicalPaidOffer.BoosterPack;
        }
        public static int ObservedCoins(LogicalPaidOffer offer)
        {
            Key(offer);
            switch(offer)
            {
                case LogicalPaidOffer.Coins1:return 5000;
                case LogicalPaidOffer.Coins2:return 10000;
                case LogicalPaidOffer.Coins3:return 15000;
                default:return 0;
            }
        }
        public static int ObservedEachBooster(LogicalPaidOffer offer)
        {Key(offer);return offer==LogicalPaidOffer.BoosterPack?20:0;}
        public static bool IncludesEligibleSkins(LogicalPaidOffer offer)
        {Key(offer);return offer==LogicalPaidOffer.AllSkins||offer==LogicalPaidOffer.FullUnlock;}
        public static bool IncludesEligibleModes(LogicalPaidOffer offer)
        {Key(offer);return offer==LogicalPaidOffer.AllModes||offer==LogicalPaidOffer.FullUnlock;}
        public static bool IncludesRemoveAds(LogicalPaidOffer offer)
        {Key(offer);return offer==LogicalPaidOffer.RemoveAds||offer==LogicalPaidOffer.FullUnlock;}
    }
}
