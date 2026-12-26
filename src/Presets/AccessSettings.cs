using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using MelonLoader;
using UnityEngine;
using YARG.Core.Game;
using YARG.Settings.Types;

namespace YargAccess
{
    // The accessibility settings a part of the game reads, from one source: Global (the live settings the menus edit) or one
    // preset (a snapshot of its values, each setting not listed taking its own default). The game reads settings through one of
    // these, never from the live setting objects, so a player can read the preset of their own profile and nothing is swapped in
    // and out of the live settings (ACCESSIBILITY-PRESETS-DESIGN.md).
    //
    //   AccessSettings.For(profile)   the settings of that profile's preset, Global when it has none. What a chart is cut by, and
    //                                 what each player's cues will read once every player has cue layers of their own.
    //   AccessSettings.Current        the settings the cue sounds and the in-song speech use now: player one's in a song (until
    //                                 each player has their own cue layer), Global anywhere else.
    //   AccessSettings.ForPlayerOne() player one's, in the menus too: what a menu says about how the next song will play.
    //   AccessSettings.Global         the live settings.
    //
    // A preset's settings are an immutable snapshot, made once and dropped by Invalidate when a preset, the profile bindings or
    // the files change. The member names are the ones ModSettings has for Global.
    public sealed class AccessSettings
    {
        public readonly string Id;

        // Global reads these live settings; a preset reads its own values.
        readonly Dictionary<string, ISettingType> _live;
        readonly Dictionary<string, bool> _bools;
        readonly Dictionary<string, float> _floats;
        readonly Dictionary<string, string> _strings;

        public bool IsGlobal { get { return _live != null; } }

        // Set on a copy that plays in another mode for this run (see SetRunStyle); null on every other snapshot.
        readonly string _playStyle;

        // A copy of another snapshot with one different Play Style. It shares the other's values, Global's live ones included.
        AccessSettings(AccessSettings basis, string playStyle)
        {
            Id = basis.Id; _live = basis._live; _bools = basis._bools; _floats = basis._floats; _strings = basis._strings;
            _playStyle = playStyle;
        }

        AccessSettings(string id, Dictionary<string, ISettingType> live)
        {
            Id = id; _live = live;
        }

        // A snapshot of a preset: each setting it holds, from the preset, else its own default, else Global's current value; a value
        // its setting does not accept is not used.
        AccessSettings(AccPreset p)
        {
            Id = p.Id;
            _bools = new Dictionary<string, bool>(StringComparer.Ordinal);
            _floats = new Dictionary<string, float>(StringComparer.Ordinal);
            _strings = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var e in PresetStore.PresetSettings())
            {
                string text = p.Get(e.Id, null);
                if (text == null || !PresetValue.Valid(e.Setting, text)) text = PresetDefaults.Of(e.Id);
                if (text == null || !PresetValue.Valid(e.Setting, text)) text = PresetValue.Current(e.Setting);
                if (text == null) continue;
                if (e.Setting is ToggleSetting) _bools[e.Id] = bool.Parse(text);
                else if (e.Setting is SliderSetting) _floats[e.Id] = float.Parse(text, CultureInfo.InvariantCulture);
                else _strings[e.Id] = text;
            }
        }

        // ---- Sources ----------------------------------------------------------------------------------------------------

        static AccessSettings _global;
        static readonly Dictionary<string, AccessSettings> _presets = new Dictionary<string, AccessSettings>(StringComparer.Ordinal);
        static readonly Dictionary<Guid, AccessSettings> _byProfile = new Dictionary<Guid, AccessSettings>();

        public static AccessSettings Global
        {
            get
            {
                if (_global == null || _global._live.Count == 0)
                {
                    var live = new Dictionary<string, ISettingType>(StringComparer.Ordinal);
                    foreach (var e in PresetStore.PresetSettings()) live[e.Id] = e.Setting;
                    _global = new AccessSettings(AccPreset.GlobalId, live);
                }
                return _global;
            }
        }

