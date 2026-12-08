using System;

namespace DragonArena.V5
{
    public enum LoadingPhase
    {
        Idle, Loading, PreparingScene, Ready, Failed
    }

    /// <summary>
    /// Presentation state for an explicitly owned loading attempt.
    /// It never starts a load, activates a scene, or defines scene readiness.
    /// All calls must be on the Unity main thread (or one serialized test thread).
    /// </summary>
    public sealed class LoadingProgressState
    {
        public const float BeforeReadyLimit = 0.99f;
        private long generation;
        private bool readyConsumed;
        public long Attempt { get; private set; }
        public LoadingPhase Phase { get; private set; } = LoadingPhase.Idle;
        public float Target { get; private set; }
        public bool HasProgress { get; private set; }
        public bool IsActive => Phase == LoadingPhase.Loading ||
                                Phase == LoadingPhase.PreparingScene;

        // Zero denotes rejected duplicate start. Only the owner starts new attempts.
        public long Begin()
        {
            if (IsActive) return 0;
            if (generation == long.MaxValue) return 0;
            Attempt = ++generation;
            Phase = LoadingPhase.Loading;
            Target = 0f;
            HasProgress = false;
            readyConsumed = false;
            return Attempt;
        }

        private bool IsCurrent(long attempt) => attempt > 0 && attempt == Attempt;

        public bool ReportNormalized(long attempt, float progress)
        {
            if (!IsCurrent(attempt) || !IsActive || float.IsNaN(progress) ||
                float.IsInfinity(progress) || progress < 0f || progress > 1f)
                return false;
            // The reported work may be complete while runtime initialization is not.
            float bounded = Math.Min(progress, BeforeReadyLimit);
            Target = Math.Max(Target, bounded);
            HasProgress = true;
            return true;
        }

        // Unity scene-load AsyncOperation.progress spans 0..0.9 before activation.
        // Use this ONLY for an owner-defined single scene-load stage; do not mix
        // it with aggregate normalized pipeline reports in the same attempt.
        public bool ReportSceneLoad(long attempt, float rawProgress)
        {
            if (float.IsNaN(rawProgress) || float.IsInfinity(rawProgress) ||
                rawProgress < 0f || rawProgress > 1f)
                return false;
            return ReportNormalized(attempt, Math.Min(rawProgress / 0.9f, 1f));
        }

        public bool ReportPreparingScene(long attempt)
        {
            if (!IsCurrent(attempt) || !IsActive) return false;
            Phase = LoadingPhase.PreparingScene;
            return true;
        }

        // Only the actual loader/game-initialization owner may signal readiness.
        public bool MarkReady(long attempt)
        {
            if (!IsCurrent(attempt) || !IsActive) return false;
            Phase = LoadingPhase.Ready;
            Target = 1f;
            HasProgress = true;
            return true;
        }

        public bool MarkFailed(long attempt)
        {
            if (!IsCurrent(attempt) || !IsActive) return false;
            Phase = LoadingPhase.Failed;
            return true;
        }

        // Optional once-only acknowledgement of already-confirmed readiness.
        // Do not use it as the prerequisite for activating a scene still loading.
        public bool TryConsumeReady(long attempt)
        {
            if (!IsCurrent(attempt) || Phase != LoadingPhase.Ready || readyConsumed)
                return false;
            readyConsumed = true;
            return true;
        }

        public static float AdvanceDisplay(float displayed, float target,
                                           float unscaledDelta, float unitsPerSecond)
        {
            if (float.IsNaN(target) || float.IsInfinity(target)) return 0f;
            target = Math.Max(0f, Math.Min(1f, target));
            if (float.IsNaN(displayed) || float.IsInfinity(displayed)) displayed = 0f;
            displayed = Math.Max(0f, Math.Min(target, displayed));
            if (float.IsNaN(unscaledDelta) || float.IsInfinity(unscaledDelta) ||
                unscaledDelta <= 0f || float.IsNaN(unitsPerSecond) ||
                float.IsInfinity(unitsPerSecond) || unitsPerSecond <= 0f)
                return displayed;
            return Math.Min(target, displayed + unscaledDelta * unitsPerSecond);
        }

        public int DisplayPercent(float displayed)
        {
            if (!HasProgress || Phase == LoadingPhase.Failed) return -1;
            if (Phase == LoadingPhase.Ready) return 100;
            if (float.IsNaN(displayed) || float.IsInfinity(displayed)) displayed = 0f;
            return Math.Min(99, (int)Math.Floor(100f * Math.Max(0f, Math.Min(Target, displayed))));
        }
    }
}
