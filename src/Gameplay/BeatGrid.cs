using System;
using System.Collections.Generic;
using YARG.Core.Chart;

namespace YargAccess
{
    // A chart's bar lines and beats as the mod uses them: the chart's own, unless the player has edited them in the beat
    // editor (BeatOverrides). A marker is a time in seconds and whether it is the first beat of a bar. The chart itself is never
    // changed, so the highway, the scoring and the chart's own beat lines stay as they are. A bar Look-ahead (CueLead) and the
    // beat ticks (BeatTickCues) read the edited markers when the song has edits.
    public static class BeatGrid
    {
        public struct Mark
        {
            public double Time;
            public bool Bar;
        }

        // The bars of an edited grid, tallied (see CueLead.Tally): a run of short bars counts as one bar of at least three beats.
        // Starts are the bar lines in seconds, with a line past the last bar, then the last bar's length carried on for 400 bars.
        // Counts are the beats in each bar.
        public sealed class Bars
        {
            public readonly List<double> Starts = new List<double>();
            public readonly List<int> Counts = new List<int>();
            // The beat markers' times, and for each bar the index of its first marker (-1 for the carried-on bars after the last).
            public readonly List<double> Marks = new List<double>();
            public readonly List<int> First = new List<int>();

            // A time inside bar x as a number of beats from its start, counted by the markers, so a tempo change inside the bar or
            // between bars does not change where a sound sits against the beats.
            public double Coord(int x, double time)
            {
                int m0 = x < First.Count ? First[x] : -1;
                if (m0 < 0 || x + 1 >= Starts.Count) return (time - Starts[x]) / Math.Max(0.001, Len(x)) * Counts[x];
                for (int k = 0; k < Counts[x]; k++)
                {
                    double a = m0 + k < Marks.Count ? Marks[m0 + k] : Starts[x];
                    double b = m0 + k + 1 < Marks.Count && k + 1 < Counts[x] ? Marks[m0 + k + 1] : Starts[x + 1];
                    if (time < b || k == Counts[x] - 1) return k + (time - a) / Math.Max(0.001, b - a);
                }
                return 0;
            }

            // The time of a number of beats from the start of bar x; past its end, more beats of the last beat's length.
            public double At(int x, double coord)
            {
                int m0 = x < First.Count ? First[x] : -1;
                if (m0 < 0 || x + 1 >= Starts.Count) return Starts[x] + coord / Math.Max(1, Counts[x]) * Len(x);
                int n = Counts[x];
                int k = (int) Math.Floor(coord);
                if (k < 0) k = 0;
                if (k > n - 1) k = n - 1;
                double a = m0 + k < Marks.Count ? Marks[m0 + k] : Starts[x];
                double b = m0 + k + 1 < Marks.Count && k + 1 < n ? Marks[m0 + k + 1] : Starts[x + 1];
                return a + (coord - k) * (b - a);
            }

            public double Len(int x) { return Starts[x + 1] - Starts[x]; }

            // Two bars are the same when they have the same number of beats and the same length, to within a small part of it.
            public bool Same(int x, int y)
            {
                double a = Len(x), b = Len(y);
                return Counts[x] == Counts[y] && Math.Abs(a - b) <= 0.03 * Math.Max(a, b);
            }
        }

        // When the first note of the song falls, in seconds, over the five-fret, drums and keys parts; -1 when the song's chart is not
        // the one playing or has no notes.
        internal static double FirstNote(SyncTrack sync)
        {
            try
            {
                var gm = GameplayContext.Manager;
                var chart = gm != null ? gm.Chart : null;
                if (chart == null || !ReferenceEquals(chart.SyncTrack, sync)) return -1;
                double best = double.MaxValue;
                foreach (var t in chart.FiveFretTracks) Scan(t, ref best);
                foreach (var t in chart.DrumsTracks) Scan(t, ref best);
                Scan(chart.ProKeys, ref best);
                return best < double.MaxValue / 2 ? best : -1;
            }
            catch { return -1; }
        }

