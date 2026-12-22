using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace YargAccess
{
    // The beat grid edits of each chart, saved in UserData\YargAccessBeats.txt by the beat editor (see BeatGrid). A chart's block
    // starts with "chart <hash>" and holds lines of a kind and a time in milliseconds from the start of the song:
    //   bar <ms>     a bar line at that time
    //   beat <ms>    a beat marker at that time
    //   start <ms>   from this time the chart's own markers are not used (when the stretch has no marker of its own to start it)
    //   follow <ms>  from this time the chart's own markers are used again
    // From the first bar, beat or start line until the next follow line, only the markers listed here count. Before it, and after
    // a follow line, the chart's own bar lines and beats do. A song can have any number of such stretches.
    public static class BeatOverrides
    {
        public enum Kind { Bar, Beat, Start, Follow }

        public struct Entry
        {
            public int Ms;
            public Kind Kind;
        }

        static Dictionary<string, List<Entry>> _all;

        // Changes every time a list is saved, so what was worked out from the edits is worked out again.
        public static int Stamp { get; private set; }

        static string FilePath
        {
            get
            {
                string root = Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "";
                return Path.Combine(Path.Combine(root, "UserData"), "YargAccessBeats.txt");
            }
        }

        static Dictionary<string, List<Entry>> All()
        {
            if (_all != null) return _all;
            _all = new Dictionary<string, List<Entry>>();
            try
            {
                if (!File.Exists(FilePath)) return _all;
                List<Entry> cur = null;
                foreach (var raw in File.ReadAllLines(FilePath))
                {
                    var p = raw.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length < 2) continue;
                    if (p[0] == "chart") { cur = new List<Entry>(); _all[p[1]] = cur; continue; }
                    if (cur == null) continue;
                    int ms;
                    if (!int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out ms)) continue;
                    Kind k;
                    if (p[0] == "bar") k = Kind.Bar;
                    else if (p[0] == "beat") k = Kind.Beat;
                    else if (p[0] == "start") k = Kind.Start;
                    else if (p[0] == "follow") k = Kind.Follow;
                    else continue;
                    cur.Add(new Entry { Ms = ms, Kind = k });
                }
                foreach (var l in _all.Values) Order(l);
            }
            catch (Exception ex) { ModLog.Warn("BeatOverrides.Load", ex); }
            return _all;
        }

        // By time; at the same time a start comes first and a follow last.
        static void Order(List<Entry> l)
        {
            var keyed = new List<KeyValuePair<long, Entry>>();
            foreach (var e in l) keyed.Add(new KeyValuePair<long, Entry>((long) e.Ms * 4 + (e.Kind == Kind.Start ? 0 : e.Kind == Kind.Follow ? 3 : e.Kind == Kind.Bar ? 1 : 2), e));
            keyed.Sort((a, b) => a.Key.CompareTo(b.Key));
            l.Clear();
            foreach (var kv in keyed) l.Add(kv.Value);
        }

        // The chart's saved edits in order, or null when it has none.
        public static List<Entry> For(string hash)
        {
            List<Entry> l;
            if (hash != null && All().TryGetValue(hash, out l) && l.Count > 0) return l;
            return null;
        }

        // Saves a chart's edits; an empty list removes them, so the chart's own markers are used again. False on failure.
        public static bool Set(string hash, List<Entry> list)
        {
            try
            {
                var all = All();
                if (list == null || list.Count == 0) all.Remove(hash);
                else
                {
                    var copy = new List<Entry>(list);
                    Order(copy);
                    all[hash] = copy;
                }
                var sb = new StringBuilder();
                foreach (var kv in all)
                {
                    sb.Append("chart ").Append(kv.Key).Append('\n');
                    foreach (var e in kv.Value)
                        sb.Append(e.Kind == Kind.Bar ? "bar " : e.Kind == Kind.Beat ? "beat " : e.Kind == Kind.Start ? "start " : "follow ")
                          .Append(e.Ms.ToString(CultureInfo.InvariantCulture)).Append('\n');
                }
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, sb.ToString());
                Stamp++;
                return true;
            }
            catch (Exception ex) { ModLog.Warn("BeatOverrides.Save", ex); return false; }
        }
    }
}
