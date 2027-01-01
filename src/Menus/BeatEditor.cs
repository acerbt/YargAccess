using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using YARG.Core.Audio;
using YARG.Core.Chart;
using YargAccess.Audio;

namespace YargAccess
{
    // The beat editor (Control+F10 in a song's pause menu, or from a song's difficulty screen). It edits where one chart's bar lines
    // and beats fall, for the bar Look-ahead and the beat ticks, and keeps the edits in BeatOverrides. The chart itself is never
    // changed. It starts from the chart's own markers, and a saved edit covers only the stretches where they differ.
    //
    // The cursor is a time in seconds, and the keys follow Reaper with the OSARA keymap. Left and Right move by a pixel, a small step
    // of time that Equals and Minus make smaller and larger. Control+Page Up and Down move by beat and Page Up and Down by bar, to the
    // same place in the next beat or bar. Alt+Shift+Left and Right move by a musical unit, a part of a beat that the number keys set.
    // Alt+Home and Alt+End go to the start of the current and of the next bar, Home and End to the first and last marker, and Shift+
    // Semicolon and Shift+Apostrophe to the previous and next marker. Control+G goes to a bar and beat, a time or a tick. B drops a
    // bar line at the cursor and N a beat marker (on a marker, they turn it into one); the comma and period keys (or the brackets) move the marker at the cursor
    // by a pixel, and Delete removes it. Space plays from the cursor, or stops and returns it; Control+Space plays, or pauses and
    // leaves the cursor where playback is. Moving the cursor moves playback with it. Control+Z and Control+Y undo and redo, Control+S
    // saves, F5 or Control+R reloads the saved edits and Control+Q leaves. F4 opens the menu; Escape clears a selection first.
    public static class BeatEditor
    {
        public static bool IsOpen { get; private set; }
        static int _openedFrame = -1, _closedFrame = -1;
        public static bool HoldsEscape => IsOpen || Time.frameCount == _closedFrame;

        enum Mode { Main, Menu, GoTo, Confirm, Fix, Pick }
        enum Play { Idle, Playing }

        static Mode _mode;
        static Play _play;
        static YARG.Gameplay.GameManager _gm;
        static YARG.Core.Song.SongEntry _song;
        static bool _fromMenu;
        static SongChart _chart;
        static string _hash;
        static List<BeatGrid.Mark> _own = new List<BeatGrid.Mark>();
        static List<BeatGrid.Mark> _marks = new List<BeatGrid.Mark>();
        static double _cursor;
        static bool _dirty;
        // The selection D, H and T work on, set with the bracket keys: seconds, NaN for an end that is not set.
        static double _selFrom = double.NaN, _selTo = double.NaN;
        // Time signatures set here (see BeatOverrides).
        static List<BeatFix.SigAt> _sigs = new List<BeatFix.SigAt>();
        // Stretches with a click or Look-ahead bar lines of their own, apart from the markers.
        static List<BeatFix.Layer> _clickLayers = new List<BeatFix.Layer>(), _lookLayers = new List<BeatFix.Layer>();
        // The answer marks (milliseconds of bar starts): Listen and Repeat answers on a marked bar (see ListenRepeat.PlanBars).
        static List<int> _resets = new List<int>();
        static bool _pendingExit;
        static readonly System.Text.StringBuilder _typed = new System.Text.StringBuilder();

        static void Say(string text, bool interrupt = true) { Captions.SayIn(Loc.T("Beat editor"), () => IsOpen, text, interrupt); }

        public static void Reset() { Shut(false); }

        // ---- opening and closing ----

        // From a song's pause menu: the chart that is playing.
        public static void Open() { OpenFor(null); }

        // From the difficulty menu, for the song picked there: the chart is loaded from the song itself.
        public static void OpenFor(YARG.Core.Song.SongEntry picked)
        {
            if (IsOpen) return;
            try
            {
                _fromMenu = picked != null;
                if (_fromMenu)
                {
                    _gm = null;
                    _song = picked;
                    try { _chart = picked.LoadChart(); } catch (Exception ex) { ModLog.Warn("BeatEditor.LoadChart", ex); _chart = null; }
                    if (_chart == null) { Captions.Say(Loc.T("This song's chart could not be loaded for editing"), true); return; }
                    _hash = picked.Hash.ToString();
                }
                else
                {
                    _gm = GameplayContext.Manager;
                    if (_gm == null || _gm.Chart == null || _gm.Song == null) return;
                    _song = _gm.Song;
                    _chart = _gm.Chart;
                    _hash = SongKey.CurrentHash();
                }
                if (_hash == null) { Captions.Say(Loc.T("This song has no chart hash, so beat edits cannot be saved for it"), true); return; }
                _own = BeatGrid.Own(_chart.SyncTrack, SongSeconds());
                if (_own.Count < 2) { Captions.Say(Loc.T("This song has no beat markers to edit"), true); return; }
                Load();
                _sections = EditorNav.Sections(_chart);
                _cursor = _marks[0].Time;
                _mode = Mode.Main;
                _play = Play.Idle;
                _selFrom = _selTo = double.NaN;
                IsOpen = true;
                _openedFrame = Time.frameCount;
                var tk = Keyboard.current;
                if (tk != null) { tk.onTextInput -= OnText; tk.onTextInput += OnText; }
                Say(Loc.F("Beat editor. {0}. Basic controls: Left and Right move by a pixel, Page Up and Page Down by bar, B drops a bar line and N a beat marker, Space plays or stops, F4 opens the menu. Press F1 for help.", Describe()));
            }
            catch (Exception ex) { ModLog.Warn("BeatEditor.Open", ex); IsOpen = false; }
        }

        static void Shut(bool say)
        {
            bool was = IsOpen;
            IsOpen = false;
            try { var tk = Keyboard.current; if (tk != null) tk.onTextInput -= OnText; } catch { }
            _closedFrame = Time.frameCount;
            StopAudio();
            FreeClick();
            if (was && say) Captions.Say(Loc.T("Beat editor closed"), true);
            if (was && _fromMenu) { _fromMenu = false; AccessibilityModifiers.EditorClosed(true); }
        }

        // The saved edits on the chart's own markers, with no history.
        static void Load()
        {
            var saved = BeatOverrides.For(_hash);
            _marks = saved != null ? BeatGrid.Resolve(_own, saved) : Copy(_own);
            var ss = BeatOverrides.Sigs(_hash);
            _sigs = ss != null ? new List<BeatFix.SigAt>(ss) : new List<BeatFix.SigAt>();
            _clickLayers = new List<BeatFix.Layer>(BeatOverrides.Layers(_hash, false) ?? new List<BeatFix.Layer>());
            _lookLayers = new List<BeatFix.Layer>(BeatOverrides.Layers(_hash, true) ?? new List<BeatFix.Layer>());
            var rs = BeatOverrides.Resets(_hash);
            _resets = rs != null ? new List<int>(rs) : new List<int>();
            ClearHistory();
            _dirty = false;
        }

        static List<BeatGrid.Mark> Copy(List<BeatGrid.Mark> l) { return new List<BeatGrid.Mark>(l); }

        // ---- where the cursor is ----

        const double Near = 0.0005;

        static string Sec(double t) { return t.ToString("0.000", CultureInfo.InvariantCulture); }

        // The marker at a time, or -1.
        static int IndexAt(double t)
        {
            for (int i = 0; i < _marks.Count; i++)
            {
                if (Math.Abs(_marks[i].Time - t) < Near) return i;
                if (_marks[i].Time > t + Near) break;
            }
            return -1;
        }

        // The last marker at or before a time, or -1.
        static int LastAt(double t)
        {
            int at = -1;
            for (int i = 0; i < _marks.Count; i++)
            {
                if (_marks[i].Time <= t + Near) at = i; else break;
            }
            return at;
        }

        static int BarStart(int idx)
        {
            while (idx > 0 && !_marks[idx].Bar) idx--;
            return idx;
        }

        static int BeatsIn(int start)
        {
            int e = start + 1;
            while (e < _marks.Count && !_marks[e].Bar) e++;
            return e - start;
        }

        // The bar number of a marker: the first marker starts bar 1 whether or not it is a bar line.
        static int BarNo(int idx)
        {
            int n = 0;
            for (int k = 0; k <= idx; k++) if (k == 0 || _marks[k].Bar) n++;
            return n;
        }

        // The index of the first marker of a bar number, or -1.
        static int StartOfBar(int bar)
        {
            int n = 0;
            for (int k = 0; k < _marks.Count; k++)
            {
                if (k == 0 || _marks[k].Bar) n++;
                if (n == bar) return k;
            }
            return -1;
        }

        static string Where(int idx)
        {
            int start = BarStart(idx);
            return Loc.F("Bar {0}, beat {1}", BarNo(idx), idx - start + 1);
        }

        // What was last said about the cursor's place: the bar, the beat and the percent through the beat. After a move only what
        // differs from it is said, so moving to the next bar on the same beat says only the bar.
        static int _sBar = -1, _sBeat = -1;
        static string _sPct = "";