        // The settings of a preset by its id; Global for Global and for a preset that is gone.
        public static AccessSettings ForId(string presetId)
        {
            if (string.IsNullOrEmpty(presetId) || presetId == AccPreset.GlobalId) return Global;
            AccessSettings s;
            if (_presets.TryGetValue(presetId, out s)) return s;
            var p = PresetStore.Find(presetId);
            if (p == null) return Global;
            s = new AccessSettings(p);
            _presets[presetId] = s;
            return s;
        }

        // The settings of a profile's preset, Global when the profile has none (or is null).
        public static AccessSettings For(YargProfile profile)
        {
            if (profile == null) return Global;
            AccessSettings s;
            if (_byProfile.TryGetValue(profile.Id, out s)) return s;
            s = ForId(ProfilePresets.PresetIdFor(profile.Id));
            _byProfile[profile.Id] = s;
            return Run(profile.Id, s);
        }

        // ---- Play Mode for this run ---------------------------------------------------------------------------------------
        // A player can play one run in another mode (audio cues or Visible Cues) without changing their preset: a sighted family
        // member on a blind player's profile, say. Kept in memory only, per profile, and cleared when the song ends.

        static readonly Dictionary<Guid, string> _runStyle = new Dictionary<Guid, string>();
        static readonly Dictionary<string, AccessSettings> _derived = new Dictionary<string, AccessSettings>(StringComparer.Ordinal);

        static AccessSettings Run(Guid id, AccessSettings basis)
        {
            string style;
            if (_runStyle.Count == 0 || !_runStyle.TryGetValue(id, out style)) return basis;
            AccessSettings d;
            string key = basis.Id + "|" + style;
            if (!_derived.TryGetValue(key, out d)) _derived[key] = d = new AccessSettings(basis, style);
            return d;
        }

        // The mode this profile plays in for this run only ("repeat", "hear" or "visible"), or null for its preset's own.
        public static string RunStyle(YargProfile profile)
        {
            string style;
            return profile != null && _runStyle.TryGetValue(profile.Id, out style) ? style : null;
        }

        // A run style the mod set as a default (Visible Cues for a player who has not chosen a cue output), not one the player picked.
        static readonly HashSet<Guid> _runAuto = new HashSet<Guid>();
        // Players who have had their default, so a later pick of the preset's own style sticks.
        static readonly HashSet<Guid> _runDefaulted = new HashSet<Guid>();

        public static bool RunStyleIsAuto(YargProfile profile) { return profile != null && _runAuto.Contains(profile.Id); }

        // Gives a player other than player one Visible Cues for this run, once, until they pick a cue output. False when it did nothing.
        public static bool DefaultToVisible(YargProfile profile)
        {
            if (profile == null || _runDefaulted.Contains(profile.Id) || _runStyle.ContainsKey(profile.Id) || !For(profile).AudioOn) return false;
            _runDefaulted.Add(profile.Id);
            SetRunStyle(profile, "visible");
            _runAuto.Add(profile.Id);
            return true;
        }

        public static void SetRunStyle(YargProfile profile, string style)
        {
            if (profile == null) return;
            _runAuto.Remove(profile.Id);
            if (style == null) _runStyle.Remove(profile.Id); else _runStyle[profile.Id] = style;
            _derived.Clear();
            _frame = -1;
            _oneFrame = -1;
        }

        public static void ClearRunStyles()
        {
            _runDefaulted.Clear();
            _runAuto.Clear();
            if (_runStyle.Count == 0) return;
            _runStyle.Clear();
            _derived.Clear();
            _frame = -1;
            _oneFrame = -1;
        }

        // A preset, a binding or a file changed: every snapshot is made again when it is next read.
        public static void Invalidate()
        {
            _presets.Clear();
            _byProfile.Clear();
            _derived.Clear();
            _frame = -1;
            _oneFrame = -1;
        }

        // ---- Whose settings --------------------------------------------------------------------------------------------

        static int _mainThread = -1, _frame = -1, _oneFrame = -1;
        static AccessSettings _current, _one;

