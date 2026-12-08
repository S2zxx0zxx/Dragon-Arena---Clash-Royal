using DragonArena.V5;
int count=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);count++;Console.WriteLine("PASS: "+name);}
bool Reject(Action a){try{a();return false;}catch(ArgumentException){return true;}}
// All scores, awards and receipt IDs below are synthetic fixtures.
FinalMatch F(long c=1,long m=1,long rev=4,string id="fixture-match",ModeCard mode=ModeCard.QuickPlay,
    long score=800,int? rank=2,long? kills=3)=>new FinalMatch(c,m,rev,id,mode,score,rank,kills);
ProfileSnapshot P(long c=1,long rev=10,long best=800,float xp=.5f)
    =>new ProfileSnapshot(c,rev,"Player",2,xp,best,10,500,20,300);
MatchSettlementReceipt R(FinalMatch f,ProfileSnapshot p=null,long coins=100,long award=10,long xp=5,
    bool newBest=true,bool noAward=false,string id="fixture-receipt")
    =>new MatchSettlementReceipt(id,f,p??P(f.Context),coins,award,xp,newBest,noAward);
Check(Reject(()=>F(c:0))&&Reject(()=>F(m:0))&&Reject(()=>F(rev:-1)),"invalid scope");
Check(Reject(()=>F(id:""))&&Reject(()=>F(id:null)),"durable match ID required");
Check(Reject(()=>F(mode:(ModeCard)99)),"unsupported mode");
Check(Reject(()=>F(score:-1))&&Reject(()=>F(rank:0))&&Reject(()=>F(kills:-1)),"negative final metrics");
Check(Reject(()=>F(mode:ModeCard.BattleRoyale,rank:82)),"Royale rank bounds");
Check(F(mode:ModeCard.BattleRoyale,rank:null).Rank==null,"unknown rank not fabricated");
var qp=FinalMatch.From(1,"qp",new QuickPlayResult(1,4,QuickPlayEnd.TimerExpired,800,2,3));
Check(qp.Mode==ModeCard.QuickPlay&&qp.Score==800&&qp.Rank==2&&qp.Eliminations==3,"Quick Play final mapping");
var inf=FinalMatch.From(1,"inf",new InfinityResult(new InfinitySample(2,5,200,400),null,4));
Check(inf.Mode==ModeCard.Infinity&&inf.Match==2&&inf.FinalRevision==5&&inf.Score==400&&inf.Rank==null&&inf.Eliminations==4,"Infinity final mapping");
var royale=FinalMatch.From(1,"br",new RoyaleResult(new RoyaleSample(3,6,900,true,Array.Empty<long>(),5),RoyaleEnd.Victory,1));
Check(royale.Mode==ModeCard.BattleRoyale&&royale.Rank==1&&royale.Eliminations==5,"Royale actual player kills not total removed");
var boss=FinalMatch.From(1,"boss",new BossResult(new BossSample(4,7,30,100,true,0,HudClock.None,0,2,7),3));
Check(boss.Mode==ModeCard.BossHunt&&boss.Score==30&&boss.Rank==3&&boss.Eliminations==2,"Boss final mapping");
var ghetto=FinalMatch.From(1,"ghetto",new GhettoResult(new GhettoSample(5,8,20,false,Array.Empty<long>(),0,HudClock.None,0),null));
Check(ghetto.Mode==ModeCard.Ghetto&&ghetto.Score==20&&ghetto.Rank==null&&ghetto.Eliminations==null,"Ghetto final mapping");
Check(Reject(()=>FinalMatch.From(1,"id",(QuickPlayResult)null)),"missing frozen result rejected");
Check(F().SameFinal(F())&&!F().SameFinal(F(id:"other")),"exact durable final identity");
Check(!F().SameFinal(F(score:801))&&!F().SameFinal(F(rank:3))&&!F().SameFinal(F(kills:4)),"immutable metric comparison");
Check(Reject(()=>R(F(),P(2)))&&Reject(()=>R(F(),id:"")),"receipt scope and identity");
Check(Reject(()=>R(F(),coins:-1))&&Reject(()=>R(F(),award:-1))&&Reject(()=>R(F(),xp:-1)),"negative receipt deltas rejected");
Check(Reject(()=>R(F(),noAward:true)),"no-award cannot report positive grant");
Check(R(F(),award:0,xp:0,noAward:true).NoAward,"explicit no-award accepted");
Check(R(F(),award:0,xp:0,noAward:false).CoinAward==0,"zero reward not automatically no-award");
var s=new MatchResultState();
Check(!s.BeginMatch(1)&&!s.Freeze(F())&&!s.ConfirmCommitted(R(F())),"no context no result");
Check(s.SwitchContext(1)&&!s.SwitchContext(1),"context monotonic");
Check(!s.BeginMatch(0)&&s.BeginMatch(1),"match epoch required");
Check(!s.BeginMatch(2),"unretired match cannot be replaced");
Check(!s.Freeze(F(c:2))&&!s.Freeze(F(m:2)),"wrong final scope");
Check(!s.ConfirmCommitted(R(F()))&&!s.Visible,"receipt cannot precede freeze");
Check(s.Freeze(F())&&!s.Freeze(F()),"freeze once");
Check(!s.Visible&&s.Committed==null&&!s.CanReplay&&!s.CanHome,"no result before actual commit");
Check(!s.RetireUnpresented(1,1),"frozen match must reconcile disposition");
s.SetAvailability(true,true);
Check(s.BeginRoute(ResultRoute.Replay)==null&&s.BeginRoute(ResultRoute.Home)==null,"no route before receipt");
Check(!s.ConfirmCommitted(R(F(id:"other")))&&!s.ConfirmCommitted(R(F(rev:5))),"wrong match ID/revision rejected");
Check(!s.ConfirmCommitted(R(F(score:801)))&&!s.ConfirmCommitted(R(F(mode:ModeCard.Infinity))),"wrong final score/mode");
Check(!s.ConfirmCommitted(R(F(rank:null)))&&!s.ConfirmCommitted(R(F(kills:null))),"no final metric rewriting");
var receipt=R(F());
Check(s.ConfirmCommitted(receipt)&&s.Visible&&ReferenceEquals(s.Committed,receipt),"owner commit enables result");
Check(!s.ConfirmCommitted(receipt)&&!s.ConfirmCommitted(R(F(),id:"different")),"duplicate or alternate receipt rejected");
Check(s.Committed.CoinAward==10&&s.Committed.XpAward==5&&s.Committed.Profile.XpFraction==.5f,"committed values unchanged");
Check(s.BeginRoute((ResultRoute)99)==null,"unknown route rejected");
var replay=s.BeginRoute(ResultRoute.Replay);
Check(replay!=null&&replay.ReceiptId==receipt.ReceiptId&&replay.Match==1,"replay references actual receipt");
Check(!s.CanReplay&&!s.CanHome&&s.BeginRoute(ResultRoute.Home)==null,"single pending route");
Check(!s.CompleteRoute(replay.Token+1,1,1)&&!s.CompleteRoute(replay.Token,2,1)&&!s.CompleteRoute(replay.Token,1,2),"route scope guards");
Check(s.CompleteRejected(replay.Token,1,1)&&s.Visible&&ReferenceEquals(s.Committed,receipt),"failed replay preserves result without grant");
var home=s.BeginRoute(ResultRoute.Home);
Check(home.Token>replay.Token&&!s.CompleteRejected(replay.Token,1,1),"route retry isolated");
Check(s.CompleteRoute(home.Token,1,1)&&!s.Visible&&!s.CanHome,"retired after confirmed route");
Check(!s.ConfirmCommitted(receipt)&&!s.Freeze(F())&&!s.CompleteRoute(home.Token,1,1),"retired result cannot reopen");
Check(s.BeginMatch(2)&&s.Frozen==null&&s.Committed==null,"new match resets result");
Check(!s.Freeze(F())&&!s.ConfirmCommitted(receipt),"previous match callbacks rejected");
Check(!s.RetireUnpresented(2,2)&&s.RetireUnpresented(1,2),"safe unpresented retirement");
Check(!s.Freeze(F(m:2))&&s.BeginMatch(3),"aborted epoch cannot resurrect");
var next=F(m:3,id:"fixture-next",rank:null,kills:null);
Check(s.Freeze(next)&&s.ConfirmCommitted(R(next,award:0,xp:0,noAward:true)),"explicit no-award result");
Check(!s.CanReplay&&!s.CanHome,"route availability resets");
s.SetAvailability(true,false);
var old=s.BeginRoute(ResultRoute.Replay);
Check(s.SwitchContext(2)&&s.Committed==null&&s.Pending==null&&!s.Visible,"profile switch clears result");
Check(!s.CompleteRoute(old.Token,1,3)&&!s.Freeze(next),"old profile callbacks rejected");
Check(s.BeginMatch(1),"new profile epoch independent");
var fresh=F(c:2,m:1,id:"fresh");
Check(s.Freeze(fresh)&&s.ConfirmCommitted(R(fresh)),"new profile result");
s.SetAvailability(true,true);
var newRoute=s.BeginRoute(ResultRoute.Home);
Check(newRoute.Token>old.Token&&!s.CompleteRoute(old.Token,1,3),"monotonic route token across profile");
Check(s.CompleteRoute(newRoute.Token,2,1),"confirmed new profile navigation");
foreach(var f in new[]{qp,inf,royale,boss,ghetto})
{
    var v=new MatchResultState();
    Check(v.SwitchContext(f.Context)&&v.BeginMatch(f.Match)&&v.Freeze(f)&&v.ConfirmCommitted(R(f))&&
        v.Visible&&v.Committed.Final.Mode==f.Mode,"all-mode committed result "+f.Mode);
}
Console.WriteLine($"All {count} result assertions passed; actual Unity rendering and durable settlement not tested.");