        static string Pct(double p)
        {
            // Whole percents only, as Reaper says them; never 100, that is the next beat.
            double r = Math.Min(99.0, Math.Max(0.0, Math.Round(p)));
            return r.ToString("0", CultureInfo.InvariantCulture);
        }

        // The cursor as bar, beat and percent through the beat; false before the first marker.
        static bool Place(out int bar, out int beat, out string pct)
        {
            bar = beat = 0;
            pct = "";
            int last = LastAt(_cursor);
            if (last < 0) return false;
            bar = BarNo(last);
            beat = last - BarStart(last) + 1;
            double gap = Gap(last);
            pct = Pct(gap > 0.0005 ? (_cursor - _marks[last].Time) / gap * 100.0 : 0.0);
            return true;
        }

        static void Cache()
        {
            int b, k;
            string p;
            if (Place(out b, out k, out p)) { _sBar = b; _sBeat = k; _sPct = p; }
            else { _sBar = _sBeat = -1; _sPct = ""; }
        }

        // The short version, after a move: only the parts of the place that changed, and what kind of marker the cursor is on.
        static string Brief()
        {
            int bar, beat;
            string pct;
            if (!Place(out bar, out beat, out pct)) { Cache(); return Loc.F("{0} seconds, before the first marker", Sec(_cursor)); }
            var parts = new List<string>();
            if (bar != _sBar) parts.Add(Loc.F("bar {0}", bar));
            if (beat != _sBeat) parts.Add(Loc.F("beat {0}", beat));
            if (pct != _sPct) parts.Add(Loc.F("{0} percent", pct));
            int at = IndexAt(_cursor);
            if (at >= 0) parts.Add(_marks[at].Bar ? Loc.T("bar line") : Loc.T("beat marker"));
            if (at >= 0 && _marks[at].Bar && ResetAt(_marks[at].Time) >= 0) parts.Add(Loc.T("Listen and Repeat answer mark"));
            _sBar = bar; _sBeat = beat; _sPct = pct;
            // Nothing changed (a move of less than a percent): say nothing, as Reaper does.
            return string.Join(", ", parts.ToArray());
        }

        static string Describe()
        {
            string s = DescribeFull();
            Cache();
            return s;
        }

        static string DescribeFull()
        {
            int at = IndexAt(_cursor);
            if (at >= 0)
            {
                var m = _marks[at];
                string s = Where(at) + ". " + (m.Bar ? Loc.F("Bar line, {0} beats", BeatsIn(at)) : Loc.T("Beat marker")) + ". " + Loc.F("{0} seconds", Sec(m.Time));
                if (m.Bar)
                    foreach (var sa in _sigs)
                        if (sa.Num > 0 && Math.Abs(sa.Ms - BeatGrid.Ms(m.Time)) <= 2) s += ". " + Loc.F("{0} over {1} time starts here", sa.Num, sa.Den);
                foreach (var l in _clickLayers)
                    if (Math.Abs(l.FromMs - BeatGrid.Ms(m.Time)) <= 2) s += ". " + Loc.F("Its own click from here, {0} over {1}", l.Num, l.Den);
                foreach (var l in _lookLayers)
                    if (Math.Abs(l.FromMs - BeatGrid.Ms(m.Time)) <= 2) s += ". " + Loc.F("Its own look-ahead bars from here, {0} over {1}", l.Num, l.Den);
                if (m.Bar && ResetAt(m.Time) >= 0) s += ". " + Loc.T("Listen and Repeat answer mark");
                if (at > 0) s += ". " + Loc.F("{0} milliseconds after the marker before", Math.Round((m.Time - _marks[at - 1].Time) * 1000.0).ToString(CultureInfo.InvariantCulture));
                return s;
            }
            int last = LastAt(_cursor);
            if (last < 0) return Loc.F("{0} seconds, before the first marker", Sec(_cursor));
            int pb, pk;
            string pp;
            Place(out pb, out pk, out pp);
            return Loc.F("{0} seconds", Sec(_cursor)) + ". " + Loc.F("{0} percent after {1}", pp, Where(last));
        }

        // Moves the cursor; while playing, playback moves with it.
        static void MoveTo(double t, bool speak = true)
        {
            _cursor = Math.Max(0.0, t);
            if (_play == Play.Playing && _mixer != null)
            {
                _from = _cursor;
                _startTime = _cursor;
                Call("SetPosition", _from + Offset());
            }
            if (speak) { string said = Brief(); if (said.Length > 0) Say(said); }
            if (_play == Play.Playing) _clickLast = _cursor;
        }

        static void MoveMarker(int idx)
        {
            if (idx < 0 || idx >= _marks.Count) return;
            MoveTo(_marks[idx].Time);
        }

        static void StepMarker(int dir)
        {
            int at = IndexAt(_cursor);
            if (at < 0)
            {
                int last = LastAt(_cursor);
                at = dir > 0 ? last + 1 : last;
                if (at < 0 || at >= _marks.Count) { Say(dir > 0 ? Loc.T("No marker after this") : Loc.T("No marker before this")); return; }
                MoveMarker(at);
                return;
            }
            int to = at + dir;
            if (to < 0 || to >= _marks.Count) { Say(dir > 0 ? Loc.T("No marker after this") : Loc.T("No marker before this")); return; }
            MoveMarker(to);
        }

        // ---- the pixel and the musical unit ----

        // The pixel is a part of a beat, never finer than a MIDI tick (480 to a beat, 100 per beat is the usual), so the same step is the same part of every beat at any tempo.
        static readonly double[] Pixels = { 100.0 / 480, 0.5, 1, 2, 5, 10, 25, 50 };
        static int _pixel = 2;

        // The pixel in milliseconds at the cursor's beat (Shift: a tenth of it), at least a millisecond.
        static int PixelMs(bool fine)
        {
            int at = LastAt(_cursor);
            double gap = at >= 0 ? Gap(at) : 0.5;
            double tick = gap * 1000.0 / 480.0; // the MIDI's own precision: 480 ticks to a quarter note
            double ms = Math.Max(tick, gap * 1000.0 * Pixels[_pixel] / 100.0 * (fine ? 0.1 : 1.0));
            return Math.Max(1, (int) Math.Round(ms));
        }

        static string Pct2(double p) { return p.ToString("0.##", CultureInfo.InvariantCulture); }

        // How many pixels make a beat: 100 divided by the pixel's percent. Equals raises it (a finer pixel), Minus lowers it.
        static string PerBeat() { return Pct2(100.0 / Pixels[_pixel]); }

        static void Zoom(int dir)
        {
            int to = Math.Max(0, Math.Min(Pixels.Length - 1, _pixel + dir));
            if (to == _pixel) { Say(Loc.F("{0} pixels per beat, the {1} possible", PerBeat(), dir < 0 ? Loc.T("most") : Loc.T("fewest"))); return; }
            _pixel = to;
            Say(Loc.F("{0} pixels per beat", PerBeat()));
        }

        // The musical unit, set with Control+Shift and a number: the note value the grid steps by. A beat marker stands for the chart's
        // beat note (a quarter note in 4/4, an eighth in 6/8), so a whole note is that many beats. The order is as the number keys
        // go: 1 whole, 2 half, 3 thirty-second, 4 quarter, 5 quarter triplet, 6 sixteenth, 7 sixteenth triplet, 8 eighth, 9 eighth
        // triplet, 0 thirty-second triplet.
        static string UnitName(int i)
        {
            string note;
            switch (i)
            {
                case 0: note = Loc.T("whole"); break;
                case 1: note = Loc.T("half"); break;
                case 2: case 9: note = Loc.T("32nd"); break;
                case 3: case 4: note = Loc.T("quarter"); break;
                case 5: case 6: note = Loc.T("16th"); break;
                default: note = Loc.T("8th"); break;
            }
            return (i == 4 || i == 6 || i == 8 || i == 9) ? Loc.F("{0} triplet", note) : note;
        }

        // Each unit's length as a part of a whole note.
        static readonly double[] UnitWhole = { 1.0, 0.5, 1.0 / 32, 0.25, 1.0 / 6, 1.0 / 16, 1.0 / 24, 1.0 / 8, 1.0 / 12, 1.0 / 48 };
        static int _unit = 3;

        // Number 1 to 10 (10 is the 0 key).
        static void SetUnit(int number)
        {
            _unit = (number - 1) % 10;
            Say(Loc.F("Grid {0}", UnitName(_unit)));
        }

        // The bottom number of the chart's time signature at a time, the note that one beat marker stands for.
        static double DenAt(double time)
        {
            try
            {
                var sync = _chart.SyncTrack;
                uint tick = CueLead.TickAt(sync, time);
                var ts = sync.TimeSignatures;
                uint den = 4;
                for (int n = 0; ts != null && n < ts.Count; n++)
                {
                    if (ts[n].Tick > tick) break;
                    if (ts[n].Denominator != 0) den = ts[n].Denominator;
                }
                return den;
            }
            catch { return 4; }
        }

