using DragonArena.V5;

int count=0;
void Check(bool ok,string name)
{
    if(!ok)throw new Exception("FAIL: "+name);
    count++;Console.WriteLine("PASS: "+name);
}
bool Reject(Action a){try{a();return false;}catch(ArgumentException){return true;}}
InfinitySample S(long m,long r,long t=0,long score=0,int? bots=null,int? food=null,long? respawns=null,long? replenishments=null)
    =>new InfinitySample(m,r,t,score,bots,food,respawns,replenishments);
var inventory=Enum.GetValues<HudBooster>().Select(k=>new HudBoosterState(k,0,false,0)).ToArray();
HudSnapshot H(long m,long r,long t,long score,HudPhase phase=HudPhase.Running,
    ModeCard mode=ModeCard.Infinity,HudClock clock=HudClock.Elapsed)
    =>new HudSnapshot(m,r,mode,phase,score,clock,t,null,null,null,
        phase==HudPhase.Running,phase==HudPhase.Running,Array.Empty<HudRankRow>(),inventory);

Check(Reject(()=>S(0,0)),"invalid match");
Check(Reject(()=>S(1,-1)),"invalid revision");
Check(Reject(()=>S(1,0,-1)),"negative elapsed time");
Check(Reject(()=>S(1,0,0,-1)),"negative score");
Check(Reject(()=>S(1,0,bots:-1)),"negative bot count");
Check(Reject(()=>S(1,0,food:-1)),"negative food count");
Check(Reject(()=>S(1,0,respawns:-1)),"negative respawn count");
Check(Reject(()=>S(1,0,replenishments:-1)),"negative replenishment count");
Check(Reject(()=>new InfinityResult(null)),"missing result sample");
Check(Reject(()=>new InfinityResult(S(1,0),0)),"invalid rank");
Check(Reject(()=>new InfinityResult(S(1,0),eliminations:-1)),"invalid elimination count");
var s=new InfinityLifecycle();
Check(!s.ConfirmInitialized(S(1,0)),"no epoch no initialization");
Check(!s.Begin(0)&&s.Begin(1),"positive epoch");
Check(!s.Begin(2),"duplicate initialization blocked");
Check(!s.ConfirmInitialized(S(2,0)),"foreign initialization");
Check(!s.ConfirmFinished(new InfinityResult(S(1,0))),"cannot finish during initialization");
Check(s.ConfirmInitializationAborted(1,0),"owner confirmed cleanup");
Check(!s.ConfirmInitialized(S(1,1))&&!s.TryTakeResult(1,out _),"aborted match not resurrected");
Check(s.Begin(2)&&s.ConfirmInitialized(S(2,0)),"new match initialized");
Check(s.Current.LiveBots==null&&s.Current.LiveFood==null,"unknown population is not zero");
Check(!s.Begin(3)&&!s.ConfirmInitialized(S(2,1)),"active match not replaced");
Check(s.ObserveRunning(S(2,1,120,100,4,8,1,2)),"past Quick Play limit remains running");
Check(s.Phase==InfinityPhase.Running,"no countdown expiry");
Check(s.ObserveRunning(S(2,2,121,110,3,7,1,2)),"ordinary population decrease");
Check(s.ObserveRunning(S(2,3,122,120,4,8,2,3)),"observed respawn and replenishment");
Check(s.Current.CompletedBotRespawns==2&&s.Current.CompletedFoodReplenishments==3,"owner counters projected");
Check(!s.ObserveRunning(S(2,4,121,120)),"elapsed regression rejected");
Check(!s.ObserveRunning(S(2,3,123,121)),"duplicate revision rejected");
Check(!s.ObserveRunning(S(1,100,123,121)),"stale match rejected");
Check(!s.ObserveRunning(S(2,4,123,121,respawns:1)),"respawn regression rejected");
Check(s.ObserveRunning(S(2,4,123,121)),"optional metrics may be unavailable");
Check(!s.ObserveRunning(S(2,5,124,122,replenishments:2)),"known cumulative count not forgotten");
Check(s.ObserveRunning(S(2,5,124,122,4,8,2,3)),"valid cumulative observation restored");
Check(InfinityHudProjection.Matches(s,H(2,5,124,122)),"elapsed HUD consistency");
Check(!InfinityHudProjection.Matches(s,H(2,5,125,122)),"HUD clock mismatch");
Check(!InfinityHudProjection.Matches(s,H(2,5,124,121)),"HUD score mismatch");
Check(!InfinityHudProjection.Matches(s,H(2,5,124,122,HudPhase.Running,ModeCard.QuickPlay)),"wrong mode");
Check(!InfinityHudProjection.Matches(s,H(2,5,124,122,HudPhase.Running,ModeCard.Infinity,HudClock.Countdown)),"countdown HUD rejected");
Check(s.ConfirmPaused(S(2,6,125,123,4,8,2,3)),"actual pause edge");
Check(!s.ObserveRunning(S(2,7,126,124)),"running update while paused rejected");
Check(!s.ObservePaused(S(2,7,126,123)),"paused time frozen");
Check(!s.ObservePaused(S(2,7,125,124)),"paused score frozen");
Check(!s.ObservePaused(S(2,7,125,123,5,8)),"paused bot change rejected");
Check(!s.ObservePaused(S(2,7,125,123,4,9)),"paused food change rejected");
Check(!s.ObservePaused(S(2,7,125,123,respawns:3)),"paused respawn rejected");
Check(!s.ObservePaused(S(2,7,125,123,replenishments:4)),"paused replenishment rejected");
Check(s.ObservePaused(S(2,7,125,123,4,8,2,3)),"unchanged paused observation");
Check(InfinityHudProjection.Matches(s,H(2,7,125,123,HudPhase.Paused)),"paused HUD");
Check(!s.ConfirmResumed(S(2,8,126,123)),"no paused-time catchup");
Check(s.ConfirmResumed(S(2,8,125,123,4,8,2,3)),"actual resume");
bool replay=true;
for(int i=0;i<100000;i++)
{
    long n=9L+i;
    replay &= s.ObserveRunning(S(2,n,126L+i,i,4,8,3L+i,4L+i));
}
Check(replay&&s.Phase==InfinityPhase.Running&&s.Current.ElapsedSeconds==100125,"100000 deterministic observations without terminal timer");
long next=s.Revision+1;
Check(s.ObserveRunning(S(2,next,long.MaxValue,long.MaxValue,4,8,long.MaxValue,long.MaxValue)),"64-bit elapsed and cumulative count boundary");
Check(InfinityHudProjection.Matches(s,H(2,next,long.MaxValue,long.MaxValue)),"64-bit HUD projection");
var result=new InfinityResult(S(2,next+1,long.MaxValue,long.MaxValue),1,100);
Check(s.ConfirmFinished(result)&&ReferenceEquals(s.Result,result),"owner terminal result frozen");
Check(!s.ConfirmFinished(new InfinityResult(S(2,next+2,long.MaxValue)))&&!s.ObserveRunning(S(2,next+2,long.MaxValue)),"terminal result immutable");
Check(!s.Begin(3)&&!s.TryTakeResult(2,out _),"unconfirmed disposition not handed off");
Check(!s.ConfirmDisposition(1,next+1)&&!s.ConfirmDisposition(2,next),"wrong disposition scope");
Check(s.ConfirmDisposition(2,next+1)&&!s.ConfirmDisposition(2,next+1),"disposition acknowledged once");
Check(s.TryTakeResult(2,out var taken)&&ReferenceEquals(taken,result),"one result handoff");
Check(!s.TryTakeResult(2,out _)&&s.Result.Final.Score==long.MaxValue,"duplicate handoff rejected");
Check(s.Begin(3)&&s.Current==null&&s.Result==null,"new match clears observations");
Check(!s.ConfirmDisposition(2,next+1),"late prior settlement rejected");
Check(s.ConfirmInitialized(S(3,0,0,0,respawns:0,replenishments:0)),"new match resets cumulative counters");
Check(s.ConfirmPaused(S(3,1,1,10)),"pause before early exit");
Check(!s.ConfirmFinished(new InfinityResult(S(3,2,2,10))),"paused exit cannot advance clock");
Check(s.ConfirmFinished(new InfinityResult(S(3,2,1,10))),"owner early exit");
Check(s.ConfirmDisposition(3,2)&&s.TryTakeResult(3,out _),"early exit disposition");
var gaps=new InfinityLifecycle();
Check(gaps.Begin(1)&&gaps.ConfirmInitialized(S(1,0,0,0,4,8,0,0)),"optional population fixture");
Check(gaps.ConfirmPaused(S(1,1,1,10)),"pause boundary unknown population");
Check(gaps.ObservePaused(S(1,2,1,10,5,9,1,1)),"first known paused sample may include pre-pause work");
Check(gaps.ObservePaused(S(1,3,1,10)),"missing paused sample does not reset baseline");
Check(!gaps.ObservePaused(S(1,4,1,10,6,9,1,1)),"known bot baseline retained");
Check(!gaps.ConfirmResumed(S(1,4,1,10,5,10,1,1)),"known food baseline retained");
Check(!gaps.ObservePaused(S(1,4,1,10,respawns:2)),"known paused respawn baseline retained");
Check(gaps.ConfirmResumed(S(1,4,1,10,5,9,1,1)),"consistent resume");
Console.WriteLine($"All {count} Infinity assertions passed; actual Unity, respawn scheduling and durable settlement not tested.");
