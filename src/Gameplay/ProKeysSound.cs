namespace YargAccess
{
    // Forwards to player one's cue layer, so the callers do not move yet.
    public static class ProKeysSound
    {
        public static void Reset() { CueLayer.One.ProKeys.Reset(); }

        public static void Silence() { CueLayer.One.ProKeys.Silence(); }

        public static void Tick() { CueLayer.One.ProKeys.Tick(); }

        internal static int MidiOf(int key) { return ProKeysCues.MidiOf(key); }

        internal static float PanOf(int key) { return ProKeysCues.PanOf(key); }

        internal static string NameOf(int key) { return ProKeysCues.NameOf(key); }
    }
}
