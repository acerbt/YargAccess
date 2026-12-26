using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using MelonLoader;
using YARG.Core.Chart;
using YARG.Gameplay;
using YargAccess.Audio;

namespace YargAccess
{
    public sealed class BeatTickCues
    {
        struct Tk { public double Time; public int Slot; }

        readonly CueLayer _layer;
        GameManager _gm;
        List<Tk> _ticks;
        string _interval;
        string _sound;
        readonly int[] _handles = new int[Metronome.Slots];
        // The resonant wave's ringing clicks: one at a time in mono, four in poly, the oldest cut off.
        readonly Queue<int> _ringing = new Queue<int>();
        int _voices;
        int _bi;
        double _lastTime = double.NaN;
        double _endAt = -1, _endTry;

        public BeatTickCues(CueLayer layer) { _layer = layer; }

        // The times of the current song's ticks, for the cue check in the log (HighwayCues.TraceCues), or null before they are built.
        static List<double> _trace;
        public static List<double> TraceTimes() { return _trace; }

        public void Reset()
        {
            FreeSounds();
            _gm = null;
            _ticks = null;
            _bi = 0;
            _lastTime = double.NaN;
            _endAt = -1;
            _trace = null;
        }

        void FreeSounds()
        {
            for (int i = 0; i < _handles.Length; i++)
            {
                if (_handles[i] != 0) CuePlayer.Free(_handles[i]);
                _handles[i] = 0;
            }
            _sound = null;
            _ringing.Clear();
        }

        public void Tick()
        {
            if (!_layer.Settings.BeatTicks) return;
            if (!CuePlayer.Ready || !_layer.Bank.EnsureLoaded()) return;
            try
            {
                if (_gm == null)
                {
                    _ticks = null;
                    _gm = UnityEngine.Object.FindObjectOfType<GameManager>();
                    if (_gm == null) return;
                }
                if (_ticks != null && (_interval != _layer.Settings.BeatTickInterval || _sound != _layer.Settings.BeatTickSound)) _ticks = null;
                if (_ticks == null)
                {
                    var chart = _gm.Chart;
                    if (chart == null) return;
                    _interval = _layer.Settings.BeatTickInterval;
                    var metronome = LoadSounds(_layer.Settings.BeatTickSound);
                    _ticks = Build(chart.SyncTrack, _interval, SongSeconds(), metronome, _layer.Settings.SignatureFromLines);
                    _trace = new List<double>(_ticks.Count);
                    foreach (var tk in _ticks) _trace.Add(tk.Time);
                    _lastTime = double.NaN;
                }
                double now = GameplayContext.CueTime(_gm);
                if (double.IsNaN(_lastTime) || now < _lastTime - 0.05 || now > _lastTime + 0.5)
                {
                    _bi = 0;
                    while (_bi < _ticks.Count && _ticks[_bi].Time <= now) _bi++;
                }
                _lastTime = now;
                double stopAt = double.MaxValue;
                if (_layer.Settings.BeatStopAtEnd)
                {
                    if (_endAt <= 0 && Time.unscaledTime >= _endTry) { _endAt = LastNoteEnd(); _endTry = Time.unscaledTime + 1f; }
                    if (_endAt > 0) stopAt = _endAt + 0.001;
                }
                while (_bi < _ticks.Count && _ticks[_bi].Time <= now)
                {
                    var b = _ticks[_bi];
                    if (b.Time > now - 0.05 && b.Time <= stopAt)
                    {
                        while (_voices > 0 && _ringing.Count >= _voices) CuePlayer.Stop(_ringing.Dequeue());
                        int channel = _layer.Bank.PlayTick(_handles[b.Slot], b.Slot == 0, 0.8f);
                        if (_voices > 0 && channel != 0) _ringing.Enqueue(channel);
                    }
                    _bi++;
                }
            }
            catch (NullReferenceException) { }
            catch (Exception ex) { ModLog.Warn("BeatTicks.Tick", ex); }
        }