        // The beat the cursor is in: the marker before it and the length of the beat, which is the gap to the next marker (the one
        // before's gap after the last marker). False before the first marker.
        static bool BeatAt(double t, out int idx, out double len)
        {
            idx = LastAt(t);
            len = 0;
            if (idx < 0) return false;
            len = Gap(idx);
            return len > 0.0005;
        }

        static double Gap(int idx)
        {
            if (idx + 1 < _marks.Count) return _marks[idx + 1].Time - _marks[idx].Time;
            if (idx > 0) return _marks[idx].Time - _marks[idx - 1].Time;
            return 0.5;
        }

        // A place in beats: the marker's number plus how far it is through the beat. Before the first marker it is negative.
        static double Coord(double t)
        {
            int idx = LastAt(t);
            if (idx < 0) return (t - _marks[0].Time) / Math.Max(0.001, Gap(0));
            return idx + (t - _marks[idx].Time) / Math.Max(0.001, Gap(idx));
        }

        // The time of a place in beats; a whole number is the marker's own time, and any other is rounded to a millisecond.
        static double TimeOfCoord(double c)
        {
            int i = (int) Math.Floor(c + 1e-9);
            double f = c - i;
            if (Math.Abs(f) < 1e-6 || Math.Abs(f - 1.0) < 1e-6)
            {
                int whole = (int) Math.Round(c);
                if (whole >= 0 && whole < _marks.Count) return _marks[whole].Time;
            }
            i = Math.Max(0, Math.Min(_marks.Count - 1, i));
            return Math.Round((_marks[i].Time + (c - i) * Gap(i)) * 1000.0) / 1000.0;
        }

        // Alt+Shift+Left and Right: to the next place the musical unit gives, counted from the start of the bar. A bar that ends
        // before the unit does has its last place at the next bar line.
        static void StepUnit(int dir)
        {
            if (_marks.Count < 2) return;
            double u = UnitWhole[_unit] * DenAt(_cursor);
            int idx = Math.Max(0, LastAt(_cursor));
            int bs = BarStart(idx);
            int next = bs + 1;
            while (next < _marks.Count && !_marks[next].Bar) next++;
            double y = Coord(_cursor) - bs;
            double eps = 0.004 / u; // in units: the cursor is on a place if it is within 0.4% of a beat of it (ms rounding)
            double target;
            if (dir > 0)
            {
                target = bs + (Math.Floor(y / u + eps) + 1.0) * u;
                if (target >= next - 0.004)
                {
                    if (next >= _marks.Count) { Say(Loc.T("No marker after this")); return; }
                    target = next;
                }
            }
            else
            {
                double k = Math.Ceiling(y / u - eps) - 1.0;
                if (k < 0)
                {
                    if (bs == 0) { Say(Loc.T("No marker before this")); return; }
                    int pb = BarStart(bs - 1);
                    target = pb + (Math.Ceiling((bs - pb) / u - eps) - 1.0) * u;
                }
                else target = bs + k * u;
            }
            MoveTo(TimeOfCoord(target));
        }

        // ---- the song's sections ----

        static List<EditorNav.Sec> _sections = new List<EditorNav.Sec>();

        static void GoSection(int i)
        {
            if (i < 0 || i >= _sections.Count) return;
            MoveTo(_sections[i].Time, false);
            Say(Loc.F("Section {0}: {1}", i + 1, _sections[i].Name) + ". " + Describe());
        }

        static void StepSection(int dir)
        {
            int to = EditorNav.Step(_sections, _cursor, dir);
            if (to < 0) { Say(dir > 0 ? Loc.T("No section after this") : Loc.T("No section before this")); return; }
            GoSection(to);
        }

        // A number key: the song's section of that number, 0 for the tenth.
        static void NumberSection(int number)
        {
            if (number > _sections.Count) { Say(Loc.F("This song has no section {0}", number)); return; }
            GoSection(number - 1);
        }

        // The time a whole percent into beat idx: the cursor's own percent, rounded, so a beat or bar move never leaves a stray
        // fraction of a percent (a new beat has its own length, so the same distance in time is a different percent).
        static double SamePercent(int idx, double frac, double fallbackLen)
        {
            double len = idx + 1 < _marks.Count ? _marks[idx + 1].Time - _marks[idx].Time : fallbackLen;
            double pct = Math.Min(99.0, Math.Max(0.0, Math.Round(frac * 100.0)));
            return Math.Round((_marks[idx].Time + len * pct / 100.0) * 1000.0) / 1000.0;
        }

        // Control+Page Up and Down: the same place in the previous or next beat.
        static void ByBeat(int dir)
        {
            int idx;
            double len;
            if (!BeatAt(_cursor, out idx, out len)) { if (dir > 0) MoveMarker(0); else Say(Loc.T("No marker before this")); return; }
            double off = _cursor - _marks[idx].Time;
            int to = idx + dir;
            if (to < 0 || to >= _marks.Count) { Say(dir > 0 ? Loc.T("No marker after this") : Loc.T("No marker before this")); return; }
            MoveTo(SamePercent(to, off / len, len));
        }

        // Page Up and Down: the same place in the previous or next bar, the same beat and the same distance into it.
        static void ByBar(int dir)
        {
            int idx;
            double len;
            if (!BeatAt(_cursor, out idx, out len)) { if (dir > 0) MoveMarker(0); else Say(Loc.T("No bar line before this")); return; }
            int start = BarStart(idx);
            int beat = idx - start;
            double off = _cursor - _marks[idx].Time;
            int to;
            if (dir < 0)
            {
                if (start == 0) { Say(Loc.T("No bar line before this")); return; }
                to = BarStart(start - 1);
            }
            else
            {
                to = start + 1;
                while (to < _marks.Count && !_marks[to].Bar) to++;
                if (to >= _marks.Count) { Say(Loc.T("No bar line after this")); return; }
            }
            int target = to + Math.Min(beat, BeatsIn(to) - 1);
            MoveTo(SamePercent(target, off / len, len));
        }

        // Alt+Home and Alt+End: the start of the current bar, and of the next one.
        static void StepBarLine(int dir)
        {
            int last = LastAt(_cursor);
            if (dir <= 0)
            {
                if (last < 0) { Say(Loc.T("No bar line before this")); return; }
                int bs = BarStart(last);
                // Already on the bar line: go to the one before it.
                if (Math.Abs(_marks[bs].Time - _cursor) < 0.0006)
                {
                    if (bs == 0) { Say(Loc.T("No bar line before this")); return; }
                    bs = BarStart(bs - 1);
                }
                MoveMarker(bs);
                return;
            }
            int to = Math.Max(last, -1) + 1;
            while (to < _marks.Count && !_marks[to].Bar) to++;
            if (to >= _marks.Count) { Say(Loc.T("No bar line after this")); return; }
            MoveMarker(to);
        }

        // ---- editing ----

        struct Snap
        {
            public List<BeatGrid.Mark> Marks;
            public List<BeatFix.SigAt> Sigs;
            public List<BeatFix.Layer> Click, Look;
        }

        static readonly List<Snap> _undo = new List<Snap>();
        static readonly List<Snap> _redo = new List<Snap>();

        static Snap Now() { return new Snap { Marks = Copy(_marks), Sigs = new List<BeatFix.SigAt>(_sigs), Click = _clickLayers, Look = _lookLayers }; }

        static void Remember()
        {
            _undo.Add(Now());
            if (_undo.Count > 200) _undo.RemoveAt(0);
            _redo.Clear();
            _dirty = true;
        }

        static void ClearHistory() { _undo.Clear(); _redo.Clear(); }

        static void Undo()
        {
            if (_undo.Count == 0) { Say(Loc.T("Nothing to undo")); return; }
            _redo.Add(Now());
            _marks = _undo[_undo.Count - 1].Marks;
            _sigs = _undo[_undo.Count - 1].Sigs;
            _clickLayers = _undo[_undo.Count - 1].Click;
            _lookLayers = _undo[_undo.Count - 1].Look;
            _undo.RemoveAt(_undo.Count - 1);
            _dirty = true;
            Say(Loc.T("Undone") + ". " + Describe());
        }

        static void Redo()
        {
            if (_redo.Count == 0) { Say(Loc.T("Nothing to redo")); return; }
            _undo.Add(Now());
            _marks = _redo[_redo.Count - 1].Marks;
            _sigs = _redo[_redo.Count - 1].Sigs;
            _clickLayers = _redo[_redo.Count - 1].Click;
            _lookLayers = _redo[_redo.Count - 1].Look;
            _redo.RemoveAt(_redo.Count - 1);
            _dirty = true;
            Say(Loc.T("Redone") + ". " + Describe());
        }

        static int ResetAt(double time)
        {
            int ms = BeatGrid.Ms(time);
            for (int i = 0; i < _resets.Count; i++) if (Math.Abs(_resets[i] - ms) <= 2) return i;
            return -1;
        }

        // R: Listen and Repeat answers on the bar at the cursor (the bar line at or before it); again takes the mark off.
        static void ToggleReset()
        {
            int i = IndexAt(_cursor);
            if (i < 0) i = LastAt(_cursor);
            while (i >= 0 && !_marks[i].Bar) i--;
            if (i < 0) { Say(Loc.T("No bar line at or before the cursor")); return; }
            int r = ResetAt(_marks[i].Time);
            if (r >= 0) { _resets.RemoveAt(r); Say(Loc.T("Answer mark removed")); }
            else { _resets.Add(BeatGrid.Ms(_marks[i].Time)); _resets.Sort(); Say(Loc.T("Answer mark added")); }
            _dirty = true;
        }

