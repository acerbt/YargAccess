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
    //   reset <ms>   Listen and Repeat answers on the bar that starts here (the beat editor's answer mark); not a marker
    //   sig <ms> <n> <d>  bars from here have this time signature (0 0: the chart's again); not a marker
    //   click <ms> <to> <n> <d> <speed>  the click's own signature over a stretch; not a marker
    //   look <ms> <to> <n> <d> <speed>   the Look-ahead's own bar lines over a stretch; not a marker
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
        static Dictionary<string, List<int>> _resets = new Dictionary<string, List<int>>();

        static Dictionary<string, List<BeatFix.SigAt>> _sigs = new Dictionary<string, List<BeatFix.SigAt>>();

        static Dictionary<string, List<BeatFix.Layer>> _click = new Dictionary<string, List<BeatFix.Layer>>();
        static Dictionary<string, List<BeatFix.Layer>> _look = new Dictionary<string, List<BeatFix.Layer>>();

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
                string curHash = null;
                _resets = new Dictionary<string, List<int>>();
                _sigs = new Dictionary<string, List<BeatFix.SigAt>>();
                _click = new Dictionary<string, List<BeatFix.Layer>>();
                _look = new Dictionary<string, List<BeatFix.Layer>>();
                foreach (var raw in File.ReadAllLines(FilePath))
                {
                    var p = raw.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length < 2) continue;
                    if (p[0] == "chart") { cur = new List<Entry>(); _all[p[1]] = cur; curHash = p[1]; continue; }
                    if (cur == null) continue;
                    int ms;
                    if (!int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out ms)) continue;
                    if (p[0] == "reset")
                    {
                        List<int> rl;
                        if (!_resets.TryGetValue(curHash, out rl)) { rl = new List<int>(); _resets[curHash] = rl; }
                        rl.Add(ms);
                        continue;
                    }
                    if (p[0] == "sig")
                    {
                        int num, den;
                        if (p.Length < 4 || !int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out num)
                            || !int.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out den)) continue;
                        List<BeatFix.SigAt> sl;
                        if (!_sigs.TryGetValue(curHash, out sl)) { sl = new List<BeatFix.SigAt>(); _sigs[curHash] = sl; }
                        sl.Add(new BeatFix.SigAt { Ms = ms, Num = num, Den = den });
                        continue;
                    }
                    if (p[0] == "click" || p[0] == "look")
                    {
                        int to, num, den;
                        double speed;
                        if (p.Length < 6 || !int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out to)
                            || !int.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out num)
                            || !int.TryParse(p[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out den)
                            || !double.TryParse(p[5], NumberStyles.Float, CultureInfo.InvariantCulture, out speed)) continue;
                        var map = p[0] == "look" ? _look : _click;
                        List<BeatFix.Layer> ll;
                        if (!map.TryGetValue(curHash, out ll)) { ll = new List<BeatFix.Layer>(); map[curHash] = ll; }
                        ll.Add(new BeatFix.Layer { FromMs = ms, ToMs = to, Num = num, Den = den, Speed = speed });
                        continue;
                    }
                    Kind k;
                    if (p[0] == "bar") k = Kind.Bar;
                    else if (p[0] == "beat") k = Kind.Beat;
                    else if (p[0] == "start") k = Kind.Start;
                    else if (p[0] == "follow") k = Kind.Follow;
                    else continue;
                    cur.Add(new Entry { Ms = ms, Kind = k });
                }
                foreach (var l in _all.Values) Order(l);
                foreach (var l in _resets.Values) l.Sort();
                foreach (var l in _sigs.Values) l.Sort((a, b) => a.Ms.CompareTo(b.Ms));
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

        // The answer marks of a chart (times in milliseconds of bar starts), sorted, or null when it has none.
        public static List<int> Resets(string hash)
        {
            All();
            List<int> l;
            if (hash != null && _resets.TryGetValue(hash, out l) && l.Count > 0) return l;
            return null;
        }

        // Saves a chart's answer marks; an empty list removes them. False on failure.
        public static bool SetResets(string hash, List<int> list)
        {
            try
            {
                All();
                if (list == null || list.Count == 0) _resets.Remove(hash);
                else { var copy = new List<int>(list); copy.Sort(); _resets[hash] = copy; }
                Write();
                Stamp++;
                return true;
            }
            catch (Exception ex) { ModLog.Warn("BeatOverrides.SaveResets", ex); return false; }
        }

        // The time signatures set for a chart, in order, or null when it has none.
        public static List<BeatFix.SigAt> Sigs(string hash)
        {
            All();
            List<BeatFix.SigAt> l;
            if (hash != null && _sigs.TryGetValue(hash, out l) && l.Count > 0) return l;
            return null;
        }

        // Saves them; an empty list removes them. False on failure.
        public static bool SetSigs(string hash, List<BeatFix.SigAt> list)
        {
            try
            {
                All();
                if (list == null || list.Count == 0) _sigs.Remove(hash);
                else _sigs[hash] = new List<BeatFix.SigAt>(list);
                Write();
                Stamp++;
                return true;
            }
            catch (Exception ex) { ModLog.Warn("BeatOverrides.SaveSigs", ex); return false; }
        }

        // A chart's click stretches, or its Look-ahead stretches, in order; null when it has none.
        public static List<BeatFix.Layer> Layers(string hash, bool look)
        {
            All();
            List<BeatFix.Layer> l;
            if (hash != null && (look ? _look : _click).TryGetValue(hash, out l) && l.Count > 0) return l;
            return null;
        }

        // Saves them; an empty list removes them. False on failure.
        public static bool SetLayers(string hash, bool look, List<BeatFix.Layer> list)
        {
            try
            {
                All();
                var map = look ? _look : _click;
                if (list == null || list.Count == 0) map.Remove(hash);
                else map[hash] = new List<BeatFix.Layer>(list);
                Write();
                Stamp++;
                return true;
            }
            catch (Exception ex) { ModLog.Warn("BeatOverrides.SaveLayers", ex); return false; }
        }

        static void AppendLayers(StringBuilder sb, string word, Dictionary<string, List<BeatFix.Layer>> map, string key)
        {
            List<BeatFix.Layer> list;
            if (!map.TryGetValue(key, out list)) return;
            foreach (var l in list)
                sb.Append(word).Append(' ').Append(l.FromMs.ToString(CultureInfo.InvariantCulture)).Append(' ')
                  .Append(l.ToMs.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(l.Num.ToString(CultureInfo.InvariantCulture))
                  .Append(' ').Append(l.Den.ToString(CultureInfo.InvariantCulture)).Append(' ')
                  .Append(l.Speed.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
        }

        static void Write()
        {
            var keys = new List<string>(_all.Keys);
            foreach (var k in _resets.Keys) if (!keys.Contains(k)) keys.Add(k);
            foreach (var k in _sigs.Keys) if (!keys.Contains(k)) keys.Add(k);
            foreach (var k in _click.Keys) if (!keys.Contains(k)) keys.Add(k);
            foreach (var k in _look.Keys) if (!keys.Contains(k)) keys.Add(k);
            var sb = new StringBuilder();
            foreach (var key in keys)
            {
                sb.Append("chart ").Append(key).Append('\n');
                List<Entry> es;
                if (_all.TryGetValue(key, out es))
                    foreach (var e in es)
                        sb.Append(e.Kind == Kind.Bar ? "bar " : e.Kind == Kind.Beat ? "beat " : e.Kind == Kind.Start ? "start " : "follow ")
                          .Append(e.Ms.ToString(CultureInfo.InvariantCulture)).Append('\n');
                List<int> rs;
                if (_resets.TryGetValue(key, out rs))
                    foreach (int r in rs) sb.Append("reset ").Append(r.ToString(CultureInfo.InvariantCulture)).Append('\n');
                List<BeatFix.SigAt> ss;
                if (_sigs.TryGetValue(key, out ss))
                    foreach (var s in ss)
                        sb.Append("sig ").Append(s.Ms.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(s.Num.ToString(CultureInfo.InvariantCulture))
                          .Append(' ').Append(s.Den.ToString(CultureInfo.InvariantCulture)).Append('\n');
                AppendLayers(sb, "click", _click, key);
                AppendLayers(sb, "look", _look, key);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(FilePath, sb.ToString());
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
                Write();
                Stamp++;
                return true;
            }
            catch (Exception ex) { ModLog.Warn("BeatOverrides.Save", ex); return false; }
        }
    }
}