        // When the last note of the song ends: the hit time, or the release of a hold, of the latest note any player has. 0 until the
        // players' notes are loaded.
        double LastNoteEnd()
        {
            double end = 0;
            try
            {
                foreach (var bp in _gm.Players)
                {
                    if (bp == null) continue;
                    object notes = null;
                    for (var t = bp.GetType(); t != null && notes == null; t = t.BaseType)
                    {
                        var prop = t.GetProperty("Notes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                        if (prop != null) notes = prop.GetValue(bp, null);
                    }
                    var list = notes as System.Collections.IEnumerable;
                    if (list == null) continue;
                    foreach (var n in list)
                    {
                        if (n == null) continue;
                        double e = Num(n, "TotalTimeEnd");
                        if (e <= 0) e = Num(n, "TimeEnd");
                        if (e <= 0) e = Num(n, "Time");
                        if (e > end) end = e;
                    }
                }
            }
            catch (Exception ex) { ModLog.Warn("BeatTicks.LastNoteEnd", ex); }
            return end;
        }

        static double Num(object o, string name)
        {
            var t = o.GetType();
            var p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null) { var v = p.GetValue(o, null); if (v != null) return Convert.ToDouble(v); }
            var f = t.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (f != null) { var v = f.GetValue(o); if (v != null) return Convert.ToDouble(v); }
            return 0;
        }

        // The song's length in seconds, or a generous cap while the game does not know it yet: on the first
        // play it can read as zero for a moment, which would otherwise cut the ticks off a few seconds in.
        double SongSeconds()
        {
            try
            {
                double len = _gm.SongLength;
                return len >= 30.0 ? len : 7200.0;
            }
            catch { return 7200.0; }
        }

        // Makes the four sounds of the chosen metronome on this layer's device. A name with no file is the stock woodblock, and says so
        // once in the log, so a preset made on another computer still ticks.
        Metronome LoadSounds(string name)
        {
            FreeSounds();
            var m = MetronomeStore.Load(name);
            if (m == null)
            {
                ModLog.Warn("BeatTicks", "There is no beat tick sound named '" + name + "'; the woodblock is used instead.");
                m = Metronome.Woodblock();
            }
            for (int i = 0; i < Metronome.Slots; i++) _handles[i] = _layer.Bank.LoadTick(m.Render(i));
            _sound = name;
            _voices = m.Wave == "resonant" ? (m.Poly ? 4 : 1) : 0;
            return m;
        }

