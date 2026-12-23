using System;
using YARG.Core.Chart;

namespace YargAccess
{
    // How far ahead of a note its sound plays: Look-ahead, or Drums Look-ahead for drums and vocal
    // percussion. It is either a time in milliseconds (150 to 300, real time, so a slowed song keeps the
    // same reaction time), or a sixteenth, eighth or quarter note. The Look-ahead Multiplier (1 to 8)
    // multiplies either one. A note value is
    // measured back from each note along the chart's tempo map, so it follows tempo changes: more time in a
    // slow passage, less in a fast one. Bar counts bars instead: each note's sound plays the same way along the
    // bar that many bars before, so it follows time signature changes too (see BarBefore). The setting holds one or the other: "150" to "300", or the note
    // value's name.
    public static class CueLead
    {
        public static readonly string[] Times = { "150", "200", "250", "300" };

        // The setting as it is held: of the settings given (a player's own), else those in effect now.
        static string Value(bool drums, AccessSettings s = null)
        {
            return (s ?? AccessSettings.Current).LookAhead(drums);
        }

        // The lead in milliseconds, or 0 when the setting is a note value.
        public static int Ms(bool drums)
        {
            int ms;
            string v = Value(drums);
            if (v != null && int.TryParse(v, out ms) && ms > 0) return ms;
            return Division(v) > 0 || IsBarValue(v) ? 0 : (drums ? 200 : 300);
        }

        public static bool IsMs(bool drums) { return Ms(drums) > 0; }

        // Whether a saved value is one the setting accepts.
        public static bool Valid(string v) { return Array.IndexOf(Times, v) >= 0 || Division(v) > 0 || IsBarValue(v); }

        static bool IsBarValue(string v) { return v == "bar"; }

        // Whether the setting is a number of bars.
        public static bool IsBar(bool drums, AccessSettings s = null) { return IsBarValue(Value(drums, s)); }

        // The note value, "eighth" when the setting is in milliseconds.
        public static string Note(bool drums)
        {
            string v = Value(drums);
            return Division(v) > 0 ? v : "eighth";
        }

        // The multiplier: 1 to 8, 1 when the setting is missing or out of range.
        public static int Count(bool drums, AccessSettings s = null)
        {
            int n;
            return int.TryParse((s ?? AccessSettings.Current).LookAheadCount(drums), out n) && n >= 1 && n <= 8 ? n : 1;
        }

        public static int Division(string note)
        {
            switch (note)
            {
                case "sixteenth": return 16;
                case "eighth": return 8;
                case "quarter": return 4;
                default: return 0;
            }
        }

        // Changes when the setting changes, so the sounds are scheduled again.
        public static string Key(bool drums) { return IsBar(drums) ? Count(drums) + " bar" : IsMs(drums) ? Ms(drums) * Count(drums) + " ms" : Count(drums) + " " + Note(drums); }

        // For the log, in English.
        public static string Describe(bool drums)
        {
            if (IsMs(drums)) return Ms(drums) * Count(drums) + " ms";
            if (IsBar(drums)) return Count(drums) == 1 ? "bar" : Count(drums) + " bars";
            int n = Count(drums);
            return n == 1 ? Note(drums) + " note" : n + " " + Note(drums) + " notes";
        }

        // A lead in seconds where there is no chart to follow, such as the tutorials' practice notes:
        // the milliseconds, or the look-ahead at 120 beats per minute.
        public static double NominalSeconds(bool drums)
        {
            if (IsMs(drums)) return Ms(drums) * Count(drums) / 1000.0;
            if (IsBar(drums)) return Count(drums) * 2.0; // a bar of 4/4 at 120 beats per minute
            return Count(drums) * 2.0 / Division(Note(drums));
        }

        // Song seconds before song time `time` at which its sound plays. Milliseconds are real time, so
        // the song's speed scales them; a note value is song time, so a slowed song stretches it.
        public static double Before(SyncTrack sync, bool drums, double time, double speed)
        {
            if (IsMs(drums)) return NominalSeconds(drums) * (speed > 0 ? speed : 1.0);
            if (IsBar(drums)) return sync == null ? NominalSeconds(drums) : BarBefore(sync, Count(drums), time);
            int div = Division(Note(drums));
            if (sync == null) return NominalSeconds(drums);
            try
            {
                double res = sync.Resolution > 0 ? sync.Resolution : 480;
                uint at = TickAt(sync, time);
                double pos = at - Count(drums) * 4.0 * res / div;
                double start;
                if (pos >= 0) start = sync.TickToTime((uint) Math.Round(pos));
                else
                {
                    // Before the first tick: carry on at the first tempo.
                    double perTick = (sync.TickToTime((uint) res) - sync.TickToTime(0)) / res;
                    start = sync.TickToTime(0) + pos * perTick;
                }
                return Math.Max(0.0, sync.TickToTime(at) - start);
            }
            catch (Exception ex)
            {
                ModLog.Warn("CueLead.Before", ex);
                return NominalSeconds(drums);
            }
        }

