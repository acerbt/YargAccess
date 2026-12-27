using System;
using System.Collections.Generic;

namespace YargAccess
{
    // The beat editor's bar lines from the time signatures: the markers a chart's time signatures make, the places where the
    // editor's bar lines differ from them, and putting those places right. Times are in seconds. Nothing here reads the game.
    public static class BeatFix
    {
        public struct Signature
        {
            public uint Tick;
            public int Num, Den;
        }

        // A stretch where the bar lines differ: from the last bar line both agree on to the next one (To is MaxValue when
        // they never agree again), and how many bar lines inside it only the editor or only the time signatures have.
        public struct Place
        {
            public double From, To;
            public int Extra, Missing;
        }

        const double Tol = 0.03;

        // A marker on each count of the signature's bottom number, never slower than a quarter note, with a bar line on each
        // bar's first. A time signature change starts a new bar. Up to just past `length` seconds.
        public static List<BeatGrid.Mark> FromSignatures(IList<Signature> sigs, uint res, Func<uint, double> time, double length)
        {
            var list = new List<BeatGrid.Mark>();
            if (sigs == null || sigs.Count == 0 || res == 0 || length <= 0) return list;
            var all = new List<Signature>(sigs);
            if (all[0].Tick > 0) all.Insert(0, new Signature { Tick = 0, Num = 4, Den = 4 });
            for (int i = 0; i < all.Count; i++)
            {
                int num = all[i].Num > 0 ? all[i].Num : 4, den = all[i].Den > 0 ? all[i].Den : 4;
                long bar = Math.Max(1L, (long) Math.Round(4.0 * res * num / den));
                long step = Math.Max(1L, Math.Min((long) res, (long) Math.Round(4.0 * res / den)));
                long end = i + 1 < all.Count ? all[i + 1].Tick : long.MaxValue;
                for (long start = all[i].Tick; start < end; start += bar)
                    for (long t = start; t < start + bar && t < end; t += step)
                    {
                        double at = time((uint) t);
                        if (at > length + 2.0 || list.Count >= 200000) return list;
                        if (list.Count > 0 && at <= list[list.Count - 1].Time) continue;
                        list.Add(new BeatGrid.Mark { Time = at, Bar = t == start });
                    }
            }
            return list;
        }

        static List<double> BarTimes(List<BeatGrid.Mark> marks)
        {
            var l = new List<double>();
            foreach (var m in marks) if (m.Bar) l.Add(m.Time);
            return l;
        }

        // The places where the bar lines differ, up to the end of the shorter of the two. Places that meet at a single agreed
        // bar line are one place, so a chart with a line on every second bar is one place, not hundreds.
        public static List<Place> Find(List<BeatGrid.Mark> marks, List<BeatGrid.Mark> signature)
        {
            var places = new List<Place>();
            var a = BarTimes(marks);
            var b = BarTimes(signature);
            if (a.Count == 0 || b.Count == 0) return places;
            double limit = Math.Min(a[a.Count - 1], b[b.Count - 1]) + Tol;
            double anchor = -1.0;
            int extra = 0, missing = 0, i = 0, j = 0;
            while (true)
            {
                double x = i < a.Count && a[i] <= limit ? a[i] : double.MaxValue;
                double y = j < b.Count && b[j] <= limit ? b[j] : double.MaxValue;
                if (x == double.MaxValue && y == double.MaxValue) break;
                if (x != double.MaxValue && y != double.MaxValue && Math.Abs(x - y) <= Tol)
                {
                    if (extra + missing > 0) Add(places, anchor, x, extra, missing);
                    anchor = x;
                    extra = missing = 0;
                    i++;
                    j++;
                }
                else if (x < y) { extra++; i++; }
                else { missing++; j++; }
            }
            if (extra + missing > 0) Add(places, anchor, double.MaxValue, extra, missing);
            return places;
        }

        static void Add(List<Place> places, double from, double to, int extra, int missing)
        {
            int n = places.Count;
            if (n > 0 && Math.Abs(places[n - 1].To - from) <= Tol)
            {
                var p = places[n - 1];
                p.To = to;
                p.Extra += extra;
                p.Missing += missing;
                places[n - 1] = p;
            }
            else places.Add(new Place { From = from, To = to, Extra = extra, Missing = missing });
        }

        // A time signature set in the beat editor: from this time (milliseconds) bars have it. Num 0: the chart's again.
        public struct SigAt
        {
            public int Ms, Num, Den;
        }

        // The signature set for a bar that starts at `ms`, if there is one.
        public static bool Effective(IList<SigAt> sigs, int ms, out int num, out int den)
        {
            num = 0;
            den = 0;
            if (sigs == null) return false;
            foreach (var s in sigs)
            {
                if (s.Ms > ms + 2) break;
                num = s.Num;
                den = s.Den;
            }
            return num > 0 && den > 0;
        }

