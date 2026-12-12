using System;
using YARG.Core.Chart;

namespace YargAccess
{
    // How far ahead of a note its sound plays: Look-ahead, or Drums Look-ahead for drums and vocal
    // percussion, a count (1 to 8) of a sixteenth, eighth or quarter note. It is measured back from each
    // note along the chart's tempo map, so it follows tempo changes: more time in a slow passage, less in a
    // fast one.
    public static class CueLead
    {
        public static string Note(bool drums)
        {
            var d = drums ? ModSettings.DrumLookAhead : ModSettings.LookAhead;
            return d != null && Division(d.Value) > 0 ? d.Value : "eighth";
        }

        // How many of the note value: 1 to 8, 1 when the setting is missing or out of range.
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
        public static string Key(bool drums) { return Count(drums) + " " + Note(drums); }

        // For the log, in English.
        public static string Describe(bool drums)
        {
            int n = Count(drums);
            return n == 1 ? Note(drums) + " note" : n + " " + Note(drums) + " notes";
        }

        // A lead in seconds where there is no chart to follow, such as the tutorials' practice notes:
        // the look-ahead at 120 beats per minute.
        public static double NominalSeconds(bool drums) { return Count(drums) * 2.0 / Division(Note(drums)); }

        // Song seconds before song time `time` at which its sound plays. A note value is song time, so
        // a slowed song stretches it.
        public static double Before(SyncTrack sync, bool drums, double time, double speed)
        {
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

        // The hit bar riser lasts as long as the lead in real time, kept to 10 ms steps so a song with
        // many tempo changes does not make a riser for each one.
        public static double RiserSeconds(double songLead, double speed)
        {
            return Math.Round(songLead / (speed > 0 ? speed : 1.0), 2);
        }

        // The first tick whose time is at or after `time`.
        static uint TickAt(SyncTrack sync, double time)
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
