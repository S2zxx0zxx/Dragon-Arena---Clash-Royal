using DragonArena.V5;

int count = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception("FAIL: " + name);
    count++;
    Console.WriteLine("PASS: " + name);
}
bool Reject(Action a)
{
    try { a(); return false; }
    catch (ArgumentException) { return true; }
}
// Synthetic identifiers only; no production IDs are assumed.
string[] foods = Enumerable.Range(0,6).Select(i => "test-food-"+i).ToArray();
string[] pits = Enumerable.Range(0,8).Select(i => "test-pit-"+i).ToArray();
var catalog = new SettingsCatalog(foods,pits);
Check(SettingsCatalog.FoodCount==6 && SettingsCatalog.PitCount==8,"locked catalog counts");
Check(Reject(()=>new SettingsCatalog(foods.Take(5),pits)),"missing food theme rejected");
Check(Reject(()=>new SettingsCatalog(foods,pits.Append("extra"))),"extra pit rejected");
Check(Reject(()=>new SettingsCatalog(foods.Select(x=>foods[0]),pits)),"duplicate IDs rejected");
Check(Reject(()=>new SettingsCatalog(foods,pits.Select(x=>" "))),"blank IDs rejected");
Check(Reject(()=>new SettingsCatalog(null,pits)),"null catalog rejected");
Check(catalog.Contains(SettingsAction.SelectFood,foods[0]) && catalog.Contains(SettingsAction.SelectPit,pits[0]),"valid distinct catalogs");
Check(!catalog.Contains(SettingsAction.SelectPit,foods[0]) && !catalog.Contains(SettingsAction.SetAudio,foods[0]),"cross-catalog IDs rejected");
Check(!catalog.Contains(SettingsAction.SelectFood,foods[0].ToUpperInvariant()),"case-sensitive stable ID");
SettingsSnapshot S(long c,long r,int f=0,int p=0,bool a=true) => new SettingsSnapshot(c,r,foods[f],pits[p],a);
var state = new SettingsViewState(catalog);
Check(state.Current==null && state.Pending==null,"initial empty state");
Check(!state.Refresh(S(1,0)),"no projection before context");
Check(state.SwitchContext(1) && !state.SwitchContext(1),"strict context epoch");
Check(!state.Refresh(S(2,0)),"foreign context rejected");
Check(!state.Refresh(new SettingsSnapshot(1,0,"unknown",pits[0],true)),"unknown saved selection rejected not silently reset");
Check(state.Refresh(S(1,0)) && !state.Refresh(S(1,0,1)),"initial snapshot and duplicate revision guard");
Check(!state.CanRequest(SettingsAction.SelectFood),"default unavailable");
state.SetAvailable(SettingsAction.SelectFood,true);
state.SetAvailable(SettingsAction.SelectPit,true);
state.SetAvailable(SettingsAction.SetAudio,true);
Check(!state.CanSelect(SettingsAction.SelectFood,foods[0]),"unchanged selection no-op");
Check(state.BeginSelection(SettingsAction.SelectFood,pits[0])==null,"invalid selection request");
var food = state.BeginSelection(SettingsAction.SelectFood,foods[1]);
Check(food!=null && food.IsMutation && food.Context==1 && food.BaseRevision==0,"food request scoped");
Check(state.Current.FoodId==foods[0],"no optimistic preview");
Check(state.BeginSelection(SettingsAction.SelectPit,pits[1])==null && state.BeginAudio(false)==null,"concurrent request rejected");
Check(!state.CompleteRoute(food.Token,1),"mutation cannot complete as route");
Check(!state.CompleteCommitted(food.Token,1,S(1,0,1)),"no newer durable commit");
Check(!state.CompleteCommitted(food.Token,1,S(1,1,2)),"wrong committed selection rejected");
Check(!state.CompleteCommitted(food.Token+1,1,S(1,1,1)),"wrong token");
Check(!state.CompleteCommitted(food.Token,2,S(2,1,1)),"wrong context");
Check(state.CompleteCommitted(food.Token,1,S(1,1,1)) && state.Current.FoodId==foods[1],"confirmed food selection");
Check(!state.CompleteCommitted(food.Token,1,S(1,2,1)),"duplicate completion rejected");
var pit=state.BeginSelection(SettingsAction.SelectPit,pits[2]);
Check(state.CompleteRejected(pit.Token,1) && state.Current.PitId==pits[0],"failed save retains preview");
Check(state.BeginAudio(true)==null,"same audio state no-op");
var mute=state.BeginAudio(false);
Check(mute!=null && mute.IsMutation && !mute.AudioEnabled,"mute request");
Check(state.Refresh(S(1,4,3,4,false)),"newer external settings snapshot");
Check(state.CompleteCommitted(mute.Token,1,S(1,2,1,0,false)),"already observed committed audio acknowledged");
Check(state.Current.Revision==4 && state.Current.FoodId==foods[3] && state.Current.PitId==pits[4],"no stale rollback");
var conflict=state.BeginSelection(SettingsAction.SelectFood,foods[4]);
Check(state.Refresh(S(1,6,5,4,false)),"external conflicting selection");
Check(!state.CompleteCommitted(conflict.Token,1,S(1,5,4,4,false)),"superseded selection rejected");
Check(state.CompleteRejected(conflict.Token,1),"conflict retired");
Check(state.BeginRoute(SettingsAction.PrivacyPolicy)==null,"unverified privacy route unavailable");
state.SetAvailable(SettingsAction.PrivacyPolicy,true);
state.SetAvailable(SettingsAction.CloudBackup,true);
state.SetAvailable(SettingsAction.DeleteProgress,true);
state.SetAvailable(SettingsAction.Help,true);
Check(state.BeginRoute(SettingsAction.SetAudio)==null,"mutation not route");
foreach(var action in new[]{SettingsAction.PrivacyPolicy,SettingsAction.CloudBackup,SettingsAction.DeleteProgress,SettingsAction.Help})
{
    var route=state.BeginRoute(action);
    Check(route!=null && !route.IsMutation && route.SelectionId==null,"route only "+action);
    Check(!state.CompleteCommitted(route.Token,1,S(1,7,5,4,false)),"route cannot mutate "+action);
    Check(state.CompleteRoute(route.Token,1),"navigation acknowledgment "+action);
}
var old=state.BeginAudio(true);
Check(state.SwitchContext(2) && state.Current==null && state.Pending==null,"profile switch clears view");
Check(!state.CompleteCommitted(old.Token,1,S(1,7,5,4,true)),"stale cross-profile completion");
Check(state.Refresh(S(2,0)) && !state.CanRequest(SettingsAction.SetAudio),"availability reset on context switch");
state.SetAvailable(SettingsAction.SetAudio,true);
var next=state.BeginAudio(false);
Check(next.Token>old.Token && !state.CompleteRejected(old.Token,1),"old rejection cannot unlock current request");
Check(state.CompleteCommitted(next.Token,2,S(2,1,0,0,false)),"new scope commits independently");
state.SetAvailable((SettingsAction)100,true);
Check(state.BeginRoute((SettingsAction)100)==null,"unknown route rejected");
Check(Reject(()=>new SettingsSnapshot(0,0,foods[0],pits[0],true)),"invalid context");
Check(Reject(()=>new SettingsSnapshot(1,-1,foods[0],pits[0],true)),"invalid revision");
Check(Reject(()=>new SettingsSnapshot(1,0,null,pits[0],true)),"missing selection ID");
Console.WriteLine($"All {count} settings assertions passed; Unity and actual persistence not tested.");