        // Bar: the sound of a note a fraction of the way through its bar plays that same fraction of the way
        // through the bar `count` bars before. When the note's bar is longer than that bar (7/8 into 4/4 going
        // the other way, say 4/4 after 7/8) the sounds are squeezed to fit, so every bar's sounds stay inside
        // the one bar and none run into the next bar's; the order of the sounds is always the notes' order.
        // When it is the same length or shorter, the sounds keep their spacing. Nothing is taken out.
        // A "bar" here is a tallied run of short bars (see Tally).
        static SyncTrack _barSync;
        static System.Collections.Generic.List<uint> _bars;

        // The tallied bar a tick falls in, its length, the tick's offset into it, and the bar `count` bars before
        // (its start and length; before the first bar it carries on at the first bar's length).
        static bool BarsAt(SyncTrack sync, int count, uint at, out int i, out double li, out double offset, out double bj, out double lj)
        {
            uint res = sync.Resolution > 0 ? sync.Resolution : 480;
            if (!ReferenceEquals(sync, _barSync) || _bars == null || at + res >= _bars[_bars.Count - 1])
            {
                var raw = ListenRepeat.BarTicks(sync, 0, at + res * 400, 1);
                RecutBars(sync, raw, res);
                _bars = Tally(raw, res);
                _barSync = sync;
            }
            i = ListenRepeat.BarOf(_bars, at);
            li = offset = bj = lj = 0;
            if (i + 1 >= _bars.Count) return false;
            li = _bars[i + 1] - _bars[i];
            offset = at - (double) _bars[i];
            int j = i - count;
            if (j >= 0) { bj = _bars[j]; lj = _bars[j + 1] - _bars[j]; }
            else { lj = li; bj = _bars[i] - count * li; } // no real bar that far back: bars of this bar's own length
            return true;
        }

        static double BarBefore(SyncTrack sync, int count, double time)
        {
            try
            {
                double gridLead;
                if (GridBarBefore(sync, count, time, out gridLead)) return gridLead;
                uint res = sync.Resolution > 0 ? sync.Resolution : 480;
                uint at = TickAt(sync, time);
                int i;
                double li, offset, bj, lj;
                if (!BarsAt(sync, count, at, out i, out li, out offset, out bj, out lj)) return 2.0 * count;
                // A longer bar's sounds are squeezed to fit, or with Clip kept at their spacing (the notes that
                // do not fit are taken out of the chart, see BarClips). Around a one-off bar the main bar's
                // look-ahead is kept instead, and nothing is squeezed or clipped (see OneOff).
                double main;
                string smart = AccessSettings.Current.SmartBarMode;
                double cue = smart != "off" && OneOff(sync, i, count, smart == "broad", out main) ? at - count * main
                    : bj + (li <= lj || AccessSettings.Current.ClipLargerBars ? offset : offset * lj / li);
                return Math.Max(0.0, sync.TickToTime(at) - TimeAt(sync, cue, res));
            }
            catch (Exception ex)
            {
                ModLog.Warn("CueLead.BarBefore", ex);
                return 2.0 * count;
            }
        }

        // A song with beat edits (the beat editor, BeatGrid): the same Look-ahead, worked out in seconds on the edited bars, so a note
        // keeps its place in the bar by time. The chart's tempo can change inside a bar, or run at twice its real speed in a count-in,
        // and the sounds still fall where the beats do. Bars are the same when they have the same beats and length, so no denominator
        // is looked at. False when the song has no edits.
        static bool GridBarsAt(SyncTrack sync, int count, double time, out BeatGrid.Bars g, out int i, out double li, out double offset, out double bj, out double lj)
        {
            g = BeatGrid.BarsFor(sync);
            i = 0;
            li = offset = bj = lj = 0;
            if (g == null) return false;
            var b = g.Starts;
            int lo = 0, hi = b.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (b[mid] <= time) lo = mid; else hi = mid - 1;
            }
            i = lo;
            if (i + 1 >= b.Count) return false;
            li = b[i + 1] - b[i];
            offset = time - b[i];
            int j = i - count;
            if (j >= 0) { bj = b[j]; lj = b[j + 1] - b[j]; }
            else { lj = li; bj = b[i] - count * li; }
            return true;
        }

