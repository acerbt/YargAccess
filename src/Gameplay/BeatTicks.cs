namespace YargAccess
{
    // Forwards to player one's cue layer, so the callers do not move yet.
    public static class BeatTicks
    {
        public static void Reset() { CueLayer.One.BeatTicks.Reset(); }

        public static void Tick() { CueLayer.One.BeatTicks.Tick(); }
    }
}
