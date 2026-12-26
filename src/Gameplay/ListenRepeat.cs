using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using MelonLoader;
using YARG.Core.Chart;
using YargAccess.Audio;

namespace YargAccess
{
    // Listen and Repeat: the chart is split into windows of Call Length bars (1, 2 or 4). The notes of one
    // window play as a call in the window before it, whole bars earlier so the rhythm is the song's, and
    // the chart's notes in that listen window are taken out. The player then plays the window back at its
    // real time. Listen and answer both start on a bar line.
    public static class ListenRepeat
    {
        public class Group
        {
            public uint CallStartTick, StartTick, EndTick;
            // The end of the answer's bars (where the next bar after it starts), for Cut Holds at the End of the Answer.
            public uint WindowEnd, NextTick;
            public double CallStart, CallEnd, Start, End;
            // The profile whose part this group belongs to (the swells play for one listener only).
            public object Owner;
        }

        class Mark { public double Call; public Group Group; }

        sealed class RefEq : IEqualityComparer<object>
        {
            public static readonly RefEq Instance = new RefEq();
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }

        const double MarkerLength = 0.4;

        static readonly Dictionary<object, Mark> _marks = new Dictionary<object, Mark>(RefEq.Instance);
        static readonly List<Group> _groups = new List<Group>();
        static object _sync;

        // Settings of the run being built: the live settings, or a replay's saved ones.
        public static bool SongUsed { get; private set; }
        public static int SongCallLength { get; private set; }

        public static IList<Group> Groups => _groups;

        // Bar Look-ahead with Clip: notes that do not fit are taken out of a player's part, so that player
        // gets no full combo, as in Listen and Repeat. Replays keep the bar count in a file of their own.
        public static bool ClipUsed { get; private set; }
        static readonly HashSet<Guid> _clipProfiles = new HashSet<Guid>();
        static int _clipG, _clipD;
        // Smart Bar Handling for the clip: the live setting, or a replay's own ("o" for broad and "s" for strict in its clip file; an older replay has none, so off).
        static string _clipSmart = "off";

        // The bars of the Look-ahead to clip with for this part, or 0 for none: the live settings, or a replay's.
        static int ClipBarsFor(YARG.Core.Game.YargProfile profile, bool drums)
        {
            try
            {
                if (AnalyzingReplay != null) return ReadClip(AnalyzingReplay, drums);
                var state = YARG.GlobalVariables.State;
                var replay = state.CurrentReplay;
                if (replay != null && !(state.PlayingWithReplay && IsLive(profile))) return ReadClip(replay.FilePath, drums);
            }
            catch { }
            var mine = AccessSettings.For(profile);
            _clipSmart = mine.SmartBarMode;
            if (mine.ListenAndRepeat || !mine.ClipLargerBars || !CueLead.IsBar(drums, mine) || !IsPlayerOne(profile)) return 0;
            return CueLead.Count(drums, mine);
        }

        static int ReadClip(string replayPath, bool drums)
        {
            try
            {
                var path = replayPath + ".yargaccess.clip";
                if (!File.Exists(path)) return 0;
                var parts = File.ReadAllText(path).Trim().Split(' ');
                // "o" marks a replay saved with Smart Bar Handling Broad, "s" with Strict; an older replay has none.
                _clipSmart = Array.IndexOf(parts, "o") >= 0 ? "broad" : Array.IndexOf(parts, "s") >= 0 ? "strict" : "off";
                foreach (var part in parts)
                {
                    int n;
                    if (part.Length > 1 && part[0] == (drums ? 'd' : 'g') && int.TryParse(part.Substring(1), out n) && n > 0 && n <= 8) return n;
                }
            }
            catch { }
            return 0;
        }

        // Returns whether notes were taken out of this track.
        public static bool ClipBars<TNote>(InstrumentDifficulty<TNote> track, SyncTrack sync, YARG.Core.Game.YargProfile profile) where TNote : Note<TNote>
        {
            if (track == null || sync == null || track.Notes.Count == 0) return false;
            NewSong(sync);
            bool drums = typeof(TNote) == typeof(DrumNote);
            int count = ClipBarsFor(profile, drums);
            if (count <= 0) return false;
            var notes = track.Notes;
            int n = notes.Count, dropped = 0;
            var keep = new bool[n];
            for (int i = 0; i < n; i++)
            {
                keep[i] = notes[i].IsBigRockEnding || !CueLead.BarClips(sync, count, notes[i].Tick, _clipSmart);
                if (!keep[i]) dropped++;
            }
            if (dropped == 0) return false;
            Remove(track, keep);
            int lost = DropEmptyStarPower(track);
            ClipUsed = true;
            if (drums) _clipD = count; else _clipG = count;
            if (profile != null) _clipProfiles.Add(profile.Id);
            MelonLogger.Msg("Bar Look-ahead clip: " + track.Instrument + " " + track.Difficulty + ", " + count + " bars, "
                + dropped + " of " + n + " notes taken out" + (lost > 0 ? ", " + lost + " star power phrases left with no notes taken out" : ""));
            return true;
        }

        // A part changed by the barrier-removing settings (BarrierRemoval) is treated like a clipped one: no full combo.
        internal static void MarkCut(SyncTrack sync, YARG.Core.Game.YargProfile profile)
        {
            NewSong(sync);
            ClipUsed = true;
            if (profile != null) _clipProfiles.Add(profile.Id);
        }

        // The player's profile, for a part that was clipped.
        static bool IsClipped(YARG.Gameplay.Player.BasePlayer p)
        {
            if (!ClipUsed) return false;
            var player = HarmonyLib.AccessTools.Property(p.GetType(), "Player")?.GetValue(p, null) as YARG.Player.YargPlayer;
            return player != null && player.Profile != null && _clipProfiles.Contains(player.Profile.Id);
        }

        // Profiles whose part was cut this song (the score screen drops their Full Combo tag).
        public static readonly HashSet<Guid> CutProfiles = new HashSet<Guid>();

        public static double CallTime(object note)
        {
            Mark m;
            return note != null && _marks.TryGetValue(note, out m) ? m.Call : double.NaN;
        }

        public static double ResponseStart(object note)
        {
            Mark m;
            return note != null && _marks.TryGetValue(note, out m) ? m.Group.Start : double.NaN;
        }

