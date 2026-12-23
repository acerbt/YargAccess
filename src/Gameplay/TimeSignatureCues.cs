using System;
using System.Collections.Generic;
using YARG.Core.Chart;
using YargAccess.Audio;
using YARG.Gameplay;

namespace YargAccess
{
    // Says each time signature change before it comes: a bar before ("7 4 time next bar"), or more bars
    // when one bar is under 1.5 s ("7 4 time in 2 bars"). A change to the same signature is not said. Off with Speech During Songs Off
    // or Announce Time Signatures off.
    public sealed class TimeSignatureCues
    {
        struct Change { public double At; public uint Numerator, Denominator; public int Bars; public int Dir; }

        const double Lead = 1.5; // seconds: about as long as the line takes to say

        readonly CueLayer _layer;
        GameManager _gm;
        List<Change> _changes;
        int _ci;
        double _lastTime = double.NaN;

        public TimeSignatureCues(CueLayer layer) { _layer = layer; }

        // The chime for a change in the Look-ahead's length: two notes rising when the bar gets longer, falling when shorter.
        int _up, _down;

        void FreeChimes()
        {
            if (_up != 0) { try { CuePlayer.Free(_up); } catch { } _up = 0; }
            if (_down != 0) { try { CuePlayer.Free(_down); } catch { } _down = 0; }
        }

        void Chime(int dir)
        {
            if (dir == 0 || !CuePlayer.Ready) return;
            var bank = _layer.Bank;
            if (!bank.EnsureLoaded()) return;
            if (_up == 0) _up = bank.LoadTick(Synth.Sequence(new[] { 523.25, 784.0 }, 0.09, 0.14, 0.2, 0.7));
            if (_down == 0) _down = bank.LoadTick(Synth.Sequence(new[] { 784.0, 523.25 }, 0.09, 0.14, 0.2, 0.7));
            bank.PlayTick(dir > 0 ? _up : _down, true, 0.8f);
        }

        public void Reset()
        {
            FreeChimes();
            _gm = null;
            _changes = null;
            _ci = 0;
            _lastTime = double.NaN;
        }

        public void Tick()
        {
            bool speak = _layer.Settings.TimeSignatureSpeech && _layer.Speaks && _layer.Settings.InSongSpeech != "off";
            bool chime = _layer.Settings.LookAheadChime && (_layer.Settings.LookAhead(false) == "bar" || _layer.Settings.LookAhead(true) == "bar");
            if (!speak && !chime) return;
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
                    {
                        if (chime) Chime(c.Dir);
                        if (speak)
                        {
                            bool brief = _layer.Settings.TimeSigBrief;
                            string line = brief
                                ? (c.Bars <= 1 ? Loc.F("{0} {1} next", c.Numerator, c.Denominator) : Loc.F("{0} {1} in {2}", c.Numerator, c.Denominator, c.Bars))
                                : (c.Bars <= 1 ? Loc.F("{0} {1} time next bar", c.Numerator, c.Denominator)
                                    : Loc.F("{0} {1} time in {2} bars", c.Numerator, c.Denominator, c.Bars));
                            Captions.Say(line, false, _layer);
                        }
                    }
                    _ci++;
                }
            }
            catch (NullReferenceException) { }
            catch (Exception ex) { ModLog.Warn("TimeSignatureSpeech.Tick", ex); }
        }

        // Whether the bar gets longer (1), shorter (-1) or stays as long (0): a Bar Look-ahead is that long.
        static int LengthDir(TimeSignatureChange prev, TimeSignatureChange cur)
        {
            if (prev.Numerator == 0 || prev.Denominator == 0 || cur.Numerator == 0 || cur.Denominator == 0) return 0;
            long a = (long) cur.Numerator * prev.Denominator, b = (long) prev.Numerator * cur.Denominator;
            return a > b ? 1 : a < b ? -1 : 0;
        }

        // A song with beat edits (the beat editor): the changes are where the edited bars change their number of beats, which is
        // what sets the length of a Bar Look-ahead, said with the chart's bottom number. A bar of 3 beats after 4, "3 4".
        static List<Change> PlanGrid(SyncTrack sync, BeatGrid.Bars g)
        {
            var list = new List<Change>();
            for (int k = 1; k < g.Starts.Count && k < g.Counts.Count; k++)
            {
                if (g.Counts[k] == g.Counts[k - 1]) continue;
                int idx = k - 1, bars = 1;
                while (g.Starts[k] - g.Starts[idx] < Lead && idx > 0 && g.Counts[idx - 1] == g.Counts[k - 1] && (list.Count == 0 || g.Starts[idx - 1] > list[list.Count - 1].At)) { idx--; bars++; }
                list.Add(new Change { At = g.Starts[idx], Numerator = (uint) g.Counts[k], Denominator = DenAt(sync, g.Starts[k]), Bars = bars,
                    Dir = g.Counts[k] > g.Counts[k - 1] ? 1 : -1 });
            }
            list.Sort((a, b) => a.At.CompareTo(b.At));
            return list;
        }

        static uint DenAt(SyncTrack sync, double time)
        {
            try
            {
                uint tick = CueLead.TickAt(sync, time);
                uint den = 4;
                var ts = sync.TimeSignatures;
                for (int n = 0; ts != null && n < ts.Count; n++)
                {
                    if (ts[n].Tick > tick) break;
                    if (ts[n].Denominator != 0) den = ts[n].Denominator;
                }
                return den;
            }
            catch { return 4; }
        }

        static List<Change> Plan(SyncTrack sync)
        {
            var edited = BeatGrid.BarsFor(sync);
            if (edited != null && edited.Starts.Count > 1) return PlanGrid(sync, edited);
            var list = new List<Change>();
            var ts = sync.TimeSignatures;
            if (ts == null) return list;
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
                while (tick >= prev.Tick + bar && (bars == 0 || cur.Time - sync.TickToTime(tick) < Lead))
                {
                    tick -= bar;
                    bars++;
                }
                if (bars == 0) { tick = prev.Tick; bars = 1; }
                list.Add(new Change { At = sync.TickToTime(tick), Numerator = cur.Numerator, Denominator = cur.Denominator, Bars = bars, Dir = LengthDir(prev, cur) });
            }
            list.Sort((a, b) => a.At.CompareTo(b.At));
            return list;
        }
    }
}