        // B and N: a bar line or a beat marker at the cursor; on a marker, it becomes one.
        static void Drop(bool bar)
        {
            double t = Math.Round(_cursor * 1000.0) / 1000.0;
            int at = IndexAt(_cursor);
            if (at >= 0)
            {
                if (_marks[at].Bar == bar) { Say(Describe()); return; }
                Remember();
                _marks[at] = new BeatGrid.Mark { Time = _marks[at].Time, Bar = bar };
                Say(Describe());
                return;
            }
            Remember();
            var m = new BeatGrid.Mark { Time = t, Bar = bar };
            int pos = 0;
            while (pos < _marks.Count && _marks[pos].Time < t) pos++;
            _marks.Insert(pos, m);
            _cursor = t;
            Say(Describe());
        }

        static void Remove()
        {
            int at = IndexAt(_cursor);
            if (at < 0) { Say(Loc.T("There is no marker here. B or N drops one.")); return; }
            if (_marks.Count <= 2) { Say(Loc.T("The last two markers stay")); return; }
            Remember();
            _marks.RemoveAt(at);
            Say(Loc.T("Marker removed") + ". " + Describe());
        }

        // The bracket keys: the marker at the cursor moves a pixel (Shift: a millisecond), but not past the markers beside it.
        static void Nudge(int ms)
        {
            int at = IndexAt(_cursor);
            if (at < 0) { Say(Loc.T("There is no marker here. B or N drops one.")); return; }
            double t = Math.Round(_marks[at].Time * 1000.0 + ms) / 1000.0;
            if (t < 0.0 || (at > 0 && t <= _marks[at - 1].Time + 0.0005) || (at + 1 < _marks.Count && t >= _marks[at + 1].Time - 0.0005))
            {
                Say(Loc.T("The marker cannot go past the marker beside it"));
                return;
            }
            Remember();
            _marks[at] = new BeatGrid.Mark { Time = t, Bar = _marks[at].Bar };
            MoveTo(t);
        }

        // ---- go to ----

        static string _text = "";

        static void OnText(char c)
        {
            if (!IsOpen || _mode != Mode.GoTo || _text.Length >= 24) return;
            c = char.ToLowerInvariant(c);
            if ((c >= '0' && c <= '9') || c == '.' || c == ':' || c == ',' || c == ' ' || c == 's' || c == 't') _typed.Append(c);
        }

        static void OpenGoTo()
        {
            _mode = Mode.GoTo;
            _text = "";
            _typed.Length = 0;
            Say(Loc.T("Go to. Type a bar, a bar and beat such as 12 3, a time such as 1:23.4 or 83.4s, or a tick such as t4800. Enter goes, Escape cancels."));
        }

        static bool Parse(string s, out double time, out string error)
        {
            time = 0;
            error = null;
            s = s.Trim().ToLowerInvariant();
            double d;
            if (s.Length == 0) { error = Loc.T("Nothing typed"); return false; }
            if (s[0] == 't')
            {
                uint tick;
                if (!uint.TryParse(s.Substring(1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out tick)) { error = Loc.T("That is not a bar, a time or a tick"); return false; }
                time = _chart.SyncTrack.TickToTime(tick);
                return true;
            }
            if (s.IndexOf(':') >= 0)
            {
                var p = s.TrimEnd('s').Split(':');
                int minutes;
                if (p.Length != 2 || !int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes) || !double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out d)) { error = Loc.T("That is not a bar, a time or a tick"); return false; }
                time = minutes * 60.0 + d;
                return true;
            }
            if (s[s.Length - 1] == 's')
            {
                if (!double.TryParse(s.Substring(0, s.Length - 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) { error = Loc.T("That is not a bar, a time or a tick"); return false; }
                time = d;
                return true;
            }
            var parts = s.Split(new[] { '.', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int bar, beat = 1;
            if (parts.Length < 1 || parts.Length > 2 || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out bar)
                || (parts.Length == 2 && !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out beat)) || bar < 1 || beat < 1)
            { error = Loc.T("That is not a bar, a time or a tick"); return false; }
            int start = StartOfBar(bar);
            if (start < 0) { error = Loc.F("There is no bar {0}", bar); return false; }
            int n = BeatsIn(start);
            if (beat > n) { error = Loc.F("Bar {0} has only {1} beats", bar, n); return false; }
            time = _marks[start + beat - 1].Time;
            return true;
        }

        static void GoToKeys(Keyboard kb)
        {
            if (_typed.Length > 0)
            {
                _text += _typed.ToString();
                if (_text.Length > 24) _text = _text.Substring(0, 24);
                _typed.Length = 0;
                Say(_text);
            }
            if (kb.backspaceKey.wasPressedThisFrame)
            {
                if (_text.Length > 0) _text = _text.Substring(0, _text.Length - 1);
                Say(_text.Length == 0 ? Loc.T("blank") : _text);
            }
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                double t;
                string error;
                if (!Parse(_text, out t, out error)) { Say(error); return; }
                _mode = Mode.Main;
                MoveTo(t);
            }
            else if (kb.escapeKey.wasPressedThisFrame)
            {
                _mode = Mode.Main;
                Say(Loc.T("Cancelled") + ". " + Describe());
            }
        }

        // ---- playback ----

        static Task<StemMixer> _loading;
        static StemMixer _mixer;
        static bool _wantPlay;
        static double _from, _startTime;

        static double Offset() { try { return _song.SongOffsetSeconds; } catch { return 0; } }

        static double SongSeconds()
        {
            try { if (_gm != null) return Math.Max(1.0, _gm.SongLength); } catch { }
            try
            {
                var p = _song.GetType().GetProperty("SongLengthSeconds");
                if (p != null) return Math.Max(1.0, Convert.ToDouble(p.GetValue(_song, null)));
            }
            catch { }
            return 600.0;
        }

        static void StopAudio()
        {
            _play = Play.Idle;
            _wantPlay = false;
            try { if (_mixer != null) _mixer.Dispose(); } catch { }
            _mixer = null;
            _loading = null;
        }

        static object Call(string name, params object[] args)
        {
            if (_mixer == null) return null;
            foreach (var m in _mixer.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (m.Name != name) continue;
                var ps = m.GetParameters();
                if (ps.Length < args.Length) continue;
                var full = new object[ps.Length];
                bool ok = true;
                for (int i = 0; i < ps.Length; i++)
                {
                    if (i < args.Length)
                    {
                        try { full[i] = Convert.ChangeType(args[i], ps[i].ParameterType); } catch { ok = false; break; }
                    }
                    else if (ps[i].HasDefaultValue) full[i] = ps[i].DefaultValue;
                    else if (ps[i].ParameterType == typeof(bool)) full[i] = false;
                    else { ok = false; break; }
                }
                if (!ok) continue;
                try { return m.Invoke(_mixer, full); } catch (Exception ex) { ModLog.Warn("BeatEditor." + name, ex); return null; }
            }
            return null;
        }

        static void PlayFrom(double chartTime)
        {
            _from = Math.Max(0, chartTime);
            _startTime = _from;
            if (_mixer == null)
            {
                _wantPlay = true;
                if (_loading == null)
                {
                    var song = _song;
                    double vol = YARG.Settings.SettingsManager.Settings.MusicPlayerVolume.Value;
                    _loading = Task.Run(() => song.LoadAudio(1f, vol, YARG.Settings.SettingsManager.Settings.CensorMatureContent.Value, SongStem.Crowd));
                    Say(Loc.T("Loading the song"));
                }
                return;
            }
            Call("SetPosition", _from + Offset());
            Call("Play");
            _play = Play.Playing;
            _clickLast = _from;
            Say(Loc.F("Playing from {0}", Describe()));
        }

        static double PlayheadTime()
        {
            object o = Call("GetPosition");
            return o is double ? (double) o - Offset() : _from;
        }

        // Space: stops when playing, and the cursor goes back to where playback last started; otherwise plays from the cursor.
        static void Space()
        {
            if (_play == Play.Playing)
            {
                Call("Pause");
                _play = Play.Idle;
                _cursor = _startTime;
                Say(Loc.F("Stopped, back at {0}", Describe()));
                return;
            }
            PlayFrom(_cursor);
        }

        // Control+Space: pauses when playing, and the cursor moves to where playback is; otherwise plays from the cursor.
        static void CtrlSpace()
        {
            if (_play == Play.Playing)
            {
                double at = Math.Max(0, PlayheadTime());
                Call("Pause");
                _play = Play.Idle;
                _cursor = at;
                Say(Loc.F("Paused at {0}", Describe()));
                return;
            }
            PlayFrom(_cursor);
        }

        // The click: a tick on each marker as playback passes it, a higher one on a bar line. C turns it on and off.
        static bool _click;
        static readonly int[] _clickSound = new int[2];
        static double _clickLast;

