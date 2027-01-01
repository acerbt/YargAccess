using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using YARG.Core.Audio;
using YARG.Core.Chart;
using YargAccess.Audio;

namespace YargAccess
{
    // The key change editor (F10 in a song's pause menu). It sets where the note sounds change key for one
    // chart, by bar and beat, and keeps them in KeyOverrides. It plays the song's own audio on a mixer of
    // its own, so the pause menu is only the way in; Escape here opens the editor's menu, not the pause menu.
    //
    // Main screen: Left and Right move by beat, Up and Down by bar, Home and End to the song's ends. While the
    // song plays, moving the cursor moves playback with it. Space plays from the cursor, or stops and takes the
    // cursor back to where playback last started; Control+Space plays from the cursor, or pauses and moves the
    // cursor to where playback is. Tab and Shift+Tab move between key changes, Enter opens the key change at the
    // cursor, Delete removes it, Control+Z and Control+Y undo and redo, Control+G goes to a bar and beat, = and - move the key at the cursor a semitone, M and Shift+M make it minor or major, A to G set the root and Shift+letter the sharp or flat, Control+S saves, F5 or Control+R
    // reloads the saved changes and Control+Q leaves the editor (both ask first when there are unsaved
    // changes). Escape opens the editor's menu.
    public static class KeyEditor
    {
        public static bool IsOpen { get; private set; }
        static int _openedFrame = -1, _closedFrame = -1;
        public static bool HoldsEscape => IsOpen || Time.frameCount == _closedFrame;

        enum Mode { Main, Menu, Popup, Confirm }
        enum Play { Idle, Playing, Paused }

        static Mode _mode;
        static Play _play;
        static YARG.Gameplay.GameManager _gm;
        static YARG.Core.Song.SongEntry _song;
        static bool _fromMenu;
        static SongChart _chart;
        static string _hash;
        static readonly List<uint> _beats = new List<uint>();
        static readonly List<int> _bars = new List<int>();
        static int _pos;
        static List<KeyOverrides.Change> _draft = new List<KeyOverrides.Change>();
        static bool _dirty;
        static bool _pendingExit;

