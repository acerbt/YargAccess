using System;
using System.Collections.Generic;
using System.Reflection;
using MelonLoader;
using UnityEngine;
using YARG.Core.Chart;
using YARG.Core.Engine.Keys;
using YARG.Gameplay;
using YARG.Gameplay.Player;
using YargAccess.Audio;

namespace YargAccess
{
    public sealed class ProKeysCues
    {
        readonly CueLayer _layer;

        public ProKeysCues(CueLayer layer) { _layer = layer; }

        bool _beginner;

        const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        const double MinHold = 0.25;
        const double MinClickGap = 0.07;
        const double MinLeadIn = 0.03;
        const double MinGap = 0.044;

        class Event
        {
            public double Time, End, Safe, RunEnd, RunSafe, RunLast, Cue, Lead, LeadLen, LeadAt, Gap = double.PositiveInfinity;
            public readonly List<int> Keys = new List<int>();
            public readonly List<double> KeySafe = new List<double>();
            public int Mask;
            public bool Star, StarStart, Repeat;
            public bool Gliss;
            // The first note of a glissando: its start gets a hit bar click.
            public bool GlissHead;
            // Notes, and the first note of a glissando, get the hit bar cues; the rest of a glissando is only the sweep.
            public bool Cued => !Gliss || GlissHead;
            public double Call = double.NaN, Response = double.NaN;
            public bool HasCall => !double.IsNaN(Call);
            public int GlissSample;
            public double GlissEnd;
            public int GlissFrom, GlissTo;
        }

        class Hold { public int Channel; public double StopAt; public LongHold Long; }

        ProKeysPlayer _player;
        ProKeysEngine _engine;
        GameManager _gm;
        readonly List<Event> _events = new List<Event>();
        readonly List<double> _releases = new List<double>();
        readonly List<Hold> _holds = new List<Hold>();
        readonly List<int> _order = new List<int>();
        readonly List<int> _leadOrder = new List<int>();
        readonly List<int> _lastCue = new List<int>();
        int _ei, _ci, _ri, _li, _generation = -1;
        double _lastTime = double.NaN, _lastCueTime = -999, _lastSpark = -999;
        string _builtLook;
        double _builtSpeed = -1;
        float _levelAt = -1, _dropAt = -1, _missAt = -1;
        int _hits, _misses, _overhits;
        double _offsetSum, _absOffsetSum;
        string _songName, _keyName;
        object _notesRef;

        internal static int MidiOf(int key) => 60 + key;
        internal static float PanOf(int key) => -0.9f + 1.8f * Mathf.Clamp(key, 0, 24) / 24f;

        static readonly string[] PitchNames = { Loc.T("C"), Loc.T("C sharp"), Loc.T("D"), Loc.T("E flat"), Loc.T("E"), Loc.T("F"), Loc.T("F sharp"), Loc.T("G"), Loc.T("A flat"), Loc.T("A"), Loc.T("B flat"), Loc.T("B") };

        internal static string NameOf(int key)
        {
            if (key == 0) return Loc.T("low C");
            if (key == 12) return Loc.T("middle C");
            if (key == 24) return Loc.T("high C");
            return PitchNames[key % 12] + " " + (key / 12 + 1);
        }

        public void Reset()
        {
            LogSummary();
            Silence();
            Detach();
            _gm = null;
            _player = null;
            _events.Clear(); _releases.Clear(); _order.Clear(); _leadOrder.Clear(); _lastCue.Clear();
            _builtLook = null;
            _builtSpeed = -1;
            _ei = _ci = _ri = _li = 0;
            _lastTime = double.NaN;
        }

        public void Silence()
        {
            _lastTime = double.NaN;
            _levelAt = _dropAt = -1;
            if (_holds.Count == 0) return;
            foreach (var h in _holds) CuePlayer.FadeOut(h.Channel, 30);
            _holds.Clear();
        }

        void Detach()
        {
            if (_engine == null) return;
            try
            {
                _engine.OnNoteHit -= OnHit;
                _engine.OnNoteMissed -= OnMiss;
                _engine.OnOverhit -= OnOverhit;
                _engine.OnStarPowerPhraseHit -= OnPhraseHit;
                _engine.OnStarPowerPhraseMissed -= OnPhraseMissed;
                _engine.OnStarPowerStatus -= _layer.StarPower.OnStatus;
                _engine.OnStarPowerReady -= _layer.StarPower.OnReady;
                _engine.OnSustainEnd -= OnSustainEnd;
            }
            catch { }
            _engine = null;
        }