        static void ToggleClick()
        {
            _click = !_click;
            _clickLast = _play == Play.Playing ? PlayheadTime() : _cursor;
            Say(_click ? Loc.T("Click on") : Loc.T("Click off"));
        }

        static void FreeClick()
        {
            for (int i = 0; i < _clickSound.Length; i++)
            {
                if (_clickSound[i] != 0) { try { CuePlayer.Free(_clickSound[i]); } catch { } }
                _clickSound[i] = 0;
            }
        }

        static void ClickTick()
        {
            if (!_click || _play != Play.Playing || _marks == null || !CuePlayer.Ready) return;
            var bank = CueLayer.One.Bank;
            if (!bank.EnsureLoaded()) return;
            if (_clickSound[0] == 0)
            {
                var m = Metronome.Woodblock();
                _clickSound[0] = bank.LoadTick(m.Render(0));
                _clickSound[1] = bank.LoadTick(m.Render(1));
            }
            double now = PlayheadTime();
            if (now < _clickLast - 0.05 || now > _clickLast + 0.5) { _clickLast = now; return; }
            for (int k = LastAt(_clickLast) + 1; k >= 0 && k < _marks.Count && _marks[k].Time <= now; k++)
            {
                if (_marks[k].Time <= _clickLast || BeatFix.InLayer(_clickLayers, BeatGrid.Ms(_marks[k].Time))) continue;
                if (now - _marks[k].Time < 0.08) bank.PlayTick(_clickSound[_marks[k].Bar ? 0 : 1], _marks[k].Bar, 0.8f);
            }
            foreach (var c in LayerClicks())
                if (c.Key > _clickLast && c.Key <= now && now - c.Key < 0.08) bank.PlayTick(_clickSound[c.Value == 0 ? 0 : 1], c.Value == 0, 0.8f);
            _clickLast = now;
        }

        static List<BeatFix.Layer> _countedFor;
        static readonly List<KeyValuePair<double, int>> _layerClicks = new List<KeyValuePair<double, int>>();

        // Worked out again only when the stretches change (each change makes a new list).
        static List<KeyValuePair<double, int>> LayerClicks()
        {
            if (ReferenceEquals(_countedFor, _clickLayers)) return _layerClicks;
            _countedFor = _clickLayers;
            _layerClicks.Clear();
            var sync = _chart.SyncTrack;
            uint res = sync.Resolution > 0 ? sync.Resolution : 480;
            foreach (var l in _clickLayers)
                _layerClicks.AddRange(BeatFix.Counts(l, SongSeconds() + 2.0, res, t => CueLead.TickAt(sync, t), t => sync.TickToTime(t)));
            return _layerClicks;
        }

        static void ClearLayers()
        {
            _clickLayers = new List<BeatFix.Layer>();
            _lookLayers = new List<BeatFix.Layer>();
        }

        static void Poll()
        {
            ClickTick();
            if (_loading != null && _loading.IsCompleted && _mixer == null)
            {
                try { _mixer = _loading.Result; } catch (Exception ex) { ModLog.Warn("BeatEditor.Load", ex); }
                _loading = null;
                if (_mixer == null) { Say(Loc.T("The song's audio could not be loaded")); _wantPlay = false; }
                else if (_wantPlay) { _wantPlay = false; PlayFrom(_from); }
            }
        }

        // ---- the menu (Escape) ----

        static string[] MenuItems()
        {
            return new[]
            {
                Loc.T("Keep editing"), Loc.T("Quick play the song with these edits"), Loc.T("Save"), Loc.T("Save and exit"),
                Loc.T("Exit without saving"), Loc.T("Reload the saved edits"), Loc.T("Start over from the chart's own beats"),
                Loc.T("Fix bar lines that differ from the time signatures"), Loc.T("Start over from the time signatures"),
                Loc.T("Double the beat ticks"), Loc.T("Halve the beat ticks"), Loc.T("Set the time signature from here")
            };
        }
        const int MenuCount = 12;
        static int _item;

        static string MenuText() { return MenuItems()[_item] + ", " + Loc.F("{0} of {1}", _item + 1, MenuCount); }

        static void OpenMenu()
        {
            _mode = Mode.Menu;
            _item = 0;
            Say(Loc.T("Editor menu") + ". " + MenuText());
        }

        static bool Save()
        {
            var edits = BeatGrid.Encode(_own, _marks);
            if (!BeatOverrides.Set(_hash, edits) || !BeatOverrides.SetResets(_hash, _resets) || !BeatOverrides.SetSigs(_hash, _sigs)
                || !BeatOverrides.SetLayers(_hash, false, _clickLayers) || !BeatOverrides.SetLayers(_hash, true, _lookLayers)) { Say(Loc.T("The beat edits could not be saved")); return false; }
            _dirty = false;
            return true;
        }

        static void Choose()
        {
            switch (_item)
            {
                case 0: _mode = Mode.Main; Say(Loc.T("Editing") + ". " + Describe()); break;
                case 1: QuickPlay(); break;
                case 2: if (Save()) { _mode = Mode.Main; Say(Loc.T("Saved")); } break;
                case 3: if (Save()) Shut(true); break;
                case 4: Shut(true); break;
                case 5: RequestReload(); break;
                case 6: Remember(); _sigs.Clear(); ClearLayers(); _marks = Copy(_own); _cursor = _marks[0].Time; _mode = Mode.Main; Say(Loc.T("Back to the chart's own beats")); break;
                case 7: OpenFix(); break;
                case 8: StartFromSignatures(); break;
                case 9: OpenSpeed(true); break;
                case 10: OpenSpeed(false); break;
                case 11: OpenSignature(); break;
            }
        }

        // ---- lists the menu opens: which part, which time signature ----

        static string _pickTitle = "";
        static string[] _pickItems = new string[0];
        static int _pickAt;
        static Action<int> _pickDone;

        static void Pick(string title, string[] items, int at, Action<int> done)
        {
            _mode = Mode.Pick;
            _pickTitle = title;
            _pickItems = items;
            _pickAt = at;
            _pickDone = done;
            Say(title + " " + PickText());
        }

        static string PickText() { return _pickItems[_pickAt] + ", " + Loc.F("{0} of {1}", _pickAt + 1, _pickItems.Length); }