        static void Scan<T>(InstrumentTrack<T> track, ref double best) where T : Note<T>
        {
            if (track == null) return;
            foreach (YARG.Core.Difficulty d in Enum.GetValues(typeof(YARG.Core.Difficulty)))
            {
                InstrumentDifficulty<T> diff;
                if (!track.TryGetDifficulty(d, out diff) || diff == null) continue;
                double? f = diff.GetFirstNoteStartTime();
                if (f.HasValue && f.Value < best) best = f.Value;
            }
        }

        // The bars before the first notes, cut again backwards from the bar the first notes are in, in that bar's own length: a chart
        // that opens with one bar of 6/4 before notes in 4/4 becomes a bar of 2 and a bar of 4, so the count-in's strong beats and the
        // Look-ahead agree with the bar where the notes must be hit. Notes in the last beat of a bar are a pickup, and belong to the
        // next bar. Only an opening of up to two bars is cut again, so a long intro with its own bars is left alone.
        static SyncTrack _introSync;
        static string _introMsg;

        // One line in the log per song about what the opening got, so a song where it did not work can be looked at.
        internal static void IntroLog(SyncTrack sync, string msg)
        {
            if (ReferenceEquals(sync, _introSync) && msg == _introMsg) return;
            _introSync = sync;
            _introMsg = msg;
            MelonLoader.MelonLogger.Msg("Intro: " + msg);
        }

