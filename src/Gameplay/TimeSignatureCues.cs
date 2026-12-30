using System;
using System.Collections.Generic;
using YARG.Core.Chart;
using YARG.Gameplay;

namespace YargAccess
{
    // Says each time signature change before it comes: a bar before ("7 4 time next bar"), or more bars
    // when one bar is under 1.5 s ("7 4 time in 2 bars"). A change to the same signature is not said. Off with Speech During Songs Off
    // or Announce Time Signatures off.
    public sealed class TimeSignatureCues
    {
        struct Change { public double At; public uint Numerator, Denominator; public int Bars; }

        const double Lead = 1.5; // seconds: about as long as the line takes to say

        readonly CueLayer _layer;
        GameManager _gm;
        List<Change> _changes;
        int _ci;
        double _lastTime = double.NaN;

        public TimeSignatureCues(CueLayer layer) { _layer = layer; }

        public void Reset()
        {
            _gm = null;
            _changes = null;
            _ci = 0;
            _lastTime = double.NaN;
        }

        public void Tick()
        {
            if (!_layer.Settings.TimeSignatureSpeech) return;
            if (!_layer.Speaks || _layer.Settings.InSongSpeech == "off") return;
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
                        string line = _layer.Settings.TimeSigBrief
                            ? (c.Bars <= 1 ? Loc.F("{0} {1} next", c.Numerator, c.Denominator) : Loc.F("{0} {1} in {2}", c.Numerator, c.Denominator, c.Bars))
                            : (c.Bars <= 1 ? Loc.F("{0} {1} time next bar", c.Numerator, c.Denominator)
                                : Loc.F("{0} {1} time in {2} bars", c.Numerator, c.Denominator, c.Bars));
                        Captions.Say(line, false, _layer);
                    }
                    _ci++;
                }
            }
            catch (NullReferenceException) { }
            catch (Exception ex) { ModLog.Warn("TimeSignatureSpeech.Tick", ex); }
        }

        // A song with beat edits (the beat editor): the changes are where the edited bars change their signature, which is
        // what sets the length of a Bar Look-ahead, said with the chart's bottom number. A bar of 3 beats after 4, "3 4".
        static List<Change> PlanGrid(SyncTrack sync, BeatGrid.Bars g)
        {
            var list = new List<Change>();
            // Each bar's signature first: a change is a different signature, not just a different number of markers, so that
            // the short last bar of a set stretch isn't announced as the signature already playing.
            var sigs = BeatOverrides.Sigs(SongKey.CurrentHash());
            var look = BeatOverrides.Layers(SongKey.CurrentHash(), true);
            var nums = new List<uint>();
            var dens = new List<uint>();
            for (int k = 0; k < g.Starts.Count && k < g.Counts.Count; k++)
            {
                // A signature set in the beat editor is announced as set, not as the chart's note with the bar's count.
                int num, den;
                bool given = BeatFix.Effective(sigs, BeatGrid.Ms(g.Starts[k]), out num, out den);
                if (look != null)
                    foreach (var l in look)
                        if (BeatFix.InLayer(new[] { l }, BeatGrid.Ms(g.Starts[k]))) { num = l.Num; den = l.Den; given = true; }
                nums.Add(given ? (uint) num : (uint) g.Counts[k]);
                dens.Add(given ? (uint) den : DenAt(sync, g.Starts[k]));
            }
            for (int k = 1; k < nums.Count; k++)
            {
                if (nums[k] == nums[k - 1] && dens[k] == dens[k - 1]) continue;
                int idx = k - 1, bars = 1;
                while (g.Starts[k] - g.Starts[idx] < Lead && idx > 0 && nums[idx - 1] == nums[k - 1] && dens[idx - 1] == dens[k - 1] && (list.Count == 0 || g.Starts[idx - 1] > list[list.Count - 1].At)) { idx--; bars++; }
                list.Add(new Change { At = g.Starts[idx], Numerator = nums[k], Denominator = dens[k], Bars = bars });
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
                list.Add(new Change { At = sync.TickToTime(tick), Numerator = cur.Numerator, Denominator = cur.Denominator, Bars = bars });
            }
            list.Sort((a, b) => a.At.CompareTo(b.At));
            return list;
        }
    }
}