        static void PickKeys(Keyboard kb)
        {
            int n = _pickItems.Length;
            if (EditorNav.Rep(kb.upArrowKey)) { _pickAt = (_pickAt + n - 1) % n; Say(PickText()); }
            else if (EditorNav.Rep(kb.downArrowKey)) { _pickAt = (_pickAt + 1) % n; Say(PickText()); }
            else if (kb.homeKey.wasPressedThisFrame) { _pickAt = 0; Say(PickText()); }
            else if (kb.endKey.wasPressedThisFrame) { _pickAt = n - 1; Say(PickText()); }
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) { _mode = Mode.Main; _pickDone(_pickAt); }
            else if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) { _mode = Mode.Main; Say(Loc.T("Cancelled") + ". " + Describe()); }
        }

        // ---- beat tick speed and time signatures ----

        // The first marker of the bar the cursor is in.
        static int CursorBar() { return BarStart(Math.Max(0, LastAt(_cursor))); }

        // The start of the first section after a time, or past the end of the song.
        static double NextSection(double after)
        {
            foreach (var s in _sections) if (s.Time > after + 0.05) return s.Time;
            return SongSeconds() + 2.0;
        }

        static bool Selected { get { return !double.IsNaN(_selFrom) || !double.IsNaN(_selTo); } }

        static void ClearSelection() { _selFrom = _selTo = double.NaN; Say(Loc.T("Selection cleared")); }

        // The bracket keys. An end that would come before the start (or a start after the end) drops the other one.
        static void Select(bool start)
        {
            double t = _cursor;
            if (start) { _selFrom = t; if (_selTo <= t + Near) _selTo = double.NaN; }
            else { _selTo = t; if (_selFrom >= t - Near) _selFrom = double.NaN; }
            string s = start ? Loc.T("Selection start") : Loc.T("Selection end");
            if (!double.IsNaN(_selFrom) && !double.IsNaN(_selTo)) s += ". " + Loc.F("{0} seconds selected", Sec(_selTo - _selFrom));
            Say(s);
        }

        static void OpenSpeed(bool doubled)
        {
            _mode = Mode.Main;
            if (_marks.Count < 2) return;
            var what = new[] { Loc.T("Beat ticks only"), Loc.T("Beat ticks and bar lines") };
            Pick(doubled ? Loc.T("Double what?") : Loc.T("Halve what?"), what, 0, kind =>
            {
                if (Selected) { ChangeSpeed(doubled, kind == 1, -1); return; }
                var items = new[] { Loc.T("This bar"), Loc.T("To the next section"), Loc.T("To the end of the song"), Loc.T("The whole song") };
                Pick(Loc.T("Which part?"), items, 0, part => ChangeSpeed(doubled, kind == 1, part));
            });
        }

        static void ChangeSpeed(bool doubled, bool bars, int part)
        {
            int start = CursorBar();
            double from = _marks[start].Time, to = SongSeconds() + 2.0;
            if (part < 0)
            {
                from = double.IsNaN(_selFrom) ? 0.0 : _selFrom;
                if (!double.IsNaN(_selTo)) to = _selTo;
            }
            else if (part == 0)
            {
                // Half time with bar lines joins two bars, so "this bar" takes the one after it too.
                int next = start + 1;
                for (int left = bars && !doubled ? 2 : 1; left > 0; left--)
                {
                    while (next < _marks.Count && !_marks[next].Bar) next++;
                    if (left > 1) next++;
                }
                if (next < _marks.Count) to = _marks[next].Time;
            }
            else if (part == 1) to = NextSection(from);
            else if (part == 3) from = 0.0;
            var made = doubled
                ? (bars ? BeatFix.DoubleBars(_marks, from, to) : BeatFix.Double(_marks, from, to))
                : (bars ? BeatFix.HalveBars(_marks, from, to) : BeatFix.Halve(_marks, from, to));
            if (made.Count == _marks.Count) { Say(Loc.T("Nothing to change there")); return; }
            Remember();
            _marks = made;
            Say((doubled ? Loc.T("Beat ticks doubled") : Loc.T("Beat ticks halved")) + ". " + Describe());
        }

        static readonly int[][] Signatures =
        {
            new[] { 2, 4 }, new[] { 3, 4 }, new[] { 4, 4 }, new[] { 5, 4 }, new[] { 6, 4 }, new[] { 7, 4 }, new[] { 2, 2 },
            new[] { 3, 8 }, new[] { 4, 8 }, new[] { 5, 8 }, new[] { 6, 8 }, new[] { 7, 8 }, new[] { 9, 8 }, new[] { 11, 8 }, new[] { 12, 8 },
            new[] { 15, 8 }, new[] { 5, 16 }, new[] { 7, 16 }, new[] { 15, 16 }
        };

        static void OpenSignature()
        {
            _mode = Mode.Main;
            var targets = new[] { Loc.T("Click and bar look-ahead"), Loc.T("Click only"), Loc.T("Bar look-ahead only") };
            Pick(Loc.T("Change what?"), targets, 0, target =>
            {
                var names = new string[Signatures.Length + 1];
                for (int i = 0; i < Signatures.Length; i++) names[i] = Signatures[i][0] + "/" + Signatures[i][1];
                names[Signatures.Length] = Loc.T("Remove what was set here");
                Pick(Loc.T("Which time signature?"), names, 2, sig =>
                {
                    if (sig == Signatures.Length) { PickPart(part => WriteSignature(0, 4, 1.0, part, target)); return; }
                    // The last two fit the signature's bars into the chart's bar, however many counts that takes (6/8 twice
                    // in a slow 4/4 gives triplets).
                    var speeds = new[] { Loc.T("At the chart's tempo"), Loc.T("Double time"), Loc.T("Half time"),
                        Loc.T("Two bars in each chart bar"), Loc.T("One bar in each chart bar") };
                    double[] factors = { 1.0, 0.5, 2.0, -2.0, -1.0 };
                    Pick(Loc.T("How fast?"), speeds, BeatGrid.DoubleTime(_chart.SyncTrack) ? 1 : 0,
                        speed => PickPart(part => WriteSignature(Signatures[sig][0], Signatures[sig][1], factors[speed], part, target)));
                });
            });
        }

        // The selection if there is one (-1), else which part is asked.
        static void PickPart(Action<int> done)
        {
            if (Selected) done(-1);
            else Pick(Loc.T("Which part?"), new[] { Loc.T("This bar"), Loc.T("To the next section"), Loc.T("To the end of the song") }, 0, done);
        }

        // The length in ticks of the chart's own bar at a tick.
        static double ChartBar(SyncTrack sync, uint tick, uint res)
        {
            uint num = 4, den = 4;
            var ts = sync.TimeSignatures;
            for (int i = 0; ts != null && i < ts.Count && ts[i].Tick <= tick; i++)
                if (ts[i].Numerator != 0 && ts[i].Denominator != 0) { num = ts[i].Numerator; den = ts[i].Denominator; }
            return 4.0 * res * num / den * (BeatGrid.DoubleTime(sync) ? 0.5 : 1.0);
        }

        // Starts at the marker under the cursor, which becomes a down beat, else at the start of the cursor's bar.
        // num 0 removes. target: 0 markers, click and Look-ahead alike; 1 the click only; 2 the Look-ahead only.
        static void WriteSignature(int num, int den, double speed, int part, int target)
        {
            try
            {
                var sync = _chart.SyncTrack;
                int at = IndexAt(_cursor);
                double from = at >= 0 ? _marks[at].Time : _marks.Count > 0 ? _marks[CursorBar()].Time : _cursor;
                uint res = sync.Resolution > 0 ? sync.Resolution : 480;
                if (part < 0) from = !double.IsNaN(_selFrom) ? _selFrom : _marks[0].Time;
                uint tick = CueLead.TickAt(sync, from);
                double length = 4.0 * res / den * speed * num; // one bar of the new signature, in ticks
                if (num == 0) length = ChartBar(sync, tick, res);
                else if (speed < 0)
                {
                    // So many bars to one of the chart's: the counts are spread evenly over it.
                    length = ChartBar(sync, tick, res);
                    speed = length / (-speed * num) / (4.0 * res / den);
                }
                double to = part == 0 ? sync.TickToTime(tick + (uint) Math.Round(length))
                    : part == 1 ? NextSection(from)
                    : part < 0 && !double.IsNaN(_selTo) ? _selTo : SongSeconds() + 2.0;
                bool toEnd = part == 2 || (part < 0 && double.IsNaN(_selTo));
                int fromMs = BeatGrid.Ms(from), toMs = toEnd ? int.MaxValue : BeatGrid.Ms(to);
                if (toMs <= fromMs) { Say(Loc.T("Nothing to change there")); return; }
                if (target == 0 && num > 0)
                {
                    var made = BeatFix.Write(_marks, tick, to, num, den, speed, res, t => sync.TickToTime(t));
                    if (made.Count < 2) { Say(Loc.T("Nothing to change there")); return; }
                    Remember();
                    _marks = made;
                    _sigs = BeatFix.SetSig(_sigs, fromMs, toMs, num, den);
                    // What was set for one of the two alone gives way.
                    _clickLayers = BeatFix.SetLayer(_clickLayers, fromMs, toMs, 0, 4, 1.0);
                    _lookLayers = BeatFix.SetLayer(_lookLayers, fromMs, toMs, 0, 4, 1.0);
                }
                else
                {
                    Remember();
                    if (target != 2) _clickLayers = BeatFix.SetLayer(_clickLayers, fromMs, toMs, num, den, speed);
                    if (target != 1) _lookLayers = BeatFix.SetLayer(_lookLayers, fromMs, toMs, num, den, speed);
                    if (target == 0) _sigs = BeatFix.SetSig(_sigs, fromMs, toMs, 0, 0);
                }
                _cursor = from;
                string said = num == 0 ? Loc.T("Removed") : Loc.F("Time signature {0} over {1} written", num, den);
                Say(said + ". " + Describe());
            }
            catch (Exception ex) { ModLog.Warn("BeatEditor.WriteSignature", ex); }
        }

        // ---- bar lines from the time signatures (BeatFix) ----

        static List<BeatGrid.Mark> _signature = new List<BeatGrid.Mark>();
        static List<BeatFix.Place> _places = new List<BeatFix.Place>();
        static int _place;

        static List<BeatGrid.Mark> SignatureMarks()
        {
            try
            {
                var sync = _chart.SyncTrack;
                var sigs = new List<BeatFix.Signature>();
                var ts = sync.TimeSignatures;
                for (int i = 0; ts != null && i < ts.Count; i++)
                    sigs.Add(new BeatFix.Signature { Tick = ts[i].Tick, Num = (int) ts[i].Numerator, Den = (int) ts[i].Denominator });
                uint res = sync.Resolution > 0 ? sync.Resolution : 480;
                return BeatFix.FromSignatures(sigs, res, t => sync.TickToTime(t), SongSeconds());
            }
            catch (Exception ex) { ModLog.Warn("BeatEditor.SignatureMarks", ex); return new List<BeatGrid.Mark>(); }
        }

        static void StartFromSignatures()
        {
            var sig = SignatureMarks();
            _mode = Mode.Main;
            if (sig.Count < 2) { Say(Loc.T("This song has no time signatures")); return; }
            Remember();
            _sigs.Clear();
            ClearLayers();
            _marks = sig;
            _cursor = _marks[0].Time;
            Say(Loc.T("Markers rebuilt from the time signatures") + ". " + Describe());
        }

        static void OpenFix()
        {
            _signature = SignatureMarks();
            _mode = Mode.Main;
            if (_signature.Count < 2) { Say(Loc.T("This song has no time signatures")); return; }
            _places = BeatFix.Find(_marks, _signature);
            if (_places.Count == 0) { Say(Loc.T("The bar lines match the time signatures")); return; }
            _mode = Mode.Fix;
            _place = 0;
            GoToPlace();
            Say(Loc.F("Places where the bar lines differ from the time signatures: {0}. Up and Down move between them, Enter fixes one, A fixes all, Space plays, Escape goes back.", _places.Count) + " " + PlaceText());
        }

        // The cursor goes to the start of the place, and playback with it.
        static void GoToPlace()
        {
            MoveTo(Math.Max(_places[_place].From, _marks[0].Time), false);
        }

        static string PlaceText()
        {
            var p = _places[_place];
            int from = BarNo(Math.Max(0, LastAt(Math.Max(p.From, _marks[0].Time))));
            if (p.To == double.MaxValue)
                return Loc.F("Place {0} of {1}: bar {2} to the end. Bar lines only in the editor: {3}. Only in the time signatures: {4}", _place + 1, _places.Count, from, p.Extra, p.Missing);
            return Loc.F("Place {0} of {1}: bar {2} to bar {3}. Bar lines only in the editor: {4}. Only in the time signatures: {5}", _place + 1, _places.Count, from, BarNo(Math.Max(0, LastAt(p.To))), p.Extra, p.Missing);
        }

        // After a fix or an undo: the places are found again.
        static void Refind(string said)
        {
            _places = BeatFix.Find(_marks, _signature);
            if (_places.Count == 0) { _mode = Mode.Main; Say(Loc.T("Fixed. The bar lines match the time signatures now")); return; }
            _place = Math.Min(_place, _places.Count - 1);
            GoToPlace();
            Say(said + ". " + PlaceText());
        }

        static void FixKeys(Keyboard kb)
        {
            if (Ctrl(kb))
            {
                if (kb.zKey.wasPressedThisFrame) { Undo(); Refind(Loc.T("Undone")); }
                else if (kb.yKey.wasPressedThisFrame) { Redo(); Refind(Loc.T("Redone")); }
                else if (kb.sKey.wasPressedThisFrame) { if (Save()) Say(Loc.T("Saved")); }
                else if (kb.spaceKey.wasPressedThisFrame) CtrlSpace();
                return;
            }
            if (EditorNav.Rep(kb.upArrowKey)) { _place = (_place + _places.Count - 1) % _places.Count; GoToPlace(); Say(PlaceText()); }
            else if (EditorNav.Rep(kb.downArrowKey)) { _place = (_place + 1) % _places.Count; GoToPlace(); Say(PlaceText()); }
            else if (kb.spaceKey.wasPressedThisFrame) Space();
            else if (kb.cKey.wasPressedThisFrame) ToggleClick();
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                Remember();
                _marks = BeatFix.Apply(_marks, _signature, _places[_place]);
                Refind(Loc.T("Fixed"));
            }
            else if (kb.aKey.wasPressedThisFrame)
            {
                Remember();
                for (int n = 0; n < 1000 && _places.Count > 0; n++)
                {
                    _marks = BeatFix.Apply(_marks, _signature, _places[0]);
                    _places = BeatFix.Find(_marks, _signature);
                }
                Refind(Loc.T("Fixed"));
            }
            else if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) { _mode = Mode.Main; Say(Loc.T("Editing") + ". " + Describe()); }
        }

        // Saves, closes the editor and restarts the song, so the chart loads with the edited beats.
        static void QuickPlay()
        {
            if (!Save()) return;
            if (_fromMenu)
            {
                Shut(false);
                Captions.Say(Loc.T("Saved. Start the song and it will use these beat edits."), true);
                return;
            }
            var gm = _gm;
            Shut(false);
            try
            {
                var f = typeof(YARG.Gameplay.GameManager).GetField("_pauseMenu", BindingFlags.NonPublic | BindingFlags.Instance);
                var pm = f != null ? f.GetValue(gm) : null;
                var restart = pm != null ? pm.GetType().GetMethod("Restart", BindingFlags.Public | BindingFlags.Instance) : null;
                if (restart == null) { Captions.Say(Loc.T("Saved. The song could not be restarted from here, so restart it from the pause menu."), true); return; }
                Captions.Say(Loc.T("Saved. Restarting the song with these beat edits"), true);
                restart.Invoke(pm, null);
            }
            catch (Exception ex)
            {
                ModLog.Warn("BeatEditor.QuickPlay", ex);
                Captions.Say(Loc.T("Saved. The song could not be restarted from here, so restart it from the pause menu."), true);
            }
        }

        // Leaving or reloading with unsaved changes asks first: Enter discards them, S saves, Escape cancels.
        static void RequestExit()
        {
            if (!_dirty) { Shut(true); return; }
            _pendingExit = true;
            Ask();
        }

        static void RequestReload()
        {
            if (!_dirty) { DoReload(); return; }
            _pendingExit = false;
            Ask();
        }

        static void Ask()
        {
            _mode = Mode.Confirm;
            Say(Loc.T("There are unsaved changes. Enter discards them and continues, S saves first, Escape cancels."));
        }

        static void DoReload()
        {
            Load();
            _cursor = _marks[0].Time;
            _mode = Mode.Main;
            Say(Loc.T("Reloaded the saved edits") + ". " + Describe());
        }

        // ---- keys ----

        static bool Ctrl(Keyboard kb) { return kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed; }

        // Runs before the menu keys; true while the editor is open.
        public static bool Tick()
        {
            if (!IsOpen) return false;
            if (Time.frameCount == _openedFrame) return true;
            try
            {
                if (_fromMenu ? !DifficultySelectExtras.IsActive : (GameplayContext.Manager == null || !ReferenceEquals(GameplayContext.Manager, _gm))) { Shut(false); return false; }
                Poll();
                var kb = Keyboard.current;
                if (kb == null) return true;
                if (kb.f1Key.wasPressedThisFrame) { ShowHelp(); return true; }
                switch (_mode)
                {
                    case Mode.Main: MainKeys(kb); break;
                    case Mode.Menu: MenuKeys(kb); break;
                    case Mode.Confirm: ConfirmKeys(kb); break;
                    case Mode.Fix: FixKeys(kb); break;
                    case Mode.Pick: PickKeys(kb); break;
                    default: GoToKeys(kb); break;
                }
            }
            catch (Exception ex) { ModLog.Warn("BeatEditor.Tick", ex); Shut(false); }
            return true;
        }

        static void ShowHelp()
        {
            var lines = new List<string>();
            Action<string, string> L = (keys, what) => lines.Add(keys + ": " + what);
            lines.Add(Loc.T("Beat editor"));
            if (_mode == Mode.GoTo)
            {
                L(Loc.T("Type"), Loc.T("a bar, a bar and beat such as 12 3, a time such as 1:23.4 or 83.4s, or a tick such as t4800"));
                L(Loc.T("Enter"), Loc.T("go there"));
                L(Loc.T("Escape"), Loc.T("close without going"));
            }
            else if (_mode == Mode.Menu || _mode == Mode.Pick)
            {
                L(Loc.T("Up and Down"), Loc.T("move through the menu"));
                L(Loc.T("Enter"), Loc.T("choose"));
                L(Loc.T("Escape"), Loc.T("back to editing"));
            }
            else if (_mode == Mode.Fix)
            {
                L(Loc.T("Up and Down"), Loc.T("move between the places where the bar lines differ"));
                L(Loc.T("Enter"), Loc.T("fix this place"));
                L(Loc.T("A"), Loc.T("fix every place"));
                L(Loc.T("Space"), Loc.T("play from the cursor, or stop and return to where you started"));
                L(Loc.T("C"), Loc.T("turn the click on and off, a tick on every marker while playing, higher on bar lines"));
                L(Loc.T("Control Z and Control Y"), Loc.T("undo and redo"));
                L(Loc.T("Escape"), Loc.T("back to editing"));
            }
            else if (_mode == Mode.Confirm)
            {
                L(Loc.T("Enter"), Loc.T("discard the unsaved changes and go on"));
                L(Loc.T("S"), Loc.T("save, then go on"));
                L(Loc.T("Escape"), Loc.T("cancel"));
            }
            else
            {
                L(Loc.T("Left and Right"), Loc.T("move the cursor by a pixel, with Shift by a tenth of a pixel"));
                L(Loc.T("Equals and Minus"), Loc.T("make the pixel smaller and larger"));
                L(Loc.T("Control Page Up and Page Down"), Loc.T("the same place in the previous and next beat"));
                L(Loc.T("Page Up and Page Down"), Loc.T("the same place in the previous and next bar"));
                L(Loc.T("Alt Home and Alt End"), Loc.T("the start of the current bar and of the next bar"));
                L(Loc.T("Alt Shift Left and Right"), Loc.T("move by the musical unit"));
                L(Loc.T("Control Shift 1 to 9 and 0"), Loc.T("set the musical unit: whole note, half, thirty-second, quarter, quarter triplet, sixteenth, sixteenth triplet, eighth, eighth triplet, thirty-second triplet"));
                L(Loc.T("Semicolon and Apostrophe"), Loc.T("the previous and next section of the song"));
                L(Loc.T("1 to 9 and 0"), Loc.T("go to that section of the song, 0 for the tenth"));
                L(Loc.T("Shift Semicolon and Shift Apostrophe"), Loc.T("the previous and next marker"));
                L(Loc.T("Home and End"), Loc.T("the first and last marker"));
                L(Loc.T("Control G"), Loc.T("go to a bar and beat, a time or a tick"));
                L(Loc.T("B"), Loc.T("drop a bar line at the cursor, or make the marker there a bar line"));
                L(Loc.T("N"), Loc.T("drop a beat marker at the cursor, or make the marker there a beat marker"));
                L(Loc.T("Comma and Period"), Loc.T("move the marker at the cursor earlier or later by a pixel, with Shift by a tenth of a pixel"));
                L(Loc.T("Delete"), Loc.T("remove the marker at the cursor"));
                L(Loc.T("R"), Loc.T("Listen and Repeat answers on the bar at the cursor, or take that answer mark off"));
                L(Loc.T("Left and Right Bracket"), Loc.T("set the start and the end of the selection at the cursor"));
                L(Loc.T("Backslash"), Loc.T("clear the selection"));
                L(Loc.T("D"), Loc.T("double time, on the selection or a part you choose"));
                L(Loc.T("H"), Loc.T("half time, on the selection or a part you choose"));
                L(Loc.T("T"), Loc.T("set the time signature, on the selection or a part you choose"));
                L(Loc.T("P"), Loc.T("say the position in full"));
                L(Loc.T("C"), Loc.T("turn the click on and off, a tick on every marker while playing, higher on bar lines"));
                L(Loc.T("Space"), Loc.T("play from the cursor, or stop and return to where you started"));
                L(Loc.T("Control Space"), Loc.T("play from the cursor, or pause and move the cursor to where playback is"));
                L(Loc.T("Control Z and Control Y"), Loc.T("undo and redo"));
                L(Loc.T("Control S"), Loc.T("save"));
                L(Loc.T("F5 or Control R"), Loc.T("reload the saved edits"));
                L(Loc.T("Control Q"), Loc.T("exit"));
                L(Loc.T("F4"), Loc.T("the editor menu, with quick play, save and exit"));
                L(Loc.T("Escape"), Loc.T("clear the selection; with none, the editor menu"));
            }
            L(Loc.T("F1"), Loc.T("this help"));
            HelpList.Open(lines, "keyboard", true, () => Say(Loc.T("Editing") + ". " + (_mode == Mode.Menu ? MenuText() : _mode == Mode.Pick ? PickText() : _mode == Mode.Fix ? PlaceText() : Describe())));
        }

        static int StepMs(Keyboard kb)
        {
            return PixelMs(kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
        }

        static void MainKeys(Keyboard kb)
        {
            bool ctrl = Ctrl(kb);
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            bool alt = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
            if (ctrl && kb.qKey.wasPressedThisFrame) { RequestExit(); return; }
            if (kb.f5Key.wasPressedThisFrame || (ctrl && kb.rKey.wasPressedThisFrame)) { RequestReload(); return; }
            if (ctrl && kb.sKey.wasPressedThisFrame) { if (Save()) Say(Loc.T("Saved")); return; }
            if (ctrl && kb.zKey.wasPressedThisFrame) { if (shift) Redo(); else Undo(); return; }
            if (ctrl && kb.yKey.wasPressedThisFrame) { Redo(); return; }
            if (ctrl && kb.gKey.wasPressedThisFrame) { OpenGoTo(); return; }
            if (ctrl && kb.spaceKey.wasPressedThisFrame) { CtrlSpace(); return; }
            if (kb.spaceKey.wasPressedThisFrame) { Space(); return; }
            if (EditorNav.Rep(kb.commaKey)) { Nudge(-StepMs(kb)); return; }
            if (EditorNav.Rep(kb.periodKey)) { Nudge(StepMs(kb)); return; }
            if (EditorNav.Rep(kb.pageDownKey)) { if (ctrl) ByBeat(1); else ByBar(1); return; }
            if (EditorNav.Rep(kb.pageUpKey)) { if (ctrl) ByBeat(-1); else ByBar(-1); return; }
            if (ctrl && shift)
            {
                int unit = EditorNav.DigitPressed(kb);
                if (unit > 0) SetUnit(unit);
                return;
            }
            if (alt && !ctrl)
            {
                if (EditorNav.Rep(kb.homeKey)) { StepBarLine(0); return; }
                if (EditorNav.Rep(kb.endKey)) { StepBarLine(1); return; }
                if (shift && EditorNav.Rep(kb.rightArrowKey)) { StepUnit(1); return; }
                if (shift && EditorNav.Rep(kb.leftArrowKey)) { StepUnit(-1); return; }
            }
            if (!ctrl && !alt)
            {
                if (shift && EditorNav.Rep(kb.quoteKey)) { StepMarker(1); return; }
                if (shift && EditorNav.Rep(kb.semicolonKey)) { StepMarker(-1); return; }
                if (!shift)
                {
                    if (EditorNav.Rep(kb.quoteKey)) { StepSection(1); return; }
                    if (EditorNav.Rep(kb.semicolonKey)) { StepSection(-1); return; }
                    int number = EditorNav.DigitPressed(kb);
                    if (number > 0) { NumberSection(number); return; }
                    if (kb.bKey.wasPressedThisFrame) { Drop(true); return; }
                    if (kb.nKey.wasPressedThisFrame) { Drop(false); return; }
                    if (kb.pKey.wasPressedThisFrame) { Say(Describe()); return; }
                    if (kb.cKey.wasPressedThisFrame) { ToggleClick(); return; }
                    if (kb.dKey.wasPressedThisFrame) { OpenSpeed(true); return; }
                    if (kb.hKey.wasPressedThisFrame) { OpenSpeed(false); return; }
                    if (kb.tKey.wasPressedThisFrame) { OpenSignature(); return; }
                    if (kb.leftBracketKey.wasPressedThisFrame) { Select(true); return; }
                    if (kb.rightBracketKey.wasPressedThisFrame) { Select(false); return; }
                    if (kb.backslashKey.wasPressedThisFrame) { ClearSelection(); return; }
                    if (kb.rKey.wasPressedThisFrame) { ToggleReset(); return; }
                    if (EditorNav.Rep(kb.equalsKey) || EditorNav.Rep(kb.numpadPlusKey)) { Zoom(-1); return; }
                    if (EditorNav.Rep(kb.minusKey) || EditorNav.Rep(kb.numpadMinusKey)) { Zoom(1); return; }
                }
                if (EditorNav.Rep(kb.rightArrowKey)) { MoveTo(Math.Round(_cursor * 1000.0 + StepMs(kb)) / 1000.0); return; }
                if (EditorNav.Rep(kb.leftArrowKey)) { MoveTo(Math.Round(_cursor * 1000.0 - StepMs(kb)) / 1000.0); return; }
                if (kb.homeKey.wasPressedThisFrame) { MoveMarker(0); return; }
                if (kb.endKey.wasPressedThisFrame) { MoveMarker(_marks.Count - 1); return; }
                if (kb.deleteKey.wasPressedThisFrame) { Remove(); return; }
                if (kb.f4Key.wasPressedThisFrame || (kb.escapeKey.wasPressedThisFrame && !Selected)) { OpenMenu(); return; }
                if (kb.escapeKey.wasPressedThisFrame) { ClearSelection(); return; }
            }
        }

        static void ConfirmKeys(Keyboard kb)
        {
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { _dirty = false; if (_pendingExit) Shut(true); else DoReload(); }
            else if (kb.sKey.wasPressedThisFrame) { if (Save()) { if (_pendingExit) Shut(true); else DoReload(); } }
            else if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) { _mode = Mode.Main; Say(Loc.T("Cancelled") + ". " + Describe()); }
        }

        static void MenuKeys(Keyboard kb)
        {
            if (Ctrl(kb) && kb.qKey.wasPressedThisFrame) { RequestExit(); return; }
            if (kb.f5Key.wasPressedThisFrame || (Ctrl(kb) && kb.rKey.wasPressedThisFrame)) { RequestReload(); return; }
            if (kb.upArrowKey.wasPressedThisFrame) { _item = (_item + MenuCount - 1) % MenuCount; Say(MenuText()); }
            else if (kb.downArrowKey.wasPressedThisFrame) { _item = (_item + 1) % MenuCount; Say(MenuText()); }
            else if (kb.homeKey.wasPressedThisFrame) { _item = 0; Say(MenuText()); }
            else if (kb.endKey.wasPressedThisFrame) { _item = MenuCount - 1; Say(MenuText()); }
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Choose();
            else if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) { _mode = Mode.Main; Say(Loc.T("Editing") + ". " + Describe()); }
        }
    }
}

namespace YargAccess.Patches
{
    // Escape in the beat editor is the editor's menu, not the pause menu's resume.
    [HarmonyLib.HarmonyPatch(typeof(YARG.Gameplay.GameManager), "SetPaused")]
    static class BeatEditorPausePatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(YARG.Gameplay.GameManager), "SetPaused");

        static bool Prefix() => !BeatEditor.HoldsEscape;
    }
}
