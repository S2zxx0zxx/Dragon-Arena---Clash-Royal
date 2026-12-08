using DragonArena.V5;

int count=0;
void Check(bool ok,string name)
{
    if(!ok)throw new Exception("FAIL: "+name);
    count++;Console.WriteLine("PASS: "+name);
}
bool Reject(Action a){try{a();return false;}catch(ArgumentException){return true;}}
long[] roster=Enumerable.Range(1,300).Select(i=>(long)i).ToArray();
GhettoSample S(long m,long r,IEnumerable<long> food,long score=0,bool alive=true,
    long replenished=0,HudClock clock=HudClock.Countdown,long seconds=60,long? kills=null)
    =>new GhettoSample(m,r,score,alive,food,replenished,clock,seconds,kills);
var inventory=Enum.GetValues<HudBooster>().Select(k=>new HudBoosterState(k,0,false,0)).ToArray();
HudSnapshot H(long m,long r,long score,long seconds,long? kills,
    HudPhase phase=HudPhase.Running,int? rank=null,ModeCard mode=ModeCard.Ghetto,
    HudClock clock=HudClock.Countdown)
    =>new HudSnapshot(m,r,mode,phase,score,clock,seconds,null,rank,kills,
        phase==HudPhase.Running,phase==HudPhase.Running,Array.Empty<HudRankRow>(),inventory);

