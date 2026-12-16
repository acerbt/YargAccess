using System;
using System.Collections.Generic;
using MelonLoader;
using YARG.Core.Chart;
using YARG.Gameplay;
using YargAccess.Audio;

namespace YargAccess
{
    public static class BeatTicks
    {
        struct Tk { public double Time; public int Letter; }

        static GameManager _gm;
        static List<Tk> _ticks;
        static bool _bySignature;
        static int _generation = -1;
        static int _bi;
        static double _lastTime = double.NaN;

        public static void Reset()
        {
            _gm = null;
            _ticks = null;
            _generation = -1;
            _bi = 0;
            _lastTime = double.NaN;
        }

        public static void Tick()
        {
            if (ModSettings.BeatTicks == null || !ModSettings.BeatTicks.Value) return;
            if (!CuePlayer.Ready || !CueBank.EnsureLoaded()) return;
            try
            {
                if (_gm == null)
                {
                    _ticks = null;
                    _gm = UnityEngine.Object.FindObjectOfType<GameManager>();
                    if (_gm == null) return;
                }
                if (_ticks != null && (_bySignature != ModSettings.BeatBySignature || _generation != CueBank.Generation)) _ticks = null;
                if (_ticks == null)
                {
                    var chart = _gm.Chart;
                    if (chart == null) return;
                    _bySignature = ModSettings.BeatBySignature;
                    _generation = CueBank.Generation;
                    _ticks = Build(chart.SyncTrack, _bySignature, SongSeconds());
                    _lastTime = double.NaN;
                }
                double now = GameplayContext.CueTime(_gm);
                if (double.IsNaN(_lastTime) || now < _lastTime - 0.05 || now > _lastTime + 0.5)
                {
                    _bi = 0;
                    while (_bi < _ticks.Count && _ticks[_bi].Time <= now) _bi++;
                }
                _lastTime = now;
                while (_bi < _ticks.Count && _ticks[_bi].Time <= now)
                {
                    var b = _ticks[_bi];
                    if (b.Time > now - 0.05 && b.Letter >= 0) BeatSound.Play(b.Letter, 0.8f);
                    _bi++;
                }
            }
            catch (NullReferenceException) { }
            catch (Exception ex) { ModLog.Warn("BeatTicks.Tick", ex); }
        }

        // The song's length in seconds, or a generous cap while the game does not know it yet: on the first
        // play it can read as zero for a moment, which would otherwise cut the ticks off a few seconds in.
        static double SongSeconds()
        {
            try
            {
                double len = _gm.SongLength;
                return len >= 30.0 ? len : 7200.0;
            }
            catch { return 7200.0; }
        }

        // The ticks of a song. As the chart specifies: its own beat lines, a bar sound on each measure line and a
        // beat sound on each strong one. By the time signature: one tick on every count of the signature's bottom
        // number, so 7/8 has seven, but never slower than a quarter note; which of the four ticks plays on each
        // count comes from the signature's beat pattern and its multiplier (see BeatSound).
        static List<Tk> Build(SyncTrack sync, bool bySignature, double length)
        {
            var list = new List<Tk>();
            if (bySignature)
            {
                try { BySignature(sync, length, list); }
                catch (Exception ex) { ModLog.Warn("BeatTicks.BySignature", ex); list.Clear(); }
            }
            if (list.Count == 0)
            {
                foreach (var b in sync.Beatlines)
                {
                    if (b.Type == BeatlineType.Measure) list.Add(new Tk { Time = b.Time, Letter = 0 });
                    else if (b.Type == BeatlineType.Strong) list.Add(new Tk { Time = b.Time, Letter = 1 });
                }
            }
            return list;
        }

        static void BySignature(SyncTrack sync, double length, List<Tk> list)
        {
            var ts = sync.TimeSignatures;
            if (ts == null || ts.Count == 0) return;
            var profile = BeatSound.Current;
            double res = sync.Resolution > 0 ? sync.Resolution : 480;
            for (int i = 0; i < ts.Count; i++)
            {
                int num = ts[i].Numerator == 0 ? 4 : (int) ts[i].Numerator, den = ts[i].Denominator == 0 ? 4 : (int) ts[i].Denominator;
                double barLen = Math.Max(1.0, 4.0 * res * num / den);
                double step = Math.Max(1.0, Math.Min(res, 4.0 * res / den));
                // The pattern's multiplier: 2x puts two ticks where there was one, 1/2x one in every two.
                step = Math.Max(1.0, step / BeatSound.MultiplierFor(profile, num, den));
                double end = i + 1 < ts.Count ? ts[i + 1].Tick : double.MaxValue;
                // Each bar starts the pattern again, and so does each new time signature.
                for (long bar = 0; list.Count < 400000; bar++)
                {
                    double barStart = ts[i].Tick + bar * barLen;
                    if (barStart >= end - 0.5) break;
                    for (int j = 0; j * step < barLen - 0.5; j++)
                    {
                        double at = barStart + j * step;
                        if (at >= end - 0.5) break;
                        double time = sync.TickToTime((uint) Math.Round(at));
                        if (time > length + 2.0) return;
                        list.Add(new Tk { Time = time, Letter = BeatSound.Letter(profile, num, den, j) });
                    }
                }
            }
        }
    }
}