        // The settings the cue sounds and the in-song speech read: player one's in a song, Global anywhere else. Worked out once a
        // frame; from another thread, the last one worked out.
        public static AccessSettings Current
        {
            get
            {
                if (Thread.CurrentThread.ManagedThreadId != _mainThread) return _current ?? Global;
                int f = Time.frameCount;
                if (f != _frame)
                {
                    _frame = f;
                    _current = ResolveCurrent();
                }
                return _current;
            }
        }

        static AccessSettings ResolveCurrent()
        {
            try
            {
                if (!GameplayContext.InGameplay) return Global;
                var one = SoundOwner.PlayerOne();
                return one != null && one.Profile != null ? For(one.Profile) : Global;
            }
            catch (Exception ex) { ModLog.Warn("AccessSettings.ResolveCurrent", ex); return Global; }
        }

        // Player one's settings in the menus too: the first human in the band (else the first bot), as the chart is cut for.
        public static AccessSettings ForPlayerOne()
        {
            if (Thread.CurrentThread.ManagedThreadId != _mainThread) return _one ?? Global;
            int f = Time.frameCount;
            if (f != _oneFrame)
            {
                _oneFrame = f;
                _one = ResolveOne();
            }
            return _one;
        }

        static AccessSettings ResolveOne()
        {
            try
            {
                YargProfile first = null;
                foreach (var p in YARG.Player.PlayerContainer.Players)
                {
                    if (p == null || p.Profile == null) continue;
                    if (!p.Profile.IsBot) return For(p.Profile);
                    if (first == null) first = p.Profile;
                }
                return first != null ? For(first) : Global;
            }
            catch (Exception ex) { ModLog.Warn("AccessSettings.ResolveOne", ex); return Global; }
        }

        // ---- What changed while it was in effect ------------------------------------------------------------------------

        static AccessSettings _applied;
        static string _appliedId = AccPreset.GlobalId;

        // Counts the times the settings in effect changed from one preset to another (the editor starts on the one in a song).
        public static int Changes { get; private set; }

        // Every frame, from InputDriver.Tick. When the settings in effect change (a song starts for a profile with a preset, a song
        // ends, a preset in effect is edited), the cue sounds are brought up to date: volumes, key mode and the rebuilds a changed
        // value needs. Nothing is written to the live settings.
        public static void Tick()
        {
            try
            {
                _mainThread = Thread.CurrentThread.ManagedThreadId;
                var cur = Current;
                if (_applied == null) { _applied = cur; _appliedId = cur.Id; return; }
                if (ReferenceEquals(cur, _applied)) return;
                var before = _applied;
                _applied = cur;
                var changed = new HashSet<string>(StringComparer.Ordinal);
                foreach (var e in PresetStore.PresetSettings())
                    if (before.TextOf(e.Id) != cur.TextOf(e.Id)) changed.Add(e.Id);
                if (cur.Id != _appliedId) { Changes++; MelonLogger.Msg("AccessSettings: " + (cur.IsGlobal ? "Global" : cur.Id) + " in effect (was " + _appliedId + "), "
                    + changed.Count + " settings differ"); }
                _appliedId = cur.Id;
                ModSettings.ApplyEffects(changed);
            }
            catch (Exception ex) { ModLog.Warn("AccessSettings.Tick", ex); }
        }

        // A setting's value as the text a preset keeps it as.
        public string TextOf(string id)
        {
            if (_live != null)
            {
                ISettingType s;
                return _live.TryGetValue(id, out s) ? AccPreset.ToText(s.ValueAsObject) : null;
            }
            bool b; float f; string t;
            if (_bools.TryGetValue(id, out b)) return AccPreset.ToText(b);
            if (_floats.TryGetValue(id, out f)) return AccPreset.ToText(f);
            return _strings.TryGetValue(id, out t) ? t : null;
        }

        // ---- Typed reads ------------------------------------------------------------------------------------------------

