using DragonArena.V5;
using System.Text.Json;

int count = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception("FAIL: " + name);
    count++;
    Console.WriteLine("PASS: " + name);
}
bool Near(float a,float b) => Math.Abs(a-b) < 0.000001f;
using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"REFERENCE_LAYOUT_R2.json")));
var rows = doc.RootElement.GetProperty("anchors").EnumerateArray().Where(x => x.GetProperty("screen").GetString()=="HOME").ToArray();
Check(rows.Length == 17 && HomeLayout.Count == 17,"all 17 home regions");
foreach(var row in rows)
{
    var id=row.GetProperty("id").GetInt32();
    var min=row.GetProperty("anchorMin"); var max=row.GetProperty("anchorMax");
    var b=HomeLayout.Get((HomeRegion)id);
    Check(b.IsValid && Near(b.XMin,min[0].GetSingle()) && Near(b.YMin,min[1].GetSingle()) &&
          Near(b.XMax,max[0].GetSingle()) && Near(b.YMax,max[1].GetSingle()), "locked region "+id);
}
var settings=HomeLayout.Get(HomeRegion.Settings);
foreach(var tile in new[]{HomeRegion.FoodTile,HomeRegion.PitTile})
{
    var child=HomeLayout.Get(tile);
    Check(HomeLayout.TryRelative(child,settings,out var relative) && relative.IsValid &&
        Near(settings.XMin+relative.XMin*settings.Width,child.XMin) &&
        Near(settings.YMin+relative.YMin*settings.Height,child.YMin) &&
        Near(settings.XMin+relative.XMax*settings.Width,child.XMax) &&
        Near(settings.YMin+relative.YMax*settings.Height,child.YMax),"nested tile "+tile);
}
Check(!HomeLayout.TryRelative(HomeLayout.Get(HomeRegion.Play),settings,out _),"unrelated child rejected");
Check(!HomeLayout.TryRelative(settings,new HomeBounds(0,0,0,1),out _),"zero-width parent rejected");
Check(!new HomeBounds(float.NaN,0,1,1).IsValid,"NaN rejected");
Check(!new HomeBounds(0,0,float.PositiveInfinity,1).IsValid,"infinity rejected");
var snapshot=new HomeSnapshot("Owner",long.MaxValue,123,9,0.4f,true,false);
Check(snapshot.Coins==long.MaxValue && snapshot.Nickname=="Owner" && snapshot.BestScore==123 &&
      snapshot.Level==9 && Near(snapshot.XpFraction,0.4f) && snapshot.AudioEnabled && !snapshot.RemoveAdsOwned,"snapshot preserved");
bool Reject(Action a){try{a();return false;}catch(ArgumentOutOfRangeException){return true;}}
Check(Reject(()=>new HomeSnapshot("a",-1,0,0,0,false,false)),"negative coins rejected");
Check(Reject(()=>new HomeSnapshot("a",0,-1,0,0,false,false)),"negative score rejected");
Check(Reject(()=>new HomeSnapshot("a",0,0,-1,0,false,false)),"negative level rejected");
Check(Reject(()=>new HomeSnapshot("a",0,0,0,float.NaN,false,false)),"invalid XP rejected");
Check(Reject(()=>new HomeSnapshot("a",0,0,0,1.01f,false,false)),"out-of-range XP rejected");
Check(Enum.GetValues<HomeAction>().Length==14,"14 action contract");
var gate=new HomeActionGate();
Check(gate.Begin(HomeAction.Play)==0 && gate.Pending==0,"unavailable action rejected");
gate.SetAvailable(HomeAction.Play,true);gate.SetAvailable(HomeAction.Shop,true);
long first=gate.Begin(HomeAction.Play);
Check(first>0 && gate.Pending==first,"available action starts");
Check(gate.Begin(HomeAction.Play)==0 && gate.Begin(HomeAction.Shop)==0,"duplicate and concurrent actions rejected");
Check(!gate.Complete(first+1)&&gate.Pending==first,"stale completion rejected");
Check(gate.Complete(first)&&gate.Pending==0,"matching completion unlocks");
Check(!gate.Complete(first),"duplicate completion rejected");
long second=gate.Begin(HomeAction.Shop);
Check(second>first&&!gate.Complete(first),"new request token isolated");
gate.SetAvailable(HomeAction.Shop,false);
Check(gate.Complete(second)&&!gate.CanRequest(HomeAction.Shop),"availability change retained");
gate.ClearAvailability();
Check(!gate.CanRequest(HomeAction.Play),"clearing availability");
gate.SetAvailable((HomeAction)100,true);
Check(gate.Begin((HomeAction)100)==0,"unknown action rejected");
Console.WriteLine($"All {count} home contract assertions passed; Unity component/scene not compiled.");
