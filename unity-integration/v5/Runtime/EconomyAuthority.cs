using System;
using System.Collections.Generic;

namespace DragonArena.V5
{
    public enum EconomyOperation
    {
        UnlockMode, BuySkin, EquipSkin, BuyBooster, ConsumeBooster,
        EarnCoins, EarnBooster, EarnExtraSpin, FreeSpin, ExtraSpin, SettleMatch, FulfillPaid
    }
    public enum EconomyStatus { Committed, Duplicate, Rejected, Conflict, RecoveryRequired }
    public enum SaveOutcome { Committed, Conflict, Unknown }

    // Stable profile and transaction identities are supplied by actual owner.
    // ExpectedRevision is the durable revision, not a UI projection revision.
    public sealed class EconomyCommand
    {
        public string ProfileId {get;}
        public string Id {get;}
        public long ExpectedRevision {get;}
        public EconomyOperation Operation {get;}
        public string Skin {get;}
        public ModeCard? Mode {get;}
        public HudBooster? Booster {get;}
        public long? Quote {get;}
        public LogicalPaidOffer? PaidOffer {get;}
        public EconomyCommand(string profile,string id,long expected,EconomyOperation op,
            string skin=null,ModeCard? mode=null,HudBooster? booster=null,long? quote=null,LogicalPaidOffer? paidOffer=null)
        {
            if(string.IsNullOrWhiteSpace(profile)||string.IsNullOrWhiteSpace(id)||expected<0||
                !Enum.IsDefined(typeof(EconomyOperation),op)||quote<0||
                ((op==EconomyOperation.FulfillPaid)!=paidOffer.HasValue)||
                (paidOffer.HasValue&&!Enum.IsDefined(typeof(LogicalPaidOffer),paidOffer.Value)))
                throw new ArgumentException("Invalid economy command.");
            ProfileId=profile;Id=id;ExpectedRevision=expected;Operation=op;PaidOffer=paidOffer;
            Skin=skin;Mode=mode;Booster=booster;Quote=quote;
        }
        internal bool SameIntent(EconomyCommand c)=>c!=null&&ProfileId==c.ProfileId&&Id==c.Id&&
            Operation==c.Operation&&Skin==c.Skin&&Mode==c.Mode&&Booster==c.Booster&&Quote==c.Quote&&PaidOffer==c.PaidOffer;
    }

    // Trusted ORIGINAL owner provides finalized reward calculation (including
    // career deltas) from immutable actual result; no formula invented here.
    public sealed class MatchAward
    {
        public string MatchId {get;}
        public ModeCard Mode {get;}
        public int? Rank {get;}
        public long? Eliminations {get;}
        public long Coins {get;}
        public long Xp {get;}
        public long Score {get;}
        public long Games {get;}
        public long Seconds {get;}
        public long Kills {get;}
        public long Food {get;}
        public bool NoAward {get;}
        public MatchAward(string matchId,long coins,long xp,long score,long games,long seconds,long kills,long food,bool noAward,ModeCard mode,int? rank,long? eliminations)
        {
            if(!ModeSelectionCatalog.Valid(mode)||rank<=0||eliminations<0||
                (mode==ModeCard.BattleRoyale&&rank>RoyaleRules.Participants)||string.IsNullOrWhiteSpace(matchId)||coins<0||xp<0||score<0||games<0||
                seconds<0||kills<0||food<0||(noAward&&(coins!=0||xp!=0)))
                throw new ArgumentException("Invalid original settlement.");
            MatchId=matchId;Mode=mode;Rank=rank;Eliminations=eliminations;Coins=coins;Xp=xp;Score=score;Games=games;Seconds=seconds;Kills=kills;Food=food;NoAward=noAward;
        }
    }
    public sealed class EconomyReceipt
    {
        public EconomyCommand Command {get;}
        public long Revision {get;}
        public long CoinDebit {get;}
        public long CoinGrant {get;}
        public long XpGrant {get;}
        public int? Slot {get;}
        public WheelPrize? Prize {get;}
        public string EvidenceKey {get;}
        public MatchAward MatchAward {get;}
        public bool NewBest {get;}
        public long CoinsAfter {get;}
        public long XpAfter {get;}
        public long BestAfter {get;}
        public long GamesAfter {get;}
        public long SecondsAfter {get;}
        public long KillsAfter {get;}
        public long FoodAfter {get;}
        public EconomyReceipt(EconomyCommand command,long revision,long debit,long grant,long xp,
            int? slot,WheelPrize? prize,string evidenceKey,MatchAward matchAward,bool newBest,
            long coinsAfter,long xpAfter,long bestAfter,long gamesAfter,long secondsAfter,long killsAfter,long foodAfter)
        {
            if(command==null||revision<=command.ExpectedRevision||debit<0||grant<0||xp<0||
                coinsAfter<0||xpAfter<0||bestAfter<0||gamesAfter<0||secondsAfter<0||killsAfter<0||foodAfter<0||
                slot<0||slot>=WheelCatalog.Slots||
                (prize.HasValue&&!Enum.IsDefined(typeof(WheelPrize),prize.Value))||
                (slot.HasValue!=prize.HasValue)||(evidenceKey!=null&&string.IsNullOrWhiteSpace(evidenceKey)))
                throw new ArgumentException("Invalid persisted receipt.");
            Command=command;Revision=revision;CoinDebit=debit;CoinGrant=grant;XpGrant=xp;
            Slot=slot;Prize=prize;EvidenceKey=evidenceKey;MatchAward=matchAward;NewBest=newBest;
            CoinsAfter=coinsAfter;XpAfter=xpAfter;BestAfter=bestAfter;GamesAfter=gamesAfter;
            SecondsAfter=secondsAfter;KillsAfter=killsAfter;FoodAfter=foodAfter;
        }
    }

