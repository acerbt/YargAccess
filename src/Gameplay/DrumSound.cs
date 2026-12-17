using YARG.Core.Input;

namespace YargAccess
{
    // Forwards to player one's cue layer, so the callers do not move yet.
    public static class DrumSound
    {
        public static void Reset() { CueLayer.One.Drums.Reset(); }

        public static void Silence() { CueLayer.One.Drums.Silence(); }

        public static void Tick() { CueLayer.One.Drums.Tick(); }

        internal static string SoundOf(int pad, bool fiveLane) { return DrumCues.SoundOf(pad, fiveLane); }

        internal static float PanOf(int pad, bool fiveLane) { return DrumCues.PanOf(pad, fiveLane); }

        internal static int PadOfAction(DrumsAction a, bool fiveLane, bool pro) { return DrumCues.PadOfAction(a, fiveLane, pro); }
    }
}