        // The settings with the stretch from `from` up to `to` (int.MaxValue: the end) given a signature; what was in force at
        // `to` goes on from there.
        public static List<SigAt> SetSig(IList<SigAt> sigs, int from, int to, int num, int den)
        {
            var res = new List<SigAt>();
            var after = new SigAt { Ms = to };
            bool atEnd = false;
            foreach (var s in sigs)
            {
                if (s.Ms <= to) { after.Num = s.Num; after.Den = s.Den; }
                if (s.Ms == to) atEnd = true;
                if (s.Ms < from || s.Ms >= to) res.Add(s);
            }
            res.Add(new SigAt { Ms = from, Num = num, Den = den });
            if (to != int.MaxValue && !atEnd) res.Add(after);
            res.Sort((a, b) => a.Ms.CompareTo(b.Ms));
            return res;
        }

        // A stretch with its own click, or its own bar lines for the Look-ahead, apart from the beat markers. Speed is how long
        // a count is against the tempo map's for that bottom number.
        public struct Layer
        {
            public int FromMs, ToMs, Num, Den; // ToMs int.MaxValue: the end of the song
            public double Speed;
        }

        public static bool InLayer(IList<Layer> layers, int ms)
        {
            if (layers != null)
                foreach (var l in layers)
                    if (ms >= l.FromMs - 2 && (l.ToMs == int.MaxValue || ms < l.ToMs - 2)) return true;
            return false;
        }

        // The layers with the stretch from `from` to `to` given a signature, or cleared when num is 0.
        public static List<Layer> SetLayer(IList<Layer> layers, int from, int to, int num, int den, double speed)
        {
            var res = new List<Layer>();
            foreach (var l in layers)
            {
                if (l.ToMs <= from || l.FromMs >= to) { res.Add(l); continue; }
                if (l.FromMs < from) { var head = l; head.ToMs = from; res.Add(head); }
                if (l.ToMs > to) { var tail = l; tail.FromMs = to; res.Add(tail); }
            }
            if (num > 0) res.Add(new Layer { FromMs = from, ToMs = to, Num = num, Den = den, Speed = speed });
            res.Sort((a, b) => a.FromMs.CompareTo(b.FromMs));
            return res;
        }

        // Each count of a layer up to `end` seconds: its time, and which count of its bar it is (0 the first).
        public static List<KeyValuePair<double, int>> Counts(Layer l, double end, uint res, Func<double, uint> tickAt, Func<uint, double> time)
        {
            var list = new List<KeyValuePair<double, int>>();
            double to = l.ToMs == int.MaxValue ? end : Math.Min(end, l.ToMs / 1000.0);
            double step = Math.Max(1.0, 4.0 * res / Math.Max(1, l.Den) * l.Speed);
            uint start = tickAt(l.FromMs / 1000.0);
            for (int k = 0; k < 100000; k++)
            {
                double at = time((uint) Math.Round(start + k * step));
                if (at >= to - Tol) break;
                list.Add(new KeyValuePair<double, int>(at, k % Math.Max(1, l.Num)));
            }
            return list;
        }

        // The markers with each layer's bar lines in place of their own; the markers themselves stay.
        public static List<BeatGrid.Mark> BarLines(List<BeatGrid.Mark> marks, IList<Layer> layers, double end, uint res, Func<double, uint> tickAt, Func<uint, double> time)
        {
            var result = new List<BeatGrid.Mark>(marks);
            foreach (var l in layers)
            {
                double from = l.FromMs / 1000.0, to = l.ToMs == int.MaxValue ? end : Math.Min(end, l.ToMs / 1000.0);
                for (int i = 0; i < result.Count; i++)
                    if (result[i].Time >= from - Tol && result[i].Time < to - Tol) result[i] = new BeatGrid.Mark { Time = result[i].Time, Bar = false };
                foreach (var c in Counts(l, end, res, tickAt, time))
                {
                    if (c.Value != 0) continue;
                    int i = 0;
                    while (i < result.Count && result[i].Time < c.Key - Tol) i++;
                    if (i < result.Count && Math.Abs(result[i].Time - c.Key) <= Tol) result[i] = new BeatGrid.Mark { Time = result[i].Time, Bar = true };
                    else result.Insert(i, new BeatGrid.Mark { Time = c.Key, Bar = true });
                }
                for (int i = 0; i < result.Count; i++)
                    if (result[i].Time >= to - Tol) { result[i] = new BeatGrid.Mark { Time = result[i].Time, Bar = true }; break; }
            }
            return result;
        }

