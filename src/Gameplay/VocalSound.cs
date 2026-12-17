namespace YargAccess
{
    // Forwards to player one's cue layer, so the callers do not move yet.
    public static class VocalSound
    {
        public static void Reset() { CueLayer.One.Vocals.Reset(); }

        public static void Tick() { CueLayer.One.Vocals.Tick(); }

        public static bool Active { get { return CueLayer.One.Vocals.Active; } }
    }
}
