using System;
using System.Collections.Generic;
using YARG.Core;
using YARG.Core.Chart;

namespace YargAccess.Audio
{
    public static class KeyDetect
    {
        public class Result
        {
            public int Tonic;
            public bool Minor;
            public string Source;
            public string Name => Names[Tonic] + (Minor ? " minor" : " major");
        }

        public static readonly string[] Names = { "C", "C sharp", "D", "E flat", "E", "F", "F sharp", "G", "A flat", "A", "B flat", "B" };

        static readonly double[] MajorProfile = { 6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88 };
        static readonly double[] MinorProfile = { 6.33, 2.68, 3.52, 5.38, 2.60, 3.53, 2.54, 4.75, 3.98, 2.69, 3.34, 3.17 };

        const int MinNotes = 16;

        public static Result Detect(SongChart chart)
        {
            if (chart == null) return null;
            var hist = new double[12];
            int vocals = 0, keys = 0;
            try
            {
                foreach (var track in new[] { chart.Vocals, chart.Harmony })
                {
                    if (track == null) continue;
                    foreach (var part in track.Parts)
                        foreach (var phrase in part.NotePhrases)
                            foreach (var note in phrase.PhraseParentNote.ChildNotes)
                            {
                                if (note.IsNonPitched || note.IsPercussion) continue;
                                int pc = ((int) Math.Round(note.Pitch) % 12 + 12) % 12;
                                hist[pc] += Math.Max(0.1, note.TotalTimeLength);
                                vocals++;
                            }
                }
            }
            catch { }
            try
            {
                InstrumentDifficulty<ProKeysNote> diff;
                if (chart.ProKeys != null && chart.ProKeys.TryGetDifficulty(Difficulty.Expert, out diff))
                    foreach (var n in diff.Notes)
                        foreach (var c in n.AllNotes)
                        {
                            hist[(c.Key % 12 + 12) % 12] += Math.Max(0.1, c.TimeLength);
                            keys++;
                        }
            }
            catch { }
            if (vocals + keys < MinNotes) return null;

            double best = double.NegativeInfinity;
            var result = new Result();
            for (int tonic = 0; tonic < 12; tonic++)
            {
                double maj = Correlate(hist, MajorProfile, tonic), min = Correlate(hist, MinorProfile, tonic);
                if (maj > best) { best = maj; result.Tonic = tonic; result.Minor = false; }
                if (min > best) { best = min; result.Tonic = tonic; result.Minor = true; }
            }
            result.Source = vocals >= MinNotes && keys >= MinNotes ? "vocals and pro keys" : (vocals >= keys ? "vocals" : "pro keys");
            return result;
        }

        // One stretch of the song in one key, from Start (seconds) to the next segment.
        public class Segment
        {
            public double Start;
            public int Tonic;
            public bool Minor;
            // A custom scale's bank (CueBank.ScaleId) and its name; -1 and null for a named key.
            public int BankId = -1;
            public string Label;
            public string Name => Label ?? Names[Tonic] + (Minor ? " minor" : " major");
            public int Bank => BankId >= 0 ? BankId : CueBank.KeyId(Tonic, Minor);
        }

        struct Pitch { public double Time, Weight; public int Class; }

        const double ChangePenalty = 5.0;   // how much evidence a key change needs (log-likelihood)
        const double MinSegment = 15.0;     // seconds
        const int MaxSegments = 3;
        const double MinMargin = 0.4;       // how much better a segment must fit its own key than its neighbour's