        bool Bool(string id)
        {
            if (_live != null)
            {
                ISettingType s;
                var t = _live.TryGetValue(id, out s) ? s as ToggleSetting : null;
                if (t != null) return t.Value;
            }
            else
            {
                bool b;
                if (_bools.TryGetValue(id, out b)) return b;
            }
            bool r;
            string d = PresetDefaults.Of(id);
            return d != null && bool.TryParse(d, out r) && r;
        }

        float Float(string id)
        {
            if (_live != null)
            {
                ISettingType s;
                var t = _live.TryGetValue(id, out s) ? s as SliderSetting : null;
                if (t != null) return t.Value;
            }
            else
            {
                float f;
                if (_floats.TryGetValue(id, out f)) return f;
            }
            float r;
            string d = PresetDefaults.Of(id);
            return d != null && float.TryParse(d, NumberStyles.Float, CultureInfo.InvariantCulture, out r) ? r : 0f;
        }

        string Str(string id)
        {
            if (_playStyle != null && id == "PlayStyle") return _playStyle;
            if (_live != null)
            {
                ISettingType s;
                var t = _live.TryGetValue(id, out s) ? s as ModSettings.NamedDropdown : null;
                if (t != null) return t.Value;
            }
            else
            {
                string v;
                if (_strings.TryGetValue(id, out v)) return v;
            }
            return PresetDefaults.Of(id) ?? "";
        }