    // Immutable full economy projection. Rehydrated from verified existing
    // DurablePrefs; no defaults, destructive migration or independent store.
    public sealed class EconomyState
    {
        private readonly HashSet<ModeCard> modes;
        private readonly HashSet<string> skins;
        private readonly long[] stock;
        private readonly Dictionary<string,EconomyReceipt> receipts;
        private readonly HashSet<string> evidence;
        public string ProfileId {get;}
        public long Revision {get;}
        public long Coins {get;}
        public long Xp {get;}
        public long BestScore {get;}
        public long Games {get;}
        public long Seconds {get;}
        public long Kills {get;}
        public long Food {get;}
        public string Equipped {get;}
        public long NextFreeSpinUnix {get;}
        public long ExtraSpins {get;}
        public bool RemoveAds {get;}

        public EconomyState(string profile,long revision,long coins,long xp,long best,long games,long seconds,
            long kills,long food,IEnumerable<ModeCard> access,IEnumerable<string> ownership,string equipped,
            long[] inventory,long nextFree,long extras,bool removeAds,IEnumerable<EconomyReceipt> history)
        {
            if(string.IsNullOrWhiteSpace(profile)||revision<0||coins<0||xp<0||best<0||games<0||
                seconds<0||kills<0||food<0||nextFree<0||extras<0||access==null||ownership==null||
                inventory==null||inventory.Length!=4||history==null)
                throw new ArgumentException("Invalid durable state.");
            modes=new HashSet<ModeCard>();
            foreach(var mode in access)
                if(!ModeSelectionCatalog.Valid(mode)||!modes.Add(mode))throw new ArgumentException("Invalid mode access.");
            if(!modes.Contains(ModeCard.QuickPlay)||!modes.Contains(ModeCard.Infinity))
                throw new ArgumentException("Free modes must be explicitly mapped.");
            skins=new HashSet<string>(StringComparer.Ordinal);
            foreach(var skin in ownership)
                if(string.IsNullOrWhiteSpace(skin)||!skins.Add(skin))throw new ArgumentException("Invalid ownership.");
            if(!skins.Contains(equipped))throw new ArgumentException("Equipped skin not owned.");
            stock=(long[])inventory.Clone();
            foreach(var n in stock)if(n<0)throw new ArgumentException("Invalid inventory.");
            receipts=new Dictionary<string,EconomyReceipt>(StringComparer.Ordinal);
            evidence=new HashSet<string>(StringComparer.Ordinal);
            var revisions=new HashSet<long>();
            foreach(var r in history)
            {
                if(r==null||r.Command.ProfileId!=profile||r.Revision>revision||
                    receipts.ContainsKey(r.Command.Id)||!revisions.Add(r.Revision)||
                    (r.EvidenceKey!=null&&!evidence.Add(r.EvidenceKey)))
                    throw new ArgumentException("Invalid receipt history.");
                receipts.Add(r.Command.Id,r);
            }
            ProfileId=profile;Revision=revision;Coins=coins;Xp=xp;BestScore=best;Games=games;
            Seconds=seconds;Kills=kills;Food=food;Equipped=equipped;NextFreeSpinUnix=nextFree;
            ExtraSpins=extras;RemoveAds=removeAds;
        }
        public bool Owns(ModeCard mode)=>modes.Contains(mode);
        public bool Owns(string skin)=>skin!=null&&skins.Contains(skin);
        public long Count(HudBooster kind)
        {
            if(!BoosterShopCatalog.Valid(kind))throw new ArgumentOutOfRangeException(nameof(kind));
            return stock[(int)kind];
        }
        public bool TryReceipt(string id,out EconomyReceipt receipt)
        {receipt=null;return id!=null&&receipts.TryGetValue(id,out receipt);}
        public bool HasEvidence(string key)=>key!=null&&evidence.Contains(key);
        public ModeCard[] CopyModes(){var copy=new ModeCard[modes.Count];modes.CopyTo(copy);return copy;}
        public string[] CopySkins(){var copy=new string[skins.Count];skins.CopyTo(copy);return copy;}
        public long[] CopyStock()=>(long[])stock.Clone();
        public EconomyReceipt[] CopyReceipts(){var copy=new EconomyReceipt[receipts.Count];receipts.Values.CopyTo(copy,0);return copy;}
        public ModeAccessSnapshot Modes(long context,long projectionRevision)=>new ModeAccessSnapshot(context,projectionRevision,Coins,CopyModes());
        public SkinSnapshot Skins(SkinCatalog catalog,long context,long projectionRevision)=>
            new SkinSnapshot(catalog,context,projectionRevision,Coins,Equipped,CopySkins());
        public BoosterInventorySnapshot Boosters(long context,long projectionRevision)=>
            new BoosterInventorySnapshot(context,projectionRevision,Coins,stock[0],stock[1],stock[2],stock[3]);
    }

