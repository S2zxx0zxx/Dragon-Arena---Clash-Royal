using DragonArena.V5;

int count = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception("FAIL: " + name);
    count++;
    Console.WriteLine("PASS: " + name);
}
bool Reject(Action action)
{
    try { action(); return false; }
    catch (ArgumentOutOfRangeException) { return true; }
}
var topics = new[] { HelpTopic.Controls, HelpTopic.QuickPlay, HelpTopic.Infinity,
    HelpTopic.BattleRoyale, HelpTopic.BossHunt, HelpTopic.Ghetto };
Check(HelpContent.Count == 6 && Enum.GetValues<HelpTopic>().Length == 6, "one controls and five mode pages");
for (int i=0;i<topics.Length;i++)
{
    var page=HelpContent.Get(i);
    Check(page.Topic==topics[i] && !string.IsNullOrWhiteSpace(page.Title) &&
        !string.IsNullOrWhiteSpace(page.Instructions),"ordered page "+topics[i]);
}
Check(Reject(()=>HelpContent.Get(-1)) && Reject(()=>HelpContent.Get(6)), "out-of-range page access rejected");
Check(HelpContent.Get(1).Instructions.Contains("120-second") && HelpContent.Get(1).Instructions.Contains("25 bots") && HelpContent.Get(1).Instructions.Contains("600 food"),"Quick Play locked rules");
Check(HelpContent.Get(2).Instructions.Contains("Food replenishes") && HelpContent.Get(2).Instructions.Contains("bots respawn"),"Infinity locked rules");
Check(HelpContent.Get(3).Instructions.Contains("80 bots") && HelpContent.Get(3).Instructions.Contains("500 food") && HelpContent.Get(3).Instructions.Contains("do not respawn"),"Battle Royale locked rules");
Check(HelpContent.Get(4).Instructions.Contains("100 body parts") && HelpContent.Get(4).Instructions.Contains("food does not spawn"),"Boss Hunt locked rules");
Check(HelpContent.Get(5).Instructions.Contains("300 food") && HelpContent.Get(5).Instructions.Contains("does not replenish"),"Ghetto locked rules");
var s=new HelpViewState();
Check(!s.IsOpen && !s.CanNext && !s.CanBack && !s.CanFinish,"closed state");
Check(!s.Open(HelpEntry.FirstRun,false),"owner context required");
Check(s.SwitchContext(1) && !s.SwitchContext(1) && !s.SwitchContext(0),"strictly increasing context");
Check(!s.Open((HelpEntry)99,true),"unknown entry rejected");
Check(s.Open(HelpEntry.FirstRun,false) && s.Index==0 && s.IsOpen,"first run opened");
long first=s.Session;
Check(!s.Open(HelpEntry.Manual,true),"duplicate open rejected");
Check(!s.Previous() && !s.CanPrevious,"lower navigation bound");
Check(s.BeginExit(HelpExit.Finish)==null,"cannot finish before final page");
Check(s.BeginExit(HelpExit.Back)==null,"owner early back restriction");
Check(s.BeginExit((HelpExit)99)==null,"unknown exit rejected");
Check(s.Next() && s.Index==1 && s.Previous() && s.Index==0,"forward/back navigation");
for(int i=1;i<HelpContent.Count;i++)
    Check(s.Next() && s.Index==i,"reach page "+i);
Check(!s.Next() && !s.CanNext && s.CanFinish,"upper navigation bound");
var finish=s.BeginExit(HelpExit.Finish);
Check(finish!=null && finish.RequestsFirstRunCompletion && finish.Context==1 && finish.Session==first,"first-run completion request scoped");
Check(s.IsOpen && !s.Previous() && s.BeginExit(HelpExit.Finish)==null,"pending blocks duplicate/navigation");
Check(!s.CompleteExit(finish.Token,1,first,false),"uncommitted first-run completion rejected");
Check(!s.CompleteExit(finish.Token+1,1,first,true),"wrong token rejected");
Check(!s.CompleteExit(finish.Token,2,first,true),"wrong context rejected");
Check(!s.CompleteExit(finish.Token,1,first+1,true),"wrong session rejected");
Check(s.CompleteRejected(finish.Token,1,first) && s.IsOpen && s.Index==5,"failed persistence retains page");
var retry=s.BeginExit(HelpExit.Finish);
Check(retry.Token>finish.Token && !s.CompleteRejected(finish.Token,1,first),"retry token isolated");
Check(s.CompleteExit(retry.Token,1,first,true) && !s.IsOpen && s.Pending==null,"owner confirmed first-run exit");
Check(!s.CompleteExit(retry.Token,1,first,true),"duplicate acknowledgment rejected");
Check(s.Open(HelpEntry.Manual,true) && s.Session>first && s.Index==0,"manual reopen resets page");
var back=s.BeginExit(HelpExit.Back);
Check(back!=null && !back.RequestsFirstRunCompletion,"manual back navigation only");
Check(!s.CompleteExit(back.Token,1,back.Session,true),"manual back cannot mark completion");
Check(s.CompleteExit(back.Token,1,back.Session,false),"manual back acknowledged");
Check(s.Open(HelpEntry.Manual,true),"manual reopened");
while(s.CanNext) s.Next();
var manual=s.BeginExit(HelpExit.Finish);
Check(!manual.RequestsFirstRunCompletion && !s.CompleteExit(manual.Token,1,manual.Session,true),"manual finish cannot persist tutorial");
Check(s.CompleteExit(manual.Token,1,manual.Session,false),"manual finish navigation");
Check(s.Open(HelpEntry.FirstRun,true),"owner can allow early back");
var early=s.BeginExit(HelpExit.Back);
Check(!early.RequestsFirstRunCompletion && s.CompleteExit(early.Token,1,early.Session,false),"early back does not mark completion");
Check(s.Open(HelpEntry.FirstRun,false),"open before context change");
while(s.CanNext) s.Next();
var old=s.BeginExit(HelpExit.Finish);
Check(s.SwitchContext(2) && !s.IsOpen && s.Pending==null,"context switch retires view");
Check(!s.CompleteExit(old.Token,1,old.Session,true),"old completion ignored");
Check(s.Open(HelpEntry.Manual,true),"new profile help");
var current=s.BeginExit(HelpExit.Back);
Check(current.Token>old.Token && !s.CompleteRejected(old.Token,1,old.Session),"old rejection cannot release current request");
Check(s.CompleteExit(current.Token,2,current.Session,false),"new context navigation independent");
Console.WriteLine($"All {count} help assertions passed; Unity view and real tutorial persistence not tested.");
