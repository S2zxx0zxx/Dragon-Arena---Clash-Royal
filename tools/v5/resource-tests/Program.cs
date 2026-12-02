using DragonArena.V5;

int count=0;
void Check(bool ok,string name)
{
    if(!ok)throw new Exception("FAIL: "+name);
    count++;Console.WriteLine("PASS: "+name);
}
bool Reject(Action action){try{action();return false;}catch(ArgumentException){return true;}}
// Synthetic resource identities only; not actual Unity GUIDs or save IDs.
int[] sizes={3,13,12,12,12,15};
FoodThemeResource Theme(int i,int size)=>new FoodThemeResource("food"+i,"preview"+i,Enumerable.Range(0,size).Select(j=>$"graphic{i}/{j}"));
var themes=sizes.Select((n,i)=>Theme(i,n)).ToArray();
var pits=Enumerable.Range(0,8).Select(i=>new PitResource("pit"+i,"pit-preview"+i,"mat"+i,"tex"+i)).ToArray();
ResourceCatalog Catalog()=>new ResourceCatalog(themes,pits);
SettingsSnapshot S(long context,long revision,string food="food0",string pit="pit0")=>new SettingsSnapshot(context,revision,food,pit,true);

Check(ResourceCatalog.GraphicCount==67&&sizes.Sum()==67,"locked total");
Check(Reject(()=>new FoodThemeResource("", "p",new[]{"g"})),"empty theme ID");
Check(Reject(()=>new FoodThemeResource("f"," ",new[]{"g"})),"empty preview");
Check(Reject(()=>new FoodThemeResource("f","p",null)),"missing graphics");
Check(Reject(()=>new FoodThemeResource("f","p",Array.Empty<string>())),"empty graphics");
Check(Reject(()=>new FoodThemeResource("f","p",new[]{"g","g"})),"duplicate graphics");
Check(Reject(()=>new FoodThemeResource("f","p",new[]{"g",""})),"invalid graphic ID");
Check(Reject(()=>new FoodThemeResource("f","p",Enumerable.Range(0,68).Select(i=>i.ToString()))),"oversized theme");
Check(Reject(()=>new PitResource("","p","m","t")),"empty pit ID");
Check(Reject(()=>new PitResource("i","","m","t")),"empty pit preview");
Check(Reject(()=>new PitResource("i","p","","t")),"missing material");
Check(Reject(()=>new PitResource("i","p","m","")),"missing texture");
Check(Reject(()=>new ResourceCatalog(null,pits)),"missing themes");
Check(Reject(()=>new ResourceCatalog(themes,null)),"missing pits");
Check(Reject(()=>new ResourceCatalog(themes.Take(5),pits)),"five themes rejected");
Check(Reject(()=>new ResourceCatalog(themes.Append(Theme(6,3)),pits)),"extra theme rejected");
Check(Reject(()=>new ResourceCatalog(themes.Take(5).Append(themes[0]),pits)),"duplicate theme ID rejected");
Check(Reject(()=>new ResourceCatalog(themes.Take(5).Append(Theme(5,14)),pits)),"missing graphic rejected");
var wrongSizes=themes.ToArray();wrongSizes[0]=Theme(0,4);wrongSizes[1]=Theme(1,12);
Check(Reject(()=>new ResourceCatalog(wrongSizes,pits)),"total alone insufficient; distribution checked");
var duplicate=themes.ToArray();duplicate[0]=new FoodThemeResource("food0","preview0",new[]{"graphic1/0","a","b"});
Check(Reject(()=>new ResourceCatalog(duplicate,pits)),"cross-theme duplicate graphic rejected");
Check(Reject(()=>new ResourceCatalog(themes,pits.Take(7))),"missing pit");
Check(Reject(()=>new ResourceCatalog(themes,pits.Append(new PitResource("extra","p","m","t")))),"extra pit");
Check(Reject(()=>new ResourceCatalog(themes,pits.Take(7).Append(pits[0]))),"duplicate pit ID");
Check(Reject(()=>new ResourceCatalog(themes,pits.Take(7).Append(new PitResource("pit7","p","mat0","tex0")))),"duplicate material-texture pair");
var catalog=Catalog();
Check(catalog.TryGetFood("food5",out var sweets)&&sweets.GraphicCount==15,"theme lookup");
Check(!catalog.TryGetFood("Food5",out _)&&!catalog.TryGetFood(null,out _),"strict opaque IDs");
Check(catalog.TryGetPit("pit7",out var arena)&&arena.Texture=="tex7","pit lookup");
Check(!catalog.TryGetPit("unknown",out _)&&!catalog.TryGetPit(null,out _),"unknown pit rejected");
var settings=catalog.CreateSettingsCatalog();
Check(settings.Contains(SettingsAction.SelectFood,"food5")&&settings.Contains(SettingsAction.SelectPit,"pit7"),"V5-06 catalog compatible");
Check(!settings.Contains(SettingsAction.SelectPit,"food5"),"selection types isolated");
var view=new ResourceSelectionView(catalog);
Check(!view.RefreshCommitted(S(1,0))&&view.Current==null,"context required");
Check(view.SwitchContext(1)&&!view.SwitchContext(1),"strict monotonic context");
Check(!view.RefreshCommitted(S(2,0)),"foreign context");
Check(!view.RefreshCommitted(S(1,0,"missing")),"unknown saved food rejected");
Check(!view.RefreshCommitted(S(1,0,pit:"missing")),"unknown saved pit rejected");
Check(view.RefreshCommitted(S(1,0)),"confirmed resource selection");
Check(view.MatchesCurrentPreviews(1,0,"preview0","pit-preview0"),"correct home previews");
Check(!view.MatchesCurrentPreviews(1,0,"preview1","pit-preview0"),"wrong food preview");
Check(!view.MatchesCurrentPreviews(1,0,"preview0","pit-preview1"),"wrong pit preview");
Check(!view.MatchesCurrentPreviews(2,0,"preview0","pit-preview0"),"wrong preview context");
Check(view.Current.MatchesFoodGraphic("food0","graphic0/2"),"correct food appearance");
Check(!view.Current.MatchesFoodGraphic("food0","graphic1/2"),"wrong theme graphic");
Check(!view.Current.MatchesFoodGraphic("food1","graphic0/2"),"wrong theme ID");
Check(view.Current.MatchesPit("pit0","mat0","tex0"),"correct arena pair");
Check(!view.Current.MatchesPit("pit0","mat1","tex0"),"wrong arena material");
Check(!view.Current.MatchesPit("pit0","mat0","tex1"),"wrong arena texture");
Check(!view.RefreshCommitted(S(1,0,"food1","pit1")),"duplicate revision");
var old=view.Current;
Check(view.RefreshCommitted(S(1,1,"food5","pit7")),"new committed selection");
Check(!view.MatchesCurrentPreviews(1,0,"preview0","pit-preview0"),"old revision rejected");
Check(view.MatchesCurrentPreviews(1,1,"preview5","pit-preview7"),"new previews");
Check(old.MatchesFoodGraphic("food0","graphic0/0"),"captured owner projection immutable");
Check(view.SwitchContext(2)&&view.Current==null,"profile switch clears resources");
Check(!view.RefreshCommitted(S(1,2)),"old profile callback rejected");
Check(view.RefreshCommitted(S(2,0,"food2","pit2")),"new profile independent");
var pool=new FoodAppearanceCheck();
Check(!pool.ObserveCheckout(1,1,null,"food2","graphic2/0"),"missing expected selection");
Check(!pool.ObserveCheckout(1,1,view.Current,"food0","graphic0/0"),"stale pool appearance rejected");
Check(pool.ObserveCheckout(1,1,view.Current,"food2","graphic2/0"),"actual checkout verified");
Check(pool.IsActive&&pool.Matches(1,1,"food2","graphic2/0"),"active lease appearance");
Check(!pool.ObserveCheckout(1,2,view.Current,"food2","graphic2/1"),"duplicate checkout while active");
Check(!pool.Matches(1,2,"food2","graphic2/0")&&!pool.Matches(2,1,"food2","graphic2/0"),"foreign generation/match rejected");
Check(!pool.Retire(1,2)&&pool.IsActive,"wrong return ignored");
Check(pool.Retire(1,1)&&!pool.IsActive,"owner return");
Check(!pool.Matches(1,1,"food2","graphic2/0"),"retired callback rejected");
Check(!pool.ObserveCheckout(1,1,view.Current,"food2","graphic2/0"),"generation cannot repeat");
Check(pool.ObserveCheckout(2,2,view.Current,"food2","graphic2/11"),"new match checkout");
Check(!pool.Retire(1,1)&&pool.IsActive,"old return cannot retire new checkout");
Check(pool.Retire(2,2),"new match return");
Check(!pool.ObserveCheckout(1,3,view.Current,"food2","graphic2/0"),"match cannot regress");
bool replay=true;
for(int i=3;i<=10002;i++)
{
    var graphic="graphic2/"+(i%12);
    replay &= pool.ObserveCheckout(2,i,view.Current,"food2",graphic);
    replay &= pool.Matches(2,i,"food2",graphic);
    replay &= !pool.Matches(2,i-1,"food2",graphic);
    replay &= pool.Retire(2,i);
}
Check(replay&&!pool.IsActive,"10000 synthetic checkout-return generations");
Console.WriteLine($"All {count} resource assertions passed; actual Unity resources, pooling and save integration not tested.");
