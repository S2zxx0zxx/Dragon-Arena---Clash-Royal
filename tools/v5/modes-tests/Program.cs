using DragonArena.V5;
using System.Text.Json;

int count=0;
void Check(bool ok,string name)
{
    if(!ok)throw new Exception("FAIL: "+name);
    count++; Console.WriteLine("PASS: "+name);
}
bool Reject(Action a){try{a();return false;}catch(ArgumentException){return true;}}
bool Near(float a,float b)=>Math.Abs(a-b)<0.000001f;
bool Overlaps(HomeBounds a,HomeBounds b)=>a.XMin<b.XMax && b.XMin<a.XMax && a.YMin<b.YMax && b.YMin<a.YMax;
var modes=Enum.GetValues<ModeCard>();
var free=new[]{ModeCard.QuickPlay,ModeCard.Infinity};
Check(modes.Length==5 && ModeSelectionCatalog.Count==5,"only five supported modes");
int[] prices={0,0,500,800,1200};
string[] names={"Quick Play","Infinity","Boss Hunt","Ghetto","Battle Royale"};
for(int i=0;i<modes.Length;i++)
{
    Check(ModeSelectionCatalog.Price(modes[i])==prices[i],"locked price "+modes[i]);
    Check(ModeSelectionCatalog.Title(modes[i])==names[i],"locked title "+modes[i]);
    Check(ModeSelectionLayout.Card(modes[i]).IsValid,"valid card "+modes[i]);
}
for(int i=0;i<modes.Length;i++)
    for(int j=i+1;j<modes.Length;j++)
        Check(!Overlaps(ModeSelectionLayout.Card(modes[i]),ModeSelectionLayout.Card(modes[j])),"nonoverlap "+modes[i]+"/"+modes[j]);
