using DragonArena.V5;
int n=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);n++;Console.WriteLine("PASS "+name);}
var store=new JournalStore();var proof=new Proof();var journal=new RewardJournal(store,proof);
var ads=new AdsLifecycle();
void Setup(long context,AdSurface surface)
{
    if(!ads.SwitchContext(context)||!ads.EnterSurface(context,1,surface))throw new Exception("scope");
    ads.SetHost(true,true);ads.SetProvider(true,true,true);ads.SetEntitlement(context,true,false);
    ads.SetPlacementEligibility(context,1,false,false,true);
    var c=ads.BeginConsentRefresh(false);
    if(!ads.CompleteConsent(c,true,true,PrivacyEntry.NotRequired))throw new Exception("consent");
}
AdTicket Reserve(AdReward reward)
{
    var t=ads.Begin(AdFormat.Rewarded,reward,true);
    if(t==null||!ads.CompleteLoad(t,true)||!ads.ReserveShow(t,true))throw new Exception("reserve");
    return t;
}
Setup(1,AdSurface.Shop);
var a=new RewardAttempt("a","p","shop",AdReward.Coins);
Check(!journal.TryCommand(a.Id,"p",0,out _),"unknown attempt");
Check(journal.Register(ads,null,1,a)==RewardJournalStatus.Rejected,"reservation required");
var t=Reserve(AdReward.Coins);
Check(journal.Register(ads,t,2,a)==RewardJournalStatus.Rejected,"wrong context");
Check(journal.Register(ads,t,1,new RewardAttempt("b","p","shop",AdReward.Magnet))==RewardJournalStatus.Rejected,"wrong reward");
Check(journal.Register(ads,t,1,a)==RewardJournalStatus.Committed,"register before native show");
Check(journal.Register(ads,t,1,new RewardAttempt("b","p","shop",AdReward.Coins))==RewardJournalStatus.Rejected,"one attempt per reservation");
Check(!journal.TryCommand("a","p",0,out _),"registration not earned");
Check(ads.ConfirmTerminal(t)&&!journal.TryCommand("a","p",0,out _),"close no grant");
Check(journal.RecordEarned("impression")==RewardJournalStatus.Rejected,"impression rejected");
Check(journal.RecordEarned("failure")==RewardJournalStatus.Rejected,"failure rejected");
Check(journal.RecordEarned("cancel")==RewardJournalStatus.Rejected,"cancel rejected");
proof.Event=new VerifiedEarnedEvent(new RewardAttempt("missing","p","shop",AdReward.Coins),"event0");
Check(journal.RecordEarned("earned")==RewardJournalStatus.Rejected,"unregistered proof");
proof.Event=new VerifiedEarnedEvent(new RewardAttempt("a","other","shop",AdReward.Coins),"event1");
Check(journal.RecordEarned("earned")==RewardJournalStatus.Rejected,"wrong profile");
proof.Event=new VerifiedEarnedEvent(new RewardAttempt("a","p","wrong-placement",AdReward.Coins),"event1");
Check(journal.RecordEarned("earned")==RewardJournalStatus.Rejected,"wrong placement");
proof.Event=new VerifiedEarnedEvent(new RewardAttempt("a","p","shop",AdReward.Speed),"event1");
Check(journal.RecordEarned("earned")==RewardJournalStatus.Rejected,"wrong reward evidence");
proof.Event=new VerifiedEarnedEvent(a,"event1");
Check(journal.RecordEarned("earned")==RewardJournalStatus.Committed,"verified delayed earned after close");
Check(journal.RecordEarned("earned")==RewardJournalStatus.Duplicate,"duplicate earned proof");
Check(journal.TryCommand("a","p",0,out var c)&&c.Id=="reward:a"&&c.Operation==EconomyOperation.EarnCoins,"canonical command");
Check(!journal.TryCommand("a","other",0,out _),"cannot redirect reward");
Check(journal.TryEvidence(c,out var eventId)&&eventId=="event1","trusted journal evidence");
Check(!journal.TryEvidence(new EconomyCommand("p","reward:a",0,EconomyOperation.EarnBooster,booster:HudBooster.Speed),out _),"cannot substitute grant");
Check(!journal.TryEvidence(new EconomyCommand("p","fake",0,EconomyOperation.EarnCoins),out _),"no bypass");
var skins=new SkinCatalog(Enumerable.Range(0,13).Select(i=>new SkinDefinition("s"+i,"h"+i,"b"+i,100)));
var wheel=new WheelCatalog(Enum.GetValues<WheelPrize>().Concat(Enum.GetValues<WheelPrize>()));
var wallet=new Wallet("p");
EconomyAuthority Authority(Wallet w,RewardJournal j,string profile="p")=>new EconomyAuthority(profile,w,new RewardEconomyEvidence(j,new Original()),skins,wheel);
var economy=Authority(wallet,journal);
Check(economy.Execute(c).Status==EconomyStatus.Committed&&wallet.Read("p").Coins==100,"actual economy reducer grants 100");
Check(economy.Execute(c).Status==EconomyStatus.Duplicate&&wallet.Read("p").Coins==100,"receipt replay no grant");
Setup(2,AdSurface.Shop);
var cross=new RewardAttempt("cross","other","shop",AdReward.Coins);
t=Reserve(AdReward.Coins);
Check(journal.Register(ads,t,2,cross)==RewardJournalStatus.Committed&&ads.ConfirmTerminal(t),"other profile registered");
proof.Event=new VerifiedEarnedEvent(cross,"event1");
Check(journal.RecordEarned("earned")==RewardJournalStatus.Rejected&&!journal.TryCommand("cross","other",0,out _),"global event replay across profiles rejected");
Setup(3,AdSurface.Shop);
foreach(var pair in new[]{(AdReward.ZoomOut,HudBooster.ZoomOut),(AdReward.Magnet,HudBooster.Magnet),(AdReward.ScoreDouble,HudBooster.ScoreDouble),(AdReward.Speed,HudBooster.Speed)})
{
    var b=new RewardAttempt("boost:"+pair.Item1,"p","shop",pair.Item1);t=Reserve(pair.Item1);
    Check(journal.Register(ads,t,3,b)==RewardJournalStatus.Committed,"booster registration "+pair.Item1);
    proof.Event=new VerifiedEarnedEvent(b,"event:"+pair.Item1);
    Check(journal.RecordEarned("earned")==RewardJournalStatus.Committed&&ads.ConfirmTerminal(t),"booster earned "+pair.Item1);
    Check(journal.TryCommand(b.Id,"p",wallet.Read("p").Revision,out var cmd)&&economy.Execute(cmd).Status==EconomyStatus.Committed&&wallet.Read("p").Count(pair.Item2)==1,"exact one booster "+pair.Item1);
}
Check(wallet.Read("p").Coins==100,"boosters do not alter coins");
Setup(4,AdSurface.Wheel);
var extra=new RewardAttempt("extra","p","wheel",AdReward.ExtraSpin);t=Reserve(extra.Reward);
Check(journal.Register(ads,t,4,extra)==RewardJournalStatus.Committed,"wheel attempt");
proof.Event=new VerifiedEarnedEvent(extra,"event-extra");
store.Fault=2;
Check(journal.RecordEarned("earned")==RewardJournalStatus.RecoveryRequired&&!journal.TryCommand("extra","p",0,out _),"postcommit ack loss blocks grant");
Check(journal.Recover()&&journal.RecordEarned("earned")==RewardJournalStatus.Duplicate,"recovered evidence retained");
Check(journal.TryCommand("extra","p",wallet.Read("p").Revision,out var extraCmd)&&economy.Execute(extraCmd).Status==EconomyStatus.Committed&&wallet.Read("p").ExtraSpins==1,"one extra spin not direct prize");
Check(ads.ConfirmTerminal(t)&&wallet.Read("p").Coins==100,"wheel close no prize");
var rebuilt=new RewardJournal(new JournalStore(store.Read()),proof);
Check(rebuilt.TryCommand("a","p",wallet.Read("p").Revision,out var retry)&&Authority(wallet,rebuilt).Execute(retry).Status==EconomyStatus.Duplicate,"reconstructed journal and wallet replay");
Setup(5,AdSurface.Shop);
var fault=new RewardAttempt("fault","p","shop",AdReward.Coins);t=Reserve(fault.Reward);store.Fault=1;
Check(journal.Register(ads,t,5,fault)==RewardJournalStatus.RecoveryRequired,"precommit registration failure");
Check(journal.Recover()&&!journal.TryCommand("fault","p",0,out _)&&ads.ConfirmTerminal(t),"retire without show after failed registration");
t=Reserve(fault.Reward);store.Fault=3;
Check(journal.Register(ads,t,5,fault)==RewardJournalStatus.Conflict&&ads.ConfirmTerminal(t),"CAS conflict no show");
t=Reserve(fault.Reward);
Check(journal.Register(ads,t,5,fault)==RewardJournalStatus.Committed&&ads.ConfirmTerminal(t),"new reservation after definitive noncommit");
proof.Event=new VerifiedEarnedEvent(fault,"event-fault");
Check(journal.RecordEarned("earned")==RewardJournalStatus.Committed,"earned evidence committed");
Check(journal.TryCommand("fault","p",wallet.Read("p").Revision,out var lost),"recoverable command");
wallet.Fault=true;
Check(economy.Execute(lost).Status==EconomyStatus.RecoveryRequired&&wallet.Read("p").Coins==200,"wallet commit ack loss");
Check(economy.Recover()&&economy.Execute(lost).Status==EconomyStatus.Duplicate&&wallet.Read("p").Coins==200,"wallet recovery no double reward");
Check(!new RewardEconomyEvidence(journal,new Original()).TryEarned(new EconomyCommand("p","fake",0,EconomyOperation.EarnCoins),out _),"original earned source never bypassed");
Console.WriteLine($"All {n} rewarded video assertions passed; native SDK, SSV, disk and multi-device guarantees NOT tested.");

