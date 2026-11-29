using DragonArena.V5;

int count=0;
void Check(bool ok,string name)
{
    if(!ok)throw new Exception("FAIL: "+name);
    count++;Console.WriteLine("PASS: "+name);
}
bool Reject(Action a){try{a();return false;}catch(ArgumentException){return true;}}
QuickPlayResult R(long m,long r,QuickPlayEnd reason=QuickPlayEnd.TimerExpired,long score=800)
    =>new QuickPlayResult(m,r,reason,score,2,3);
var inventory=Enum.GetValues<HudBooster>().Select(k=>new HudBoosterState(k,0,false,0)).ToArray();
HudSnapshot H(long m,long r,long score,int seconds,HudPhase phase=HudPhase.Running,
    ModeCard mode=ModeCard.QuickPlay,HudClock clock=HudClock.Countdown)
    =>new HudSnapshot(m,r,mode,phase,score,clock,seconds,null,null,null,
        phase==HudPhase.Running,phase==HudPhase.Running,Array.Empty<HudRankRow>(),inventory);

Check(QuickPlayRules.MatchesInitialSetup(120,25,600),"locked initial rules");
Check(!QuickPlayRules.MatchesInitialSetup(119,25,600),"wrong duration rejected");
Check(!QuickPlayRules.MatchesInitialSetup(120,24,600),"incomplete bot initialization rejected");
Check(!QuickPlayRules.MatchesInitialSetup(120,25,599),"incomplete food initialization rejected");
Check(Reject(()=>R(0,0)),"invalid result match");
Check(Reject(()=>R(1,-1)),"invalid result revision");
Check(Reject(()=>R(1,0,(QuickPlayEnd)99)),"unknown terminal reason");
Check(Reject(()=>R(1,0,QuickPlayEnd.TimerExpired,-1)),"negative result score");

var s=new QuickPlayLifecycle();
Check(!s.ConfirmInitialized(1,0,120,25,600,0),"no match no initialization");
Check(!s.Begin(0)&&s.Begin(1),"positive epoch");
Check(!s.Begin(2),"active initialization cannot be replaced");
Check(!s.ConfirmInitialized(2,0,120,25,600,0),"foreign initialization rejected");
Check(!s.ConfirmInitialized(1,0,120,24,600,0),"partial initialization cannot start");
Check(!s.ConfirmFinished(R(1,1),0),"no premature settlement before ready");
Check(!s.ConfirmSettlement(1,0),"no early settlement");
Check(s.ConfirmInitializationAborted(1,0)&&s.Phase==QuickPlayPhase.Aborted,"confirmed cleanup");
Check(!s.TryTakeResult(1,out _)&&!s.ConfirmInitialized(1,1,120,25,600,0),"aborted match cannot resurrect or hand off");
Check(s.Begin(2)&&s.ConfirmInitialized(2,0,120,25,600,0),"new complete initialization");
Check(!s.ConfirmInitialized(2,1,120,25,600,0)&&!s.Begin(3),"duplicate start rejected");
Check(s.Phase==QuickPlayPhase.Running&&s.RemainingSeconds==120,"starts at locked countdown");
Check(!s.ObserveRunning(1,5,110,10),"old match sample ignored");
Check(s.ObserveRunning(2,1,119,10),"actual timer sample");
Check(s.ObserveRunning(2,2,119,11),"same second score update");
Check(!s.ObserveRunning(2,2,118,12),"duplicate revision");
Check(!s.ObserveRunning(2,3,120,12),"countdown cannot increase");
Check(!s.ObserveRunning(2,3,-1,12),"negative countdown rejected");
Check(!s.ObserveRunning(2,3,118,-1),"negative score rejected");
Check(QuickPlayHudProjection.Matches(s,H(2,2,11,119)),"live HUD matches");
Check(!QuickPlayHudProjection.Matches(s,H(2,2,12,119)),"HUD score mismatch");
Check(!QuickPlayHudProjection.Matches(s,H(2,2,11,118)),"HUD time mismatch");
Check(!QuickPlayHudProjection.Matches(s,H(2,2,11,119,HudPhase.Running,ModeCard.Infinity)),"HUD mode mismatch");
Check(!QuickPlayHudProjection.Matches(s,H(2,2,11,119,HudPhase.Running,ModeCard.QuickPlay,HudClock.Elapsed)),"wrong clock type");
Check(s.ConfirmPaused(2,3,118,12),"actual pause");
Check(!s.ObserveRunning(2,4,117,13),"no running sample while paused");
Check(!s.ObservePaused(2,4,117,12),"paused clock cannot advance");
Check(!s.ObservePaused(2,4,118,13),"paused score cannot mutate");
Check(s.ObservePaused(2,4,118,12),"paused sample unchanged");
Check(QuickPlayHudProjection.Matches(s,H(2,4,12,118,HudPhase.Paused)),"paused HUD matches");
Check(!s.ConfirmResumed(2,5,117,12),"resume cannot consume paused time");
Check(s.ConfirmResumed(2,5,118,12),"actual resume");
Check(!s.ConfirmFinished(R(2,6),1),"timer expiration requires zero");
Check(s.ObserveRunning(2,6,0,800)&&s.Phase==QuickPlayPhase.Running,"zero sample alone does not finish");
var result=R(2,7);
Check(s.ConfirmFinished(result,0)&&ReferenceEquals(s.Result,result),"freeze authoritative result");
Check(!s.ConfirmFinished(R(2,8),0)&&!s.ObserveRunning(2,8,0,900),"terminal result immutable");
Check(!s.Begin(3)&&!s.TryTakeResult(2,out _),"unreconciled settlement blocks observer handoff");
Check(!s.ConfirmSettlement(1,7)&&!s.ConfirmSettlement(2,8),"wrong disposition scope");
Check(s.ConfirmSettlement(2,7)&&!s.ConfirmSettlement(2,7),"disposition acknowledgment once");
Check(s.TryTakeResult(2,out var taken)&&ReferenceEquals(taken,result),"result presentation handoff once");
Check(!s.TryTakeResult(2,out _)&&s.Result.Score==800,"repeat handoff rejected; snapshot preserved");
Check(QuickPlayHudProjection.Matches(s,H(2,7,800,0,HudPhase.Finished)),"finished HUD matches");
Check(s.Begin(3)&&s.Result==null&&!s.SettlementConfirmed,"new match independent");
Check(!s.ConfirmSettlement(2,7)&&!s.TryTakeResult(2,out _),"stale result ignored");
Check(s.ConfirmInitialized(3,0,120,25,600,0),"rematch ready");
Check(s.ConfirmPaused(3,1,90,20),"paused exit path");
Check(!s.ConfirmFinished(R(3,2,QuickPlayEnd.OwnerEnded,20),89),"paused exit preserves clock");
Check(s.ConfirmFinished(R(3,2,QuickPlayEnd.OwnerEnded,20),90),"existing owner decides early termination");
Check(s.ConfirmSettlement(3,2)&&s.TryTakeResult(3,out var early)&&early.Reason==QuickPlayEnd.OwnerEnded,"owner disposition handoff");
Console.WriteLine($"All {count} Quick Play assertions passed; actual Unity runtime and durable settlement not tested.");