Check(!ModeSelectionCatalog.Valid((ModeCard)99) && Reject(()=>ModeSelectionCatalog.Price((ModeCard)99)),"unsupported mode rejected");
var qp=ModeSelectionLayout.Card(ModeCard.QuickPlay);
var inf=ModeSelectionLayout.Card(ModeCard.Infinity);
var boss=ModeSelectionLayout.Card(ModeCard.BossHunt);
var ghetto=ModeSelectionLayout.Card(ModeCard.Ghetto);
var br=ModeSelectionLayout.Card(ModeCard.BattleRoyale);
Check(Near(qp.XMin,inf.XMin)&&Near(qp.XMax,inf.XMax)&&qp.YMin>inf.YMax,"left stack");
Check(Near(boss.YMin,inf.YMin)&&Near(boss.YMax,qp.YMax),"boss spans rows");
Check(Near(ghetto.XMin,br.XMin)&&Near(ghetto.XMax,br.XMax)&&ghetto.YMin>br.YMax,"right stack");
Check(Near(qp.XMin,15f/1536f)&&Near(br.XMax,1521f/1536f),"reflow uses full horizontal area");
using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"REFERENCE_LAYOUT_R2.json")));
var anchors=doc.RootElement.GetProperty("anchors").EnumerateArray().Where(x=>x.GetProperty("screen").GetString()=="MODES").ToDictionary(x=>x.GetProperty("element").GetString());
foreach(var item in new[]{("Back",ModeSelectionLayout.Back),("Title",ModeSelectionLayout.Title),("Coins",ModeSelectionLayout.Coins),("Scrollbar",ModeSelectionLayout.Scrollbar)})
{
    var row=anchors[item.Item1]; var min=row.GetProperty("anchorMin");var max=row.GetProperty("anchorMax");var b=item.Item2;
    Check(Near(b.XMin,min[0].GetSingle())&&Near(b.YMin,min[1].GetSingle())&&Near(b.XMax,max[0].GetSingle())&&Near(b.YMax,max[1].GetSingle()),"locked header/scroll "+item.Item1);
}
ModeAccessSnapshot S(long c,long r,long coins,params ModeCard[] extra)=>new ModeAccessSnapshot(c,r,coins,free.Concat(extra));
Check(Reject(()=>new ModeAccessSnapshot(1,0,100,new[]{ModeCard.QuickPlay})),"missing free entitlement rejected");
Check(Reject(()=>S(1,0,-1)),"negative balance rejected");
Check(Reject(()=>S(1,0,0,(ModeCard)99)),"unknown access rejected");
Check(Reject(()=>S(1,0,0,ModeCard.QuickPlay)),"duplicate access rejected");
Check(Reject(()=>S(0,0,0))&&Reject(()=>S(1,-1,0)),"invalid context or revision rejected");
var legacy=S(1,0,0,ModeCard.BossHunt,ModeCard.Ghetto,ModeCard.BattleRoyale);
Check(modes.All(legacy.CanPlay),"previously accessible modes preserved even at zero coins");
var s=new ModeSelectionState();
Check(!s.Refresh(S(1,0,0))&&!s.CanBack,"no context/snapshot");
Check(s.SwitchContext(1)&&!s.SwitchContext(1),"strict context");
Check(!s.Refresh(S(2,0,0))&&s.Refresh(S(1,0,500)),"valid context only");
Check(!s.Refresh(S(1,0,999)),"stale projection rejected");
Check(!s.CanPlay(ModeCard.QuickPlay)&&!s.CanBuy(ModeCard.BossHunt),"availability defaults disabled");
s.SetAvailability(true,false,true);
Check(s.CanPlay(ModeCard.QuickPlay)&&s.CanPlay(ModeCard.Infinity)&&!s.CanPlay(ModeCard.BossHunt),"only accessible modes play");
Check(s.BeginBuy(ModeCard.BossHunt)==null,"economy prerequisite enforced");
var play=s.BeginPlay(ModeCard.QuickPlay);
Check(play!=null&&play.Route==ModeRoute.Play&&play.Mode==ModeCard.QuickPlay&&play.QuotedPrice==0,"play route no debit");
Check(s.BeginBack()==null&&s.BeginShop()==null&&s.BeginPlay(ModeCard.Infinity)==null,"duplicate/concurrent route blocked");
Check(!s.CompleteUnlock(play.Token,1,S(1,1,0,ModeCard.BossHunt)),"play cannot acknowledge purchase");
Check(s.CompleteRoute(play.Token,1)&&!s.CompleteRoute(play.Token,1),"route completion once");
s.SetAvailability(true,true,true);
Check(s.BeginBuy(ModeCard.QuickPlay)==null&&s.BeginPlay(ModeCard.Ghetto)==null,"free/locked action mismatch rejected");
var buy=s.BeginBuy(ModeCard.BossHunt);
Check(buy!=null&&buy.Route==ModeRoute.Unlock&&buy.QuotedPrice==500&&buy.BaseRevision==0,"exact balance unlock quote");
Check(s.Current.Coins==500&&!s.Current.CanPlay(ModeCard.BossHunt),"no optimistic debit or access");
Check(s.BeginBuy(ModeCard.BossHunt)==null,"duplicate purchase blocked");
Check(!s.CompleteRoute(buy.Token,1),"unlock cannot complete as route");
Check(!s.CompleteUnlock(buy.Token,1,S(1,0,0,ModeCard.BossHunt)),"commit must be newer");
Check(!s.CompleteUnlock(buy.Token,1,S(1,1,0)),"unlock access required");
Check(!s.CompleteUnlock(buy.Token+1,1,S(1,1,0,ModeCard.BossHunt)),"wrong token rejected");
Check(!s.CompleteUnlock(buy.Token,2,S(2,1,0,ModeCard.BossHunt)),"wrong context rejected");
Check(s.CompleteUnlock(buy.Token,1,S(1,1,0,ModeCard.BossHunt)),"authoritative unlock acknowledged");
Check(s.Current.Coins==0&&s.CanPlay(ModeCard.BossHunt)&&!s.CanBuy(ModeCard.BossHunt),"postcommit play and no repurchase");
Check(!s.CompleteUnlock(buy.Token,1,S(1,2,0,ModeCard.BossHunt)),"duplicate commit rejected");
var poor=s.BeginBuy(ModeCard.Ghetto);
Check(poor!=null&&poor.Route==ModeRoute.Shop&&poor.Mode==ModeCard.Ghetto&&poor.QuotedPrice==800,"insufficient balance routes shop");
Check(!s.CompleteUnlock(poor.Token,1,S(1,2,0,ModeCard.Ghetto)),"shop route cannot grant");
Check(s.CompleteRoute(poor.Token,1)&&!s.Current.CanPlay(ModeCard.Ghetto),"shop acknowledgment navigation only");
s.SetAvailability(true,true,false);
Check(!s.CanBuy(ModeCard.Ghetto)&&s.BeginBuy(ModeCard.Ghetto)==null,"unavailable shop safe");
Check(s.Refresh(S(1,2,1200,ModeCard.BossHunt)),"new wallet snapshot");
var failed=s.BeginBuy(ModeCard.BattleRoyale);
Check(s.CompleteRejected(failed.Token,1)&&s.Current.Coins==1200&&!s.Current.CanPlay(ModeCard.BattleRoyale),"failed purchase no state change");
var concurrent=s.BeginBuy(ModeCard.BattleRoyale);
Check(s.Refresh(S(1,5,100,ModeCard.BossHunt,ModeCard.BattleRoyale)),"newer committed snapshot observed");
Check(s.CompleteUnlock(concurrent.Token,1,S(1,3,0,ModeCard.BossHunt,ModeCard.BattleRoyale))&&s.Current.Revision==5&&s.Current.Coins==100,"late acknowledgment does not roll back wallet");
var old=s.BeginPlay(ModeCard.BattleRoyale);
Check(s.SwitchContext(2)&&s.Current==null&&s.Pending==null,"profile change clears projection");
Check(!s.CompleteRoute(old.Token,1)&&!s.Refresh(S(1,9,9999)),"old profile callback rejected");
Check(s.Refresh(S(2,0,0))&&!s.CanPlay(ModeCard.QuickPlay),"new profile requires explicit availability");
s.SetAvailability(true,false,true);
var back=s.BeginBack();
Check(back!=null&&back.Token>old.Token&&!s.CompleteRejected(old.Token,1),"new token isolated");
Check(s.CompleteRoute(back.Token,2),"new context independent route");
Console.WriteLine($"All {count} mode assertions passed; Unity and real economy not tested.");