        List<ProKeysNote> NotesOf(ProKeysPlayer p)
        {
            var prop = typeof(TrackPlayer<ProKeysEngine, ProKeysNote>).GetProperty("Notes", BF);
            return prop != null ? prop.GetValue(p, null) as List<ProKeysNote> : null;
        }

        float _retryAt;

        bool Attach()
        {
            if (_player != null && _player) { CheckPracticeSection(); return true; }
            if (UnityEngine.Time.unscaledTime < _retryAt) return false;
            _retryAt = UnityEngine.Time.unscaledTime + 0.25f;
            try
            {
                _gm = GameplayContext.Manager;
                if (_gm == null) return false;
                bool humanLoading = false;
                for (int pass = 0; pass < 2 && !(pass == 1 && humanLoading); pass++)
                foreach (var bp in _gm.Players)
                {
                    var p = bp as ProKeysPlayer;
                    if (p == null || p.Player == null || p.Player.Profile.IsBot != (pass == 1) || SoundOwner.Skip(p.Player, _layer)) continue;
                    var notes = NotesOf(p);
                    if (notes == null || notes.Count == 0) { humanLoading |= pass == 0; continue; }
                    _player = p;
                    _beginner = p.Player.Profile.CurrentDifficulty == YARG.Core.Difficulty.Beginner;
                    _keyName = _layer.Highway.ApplyKey(_gm.Chart);
                    Wire(notes);
                    _hits = _misses = _overhits = 0; _offsetSum = _absOffsetSum = 0;
                    try { _songName = YARG.GlobalVariables.State.CurrentSong.Name + " (" + p.Player.Profile.CurrentDifficulty + ")"; } catch { _songName = "?"; }
                    MelonLogger.Msg("ProKeysSound: " + _events.Count + " notes for " + p.Player.Profile.Name + ", " + _keyName);
                    return true;
                }
            }
            catch (NullReferenceException) { }
            catch (Exception ex) { ModLog.Warn("ProKeysSound.Attach", ex); }
            return false;
        }

        void Wire(List<ProKeysNote> notes)
        {
            _notesRef = notes;
            Build(notes);
            Detach();
            _engine = _player.Engine;
            if (_engine != null)
            {
                _engine.OnNoteHit += OnHit;
                _engine.OnNoteMissed += OnMiss;
                _engine.OnOverhit += OnOverhit;
                _engine.OnStarPowerPhraseHit += OnPhraseHit;
                _engine.OnStarPowerPhraseMissed += OnPhraseMissed;
                if (!_player.Player.Profile.IsBot) _engine.OnStarPowerStatus += _layer.StarPower.OnStatus;
                if (!_player.Player.Profile.IsBot) _engine.OnStarPowerReady += _layer.StarPower.OnReady;
                _engine.OnSustainEnd += OnSustainEnd;
            }
        }

        void CheckPracticeSection()
        {
            try
            {
                var notes = NotesOf(_player);
                if (notes == null || (ReferenceEquals(notes, _notesRef) && ReferenceEquals(_player.Engine, _engine) && _generation == _layer.Bank.Generation)) return;
                Silence();
                Wire(notes);
                MelonLogger.Msg("ProKeysSound: notes rebuilt, " + _events.Count + " notes");
            }
            catch (Exception ex) { ModLog.Warn("ProKeysSound.CheckPracticeSection", ex); }
        }

