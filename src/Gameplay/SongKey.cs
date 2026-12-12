using System;
using System.Collections.Generic;
using MelonLoader;
using YARG.Core.Chart;
using YargAccess.Audio;

namespace YargAccess
{
    // The key the note sounds play in through a song. A song has one key, or several when its sung and
    // pro keys notes change key (KeyDetect.DetectSegments). A key picked for the song on the difficulty
    // screen (SongModifiers) replaces the first key and moves the later ones by the same step. Every
    // key's sounds are made when the song starts.
    //
    // When the key changes: Play What You Hear plays a note's sound a Look-ahead early, so the new key
    // starts that much before the change and the first note of the new key already sounds in it. Listen
    // and Repeat plays its calls bars early, so there the new key starts at the change itself: a call
    // heard in the bars before the change is in the old key, like the music around it.
    public static class SongKey
    {
        static readonly List<KeyDetect.Segment> _segments = new List<KeyDetect.Segment>();
        static object _chart;
        static int _chosen = -2;
        static string _name = "";
        static int _index;

        public static IList<KeyDetect.Segment> Segments => _segments;

        // Works out the song's keys (once per chart and chosen key) and sets the first one.
        // Returns a description for the log.
        public static string Apply(SongChart chart)
        {
            int chosen = SongModifiers.Key(SongModifiers.CurrentHash);
            if (ReferenceEquals(chart, _chart) && chosen == _chosen) return _name;
            _chart = chart;
            _chosen = chosen;
            _segments.Clear();
            if (chosen >= 0)
            {
                // The chosen key replaces the song's first key. Later keys move by the same step (and
                // swap major and minor if the choice did), so the song's key changes are kept.
                int tonic = chosen / 2;
                bool minor = chosen % 2 == 1;
                _segments.Add(new KeyDetect.Segment { Start = 0, Tonic = tonic, Minor = minor });
                _name = "key of " + _segments[0].Name + " (chosen for this song)";
                List<KeyDetect.Segment> found = null;
                try { found = KeyDetect.DetectSegments(chart); } catch (Exception ex) { ModLog.Warn("SongKey.Apply", ex); }
                for (int i = 1; found != null && i < found.Count; i++)
                {
                    var s = new KeyDetect.Segment
                    {
                        Start = found[i].Start,
                        Tonic = ((found[i].Tonic + tonic - found[0].Tonic) % 12 + 12) % 12,
                        Minor = found[i].Minor ^ (minor != found[0].Minor),
                    };
                    _segments.Add(s);
                    _name += ", " + s.Name + " from " + Math.Round(s.Start, 1) + " s";
                }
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
            foreach (var s in _segments) ids.Add(CueBank.KeyId(s.Tonic, s.Minor));
            CueBank.SetKey(_segments[0].Tonic, _segments[0].Minor);
            CueBank.Prepare(ids);
            _index = 0;
            return _name;
        }

        // While a song plays: switches to the key of the current time.
        public static void Tick()
        {
            if (_segments.Count < 2) return;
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
                CueBank.SetKey(_segments[i].Tonic, _segments[i].Minor);
                MelonLogger.Msg("SongKey: " + _segments[i].Name + " at " + Math.Round(gm.SongTime, 1) + " s");
            }
            catch (Exception ex) { ModLog.Warn("SongKey.Tick", ex); }
        }
    }
}
