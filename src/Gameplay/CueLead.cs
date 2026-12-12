using System;
using YARG.Core.Chart;

namespace YargAccess
{
    // How far ahead of a note its sound plays: the Look-ahead and Drums Look-ahead settings.
    //
    // Each setting has a unit and a step (1 to 8). In milliseconds the step picks a fixed time. In a note
    // length (sixteenth, eighth, quarter, half) or in beats of the time signature, the step is how many of
    // those come before the note, counted back along the chart, so the lead follows tempo changes: a slow
    // passage gets more time and a fast one less. A note length is the same length in every time
    // signature. A beat is 1 / denominator of a whole note in the time signature in force at that point,
    // so it is an eighth note in 6/8 and a quarter note in 4/4, and it changes where the meter changes.
    public static class CueLead
    {
        public const int Steps = 8;
        public static readonly int[] MsSteps = { 150, 200, 250, 300, 350, 400, 500, 600 };
        public static readonly string[] Units = { "ms", "sixteenth", "eighth", "quarter", "half", "beat" };

        public static bool IsUnit(string id) { return Array.IndexOf(Units, id) >= 0; }

        public static string Unit(bool drums)
        {
            var d = drums ? ModSettings.DrumLookAheadUnit : ModSettings.LookAheadUnit;
            return d != null && IsUnit(d.Value) ? d.Value : "ms";
        }

        public static int Step(bool drums)
        {
            var d = drums ? ModSettings.DrumLookAhead : ModSettings.LookAhead;
            int n;
            return d != null && int.TryParse(d.Value, out n) && n >= 1 && n <= Steps ? n : (drums ? 2 : 4);
        }

        // Changes when either part of the setting changes: the sounds are scheduled again.
        public static string Key(bool drums) { return Unit(drums) + ":" + Step(drums); }

        // For the log, in English.
        public static string Describe(bool drums)
        {
            string unit = Unit(drums);
            int n = Step(drums);
            if (unit == "ms") return MsSteps[n - 1] + " ms";
            string name = unit == "beat" ? "beat" : unit + " note";
            return n + " " + name + (n == 1 ? "" : "s");
        }

        static int Division(string unit)
        {
            switch (unit)
            {
                case "sixteenth": return 16;
                case "eighth": return 8;
                case "quarter": return 4;
                case "half": return 2;
                default: return 0;
            }
        }

        // A lead in seconds where there is no chart to count along, such as the tutorials' practice
        // notes: milliseconds as they are, a note length or beats as at 120 beats per minute in 4/4.
        public static double NominalSeconds(bool drums)
        {
            string unit = Unit(drums);
            int n = Step(drums);
            if (unit == "ms") return MsSteps[n - 1] / 1000.0;
            int div = Division(unit);
            if (div == 0) div = 4;
            return n * (4.0 / div) * 0.5;
        }

        // Song seconds before the song time `time` at which its cue plays. The song speed scales a
        // time in milliseconds, which is real time; a note length or a beat is already song time.
        public static double Before(SyncTrack sync, bool drums, double time, double speed)
        {
            string unit = Unit(drums);
            if (unit == "ms" || sync == null) return NominalSeconds(drums) * speed;
            try
            {
                double res = sync.Resolution > 0 ? sync.Resolution : 480;
                uint at = TickAt(sync, time);
                double pos = at;
                int div = Division(unit);
                for (int i = 0, n = Step(drums); i < n; i++)
                    pos -= 4.0 * res / (div > 0 ? div : DenominatorBefore(sync, pos));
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

        // The riser sound is as long as the lead in real time; its length is kept to 10 ms steps so a
        // song with many tempo changes does not make a riser for every one.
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

        // The denominator of the time signature in force just before tick `pos`.
        static double DenominatorBefore(SyncTrack sync, double pos)
        {
            var ts = sync.TimeSignatures;
            double den = 4;
            if (ts == null || ts.Count == 0) return den;
            if (ts[0].Denominator > 0) den = ts[0].Denominator;
            foreach (var t in ts)
            {
                if (t.Tick >= pos) break;
                if (t.Denominator > 0) den = t.Denominator;
            }
            return den;
        }
    }
}
