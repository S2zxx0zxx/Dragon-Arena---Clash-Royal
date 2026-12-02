using DragonArena.V5;

int count=0;
void Check(bool ok,string name)
{
    if(!ok)throw new Exception("FAIL: "+name);
    count++;Console.WriteLine("PASS: "+name);
}
bool Reject(Action a){try{a();return false;}catch(ArgumentException){return true;}}
long[] roster=Enumerable.Range(1,80).Select(x=>(long)x).ToArray();
RoyaleSample S(long m,long r,IEnumerable<long> bots,long score=0,bool alive=true,long? kills=null)
    =>new RoyaleSample(m,r,score,alive,bots,kills);
var inventory=Enum.GetValues<HudBooster>().Select(k=>new HudBoosterState(k,0,false,0)).ToArray();
HudSnapshot H(long m,long r,long score,int enemies,long? kills,HudPhase phase=HudPhase.Running,int? rank=null,ModeCard mode=ModeCard.BattleRoyale)
    =>new HudSnapshot(m,r,mode,phase,score,HudClock.None,0,enemies,rank,kills,
        phase==HudPhase.Running,phase==HudPhase.Running,Array.Empty<HudRankRow>(),inventory);

Check(RoyaleRules.ValidSetup(80,500)&&RoyaleRules.Participants==81,"locked setup");
Check(!RoyaleRules.ValidSetup(79,500)&&!RoyaleRules.ValidSetup(80,499),"partial setup rejected");
Check(Reject(()=>S(0,0,roster)),"invalid epoch");
Check(Reject(()=>S(1,-1,roster)),"invalid revision");
Check(Reject(()=>S(1,0,roster,-1)),"invalid score");
Check(Reject(()=>S(1,0,null)),"missing roster");
Check(Reject(()=>S(1,0,new long[]{0})),"invalid identity");
Check(Reject(()=>S(1,0,new long[]{1,1})),"duplicate bot identity");
Check(Reject(()=>S(1,0,roster.Append(81))),"population above 80");
Check(Reject(()=>S(1,0,roster,kills:1)),"kills cannot exceed removed enemies");
Check(Reject(()=>S(1,0,roster,kills:-1)),"negative kills");
var copy=(long[])roster.Clone();
var immutable=S(1,0,copy);
copy[0]=900;
Check(immutable.IsLive(1)&&!immutable.IsLive(900),"roster defensively copied");
Check(Reject(()=>new RoyaleResult(null,RoyaleEnd.Victory,1)),"missing final sample");
Check(Reject(()=>new RoyaleResult(S(1,0,roster),(RoyaleEnd)99,1)),"unknown outcome");
Check(Reject(()=>new RoyaleResult(S(1,0,roster),RoyaleEnd.Victory,1)),"premature victory");
Check(Reject(()=>new RoyaleResult(S(1,0,Array.Empty<long>(),alive:false),RoyaleEnd.Victory,1)),"dead player cannot win");
Check(Reject(()=>new RoyaleResult(S(1,0,Array.Empty<long>()),RoyaleEnd.Victory,2)),"victory rank one required");
Check(Reject(()=>new RoyaleResult(S(1,0,roster),RoyaleEnd.PlayerEliminated,81)),"alive player not eliminated");
Check(Reject(()=>new RoyaleResult(S(1,0,roster,alive:false),RoyaleEnd.PlayerEliminated,1)),"eliminated player cannot rank first");
Check(Reject(()=>new RoyaleResult(S(1,0,roster,alive:false),RoyaleEnd.PlayerEliminated,null)),"owner rank required for elimination");
Check(Reject(()=>new RoyaleResult(S(1,0,roster,alive:false),RoyaleEnd.PlayerEliminated,82)),"rank bounds");
Check(Reject(()=>new RoyaleResult(S(1,0,roster),RoyaleEnd.OwnerExit,1)),"exit not a victory");
var s=new RoyaleLifecycle();
Check(!s.ConfirmInitialized(S(1,0,roster),500),"no epoch no start");
Check(!s.Begin(0)&&s.Begin(1),"positive epoch");
Check(!s.Begin(2),"duplicate initialization");
Check(!s.ConfirmInitialized(S(2,0,roster),500),"foreign initialization");
Check(!s.ConfirmInitialized(S(1,0,roster.Take(79)),500),"79 bots rejected");
Check(!s.ConfirmInitialized(S(1,0,roster),499),"499 food rejected");
Check(!s.ConfirmInitialized(S(1,0,roster,alive:false),500),"dead player cannot initialize");
Check(!s.ConfirmFinished(new RoyaleResult(S(1,0,Array.Empty<long>()),RoyaleEnd.Victory,1)),"no victory before initialization");
Check(s.ConfirmInitializationAborted(1,0)&&!s.ConfirmInitialized(S(1,1,roster),500),"aborted spawn cannot restart");
Check(!s.TryTakeResult(1,out _)&&s.Begin(2),"aborted match no result");
Check(s.ConfirmInitialized(S(2,0,roster,kills:0),500),"complete initialization");
Check(s.Current.RemainingEnemies==80&&s.Current.EliminatedEnemies==0,"initial counters");
Check(!s.Begin(3)&&!s.ConfirmInitialized(S(2,1,roster),500),"active match cannot initialize twice");
Check(s.ObserveRunning(S(2,1,roster.Skip(1),10,kills:1)),"elimination observation");
Check(s.Current.RemainingEnemies==79&&s.Current.EliminatedEnemies==1,"remaining and total eliminated");
Check(!s.ObserveRunning(S(2,2,roster,10)),"returning eliminated bot rejected independently of optional kill count");
Check(!s.ObserveRunning(S(2,2,roster.Skip(2).Append(900),10,kills:1)),"replacement at same count rejected");
Check(!s.ObserveRunning(S(2,1,roster.Skip(2),10,kills:1)),"stale revision");
Check(!s.ObserveRunning(S(1,10,roster.Skip(2),10,kills:1)),"stale match");
Check(!s.ObserveRunning(S(2,2,roster.Skip(2),10,alive:false,kills:1)),"dead sample needs terminal decision");
Check(!s.ObserveRunning(S(2,2,roster.Skip(2),10,kills:0)),"kill regression");
Check(s.ObserveRunning(S(2,2,roster.Skip(2),20)),"optional kills unknown");
Check(!s.ObserveRunning(S(2,3,roster.Skip(2),20,kills:0)),"unknown kills do not erase history");
Check(s.ObserveRunning(S(2,3,roster.Skip(2),20,kills:1)),"multiple total removals not all player kills");
Check(RoyaleHudProjection.Matches(s,H(2,3,20,78,1)),"live HUD");
Check(!RoyaleHudProjection.Matches(s,H(2,3,20,79,1)),"wrong remaining count");
Check(!RoyaleHudProjection.Matches(s,H(2,3,20,78,2)),"wrong player elimination count");
Check(!RoyaleHudProjection.Matches(s,H(2,3,21,78,1)),"wrong score");
Check(!RoyaleHudProjection.Matches(s,H(2,3,20,78,1,mode:ModeCard.Infinity)),"wrong mode");
Check(s.ConfirmPaused(S(2,4,roster.Skip(2),20,kills:1)),"pause edge");
Check(!s.ObservePaused(S(2,5,roster.Skip(3),20,kills:1)),"paused roster frozen");
Check(!s.ObservePaused(S(2,5,roster.Skip(2),21,kills:1)),"paused score frozen");
Check(s.ObservePaused(S(2,5,roster.Skip(2),20)),"missing paused kills");
Check(!s.ObservePaused(S(2,6,roster.Skip(2),20,kills:2)),"paused baseline retained");
Check(!s.ObserveRunning(S(2,6,roster.Skip(3),21,kills:1)),"running event while paused");
Check(s.ConfirmResumed(S(2,6,roster.Skip(2),20,kills:1)),"actual resume");
Check(s.ObserveRunning(S(2,7,Array.Empty<long>(),100,kills:5))&&s.Phase==RoyalePhase.Running,"zero enemies does not auto-finish");
var win=new RoyaleResult(S(2,8,Array.Empty<long>(),100,kills:5),RoyaleEnd.Victory,1);
Check(s.ConfirmFinished(win)&&ReferenceEquals(s.Result,win),"owner-confirmed sole survivor");
Check(!s.ConfirmFinished(win)&&!s.ObserveRunning(S(2,9,Array.Empty<long>(),101,kills:5)),"terminal result frozen");
Check(!s.Begin(3)&&!s.TryTakeResult(2,out _),"unconfirmed disposition blocks handoff");
Check(!s.ConfirmDisposition(1,8)&&!s.ConfirmDisposition(2,9),"wrong disposition");
Check(s.ConfirmDisposition(2,8)&&!s.ConfirmDisposition(2,8),"once-only disposition");
Check(s.TryTakeResult(2,out var taken)&&ReferenceEquals(taken,win)&&!s.TryTakeResult(2,out _),"once-only result handoff");
Check(RoyaleHudProjection.Matches(s,H(2,8,100,0,5,HudPhase.Finished,1)),"finished HUD");
Check(!RoyaleHudProjection.Matches(s,H(2,8,100,0,5,HudPhase.Finished,2)),"wrong final rank");
Check(s.Begin(3)&&s.Result==null&&!s.ConfirmDisposition(2,8),"rematch isolates old result");
Check(s.ConfirmInitialized(S(3,0,roster,kills:0),500),"new match full roster");
var loss=new RoyaleResult(S(3,1,roster,0,false,0),RoyaleEnd.PlayerEliminated,81);
Check(s.ConfirmFinished(loss)&&s.Result.Rank==81,"owner first-death rank");
Check(s.ConfirmDisposition(3,1)&&s.TryTakeResult(3,out _),"loss handoff");
Check(s.Begin(4)&&s.ConfirmInitialized(S(4,0,roster),500),"next match");
Check(s.ConfirmPaused(S(4,1,roster)),"pause before exit");
Check(s.ConfirmFinished(new RoyaleResult(S(4,2,roster),RoyaleEnd.OwnerExit,null)),"owner exit without invented rank");
Check(s.ConfirmDisposition(4,2)&&s.TryTakeResult(4,out _),"exit disposition");
bool replay=true;
for(int seed=0;seed<64;seed++)
{
    var rng=new Random(seed);
    var order=roster.ToList();
    for(int i=order.Count-1;i>0;i--){int j=rng.Next(i+1);(order[i],order[j])=(order[j],order[i]);}
    var sim=new RoyaleLifecycle();
    replay &= sim.Begin(1)&&sim.ConfirmInitialized(S(1,0,roster),500);
    for(int i=1;i<=80;i++)
    {
        replay &= sim.ObserveRunning(S(1,i,order.Skip(i),i));
        replay &= sim.Current.RemainingEnemies==80-i&&sim.Current.EliminatedEnemies==i;
        replay &= !sim.ObserveRunning(S(1,i+1,order.Skip(i-1),i));
    }
    replay &= sim.ConfirmFinished(new RoyaleResult(S(1,81,Array.Empty<long>(),80),RoyaleEnd.Victory,1));
}
Check(replay,"64 deterministic elimination orders, 5120 roster transitions, no resurrection");
Console.WriteLine($"All {count} Royale assertions passed; actual Unity spawn, rank arbitration and settlement not tested.");
