using DragonArena.V5;
using System.Text.Json;
int count=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);count++;Console.WriteLine("PASS: "+name);}
bool Reject(Action a){try{a();return false;}catch(ArgumentException){return true;}}
bool Near(float a,float b)=>Math.Abs(a-b)<0.000001f;
// All IDs/prices below are synthetic test fixtures, not the original catalog.
SkinDefinition D(int i,long? price)=>new SkinDefinition("s"+i,"h"+i,"b"+i,price);
var entries=Enumerable.Range(0,13).Select(i=>D(i,i==12?null:100L*i)).ToArray();
var catalog=new SkinCatalog(entries);
SkinSnapshot S(long context,long revision,long coins,string equipped="s0",params string[] more)
    =>new SkinSnapshot(catalog,context,revision,coins,equipped,new[]{"s0","s1"}.Concat(more));
Check(SkinCatalog.Count==13,"locked count");
Check(Reject(()=>new SkinDefinition("","h","b",1)),"invalid ID");
Check(Reject(()=>new SkinDefinition("s","","b",1)),"invalid head");
Check(Reject(()=>new SkinDefinition("s","h","",1)),"invalid body");
Check(Reject(()=>D(0,-1)),"negative price");
Check(Reject(()=>new SkinCatalog(null)),"missing catalog");
Check(Reject(()=>new SkinCatalog(entries.Take(12))),"missing skin");
Check(Reject(()=>new SkinCatalog(entries.Append(D(13,1)))),"extra skin");
Check(Reject(()=>new SkinCatalog(entries.Take(12).Append(entries[0]))),"duplicate skin");
Check(Reject(()=>new SkinCatalog(entries.Take(12).Append(new SkinDefinition("extra","h0","extra-body",1)))),"duplicate head");
Check(Reject(()=>new SkinCatalog(entries.Take(12).Append(new SkinDefinition("extra","extra-head","b0",1)))),"duplicate body");
Check(catalog.At(12).Price==null&&!catalog.TryGet("S0",out _)&&!catalog.TryGet(null,out _),"unknown price and exact IDs");
Check(catalog.TryGet("s2",out var d)&&d.Price==200&&d.Head=="h2"&&d.Body=="b2","opaque pair mapping");
Check(Reject(()=>S(0,0,0))&&Reject(()=>S(1,-1,0))&&Reject(()=>S(1,0,-1)),"snapshot boundaries");
Check(Reject(()=>S(1,0,0,"s2")),"equipped must be owned");
Check(Reject(()=>S(1,0,0,"s0","s1")),"duplicate owned ID");
Check(Reject(()=>S(1,0,0,"s0","missing")),"unknown owned ID");
Check(SkinShopLayout.CardWidth==176&&SkinShopLayout.CardPitch==189&&SkinShopLayout.CardHeight==236,"reference card dimensions");
using var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"REFERENCE_LAYOUT_R2.json")));
var anchors=json.RootElement.GetProperty("anchors").EnumerateArray().Where(x=>x.GetProperty("screen").GetString()=="SKINS").ToDictionary(x=>x.GetProperty("element").GetString());
foreach(var item in new[]{("Back",SkinShopLayout.Back),("Title",SkinShopLayout.Title),("Coins",SkinShopLayout.Coins),
    ("Scrollbar",SkinShopLayout.Scrollbar),("First skin card",SkinShopLayout.FirstCard),("Card artwork",SkinShopLayout.Artwork),
    ("Ownership / price",SkinShopLayout.Ownership),("Equip / Buy",SkinShopLayout.Action),("Snake preview",SkinShopLayout.Preview)})
{
    var row=anchors[item.Item1];var min=row.GetProperty("anchorMin");var max=row.GetProperty("anchorMax");var b=item.Item2;
    Check(b.IsValid&&Near(b.XMin,min[0].GetSingle())&&Near(b.YMin,min[1].GetSingle())&&
        Near(b.XMax,max[0].GetSingle())&&Near(b.YMax,max[1].GetSingle()),"R2 "+item.Item1);
}
Check(HomeLayout.TryRelative(SkinShopLayout.Artwork,SkinShopLayout.FirstCard,out _)&&
    HomeLayout.TryRelative(SkinShopLayout.Action,SkinShopLayout.FirstCard,out _),"card child bounds");
var s=new SkinShopState(catalog);
Check(!s.Refresh(S(1,0,500))&&s.Status("s0")==SkinCardStatus.Unknown,"context required");
Check(s.SwitchContext(1)&&!s.SwitchContext(1),"strict context");
Check(!s.Refresh(S(2,0,500))&&s.Refresh(S(1,0,200)),"authoritative context");
Check(!s.Refresh(S(1,0,1000)),"duplicate revision");
Check(s.Status("s0")==SkinCardStatus.Equipped&&s.Status("s1")==SkinCardStatus.Owned&&
    s.Status("s2")==SkinCardStatus.Locked&&s.Status("missing")==SkinCardStatus.Unknown,"three card states");
