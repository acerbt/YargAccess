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
    // When the key changes: Play What You Hear plays a note's sound a Look-ahead early, so the new key
    // starts that much before the change and the first note of the new key already sounds in it. Listen
    // and Repeat plays its calls bars early, so there the new key starts at the change itself: a call
    // heard in the bars before the change is in the old key, like the music around it.
    public static class SongKey
    {
        static readonly List<KeyDetect.Segment> _segments = new List<KeyDetect.Segment>();
        static object _chart;
        static bool _applied;
        static string _name = "";
        static int _index;

        public static IList<KeyDetect.Segment> Segments => _segments;

        // Forgets the song's keys, when Note Sound Key goes back to the same key for every song.
        public static void Reset()
        {
            _segments.Clear();
            _chart = null;
            _applied = false;
            _name = "";
            _index = 0;
        }

        // Works out the song's keys (once per chart and chosen key) and sets the first one.
        // Returns a description for the log.
        public static string Apply(SongChart chart)
        {
            if (ReferenceEquals(chart, _chart) && _applied) return _name;
            _chart = chart;
            _applied = true;
            _segments.Clear();
            var saved = KeyOverrides.For(CurrentHash());
            if (saved != null)
            {
                // The player's own key changes replace detection for this chart.
                var sync = chart.SyncTrack;
                foreach (var c in saved)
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
                    for (int i = 1; i < found.Count; i++) _name += ", " + found[i].Name + " from " + Math.Round(found[i].Start, 1) + " s";
                }
                else
                {
                    _segments.Add(new KeyDetect.Segment { Start = 0, Tonic = 9, Minor = true });
                    _name = "key unknown, A minor pentatonic";
                }
            }
            var ids = new List<int>();
            foreach (var s in _segments) ids.Add(s.Bank);
            CueBank.SetBank(_segments[0].Bank);
            CueBank.Prepare(ids);
            _index = 0;
            return _name;
        }

        public static string CurrentHash()
        {
            try { return YARG.GlobalVariables.State.CurrentSong.Hash.ToString(); } catch { return null; }
        }

        // While a song plays: switches to the key of the current time.
        public static void Tick()
        {
            if (_segments.Count < 2 || !ModSettings.FollowSongKey) return;
            try
            {
                var gm = GameplayContext.Manager;
                if (gm == null || !gm.IsSongStarted || !ReferenceEquals(gm.Chart, _chart)) return;
                double now = GameplayContext.CueTime(gm);
                var one = SoundOwner.PlayerOne();
                var profile = one != null ? one.Profile : null;
                if (profile == null || ListenRepeat.SizeOf(profile) <= 0)
                {
                    bool drums = profile != null && profile.GameMode.ToString().Contains("Drums");
                    double speed = gm.SongSpeed > 0 ? gm.SongSpeed : 1.0;
                    // The key of the note whose cue plays now: its time is one lead on, and the lead depends
                    // on where that is, so it is found in two steps.
                    var sync = gm.Chart != null ? gm.Chart.SyncTrack : null;
                    double at = now + CueLead.Before(sync, drums, now, speed);
                    now += CueLead.Before(sync, drums, at, speed);
                }
                int i = 0;
                while (i + 1 < _segments.Count && _segments[i + 1].Start <= now) i++;
                if (i == _index) return;
                _index = i;
                CueBank.SetBank(_segments[i].Bank);
                MelonLogger.Msg("SongKey: " + _segments[i].Name + " at " + Math.Round(gm.SongTime, 1) + " s");
            }
            catch (Exception ex) { ModLog.Warn("SongKey.Tick", ex); }
        }
    }
}
