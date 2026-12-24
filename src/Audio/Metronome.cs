using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace YargAccess.Audio
{
    // A beat tick sound ("a metronome"): four sounds, A to D, and for each time signature a pattern of letters that says which of them
    // plays on each count of a bar, as in a DAW's metronome settings. ABBB is a bar of four with the high tick first; ABCBCBC is a bar
    // of seven in 2+2+3 style; a dash is a count with no tick. A pattern that is shorter than the bar starts again from its first
    // letter, and one that is longer is cut off at the end of the bar. A time signature with no pattern of its own uses the default
    // pattern, and with no default either it is an A and then B on every other count, which is how Beat Ticks always sounded.
    //
    // A metronome is a small text file, UserData\YargAccessBeatTicks\<name>.txt, in the style of the mod's other text files:
    //
    //   wave=sine
    //   ms=20
    //   volume=0
    //   relative=-6
    //   A=frequency hz=1050
    //   B=frequency hz=700
    //   C=sample file=click.wav
    //   default=AB
    //   7/8=ABCBCBC
    //
    // As in a DAW's metronome settings, each of the four sounds is a frequency or a sample, and every frequency has the one wave
    // (woodblock, sine, square, triangle, triangle plus square or resonant) and the one length. The resonant wave is one impulse
    // through a very narrow filter, so it rings as a sine and dies away: tone=0 to 1 sets how long it rings, and a higher note
    // dies away sooner. With voices=poly, the beat note B sounds on every count, under A and C (voices=poly3 puts C on the bar's
    // first count too); with voices=mono (the default) a count plays only its own sound. File names for samples are looked for in UserData\YargAccessBeatTicks\Samples. A Beat Tick Sound setting holds the metronome's
    // name only, so any number of presets can use the same one.
    public sealed class Metronome
    {
        public const string Builtin = "woodblock";
        public static readonly string[] Waves = { "woodblock", "sine", "square", "triangle", "trisquare", "resonant" };
        public const string Logic = "logic";
        public const int Slots = 4;
        public const int MaxPattern = 32;

        public sealed class Sound
        {
            public bool Sample;
            public double Hz = 700;
            public string File = "";
            public Sound Copy() { return (Sound) MemberwiseClone(); }
        }

        public string Name = Builtin;
        // The wave of every frequency sound and their length in milliseconds (a woodblock has a length of its own).
        public string Wave = "woodblock";
        public double Ms = 20;
        // The volume of the whole metronome in dB, and the gain in dB that B, C and D have relative to A, as in a DAW's metronome
        // settings: with 0 and -6, B, C and D are always 6 dB below A.
        public double Volume = 0, Relative = 0;
        // How long the resonant wave rings, 0 (a click) to 1 (a clear note).
        public double Tone = 0.7;
        // Whether the beat note sounds under the others, and whether the bar's first count then has C as well: three notes.
        public bool Poly, Three;
        public readonly Sound[] Sounds = new Sound[Slots];
        public string Default = "";
        public readonly Dictionary<string, string> Patterns = new Dictionary<string, string>(StringComparer.Ordinal);

        public Metronome()
        {
            for (int i = 0; i < Slots; i++) Sounds[i] = new Sound();
        }

        // The stock woodblock: A is the bar's block and B the beat's, as Beat Ticks always sounded, and C and D are two more blocks,
        // lower and higher, for patterns that use them.
        public static Metronome Woodblock()
        {
            var m = new Metronome();
            m.Name = Builtin;
            Set(m.Sounds[0], 1050);
            Set(m.Sounds[1], 700);
            Set(m.Sounds[2], 850);
            Set(m.Sounds[3], 500);
            m.Relative = -3.3;
            return m;
        }

        // A click in the style of Logic's: the resonant wave, G5 for the bar, C5 for every beat and D#5 for the other strong
        // beats, sounding together where they meet. Logic numbers middle C as C3, so these are 1568, 1047 and 1245 Hz.
        public static Metronome LogicClick()
        {
            var m = new Metronome();
            m.Name = Logic;
            m.Wave = "resonant";
            m.Poly = true;
            Set(m.Sounds[0], 1567.98);
            Set(m.Sounds[1], 1046.5);
            Set(m.Sounds[2], 1244.51);
            Set(m.Sounds[3], 1046.5);
            m.Relative = -3.3;
            foreach (var p in new[] { "2/2=AB", "2/4=AB", "3/4=ABB", "4/4=ABCB", "5/4=ABBCB", "6/4=ABBCBB", "3/8=ABB",
                                      "5/8=ABBCB", "6/8=ABBCBB", "7/8=ABCBCBB", "9/8=ABBCBBCBB", "12/8=ABBCBBCBBCBB" })
                m.Patterns[p.Substring(0, p.IndexOf('='))] = p.Substring(p.IndexOf('=') + 1);
            return m;
        }

        static void Set(Sound s, double hz)
        {
            s.Sample = false; s.Hz = hz;
        }

        // The level of a sound as a peak: 0 dB is 0.8, and no sound goes above 0.98.
        double Peak(int slot)
        {
            return Math.Min(0.98, 0.8 * Math.Pow(10.0, (Volume + (slot > 0 ? Relative : 0)) / 20.0));
        }

        // ---- patterns ----

        public static bool IsPattern(string p)
        {
            if (string.IsNullOrEmpty(p) || p.Length > MaxPattern) return false;
            foreach (char c in p)
                if ((c < 'A' || c > 'D') && c != '-') return false;
            return true;
        }

        public static string Key(int num, int den) { return num.ToString(CultureInfo.InvariantCulture) + "/" + den.ToString(CultureInfo.InvariantCulture); }

        // The pattern for a time signature: its own, else the default, else null (which means A then B on every other count).
        public string PatternFor(int num, int den)
        {
            string p;
            if (Patterns.TryGetValue(Key(num, den), out p)) return p;
            return Default.Length > 0 ? Default : null;
        }

        // Which sound plays on a count of a bar (the first count is 0): 0 to 3 for A to D, or -1 for none.
        public int SlotAt(int num, int den, int count)
        {
            string p = PatternFor(num, den);
            if (p == null) return count == 0 ? 0 : 1;
            char c = p[Math.Max(0, count) % p.Length];
            return c == '-' ? -1 : c - 'A';
        }

        // ---- the file ----

        public static Metronome Parse(string name, string text)
        {
            var m = Woodblock();
            m.Name = name;
            if (text == null) return m;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim().ToUpperInvariant(), val = line.Substring(eq + 1).Trim();
                if (key.Length == 1 && key[0] >= 'A' && key[0] <= 'D') ParseSound(m.Sounds[key[0] - 'A'], val);
                else if (key == "WAVE") { if (Array.IndexOf(Waves, val.ToLowerInvariant()) >= 0) m.Wave = val.ToLowerInvariant(); }
                else if (key == "TONE")
                {
                    double t;
                    if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out t)) m.Tone = Math.Max(0, Math.Min(1, t));
                }
                else if (key == "VOICES")
                {
                    m.Three = val.ToLowerInvariant() == "poly3";
                    m.Poly = m.Three || val.ToLowerInvariant() == "poly";
                }
                else if (key == "MS")
                {
                    double ms;
                    if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out ms)) m.Ms = Math.Max(2, Math.Min(250, ms));
                }
                else if (key == "VOLUME" || key == "RELATIVE")
                {
                    double db;
                    if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out db))
                    {
                        if (key == "VOLUME") m.Volume = Math.Max(-60, Math.Min(3, db));
                        else m.Relative = Math.Max(-60, Math.Min(12, db));
                    }
                }
                else if (key == "DEFAULT") { val = val.ToUpperInvariant(); m.Default = IsPattern(val) ? val : ""; }
                else
                {
                    int num, den;
                    if (!ParseSignature(key, out num, out den)) continue;
                    val = val.ToUpperInvariant();
                    if (IsPattern(val)) m.Patterns[Key(num, den)] = val;
                }
            }
            return m;
        }

        static bool ParseSignature(string key, out int num, out int den)
        {
            num = den = 0;
            int slash = key.IndexOf('/');
            if (slash <= 0) return false;
            if (!int.TryParse(key.Substring(0, slash), NumberStyles.None, CultureInfo.InvariantCulture, out num)) return false;
            if (!int.TryParse(key.Substring(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out den)) return false;
            return num >= 1 && num <= 99 && den >= 1 && den <= 64;
        }

        // A sound's line: frequency or sample, then hz= (a frequency). The file name is last and runs to the end of the line.
        static void ParseSound(Sound s, string val)
        {
            string file = "";
            int f = val.IndexOf("file=", StringComparison.OrdinalIgnoreCase);
            if (f >= 0) { file = val.Substring(f + 5).Trim(); val = val.Substring(0, f); }
            var parts = val.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return;
            string kind = parts[0].ToLowerInvariant();
            if (kind != "frequency" && kind != "sample") return;
            s.Sample = kind == "sample";
            s.File = file;
            for (int i = 1; i < parts.Length; i++)
            {
                int eq = parts[i].IndexOf('=');
                if (eq <= 0) continue;
                string k = parts[i].Substring(0, eq).ToLowerInvariant();
                double v;
                if (!double.TryParse(parts[i].Substring(eq + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) continue;
                if (k == "hz") s.Hz = Math.Max(40, Math.Min(12000, v));
            }
        }

        public string ToText()
        {
            var sb = new StringBuilder();
            sb.Append("# A beat tick sound: four sounds, A to D, and which plays on each count of a bar.\n");
            sb.Append("wave=").Append(Wave).Append('\n');
            sb.Append("ms=").Append(Ms.ToString("0.##", CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("volume=").Append(Volume.ToString("0.##", CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("relative=").Append(Relative.ToString("0.##", CultureInfo.InvariantCulture)).Append('\n');
            if (Wave == "resonant") sb.Append("tone=").Append(Tone.ToString("0.##", CultureInfo.InvariantCulture)).Append('\n');
            if (Poly) sb.Append(Three ? "voices=poly3\n" : "voices=poly\n");
            for (int i = 0; i < Slots; i++)
            {
                var s = Sounds[i];
                sb.Append((char) ('A' + i)).Append('=').Append(s.Sample ? "sample" : "frequency");
                if (!s.Sample) sb.Append(" hz=").Append(s.Hz.ToString("0.##", CultureInfo.InvariantCulture));
                if (s.Sample) sb.Append(" file=").Append(s.File);
                sb.Append('\n');
            }
            if (Default.Length > 0) sb.Append("default=").Append(Default).Append('\n');
            var keys = new List<string>(Patterns.Keys);
            keys.Sort((a, b) =>
            {
                int na, da, nb, db2;
                ParseSignature(a, out na, out da);
                ParseSignature(b, out nb, out db2);
                return na != nb ? na.CompareTo(nb) : da.CompareTo(db2);
            });
            foreach (var k in keys) sb.Append(k).Append('=').Append(Patterns[k]).Append('\n');
            return sb.ToString();
        }

        // ---- sounds ----

        // One sound of the metronome as samples. A sample that cannot be read is the stock woodblock's sound in that place instead,
        // so a metronome is never silent.
        public float[] Render(int slot)
        {
            float[] d = One(slot);
            if (!Poly || slot == 1 || Same(Sounds[slot], Sounds[1])) return d;
            // The beat note (B) is under every other sound, and with three notes the group note (C) is under the bar's (A) too.
            if (slot == 0 && Three) d = Mix(d, One(2));
            d = Mix(d, One(1));
            float max = 0;
            foreach (var v in d) max = Math.Max(max, Math.Abs(v));
            if (max > 0.98f) for (int i = 0; i < d.Length; i++) d[i] *= 0.98f / max;
            return d;
        }

        static bool Same(Sound a, Sound b) { return a.Sample == b.Sample && a.Hz == b.Hz && a.File == b.File; }

        static float[] Mix(float[] a, float[] b)
        {
            var d = new float[Math.Max(a.Length, b.Length)];
            for (int i = 0; i < a.Length; i++) d[i] = a[i];
            for (int i = 0; i < b.Length; i++) d[i] += b[i];
            return d;
        }

        float[] One(int slot)
        {
            var s = Sounds[slot];
            double peak = Peak(slot);
            float[] d = null;
            if (s.Sample) d = ReadWav(MetronomeStore.SamplePath(s.File), peak);
            else if (Wave == "woodblock") d = CueBank.Woodblock(s.Hz, peak, 63 + slot);
            else if (Wave == "resonant") d = Resonant(s.Hz, Tone, peak);
            else d = Beep(Wave, s.Hz, Ms / 1000.0, peak);
            if (d != null) return d;
            var w = Woodblock().Sounds[slot];
            return CueBank.Woodblock(w.Hz, peak, 63 + slot);
        }

        // A plain wave at a flat level for its length, with a short fade in and out against clicks, as a DAW's metronome beep is. The
        // levels of the waves are roughly matched to the ear: a square wave is much louder than a sine at the same peak.
        static float[] Beep(string shape, double hz, double seconds, double peak)
        {
            int rate = CuePlayer.SampleRate;
            int n = Math.Max(8, (int) Math.Round(seconds * rate));
            var d = new float[n];
            double gain = shape == "square" ? 0.7 : shape == "trisquare" ? 0.8 : 1.0;
            int attack = Math.Max(1, Math.Min(n / 4, rate / 1000)), release = Math.Max(1, Math.Min(n / 2, rate / 250));
            for (int i = 0; i < n; i++)
            {
                double ph = 2 * Math.PI * hz * i / rate, sine = Math.Sin(ph), v;
                double tri = 2.0 / Math.PI * Math.Asin(sine), sq = sine >= 0 ? 1.0 : -1.0;
                switch (shape)
                {
                    case "square": v = sq; break;
                    case "triangle": v = tri; break;
                    case "trisquare": v = 0.5 * tri + 0.5 * sq; break;
                    default: v = sine; break;
                }
                double env = 1.0;
                if (i < attack) env = (double) i / attack;
                else if (i >= n - release) env = (double) (n - 1 - i) / release;
                d[i] = (float) (v * gain * peak * env);
            }
            return d;
        }

        // One impulse through a resonant filter: a sine that starts at once and dies away. The time it takes to die (to 1/e) runs
        // from 0.2 ms at tone 0 to 60 ms at tone 1 for C5, and a note an octave up takes half as long, as from a filter whose
        // sharpness stays the same. It is rendered until it is 60 dB down, half a second at most.
        static float[] Resonant(double hz, double tone, double peak)
        {
            int rate = CuePlayer.SampleRate;
            double tau = 0.0002 * Math.Pow(300.0, tone) * 1046.5 / hz;
            int n = Math.Max(8, (int) Math.Min(rate / 2, Math.Ceiling(tau * 6.9 * rate)));
            var d = new float[n];
            double max = 0;
            for (int i = 0; i < n; i++)
            {
                double v = Math.Sin(2 * Math.PI * hz * i / rate) * Math.Exp(-i / (tau * rate));
                d[i] = (float) v;
                max = Math.Max(max, Math.Abs(v));
            }
            int fade = Math.Min(n / 4, rate / 500);
            for (int i = 0; i < n; i++) d[i] *= (float) (peak / Math.Max(1e-9, max));
            for (int i = 0; i < fade; i++) d[n - 1 - i] *= (float) i / fade;
            return d;
        }

        const int MaxSampleSeconds = 2;

        // Reads a WAV (8, 16, 24 or 32 bit PCM, or 32 bit float; any channels, mixed to mono; any rate), at most two seconds, at the
        // mod's sample rate and set to the given peak. Null when it cannot be used.
        static float[] ReadWav(string path, double peak)
        {
            try
            {
                if (path == null || !File.Exists(path) || new FileInfo(path).Length > 16 * 1024 * 1024) return null;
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
                if (frames < 1) return null;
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
                ModLog.Warn("Metronome.ReadWav", ex);
                return null;
            }
        }
    }

    // The metronome files on disk.
    public static class MetronomeStore
    {
        public static string Folder
        {
            get
            {
                string root = Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "";
                return Path.Combine(Path.Combine(root, "UserData"), "YargAccessBeatTicks");
            }
        }

        public static string SamplesFolder { get { return Path.Combine(Folder, "Samples"); } }

        // The path of a sample by its file name, or null for a name that is not a plain file name.
        public static string SamplePath(string file)
        {
            if (string.IsNullOrEmpty(file) || file != Path.GetFileName(file) || file.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            return Path.Combine(SamplesFolder, file);
        }

        // A name that is safe as a file name and as a setting value.
        public static bool ValidName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 60 || name != name.Trim()) return false;
            foreach (char c in name)
                if (!(char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '.' || c == '(' || c == ')')) return false;
            return !name.Contains("..") && !string.Equals(name, Metronome.Builtin, StringComparison.OrdinalIgnoreCase);
        }

        // The names of the metronomes on disk, in order; the stock woodblock is not a file and is not in this list.
        public static List<string> Names()
        {
            var names = new List<string>();
            try
            {
                if (Directory.Exists(Folder))
                    foreach (var f in Directory.GetFiles(Folder, "*.txt"))
                    {
                        string n = Path.GetFileNameWithoutExtension(f);
                        if (ValidName(n)) names.Add(n);
                    }
            }
            catch (Exception ex) { ModLog.Warn("MetronomeStore.Names", ex); }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        // A metronome by name: the stock woodblock, or the file's, or null when there is no such file.
        public static Metronome Load(string name)
        {
            if (string.IsNullOrEmpty(name) || string.Equals(name, Metronome.Builtin, StringComparison.OrdinalIgnoreCase)) return Metronome.Woodblock();
            try
            {
                if (!ValidName(name)) return null;
                string path = Path.Combine(Folder, name + ".txt");
                // "logic" is built in, unless there is a file of that name.
                if (!File.Exists(path)) return string.Equals(name, Metronome.Logic, StringComparison.OrdinalIgnoreCase) ? Metronome.LogicClick() : null;
                return Metronome.Parse(name, File.ReadAllText(path));
            }
            catch (Exception ex) { ModLog.Warn("MetronomeStore.Load " + name, ex); return null; }
        }

        // The choices of the Beat Tick Sound setting: the stock woodblock, then each file.
        public static List<KeyValuePair<string, string>> Options()
        {
            var list = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(Metronome.Builtin, Loc.T("Woodblock")) };
            list.Add(new KeyValuePair<string, string>(Metronome.Logic, Loc.T("Logic style click")));
            foreach (var n in Names())
                if (!string.Equals(n, Metronome.Logic, StringComparison.OrdinalIgnoreCase)) list.Add(new KeyValuePair<string, string>(n, n));
            return list;
        }
    }
}
