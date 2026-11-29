using DragonArena.V5;

int count=0;
void Check(bool ok,string name)
{
    if(!ok)throw new Exception("FAIL: "+name);
    count++;Console.WriteLine("PASS: "+name);
}
bool Reject(Action a){try{a();return false;}catch(ArgumentException){return true;}}
BossSample S(long m,long r,int body=100,long food=0,long score=0,
    bool alive=true,HudClock clock=HudClock.Countdown,long seconds=90,
    long? kills=null,long? growth=null)
    =>new BossSample(m,r,score,body,alive,food,clock,seconds,kills,growth);
var inventory=Enum.GetValues<HudBooster>().Select(k=>new HudBoosterState(k,0,false,0)).ToArray();
HudSnapshot H(long m,long r,long score,long seconds,long? kills,
    HudPhase phase=HudPhase.Running,int? rank=null,
    ModeCard mode=ModeCard.BossHunt,HudClock clock=HudClock.Countdown)
    =>new HudSnapshot(m,r,mode,phase,score,clock,seconds,null,rank,kills,
        phase==HudPhase.Running,phase==HudPhase.Running,Array.Empty<HudRankRow>(),inventory);

// Synthetic durations and growth amounts are fixtures, not calibrated rules.
Check(BossHuntRules.ValidSetup(100,0),"locked setup");
Check(!BossHuntRules.ValidSetup(99,0)&&!BossHuntRules.ValidSetup(101,0),"incorrect body count");
Check(!BossHuntRules.ValidSetup(100,1),"ordinary food disallowed");
Check(Reject(()=>S(0,0)),"invalid epoch");
Check(Reject(()=>S(1,-1)),"invalid revision");
Check(Reject(()=>S(1,0,body:-1)),"negative body count");
Check(Reject(()=>S(1,0,food:-1)),"negative spawn counter");
Check(Reject(()=>S(1,0,score:-1)),"negative score");
Check(Reject(()=>S(1,0,kills:-1)),"negative eliminations");
Check(Reject(()=>S(1,0,growth:-1)),"negative growth");
Check(Reject(()=>S(1,0,seconds:-1)),"negative clock");
Check(Reject(()=>S(1,0,clock:(HudClock)99)),"invalid clock type");
Check(Reject(()=>S(1,0,clock:HudClock.None)),"clockless projection requires zero seconds");
Check(Reject(()=>new BossResult(null)),"missing result");
Check(Reject(()=>new BossResult(S(1,0),0)),"invalid rank");

