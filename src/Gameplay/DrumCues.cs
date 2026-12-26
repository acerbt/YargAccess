using System;
using System.Collections.Generic;
using System.Reflection;
using MelonLoader;
using UnityEngine;
using YARG.Core;
using YARG.Core.Chart;
using YARG.Core.Engine.Drums;
using YARG.Core.Input;
using YARG.Gameplay;
using YARG.Gameplay.Player;
using YargAccess.Audio;

namespace YargAccess
{
    public sealed class DrumCues
    {
        readonly CueLayer _layer;

        public DrumCues(CueLayer layer) { _layer = layer; }

        const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        const double MinGap = 0.044;
        const double MinLeadIn = 0.03;

        class Event
        {
            public double Time;
            public double Cue;
            public double Lead;
            public double Gap;
            // The lane lead-in: how long it swells before the hit (real time, 0 for none) and when it starts.
            public double LeadLen;
            public double LeadAt;
            public List<int> Pads = new List<int>();
            public List<float> Volumes = new List<float>();
            // Per pad: 1 = ghost (a whisper with it), 2 = accent (a crack with it), 0 = plain.
            public List<int> Marks = new List<int>();
            // Per pad: true for a kick played with the second pedal (Expert Plus).
            public List<bool> Second = new List<bool>();
            public int Mask;
            public bool Star;
            public bool StarStart;
            public bool Activator;
            public double Call = double.NaN;
            public bool HasCall => !double.IsNaN(Call);
        }

        class Lane { public double Start, End, Cue, Gap, LeadLen, LeadAt, Stop, EndAt, Rise; public bool Swell; public List<int> Pads = new List<int>(); }
        readonly List<Lane> _lanes = new List<Lane>();
        class Fill { public double Start, End, Cue, EndCue; }
        readonly List<Fill> _fills = new List<Fill>();
        int _li, _fi, _lastCueMask;

        class Hold { public int Channel; public double StopAt; }
        readonly List<Hold> _holds = new List<Hold>();

        DrumsPlayer _player;
        DrumsEngine _engine;
        GameManager _gm;
        bool _fiveLane, _pro;
        // Drum hit bar sounds: Expert Plus splits the kick between the feet; Lefty Flip swaps the sides.
        bool _splitKick, _lefty;
        int _hi, _ldi, _lhi, _lldi, _lei;
        readonly List<int> _laneEnd = new List<int>();
        readonly List<int> _laneLead = new List<int>();
        readonly List<int> _leadOrder = new List<int>();
        double _lastHbTime = -999;
        int _lastHbMask;
        readonly List<Event> _events = new List<Event>();
        readonly List<int> _order = new List<int>();
        int _ei;
        double _lastTime = double.NaN, _lastCueTime = -999, _lastSpark = -999;
        string _builtLook;
        double _builtSpeed = -1;
        float _levelAt = -1, _missAt = -1;

        int _hits, _misses, _overhits;
        int _overEarly, _overLate;
        double _overEarlySum, _overLateSum;
        double _offsetSum, _absOffsetSum;
        readonly int[] _overhitsByPad = new int[10];
        string _songName, _keyName;
        object _notesRef;

        public void Reset()
        {
            LogSummary();
            Silence();
            Detach();
            _gm = null;
            _player = null;
            _lanePan = null;
            _events.Clear(); _order.Clear();
            _builtLook = null;
            _builtSpeed = -1;
            _ei = 0;
            _lastTime = double.NaN;
            _levelAt = -1;
        }