        static bool GridBarBefore(SyncTrack sync, int count, double time, out double lead)
        {
            lead = 0;
            BeatGrid.Bars g;
            int i;
            double li, offset, bj, lj;
            if (BeatGrid.BarsFor(sync) == null) return false;
            if (!GridBarsAt(sync, count, time, out g, out i, out li, out offset, out bj, out lj)) { lead = 2.0 * count; return true; }
            double main;
            string smart = AccessSettings.Current.SmartBarMode;
            bool keep = li <= lj || AccessSettings.Current.ClipLargerBars;
            double cue;
            if (smart != "off" && GridOneOff(g, i, count, out main)) cue = time - count * main;
            else if (keep && i - count >= 0)
            {
                // Kept at its spacing: the same number of beats into the earlier bar, so the sound sits on the beats of the tempo it
                // is played at, not the tempo of the note's bar.
                cue = g.At(i - count, g.Coord(i, time));
            }
            else cue = bj + (keep ? offset : offset * lj / li);
            lead = Math.Max(0.0, time - cue);
            return true;
        }

        static bool GridBarClips(SyncTrack sync, int count, uint tick, string smart, out bool clips)
        {
            clips = false;
            BeatGrid.Bars g;
            int i;
            double li, offset, bj, lj;
            if (BeatGrid.BarsFor(sync) == null) return false;
            if (!GridBarsAt(sync, count, sync.TickToTime(tick), out g, out i, out li, out offset, out bj, out lj)) return true;
            if (bj < 0) return true;
            double main;
            if (smart != "off" && GridOneOff(g, i, count, out main)) return true;
            clips = li > lj && offset >= lj;
            return true;
        }

        // OneOff on the edited bars: a single bar that is not the same as the main bar before it, between bars that are, with two
        // main bars on each side where there are bars. `main` is the main bar's length in seconds.
        static bool GridOneOff(BeatGrid.Bars g, int i, int count, out double main)
        {
            main = 0;
            var b = g.Starts;
            for (int k = i; k >= i - count && k >= 1; k--)
            {
                if (k + 2 >= b.Count) continue;
                if (g.Same(k, k - 1) || !g.Same(k + 1, k - 1)) continue;
                if (k >= 2 && !g.Same(k - 2, k - 1)) continue;
                if (k + 3 < b.Count && !g.Same(k + 2, k - 1)) continue;
                main = g.Len(k - 1);
                return true;
            }
            return false;
        }

        // With Clip: whether the note at `tick` does not fit, because its bar is longer than the bar `count`
        // bars before and the note falls past the end of that bar. smart is Smart Bar Handling ("off", "strict" or
        // "broad", see OneOff); a replay saved before it was made is analysed without it.
        public static bool BarClips(SyncTrack sync, int count, uint tick, string smart = "broad")
        {
            try
            {
                bool gridClips;
                if (GridBarClips(sync, count, tick, smart, out gridClips)) return gridClips;
                int i;
                double li, offset, bj, lj;
                if (!BarsAt(sync, count, tick, out i, out li, out offset, out bj, out lj)) return false;
                // Before the first bar there is nothing to compare with.
                if (bj < 0) return false;
                double main;
                if (smart != "off" && OneOff(sync, i, count, smart == "broad", out main)) return false;
                return li > lj && offset >= lj;
            }
            catch (Exception ex) { ModLog.Warn("CueLead.BarClips", ex); return false; }
        }

        // A one-off bar is a single bar of another length between bars of the same length, the main bar, that carry
        // on before and after it (a 3/4 or 5/4 bar in a song in 4/4), and whose length is a whole number of the main
        // bar's beats, so a 7/8 bar in 4/4 is not one. Bar i is one of a one-off bar's bars when it is that bar or one
        // of the `count` bars after it, the bars whose sounds fall in or after it. Those bars' sounds play the main
        // bar's length ahead (count times it), keeping their spacing, instead of being squeezed or clipped to the odd
        // bar. Every bar's sounds are then still in order and none run into another bar's, because the shift is the
        // same for the whole stretch. `main` is the main bar's length in ticks.
        static bool OneOff(SyncTrack sync, int i, int count, bool broad, out double main)
        {
            main = 0;
            var bars = _bars;
            if (bars == null) return false;
            uint res = sync.Resolution > 0 ? sync.Resolution : 480;
            for (int k = i; k >= i - count && k >= 1; k--)
            {
                if (k + 2 >= bars.Count) continue;
                long m = (long) bars[k] - bars[k - 1];
                long odd = (long) bars[k + 1] - bars[k];
                if (odd == m || (long) bars[k + 2] - bars[k + 1] != m) continue;
                // The main bar carries on both sides: two bars before and after, where there are bars.
                if (k >= 2 && (long) bars[k - 1] - bars[k - 2] != m) continue;
                if (k + 3 < bars.Count && (long) bars[k + 3] - bars[k + 2] != m) continue;
                uint den = DenominatorAt(sync, bars[k - 1]);
                if (den == 0 || (4 * res) % den != 0) continue;
                // Strict: the odd bar has the main bar's denominator itself, without converting.
                if (!broad && DenominatorAt(sync, bars[k]) != den) continue;
                long beat = 4 * res / den;
                if (odd % beat != 0 || m % beat != 0) continue;
                main = m;
                return true;
            }
            return false;
        }