        // The song's keys in order. One segment (the key Detect gives) unless the sung and pro keys notes
        // clearly move to another set of notes for a good stretch: bars are grouped by the scale that fits
        // them best, a change costing ChangePenalty, and a stretch is kept only when it lasts MinSegment
        // seconds, has MinNotes notes and fits its own key better than the key before it. A move between a
        // major key and its relative minor (the same notes) is not a change. Null when there is no key.
        public static List<Segment> DetectSegments(SongChart chart)
        {
            var whole = Detect(chart);
            if (whole == null) return null;
            var one = new List<Segment> { new Segment { Start = 0, Tonic = whole.Tonic, Minor = whole.Minor } };
            try
            {
                var notes = Pitches(chart);
                var bars = new List<double>();
                foreach (var b in chart.SyncTrack.Beatlines)
                    if (b.Type == BeatlineType.Measure && (bars.Count == 0 || b.Time > bars[bars.Count - 1])) bars.Add(b.Time);
                var found = Segments(notes, bars);
                // More than MaxSegments keys is a song this can't follow: it keeps one key.
                return found != null && found.Count > 1 && found.Count <= MaxSegments ? found : one;
            }
            catch { return one; }
        }

        static List<Pitch> Pitches(SongChart chart)
        {
            var list = new List<Pitch>();
            try
            {
                foreach (var track in new[] { chart.Vocals, chart.Harmony })
                {
                    if (track == null) continue;
                    foreach (var part in track.Parts)
                        foreach (var phrase in part.NotePhrases)
                            foreach (var note in phrase.PhraseParentNote.ChildNotes)
                            {
                                if (note.IsNonPitched || note.IsPercussion) continue;
                                list.Add(new Pitch { Time = note.Time, Weight = Math.Max(0.1, note.TotalTimeLength), Class = ((int) Math.Round(note.Pitch) % 12 + 12) % 12 });
                            }
                }
            }
            catch { }
            try
            {
                InstrumentDifficulty<ProKeysNote> diff;
                if (chart.ProKeys != null && chart.ProKeys.TryGetDifficulty(Difficulty.Expert, out diff))
                    foreach (var n in diff.Notes)
                        foreach (var c in n.AllNotes)
                            list.Add(new Pitch { Time = c.Time, Weight = Math.Max(0.1, c.TimeLength), Class = (c.Key % 12 + 12) % 12 });
            }
            catch { }
            list.Sort((x, y) => x.Time.CompareTo(y.Time));
            return list;
        }

