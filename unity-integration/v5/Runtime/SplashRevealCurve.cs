using System;

namespace DragonArena.V5
{
    // Original presentation-only math. No scene, save, or initialization ownership.
    public static class SplashRevealCurve
    {
        public const float DefaultDuration = 0.65f;
        public const float InitialAlphaFactor = 0.25f;
        public const float InitialScaleFactor = 0.94f;

        public static float Progress(float elapsed, float duration)
        {
            if (float.IsNaN(duration) || float.IsInfinity(duration) || duration <= 0f)
                return 1f;
            if (float.IsNaN(elapsed) || elapsed <= 0f)
                return 0f;
            return Math.Min(1f, elapsed / duration);
        }

        public static float Ease(float progress)
        {
            if (float.IsNaN(progress) || progress <= 0f) return 0f;
            if (progress >= 1f) return 1f;
            float inverse = 1f - progress;
            return 1f - inverse * inverse * inverse;
        }

        public static float AlphaFactor(float progress)
        {
            return InitialAlphaFactor + (1f - InitialAlphaFactor) * Ease(progress);
        }

        public static float ScaleFactor(float progress)
        {
            return InitialScaleFactor + (1f - InitialScaleFactor) * Ease(progress);
        }
    }
}
