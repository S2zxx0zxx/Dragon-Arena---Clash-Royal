using System;
using System.Collections.Generic;

namespace DragonArena.V5
{
    public enum RewardJournalStatus { Committed, Duplicate, Rejected, Conflict, RecoveryRequired }

    // Opaque globally unique attempt ID assigned by the verified owner BEFORE
    // native Show. Never use UI token, context, timestamp or ad unit as ID.
    public sealed class RewardAttempt
    {
        public string Id {get;}
        public string Profile {get;}
        public string Placement {get;}
        public AdReward Reward {get;}
        public string CommandId=>"reward:"+Id;
        public RewardAttempt(string id,string profile,string placement,AdReward reward)
        {
            if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(profile)||
                string.IsNullOrWhiteSpace(placement)||!Enum.IsDefined(typeof(AdReward),reward)||reward==AdReward.None)
                throw new ArgumentException("Invalid reward attempt.");
            Id=id;Profile=profile;Placement=placement;Reward=reward;
        }
        public bool Same(RewardAttempt a)=>a!=null&&Id==a.Id&&Profile==a.Profile&&Placement==a.Placement&&Reward==a.Reward;
        public EconomyCommand Command(long revision)
        {
            switch(Reward)
            {
                case AdReward.Coins:return new EconomyCommand(Profile,CommandId,revision,EconomyOperation.EarnCoins);
                case AdReward.ExtraSpin:return new EconomyCommand(Profile,CommandId,revision,EconomyOperation.EarnExtraSpin);
                case AdReward.ZoomOut:return Booster(revision,HudBooster.ZoomOut);
                case AdReward.Magnet:return Booster(revision,HudBooster.Magnet);
                case AdReward.ScoreDouble:return Booster(revision,HudBooster.ScoreDouble);
                case AdReward.Speed:return Booster(revision,HudBooster.Speed);
                default:throw new InvalidOperationException();
            }
        }
        private EconomyCommand Booster(long r,HudBooster kind)=>
            new EconomyCommand(Profile,CommandId,r,EconomyOperation.EarnBooster,booster:kind);
    }

    // Returned only by an actual trusted SDK/SSV verification owner. This
    // object alone is not cryptographic evidence. EventId must be globally
    // namespaced by provider/environment; never derive from reward amount.
    public sealed class VerifiedEarnedEvent
    {
        public RewardAttempt Attempt {get;}
        public string EventId {get;}
        public VerifiedEarnedEvent(RewardAttempt attempt,string eventId)
        {
            if(attempt==null||string.IsNullOrWhiteSpace(eventId))throw new ArgumentException("Invalid earned evidence.");
            Attempt=attempt;EventId=eventId;
        }
    }
    public interface IRewardProofVerifier
    {
        // Validate actual earned callback or signed SSV, approved placement,
        // attempt, original profile, reward mapping and provider environment.
        // Must never accept load, impression, dismissal, failure or UI claim.
        bool TryVerify(string opaqueProof,out VerifiedEarnedEvent earned);
    }
    public sealed class RewardJournalEntry
    {
        public RewardAttempt Attempt {get;}
        public string EventId {get;}
        public RewardJournalEntry(RewardAttempt attempt,string eventId=null)
        {
            if(attempt==null||(eventId!=null&&string.IsNullOrWhiteSpace(eventId)))
                throw new ArgumentException("Invalid journal entry.");
            Attempt=attempt;EventId=eventId;
        }
    }

    // Immutable global journal across ALL profiles of the authority domain.
    // No wallet or grant state. Never delete earned records on dismissal.
    public sealed class RewardJournalState
    {
        private readonly Dictionary<string,RewardJournalEntry> entries=new Dictionary<string,RewardJournalEntry>(StringComparer.Ordinal);
        private readonly HashSet<string> events=new HashSet<string>(StringComparer.Ordinal);
        public long Revision {get;}
        public RewardJournalState(long revision,IEnumerable<RewardJournalEntry> history)
        {
            if(revision<0||history==null)throw new ArgumentException("Invalid reward journal.");
            Revision=revision;
            foreach(var e in history)
            {
                if(e==null||entries.ContainsKey(e.Attempt.Id)||(e.EventId!=null&&!events.Add(e.EventId)))
                    throw new ArgumentException("Duplicate reward journal identity.");
                entries.Add(e.Attempt.Id,e);
            }
        }
        public bool TryGet(string id,out RewardJournalEntry e){e=null;return id!=null&&entries.TryGetValue(id,out e);}
        public bool HasEvent(string id)=>id!=null&&events.Contains(id);
        public RewardJournalEntry[] CopyEntries(){var copy=new RewardJournalEntry[entries.Count];entries.Values.CopyTo(copy,0);return copy;}
    }
    public interface IRewardJournalStore
    {
        // Verified durable global read; no blank fallback. CAS must be
        // serialized across all profiles/writers. Unknown requires recovery.
        RewardJournalState Read();
        SaveOutcome TryCommit(RewardJournalState expected,RewardJournalState candidate);
    }
    public sealed class RewardJournal
    {
        private readonly IRewardJournalStore store;
        private readonly IRewardProofVerifier verifier;
        private readonly object gate=new object();
        private bool recovery,busy;
        public RewardJournal(IRewardJournalStore store,IRewardProofVerifier verifier)
        {this.store=store??throw new ArgumentNullException(nameof(store));this.verifier=verifier??throw new ArgumentNullException(nameof(verifier));}
        private RewardJournalStatus Block(){recovery=true;return RewardJournalStatus.RecoveryRequired;}
        public bool Recover()
        {
            lock(gate)
            {
                if(busy)return false;busy=true;
                try{recovery=store.Read()==null;return !recovery;}
                catch(Exception){recovery=true;return false;}
                finally{busy=false;}
            }
        }
        private RewardJournalStatus Commit(RewardJournalState old,List<RewardJournalEntry> entries)
        {
            if(old.Revision==long.MaxValue)return RewardJournalStatus.Rejected;
            switch(store.TryCommit(old,new RewardJournalState(old.Revision+1,entries)))
            {
                case SaveOutcome.Committed:return RewardJournalStatus.Committed;
                case SaveOutcome.Conflict:return RewardJournalStatus.Conflict;
                default:return Block();
            }
        }
        // Requires active V5-27 reservation. Owner must finish durable
        // registration BEFORE actual Show. Duplicate never authorizes
        // re-show: ambiguous registration reconciles by retiring the ad.
        public RewardJournalStatus Register(AdsLifecycle ads,AdTicket ticket,long ownerContext,RewardAttempt attempt)
        {
            lock(gate)
            {
                if(recovery||busy)return RewardJournalStatus.RecoveryRequired;
                if(ads==null||ticket==null||attempt==null||!ads.FullscreenReserved||
                    !ReferenceEquals(ads.Pending,ticket)||ticket.Format!=AdFormat.Rewarded||
                    ticket.Context!=ownerContext||ticket.Reward!=attempt.Reward||
                    !ads.TryClaimRewardRegistration(ticket))return RewardJournalStatus.Rejected;
                busy=true;
                try
                {
                    var old=store.Read();if(old==null)return Block();
                    if(old.TryGet(attempt.Id,out var prior))
                        return prior.Attempt.Same(attempt)?RewardJournalStatus.Duplicate:RewardJournalStatus.Rejected;
                    var entries=new List<RewardJournalEntry>(old.CopyEntries()){new RewardJournalEntry(attempt)};
                    return Commit(old,entries);
                }
                catch(Exception){return Block();}
                finally{busy=false;}
            }
        }
        // Independent of fullscreen close and current UI/profile. Accept
        // delayed verified proof only for original persisted attempt.
        public RewardJournalStatus RecordEarned(string opaqueProof)
        {
            lock(gate)
            {
                if(recovery||busy)return RewardJournalStatus.RecoveryRequired;
                if(string.IsNullOrWhiteSpace(opaqueProof))return RewardJournalStatus.Rejected;
                busy=true;
                try
                {
                    if(!verifier.TryVerify(opaqueProof,out var earned)||earned==null)return RewardJournalStatus.Rejected;
                    var old=store.Read();if(old==null)return Block();
                    if(!old.TryGet(earned.Attempt.Id,out var prior)||!prior.Attempt.Same(earned.Attempt))
                        return RewardJournalStatus.Rejected;
                    if(prior.EventId!=null)return prior.EventId==earned.EventId?RewardJournalStatus.Duplicate:RewardJournalStatus.Rejected;
                    if(old.HasEvent(earned.EventId))return RewardJournalStatus.Rejected;
                    var entries=new List<RewardJournalEntry>(old.CopyEntries());
                    entries.Remove(prior);entries.Add(new RewardJournalEntry(prior.Attempt,earned.EventId));
                    return Commit(old,entries);
                }
                catch(Exception){return Block();}
                finally{busy=false;}
            }
        }
        // Read only. If store is unhealthy, no new reward authority.
        public bool TryCommand(string attemptId,string profile,long revision,out EconomyCommand command)
        {
            command=null;
            lock(gate)
            {
                if(recovery||busy||revision<0)return false;busy=true;
                try
                {
                    var state=store.Read();if(state==null){Block();return false;}
                    if(!state.TryGet(attemptId,out var entry)||entry.EventId==null||entry.Attempt.Profile!=profile)return false;
                    command=entry.Attempt.Command(revision);return true;
                }
                catch(Exception){Block();return false;}
                finally{busy=false;}
            }
        }
        public bool TryEvidence(EconomyCommand command,out string eventId)
        {
            eventId=null;
            lock(gate)
            {
                if(recovery||busy||command==null||!command.Id.StartsWith("reward:",StringComparison.Ordinal))return false;
                busy=true;
                try
                {
                    var state=store.Read();if(state==null){Block();throw new InvalidOperationException("Reward journal unavailable.");}
                    if(!state.TryGet(command.Id.Substring(7),out var entry)||entry.EventId==null||
                        !entry.Attempt.Command(command.ExpectedRevision).SameIntent(command))return false;
                    eventId=entry.EventId;return true;
                }
                catch(Exception){Block();throw;}
                finally{busy=false;}
            }
        }
    }
    // Install this as the ONLY earned-event source for V5-26. Other original
    // evidence methods remain unchanged. Never fall back to direct SDK grant.
    public sealed class RewardEconomyEvidence : IEconomyEvidence
    {
        private readonly RewardJournal journal;
        private readonly IEconomyEvidence original;
        public RewardEconomyEvidence(RewardJournal journal,IEconomyEvidence original)
        {this.journal=journal??throw new ArgumentNullException(nameof(journal));this.original=original??throw new ArgumentNullException(nameof(original));}
        public bool TryEarned(EconomyCommand c,out string id)=>journal.TryEvidence(c,out id);
        public bool CanConsumeBooster(EconomyCommand c,EconomyState s)=>original.CanConsumeBooster(c,s);
        public bool TryWheel(EconomyCommand c,EconomyState s,out int slot,out long unix)=>original.TryWheel(c,s,out slot,out unix);
        public bool TryMatch(EconomyCommand c,out MatchAward award)=>original.TryMatch(c,out award);
    }
}
