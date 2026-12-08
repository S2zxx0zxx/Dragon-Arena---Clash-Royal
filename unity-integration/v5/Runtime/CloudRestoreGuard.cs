using System;

namespace DragonArena.V5
{
    // In-process automatic authentication request scope only. The actual
    // PGS adapter verifies current platform account on each callback.
    // No manual sign-in, email, credential, or game-account registration.
    public sealed class PlatformAuthState
    {
        private long generation;
        private bool pending;
        public string PlatformScope {get;private set;}
        public bool Authenticated=>PlatformScope!=null;
        public long BeginAutomatic()
        {
            if(pending||generation==long.MaxValue)return 0;
            PlatformScope=null;pending=true;return ++generation;
        }
        public bool Complete(long token,bool success,string verifiedScope)
        {
            if(!pending||token!=generation||token<=0||
                (success?string.IsNullOrWhiteSpace(verifiedScope):verifiedScope!=null))return false;
            pending=false;PlatformScope=success?verifiedScope:null;return true;
        }
        public void Invalidate(){pending=false;PlatformScope=null;}
    }

    // The imported backup is NOT proof of purchases or earned rewards.
    // Actual reconciliation authority must validate all receipt provenance,
    // historical grants and current entitlement state before a local CAS.
    // This conservative guard preserves the exact local dedupe history.
    // If conflicting histories cannot be represented, keep both copies and
    // block restore; never drop receipts or merge coins by max/sum.
    public static class CloudRestoreGuard
    {
        private static bool SameAward(MatchAward a,MatchAward b)
        {
            if(a==null||b==null)return a==b;
            return a.MatchId==b.MatchId&&a.Mode==b.Mode&&a.Rank==b.Rank&&
                a.Eliminations==b.Eliminations&&a.Coins==b.Coins&&a.Xp==b.Xp&&a.Score==b.Score&&
                a.Games==b.Games&&a.Seconds==b.Seconds&&a.Kills==b.Kills&&a.Food==b.Food&&a.NoAward==b.NoAward;
        }
        private static bool SameReceipt(EconomyReceipt a,EconomyReceipt b)=>
            a!=null&&b!=null&&a.Command.SameIntent(b.Command)&&a.Revision==b.Revision&&
            a.Command.ExpectedRevision==b.Command.ExpectedRevision&&a.EvidenceKey==b.EvidenceKey&&
            a.CoinDebit==b.CoinDebit&&a.CoinGrant==b.CoinGrant&&a.XpGrant==b.XpGrant&&
            a.Slot==b.Slot&&a.Prize==b.Prize&&a.NewBest==b.NewBest&&a.CoinsAfter==b.CoinsAfter&&
            a.XpAfter==b.XpAfter&&a.BestAfter==b.BestAfter&&a.GamesAfter==b.GamesAfter&&
            a.SecondsAfter==b.SecondsAfter&&a.KillsAfter==b.KillsAfter&&a.FoodAfter==b.FoodAfter&&
            SameAward(a.MatchAward,b.MatchAward);

        // verifyReconciled is the actual trusted owner, not a user/UI flag.
        // It validates the chosen payload, actual ledger reconciliation,
        // provider-owned entitlements and receipt authenticity, including
        // fresh-install restore. It must not write any state.
        public static bool CanCommit(EconomyState current,EconomyState candidate,
            Func<EconomyState,EconomyState,bool> verifyReconciled)
        {
            if(candidate==null||verifyReconciled==null)return false;
            if(current!=null)
            {
                if(candidate.ProfileId!=current.ProfileId||candidate.Revision<=current.Revision)return false;
                foreach(var receipt in current.CopyReceipts())
                    if(!candidate.TryReceipt(receipt.Command.Id,out var recovered)||!SameReceipt(receipt,recovered))
                        return false;
            }
            try{return verifyReconciled(current,candidate);}
            catch(Exception){return false;}
        }
    }
}