        static void NewSong(SyncTrack sync)
        {
            if (ReferenceEquals(sync, _sync)) return;
            _sync = sync;
            _marks.Clear();
            _groups.Clear();
            _cutPlayers.Clear();
            CutProfiles.Clear();
            _sizes.Clear();
            _listener = null;
            _listenerHuman = false;
            _listenerRank = 0;
            _swellCount = -1;
            _percussionCut = false;
            _clipProfiles.Clear();
            ClipUsed = false;
            _clipG = _clipD = 0;
            SongUsed = false;
            SongCallLength = 0;
            _mi = _ti = 0;
            _lastTime = double.NaN;
        }

        // Returns the group size to use for this run, or 0 for the whole chart. A replay's players use the
        // replay's saved setting; with Play With Replay the live players use the current Play Style.
        static int RunCallLength(YARG.Core.Game.YargProfile profile)
        {
            try
            {
                // History's Analyze checks a replay outside a song: cut the chart as that replay was.
                if (AnalyzingReplay != null) return ReadReplay(AnalyzingReplay, profile);
                var state = YARG.GlobalVariables.State;
                var replay = state.CurrentReplay;
                if (replay != null && !(state.PlayingWithReplay && IsLive(profile))) return ReadReplay(replay.FilePath, profile);
            }
            catch { }
            // With others playing, only player one's part is cut; everyone else plays the whole chart.
            if (!AccessSettings.For(profile).ListenAndRepeat || !IsPlayerOne(profile)) return 0;
            // A call length set for this song on the difficulty screen comes before the setting.
            return SongModifiers.EffectiveCallLength(SongModifiers.CurrentHash);
        }

        // Player one, as SoundOwner picks it, from the live players (GameManager's player list is not
        // built yet when the charts are cut): the first human in the band's order, else the first bot.
        // No profile (nothing to compare) counts as player one.
        internal static bool IsPlayerOne(YARG.Core.Game.YargProfile profile)
        {
            if (profile == null) return true;
            YARG.Core.Game.YargProfile one = null;
            foreach (var p in YARG.Player.PlayerContainer.Players)
            {
                if (p == null || p.Profile == null) continue;
                if (!p.Profile.IsBot) { one = p.Profile; break; }
                if (one == null) one = p.Profile;
            }
            return one == null || ReferenceEquals(one, profile);
        }

        // The replay file History's Analyze is checking (set by ListenRepeatAnalyzePatch), else null.
        public static string AnalyzingReplay;

        // A profile of a player in this session (not one read from the replay file).
        internal static bool IsLive(YARG.Core.Game.YargProfile profile)
        {
            if (profile == null) return false;
            foreach (var p in YARG.Player.PlayerContainer.Players)
                if (p != null && ReferenceEquals(p.Profile, profile)) return true;
            return false;
        }

        // Each profile's group size this song (0 = the whole chart), and whose groups the swells follow:
        // a live player before a replay's, a human before a bot.
        static readonly Dictionary<object, int> _sizes = new Dictionary<object, int>(RefEq.Instance);
        static object _listener;
        static bool _listenerHuman;
        static int _listenerRank;
        static readonly object NoProfile = new object();

        public static int SizeOf(YARG.Core.Game.YargProfile profile)
        {
            int size;
            return profile != null && _sizes.TryGetValue(profile, out size) ? size : 0;
        }

        static void Own(YARG.Core.Game.YargProfile profile, int size, int g0)
        {
            object owner = profile ?? NoProfile;
            for (int i = 0; i < _groups.Count; i++) if (_groups[i].Owner == null) _groups[i].Owner = owner;
            if (profile != null) _sizes[profile] = _groups.Count > g0 ? size : 0;
            if (_groups.Count == g0) return;
            bool human = profile != null && !profile.IsBot;
            bool live = human && IsLive(profile);
            // Play With Replay: live players come first, a human before a bot, then the replay's players.
            int rank = (IsLive(profile) ? 2 : 0) + (human ? 1 : 0);
            if (_listener == null || rank > _listenerRank) { _listener = owner; _listenerHuman = human; _listenerRank = rank; }
            // The size a saved replay is marked with: a live player's, else the first one cut.
            if (IsLive(profile) && SongCallLength == 0) SongCallLength = size;
            SongUsed = true;
            _swellCount = -1;
        }

        public static bool ReplayIsListenRepeat(string replayPath, out int size)
        {
            size = ReadReplay(replayPath, null);
            return size > 0;
        }

        // Returns whether this track was cut.
        public static bool Cut<TNote>(InstrumentDifficulty<TNote> track, SyncTrack sync, YARG.Core.Game.YargProfile profile = null) where TNote : Note<TNote>
        {
            NewSong(sync);
            int size = RunCallLength(profile);
            if (size <= 0 || track == null || track.Notes.Count == 0) { if (profile != null) _sizes[profile] = 0; return false; }

            var notes = track.Notes;
            int n = notes.Count;
            var ticks = new uint[n];
            var ends = new uint[n];
            var times = new double[n];
            var fixedNotes = new bool[n];
            for (int i = 0; i < n; i++)
            {
                uint end = notes[i].Tick;
                foreach (var c in notes[i].AllNotes) if (c.TickEnd > end) end = c.TickEnd;
                ticks[i] = notes[i].Tick;
                ends[i] = end;
                times[i] = notes[i].Time;
                fixedNotes[i] = notes[i].IsBigRockEnding;
            }
            int g0 = _groups.Count;
            _cutMode = AccessSettings.For(profile).CutHolds;
            var marks = Plan(ticks, ends, times, fixedNotes, sync, size);
            int shortened = _cutMode != "off" ? CutHolds(notes, marks, sync) + CutLanes(track, marks, sync) : 0;
            var keep = new bool[n];
            for (int i = 0; i < n; i++)
            {
                keep[i] = fixedNotes[i] || marks[i] != null;
                if (marks[i] != null) foreach (var c in notes[i].AllNotes) _marks[c] = marks[i];
            }
            Own(profile, size, g0);
            Remove(track, keep);
            int lost = DropEmptyStarPower(track);
            MelonLogger.Msg("ListenRepeat: " + track.Instrument + " " + track.Difficulty + ", " + (_groups.Count - g0) + " groups of " + SizeText(size) + " bars"
                + ", " + track.Notes.Count + " of " + n + " notes kept" + (shortened > 0 ? ", " + shortened + " holds cut to the end of the answer" : "") + (lost > 0 ? ", " + lost + " star power phrases left with no notes taken out" : ""));
            return _groups.Count > g0;
        }

