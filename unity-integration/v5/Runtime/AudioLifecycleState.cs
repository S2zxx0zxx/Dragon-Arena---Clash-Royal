using System;

namespace DragonArena.V5
{
    public enum AudioSceneKind { Menu, Arena, Startup, Result }
    public enum AudioCueKind { Startup, Click, Eat, Boost, Death, TimerWarning, Reward }
    // Existing MusicPlayer/SfxPlayer remain the only gameplay audio owners.
    // No clip selection, save mutation, SDK, audio mixer or gameplay clock.
    // All operations are serialized by the real owner on the main thread.
    public sealed class AudioLifecycleState
    {
        private long context,scene,settingsRevision=-1,adGeneration,cueGeneration;
        private bool ready,enabled,sceneActive,paused,focused,matchPaused,adActive;
        private AudioSceneKind kind;
        public long Context=>context;
        public long Scene=>scene;
        public long SettingsRevision=>settingsRevision;
        public bool HasSettings=>ready;
        public bool AudioEnabled=>ready&&enabled;
        public bool AdActive=>adActive;
        public bool AllowsAudio=>context>0&&sceneActive&&ready&&enabled&&!paused&&focused&&!matchPaused&&!adActive;
        public bool SwitchContext(long next)
        {
            if(next<=context)return false;
            context=next;scene=0;settingsRevision=-1;ready=enabled=sceneActive=matchPaused=false;
            // Preserve independent process-wide focus/pause/ad blockers.
            // The actual owner reconciles any ad from the retired profile.
            return true;
        }
        public bool RefreshCommitted(SettingsSnapshot settings)
        {
            if(settings==null||context<=0||settings.Context!=context||
                settings.Revision<=settingsRevision)return false;
            settingsRevision=settings.Revision;ready=true;enabled=settings.AudioEnabled;
            return true;
        }
        public bool EnterScene(long ownerContext,long next,AudioSceneKind sceneKind)
        {
            if(ownerContext!=context||context<=0||next<=scene||sceneActive||
                !Enum.IsDefined(typeof(AudioSceneKind),sceneKind))return false;
            scene=next;kind=sceneKind;sceneActive=true;matchPaused=false;return true;
        }
        public bool LeaveScene(long ownerContext,long ownerScene)
        {
            if(!MatchesScene(ownerContext,ownerScene))return false;
            sceneActive=false;matchPaused=false;return true;
        }
        private bool MatchesScene(long c,long s)=>context>0&&sceneActive&&c==context&&s==scene;
        public void SetApplicationPaused(bool value){paused=value;}
        public void SetApplicationFocused(bool value){focused=value;}
        public bool SetMatchPaused(long c,long s,bool value)
        {
            if(!MatchesScene(c,s)||kind!=AudioSceneKind.Arena)return false;
            matchPaused=value;return true;
        }
        // One process-wide actual interruption at a time. Tokens supplied by
        // the ad owner must increase even across profile changes. No SDK calls.
        public bool BeginAdInterruption(long generation)
        {
            if(adActive||generation<=adGeneration)return false;
            adGeneration=generation;adActive=true;return true;
        }
        public bool EndAdInterruption(long generation)
        {
            if(!adActive||generation!=adGeneration)return false;
            adActive=false;return true;
        }
        // Dedicated optional cue only. Strictly increasing event generation
        // across contexts. Consume an ineligible cue rather than queue/replay.
        // The existing owner decides which legitimate events generate cues.
        public bool TryCue(long c,long s,long generation,AudioCueKind cue)
        {
            if(!MatchesScene(c,s)||generation<=cueGeneration||
                !Enum.IsDefined(typeof(AudioCueKind),cue))return false;
            cueGeneration=generation;
            if(!AllowsAudio)return false;
            switch(cue)
            {
                case AudioCueKind.Startup:return kind==AudioSceneKind.Startup;
                case AudioCueKind.Click:return true;
                case AudioCueKind.Eat:case AudioCueKind.Boost:case AudioCueKind.Death:
                case AudioCueKind.TimerWarning:return kind==AudioSceneKind.Arena;
                case AudioCueKind.Reward:return kind==AudioSceneKind.Result||kind==AudioSceneKind.Menu;
                default:return false;
            }
        }
    }
}
