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
    // The built-in sounds are presets; Custom reads UserData\YargAccessBeatTicks.txt, which the launcher can edit.
    public static class BeatSound
    {
        public class Tick { public double Hz = 800; public string Sample; }

        public class Pattern
        {
            public string Letters = "ABBB";
            public double Multiplier = 1.0;
        }

        public class Profile
        {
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

        public static string FilePath
        {
            get
            {
                string root = Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "";
                return Path.Combine(Path.Combine(root, "UserData"), "YargAccessBeatTicks.txt");
            }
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

        static float[] Render(Profile p, int i, double peak)
        {
            var t = p.Ticks[i];
            if (!string.IsNullOrEmpty(t.Sample))
            {
                var s = ReadWav(Path.Combine(SampleFolder, t.Sample), peak);
                if (s != null) return s;
                ModLog.Warn("BeatSound", "Cannot use the sample " + t.Sample + " for tick " + (char) ('A' + i) + "; using its frequency.");
            }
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
                case "click": return Make("sine", 12, -6, 1600, 1000, 1300, 800, "decay");
                case "hihat": return Make("noise", 25, -6, 9000, 7000, 8000, 6000, "decay");
                case "beep": return Make("sine", 80, -6, 1000, 700, 850, 600);
                case "square": return Make("square", 15, -6, 800, 400, 600, 300);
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
            if (id != "custom") return Preset(id);
            try
            {
                if (!File.Exists(FilePath))
                {
                    var template = Preset("square");
                    File.WriteAllText(FilePath, Describe(template), new UTF8Encoding(false));
                    return template;
                }
                return Parse(File.ReadAllLines(FilePath));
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
                        if (name.Length > 0 && name.IndexOfAny(new[] { '\\', '/', ':' }) < 0 && !name.Contains("..")) t.Sample = name;
                        else ModLog.Warn("BeatSound", "A sample is a file name in the samples folder, not a path: " + name);
                    }
                    else if (w[1].ToLowerInvariant() == "freq" && w.Length > 2 && Number(w[2], out v)) { t.Hz = Clamp(v, 20, 20000); t.Sample = null; }
                    else if (Number(w[1], out v)) { t.Hz = Clamp(v, 20, 20000); t.Sample = null; }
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

        static string Describe(Profile p)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# YargAccess beat ticks. Used when Beat Tick Sound is Custom. Lines starting with # are ignored.");
            sb.AppendLine("# wave: sine, triangle, square, sinesquare (half sine, half square), saw, noise or woodblock. length: milliseconds, " + MinLength + " to " + MaxLength + ".");
            sb.AppendLine("# envelope: flat holds the level for the whole length, decay dies away (noise and woodblock always decay).");
            sb.AppendLine("# gain B, gain C or gain D (optional): that tick's own decibels under A, instead of relative.");
            sb.AppendLine("# volume: decibels, " + MinVolume + " to " + MaxVolume + ". relative: how many decibels B, C and D are under A, " + MinRelative + " to " + MaxRelative + ".");
            sb.AppendLine("# A to D: a frequency in hertz (20 to 20000), or: sample name.wav (a WAV file in UserData\\YargAccessBeatSamples).");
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
                sb.AppendLine(((char) ('A' + i)).ToString() + " " + (string.IsNullOrEmpty(p.Ticks[i].Sample)
                    ? p.Ticks[i].Hz.ToString("0.###", CultureInfo.InvariantCulture) : "sample " + p.Ticks[i].Sample));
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
