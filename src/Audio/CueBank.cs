using System;
using System.Collections.Generic;
using MelonLoader;
using YARG.Core.Audio;

namespace YargAccess.Audio
{
    // One layer's sounds: its own sample handles for every cue, the banks made for the keys of a song and the
    // sounds made on demand. The cue definitions (names, meanings, pans, volumes) and the scales are shared.
    public sealed class CueBank
    {
        readonly CueLayer _layer;
        readonly List<CueSlot> _slots = new List<CueSlot>();

        public CueBank(CueLayer layer)
        {
            _layer = layer;
            foreach (var c in All) _slots.Add(new CueSlot(c));
            Use(BankFor(KeyId(9, true)));
        }

        // Loads a sample on this layer's device (the device YARG plays on when the layer has none of its own).
        int LoadOn(float[] data, bool loop = false) { return CuePlayer.Load(data, loop, _layer.Device); }

        // Plays with this layer's settings (Mono Sound is one of them), not with player one's.
        int PlayOn(int sample, float pan, float volume) { return CuePlayer.Play(sample, _layer.PanFor(pan), volume, _layer.Settings); }
        int FadeInOn(int sample, float pan, float volume, int milliseconds) { return CuePlayer.PlayFadeIn(sample, _layer.PanFor(pan), volume, milliseconds, _layer.Settings); }

        public class Cue
        {
            public string Id;
            public string Name;
            public string Meaning;
            public float Pan;
            public float Volume = 1f;
            public SfxSample? Yarg;
            public string Group = "fivefret";
        }

        // One bank's view of a cue: the shared definition, and the sample handle this bank made for it.
        public class CueSlot
        {
            readonly Cue _def;
            public int Sample;
            public CueSlot(Cue def) { _def = def; }
            public string Id { get { return _def.Id; } }
            public string Name { get { return _def.Name; } }
            public string Meaning { get { return _def.Meaning; } }
            public float Pan { get { return _def.Pan; } }
            public float Volume { get { return _def.Volume; } }
            public SfxSample? Yarg { get { return _def.Yarg; } }
            public string Group { get { return _def.Group; } }
        }

        public static float MasterVolume = 1f;

        public bool Mirror;
        float FretPan(int fret) => Mirror ? -Get(FretIds[fret]).Pan : Get(FretIds[fret]).Pan;