        public void Silence()
        {
            _lastTime = double.NaN;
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
                _engine.OnPadHit -= OnPad;
                _engine.OnOverhit -= OnOverhit;
                _engine.OnStarPowerPhraseHit -= OnPhraseHit;
                _engine.OnStarPowerPhraseMissed -= OnPhraseMissed;
                _engine.OnStarPowerStatus -= _layer.StarPower.OnStatus;
                _engine.OnStarPowerReady -= _layer.StarPower.OnReady;
            }
            catch { }
            _engine = null;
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
                    var p = bp as DrumsPlayer;
                    if (p == null || p.Player == null || p.Player.Profile.IsBot != (pass == 1) || SoundOwner.Skip(p.Player, _layer)) continue;
                    var notesProp = typeof(TrackPlayer<DrumsEngine, DrumNote>).GetProperty("Notes", BF);
                    var notes = notesProp != null ? notesProp.GetValue(p, null) as List<DrumNote> : null;
                    if (notes == null || notes.Count == 0) { humanLoading |= pass == 0; continue; }
                    _player = p;
                    var inst = p.Player.Profile.CurrentInstrument;
                    _fiveLane = inst == Instrument.FiveLaneDrums;
                    _pro = inst == Instrument.ProDrums;
                    _splitKick = p.Player.Profile.CurrentDifficulty == YARG.Core.Difficulty.ExpertPlus;
                    _lefty = p.Player.Profile.LeftyFlip;
                    _keyName = _layer.Highway.ApplyKey(_gm.Chart);
                    BuildLanePans();
                    Wire(notes);
                    _hits = _misses = _overhits = 0; _offsetSum = _absOffsetSum = 0;
                    _overEarly = _overLate = 0; _overEarlySum = _overLateSum = 0;
                    Array.Clear(_overhitsByPad, 0, _overhitsByPad.Length);
                    try { _songName = YARG.GlobalVariables.State.CurrentSong.Name + " (" + inst + ", " + p.Player.Profile.CurrentDifficulty + ")"; } catch { _songName = "?"; }
                    MelonLogger.Msg("DrumSound: " + _events.Count + " notes for " + p.Player.Profile.Name + ", " + inst + ", " + _keyName);
                    return true;
                }
            }
            catch (NullReferenceException) { }
            catch (Exception ex) { ModLog.Warn("DrumSound.Attach", ex); }
            return false;
        }

        void Wire(List<DrumNote> notes)
        {
            _notesRef = notes;
            Build(notes);
            Detach();
            _engine = _player.Engine;
            if (_engine != null)
            {
                _engine.OnNoteHit += OnHit;
                _engine.OnNoteMissed += OnMiss;
                _engine.OnPadHit += OnPad;
                _engine.OnOverhit += OnOverhit;
                _engine.OnStarPowerPhraseHit += OnPhraseHit;
                _engine.OnStarPowerPhraseMissed += OnPhraseMissed;
                if (!_player.Player.Profile.IsBot) _engine.OnStarPowerStatus += _layer.StarPower.OnStatus;
                if (!_player.Player.Profile.IsBot) _engine.OnStarPowerReady += _layer.StarPower.OnReady;
            }
        }

        void CheckPracticeSection()
        {
            try
            {
                var notesProp = typeof(TrackPlayer<DrumsEngine, DrumNote>).GetProperty("Notes", BF);
                var notes = notesProp != null ? notesProp.GetValue(_player, null) as List<DrumNote> : null;
                if (notes == null || (ReferenceEquals(notes, _notesRef) && ReferenceEquals(_player.Engine, _engine))) return;
                Wire(notes);
                MelonLogger.Msg("DrumSound: practice section changed, " + _events.Count + " notes");
            }
            catch (Exception ex) { ModLog.Warn("DrumSound.CheckPracticeSection", ex); }
        }

        string SoundOf(int pad) => SoundOf(pad, _fiveLane);
        float[] _lanePan;
        float PanOf(int pad) => _lanePan != null && pad > 0 && pad < _lanePan.Length && !float.IsNaN(_lanePan[pad]) ? _lanePan[pad] : PanOf(pad, _fiveLane);

        void BuildLanePans()
        {
            _lanePan = null;
            try
            {
                var m = _player.GetType().GetMethod("GetHighwayOrderingInfo", BF);
                if (m == null) return;
                int[] pads = _fiveLane ? new[] { 1, 2, 3, 4, 5 } : _pro ? new[] { 1, 2, 3, 4, 5, 6, 7 } : new[] { 1, 2, 3, 4 };
                var pos = new Dictionary<int, int>();
                var distinct = new List<int>();
                foreach (var pad in pads)
                {
                    var info = m.Invoke(_player, new object[] { pad });
                    int p = (int) info.GetType().GetProperty("Position").GetValue(info, null);
                    // YARG answers -1 for a pad that has no lane on this highway.
                    if (p < 0) continue;
                    pos[pad] = p;
                    if (!distinct.Contains(p)) distinct.Add(p);
                }
                // Fewer than two lanes would put every pad in the centre: keep the fixed pans instead.
                if (distinct.Count < 2)
                {
                    MelonLogger.Msg("DrumSound: highway gave " + distinct.Count + " lane positions, using the fixed pans");
                    return;
                }
                distinct.Sort();
                var pans = new float[10];
                for (int i = 0; i < pans.Length; i++) pans[i] = float.NaN;
                foreach (var kv in pos)
                {
                    int rank = distinct.IndexOf(kv.Value);
                    pans[kv.Key] = distinct.Count > 1 ? -0.8f + 1.6f * rank / (distinct.Count - 1) : 0f;
                }
                _lanePan = pans;
            }
            catch (Exception ex) { ModLog.Warn("DrumSound.BuildLanePans", ex); }
        }
        int PadOfAction(DrumsAction a) => PadOfAction(a, _fiveLane, _pro);

        internal static string SoundOf(int pad, bool fiveLane)
        {
            if (pad == 0) return "kick";
            if (fiveLane)
            {
                switch (pad)
                {
                    case 1: return "padred";
                    case 2: return "cymyellow";
                    case 3: return "padblue";
                    case 4: return "cymgreen";
                    case 5: return "padgreen5";
                    default: return "padblue";
                }
            }
            switch (pad)
            {
                case 1: return "padred";
                case 2: return "padyellow";
                case 3: return "padblue";
                case 4: return "padgreen";
                case 5: return "cymyellow";
                case 6: return "cymblue";
                case 7: return "cymgreen";
                default: return "padblue";
            }
        }

        internal static float PanOf(int pad, bool fiveLane)
        {
            if (pad == 0 || pad == 9) return 0f;
            if (fiveLane)
            {
                switch (pad) { case 1: return -0.8f; case 2: return -0.4f; case 3: return 0f; case 4: return 0.4f; default: return 0.8f; }
            }
            switch (pad)
            {
                case 1: return -0.75f;
                case 2: case 5: return -0.25f;
                case 3: case 6: return 0.25f;
                default: return 0.75f;
            }
        }

        internal static int PadOfAction(DrumsAction a, bool fiveLane, bool pro)
        {
            if (a == DrumsAction.Kick) return 0;
            int n = (int) a;
            if (fiveLane)
            {
                switch (n) { case 0: return 1; case 4: return 2; case 2: return 3; case 5: return 4; case 3: return 5; default: return 3; }
            }
            if (n <= 3) return n + 1;
            if (n <= 6) return pro ? n + 1 : n - 2;
            return 3;
        }

        void Build(List<DrumNote> notes)
        {
            _events.Clear(); _lanes.Clear(); _fills.Clear();
            Event prev = null;
            Lane lane = null;
            foreach (var n in notes)
            {
                var e = new Event { Time = n.Time, Star = n.IsStarPower, StarStart = n.IsStarPowerStart, Call = ListenRepeat.CallTime(n) };
                foreach (var c in n.AllNotes)
                {
                    if (c.IsLane && !e.HasCall)
                    {
                        if (c.IsLaneStart || lane == null)
                        {
                            if (lane != null) _lanes.Add(lane);
                            lane = new Lane { Start = c.Time, Swell = c.IsTrill };
                        }
                        if (!lane.Pads.Contains(c.Pad) && lane.Pads.Count < 2) lane.Pads.Add(c.Pad);
                        lane.End = c.Time;
                        if (c.IsLaneEnd) { _lanes.Add(lane); lane = null; }
                        continue;
                    }
                    if (c.IsStarPowerActivator) e.Activator = true;
                    if (e.Pads.Contains(c.Pad)) continue;
                    e.Pads.Add(c.Pad);
                    // Ghost: soft with a whisper. Accent: loud with a crack, so the two are easy to tell apart.
                    e.Volumes.Add(c.IsGhost ? 0.35f : c.IsAccent ? 1f : 0.75f);
                    e.Marks.Add(c.IsGhost ? 1 : c.IsAccent ? 2 : 0);
                    e.Second.Add(c.IsDoubleKick);
                    if (c.Pad >= 0 && c.Pad < 30) e.Mask |= 1 << c.Pad;
                }
                if (e.Pads.Count == 0) continue;
                e.Gap = prev != null ? e.Time - prev.Time : double.PositiveInfinity;
                _events.Add(e);
                prev = e;
            }
            if (lane != null) _lanes.Add(lane);
            try
            {
                var trackProp = typeof(TrackPlayer<DrumsEngine, DrumNote>).GetProperty("NoteTrack", BF);
                var track = trackProp != null ? trackProp.GetValue(_player, null) as InstrumentDifficulty<DrumNote> : null;
                if (track != null)
                    foreach (var ph in track.Phrases)
                        if (ph.Type == PhraseType.DrumFill) _fills.Add(new Fill { Start = ph.Time, End = ph.TimeEnd });
                _fills.Sort((a, b) => a.Start.CompareTo(b.Start));
            }
            catch (Exception ex) { ModLog.Warn("DrumSound fills", ex); }
            // Every drum note plays its own pads, repeats included, so a repeating rhythm is heard as it is.
            // That is busy on Expert, but it is the part to learn.
            Schedule();
        }

        void Schedule()
        {
            double speed = SongSpeed();
            var sync = _gm.Chart.SyncTrack;
            foreach (var e in _events)
            {
                e.Lead = CueLead.Before(sync, true, e.Time, speed);
                e.Cue = e.HasCall ? e.Call : e.Time - e.Lead;
                // Lane lead-in: as long as set (real time), shortened to fit after the previous note, with its
                // peak on the hit. None where notes are too close for it to be heard.
                e.LeadLen = 0;
                if (_layer.Settings.DrumLaneLeadIn && !e.HasCall)
                {
                    double len = Math.Min(_layer.Settings.DrumLeadInSeconds * speed, e.Gap);
                    if (len / speed >= MinLeadIn) e.LeadLen = len;
                }
                e.LeadAt = e.Time - e.LeadLen;
            }
            _leadOrder.Clear();
            for (int i = 0; i < _events.Count; i++) if (_events[i].LeadLen > 0) _leadOrder.Add(i);
            _leadOrder.Sort((a, b) => { int c = _events[a].LeadAt.CompareTo(_events[b].LeadAt); return c != 0 ? c : a.CompareTo(b); });
            _order.Clear();
            for (int i = 0; i < _events.Count; i++) _order.Add(i);
            _order.Sort((a, b) => { int c = _events[a].Cue.CompareTo(_events[b].Cue); return c != 0 ? c : a.CompareTo(b); });
            _laneLead.Clear();
            _laneEnd.Clear();
            for (int k = 0; k < _lanes.Count; k++)
            {
                var l = _lanes[k];
                l.Cue = l.Start - CueLead.Before(sync, true, l.Start, speed);
                // The lane lead-in of a roll or tremolo, as for a note: its first pad swelling in to the start, shortened to fit after
                // whatever comes before it.
                double before = k > 0 ? _lanes[k - 1].End : double.NegativeInfinity;
                foreach (var e in _events) if (e.Time < l.Start && e.Time > before) before = e.Time;
                l.Gap = l.Start - before;
                l.LeadLen = 0;
                if (_layer.Settings.DrumLaneLeadIn && l.Pads.Count > 0)
                {
                    double len = Math.Min(_layer.Settings.DrumLeadInSeconds * speed, l.Gap);
                    if (len / speed >= MinLeadIn) l.LeadLen = len;
                }
                l.LeadAt = l.Start - l.LeadLen;
                if (l.LeadLen > 0) _laneLead.Add(k);
                // The roll's own sound stops one look-ahead before its end, as a hold's tone does (Hold Releases Follow Look-ahead).
                l.Stop = _layer.Settings.HoldReleasesFollowLookAhead ? Math.Max(l.End - (l.Start - l.Cue), l.Cue + 0.1) : l.End;
                // The end sound: the Let go chime at the end, or a rattle that starts as long before it as it takes to build to the pop.
                l.Rise = 0;
                l.EndAt = double.PositiveInfinity;
                string endMode = _layer.Settings.DrumRollEndMode;
                if (endMode != "off" && l.End - l.Start >= 0.25)
                {
                    l.Rise = endMode == "rattle" ? Math.Min(0.4, (l.End - l.Start) / speed * 0.8) : 0;
                    l.EndAt = l.End - l.Rise * speed;
                    _laneEnd.Add(k);
                }
            }
            _laneEnd.Sort((a, b) => { int c = _lanes[a].EndAt.CompareTo(_lanes[b].EndAt); return c != 0 ? c : a.CompareTo(b); });
            _laneLead.Sort((a, b) => { int c = _lanes[a].LeadAt.CompareTo(_lanes[b].LeadAt); return c != 0 ? c : a.CompareTo(b); });
            foreach (var f in _fills)
            {
                f.Cue = f.Start - CueLead.Before(sync, true, f.Start, speed);
                f.EndCue = f.End - CueLead.Before(sync, true, f.End, speed);
                foreach (var e in _events)
                {
                    if (!e.Activator || Math.Abs(e.Time - f.End) > 0.01 || !e.HasCall) continue;
                    double shift = e.Time - e.Call;
                    f.Cue = f.Start - shift;
                    f.EndCue = e.Call;
                    break;
                }
            }
            _li = _fi = _hi = _ldi = _lhi = _lldi = _lei = 0;
            _builtLook = LookKey();
            _builtSpeed = speed;
            _ei = 0;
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
                if (LookKey() != _builtLook || SongSpeed() != _builtSpeed) { Silence(); Schedule(); }
                if (double.IsNaN(_lastTime) || now < _lastTime - 0.05 || now > _lastTime + 0.5) Seek(now);
                _lastTime = now;

                float real = Time.unscaledTime;
                if (_levelAt > 0 && real >= _levelAt)
                {
                    _levelAt = -1;
                    try { _layer.Bank.PlayLevel((int) Math.Round(_engine.GetStarPowerBarAmount() * 4), 0.8f); } catch { }
                }

                for (int h = _holds.Count - 1; h >= 0; h--)
                    if (_holds[h].StopAt <= now) { CuePlayer.FadeOut(_holds[h].Channel, 25); _holds.RemoveAt(h); }

                while (_ei < _order.Count && _events[_order[_ei]].Cue <= now)
                {
                    var e = _events[_order[_ei]];
                    if (e.Time > now)
                    {
                        if (e.HasCall) SongKey.At(_layer, now); else SongKey.Ahead(_layer, e.Time, now);
                        Fire(e, e.Lead);
                    }
                    _ei++;
                }
                while (_ldi < _leadOrder.Count && _events[_leadOrder[_ldi]].LeadAt <= now)
                {
                    var e = _events[_leadOrder[_ldi++]];
                    if (e.Time > now + 0.02 && e.LeadAt > now - 0.05 && _layer.Settings.DrumLaneLeadIn) { SongKey.At(_layer, e.Time); PlayLeadIn(e); }
                }
                // The hit bar sound: at the moment each note reaches the hit bar, after its sound ahead.
                while (_hi < _events.Count && _events[_hi].Time <= now)
                {
                    var e = _events[_hi++];
                    if (e.Time > now - 0.05 && _layer.Settings.DrumHitBarOn && !e.HasCall) { SongKey.At(_layer, e.Time); HitBar(e); }
                }
                while (_lldi < _laneLead.Count && _lanes[_laneLead[_lldi]].LeadAt <= now)
                {
                    var l = _lanes[_laneLead[_lldi++]];
                    if (l.Start > now + 0.02 && l.LeadAt > now - 0.05 && _layer.Settings.DrumLaneLeadIn) { SongKey.At(_layer, l.Start); PlayLaneLeadIn(l); }
                }
                // The hit bar sound at the start of a roll or tremolo, where its first note is.
                while (_lhi < _lanes.Count && _lanes[_lhi].Start <= now)
                {
                    var l = _lanes[_lhi++];
                    if (l.Start > now - 0.05 && _layer.Settings.DrumHitBarOn) { SongKey.At(_layer, l.Start); LaneHitBar(l); }
                }
                while (_li < _lanes.Count && _lanes[_li].Cue <= now)
                {
                    var l = _lanes[_li++];
                    if (l.Stop > now) { SongKey.Ahead(_layer, l.Start, now); StartLane(l); }
                }
                while (_lei < _laneEnd.Count && _lanes[_laneEnd[_lei]].EndAt <= now)
                {
                    var l = _lanes[_laneEnd[_lei++]];
                    if (l.EndAt > now - 0.05) PlayRollEnd(l);
                }
                while (_fi < _fills.Count && _fills[_fi].Cue <= now)
                {
                    var f = _fills[_fi++];
                    if (f.EndCue > now && CanActivate()) _layer.Bank.PlayFill((f.EndCue - now) / (_builtSpeed > 0 ? _builtSpeed : 1.0), 0.7f);
                }

            }
            catch (Exception ex) { ModLog.Warn("DrumSound.Tick", ex); }
        }

        void Seek(double now)
        {
            Silence();
            _ei = 0;
            while (_ei < _order.Count && _events[_order[_ei]].Cue <= now) _ei++;
            _hi = 0;
            while (_hi < _events.Count && _events[_hi].Time <= now) _hi++;
            _ldi = 0;
            while (_ldi < _leadOrder.Count && _events[_leadOrder[_ldi]].LeadAt <= now) _ldi++;
            _lastHbTime = -999;
            _lastHbMask = 0;
            _li = 0;
            while (_li < _lanes.Count && _lanes[_li].End <= now) _li++;
            _lhi = 0;
            while (_lhi < _lanes.Count && _lanes[_lhi].Start <= now) _lhi++;
            _lldi = 0;
            while (_lldi < _laneLead.Count && _lanes[_laneLead[_lldi]].LeadAt <= now) _lldi++;
            _lei = 0;
            while (_lei < _laneEnd.Count && _lanes[_laneEnd[_lei]].EndAt <= now) _lei++;
            _fi = 0;
            while (_fi < _fills.Count && _fills[_fi].Cue <= now) _fi++;
            _lastCueMask = 0;
            _lastCueTime = -999;
            _lastSpark = -999;
        }

        bool CanActivate()
        {
            try { return _engine != null && _engine.CanStarPowerActivate; } catch { return false; }
        }

        void StartLane(Lane l)
        {
            // The first pad's note sound, once, so the start of the roll is a clear note and not only the loop fading in.
            if (l.Pads.Count > 0) _layer.Bank.PlayDrum(SoundOf(l.Pads[0]), PanOf(l.Pads[0]), 0.75f);
            for (int i = 0; i < l.Pads.Count; i++)
            {
                int ch = _layer.Bank.StartRoll(SoundOf(l.Pads[i]), l.Swell, i == 1, PanOf(l.Pads[i]), 0.7f);
                if (ch != 0) _holds.Add(new Hold { Channel = ch, StopAt = l.Stop });
            }
        }

        void Fire(Event e, double lead)
        {
            bool active = false;
            try { active = _engine.EngineStats.IsStarPowerActive; } catch { }
            if (e.Activator && CanActivate()) _layer.Bank.Play("drumactivator", 0.8f);
            bool soon = e.Time - _lastCueTime < MinGap;
            if (!soon || (e.Mask & ~_lastCueMask) != 0)
            {
                _lastCueMask = soon ? _lastCueMask | e.Mask : e.Mask;
                for (int i = 0; i < e.Pads.Count; i++)
                {
                    float pan = PanOf(e.Pads[i]);
                    _layer.Bank.PlayDrum(SoundOf(e.Pads[i]), pan, e.Volumes[i]);
                    if (e.Marks[i] != 0) _layer.Bank.PlayDrumMark(e.Marks[i] == 1, pan, 0.9f);
                }
                _lastCueTime = e.Time;
            }
            if (e.StarStart && HighwayCues.PhraseMakesReady(_engine, active)) { _lastSpark = e.Time; _layer.Bank.Play("spstart", 0.8f); }
            else if (e.Star && e.Time - _lastSpark >= 0.15) { _lastSpark = e.Time; _layer.Bank.Play("spnote", 0.8f); }
        }

        // How far to the side the kick sounds when Expert Plus splits it between the feet.
        const float KickSplitPan = 0.5f;

        // The gap between pads hit together, for each lane further right.
        const int PadStaggerMs = 3;

        float KickPan(bool second)
        {
            if (!_splitKick) return 0f;
            float pan = second ? -KickSplitPan : KickSplitPan;
            return _lefty ? -pan : pan;
        }

        string LookKey() => CueLead.Key(true) + "|" + _layer.Settings.DrumLeadInKey;

        // The lane lead-in of a note: each pad's sound fading in in its lane, cut off by the hit bar sound at the hit.
        void PlayLeadIn(Event e)
        {
            int count = e.Pads.Count;
            if (count == 0) return;
            float volume = 0.8f / (float) Math.Sqrt(count);
            double seconds = e.LeadLen / (_builtSpeed > 0 ? _builtSpeed : 1.0);
            for (int i = 0; i < count; i++)
            {
                int pad = e.Pads[i];
                float pan = pad == 0 ? KickPan(e.Second[i]) : PanOf(pad);
                _layer.Bank.PlayDrumLeadIn(SoundOf(pad), pan, seconds, volume);
            }
        }

        void HitBar(Event e)
        {
            bool perPad = _layer.Settings.DrumHitBarPerPad;
            // A repeat of the same pads within a few milliseconds is one sound, as with the sounds ahead.
            bool soon = e.Time - _lastHbTime < MinGap;
            if (soon && (e.Mask & ~_lastHbMask) == 0) return;
            _lastHbMask = soon ? _lastHbMask | e.Mask : e.Mask;
            _lastHbTime = e.Time;
            for (int i = 0; i < e.Pads.Count; i++)
            {
                int pad = e.Pads[i];
                float pan = pad == 0 ? KickPan(e.Second[i]) : PanOf(pad);
                // A ghost note is softer; everything else is full level, since the sounds are already as loud as they go.
                float volume = e.Volumes[i] < 0.5f ? 0.7f : 1f;
                // Pads hit together are spread a few milliseconds apart, left to right, so their noise bursts
                // do not add up in phase and hide each other. A pad hit alone, and the kick, are exact.
                int rank = 0;
                if (pad != 0)
                    for (int j = 0; j < e.Pads.Count; j++)
                    {
                        if (j == i || e.Pads[j] == 0) continue;
                        float other = PanOf(e.Pads[j]);
                        if (other < pan || (other == pan && j < i)) rank++;
                    }
                _layer.Bank.PlayDrumHitBar(SoundOf(pad), perPad, pan, volume, rank * PadStaggerMs);
            }
        }

        // The end of a roll, tremolo or swell: the rattle that builds to a pop on the end, or the classic Let go chime on it.
        void PlayRollEnd(Lane l)
        {
            if (l.Rise > 0) _layer.Bank.PlayRollEnd(l.Rise, 0.8f);
            else _layer.Bank.Play("release", 0.5f);
        }

        // The lane lead-in of a roll or tremolo: its first pad's sound swelling in, cut off by the hit bar sound at its start.
        void PlayLaneLeadIn(Lane l)
        {
            int pad = l.Pads[0];
            _layer.Bank.PlayDrumLeadIn(SoundOf(pad), pad == 0 ? KickPan(false) : PanOf(pad), l.LeadLen / (_builtSpeed > 0 ? _builtSpeed : 1.0), 0.8f);
        }

        // The hit bar sound of a roll or tremolo's first note, which is on its first pad.
        void LaneHitBar(Lane l)
        {
            if (l.Pads.Count == 0) return;
            int pad = l.Pads[0];
            _layer.Bank.PlayDrumHitBar(SoundOf(pad), _layer.Settings.DrumHitBarPerPad, pad == 0 ? KickPan(false) : PanOf(pad), 1f, 0);
        }

        void LogSummary()
        {
            if ((object) _player == null || _hits + _misses + _overhits == 0) return;
            string timing = _hits > 0
                ? ", hits on average " + Math.Round(Math.Abs(_offsetSum / _hits) * 1000) + " ms " + (_offsetSum >= 0 ? "late" : "early")
                  + ", typically " + Math.Round(_absOffsetSum / _hits * 1000) + " ms off"
                : "";
            var wrong = new List<string>();
            for (int pad = 0; pad < _overhitsByPad.Length; pad++)
                if (_overhitsByPad[pad] > 0) wrong.Add(SoundOf(pad) + " " + _overhitsByPad[pad]);
            string near = _overEarly + _overLate > 0
                ? ", overhits near a note: " + _overEarly + " early (average " + Math.Round(_overEarly > 0 ? _overEarlySum / _overEarly * 1000 : 0) + " ms), "
                  + _overLate + " late (average " + Math.Round(_overLate > 0 ? _overLateSum / _overLate * 1000 : 0) + " ms)"
                : "";
            MelonLogger.Msg("DrumSound summary, " + _songName + ": " + _hits + " hit, " + _misses + " missed, " + _overhits + " overhits" + near
                + (wrong.Count > 0 ? " (" + string.Join(", ", wrong.ToArray()) + ")" : "") + timing
                + ", " + _lanes.Count + " rolls and swells, " + _fills.Count + " fills"
                + ", look-ahead " + CueLead.Describe(true) + ", " + _keyName);
        }

        void OnHit(int index, DrumNote note)
        {
            if (_gm == null || _gm.Paused) return;
            try
            {
                double off = GameplayContext.JudgeTime(_gm, _player) - note.Time;
                _hits++; _offsetSum += off; _absOffsetSum += Math.Abs(off);
                if (_layer.NoteSoundsOn)
                {
                    SongKey.At(_layer, note.Time);
                    _layer.Bank.PlayDrumHit(SoundOf(note.Pad), PanOf(note.Pad), 0.9f);
                }
            }
            catch { }
        }

        void OnMiss(int index, DrumNote note)
        {
            if (_gm == null || _gm.Paused) return;
            _misses++;
            float now = Time.unscaledTime;
            if (now - _missAt < 0.06f) return;
            _missAt = now;
            if (_layer.NoteSoundsOn) _layer.Bank.Play("miss", 0.9f);
        }

        void OnPad(DrumsAction action, bool noteWasHit, bool bonus, bool overhitInLane, DrumNoteType type, float velocity)
        {
            // Only remembered here: YARG forgives extra strokes inside a roll, a swell or a big rock ending
            // (OnPadHit fires, Overhit() then returns with no penalty). OnOverhit, fired right after for a
            // real overhit, plays the buzz.
            _overPad = noteWasHit ? -1 : PadOfAction(action);
        }

        int _overPad = -1;

        void OverhitSound()
        {
            int pad = _overPad;
            _overPad = -1;
            if (pad < 0) return;
            if (pad < _overhitsByPad.Length) _overhitsByPad[pad]++;
            try
            {
                double t = GameplayContext.JudgeTime(_gm, _player), best = double.MaxValue;
                foreach (var e in _events) if (Math.Abs(e.Time - t) < Math.Abs(best)) best = t - e.Time;
                if (best != double.MaxValue && Math.Abs(best) < 0.5)
                {
                    if (best < 0) { _overEarly++; _overEarlySum += -best; } else { _overLate++; _overLateSum += best; }
                }
            }
            catch { }
            if (!_layer.NoteSoundsOn) return;
            _layer.Bank.Play("overstrum", 0.5f);
            _layer.Bank.PlayDrum(SoundOf(pad), PanOf(pad), 0.35f);
        }

        void OnOverhit()
        {
            if (_gm == null || _gm.Paused) { _overPad = -1; return; }
            _overhits++;
            OverhitSound();
        }

        void OnPhraseHit(DrumNote note)
        {
            if (_gm == null || _gm.Paused) return;
            _levelAt = Time.unscaledTime + 0.5f;
        }

        void OnPhraseMissed(DrumNote note)
        {
            if (_gm == null || _gm.Paused) return;
            if (_layer.Settings.AudioOn) _layer.Bank.Play("splost", 0.6f);
        }
    }
}
