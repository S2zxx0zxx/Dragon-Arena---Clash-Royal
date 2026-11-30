using UnityEngine;

namespace DragonArena.V5
{
    // Optional adapter for an already owned, exclusively dedicated particle
    // subtree. Not a pool, spawner, booster effect authority or timer.
    [DisallowMultipleComponent]
    public sealed class V5PooledParticleCleanup : MonoBehaviour
    {
        [SerializeField] private ParticleSystem effect;
        private readonly VisualLease lease=new VisualLease();
        private bool configured;

        // Existing FBParticleManager must explicitly confirm dedicated root,
        // no external sub-emitters/children or competing playback writers.
        // Configuration is not a substitute for actual prefab inspection.
        public bool BindDedicatedEffect()
        {
            if(configured||!effect||effect.transform!=transform)return false;
            foreach(var system in GetComponentsInChildren<ParticleSystem>(true))
            {
                var main=system.main;
                if(main.playOnAwake||main.stopAction!=ParticleSystemStopAction.None)return false;
                var subs=system.subEmitters;
                for(int i=0;i<subs.subEmittersCount;i++)
                {
                    var sub=subs.GetSubEmitterSystem(i);
                    if(!sub||!sub.transform.IsChildOf(transform))return false;
                }
            }
            configured=true;return true;
        }
        // Owner calls only after actual checkout, before its own playback.
        // The adapter never creates or plays an effect.
        public bool PrepareCheckout(long scope,long generation)
        {
            if(!configured||!isActiveAndEnabled||!effect||!lease.Begin(scope,generation))return false;
            ClearParticles();return true;
        }
        public bool IsCurrent(long scope,long generation)=>lease.Matches(scope,generation);
        public bool PrepareReturn(long scope,long generation)
        {
            if(!lease.End(scope,generation))return false;
            ClearParticles();return true;
        }
        private void ClearParticles()
        {
            if(effect)effect.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        private void OnDisable()
        {
            // Existing pool owner still owns return, and must reconcile lease.
            if(!lease.Active)return;
            lease.ResetActive();ClearParticles();
        }
    }
}