        public static readonly List<Cue> All = new List<Cue>
        {
            new Cue { Id = "green",  Name = Loc.T("Green note"),  Meaning = Loc.T("a note on the green fret, far left, the lowest"), Pan = -0.9f },
            new Cue { Id = "red",    Name = Loc.T("Red note"),    Meaning = Loc.T("a note on the red fret, left"),       Pan = -0.45f },
            new Cue { Id = "yellow", Name = Loc.T("Yellow note"), Meaning = Loc.T("a note on the yellow fret, centre"),  Pan = 0f },
            new Cue { Id = "blue",   Name = Loc.T("Blue note"),   Meaning = Loc.T("a note on the blue fret, right"),     Pan = 0.45f },
            new Cue { Id = "orange", Name = Loc.T("Orange note"), Meaning = Loc.T("a note on the orange fret, far right, the highest"), Pan = 0.9f },
            new Cue { Id = "open",   Name = Loc.T("Open note"),   Meaning = Loc.T("strum with no fret held, a low note in the centre"), Pan = 0f },
            new Cue { Id = "chord", Name = Loc.T("Chord"), Pan = 0f,
                      Meaning = Loc.T("plays with a chord's notes: hold all of them together and strum once") },
            new Cue { Id = "hammeron", Name = Loc.T("Hammer-on"), Pan = 0f,
                      Meaning = Loc.T("press the higher fret without strumming, right after a note you hit") },
            new Cue { Id = "pulloff", Name = Loc.T("Pull-off"), Pan = 0f,
                      Meaning = Loc.T("lift to the lower fret without strumming, right after a note you hit") },
            new Cue { Id = "tap", Name = Loc.T("Tap note"), Pan = 0f,
                      Meaning = Loc.T("press the fret, no strum, even after a miss") },
            new Cue { Id = "sweep", Name = Loc.T("Hit bar"), Pan = 0f,
                      Meaning = Loc.T("runs from a note's sound to the moment the note reaches the hit bar: hit it as this ends") },
            new Cue { Id = "leadin", Name = Loc.T("Hit bar, lane lead-in"), Pan = 0f,
                      Meaning = Loc.T("a note's pitch an octave up, fading in its lane and cut off by a click in that lane as the note reaches the hit bar: hit on the click") },
            new Cue { Id = "click", Name = Loc.T("Hit bar, fast passages"), Pan = 0f,
                      Meaning = Loc.T("marks each moment a note reaches the hit bar when notes are too close for the full hit bar sound: strum on each one") },
            new Cue { Id = "beat", Name = Loc.T("Beat"), Pan = 0f,
                      Meaning = Loc.T("a beat of the song, like a beat line crossing the highway: keep time with it") },
            new Cue { Id = "measure", Name = Loc.T("Bar"), Pan = 0f,
                      Meaning = Loc.T("the first beat of a bar") },
            new Cue { Id = "release", Name = Loc.T("Let go"), Pan = 0f,
                      Meaning = Loc.T("the end of a held note: the hold is complete, let go now or any time after") },
            new Cue { Id = "spstart", Name = Loc.T("Star power phrase start"), Pan = 0f,
                      Meaning = Loc.T("the first note of the star power phrase that makes star power ready: hit every note of it and you can activate star power") },
            new Cue { Id = "spnote", Name = Loc.T("Star power note"), Pan = 0f,
                      Meaning = Loc.T("a note in a star power phrase: hit every note of the phrase to fill a quarter of the bar") },
            new Cue { Id = "splevel", Name = Loc.T("Star power level"), Pan = 0f,
                      Meaning = Loc.T("after a phrase is complete, one to four steps say how many quarters of the bar are full. Two or more: you can activate star power") },
            new Cue { Id = "spready", Name = Loc.T("Star power ready"), Pan = 0f,
                      Meaning = Loc.T("a bright sparkle over a shimmer: star power can be turned on now, and stays ready until you use it. Guitar, bass, keys and vocals: press your star power button. Drums: hit the last note of the next fill") },
            new Cue { Id = "splost", Name = Loc.T("Star power phrase lost"), Pan = 0f,
                      Meaning = Loc.T("you missed a note of a star power phrase, so this phrase gives nothing") },
            new Cue { Id = "hit", Name = Loc.T("[sound] Hit"), Pan = 0f, Meaning = Loc.T("you hit a note; it plays in that fret's or pad's place, an octave above its note") },
            new Cue { Id = "miss", Name = Loc.T("Miss"), Pan = 0f, Meaning = Loc.T("you missed a note") },
            new Cue { Id = "overstrum", Name = Loc.T("Overstrum"), Pan = 0f, Meaning = Loc.T("you strummed when there was no note to hit") },
            new Cue { Id = "dropped", Name = Loc.T("Hold dropped"), Pan = 0f, Meaning = Loc.T("you let go of a held note too early") },
            new Cue { Id = "listen", Name = Loc.T("Listen"), Pan = 0f,
                      Meaning = Loc.T("Listen and Repeat: a pattern of notes starts now. Listen, don't play") },
            new Cue { Id = "yourturn", Name = Loc.T("Your turn"), Pan = 0f,
                      Meaning = Loc.T("Listen and Repeat: ends where your turn starts. Play the pattern back in the same rhythm") },
            new Cue { Id = "kick", Name = Loc.T("Kick"), Group = "drums", Pan = 0f,
                      Meaning = Loc.T("the lowest note, in the centre: the kick pedal. Every drum mode") },
            new Cue { Id = "padred", Name = Loc.T("Red pad"), Group = "drums", Pan = -0.75f,
                      Meaning = Loc.T("the key's root, far left: the red pad, the snare. Every drum mode") },
            new Cue { Id = "padyellow", Name = Loc.T("Yellow pad"), Group = "drums", Pan = -0.25f,
                      Meaning = Loc.T("the second note up, left of centre: the yellow pad, the high tom. Four-lane and pro drums; on five-lane yellow is a cymbal") },
            new Cue { Id = "padblue", Name = Loc.T("Blue pad"), Group = "drums", Pan = 0.25f,
                      Meaning = Loc.T("the third note up, right of centre: the blue pad, the middle tom. Every drum mode") },
            new Cue { Id = "padgreen", Name = Loc.T("Green pad"), Group = "drums", Pan = 0.75f,
                      Meaning = Loc.T("the fourth note up, far right: the green pad, the low tom. Four-lane and pro drums") },
            new Cue { Id = "padgreen5", Name = Loc.T("Five-lane green pad"), Group = "drums", Pan = 0.8f,
                      Meaning = Loc.T("the fifth note up, far right: the green pad. Five-lane drums only") },
            new Cue { Id = "drumroll", Name = Loc.T("Roll"), Group = "drums", Pan = -0.75f,
                      Meaning = Loc.T("a fast stream of one pad's sound, in its lane: a drum roll. Keep hitting that pad, fast and steady, until it stops; the exact timing does not matter. Expert, and Hard on some charts") },
            new Cue { Id = "drumswell", Name = Loc.T("Swell"), Group = "drums", Pan = 0f,
                      Meaning = Loc.T("two pads' sounds alternating fast, each in its lane: a swell. Keep hitting the two pads in turn until it stops; the exact timing does not matter. Expert, and Hard on some charts") },
            new Cue { Id = "drumrollend", Name = Loc.T("Roll end"), Group = "drums", Pan = 0f,
                      Meaning = Loc.T("a rattle that gets faster and louder and ends in a pop, in the centre: the end of a roll or swell. The pop is the moment it ends; stop hitting then") },
            new Cue { Id = "drumfill", Name = Loc.T("Fill"), Group = "drums", Pan = 0f,
                      Meaning = Loc.T("a slow rise while a fill runs, only when star power can be turned on: play anything, then hit the fill's last note to turn star power on") },
            new Cue { Id = "drumhitbar", Name = Loc.T("Drum hit bar"), Group = "drums", Pan = 0f,
                      Meaning = Loc.T("a short sound in the pad's lane at the exact moment a drum note reaches the hit bar, after the note's own sound: hit on it. Click is the same for every pad; Per pad gives each pad its own, the cymbals softer and the kick a low thud. Needs Drum Hit Bar Sounds on") },
            new Cue { Id = "drumleadin", Name = Loc.T("Drum hit bar, lane lead-in"), Group = "drums", Pan = 0f,
                      Meaning = Loc.T("a pad's sound an octave up, fading in its lane and cut off by the drum hit bar sound as the note reaches the hit bar: hit on the sound that cuts it off. Needs Drum Hit Bar Cue on Lane lead-in") },
            new Cue { Id = "drumactivator", Name = Loc.T("Star power hit"), Group = "drums", Pan = 0f,
                      Meaning = Loc.T("with the last note of a fill, when star power can be turned on: hitting this note turns star power on") },
            new Cue { Id = "drumghost", Name = Loc.T("Ghost note"), Group = "drums", Pan = -0.75f,
                      Meaning = Loc.T("a whisper with the pad played softly, in its lane: a ghost note. On a kit, hit it gently") },
            new Cue { Id = "drumaccent", Name = Loc.T("Accent"), Group = "drums", Pan = -0.75f,
                      Meaning = Loc.T("a sharp crack with the pad played loudly, in its lane: an accent. On a kit, hit it hard") },
            new Cue { Id = "cymyellow", Name = Loc.T("Yellow cymbal"), Group = "prodrums", Pan = -0.25f,
                      Meaning = Loc.T("the yellow pad's note an octave up, with a shimmer: the yellow cymbal, the hi-hat. Pro drums and five-lane; plain four-lane drums have no cymbals") },
            new Cue { Id = "cymblue", Name = Loc.T("Blue cymbal"), Group = "prodrums", Pan = 0.25f,
                      Meaning = Loc.T("the blue pad's note an octave up, with a shimmer: the blue cymbal, the ride. Pro drums only") },
            new Cue { Id = "cymgreen", Name = Loc.T("Green cymbal"), Group = "prodrums", Pan = 0.75f,
                      Meaning = Loc.T("the green pad's note an octave up, with a shimmer: the green cymbal, the crash. Pro drums, and the orange cymbal on five-lane; plain four-lane drums have no cymbals") },
            new Cue { Id = "vocalguide", Name = Loc.T("Pitch guide"), Group = "vocals", Pan = 0f,
                      Meaning = Loc.T("a soft tone at the pitch of the next note, just before you sing it. Sing that note, in any octave") },
            new Cue { Id = "pitchup", Name = Loc.T("Sing higher"), Group = "vocals", Pan = 0f,
                      Meaning = Loc.T("a rising sweep while you sing: you are too low to score, go up until it stops") },
            new Cue { Id = "pitchdown", Name = Loc.T("Sing lower"), Group = "vocals", Pan = 0f,
                      Meaning = Loc.T("a falling sweep while you sing: you are too high to score, go down until it stops") },
            new Cue { Id = "vocalperc", Name = Loc.T("Percussion"), Group = "vocals", Pan = 0f,
                      Meaning = Loc.T("a hard double knock: a percussion note, such as a tambourine or cowbell hit. Press your Hit button as soon as you hear it") },
            new Cue { Id = "vocaltalk", Name = Loc.T("Spoken words"), Group = "vocals", Pan = 0f,
                      Meaning = Loc.T("two soft breaths: the next words are spoken, not sung. Any pitch scores, so say them in time with the track") },
            new Cue { Id = "keynote", Name = Loc.T("Key"), Group = "prokeys", Pan = 0f,
                      Meaning = Loc.T("a key to press: its own pitch, two octaves of the keyboard from low C on the left to high C on the right. Held notes keep sounding until the Let go chimes") },
            new Cue { Id = "keygliss", Name = Loc.T("Glissando"), Group = "prokeys", Pan = 0f,
                      Meaning = Loc.T("a quick run up or down the white keys: sweep your hand across the keys in that direction until it ends; any key counts") },
            new Cue { Id = "yarg_spaward",Name = Loc.T("YARG star power gained"), Pan = 0f, Yarg = SfxSample.StarPowerAward,
                      Meaning = Loc.T("YARG's own sound: a star power phrase is complete") },
            new Cue { Id = "yarg_spready", Name = Loc.T("YARG star power ready"), Pan = 0f, Yarg = SfxSample.StarPowerReady,
                      Meaning = Loc.T("YARG's own sound: the bar is half full, star power can be activated") },
            new Cue { Id = "yarg_spdeploy", Name = Loc.T("YARG star power on"), Pan = 0f, Yarg = SfxSample.StarPowerDeploy,
                      Meaning = Loc.T("YARG's own sound: star power is activated") },
            new Cue { Id = "yarg_sprelease", Name = Loc.T("YARG star power over"), Pan = 0f, Yarg = SfxSample.StarPowerRelease,
                      Meaning = Loc.T("YARG's own sound: star power has run out") },
            new Cue { Id = "yarg_miss", Name = Loc.T("YARG miss"), Pan = 0f, Yarg = SfxSample.NoteMiss,
                      Meaning = Loc.T("YARG's own sound: a missed note broke a streak of ten or more") },
            new Cue { Id = "yarg_star", Name = Loc.T("YARG star earned"), Pan = 0f, Yarg = SfxSample.StarGain,
                      Meaning = Loc.T("YARG's own sound: your score reached another star") },
        };