    // Existing P07 save owner implements this contract with the WHOLE state
    // and receipt in one durable generation; no partial setters. CAS must
    // serialize all writers, including legacy paths, settings and cloud.
    // Read returns verified latest state or throws; never blank fallback.
    // Committed means flushed/readback/verified promotion; Unknown includes
    // any ambiguous I/O. Conflict guarantees this candidate was not committed.
    public interface IEconomyStore
    {
        EconomyState Read(string profile);
        SaveOutcome TryCommit(EconomyState expected,EconomyState candidate);
    }

    // Private verified owner only. Calls must be side-effect-free on economy;
    // RNG selection/evidence must be stable across retry and recovery.
    // External event IDs globally bound to profile by actual provider owner.
    public interface IEconomyEvidence
    {
        bool CanConsumeBooster(EconomyCommand command,EconomyState current);
        bool TryEarned(EconomyCommand command,out string verifiedEventId);
        bool TryWheel(EconomyCommand command,EconomyState current,out int slot,out long unixSeconds);
        bool TryMatch(EconomyCommand command,out MatchAward award);
    }

    public sealed class EconomyResult
    {
        public EconomyStatus Status {get;}
        public EconomyState State {get;}
        public EconomyReceipt Receipt {get;}
        internal EconomyResult(EconomyStatus status,EconomyState state=null,EconomyReceipt receipt=null)
        {Status=status;State=state;Receipt=receipt;}
    }

