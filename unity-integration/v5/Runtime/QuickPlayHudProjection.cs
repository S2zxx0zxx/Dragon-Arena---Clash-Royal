namespace DragonArena.V5
{
    // Optional consistency check before sending the actual owner projection
    // to V5GameplayHud. Do not use to drive or stall the existing simulation.
    public static class QuickPlayHudProjection
    {
        public static bool Matches(QuickPlayLifecycle lifecycle,HudSnapshot snapshot)
        {
            if(lifecycle==null||snapshot==null||lifecycle.Match<=0||
                snapshot.Match!=lifecycle.Match||snapshot.Revision!=lifecycle.Revision||
                snapshot.Mode!=ModeCard.QuickPlay||snapshot.Score!=lifecycle.Score||
                snapshot.Clock!=HudClock.Countdown||
                snapshot.Seconds!=lifecycle.RemainingSeconds)return false;
            switch(lifecycle.Phase)
            {
                case QuickPlayPhase.Running:return snapshot.Phase==HudPhase.Running;
                case QuickPlayPhase.Paused:return snapshot.Phase==HudPhase.Paused;
                case QuickPlayPhase.Finished:return snapshot.Phase==HudPhase.Finished;
                default:return false;
            }
        }
    }
}