        // Cut Holds at the End of the Answer: each kept note's hold ends a sixteenth of a beat before the end of its answer, or it is a
        // plain note when that leaves under a thirty-second. Returns how many holds were cut.
        static int CutHolds<TNote>(List<TNote> notes, Mark[] marks, SyncTrack sync) where TNote : Note<TNote>
        {
            int cut = 0;
            uint res = sync.Resolution > 0 ? sync.Resolution : 480;
            for (int i = 0; i < notes.Count; i++)
            {
                if (marks[i] == null || marks[i].Group.WindowEnd == 0) continue;
                uint stop = marks[i].Group.WindowEnd > res / 4 ? marks[i].Group.WindowEnd - res / 4 : marks[i].Group.WindowEnd;
                bool did = false;
                foreach (var c in notes[i].AllNotes)
                {
                    if (c.TickEnd <= stop) continue;
                    var gp = marks[i].Group;
                    if (!CutNeeded(_cutMode, gp.NextTick, gp.StartTick, gp.WindowEnd, c.TickEnd)) continue;
                    if (stop > c.Tick + res / 8)
                    {
                        c.TickLength = stop - c.Tick;
                        c.TimeLength = sync.TickToTime(stop) - c.Time;
                    }
                    else
                    {
                        c.TickLength = 0;
                        c.TimeLength = 0;
                        var g = c as GuitarNote;
                        if (g != null) BarrierRemoval.ClearSustainFlags(g, false);
                    }
                    did = true;
                }
                if (did) cut++;
            }
            return cut;
        }

        // The same for drum rolls, swells and glissandos, which are phrases of the track: one that starts in an answer and runs past
        // the end of it ends there. Returns how many were cut.
        static int CutLanes<TNote>(InstrumentDifficulty<TNote> track, Mark[] marks, SyncTrack sync) where TNote : Note<TNote>
        {
            var windows = new List<Group>();
            foreach (var m in marks) if (m != null && !windows.Contains(m.Group)) windows.Add(m.Group);
            if (windows.Count == 0) return 0;
            uint res = sync.Resolution > 0 ? sync.Resolution : 480;
            int cut = 0;
            foreach (var ph in track.Phrases)
            {
                string type = ph.Type.ToString();
                if (type.IndexOf("Tremolo", StringComparison.OrdinalIgnoreCase) < 0 && type.IndexOf("Trill", StringComparison.OrdinalIgnoreCase) < 0
                    && type.IndexOf("Gliss", StringComparison.OrdinalIgnoreCase) < 0) continue;
                foreach (var g in windows)
                {
                    if (ph.Tick < g.StartTick || ph.Tick >= g.WindowEnd) continue;
                    uint stop = g.WindowEnd > res / 4 ? g.WindowEnd - res / 4 : g.WindowEnd;
                    if (ph.Tick + ph.TickLength > stop && stop > ph.Tick && CutNeeded(_cutMode, g.NextTick, g.StartTick, g.WindowEnd, ph.Tick + ph.TickLength))
                    {
                        ph.TickLength = stop - ph.Tick;
                        ph.TimeLength = sync.TickToTime(stop) - ph.Time;
                        cut++;
                    }
                    break;
                }
            }
            return cut;
        }

        // Vocals: only the percussion notes, which are played like drums. Sung and spoken notes stay.
        public static void CutPercussion(VocalsPart part, SyncTrack sync, YARG.Core.Game.YargProfile profile = null)
        {
            if (part == null || sync == null) return;
            NewSong(sync);
            int size = RunCallLength(profile);
            if (size <= 0) return;
            var perc = new List<VocalNote>();
            foreach (var ph in part.NotePhrases)
                foreach (var c in ph.PhraseParentNote.ChildNotes)
                    if (c.IsPercussion) perc.Add(c);
            if (perc.Count == 0) return;
            perc.Sort((a, b) => a.Tick.CompareTo(b.Tick));
            int n = perc.Count;
            var ticks = new uint[n];
            var times = new double[n];
            for (int i = 0; i < n; i++) { ticks[i] = perc[i].Tick; times[i] = perc[i].Time; }
            int g0 = _groups.Count;
            var marks = Plan(ticks, ticks, times, new bool[n], sync, size);
            Own(profile, size, g0);
            var drop = new HashSet<object>(RefEq.Instance);
            for (int i = 0; i < n; i++)
            {
                if (marks[i] != null) _marks[perc[i]] = marks[i];
                else drop.Add(perc[i]);
            }
            if (drop.Count > 0) _percussionCut = true;
            for (int i = part.NotePhrases.Count - 1; i >= 0; i--)
            {
                var ph = part.NotePhrases[i];
                ph.PhraseParentNote.ChildNotes.RemoveAll(c => drop.Contains(c));
                if (ph.IsEmpty) part.NotePhrases.RemoveAt(i);
            }
            MelonLogger.Msg("ListenRepeat: vocal percussion, " + (_groups.Count - g0) + " groups of " + SizeText(size) + " bars, " + (n - drop.Count) + " of " + n + " notes kept");
        }

        // A size of NoteGroups or more is an old replay's note count (NoteGroups + 2, 4 or 8). Those
        // replays grouped by that many notes and are cut the same way.
        public const int NoteGroups = 100;

        // Returns each kept note's call, or null for a note taken out.
        static Mark[] Plan(uint[] ticks, uint[] ends, double[] times, bool[] fixedNotes, SyncTrack sync, int size)
        {
            if (size >= NoteGroups) return PlanNotes(ticks, ends, times, fixedNotes, sync, size - NoteGroups);
            var marks = PlanBars(ticks, ends, fixedNotes, sync, size);
            _groups.Sort((a, b) => a.CallStart.CompareTo(b.CallStart));
            return marks;
        }

        // Groups by bars, since a pattern that starts and ends mid-bar is hard to follow.
        // The listen is `size` whole bars starting on a bar line; the answer is the next `size` bars, so
        // both start on a bar line. The answer's notes play in the listen bars, the same distance into the
        // bar (whole bars earlier, in ticks, so tempo changes keep the rhythm), and the chart's own notes
        // in the listen bars are taken out. Then the next listen starts after the answer. A rest of a
        // whole window or more starts the next listen where the notes come back.
        // Fixed notes (big rock endings) are never grouped or taken out.
        static string _cutMode = "off";

        // Whether a hold that ends at `tickEnd`, past the end of the answer of group `g`, is cut: always in Always; in When Something Is Cued
        // when the next pattern's listen (one answer earlier than its first note) would start before the hold ends.
        static bool CutNeeded(string mode, uint nextTick, uint start, uint windowEnd, uint tickEnd)
        {
            if (mode == "always") return true;
            if (mode != "smart" || nextTick == uint.MaxValue) return false;
            return (long) nextTick < (long) tickEnd + (windowEnd - start);
        }

