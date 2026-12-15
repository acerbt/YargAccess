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

        static string Value(bool drums)
        {
            var d = drums ? ModSettings.DrumLookAhead : ModSettings.LookAhead;
            return d != null ? d.Value : null;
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
        public static bool IsBar(bool drums) { return IsBarValue(Value(drums)); }

        // The note value, "eighth" when the setting is in milliseconds.
        public static string Note(bool drums)
        {
            string v = Value(drums);
            return Division(v) > 0 ? v : "eighth";
        }

        // The multiplier: 1 to 8, 1 when the setting is missing or out of range.
        public static int Count(bool drums)
        {
            var d = drums ? ModSettings.DrumLookAheadCount : ModSettings.LookAheadCount;
            int n;
            return d != null && int.TryParse(d.Value, out n) && n >= 1 && n <= 8 ? n : 1;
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
            if (IsBar(drums)) return sync == null ? NominalSeconds(drums) : BarBefore(sync, drums, Count(drums), time);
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
        // A longer bar is squeezed only when its notes do not fit: if the last of them sits earlier in the bar
        // than the bar before it is long, the sounds keep their spacing there too (see Plan).
        // A "bar" here is a tallied run of short bars (see Tally).
        static SyncTrack _barSync;
        static System.Collections.Generic.List<uint> _bars;

        // For each bar (by its start tick), how far into it the last note of the part being scheduled falls, in
        // ticks; one for the guitar side and one for drums. Without a plan, a longer bar is always squeezed.
        static SyncTrack _planSync;
        static readonly System.Collections.Generic.Dictionary<uint, double>[] _plans = new System.Collections.Generic.Dictionary<uint, double>[2];

        // Called with every note time of a part just before its cues are worked out, so Bar Look-ahead can tell
        // which longer bars have notes that do not fit in the bar before and which do not need squeezing.
        public static void Plan(SyncTrack sync, bool drums, System.Collections.Generic.IEnumerable<double> times)
        {
            int slot = drums ? 1 : 0;
            try
            {
                if (!ReferenceEquals(sync, _planSync)) { _planSync = sync; _plans[0] = _plans[1] = null; }
                _plans[slot] = null;
                if (sync == null || !IsBar(drums) || times == null) return;
                var plan = new System.Collections.Generic.Dictionary<uint, double>();
                int count = Count(drums);
                foreach (var time in times)
                {
                    double li, offset, bj, lj;
                    uint at = TickAt(sync, time);
                    if (!BarsAt(sync, count, at, out li, out offset, out bj, out lj)) continue;
                    uint key = (uint) Math.Round(at - offset);
                    double seen;
                    if (!plan.TryGetValue(key, out seen) || offset > seen) plan[key] = offset;
                }
                _plans[slot] = plan;
            }
            catch (Exception ex) { ModLog.Warn("CueLead.Plan", ex); _plans[slot] = null; }
        }

        // Whether the sounds of the bar a tick falls in, longer than the bar `count` bars before, still fit in
        // that bar at their own spacing: the part's last note in the bar (or this tick, if it is later) falls
        // before the end of the shorter bar. Without a plan for this song, nothing is known and it is squeezed.
        static bool FitsUnsqueezed(SyncTrack sync, bool drums, uint bar, double offset, double shorter)
        {
            var plan = ReferenceEquals(sync, _planSync) ? _plans[drums ? 1 : 0] : null;
            if (plan == null) return false;
            double last;
            if (!plan.TryGetValue(bar, out last)) last = 0;
            return Math.Max(last, offset) < shorter;
        }

        // The tallied bar a tick falls in, its length, the tick's offset into it, and the bar `count` bars before
        // (its start and length; before the first bar it carries on at the first bar's length).
        static bool BarsAt(SyncTrack sync, int count, uint at, out double li, out double offset, out double bj, out double lj)
        {
            uint res = sync.Resolution > 0 ? sync.Resolution : 480;
            if (!ReferenceEquals(sync, _barSync) || _bars == null || at + res >= _bars[_bars.Count - 1])
            {
                _bars = Tally(ListenRepeat.BarTicks(sync, 0, at + res * 400, 1), res);
                _barSync = sync;
            }
            int i = ListenRepeat.BarOf(_bars, at);
            li = offset = bj = lj = 0;
            if (i + 1 >= _bars.Count) return false;
            li = _bars[i + 1] - _bars[i];
            offset = at - (double) _bars[i];
            int j = i - count;
            if (j >= 0) { bj = _bars[j]; lj = _bars[j + 1] - _bars[j]; }
            else { lj = _bars[1] - _bars[0]; bj = _bars[0] + j * lj; }
            return true;
        }

        // Related bars: two bars of different lengths that are both a whole number of half notes long, such as
        // 4/4 and 6/4. With Fixed Lead In Related Meters, a bar that is related to the bar before it is cued
        // four beats ahead per bar of Look-ahead, whatever the lengths, so nothing is squeezed or taken out.
        static bool Related(double li, double lj, uint res)
        {
            long whole = 2L * res;
            return li != lj && li > 0 && lj > 0 && ((long) li) % whole == 0 && ((long) lj) % whole == 0;
        }

        static double BarBefore(SyncTrack sync, bool drums, int count, double time)
        {
            try
            {
                uint res = sync.Resolution > 0 ? sync.Resolution : 480;
                uint at = TickAt(sync, time);
                double li, offset, bj, lj;
                if (!BarsAt(sync, count, at, out li, out offset, out bj, out lj)) return 2.0 * count;
                if (ModSettings.FixedRelatedMeters && Related(li, lj, res))
                    return Math.Max(0.0, sync.TickToTime(at) - TimeAt(sync, at - 4.0 * res * count, res));
                // A longer bar's sounds are squeezed to fit, or with Clip kept at their spacing (the notes that
                // do not fit are taken out of the chart, see BarClips).
                bool keep = li <= lj || ModSettings.ClipLargerBars || FitsUnsqueezed(sync, drums, (uint) Math.Round(at - offset), offset, lj);
                double cue = bj + (keep ? offset : offset * lj / li);
                return Math.Max(0.0, sync.TickToTime(at) - TimeAt(sync, cue, res));
            }
            catch (Exception ex)
            {
                ModLog.Warn("CueLead.BarBefore", ex);
                return 2.0 * count;
            }
        }

        // With Clip: whether the note at `tick` does not fit, because its bar is longer than the bar `count`
        // bars before and the note falls past the end of that bar.
        public static bool BarClips(SyncTrack sync, int count, uint tick, bool fixedRelated)
        {
            try
            {
                double li, offset, bj, lj;
                if (!BarsAt(sync, count, tick, out li, out offset, out bj, out lj)) return false;
                uint res = sync.Resolution > 0 ? sync.Resolution : 480;
                // Before the first bar there is nothing to compare with.
                if (bj < 0) return false;
                if (fixedRelated && Related(li, lj, res)) return false;
                return li > lj && offset >= lj;
            }
            catch (Exception ex) { ModLog.Warn("CueLead.BarClips", ex); return false; }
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