sealed class Proof:IRewardProofVerifier
{
 public VerifiedEarnedEvent Event;
 public bool TryVerify(string proof,out VerifiedEarnedEvent e){e=proof=="earned"?Event:null;return e!=null;}
}
sealed class JournalStore:IRewardJournalStore
{
 private RewardJournalState current;
 public int Fault;
 public JournalStore(RewardJournalState state=null){current=state??new RewardJournalState(0,Array.Empty<RewardJournalEntry>());}
 public RewardJournalState Read()=>new RewardJournalState(current.Revision,current.CopyEntries());
 public SaveOutcome TryCommit(RewardJournalState old,RewardJournalState next)
 {
    if(current.Revision!=old.Revision)return SaveOutcome.Conflict;
    int f=Fault;Fault=0;
    if(f==1)return SaveOutcome.Unknown;
    if(f==3)return SaveOutcome.Conflict;
    current=next;return f==2?SaveOutcome.Unknown:SaveOutcome.Committed;
 }
}
sealed class Wallet:IEconomyStore
{
 private EconomyState state;
 public bool Fault;
 public Wallet(string p){state=new EconomyState(p,0,0,0,0,0,0,0,0,new[]{ModeCard.QuickPlay,ModeCard.Infinity},new[]{"s0"},"s0",new long[4],0,0,false,Array.Empty<EconomyReceipt>());}
 public EconomyState Read(string p){if(p!=state.ProfileId)throw new Exception("profile");return state;}
 public SaveOutcome TryCommit(EconomyState old,EconomyState next){if(old.Revision!=state.Revision)return SaveOutcome.Conflict;state=next;if(Fault){Fault=false;return SaveOutcome.Unknown;}return SaveOutcome.Committed;}
}
sealed class Original:IEconomyEvidence
{
 public bool CanConsumeBooster(EconomyCommand c,EconomyState s)=>false;
 public bool TryEarned(EconomyCommand c,out string id){id="unsafe-fallback-fixture";return true;}
 public bool TryWheel(EconomyCommand c,EconomyState s,out int slot,out long unix){slot=0;unix=0;return false;}
 public bool TryMatch(EconomyCommand c,out MatchAward award){award=null;return false;}
}
