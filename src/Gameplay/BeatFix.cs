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