        static void Recut(SyncTrack sync, List<Mark> list)
        {
            try
            {
                double t0 = FirstNote(sync);
                if (t0 <= 0) { IntroLog(sync, "no first note found (" + t0.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "), the chart's own bars are kept."); return; }
                int k = -1;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].Time > t0 + 0.01) break;
                    if (list[i].Bar) k = i;
                }
                if (k < 0) { IntroLog(sync, "first note at " + t0.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " s is before the first bar line, kept."); return; }
                for (int pass = 0; pass < 2; pass++)
                {
                    int next = k + 1;
                    while (next < list.Count && !list[next].Bar) next++;
                    if (next >= list.Count) return;
                    // A pickup: the first note is on the bar's last beat or after it.
                    if (pass == 0 && t0 >= list[next - 1].Time - 0.01 && next - k >= 2) { k = next; continue; }
                    int n = next - k;
                    string head = "first note at " + t0.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " s, in the bar of " + n + " beats that starts at marker " + k + ": ";
                    if (k <= 0) { IntroLog(sync, head + "nothing before it, kept."); return; }
                    if (n < 2 || k > 2 * n) { IntroLog(sync, head + "the opening is longer than two bars, kept."); return; }
                    for (int i = 0; i < k; i++) list[i] = new Mark { Time = list[i].Time, Bar = false };
                    for (int j = k - n; j >= 0; j -= n) list[j] = new Mark { Time = list[j].Time, Bar = true };
                    list[0] = new Mark { Time = list[0].Time, Bar = true };
                    IntroLog(sync, head + "the " + k + " markers before it are cut again in bars of " + n + ".");
                    return;
                }
            }
            catch (Exception ex) { ModLog.Warn("BeatGrid.Recut", ex); }
        }

        // The chart's own bar lines and strong beats in order. When it has none, bars worked out from its time signatures with a
        // marker on each quarter note, up to `length` seconds; with no length, an empty list.
        public static List<Mark> Own(SyncTrack sync, double length)
        {
            var list = new List<Mark>();
            try
            {
                int cut = GeneratedFrom(sync);
                int at = 0;
                foreach (var b in sync.Beatlines)
                {
                    if (cut >= 0 && at++ >= cut) break;
                    if (b.Type != BeatlineType.Measure && b.Type != BeatlineType.Strong) continue;
                    if (list.Count > 0 && b.Time <= list[list.Count - 1].Time) continue;
                    list.Add(new Mark { Time = b.Time, Bar = b.Type == BeatlineType.Measure });
                }
            }
            catch { list.Clear(); }
            bool anyBar = false;
            foreach (var m in list) anyBar |= m.Bar;
            if (list.Count >= 2 && anyBar) { Recut(sync, list); Extend(sync, list, length); return list; }
            list.Clear();
            if (length <= 0) return list;
            try
            {
                uint res = sync.Resolution > 0 ? sync.Resolution : 480;
                uint last = CueLead.TickAt(sync, length);
                var bars = ListenRepeat.BarTicks(sync, 0, last, 0);
                for (int i = 0; i < bars.Count; i++)
                {
                    uint stop = i + 1 < bars.Count ? bars[i + 1] : bars[i] + 4 * res;
                    for (uint t = bars[i]; t < stop; t += res)
                    {
                        double time = sync.TickToTime(t);
                        if (list.Count > 0 && time <= list[list.Count - 1].Time) continue;
                        list.Add(new Mark { Time = time, Bar = t == bars[i] });
                    }
                }
            }
            catch (Exception ex) { ModLog.Warn("BeatGrid.Own", ex); list.Clear(); }
            return list;
        }

        // Where the game's own filler begins, as an index into the beat lines, or -1. When a chart's beat track stops before its music
        // the game fills the rest with lines of its own, and that filler starts a new bar at the last real beat, so a weak beat and a
        // bar line sit on the same tick and the bar lines are out of step from there. Found as a bar line on the same tick as the line
        // before it, or a bar line that comes a whole beat or more early in the song's second half; everything from it on is dropped
        // and carried on by Extend.
        static SyncTrack _genSync;
        static int _genCut = -1;

        internal static int GeneratedFrom(SyncTrack sync)
        {
            if (ReferenceEquals(sync, _genSync)) return _genCut;
            _genCut = FindGenerated(sync);
            _genSync = sync;
            return _genCut;
        }

        static int FindGenerated(SyncTrack sync)
        {
            try
            {
                var lines = new List<Beatline>();
                foreach (var b in sync.Beatlines) lines.Add(b);
                if (lines.Count < 8) return -1;
                uint res = sync.Resolution > 0 ? sync.Resolution : 480;
                var ts = sync.TimeSignatures;
                int ti = 0;
                long prevBar = -1;
                for (int i = 1; i < lines.Count; i++)
                {
                    var b = lines[i];
                    if (b.Type != BeatlineType.Measure) continue;
                    while (ts != null && ti + 1 < ts.Count && ts[ti + 1].Tick <= b.Tick) ti++;
                    bool dup = lines[i - 1].Tick == b.Tick;
                    long want = ts != null && ts.Count > 0 ? ListenRepeat.BarLength(ts[ti].Numerator, ts[ti].Denominator, res) : 4 * res;
                    bool early = prevBar >= 0 && i > lines.Count / 2 && b.Tick - prevBar <= want - res / 2 && ts != null && (ti + 1 >= ts.Count || ts[ti + 1].Tick > b.Tick) && prevBar >= (ts.Count > 0 ? ts[ti].Tick : 0);
                    if (dup || early)
                    {
                        MelonLoader.MelonLogger.Msg("Beat grid: the game's own beat lines start at tick " + b.Tick + "; carrying the chart's bars on instead.");
                        return i;
                    }
                    prevBar = b.Tick;
                }
            }
            catch { }
            return -1;
        }

        // A chart's beat track can stop well before its music does (Smoke on the Water's ends a minute early). Past the last marker the
        // bars carry on by the time signature in ticks, so they follow the tempo map, not a fixed time. Each bar has as many markers as
        // the last chart bar had.
        static void Extend(SyncTrack sync, List<Mark> list, double length)
        {
            try
            {
                if (length <= 0 || list.Count < 2 || list[list.Count - 1].Time >= length) return;
                int lb = list.Count - 1;
                while (lb > 0 && !list[lb].Bar) lb--;
                if (!list[lb].Bar) return;
                int beats = Math.Max(1, list.Count - lb);
                int pb = lb - 1;
                while (pb > 0 && !list[pb].Bar) pb--;
                if (pb >= 0 && list[pb].Bar) beats = Math.Max(beats, lb - pb);
                uint res = sync.Resolution > 0 ? sync.Resolution : 480;
                uint lastReal = CueLead.TickAt(sync, list[lb].Time);
                uint lastLen = 4 * res;
                if (pb >= 0 && list[pb].Bar) lastLen = lastReal - CueLead.TickAt(sync, list[pb].Time);
                if (lastLen == 0) return;
                long bar = lastReal;
                for (int n = 0; n < 6000; n++)
                {
                    // The same length ListenRepeat.BarTicks carries bars on by; the beats of a bar scale with it.
                    uint len = ListenRepeat.ExtensionLength(sync, (uint) bar, lastReal, lastLen, res);
                    int inBar = Math.Max(1, (int) Math.Round(beats * (double) len / lastLen));
                    bar += len;
                    for (int k = 0; k < inBar; k++)
                    {
                        double time = sync.TickToTime((uint) (bar + len * k / inBar));
                        if (time <= list[list.Count - 1].Time) continue;
                        list.Add(new Mark { Time = time, Bar = k == 0 });
                    }
                    if (list[list.Count - 1].Time >= length + 2.0) break;
                }
            }
            catch (Exception ex) { ModLog.Warn("BeatGrid.Extend", ex); }
        }

        public static int Ms(double seconds) { return (int) Math.Round(seconds * 1000.0); }

        // The chart's own markers with the saved edits applied: in each stretch the edits cover, only the edits' own markers.
        public static List<Mark> Resolve(List<Mark> own, List<BeatOverrides.Entry> entries)
        {
            var starts = new List<double>();
            var ends = new List<double>();
            var marks = new List<Mark>();
            bool open = false;
            foreach (var e in entries)
            {
                double t = e.Ms;
                if (e.Kind == BeatOverrides.Kind.Follow)
                {
                    if (open) { ends[ends.Count - 1] = t; open = false; }
                    continue;
                }
                if (!open) { starts.Add(t); ends.Add(double.MaxValue); open = true; }
                if (e.Kind == BeatOverrides.Kind.Bar || e.Kind == BeatOverrides.Kind.Beat)
                    marks.Add(new Mark { Time = t / 1000.0, Bar = e.Kind == BeatOverrides.Kind.Bar });
            }
            var res = new List<Mark>();
            foreach (var m in own)
            {
                double ms = m.Time * 1000.0;
                bool inside = false;
                for (int r = 0; r < starts.Count && !inside; r++) inside = ms >= starts[r] - 0.6 && ms < ends[r] - 0.6;
                if (!inside) res.Add(m);
            }
            res.AddRange(marks);
            res.Sort((a, b) => a.Time.CompareTo(b.Time));
            return res;
        }

        static bool Same(Mark a, Mark b) { return Math.Abs(a.Time - b.Time) < 0.0015 && a.Bar == b.Bar; }

        // The edits that turn the chart's own markers into `edited`: a stretch for each place they differ, listing the edited
        // markers there and handing back to the chart's own at the first marker the two agree on again. Nothing for what is the same.
        public static List<BeatOverrides.Entry> Encode(List<Mark> own, List<Mark> edited)
        {
            var res = new List<BeatOverrides.Entry>();
            var run = new List<Mark>();
            bool inRun = false;
            double runStart = 0;
            int i = 0, j = 0;
            while (i < own.Count || j < edited.Count)
            {
                bool haveO = i < own.Count, haveE = j < edited.Count;
                if (haveO && haveE && Same(own[i], edited[j]))
                {
                    if (inRun) { Flush(res, run, runStart, own[i].Time); inRun = false; run.Clear(); }
                    i++;
                    j++;
                    continue;
                }
                if (!inRun)
                {
                    inRun = true;
                    runStart = haveO && haveE ? Math.Min(own[i].Time, edited[j].Time) : (haveO ? own[i].Time : edited[j].Time);
                }
                if (haveO && haveE && Math.Abs(own[i].Time - edited[j].Time) < 0.0015) { run.Add(edited[j]); i++; j++; }
                else if (haveE && (!haveO || edited[j].Time < own[i].Time)) { run.Add(edited[j]); j++; }
                else i++;
            }
            if (inRun) Flush(res, run, runStart, double.NaN);
            return res;
        }

        static void Flush(List<BeatOverrides.Entry> res, List<Mark> run, double start, double follow)
        {
            int s = Ms(start);
            if (run.Count == 0 || Ms(run[0].Time) > s) res.Add(new BeatOverrides.Entry { Ms = s, Kind = BeatOverrides.Kind.Start });
            foreach (var m in run) res.Add(new BeatOverrides.Entry { Ms = Ms(m.Time), Kind = m.Bar ? BeatOverrides.Kind.Bar : BeatOverrides.Kind.Beat });
            if (!double.IsNaN(follow)) res.Add(new BeatOverrides.Entry { Ms = Ms(follow), Kind = BeatOverrides.Kind.Follow });
        }

        // ---- the edited grid of the song that is playing ----

        static SyncTrack _sync;
        static string _hash;
        static int _stamp = -1;
        static List<Mark> _grid;
        static Bars _bars;

        static void Load(SyncTrack sync)
        {
            string hash = SongKey.CurrentHash();
            if (ReferenceEquals(sync, _sync) && hash == _hash && _stamp == BeatOverrides.Stamp) return;
            _sync = sync;
            _hash = hash;
            _stamp = BeatOverrides.Stamp;
            _grid = null;
            _bars = null;
            try
            {
                var edits = hash != null ? BeatOverrides.For(hash) : null;
                if (edits == null) return;
                var own = Own(sync, 0);
                if (own.Count < 2) return;
                var g = Resolve(own, edits);
                if (g.Count < 2) return;
                _grid = g;
                _bars = MakeBars(g);
                MelonLoader.MelonLogger.Msg("Beat edits: using " + g.Count + " edited markers (" + _bars.Starts.Count + " bars) for this song.");
            }
            catch (Exception ex) { ModLog.Warn("BeatGrid.Load", ex); _grid = null; _bars = null; }
        }

        // The song's markers when it has beat edits, else null.
        public static List<Mark> ForSync(SyncTrack sync) { Load(sync); return _grid; }

        // The song's tallied bars when it has beat edits, else null.
        public static Bars BarsFor(SyncTrack sync) { Load(sync); return _bars; }

        public static Bars MakeBars(List<Mark> g)
        {
            var rawT = new List<double>();
            var rawN = new List<int>();
            var rawK = new List<int>();
            for (int k = 0; k < g.Count; k++)
            {
                if (k == 0 || g[k].Bar) { rawT.Add(g[k].Time); rawN.Add(1); rawK.Add(k); }
                else rawN[rawN.Count - 1]++;
            }
            // Edited bars are the player's own, so bars under three beats are joined to the next, as for an unedited song (the opening is cut again by the first notes' bar instead, see Recut).
            var lines = new List<double>();
            var counts = new List<int>();
            var firsts = new List<int>();
            for (int k = 0; k < rawT.Count; k++)
            {
                if (lines.Count == 0 || counts[counts.Count - 1] >= 3) { lines.Add(rawT[k]); counts.Add(rawN[k]); firsts.Add(rawK[k]); }
                else counts[counts.Count - 1] += rawN[k];
            }
            // The last bar's length: its beats' spacing times their number, else the bar before it.
            double len;
            int lastN = rawN[rawN.Count - 1];
            if (lastN >= 2) len = (g[g.Count - 1].Time - rawT[rawT.Count - 1]) / (lastN - 1) * lastN;
            else if (rawT.Count >= 2) len = rawT[rawT.Count - 1] - rawT[rawT.Count - 2];
            else len = 2.0;
            if (len <= 0.05) len = 2.0;
            var bars = new Bars();
            bars.Starts.AddRange(lines);
            bars.Counts.AddRange(counts);
            foreach (var m in g) bars.Marks.Add(m.Time);
            bars.First.AddRange(firsts);
            int carry = counts[counts.Count - 1];
            double at = lines[lines.Count - 1];
            for (int k = 0; k < 401; k++)
            {
                at += len;
                bars.Starts.Add(at);
                bars.Counts.Add(carry);
                bars.First.Add(-1);
            }
            return bars;
        }
    }
}
