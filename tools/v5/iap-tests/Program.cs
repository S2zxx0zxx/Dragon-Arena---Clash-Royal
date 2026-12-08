using DragonArena.V5;
using System.Text.Json;
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);checks++;Console.WriteLine("PASS: "+name);}
bool Reject(Action a){try{a();return false;}catch(ArgumentException){return true;}}
var offers=Enum.GetValues<LogicalPaidOffer>();
// Synthetic SKU, localized prices, token digests, and verification only.
BillingProduct Product(LogicalPaidOffer o)=>new BillingProduct(o,"fixture."+o,ObservedPaidCatalog.Consumable(o),"TEST "+o,true);
var catalog=new BillingCatalog(offers.Select(Product));
var skins=new SkinCatalog(Enumerable.Range(0,13).Select(i=>new SkinDefinition("s"+i,"h"+i,"b"+i,100L*i)));
var wheel=new WheelCatalog(Enum.GetValues<WheelPrize>().Concat(Enum.GetValues<WheelPrize>()));
EconomyState Initial(long coins=100,long stock=2)=>new EconomyState("p",0,coins,20,100,1,10,1,5,
    new[]{ModeCard.QuickPlay,ModeCard.Infinity},new[]{"s0"},"s0",new[]{stock,stock,stock,stock},0,0,false,Array.Empty<EconomyReceipt>());
var store=new Store(Initial());
var evidence=new Evidence();
EconomyAuthority Auth(Store st)=>new EconomyAuthority("p",st,evidence,skins,wheel);
var authority=Auth(store);
PaidPurchaseProof Proof(LogicalPaidOffer offer,int token,bool consumed=false,string profile="p")=>
    new PaidPurchaseProof(profile,token.ToString("x64"),offer,consumed);
