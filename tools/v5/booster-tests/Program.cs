using DragonArena.V5;
using System.Text.Json;
int count=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);count++;Console.WriteLine("PASS: "+name);}
bool Reject(Action a){try{a();return false;}catch(ArgumentException){return true;}}
bool Near(float a,float b)=>Math.Abs(a-b)<0.000001f;
BoosterInventorySnapshot S(long c,long r,long coins,long zoom=0,long magnet=0,long score=0,long speed=0)
    =>new BoosterInventorySnapshot(c,r,coins,zoom,magnet,score,speed);
BoosterCommit C(BoosterShopRequest request,BoosterInventorySnapshot snapshot,long debit,int grant=1,bool earned=false,
    HudBooster? kind=null,BoosterShopAction? action=null,long? token=null,long? baseRevision=null,string receipt="synthetic-receipt")
    =>new BoosterCommit(receipt,request.Context,token??request.Token,baseRevision??request.BaseRevision,
        action??request.Action,kind??request.Kind.Value,debit,grant,earned,snapshot);
Check(BoosterShopCatalog.KindCount==4&&BoosterShopCatalog.CardCount==8&&BoosterShopCatalog.GrantQuantity==1,"locked catalog");
Check(BoosterShopCatalog.Price(HudBooster.ZoomOut)==500&&BoosterShopCatalog.Price(HudBooster.Magnet)==750&&
    BoosterShopCatalog.Price(HudBooster.ScoreDouble)==1000,"observed coin quotes");
Check(BoosterShopCatalog.Price(HudBooster.Speed)==null,"speed price unknown");
Check(Reject(()=>BoosterShopCatalog.Price((HudBooster)99)),"unknown kind rejected");
Check(Reject(()=>BoosterShopCatalog.KindAt(-1))&&Reject(()=>BoosterShopCatalog.OfferAt(8)),"card boundaries");
for(int i=0;i<8;i++)
    Check(BoosterShopCatalog.KindAt(i)==(HudBooster)(i/2)&&
        BoosterShopCatalog.OfferAt(i)==(i%2==0?BoosterOffer.Coin:BoosterOffer.Video),"alternating offer "+i);
Check(BoosterShopLayout.CardWidth==216&&BoosterShopLayout.CardHeight==353&&BoosterShopLayout.CardPitch==228,"card geometry");
using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"REFERENCE_LAYOUT_R2.json")));
var anchors=doc.RootElement.GetProperty("anchors").EnumerateArray().Where(x=>x.GetProperty("screen").GetString()=="BOOSTERS").ToDictionary(x=>x.GetProperty("element").GetString());
foreach(var item in new[]{("Back",BoosterShopLayout.Back),("Title",BoosterShopLayout.Title),("Coins",BoosterShopLayout.Coins),
    ("Inventory row",BoosterShopLayout.Inventory),("Card reference",BoosterShopLayout.Card),("Card artwork",BoosterShopLayout.Artwork),
    ("Info row 1",BoosterShopLayout.Info1),("Info row 2",BoosterShopLayout.Info2),("Action",BoosterShopLayout.Action),("Scrollbar",BoosterShopLayout.Scrollbar)})
{
    var row=anchors[item.Item1];var min=row.GetProperty("anchorMin");var max=row.GetProperty("anchorMax");var b=item.Item2;
    Check(b.IsValid&&Near(b.XMin,min[0].GetSingle())&&Near(b.YMin,min[1].GetSingle())&&
        Near(b.XMax,max[0].GetSingle())&&Near(b.YMax,max[1].GetSingle()),"R2 "+item.Item1);
}
Check(Reject(()=>S(0,0,0))&&Reject(()=>S(1,-1,0))&&Reject(()=>S(1,0,-1)),"snapshot scope boundaries");
Check(Reject(()=>S(1,0,0,zoom:-1))&&Reject(()=>S(1,0,0,magnet:-1))&&
    Reject(()=>S(1,0,0,score:-1))&&Reject(()=>S(1,0,0,speed:-1)),"negative stock rejected");
var snapshot=S(1,0,500,7,8,9,10);
Check(snapshot.Count(HudBooster.ZoomOut)==7&&snapshot.Count(HudBooster.Magnet)==8&&
    snapshot.Count(HudBooster.ScoreDouble)==9&&snapshot.Count(HudBooster.Speed)==10,"actual counts not sample x3");