        // The ticks of a song. As the chart specifies: its own beat lines, one tick on each measure line and each strong one. By the
        // time signature (see Automatic for the third choice): one tick on every count of the signature's bottom number, so 7/8 has seven, but never slower than a quarter
        // note. Either way the metronome's pattern for the bar's time signature says which sound plays on each count, and a count
        // with a dash has no tick.
        static List<Tk> Build(SyncTrack sync, string interval, double length, Metronome metronome, bool countFromLines)
        {
            var list = new List<Tk>();
            if (interval == "auto")
            {
                try { Automatic(sync, length, list, metronome); }
                catch (Exception ex) { ModLog.Warn("BeatTicks.Automatic", ex); list.Clear(); }
                if (list.Count > 0) return list;
            }
            if (interval == "signature")
            {
                // A song with beat edits keeps its edited bars in this mode too, with the time signature's counts spread across them.
                var edited = BeatGrid.ForSync(sync);
                if (edited != null)
                {
                    try { FromGridSignature(sync, edited, length, list, metronome); }
                    catch (Exception ex) { ModLog.Warn("BeatTicks.FromGridSignature", ex); list.Clear(); }
                    if (list.Count > 0) return list;
                }
                try { BySignature(sync, length, list, metronome); }
                catch (Exception ex) { ModLog.Warn("BeatTicks.BySignature", ex); list.Clear(); }
            }
            if (list.Count == 0)
            {
                // A song with beat edits: a tick on each edited marker, counted from each bar line.
                var grid = BeatGrid.ForSync(sync);
                if (grid != null) { FromGrid(sync, grid, list, metronome); return list; }
                var ts = sync.TimeSignatures;
                int ti = 0, count = 0;
                // The chart's own bar lines and strong beats, carried on by the time signature if its beat track ends before the music.
                var own = BeatGrid.Own(sync, length);
                // Beats in each bar by the lines, for counting from them: this bar's markers run to the next bar line.
                var inBar = new int[own.Count];
                for (int a = 0; a < own.Count; )
                {
                    int z = a + 1;
                    while (z < own.Count && !own[z].Bar) z++;
                    for (int q = a; q < z; q++) inBar[q] = z - a;
                    a = z;
                }
                for (int oi = 0; oi < own.Count; oi++)
                {
                    var b = own[oi];
                    count = b.Bar ? 0 : count + 1;
                    uint btick = CueLead.TickAt(sync, b.Time);
                    while (ts != null && ti + 1 < ts.Count && ts[ti + 1].Tick <= btick) ti++;
                    int num = 4, den = 4;
                    if (ts != null && ts.Count > 0)
                    {
                        num = ts[ti].Numerator == 0 ? 4 : (int) ts[ti].Numerator;
                        den = ts[ti].Denominator == 0 ? 4 : (int) ts[ti].Denominator;
                    }
                    // The time signature's top number from the chart's own time signatures, or from the number of beats in the bar by the
                    // lines (see Time Signature Source). Each falls back to the other when it has nothing to go on.
                    bool noSignature = ts == null || ts.Count == 0 || ts[ti].Numerator == 0;
                    if ((countFromLines && inBar[oi] >= 2) || noSignature) num = Math.Max(1, inBar[oi]);
                    int slot = metronome.SlotAt(num, den, count);
                    if (slot >= 0) list.Add(new Tk { Time = b.Time, Slot = slot });
                }
            }
            return list;
        }

        // Automatic: Time signature based, with the speed and the bar lines worked out from the chart, as a Bar Look-ahead
        // follows them. Where the chart's bar lines run at half or double the tempo map's speed the counts do too, and a bar line
        // that fits its signature but not the signature's own count of bars starts a bar. Other bar lines (short bars the
        // Look-ahead joins into one) are left aside. A song with beat edits ticks on its markers, and only splits them where
        // there are fewer than the signature's counts and they divide evenly (6/8 marked in two).
        static void Automatic(SyncTrack sync, double length, List<Tk> list, Metronome metronome)
        {
            var ts = sync.TimeSignatures;
            var grid = BeatGrid.ForSync(sync);
            if (grid != null) { AutomaticEdited(sync, grid, list, metronome); return; }
            if (ts == null || ts.Count == 0) return;
            uint res = sync.Resolution > 0 ? sync.Resolution : 480;
            var sigs = new List<BeatFix.Signature>();
            foreach (var s in ts) sigs.Add(new BeatFix.Signature { Tick = s.Tick, Num = (int) s.Numerator, Den = (int) s.Denominator });

            var lines = new List<uint>();
            double pace = 1.0;
            string source = AccessSettings.Current.BarLineSource;
            if (!(source == "signature" || (source == "auto" && ListenRepeat.LinesDisagree(sync))))
            {
                var own = BeatGrid.Own(sync, length);
                var starts = new List<uint>();
                var markers = new List<int>();
                for (int a = 0; a < own.Count; )
                {
                    int z = a + 1;
                    while (z < own.Count && !own[z].Bar) z++;
                    starts.Add(CueLead.TickAt(sync, own[a].Time));
                    markers.Add(z - a);
                    a = z;
                }
                if (BeatGrid.DoubleTime(sync)) pace = 0.5;
                else
                {
                    // Bar lines two signature bars apart with a marker every other count: the tempo map runs at double speed.
                    int doubled = 0, ti = 0;
                    for (int i = 0; i + 1 < starts.Count; i++)
                    {
                        while (ti + 1 < sigs.Count && sigs[ti + 1].Tick <= starts[i]) ti++;
                        long bar = ListenRepeat.BarLength((uint) sigs[ti].Num, (uint) sigs[ti].Den, res);
                        if (markers[i] == sigs[ti].Num && Math.Abs((long) starts[i + 1] - starts[i] - 2 * bar) <= res / 8) doubled++;
                    }
                    if (doubled >= 8 && doubled >= 0.7 * (starts.Count - 1)) pace = 2.0;
                }
                int t = 0;
                for (int i = 0; i + 1 < starts.Count; i++)
                {
                    while (t + 1 < sigs.Count && sigs[t + 1].Tick <= starts[i]) t++;
                    double bar = ListenRepeat.BarLength((uint) sigs[t].Num, (uint) sigs[t].Den, res) * pace;
                    if (Math.Abs(starts[i + 1] - (double) starts[i] - bar) <= res / 8.0) lines.Add(starts[i]);
                }
            }

            uint end = CueLead.TickAt(sync, Math.Min(length, 7200.0) + 2.0);
            foreach (var c in BeatFix.Counts(sigs, res, pace, lines, end))
            {
                int slot = metronome.SlotAt(c.Num, c.Den, c.At);
                if (slot >= 0) list.Add(new Tk { Time = sync.TickToTime(c.Tick), Slot = slot });
            }
        }

