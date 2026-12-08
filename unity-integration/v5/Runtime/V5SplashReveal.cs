using UnityEngine;

namespace DragonArena.V5
{
    /// <summary>
    /// Optional, explicitly bound presentation layer for the existing Init scene.
    /// Does not load scenes, read/write saves, wait for ads or control boot readiness.
    /// Attach only to a dedicated logo subtree; InitManager remains authoritative.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class V5SplashReveal : MonoBehaviour
    {
        [SerializeField] private RectTransform logoRect;
        [SerializeField] private CanvasGroup logoOpacity;
        [SerializeField] private AudioSource dedicatedCueSource;
        [SerializeField] private AudioClip ownedStartupCue;
        [SerializeField, Range(0f, 2f)] private float duration = SplashRevealCurve.DefaultDuration;

        private bool started;
        private bool revealing;
        private bool cueStarted;
        private float elapsed;
        private float authoredAlpha;
        private Vector3 authoredScale;

        // Existing boot owner calls exactly once after resolving its own mute policy.
        // Missing visual binding is a no-op: do not hide the existing logo.
        public bool BeginReveal(bool audioAllowed)
        {
            if (started || !isActiveAndEnabled || !logoRect || !logoOpacity ||
                logoOpacity.transform != logoRect || !logoRect.gameObject.activeInHierarchy)
                return false;

            started = true;
            authoredAlpha = logoOpacity.alpha;
            authoredScale = logoRect.localScale;
            elapsed = 0f;
            revealing = true;

            if (duration <= 0f || float.IsNaN(duration) || float.IsInfinity(duration))
            {
                FinishVisual();
                return true;
            }

            Apply(0f);
            // A distinct non-looping, non-autoplay channel must be explicitly assigned.
            // Never play audio on a shared music/effects channel or override global mute.
            if (audioAllowed && dedicatedCueSource && ownedStartupCue &&
                dedicatedCueSource.isActiveAndEnabled && !dedicatedCueSource.isPlaying &&
                !dedicatedCueSource.playOnAwake && !dedicatedCueSource.loop)
            {
                dedicatedCueSource.PlayOneShot(ownedStartupCue);
                cueStarted = true;
            }
            return true;
        }

        private void Update()
        {
            if (!revealing) return;
            if (!logoRect || !logoOpacity)
            {
                FinishVisual();
                return;
            }
            float delta = Time.unscaledDeltaTime;
            if (!float.IsNaN(delta) && !float.IsInfinity(delta) && delta > 0f)
                elapsed += delta;
            float progress = SplashRevealCurve.Progress(elapsed, duration);
            if (progress >= 1f) FinishVisual();
            else Apply(progress);
        }

        private void Apply(float progress)
        {
            logoOpacity.alpha = authoredAlpha * SplashRevealCurve.AlphaFactor(progress);
            logoRect.localScale = authoredScale * SplashRevealCurve.ScaleFactor(progress);
        }

        // May be invoked by an existing skip button. Never advances boot state.
        public void SkipReveal()
        {
            FinishVisual();
            StopCue();
        }

        public void SetAudioAllowed(bool allowed)
        {
            if (!allowed) StopCue();
            // Unmuting never replays the cold-start cue.
        }

        private void FinishVisual()
        {
            if (!revealing) return;
            revealing = false;
            if (logoOpacity) logoOpacity.alpha = authoredAlpha;
            if (logoRect) logoRect.localScale = authoredScale;
        }

        private void StopCue()
        {
            if (!cueStarted) return;
            cueStarted = false;
            if (dedicatedCueSource) dedicatedCueSource.Stop();
        }

        private void OnDisable()
        {
            FinishVisual();
            StopCue();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SkipReveal();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) SkipReveal();
        }
    }
}
