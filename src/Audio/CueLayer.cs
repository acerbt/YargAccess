using YargAccess.Audio;

namespace YargAccess
{
    // One player's cues: the settings that player hears with and one instance of each cue handler. Today there is
    // only player one's layer, the static classes (StarPowerSpeech, TimeSignatureSpeech, BeatTicks, ...) forward to
    // it, and it plays through the shared CueBank, so nothing sounds different. Later every human player gets a
    // layer of their own, with their own settings, sounds and output device (see ACCESSIBILITY-PRESETS-DESIGN.md,
    // "Instancing the cue handlers").
    public sealed class CueLayer
    {
        // Player one's layer, the one the static forwarders use.
        public static readonly CueLayer One = new CueLayer();

        public readonly StarPowerCues StarPower;
        public readonly TimeSignatureCues TimeSignature;
        public readonly BeatTickCues BeatTicks;

        public CueLayer()
        {
            StarPower = new StarPowerCues(this);
            TimeSignature = new TimeSignatureCues(this);
            BeatTicks = new BeatTickCues(this);
        }

        // The settings this layer's cues and speech read. For player one's layer that is the settings in force
        // now: player one's in a song, Global anywhere else.
        public AccessSettings Settings { get { return AccessSettings.Current; } }

        public int Play(string id, float volume = 1f) { return CueBank.Play(id, volume); }
    }
}