        static Mark[] PlanBars(uint[] ticks, uint[] ends, bool[] fixedNotes, SyncTrack sync, int size)
        {
            int n = ticks.Length;
            var marks = new Mark[n];
            uint last = 0;
            for (int i = 0; i < n; i++) last = Math.Max(last, Math.Max(ticks[i], ends[i]));
            var bars = BarTicks(sync, n > 0 ? ticks[0] : 0, last, 2 * size + 2);
            // A song with beat edits places the call by beats inside the edited bars, not by ticks: the chart's tempo map is what is
            // wrong in such a song, and the same ticks into an earlier bar can be half the time (a call cued in double time).
            var eg = BeatGrid.BarsFor(sync);
            var resets = ResetBars(sync, bars);
            int minAnswer = size;
            int k = 0;
            while (k < n)
            {
                if (fixedNotes[k]) { k++; continue; }
                int s = Math.Max(BarOf(bars, ticks[k]), minAnswer);
                if (resets.Count > 0) s = AlignToResets(s, size, resets);
                if (s + size >= bars.Count) break;
                uint callStart = bars[s - size], start = bars[s], end = bars[s + size];
                uint shift = start - callStart;
                // The first note after this answer, for When Something Is Cued.
                uint nextTick = uint.MaxValue;
                for (int x = k; x < n; x++) if (ticks[x] >= end && !fixedNotes[x]) { nextTick = ticks[x]; break; }
                // Notes before the answer fall in the listen bars: taken out.
                int j = k;
                while (j < n && ticks[j] < start) j++;
                var members = new List<int>();
                uint realEnd = end - 1;
                for (; j < n && ticks[j] < end; j++)
                {
                    if (fixedNotes[j]) continue;
                    // A shorter listen bar (a time signature change) can't hold this note's call: taken out.
                    double ct;
                    if (EditedCall(eg, sync, ticks[j], size, out ct)) { if (double.IsNaN(ct)) continue; }
                    else if (ticks[j] - shift >= start) continue;
                    members.Add(j);
                    // Cut Holds at the End of the Answer: a hold is made to end with the answer, so it does not push the next listen on.
                    if (!CutNeeded(_cutMode, nextTick, start, end, ends[j])) realEnd = Math.Max(realEnd, ends[j]);
                }
                // The next listen starts on the first bar line after the answer, or after a held note that
                // runs past it.
                minAnswer = BarOf(bars, realEnd) + 1 + size;
                k = j;
                if (members.Count == 0) continue;
                var g = new Group
                {
                    CallStartTick = callStart,
                    StartTick = start,
                    CallStart = sync.TickToTime(callStart),
                    CallEnd = sync.TickToTime(start),
                    Start = sync.TickToTime(start),
                    EndTick = realEnd,
                    End = sync.TickToTime(realEnd),
                    WindowEnd = end,
                    NextTick = nextTick,
                };
                foreach (int m in members)
                {
                    double ct;
                    double call = EditedCall(eg, sync, ticks[m], size, out ct) && !double.IsNaN(ct) ? ct : sync.TickToTime(ticks[m] - shift);
                    marks[m] = new Mark { Call = call, Group = g };
                }
                _groups.Add(g);
            }
            return marks;
        }

        static SyncTrack _resetLogged;

        // The bars (indexes into `bars`) the beat editor's answer marks are on, in order: each mark goes to the nearest bar start.
        static List<int> ResetBars(SyncTrack sync, List<uint> bars)
        {
            var res = new List<int>();
            try
            {
                var ms = BeatOverrides.Resets(SongKey.CurrentHash());
                if (ms == null) return res;
                foreach (int m in ms)
                {
                    uint tick = CueLead.TickAt(sync, m / 1000.0);
                    int i = BarOf(bars, tick);
                    if (i + 1 < bars.Count && bars[i + 1] - tick < tick - bars[i]) i++;
                    if (res.Count == 0 || i > res[res.Count - 1]) res.Add(i);
                }
                if (res.Count > 0 && !ReferenceEquals(sync, _resetLogged))
                {
                    _resetLogged = sync;
                    MelonLoader.MelonLogger.Msg("ListenRepeat: using " + res.Count + " answer marks from the beat edits.");
                }
            }
            catch (Exception ex) { ModLog.Warn("ListenRepeat.ResetBars", ex); res.Clear(); }
            return res;
        }

        // An answer starts on each marked bar and then every 2 * size bars. An answer that would run into the listen before a mark
        // gives way to it (the notes before the mark are taken out), and one after a mark moves on to the next bar that fits its pattern.
        static int AlignToResets(int s, int size, List<int> resets)
        {
            for (int guard = 0; guard < 16; guard++)
            {
                int before = s;
                foreach (int r in resets)
                    if (r > s && s + size > r - size) { s = r; break; }
                int latest = -1;
                foreach (int r in resets) if (r <= s) latest = r;
                if (latest >= 0 && (s - latest) % (2 * size) != 0) s = latest + ((s - latest) / (2 * size) + 1) * 2 * size;
                if (s == before) break;
            }
            return s;
        }

        // For a song with beat edits: where a note's call sounds, `size` edited bars earlier at the same beat of the bar (NaN when the
        // listen bar has fewer beats than the note's place needs, NaN). Before the first edited bar there is no bar to count in: the call
        // is the same bar's length earlier, whole. False when the song has no edits.
        static bool EditedCall(BeatGrid.Bars eg, SyncTrack sync, uint tick, int size, out double call)
        {
            call = double.NaN;
            if (eg == null || eg.Starts.Count < 2) return false;
            double time = sync.TickToTime(tick);
            int lo = 0, hi = eg.Starts.Count - 2;
            if (time < eg.Starts[0]) { call = time - size * eg.Len(0); return true; } // before the first bar: as long as the first
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (eg.Starts[mid] <= time) lo = mid; else hi = mid - 1;
            }
            int i = lo, from = i - size;
            if (from < 0) { call = time - size * eg.Len(i); return true; }
            double coord = eg.Coord(i, time);
            if (coord >= eg.Counts[from] - 0.001) return true; // call stays NaN: taken out
            call = eg.At(from, coord);
            return true;
        }

        // The tick of every bar line from before the first note to `extra` bars past the last tick: the
        // chart's measure lines, else bars worked out from its time signatures, and past the end the last
        // bar's length repeated.
        static SyncTrack _editedLogged;

