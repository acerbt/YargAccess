using YARG.Core.Chart;

namespace YargAccess
{
    // Forwards to player one's cue layer, so the callers do not move yet.
    public static class HighwaySound
    {
        public static void Reset() { CueLayer.One.Highway.Reset(); }

        public static void Silence() { CueLayer.One.Highway.Silence(); }

        public static void Tick() { CueLayer.One.Highway.Tick(); }

        internal static string ApplyKey(SongChart chart) { return HighwayCues.ApplyKey(chart); }

        internal static bool PhraseMakesReady(YARG.Core.Engine.BaseEngine engine, bool active) { return HighwayCues.PhraseMakesReady(engine, active); }
    }
}