        // The time signature's denominator in force at a tick, 0 when there is none.
        static uint DenominatorAt(SyncTrack sync, uint tick)
        {
            uint den = 0;
            var ts = sync.TimeSignatures;
            for (int n = 0; ts != null && n < ts.Count; n++)
            {
                if (ts[n].Tick > tick) break;
                den = ts[n].Denominator;
            }
            return den;
        }

        // The bars before the first notes, cut again backwards from the bar the first notes are in (see BeatGrid.Recut), in ticks.
        static void RecutBars(SyncTrack sync, System.Collections.Generic.List<uint> bars, uint res)
        {
            try
            {
                double t0 = BeatGrid.FirstNote(sync);
                if (t0 <= 0 || bars.Count < 3) { BeatGrid.IntroLog(sync, "no first note found, the chart's own bars are kept for the Look-ahead."); return; }
                uint tk = TickAt(sync, t0);
                int k = -1;
                for (int i = 0; i < bars.Count; i++) { if (bars[i] <= tk) k = i; else break; }
                if (k < 0 || k + 2 >= bars.Count) return;
                if (tk + res >= bars[k + 1]) k++; // a pickup on the last beat belongs to the next bar
                if (k <= 0 || k + 1 >= bars.Count) { BeatGrid.IntroLog(sync, "the first notes are in the first bar, the Look-ahead's bars are kept."); return; }
                uint n = bars[k + 1] - bars[k];
                if (n < res * 2 || bars[k] - bars[0] > 2 * n) { BeatGrid.IntroLog(sync, "the Look-ahead's opening is longer than two bars, kept."); return; }
                var intro = new System.Collections.Generic.List<uint>();
                for (long s = (long) bars[k] - n; s >= bars[0]; s -= n) intro.Insert(0, (uint) s);
                if (intro.Count == 0 || intro[0] > bars[0]) intro.Insert(0, bars[0]);
                bars.RemoveRange(0, k);
                bars.InsertRange(0, intro);
                BeatGrid.IntroLog(sync, "the Look-ahead's " + k + " bars before the first notes are cut again in bars of " + (n / (double) res).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " quarter notes.");
            }
            catch (Exception ex) { ModLog.Warn("CueLead.RecutBars", ex); }
        }

        // Short bars are tallied: bars run together until they add up to at least three quarter notes, and
        // the run counts as one bar. A 7/16 bar and a 3/8 bar after it (13 sixteenths) are one bar of 13, so
        // a Look-ahead of a bar is never shorter than three quarter notes however small the bars get.
        // Everything is in ticks, which every denominator divides into.
        static System.Collections.Generic.List<uint> Tally(System.Collections.Generic.List<uint> bars, uint res)
        {
            var lines = new System.Collections.Generic.List<uint>();
            uint least = 3 * res;
            for (int k = 0; k < bars.Count; k++)
                if (lines.Count == 0 || bars[k] - lines[lines.Count - 1] >= least) lines.Add(bars[k]);
            if (lines.Count < 2) lines.Add(lines[0] + 4 * res);
            return lines;
        }

        // The time of a tick that may be before the first tick: carry on at the first tempo.
        static double TimeAt(SyncTrack sync, double tick, uint res)
        {
            if (tick >= 0) return sync.TickToTime((uint) Math.Round(tick));
            double perTick = (sync.TickToTime(res) - sync.TickToTime(0)) / res;
            return sync.TickToTime(0) + tick * perTick;
        }

        // The hit bar riser lasts as long as the lead in real time, kept to 10 ms steps so a song with
        // many tempo changes does not make a riser for each one.
        public static double RiserSeconds(double songLead, double speed)
        {
            return Math.Round(songLead / (speed > 0 ? speed : 1.0), 2);
        }

        // The first tick whose time is at or after `time`.
        internal static uint TickAt(SyncTrack sync, double time)
        {
            uint lo = 0, hi = Math.Max(sync.Resolution, 480u);
            while (hi < (1u << 30) && sync.TickToTime(hi) < time) hi *= 2;
            while (lo < hi)
            {
                uint mid = lo + (hi - lo) / 2;
                if (sync.TickToTime(mid) < time) lo = mid + 1; else hi = mid;
            }
            return lo;
        }
    }
}
