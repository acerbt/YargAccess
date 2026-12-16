using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace YargAccess.Audio
{
    // What Beat Ticks sound like and in which order they play. Four ticks, A to D, share one waveform and one length
    // (as in a DAW's metronome settings); each is a frequency or a WAV sample. B, C and D sit a set number of
    // decibels under A. A pattern of letters per time signature, with a multiplier, says which tick plays on which count.
    // A few stock sounds are built in (Woodblock, Click, Hi-hat tick, Square click and Mechanical metronome); the rest are profiles,
    // one file each in UserData\YargAccessBeatTicks, that the launcher can make from templates and edit. A profile's samples are in
    // UserData\YargAccessBeatSamples\<its name>, so a profile and its samples can be moved or shared together.
    public static class BeatSound
    {
        // An approximation of a pendulum metronome's tick: a short click of band-passed noise, like the guitar hit bar's click, with a
        // bell that rings on under it when BellHz is above 0. Each of its times is its own, so a 5 ms click can sit over a
        // bell that rings for a second.
        public class Analog
        {
            public double ClickMs = 10, PitchHz = 2400, Noise = 1, BellHz = 0, BellMs = 800, BellDb = -6;
            // A second bell partial, for bells that are really two pitches (Bell2Hz above 0): its pitch and its level under the first. With
            // none, the bell has a few inharmonic partials of a small bell.
            public double Bell2Hz = 0, Bell2Db = -6;
            // Where the noise is centred when that is not the pitch (above 0), so a click can be a low tone with bright noise on it.
            public double NoiseHz = 0;
            // How narrow the noise band is: a low number is a wide hiss, a high one a narrow ring that sounds pitched. 0 is the usual 2.
            public double NoiseQ = 0;
            public Analog Copy() { return (Analog) MemberwiseClone(); }
        }

        // A tick is a frequency (drawn in the profile's wave), a WAV sample, or analog. A sample wins over analog, which wins over the frequency.
        public class Tick { public double Hz = 800; public string Sample; public Analog Analog; }

        public class Pattern
        {
            public string Letters = "ABBB";
            public double Multiplier = 1.0;
        }

        public class Profile
        {
            // The profile's name when it came from a file; its samples are looked for in the folder of that name first.
            public string Name;
            public string Wave = "woodblock";
            // "flat": the tone holds its level for the whole length, as a DAW's metronome beep does; "decay": it dies away, as a click does.
            public string Envelope = "flat";
            public double LengthMs = 20, VolumeDb = 0, RelativeDb = -6;
            public Tick[] Ticks = { new Tick(), new Tick(), new Tick(), new Tick() };
            // A tick's own gain under A in dB, which replaces RelativeDb for that tick (B, C and D only); null uses RelativeDb.
            public double?[] Gain = new double?[4];
            public double GainOf(int i) { return i == 0 ? 0 : (Gain[i] ?? RelativeDb); }
            public Pattern Default = new Pattern();
            public Dictionary<string, Pattern> Signatures = new Dictionary<string, Pattern>();
        }

        public static readonly string[] Waves = { "sine", "triangle", "square", "sinesquare", "saw", "noise", "woodblock" };

        const double MinLength = 2, MaxLength = 250, MinVolume = -60, MaxVolume = 3, MinRelative = -24, MaxRelative = 6;
        const int MaxSampleSeconds = 2;

        static Profile _profile;
        static readonly int[] _handles = new int[4];
        static bool _built;

        // The stock sounds, in the order the setting lists them. Everything else Preset knows is a template: the launcher
        // can make a profile from it, and a retired sound a player had picked becomes a profile (see Migrate).
        public static readonly string[] Stock = { "woodblock", "click", "hihat", "square", "analog" };

        // The setting's value for a profile file.
        public const string FilePrefix = "file:";

        public static string ProfileFolder
        {
            get
            {
                string root = Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "";
                return Path.Combine(Path.Combine(root, "UserData"), "YargAccessBeatTicks");
            }
        }

        // The profile files' names, without .txt, in order.
        public static List<string> ProfileNames()
        {
            var names = new List<string>();
            try
            {
                if (Directory.Exists(ProfileFolder))
                    foreach (var f in Directory.GetFiles(ProfileFolder, "*.txt"))
                    {
                        string n = Path.GetFileNameWithoutExtension(f);
                        if (n.Length > 0 && n.IndexOfAny(new[] { '\\', '/', ':' }) < 0 && !n.Contains("..")) names.Add(n);
                    }
            }
            catch (Exception ex) { ModLog.Warn("BeatSound.ProfileNames", ex); }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        static string ProfilePath(string name) { return Path.Combine(ProfileFolder, name + ".txt"); }

        // The legacy single file, from before there were profiles.
        static string LegacyFile
        {
            get
            {
                string root = Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "";
                return Path.Combine(Path.Combine(root, "UserData"), "YargAccessBeatTicks.txt");
            }
        }

        static readonly Dictionary<string, string> Retired = new Dictionary<string, string>
        {
            { "beep", "Beep" }, { "logic", "Logic-style click" }, { "reaper", "Reaper-style click" },
            { "analogyamaha", "Mechanical metronome (Yamaha-style)" }, { "xg", "XG-style metronome" }, { "gs", "GS-style metronome" },
        };

        // A saved setting from before the stock set was settled becomes one that exists: a retired sound is written out as a
        // profile of its own name (so a player who had picked it keeps it, and can edit it), the old single custom file
        // becomes the profile Custom, and anything unknown is Woodblock. Returns the setting's value to use.
        public static string Migrate(string id)
        {
            if (string.IsNullOrEmpty(id)) return "woodblock";
            if (id.StartsWith(FilePrefix, StringComparison.Ordinal) || Array.IndexOf(Stock, id) >= 0) return id;
            try
            {
                string name = null;
                if (id == "custom")
                {
                    if (File.Exists(LegacyFile)) { name = "Custom"; Directory.CreateDirectory(ProfileFolder); if (!File.Exists(ProfilePath(name))) File.Copy(LegacyFile, ProfilePath(name)); }
                }
                else if (Retired.TryGetValue(id, out name))
                {
                    Directory.CreateDirectory(ProfileFolder);
                    if (!File.Exists(ProfilePath(name))) File.WriteAllText(ProfilePath(name), Describe(Preset(id)), new UTF8Encoding(false));
                }
                if (name != null) return FilePrefix + name;
            }
            catch (Exception ex) { ModLog.Warn("BeatSound.Migrate", ex); }
            return "woodblock";
        }

        public static string SampleFolder
        {
            get
            {
                string root = Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "";
                return Path.Combine(Path.Combine(root, "UserData"), "YargAccessBeatSamples");
            }
        }

        public static Profile Current
        {
            get
            {
                if (_profile == null) _profile = Load();
                return _profile;
            }
        }

        // Forgets the profile and frees its sounds, so the next use reads the setting and the file again.
        public static void Reset()
        {
            for (int i = 0; i < _handles.Length; i++) { CuePlayer.Free(_handles[i]); _handles[i] = 0; }
            _built = false;
            _profile = null;
        }

        public static int Handle(int letter)
        {
            if (letter < 0 || letter > 3 || !CuePlayer.Ready) return 0;
            if (!_built) Build();
            return _handles[letter];
        }

        // Plays tick A to D (0 to 3). Tick A uses the Bar volume and the others the Beat volume, so the two
        // volume rows in Shared Volumes keep working.
        public static int Play(int letter, float volume)
        {
            int h = Handle(letter);
            if (h == 0) return 0;
            var cue = CueBank.Get(letter == 0 ? "measure" : "beat");
            float v = volume * (float) Math.Pow(10.0, Current.VolumeDb / 20.0);
            return CuePlayer.Play(h, 0f, v * (cue != null ? cue.Volume : 1f) * CueBank.MasterVolume);
        }

        // ---- the sounds ----

        static void Build()
        {
            _built = true;
            var p = Current;
            var before = Synth.Shape;
            try
            {
                for (int i = 0; i < 4; i++)
                {
                    double peak = i == 0 ? 0.8 : Math.Min(0.98, 0.8 * Math.Pow(10.0, p.GainOf(i) / 20.0));
                    float[] data = null;
                    try { data = Render(p, i, peak); }
                    catch (Exception ex) { ModLog.Warn("BeatSound.Render", ex); }
                    if (data == null) data = Render(Preset("woodblock"), i, peak);
                    _handles[i] = CuePlayer.Load(data);
                }
            }
            finally { Synth.Shape = before; }
        }

        // A profile's own samples folder first, then the shared one the earlier single file used.
        static string SamplePath(Profile p, string sample)
        {
            if (!string.IsNullOrEmpty(p.Name))
            {
                string own = Path.Combine(Path.Combine(SampleFolder, p.Name), sample);
                if (File.Exists(own)) return own;
            }
            return Path.Combine(SampleFolder, sample);
        }

        static float[] Render(Profile p, int i, double peak)
        {
            var t = p.Ticks[i];
            if (!string.IsNullOrEmpty(t.Sample))
            {
                var s = ReadWav(SamplePath(p, t.Sample), peak);
                if (s != null) return s;
                ModLog.Warn("BeatSound", "Cannot use the sample " + t.Sample + " for tick " + (char) ('A' + i) + "; using its frequency.");
            }
            if (t.Analog != null) return RenderAnalog(t.Analog, peak, 63 + i);
            double sec = p.LengthMs / 1000.0, hz = t.Hz;
            switch (p.Wave)
            {
                case "woodblock": return CueBank.Woodblock(hz, peak, i == 0 ? 64 : (i == 1 ? 63 : 63 + i), p.LengthMs / 20.0);
                case "noise": return Synth.Noise(hz, sec, 0.0002, sec / 4, peak, 63 + i);
            }
            // The plain waves are made here, not by the engine, whose square and saw are softened so they do not alias:
            // a click has to cut through the mix, and its edge is what does it. Flat holds the level for the whole length.
            bool flat = p.Envelope != "decay";
            if (p.Wave == "square" || p.Wave == "saw" || p.Wave == "sinesquare" || flat) return PlainWave(p.Wave, hz, sec, peak, flat);
            Synth.Shape = Array.IndexOf(Waves, p.Wave) >= 0 ? p.Wave : "sine";
            return Synth.Tone(hz, sec, 0.0003, sec / 4, 0, peak);
        }

        const double MaxBellMs = 3000;

        // The click is noise through a resonant band-pass centred on the pitch, with a very sharp attack (Noise below 1
        // mixes in a damped sine at the pitch, for a tonal knock); the bell is a few partials, each dying away faster than the one below. Click and bell are each set to
        // a peak of 1, the bell is put its own number of decibels under the click, and the sum is set to the peak.
        static float[] RenderAnalog(Analog a, double peak, int seed)
        {
            int rate = CuePlayer.SampleRate;
            double clickSec = a.ClickMs / 1000.0, bellSec = a.BellHz > 0 ? a.BellMs / 1000.0 : 0;
            int n = Math.Max(1, (int) (rate * (Math.Max(clickSec, bellSec) + 0.004)));
            var click = new double[n];
            int cn = Math.Min(n, Math.Max(1, (int) (rate * clickSec)));
            double w0 = 2 * Math.PI * Math.Min(a.NoiseHz > 0 ? a.NoiseHz : a.PitchHz, rate * 0.45) / rate, q = a.NoiseQ > 0 ? a.NoiseQ : 2.0, alpha = Math.Sin(w0) / (2 * q), a0 = 1 + alpha;
            double b0 = alpha / a0, b2 = -alpha / a0, a1 = -2 * Math.Cos(w0) / a0, a2 = (1 - alpha) / a0;
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            uint rng = unchecked((uint) (seed * 2654435761u + 12345u));
            double tauN = Math.Max(clickSec / 5, 0.0002), tauS = Math.Max(clickSec / 3, 0.0003), attack = 0.0002;
            for (int i = 0; i < cn; i++)
            {
                double t = (double) i / rate;
                rng = unchecked(rng * 1664525u + 1013904223u);
                double x = ((rng >> 8) / (double) (1 << 24)) * 2 - 1;
                double y = b0 * x + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                double att = t < attack ? t / attack : 1.0;
                click[i] = att * (a.Noise * 4.0 * y * Math.Exp(-t / tauN) + (1 - a.Noise) * Math.Sin(2 * Math.PI * a.PitchHz * t) * Math.Exp(-t / tauS));
            }
            Normalize(click, 1.0);
            if (bellSec > 0)
            {
                var bell = new double[n];
                double[] freq, amp, mul;
                if (a.Bell2Hz > 0)
                {
                    freq = new[] { a.BellHz, a.Bell2Hz };
                    amp = new[] { 1.0, Math.Pow(10.0, a.Bell2Db / 20.0) };
                    mul = new[] { 1.0, 1.0 };
                }
                else
                {
                    freq = new[] { a.BellHz, a.BellHz * 2.76, a.BellHz * 5.4, a.BellHz * 8.93 };
                    amp = new[] { 1, 0.5, 0.25, 0.12 };
                    mul = new[] { 1, 1.6, 2.2, 2.8 };
                }
                double tau = bellSec / 6.9;
                for (int i = 0; i < n; i++)
                {
                    double t = (double) i / rate, sum = 0;
                    for (int k = 0; k < freq.Length; k++)
                    {
                        if (freq[k] >= rate * 0.45) continue;
                        sum += amp[k] * Math.Sin(2 * Math.PI * freq[k] * t) * Math.Exp(-t * mul[k] / tau);
                    }
                    bell[i] = (t < 0.0003 ? t / 0.0003 : 1.0) * sum;
                }
                Normalize(bell, 1.0);
                double g = Math.Pow(10.0, a.BellDb / 20.0);
                for (int i = 0; i < n; i++) click[i] += bell[i] * g;
            }
            Normalize(click, peak);
            var d = new float[n];
            int fade = Math.Min(n / 2, rate / 500);
            for (int i = 0; i < n; i++) d[i] = (float) click[i];
            for (int i = 0; i < fade; i++) d[n - 1 - i] *= (float) i / fade;
            return d;
        }

        static void Normalize(double[] d, double peak)
        {
            double max = 0;
            foreach (var v in d) max = Math.Max(max, Math.Abs(v));
            if (max <= 0) return;
            double k = peak / max;
            for (int i = 0; i < d.Length; i++) d[i] *= k;
        }

        static float[] PlainWave(string wave, double hz, double sec, double peak, bool flat)
        {
            int rate = CuePlayer.SampleRate, n = Math.Max(1, (int) (rate * sec));
            var d = new float[n];
            double decay = sec / 4, attack = flat ? Math.Min(sec / 4, 0.0005) : 0.0003;
            for (int i = 0; i < n; i++)
            {
                double t = (double) i / rate, x = t * hz;
                x -= Math.Floor(x);
                double env = flat ? 1.0 : Math.Exp(-t / decay);
                if (t < attack) env *= t / attack;
                double sq = x < 0.5 ? 1.0 : -1.0, sine = Math.Sin(2 * Math.PI * x);
                double w;
                switch (wave)
                {
                    case "square": w = sq; break;
                    case "sinesquare": w = 0.5 * sq + 0.5 * sine; break;
                    case "saw": w = 2.0 * x - 1.0; break;
                    case "triangle": w = 1 - 4 * Math.Abs(x - 0.5); break;
                    default: w = sine; break;
                }
                d[i] = (float) (w * env);
            }
            float max = 0;
            foreach (var v in d) max = Math.Max(max, Math.Abs(v));
            if (max > 0) { float k = (float) (peak / max); for (int i = 0; i < n; i++) d[i] *= k; }
            int fade = Math.Min(n / 2, flat ? Math.Max(1, (int) (rate * Math.Min(sec / 4, 0.0005))) : rate / 500);
            for (int i = 0; i < fade; i++) d[n - 1 - i] *= (float) i / fade;
            return d;
        }

        // ---- presets ----

        public static Profile Preset(string id)
        {
            switch (id)
            {
                case "click":
                {
                    // The classic studio and stage click: a very short, barely tonal sine, with the downbeat an octave above the
                    // other beats (Reaper's own frequencies).
                    var p = Make("sine", 4, -6, 1760, 880, 660, 440);
                    p.VolumeDb = -6;
                    return p;
                }
                case "hihat": return Make("noise", 25, -6, 9000, 7000, 8000, 6000, "decay");
                case "beep": return Make("sine", 80, -6, 1000, 700, 850, 600);
                case "square": return Make("square", 15, -6, 800, 400, 600, 300);
                case "analog": return Mechanical(1046.5, 24, 0.9, 1.2, 1500, 1050, 1500, 2000);
                case "analogyamaha": return Mechanical(739.99, 6, 1.0, 1.2, 4200, 3000, 4200, 5200);
                case "xg":
                {
                    // Measured from a recording of a Yamaha XG module's metronome: the bell is very bright, two partials near
                    // 3.1 and 8.0 kHz that ring for about half a second; the click is a short ping near 2.1 kHz with noise on it.
                    var p = Make("woodblock", 20, 0, 6000, 2150, 2150, 2150);
                    p.Ticks[0].Analog = new Analog { ClickMs = 10, PitchHz = 6000, BellHz = 3094, BellMs = 600, BellDb = -3, Bell2Hz = 7974, Bell2Db = 3 };
                    for (int i = 1; i < 4; i++) p.Ticks[i].Analog = new Analog { ClickMs = 85, PitchHz = 2150, Noise = 1, NoiseHz = 2500, NoiseQ = 1.8 };
                    return p;
                }
                case "gs":
                {
                    // Measured from a recording of a Roland GS module's metronome: the bell is mostly a partial near 5.5 kHz with
                    // a weaker one near 2.05 kHz, ringing for about 1.3 seconds; the click is duller, with a woody body near 1.1 kHz.
                    var p = Make("woodblock", 20, 0, 4300, 1150, 1150, 1150);
                    p.Ticks[0].Analog = new Analog { ClickMs = 10, PitchHz = 4300, BellHz = 5476, BellMs = 1200, BellDb = -8, Bell2Hz = 2053, Bell2Db = -15 };
                    for (int i = 1; i < 4; i++) p.Ticks[i].Analog = new Analog { ClickMs = 65, PitchHz = 1150, Noise = 1, NoiseHz = 1400, NoiseQ = 1 };
                    return p;
                }
                case "reaper":
                {
                    // Reaper's stock metronome: a 4 ms flat sine, 1760, 880, 660 and 440 Hz for A to D, 6 dB under A for B to D,
                    // and the metronome volume at -12 dB.
                    var p = Make("sine", 4, -6, 1760, 880, 660, 440);
                    p.VolumeDb = -12;
                    return p;
                }
                case "logic":
                {
                    // A short sine click in C minor: G on the first beat, C on the others, and E flat, a little stronger, on
                    // each group of three in 6/8, 9/8 and 12/8. D is the C an octave up, for a division.
                    var p = Make("sine", 40, -4, 783.99, 523.25, 622.25, 1046.5, "decay");
                    p.Gain[2] = -2;
                    p.Signatures["6/8"] = new Pattern { Letters = "ABBCBB" };
                    p.Signatures["9/8"] = new Pattern { Letters = "ABBCBBCBB" };
                    p.Signatures["12/8"] = new Pattern { Letters = "ABBCBBCBBCBB" };
                    return p;
                }
            }
            // The original sound: a woodblock, the bar tick higher and louder.
            return Make("woodblock", 20, -3.25, 1050, 700, 880, 525);
        }

        // A pendulum metronome: A is a tick with a bell on it, B a tock a little lower, C a tick, D a softer tick with a
        // bell for a division. The pattern alternates tick and tock. The bell is C6 as on a Roland metronome (1046.5 Hz), or
        // F sharp 5 as on a Yamaha (739.99 Hz). A Roland's clicks are duller and ring a little, like an odd woodblock (a longer
        // click at a lower pitch with a little tone mixed in); a Yamaha's are brighter and shorter, all noise. The noise is a wide
        // band rather than a narrow ring, so the clicks do not sound like notes.
        static Profile Mechanical(double bellHz, double clickMs, double noise, double q, double a, double b, double c, double d)
        {
            var p = Make("woodblock", 20, -3, a, b, c, d);
            double[] hz = { a, b, c, d };
            for (int i = 0; i < 4; i++) p.Ticks[i].Analog = new Analog { ClickMs = i == 3 ? clickMs * 2 / 3 : clickMs, PitchHz = hz[i], Noise = noise, NoiseQ = q };
            p.Ticks[0].Analog.BellHz = bellHz;
            p.Ticks[0].Analog.BellMs = 900;
            p.Ticks[0].Analog.BellDb = -8;
            p.Default = new Pattern { Letters = "ABCB" };
            return p;
        }

        static Profile Make(string wave, double ms, double rel, double a, double b, double c, double d, string envelope = "flat")
        {
            var p = new Profile { Wave = wave, LengthMs = ms, RelativeDb = rel, Envelope = envelope };
            double[] hz = { a, b, c, d };
            for (int i = 0; i < 4; i++) p.Ticks[i].Hz = hz[i];
            return p;
        }

        // ---- the file ----

        static Profile Load()
        {
            string id = ModSettings.BeatTickSound != null ? ModSettings.BeatTickSound.Value : "woodblock";
            if (!id.StartsWith(FilePrefix, StringComparison.Ordinal)) return Preset(id);
            string name = id.Substring(FilePrefix.Length);
            try
            {
                string path = ProfilePath(name);
                if (name.IndexOfAny(new[] { '\\', '/', ':' }) >= 0 || name.Contains("..") || !File.Exists(path))
                {
                    ModLog.Warn("BeatSound", "The beat tick sound \"" + name + "\" is not in " + ProfileFolder + "; using Woodblock.");
                    return Preset("woodblock");
                }
                var p = Parse(File.ReadAllLines(path));
                p.Name = name;
                return p;
            }
            catch (Exception ex)
            {
                ModLog.Warn("BeatSound.Load", ex);
                return Preset("woodblock");
            }
        }

        static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);

        static bool Number(string s, out double v)
        {
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) && !double.IsInfinity(v);
        }

        public static Profile Parse(IEnumerable<string> lines)
        {
            var p = Preset("square");
            foreach (var raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var w = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                string key = w[0].ToLowerInvariant();
                double v;
                if (key == "wave" && w.Length > 1)
                {
                    string name = w[1].ToLowerInvariant();
                    if (name == "sawtooth") name = "saw";
                    if (name == "sine/square" || name == "sine-square") name = "sinesquare";
                    if (Array.IndexOf(Waves, name) >= 0) p.Wave = name;
                    else ModLog.Warn("BeatSound", "Unknown wave " + w[1]);
                }
                else if (key == "envelope" && w.Length > 1 && (w[1].ToLowerInvariant() == "flat" || w[1].ToLowerInvariant() == "decay")) p.Envelope = w[1].ToLowerInvariant();
                else if (key == "length" && w.Length > 1 && Number(w[1], out v)) p.LengthMs = Clamp(v, MinLength, MaxLength);
                else if (key == "volume" && w.Length > 1 && Number(w[1], out v)) p.VolumeDb = Clamp(v, MinVolume, MaxVolume);
                else if (key == "relative" && w.Length > 1 && Number(w[1], out v)) p.RelativeDb = Clamp(v, MinRelative, MaxRelative);
                else if (key == "gain" && w.Length > 2 && w[1].Length == 1 && w[1].ToUpperInvariant()[0] >= 'B' && w[1].ToUpperInvariant()[0] <= 'D' && Number(w[2], out v))
                    p.Gain[w[1].ToUpperInvariant()[0] - 'A'] = Clamp(v, MinRelative, MaxRelative);
                else if (key.Length == 1 && key[0] >= 'a' && key[0] <= 'd' && w.Length > 1)
                {
                    var t = p.Ticks[key[0] - 'a'];
                    if (w[1].ToLowerInvariant() == "sample" && w.Length > 2)
                    {
                        string name = line.Substring(line.ToLowerInvariant().IndexOf("sample", StringComparison.Ordinal) + 6).Trim();
                        if (name.Length > 0 && name.IndexOfAny(new[] { '\\', '/', ':' }) < 0 && !name.Contains("..")) { t.Sample = name; t.Analog = null; }
                        else ModLog.Warn("BeatSound", "A sample is a file name in the samples folder, not a path: " + name);
                    }
                    else if (w[1].ToLowerInvariant() == "analog")
                    {
                        var an = new Analog();
                        for (int k = 2; k < w.Length; k++)
                        {
                            int eq = w[k].IndexOf('=');
                            double nv;
                            if (eq < 1 || !Number(w[k].Substring(eq + 1), out nv)) continue;
                            switch (w[k].Substring(0, eq).ToLowerInvariant())
                            {
                                case "click": an.ClickMs = Clamp(nv, 1, 100); break;
                                case "pitch": case "body": an.PitchHz = Clamp(nv, 100, 8000); break;
                                case "noise": an.Noise = Clamp(nv, 0, 1); break;
                                case "bell": an.BellHz = nv <= 0 ? 0 : Clamp(nv, 50, 8000); break;
                                case "q": an.NoiseQ = nv <= 0 ? 0 : Clamp(nv, 0.3, 10); break;
                                case "noisehz": an.NoiseHz = nv <= 0 ? 0 : Clamp(nv, 100, 16000); break;
                                case "bell2": an.Bell2Hz = nv <= 0 ? 0 : Clamp(nv, 50, 12000); break;
                                case "bell2db": an.Bell2Db = Clamp(nv, MinRelative, MaxRelative); break;
                                case "bellms": an.BellMs = Clamp(nv, 50, MaxBellMs); break;
                                case "belldb": an.BellDb = Clamp(nv, MinRelative, MaxRelative); break;
                            }
                        }
                        t.Analog = an; t.Sample = null;
                    }
                    else if (w[1].ToLowerInvariant() == "freq" && w.Length > 2 && Number(w[2], out v)) { t.Hz = Clamp(v, 20, 20000); t.Sample = null; t.Analog = null; }
                    else if (Number(w[1], out v)) { t.Hz = Clamp(v, 20, 20000); t.Sample = null; t.Analog = null; }
                }
                else if (key == "pattern" && w.Length > 2)
                {
                    var pat = ParsePattern(w, 2);
                    if (pat == null) { ModLog.Warn("BeatSound", "Skipped a pattern with no valid letters: " + line); continue; }
                    if (w[1].ToLowerInvariant() == "default") p.Default = pat;
                    else p.Signatures[w[1]] = pat;
                }
            }
            return p;
        }

        // "ABBB", then an optional multiplier: x2, 2x, x1/2, 0.5x. Letters are A to D, or - for no tick.
        static Pattern ParsePattern(string[] w, int at)
        {
            var sb = new StringBuilder();
            foreach (char c in w[at].ToUpperInvariant())
                if ((c >= 'A' && c <= 'D') || c == '-') sb.Append(c);
            if (sb.Length == 0) return null;
            if (sb.Length > 64) sb.Length = 64;
            var pat = new Pattern { Letters = sb.ToString() };
            if (w.Length > at + 1)
            {
                string m = w[at + 1].ToLowerInvariant().Trim('x');
                double v, a, b;
                int slash = m.IndexOf('/');
                if (slash > 0 && Number(m.Substring(0, slash), out a) && Number(m.Substring(slash + 1), out b) && b != 0) v = a / b;
                else if (!Number(m, out v)) v = 1;
                pat.Multiplier = Clamp(v, 0.125, 8);
            }
            return pat;
        }

        static string MultiplierText(double m)
        {
            if (m >= 1) return "x" + m.ToString("0.###", CultureInfo.InvariantCulture);
            return "x1/" + (1.0 / m).ToString("0.###", CultureInfo.InvariantCulture);
        }

        static string DescribeTick(Tick t)
        {
            if (!string.IsNullOrEmpty(t.Sample)) return "sample " + t.Sample;
            var a = t.Analog;
            if (a == null) return t.Hz.ToString("0.###", CultureInfo.InvariantCulture);
            Func<double, string> f = x => x.ToString("0.###", CultureInfo.InvariantCulture);
            return "analog click=" + f(a.ClickMs) + " pitch=" + f(a.PitchHz) + " noise=" + f(a.Noise) + (a.NoiseHz > 0 ? " noisehz=" + f(a.NoiseHz) : "") + (a.NoiseQ > 0 ? " q=" + f(a.NoiseQ) : "") + " bell=" + f(a.BellHz) + " bellms=" + f(a.BellMs) + " belldb=" + f(a.BellDb) + (a.Bell2Hz > 0 ? " bell2=" + f(a.Bell2Hz) + " bell2db=" + f(a.Bell2Db) : "");
        }

        static string Describe(Profile p)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# A YargAccess beat tick sound. Lines starting with # are ignored.");
            sb.AppendLine("# wave: sine, triangle, square, sinesquare (half sine, half square), saw, noise or woodblock. length: milliseconds, " + MinLength + " to " + MaxLength + ".");
            sb.AppendLine("# envelope: flat holds the level for the whole length, decay dies away (noise and woodblock always decay).");
            sb.AppendLine("# gain B, gain C or gain D (optional): that tick's own decibels under A, instead of relative.");
            sb.AppendLine("# volume: decibels, " + MinVolume + " to " + MaxVolume + ". relative: how many decibels B, C and D are under A, " + MinRelative + " to " + MaxRelative + ".");
            sb.AppendLine("# A to D: a frequency in hertz (20 to 20000), or: sample name.wav (a WAV file in UserData\\YargAccessBeatSamples\\<this file's name>, or in YargAccessBeatSamples), or: analog click=ms pitch=hertz noise=0to1 noisehz=hertz (optional: centre the noise away from the pitch) q=0.3to10 (optional: a low number is a wide hiss, a high one a narrow ring)");
            sb.AppendLine("#   bell=hertz (0 for no bell) bellms=ring time belldb=decibels under the click, and optionally bell2=hertz bell2db=decibels (a second bell pitch and its level under the first). Analog is a pendulum metronome's tick, with the times each its own.");
            sb.AppendLine("# pattern: a time signature or default, then a letter for each tick (A to D, - for none), then an optional multiplier");
            sb.AppendLine("# (x1, x2, x4, x1/2, x1/4). Bars with no pattern of their own use default, cut off or filled with its last letter.");
            sb.AppendLine("wave " + p.Wave);
            sb.AppendLine("envelope " + p.Envelope);
            sb.AppendLine("length " + p.LengthMs.ToString("0.###", CultureInfo.InvariantCulture));
            sb.AppendLine("volume " + p.VolumeDb.ToString("0.###", CultureInfo.InvariantCulture));
            sb.AppendLine("relative " + p.RelativeDb.ToString("0.###", CultureInfo.InvariantCulture));
            for (int i = 1; i < 4; i++)
                if (p.Gain[i].HasValue) sb.AppendLine("gain " + (char) ('A' + i) + " " + p.Gain[i].Value.ToString("0.###", CultureInfo.InvariantCulture));
            for (int i = 0; i < 4; i++)
                sb.AppendLine(((char) ('A' + i)).ToString() + " " + DescribeTick(p.Ticks[i]));
            sb.AppendLine("pattern default " + p.Default.Letters + " " + MultiplierText(p.Default.Multiplier));
            foreach (var kv in p.Signatures) sb.AppendLine("pattern " + kv.Key + " " + kv.Value.Letters + " " + MultiplierText(kv.Value.Multiplier));
            return sb.ToString();
        }

        // ---- patterns ----

        // The letter for position idx (0 is the first tick of the bar) of a bar of num/den, as 0 to 3,
        // or -1 for no tick. A pattern of the signature's own repeats when short and is cut off when long; the default
        // pattern is filled out with its last letter when the bar is longer.
        public static int Letter(Profile p, int num, int den, int idx)
        {
            Pattern own;
            char c;
            if (p.Signatures.TryGetValue(num + "/" + den, out own)) c = own.Letters[idx % own.Letters.Length];
            else c = idx < p.Default.Letters.Length ? p.Default.Letters[idx] : p.Default.Letters[p.Default.Letters.Length - 1];
            return c == '-' ? -1 : c - 'A';
        }

        public static double MultiplierFor(Profile p, int num, int den)
        {
            Pattern own;
            return p.Signatures.TryGetValue(num + "/" + den, out own) ? own.Multiplier : p.Default.Multiplier;
        }

        // ---- WAV samples ----

        // Reads a WAV (8, 16, 24 or 32 bit PCM, or 32 bit float; any channels, mixed to mono; any rate), at most two
        // seconds, at the mod's sample rate and set to the given peak. Null when it cannot be used.
        static float[] ReadWav(string path, double peak)
        {
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length > 16 * 1024 * 1024) return null;
                byte[] b = File.ReadAllBytes(path);
                if (b.Length < 44 || Encoding.ASCII.GetString(b, 0, 4) != "RIFF" || Encoding.ASCII.GetString(b, 8, 4) != "WAVE") return null;
                int pos = 12, tag = 0, ch = 0, rate = 0, bits = 0, dataAt = -1, dataLen = 0;
                while (pos + 8 <= b.Length)
                {
                    string id = Encoding.ASCII.GetString(b, pos, 4);
                    int len = BitConverter.ToInt32(b, pos + 4);
                    int body = pos + 8;
                    if (len < 0) break;
                    if (id == "fmt " && body + 16 <= b.Length)
                    {
                        tag = BitConverter.ToUInt16(b, body);
                        ch = BitConverter.ToUInt16(b, body + 2);
                        rate = BitConverter.ToInt32(b, body + 4);
                        bits = BitConverter.ToUInt16(b, body + 14);
                        if (tag == 0xFFFE && len >= 26 && body + 26 <= b.Length) tag = BitConverter.ToUInt16(b, body + 24);
                    }
                    else if (id == "data")
                    {
                        dataAt = body;
                        dataLen = Math.Min(len, b.Length - body);
                        break;
                    }
                    pos = body + len + (len & 1);
                }
                if (dataAt < 0 || ch < 1 || rate < 1000 || (tag != 1 && tag != 3)) return null;
                int bytes = bits / 8;
                if (bytes < 1 || bytes > 4 || (tag == 3 && bytes != 4)) return null;
                int frames = dataLen / (bytes * ch);
                var mono = new float[frames];
                for (int f = 0; f < frames; f++)
                {
                    double sum = 0;
                    for (int c = 0; c < ch; c++)
                    {
                        int at = dataAt + (f * ch + c) * bytes;
                        double v;
                        if (tag == 3) v = BitConverter.ToSingle(b, at);
                        else if (bytes == 1) v = (b[at] - 128) / 128.0;
                        else if (bytes == 2) v = BitConverter.ToInt16(b, at) / 32768.0;
                        else if (bytes == 3) v = ((b[at] << 8 | b[at + 1] << 16 | b[at + 2] << 24) >> 8) / 8388608.0;
                        else v = BitConverter.ToInt32(b, at) / 2147483648.0;
                        sum += v;
                    }
                    mono[f] = (float) (sum / ch);
                }
                int outLen = (int) Math.Min((long) frames * CuePlayer.SampleRate / rate, (long) CuePlayer.SampleRate * MaxSampleSeconds);
                if (outLen < 8) return null;
                var d = new float[outLen];
                for (int i = 0; i < outLen; i++)
                {
                    double src = (double) i * rate / CuePlayer.SampleRate;
                    int i0 = (int) src;
                    double fr = src - i0;
                    float s0 = mono[Math.Min(i0, frames - 1)], s1 = mono[Math.Min(i0 + 1, frames - 1)];
                    d[i] = (float) (s0 + (s1 - s0) * fr);
                }
                float max = 0;
                foreach (var v in d) max = Math.Max(max, Math.Abs(v));
                if (max <= 0) return null;
                float k = (float) (peak / max);
                int fade = Math.Min(outLen / 2, CuePlayer.SampleRate / 200);
                for (int i = 0; i < outLen; i++) d[i] *= k;
                for (int i = 0; i < fade; i++) d[outLen - 1 - i] *= (float) i / fade;
                return d;
            }
            catch (Exception ex)
            {
                ModLog.Warn("BeatSound.ReadWav", ex);
                return null;
            }
        }
    }
}