        internal static List<uint> BarTicks(SyncTrack sync, uint first, uint last, int extra)
        {
            var bars = new List<uint>();
            try
            {
                // A song with beat edits (the beat editor) has its own bars: they are used here, so a phrase of bars is cut where the
                // edited bars are, the same ones the Bar Look-ahead uses.
                var edited = BeatGrid.BarsFor(sync);
                if (edited != null && edited.Starts.Count > 1)
                {
                    foreach (double s in edited.Starts)
                    {
                        uint tk = CueLead.TickAt(sync, s);
                        if (bars.Count == 0 || tk > bars[bars.Count - 1]) bars.Add(tk);
                    }
                    if (!ReferenceEquals(sync, _editedLogged))
                    {
                        _editedLogged = sync;
                        MelonLoader.MelonLogger.Msg("Bars: using the beat edits' " + bars.Count + " bars for this song.");
                    }
                }
            }
            catch { bars.Clear(); }
            bool haveEdited = false;
            try
            {
                // Time signatures first: the bar lines are left unread (they come back below when the chart has no time signatures).
                string source = AccessSettings.Current.BarLineSource;
                bool bySignature = (source == "signature" || (source == "auto" && LinesDisagree(sync))) && sync.TimeSignatures != null && sync.TimeSignatures.Count > 0;
                int cut = bySignature ? 0 : BeatGrid.GeneratedFrom(sync), at = 0;
                haveEdited = bars.Count >= 2; // the beat edits' bars are already here: the chart's lines are not read
                foreach (var b in sync.Beatlines)
                {
                    if (haveEdited) break;
                    if (cut >= 0 && at++ >= cut) break;
                    if (b.Type == BeatlineType.Measure && (bars.Count == 0 || b.Tick > bars[bars.Count - 1])) bars.Add(b.Tick);
                }
            }
            catch { bars.Clear(); }
            uint res = sync.Resolution > 0 ? sync.Resolution : 480;
            if (!haveEdited && bars.Count >= 2)
            {
                var more = GapBars(sync, bars);
                if (more.Count > 0) { bars.AddRange(more); bars.Sort(); }
            }
            if (bars.Count < 2)
            {
                bars.Clear();
                var ts = sync.TimeSignatures;
                for (int i = 0; ts != null && i < ts.Count; i++)
                {
                    uint len = BarLength(ts[i].Numerator, ts[i].Denominator, res);
                    uint stop = i + 1 < ts.Count ? ts[i + 1].Tick : last + 1;
                    for (uint t = ts[i].Tick; t < stop; t += len)
                        if (bars.Count == 0 || t > bars[bars.Count - 1]) bars.Add(t);
                }
                if (bars.Count == 0) bars.Add(0);
                if (bars.Count < 2) bars.Add(bars[0] + 4 * res);
            }
            while (bars[0] > first)
            {
                uint len = bars[1] - bars[0];
                bars.Insert(0, bars[0] > len ? bars[0] - len : 0);
            }
            uint lastLen = bars[bars.Count - 1] - bars[bars.Count - 2];
            // Carried on to cover `last` and then `extra` bars more: a chart whose beat lines stop before its music does has bars
            // only as far as its last bar line, so the first loop is what makes the bars reach the end.
            uint lastReal = bars[bars.Count - 1];
            while (bars[bars.Count - 1] <= last) bars.Add(bars[bars.Count - 1] + ExtensionLength(sync, bars[bars.Count - 1], lastReal, lastLen, res));
            int lastBar = BarOf(bars, last);
            while (bars.Count <= lastBar + extra + 1) bars.Add(bars[bars.Count - 1] + ExtensionLength(sync, bars[bars.Count - 1], lastReal, lastLen, res));
            return bars;
        }

        // Bar lines the time signatures say are missing: where two bar lines are more than two and a half bars apart by the time
        // signatures there and three and a half times the song's usual space between lines (a chart that has beats but forgot the bar lines for a stretch, as YYZ does between its 5/4 and its groove),
        // the bar starts the time signatures make between them. A gap is only filled when the time signatures' bars, counted from the
        // first line, land on the second line, so a chart whose bars and signatures disagree is left to Look-ahead Bar Source instead.
        internal static List<uint> GapBars(SyncTrack sync, List<uint> bars)
        {
            var added = new List<uint>();
            try
            {
                var ts = sync.TimeSignatures;
                if (ts == null || ts.Count == 0 || bars.Count < 2) return added;
                uint res = sync.Resolution > 0 ? sync.Resolution : 480;
                // The song's usual space between bar lines: a gap is only a forgotten stretch when it is well past that too, so a chart
                // whose lines come every second bar (Jet) keeps them.
                var spaces = new List<uint>();
                for (int k = 0; k + 1 < bars.Count; k++) spaces.Add(bars[k + 1] - bars[k]);
                spaces.Sort();
                uint usual = spaces[spaces.Count / 2];
                for (int k = 0; k + 1 < bars.Count; k++)
                {
                    uint a = bars[k], b = bars[k + 1];
                    int ti = 0;
                    while (ti + 1 < ts.Count && ts[ti + 1].Tick <= a) ti++;
                    uint first = BarLength(ts[ti].Numerator, ts[ti].Denominator, res);
                    if (first == 0 || b - a <= first * 5 / 2 || b - a <= usual * 7 / 2) continue;
                    var run = new List<uint>();
                    uint t = a;
                    int guard = 0;
                    while (guard++ < 4000)
                    {
                        while (ti + 1 < ts.Count && ts[ti + 1].Tick <= t) ti++;
                        uint len = BarLength(ts[ti].Numerator, ts[ti].Denominator, res);
                        if (len == 0) break;
                        uint nt = t + len;
                        if (ti + 1 < ts.Count && ts[ti + 1].Tick > t && ts[ti + 1].Tick < nt) nt = ts[ti + 1].Tick;
                        if (nt + res / 8 >= b)
                        {
                            if (nt <= b + res / 8) added.AddRange(run); // the signatures' bars land on the next line: those are the missing ones
                            break;
                        }
                        run.Add(nt);
                        t = nt;
                    }
                }
            }
            catch (Exception ex) { ModLog.Warn("ListenRepeat.GapBars", ex); added.Clear(); }
            if (added.Count > 0) BeatGrid.LogOnce(sync, "Bars: " + added.Count + " bar lines the chart leaves out between its bar lines are filled in from the time signatures, the first at tick " + added[0] + ".");
            return added;
        }

        static SyncTrack _disagreeSync;
        static bool _disagree;