        public enum Kind { Strum, HammerOn, PullOff, Tap }

        static readonly string[] FretIds = { "open", "green", "red", "yellow", "blue", "orange" };
        // Every sound made for one key. A song with a key change has one bank per key, all made when the
        // song starts, so changing key mid-song only swaps which bank the fields below point at.
        class Bank
        {
            public int Id;
            public bool Loaded;
            public int[] Strike = new int[6], Hammer = new int[6], Pull = new int[6], Tap = new int[6],
                Hold = new int[6], Hit = new int[6], Level = new int[5];
            public Dictionary<int, int> Risers = new Dictionary<int, int>(), FillRises = new Dictionary<int, int>();
            public Dictionary<string, int> DrumHits = new Dictionary<string, int>(), Rolls = new Dictionary<string, int>();
            public Dictionary<string, double> PadHz = new Dictionary<string, double>();
            public int[] CueSamples;
        }

        readonly Dictionary<int, Bank> _banks = new Dictionary<int, Bank>();
        Bank _bank;

        int[] _strike, _hammer, _pull, _tap, _hold, _hit, _level;
        Dictionary<int, int> _risers, _fillRises;
        Dictionary<string, int> _drumHits, _rolls;
        Dictionary<string, double> _padHz;

        public static int KeyId(int tonic, bool minor) => ((tonic % 12 + 12) % 12) * 2 + (minor ? 1 : 0);

        Bank BankFor(int id)
        {
            Bank b;
            if (!_banks.TryGetValue(id, out b)) _banks[id] = b = new Bank { Id = id };
            return b;
        }

        // Keeps the cue list's samples with the bank they were made for.
        void Stash()
        {
            if (_bank == null) return;
            _bank.Loaded = _loaded;
            if (_bank.CueSamples == null) _bank.CueSamples = new int[All.Count];
            for (int i = 0; i < All.Count; i++) _bank.CueSamples[i] = _slots[i].Sample;
        }

        void Use(Bank b)
        {
            _bank = b;
            _strike = b.Strike; _hammer = b.Hammer; _pull = b.Pull; _tap = b.Tap; _hold = b.Hold; _hit = b.Hit; _level = b.Level;
            _risers = b.Risers; _fillRises = b.FillRises; _drumHits = b.DrumHits; _rolls = b.Rolls; _padHz = b.PadHz;
            for (int i = 0; i < All.Count; i++) _slots[i].Sample = b.CueSamples != null ? b.CueSamples[i] : 0;
            _loaded = b.Loaded;
            _scale = ScaleOf(b.Id);
        }

        static readonly int[] MajorSteps = { 0, 2, 4, 7, 9 };
        static readonly int[] MinorSteps = { 0, 3, 5, 7, 10 };

        // The pitches one bank's sounds are made from, as MIDI notes: the five tones the frets play (green to
        // orange; the open note is tone 1 an octave down, the drum pads are tones 1 to 5 in order and the cymbals
        // tones 2 to 4 an octave up), the star power key (its root and tonality: the star power bar's chord is the
        // root, the third or fourth, the fifth and the octave) and the pitches of the hold end and hold dropped
        // sounds. A named key is its pentatonic scale with green on A at 69; a custom scale sets them all.
        public class Scale
        {
            public int[] Tones = new int[5];
            public int SpRoot;
            public bool SpMinor;
            public int HoldEnd, Dropped;

            public static Scale Named(int tonic, bool minor)
            {
                int green = 69 + (((tonic - 9) % 12) + 12) % 12;
                var steps = minor ? MinorSteps : MajorSteps;
                var sc = new Scale { SpRoot = green + 12, SpMinor = minor, HoldEnd = green + 12, Dropped = green - 12 };
                for (int i = 0; i < 5; i++) sc.Tones[i] = green + steps[i];
                return sc;
            }

            public string Sig => string.Join(",", Array.ConvertAll(Tones, t => t.ToString())) + "|" + SpRoot + (SpMinor ? "m" : "M") + "|" + HoldEnd + "|" + Dropped;
        }

        // A custom scale is given a bank id from 1000 up, the same scale the same id; named keys use KeyId.
        static readonly Dictionary<int, Scale> _custom = new Dictionary<int, Scale>();
        static readonly Dictionary<string, int> _customIds = new Dictionary<string, int>();

        public static int ScaleId(Scale sc)
        {
            int id;
            if (_customIds.TryGetValue(sc.Sig, out id)) return id;
            id = 1000 + _customIds.Count;
            _customIds[sc.Sig] = id;
            _custom[id] = sc;
            return id;
        }

        static Scale ScaleOf(int id)
        {
            Scale sc;
            if (id >= 1000 && _custom.TryGetValue(id, out sc)) return sc;
            return Scale.Named(id / 2, id % 2 == 1);
        }

        bool _loaded;
        Scale _scale = Scale.Named(9, true);
        public int Generation { get; private set; }

        public CueSlot Get(string id)
        {
            foreach (var c in _slots) if (c.Id == id) return c;
            return null;
        }

        // Note and pad sounds are always in the song key's pentatonic scale; with no key, A minor.
        // A key whose sounds are already made is switched to at once; a new one is made at the next EnsureLoaded.
        public void SetKey(int tonic, bool minor) { SetBank(KeyId(tonic, minor)); }

        // Switches to a bank by id (a named key's KeyId, or a custom scale's ScaleId).
        public void SetBank(int id)
        {
            if (_bank.Id == id) return;
            Stash();
            Use(BankFor(id));
        }

        // A song's keys: makes the sounds of each one now (so a key change mid-song costs nothing) and
        // frees the banks of other keys. The current key is left as it was.
        public void Prepare(IEnumerable<int> keyIds)
        {
            var keep = new HashSet<int>(keyIds) { _bank.Id };
            Stash();
            var stale = new List<int>();
            foreach (var kv in _banks) if (!keep.Contains(kv.Key)) stale.Add(kv.Key);
            foreach (int id in stale) { Free(_banks[id]); _banks.Remove(id); }
            if (!CuePlayer.Ready) return;
            var back = _bank;
            foreach (int id in keep)
            {
                var b = BankFor(id);
                if (b.Loaded) continue;
                Use(b);
                EnsureLoaded();
                Stash();
            }
            Use(back);
        }