Check(s.TryGetEquipped(out var equipped)&&equipped.Id=="s0","confirmed preview pair");
Check(!s.CanEquip("s1")&&!s.CanBuy("s2"),"default availability disabled");
s.SetAvailability(true,true,false,true);
Check(s.CanEquip("s1")&&!s.CanEquip("s0")&&!s.CanEquip("s2"),"owned equip only");
Check(!s.CanBuy("s2")&&s.BeginBuy("s2")==null,"V5-26 purchase gate");
var equip=s.BeginEquip("s1");
Check(equip!=null&&equip.Action==SkinAction.Equip&&equip.QuotedPrice==null,"equip request");
Check(s.Current.EquippedId=="s0"&&s.BeginShop()==null,"no optimistic equip or duplicate route");
Check(!s.CompleteRoute(equip.Token,1),"equip cannot acknowledge route");
Check(!s.CompleteCommitted(equip.Token,1,S(1,0,200,"s1")),"commit revision must advance");
Check(!s.CompleteCommitted(equip.Token,1,S(1,1,200)),"requested equip required");
Check(!s.CompleteCommitted(equip.Token,2,S(2,1,200,"s1")),"wrong context");
Check(s.CompleteCommitted(equip.Token,1,S(1,1,200,"s1"))&&s.Status("s1")==SkinCardStatus.Equipped,"committed equip");
Check(!s.CompleteCommitted(equip.Token,1,S(1,2,200,"s1")),"duplicate ack rejected");
s.SetAvailability(true,true,true,true);
Check(!s.CanBuy("s12")&&!s.CanBuy("s1")&&!s.CanBuy("s0"),"unknown price and owned purchase blocked");
var buy=s.BeginBuy("s2");
Check(buy!=null&&buy.Action==SkinAction.Buy&&buy.QuotedPrice==200&&buy.BaseRevision==1,"exact balance quote");
Check(s.Current.Coins==200&&s.Status("s2")==SkinCardStatus.Locked,"no optimistic grant or debit");
Check(s.BeginBuy("s2")==null&&!s.CompleteRoute(buy.Token,1),"duplicate buy and wrong completion rejected");
Check(!s.CompleteCommitted(buy.Token,1,S(1,2,0,"s1")),"purchase requires actual ownership");
Check(!s.CompleteCommitted(buy.Token+1,1,S(1,2,0,"s1","s2")),"wrong token");
Check(s.CompleteCommitted(buy.Token,1,S(1,2,0,"s1","s2")),"owner-confirmed purchase");
Check(s.Status("s2")==SkinCardStatus.Owned&&s.Current.EquippedId=="s1","no invented auto-equip");
var poor=s.BeginBuy("s3");
Check(poor!=null&&poor.Action==SkinAction.Shop&&poor.QuotedPrice==300,"insufficient balance shop route");
Check(!s.CompleteCommitted(poor.Token,1,S(1,3,0,"s1","s2","s3")),"shop cannot acknowledge purchase");
Check(s.CompleteRoute(poor.Token,1)&&!s.Current.Owns("s3"),"navigation only");
s.SetAvailability(true,true,true,false);
Check(!s.CanBuy("s3"),"no available shop");
Check(s.Refresh(S(1,3,1000,"s1","s2")),"new balance");
var fail=s.BeginBuy("s3");
Check(s.CompleteRejected(fail.Token,1)&&s.Current.Coins==1000&&!s.Current.Owns("s3"),"failure no mutation");
var later=s.BeginBuy("s3");
Check(s.Refresh(S(1,5,650,"s1","s2","s3")),"newer observed ownership");
Check(s.CompleteCommitted(later.Token,1,S(1,4,700,"s1","s2","s3"))&&s.Current.Coins==650,"late ack no rollback");
var old=s.BeginEquip("s3");
Check(s.SwitchContext(2)&&s.Current==null&&s.Pending==null&&!s.TryGetEquipped(out _),"profile clears preview and request");
Check(!s.CompleteCommitted(old.Token,1,S(1,6,650,"s3","s2","s3")),"stale profile commit rejected");
Check(s.Refresh(S(2,0,0))&&!s.CanEquip("s1"),"availability reset");
s.SetAvailability(true,true,false,true);
var back=s.BeginBack();
Check(back!=null&&back.Token>old.Token&&!s.CompleteRejected(old.Token,1),"new token isolated");
Check(s.CompleteRoute(back.Token,2),"back route");
Console.WriteLine($"All {count} skin assertions passed; actual Unity rendering, drag events and durable transactions not tested.");
