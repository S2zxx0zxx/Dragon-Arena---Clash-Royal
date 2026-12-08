using UnityEngine;

namespace DragonArena.V5
{
    // Optional visual-only reveal of a dedicated decorative subtree.
    // Actual navigation and UI hit targets are never driven by this component.
    [DisallowMultipleComponent]
    public sealed class V5PanelReveal : MonoBehaviour
    {
        [SerializeField] private RectTransform visual;
        [SerializeField] private CanvasGroup opacity;
        private readonly VisualRevealState state=new VisualRevealState();
        private float authoredAlpha;
        private Vector3 authoredScale;
        private bool captured;

        // Caller verifies exclusive transform/alpha ownership and no nested
        // interactive controls, layout driver or competing animator.
        public bool BeginReveal(long scope,long generation,float duration,
            float initialAlphaFactor,float initialScaleFactor)
        {
            if(!isActiveAndEnabled||captured||!visual||!opacity||opacity.transform!=visual||
                !visual.gameObject.activeInHierarchy||visual.drivenByObject||
                visual.GetComponentInChildren<Animator>(true)||
                visual.GetComponentInChildren<Animation>(true)||
                visual.GetComponentInChildren<UnityEngine.UI.Selectable>(true)||
                visual.GetComponent<UnityEngine.UI.ContentSizeFitter>()||
                visual.GetComponent<UnityEngine.UI.AspectRatioFitter>()||
                !state.Begin(scope,generation,duration,initialAlphaFactor,initialScaleFactor))
                return false;
            authoredAlpha=opacity.alpha;authoredScale=visual.localScale;captured=true;
            if(state.Active)Apply();else Restore();
            return true;
        }
        private void Apply()
        {
            if(!visual||!opacity){ResetVisual();return;}
            opacity.alpha=authoredAlpha*state.AlphaFactor;
            visual.localScale=authoredScale*state.ScaleFactor;
        }
        private void Update()
        {
            if(!state.Active)return;
            if(!visual||!opacity){ResetVisual();return;}
            if(state.Advance(state.Scope,state.Generation,Time.unscaledDeltaTime))
            {if(state.Active)Apply();else Restore();}
        }
        public bool FinishReveal(long scope,long generation)
        {
            if(!state.Finish(scope,generation))return false;
            Restore();return true;
        }
        private void Restore()
        {
            if(!captured)return;
            captured=false;
            if(opacity)opacity.alpha=authoredAlpha;
            if(visual)visual.localScale=authoredScale;
        }
        private void ResetVisual(){state.ResetToAuthored();Restore();}
        private void OnDisable(){ResetVisual();}
        private void OnApplicationPause(bool paused){if(paused)ResetVisual();}
        private void OnApplicationFocus(bool focused){if(!focused)ResetVisual();}
    }
}
