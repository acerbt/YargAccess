namespace YargAccess
{
    // Forwards to player one's cue layer, so the engine event hooks do not move yet.
    public static class StarPowerSpeech
    {
        public static void OnReady() { CueLayer.One.StarPower.OnReady(); }

        public static void OnStatus(bool active) { CueLayer.One.StarPower.OnStatus(active); }
    }
}