        void Build(List<ProKeysNote> notes)
        {
            _layer.Bank.FreeGlisses();
            _events.Clear(); _releases.Clear();
            var sync = _gm.Chart.SyncTrack;
            uint burst = sync.Resolution / 4;
            var midis = new HashSet<int>();
            foreach (var n in notes)
            {
                var e = new Event { Time = n.Time, End = n.Time, Star = n.IsStarPower, StarStart = n.IsStarPowerStart,
                                    Call = ListenRepeat.CallTime(n), Response = ListenRepeat.ResponseStart(n) };
                e.Gliss = n.IsGlissando && !e.HasCall;
                foreach (var c in n.AllNotes)
                {
                    if (c.Key < 0 || c.Key > 24 || e.Keys.Contains(c.Key)) continue;
                    e.Keys.Add(c.Key);
                    e.Mask |= 1 << c.Key;
                    midis.Add(MidiOf(c.Key));
                    double safe = c.TickLength >= burst ? Math.Max(c.Time, sync.TickToTime(c.TickEnd - burst)) : c.TimeEnd;
                    e.KeySafe.Add(safe);
                    if (c.TimeEnd > e.End) e.End = c.TimeEnd;
                    if (safe > e.Safe) e.Safe = safe;
                }
                if (e.Keys.Count == 0) continue;
                if (e.Safe < e.Time) e.Safe = e.Time;
                e.RunEnd = e.End; e.RunSafe = e.Safe; e.RunLast = e.Time;
                _events.Add(e);
                if (e.End - e.Time >= MinHold) _releases.Add(e.Safe);
            }
            _releases.Sort();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            _layer.Bank.PrepareKeys(midis);
            MelonLogger.Msg("ProKeysSound: " + midis.Count + " key sounds prepared in " + sw.ElapsedMilliseconds + " ms" + (_layer.Device > 0 ? " on device " + _layer.Device : ""));

            for (int i = 0; i < _events.Count; i++)
            {
                if (!_events[i].Gliss || (i > 0 && _events[i - 1].Gliss)) continue;
                int j = i;
                while (j + 1 < _events.Count && _events[j + 1].Gliss) j++;
                var head = _events[i];
                head.GlissHead = true;
                head.GlissFrom = MidiOf(head.Keys[0]);
                head.GlissTo = MidiOf(_events[j].Keys[0]);
                head.GlissEnd = _events[j].Time;
                double len = Math.Max(0.15, Math.Min(1.0, head.GlissEnd - head.Time));
                head.GlissSample = _layer.Bank.LoadGliss(head.GlissFrom, head.GlissTo, len);
            }

            double prevEnd = double.NegativeInfinity;
            int runStart = -1;
            for (int i = 0; i < _events.Count; i++)
            {
                var e = _events[i];
                if (i > 0) e.Gap = e.Time - _events[i - 1].Time;
                if (i > 0 && !e.Gliss && e.Time - prevEnd < 0.6) e.Repeat = e.Mask == _events[i - 1].Mask && !_events[i - 1].Gliss;
                if (e.Repeat && runStart >= 0)
                {
                    _events[runStart].RunEnd = Math.Max(_events[runStart].RunEnd, e.End);
                    _events[runStart].RunSafe = Math.Max(_events[runStart].RunSafe, e.Safe);
                    _events[runStart].RunLast = Math.Max(_events[runStart].RunLast, e.Time);
                }
                else runStart = i;
                prevEnd = Math.Max(prevEnd, e.End);
            }
            _generation = _layer.Bank.Generation;
            Schedule();
        }

        void Schedule()
        {
            double speed = SongSpeed();
            var sync = _gm.Chart.SyncTrack;
            bool lane = _layer.Settings.LaneLeadIn;
            double wanted = _layer.Settings.LeadInSeconds;
            foreach (var e in _events)
            {
                e.Lead = CueLead.Before(sync, false, e.Time, speed);
                e.Cue = e.HasCall ? e.Call : e.Time - e.Lead;
                // Lane lead-in: see HighwaySound.Schedule.
                e.LeadLen = 0;
                if (lane && !e.HasCall && e.Cued)
                {
                    double len = Math.Min(wanted * speed, e.Gap);
                    if (len / speed >= MinLeadIn) e.LeadLen = len;
                }
                e.LeadAt = e.Time - e.LeadLen;
            }
            _order.Clear();
            for (int i = 0; i < _events.Count; i++) _order.Add(i);
            _order.Sort((a, b) => { int c = _events[a].Cue.CompareTo(_events[b].Cue); return c != 0 ? c : a.CompareTo(b); });
            _leadOrder.Clear();
            for (int i = 0; i < _events.Count; i++) if (_events[i].LeadLen > 0) _leadOrder.Add(i);
            _leadOrder.Sort((a, b) => { int c = _events[a].LeadAt.CompareTo(_events[b].LeadAt); return c != 0 ? c : a.CompareTo(b); });
            _layer.Bank.EnsureRiser(_events.Count > 0 ? CueLead.RiserSeconds(_events[0].Lead, speed) : CueLead.NominalSeconds(false));
            _builtLook = CueLead.Key(false) + "|" + _layer.Settings.LeadInKey;
            _builtSpeed = speed;
            _ei = _ci = _ri = _li = 0;
            _lastTime = double.NaN;
        }

        double SongSpeed()
        {
            try { return _gm != null && _gm.SongSpeed > 0 ? _gm.SongSpeed : 1.0; } catch { return 1.0; }
        }