        public bool EnsureLoaded()
        {
            if (_loaded) return true;
            if (!CuePlayer.Ready) return false;
            try
            {
                var sc = _scale;
                int green = sc.Tones[0];
                double top = Synth.MidiToHz(sc.SpRoot);
                for (int f = 0; f <= 5; f++)
                {
                    float[] strike, hammer, pull, tap, hold;
                    int midi = f == 0 ? green - 12 : sc.Tones[f - 1];
                    double hz = Synth.MidiToHz(midi);
                    // Note Decay, Glide Distance, Glide Time and the tap clicks are set in Sound Design.
                    double dec = _layer.Settings.NoteDecaySeconds, glide = _layer.Settings.GlideSeconds;
                    double lowHz = hz * Math.Pow(2, -_layer.Settings.GlideSemitones / 12.0), highHz = hz * Math.Pow(2, _layer.Settings.GlideSemitones / 12.0);
                    double gap = _layer.Settings.TapGapSeconds;
                    bool pre = _layer.Settings.PreemptiveTaps;
                    float[] tapKnock = TapKnock(f, gap), tapTone = null;
                    strike = Shaped("fivefret", () => Synth.Tone(hz, Math.Max(0.30, 3 * dec), 0.002, dec, 0.8, 0.5));
                    hammer = Shaped("fivefret", () => Synth.Slur(lowHz, hz, Math.Max(0.32, glide + 2.2 * dec), glide, 0.004, dec, 0.3, 0.5));
                    pull = Shaped("fivefret", () => Synth.Slur(highHz, hz, Math.Max(0.32, glide + 2.2 * dec), glide, 0.004, dec, 0.3, 0.5));
                    tapTone = Shaped("fivefret", () => Synth.Tone(hz, Math.Max(0.28, 2.8 * dec), 0.004, dec, 0.5, 0.42));
                    // Preemptive taps: the first knock comes before the note, and the second knock and the note are
                    // together. Off: the first knock and the note are together, and the second knock comes later. Single knock:
                    // always with the note, so it is not heard first and taken for a strum note.
                    tap = Synth.Overlay(tapKnock, tapTone, pre ? gap : 0);
                    // Held Note Sound: a hiss with no pitch (the default), or the fret's pitch held.
                    hold = _layer.Settings.NoiseHolds ? HoldHiss(f) : Shaped("fivefret", () => Synth.Loop(hz, 0.5, 0.2));
                    var hit = Hit(midi, 45 + f);
                    _strike[f] = LoadOn(strike);
                    _hammer[f] = LoadOn(hammer);
                    _pull[f] = LoadOn(pull);
                    _tap[f] = LoadOn(tap);
                    _hold[f] = LoadOn(hold, loop: true);
                    _hit[f] = LoadOn(hit);
                    Get(FretIds[f]).Sample = LoadOn(Synth.HeldPreview(strike, hold, 0.7));
                }
                double[] rake = { 1500, 2200, 3200, 4600, 6500 };
                float[] chord = new float[0];
                for (int k = 0; k < rake.Length; k++)
                    chord = Synth.Overlay(chord, Synth.Noise(rake[k], 0.04, 0.0005, 0.01, 1.0, 51 + k), 0.012 * k);
                Get("chord").Sample = LoadOn(Synth.Level(chord, 0.55));
                Get("click").Sample = LoadOn(Synth.Noise(1200, 0.04, 0.0005, 0.008, 0.95, 52));
                // A metronome like a DAW's (user, 2026-11-29: like Ableton's), as a woodblock (user:
                // pitched clicks were in the hit bells' range, then shrill): one
                // dry knock, two inharmonic partials and a noise burst, gone in about 20 ms; the first beat
                // of a bar is the higher, louder block. One knock with no glide, unlike the tap and vocal
                // percussion double knocks.
                Get("beat").Sample = LoadOn(Woodblock(700, 0.55, 63));
                Get("measure").Sample = LoadOn(Woodblock(1050, 0.8, 64));
                Get("miss").Sample = LoadOn(Synth.Overlay(Synth.Glide(240, 70, 0.32, "thud", 0.85),
                                                                  Synth.Noise(400, 0.12, 0.001, 0.04, 0.35, 59), 0));
                Get("overstrum").Sample = LoadOn(Synth.Glide(260, 200, 0.07, "thud", 0.45));
                Get("leadin").Sample = LoadOn(Shaped("hit", () => Synth.Swell(Synth.MidiToHz(sc.Tones[2]) * 2, 0.3, 0.2, 0, 0.5)));
                Get("hammeron").Sample = _hammer[3];
                Get("pulloff").Sample = _pull[3];
                Get("tap").Sample = _tap[3];
                Get("hit").Sample = _hit[3];
                double endHz = Synth.MidiToHz(sc.HoldEnd), dropHz = Synth.MidiToHz(sc.Dropped);
                Get("release").Sample = LoadOn(Synth.Sequence(new[] { endHz * 1.5, endHz }, 0.07, 0.16, 0.6, 0.5));
                Get("dropped").Sample = LoadOn(Synth.Sequence(new[] { dropHz * 1.5, dropHz }, 0.09, 0.14, 0.9, 0.5));
                Get("listen").Sample = LoadOn(Synth.NoiseSlide(2400, 500, 0.4, 0.4, 0.05, 0.06, 0.35, 171));
                Get("yourturn").Sample = LoadOn(Synth.NoiseRise(500, 3200, 0.4, 0.35, 172));
                Get("spnote").Sample = LoadOn(Synth.Sequence(new[] { top * 2, top * 3 }, 0.03, 0.10, 0, 0.22));
                Get("spstart").Sample = LoadOn(Synth.Sequence(new[] { top, top * 1.5, top * 2, top * 3 }, 0.045, 0.14, 0.3, 0.35));
                Get("splost").Sample = LoadOn(Synth.Glide(top * 2, top / 2, 0.35, "fall", 0.4));
                var sparkle = Synth.Sequence(new[] { top * 2, top * 3, top * 4, top * 6 }, 0.04, 0.12, 0, 0.3);
                var shimmer = Synth.Noise(8000, 0.6, 0.02, 0.3, 0.22, 147);
                Get("spready").Sample = LoadOn(Synth.Level(Synth.Overlay(shimmer, sparkle, 0.02), 0.5));
                // The star power bar's chord: the root with the third (a major key) or the fourth (a minor key), the fifth and the octave.
                double[] up = { top, top * Math.Pow(2, (sc.SpMinor ? 5 : 4) / 12.0), top * Math.Pow(2, 7 / 12.0), top * 2 };
                for (int n = 1; n <= 4; n++)
                {
                    var hz = new double[n];
                    Array.Copy(up, hz, n);
                    _level[n] = LoadOn(Synth.Sequence(hz, 0.09, 0.12, 0.3, 0.4));
                }
                Get("splevel").Sample = _level[4];
                BuildDrums(sc);
                Get("keynote").Sample = LoadOn(Synth.HeldPreview(KeyStrike(60), KeyHold(60), 0.7));
                Get("keygliss").Sample = LoadOn(Gliss(60, 84, 0.4));
                Get("vocalguide").Sample = LoadOn(Guide(green - 12));
                Get("pitchup").Sample = LoadOn(Synth.NoiseSlide(500, 2600, 0.2, 0.16, 0.004, 0.03, 0.5, 141));
                Get("pitchdown").Sample = LoadOn(Synth.NoiseSlide(2600, 500, 0.2, 0.16, 0.004, 0.03, 0.5, 142));
                var knock = Synth.Overlay(Synth.Overlay(Synth.Noise(450, 0.09, 0.0005, 0.03, 0.7, 148),
                                                        Synth.Noise(1900, 0.08, 0.0005, 0.02, 0.9, 143), 0),
                                          Synth.Noise(5000, 0.04, 0.0005, 0.01, 0.45, 144), 0);
                Get("vocalperc").Sample = LoadOn(Synth.Level(Synth.Overlay(knock, Synth.Noise(2600, 0.07, 0.0005, 0.02, 0.8, 149), 0.06), 0.95));
                Get("vocaltalk").Sample = LoadOn(Synth.Overlay(Synth.Noise(800, 0.12, 0.03, 0.06, 0.35, 145),
                                                                       Synth.Noise(1300, 0.12, 0.03, 0.06, 0.35, 146), 0.15));
                // Ghost note: a breathy whisper. Accent: a short bright crack on top of the pad.
                Get("drumghost").Sample = LoadOn(Synth.Level(Synth.Overlay(Synth.Noise(3200, 0.2, 0.03, 0.07, 0.5, 151),
                                                                                  Synth.Noise(6500, 0.18, 0.03, 0.06, 0.35, 152), 0), 0.45));
                Get("drumaccent").Sample = LoadOn(Synth.Level(Synth.Overlay(Synth.Overlay(Synth.Noise(2400, 0.07, 0.0005, 0.018, 0.9, 153),
                                                                                                  Synth.Noise(7000, 0.05, 0.0005, 0.012, 0.7, 154), 0),
                                                                                    Synth.Tone(1760, 0.06, 0.0005, 0.015, 0.9, 0.5), 0), 0.9));
                _loaded = true;
                _bank.Loaded = true;
                EnsureRiser(0.3);
                MelonLogger.Msg("CueBank: made the cue sounds for " + (_bank.Id < 1000 ? KeyDetect.Names[_bank.Id / 2] + (_bank.Id % 2 == 1 ? " minor" : " major") + " pentatonic" : "a custom scale (" + sc.Sig + ")"));
            }
            catch (Exception ex) { ModLog.Warn("CueBank.EnsureLoaded", ex); _loaded = true; }
            return true;
        }

