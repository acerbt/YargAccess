using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using YARG.Core.Chart;
using YARG.Core.Game;

namespace YargAccess
{
    // Three barrier-removing settings that take away one barrier each, for guitar, bass and keys (the five-fret
    // parts): Reduced Note Frequency thins busy passages, No Simultaneous Notes turns each chord into one
    // button, and No Holds takes the length off every sustain. They edit the player's part as it is built,
    // the same way Clip mode does, so the part has fewer notes (or none held), a lower score, and no full combo.
    // They apply to player one in either play style; a replay keeps what it was played with in a file next to it.
    public static class BarrierRemoval
    {
        public struct Mods
        {
            public bool NoHolds;
            // 0 = off, 1 = keep the highest fret, 2 = keep the lowest.
            public int Simultaneous;
            // 0 = off, 1 = Light (no closer than a sixteenth note), 2 = Medium (an eighth), 3 = Heavy (a quarter).
            public int Frequency;
            public bool Any => NoHolds || Simultaneous > 0 || Frequency > 0;
        }

        static object _sync;
        static readonly Dictionary<Guid, Mods> _used = new Dictionary<Guid, Mods>();
        static FieldInfo _guitarFlags;

        // The settings of this player's own preset (Global when they have none).
        static Mods Live(YargProfile profile)
        {
            var mine = AccessSettings.For(profile);
            return new Mods
            {
                NoHolds = mine.NoHolds,
                Simultaneous = mine.NoSimultaneousMode,
                Frequency = mine.ReducedFrequencyLevel
            };
        }

        // The modifiers for this player's part: the live settings, or what a replay was played with.
        static Mods For(YargProfile profile)
        {
            try
            {
                if (ListenRepeat.AnalyzingReplay != null) return Read(ListenRepeat.AnalyzingReplay, profile);
                var state = YARG.GlobalVariables.State;
                var replay = state.CurrentReplay;
                if (replay != null && !(state.PlayingWithReplay && ListenRepeat.IsLive(profile))) return Read(replay.FilePath, profile);
            }
            catch { }
            if (!ListenRepeat.IsPlayerOne(profile)) return default(Mods);
            return Live(profile);
        }

        static Mods Read(string replayPath, YargProfile profile)
        {
            var m = default(Mods);
            try
            {
                var path = replayPath + ".yargaccess.mods";
                if (!File.Exists(path) || profile == null) return m;
                foreach (var line in File.ReadAllLines(path))
                {
                    var parts = line.Trim().Split(' ');
                    if (parts.Length < 2 || parts[0] != profile.Id.ToString()) continue;
                    for (int i = 1; i < parts.Length; i++)
                    {
                        int n;
                        if (parts[i].Length < 2 || !int.TryParse(parts[i].Substring(1), out n)) continue;
                        if (parts[i][0] == 'h') m.NoHolds = n == 1;
                        else if (parts[i][0] == 's' && n >= 0 && n <= 2) m.Simultaneous = n;
                        else if (parts[i][0] == 'f' && n >= 0 && n <= 3) m.Frequency = n;
                    }
                    return m;
                }
            }
            catch { }
            return m;
        }

        // Replays keep the modifiers each player played with.
        public static void Save(string replayPath)
        {
            if (string.IsNullOrEmpty(replayPath) || _used.Count == 0) return;
            try
            {
                var lines = new List<string>();
                foreach (var kv in _used)
                    lines.Add(kv.Key + " h" + (kv.Value.NoHolds ? 1 : 0) + " s" + kv.Value.Simultaneous + " f" + kv.Value.Frequency);
                File.WriteAllLines(replayPath + ".yargaccess.mods", lines.ToArray());
            }
            catch (Exception ex) { ModLog.Warn("BarrierRemoval.Save", ex); }
        }

        // Returns whether this part was changed.
        public static bool Apply(InstrumentDifficulty<GuitarNote> track, SyncTrack sync, YargProfile profile)
        {
            if (track == null || sync == null || profile == null || track.Notes.Count == 0) return false;
            var m = For(profile);
            if (!m.Any) return false;
            if (!ReferenceEquals(sync, _sync)) { _sync = sync; _used.Clear(); }
            int total = track.Notes.Count, thinned = 0, single = 0, held = 0;
            if (m.Frequency > 0) thinned = Thin(track, sync, m.Frequency);
            if (m.Simultaneous > 0) single = SingleNotes(track.Notes, m.Simultaneous == 1);
            if (m.NoHolds) held = Flatten(track.Notes);
            if (thinned + single + held == 0) return false;
            ListenRepeat.MarkCut(sync, profile);
            _used[profile.Id] = m;
            MelonLogger.Msg("Barrier-removing settings: " + track.Instrument + " " + track.Difficulty + ", " + total + " notes: "
                + thinned + " taken out for Reduced Note Frequency " + m.Frequency
                + ", " + single + " chords made single notes (" + (m.Simultaneous == 1 ? "highest" : m.Simultaneous == 2 ? "lowest" : "off") + ")"
                + ", " + held + " holds removed");
            return true;
        }