EconomyResult Run(PaidPurchaseProof proof)
{
    evidence.Proof=proof;
    return authority.Execute(proof.Command(store.Read("p").Revision));
}
Check(Reject(()=>new BillingCatalog(offers.Take(7).Select(Product))),"all eight approved products required");
Check(Reject(()=>new BillingCatalog(offers.Select(o=>new BillingProduct(o,"duplicate",ObservedPaidCatalog.Consumable(o),"TEST",true)))),"duplicate SKU rejected");
Check(Reject(()=>new BillingProduct(LogicalPaidOffer.RemoveAds,"id",true,"TEST",true)),"product type mismatch");
Check(Reject(()=>new BillingProduct(LogicalPaidOffer.Coins1,"id",true,null,true)),"available requires localized price");
Check(Reject(()=>new PaidPurchaseProof("p","raw-token",LogicalPaidOffer.Coins1,false)),"canonical digest required");
Check(Reject(()=>Proof(LogicalPaidOffer.RemoveAds,1,true)),"nonconsumable cannot be consumed");
Check(Reject(()=>new EconomyCommand("p","bad",0,EconomyOperation.FulfillPaid)),"paid offer mandatory");
var p1=Proof(LogicalPaidOffer.Coins1,1);
evidence.Proof=p1;evidence.Valid=false;
Check(authority.Execute(p1.Command(0)).Status==EconomyStatus.Rejected&&store.Read("p").Coins==100,"pending/refunded/unverified proof no grant");
evidence.Valid=true;
var paid=Run(p1);
Check(paid.Status==EconomyStatus.Committed&&paid.State.Coins==5100&&p1.MayConfirm(paid),"coin pack atomic grant before confirm");
var replay=Run(p1);
Check(replay.Status==EconomyStatus.Duplicate&&replay.State.Coins==5100&&p1.MayConfirm(replay),"same token no duplicate grant");
Check(Run(Proof(LogicalPaidOffer.Coins2,1)).Status==EconomyStatus.Rejected,"same token cannot change offer");
Check(Run(Proof(LogicalPaidOffer.Coins2,2)).State.Coins==15100,"coin pack two");
Check(Run(Proof(LogicalPaidOffer.Coins3,3)).State.Coins==30100,"coin pack three");
var pack=Run(Proof(LogicalPaidOffer.BoosterPack,4));
Check(pack.Status==EconomyStatus.Committed&&Enum.GetValues<HudBooster>().All(k=>pack.State.Count(k)==22),"20 each four boosters");
var ads=Run(Proof(LogicalPaidOffer.RemoveAds,5));
Check(ads.Status==EconomyStatus.Committed&&ads.State.RemoveAds,"remove ads permanent grant");
var allSkins=Run(Proof(LogicalPaidOffer.AllSkins,6));
Check(allSkins.Status==EconomyStatus.Committed&&allSkins.State.CopySkins().Length==13&&allSkins.State.Equipped=="s0","all eligible skins no auto equip");
var allModes=Run(Proof(LogicalPaidOffer.AllModes,7));
Check(allModes.Status==EconomyStatus.Committed&&allModes.State.CopyModes().Length==5,"only five active modes");
var full=Run(Proof(LogicalPaidOffer.FullUnlock,8));
Check(full.Status==EconomyStatus.Committed&&full.State.RemoveAds&&full.State.CopyModes().Length==5&&full.State.CopySkins().Length==13&&full.State.Coins==30100,"full unlock no extra coins");
Check(Run(Proof(LogicalPaidOffer.FullUnlock,8)).Status==EconomyStatus.Duplicate,"restore existing entitlement idempotent");
Check(Run(Proof(LogicalPaidOffer.Coins1,9,true)).Status==EconomyStatus.Rejected,"consumed missing receipt cannot restore coins");
Check(Run(Proof(LogicalPaidOffer.Coins1,1,true)).Status==EconomyStatus.Duplicate,"consumed known receipt replay");
evidence.Valid=false;
Check(authority.Execute(p1.Command(store.Read("p").Revision)).Status==EconomyStatus.Rejected,"revalidate revoked status even on replay");
evidence.Valid=true;evidence.Proof=Proof(LogicalPaidOffer.Coins1,1,profile:"other");
Check(authority.Execute(p1.Command(store.Read("p").Revision)).Status==EconomyStatus.Rejected,"foreign proof rejected");
var late=Proof(LogicalPaidOffer.Coins1,10);store.Fault=2;
var lost=Run(late);
Check(lost.Status==EconomyStatus.RecoveryRequired&&!late.MayConfirm(lost)&&store.Read("p").Coins==35100,"lost commit acknowledgment blocks confirmation");
Check(Run(late).Status==EconomyStatus.RecoveryRequired&&authority.Recover(),"recovery required");
Check(Run(late).Status==EconomyStatus.Duplicate&&store.Read("p").Coins==35100,"recovered receipt no duplicate");
var before=Proof(LogicalPaidOffer.Coins1,11);store.Fault=1;
Check(Run(before).Status==EconomyStatus.RecoveryRequired&&store.Read("p").Coins==35100,"before commit failure no grant");
Check(authority.Recover()&&Run(before).Status==EconomyStatus.Committed,"same token retry after recovery");
var overflow=new Store(Initial(long.MaxValue,long.MaxValue));
var overflowAuth=Auth(overflow);evidence.Proof=Proof(LogicalPaidOffer.Coins1,12);
Check(overflowAuth.Execute(evidence.Proof.Command(0)).Status==EconomyStatus.Rejected,"coin overflow rejected");
evidence.Proof=Proof(LogicalPaidOffer.BoosterPack,13);
Check(overflowAuth.Execute(evidence.Proof.Command(0)).Status==EconomyStatus.Rejected&&overflow.Read("p").Revision==0,"booster overflow atomic");
var ui=new CoinShopState(catalog);
Check(!ui.CanReward&&!ui.CanRestore&&!ui.CanBuy(LogicalPaidOffer.Coins1),"default unavailable");
Check(ui.SwitchContext(1)&&ui.Refresh(store.Read("p").Boosters(1,1),new[]{LogicalPaidOffer.RemoveAds},Array.Empty<LogicalPaidOffer>()),"owner projection");
ui.SetAvailability(true,true,true,true);
Check(ui.Status(LogicalPaidOffer.RemoveAds)==OfferState.Owned&&!ui.CanBuy(LogicalPaidOffer.RemoveAds),"owned permanent offer disabled");
Check(ui.Price(LogicalPaidOffer.Coins1)=="TEST Coins1"&&ui.CanBuy(LogicalPaidOffer.Coins1),"localized provider price");
var req=ui.Begin(CoinShopAction.Buy,LogicalPaidOffer.Coins1);
Check(req.ProductId=="fixture.Coins1"&&ui.Status(LogicalPaidOffer.Coins1)==OfferState.Pending&&!ui.CanRestore,"single active request");
Check(!ui.Complete(req.Token,2)&&ui.Refresh(store.Read("p").Boosters(1,2),new[]{LogicalPaidOffer.RemoveAds},new[]{LogicalPaidOffer.Coins1}),"pending payment projected");
Check(ui.Complete(req.Token,1)&&!ui.CanBuy(LogicalPaidOffer.Coins1),"pending remains after request completion");
var restore=ui.Begin(CoinShopAction.Restore);
Check(restore!=null&&restore.Offer==null&&ui.Complete(restore.Token,1),"restore request only");
var free=ui.Begin(CoinShopAction.FreeCoins);
Check(free!=null&&ui.SwitchContext(2)&&!ui.Complete(free.Token,1)&&!ui.CanReward,"old profile callbacks rejected");
Check(!ui.Refresh(store.Read("p").Boosters(1,3),Array.Empty<LogicalPaidOffer>(),Array.Empty<LogicalPaidOffer>()),"foreign inventory rejected");
Check(ui.Refresh(store.Read("p").Boosters(2,0),Array.Empty<LogicalPaidOffer>(),Array.Empty<LogicalPaidOffer>()),"new profile projection");
Check(!ui.Refresh(store.Read("p").Boosters(2,1),new[]{LogicalPaidOffer.Coins1},Array.Empty<LogicalPaidOffer>()),"consumable not permanent owned");
Check(CoinShopLayout.Cards==9,"nine-card contract");
using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"REFERENCE_LAYOUT_R2.json")));
var anchors=doc.RootElement.GetProperty("anchors").EnumerateArray().Where(x=>x.GetProperty("screen").GetString()=="SHOP").ToDictionary(x=>x.GetProperty("element").GetString());
foreach(var item in new[]{("Back",CoinShopLayout.Back),("Title",CoinShopLayout.Title),("Coins",CoinShopLayout.Coins),("Inventory row",CoinShopLayout.Inventory),("Card reference",CoinShopLayout.Card),("Card artwork",CoinShopLayout.Artwork),("Info row 1",CoinShopLayout.Info1),("Info row 2",CoinShopLayout.Info2),("Action",CoinShopLayout.Action),("Scrollbar",CoinShopLayout.Scrollbar)})
{
 var row=anchors[item.Item1];var min=row.GetProperty("anchorMin");var max=row.GetProperty("anchorMax");var b=item.Item2;
 Check(b.IsValid&&Math.Abs(b.XMin-min[0].GetSingle())<.000001&&Math.Abs(b.YMin-min[1].GetSingle())<.000001&&Math.Abs(b.XMax-max[0].GetSingle())<.000001&&Math.Abs(b.YMax-max[1].GetSingle())<.000001,"R2 "+item.Item1);
}
Console.WriteLine($"All {checks} IAP assertions passed; actual Play Billing, global token verification and durable disk not tested.");
sealed class Store:IEconomyStore
{
 private EconomyState current;
 public int Fault;
 public Store(EconomyState s){current=s;}
 public EconomyState Read(string p)=>current.ProfileId==p?current:throw new InvalidOperationException();
 public SaveOutcome TryCommit(EconomyState expected,EconomyState candidate)
 {
  if(expected.Revision!=current.Revision)return SaveOutcome.Conflict;
  int fault=Fault;Fault=0;
  if(fault==1)return SaveOutcome.Unknown;
  current=candidate;return fault==2?SaveOutcome.Unknown:SaveOutcome.Committed;
 }
}
sealed class Evidence:IEconomyEvidence,IPaidPurchaseEvidence
{
 public PaidPurchaseProof Proof;public bool Valid=true;
 public bool TryVerifiedPurchase(EconomyCommand c,out PaidPurchaseProof p){p=Proof;return Valid;}
 public bool CanConsumeBooster(EconomyCommand c,EconomyState s)=>false;
 public bool TryEarned(EconomyCommand c,out string id){id=null;return false;}
 public bool TryWheel(EconomyCommand c,EconomyState s,out int slot,out long unix){slot=0;unix=0;return false;}
 public bool TryMatch(EconomyCommand c,out MatchAward award){award=null;return false;}
}