        public void Tick()
        {
            if (!_layer.NoteSoundsOn) return;
            if (!CuePlayer.Ready || !_layer.Bank.EnsureLoaded()) return;
            if (!Attach()) return;
            try
            {
                double now = GameplayContext.CueTime(_gm, _player);
                if (CueLead.Key(false) + "|" + _layer.Settings.LeadInKey != _builtLook || SongSpeed() != _builtSpeed) { Silence(); Schedule(); }
                if (double.IsNaN(_lastTime) || now < _lastTime - 0.05 || now > _lastTime + 0.5) Seek(now);
                _lastTime = now;

                float real = Time.unscaledTime;
                if (_levelAt > 0 && real >= _levelAt)
                {
                    _levelAt = -1;
                    try { _layer.Bank.PlayLevel((int) Math.Round(_engine.GetStarPowerBarAmount() * 4), 0.8f); } catch { }
                }
                if (_dropAt > 0 && real >= _dropAt) { _dropAt = -1; _layer.Bank.Play("dropped", 0.6f); }

                for (int h = _holds.Count - 1; h >= 0; h--)
                {
                    if (_holds[h].StopAt <= now) { CuePlayer.FadeOut(_holds[h].Channel, 25); _holds.RemoveAt(h); }
                    else _holds[h].Long.Update(_layer.Settings, now, _builtSpeed);
                }

                while (_ei < _order.Count && _events[_order[_ei]].Cue <= now)
                {
                    int i = _order[_ei];
                    var e = _events[i];
                    if (e.Time > now)
                    {
                        if (e.Gliss) { if (e.GlissSample != 0) _layer.Bank.PlayGliss(e.GlissSample, 0.8f); }
                        else if (_layer.Settings.CueRepeats || !e.Repeat || e.HasCall) Fire(e);
                        if (e.Star) Sparkle(e);
                        if (e.Cued && !e.HasCall && e.LeadLen == 0 && e.Gap >= e.Lead + 0.02) _layer.Bank.PlayRiser(CueLead.RiserSeconds(e.Lead, _builtSpeed), 0.8f);
                    }
                    _ei++;
                }
                while (_li < _leadOrder.Count && _events[_leadOrder[_li]].LeadAt <= now)
                {
                    var e = _events[_leadOrder[_li]];
                    if (e.Time > now + 0.02 && e.LeadAt > now - 0.05) PlayLeadIn(e);
                    _li++;
                }
                while (_ci < _events.Count && _events[_ci].Time <= now)
                {
                    var e = _events[_ci];
                    if (e.Cued && e.Time > now - 0.05 && e.LeadLen > 0)
                    {
                        // Lane lead-in: the fade is cut off by a click at the key's place, at the hit point.
                        if (e.Gap >= MinClickGap)
                        {
                            float sum = 0;
                            foreach (int key in e.Keys) sum += PanOf(key);
                            _layer.Bank.PlayClick(_layer.Settings.LeadInClickInLane && e.Keys.Count > 0 ? sum / e.Keys.Count : 0f, 1f);
                        }
                    }
                    else if (e.Cued && e.Time > now - 0.05 && (e.HasCall || (e.Gap < e.Lead + 0.02 && e.Gap >= MinClickGap)))
                        _layer.Bank.Play("click", 1f);
                    _ci++;
                }
                while (_ri < _releases.Count && _releases[_ri] <= now)
                {
                    if (_releases[_ri] > now - 0.05) _layer.Bank.Play("release", 0.5f);
                    _ri++;
                }
            }
            catch (Exception ex) { ModLog.Warn("ProKeysSound.Tick", ex); }
        }

        void Seek(double now)
        {
            Silence();
            _ei = 0; while (_ei < _order.Count && _events[_order[_ei]].Cue <= now) _ei++;
            _li = 0; while (_li < _leadOrder.Count && _events[_leadOrder[_li]].LeadAt <= now) _li++;
            _ci = 0; while (_ci < _events.Count && _events[_ci].Time <= now) _ci++;
            _ri = 0; while (_ri < _releases.Count && _releases[_ri] <= now) _ri++;
            _lastCue.Clear();
            _lastCueTime = -999;
            _lastSpark = -999;
        }

