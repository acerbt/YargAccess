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
        public readonly VocalCues Vocals;
        public readonly HighwayCues Highway;
        public readonly DrumCues Drums;
        public readonly ProKeysCues ProKeys;

        public CueLayer()
        {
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

        // Playing and loading, all through the shared CueBank for now.
        public int Play(string id, float volume = 1f) { return CueBank.Play(id, volume); }
        public int PlayGuide(int midi, float volume) { return CueBank.PlayGuide(midi, volume); }
        public int PlayLevel(int quarters, float volume) { return CueBank.PlayLevel(quarters, volume); }
        public void PrepareGuides(System.Collections.Generic.IEnumerable<int> midis) { CueBank.PrepareGuides(midis); }
        public bool EnsureLoaded() { return CueBank.EnsureLoaded(); }
        public void EnsureRiser(double seconds) { CueBank.EnsureRiser(seconds); }
        public void FreeGlisses() { CueBank.FreeGlisses(); }
        public int LoadGliss(int fromMidi, int toMidi, double seconds) { return CueBank.LoadGliss(fromMidi, toMidi, seconds); }
        public float PanOfFret(int fret) { return CueBank.PanOfFret(fret); }
        public int PlayClick(float pan, float volume) { return CueBank.PlayClick(pan, volume); }
        public int PlayDrum(string id, float pan, float volume) { return CueBank.PlayDrum(id, pan, volume); }
        public int PlayDrumHit(string padId, float pan, float volume) { return CueBank.PlayDrumHit(padId, pan, volume); }
        public int PlayDrumHitBar(string padId, bool perPad, float pan, float volume, int delayMs = 0) { return CueBank.PlayDrumHitBar(padId, perPad, pan, volume, delayMs); }
        public int PlayDrumLeadIn(string padId, float pan, double seconds, float volume) { return CueBank.PlayDrumLeadIn(padId, pan, seconds, volume); }
        public int PlayDrumMark(bool ghost, float pan, float volume) { return CueBank.PlayDrumMark(ghost, pan, volume); }
        public int PlayFill(double seconds, float volume) { return CueBank.PlayFill(seconds, volume); }
        public int PlayFretLeadIn(int fret, double seconds, float volume) { return CueBank.PlayFretLeadIn(fret, seconds, volume); }
        public int PlayGliss(int sample, float volume) { return CueBank.PlayGliss(sample, volume); }
        public int PlayHit(int fret, float volume) { return CueBank.PlayHit(fret, volume); }
        public int PlayKey(int midi, float pan, float volume) { return CueBank.PlayKey(midi, pan, volume); }
        public int PlayKeyHit(int midi, float pan, float volume) { return CueBank.PlayKeyHit(midi, pan, volume); }
        public int PlayKeyLeadIn(int midi, float pan, double seconds, float volume) { return CueBank.PlayKeyLeadIn(midi, pan, seconds, volume); }
        public int PlayNote(int fret, CueBank.Kind kind) { return CueBank.PlayNote(fret, kind); }
        public int PlayRiser(double seconds, float volume) { return CueBank.PlayRiser(seconds, volume); }
        public void PrepareKeys(System.Collections.Generic.IEnumerable<int> midis) { CueBank.PrepareKeys(midis); }
        public int StartHold(int fret) { return CueBank.StartHold(fret); }
        public int StartKeyHold(int midi, float pan) { return CueBank.StartKeyHold(midi, pan); }
        public int StartRoll(string padId, bool swell, bool late, float pan, float volume) { return CueBank.StartRoll(padId, swell, late, pan, volume); }
    }
}
