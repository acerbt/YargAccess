using System;
using System.Collections.Generic;
using System.IO;
using MelonLoader;
using YARG.Core.Chart;
using YARG.Core.Game;

namespace YargAccess
{
    // Unstable Tempo Sections: a chart with a free, rubato opening has a tempo that changes direction
    // every beat or two, so the bar lines mean nothing and the notes can't be read against a pulse.
    // With the setting on, the notes in those stretches are taken out of every part (guitar, bass, keys,
    // pro keys and drums) for player one, in either play style. Where the tempo settles, even at a new
    // speed, the notes come back, and a steady slowing down or speeding up is never taken out.
    // A part changed this way has fewer notes, a lower score and no full combo; a replay keeps what it was played with.
    public static class TempoSections
    {
        // A tempo move must be this much of the speed before it to count; smaller wobble is how the
        // chart was timed, not a change.
        const double Move = 0.015;
        // Reversals closer together than this many beats belong to one unstable stretch.
        const int Chain = 8;

        static object _sync;
        static readonly Dictionary<Guid, int> _used = new Dictionary<Guid, int>();

        // How easily a stretch counts as unstable: the direction changes needed, and how far the speed must swing.
        static void Limits(int level, out int reversals, out double swing)
        {
            if (level >= 3) { reversals = 3; swing = 0.08; }
            else if (level == 2) { reversals = 3; swing = 0.12; }
            else { reversals = 4; swing = 0.20; }
        }

        // The setting for this player's part: the live one, or what a replay was played with.
        static int For(YargProfile profile)
        {
            try
            {
                if (ListenRepeat.AnalyzingReplay != null) return Read(ListenRepeat.AnalyzingReplay, profile);
                var state = YARG.GlobalVariables.State;
                var replay = state.CurrentReplay;
                if (replay != null && !(state.PlayingWithReplay && ListenRepeat.IsLive(profile))) return Read(replay.FilePath, profile);
            }
            catch { }
            if (!ListenRepeat.IsPlayerOne(profile)) return 0;
            return ModSettings.UnstableTempoLevel;
        }

        static int Read(string replayPath, YargProfile profile)
        {
            try
            {
                var path = replayPath + ".yargaccess.tempo";
                if (!File.Exists(path) || profile == null) return 0;
                foreach (var line in File.ReadAllLines(path))
                {
                    var parts = line.Trim().Split(' ');
                    int n;
                    if (parts.Length < 2 || parts[0] != profile.Id.ToString() || !int.TryParse(parts[1], out n)) continue;
                    return n >= 1 && n <= 3 ? n : 0;
                }
            }
            catch { }
            return 0;
        }

        // Replays keep the level each player played with.
        public static void Save(string replayPath)
        {
            if (string.IsNullOrEmpty(replayPath) || _used.Count == 0) return;
            try
            {
                var lines = new List<string>();
                foreach (var kv in _used) lines.Add(kv.Key + " " + kv.Value);
                File.WriteAllLines(replayPath + ".yargaccess.tempo", lines.ToArray());
            }
            catch (Exception ex) { ModLog.Warn("TempoSections.Save", ex); }
        }

        // Returns whether notes were taken out of this part.
        public static bool Apply<TNote>(InstrumentDifficulty<TNote> track, SyncTrack sync, YargProfile profile) where TNote : Note<TNote>
        {
            if (track == null || sync == null || profile == null || track.Notes.Count == 0) return false;
            int level = For(profile);
            if (level <= 0) return false;
            if (!ReferenceEquals(sync, _sync)) { _sync = sync; _used.Clear(); }
            var notes = track.Notes;
            uint res = sync.Resolution > 0 ? sync.Resolution : 480;
            int beats = (int) (notes[notes.Count - 1].Tick / res) + 1;
            var sections = Find(Speeds(sync, res, beats), level);
            if (sections.Count == 0) return false;
            int n = notes.Count, dropped = 0;
            var keep = new bool[n];
            for (int i = 0; i < n; i++)
            {
                keep[i] = notes[i].IsBigRockEnding || !Inside(sections, notes[i].Tick, res);
                if (!keep[i]) dropped++;
            }
            // A part with nothing left would not be a song to play.
            if (dropped == 0 || dropped == n) return false;
            ListenRepeat.Remove(track, keep);
            ListenRepeat.DropEmptyStarPower(track);
            ListenRepeat.MarkCut(sync, profile);
            _used[profile.Id] = level;
            var where = new List<string>();
            foreach (var s in sections)
                where.Add(Math.Round(sync.TickToTime((uint) s[0] * res), 1) + " to " + Math.Round(sync.TickToTime((uint) s[1] * res), 1) + " s");
            MelonLogger.Msg("Unstable Tempo Sections " + level + ": " + track.Instrument + " " + track.Difficulty + ", "
                + dropped + " of " + n + " notes taken out in " + sections.Count + " stretches (" + string.Join(", ", where.ToArray()) + ")");
            return true;
        }

        static bool Inside(List<int[]> sections, uint tick, uint res)
        {
            foreach (var s in sections)
                if (tick >= (long) s[0] * res && tick < (long) s[1] * res) return true;
            return false;
        }

        // The speed of each beat, in beats per minute, from the time the beat takes.
        static double[] Speeds(SyncTrack sync, uint res, int beats)
        {
            var speed = new double[beats];
            for (int i = 0; i < beats; i++)
            {
                double len = sync.TickToTime((uint) (i + 1) * res) - sync.TickToTime((uint) i * res);
                speed[i] = len > 0 ? 60.0 / len : (i > 0 ? speed[i - 1] : 120);
            }
            return speed;
        }

        // The unstable stretches as [first beat, last beat) pairs. A reversal is a real tempo move in the
        // opposite direction to the real move before it. Reversals close together make one stretch, which
        // counts when it has enough of them and the speed swings far enough. It ends at the last reversal,
        // where the tempo settles. A steady slowing down or speeding up never reverses.
        public static List<int[]> Find(double[] speed, int level)
        {
            var result = new List<int[]>();
            if (speed == null || speed.Length < 3) return result;
            int need;
            double swing;
            Limits(level, out need, out swing);
            var reversals = new List<int>();
            double reference = speed[0];
            int last = 0;
            for (int i = 1; i < speed.Length; i++)
            {
                double change = (speed[i] - reference) / reference;
                if (Math.Abs(change) <= Move) continue;
                int dir = change > 0 ? 1 : -1;
                if (last != 0 && dir != last) reversals.Add(i);
                last = dir;
                reference = speed[i];
            }
            int a = 0;
            while (a < reversals.Count)
            {
                int b = a;
                while (b + 1 < reversals.Count && reversals[b + 1] - reversals[b] <= Chain) b++;
                if (b - a + 1 >= need && b > a && Range(speed, reversals[a] - 1, reversals[b]) >= swing)
                    result.Add(new[] { reversals[a], reversals[b] });
                a = b + 1;
            }
            return result;
        }

        // How far apart the fastest and slowest beats are, as a share of the middle speed.
        static double Range(double[] speed, int from, int to)
        {
            from = Math.Max(0, from);
            var part = new List<double>();
            for (int i = from; i <= to && i < speed.Length; i++) part.Add(speed[i]);
            part.Sort();
            double mid = part[part.Count / 2];
            return mid > 0 ? (part[part.Count - 1] - part[0]) / mid : 0;
        }
    }
}