        int Int(string id, int fallback)
        {
            int n;
            return int.TryParse(Str(id), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : fallback;
        }

        // ---- Playing ----------------------------------------------------------------------------------------------------

        public string PlayStyle { get { return Str("PlayStyle"); } }
        public bool ListenAndRepeat { get { return PlayStyle == "repeat"; } }

        // Visible cues: the player plays by sight. Everything that presents the song by sound or speech is off for them (the note
        // sounds, hit bar and lead-ins, beat ticks, pitch guide, in-song speech); the chart-changing settings still apply.
        public bool VisibleCues { get { return PlayStyle == "visible"; } }

        // True when this player hears the song's sounds and speech. Every sound path asks this one question.
        public bool AudioOn { get { return !VisibleCues; } }

        // Note Sounds stays a Global switch (it is not in presets); the settings in effect for player one decide the rest.
        public static bool NoteSoundsOn { get { return ModSettings.NoteSounds != null && ModSettings.NoteSounds.Value && Current.AudioOn; } }
        public string PlayStyleName
        {
            get
            {
                string v = PlayStyle;
                return ModSettings.PlayStyle != null ? ModSettings.PlayStyle.ValueToString(v) : v;
            }
        }
        public int CallLength { get { int n = Int("CallLength", 2); return n > 0 ? n : 2; } }
        public string CutHolds { get { var v = Str("CutHolds"); return v == "smart" || v == "always" ? v : v == "true" ? "always" : "off"; } }
        public bool DuckMusic { get { return Bool("DuckMusic"); } }
        public float DuckAmount { get { return Float("DuckAmount"); } }

        // The Look-ahead as the setting holds it: "150" to "300" (milliseconds), a note value, or "bar".
        public string LookAhead(bool drums) { return Str(drums ? "DrumLookAhead" : "LookAhead"); }
        public string LookAheadCount(bool drums) { return Str(drums ? "DrumLookAheadCount" : "LookAheadCount"); }

        public bool ClipLargerBars { get { return Str("LargerBars") == "clip"; } }
        // Smart Bar Handling: "off", "strict" or "broad".
        public string BarLineSource { get { var v = Str("BarLineSource"); return v == "lines" || v == "signature" ? v : "auto"; } }
        public string SmartBarMode { get { var v = Str("SmartBarMode"); return v == "strict" || v == "broad" ? v : "off"; } }
        public bool NoHolds { get { return Bool("NoHolds"); } }
        public int NoSimultaneousMode { get { string v = Str("NoSimultaneous"); return v == "high" ? 1 : v == "low" ? 2 : 0; } }
        public int ReducedFrequencyLevel { get { string v = Str("ReducedFrequency"); return v == "light" ? 1 : v == "medium" ? 2 : v == "heavy" ? 3 : 0; } }

        // A hold's tone stops one Look-ahead before the end of the hold, as it started one Look-ahead before the note. Always on in
        // Play What You Hear; Listen and Repeat is not changed.
        public bool HoldReleasesFollowLookAhead { get { return !ListenAndRepeat; } }

        // ---- Cue sounds -------------------------------------------------------------------------------------------------

        public bool FollowSongKey { get { return Str("CueKey") == "song"; } }
        public bool KeyChangesAtHit { get { return Str("KeyChangeTiming") == "hit"; } }
        public bool LongHoldsOn { get { return Str("LongHolds") != "off"; } }
        public bool LongHoldBookend { get { return Str("LongHolds") == "bookend"; } }
        public double LongHoldAfterSeconds { get { return Int("LongHoldAfter", 3000) / 1000.0; } }
        public double LongHoldLevel { get { return Int("LongHoldLevel", 35) / 100.0; } }
        public double LongHoldFadeSeconds { get { return Math.Max(100, Int("LongHoldFade", 2000)) / 1000.0; } }
        public bool NoiseHolds { get { return Str("HoldSound") != "tone"; } }
        // How much the pitched cues are levelled for how loud they seem: 0 off, 0.5 gentle, 1 strong.
        public double LoudnessBalanceAmount { get { string v = Str("LoudnessBalance"); return v == "strong" ? 1.0 : v == "gentle" ? 0.5 : 0.0; } }
        public bool MonoCues { get { return Bool("MonoCues"); } }
        public bool CueRepeats { get { return Bool("CueRepeats"); } }
        public float CueVolume { get { return Float("CueVolume"); } }
        // One cue's own volume, 0 to 100 (the Volume row of the cue).
        public float Volume(string cueId) { return Float("Volume_" + cueId); }
        public bool BeatTicks { get { return AudioOn && Bool("BeatTicks"); } }
        public bool SignatureFromLines { get { return Str("TimeSigSource") == "lines"; } }
        public bool BeatStopAtEnd { get { return Bool("BeatTickStop"); } }
        public bool BeatBySignature { get { return Str("BeatTickInterval") == "signature"; } }
        public string BeatTickSound { get { var v = Str("BeatTickSound"); return string.IsNullOrEmpty(v) ? "woodblock" : v; } }

        // The guitar, bass and keys hit bar cue: the classic sweep, or a lane lead-in (Play What You Hear only).
        public bool LaneLeadIn { get { return Str("HitBarCue") == "lane" && !ListenAndRepeat && AudioOn; } }
        public int LeadInStartPercent { get { return Int("LeadInStart", 20); } }
        public int LeadInNoisePercent { get { return Int("LeadInNoise", 0); } }
        public double LeadInSeconds { get { return Int("LeadInLength", 300) / 1000.0; } }
        // The click that cuts off a lane lead-in: in the centre, or in the note's lane.
        public bool LeadInClickInLane { get { return Str("LeadInClick") == "lane"; } }
        // Changes when anything the lead-ins are scheduled or made from changes.
        public string LeadInKey { get { return (LaneLeadIn ? "lane" : "classic") + ":" + LeadInStartPercent + ":" + (int) Math.Round(LeadInSeconds * 1000); } }

        public bool DrumLaneLeadIn { get { return Str("DrumHitBarCue") == "lane" && !ListenAndRepeat && AudioOn; } }
        // The hit bar sound also plays when only the lane lead-in is on, as the click that cuts it off.
        public bool DrumHitBarOn { get { return (Str("DrumHitBar") != "off" || DrumLaneLeadIn) && !ListenAndRepeat && AudioOn; } }
        // What marks the end of a roll, tremolo or swell: "rattle", "chime" or "off".
        public string DrumRollEndMode { get { return ListenAndRepeat || !AudioOn ? "off" : Str("DrumRollEnd"); } }
        public bool DrumHitBarPerPad { get { return Str("DrumHitBar") == "pad"; } }
        public int DrumLeadInStartPercent { get { return Int("DrumLeadInStart", 20); } }
        public int DrumLeadInNoisePercent { get { return Int("DrumLeadInNoise", 0); } }
        public double DrumLeadInSeconds { get { return Int("DrumLeadInLength", 300) / 1000.0; } }
        public string DrumLeadInKey { get { return (DrumLaneLeadIn ? "lane" : "off") + ":" + DrumLeadInStartPercent + ":" + (int) Math.Round(DrumLeadInSeconds * 1000); } }

        // ---- Sound design -----------------------------------------------------------------------------------------------

        // The waveform for a group of sounds: regular, sine, triangle, square or saw. A group left on "default" follows Default
        // Waveform, so one change moves every such group.
        public string WaveFor(string group)
        {
            string id;
            switch (group)
            {
                case "fivefret": id = "WaveFiveFret"; break;
                case "prokeys": id = "WaveProKeys"; break;
                case "drums": id = "WaveDrums"; break;
                case "vocals": id = "WaveVocals"; break;
                case "hit": id = "WaveHit"; break;
                default: id = null; break;
            }
            string v = id != null ? Str(id) : "default";
            if (v == "default" || v.Length == 0) v = Str("DefaultWave");
            return v.Length == 0 ? "regular" : v;
        }
        public double NoteDecaySeconds { get { return Int("NoteDecay", 100) / 1000.0; } }
        public int GlideSemitones { get { return Int("GlideDistance", 12); } }
        public double GlideSeconds { get { return Int("GlideTime", 100) / 1000.0; } }
        public double TapGapSeconds { get { return Int("TapGap", 50) / 1000.0; } }
        public double DrumDecaySeconds { get { return Int("DrumDecay", 70) / 1000.0; } }
        public double ShimmerLevel { get { return Int("CymbalShimmer", 100) / 100.0; } }
        public bool PreemptiveTaps { get { return Bool("PreemptiveTaps"); } }

        // ---- Vocals and speech ------------------------------------------------------------------------------------------

        public bool PitchGuide { get { return AudioOn && Bool("PitchGuide"); } }
        public bool PitchFeedback { get { return AudioOn && Bool("PitchFeedback"); } }
        // Speech During Songs: "all", "important" or "off".
        public string InSongSpeech { get { return SpeaksInSong ? Str("InSongSpeech") : "off"; } }
        public bool TimeSignatureSpeech { get { return SpeaksInSong && Bool("TimeSignatureSpeech"); } }
        public bool TimeSigBrief { get { return Str("TimeSigStyle") == "brief"; } }
        public bool StageEventSpeech { get { return SpeaksInSong && Bool("StageEventSpeech"); } }

        // Visible Cues has no speech in a song, unless the profile asks for it and it is the only player.
        public bool VisibleSpeechOn { get { return !AudioOn && Bool("VisibleCuesSpeech") && YARG.Player.PlayerContainer.Players.Count <= 1; } }
        public bool SpeaksInSong { get { return AudioOn || VisibleSpeechOn; } }

        // How this profile's speech in a song is spoken: "auto" (the screen reader) or "sapi" (Audio\Sapi.cs, on the player's own output).
        // With "uses menu settings" the profile follows the menu's mode and voice.
        public bool VoiceFollowsMenu { get { return Bool("InGameVoiceFollowsMenu"); } }
        public string SpeechMode { get { return VoiceFollowsMenu ? ModSettings.MenuMode() : Str("InGameSpeechMode"); } }
        public YargAccess.Audio.SapiConfig SapiVoice
        {
            get
            {
                if (VoiceFollowsMenu) return ModSettings.MenuVoice();
                return new YargAccess.Audio.SapiConfig(Str("SapiVoice"), Float("SapiRate") / 100f, Float("SapiPitch") / 100f, Float("SapiVolume") / 100f);
            }
        }
    }
}