        // Whether the chart's bar lines mostly disagree with its time signatures: more than three in ten of its measure lines are not on
        // the start of a bar the time signatures make (each time signature change starts a bar). A line on every second bar, as in a
        // half time feel, is on a start and so agrees. Worked out once per song, and written to the log when it says yes.
        internal static bool LinesDisagree(SyncTrack sync)
        {
            // Bar lines at twice the time signatures' pace are the real bars (BeatGrid.DoubleTime).
            if (BeatGrid.DoubleTime(sync)) return false;
            if (ReferenceEquals(sync, _disagreeSync)) return _disagree;
            _disagreeSync = sync;
            _disagree = false;
            try
            {
                var ts = sync.TimeSignatures;
                uint res = sync.Resolution > 0 ? sync.Resolution : 480;
                var lines = new List<uint>();
                int cut = BeatGrid.GeneratedFrom(sync), at = 0;
                foreach (var b in sync.Beatlines)
                {
                    if (cut >= 0 && at++ >= cut) break;
                    if (b.Type == BeatlineType.Measure && (lines.Count == 0 || b.Tick > lines[lines.Count - 1])) lines.Add(b.Tick);
                }
                if (ts == null || ts.Count == 0 || lines.Count < 8) return false;
                var starts = new HashSet<uint>();
                uint end = lines[lines.Count - 1];
                uint t = 0;
                int ti = 0;
                for (int guard = 0; t <= end && guard < 200000; guard++)
                {
                    while (ti + 1 < ts.Count && ts[ti + 1].Tick <= t) ti++;
                    starts.Add(t);
                    uint next = t + BarLength(ts[ti].Numerator, ts[ti].Denominator, res);
                    if (ti + 1 < ts.Count && ts[ti + 1].Tick < next) next = ts[ti + 1].Tick;
                    t = next > t ? next : t + res;
                }
                int off = 0;
                foreach (var l in lines) if (!starts.Contains(l)) off++;
                _disagree = off * 10 > lines.Count * 3;
                if (_disagree)
                    MelonLoader.MelonLogger.Msg("Bars: " + off + " of " + lines.Count + " bar lines are off the time signatures' bars; using the time signatures for the Look-ahead.");
            }
            catch { _disagree = false; }
            return _disagree;
        }

        // The length in ticks of a bar carried on past the chart's last bar line. The last real bar's length stands, since the bar lines
        // are what the chart shows and its time signature can be wrong, unless the chart has a time signature change after that last
        // bar line, which is then followed.
        internal static uint ExtensionLength(SyncTrack sync, uint tick, uint lastRealBar, uint lastLen, uint res)
        {
            var ts = sync.TimeSignatures;
            int k = -1;
            for (int i = 0; ts != null && i < ts.Count; i++) if (ts[i].Tick <= tick) k = i;
            if (k >= 0 && ts[k].Tick > lastRealBar) return BarLength(ts[k].Numerator, ts[k].Denominator, res);
            return lastLen;
        }

        internal static uint BarLength(uint numerator, uint denominator, uint res)
        {
            if (numerator == 0 || denominator == 0) return 4 * res;
            return Math.Max(1u, (uint) Math.Round(4.0 * res * numerator / denominator));
        }