    public sealed class EconomyAuthority
    {
        private readonly IEconomyStore store;
        private readonly IEconomyEvidence verifier;
        private readonly SkinCatalog skins;
        private readonly WheelCatalog wheel;
        private readonly string profile;
        private readonly object gate=new object();
        private bool recovery,executing;
        public EconomyAuthority(string profile,IEconomyStore store,IEconomyEvidence verifier,SkinCatalog skins,WheelCatalog wheel)
        {
            if(string.IsNullOrWhiteSpace(profile))throw new ArgumentException("Missing profile.");
            this.profile=profile;this.store=store??throw new ArgumentNullException(nameof(store));
            this.verifier=verifier??throw new ArgumentNullException(nameof(verifier));
            this.skins=skins??throw new ArgumentNullException(nameof(skins));
            this.wheel=wheel??throw new ArgumentNullException(nameof(wheel));
        }
        private EconomyResult Block(){recovery=true;return new EconomyResult(EconomyStatus.RecoveryRequired);}
        // Reopen only after actual store has completed recovery and verified
        // no unresolved promotion. This method does not repair the filesystem.
        public bool Recover()
        {
            lock(gate)
            {
                if(executing)return false;
                executing=true;
                try{var s=store.Read(profile);if(!Valid(s)){recovery=true;return false;}recovery=false;return true;}
                catch(Exception){recovery=true;return false;}
                finally{executing=false;}
            }
        }
        private bool Valid(EconomyState s)
        {
            if(s==null||s.ProfileId!=profile)return false;
            foreach(var skin in s.CopySkins())if(!skins.TryGet(skin,out _))return false;
            return true;
        }
        public EconomyResult Execute(EconomyCommand c)
        {
            lock(gate)
            {
                if(recovery||executing)return new EconomyResult(EconomyStatus.RecoveryRequired);
                if(c==null||c.ProfileId!=profile)return new EconomyResult(EconomyStatus.Rejected);
                executing=true;
                try
                {
                    EconomyState old;
                    try{old=store.Read(profile);}catch(Exception){return Block();}
                    if(!Valid(old))return Block();
                    // Revalidate provider status on every paid attempt, including replay.
                    // A refunded or pending order never authorizes confirmation.
                    PaidPurchaseProof paid=null;
                    if(c.Operation==EconomyOperation.FulfillPaid)
                    {
                        try
                        {
                            if(!(verifier is IPaidPurchaseEvidence billing)||
                                !billing.TryVerifiedPurchase(c,out paid)||paid==null||
                                !paid.Matches(c))return new EconomyResult(EconomyStatus.Rejected,old);
                        }
                        catch(Exception){return Block();}
                    }
                    if(old.TryReceipt(c.Id,out var prior))
                        return prior.Command.SameIntent(c)?new EconomyResult(EconomyStatus.Duplicate,old,prior):
                            new EconomyResult(EconomyStatus.Rejected);
                    if(paid!=null&&paid.Consumable&&paid.AlreadyConsumed)return new EconomyResult(EconomyStatus.Rejected,old);
                    if(c.ExpectedRevision!=old.Revision)return new EconomyResult(EconomyStatus.Conflict,old);
                    EconomyState next;EconomyReceipt receipt;
                    try{if(!TryApply(c,old,paid,out next,out receipt))return new EconomyResult(EconomyStatus.Rejected,old);}
                    catch(OverflowException){return new EconomyResult(EconomyStatus.Rejected,old);}
                    catch(Exception){return Block();}
                    try
                    {
                        switch(store.TryCommit(old,next))
                        {
                            case SaveOutcome.Committed:return new EconomyResult(EconomyStatus.Committed,next,receipt);
                            case SaveOutcome.Conflict:return new EconomyResult(EconomyStatus.Conflict);
                            default:return Block();
                        }
                    }
                    catch(Exception){return Block();}
                }
                finally{executing=false;}
            }
        }
        private bool TryApply(EconomyCommand c,EconomyState old,PaidPurchaseProof paid,out EconomyState next,out EconomyReceipt receipt)
        {
            next=null;receipt=null;
            var modes=new HashSet<ModeCard>(old.CopyModes());
            var owned=new HashSet<string>(old.CopySkins(),StringComparer.Ordinal);
            var stock=old.CopyStock();string equipped=old.Equipped;bool removeAds=old.RemoveAds;
            long debit=0,grant=0,xp=0,best=old.BestScore,games=old.Games,seconds=old.Seconds,kills=old.Kills,food=old.Food;
            long cooldown=old.NextFreeSpinUnix,extras=old.ExtraSpins;
            string evidence=null;int? slot=null;WheelPrize? prize=null;MatchAward award=null;bool newBest=false;
            bool hasSkin=c.Skin!=null,hasMode=c.Mode.HasValue,hasBooster=c.Booster.HasValue;
            bool validBooster=hasBooster&&BoosterShopCatalog.Valid(c.Booster.Value);
            checked
            {
                switch(c.Operation)
                {
                    case EconomyOperation.UnlockMode:
                        if(hasSkin||hasBooster||!hasMode||!ModeSelectionCatalog.Valid(c.Mode.Value)||
                            modes.Contains(c.Mode.Value))return false;
                        debit=ModeSelectionCatalog.Price(c.Mode.Value);
                        if(debit<=0||c.Quote!=debit)return false;
                        modes.Add(c.Mode.Value);break;
                    case EconomyOperation.BuySkin:
                        if(hasMode||hasBooster||!hasSkin||!skins.TryGet(c.Skin,out var skin)||
                            owned.Contains(c.Skin)||!skin.Price.HasValue||c.Quote!=skin.Price.Value)return false;
                        debit=skin.Price.Value;owned.Add(c.Skin);break;
                    case EconomyOperation.EquipSkin:
                        if(hasMode||hasBooster||c.Quote.HasValue||!hasSkin||!owned.Contains(c.Skin)||equipped==c.Skin)return false;
                        equipped=c.Skin;break;
                    case EconomyOperation.BuyBooster:
                        if(hasMode||hasSkin||!validBooster)return false;
                        var price=BoosterShopCatalog.Price(c.Booster.Value);
                        if(!price.HasValue||c.Quote!=price.Value)return false;
                        debit=price.Value;stock[(int)c.Booster.Value]++;break;
                    case EconomyOperation.ConsumeBooster:
                        if(hasMode||hasSkin||c.Quote.HasValue||!validBooster||stock[(int)c.Booster.Value]==0||!verifier.CanConsumeBooster(c,old))return false;
                        stock[(int)c.Booster.Value]--;break;
                    case EconomyOperation.EarnCoins:
                    case EconomyOperation.EarnBooster:
                    case EconomyOperation.EarnExtraSpin:
                        if(hasMode||hasSkin||c.Quote.HasValue||
                            (c.Operation==EconomyOperation.EarnBooster?!validBooster:hasBooster)||
                            !verifier.TryEarned(c,out var eventId)||string.IsNullOrWhiteSpace(eventId))return false;
                        evidence="earned:"+eventId;
                        if(old.HasEvidence(evidence))return false;
                        if(c.Operation==EconomyOperation.EarnCoins)grant=100;
                        else if(c.Operation==EconomyOperation.EarnBooster)stock[(int)c.Booster.Value]++;
                        else extras++;
                        break;
                    case EconomyOperation.FreeSpin:
                    case EconomyOperation.ExtraSpin:
                        if(hasMode||hasSkin||hasBooster||c.Quote.HasValue||
                            !verifier.TryWheel(c,old,out int selected,out long now)||now<0||
                            selected<0||selected>=WheelCatalog.Slots)return false;
                        if(c.Operation==EconomyOperation.FreeSpin)
                        {
                            if(now<cooldown)return false;
                            cooldown=now+WheelCatalog.CooldownSeconds;
                        }
                        else{if(extras==0)return false;extras--;}
                        slot=selected;prize=wheel.At(selected);
                        switch(prize.Value)
                        {
                            case WheelPrize.ZoomOut:stock[(int)HudBooster.ZoomOut]++;break;
                            case WheelPrize.Magnet:stock[(int)HudBooster.Magnet]++;break;
                            case WheelPrize.ScoreDouble:stock[(int)HudBooster.ScoreDouble]++;break;
                            case WheelPrize.Speed:stock[(int)HudBooster.Speed]++;break;
                            default:grant=WheelCatalog.Amount(prize.Value);break;
                        }
                        break;
                    case EconomyOperation.FulfillPaid:
                        if(hasSkin||hasMode||hasBooster||c.Quote.HasValue||paid==null||!paid.Matches(c))return false;
                        evidence=c.Id;
                        if(old.HasEvidence(evidence))return false;
                        var offer=c.PaidOffer.Value;
                        grant=ObservedPaidCatalog.ObservedCoins(offer);
                        int each=ObservedPaidCatalog.ObservedEachBooster(offer);
                        for(int i=0;i<stock.Length;i++)stock[i]+=each;
                        if(ObservedPaidCatalog.IncludesEligibleSkins(offer))
                            for(int i=0;i<SkinCatalog.Count;i++)owned.Add(skins.At(i).Id);
                        if(ObservedPaidCatalog.IncludesEligibleModes(offer))
                        {modes.Add(ModeCard.BossHunt);modes.Add(ModeCard.Ghetto);modes.Add(ModeCard.BattleRoyale);}
                        if(ObservedPaidCatalog.IncludesRemoveAds(offer))removeAds=true;
                        break;
                    case EconomyOperation.SettleMatch:
                        if(hasMode||hasSkin||hasBooster||c.Quote.HasValue||
                            !verifier.TryMatch(c,out award)||award==null)return false;
                        evidence="match:"+award.MatchId;
                        if(c.Id!=evidence||old.HasEvidence(evidence))return false;
                        grant=award.Coins;xp=award.Xp;newBest=award.Score>best;
                        best=Math.Max(best,award.Score);games+=award.Games;seconds+=award.Seconds;
                        kills+=award.Kills;food+=award.Food;break;
                    default:return false;
                }
                if(debit>old.Coins)return false;
                long revision=old.Revision+1;
                long coins=old.Coins-debit+grant,totalXp=old.Xp+xp;
                receipt=new EconomyReceipt(c,revision,debit,grant,xp,slot,prize,evidence,award,newBest,
                    coins,totalXp,best,games,seconds,kills,food);
                var history=new List<EconomyReceipt>(old.CopyReceipts()){receipt};
                next=new EconomyState(profile,revision,coins,totalXp,best,games,seconds,kills,food,
                    modes,owned,equipped,stock,cooldown,extras,removeAds,history);
                return true;
            }
        }
    }
    // Trusted provider owner verifies actual package, token, product, quantity,
    // PURCHASED state, refund/revocation and global profile binding before
    // constructing proof. No client-supplied receipt is trusted by itself.
    public interface IPaidPurchaseEvidence
    {
        bool TryVerifiedPurchase(EconomyCommand command,out PaidPurchaseProof proof);
    }
    public sealed class PaidPurchaseProof
    {
        public string ProfileId {get;}
        public string TokenFingerprint {get;}
        public LogicalPaidOffer Offer {get;}
        public bool AlreadyConsumed {get;}
        public bool Consumable=>ObservedPaidCatalog.Consumable(Offer);
        public string ReceiptId=>"play:"+TokenFingerprint;
        public PaidPurchaseProof(string profile,string fingerprint,LogicalPaidOffer offer,bool alreadyConsumed)
        {
            if(string.IsNullOrWhiteSpace(profile)||fingerprint==null||fingerprint.Length!=64||
                !Enum.IsDefined(typeof(LogicalPaidOffer),offer))throw new ArgumentException("Invalid verified purchase identity.");
            foreach(char c in fingerprint)if(!(c>='0'&&c<='9')&&!(c>='a'&&c<='f'))
                throw new ArgumentException("Expected canonical lowercase token digest.");
            if(alreadyConsumed&&!ObservedPaidCatalog.Consumable(offer))throw new ArgumentException("Invalid consumption state.");
            ProfileId=profile;TokenFingerprint=fingerprint;Offer=offer;AlreadyConsumed=alreadyConsumed;
        }
        public bool Matches(EconomyCommand c)=>c!=null&&c.Operation==EconomyOperation.FulfillPaid&&
            c.ProfileId==ProfileId&&c.Id==ReceiptId&&c.PaidOffer==Offer&&
            c.Skin==null&&!c.Mode.HasValue&&!c.Booster.HasValue&&!c.Quote.HasValue;
        public EconomyCommand Command(long durableRevision)=>new EconomyCommand(ProfileId,ReceiptId,durableRevision,
            EconomyOperation.FulfillPaid,paidOffer:Offer);
        // Only after this exact durable receipt, never on a pending callback.
        // Actual owner rechecks provider state before ack/consume, and retains
        // a retryable confirmation outbox. This is not a provider API call.
        public bool MayConfirm(EconomyResult result)=>!AlreadyConsumed&&result!=null&&
            (result.Status==EconomyStatus.Committed||result.Status==EconomyStatus.Duplicate)&&
            result.State!=null&&result.State.ProfileId==ProfileId&&result.Receipt!=null&&
            Matches(result.Receipt.Command)&&result.Receipt.EvidenceKey==ReceiptId&&
            result.State.TryReceipt(ReceiptId,out var persisted)&&Matches(persisted.Command)&&persisted.Revision==result.Receipt.Revision&&persisted.EvidenceKey==ReceiptId;
    }

}
