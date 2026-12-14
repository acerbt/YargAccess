using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using YargAccess.Audio;

namespace YargAccess
{
    // The key changes a player has set for a chart, kept in a text file beside the game's other user data and
    // tied to the chart by its hash. A chart's list replaces key detection for that chart. Only used when Note
    // Sound Key is Follow the song's key.
    //
    // File lines (positions are chart ticks, shown to the player as a bar and beat):
    //   chart <hash>
    //   key <tick> <tonic 0-11, C is 0> <major|minor> [sharp|flat]
    //   custom <tick> <tone1> <tone2> <tone3> <tone4> <tone5> <hold end> <hold dropped> <star power root> <major|minor>
    public static class KeyOverrides
    {
        public class Change
        {
            public uint Tick;
            public bool Custom;
            public int Tonic = 9;
            public bool Minor = true;
            // How the root is spelled when it is read out: 0 the usual spelling for a key (B flat, F sharp), 1 sharp, 2 flat.
            // The pitch is the same either way.
            public int Spell;
            // Custom scale: five tones, hold end and dropped pitches, star power root, all MIDI notes.
            public int[] Tones = { 69, 72, 74, 76, 79 };
            public int HoldEnd = 81, Dropped = 57, SpRoot = 81;
            public bool SpMinor = true;

            public Change Copy()
            {
                var c = (Change) MemberwiseClone();
                c.Tones = (int[]) Tones.Clone();
                return c;
            }

            public CueBank.Scale ToScale()
            {
                if (!Custom) return CueBank.Scale.Named(Tonic, Minor);
                return new CueBank.Scale { Tones = (int[]) Tones.Clone(), SpRoot = SpRoot, SpMinor = SpMinor, HoldEnd = HoldEnd, Dropped = Dropped };
            }
        }

        static Dictionary<string, List<Change>> _all;

        static string FilePath
        {
            get
            {
                string root = Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "";
                return Path.Combine(Path.Combine(root, "UserData"), "YargAccessKeys.txt");
            }
        }

        static Dictionary<string, List<Change>> All()
        {
            if (_all != null) return _all;
            _all = new Dictionary<string, List<Change>>();
            try
            {
                if (!File.Exists(FilePath)) return _all;
                List<Change> cur = null;
                foreach (var raw in File.ReadAllLines(FilePath))
                {
                    var p = raw.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length < 2) continue;
                    if (p[0] == "chart") { cur = new List<Change>(); _all[p[1]] = cur; continue; }
                    if (cur == null) continue;
                    var c = new Change { Tick = uint.Parse(p[1], CultureInfo.InvariantCulture) };
                    if (p[0] == "key" && p.Length >= 4)
                    {
                        c.Tonic = ((int.Parse(p[2], CultureInfo.InvariantCulture) % 12) + 12) % 12;
                        c.Minor = p[3] == "minor";
                        c.Spell = p.Length >= 5 ? (p[4] == "sharp" ? 1 : p[4] == "flat" ? 2 : 0) : 0;
                    }
                    else if (p[0] == "custom" && p.Length >= 11)
                    {
                        c.Custom = true;
                        for (int i = 0; i < 5; i++) c.Tones[i] = Clamp(int.Parse(p[2 + i], CultureInfo.InvariantCulture));
                        c.HoldEnd = Clamp(int.Parse(p[7], CultureInfo.InvariantCulture));
                        c.Dropped = Clamp(int.Parse(p[8], CultureInfo.InvariantCulture));
                        c.SpRoot = Clamp(int.Parse(p[9], CultureInfo.InvariantCulture));
                        c.SpMinor = p[10] == "minor";
                    }
                    else continue;
                    cur.Add(c);
                }
            }
            catch (Exception ex) { ModLog.Warn("KeyOverrides.Load", ex); }
            return _all;
        }

        public static int Clamp(int midi) { return Math.Max(24, Math.Min(108, midi)); }

        // The chart's saved key changes in order, or null when it has none (detection is used).
        public static List<Change> For(string hash)
        {
            List<Change> l;
            if (hash != null && All().TryGetValue(hash, out l) && l.Count > 0) return l;
            return null;
        }

        // Saves a chart's list; an empty list removes it so detection is used again. Returns false on failure.
        public static bool Set(string hash, List<Change> list)
        {
            try
            {
                var all = All();
                if (list == null || list.Count == 0) all.Remove(hash);
                else
                {
                    var copy = new List<Change>();
                    foreach (var c in list) copy.Add(c.Copy());
                    copy.Sort((a, b) => a.Tick.CompareTo(b.Tick));
                    all[hash] = copy;
                }
                var sb = new StringBuilder();
                foreach (var kv in all)
                {
                    sb.Append("chart ").Append(kv.Key).Append('\n');
                    foreach (var c in kv.Value)
                    {
                        if (!c.Custom) sb.Append("key ").Append(c.Tick).Append(' ').Append(c.Tonic).Append(c.Minor ? " minor" : " major").Append(c.Spell == 1 ? " sharp" : c.Spell == 2 ? " flat" : "").Append('\n');
                        else
                        {
                            sb.Append("custom ").Append(c.Tick);
                            foreach (var t in c.Tones) sb.Append(' ').Append(t);
                            sb.Append(' ').Append(c.HoldEnd).Append(' ').Append(c.Dropped).Append(' ').Append(c.SpRoot).Append(c.SpMinor ? " minor" : " major").Append('\n');
                        }
                    }
                }
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, sb.ToString());
                return true;
            }
            catch (Exception ex) { ModLog.Warn("KeyOverrides.Save", ex); return false; }
        }

        // Moves a list to a new starting key. If the picked key has the same tonality as the first change, every
        // change moves by the distance between the two tonics and keeps its own tonality. If the tonality is
        // the opposite, every change moves the same way and takes the picked tonality. Custom scales only shift.
        public static void Transpose(List<Change> list, int tonic, bool minor)
        {
            if (list.Count == 0) return;
            var first = list[0];
            int baseTonic = first.Custom ? ((first.SpRoot % 12) + 12) % 12 : first.Tonic;
            bool baseMinor = first.Custom ? first.SpMinor : first.Minor;
            int d = tonic - baseTonic;
            bool retone = minor != baseMinor;
            foreach (var c in list)
            {
                if (c.Custom)
                {
                    for (int i = 0; i < 5; i++) c.Tones[i] = Clamp(c.Tones[i] + d);
                    c.HoldEnd = Clamp(c.HoldEnd + d);
                    c.Dropped = Clamp(c.Dropped + d);
                    c.SpRoot = Clamp(c.SpRoot + d);
                }
                else
                {
                    c.Tonic = (((c.Tonic + d) % 12) + 12) % 12;
                    c.Spell = 0;
                    if (retone) c.Minor = minor;
                }
            }
        }
    }
}
