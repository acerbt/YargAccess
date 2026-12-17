using YargAccess.Audio;

namespace YargAccess
{
    // One player's cues: the settings that player hears with and one instance of each cue handler. Today there is
    // only player one's layer, the static classes (StarPowerSpeech, TimeSignatureSpeech, BeatTicks, ...) forward to
    // it, and it has the one CueBank, so nothing sounds different. Later every human player gets a
    // layer of their own, with their own settings, sounds and output device (see ACCESSIBILITY-PRESETS-DESIGN.md,
    // "Instancing the cue handlers").
    public sealed class CueLayer
    {
        // Player one's layer, the one the static forwarders use.
        public static readonly CueLayer One = new CueLayer();

        // This layer's sounds.
        public readonly CueBank Bank;

        public readonly StarPowerCues StarPower;
        public readonly TimeSignatureCues TimeSignature;
        public readonly BeatTickCues BeatTicks;
        public readonly VocalCues Vocals;
        public readonly HighwayCues Highway;
        public readonly DrumCues Drums;
        public readonly ProKeysCues ProKeys;

        public CueLayer()
        {
            Bank = new CueBank(this);
            StarPower = new StarPowerCues(this);
            TimeSignature = new TimeSignatureCues(this);
            BeatTicks = new BeatTickCues(this);
            Vocals = new VocalCues(this);
            Highway = new HighwayCues(this);
            Drums = new DrumCues(this);
            ProKeys = new ProKeysCues(this);
        }

        // The settings this layer's cues and speech read. For player one's layer that is the settings in force
        // now: player one's in a song, Global anywhere else.
        public AccessSettings Settings { get { return AccessSettings.Current; } }

        public bool NoteSoundsOn { get { return AccessSettings.NoteSoundsOn; } }
    }
}