        // Double time with the bar lines: the ticks are doubled and each bar becomes two of its own number of beats.
        public static List<BeatGrid.Mark> DoubleBars(List<BeatGrid.Mark> marks, double from, double to)
        {
            var res = Double(marks, from, to);
            int at = 0;
            for (int i = 0; i < marks.Count; )
            {
                int z = i + 1;
                while (z < marks.Count && !marks[z].Bar) z++;
                if (marks[i].Time >= from - Tol && marks[i].Time < to - Tol)
                {
                    while (at < res.Count && res[at].Time < marks[i].Time - 0.0005) at++;
                    int mid = at + (z - i);
                    if (mid < res.Count) res[mid] = new BeatGrid.Mark { Time = res[mid].Time, Bar = true };
                }
                i = z;
            }
            return res;
        }

        // Half time with the bar lines: each pair of bars becomes one, with half the ticks.
        public static List<BeatGrid.Mark> HalveBars(List<BeatGrid.Mark> marks, double from, double to)
        {
            var joined = new List<BeatGrid.Mark>(marks);
            bool second = false;
            for (int i = 0; i < joined.Count; i++)
            {
                if (!joined[i].Bar || joined[i].Time < from - Tol || joined[i].Time >= to - Tol) continue;
                if (second) joined[i] = new BeatGrid.Mark { Time = joined[i].Time, Bar = false };
                second = !second;
            }
            return Halve(joined, from, to);
        }

        // Twice the beat ticks from `from` up to `to`: a beat marker halfway between each marker there and the one after it.
        public static List<BeatGrid.Mark> Double(List<BeatGrid.Mark> marks, double from, double to)
        {
            var res = new List<BeatGrid.Mark>();
            for (int i = 0; i < marks.Count; i++)
            {
                res.Add(marks[i]);
                if (i + 1 < marks.Count && marks[i].Time >= from - Tol && marks[i].Time < to - Tol)
                    res.Add(new BeatGrid.Mark { Time = (marks[i].Time + marks[i + 1].Time) / 2.0, Bar = false });
            }
            return res;
        }

        // Half the beat ticks: every second marker of each bar from `from` up to `to` is taken out. Bar lines stay.
        public static List<BeatGrid.Mark> Halve(List<BeatGrid.Mark> marks, double from, double to)
        {
            var res = new List<BeatGrid.Mark>();
            int inBar = 0;
            foreach (var m in marks)
            {
                inBar = m.Bar ? 0 : inBar + 1;
                if (inBar % 2 == 1 && m.Time >= from - Tol && m.Time < to - Tol) continue;
                res.Add(m);
            }
            return res;
        }

        // The markers of a time signature written from the tick `start` up to the time `to`: a marker on each count, a bar line
        // on each bar's first, in place of what was there. `speed` is how long a count is against the tempo map's: 1 as written,
        // 0.5 double time, 2 half time.
        public static List<BeatGrid.Mark> Write(List<BeatGrid.Mark> marks, uint start, double to, int num, int den, double speed, uint res, Func<uint, double> time)
        {
            var made = new List<BeatGrid.Mark>();
            double step = Math.Max(1.0, 4.0 * res / Math.Max(1, den) * speed);
            for (int k = 0; k < 100000; k++)
            {
                double at = time((uint) Math.Round(start + k * step));
                if (at >= to - Tol) break;
                if (made.Count > 0 && at <= made[made.Count - 1].Time) continue;
                made.Add(new BeatGrid.Mark { Time = at, Bar = k % Math.Max(1, num) == 0 });
            }
            if (made.Count == 0) return new List<BeatGrid.Mark>(marks);
            var result = new List<BeatGrid.Mark>();
            bool after = false;
            foreach (var m in marks)
            {
                if (m.Time < made[0].Time - Tol) result.Add(m);
                else if (m.Time >= to - Tol)
                {
                    // What follows the written stretch starts a bar of its own.
                    result.Add(after ? m : new BeatGrid.Mark { Time = m.Time, Bar = true });
                    after = true;
                }
            }
            result.AddRange(made);
            result.Sort((p, q) => p.Time.CompareTo(q.Time));
            return result;
        }

        // The markers with the place's stretch taken from the time signatures.
        public static List<BeatGrid.Mark> Apply(List<BeatGrid.Mark> marks, List<BeatGrid.Mark> signature, Place place)
        {
            var res = new List<BeatGrid.Mark>();
            double from = place.From - Tol, to = place.To == double.MaxValue ? double.MaxValue : place.To - Tol;
            foreach (var m in marks) if (m.Time < from || m.Time >= to) res.Add(m);
            foreach (var m in signature) if (m.Time >= from && m.Time < to) res.Add(m);
            res.Sort((p, q) => p.Time.CompareTo(q.Time));
            return res;
        }
    }
}