        void BuildDrums(Scale sc)
        {
            int root = sc.Tones[0];
            Get("kick").Sample = LoadOn(Pad(root - 12, 0.9));
            _drumHits["kick"] = LoadOn(Hit(root - 12, 120));
            _padHz["kick"] = Synth.MidiToHz(root - 12);
            string[] pads = { "padred", "padyellow", "padblue", "padgreen", "padgreen5" };
            for (int i = 0; i < pads.Length; i++)
            {
                Get(pads[i]).Sample = LoadOn(Pad(sc.Tones[i], 0.8));
                _drumHits[pads[i]] = LoadOn(Hit(sc.Tones[i], 121 + i));
                _padHz[pads[i]] = Synth.MidiToHz(sc.Tones[i]);
            }
            string[] cyms = { "cymyellow", "cymblue", "cymgreen" };
            for (int i = 0; i < cyms.Length; i++)
            {
                double level = _layer.Settings.ShimmerLevel;
                int cym = i;
                var body = Shaped("drums", () => Synth.Tone(Synth.MidiToHz(sc.Tones[cym + 1] + 12), 0.4, 0.002, 0.14, 0.4, 0.42));
                // Cymbal Shimmer Level scales the noise: 1 is the original level, 0 leaves only the tone.
                Get(cyms[i]).Sample = LoadOn(level > 0 ? Synth.Overlay(body, Synth.Noise(7000, 0.12, 0.001, 0.04, 0.12 * level, 110 + i), 0) : body);
                _drumHits[cyms[i]] = LoadOn(Hit(sc.Tones[i + 1] + 12, 126 + i));
                _padHz[cyms[i]] = Synth.MidiToHz(sc.Tones[i + 1] + 12);
            }
            Get("drumhitbar").Sample = LoadOn(HitBarSound("click"));
            Get("drumleadin").Sample = LoadOn(Shaped("hit", () => Synth.Swell(Synth.MidiToHz(sc.Tones[0]) * 2, 0.3, 0.2, 0, 0.5)));
            Get("drumroll").Sample = LoadOn(Repeat(RollLoop("padred", false), 2));
            Get("drumswell").Sample = LoadOn(Repeat(Mix(RollLoop("padred", false), RollLoop("padblue", true)), 2));
            double top = Synth.MidiToHz(sc.SpRoot);
            Get("drumfill").Sample = LoadOn(FillRise(1.2));
            Get("drumrollend").Sample = LoadOn(RollEnd(0.4));
            Get("drumactivator").Sample = LoadOn(Synth.Overlay(Synth.Sequence(new[] { top * 1.5, top * 2, top * 3 }, 0.035, 0.12, 0.3, 0.35),
                                                                     Synth.Glide(top, top * 4, 0.18, "rise", 0.25), 0.1));
        }

        // A woodblock knock: the block's main mode, a weaker inharmonic one (2.7 times up, as on a real
        // block), both dying in under 25 ms, and a burst of noise for the strike.
        public static float[] Woodblock(double f, double peak, int seed)
        {
            var body = Synth.Overlay(Synth.Tone(f, 0.08, 0.0002, 0.018, 0, 0.8),
                                     Synth.Tone(f * 2.7, 0.05, 0.0002, 0.008, 0, 0.35), 0);
            return Synth.Level(Synth.Overlay(body, Synth.Noise(f * 2.2, 0.012, 0.0001, 0.003, 0.5, seed), 0), peak);
        }

        // How long before its cue time a tap's sound starts: its first knock comes that much before the note, whose
        // tone and second knock land on the cue time. 0 with Preemptive Taps off, where the sound starts on the note.
        public double TapPreRoll => _layer.Settings.PreemptiveTaps ? _layer.Settings.TapGapSeconds : 0;

        // A tap's two knocks: a low one, then a high one the gap later.
        static float[] TapKnock(int f, double gap)
        {
            var low = Synth.Overlay(Synth.Glide(1100, 600, 0.05, "fall", 0.5),
                                    Synth.Noise(2600, 0.03, 0.0003, 0.006, 0.45, 71 + f), 0);
            var high = Synth.Overlay(Synth.Glide(1500, 850, 0.05, "fall", 0.5),
                                     Synth.Noise(3400, 0.03, 0.0003, 0.006, 0.45, 77 + f), 0);
            return Synth.Overlay(low, high, gap);
        }

        // Builds one sound in the waveform chosen for its group (see _layer.Settings.WaveFor).
        T Shaped<T>(string group, Func<T> make)
        {
            var before = Synth.Shape;
            Synth.Shape = _layer.Settings.WaveFor(group);
            try { return make(); }
            finally { Synth.Shape = before; }
        }

        float[] Hit(int midi, int seed) => Shaped("hit", () =>
            Synth.Overlay(Synth.Tone(Synth.MidiToHz(midi) * 2, 0.22, 0.001, 0.07, 0.7, 0.62),
                          Synth.Noise(5000, 0.02, 0.0003, 0.004, 0.3, seed), 0));

        float[] Guide(int midi) => Shaped("vocals", () => Synth.Tone(Synth.MidiToHz(midi), 0.4, 0.015, 0.18, 0.2, 0.5));

        readonly Dictionary<int, int> _guides = new Dictionary<int, int>();

        public void PrepareGuides(IEnumerable<int> midis)
        {
            if (!EnsureLoaded()) return;
            foreach (int m in midis)
                if (!_guides.ContainsKey(m)) _guides[m] = LoadOn(Guide(m));
        }

        public int PlayGuide(int midi, float volume)
        {
            if (!EnsureLoaded()) return 0;
            int sample;
            if (!_guides.TryGetValue(midi, out sample)) _guides[midi] = sample = LoadOn(Guide(midi));
            return PlayOn(sample, 0f, volume * Get("vocalguide").Volume * MasterVolume);
        }

        public int PlayDrumHit(string padId, float pan, float volume)
        {
            int sample;
            if (!EnsureLoaded() || !_drumHits.TryGetValue(padId, out sample)) return 0;
            return PlayOn(sample, pan, volume * Get("hit").Volume * MasterVolume);
        }

        // The sound of a held note with Held Note Sound on Noise: band-passed noise, no pitch, looped. Each
        // fret's hiss is a little brighter than the one to its left.
        static readonly double[] HissCentres = { 700, 1000, 1400, 1950, 2700, 3700 };
        static float[] HoldHiss(int fret) => Synth.NoiseLoop(HissCentres[fret], 0.14, 181 + fret);

        float[] KeyStrike(int midi)
        {
            double dec = _layer.Settings.NoteDecaySeconds * 1.1;
            return Shaped("prokeys", () => Synth.Tone(Synth.MidiToHz(midi), Math.Max(0.32, 2.9 * dec), 0.002, dec, 0.7, 0.5));
        }
        // A held key hisses too (Held Note Sound on Noise), brighter for higher keys, or holds its pitch.
        float[] KeyHold(int midi) => _layer.Settings.NoiseHolds
            ? Synth.NoiseLoop(800 * Math.Pow(2, (midi - 60) / 16.0), 0.13, 200 + midi % 40)
            : Shaped("prokeys", () => Synth.Loop(Synth.MidiToHz(midi), 0.5, 0.18));

