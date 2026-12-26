using System;
using System.Collections.Generic;
using MelonLoader;
using YARG.Core.Chart;
using YargAccess.Audio;

namespace YargAccess
{
    // The key the note sounds play in through a song. A song has one key, or several when its sung and
    // pro keys notes change key (KeyDetect.DetectSegments). Every key's sounds are made when the song
    // starts. Used only when Note Sound Key is Follow the song's key; otherwise every song is in A minor.
    //
    // When the key changes, for Play What You Hear's sounds ahead, is the Key Change Timing setting. With the note
    // (the default): a sound is in the key of its note, so the new key is heard a Look-ahead before the change.
    // At the hit bar: a sound is in the key the song is in when it plays. Listen and Repeat plays its calls bars
    // early, and there the new key always starts at the change itself. Sounds at the hit bar (the lane lead-in,
    // the hit bar sound, the sound of a note you hit) are always in their note's key.
    public static class SongKey
    {
        static readonly List<KeyDetect.Segment> _segments = new List<KeyDetect.Segment>();
        static object _chart;
        static bool _applied;
        static string _name = "";
        static int _chosen = -1;
        static bool _active;

        public static IList<KeyDetect.Segment> Segments => _segments;

        // Forgets the song's keys, when Note Sound Key goes back to the same key for every song.
        public static void Reset()
        {
            _segments.Clear();
            _chart = null;
            _applied = false;
            _active = false;
            _chosen = -1;
            _name = "";
        }

        // True when this song has a key of its own: a Tone Key picked on the difficulty screen, or key changes set
        // in the key change editor. Those apply whatever Note Sound Key is.
        public static bool HasChoice()
        {
            string hash = CurrentHash();
            return hash != null && (SongModifiers.Key(hash) >= 0 || KeyOverrides.For(hash) != null);
        }

        // Works out the song's keys (once per chart and chosen key) and sets the first one.
        // The keys are the player's own key changes if the song has them (the key change editor), used as set,
        // else the ones detected from the chart. A Tone Key picked for the song moves the detected ones: to the
        // picked tonic, keeping each key's tonality, or taking the picked tonality when it differs from the first
        // key's. Returns a description for the log.
        public static string Apply(SongChart chart, CueLayer layer)
        {
            string hash = CurrentHash();
            int chosen = SongModifiers.Key(hash);
            if (ReferenceEquals(chart, _chart) && _applied && chosen == _chosen) { PrepareFor(layer); return _name; }
            _chart = chart;
            _applied = true;
            _chosen = chosen;
            _active = true;
            _segments.Clear();
            var saved = KeyOverrides.For(hash);
            if (saved != null)
            {
                // The player's own key changes replace detection for this chart.
                var list = new List<KeyOverrides.Change>();
                foreach (var c in saved) list.Add(c.Copy());
                var sync = chart.SyncTrack;
                foreach (var c in list)
                {
                    var seg = new KeyDetect.Segment { Start = sync.TickToTime(c.Tick), Tonic = c.Tonic, Minor = c.Minor };
                    if (c.Custom)
                    {
                        seg.BankId = CueBank.ScaleId(c.ToScale());
                        seg.Label = "custom scale";
                    }
                    _segments.Add(seg);
                }
                _segments[0].Start = 0;
                _name = "key changes set by the player, " + _segments.Count;
            }
            else
            {
                KeyDetect.Result key = null;
                List<KeyDetect.Segment> found = null;
                try { key = KeyDetect.Detect(chart); } catch { }
                try { found = KeyDetect.DetectSegments(chart); } catch (Exception ex) { ModLog.Warn("SongKey.Apply", ex); }
                if (found != null && found.Count > 0)
                {
                    _segments.AddRange(found);
                    _name = "key of " + found[0].Name + " (from " + (key != null ? key.Source : "the chart") + ")";
                }
                else
                {
                    _segments.Add(new KeyDetect.Segment { Start = 0, Tonic = 9, Minor = true });
                    _name = "key unknown, A minor pentatonic";
                }
                if (chosen >= 0)
                {
                    int tonic = chosen / 2;
                    bool minor = chosen % 2 == 1;
                    int d = tonic - _segments[0].Tonic;
                    bool retone = minor != _segments[0].Minor;
                    foreach (var sg in _segments)
                    {
                        sg.Tonic = ((sg.Tonic + d) % 12 + 12) % 12;
                        if (retone) sg.Minor = minor;
                    }
                    _name = "key of " + _segments[0].Name + " (chosen for this song)";
                }
                for (int i = 1; i < _segments.Count; i++) _name += ", " + _segments[i].Name + " from " + Math.Round(_segments[i].Start, 1) + " s";
            }
            PrepareFor(layer);
            return _name;
        }