        static void AutomaticEdited(SyncTrack sync, List<BeatGrid.Mark> grid, List<Tk> list, Metronome metronome)
        {
            var ts = sync.TimeSignatures;
            uint res = sync.Resolution > 0 ? sync.Resolution : 480;
            double pace = BeatGrid.DoubleTime(sync) ? 0.5 : 1.0;
            int ti = 0, first = 0;
            while (first < grid.Count)
            {
                int to = first + 1;
                while (to < grid.Count && !grid[to].Bar) to++;
                int n = to - first;
                uint tick = CueLead.TickAt(sync, grid[first].Time);
                while (ts != null && ti + 1 < ts.Count && ts[ti + 1].Tick <= tick) ti++;
                bool signed = ts != null && ts.Count > 0 && ts[ti].Numerator != 0;
                int num = signed ? (int) ts[ti].Numerator : n;
                int den = signed && ts[ti].Denominator != 0 ? (int) ts[ti].Denominator : 4;
                bool split = den >= 8 && to < grid.Count && n < num && num % n == 0;
                if (split)
                {
                    uint end = CueLead.TickAt(sync, grid[to].Time);
                    // Only a bar of the signature's own length: an odd-length one keeps its markers.
                    split = Math.Abs((double) end - tick - ListenRepeat.BarLength((uint) num, (uint) den, res) * pace) <= res / 8.0;
                    for (int j = 0; split && j < num; j++)
                    {
                        int slot = metronome.SlotAt(num, den, j);
                        if (slot >= 0) list.Add(new Tk { Time = sync.TickToTime((uint) Math.Round(tick + (end - tick) * (double) j / num)), Slot = slot });
                    }
                }
                if (!split)
                    for (int k = first; k < to; k++)
                    {
                        int slot = metronome.SlotAt(n, den, k - first);
                        if (slot >= 0) list.Add(new Tk { Time = grid[k].Time, Slot = slot });
                    }
                first = to;
            }
        }

        // The edited grid's markers: the number of beats in a bar stands in for the time signature's top number, its bottom number is
        // the chart's at that place.
        static void FromGrid(SyncTrack sync, List<BeatGrid.Mark> grid, List<Tk> list, Metronome metronome)
        {
            var ts = sync.TimeSignatures;
            int ti = 0, first = 0;
            while (first < grid.Count)
            {
                int to = first + 1;
                while (to < grid.Count && !grid[to].Bar) to++;
                uint tick = CueLead.TickAt(sync, grid[first].Time);
                while (ts != null && ti + 1 < ts.Count && ts[ti + 1].Tick <= tick) ti++;
                int den = ts != null && ts.Count > 0 && ts[ti].Denominator != 0 ? (int) ts[ti].Denominator : 4;
                for (int k = first; k < to; k++)
                {
                    int slot = metronome.SlotAt(to - first, den, k - first);
                    if (slot >= 0) list.Add(new Tk { Time = grid[k].Time, Slot = slot });
                }
                first = to;
            }
        }