        void Fire(Event e)
        {
            double gap = e.Time - _lastCueTime;
            if (gap < MinGap) return;
            if (gap < 0.11) foreach (var ch in _lastCue) CuePlayer.FadeOut(ch, 5);
            _lastCue.Clear();
            bool runs = !_layer.Settings.CueRepeats && !e.HasCall && !_beginner;
            for (int k = 0; k < e.Keys.Count; k++)
            {
                int key = e.Keys[k];
                int ch = _layer.Bank.PlayKey(MidiOf(key), PanOf(key), 0.9f);
                if (ch != 0) _lastCue.Add(ch);
                double stop = runs && e.RunSafe > e.Safe ? e.RunSafe : e.KeySafe[k];
                double end = runs ? e.RunEnd : e.End;
                if (e.HasCall) stop = Math.Min(stop - (e.Time - e.Call), e.Response - 0.05);
                // A call's tone stops before the note's own hit time, so compare with when the call plays.
                if (end - e.Time >= MinHold && stop > (e.HasCall ? e.Call : e.Time))
                {
                    int hc = _layer.Bank.StartKeyHold(MidiOf(key), PanOf(key));
                    // Hold Releases Follow Look-ahead: see HighwaySound.PlayEvent. A run held as one tone lasts to its last note.
                    double until = !e.HasCall && _layer.Settings.HoldReleasesFollowLookAhead ? (runs ? Math.Max(stop - e.Lead, e.RunLast) : stop - e.Lead) : stop;
                    if (hc != 0) _holds.Add(new Hold { Channel = hc, StopAt = until, Long = new LongHold { Channel = hc, StartAt = e.Cue, StopAt = until, Full = _layer.Bank.KeyHoldVolume } });
                }
            }
            _lastCueTime = e.Time;
        }

        // The lane lead-in of a note: each key's hit sound swelling in at that key's place, peaking on the hit time.
        void PlayLeadIn(Event e)
        {
            if (e.Keys.Count == 0) return;
            float volume = 0.8f / (float) Math.Sqrt(e.Keys.Count);
            double seconds = e.LeadLen / (_builtSpeed > 0 ? _builtSpeed : 1.0);
            foreach (int key in e.Keys) _layer.Bank.PlayKeyLeadIn(MidiOf(key), PanOf(key), seconds, volume);
        }

        void Sparkle(Event e)
        {
            bool active = false;
            try { active = _engine.EngineStats.IsStarPowerActive; } catch { }
            if (e.StarStart && HighwayCues.PhraseMakesReady(_engine, active)) { _lastSpark = e.Time; _layer.Bank.Play("spstart", 0.8f); return; }
            if (e.Time - _lastSpark < 0.15) return;
            _lastSpark = e.Time;
            _layer.Bank.Play("spnote", 0.8f);
        }

        void LogSummary()
        {
            if ((object) _player == null || _hits + _misses + _overhits == 0) return;
            string timing = _hits > 0
                ? ", hits on average " + Math.Round(Math.Abs(_offsetSum / _hits) * 1000) + " ms " + (_offsetSum >= 0 ? "late" : "early")
                  + ", typically " + Math.Round(_absOffsetSum / _hits * 1000) + " ms off"
                : "";
            MelonLogger.Msg("ProKeysSound summary, " + _songName + ": " + _hits + " keys hit, " + _misses + " missed, " + _overhits + " overhits" + timing
                + ", look-ahead " + CueLead.Describe(false) + ", repeats " + (_layer.Settings.CueRepeats ? "cued" : "held")
                + ", " + _keyName);
        }

        void OnHit(int index, ProKeysNote note)
        {
            if (!_layer.NoteSoundsOn || _gm == null || _gm.Paused) return;
            try
            {
                _dropAt = -1;
                double off = GameplayContext.JudgeTime(_gm, _player) - note.Time;
                _hits++; _offsetSum += off; _absOffsetSum += Math.Abs(off);
                _layer.Bank.PlayKeyHit(MidiOf(note.Key), PanOf(note.Key), 0.8f);
            }
            catch { }
        }

        void OnMiss(int index, ProKeysNote note)
        {
            if (!_layer.NoteSoundsOn || _gm == null || _gm.Paused) return;
            _misses++;
            float now = Time.unscaledTime;
            if (now - _missAt < 0.06f) return;
            _missAt = now;
            _layer.Bank.Play("miss", 0.9f);
        }

        void OnOverhit(int key)
        {
            if (!_layer.NoteSoundsOn || _gm == null || _gm.Paused) return;
            _overhits++;
            _layer.Bank.Play("overstrum", 0.5f);
            if (key >= 0 && key <= 24) _layer.Bank.PlayKey(MidiOf(key), PanOf(key), 0.35f);
        }

        void OnPhraseHit(ProKeysNote note)
        {
            if (_gm == null || _gm.Paused) return;
            _levelAt = Time.unscaledTime + 0.5f;
        }

        void OnPhraseMissed(ProKeysNote note)
        {
            if (_gm == null || _gm.Paused) return;
            if (_layer.Settings.AudioOn) _layer.Bank.Play("splost", 0.6f);
        }

        void OnSustainEnd(ProKeysNote note, double timeEnded, bool finished)
        {
            if (finished || _gm == null || _gm.Paused) return;
            _dropAt = Time.unscaledTime + 0.05f;
        }
    }
}
