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
    catch (ArgumentOutOfRangeException) { return true; }
}
ProfileSnapshot S(long c,long r,string name,int level=3,float xp=0.4f,long score=123,long? games=9)
    => new ProfileSnapshot(c,r,name,level,xp,score,games,3601,22,500);

var view = new ProfileViewState();
Check(view.Current == null && view.Pending == null, "empty initial view");
Check(!view.Refresh(S(1,0,"A")), "context must be initialized");
Check(view.SwitchContext(1) && view.Context == 1, "initial context");
Check(!view.SwitchContext(1) && !view.SwitchContext(0), "epoch cannot repeat or regress");
Check(!view.Refresh(S(2,0,"Other")), "wrong context rejected");
Check(view.Refresh(S(1,0,"Old")), "authoritative first snapshot");
Check(!view.Refresh(S(1,0,"Injected")), "duplicate revision rejected");
Check(view.Current.Level == 3 && view.Current.BestScore == 123 &&
    view.Current.GamesPlayed == 9 && view.Current.Kills == 22 &&
    view.Current.CollectedFood == 500, "actual stats preserved");
Check(view.BeginRename(null) == null && view.BeginRename(" ") == null, "invalid candidate rejected");
Check(view.BeginRename("Old") == null, "unchanged nickname not written");
var req = view.BeginRename("नया🐉");
Check(req != null && req.Context == 1 && req.BaseRevision == 0, "rename request scoped");
Check(req.Nickname == "नया🐉", "validated Unicode candidate not truncated");
Check(view.Current.Nickname == "Old", "no optimistic rename");
Check(view.BeginRename("Second") == null, "duplicate submit rejected");
Check(!view.CompleteCommitted(req.Token,1,S(1,0,req.Nickname)), "no newer commit rejected");
Check(!view.CompleteCommitted(req.Token,1,S(1,1,"Wrong")), "wrong name rejected");
Check(!view.CompleteCommitted(req.Token+1,1,S(1,1,req.Nickname)), "wrong token rejected");
Check(!view.CompleteCommitted(req.Token,2,S(2,1,req.Nickname)), "wrong context completion rejected");
Check(view.CompleteCommitted(req.Token,1,S(1,1,req.Nickname)), "confirmed commit accepted");
Check(view.Current.Nickname == req.Nickname && view.Pending == null, "committed snapshot rendered");
Check(!view.CompleteCommitted(req.Token,1,S(1,2,req.Nickname)), "duplicate success rejected");
Check(!view.Refresh(S(1,0,"Old")), "stale refresh rejected");
var fail = view.BeginRename("Failed");
Check(view.CompleteRejected(fail.Token,1) && view.Current.Nickname == req.Nickname, "failure keeps persisted name");
Check(!view.CompleteRejected(fail.Token,1), "duplicate failure ignored");
var again = view.BeginRename("New");
Check(again.Token > fail.Token, "request token monotonically increases");
Check(view.Refresh(S(1,4,"New",8,0.8f,999,50)), "newer authoritative refresh");
Check(view.CompleteCommitted(again.Token,1,S(1,2,"New")), "acknowledge already observed commit");
Check(view.Current.Revision == 4 && view.Current.Level == 8 && view.Current.BestScore == 999, "older callback cannot roll back XP or stats");
var conflict = view.BeginRename("Proposed");
Check(view.Refresh(S(1,6,"Concurrent")), "external change observed");
Check(!view.CompleteCommitted(conflict.Token,1,S(1,5,"Proposed")), "superseded different name rejected");
Check(view.CompleteRejected(conflict.Token,1), "owner retires conflict");
var old = view.BeginRename("OldContext");
Check(view.SwitchContext(2) && view.Current == null && view.Pending == null, "context change clears display and pending");
Check(!view.CompleteCommitted(old.Token,1,S(1,7,"OldContext")), "late account callback ignored");
Check(view.Refresh(S(2,0,"NewContext")), "new context independent revision");
var next = view.BeginRename("Next");
Check(next.Token > old.Token && !view.CompleteRejected(old.Token,1), "old callback cannot release new request");
Check(view.CompleteRejected(next.Token,2), "new request retires");
Check(view.SwitchContext(3) && !view.Refresh(S(1,99,"Old")), "return requires new epoch");
Check(view.Refresh(new ProfileSnapshot(3,0,"Legacy <b>name</b>",0,0f,0)), "legacy name kept verbatim");
Check(view.Current.GamesPlayed == null && view.Current.CollectedFood == null, "unknown stats remain unknown");
Check(Reject(()=>S(0,0,"x")), "invalid context");
Check(Reject(()=>S(1,-1,"x")), "negative revision");
Check(Reject(()=>S(1,0,null)), "null nickname");
Check(Reject(()=>S(1,0,"x",-1)), "negative level");
Check(Reject(()=>S(1,0,"x",1,float.NaN)), "NaN XP");
Check(Reject(()=>S(1,0,"x",1,float.PositiveInfinity)), "infinite XP");
Check(Reject(()=>S(1,0,"x",1,1.1f)), "out of range XP");
Check(Reject(()=>S(1,0,"x",1,0,-1)), "negative score");
Check(Reject(()=>S(1,0,"x",1,0,0,-1)), "negative games");
Check(ProfileViewState.FormatDuration(0) == "0:00:00", "zero duration");
Check(ProfileViewState.FormatDuration(3661) == "1:01:01", "duration format");
Check(ProfileViewState.FormatDuration(long.MaxValue).Length > 10, "long duration safe");
Check(Reject(()=>ProfileViewState.FormatDuration(-1)), "negative duration rejected");
Console.WriteLine($"All {count} profile assertions passed; Unity scene and persistence not tested.");
