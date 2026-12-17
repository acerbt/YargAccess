namespace YargAccess
{
    // Forwards to player one's cue layer, so the callers do not move yet.
    public static class TimeSignatureSpeech
    {
        public static void Reset() { CueLayer.One.TimeSignature.Reset(); }

        public static void Tick() { CueLayer.One.TimeSignature.Tick(); }
    }
}
