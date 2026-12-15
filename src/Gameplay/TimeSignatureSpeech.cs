using System;
using System.Collections.Generic;
using YARG.Core.Chart;
using YARG.Gameplay;

namespace YargAccess
{
    // Says each time signature change before it comes: a bar before ("7 4 time next bar"), or more bars
    // when one bar is under 1.5 s ("7 4 time in 2 bars"). Quick says "7 4 next" or "7 4 in 2", a second ahead. A change to the same signature is not said. Off with Speech During Songs Off
    // or Announce Time Signatures off.
    public static class TimeSignatureSpeech
    {
        struct Change { public double At; public uint Numerator, Denominator; public int Bars; public bool Quick; }

        // Seconds ahead: about as long as the line takes to say, so the quick line is said a little later.
        const double Lead = 1.5, QuickLead = 1.0;

        static GameManager _gm;
        static List<Change> _changes;
        static int _ci;
        static double _lastTime = double.NaN;

        public static void Reset()
        {
            _gm = null;
            _changes = null;
            _ci = 0;
            _lastTime = double.NaN;
        }

        public static void Tick()
        {
            if (ModSettings.TimeSignatureSpeech == null || !ModSettings.TimeSignatureSpeech.Value) return;
            if (ModSettings.InSongSpeech != null && ModSettings.InSongSpeech.Value == "off") return;
            try
            {
                if (_gm == null)
                {
                    _changes = null;
                    _gm = UnityEngine.Object.FindObjectOfType<GameManager>();
                    if (_gm == null) return;
                }
                if (_changes == null)
                {
                    var chart = _gm.Chart;
                    if (chart == null) return;
                    _changes = Plan(chart.SyncTrack);
                    _lastTime = double.NaN;
                }
                double now = GameplayContext.CueTime(_gm);
                // A seek (practice restart, replay jump) or the first frame: skip what is behind.
                if (double.IsNaN(_lastTime) || now < _lastTime - 0.05 || now > _lastTime + 0.5)
                {
                    _ci = 0;
                    while (_ci < _changes.Count && _changes[_ci].At <= now) _ci++;
                }
                _lastTime = now;
                while (_ci < _changes.Count && _changes[_ci].At <= now)
                {
                    var c = _changes[_ci];
                    if (c.At > now - 0.25)
                        Captions.Say(c.Quick
                            ? (c.Bars <= 1 ? Loc.F("{0} {1} next", c.Numerator, c.Denominator) : Loc.F("{0} {1} in {2}", c.Numerator, c.Denominator, c.Bars))
                            : (c.Bars <= 1 ? Loc.F("{0} {1} time next bar", c.Numerator, c.Denominator)
                                : Loc.F("{0} {1} time in {2} bars", c.Numerator, c.Denominator, c.Bars)), false);
                    _ci++;
                }
            }
            catch (NullReferenceException) { }
            catch (Exception ex) { ModLog.Warn("TimeSignatureSpeech.Tick", ex); }
        }

        static List<Change> Plan(SyncTrack sync)
        {
            var list = new List<Change>();
            var ts = sync.TimeSignatures;
            if (ts == null) return list;
            bool quick = ModSettings.TimeSignatureQuick;
            double lead = quick ? QuickLead : Lead;
            uint res = sync.Resolution > 0 ? sync.Resolution : 480;
            for (int i = 1; i < ts.Count; i++)
            {
                var prev = ts[i - 1];
                var cur = ts[i];
                if (cur.Numerator == prev.Numerator && cur.Denominator == prev.Denominator) continue;
                // One bar of the old signature before the change, by ticks. YARG's measure lines can't be
                // used: Tom Sawyer has one half way through each 5/8 bar, which left 0.45 s to say it.
                uint bar = prev.Numerator == 0 || prev.Denominator == 0 ? 4 * res
                    : (uint) Math.Round(4.0 * res * prev.Numerator / prev.Denominator);
                // Fast short bars (a 5/8 bar can be under half a second) leave no time to say it, so it
                // goes back whole bars until it is at least 1.5 s ahead, but not before the old signature
                // starts.
                uint tick = cur.Tick;
                int bars = 0;
                while (tick >= prev.Tick + bar && (bars == 0 || cur.Time - sync.TickToTime(tick) < lead))
                {
                    tick -= bar;
                    bars++;
                }
                if (bars == 0) { tick = prev.Tick; bars = 1; }
                list.Add(new Change { At = sync.TickToTime(tick), Numerator = cur.Numerator, Denominator = cur.Denominator, Bars = bars, Quick = quick });
            }
            list.Sort((a, b) => a.At.CompareTo(b.At));
            return list;
        }
    }
}
