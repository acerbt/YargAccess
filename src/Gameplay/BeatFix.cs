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