        public static float[] Gliss(int fromMidi, int toMidi, double seconds)
        {
            var hz = new List<double>();
            int step = toMidi >= fromMidi ? 1 : -1;
            for (int m = fromMidi; step > 0 ? m <= toMidi : m >= toMidi; m += step)
            {
                int pc = ((m % 12) + 12) % 12;
                if (pc == 1 || pc == 3 || pc == 6 || pc == 8 || pc == 10) continue;
                hz.Add(Synth.MidiToHz(m));
            }
            if (hz.Count == 0) hz.Add(Synth.MidiToHz(fromMidi));
            double spacing = hz.Count > 1 ? seconds / (hz.Count - 1) : 0.05;
            return Synth.Sequence(hz.ToArray(), spacing, 0.12, 0.6, 0.4);
        }

        class KeySamples { public int Strike, Hold, Hit; }
        readonly Dictionary<int, KeySamples> _keys = new Dictionary<int, KeySamples>();
        readonly List<int> _glisses = new List<int>();

        KeySamples KeyOf(int midi)
        {
            KeySamples k;
            if (!_keys.TryGetValue(midi, out k))
                _keys[midi] = k = new KeySamples { Strike = LoadOn(KeyStrike(midi)), Hold = LoadOn(KeyHold(midi), loop: true), Hit = LoadOn(Hit(midi, 140 + midi % 20)) };
            return k;
        }

        public void PrepareKeys(IEnumerable<int> midis)
        {
            if (!EnsureLoaded()) return;
            foreach (int m in midis) KeyOf(m);
        }

        public int PlayKey(int midi, float pan, float volume)
        {
            if (!EnsureLoaded()) return 0;
            return PlayOn(KeyOf(midi).Strike, pan, volume * Get("keynote").Volume * MasterVolume);
        }

        // The full volume of the held tones, for Long Holds to work from.
        public float KeyHoldVolume => Get("keynote").Volume * MasterVolume;
        public float HoldVolume(int fret) => Get(FretIds[fret]).Volume * MasterVolume;

        public int StartKeyHold(int midi, float pan)
        {
            if (!EnsureLoaded()) return 0;
            return FadeInOn(KeyOf(midi).Hold, pan, Get("keynote").Volume * MasterVolume, 60);
        }

        public int PlayKeyHit(int midi, float pan, float volume)
        {
            if (!EnsureLoaded()) return 0;
            return PlayOn(KeyOf(midi).Hit, pan, volume * Get("hit").Volume * MasterVolume);
        }

        public void FreeGlisses()
        {
            foreach (var g in _glisses) CuePlayer.Free(g);
            _glisses.Clear();
        }

        public int LoadGliss(int fromMidi, int toMidi, double seconds)
        {
            if (!EnsureLoaded()) return 0;
            int s = LoadOn(Gliss(fromMidi, toMidi, seconds));
            _glisses.Add(s);
            return s;
        }

        public int PlayGliss(int sample, float volume)
        {
            if (sample == 0) return 0;
            return PlayOn(sample, 0f, volume * Get("keygliss").Volume * MasterVolume);
        }


        float[] RollLoop(string padId, bool late)
        {
            const double Period = 1.0 / 12;
            int n = CuePlayer.SampleRate / 2;
            var d = new float[n];
            double hz;
            if (!_padHz.TryGetValue(padId, out hz)) hz = 440;
            var strike = Shaped("drums", () => Synth.Tone(hz, 0.07, 0.001, 0.025, 0.6, 0.45));
            for (int k = 0; k < 6; k++)
            {
                int at = (int) ((k + (late ? 0.5 : 0)) * Period * CuePlayer.SampleRate);
                for (int i = 0; i < strike.Length; i++) d[(at + i) % n] += strike[i];
            }
            return d;
        }

        static float[] Repeat(float[] d, int times)
        {
            var r = new float[d.Length * times];
            for (int i = 0; i < r.Length; i++) r[i] = d[i % d.Length];
            return r;
        }

        static float[] Mix(float[] a, float[] b)
        {
            var r = new float[Math.Max(a.Length, b.Length)];
            for (int i = 0; i < r.Length; i++) r[i] = (i < a.Length ? a[i] : 0f) + (i < b.Length ? b[i] : 0f);
            return r;
        }

        public int StartRoll(string padId, bool swell, bool late, float pan, float volume)
        {
            if (!EnsureLoaded()) return 0;
            string key = padId + (late ? "+" : "");
            int sample;
            if (!_rolls.TryGetValue(key, out sample)) _rolls[key] = sample = LoadOn(RollLoop(padId, late), loop: true);
            // A 1 ms fade only, to avoid a click: a longer one would soften the loop's first strike, which has to be a clear hit.
            return FadeInOn(sample, pan, volume * Get(swell ? "drumswell" : "drumroll").Volume * MasterVolume, 1);
        }

        float[] FillRise(double seconds)
        {
            double top = Synth.MidiToHz(_scale.SpRoot);
            return Synth.Overlay(Synth.Glide(top / 2, top, seconds, "rise", 0.25), Synth.NoiseRise(800, 3000, seconds, 0.08, 109), 0);
        }

        // A rattle of short noise bursts that come faster and louder, then a pop: the sound is `seconds` long before the pop,
        // so the pop lands where the sound ends in time, and the rattle starts that long before.
        static float[] RollEnd(double seconds)
        {
            double t = 0;
            float[] d = new float[0];
            for (int k = 0; t < seconds - 0.03; k++)
            {
                double x = t / seconds;
                var burst = Synth.Noise(2400 + 1200 * x, 0.025, 0.0004, 0.009, 1.0, 300 + k);
                float g = (float) (0.12 + 0.6 * x * x);
                for (int i = 0; i < burst.Length; i++) burst[i] *= g;
                d = Synth.Overlay(d, burst, t);
                t += 0.075 * (1 - 0.65 * x);
            }
            var pop = Synth.Overlay(Synth.Noise(1800, 0.06, 0.0002, 0.02, 1.0, 399), Synth.Glide(320, 110, 0.06, "fall", 0.7), 0);
            return Synth.Level(Synth.Overlay(d, pop, seconds), 0.9);
        }

        // The roll end sound, its rattle `seconds` long before the pop. Lengths in 50 ms steps are made once each.
        public int PlayRollEnd(double seconds, float volume)
        {
            if (!EnsureLoaded()) return 0;
            int ms = (int) Math.Round(Math.Max(0.1, Math.Min(0.6, seconds)) * 20) * 50;
            int sample;
            if (!_fillRises.TryGetValue(100000 + ms, out sample)) _fillRises[100000 + ms] = sample = LoadOn(RollEnd(ms / 1000.0));
            return PlayOn(sample, 0f, volume * Get("drumrollend").Volume * MasterVolume);
        }

        public int PlayFill(double seconds, float volume)
        {
            if (!EnsureLoaded()) return 0;
            // 50 ms steps: each length is made once, not once per fill.
            int ms = (int) Math.Round(Math.Max(0.5, Math.Min(6.0, seconds)) * 20) * 50;
            int sample;
            if (!_fillRises.TryGetValue(ms, out sample)) _fillRises[ms] = sample = LoadOn(FillRise(ms / 1000.0));
            return PlayOn(sample, 0f, volume * Get("drumfill").Volume * MasterVolume);
        }

        float[] Pad(int midi, double bright)
        {
            double dec = _layer.Settings.DrumDecaySeconds;
            return Shaped("drums", () => Synth.Tone(Synth.MidiToHz(midi), Math.Max(0.22, 3.1 * dec), 0.002, dec, bright, 0.5));
        }

        // The drum hit bar sounds: short noise bursts that mark the exact moment a drum note reaches the hit bar.
        // They are made as loud as a sample can be (cymbals a little under), because a cue's channel volume
        // never goes above 1 at full music volume, so the level is in the sample, as with the guitar hit bar click.
        // They do not depend on the key, so they are made when first needed and kept until Rebuild.
        readonly Dictionary<string, int> _hitBar = new Dictionary<string, int>();