        static List<Segment> Segments(List<Pitch> notes, List<double> bars)
        {
            if (notes.Count < 2 * MinNotes) return null;
            if (bars.Count < 2)
            {
                bars = new List<double>();
                for (double t = 0; t <= notes[notes.Count - 1].Time + 2; t += 2) bars.Add(t);
            }
            int nb = bars.Count;
            var hist = new double[nb][];
            var count = new int[nb];
            for (int i = 0; i < nb; i++) hist[i] = new double[12];
            int bar = 0;
            foreach (var p in notes)
            {
                while (bar + 1 < nb && bars[bar + 1] <= p.Time) bar++;
                hist[bar][p.Class] += p.Weight;
                count[bar]++;
            }

            // The 12 sets of notes (a major key and its relative minor share one), as log-likelihoods.
            double sumMaj = 0, sumMin = 0;
            for (int i = 0; i < 12; i++) { sumMaj += MajorProfile[i]; sumMin += MinorProfile[i]; }
            var logp = new double[12][];
            for (int s = 0; s < 12; s++)
            {
                logp[s] = new double[12];
                for (int pc = 0; pc < 12; pc++)
                    logp[s][pc] = Math.Log(0.5 * MajorProfile[((pc - s) % 12 + 12) % 12] / sumMaj
                                         + 0.5 * MinorProfile[((pc - s - 9) % 12 + 24) % 12] / sumMin);
            }

            // Best path through the bars (Viterbi), a change of set costing ChangePenalty.
            var score = new double[12];
            var from = new int[nb][];
            for (int i = 0; i < nb; i++)
            {
                from[i] = new int[12];
                int bestPrev = 0;
                for (int s = 1; s < 12; s++) if (score[s] > score[bestPrev]) bestPrev = s;
                var next = new double[12];
                for (int s = 0; s < 12; s++)
                {
                    double emit = 0;
                    for (int pc = 0; pc < 12; pc++) emit += hist[i][pc] * logp[s][pc];
                    if (i > 0 && score[bestPrev] - ChangePenalty > score[s]) { next[s] = score[bestPrev] - ChangePenalty + emit; from[i][s] = bestPrev; }
                    else { next[s] = score[s] + emit; from[i][s] = s; }
                }
                score = next;
            }
            var path = new int[nb];
            int last = 0;
            for (int s = 1; s < 12; s++) if (score[s] > score[last]) last = s;
            for (int i = nb - 1; i >= 0; i--) { path[i] = last; last = from[i][last]; }

            // Runs of bars in one set; short or thin ones join the run before them (the first: the one after).
            var runs = new List<int[]>();   // { first bar, bar after the last }
            for (int i = 0; i < nb; i++)
            {
                if (runs.Count > 0 && path[i] == path[i - 1]) runs[runs.Count - 1][1] = i + 1;
                else runs.Add(new[] { i, i + 1 });
            }
            double end = Math.Max(bars[nb - 1], notes[notes.Count - 1].Time);
            for (int r = 0; r < runs.Count && runs.Count > 1; )
            {
                int n = 0;
                for (int i = runs[r][0]; i < runs[r][1]; i++) n += count[i];
                double length = (runs[r][1] < nb ? bars[runs[r][1]] : end) - bars[runs[r][0]];
                if (n >= MinNotes && length >= MinSegment) { r++; continue; }
                if (r > 0) { runs[r - 1][1] = runs[r][1]; runs.RemoveAt(r); r--; }
                else { runs[1][0] = runs[0][0]; runs.RemoveAt(0); }
                if (r < 0) r = 0;
            }

            var result = new List<Segment>();
            double[] prevHist = null;
            Result prevKey = null;
            foreach (var run in runs)
            {
                var h = new double[12];
                for (int i = run[0]; i < run[1]; i++) for (int pc = 0; pc < 12; pc++) h[pc] += hist[i][pc];
                var key = Best(h);
                if (prevKey != null)
                {
                    bool sameNotes = Collection(key) == Collection(prevKey);
                    double own = Fit(h, key) - Fit(h, prevKey), prev = Fit(prevHist, prevKey) - Fit(prevHist, key);
                    bool clear = own >= MinMargin && prev >= MinMargin;
                    // Going back to a key the song was in before needs less proof.
                    if (!sameNotes && !clear && own >= MinMargin / 2)
                        foreach (var earlier in result)
                            if (earlier.Tonic == key.Tonic && earlier.Minor == key.Minor) clear = true;
                    if (sameNotes || !clear)
                    {
                        for (int pc = 0; pc < 12; pc++) prevHist[pc] += h[pc];
                        continue;
                    }
                }
                result.Add(new Segment { Start = result.Count == 0 ? 0 : bars[run[0]], Tonic = key.Tonic, Minor = key.Minor });
                prevHist = h;
                prevKey = key;
            }
            return result;
        }

        static int Collection(Result k) => k.Minor ? (k.Tonic + 3) % 12 : k.Tonic;

        static double Fit(double[] hist, Result k) => Correlate(hist, k.Minor ? MinorProfile : MajorProfile, k.Tonic);

        static Result Best(double[] hist)
        {
            double best = double.NegativeInfinity;
            var result = new Result();
            for (int tonic = 0; tonic < 12; tonic++)
            {
                double maj = Correlate(hist, MajorProfile, tonic), min = Correlate(hist, MinorProfile, tonic);
                if (maj > best) { best = maj; result.Tonic = tonic; result.Minor = false; }
                if (min > best) { best = min; result.Tonic = tonic; result.Minor = true; }
            }
            return result;
        }

        static double Correlate(double[] hist, double[] profile, int tonic)
        {
            double mh = 0, mp = 0;
            for (int i = 0; i < 12; i++) { mh += hist[i]; mp += profile[i]; }
            mh /= 12; mp /= 12;
            double num = 0, dh = 0, dp = 0;
            for (int i = 0; i < 12; i++)
            {
                double h = hist[(i + tonic) % 12] - mh, p = profile[i] - mp;
                num += h * p; dh += h * h; dp += p * p;
            }
            return dh <= 0 || dp <= 0 ? 0 : num / Math.Sqrt(dh * dp);
        }
    }
}
