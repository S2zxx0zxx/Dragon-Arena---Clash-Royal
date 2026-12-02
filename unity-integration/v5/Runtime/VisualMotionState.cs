using System;

namespace DragonArena.V5
{
    // Per-object presentation lease. Owner-supplied scope/generation are
    // ephemeral and strictly increasing, never gameplay or pool authority.
    public sealed class VisualLease
    {
        public long Scope {get;private set;}
        public long Generation {get;private set;}
        public bool Active {get;private set;}
        public bool Begin(long scope,long generation)
        {
            if(Active||scope<=0||scope<Scope||generation<=Generation)return false;
            Scope=scope;Generation=generation;Active=true;return true;
        }
        public bool Matches(long scope,long generation)=>Active&&scope==Scope&&generation==Generation;
        public bool End(long scope,long generation)
        {
            if(!Matches(scope,generation))return false;
            Active=false;return true;
        }
        // Used only by the actual owning object on teardown, not callbacks.
        public void ResetActive(){Active=false;}
    }

    // Original optional reveal curve; no gameplay time, readiness or input
    // authority. Duration and authored alpha factor are caller decisions.
    public sealed class VisualRevealState
    {
        private readonly VisualLease lease=new VisualLease();
        private double duration,elapsed;
        private float startAlpha,startScale;
        public bool Active=>lease.Active;
        public long Scope=>lease.Scope;
        public long Generation=>lease.Generation;
        public float Progress=>duration<=0?1f:(float)Math.Min(1d,elapsed/duration);
        public float AlphaFactor=>startAlpha+(1f-startAlpha)*SplashRevealCurve.Ease(Progress);
        public float ScaleFactor=>startScale+(1f-startScale)*SplashRevealCurve.Ease(Progress);
        private static bool Finite(double n)=>!double.IsNaN(n)&&!double.IsInfinity(n);
        public bool Begin(long scope,long generation,double seconds,float alphaFactor,float scaleFactor)
        {
            if(!Finite(seconds)||seconds<0||!Finite(alphaFactor)||alphaFactor<0||alphaFactor>1||
                !Finite(scaleFactor)||scaleFactor<=0||scaleFactor>1||!lease.Begin(scope,generation))
                return false;
            duration=seconds;elapsed=0;startAlpha=alphaFactor;startScale=scaleFactor;
            if(seconds==0)lease.End(scope,generation);
            return true;
        }
        public bool Advance(long scope,long generation,double delta)
        {
            if(!lease.Matches(scope,generation)||!Finite(delta)||delta<0)return false;
            // Bounded addition; no overflow even on extreme input.
            elapsed+=Math.Min(delta,duration-elapsed);
            if(elapsed>=duration){elapsed=duration;lease.End(scope,generation);}
            return true;
        }
        public bool Finish(long scope,long generation)
        {
            if(!lease.End(scope,generation))return false;
            elapsed=duration;return true;
        }
        public void ResetToAuthored()
        {lease.ResetActive();elapsed=duration;}
    }
}