        // The bar a tick falls in: the last bar line at or before it.
        internal static int BarOf(List<uint> bars, uint tick)
        {
            int lo = 0, hi = bars.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (bars[mid] <= tick) lo = mid; else hi = mid - 1;
            }
            return lo;
        }

        // The note grouping, kept for old replays saved with it: groups of `size` notes.
        static Mark[] PlanNotes(uint[] ticks, uint[] ends, double[] times, bool[] fixedNotes, SyncTrack sync, int size)
        {
            int n = ticks.Length;
            uint res = sync.Resolution;
            var marks = new Mark[n];
            long prevEnd = long.MinValue;
            int k = 0;
            while (k < n)
            {
                if (fixedNotes[k]) { k++; continue; }
                var members = new List<int> { k };
                int j = k + 1;
                while (j < n && members.Count < size && !fixedNotes[j])
                {
                    if (ticks[j] - ticks[j - 1] > 4 * res) break;
                    if (ticks[j] - ticks[k] > 8 * res) break;
                    members.Add(j++);
                }
                uint first = ticks[k];
                uint lastEnd = first;
                foreach (int m in members) lastEnd = Math.Max(lastEnd, Math.Min(ends[m], ticks[m] + res));
                uint beats = (uint) Math.Ceiling((lastEnd - first + (double) res) / res);
                uint shift = beats * res;
                long callStart = (long) first - shift;
                if (callStart < 0 || (prevEnd != long.MinValue && callStart < prevEnd + res / 2)) { k++; continue; }

                var g = new Group
                {
                    CallStartTick = (uint) callStart,
                    StartTick = first,
                    CallStart = sync.TickToTime((uint) callStart),
                    CallEnd = sync.TickToTime(lastEnd - shift),
                    Start = times[k],
                };
                uint realEnd = first;
                foreach (int m in members)
                {
                    realEnd = Math.Max(realEnd, ends[m]);
                    marks[m] = new Mark { Call = sync.TickToTime(ticks[m] - shift), Group = g };
                }
                g.EndTick = realEnd;
                g.End = sync.TickToTime(realEnd);
                _groups.Add(g);
                prevEnd = realEnd;
                k = j;
            }
            _groups.Sort((a, b) => a.CallStart.CompareTo(b.CallStart));
            return marks;
        }

        // Takes out the listen notes the way YARG's own No Kicks does: star power, solo and activator
        // flags move to the nearest kept note, and the notes are linked again.
        internal static void Remove<TNote>(InstrumentDifficulty<TNote> track, bool[] keep) where TNote : Note<TNote>
        {
            var notes = track.Notes;
            var kept = new List<TNote>(notes.Count);
            for (int i = 0; i < notes.Count; i++)
            {
                var r = notes[i];
                if (keep[i]) { kept.Add(r); continue; }
                TNote next = null, prev = kept.Count > 0 ? kept[kept.Count - 1] : null;
                for (int x = i + 1; x < notes.Count; x++) if (keep[x]) { next = notes[x]; break; }
                if (r.IsStarPowerStart && next != null && next.IsStarPower && !EndsBefore(notes, i, next)) Flag(next, NoteFlags.StarPowerStart);
                if (r.IsStarPowerEnd && prev != null && prev.IsStarPower) Flag(prev, NoteFlags.StarPowerEnd);
                if (r.IsSoloStart && next != null && next.IsSolo) Flag(next, NoteFlags.SoloStart);
                if (r.IsSoloEnd && prev != null && prev.IsSolo) Flag(prev, NoteFlags.SoloEnd);
                var drum = r as DrumNote;
                var nextDrum = next as DrumNote;
                if (drum != null && drum.IsStarPowerActivator && nextDrum != null)
                    foreach (var c in nextDrum.AllNotes) c.ActivateFlag(DrumNoteFlags.StarPowerActivator);
            }
            notes.Clear();
            notes.AddRange(kept);
            for (int i = 0; i < notes.Count; i++)
            {
                notes[i].PreviousNote = i > 0 ? notes[i - 1] : null;
                notes[i].NextNote = i + 1 < notes.Count ? notes[i + 1] : null;
            }
        }

        // A star power phrase whose notes were all taken out can't be earned, so it is taken out of the
        // track's phrases too: YARG counts the phrases there for the score screen's total.
        internal static int DropEmptyStarPower<TNote>(InstrumentDifficulty<TNote> track) where TNote : Note<TNote>
        {
            int lost = 0;
            var notes = track.Notes;
            for (int p = track.Phrases.Count - 1; p >= 0; p--)
            {
                var ph = track.Phrases[p];
                if (ph.Type != PhraseType.StarPower) continue;
                bool any = false;
                foreach (var note in notes)
                {
                    if (note.Tick >= ph.Tick + Math.Max(ph.TickLength, 1u)) break;
                    if (note.Tick >= ph.Tick && note.IsStarPower) { any = true; break; }
                }
                if (any) continue;
                track.Phrases.RemoveAt(p);
                lost++;
            }
            return lost;
        }

        // True when the phrase the removed note starts ends before the next kept note.
        static bool EndsBefore<TNote>(List<TNote> notes, int i, TNote next) where TNote : Note<TNote>
        {
            for (int x = i; x < notes.Count && !ReferenceEquals(notes[x], next); x++) if (notes[x].IsStarPowerEnd) return true;
            return false;
        }

        static void Flag<TNote>(TNote note, NoteFlags flag) where TNote : Note<TNote>
        {
            foreach (var c in note.AllNotes) c.ActivateFlag(flag);
        }

        // Practice: a section starts at the beginning of the listen it falls in and ends after the whole response.
        public static void AdjustSection(ref uint start, ref uint end)
        {
            foreach (var g in _groups)
            {
                if (start >= g.CallStartTick && start <= g.EndTick) start = Math.Min(start, g.CallStartTick);
                if (end > g.CallStartTick && end <= g.EndTick) end = Math.Max(end, g.EndTick + 1);
            }
        }

        // Replays keep the settings they were played with in a file next to the replay.
        public static void SaveReplay(string replayPath)
        {
            if (string.IsNullOrEmpty(replayPath)) return;
            BarrierRemoval.Save(replayPath);
            if (ClipUsed)
            {
                try { File.WriteAllText(replayPath + ".yargaccess.clip", "BarClip g" + _clipG + " d" + _clipD + (_clipSmart == "broad" ? " o" : _clipSmart == "strict" ? " s" : "")); }
                catch (Exception ex) { ModLog.Warn("ListenRepeat.SaveReplay clip", ex); }
            }
            if (!SongUsed) return;
            try
            {
                // First line: the run's size (what the History menu reads). Then one line per profile, live
                // players first, so a replay with players on different settings is cut the way each one played.
                // "ListenAndRepeatBars" holds sizes in bars; old replays have "ListenAndRepeat" with note counts.
                // A replay player cut by notes (Play With Replay on an old replay) is written with an n.
                var sb = new System.Text.StringBuilder("ListenAndRepeatBars " + SizeText(SongCallLength));
                for (int pass = 0; pass < 2; pass++)
                    foreach (var kv in _sizes)
                    {
                        var prof = kv.Key as YARG.Core.Game.YargProfile;
                        if (prof != null && IsLive(prof) == (pass == 0)) sb.Append("\n" + prof.Id + " " + SizeText(kv.Value));
                    }
                File.WriteAllText(replayPath + ".yargaccess", sb.ToString());
            }
            catch (Exception ex) { ModLog.Warn("ListenRepeat.SaveReplay", ex); }
        }

        static int ReadReplay(string replayPath, YARG.Core.Game.YargProfile profile)
        {
            try
            {
                var path = replayPath + ".yargaccess";
                if (!File.Exists(path)) return 0;
                var lines = File.ReadAllText(path).Replace("\r", "").Trim().Split('\n');
                var parts = lines[0].Trim().Split(' ');
                if (parts.Length != 2 || (parts[0] != "ListenAndRepeat" && parts[0] != "ListenAndRepeatBars")) return 0;
                bool notes = parts[0] == "ListenAndRepeat";
                int size = ParseSize(parts[1], notes);
                if (size <= 0) return 0;
                if (profile != null)
                {
                    string id = profile.Id.ToString();
                    for (int i = 1; i < lines.Length; i++)
                    {
                        var p = lines[i].Trim().Split(' ');
                        if (p.Length == 2 && p[0] == id) return ParseSize(p[1], notes);
                    }
                }
                return size;
            }
            catch { return 0; }
        }

        // A size as a replay file writes it: bars as a number, an old note count with an n.
        static string SizeText(int size) => size >= NoteGroups ? (size - NoteGroups) + "n" : size.ToString();

        static int ParseSize(string s, bool notes)
        {
            if (s.EndsWith("n")) { notes = true; s = s.Substring(0, s.Length - 1); }
            int v;
            if (!int.TryParse(s, out v) || v <= 0) return 0;
            return notes ? v + NoteGroups : v;
        }

        // How a run's size is read out: "4 bars", or an old replay's "4 notes".
        public static string SizeName(int size) => size >= NoteGroups
            ? Loc.F("{0} notes", size - NoteGroups)
            : size == 1 ? Loc.T("1 bar") : Loc.F("{0} bars", size);

        // Listen and your-turn swells.
        static int _mi, _ti;
        static double _lastTime = double.NaN;

        // A full combo needs every note of the chart, so a player whose part was cut never has one:
        // no Full Combo pop-up or ring, and the score YARG saves is not marked full combo.
        // YARG sets IsFc back to true on a practice restart or a replay seek; this runs every frame.
        static readonly Dictionary<object, bool> _cutPlayers = new Dictionary<object, bool>(RefEq.Instance);
        static bool _percussionCut;
        public static bool PercussionCut => _percussionCut;
        static System.Reflection.FieldInfo _playersField;
        static System.Reflection.PropertyInfo _isFc;

        static void BlockFullCombo(YARG.Gameplay.GameManager gm)
        {
            if (_playersField == null)
            {
                _playersField = HarmonyLib.AccessTools.Field(typeof(YARG.Gameplay.GameManager), "_players");
                _isFc = HarmonyLib.AccessTools.Property(typeof(YARG.Gameplay.Player.BasePlayer), "IsFc");
            }
            var players = _playersField?.GetValue(gm) as System.Collections.IEnumerable;
            if (players == null || _isFc == null) return;
            foreach (var o in players)
            {
                var p = o as YARG.Gameplay.Player.BasePlayer;
                if (p == null || !p.IsFc || !IsCut(p)) continue;
                _isFc.SetValue(p, false, null);
                var meter = HarmonyLib.AccessTools.Field(p.GetType(), "ComboMeter")?.GetValue(p) as YARG.Gameplay.Visuals.ComboMeter;
                if (meter != null) meter.SetFullCombo(false);
            }
        }

        static bool IsCut(YARG.Gameplay.Player.BasePlayer p)
        {
            bool cut;
            if (_cutPlayers.TryGetValue(p, out cut)) return cut;
            if (IsClipped(p)) { _cutPlayers[p] = true; return true; }
            if (p is YARG.Gameplay.Player.VocalsPlayer) cut = _percussionCut;
            else
            {
                var notes = HarmonyLib.AccessTools.Property(p.GetType(), "Notes")?.GetValue(p, null) as System.Collections.IEnumerable;
                if (notes == null) return false;
                bool any = false;
                foreach (var n in notes)
                {
                    any = true;
                    if (!double.IsNaN(CallTime(n))) { cut = true; break; }
                }
                if (!any) return false;
            }
            _cutPlayers[p] = cut;
            return cut;
        }

        // The listener's groups, by call start (listen swell) and by answer start (your-turn swell).
        static readonly List<Group> _calls = new List<Group>(), _answers = new List<Group>();
        static int _swellCount = -1;

        public static void Tick()
        {
            if (ClipUsed && !SongUsed)
            {
                var clipGm = GameplayContext.Manager;
                if (clipGm != null && clipGm.IsSongStarted)
                {
                    try { BlockFullCombo(clipGm); }
                    catch (Exception ex) { ModLog.Warn("Bar clip full combo", ex); }
                }
            }
            if (!SongUsed || _groups.Count == 0) return;
            var gm = GameplayContext.Manager;
            // Until the song has started the last song's groups may still be here and YARG's clock is not set up.
            if (gm == null || !gm.IsSongStarted) return;
            if (_swellCount != _groups.Count)
            {
                _swellCount = _groups.Count;
                _calls.Clear();
                _answers.Clear();
                // The swells follow player one, the player who gets the note sounds (SoundOwner).
                var one = SoundOwner.PlayerOne();
                object listener = one != null && one.Profile != null ? one.Profile : _listener;
                foreach (var g in _groups) if (ReferenceEquals(g.Owner, listener)) { _calls.Add(g); _answers.Add(g); }
                _calls.Sort((a, b) => a.CallStart.CompareTo(b.CallStart));
                _answers.Sort((a, b) => a.Start.CompareTo(b.Start));
                _lastTime = double.NaN;
            }
            try { BlockFullCombo(gm); }
            catch (Exception ex) { ModLog.Warn("ListenRepeat full combo", ex); }
            try
            {
                double now = GameplayContext.CueTime(gm);
                double speed = gm.SongSpeed > 0 ? gm.SongSpeed : 1.0;
                double lead = MarkerLength * speed;
                if (double.IsNaN(_lastTime) || now < _lastTime - 0.05 || now > _lastTime + 0.5)
                {
                    _mi = 0; while (_mi < _calls.Count && _calls[_mi].CallStart - lead <= now) _mi++;
                    _ti = 0; while (_ti < _answers.Count && _answers[_ti].Start - lead <= now) _ti++;
                }
                _lastTime = now;
                while (_mi < _calls.Count && _calls[_mi].CallStart - lead <= now)
                {
                    if (_calls[_mi].CallStart > now) CueLayer.One.Bank.Play("listen", 0.7f);
                    _mi++;
                }
                while (_ti < _answers.Count && _answers[_ti].Start - lead <= now)
                {
                    if (_answers[_ti].Start > now) CueLayer.One.Bank.Play("yourturn", 0.7f);
                    _ti++;
                }
                Duck(gm, now, speed);
            }
            catch (Exception ex) { ModLog.Warn("ListenRepeat.Tick", ex); }
        }

        // Duck Music During Listen: the song's mixer goes down by Ducking Amount while a
        // call plays and back up for the answer, with a short ramp on each side. YARG keeps the mixer at 1.0
        // and fades it only when a song fails or Auto Calibrate Video changes on pause, so nothing is
        // touched while paused or failed, and the mixer is only set when the level changes.
        const double DuckRamp = 0.25;
        static readonly System.Reflection.FieldInfo _mixerField =
            HarmonyLib.AccessTools.Field(typeof(YARG.Gameplay.GameManager), "_mixer");
        static object _duckMixer;
        static double _duckApplied = 1.0;

        static void Duck(YARG.Gameplay.GameManager gm, double now, double speed)
        {
            if (gm.Paused || gm.PlayerHasFailed || _mixerField == null) return;
            var mixer = _mixerField.GetValue(gm) as YARG.Core.Audio.StemMixer;
            if (mixer == null) return;
            if (!ReferenceEquals(mixer, _duckMixer)) { _duckMixer = mixer; _duckApplied = 1.0; }
            double depth = 0;
            if (AccessSettings.Current.DuckMusic)
            {
                double ramp = DuckRamp * speed;
                foreach (var g in _calls)
                {
                    if (g.CallStart - ramp > now) break;
                    if (g.CallEnd <= now) continue;
                    // Fully down at the call's start, fully up at the answer's start.
                    double d = Math.Min((now - (g.CallStart - ramp)) / ramp, (g.CallEnd - now) / ramp);
                    depth = Math.Max(depth, Math.Min(1.0, d));
                }
            }
            double amount = AccessSettings.Current.DuckAmount / 100.0;
            double level = 1.0 - amount * depth;
            if (Math.Abs(level - _duckApplied) < 0.002) return;
            _duckApplied = level;
            mixer.SetVolume(level);
        }

        public static double DuckLevel => _duckApplied;

    }
}