Check(Reject(()=>snapshot.Count((HudBooster)99)),"unknown count rejected");
var s=new BoosterShopState();
Check(!s.Refresh(snapshot)&&!s.CanBuy(HudBooster.ZoomOut),"context required");
Check(s.SwitchContext(1)&&!s.SwitchContext(1),"strict context");
Check(!s.Refresh(S(2,0,500))&&s.Refresh(snapshot),"authoritative context only");
Check(!s.Refresh(S(1,0,9999)),"stale revision");
Check(!s.CanBuy(HudBooster.ZoomOut)&&!s.CanWatch(HudBooster.ZoomOut),"disabled by default");
s.SetAvailability(true,false,true,true);
Check(!s.CanBuy(HudBooster.ZoomOut)&&!s.CanWatch(HudBooster.ZoomOut),"V5-26 gate covers both grant paths");
s.SetAvailability(true,true,false,true);
Check(s.CanBuy(HudBooster.ZoomOut)&&!s.CanWatch(HudBooster.ZoomOut),"video requires separate verified availability");
Check(!s.CanBuy(HudBooster.Speed)&&s.BeginBuy(HudBooster.Speed)==null,"unknown speed price fails closed");
Check(!s.CanBuy((HudBooster)99)&&!s.CanWatch((HudBooster)99),"unknown offer");
var buy=s.BeginBuy(HudBooster.ZoomOut);
Check(buy!=null&&buy.Action==BoosterShopAction.Buy&&buy.Quote==500&&buy.BaseRevision==0,"exact balance quote");
Check(s.Current.Coins==500&&s.Current.Count(HudBooster.ZoomOut)==7,"no optimistic mutation");
Check(s.BeginBuy(HudBooster.ZoomOut)==null&&s.BeginBack()==null,"one pending request");
Check(!s.CompleteRoute(buy.Token,1),"route cannot complete mutation");
Check(Reject(()=>C(buy,S(1,0,0,8,8,9,10),500)),"commit must be newer");
Check(Reject(()=>C(buy,S(1,1,0,8,8,9,10),500,receipt:"")),"receipt required");
Check(!s.CompleteCommitted(C(buy,S(1,1,0,8,8,9,10),499)),"exact debit evidence required");
Check(!s.CompleteCommitted(C(buy,S(1,1,0,8,8,9,10),500,2)),"one booster only");
Check(!s.CompleteCommitted(C(buy,S(1,1,0,8,8,9,10),500,earned:true)),"coin receipt not video");
Check(!s.CompleteCommitted(C(buy,S(1,1,0,8,8,9,10),500,kind:HudBooster.Magnet)),"wrong booster");
Check(!s.CompleteCommitted(C(buy,S(1,1,0,8,8,9,10),500,token:buy.Token+1)),"wrong token");
Check(!s.CompleteCommitted(C(buy,S(1,2,0,8,8,9,10),500,baseRevision:1)),"wrong base revision");
var committed=C(buy,S(1,1,0,8,8,9,10),500);
Check(s.CompleteCommitted(committed)&&s.Current.Coins==0&&s.Current.Count(HudBooster.ZoomOut)==8,"owner confirmed acquisition");
Check(!s.CompleteCommitted(committed),"duplicate completion rejected");
var poor=s.BeginBuy(HudBooster.Magnet);
Check(poor!=null&&poor.Action==BoosterShopAction.Shop&&poor.Quote==750,"insufficient funds shop route");
Check(!s.CompleteCommitted(C(poor,S(1,2,0,8,9,9,10),750,action:BoosterShopAction.Buy)),"shop route cannot grant");
Check(s.CompleteRoute(poor.Token,1)&&s.Current.Count(HudBooster.Magnet)==8,"navigation only");
s.SetAvailability(true,true,true,false);
Check(!s.CanBuy(HudBooster.Magnet),"insufficient and no shop");
var watch=s.BeginWatch(HudBooster.Speed);
Check(watch!=null&&watch.Action==BoosterShopAction.Watch&&watch.Quote==null,"speed video independent of unknown price");
Check(!s.CompleteCommitted(C(watch,S(1,2,0,8,8,9,11),0)),"unearned impression or close cannot grant");
Check(!s.CompleteCommitted(C(watch,S(1,2,0,8,8,9,11),1,earned:true)),"video receipt cannot debit");
Check(!s.CompleteCommitted(C(watch,S(1,2,0,8,8,9,11),0,earned:true,kind:HudBooster.Magnet)),"video reward must correspond");
Check(s.BeginWatch(HudBooster.Magnet)==null,"duplicate concurrent video blocked");
Check(s.CompleteCommitted(C(watch,S(1,2,0,8,8,9,11),0,earned:true))&&s.Current.Count(HudBooster.Speed)==11,"earned committed reward");
var canceled=s.BeginWatch(HudBooster.Magnet);
Check(s.CompleteRejected(canceled.Token,1)&&s.Current.Count(HudBooster.Magnet)==8,"unearned cancellation unchanged");
Check(!s.CompleteCommitted(C(canceled,S(1,3,0,8,9,9,11),0,earned:true)),"retired callback cannot mutate view");
var late=s.BeginWatch(HudBooster.Magnet);
Check(s.Refresh(S(1,4,20,8,7,9,11)),"newer owner projection accepted");
Check(s.CompleteCommitted(C(late,S(1,3,0,8,9,9,11),0,earned:true))&&s.Current.Revision==4&&s.Current.Count(HudBooster.Magnet)==7,"late receipt cannot roll back later spending");
var prior=s.BeginWatch(HudBooster.Magnet);
Check(s.SwitchContext(2)&&s.Current==null&&s.Pending==null,"profile change clears state");
Check(!s.CompleteCommitted(C(prior,S(1,5,20,8,8,9,11),0,earned:true)),"foreign profile receipt rejected");
Check(s.Refresh(S(2,0,long.MaxValue,long.MaxValue))&&!s.CanWatch(HudBooster.Speed),"availability reset");
s.SetAvailability(true,true,true,true);
Check(!s.CanBuy(HudBooster.ZoomOut)&&!s.CanWatch(HudBooster.ZoomOut),"max stock cannot request additional grant");
Check(s.CanBuy(HudBooster.Magnet)&&s.CanWatch(HudBooster.Speed),"other stock independent");
var back=s.BeginBack();
Check(back.Token>prior.Token&&!s.CompleteRejected(prior.Token,1),"stale token isolated");
Check(s.CompleteRoute(back.Token,2),"owner back acknowledgment");
Console.WriteLine($"All {count} booster assertions passed; actual Unity, SDK earned events and durable transaction authority not tested.");