        // A noise burst with a short bright transient over it (2600 Hz, `bright` of the burst's level).
        static float[] PadBurst(double centre, double seconds, double attack, double decay, double peak, double bright, int seed)
        {
            return Synth.Level(Synth.Overlay(Synth.Noise(centre, seconds, attack, decay, 1.0, seed),
                                             Synth.Noise(2600, 0.012, 0.0002, 0.003, bright, seed + 40), 0), peak);
        }

        // The kick's hit bar sound, in the style of a 909's attack: a sharp spike on the very start over a burst of
        // low band noise (around 300 Hz), like the pads' bursts but lower, with only a very short, quiet pitched
        // thump under it (from about 230 Hz down to 120 Hz). There is no sustained low tone, so it does not cover the
        // low end of the song's own kick.
        static float[] Kick909()
        {
            const int rate = CuePlayer.SampleRate;
            var body = Synth.Noise(300, 0.07, 0.0004, 0.02, 1.0, 173);
            int n = (int) (0.05 * rate);
            var thump = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double) i / rate;
                phase += 2 * Math.PI * (120 + 110 * Math.Exp(-t / 0.008)) / rate;
                thump[i] = (float) (Math.Sin(phase) * Math.Exp(-t / 0.014));
            }
            var spike = Synth.Noise(3000, 0.008, 0.0001, 0.0012, 0.9, 174);
            var mix = Synth.Overlay(Synth.Overlay(body, Synth.Level(thump, 0.35), 0), spike, 0);
            return Synth.Level(mix, 0.98);
        }

        static float[] HitBarSound(string id)
        {
            switch (id)
            {
                case "click": return Synth.Noise(1200, 0.04, 0.0005, 0.008, 0.98, 160);
                // The kick: a sharp spike and a burst of low noise with a brief quiet thump, not a sustained tone.
                case "kick": return Kick909();
                // The pads sit close together in pitch, with the yellow pad (700 Hz) as the reference. Each pad
                // further right has less high-frequency attack of its own, so a short bright transient is added
                // and made stronger for each pad to the right, so that they all sound about as clear as yellow.
                case "padred":
                    return Synth.Level(Synth.Overlay(Synth.Noise(800, 0.06, 0.0004, 0.014, 1.0, 162),
                                                     Synth.Noise(1800, 0.04, 0.0004, 0.008, 0.5, 163), 0), 0.98);
                case "padyellow": return PadBurst(700, 0.05, 0.0005, 0.012, 0.98, 0.15, 164);
                case "padblue": return PadBurst(640, 0.055, 0.0005, 0.012, 0.98, 0.35, 165);
                case "padgreen":
                case "padgreen5": return PadBurst(600, 0.06, 0.0005, 0.013, 0.98, 0.55, 166);
                // The cymbals strike like the drum pads: the same short, tight burst with a bright transient on it.
                // A cymbal pad is thinner and not fixed rigidly into the shell (it sits on a rod), so it is a little
                // duller: a slightly slower attack, a little lower, less of the bright transient, and a little quieter.
                // They are not the accent cue (a sharp 2 kHz crack with a tone) and not a long wash.
                case "cymyellow": return PadBurst(650, 0.06, 0.001, 0.014, 0.8, 0.1, 167);
                case "cymblue": return PadBurst(600, 0.06, 0.001, 0.014, 0.8, 0.2, 168);
                case "cymgreen": return PadBurst(560, 0.065, 0.001, 0.015, 0.8, 0.35, 169);
                default: return Synth.Noise(1200, 0.04, 0.0005, 0.008, 0.8, 160);
            }
        }

        // padId is the pad's sound id; with perPad off every pad gets the same click.
        // delayMs is a few milliseconds of silence before the sound, built into the sample so it is exact: pads
        // hit together are spread across it so their noise bursts do not add up in phase.
        public int PlayDrumHitBar(string padId, bool perPad, float pan, float volume, int delayMs = 0)
        {
            if (!EnsureLoaded()) return 0;
            string id = perPad ? padId : "click";
            string key = delayMs > 0 ? id + ":" + delayMs : id;
            int sample;
            if (!_hitBar.TryGetValue(key, out sample))
            {
                var data = HitBarSound(id);
                if (delayMs > 0) data = Synth.Overlay(new float[0], data, delayMs / 1000.0);
                _hitBar[key] = sample = LoadOn(data);
            }
            var c = Get("drumhitbar");
            return PlayOn(sample, pan, volume * c.Volume * MasterVolume);
        }

        // ---- beat ticks ----

        // A beat tick sound on this layer's device. The caller frees it with CuePlayer.Free.
        public int LoadTick(float[] data) { return LoadOn(data); }

        // One beat tick. A bar's first tick takes the Bar cue's volume and the rest the Beat cue's, as they always did.
        public int PlayTick(int sample, bool bar, float volume)
        {
            var c = Get(bar ? "measure" : "beat");
            if (c == null || sample == 0) return 0;
            return PlayOn(sample, c.Pan, volume * c.Volume * MasterVolume);
        }

        int _tickPreview;

        // Heard when Beat Tick Sound changes: the four sounds, A to D, a third of a second apart.
        public void PlayTickPreview(string name)
        {
            if (!EnsureLoaded()) return;
            try
            {
                var m = MetronomeStore.Load(name) ?? Metronome.Woodblock();
                float[] all = new float[0];
                for (int i = 0; i < Metronome.Slots; i++) all = Synth.Overlay(all, m.Render(i), 0.33 * i);
                int old = _tickPreview;
                _tickPreview = LoadOn(all);
                if (old != 0) CuePlayer.Free(old);
                var c = Get("measure");
                PlayOn(_tickPreview, c.Pan, 0.8f * c.Volume * MasterVolume);
            }
            catch (Exception ex) { ModLog.Warn("CueBank.PlayTickPreview", ex); }
        }

        // Heard when Drum Hit Bar Sounds changes: the click, or the snare's own sound for Per pad.
        public void PlayDrumHitBarPreview(string mode)
        {
            if (mode == "off") return;
            PlayDrumHitBar(mode == "pad" ? "padred" : "click", mode == "pad", 0f, 1f);
        }

        // One of the hit bar sounds on its own, for the Sound Glossary: "kick", "padred" ... "cymgreen".
        public int PlayDrumHitBarSound(string padId) => PlayDrumHitBar(padId, true, 0f, 1f);

        // The ghost whisper or accent crack, in the pad's place.
        public int PlayDrumMark(bool ghost, float pan, float volume)
        {
            if (!EnsureLoaded()) return 0;
            var c = Get(ghost ? "drumghost" : "drumaccent");
            if (c == null || c.Sample == 0) return 0;
            return PlayOn(c.Sample, pan, volume * c.Volume * MasterVolume);
        }

        public int PlayDrum(string id, float pan, float volume)
        {
            if (!EnsureLoaded()) return 0;
            var c = Get(id);
            if (c == null || c.Sample == 0) return 0;
            return PlayOn(c.Sample, pan, volume * c.Volume * MasterVolume);
        }

        public void EnsureRiser(double seconds)
        {
            if (!EnsureLoaded()) return;
            int ms = (int) Math.Round(seconds * 1000);
            int sample;
            if (!_risers.TryGetValue(ms, out sample))
            {
                double top = Synth.MidiToHz(_scale.SpRoot);
                sample = LoadOn(Synth.Glide(top / 4, top, seconds, "rise", 0.3));
                _risers[ms] = sample;
            }
            Get("sweep").Sample = sample;
        }

        public int PlayRiser(double seconds, float volume)
        {
            EnsureRiser(seconds);
            int sample;
            if (!_risers.TryGetValue((int) Math.Round(seconds * 1000), out sample)) return 0;
            return PlayOn(sample, 0f, volume * Get("sweep").Volume * MasterVolume);
        }

        // Lane lead-ins: a note's hit sound swelling in, so its peak lands on the hit time. One sample per
        // pitch and setting, made when first needed and dropped when the length or start level changes.
        readonly Dictionary<string, int> _leadIns = new Dictionary<string, int>();
        string _leadInSig = "";

        double FretHz(int fret)
        {
            return Synth.MidiToHz(fret == 0 ? _scale.Tones[0] - 12 : _scale.Tones[fret - 1]);
        }

        public int PlayLeadIn(double hz, float pan, double seconds, float volume)
        {
            if (!EnsureLoaded()) return 0;
            int startPct = _layer.Settings.LeadInStartPercent;
            int noisePct = _layer.Settings.LeadInNoisePercent;
            string sig = startPct + ":" + noisePct + ":" + _layer.Settings.WaveFor("hit");
            if (sig != _leadInSig)
            {
                foreach (var h in _leadIns.Values) CuePlayer.Free(h);
                _leadIns.Clear();
                _leadInSig = sig;
            }
            int ms = (int) Math.Round(seconds * 100) * 10;
            if (ms < 10) return 0;
            string key = Math.Round(hz * 100) + ":" + ms;
            int sample;
            if (!_leadIns.TryGetValue(key, out sample))
                _leadIns[key] = sample = LoadOn(Shaped("hit", () => Synth.Swell(hz, ms / 1000.0, startPct / 100.0, noisePct / 100.0, 0.5)));
            return PlayOn(sample, pan, volume * Get("leadin").Volume * MasterVolume);
        }

        // The drum lane lead-in: a pad's sound, an octave up, swelling to the hit. Its own start level and noise.
        readonly Dictionary<string, int> _drumLeadIns = new Dictionary<string, int>();
        string _drumLeadInSig = "";

        public int PlayDrumLeadIn(string padId, float pan, double seconds, float volume)
        {
            if (!EnsureLoaded()) return 0;
            double padHz;
            if (!_padHz.TryGetValue(padId, out padHz)) return 0;
            int startPct = _layer.Settings.DrumLeadInStartPercent;
            int noisePct = _layer.Settings.DrumLeadInNoisePercent;
            string sig = startPct + ":" + noisePct + ":" + _layer.Settings.WaveFor("hit");
            if (sig != _drumLeadInSig)
            {
                foreach (var h in _drumLeadIns.Values) CuePlayer.Free(h);
                _drumLeadIns.Clear();
                _drumLeadInSig = sig;
            }
            int ms = (int) Math.Round(seconds * 100) * 10;
            if (ms < 10) return 0;
            // The pad's pitch is part of the key: it changes with the song's key, and a swell made for the old key must not be reused.
            string key = padId + ":" + Math.Round(padHz * 100) + ":" + ms;
            int sample;
            if (!_drumLeadIns.TryGetValue(key, out sample))
                _drumLeadIns[key] = sample = LoadOn(Shaped("hit", () => Synth.Swell(padHz * 2, ms / 1000.0, startPct / 100.0, noisePct / 100.0, 0.5)));
            return PlayOn(sample, pan, volume * Get("drumleadin").Volume * MasterVolume);
        }

        public float PanOfFret(int fret) => FretPan(fret);

        // The click at a lane lead-in's hit point, in the note's lane (the middle of its lanes for a chord).
        public int PlayClick(float pan, float volume)
        {
            if (!EnsureLoaded()) return 0;
            return PlayOn(Get("click").Sample, pan, volume * Get("click").Volume * MasterVolume);
        }

        public int PlayFretLeadIn(int fret, double seconds, float volume) => PlayLeadIn(FretHz(fret) * 2, FretPan(fret), seconds, volume);

        public int PlayKeyLeadIn(int midi, float pan, double seconds, float volume) => PlayLeadIn(Synth.MidiToHz(midi) * 2, pan, seconds, volume);

        public void FreeLeadIns()
        {
            foreach (var h in _leadIns.Values) CuePlayer.Free(h);
            _leadIns.Clear();
            foreach (var h in _drumLeadIns.Values) CuePlayer.Free(h);
            _drumLeadIns.Clear();
            _drumLeadInSig = "";
        }

        static readonly HashSet<string> Shared = new HashSet<string> { "hit", "sweep", "hammeron", "pulloff", "tap", "splevel" };

        // Frees a bank that is not the current one. Pro keys, glissando and pitch guide sounds do not
        // depend on the key and are kept.
        void Free(Bank b)
        {
            foreach (var arr in new[] { b.Strike, b.Hammer, b.Pull, b.Tap, b.Hold, b.Hit, b.Level })
                for (int i = 0; i < arr.Length; i++) { CuePlayer.Free(arr[i]); arr[i] = 0; }
            if (b.CueSamples != null)
                for (int i = 0; i < All.Count; i++) { if (!Shared.Contains(All[i].Id)) CuePlayer.Free(b.CueSamples[i]); b.CueSamples[i] = 0; }
            foreach (var d in new[] { b.Risers, b.FillRises }) { foreach (var h in d.Values) CuePlayer.Free(h); d.Clear(); }
            foreach (var d in new[] { b.DrumHits, b.Rolls }) { foreach (var h in d.Values) CuePlayer.Free(h); d.Clear(); }
            b.PadHz.Clear();
            b.Loaded = false;
        }

        // Drops every sound made so far so the next use makes them again, after a Sound Design setting changed.
        public void Rebuild()
        {
            try
            {
                Stash();
                foreach (var b in _banks.Values) Free(b);
                foreach (var k in _keys.Values) { CuePlayer.Free(k.Strike); CuePlayer.Free(k.Hold); CuePlayer.Free(k.Hit); }
                _keys.Clear();
                foreach (var g in _guides.Values) CuePlayer.Free(g);
                _guides.Clear();
                foreach (var h in _hitBar.Values) CuePlayer.Free(h);
                _hitBar.Clear();
                FreeLeadIns();
                _leadInSig = "";
                Use(_bank);
                Generation++;
            }
            catch (Exception ex) { ModLog.Warn("CueBank.Rebuild", ex); }
        }

        public int Play(string id, float volume = 1f)
        {
            var c = Get(id);
            if (c == null) return 0;
            if (c.Yarg.HasValue)
            {
                try { GlobalAudioHandler.PlaySoundEffect(c.Yarg.Value); }
                catch (Exception ex) { ModLog.Warn("CueBank.Play " + id, ex); }
                return 0;
            }
            if (!EnsureLoaded() || c.Sample == 0) return 0;
            return PlayOn(c.Sample, c.Pan, volume * c.Volume * MasterVolume);
        }

        public int PlayNote(int fret, Kind kind)
        {
            if (!EnsureLoaded()) return 0;
            var c = Get(FretIds[fret]);
            int sample = _strike[fret];
            float kindVolume = 1f;
            switch (kind)
            {
                case Kind.HammerOn: sample = _hammer[fret]; kindVolume = Get("hammeron").Volume; break;
                case Kind.PullOff: sample = _pull[fret]; kindVolume = Get("pulloff").Volume; break;
                case Kind.Tap: sample = _tap[fret]; kindVolume = Get("tap").Volume; break;
            }
            return PlayOn(sample, FretPan(fret), c.Volume * kindVolume * MasterVolume);
        }

        public int StartHold(int fret)
        {
            if (!EnsureLoaded()) return 0;
            var c = Get(FretIds[fret]);
            return FadeInOn(_hold[fret], FretPan(fret), c.Volume * MasterVolume, 60);
        }

        public int PlayHit(int fret, float volume)
        {
            if (!EnsureLoaded()) return 0;
            return PlayOn(_hit[fret], FretPan(fret), volume * Get("hit").Volume * MasterVolume);
        }

        public int PlayLevel(int quarters, float volume)
        {
            if (!EnsureLoaded()) return 0;
            quarters = Math.Max(1, Math.Min(4, quarters));
            return PlayOn(_level[quarters], 0f, volume * Get("splevel").Volume * MasterVolume);
        }
    }
}