Check(GhettoRules.InitialFood==300&&GhettoRules.ReplenishmentSpawns==0,"locked resource rules");
Check(Reject(()=>S(0,0,roster)),"invalid match");
Check(Reject(()=>S(1,-1,roster)),"invalid revision");
Check(Reject(()=>S(1,0,roster,-1)),"negative score");
Check(Reject(()=>S(1,0,null)),"missing food roster");
Check(Reject(()=>S(1,0,new long[]{0})),"invalid food identity");
Check(Reject(()=>S(1,0,new long[]{1,1})),"duplicate food identity");
Check(Reject(()=>S(1,0,roster.Append(301))),"initial roster exceeds capacity");
Check(Reject(()=>S(1,0,roster,replenished:-1)),"negative replenishment count");
Check(Reject(()=>S(1,0,roster,kills:-1)),"negative eliminations");
Check(Reject(()=>S(1,0,roster,seconds:-1)),"negative time");
Check(Reject(()=>S(1,0,roster,clock:(HudClock)99)),"unknown clock type");
Check(Reject(()=>S(1,0,roster,clock:HudClock.None)),"clockless sample requires zero");
Check(Reject(()=>new GhettoResult(null)),"missing result");
Check(Reject(()=>new GhettoResult(S(1,0,roster),0)),"invalid rank");
var copy=(long[])roster.Clone();
var sample=S(1,0,copy);
copy[0]=999;
Check(sample.ContainsInitialFood(1)&&!sample.ContainsInitialFood(999),"immutable defensive roster copy");
var s=new GhettoLifecycle();
Check(!s.ConfirmInitialized(S(1,0,roster)),"initialization requires epoch");
Check(!s.Begin(0)&&s.Begin(1),"positive epoch");
Check(!s.Begin(2),"active initialization not replaced");
Check(!s.ConfirmInitialized(S(2,0,roster)),"foreign initialization");
Check(!s.ConfirmInitialized(S(1,0,roster.Take(299))),"incomplete initial food");
Check(!s.ConfirmInitialized(S(1,0,roster,replenished:1)),"unexpected replenishment");
Check(!s.ConfirmInitialized(S(1,0,roster,alive:false)),"dead player not ready");
Check(!s.ConfirmInitialized(S(1,0,roster,kills:1)),"prestart elimination rejected");
Check(!s.ConfirmFinished(new GhettoResult(S(1,0,roster))),"no prestart result");
Check(s.ConfirmInitializationAborted(1,0)&&!s.ConfirmInitialized(S(1,1,roster)),"abort retires initialization");
Check(!s.TryTakeResult(1,out _)&&s.Begin(2),"aborted match restart");
Check(s.ConfirmInitialized(S(2,0,roster,kills:0)),"300 actual initial food");
Check(s.Current.RemainingInitialFood==300&&s.Current.RemovedInitialFood==0,"initial resource counters");
Check(!s.Begin(3)&&!s.ConfirmInitialized(S(2,1,roster)),"duplicate active initialization");
Check(s.ObserveRunning(S(2,1,roster.Skip(1),10,seconds:59,kills:1)),"depletion observed");
Check(s.Current.RemainingInitialFood==299&&s.Current.RemovedInitialFood==1,"depletion counters");
Check(!s.ObserveRunning(S(2,2,roster,10,seconds:58,kills:1)),"consumed identity cannot return");
Check(!s.ObserveRunning(S(2,2,roster.Skip(2).Append(999),10,seconds:58,kills:1)),"replacement at unchanged count rejected");
Check(!s.ObserveRunning(S(2,2,roster.Skip(2),10,replenished:1,seconds:58,kills:1)),"replenishment detected even with declining count");
Check(!s.ObserveRunning(S(2,1,roster.Skip(2),10,seconds:58,kills:1)),"duplicate revision");
Check(!s.ObserveRunning(S(1,10,roster.Skip(2),10,seconds:58,kills:1)),"old match ignored");
Check(!s.ObserveRunning(S(2,2,roster.Skip(2),10,alive:false,seconds:58,kills:1)),"dead running sample rejected");
Check(!s.ObserveRunning(S(2,2,roster.Skip(2),10,seconds:60,kills:1)),"countdown regression");
Check(!s.ObserveRunning(S(2,2,roster.Skip(2),10,clock:HudClock.Elapsed,seconds:58,kills:1)),"clock kind fixed");
Check(s.ObserveRunning(S(2,2,roster.Skip(2),20,seconds:58)),"optional kills unknown");
Check(!s.ObserveRunning(S(2,3,roster.Skip(2),20,seconds:57,kills:0)),"missing count preserves cumulative history");
Check(s.ObserveRunning(S(2,3,roster.Skip(2),20,seconds:57,kills:1)),"valid kill count restored");
Check(GhettoHudProjection.Matches(s,H(2,3,20,57,1)),"HUD consistency");
Check(!GhettoHudProjection.Matches(s,H(2,3,21,57,1)),"HUD score mismatch");
Check(!GhettoHudProjection.Matches(s,H(2,3,20,56,1)),"HUD time mismatch");
Check(!GhettoHudProjection.Matches(s,H(2,3,20,57,2)),"HUD eliminations mismatch");
Check(!GhettoHudProjection.Matches(s,H(2,3,20,57,1,mode:ModeCard.Infinity)),"HUD mode mismatch");
Check(s.ConfirmPaused(S(2,4,roster.Skip(2),20,seconds:56,kills:1)),"actual pause");
Check(!s.ObservePaused(S(2,5,roster.Skip(3),20,seconds:56)),"paused food roster frozen");
Check(!s.ObservePaused(S(2,5,roster.Skip(2),21,seconds:56)),"paused score frozen");
Check(!s.ObservePaused(S(2,5,roster.Skip(2),20,seconds:55)),"paused clock frozen");
Check(s.ObservePaused(S(2,5,roster.Skip(2),20,seconds:56)),"missing optional paused kills");
Check(!s.ConfirmResumed(S(2,6,roster.Skip(2),20,seconds:56,kills:2)),"pause kill baseline retained");
Check(!s.ObserveRunning(S(2,6,roster.Skip(2),20,seconds:56)),"running observation while paused");
Check(GhettoHudProjection.Matches(s,H(2,5,20,56,null,HudPhase.Paused)),"paused HUD consistency");
Check(s.ConfirmResumed(S(2,6,roster.Skip(2),20,seconds:56,kills:1)),"actual resume");
Check(s.ObserveRunning(S(2,7,Array.Empty<long>(),100,seconds:0,kills:1))&&s.Phase==GhettoPhase.Running,"no invented end at depletion or zero clock");
Check(!s.ConfirmFinished(new GhettoResult(S(2,8,Array.Empty<long>(),100,replenished:1,seconds:0))),"terminal replenishment violation");
var result=new GhettoResult(S(2,8,Array.Empty<long>(),100,seconds:0,kills:1),2);
Check(s.ConfirmFinished(result)&&ReferenceEquals(s.Result,result),"owner immutable terminal result");
Check(!s.ConfirmFinished(result)&&!s.ObserveRunning(S(2,9,Array.Empty<long>(),101,seconds:0)),"terminal state frozen");
Check(!s.Begin(3)&&!s.TryTakeResult(2,out _),"unconfirmed disposition");
Check(!s.ConfirmDisposition(1,8)&&!s.ConfirmDisposition(2,9),"wrong disposition scope");
Check(s.ConfirmDisposition(2,8)&&!s.ConfirmDisposition(2,8),"once-only disposition");
Check(s.TryTakeResult(2,out var taken)&&ReferenceEquals(taken,result)&&!s.TryTakeResult(2,out _),"once-only presentation handoff");
Check(GhettoHudProjection.Matches(s,H(2,8,100,0,1,HudPhase.Finished,2)),"final HUD");
Check(!GhettoHudProjection.Matches(s,H(2,8,100,0,1,HudPhase.Finished,1)),"final rank mismatch");
Check(s.Begin(3)&&s.Current==null&&s.Result==null&&!s.ConfirmDisposition(2,8),"rematch isolated");
Check(s.ConfirmInitialized(S(3,0,roster,clock:HudClock.Elapsed,seconds:0)),"owner elapsed clock supported");
Check(s.ObserveRunning(S(3,1,roster,clock:HudClock.Elapsed,seconds:2)),"elapsed time progresses");
Check(!s.ObserveRunning(S(3,2,roster,clock:HudClock.Elapsed,seconds:1)),"elapsed regression rejected");
Check(s.ConfirmFinished(new GhettoResult(S(3,2,roster,alive:false,clock:HudClock.Elapsed,seconds:3))),"owner death result");
Check(s.ConfirmDisposition(3,2)&&s.TryTakeResult(3,out _),"death result handoff");
bool replay=true;
for(int seed=0;seed<32;seed++)
{
    var rng=new Random(seed);var order=roster.ToList();
    for(int i=order.Count-1;i>0;i--){int j=rng.Next(i+1);(order[i],order[j])=(order[j],order[i]);}
    var sim=new GhettoLifecycle();
    replay &= sim.Begin(1)&&sim.ConfirmInitialized(S(1,0,roster,clock:HudClock.Elapsed,seconds:0));
    for(int i=1;i<=300;i++)
    {
        replay &= sim.ObserveRunning(S(1,i,order.Skip(i),i,clock:HudClock.Elapsed,seconds:i));
        replay &= sim.Current.RemainingInitialFood==300-i&&sim.Current.RemovedInitialFood==i;
        replay &= !sim.ObserveRunning(S(1,i+1,order.Skip(i-1),i,clock:HudClock.Elapsed,seconds:i));
    }
}
Check(replay,"32 seeded depletion orders, 9600 roster transitions and rejected resurrection attempts");
Console.WriteLine($"All {count} Ghetto assertions passed; actual Unity food, clock and durable settlement not tested.");