        // By the time signature, on an edited song. Each edited bar keeps its markers as its counts; where the chart's own bars in that
        // time signature have fewer markers than the signature has counts (6/8 with two beat markers), each marker is split evenly into
        // as many counts as it takes, so the sounds still fall at the signature's subdivision but on the edited bar's real timing.
        static void FromGridSignature(SyncTrack sync, List<BeatGrid.Mark> grid, double length, List<Tk> list, Metronome metronome)
        {
            var ts = sync.TimeSignatures;
            if (ts == null || ts.Count == 0) return;
            var own = BeatGrid.Own(sync, length);
            var typical = new int[ts.Count];
            var seen = new Dictionary<int, int>[ts.Count];
            for (int a = 0; a < own.Count; )
            {
                int b = a + 1;
                while (b < own.Count && !own[b].Bar) b++;
                uint tk = CueLead.TickAt(sync, own[a].Time);
                int t = 0;
                while (t + 1 < ts.Count && ts[t + 1].Tick <= tk) t++;
                if (seen[t] == null) seen[t] = new Dictionary<int, int>();
                int c = b - a, n;
                seen[t].TryGetValue(c, out n);
                seen[t][c] = n + 1;
                a = b;
            }
            for (int t = 0; t < ts.Count; t++)
            {
                int best = 0, bestN = 0;
                if (seen[t] != null) foreach (var kv in seen[t]) if (kv.Value > bestN) { best = kv.Key; bestN = kv.Value; }
                typical[t] = best;
            }
            int ti = 0, first = 0;
            while (first < grid.Count)
            {
                int to = first + 1;
                while (to < grid.Count && !grid[to].Bar) to++;
                uint tick = CueLead.TickAt(sync, grid[first].Time);
                while (ti + 1 < ts.Count && ts[ti + 1].Tick <= tick) ti++;
                int num = ts[ti].Numerator == 0 ? 4 : (int) ts[ti].Numerator;
                int den = ts[ti].Denominator == 0 ? 4 : (int) ts[ti].Denominator;
                int split = typical[ti] > 0 ? Math.Max(1, (int) Math.Round(num / (double) typical[ti])) : 1;
                int n = to - first;
                for (int k = first; k < to; k++)
                {
                    double gap = k + 1 < grid.Count ? grid[k + 1].Time - grid[k].Time : (k > 0 ? grid[k].Time - grid[k - 1].Time : 0.5);
                    for (int j = 0; j < split; j++)
                    {
                        int slot = metronome.SlotAt(n * split, den, (k - first) * split + j);
                        if (slot >= 0) list.Add(new Tk { Time = grid[k].Time + gap * j / split, Slot = slot });
                    }
                }
                first = to;
            }
        }

        static void BySignature(SyncTrack sync, double length, List<Tk> list, Metronome metronome)
        {
            var ts = sync.TimeSignatures;
            if (ts == null || ts.Count == 0) return;
            double res = sync.Resolution > 0 ? sync.Resolution : 480;
            for (int i = 0; i < ts.Count; i++)
            {
                int num = ts[i].Numerator == 0 ? 4 : (int) ts[i].Numerator, den = ts[i].Denominator == 0 ? 4 : (int) ts[i].Denominator;
                double barLen = Math.Max(1.0, 4.0 * res * num / den);
                double step = Math.Max(1.0, Math.Min(res, 4.0 * res / den));
                double end = i + 1 < ts.Count ? ts[i + 1].Tick : double.MaxValue;
                for (long k = 0; list.Count < 400000; k++)
                {
                    double at = ts[i].Tick + k * step;
                    if (at >= end - 0.5) break;
                    double time = sync.TickToTime((uint) Math.Round(at));
                    if (time > length + 2.0) return;
                    double into = (k * step) % barLen;
                    int count = barLen - into < 0.5 ? 0 : (int) Math.Round(into / step);
                    int slot = metronome.SlotAt(num, den, count);
                    if (slot >= 0) list.Add(new Tk { Time = time, Slot = slot });
                }
            }
        }
    }
}