var s=new BossHuntLifecycle();
Check(!s.ConfirmInitialized(S(1,0)),"initialization requires epoch");
Check(!s.Begin(0)&&s.Begin(1),"positive match epoch");
Check(!s.Begin(2),"active initialization not replaced");
Check(!s.ConfirmInitialized(S(2,0)),"foreign initialization");
Check(!s.ConfirmInitialized(S(1,0,body:99)),"partial body initialization");
Check(!s.ConfirmInitialized(S(1,0,food:1)),"initial food violation");
Check(!s.ConfirmInitialized(S(1,0,alive:false)),"dead player cannot initialize");
Check(!s.ConfirmInitialized(S(1,0,kills:1)),"no prestart elimination");
Check(!s.ConfirmInitialized(S(1,0,growth:1)),"no prestart growth credit");
Check(!s.ConfirmFinished(new BossResult(S(1,0))),"no prestart result");
Check(s.ConfirmInitializationAborted(1,0)&&!s.ConfirmInitialized(S(1,1)),"aborted initialization retired");
Check(!s.TryTakeResult(1,out _)&&s.Begin(2),"no aborted result and restart");
Check(s.ConfirmInitialized(S(2,0,kills:0,growth:0)),"actual initialized sample");
Check(!s.Begin(3)&&!s.ConfirmInitialized(S(2,1)),"duplicate active initialization");
Check(!s.ObserveRunning(S(2,1,food:1)),"reject ordinary food spawn during match");
Check(s.ObserveRunning(S(2,1,body:107,score:15,seconds:89,kills:1,growth:7)),"observed elimination growth");
Check(s.ObserveRunning(S(2,2,body:104,score:15,seconds:88,kills:1,growth:7)),"net body count may decrease");
Check(s.ObserveRunning(S(2,3,body:114,score:20,seconds:87,kills:2,growth:17)),"variable credited growth allowed");
Check(!s.ObserveRunning(S(2,4,body:114,seconds:86,kills:1,growth:17)),"kill regression rejected");
Check(!s.ObserveRunning(S(2,4,body:114,seconds:86,kills:2,growth:16)),"growth regression rejected");
Check(!s.ObserveRunning(S(2,4,body:114,seconds:88)),"countdown cannot increase");
Check(!s.ObserveRunning(S(2,4,body:114,clock:HudClock.Elapsed,seconds:88)),"clock type cannot silently change");
Check(!s.ObserveRunning(S(2,4,body:114,seconds:86,alive:false)),"dead running sample rejected");
Check(!s.ObserveRunning(S(1,4,body:114,seconds:86)),"stale match");
Check(!s.ObserveRunning(S(2,3,body:114,seconds:86)),"duplicate revision");
Check(s.ObserveRunning(S(2,4,body:114,score:20,seconds:86)),"optional growth unknown");
Check(!s.ObserveRunning(S(2,5,body:114,seconds:85,growth:16)),"missing metric does not erase cumulative history");
Check(s.ObserveRunning(S(2,5,body:114,score:20,seconds:85,kills:2,growth:17)),"valid totals restored");
Check(BossHudProjection.Matches(s,H(2,5,20,85,2)),"HUD consistency");
Check(!BossHudProjection.Matches(s,H(2,5,21,85,2)),"HUD score mismatch");
Check(!BossHudProjection.Matches(s,H(2,5,20,86,2)),"HUD clock mismatch");
Check(!BossHudProjection.Matches(s,H(2,5,20,85,1)),"HUD elimination mismatch");
Check(!BossHudProjection.Matches(s,H(2,5,20,85,2,mode:ModeCard.Infinity)),"HUD mode mismatch");
Check(s.ConfirmPaused(S(2,6,body:114,score:20,seconds:84,kills:2,growth:17)),"actual pause edge");
Check(!s.ObservePaused(S(2,7,body:115,score:20,seconds:84)),"paused body freeze");
Check(!s.ObservePaused(S(2,7,body:114,score:21,seconds:84)),"paused score freeze");
Check(!s.ObservePaused(S(2,7,body:114,score:20,seconds:83)),"paused clock freeze");
Check(s.ObservePaused(S(2,7,body:114,score:20,seconds:84)),"optional metric omission while paused");
Check(!s.ConfirmResumed(S(2,8,body:114,score:20,seconds:84,growth:18)),"pause baseline retains credited growth");
Check(!s.ObservePaused(S(2,8,body:114,score:20,seconds:84,kills:3)),"pause baseline retains kills");
Check(BossHudProjection.Matches(s,H(2,7,20,84,null,HudPhase.Paused)),"paused HUD shows unknown counter");
Check(s.ConfirmResumed(S(2,8,body:114,score:20,seconds:84,kills:2,growth:17)),"owner resumed");
Check(s.ObserveRunning(S(2,9,body:114,score:20,seconds:0,kills:2,growth:17))&&s.Phase==BossPhase.Running,"zero clock not automatic finish");
Check(!s.ConfirmFinished(new BossResult(S(2,10,body:114,food:1,score:20,seconds:0))),"terminal ordinary food violation");
var result=new BossResult(S(2,10,body:114,score:20,seconds:0,kills:2,growth:17),2);
Check(s.ConfirmFinished(result)&&ReferenceEquals(s.Result,result),"immutable owner result");
Check(!s.ObserveRunning(S(2,11,seconds:0))&&!s.ConfirmFinished(result),"terminal state cannot reopen");
Check(!s.Begin(3)&&!s.TryTakeResult(2,out _),"pending disposition");
Check(!s.ConfirmDisposition(1,10)&&!s.ConfirmDisposition(2,11),"wrong disposition scope");
Check(s.ConfirmDisposition(2,10)&&!s.ConfirmDisposition(2,10),"disposition once");
Check(s.TryTakeResult(2,out var taken)&&ReferenceEquals(taken,result)&&!s.TryTakeResult(2,out _),"one result handoff");
Check(BossHudProjection.Matches(s,H(2,10,20,0,2,HudPhase.Finished,2)),"finished HUD consistency");
Check(!BossHudProjection.Matches(s,H(2,10,20,0,2,HudPhase.Finished,1)),"rank mismatch");
Check(s.Begin(3)&&s.Result==null&&!s.ConfirmDisposition(2,10),"rematch isolates old match");
Check(s.ConfirmInitialized(S(3,0,clock:HudClock.Elapsed,seconds:0,kills:0,growth:0)),"owner elapsed clock supported");
Check(s.ObserveRunning(S(3,1,body:111,clock:HudClock.Elapsed,seconds:1,kills:1,growth:11)),"elapsed observation");
Check(!s.ObserveRunning(S(3,2,body:111,clock:HudClock.Elapsed,seconds:0)),"elapsed regression rejected");
Check(s.ConfirmFinished(new BossResult(S(3,2,body:0,alive:false,clock:HudClock.Elapsed,seconds:2,kills:1,growth:11))),"owner terminal death");
Check(s.ConfirmDisposition(3,2)&&s.TryTakeResult(3,out _),"death result handoff");
bool replay=true;
var sim=new BossHuntLifecycle();
replay &= sim.Begin(1)&&sim.ConfirmInitialized(S(1,0,clock:HudClock.Elapsed,seconds:0,kills:0,growth:0));
for(int i=1;i<=10000;i++)
{
    long grow=3L*i;
    replay &= sim.ObserveRunning(S(1,i,body:100+2*i,score:i,clock:HudClock.Elapsed,seconds:i,kills:i,growth:grow));
}
Check(replay&&sim.Current.EliminationGrowthParts==30000&&sim.Current.BodyParts==20100,"10000 synthetic variable net-body growth observations");
Console.WriteLine($"All {count} Boss Hunt assertions passed; actual Unity gameplay, growth rules and durable settlement not tested.");