        static void Say(string text, bool interrupt = true) { Captions.SayIn(Loc.T("Key change editor"), () => IsOpen, text, interrupt); }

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
                    try { _chart = picked.LoadChart(); } catch (Exception ex) { ModLog.Warn("KeyEditor.LoadChart", ex); _chart = null; }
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
                if (_hash == null) { Captions.Say(Loc.T("This song has no chart hash, so key changes cannot be saved for it"), true); return; }
                BuildGrid();
                _sections = EditorNav.Sections(_chart);
                LoadDraft(true);
                ClearHistory();
                _pos = 0;
                _mode = Mode.Main;
                _play = Play.Idle;
                _dirty = false;
                IsOpen = true;
                _openedFrame = Time.frameCount;
                var tk = Keyboard.current;
                if (tk != null) { tk.onTextInput -= OnText; tk.onTextInput += OnText; }
                Say(Loc.F("Key change editor. {0}. Basic controls: Left and Right move by beat, Up and Down by bar, Space plays or stops, Enter edits the key change here, Escape opens the menu. Press F1 for help.", Where()));
            }
            catch (Exception ex) { ModLog.Warn("KeyEditor.Open", ex); IsOpen = false; }
        }

        static void Shut(bool say)
        {
            bool was = IsOpen;
            IsOpen = false;
            try { var tk = Keyboard.current; if (tk != null) tk.onTextInput -= OnText; } catch { }
            _closedFrame = Time.frameCount;
            StopAudio();
            _popup = null;
            if (was && say) Captions.Say(Loc.T("Key change editor closed"), true);
            if (was && _fromMenu) { _fromMenu = false; AccessibilityModifiers.EditorClosed(); }
        }

        // ---- the beat grid ----

        static void BuildGrid()
        {
            _beats.Clear();
            _bars.Clear();
            var sync = _chart.SyncTrack;
            try
            {
                foreach (var b in sync.Beatlines)
                {
                    if (_beats.Count > 0 && b.Tick <= _beats[_beats.Count - 1]) continue;
                    if (b.Type == BeatlineType.Measure) _bars.Add(_beats.Count);
                    _beats.Add(b.Tick);
                }
            }
            catch { _beats.Clear(); _bars.Clear(); }
            if (_beats.Count < 2 || _bars.Count < 1)
            {
                _beats.Clear();
                _bars.Clear();
                uint res = sync.Resolution > 0 ? sync.Resolution : 480;
                uint last = CueLead.TickAt(sync, SongSeconds());
                var bars = ListenRepeat.BarTicks(sync, 0, last, 0);
                for (int i = 0; i < bars.Count; i++)
                {
                    _bars.Add(_beats.Count);
                    uint stop = i + 1 < bars.Count ? bars[i + 1] : bars[i] + 4 * res;
                    for (uint t = bars[i]; t < stop; t += res) _beats.Add(t);
                }
            }
            if (_bars.Count == 0 || _bars[0] != 0) _bars.Insert(0, 0);
        }

        static int BarIndex(int beat)
        {
            int b = 0;
            for (int i = 0; i < _bars.Count; i++) { if (_bars[i] <= beat) b = i; else break; }
            return b;
        }

        static string Where(int beat = -1)
        {
            if (beat < 0) beat = _pos;
            int bar = BarIndex(beat);
            return Loc.F("Bar {0}, beat {1}", bar + 1, beat - _bars[bar] + 1);
        }

        static int BeatAt(uint tick)
        {
            int lo = 0, hi = _beats.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (_beats[mid] <= tick) lo = mid; else hi = mid - 1;
            }
            return lo;
        }

        // ---- the key changes ----

        static void LoadDraft(bool detectIfNone)
        {
            _draft = new List<KeyOverrides.Change>();
            var saved = KeyOverrides.For(_hash);
            if (saved != null) { foreach (var c in saved) _draft.Add(c.Copy()); return; }
            if (!detectIfNone) return;
            DetectDraft();
        }

        static void DetectDraft()
        {
            _draft = new List<KeyOverrides.Change>();
            try
            {
                var found = KeyDetect.DetectSegments(_chart);
                if (found != null)
                    foreach (var s in found)
                        _draft.Add(new KeyOverrides.Change { Tick = _draft.Count == 0 ? 0 : CueLead.TickAt(_chart.SyncTrack, s.Start), Tonic = s.Tonic, Minor = s.Minor });
            }
            catch (Exception ex) { ModLog.Warn("KeyEditor.Detect", ex); }
            if (_draft.Count == 0) _draft.Add(new KeyOverrides.Change());
            // The keys as they are heard: a Tone Key chosen for the song moves the detected ones.
            int chosen = SongModifiers.Key(_hash);
            if (chosen >= 0) KeyOverrides.Transpose(_draft, chosen / 2, chosen % 2 == 1);
        }

        static KeyOverrides.Change At(uint tick)
        {
            KeyOverrides.Change cur = null;
            foreach (var c in _draft) if (c.Tick <= tick && (cur == null || c.Tick >= cur.Tick)) cur = c;
            return cur ?? (_draft.Count > 0 ? _draft[0] : null);
        }

        static KeyOverrides.Change Exactly(uint tick)
        {
            foreach (var c in _draft) if (c.Tick == tick) return c;
            return null;
        }

        static readonly string[] NoteNames = { "C", "C sharp", "D", "D sharp", "E", "F", "F sharp", "G", "G sharp", "A", "A sharp", "B" };
        static readonly string[] FlatNames = { "C", "D flat", "D", "E flat", "E", "F", "G flat", "G", "A flat", "A", "B flat", "B" };
        // The usual spelling of a key, as the Tone Key list has it: C sharp, E flat, F sharp, A flat, B flat.
        static readonly string[] KeyNames = { "C", "C sharp", "D", "E flat", "E", "F", "F sharp", "G", "A flat", "A", "B flat", "B" };
        static string Note(int midi) { return NoteNames[((midi % 12) + 12) % 12] + " " + (midi / 12 - 1); }
        // spell: 0 the usual spelling, 1 sharp, 2 flat.
        static string Root(int tonic, int spell = 0)
        {
            int t = ((tonic % 12) + 12) % 12;
            return spell == 1 ? NoteNames[t] : spell == 2 ? FlatNames[t] : KeyNames[t];
        }
        static bool IsNatural(int t) { t = ((t % 12) + 12) % 12; return t == 0 || t == 2 || t == 4 || t == 5 || t == 7 || t == 9 || t == 11; }
        // The spelling that is really in effect: naturals have none, and "usual" means the Tone Key list's spelling.
        static int Eff(int tonic, int spell)
        {
            int t = ((tonic % 12) + 12) % 12;
            if (IsNatural(t)) return 0;
            if (spell != 0) return spell;
            return t == 1 || t == 6 ? 1 : 2;
        }
        // Every root the Root row steps through, low to high, sharp spelling before flat: C, C sharp, D flat, D, ...
        static readonly int[][] RootList =
        {
            new[] { 0, 0 }, new[] { 1, 1 }, new[] { 1, 2 }, new[] { 2, 0 }, new[] { 3, 1 }, new[] { 3, 2 }, new[] { 4, 0 }, new[] { 5, 0 },
            new[] { 6, 1 }, new[] { 6, 2 }, new[] { 7, 0 }, new[] { 8, 1 }, new[] { 8, 2 }, new[] { 9, 0 }, new[] { 10, 1 }, new[] { 10, 2 }, new[] { 11, 0 }
        };
        static void StepRoot(KeyOverrides.Change c, int d, bool big)
        {
            if (big)
            {
                // Up or down a fifth, keeping the usual spelling of where it lands.
                c.Tonic = (((c.Tonic + d * 7) % 12) + 12) % 12;
                c.Spell = Eff(c.Tonic, 0);
                return;
            }
            int e = Eff(c.Tonic, c.Spell), at = 0;
            for (int i = 0; i < RootList.Length; i++) if (RootList[i][0] == c.Tonic && RootList[i][1] == e) at = i;
            var n = RootList[((at + d) % RootList.Length + RootList.Length) % RootList.Length];
            c.Tonic = n[0];
            c.Spell = n[1];
        }
        static string Tonality(bool minor) { return minor ? Loc.T("Minor") : Loc.T("Major"); }

        static string Describe(KeyOverrides.Change c)
        {
            if (c == null) return Loc.T("no key");
            if (!c.Custom) return Root(c.Tonic, c.Spell) + " " + Tonality(c.Minor);
            return Loc.F("custom scale, {0}, {1}, {2}, {3}, {4}", Note(c.Tones[0]), Note(c.Tones[1]), Note(c.Tones[2]), Note(c.Tones[3]), Note(c.Tones[4]));
        }

        // ---- the song's sections ----

        static List<EditorNav.Sec> _sections = new List<EditorNav.Sec>();

        static double PosTime() { return _chart.SyncTrack.TickToTime(_beats[_pos]); }

        static void GoSection(int i)
        {
            if (i < 0 || i >= _sections.Count) return;
            Move(BeatAt(CueLead.TickAt(_chart.SyncTrack, _sections[i].Time)), false);
            Say(Loc.F("Section {0}: {1}", i + 1, _sections[i].Name) + ". " + Where());
        }

        static void StepSection(int dir)
        {
            int to = EditorNav.Step(_sections, PosTime(), dir);
            if (to < 0) { Say(dir > 0 ? Loc.T("No section after this") : Loc.T("No section before this")); return; }
            GoSection(to);
        }

        static void NumberSection(int number)
        {
            if (number > _sections.Count) { Say(Loc.F("This song has no section {0}", number)); return; }
            GoSection(number - 1);
        }

        static void Move(int beat, bool full = true)
        {
            _pos = Math.Max(0, Math.Min(_beats.Count - 1, beat));
            // While playing, moving the cursor moves playback with it; stopping returns to the last place it started.
            if (_play == Play.Playing && _mixer != null)
            {
                _from = _chart.SyncTrack.TickToTime(_beats[_pos]);
                _startBeat = _pos;
                Call("SetPosition", _from + Offset());
            }
            var here = Exactly(_beats[_pos]);
            string text = Where() + ". " + Describe(At(_beats[_pos]));
            if (here != null) text += ". " + Loc.T("A key change starts here");
            if (full) Say(text);
        }

        // ---- playback ----

        static Task<StemMixer> _loading;
        static StemMixer _mixer;
        static bool _wantPlay;
        static double _from;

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
                        object a = args[i];
                        try { full[i] = Convert.ChangeType(a, ps[i].ParameterType); } catch { ok = false; break; }
                    }
                    else if (ps[i].HasDefaultValue) full[i] = ps[i].DefaultValue;
                    else if (ps[i].ParameterType == typeof(bool)) full[i] = false;
                    else { ok = false; break; }
                }
                if (!ok) continue;
                try { return m.Invoke(_mixer, full); } catch (Exception ex) { ModLog.Warn("KeyEditor." + name, ex); return null; }
            }
            return null;
        }

        static void PlayFrom(double chartTime)
        {
            _from = Math.Max(0, chartTime);
            _startBeat = BeatAt(CueLead.TickAt(_chart.SyncTrack, _from));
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
            Say(Loc.F("Playing from {0}", Where()));
        }

        static double PlayheadTime()
        {
            object o = Call("GetPosition");
            return o is double ? (double) o - Offset() : _from;
        }

        static int _startBeat;

        // Space: stops when playing, and the cursor goes back to where playback last started; otherwise plays
        // from the cursor.
        static void Space()
        {
            if (_play == Play.Playing)
            {
                Call("Pause");
                _play = Play.Idle;
                _pos = _startBeat;
                Say(Loc.F("Stopped, back at {0}", Where()));
                return;
            }
            PlayFrom(_chart.SyncTrack.TickToTime(_beats[_pos]));
        }

        // Control+Space: pauses when playing, and the cursor moves to the bar and beat playback is at; otherwise
        // plays from the cursor, which is where it paused.
        static void CtrlSpace()
        {
            if (_play == Play.Playing)
            {
                int at = BeatAt(CueLead.TickAt(_chart.SyncTrack, Math.Max(0, PlayheadTime())));
                Call("Pause");
                _play = Play.Idle;
                _pos = at;
                Say(Loc.F("Paused at {0}", Where()));
                return;
            }
            PlayFrom(_chart.SyncTrack.TickToTime(_beats[_pos]));
        }

        static void Poll()
        {
            if (_loading != null && _loading.IsCompleted && _mixer == null)
            {
                try { _mixer = _loading.Result; } catch (Exception ex) { ModLog.Warn("KeyEditor.Load", ex); }
                _loading = null;
                if (_mixer == null) { Say(Loc.T("The song's audio could not be loaded")); _wantPlay = false; }
                else if (_wantPlay) { _wantPlay = false; PlayFrom(_from); }
            }
        }

        // ---- editing one key change (the popup) ----

        class Row
        {
            public string Label;
            public Func<string> Value;
            public Action<int, bool> Adjust;
            public Action Activate;
            // A text field: digits typed while the row is current. Fresh means the next digit replaces the text.
            public bool IsText, Fresh;
            public string Text = "";
            public Func<string> Hint;
        }

        static List<Row> _popup;
        static int _row;
        static KeyOverrides.Change _edit;
        static bool _transposing, _goTo;
        static int _tTonic;
        static bool _tMinor;

        static void OpenPopup()
        {
            uint tick = _beats[_pos];
            var here = Exactly(tick) ?? At(tick);
            _edit = here != null ? here.Copy() : new KeyOverrides.Change();
            _transposing = false;
            _goTo = false;
            BuildRows();
            _mode = Mode.Popup;
            _row = 0;
            Say(Loc.F("Key change at {0}", Where()) + ". " + RowText());
        }

        static void BuildRows()
        {
            var rows = new List<Row>();
            var c = _edit;
            rows.Add(new Row
            {
                Label = Loc.T("Key type"),
                Value = () => c.Custom ? Loc.T("Custom scale") : Loc.T("Standard key"),
                Adjust = (d, big) => { ToggleType(); }
            });
            if (!c.Custom)
            {
                rows.Add(new Row { Label = Loc.T("Root"), Value = () => Root(c.Tonic, Eff(c.Tonic, c.Spell)), Adjust = (d, big) => { StepRoot(c, d, big); } });
                rows.Add(new Row { Label = Loc.T("Tonality"), Value = () => Tonality(c.Minor), Adjust = (d, big) => { c.Minor = !c.Minor; } });
            }
            else
            {
                for (int i = 0; i < 5; i++)
                {
                    int k = i;
                    rows.Add(new Row { Label = Loc.F("Tone {0}", i + 1), Value = () => Note(c.Tones[k]), Adjust = (d, big) => { c.Tones[k] = KeyOverrides.Clamp(c.Tones[k] + d * (big ? 12 : 1)); } });
                }
                rows.Add(new Row { Label = Loc.T("Hold end sound"), Value = () => Note(c.HoldEnd), Adjust = (d, big) => { c.HoldEnd = KeyOverrides.Clamp(c.HoldEnd + d * (big ? 12 : 1)); } });
                rows.Add(new Row { Label = Loc.T("Hold dropped sound"), Value = () => Note(c.Dropped), Adjust = (d, big) => { c.Dropped = KeyOverrides.Clamp(c.Dropped + d * (big ? 12 : 1)); } });
                rows.Add(new Row { Label = Loc.T("Star power root"), Value = () => Note(c.SpRoot), Adjust = (d, big) => { c.SpRoot = KeyOverrides.Clamp(c.SpRoot + d * (big ? 12 : 1)); } });
                rows.Add(new Row { Label = Loc.T("Star power tonality"), Value = () => Tonality(c.SpMinor), Adjust = (d, big) => { c.SpMinor = !c.SpMinor; } });
            }
            rows.Add(new Row { Label = Loc.T("Apply"), Activate = ApplyEdit });
            _popup = rows;
        }

        // ---- Go to a bar and beat (Control+G) ----

        static readonly System.Text.StringBuilder _typed = new System.Text.StringBuilder();

        static void OnText(char c)
        {
            if (IsOpen && _mode == Mode.Popup && c >= '0' && c <= '9') _typed.Append(c);
        }

        static int BeatsInBar(int bar0)
        {
            int next = bar0 + 1 < _bars.Count ? _bars[bar0 + 1] : _beats.Count;
            return Math.Max(1, next - _bars[bar0]);
        }

        static bool ParseIn(string text, int lo, int hi, out int v)
        {
            return int.TryParse(text, out v) && v >= lo && v <= hi;
        }

        static void OpenGoTo()
        {
            int bar0 = BarIndex(_pos);
            var bar = new Row { Label = Loc.T("Bar"), IsText = true, Text = (bar0 + 1).ToString() };
            var beat = new Row { Label = Loc.T("Beat"), IsText = true, Text = (_pos - _bars[bar0] + 1).ToString() };
            bar.Hint = () => Loc.F("Type a number from {0} to {1}", 1, _bars.Count);
            beat.Hint = () =>
            {
                int b;
                int n = ParseIn(bar.Text, 1, _bars.Count, out b) ? BeatsInBar(b - 1) : BeatsInBar(bar0);
                return Loc.F("Type a number from {0} to {1}", 1, n);
            };
            bar.Activate = () => { if (CheckBar(bar)) { _row = 1; Arrive(); } };
            beat.Activate = () => { if (CheckBeat(bar, beat)) { _row = 2; Arrive(); } };
            var go = new Row { Label = Loc.T("Go"), Activate = () => { if (CheckBar(bar) && CheckBeat(bar, beat)) ApplyGoTo(bar, beat); } };
            _popup = new List<Row> { bar, beat, go };
            _transposing = false;
            _goTo = true;
            _typed.Length = 0;
            _mode = Mode.Popup;
            _row = 0;
            bar.Fresh = true;
            Say(Loc.T("Go to a bar and beat. Type a number in each field, Enter moves to the next one, Escape cancels.") + " " + RowText());
        }

        static bool CheckBar(Row bar)
        {
            int b;
            if (ParseIn(bar.Text, 1, _bars.Count, out b)) return true;
            _row = 0;
            Say(Loc.F("Enter a bar from 1 to {0}", _bars.Count));
            return false;
        }

        static bool CheckBeat(Row bar, Row beat)
        {
            int b, k;
            if (!ParseIn(bar.Text, 1, _bars.Count, out b)) return CheckBar(bar);
            int n = BeatsInBar(b - 1);
            if (ParseIn(beat.Text, 1, n, out k)) return true;
            _row = 1;
            Say(Loc.F("Bar {0} has {1} beats. Enter a beat from 1 to {1}", b, n));
            return false;
        }

        static void ApplyGoTo(Row bar, Row beat)
        {
            int b = int.Parse(bar.Text), k = int.Parse(beat.Text);
            _popup = null;
            _mode = Mode.Main;
            Move(_bars[b - 1] + k - 1);
        }

        // Arriving on a row by moving: a text field's first digit replaces what it holds.
        static void Arrive()
        {
            var r = _popup[_row];
            if (r.IsText) r.Fresh = true;
            Say(RowText());
        }

        // Typing and Backspace in a text field. True when the key was used.
        static bool TextKeys(Keyboard kb, Row r)
        {
            bool used = false;
            if (_typed.Length > 0)
            {
                foreach (char c in _typed.ToString())
                {
                    if (r.Fresh) { r.Text = ""; r.Fresh = false; }
                    if (r.Text.Length < 5) r.Text += c;
                }
                _typed.Length = 0;
                Say(r.Text);
                used = true;
            }
            if (kb.backspaceKey.wasPressedThisFrame)
            {
                r.Fresh = false;
                if (r.Text.Length > 0) r.Text = r.Text.Substring(0, r.Text.Length - 1);
                Say(r.Text.Length == 0 ? Loc.T("blank") : r.Text);
                used = true;
            }
            if (kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) { Say(RowText()); used = true; }
            return used;
        }

        static void ToggleType()
        {
            var c = _edit;
            if (!c.Custom)
            {
                var sc = CueBank.Scale.Named(c.Tonic, c.Minor);
                c.Tones = (int[]) sc.Tones.Clone();
                c.HoldEnd = sc.HoldEnd; c.Dropped = sc.Dropped; c.SpRoot = sc.SpRoot; c.SpMinor = sc.SpMinor;
                c.Custom = true;
            }
            else c.Custom = false;
            BuildRows();
        }

        static string RowText()
        {
            var r = _popup[_row];
            if (r.IsText) return r.Label + ", " + (r.Text.Length == 0 ? Loc.T("blank") : r.Text) + ". " + r.Hint();
            return r.Value != null ? r.Label + ", " + r.Value() : Loc.F("{0}, button", r.Label);
        }

        static void ApplyEdit()
        {
            if (_transposing)
            {
                var first0 = _draft.Count > 0 ? _draft[0] : null;
                if (first0 != null && !first0.Custom && first0.Tonic == _tTonic && first0.Minor == _tMinor)
                {
                    _popup = null;
                    _mode = Mode.Main;
                    Say(Loc.T("Nothing changed"));
                    return;
                }
                Remember();
                KeyOverrides.Transpose(_draft, _tTonic, _tMinor);
                _dirty = true;
                _popup = null;
                _mode = Mode.Main;
                Say(Loc.F("All key changes moved to start in {0}", Root(_tTonic) + " " + Tonality(_tMinor)));
                return;
            }
            uint tick = _beats[_pos];
            _edit.Tick = tick;
            var old = Exactly(tick);
            // Nothing changed from the key already in effect here: no new change point.
            if (Same(_edit, old ?? At(tick)))
            {
                _popup = null;
                _mode = Mode.Main;
                Say(Loc.T("Nothing changed"));
                return;
            }
            Remember();
            if (old != null) _draft.Remove(old);
            _draft.Add(_edit);
            _draft.Sort((a, b) => a.Tick.CompareTo(b.Tick));
            _dirty = true;
            _popup = null;
            _mode = Mode.Main;
            Say(Loc.F("Key change set at {0}: {1}", Where(), Describe(_edit)));
        }

        static bool Same(KeyOverrides.Change a, KeyOverrides.Change b)
        {
            if (a == null || b == null || a.Custom != b.Custom) return false;
            if (!a.Custom) return a.Tonic == b.Tonic && a.Minor == b.Minor && Eff(a.Tonic, a.Spell) == Eff(b.Tonic, b.Spell);
            for (int i = 0; i < 5; i++) if (a.Tones[i] != b.Tones[i]) return false;
            return a.HoldEnd == b.HoldEnd && a.Dropped == b.Dropped && a.SpRoot == b.SpRoot && a.SpMinor == b.SpMinor;
        }

        static void OpenTranspose()
        {
            var first = _draft.Count > 0 ? _draft[0] : new KeyOverrides.Change();
            _tTonic = first.Custom ? ((first.SpRoot % 12) + 12) % 12 : first.Tonic;
            _tMinor = first.Custom ? first.SpMinor : first.Minor;
            _transposing = true;
            _goTo = false;
            _popup = new List<Row>
            {
                new Row { Label = Loc.T("Starting root"), Value = () => Root(_tTonic), Adjust = (d, big) => { _tTonic = (((_tTonic + d) % 12) + 12) % 12; } },
                new Row { Label = Loc.T("Starting tonality"), Value = () => Tonality(_tMinor), Adjust = (d, big) => { _tMinor = !_tMinor; } },
                new Row { Label = Loc.T("Apply"), Activate = ApplyEdit }
            };
            _mode = Mode.Popup;
            _row = 0;
            Say(Loc.T("Move every key change to a new starting key. Standard keys keep their tonality when the starting tonality is unchanged, and take the new tonality when it differs.") + " " + RowText());
        }

        // ---- the menu (Escape) ----

        static string[] MenuItems()
        {
            return new[]
            {
                Loc.T("Keep editing"), Loc.T("Quick play the song with these changes"), Loc.T("Save"), Loc.T("Save and exit"),
                Loc.T("Exit without saving"), Loc.T("Reload the saved changes"), Loc.T("Start over from the detected keys"),
                Loc.T("Move every key change to a new starting key")
            };
        }
        const int MenuCount = 8;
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
            if (!KeyOverrides.Set(_hash, _draft)) { Say(Loc.T("The key changes could not be saved")); return false; }
            _dirty = false;
            return true;
        }

        static void Choose()
        {
            switch (_item)
            {
                case 0: _mode = Mode.Main; Say(Loc.T("Editing") + ". " + Where()); break;
                case 1: QuickPlay(); break;
                case 2: if (Save()) { _mode = Mode.Main; Say(Loc.T("Saved")); } break;
                case 3: if (Save()) Shut(true); break;
                case 4: Shut(true); break;
                case 5: RequestReload(); break;
                case 6: Remember(); DetectDraft(); _dirty = true; _mode = Mode.Main; Say(Loc.T("Back to the detected keys")); break;
                case 7: OpenTranspose(); break;
            }
        }

        // Saves, closes the editor and restarts the song, so the chart loads with the new key changes.
        static void QuickPlay()
        {
            if (!Save()) return;
            if (_fromMenu)
            {
                Shut(false);
                Captions.Say(Loc.T("Saved. Start the song and it will use these key changes."), true);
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
                Captions.Say(Loc.T("Saved. Restarting the song with these key changes"), true);
                restart.Invoke(pm, null);
            }
            catch (Exception ex)
            {
                ModLog.Warn("KeyEditor.QuickPlay", ex);
                Captions.Say(Loc.T("Saved. The song could not be restarted from here, so restart it from the pause menu."), true);
            }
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
                    default: PopupKeys(kb); break;
                }
            }
            catch (Exception ex) { ModLog.Warn("KeyEditor.Tick", ex); Shut(false); }
            return true;
        }

        // F1: the keys of whatever the editor is showing, read like the other F1 help lists. Closing it returns here.
        static void ShowHelp()
        {
            var lines = new List<string>();
            Action<string, string> L = (keys, what) => lines.Add(keys + ": " + what);
            lines.Add(Loc.T("Key change editor"));
            if (_mode == Mode.Popup && _goTo)
            {
                L(Loc.T("Type"), Loc.T("the bar or the beat number"));
                L(Loc.T("Up and Down"), Loc.T("move between the bar, the beat and Go"));
                L(Loc.T("Enter"), Loc.T("next field, then go there"));
                L(Loc.T("Escape"), Loc.T("close without going"));
            }
            else if (_mode == Mode.Popup)
            {
                L(Loc.T("Up and Down"), Loc.T("move between the rows"));
                L(Loc.T("Left and Right"), Loc.T("change the value, and with Shift a bigger step"));
                L(Loc.T("Enter"), Loc.T("on Apply, apply the key change"));
                L(Loc.T("Control S"), Loc.T("apply the key change"));
                L(Loc.T("Escape"), Loc.T("close without applying"));
            }
            else if (_mode == Mode.Menu)
            {
                L(Loc.T("Up and Down"), Loc.T("move through the menu"));
                L(Loc.T("Enter"), Loc.T("choose"));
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
                L(Loc.T("Left and Right"), Loc.T("move by beat"));
                L(Loc.T("Up and Down"), Loc.T("move by bar"));
                L(Loc.T("Home and End"), Loc.T("the first and last beat"));
                L(Loc.T("Space"), Loc.T("play from the cursor, or stop and return to where you started"));
                L(Loc.T("Control Space"), Loc.T("play from the cursor, or pause and move the cursor to where playback is"));
                L(Loc.T("Tab and Shift Tab"), Loc.T("the next and previous key change"));
                L(Loc.T("Enter"), Loc.T("edit the key change here"));
                L(Loc.T("Delete"), Loc.T("remove the key change here"));
                L(Loc.T("Control G"), Loc.T("go to a bar and beat"));
                L(Loc.T("Equals and Minus"), Loc.T("the key a semitone up or down"));
                L(Loc.T("M and Shift M"), Loc.T("minor and major"));
                L(Loc.T("A to G"), Loc.T("set the root; with Shift, the sharp or flat, and B and E give the flat, C and F the sharp"));
                L(Loc.T("Control Z and Control Y"), Loc.T("undo and redo"));
                L(Loc.T("Control S"), Loc.T("save"));
                L(Loc.T("F5 or Control R"), Loc.T("reload the saved changes"));
                L(Loc.T("Control Q"), Loc.T("exit"));
                L(Loc.T("Escape"), Loc.T("the editor menu, with quick play, save and exit"));
            }
            L(Loc.T("Semicolon and Apostrophe"), Loc.T("the previous and next section of the song"));
            L(Loc.T("1 to 9 and 0"), Loc.T("go to that section of the song, 0 for the tenth"));
            L(Loc.T("F1"), Loc.T("this help"));
            HelpList.Open(lines, "keyboard", true, () => Say(Loc.T("Editing") + ". " + (_mode == Mode.Popup ? RowText() : _mode == Mode.Menu ? MenuText() : Where())));
        }

        static void MainKeys(Keyboard kb)
        {
            bool ctrl = Ctrl(kb);
            if (ctrl && kb.qKey.wasPressedThisFrame) { RequestExit(); return; }
            if (kb.f5Key.wasPressedThisFrame || (ctrl && kb.rKey.wasPressedThisFrame)) { RequestReload(); return; }
            if (ctrl && kb.sKey.wasPressedThisFrame) { if (Save()) Say(Loc.T("Saved")); return; }
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            if (ctrl && kb.zKey.wasPressedThisFrame) { if (shift) Redo(); else Undo(); return; }
            if (ctrl && kb.yKey.wasPressedThisFrame) { Redo(); return; }
            if (kb.tabKey.wasPressedThisFrame) { CycleChange(shift ? -1 : 1); return; }
            if (ctrl && kb.gKey.wasPressedThisFrame) { OpenGoTo(); return; }
            if (!ctrl)
            {
                if (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame) { NudgeKey(1, -1); return; }
                if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame) { NudgeKey(-1, -1); return; }
                if (kb.mKey.wasPressedThisFrame) { NudgeKey(0, shift ? 0 : 1); return; }
                if (kb.aKey.wasPressedThisFrame) { SetRoot('A', shift); return; }
                if (kb.bKey.wasPressedThisFrame) { SetRoot('B', shift); return; }
                if (kb.cKey.wasPressedThisFrame) { SetRoot('C', shift); return; }
                if (kb.dKey.wasPressedThisFrame) { SetRoot('D', shift); return; }
                if (kb.eKey.wasPressedThisFrame) { SetRoot('E', shift); return; }
                if (kb.fKey.wasPressedThisFrame) { SetRoot('F', shift); return; }
                if (kb.gKey.wasPressedThisFrame) { SetRoot('G', shift); return; }
            }
            if (ctrl && kb.spaceKey.wasPressedThisFrame) { CtrlSpace(); return; }
            if (kb.spaceKey.wasPressedThisFrame) { Space(); return; }
            if (!ctrl && !shift)
            {
                if (EditorNav.Rep(kb.quoteKey)) { StepSection(1); return; }
                if (EditorNav.Rep(kb.semicolonKey)) { StepSection(-1); return; }
                int number = EditorNav.DigitPressed(kb);
                if (number > 0) { NumberSection(number); return; }
            }
            if (EditorNav.Rep(kb.leftArrowKey)) Move(_pos - 1);
            else if (EditorNav.Rep(kb.rightArrowKey)) Move(_pos + 1);
            else if (EditorNav.Rep(kb.upArrowKey)) Move(BarStart(BarIndex(_pos) - 1));
            else if (EditorNav.Rep(kb.downArrowKey)) Move(BarStart(BarIndex(_pos) + 1));
            else if (kb.homeKey.wasPressedThisFrame) Move(0);
            else if (kb.endKey.wasPressedThisFrame) Move(_beats.Count - 1);
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) OpenPopup();
            else if (kb.deleteKey.wasPressedThisFrame) DeleteHere();
            else if (kb.escapeKey.wasPressedThisFrame) OpenMenu();
        }

        // ---- undo and redo, and cycling through the key changes ----

        static readonly List<List<KeyOverrides.Change>> _undo = new List<List<KeyOverrides.Change>>();
        static readonly List<List<KeyOverrides.Change>> _redo = new List<List<KeyOverrides.Change>>();

        static List<KeyOverrides.Change> Snap()
        {
            var l = new List<KeyOverrides.Change>();
            foreach (var c in _draft) l.Add(c.Copy());
            return l;
        }

        // Called before every change to the list.
        static void Remember()
        {
            _undo.Add(Snap());
            if (_undo.Count > 200) _undo.RemoveAt(0);
            _redo.Clear();
        }

        static void ClearHistory() { _undo.Clear(); _redo.Clear(); }

        static void Undo()
        {
            if (_undo.Count == 0) { Say(Loc.T("Nothing to undo")); return; }
            _redo.Add(Snap());
            _draft = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            _dirty = true;
            Say(Loc.F("Undone. {0}: {1}", Where(), Describe(At(_beats[_pos]))));
        }

        static void Redo()
        {
            if (_redo.Count == 0) { Say(Loc.T("Nothing to redo")); return; }
            _undo.Add(Snap());
            _draft = _redo[_redo.Count - 1];
            _redo.RemoveAt(_redo.Count - 1);
            _dirty = true;
            Say(Loc.F("Redone. {0}: {1}", Where(), Describe(At(_beats[_pos]))));
        }

        // Tab and Shift+Tab: to the next or previous key change, wrapping round.
        static void CycleChange(int dir)
        {
            if (_draft.Count == 0) return;
            var sorted = new List<KeyOverrides.Change>(_draft);
            sorted.Sort((a, b) => a.Tick.CompareTo(b.Tick));
            uint here = _beats[_pos];
            int target = -1;
            if (dir > 0) { for (int i = 0; i < sorted.Count; i++) if (sorted[i].Tick > here) { target = i; break; } if (target < 0) target = 0; }
            else { for (int i = sorted.Count - 1; i >= 0; i--) if (sorted[i].Tick < here) { target = i; break; } if (target < 0) target = sorted.Count - 1; }
            int beat = BeatAt(sorted[target].Tick);
            _pos = beat;
            if (_play == Play.Playing && _mixer != null)
            {
                _from = _chart.SyncTrack.TickToTime(_beats[_pos]);
                _startBeat = _pos;
                Call("SetPosition", _from + Offset());
            }
            Say(Loc.F("Key change {0} of {1}", target + 1, sorted.Count) + ". " + Where() + ". " + Describe(sorted[target]));
        }

        // = and - raise and lower the key at the cursor by a semitone, m makes it minor and Shift+M major, as a chord
        // symbol would. Only for a standard key: a custom scale is edited with Enter. If no key change starts at
        // the cursor, one is made there from the key in effect.
        static void NudgeKey(int step, int tonality) { ChangeKey(step, tonality, -1, 0); }

        // The letters A to G set the key's root at the cursor, keeping its tonality. Shift makes it sharp or flat:
        // for A, D and G it switches between the two each time it is pressed (sharp first); B and E always give the
        // flat and C and F the sharp, because B sharp, E sharp, C flat and F flat are other letters' natural notes.
        static void SetRoot(char letter, bool shift)
        {
            int tonic;
            switch (letter)
            {
                case 'C': tonic = 0; break;
                case 'D': tonic = 2; break;
                case 'E': tonic = 4; break;
                case 'F': tonic = 5; break;
                case 'G': tonic = 7; break;
                case 'A': tonic = 9; break;
                default: tonic = 11; break;
            }
            if (!shift) { ChangeKey(0, -1, tonic, 0); return; }
            bool flat;
            if (letter == 'B' || letter == 'E') flat = true;
            else if (letter == 'C' || letter == 'F') flat = false;
            else
            {
                // Already the sharp of this letter, spelled as a sharp: the next press gives the flat.
                var cur = Exactly(_beats[_pos]) ?? At(_beats[_pos]);
                flat = cur != null && !cur.Custom && cur.Tonic == (tonic + 1) % 12 && Eff(cur.Tonic, cur.Spell) == 1;
            }
            ChangeKey(0, -1, flat ? (tonic + 11) % 12 : (tonic + 1) % 12, flat ? 2 : 1);
        }

        static void ChangeKey(int step, int tonality, int root, int spell = 0)
        {
            uint tick = _beats[_pos];
            var here = Exactly(tick);
            var cur = here ?? At(tick);
            if (cur == null) return;
            if (cur.Custom) { Say(Loc.T("That key is a custom scale. Press Enter to edit it.")); return; }
            var c = cur.Copy();
            c.Tick = tick;
            if (root >= 0) { c.Tonic = root % 12; c.Spell = spell; }
            else if (step != 0) { c.Tonic = (((c.Tonic + step) % 12) + 12) % 12; c.Spell = 0; }
            if (tonality >= 0) c.Minor = tonality == 1;
            if (c.Tonic == cur.Tonic && c.Minor == cur.Minor && Eff(c.Tonic, c.Spell) == Eff(cur.Tonic, cur.Spell)) { Say(Loc.F("It is already {0}", Describe(cur))); return; }
            Remember();
            if (here != null) _draft.Remove(here);
            _draft.Add(c);
            _draft.Sort((a, b) => a.Tick.CompareTo(b.Tick));
            _dirty = true;
            Say(Loc.F("Key change set at {0}: {1}", Where(), Describe(c)));
        }

        static int BarStart(int bar) { return _bars[Math.Max(0, Math.Min(_bars.Count - 1, bar))]; }

        static void DeleteHere()
        {
            var here = Exactly(_beats[_pos]);
            if (here == null) { Say(Loc.T("There is no key change here. Tab goes to the next one.")); return; }
            if (_draft.Count < 2) { Say(Loc.T("The song needs at least one key, so the last one cannot be removed")); return; }
            Remember();
            _draft.Remove(here);
            // The first key always starts at the beginning of the song.
            _dirty = true;
            Say(Loc.F("Key change removed. {0} is now {1}", Where(), Describe(At(_beats[_pos]))));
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
            LoadDraft(true);
            ClearHistory();
            _dirty = false;
            _mode = Mode.Main;
            Say(Loc.T("Reloaded the saved changes") + ". " + Where());
        }

        static void ConfirmKeys(Keyboard kb)
        {
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { _dirty = false; if (_pendingExit) Shut(true); else DoReload(); }
            else if (kb.sKey.wasPressedThisFrame) { if (Save()) { if (_pendingExit) Shut(true); else DoReload(); } }
            else if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) { _mode = Mode.Main; Say(Loc.T("Cancelled") + ". " + Where()); }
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
            else if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) { _mode = Mode.Main; Say(Loc.T("Editing") + ". " + Where()); }
        }

        static void PopupKeys(Keyboard kb)
        {
            bool big = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            if (_popup[_row].IsText && TextKeys(kb, _popup[_row])) return;
            if (Ctrl(kb) && kb.sKey.wasPressedThisFrame && !_goTo) { ApplyEdit(); return; }
            if (kb.upArrowKey.wasPressedThisFrame) { _row = (_row + _popup.Count - 1) % _popup.Count; Arrive(); }
            else if (kb.downArrowKey.wasPressedThisFrame) { _row = (_row + 1) % _popup.Count; Arrive(); }
            else if (kb.homeKey.wasPressedThisFrame) { _row = 0; Arrive(); }
            else if (kb.endKey.wasPressedThisFrame) { _row = _popup.Count - 1; Arrive(); }
            else if (kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
            {
                var r = _popup[_row];
                if (r.Adjust == null) return;
                r.Adjust(kb.rightArrowKey.wasPressedThisFrame ? 1 : -1, big);
                if (_row >= _popup.Count) _row = _popup.Count - 1;
                Say(r.Value != null ? r.Value() : RowText());
            }
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
            {
                var r = _popup[_row];
                if (r.Activate != null) r.Activate();
                else if (r.Adjust != null) { r.Adjust(1, false); Say(RowText()); }
            }
            else if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)
            {
                _popup = null;
                _mode = Mode.Main;
                Say(Loc.T("Closed without applying") + ". " + Where());
            }
        }
    }
}

namespace YargAccess.Patches
{
    // Escape in the editor is the editor's menu, not the pause menu's resume.
    [HarmonyLib.HarmonyPatch(typeof(YARG.Gameplay.GameManager), "SetPaused")]
    static class KeyEditorPausePatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(YARG.Gameplay.GameManager), "SetPaused");

        static bool Prefix() => !KeyEditor.HoldsEscape;
    }
}