        // Sets a layer's bank to the song's first key and makes the sounds of every key the song uses.
        static void PrepareFor(CueLayer layer)
        {
            var ids = new List<int>();
            foreach (var sg in _segments) ids.Add(sg.Bank);
            layer.Bank.SetBank(_segments[0].Bank);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            layer.Bank.Prepare(ids);
            YargAccess.Audio.CuePlayer.LogStats("song start, " + ids.Count + " key" + (ids.Count == 1 ? "" : "s") + " prepared in " + sw.ElapsedMilliseconds + " ms");
            layer.KeyIndex = 0;
        }

        public static string CurrentHash()
        {
            try { return YARG.GlobalVariables.State.CurrentSong.Hash.ToString(); } catch { return null; }
        }

        static int IndexAt(double time)
        {
            int i = 0;
            while (i + 1 < _segments.Count && _segments[i + 1].Start <= time) i++;
            return i;
        }

        // Called just before a sound ahead of a note: the key is the note's, or with Key Change Timing at the hit
        // bar, the key at the time the sound plays.
        public static void Ahead(CueLayer layer, double noteTime, double now)
        {
            At(layer, layer.Settings.KeyChangesAtHit ? now : noteTime);
        }

        // Called just before a sound that belongs to the hit itself: always the note's key.
        public static void At(CueLayer layer, double time)
        {
            if (!layer.FollowingKey || !_active || _segments.Count < 2) return;
            // A little leeway, for a note or cue that falls exactly on the change.
            layer.Bank.SetBank(_segments[IndexAt(time + 0.005)].Bank);
        }

        // While a song plays: switches to the key of the current time.
        public static void Tick()
        {
            if (_segments.Count < 2 || !_active) return;
            try
            {
                var gm = GameplayContext.Manager;
                if (gm == null || !gm.IsSongStarted || !ReferenceEquals(gm.Chart, _chart)) return;
                double now0 = GameplayContext.CueTime(gm);
                foreach (var layer in CueLayer.All)
                {
                    if (!layer.FollowingKey) continue;
                    double now = now0;
                    bool atHit = layer.Settings.KeyChangesAtHit;
                    var owner = layer.Owner ?? SoundOwner.PlayerOne();
                    var profile = owner != null ? owner.Profile : null;
                    if (!atHit && (profile == null || ListenRepeat.SizeOf(profile) <= 0))
                    {
                        bool drums = profile != null && profile.GameMode.ToString().Contains("Drums");
                        double speed = gm.SongSpeed > 0 ? gm.SongSpeed : 1.0;
                        // The key of the note whose cue plays now: its time is one lead on, and the lead depends
                        // on where that is, so it is found in two steps.
                        var sync = gm.Chart != null ? gm.Chart.SyncTrack : null;
                        double at = now + CueLead.Before(sync, drums, now, speed);
                        now += CueLead.Before(sync, drums, at, speed);
                    }
                    int i = IndexAt(now);
                    // A note's own sound may have moved the bank since the last frame, so it is set every time.
                    layer.Bank.SetBank(_segments[i].Bank);
                    if (i == layer.KeyIndex) continue;
                    layer.KeyIndex = i;
                    if (layer.Owner == null) MelonLogger.Msg("SongKey: " + _segments[i].Name + " at " + Math.Round(gm.SongTime, 1) + " s");
                }
            }
            catch (Exception ex) { ModLog.Warn("SongKey.Tick", ex); }
        }
    }
}
