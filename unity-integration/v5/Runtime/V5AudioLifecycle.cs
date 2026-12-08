using System;
using UnityEngine;

namespace DragonArena.V5
{
    // Optional bridge, not a second MusicPlayer/SfxPlayer. Existing owners
    // reconcile actual playback and resume policy using permission changes.
    [DisallowMultipleComponent]
    public sealed class V5AudioLifecycle : MonoBehaviour
    {
        [SerializeField] private AudioSource dedicatedCue;
        private readonly AudioLifecycleState state=new AudioLifecycleState();
        private Action<bool> permissionOwner;
        private bool bound,playingCue,reportedAllowed;
        public bool AllowsAudio=>bound&&isActiveAndEnabled&&state.AllowsAudio;

        // Existing owner confirms exclusive optional cue channel and actual
        // process state. No shared/global listener or mixer changes.
        public bool BindOwner(Action<bool> actualPermissionOwner,bool appPaused,bool appFocused)
        {
            if(bound||actualPermissionOwner==null)return false;
            if(dedicatedCue&&(dedicatedCue.playOnAwake||dedicatedCue.loop||
                dedicatedCue.ignoreListenerPause||dedicatedCue.isPlaying))return false;
            permissionOwner=actualPermissionOwner;bound=true;
            state.SetApplicationPaused(appPaused);state.SetApplicationFocused(appFocused);
            Publish(true);return true;
        }
        private bool Changed(bool accepted)
        {if(accepted)Publish();return accepted;}
        public bool SwitchContext(long context)=>bound&&Changed(state.SwitchContext(context));
        public bool RefreshCommitted(SettingsSnapshot settings)=>bound&&Changed(state.RefreshCommitted(settings));
        public bool EnterScene(long context,long scene,AudioSceneKind kind)=>
            bound&&Changed(state.EnterScene(context,scene,kind));
        public bool LeaveScene(long context,long scene)=>
            bound&&Changed(state.LeaveScene(context,scene));
        public bool SetMatchPaused(long context,long scene,bool paused)=>
            bound&&Changed(state.SetMatchPaused(context,scene,paused));
        public bool BeginAdInterruption(long generation)=>bound&&Changed(state.BeginAdInterruption(generation));
        public bool EndAdInterruption(long generation)=>bound&&Changed(state.EndAdInterruption(generation));

        // No automatic replay on resume or unmute. Owner chooses existing
        // licensed clip and event, and must not duplicate P06 or splash cues.
        // No queuing if the dedicated channel is already playing.
        public bool TryPlayCue(long context,long scene,long generation,AudioCueKind kind,AudioClip ownedClip)
        {
            if(!bound)return false;
            bool allowed=state.TryCue(context,scene,generation,kind);
            if(!allowed||!AllowsAudio||!ownedClip||!dedicatedCue||
                !dedicatedCue.isActiveAndEnabled||dedicatedCue.playOnAwake||
                dedicatedCue.loop||dedicatedCue.ignoreListenerPause||dedicatedCue.isPlaying)
                return false;
            dedicatedCue.PlayOneShot(ownedClip);playingCue=true;return true;
        }
        private void StopCue()
        {
            if(!playingCue)return;
            playingCue=false;
            if(dedicatedCue)dedicatedCue.Stop();
        }
        private void Publish(bool force=false)
        {
            if(!bound)return;
            bool allowed=AllowsAudio;
            if(!allowed)StopCue();
            if(!force&&reportedAllowed==allowed)return;
            reportedAllowed=allowed;
            // Actual owner must handle this callback synchronously and fail
            // safely on unavailable playback. This bridge cannot guarantee
            // silence of independently owned sources.
            permissionOwner?.Invoke(allowed);
        }
        // Owner reprojects authoritative host state after enable/recovery.
        // No automatic focus inference overriding a pending interruption.
        public void SetHostState(bool paused,bool focused)
        {
            if(!bound)return;
            state.SetApplicationPaused(paused);state.SetApplicationFocused(focused);
            Publish();
        }
        private void OnApplicationPause(bool paused)
        {if(bound){state.SetApplicationPaused(paused);Publish();}}
        private void OnApplicationFocus(bool focused)
        {if(bound){state.SetApplicationFocused(focused);Publish();}}
        private void OnEnable(){Publish();}
        private void OnDisable()
        {
            if(!bound)return;
            state.SetApplicationFocused(false);
            StopCue();Publish();
        }
        private void OnDestroy(){StopCue();permissionOwner=null;bound=false;}
    }
}
