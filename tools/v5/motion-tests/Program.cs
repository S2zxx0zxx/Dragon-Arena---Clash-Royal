using DragonArena.V5;
int count=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);count++;Console.WriteLine("PASS: "+name);}
bool Near(float a,float b)=>Math.Abs(a-b)<.00001f;
var lease=new VisualLease();
Check(!lease.Active&&!lease.Matches(0,0),"inactive lease");
Check(!lease.Begin(0,1)&&!lease.Begin(1,0)&&!lease.Begin(-1,1),"positive owner scope");
Check(lease.Begin(1,1)&&lease.Active&&lease.Matches(1,1),"first checkout");
Check(!lease.Begin(1,2)&&!lease.Begin(2,2),"duplicate checkout blocked");
Check(!lease.End(2,1)&&!lease.End(1,2)&&lease.Active,"foreign return ignored");
Check(lease.End(1,1)&&!lease.Active,"actual return");
Check(!lease.End(1,1)&&!lease.Begin(1,1),"duplicate return and generation rejected");
Check(lease.Begin(2,2)&&!lease.End(1,1),"new effect isolated");
lease.ResetActive();
Check(!lease.Active&&!lease.Matches(2,2),"owner teardown");
Check(!lease.Begin(1,3)&&!lease.Begin(2,2),"scope and generation cannot regress");
Check(lease.Begin(2,3)&&lease.End(2,3),"reuse after teardown");
Check(lease.Begin(long.MaxValue,long.MaxValue)&&lease.End(long.MaxValue,long.MaxValue),"64-bit boundary");
Check(!lease.Begin(long.MaxValue,long.MaxValue),"no wraparound");
var r=new VisualRevealState();
Check(!r.Active&&r.Progress==1,"initial authored state");
Check(!r.Begin(1,1,-1,.2f,.9f)&&!r.Begin(1,1,double.NaN,.2f,.9f)&&
    !r.Begin(1,1,double.PositiveInfinity,.2f,.9f),"invalid duration rejected");
Check(!r.Begin(1,1,1,-.1f,.9f)&&!r.Begin(1,1,1,1.1f,.9f)&&!r.Begin(1,1,1,float.NaN,.9f),"invalid alpha");
Check(!r.Begin(1,1,1,.2f,0)&&!r.Begin(1,1,1,.2f,1.1f)&&!r.Begin(1,1,1,.2f,float.PositiveInfinity),"invalid scale");
Check(!r.Begin(0,1,1,.2f,.9f),"invalid scope");
Check(r.Begin(1,1,1,.2f,.9f)&&r.Active,"owner reveal start");
Check(Near(r.Progress,0)&&Near(r.AlphaFactor,.2f)&&Near(r.ScaleFactor,.9f),"authored start factors");
Check(!r.Begin(1,2,1,.1f,.8f),"no competing reveal");
Check(!r.Advance(2,1,.5)&&!r.Advance(1,2,.5)&&Near(r.Progress,0),"stale update ignored");
Check(!r.Advance(1,1,-1)&&!r.Advance(1,1,double.NaN)&&!r.Advance(1,1,double.PositiveInfinity),"invalid time ignored");
Check(r.Advance(1,1,0)&&Near(r.Progress,0),"zero time stable");
Check(r.Advance(1,1,.5)&&Near(r.Progress,.5f),"half duration");
Check(Near(r.AlphaFactor,.9f)&&Near(r.ScaleFactor,.9875f),"cubic reveal interpolation");
Check(r.Advance(1,1,100)&&!r.Active&&Near(r.Progress,1),"clamp at completion");
Check(Near(r.AlphaFactor,1)&&Near(r.ScaleFactor,1),"authored final factors");
Check(!r.Advance(1,1,.1)&&!r.Finish(1,1),"completed callbacks ignored");
Check(r.Begin(1,2,0,.2f,.9f)&&!r.Active&&Near(r.AlphaFactor,1),"instant reveal restores authored state");
Check(r.Begin(2,3,1,.1f,.8f)&&!r.Finish(1,2),"old cancellation cannot stop newer visual");
Check(r.Finish(2,3)&&!r.Active&&Near(r.Progress,1),"owner skip");
Check(r.Begin(2,4,1,.1f,.8f)&&r.Advance(2,4,.1),"new reveal");
r.ResetToAuthored();
Check(!r.Active&&Near(r.AlphaFactor,1)&&Near(r.ScaleFactor,1),"teardown restores factors");
Check(!r.Begin(2,4,1,.1f,.8f)&&!r.Finish(2,4),"retired generation blocked");
Check(r.Begin(3,5,double.MaxValue,.2f,.9f)&&r.Advance(3,5,double.MaxValue)&&!r.Active&&Near(r.Progress,1),"extreme finite duration bounded");
bool replay=true;
var pooled=new VisualLease();
var reveal=new VisualRevealState();
for(int i=1;i<=10000;i++)
{
    long scope=(i-1)/100+1;
    replay &= pooled.Begin(scope,i)&&!pooled.End(scope,i-1)&&pooled.End(scope,i);
    replay &= reveal.Begin(scope,i,1,.25f,.94f)&&reveal.Advance(scope,i,.25)&&
        reveal.Advance(scope,i,.75)&&!reveal.Active&&Near(reveal.AlphaFactor,1)&&Near(reveal.ScaleFactor,1);
}
Check(replay&&!pooled.Active&&!reveal.Active,"10000 synthetic pooled/reveal lifecycle repetitions");
Console.WriteLine($"All {count} visual lifecycle assertions passed; Unity rendering, particle cleanup and native performance not tested.");
