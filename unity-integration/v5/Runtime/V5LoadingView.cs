using System;
using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    /// <summary>
    /// Optional UI adapter for existing InitManager / IntroLoadingController.
    /// Bind only dedicated view fields, not another owner's controls.
    /// Does not call SceneManager, change allowSceneActivation or timeScale,
    /// create tasks, gate boot, touch persistence, or wait for network/ads.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class V5LoadingView : MonoBehaviour
    {
        [SerializeField] private Image progressFill;
        [SerializeField] private Text progressLabel;
        [SerializeField] private Text statusLabel;
        [SerializeField] private Button retryButton;
        [SerializeField, Range(0.1f, 10f)] private float displayUnitsPerSecond = 2f;

        private readonly LoadingProgressState state = new LoadingProgressState();
        private float displayed;
        private long retryRequestedFor;
        private Func<long, bool> retryHandler;

        public long CurrentAttempt => state.Attempt;
        public LoadingPhase Phase => state.Phase;

        // Returns zero when an active attempt already exists.
        public long BeginLoading()
        {
            long attempt = state.Begin();
            if (attempt == 0) return 0;
            displayed = 0f;
            retryRequestedFor = 0;
            Render();
            return attempt;
        }

        public bool ReportProgress(long attempt, float normalized)
        {
            if (!state.ReportNormalized(attempt, normalized)) return false;
            Render();
            return true;
        }

        public bool ReportSceneLoad(long attempt, AsyncOperation operation)
        {
            if (operation == null || !state.ReportSceneLoad(attempt, operation.progress))
                return false;
            Render();
            return true;
        }

        public bool ReportPreparingScene(long attempt)
        {
            if (!state.ReportPreparingScene(attempt)) return false;
            Render();
            return true;
        }

        public bool ConfirmReady(long attempt)
        {
            if (!state.MarkReady(attempt)) return false;
            displayed = 1f;
            Render();
            return true;
        }

        public bool ReportFailure(long attempt)
        {
            if (!state.MarkFailed(attempt)) return false;
            Render();
            return true;
        }

        public bool TryAcknowledgeReady(long attempt) => state.TryConsumeReady(attempt);

        // One explicit owner, main thread only. Return true if it accepted the
        // retry request, false if rejected. The owner must retire the previous
        // operation safely before starting a fresh attempt. Null detaches.
        public void BindRetryHandler(Func<long, bool> handler)
        {
            retryHandler = handler;
            Render();
        }

        // Allows the owner to release an accepted retry request that later
        // could not start, without resetting or pretending to complete a load.
        public bool ReleaseRetryRequest(long attempt)
        {
            if (attempt <= 0 || attempt != state.Attempt ||
                state.Phase != LoadingPhase.Failed || retryRequestedFor != attempt)
                return false;
            retryRequestedFor = 0;
            Render();
            return true;
        }

        private void OnEnable()
        {
            if (retryButton) retryButton.onClick.AddListener(RequestRetry);
            Render();
        }

        private void OnDisable()
        {
            if (retryButton) retryButton.onClick.RemoveListener(RequestRetry);
        }

        private void OnDestroy()
        {
            retryHandler = null;
        }

        private void Update()
        {
            if (!state.IsActive || !state.HasProgress || displayed >= state.Target) return;
            displayed = LoadingProgressState.AdvanceDisplay(
                displayed, state.Target, Time.unscaledDeltaTime, displayUnitsPerSecond);
            Render();
        }

        private void RequestRetry()
        {
            long attempt = state.Attempt;
            if (attempt <= 0 || state.Phase != LoadingPhase.Failed ||
                retryHandler == null || retryRequestedFor == attempt)
                return;
            retryRequestedFor = attempt;
            Render();
            bool accepted = false;
            try { accepted = retryHandler(attempt); }
            catch (Exception)
            {
                // Do not emit sensitive exception details. The existing owner
                // is responsible for operation diagnostics and cancellation.
                Debug.LogWarning("Dragon Arena loading retry callback failed.");
            }
            // Callback may have started a new attempt synchronously.
            if (!accepted && state.Attempt == attempt) ReleaseRetryRequest(attempt);
            Render();
        }

        private void Render()
        {
            if (progressFill && progressFill.type == Image.Type.Filled)
                progressFill.fillAmount = displayed;
            int percent = state.DisplayPercent(displayed);
            if (progressLabel && progressLabel != statusLabel)
                progressLabel.text = percent < 0 ? string.Empty : percent.ToString() + "%";
            if (statusLabel)
            {
                switch (state.Phase)
                {
                    case LoadingPhase.Loading: statusLabel.text = "Loading..."; break;
                    case LoadingPhase.PreparingScene: statusLabel.text = "Preparing scene..."; break;
                    case LoadingPhase.Ready: statusLabel.text = "Ready"; break;
                    case LoadingPhase.Failed:
                        statusLabel.text = retryRequestedFor == state.Attempt
                            ? "Retry requested..." : "Loading failed.";
                        break;
                    default: statusLabel.text = string.Empty; break;
                }
            }
            if (retryButton)
                retryButton.interactable = state.Phase == LoadingPhase.Failed &&
                    retryHandler != null && retryRequestedFor != state.Attempt;
        }
    }
}