        // Reduced Note Frequency: a run is three or more notes in a row, each no further from the next than the
        // gap for the level, in seconds (the sixteenth, eighth and quarter note of a 120 BPM song), so a fast
        // song is thinned as much as a slow one. Two close notes are left alone. In a run the first note stays
        // and a note too close to the last one kept is taken out; when a note moves to a different button and
        // the kept one before it only repeated its button, the move takes its place, so the shape of the line stays.
        static int Thin(InstrumentDifficulty<GuitarNote> track, SyncTrack sync, int level)
        {
            double gap = level == 1 ? 0.125 : level == 2 ? 0.25 : 0.5;
            // A hair over the gap so notes exactly on it (sixteenths at 120 BPM) count as close despite rounding.
            double near = gap + 0.002;
            var notes = track.Notes;
            int n = notes.Count, dropped = 0;
            var keep = new bool[n];
            for (int i = 0; i < n; i++) keep[i] = true;
            int start = 0;
            while (start < n)
            {
                int end = start;
                while (end + 1 < n && notes[end + 1].Time - notes[end].Time <= near) end++;
                if (end - start + 1 >= 3) dropped += ThinRun(notes, keep, start, end, near);
                start = end + 1;
            }
            if (dropped == 0) return 0;
            ListenRepeat.Remove(track, keep);
            ListenRepeat.DropEmptyStarPower(track);
            return dropped;
        }

        static int ThinRun(List<GuitarNote> notes, bool[] keep, int a, int b, double near)
        {
            int last = a, prev = -1, dropped = 0;
            for (int k = a + 1; k <= b; k++)
            {
                if (notes[k].Time - notes[last].Time > near) { prev = last; last = k; continue; }
                bool lastRepeats = prev >= 0 && notes[last].NoteMask == notes[prev].NoteMask;
                if (lastRepeats && notes[k].NoteMask != notes[last].NoteMask && notes[k].Time - notes[prev].Time > near)
                {
                    keep[last] = false;
                    last = k;
                }
                else keep[k] = false;
                dropped++;
            }
            return dropped;
        }

        // The order of the frets from low to high: open is below green.
        static int Rank(int fret) => fret == 7 ? 0 : fret;

        static bool Better(GuitarNote c, GuitarNote best, bool highest)
        {
            if (best == null) return true;
            return highest ? Rank(c.Fret) > Rank(best.Fret) : Rank(c.Fret) < Rank(best.Fret);
        }

        // No Simultaneous Notes: each chord keeps one button. A button that is also in the chord just
        // before or just after is the part that stays still, so it is dropped and the one that moves is
        // kept: 5 and 4, then 5 and 3, becomes 4, then 3. Where more than one button moves, or none does,
        // the highest (or lowest) of them is kept.
        static int SingleNotes(List<GuitarNote> notes, bool highest)
        {
            int n = notes.Count, changed = 0;
            var frets = new int[n];
            for (int i = 0; i < n; i++)
                foreach (var c in notes[i].AllNotes) frets[i] |= 1 << c.Fret;
            for (int i = 0; i < n; i++)
            {
                var note = notes[i];
                if (!note.IsChord) continue;
                int shared = (i > 0 ? frets[i - 1] : 0) | (i + 1 < n ? frets[i + 1] : 0);
                GuitarNote moving = null, any = null;
                foreach (var c in note.AllNotes)
                {
                    if (Better(c, any, highest)) any = c;
                    if ((shared & (1 << c.Fret)) == 0 && Better(c, moving, highest)) moving = c;
                }
                Collapse(note, moving ?? any);
                changed++;
            }
            return changed;
        }

        // Makes the chord's parent note the one kept button, with no children.
        static void Collapse(GuitarNote parent, GuitarNote keep)
        {
            if (!ReferenceEquals(parent, keep))
            {
                parent.Fret = keep.Fret;
                parent.NoteMask = keep.NoteMask;
                parent.DisjointMask = keep.DisjointMask;
                parent.TimeLength = keep.TimeLength;
                parent.TickLength = keep.TickLength;
            }
            else parent.NoteMask = parent.DisjointMask;
            parent.ChildNotes.Clear();
            ClearSustainFlags(parent, true);
        }

        // No Holds: every sustain is as long as a tap. Returns how many notes had one.
        static int Flatten(List<GuitarNote> notes)
        {
            int held = 0;
            foreach (var note in notes)
            {
                bool had = false;
                foreach (var c in note.AllNotes)
                {
                    if (c.TickLength > 0) had = true;
                    c.TickLength = 0;
                    c.TimeLength = 0;
                    ClearSustainFlags(c, false);
                }
                if (had) held++;
            }
            return held;
        }

        // The sustain flags are kept twice, and the second copy is what a restart puts back, so both are cleared.
        internal static void ClearSustainFlags(GuitarNote note, bool disjointOnly)
        {
            var clear = disjointOnly ? GuitarNoteFlags.Disjoint : GuitarNoteFlags.Disjoint | GuitarNoteFlags.ExtendedSustain;
            note.GuitarFlags &= ~clear;
            try
            {
                if (_guitarFlags == null) _guitarFlags = AccessTools.Field(typeof(GuitarNote), "_guitarFlags");
                if (_guitarFlags != null) _guitarFlags.SetValue(note, (GuitarNoteFlags) _guitarFlags.GetValue(note) & ~clear);
            }
            catch (Exception ex) { ModLog.Warn("BarrierRemoval flags", ex); }
        }
    }
}
