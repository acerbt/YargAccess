using System;
using System.Collections.Generic;
using MelonLoader;
using YARG.Settings;
using YARG.Settings.Metadata;
using YARG.Settings.Types;

namespace YargAccess
{
    public static class ModSettings
    {
        public const string TabName = "YargAccess";
        public const string GlossaryTabName = "YargAccessGlossary";
        const string Prefix = "YargAccess";

        class Option
        {
            public string Name;
            public string Description;
            public ISettingType Setting;
        }

        static readonly Dictionary<string, Option> _options = new Dictionary<string, Option>();
        static readonly List<string> _order = new List<string>();
        public class Page
        {
            public string Row, TabName, Title;
            public readonly List<string> Keys = new List<string>();
            public MetadataTab Tab;
        }
        static readonly List<Page> _pages = new List<Page>();
        static Page _glossaryPage;
        static readonly Dictionary<string, NamedDropdown> _glossary = new Dictionary<string, NamedDropdown>();
        static MelonPreferences_Category _category;
        static bool _tabInstalled;

        public static ToggleSetting ReadDescriptions { get; private set; }
        public static ToggleSetting AnnounceMusic { get; private set; }
        public static ToggleSetting AnnounceSections { get; private set; }
        public static ToggleSetting BumpersSwitchTabs { get; private set; }
        public static ToggleSetting ReadPosition { get; private set; }
        public static ToggleSetting ReadRoles { get; private set; }
        public static NamedDropdown InSongSpeech { get; private set; }
        // Speech: the menus, and in songs for each profile (SAPI through Prism, see Audio\Sapi.cs). The menu rows are for the whole machine;
        // the in-game rows are in a preset. Modes are "auto" (the screen reader) or "sapi".
        public static NamedDropdown MenuSpeechMode { get; private set; }
        public static NamedDropdown MenuSapiVoice { get; private set; }
        public static SliderSetting MenuSapiRate { get; private set; }
        public static SliderSetting MenuSapiPitch { get; private set; }
        public static SliderSetting MenuSapiVolume { get; private set; }
        public static NamedDropdown InGameSpeechMode { get; private set; }
        public static ToggleSetting InGameVoiceFollowsMenu { get; private set; }
        public static NamedDropdown SapiVoice { get; private set; }
        public static SliderSetting SapiRate { get; private set; }
        public static SliderSetting SapiPitch { get; private set; }
        public static SliderSetting SapiVolume { get; private set; }
        public static ToggleSetting VisibleCuesSpeech { get; private set; }
        public static ToggleSetting NoteSounds { get; private set; }
        public static NamedDropdown SoundPreview { get; private set; }
        public static NamedDropdown PlayStyle { get; private set; }
        public static MelonPreferences_Entry<string> SongModifiersPref { get; private set; }
        public static NamedDropdown CallLengthSetting { get; private set; }
        public static NamedDropdown CutHolds { get; private set; }
        public static ToggleSetting DuckMusic { get; private set; }
        public static SliderSetting DuckAmount { get; private set; }
        public static NamedDropdown LookAhead { get; private set; }
        public static NamedDropdown DrumLookAhead { get; private set; }
        // How many of the Look-ahead's note value, 1 to 8.
        public static NamedDropdown LargerBars { get; private set; }
        public static NamedDropdown SmartBarMode { get; private set; }
        public static NamedDropdown BarLineSource { get; private set; }
        // Barrier-removing settings for guitar, bass and keys (see BarrierRemoval).
        public static ToggleSetting NoHolds { get; private set; }
        public static NamedDropdown NoSimultaneous { get; private set; }
        public static NamedDropdown ReducedFrequency { get; private set; }
        public static NamedDropdown LookAheadCount { get; private set; }
        public static NamedDropdown DrumLookAheadCount { get; private set; }

        public static bool ListenAndRepeat => PlayStyle != null && PlayStyle.Value == "repeat";
        public static ToggleSetting CueRepeats { get; private set; }
        // Note Sound Key: "fixed" (A minor pentatonic for every song) or "song" (follow the song's key).
        public static NamedDropdown CueKey { get; private set; }
        public static NamedDropdown KeyChangeTiming { get; private set; }
        public static NamedDropdown LongHolds { get; private set; }
        public static NamedDropdown LongHoldAfter { get; private set; }
        public static NamedDropdown LongHoldLevel { get; private set; }
        public static NamedDropdown LongHoldFade { get; private set; }
        // Held Note Sound: "noise" (a hiss, no pitch) or "tone" (the note's pitch held).
        public static NamedDropdown HoldSound { get; private set; }
        public static NamedDropdown LoudnessBalance { get; private set; }
        public static ToggleSetting BeatTicks { get; private set; }
        public static ToggleSetting BeatTickStop { get; private set; }
        public static NamedDropdown TimeSigSource { get; private set; }
        public static NamedDropdown BeatTickSound { get; private set; }
        public static NamedDropdown BeatInterval { get; private set; }
        public static ToggleSetting MonoCues { get; private set; }
        // The hit bar cue: Classic sweep or Lane lead-in (Play What You Hear only; Listen and Repeat keeps the classic sweep).
        public static NamedDropdown HitBarCue { get; private set; }
        // The drum hit bar sound: Off, one Click for every pad, or a sound for each Pad.
        public static NamedDropdown DrumHitBar { get; private set; }
        // The drum hit bar cue: Off, or a lane lead-in into the hit bar sound. Its settings are its own, not the guitar's.
        public static NamedDropdown DrumHitBarCue { get; private set; }
        // What marks the end of a drum roll, tremolo or swell: a rattle ending in a pop, the classic Let go chime, or nothing.
        public static NamedDropdown DrumRollEnd { get; private set; }
        public static NamedDropdown DrumLeadInStart { get; private set; }
        public static NamedDropdown DrumLeadInLength { get; private set; }
        public static NamedDropdown DrumLeadInNoise { get; private set; }
        public static NamedDropdown LeadInStart { get; private set; }
        public static NamedDropdown LeadInLength { get; private set; }
        public static NamedDropdown LeadInNoise { get; private set; }

        // Sound Design: the waveform of the tone sounds, and how long notes ring, glide and tap.
        public static NamedDropdown DefaultWave { get; private set; }
        static readonly Dictionary<string, NamedDropdown> _waves = new Dictionary<string, NamedDropdown>();
        // What "Restore Defaults" on the Sound Design page runs, one entry per setting there, and the rows that do something when chosen.
        static readonly List<Action> _restore = new List<Action>();
        static readonly Dictionary<string, Action> _actions = new Dictionary<string, Action>();
        static bool _restoring;
        static NamedDropdown _noteDecay, _glideDistance, _glideTime, _tapGap, _drumDecay, _shimmer;
        public static ToggleSetting PreemptiveTaps { get; private set; }
        static int IntOf(NamedDropdown d, int fallback) { int n; return d != null && int.TryParse(d.Value, out n) ? n : fallback; }

        public static NamedDropdown LeadInClick { get; private set; }
        public static ToggleSetting TimeSignatureSpeech { get; private set; }
        public static NamedDropdown TimeSigStyle { get; private set; }
        public static ToggleSetting StageEventSpeech { get; private set; }
        public static ToggleSetting PitchGuide { get; private set; }
        public static ToggleSetting PitchFeedback { get; private set; }

        public static SliderSetting CueVolume { get; private set; }



        public static Page GlossaryPage => _glossaryPage;
        public static MelonPreferences_Entry<bool> TutorialsOffered { get; private set; }
        public static MelonPreferences_Entry<string> ListenRepeatBest { get; private set; }

        public static Page PageForRow(string row) => row == null ? null : _pages.Find(p => p.Row == row);
        // The YargAccess tab's rows in order, as keys (SettingsPanel).
        public static IReadOnlyList<string> MainKeys => _order;

        // YARG's own "show advanced settings" flag, which the panel follows: the panel lists the advanced rows only while it
        // is on, and fret 4 (Blue) turns it on or off here as it does in YARG's Settings. Set the way YARG's SettingsMenu
        // sets it (without the change event), then saved the way YARG saves its settings.
        public static bool ShowAdvanced
        {
            get
            {
                try { var s = SettingsManager.Settings?.ShowAdvancedSettings; return s != null && s.Value; }
                catch { return false; }
            }
            set
            {
                try
                {
                    var s = SettingsManager.Settings?.ShowAdvancedSettings;
                    if (s == null) return;
                    s.SetValueWithoutNotify(value);
                    SettingsManager.SaveSettings();
                }
                catch (Exception ex) { ModLog.Warn("ModSettings.ShowAdvanced", ex); }
            }
        }
        public static bool IsAdvanced(string key) { return _advanced.Contains(key); }

        // A row for YARG's Settings, where an advanced one shows only while "show advanced settings" is on.
        internal static FieldMetadata Row(string key)
        {
            if (!_advanced.Contains(key)) return new FieldMetadata(key);
            return new FieldMetadata(key, visibleWhen: () => ShowAdvanced);
        }
        // Every row id registered so far, with the "YargAccess" prefix (for SettingsRegistry.Validate).
        internal static IEnumerable<string> RegisteredKeys() { return _options.Keys; }

        // A row's description and setting, for SettingsPanel.
        public static bool TryGetRow(string key, out string description, out ISettingType setting)
        {
            description = null; setting = null;
            Option o;
            if (key == null || !_options.TryGetValue(key, out o)) return false;
            // The setting of the preset the editor is on, when it is not Global (PresetView).
            description = o.Description; setting = PresetView.Shown(key, o.Setting);
            return true;
        }

        // A row's live setting, the one the game reads, whatever preset the editor is on.
        internal static bool TryGetLive(string key, out ISettingType setting)
        {
            setting = null;
            Option o;
            if (key == null || !_options.TryGetValue(key, out o)) return false;
            setting = o.Setting;
            return true;
        }
        public static int RowIndex(string row) => _order.IndexOf(row);
        public static bool IsGlossaryDropdown(string name) => name != null && _glossary.ContainsKey(name);

        public class NamedDropdown : DropdownSetting<string>
        {
            readonly Dictionary<string, string> _names = new Dictionary<string, string>();
            readonly Dictionary<string, Func<string>> _live = new Dictionary<string, Func<string>>();
            public NamedDropdown(string value, Action<string> onChange) : base(value, onChange, localizable: false) { }

            // A dropdown whose choices are files on disk: a value that names a file that is not there is still a value, and shows as
            // not found, so a preset made on another computer keeps its choice.
            public bool Open;
            public void Ensure(string id)
            {
                if (Open && !string.IsNullOrEmpty(id) && !_possibleValues.Contains(id)) Add(id, Loc.F("{0} (not found)", id));
            }
            public void Add(string id, string name) { _names[id] = name; Add(id); }
            public void Add(string id, Func<string> name) { _live[id] = name; Add(id); }

            // Another dropdown with the same choices and names, set to a value, with its own change handler.
            public NamedDropdown CloneWith(string value, Action<string> onChange)
            {
                var c = new NamedDropdown(value, onChange);
                c.Open = Open;
                foreach (var v in _possibleValues)
                {
                    string n; Func<string> f;
                    if (_live.TryGetValue(v, out f)) c.Add(v, f);
                    else if (_names.TryGetValue(v, out n)) c.Add(v, n);
                    else c.Add(v);
                }
                c.Ensure(value);
                return c;
            }

            // Replaces the choices (an id and its name each) and sets the value, without calling the change handler.
            public void ReplaceOptions(List<KeyValuePair<string, string>> items, string value)
            {
                _possibleValues.Clear(); _names.Clear(); _live.Clear();
                foreach (var kv in items) Add(kv.Key, kv.Value);
                Ensure(value);
                SetValueWithoutNotify(value);
            }
            public override string ValueToString(string value)
            {
                string n;
                Func<string> f;
                if (value != null && _live.TryGetValue(value, out f)) return f();
                return value != null && _names.TryGetValue(value, out n) ? n : value;
            }
        }

        // Brings the Beat Tick Sound choices up to date with the files on disk.
        public static void RefreshBeatTickSounds()
        {
            if (BeatTickSound == null) return;
            try { BeatTickSound.ReplaceOptions(Audio.MetronomeStore.Options(), BeatTickSound.Value); }
            catch (Exception ex) { ModLog.Warn("ModSettings.RefreshBeatTickSounds", ex); }
        }

        public static void Init()
        {
            if (_category != null) return;
            _category = MelonPreferences.CreateCategory("YargAccess", "YargAccess");

            TutorialsOffered = _category.CreateEntry("TutorialsOffered", false);
            ListenRepeatBest = _category.CreateEntry("ListenRepeatBest", "");
            SongModifiersPref = _category.CreateEntry("SongModifiers", "");
            ReadDescriptions = new ToggleSetting(true, v => { });
            ReadPosition = Toggle("ReadPosition", true);
            ReadRoles = Toggle("ReadRoles", true);
            AnnounceMusic = Toggle("AnnounceMusic", true);
            AnnounceSections = Toggle("AnnounceSections", true);
            BumpersSwitchTabs = Toggle("BumpersSwitchTabs", true);

            var notes = _category.CreateEntry("NoteSounds", true, "Note Sounds",
                "Play the highway as sound during a song.");
            notes.Value = true;
            NoteSounds = new ToggleSetting(true, v => { notes.Value = v; Save(); });

            // Play What You Hear is the default (user, 2026-12-12). A saved choice is kept.
            var playStyle = _category.CreateEntry("PlayMode", "hear");
            if (playStyle.Value != "repeat" && playStyle.Value != "hear" && playStyle.Value != "visible") playStyle.Value = "hear";
            PlayStyle = new NamedDropdown(playStyle.Value, v => { playStyle.Value = v; Save(); });
            PlayStyle.Add("repeat", Loc.T("Listen and Repeat"));
            PlayStyle.Add("hear", Loc.T("Play What You Hear"));
            PlayStyle.Add("visible", Loc.T("Visible Cues"));
            Register("PlayStyle", Loc.T("Play Style"),
                Loc.T("Listen and Repeat: a few bars play, then you play them back in the same rhythm. The notes in the bars where a pattern plays are taken out, so you play about half of a chart: "
                + "your score is lower than a full play and can't be compared with one, its best scores are kept apart, and there are no full combos. "
                + "Play What You Hear: every note of the chart plays its sound a Look-ahead before you hit it; harder, the song as charted, and full combos count. Starts with the next song.")
                + " " + Loc.T("Visible Cues is for playing by sight: no note sounds, hit bar, lead-ins, beat ticks, pitch guide or speech during the song. The chart is played as charted, except for the chart changes such as Reduced Note Frequency and No Holds.")
                + " " + Loc.T("With other players, only player one's part is cut; the others play the whole chart."), PlayStyle);

            var callLength = _category.CreateEntry("CallLength", "2");
            // The value is 1, 2 or 4 bars. A value saved when the length counted notes is reset once to
            // the default, 2 bars.
            var inBars = _category.CreateEntry("CallLengthBars", false);
            if (!inBars.Value) { callLength.Value = "2"; inBars.Value = true; }
            if (callLength.Value != "1" && callLength.Value != "2" && callLength.Value != "4") callLength.Value = "2";
            CallLengthSetting = new NamedDropdown(callLength.Value, v => { callLength.Value = v; Save(); });
            CallLengthSetting.Add("1", Loc.T("1 bar"));
            CallLengthSetting.Add("2", Loc.T("2 bars, recommended"));
            CallLengthSetting.Add("4", Loc.T("4 bars"));
            Register("CallLength", Loc.T("Call Length"),
                Loc.T("Listen and Repeat: how many bars each pattern lasts. A pattern starts on a bar line, and your turn is the same number of bars right after it."), CallLengthSetting);

            var cutHolds = _category.CreateEntry("CutHolds", "off");
            if (cutHolds.Value != "off" && cutHolds.Value != "smart" && cutHolds.Value != "always") cutHolds.Value = "off";
            CutHolds = new NamedDropdown(cutHolds.Value, v => { cutHolds.Value = v; Save(); });
            CutHolds.Add("off", Loc.T("Off"));
            CutHolds.Add("smart", Loc.T("When Something Is Cued"));
            CutHolds.Add("always", Loc.T("Always"));
            Register("CutHolds", Loc.T("Cut Holds at the End of the Answer"),
                Loc.T("Listen and Repeat: a held note, drum roll, swell or glissando that runs past the end of your turn is made to end there, so its cue and its hold match and the next pattern starts on time. Off: it keeps its whole length, and the next pattern starts after it. When Something Is Cued: only when the next pattern would start while it is still held; a long hold with nothing after it is left alone. Always: every one."), CutHolds);

            var duck = _category.CreateEntry("DuckMusic", false);
            DuckMusic = new ToggleSetting(duck.Value, v => { duck.Value = v; Save(); });
            Register("DuckMusic", Loc.T("Duck Music During Listen"),
                Loc.T("Listen and Repeat: the song plays quieter while a pattern plays, so its notes are easier to hear, and comes back up for your turn."), DuckMusic);

            var duckAmount = _category.CreateEntry("DuckAmount", 50f);
            DuckAmount = new SliderSetting(Clamp100(duckAmount.Value), 0f, 100f, v => { duckAmount.Value = v; Save(); });
            Register("DuckAmount", Loc.T("Ducking Amount"),
                Loc.T("How much quieter the song gets while a pattern plays, when Duck Music During Listen is on. 100% silences it."), DuckAmount);

            // The Look-ahead is a time in milliseconds (the upstream choice, 300 recommended) or a note value at
            // the song's tempo with a Count; either can be picked.
            LookAhead = LookAheadChoice("LookAheadNote", "300");
            Register("LookAhead", Loc.T("Look-ahead"),
                Loc.T("How long before you must hit a note its sound plays, for guitar, bass and keys. Choose a time in milliseconds, or a note value (a sixteenth, eighth or quarter note) at the song's tempo, which is longer in a slow passage and shorter in a fast one, and set Look-ahead Multiplier for more than one. Play what you hear as soon as you hear it. Raise it if you hit late, lower it if you hit early. 300 milliseconds is recommended: time to hear the note, reach the fret and strum."), LookAhead);

            LookAheadCount = Count("LookAheadCount");
            Register("LookAheadCount", Loc.T("Look-ahead Multiplier"),
                Loc.T("How many times longer the Look-ahead is, from 1 to 8, for guitar, bass and keys. 1 is the Look-ahead as chosen. A larger multiplier gives you more time to hear a note, tell which fret it is and reach it, and lets you hear a stretch of the song as a phrase. For example, 300 milliseconds with a multiplier of 3 puts every sound 900 milliseconds before you hit it, and a quarter note with a multiplier of 2 puts it two quarter notes before. A time in milliseconds stays the same in a slowed song; a note value follows the song's tempo."), LookAheadCount);

            DrumLookAhead = LookAheadChoice("DrumLookAheadNote", "200");
            Register("DrumLookAhead", Loc.T("Drums Look-ahead"),
                Loc.T("How long before you must hit a drum note its sound plays. Choose a time in milliseconds, or a note value at the song's tempo, and set Drums Look-ahead Multiplier for more than one. Hit what you hear as soon as you hear it. 200 milliseconds is recommended: drums have no fret to reach, so the sound can come closer to the hit than on guitar."), DrumLookAhead);

            DrumLookAheadCount = Count("DrumLookAheadCount");
            Register("DrumLookAheadCount", Loc.T("Drums Look-ahead Multiplier"),
                Loc.T("How many times longer the Drums Look-ahead is, from 1 to 8. 1 is the Drums Look-ahead as chosen. A larger multiplier gives you more time to hear a drum note and reach its pad. For example, 200 milliseconds with a multiplier of 2 puts every drum sound 400 milliseconds before you hit it. A time in milliseconds stays the same in a slowed song; a note value follows the song's tempo."), DrumLookAheadCount);
            var largerBars = _category.CreateEntry("LargerBars", "compress");
            if (largerBars.Value != "compress" && largerBars.Value != "clip") largerBars.Value = "compress";
            LargerBars = new NamedDropdown(largerBars.Value, v => { largerBars.Value = v; Save(); });
            LargerBars.Add("compress", Loc.T("Compress"));
            LargerBars.Add("clip", Loc.T("Clip"));
            Register("LargerBars", Loc.T("Larger Bar Handling"),
                Loc.T("What a Bar Look-ahead does when a bar is longer than the bar before it, such as a 4/4 bar after a 7/8 bar. Compress squeezes the sounds a little closer together to fit, and keeps every note. Clip keeps the sounds' spacing and takes out of the chart the notes at the end of the longer bar that do not fit. A song played with notes taken out cannot be a full combo, and its score is lower because there are fewer notes. Take effect from the next song."), LargerBars);
            var smartBars = _category.CreateEntry("SmartBarMode", "broad");
            if (smartBars.Value != "off" && smartBars.Value != "strict" && smartBars.Value != "broad") smartBars.Value = "broad";
            SmartBarMode = new NamedDropdown(smartBars.Value, v => { smartBars.Value = v; Save(); });
            SmartBarMode.Add("off", Loc.T("Off"));
            SmartBarMode.Add("strict", Loc.T("Strict"));
            SmartBarMode.Add("broad", Loc.T("Broad"));
            Register("SmartBarMode", Loc.T("Smart Bar Handling"),
                Loc.T("Off: Larger Bar Handling decides every bar. Strict: a single odd bar between bars of the same length, such as one bar of 3/4 or 5/4 in a song in 4/4, is not squeezed or clipped: the sounds in it and just after it play one main bar ahead, so every note keeps its sound, in order. It applies only when the odd bar has the same denominator as the bars around it. Broad: also when the odd bar's time signature can be written with that denominator without a fraction, so 6/8 in 4/4 counts as 3/4, but 7/8 and 15/16 do not. Both apply only to a single bar: a stretch of two bars or more in the new time signature is handled by Larger Bar Handling. Takes effect from the next song."), SmartBarMode);

            var barSource = _category.CreateEntry("BarLineSource", "auto");
            if (barSource.Value != "auto" && barSource.Value != "lines" && barSource.Value != "signature") barSource.Value = "auto";
            BarLineSource = new NamedDropdown(barSource.Value, v => { barSource.Value = v; Save(); });
            BarLineSource.Add("auto", Loc.T("Automatic"));
            BarLineSource.Add("lines", Loc.T("Chart's bar lines"));
            BarLineSource.Add("signature", Loc.T("Time signatures"));
            Register("BarLineSource", Loc.T("Look-ahead Bar Source (advanced)"),
                Loc.T("Where a Bar Look-ahead takes its bars from. Chart's bar lines uses the bar lines the chart draws, as the highway shows them, and works out bars from the time signatures only for a song with no bar lines. Time signatures works the bars out from the chart's time signatures, and uses the bar lines only for a song that has no time signatures. Automatic uses the bar lines, unless more than three in ten of them fall away from the starts of the time signatures' bars, as in The Spirit of Radio (Live), and then the time signatures. Bar lines that fall on every second or third bar of the time signatures, a half time feel, are not a disagreement, so those are kept. Takes effect from the next song."), BarLineSource);

            var reduced = _category.CreateEntry("ReducedFrequency", "off");
            if (reduced.Value != "off" && reduced.Value != "light" && reduced.Value != "medium" && reduced.Value != "heavy") reduced.Value = "off";
            ReducedFrequency = new NamedDropdown(reduced.Value, v => { reduced.Value = v; Save(); });
            ReducedFrequency.Add("off", Loc.T("Off"));
            ReducedFrequency.Add("light", Loc.T("Light"));
            ReducedFrequency.Add("medium", Loc.T("Medium"));
            ReducedFrequency.Add("heavy", Loc.T("Heavy"));
            Register("ReducedFrequency", Loc.T("Reduced Note Frequency"),
                Loc.T("For players who can't press notes that quickly, or can't follow them by ear at that pace.") + " " + Loc.T("Takes the busiest runs of notes out of your guitar, bass or keys part so you can play every lane of Hard or Expert at a pace you can manage. A run is three or more notes in a row, each no further from the next than the gap for the level: Light is an eighth of a second (sixteenth notes at 120 BPM), Medium a quarter of a second (eighth notes at 120 BPM), Heavy half a second (quarter notes at 120 BPM). Two notes that close are left alone. In a run the first note stays, and a note too close to the last one kept is taken out, except that a note moving to a different button is kept over a repeat of the same button, so the shape of the line stays. The gap is in time, not in note lengths, so a fast song is thinned as much as a slow one. A part with notes taken out cannot be a full combo, and its score is lower because there are fewer notes. Takes effect from the next song."), ReducedFrequency);

            var noSimul = _category.CreateEntry("NoSimultaneous", "off");
            if (noSimul.Value != "off" && noSimul.Value != "high" && noSimul.Value != "low") noSimul.Value = "off";
            NoSimultaneous = new NamedDropdown(noSimul.Value, v => { noSimul.Value = v; Save(); });
            NoSimultaneous.Add("off", Loc.T("Off"));
            NoSimultaneous.Add("high", Loc.T("Highest priority"));
            NoSimultaneous.Add("low", Loc.T("Lowest priority"));
            Register("NoSimultaneous", Loc.T("No Simultaneous Notes"),
                Loc.T("For players who can't easily press several buttons at once, or have trouble hearing which buttons make up a chord.") + " " + Loc.T("Each chord in your guitar, bass or keys part becomes one button, so you never press two at once. The button that stays still between neighbouring chords is dropped and the one that moves is kept: 5 and 4, then 5 and 3, becomes 4, then 3. Where more than one button moves, or none does, the highest or the lowest of them is kept: Highest priority or Lowest priority. A part with notes taken out cannot be a full combo, and its score is lower. Takes effect from the next song."), NoSimultaneous);

            var noHolds = _category.CreateEntry("NoHolds", false);
            NoHolds = new ToggleSetting(noHolds.Value, v => { noHolds.Value = v; Save(); });
            Register("NoHolds", Loc.T("No Holds"),
                Loc.T("For players who can't hold a button down, or who need the time a hold takes up to move to the next fret position.") + " " + Loc.T("Every held note in your guitar, bass or keys part is as short as a tap: you press it and let go. No notes are taken out, but the sustain points are gone, so the score is lower and the part cannot be a full combo. Takes effect from the next song."), NoHolds);

            // Rows that do nothing with the other settings as they are: they stay in the list, and their
            // name says why they are disabled.
            Func<string> lrOnly = () => ListenAndRepeat ? null : Loc.T("only for Listen and Repeat");
            Func<string> hearOnly = () => ListenAndRepeat ? Loc.T("only for Play What You Hear") : PlayStyle != null && PlayStyle.Value == "visible" ? Loc.T("not used with Visible Cues") : null;
            Disable("CallLength", lrOnly);
            Disable("CutHolds", lrOnly);
            Disable("DuckMusic", lrOnly);
            Disable("DuckAmount", () => lrOnly() ?? (DuckMusic.Value ? null : Loc.T("Duck Music During Listen is off")));
            Disable("LookAhead", hearOnly);
            Disable("DrumLookAhead", hearOnly);
            Disable("LookAheadCount", hearOnly);
            Disable("DrumLookAheadCount", hearOnly);
            Disable("BeatTickInterval", () => BeatTicks.Value ? null : Loc.T("Beat Ticks is off"));
            Disable("BeatTickSound", () => BeatTicks.Value ? null : Loc.T("Beat Ticks is off"));
            Disable("BeatTickStop", () => BeatTicks.Value ? null : Loc.T("Beat Ticks is off"));
            Disable("TimeSigSource", () => BeatTicks.Value ? null : Loc.T("Beat Ticks is off"));
            Disable("LargerBars", () => hearOnly() ?? (CueLead.IsBar(false) || CueLead.IsBar(true) ? null : Loc.T("needs a Bar Look-ahead")));
            Disable("SmartBarMode", () => hearOnly() ?? (CueLead.IsBar(false) || CueLead.IsBar(true) ? null : Loc.T("needs a Bar Look-ahead")));
            Disable("TimeSigStyle", () => TimeSignatureSpeech.Value ? null : Loc.T("Announce Time Signatures is off"));
            Disable("BarLineSource", () => hearOnly() ?? (CueLead.IsBar(false) || CueLead.IsBar(true) ? null : Loc.T("needs a Bar Look-ahead")));
            Disable("HitBarCue", hearOnly);
            Disable("DrumHitBar", hearOnly);
            Disable("DrumHitBarCue", hearOnly);
            Disable("DrumRollEnd", hearOnly);
            Disable("DrumLeadInStart", hearOnly);
            Disable("DrumLeadInLength", hearOnly);
            Disable("DrumLeadInNoise", hearOnly);
            Disable("LeadInStart", hearOnly);
            Disable("LeadInLength", hearOnly);
            Disable("LeadInNoise", hearOnly);
            Disable("LeadInClick", hearOnly);

            var hitCue = _category.CreateEntry("HitBarCue", "lane");
            if (hitCue.Value != "lane" && hitCue.Value != "classic") hitCue.Value = "lane";
            HitBarCue = new NamedDropdown(hitCue.Value, v => { hitCue.Value = v; Save(); });
            HitBarCue.Add("lane", Loc.T("Lane lead-in"));
            HitBarCue.Add("classic", Loc.T("Classic sweep"));
            Register("HitBarCue", Loc.T("Hit Bar Cue"),
                Loc.T("What leads you into the moment to hit a note, for guitar, bass, keys and pro keys, in Play What You Hear. Lane lead-in: the note's hit sound, an octave above the note, fades in from just before the hit, in the note's own lane, and is cut off at the moment to hit by a click in that lane. Hit on the click. Every note gets one, including in fast passages, where it is shortened to fit between notes. Classic sweep: one rising sweep in the centre that ends at the moment to hit, and a click for each note when notes are too close for the sweep. Listen and Repeat always uses the classic sweep."), HitBarCue);

            var leadStart = _category.CreateEntry("LeadInStart", "20");
            int startPct;
            if (!int.TryParse(leadStart.Value, out startPct) || startPct < 0 || startPct > 60 || startPct % 10 != 0) leadStart.Value = "20";
            LeadInStart = new NamedDropdown(leadStart.Value, v => { leadStart.Value = v; Save(); });
            for (int pct = 0; pct <= 60; pct += 10) LeadInStart.Add(pct.ToString(), Loc.F("{0} percent", pct));
            RegisterAdvanced("LeadInStart", Loc.T("Lane Lead-in Start Volume"),
                Loc.T("How loud the lane lead-in is when it starts, as a share of its loudest. It rises from here to the peak at the moment to hit. 0 starts from silence, so the note fades in; higher starts louder, so it is easier to notice early but the rise is less marked. 20 percent is the default. Needs Hit Bar Cue on Lane lead-in."), LeadInStart);

            var leadLen = _category.CreateEntry("LeadInLength", "300");
            int[] leadLengths = { 100, 150, 200, 250, 300, 400, 500, 600, 800, 1000 };
            int lenMs;
            if (!int.TryParse(leadLen.Value, out lenMs) || Array.IndexOf(leadLengths, lenMs) < 0) leadLen.Value = "300";
            LeadInLength = new NamedDropdown(leadLen.Value, v => { leadLen.Value = v; Save(); });
            foreach (int ms in leadLengths)
                LeadInLength.Add(ms.ToString(), ms == 300 ? Loc.F("{0} milliseconds, recommended", ms) : Loc.F("{0} milliseconds", ms));
            RegisterAdvanced("LeadInLength", Loc.T("Lane Lead-in Length"),
                Loc.T("How long the lane lead-in swells before the moment to hit. The peak always lands on the hit, so a longer lead-in starts sooner and a shorter one starts later. It is a fixed length in milliseconds, whatever the tempo, and is shortened to fit when the previous note is closer than this. Needs Hit Bar Cue on Lane lead-in."), LeadInLength);

            var leadNoise = _category.CreateEntry("LeadInNoise", "0");
            int noisePct;
            if (!int.TryParse(leadNoise.Value, out noisePct) || noisePct < 0 || noisePct > 50 || noisePct % 10 != 0) leadNoise.Value = "0";
            LeadInNoise = new NamedDropdown(leadNoise.Value, v => { leadNoise.Value = v; Save(); });
            for (int pct = 0; pct <= 50; pct += 10) LeadInNoise.Add(pct.ToString(), pct == 0 ? Loc.T("Off") : Loc.F("{0} percent", pct));
            RegisterAdvanced("LeadInNoise", Loc.T("Lane Lead-in Noise"),
                Loc.T("Adds a band of high-frequency noise to the lane lead-in, rising and dropping off with it, for players who need more high-frequency energy to hear it. Off is the pure tone. Higher is more noise: it is easier to hear but less musical. Needs Hit Bar Cue on Lane lead-in."), LeadInNoise);

            var leadClick = _category.CreateEntry("LeadInClick", "center");
            if (leadClick.Value != "center" && leadClick.Value != "lane") leadClick.Value = "center";
            LeadInClick = new NamedDropdown(leadClick.Value, v => { leadClick.Value = v; Save(); });
            LeadInClick.Add("center", Loc.T("Centered"));
            LeadInClick.Add("lane", Loc.T("In its lane"));
            RegisterAdvanced("LeadInClick", Loc.T("Lane Lead-in Click Position"),
                Loc.T("Where the click that cuts off each lane lead-in, at the moment to hit, sounds. Centered: always in the centre, the same place every time, so it is an easy fixed marker for when to hit. In its lane: in the note's own lane, so it also tells you which lane. The lead-in itself is always in its lane. Needs Hit Bar Cue on Lane lead-in."), LeadInClick);

            AddSoundDesign();

            var guide = _category.CreateEntry("PitchGuide", true);
            PitchGuide = new ToggleSetting(guide.Value, v => { guide.Value = v; Save(); });
            Register("PitchGuide", Loc.T("Pitch Guide"),
                Loc.T("Vocals: a soft tone just before each new note, at the pitch to sing. Any octave scores, so sing it wherever it suits your voice. Spoken words, which score any pitch, get two soft breaths instead."), PitchGuide);

            var feedback = _category.CreateEntry("PitchFeedback", true);
            PitchFeedback = new ToggleSetting(feedback.Value, v => { feedback.Value = v; Save(); });
            Register("PitchFeedback", Loc.T("Pitch Feedback"),
                Loc.T("Vocals: while you sing a note too far off to score, a rising sweep means sing higher and a falling sweep means sing lower. Silence means you are on pitch. Needs a microphone on your profile."), PitchFeedback);

            var beats = _category.CreateEntry("BeatTicks", true);
            BeatTicks = new ToggleSetting(beats.Value, v => { beats.Value = v; Save(); });
            Register("BeatTicks", Loc.T("Beat Ticks"),
                Loc.T("A woodblock on every beat of the song, higher and louder on the first beat of each bar, like the beat lines on the highway. Play in time with them."), BeatTicks);

            var interval = _category.CreateEntry("BeatTickInterval", "chart");
            BeatInterval = new NamedDropdown(interval.Value, v => { interval.Value = v; Save(); });
            BeatInterval.Add("chart", Loc.T("Chart based"));
            BeatInterval.Add("signature", Loc.T("Time signature based"));
            Register("BeatTickInterval", Loc.T("Beat Tick Interval"),
                Loc.T("Where Beat Ticks fall. Chart based follows the chart's own beat lines, as the highway shows them. Time signature based ticks on every count of the time signature's bottom number, so a bar of 7/8 has seven ticks and a bar of 6/8 has six, which makes an odd-time passage easier to follow. It never ticks slower than a quarter note, so 2/2 still has quarter notes. The first tick of each bar is still the higher one. It follows each time signature as the song changes. Takes effect from the next song."), BeatInterval);

            var tickStop = _category.CreateEntry("BeatTickStop", false);
            BeatTickStop = new ToggleSetting(tickStop.Value, v => { tickStop.Value = v; Save(); });
            Register("BeatTickStop", Loc.T("Beat Ticks Stop After Last Note"),
                Loc.T("On: Beat Ticks stop once the last note of the song has been hit, or released if it is a hold, so they do not carry on through the end of the song. Off: they keep going for as long as the song's beats do. With several players, it is the last note of any of them."), BeatTickStop);

            var sigSource = _category.CreateEntry("TimeSigSource", "midi");
            if (sigSource.Value != "midi" && sigSource.Value != "lines") sigSource.Value = "midi";
            TimeSigSource = new NamedDropdown(sigSource.Value, v => { sigSource.Value = v; Save(); });
            TimeSigSource.Add("midi", Loc.T("Chart's time signatures"));
            TimeSigSource.Add("lines", Loc.T("Counted from the beat lines"));
            Register("TimeSigSource", Loc.T("Time Signature Source (advanced)"),
                Loc.T("Where Beat Ticks take a bar's time signature from, which decides which sound plays on each count. Chart's time signatures uses the ones written in the chart, and counts the beats in the bar only for a song that has none. Counted from the beat lines uses the number of beats between bar lines, and the chart's signature only for a bar with fewer than two beats. Use the second for a chart whose time signatures are wrong. A chart whose beat lines stop before the music carries on at the length of its last bar, unless it has a time signature change after that point, in either case. Takes effect from the next song."), TimeSigSource);

            var tickSound = _category.CreateEntry("BeatTickSound", "woodblock");
            BeatTickSound = new NamedDropdown(tickSound.Value, v => { tickSound.Value = v; Save(); if (!Bulk) CueLayer.One.Bank.PlayTickPreview(v); });
            BeatTickSound.Open = true;
            RefreshBeatTickSounds();
            Register("BeatTickSound", Loc.T("Beat Tick Sound"),
                Loc.T("What Beat Ticks sound like: the stock woodblock, or a metronome made in the launcher's Beat Tick Editor, which has four sounds and says which plays on each count of a bar for each time signature. Choosing one plays its four sounds in turn. A name with no file is the woodblock. Takes effect from the next song."), BeatTickSound);

            var tsig = _category.CreateEntry("TimeSignatureSpeech", true);
            TimeSignatureSpeech = new ToggleSetting(tsig.Value, v => { tsig.Value = v; Save(); });
            Register("TimeSignatureSpeech", Loc.T("Announce Time Signatures"),
                Loc.T("A bar before the song changes time signature, says the new one, for example \"7 4 time next bar\". Not said when Speech During Songs is Off."), TimeSignatureSpeech);

            var tsStyle = _category.CreateEntry("TimeSigStyle", "full");
            if (tsStyle.Value != "full" && tsStyle.Value != "brief") tsStyle.Value = "full";
            TimeSigStyle = new NamedDropdown(tsStyle.Value, v => { tsStyle.Value = v; Save(); });
            TimeSigStyle.Add("full", Loc.T("Full"));
            TimeSigStyle.Add("brief", Loc.T("Brief"));
            Register("TimeSigStyle", Loc.T("Time Signature Announcements"),
                Loc.T("How a change of time signature is said. Full says, for example, \"7 4 time next bar\" or \"7 4 time in 2 bars\". Brief says \"7 4 next\" or \"7 4 in 2\". Needs Announce Time Signatures."), TimeSigStyle);

            // Speak Stage Events (user, 2026-12-15): off by default, it talks over the note sounds.
            var stage = _category.CreateEntry("StageEventSpeech", false);
            StageEventSpeech = new ToggleSetting(stage.Value, v => { stage.Value = v; Save(); });
            Register("StageEventSpeech", Loc.T("Speak Stage Events"),
                Loc.T("During a song, says the stage show when the chart has one: lighting changes, camera shots, screen effects, fog, spotlights, and when each band member rests, plays or takes a solo. Charts without venue data say nothing. Not said when Speech During Songs is Off."), StageEventSpeech);

            var repeats = _category.CreateEntry("CueRepeats", true);
            CueRepeats = new ToggleSetting(repeats.Value, v => { repeats.Value = v; Save(); });
            Register("CueRepeats", Loc.T("Cue Repeated Notes"),
                Loc.T("On: every note plays its sound ahead. Off: a run of the same fret or chord plays only the first one and holds its sound through the run, so busy passages stay readable: keep the fret down and strum on the hit bar sounds. Drums always play every note."), CueRepeats);

            var drumHitBar = _category.CreateEntry("DrumHitBar", "off");
            if (drumHitBar.Value != "off" && drumHitBar.Value != "click" && drumHitBar.Value != "pad") drumHitBar.Value = "off";
            DrumHitBar = new NamedDropdown(drumHitBar.Value, v => { drumHitBar.Value = v; Save(); if (!Bulk) CueLayer.One.Bank.PlayDrumHitBarPreview(v); });
            DrumHitBar.Add("off", Loc.T("Off"));
            DrumHitBar.Add("click", Loc.T("Click"));
            DrumHitBar.Add("pad", Loc.T("Per pad"));
            Register("DrumHitBar", Loc.T("Drum Hit Bar Sounds"),
                Loc.T("A short sound at the exact moment each drum note reaches the hit bar, after the note's own sound ahead of it: hit on it. Off: drums have only the sound ahead. Click: the same short click for every pad, in the pad's lane. Per pad: each pad has its own short sound in its lane, the cymbals softer, and the kick a low thud. On Expert Plus the kick is split between your feet: the main pedal on the right and the second pedal on the left, swapped if Lefty Flip is on in your profile. Its volume is on the Drum Volumes page. Listen and Repeat does not use it."), DrumHitBar);

            var drumCue = _category.CreateEntry("DrumHitBarCue", "off");
            if (drumCue.Value != "off" && drumCue.Value != "lane") drumCue.Value = "off";
            DrumHitBarCue = new NamedDropdown(drumCue.Value, v => { drumCue.Value = v; Save(); if (v == "lane") PlayPreview("drumleadin"); });
            DrumHitBarCue.Add("off", Loc.T("Off"));
            DrumHitBarCue.Add("lane", Loc.T("Lane lead-in"));
            Register("DrumHitBarCue", Loc.T("Drum Hit Bar Cue"),
                Loc.T("What leads you into the moment to hit a drum note, in Play What You Hear. Lane lead-in: the pad's own sound, an octave above the note, fades in from just before the hit, in the pad's lane, and is cut off at the moment to hit by the drum hit bar sound: hit on it. If Drum Hit Bar Sounds is Off, a click cuts it off. Notes too close together get a shorter lead-in, or none. Its settings are separate from the guitar, bass and keys Hit Bar Cue. Listen and Repeat does not use it."), DrumHitBarCue);

            var rollEnd = _category.CreateEntry("DrumRollEnd", "rattle");
            if (rollEnd.Value != "off" && rollEnd.Value != "rattle" && rollEnd.Value != "chime") rollEnd.Value = "rattle";
            DrumRollEnd = new NamedDropdown(rollEnd.Value, v =>
            {
                rollEnd.Value = v; Save();
                if (Bulk) return;
                if (v == "rattle") CueLayer.One.Bank.PlayRollEnd(0.4, 1f);
                else if (v == "chime") CueLayer.One.Bank.Play("release", 0.5f);
            });
            DrumRollEnd.Add("rattle", Loc.T("Rattle and pop"));
            DrumRollEnd.Add("chime", Loc.T("Let go chime"));
            DrumRollEnd.Add("off", Loc.T("Off"));
            Register("DrumRollEnd", Loc.T("Roll End Sound"),
                Loc.T("What marks the end of a drum roll, tremolo or swell, in Play What You Hear. Rattle and pop: a rattle that gets faster and louder and ends in a pop at the moment the roll ends, in the centre. Let go chime: the same chime that ends a held note on guitar, bass and keys. Off: nothing. Either way the roll's own sound stops one look-ahead before its end, as a hold's tone does, so it is cued as far ahead as the notes are. Its volume is on the Drum Volumes page. Listen and Repeat does not use it."), DrumRollEnd);

            var dStart = _category.CreateEntry("DrumLeadInStart", "20");
            int dStartPct;
            if (!int.TryParse(dStart.Value, out dStartPct) || dStartPct < 0 || dStartPct > 60 || dStartPct % 10 != 0) dStart.Value = "20";
            DrumLeadInStart = new NamedDropdown(dStart.Value, v => { dStart.Value = v; Save(); CueLayer.One.Bank.FreeLeadIns(); PlayPreview("drumleadin"); });
            for (int pct = 0; pct <= 60; pct += 10) DrumLeadInStart.Add(pct.ToString(), Loc.F("{0} percent", pct));
            RegisterAdvanced("DrumLeadInStart", Loc.T("Drum Lane Lead-in Start Volume"),
                Loc.T("How loud the drum lane lead-in is when it starts, as a share of its loudest. It rises from here to the peak at the moment to hit. 0 starts from silence; higher starts louder, so it is easier to notice early but the rise is less marked. 20 percent is the default. Needs Drum Hit Bar Cue on Lane lead-in."), DrumLeadInStart);

            var dLen = _category.CreateEntry("DrumLeadInLength", "300");
            int[] dLengths = { 100, 150, 200, 250, 300, 400, 500, 600, 800, 1000 };
            int dLenMs;
            if (!int.TryParse(dLen.Value, out dLenMs) || Array.IndexOf(dLengths, dLenMs) < 0) dLen.Value = "300";
            DrumLeadInLength = new NamedDropdown(dLen.Value, v => { dLen.Value = v; Save(); });
            foreach (int ms in dLengths)
                DrumLeadInLength.Add(ms.ToString(), ms == 300 ? Loc.F("{0} milliseconds, recommended", ms) : Loc.F("{0} milliseconds", ms));
            RegisterAdvanced("DrumLeadInLength", Loc.T("Drum Lane Lead-in Length"),
                Loc.T("How long the drum lane lead-in swells before the moment to hit. The peak always lands on the hit, so a longer lead-in starts sooner and a shorter one starts later. It is a fixed length in milliseconds, whatever the tempo, and is shortened to fit when the previous note is closer than this. Needs Drum Hit Bar Cue on Lane lead-in."), DrumLeadInLength);

            var dNoise = _category.CreateEntry("DrumLeadInNoise", "0");
            int dNoisePct;
            if (!int.TryParse(dNoise.Value, out dNoisePct) || dNoisePct < 0 || dNoisePct > 50 || dNoisePct % 10 != 0) dNoise.Value = "0";
            DrumLeadInNoise = new NamedDropdown(dNoise.Value, v => { dNoise.Value = v; Save(); CueLayer.One.Bank.FreeLeadIns(); PlayPreview("drumleadin"); });
            for (int pct = 0; pct <= 50; pct += 10) DrumLeadInNoise.Add(pct.ToString(), pct == 0 ? Loc.T("Off") : Loc.F("{0} percent", pct));
            RegisterAdvanced("DrumLeadInNoise", Loc.T("Drum Lane Lead-in Noise"),
                Loc.T("Adds a band of high-frequency noise to the drum lane lead-in, rising and dropping off with it, for players who need more high-frequency energy to hear it. Off is the pure tone. Higher is more noise: it is easier to hear but less musical. Needs Drum Hit Bar Cue on Lane lead-in."), DrumLeadInNoise);

            // Which key the note sounds play in. Same key for every song is the upstream default (A minor
            // pentatonic); Follow the song's key works the key out from the chart and follows its key changes.
            var cueKey = _category.CreateEntry("CueKey", "fixed");
            if (cueKey.Value != "fixed" && cueKey.Value != "song") cueKey.Value = "fixed";
            CueKey = new NamedDropdown(cueKey.Value, v => { cueKey.Value = v; Save(); ApplyKeyMode(); });
            CueKey.Add("fixed", Loc.T("Same key for every song, recommended for consistency"));
            CueKey.Add("song", Loc.T("Follow the song's key, recommended for musicians"));
            Register("CueKey", Loc.T("Note Sound Key"),
                Loc.T("The key the note sounds play in. Same key for every song: always A minor pentatonic, a neutral key that is easy to follow from song to song. Recommended for consistency. Follow the song's key: the mod works out each song's key from its chart and plays the note sounds in it, and changes key where the song does, so they blend with the music. Recommended for musicians. Starts with the next song."), CueKey);

            // Long Holds: a long held tone fades to a lower level.
            var longHolds = _category.CreateEntry("LongHolds", "off");
            LongHolds = new NamedDropdown(longHolds.Value, v => { longHolds.Value = v; Save(); });
            LongHolds.Add("off", Loc.T("Off"));
            LongHolds.Add("start", Loc.T("Start only"));
            LongHolds.Add("bookend", Loc.T("Bookend"));
            Register("LongHolds", Loc.T("Long Holds"),
                Loc.T("Quietens the tone of a long held note on guitar, bass, keys and pro keys, so it is less tiring to hear. Off: the tone stays at one level. Start only: after the time set in Long Hold Fades After, it fades down and stays down. Bookend: it fades down the same way, then fades back up to full as the hold's tone ends, so you can tell the end is coming. Drum rolls are not changed."), LongHolds);

            var longHoldAfter = _category.CreateEntry("LongHoldAfter", "3000");
            LongHoldAfter = new NamedDropdown(longHoldAfter.Value, v => { longHoldAfter.Value = v; Save(); });
            foreach (int ms in new[] { 1000, 2000, 3000, 4000, 5000, 6000, 8000, 10000 }) LongHoldAfter.Add(ms.ToString(), ms == 1000 ? Loc.F("{0} second", 1) : Loc.F("{0} seconds", ms / 1000));
            Register("LongHoldAfter", Loc.T("Long Hold Fades After"),
                Loc.T("How long a held tone plays at full level before Long Holds fades it down, in real time whatever the tempo."), LongHoldAfter);

            var longHoldLevel = _category.CreateEntry("LongHoldLevel", "35");
            LongHoldLevel = new NamedDropdown(longHoldLevel.Value, v => { longHoldLevel.Value = v; Save(); });
            foreach (int pct in new[] { 10, 20, 25, 35, 50, 70 }) LongHoldLevel.Add(pct.ToString(), Loc.F("{0} percent", pct));
            Register("LongHoldLevel", Loc.T("Long Hold Level"),
                Loc.T("How loud the held tone is once Long Holds has faded it down, as a share of its full level."), LongHoldLevel);

            var longHoldFade = _category.CreateEntry("LongHoldFade", "2000");
            LongHoldFade = new NamedDropdown(longHoldFade.Value, v => { longHoldFade.Value = v; Save(); });
            foreach (int ms in new[] { 500, 1000, 2000, 3000, 4000 }) LongHoldFade.Add(ms.ToString(), ms == 1000 ? Loc.F("{0} second", 1) : ms < 1000 ? Loc.F("{0} milliseconds", ms) : Loc.F("{0} seconds", ms / 1000));
            Register("LongHoldFade", Loc.T("Long Hold Fade Time"),
                Loc.T("How long Long Holds takes to fade the tone down, and with Bookend to fade it back up before it ends."), LongHoldFade);

            // Whether a sound ahead of a key change takes its note's key or the song's key at that moment.
            var keyTiming = _category.CreateEntry("KeyChangeTiming", "note");
            if (keyTiming.Value != "note" && keyTiming.Value != "hit") keyTiming.Value = "note";
            KeyChangeTiming = new NamedDropdown(keyTiming.Value, v => { keyTiming.Value = v; Save(); });
            KeyChangeTiming.Add("note", Loc.T("With the note"));
            KeyChangeTiming.Add("hit", Loc.T("At the hit bar"));
            Register("KeyChangeTiming", Loc.T("Key Change Timing"),
                Loc.T("When the note sounds change key in Play What You Hear, in a song with key changes. With the note: each note's sound ahead is in the key of that note, so you hear a new key a Look-ahead before the song gets there. At the hit bar: the sounds change key when the song does, so a sound ahead of a change is still in the old key. This helps with a long Look-ahead such as a bar. The lane lead-in, the hit bar sound and the sound of a note you hit are always in the note's own key."), KeyChangeTiming);

            // The sound of a held note: the upstream hiss, or the fret's own pitch held.
            var holdSound = _category.CreateEntry("HoldSound", "noise");
            if (holdSound.Value != "noise" && holdSound.Value != "tone") holdSound.Value = "noise";
            HoldSound = new NamedDropdown(holdSound.Value, v => { holdSound.Value = v; Save(); CueLayer.One.Bank.Rebuild(); });
            HoldSound.Add("noise", Loc.T("Noise, recommended for consistency"));
            HoldSound.Add("tone", Loc.T("Tone, recommended for musicians"));
            Register("HoldSound", Loc.T("Held Note Sound"),
                Loc.T("The sound of a held note, for guitar, bass, keys and pro keys. Noise: a soft hiss with no pitch, a little brighter for each fret to the right, so it never clashes with the song. Recommended for consistency. Tone: the note's own pitch, held until the note ends. Recommended for musicians."), HoldSound);

            var balance = _category.CreateEntry("LoudnessBalance", "off");
            if (balance.Value != "off" && balance.Value != "gentle" && balance.Value != "strong") balance.Value = "off";
            LoudnessBalance = new NamedDropdown(balance.Value, v => { balance.Value = v; Save(); CueLayer.One.Bank.Rebuild(); });
            LoudnessBalance.Add("off", Loc.T("Off"));
            LoudnessBalance.Add("gentle", Loc.T("Gentle"));
            LoudnessBalance.Add("strong", Loc.T("Strong"));
            Register("LoudnessBalance", Loc.T("Cue Loudness Balance"),
                Loc.T("Evens out how loud the pitched cues seem across the range. To the ear, low tones are quieter than middle ones at the same level, and very high tones sound sharp and loud, so this raises the lowest cues and softens the highest. Gentle does half as much as Strong. It works from the pitch of each sound: the note sounds, the lane lead-ins, the drum and pro keys sounds and the vocal pitch guide. A low cue can only be raised as far as a sound can go without distorting. Off is how the mod has always sounded."), LoudnessBalance);

            var mono = _category.CreateEntry("MonoCues", false);
            MonoCues = new ToggleSetting(mono.Value, v => { mono.Value = v; Save(); });
            Register("MonoCues", Loc.T("Mono Sound"),
                Loc.T("On: every accessibility cue plays in the centre, the same in both ears, for players who hear with one ear or play on one speaker. Lanes are still told apart by pitch, which rises from left to right. YARG's own sounds and the song are not changed."), MonoCues);

            // Note sounds are in A minor until a song with Note Sound Key on Follow the song's key sets one.
            CueLayer.One.Bank.SetKey(9, true);

            _glossaryPage = new Page { TabName = GlossaryTabName, Title = Loc.T("Sound Glossary") };
            _pages.Add(_glossaryPage);

            SoundPreview = Glossary("FiveFret", Loc.T("Five-Fret"), Loc.T("Guitar, co-op guitar, rhythm, bass and keys."),
                Items(Audio.CueBank.All.FindAll(c => !c.Yarg.HasValue && c.Group == "fivefret")));
            var drums = Items(Audio.CueBank.All.FindAll(c => c.Group == "drums"));
            drums.Add(new KeyValuePair<string, string>("hb:kick", Loc.T("Drum hit bar, kick (Per pad): a short low knock with a sharp click as a kick note reaches the hit bar. On Expert Plus the second pedal plays on the left")));
            drums.Add(new KeyValuePair<string, string>("hb:padred", Loc.T("Drum hit bar, red pad (Per pad): a short crack as a note for the red pad reaches the hit bar")));
            drums.Add(new KeyValuePair<string, string>("hb:padyellow", Loc.T("Drum hit bar, yellow pad (Per pad): a short tap as a note for the yellow pad reaches the hit bar, the reference the others are matched to")));
            drums.Add(new KeyValuePair<string, string>("hb:padblue", Loc.T("Drum hit bar, blue pad (Per pad): a short tap as a note for the blue pad reaches the hit bar, with a little more bright attack than yellow")));
            drums.Add(new KeyValuePair<string, string>("hb:padgreen", Loc.T("Drum hit bar, green pad (Per pad): a short tap as a note for the green pad reaches the hit bar, with the most bright attack of the pads so it is as clear as yellow")));
            drums.Add(new KeyValuePair<string, string>("beat", Loc.T("Beat: a beat of the song, like a beat line crossing the highway")));
            drums.Add(new KeyValuePair<string, string>("measure", Loc.T("Bar: the first beat of a bar")));
            drums.Add(new KeyValuePair<string, string>("spstart", Loc.T("Star power phrase start: the first note of the star power phrase that makes star power ready. Hit every note of it, then the next fill turns star power on")));
            drums.Add(new KeyValuePair<string, string>("spnote", Loc.T("Star power note: a note in a star power phrase")));
            drums.Add(new KeyValuePair<string, string>("spready", Loc.T("Star power ready: a bright sparkle over a shimmer: star power is ready and stays ready until you use it. Hit the last note of the next fill to turn it on")));
            drums.Add(new KeyValuePair<string, string>("hit", Loc.T("Hit: you hit a note; it plays in that pad's place, an octave above the pad's note")));
            drums.Add(new KeyValuePair<string, string>("miss", Loc.T("Miss: you missed a note")));
            drums.Add(new KeyValuePair<string, string>("overstrum", Loc.T("Overhit: you hit a pad with no note to hit. The pad you hit plays quietly after it")));
            AddListenRepeat(drums, Loc.T("Listen: Listen and Repeat, a pattern of pads starts as this ends. Listen, don't play"));
            Glossary("Drums", Loc.T("Drums"), Loc.T("The kick and the pads, for four-lane, pro and five-lane drums. Each sound says which modes use it."), drums);
            var proDrums = Items(Audio.CueBank.All.FindAll(c => c.Group == "prodrums"));
            proDrums.Add(new KeyValuePair<string, string>("hb:cymyellow", Loc.T("Drum hit bar, yellow cymbal (Per pad): like the yellow pad's sound but slightly duller, as a cymbal pad is")));
            proDrums.Add(new KeyValuePair<string, string>("hb:cymblue", Loc.T("Drum hit bar, blue cymbal (Per pad): like the blue pad's sound but slightly duller, as a cymbal pad is")));
            proDrums.Add(new KeyValuePair<string, string>("hb:cymgreen", Loc.T("Drum hit bar, green cymbal (Per pad): like the green pad's sound but slightly duller, as a cymbal pad is")));
            Glossary("ProDrums", Loc.T("Pro Drums"), Loc.T("The cymbals. Pro drums has the same four lanes as plain four-lane drums, but yellow, blue and green can each be a tom or a cymbal; plain four-lane has no cymbals. Five-lane has two cymbal lanes, yellow and orange."), proDrums);
            var vocals = Items(Audio.CueBank.All.FindAll(c => c.Group == "vocals"));
            vocals.Add(new KeyValuePair<string, string>("hit", Loc.T("Hit: at the end of a phrase, you sang enough of it on pitch for it to count, the phrase YARG rates Awesome (lower ratings are silent); also a percussion note you hit")));
            vocals.Add(new KeyValuePair<string, string>("miss", Loc.T("Miss: a percussion note you missed")));
            vocals.Add(new KeyValuePair<string, string>("spready", Loc.T("Star power ready: a bright sparkle over a shimmer: star power is ready and stays ready until you use it. Press your star power button to turn it on")));
            AddListenRepeat(vocals, Loc.T("Listen: Listen and Repeat, a pattern of percussion notes starts as this ends. Listen, don't play"));
            Glossary("Vocals", Loc.T("Vocals"), Loc.T("Vocals and harmonies."), vocals);
            var keys = Items(Audio.CueBank.All.FindAll(c => c.Group == "prokeys"));
            keys.Add(new KeyValuePair<string, string>("sweep", Loc.T("Hit bar: runs from a note's sound to the moment it reaches the hit bar: press the key as this ends")));
            keys.Add(new KeyValuePair<string, string>("leadin", Loc.T("Hit bar, lane lead-in: a note's pitch an octave up, fading in its lane and cut off by a click: hit on the click")));
            keys.Add(new KeyValuePair<string, string>("click", Loc.T("Hit bar, fast passages: marks each moment a note reaches the hit bar")));
            keys.Add(new KeyValuePair<string, string>("release", Loc.T("Let go: the hold is complete, let go of the key now or any time after")));
            keys.Add(new KeyValuePair<string, string>("hit", Loc.T("Hit: you hit a key; it plays in that key's place, an octave above it")));
            keys.Add(new KeyValuePair<string, string>("miss", Loc.T("Miss: you missed a note")));
            keys.Add(new KeyValuePair<string, string>("overstrum", Loc.T("Overhit: you pressed a key with no note for it, which breaks your combo. The key you pressed plays quietly after it")));
            keys.Add(new KeyValuePair<string, string>("spready", Loc.T("Star power ready: a bright sparkle over a shimmer: star power is ready and stays ready until you use it. Press your star power button to turn it on")));
            keys.Add(new KeyValuePair<string, string>("dropped", Loc.T("Hold dropped: you let go of a held key too early")));
            AddListenRepeat(keys, Loc.T("Listen: Listen and Repeat, a pattern of keys starts as this ends. Listen, don't play"));
            Glossary("ProKeys", Loc.T("Pro Keys"), Loc.T("Pro keys: 25 keys, low C to high C."), keys);
            Glossary("Yarg", Loc.T("YARG Sounds"), Loc.T("Star power and miss sounds YARG plays itself, at its sound effect volume."),
                Items(Audio.CueBank.All.FindAll(c => c.Yarg.HasValue)));

            var inSong = _category.CreateEntry("InSongSpeech", "important");
            if (inSong.Value != "all" && inSong.Value != "important" && inSong.Value != "off") inSong.Value = "important";
            InSongSpeech = new NamedDropdown(inSong.Value, v => { inSong.Value = v; Save(); });
            InSongSpeech.Add("all", Loc.T("All"));
            InSongSpeech.Add("important", Loc.T("Important only"));
            InSongSpeech.Add("off", Loc.T("Off"));
            Register("InSongSpeech", Loc.T("Speech During Songs"),
                Loc.T("YARG's pop-ups during a song. All: note streaks, Hot Start and the rest. Important only: Star Power Ready, Full Combo and New High Score, and when star power turns on and runs out; vocals still reads them all, since the phrase ratings are how a singer hears how a phrase went. Off: nothing."), InSongSpeech);
            RegisterSpeech();

            Register("ReadPosition", Loc.T("Read Position In Lists"), Loc.T("Say where you are in a menu or list, such as 3 of 10."), ReadPosition);
            Register("ReadRoles", Loc.T("Read Control Types"), Loc.T("Say what kind of control each item is, such as button, slider, dropdown, checkbox or heading. Values such as checked or 75% are always read."), ReadRoles);
            Register("AnnounceMusic", Loc.T("Announce Menu Music"), Loc.T("Say the name of each song the menu music player starts."), AnnounceMusic);

            var all = _category.CreateEntry("CueVolume", 100f);
            CueVolume = new SliderSetting(Clamp100(all.Value), 0f, 100f, v =>
            {
                all.Value = v;
                // The cue bank follows the settings in effect (a player's preset in a song), not this live setting alone.
                ApplyEffects(new[] { "CueVolume" });
                Save();
                PlayPreview(SoundPreview.Value);
            });
            Audio.CueBank.MasterVolume = CueVolume.Value / 100f;
            Register("CueVolume", Loc.T("Accessibility Cues Master Volume"), Loc.T("Adjusts the volume of all accessibility cues together."), CueVolume);

            var fiveFret = AddPage("FiveFretVolumes", Prefix + "PageFiveFretVolumes", Loc.T("Five-Fret Volumes"), Loc.T("The volume of each guitar, bass, keys and pro keys sound."));
            var drumPage = AddPage("DrumVolumes", Prefix + "PageDrumVolumes", Loc.T("Drum Volumes"), Loc.T("The volume of each drum and cymbal sound."));
            var vocalPage = AddPage("VocalVolumes", Prefix + "PageVocalVolumes", Loc.T("Vocal Volumes"), Loc.T("The volume of the pitch guide, sing higher, sing lower, percussion and spoken words sounds."));
            var shared = AddPage("SharedVolumes", Prefix + "PageSharedVolumes", Loc.T("Shared Volumes"), Loc.T("The volume of the sounds every mode uses: hit bar, beats, star power, hit, miss, overstrum, and Listen and Repeat's listen and your turn."));
            foreach (var c in Audio.CueBank.All)
            {
                if (c.Yarg.HasValue) continue;
                var cue = c;
                var pref = _category.CreateEntry("Volume_" + cue.Id, 100f);
                var slider = new SliderSetting(Clamp100(pref.Value), 0f, 100f, v =>
                {
                    pref.Value = v;
                    ApplyEffects(new[] { "Volume_" + cue.Id });
                    Save();
                    PlayPreview(cue.Id);
                });
                cue.Volume = slider.Value / 100f;
                var page = cue.Group == "vocals" ? vocalPage : cue.Group == "prokeys" ? fiveFret : cue.Group != "fivefret" ? drumPage : (SharedCues.Contains(cue.Id) ? shared : fiveFret);
                RegisterIn(page, "Volume_" + cue.Id, Loc.F("{0} Volume", cue.Name), "", slider);
            }
            // The preset editor: the rows above the Category row, and the Profiles category.
            PresetView.CreateSettings();
            AddTopRow(PresetView.PresetId, Loc.T("Preset"),
                Loc.T("Choose the settings the rows below show and change: Global, a built-in preset, or a preset you made. Global is what every profile plays with unless it is given a preset. Choosing a preset here does not give it to a profile: that is the Accessibility Preset row under Profiles. A built-in preset cannot be changed: copy it, and change the copy."),
                PresetView.PresetSetting);
            AddTopAction(PresetView.CopyId, Loc.T("Copy Preset"),
                Loc.T("Makes a new preset from the one chosen, called Copy of and its name, and chooses it. Global can be copied too: the copy holds your settings as they are now."),
                () => Loc.F("{0} to copy", Keys.Ok), PresetView.Copy);
            AddTopAction(PresetView.RenameId, Loc.T("Rename Preset"),
                Loc.T("Gives the chosen preset a new name, typed on the keyboard: Enter saves and Escape cancels. Profiles that use it keep using it. Global and the built-in presets cannot be renamed."),
                () => Loc.F("{0} to rename", Keys.Ok), PresetView.Rename);
            AddTopAction(PresetView.DeleteId, Loc.T("Delete Preset"),
                Loc.T("Deletes the chosen preset for good: press it twice. Profiles that used it play with Global. Global and the built-in presets cannot be deleted."),
                () => Loc.F("{0} to delete", Keys.Ok), PresetView.Delete);
            AddTopAction(PresetView.UseGlobalId, Loc.T("Use Preset as Global"),
                Loc.T("Makes Global match the chosen preset: every setting Global has takes the preset's value. Global is saved first as a backup, so Restore Global Backup, which appears once there is one, can bring it back. Press it twice."),
                () => Loc.F("{0} to use as Global", Keys.Ok), PresetView.UseAsGlobal);
            AddTopAction(PresetView.RestoreId, Loc.T("Restore Global Backup"),
                Loc.T("Puts back the Global that was saved before a preset was used as Global. It swaps: the Global you have now becomes the backup, so restoring again undoes it. Press it twice."),
                () => Loc.F("{0} to restore", Keys.Ok), PresetView.RestoreBackup);
            Register(PresetView.ProfileChoiceId, Loc.T("Profile"), Loc.T("Which profile the Accessibility Preset row below is for."), PresetView.ProfileSetting);
            Register(PresetView.ProfilePresetId, Loc.T("Accessibility Preset"),
                Loc.T("The preset this profile plays with: Global, a built-in preset or one you made. A profile that is not given one plays with Global. It takes effect from the next song, and for now only player one's preset is used."),
                PresetView.BoundSetting);
            SettingsRegistry.Validate();
            PresetStore.SelfTest();
            PresetDefaults.SelfTest();
        }

        // Makes Global hold the values of a preset: each setting it lists, else its own default. The live settings are set with their
        // change handlers, so the values are saved and the sounds follow, but nothing is played and the preferences are written once.
        // Returns how many settings changed.
        internal static int ApplyPresetToGlobal(AccPreset p)
        {
            var changed = new HashSet<string>(StringComparer.Ordinal);
            Bulk = true;
            try
            {
                foreach (var e in PresetStore.PresetSettings())
                {
                    string want = p.Get(e.Id, null);
                    if (want == null || !PresetValue.Valid(e.Setting, want)) want = PresetDefaults.Of(e.Id);
                    if (want == null || !PresetValue.Valid(e.Setting, want)) continue;
                    if (PresetValue.Current(e.Setting) == want) continue;
                    PresetValue.Apply(e.Setting, want);
                    e.Setting.ForceInvokeCallback();
                    changed.Add(e.Id);
                }
            }
            catch (Exception ex) { ModLog.Warn("ModSettings.ApplyPresetToGlobal", ex); }
            finally { Bulk = false; }
            Save();
            ApplyEffects(changed);
            return changed.Count;
        }

        // A row above the Category row, not one of the category lists (the preset editor's).
        static void AddTopRow(string id, string name, string description, ISettingType setting)
        {
            _options[Prefix + id] = new Option { Name = name, Description = description, Setting = setting };
        }

        // An action row above the Category row: chosen with Ok like the pages' rows.
        static void AddTopAction(string id, string name, string description, Func<string> label, Action run)
        {
            var d = new NamedDropdown("go", v => { });
            d.Add("go", label);
            AddTopRow(id, name, description, d);
            _actions[Prefix + id] = run;
        }

        // The sound rebuilds and caches a changed value needs, for values that change without a change handler running
        // (the settings in effect changing: AccessSettings.Tick). The handlers do the same for a change made by hand.
        static readonly HashSet<string> _rebuildIds = new HashSet<string>
        {
            "HoldSound", "LoudnessBalance", "DefaultWave", "WaveFiveFret", "WaveProKeys", "WaveDrums", "WaveVocals", "WaveHit",
            "NoteDecay", "GlideDistance", "GlideTime", "PreemptiveTaps", "TapGap", "DrumDecay", "CymbalShimmer"
        };

        internal static void ApplyEffects(ICollection<string> changed)
        {
            if (changed == null || changed.Count == 0) return;
            try
            {
                bool rebuild = false, leadIns = false;
                foreach (var id in changed)
                {
                    var now = AccessSettings.Current;
                    if (id == "CueVolume") Audio.CueBank.MasterVolume = now.CueVolume / 100f;
                    else if (id == "CueKey") ApplyKeyMode();
                    else if (id.StartsWith("Volume_", StringComparison.Ordinal))
                    {
                        string cueId = id.Substring("Volume_".Length);
                        foreach (var c in Audio.CueBank.All) if (c.Id == cueId) c.Volume = now.Volume(cueId) / 100f;
                    }
                    else if (_rebuildIds.Contains(id)) rebuild = true;
                    else if (id.StartsWith("LeadIn", StringComparison.Ordinal) || id.StartsWith("DrumLeadIn", StringComparison.Ordinal)) leadIns = true;
                }
                if (rebuild) CueLayer.One.Bank.Rebuild();
                if (leadIns) CueLayer.One.Bank.FreeLeadIns();
            }
            catch (Exception ex) { ModLog.Warn("ModSettings.ApplyEffects", ex); }
        }

        static readonly HashSet<string> SharedCues = new HashSet<string> { "sweep", "leadin", "click", "beat", "measure", "spstart", "spready", "spnote", "splevel", "splost", "hit", "miss", "overstrum", "listen", "yourturn" };

        // The Listen and Repeat start and stop sounds, in every mode's glossary.
        static void AddListenRepeat(List<KeyValuePair<string, string>> items, string listenLine)
        {
            items.Add(new KeyValuePair<string, string>("listen", listenLine));
            items.Add(new KeyValuePair<string, string>("yourturn", Loc.T("Your turn: Listen and Repeat, your turn starts as this ends. Play the pattern back in the same rhythm")));
        }

        static void Redo(string preview)
        {
            if (_restoring || Bulk) return;
            CueLayer.One.Bank.Rebuild();
            PlayPreview(preview);
        }

        static NamedDropdown WaveRow(Page page, string id, string name, string description, bool isDefault, string preview)
        {
            var pref = _category.CreateEntry("Wave_" + id, isDefault ? "regular" : "default");
            string[] ok = { "default", "regular", "sine", "triangle", "square", "saw" };
            if (Array.IndexOf(ok, pref.Value) < 0 || (isDefault && pref.Value == "default")) pref.Value = isDefault ? "regular" : "default";
            var d = new NamedDropdown(pref.Value, v => { pref.Value = v; Save(); Redo(preview); });
            string def = isDefault ? "regular" : "default";
            _restore.Add(() => { pref.Value = def; d.Value = def; });
            if (!isDefault) d.Add("default", Loc.T("Same as Default Waveform"));
            d.Add("regular", Loc.T("Regular"));
            d.Add("sine", Loc.T("Sine wave"));
            d.Add("triangle", Loc.T("Triangle wave"));
            d.Add("square", Loc.T("Square wave"));
            d.Add("saw", Loc.T("Sawtooth wave"));
            RegisterIn(page, id, name, description, d);
            return d;
        }

        static NamedDropdown ChoiceRow(Page page, string id, string name, string description, int[] values, int fallback, Func<int, string> label, string preview)
        {
            var pref = _category.CreateEntry(id, fallback.ToString());
            int now;
            if (!int.TryParse(pref.Value, out now) || Array.IndexOf(values, now) < 0) pref.Value = fallback.ToString();
            var d = new NamedDropdown(pref.Value, v => { pref.Value = v; Save(); Redo(preview); });
            foreach (int n in values) { int k = n; d.Add(k.ToString(), () => label(k)); }
            _restore.Add(() => { pref.Value = fallback.ToString(); d.Value = fallback.ToString(); });
            RegisterIn(page, id, name, description, d);
            return d;
        }

        static string Ms(int n) { return Loc.F("{0} milliseconds", n); }
        static string Percent(int n) { return Loc.F("{0} percent", n); }
        static string Semitones(int n) { return n == 1 ? Loc.F("{0} semitone", n) : Loc.F("{0} semitones", n); }

        // The Sound Design page, behind one advanced row so the main list is not crowded.
        static void AddSoundDesign()
        {
            var page = AddPage("SoundDesign", Prefix + "PageSoundDesign", Loc.T("Sound Design"),
                Loc.T("The waveform of the tone sounds, how long notes ring, how hammer-ons and pull-offs glide, how taps knock, and the cymbal shimmer."));
            _advanced.Add(Prefix + "SoundDesign");
            string wavesLine = " " + Loc.T("Regular is the mod's original sound. Sine is the purest and softest, triangle is a little brighter, square is hollow and buzzy, and sawtooth is bright and sharp.");
            DefaultWave = WaveRow(page, "DefaultWave", Loc.T("Default Waveform"),
                Loc.T("The waveform of every tone sound whose own waveform is left on Same as Default Waveform, so one change here moves all of them at once. Clicks, knocks and the cymbal shimmer are noise, not tones, and are not changed.") + wavesLine, true, "green");
            _waves["fivefret"] = WaveRow(page, "WaveFiveFret", Loc.T("Five-Fret Waveform"),
                Loc.T("The waveform of guitar, bass and keys notes, held tones, hammer-ons, pull-offs and taps."), false, "green");
            _waves["prokeys"] = WaveRow(page, "WaveProKeys", Loc.T("Pro Keys Waveform"),
                Loc.T("The waveform of pro keys' key tones and held tones."), false, "keynote");
            _waves["drums"] = WaveRow(page, "WaveDrums", Loc.T("Drum Pad Waveform"),
                Loc.T("The waveform of the drum pad and kick tones, the cymbal bodies and the rolls. Noise, such as the cymbal shimmer, is not changed."), false, "padred");
            _waves["vocals"] = WaveRow(page, "WaveVocals", Loc.T("Pitch Guide Waveform"),
                Loc.T("The waveform of the vocals pitch guide tone."), false, "vocalguide");
            _waves["hit"] = WaveRow(page, "WaveHit", Loc.T("Hit and Lead-in Waveform"),
                Loc.T("The waveform of the sound you make when you hit a note, and of the lane lead-in."), false, "hit");

            _noteDecay = ChoiceRow(page, "NoteDecay", Loc.T("Note Decay"),
                Loc.T("How long a guitar, bass, keys or pro keys note rings before it fades. Shorter is more percussive and clearer in fast passages; longer is smoother. Hammer-ons, pull-offs and taps follow it. 100 milliseconds is the default."),
                new[] { 50, 75, 100, 150, 200, 300 }, 100, Ms, "green");
            _glideDistance = ChoiceRow(page, "GlideDistance", Loc.T("Glide Distance"),
                Loc.T("How far, in semitones, a hammer-on slides up into its note and a pull-off slides down into its note. Smaller is gentler; larger is more obvious. 12, an octave, is the default."),
                new[] { 1, 2, 3, 4, 5, 7, 12, 24 }, 12, Semitones, "hammeron");
            _glideTime = ChoiceRow(page, "GlideTime", Loc.T("Glide Time"),
                Loc.T("How long the hammer-on and pull-off slide takes, ending on the note's pitch. Shorter is snappier; longer is a slower, more obvious slide. 100 milliseconds is the default."),
                new[] { 30, 50, 75, 100, 150, 200, 300 }, 100, Ms, "pulloff");
            var pre = _category.CreateEntry("PreemptiveTaps", true);
            PreemptiveTaps = new ToggleSetting(pre.Value, v => { pre.Value = v; Save(); Redo("tap"); });
            _restore.Add(() => { pre.Value = true; PreemptiveTaps.Value = true; });
            RegisterIn(page, "PreemptiveTaps", Loc.T("Preemptive Taps"),
                Loc.T("A tap is two wooden knocks and the note. On, the default: the first knock comes before the note, so the second knock and the note sound together, and the first knock warns you it is a tap. Off: the first knock and the note sound together, and the second knock comes later, while the note rings. The note itself always sounds at its cue time, a Look-ahead before the hit, and the knock before it starts a little earlier. Hammer-ons and pull-offs are not changed."), PreemptiveTaps);
            _tapGap = ChoiceRow(page, "TapGap", Loc.T("Tap Knock Gap"),
                Loc.T("The time between a tap's two knocks. With Preemptive Taps on, a smaller gap puts the first knock closer to the note, so it comes less far before it. With Preemptive Taps off, a smaller gap brings the second knock sooner after the note. 50 milliseconds is the default."),
                new[] { 20, 30, 40, 50, 60, 80, 100 }, 50, Ms, "tap");
            _drumDecay = ChoiceRow(page, "DrumDecay", Loc.T("Drum Pad Decay"),
                Loc.T("How long a drum pad's tone rings before it fades. Shorter is tighter and clearer in fast passages. 70 milliseconds is the default."),
                new[] { 40, 55, 70, 100, 150, 200 }, 70, Ms, "padred");
            _shimmer = ChoiceRow(page, "CymbalShimmer", Loc.T("Cymbal Shimmer Level"),
                Loc.T("How loud the noise shimmer is on the pro drums cymbal sounds, as a share of the original level. 0 leaves only the tone, for the clearest pitch; higher is brighter and easier to tell from the toms. 100 percent is the default."),
                new[] { 0, 25, 50, 75, 100, 150, 200 }, 100, Percent, "cymyellow");
            ActionRow(page, "SoundDesignRestore", Loc.T("Restore Defaults"),
                Loc.T("Sets every Sound Design setting back to its default: the regular waveform everywhere, and the original decay, glide, tap, drum and shimmer settings. Your other YargAccess settings are not changed."),
                () => Loc.F("{0} to restore defaults", Keys.Ok), () => RestoreSoundDesign(page));
        }

        // A row on a page that does something when chosen, like the pages' "to open" rows.
        static void ActionRow(Page page, string id, string name, string description, Func<string> label, Action run)
        {
            var d = new NamedDropdown("go", v => { });
            d.Add("go", label);
            RegisterIn(page, id, name, description, d);
            _actions[Prefix + id] = run;
        }

        public static bool IsAction(string row) { return row != null && _actions.ContainsKey(row); }

        public static void RunAction(string row)
        {
            Action run;
            if (row != null && _actions.TryGetValue(row, out run)) run();
        }

        // Every Sound Design setting back to its default at once: one rebuild of the sounds, no preview for each.
        static void RestoreSoundDesign(Page page)
        {
            _restoring = true;
            try { foreach (var reset in _restore) reset(); }
            catch (Exception ex) { ModLog.Warn("ModSettings.RestoreSoundDesign", ex); }
            finally { _restoring = false; }
            Save();
            CueLayer.One.Bank.Rebuild();
            SoundGlossaryPage.Refresh(page, page.Keys.Count - 1);
            Speech.Say(Loc.T("Sound Design restored to its defaults."));
        }

        static Page AddPage(string id, string tabName, string title, string description)
        {
            var open = new NamedDropdown("open", v => { });
            open.Add("open", () => Loc.F("{0} to open", Keys.Ok));
            Register(id, title, description, open);
            var page = new Page { Row = Prefix + id, TabName = tabName, Title = title };
            _pages.Add(page);
            return page;
        }

        static void RegisterIn(Page page, string id, string name, string description, ISettingType setting)
        {
            var key = Prefix + id;
            _options[key] = new Option { Name = name, Description = description, Setting = setting };
            page.Keys.Add(key);
        }

        static List<KeyValuePair<string, string>> Items(List<Audio.CueBank.Cue> cues)
        {
            var list = new List<KeyValuePair<string, string>>();
            foreach (var c in cues) list.Add(new KeyValuePair<string, string>(c.Id, Loc.F("{0}: {1}", c.Name, c.Meaning)));
            return list;
        }

        static NamedDropdown Glossary(string id, string name, string description, List<KeyValuePair<string, string>> items)
        {
            NamedDropdown d;
            if (items == null || items.Count == 0)
            {
                d = new NamedDropdown("none", v => { });
                d.Add("none", Loc.F("No sounds yet for {0}", name.ToLowerInvariant()));
            }
            else
            {
                d = new NamedDropdown(items[0].Key, PlayPreview);
                foreach (var it in items) d.Add(it.Key, it.Value);
            }
            var key = Prefix + "Glossary" + id;
            _options[key] = new Option { Name = name, Description = description, Setting = d };
            _glossaryPage.Keys.Add(key);
            _glossary[key] = d;
            return d;
        }

        public static void PlayGlossary(string name)
        {
            NamedDropdown d;
            if (name != null && _glossary.TryGetValue(name, out d) && d.Value != "none") PlayPreview(d.Value);
        }

        // A Look-ahead: a time in milliseconds, up to 300 so a note's sound never runs into the next one,
        // or a note value. A saved value that is neither (or a longer time) is replaced.
        static NamedDropdown LookAheadChoice(string id, string recommended)
        {
            var pref = _category.CreateEntry(id, recommended);
            int saved;
            if (int.TryParse(pref.Value, out saved) && saved > 300) pref.Value = "300";
            if (!CueLead.Valid(pref.Value)) pref.Value = recommended;
            var d = new NamedDropdown(pref.Value, v => { pref.Value = v; Save(); });
            foreach (var t in CueLead.Times) d.Add(t, t == recommended ? Loc.F("{0} milliseconds, recommended", t) : Loc.F("{0} milliseconds", t));
            d.Add("sixteenth", Loc.T("Sixteenth note"));
            d.Add("eighth", Loc.T("Eighth note"));
            d.Add("quarter", Loc.T("Quarter note"));
            d.Add("bar", Loc.T("Bar, follows the time signature"));
            return d;
        }

        // Back to A minor pentatonic when the key is the same for every song.
        static void ApplyKeyMode()
        {
            if (AccessSettings.Current.FollowSongKey) return;
            SongKey.Reset();
            CueLayer.One.Bank.SetKey(9, true);
        }

        // The menu's speech mode ("auto" or "sapi") and voice, for the menus and for every profile that uses the menu settings.
        public static string MenuMode() { return MenuSpeechMode != null ? MenuSpeechMode.Value : "auto"; }

        public static Audio.SapiConfig MenuVoice()
        {
            if (MenuSapiVoice == null) return new Audio.SapiConfig("default", 0.5f, 0.5f, 1f);
            return new Audio.SapiConfig(MenuSapiVoice.Value, MenuSapiRate.Value / 100f, MenuSapiPitch.Value / 100f, MenuSapiVolume.Value / 100f);
        }

        // A voice row: "default" (the system's voice) and every voice Prism finds. A stored name that is not installed here is kept.
        static NamedDropdown VoiceDropdown(string id)
        {
            var pref = _category.CreateEntry(id, "default");
            var d = new NamedDropdown(pref.Value, v => { pref.Value = v; Save(); });
            d.Add("default", Loc.T("Default voice"));
            var seen = new HashSet<string> { "default" };
            foreach (var name in Audio.Sapi.Voices()) if (name.Length > 0 && seen.Add(name)) d.Add(name, name);
            return d;
        }

        static NamedDropdown ModeDropdown(string id)
        {
            var pref = _category.CreateEntry(id, "auto");
            if (pref.Value != "auto" && pref.Value != "sapi") pref.Value = "auto";
            var d = new NamedDropdown(pref.Value, v => { pref.Value = v; Save(); });
            d.Add("auto", Loc.T("Auto"));
            d.Add("sapi", Loc.T("SAPI"));
            return d;
        }

        static SliderSetting PercentSlider(string id, float defaultValue)
        {
            var pref = _category.CreateEntry(id, defaultValue);
            return new SliderSetting(Clamp100(pref.Value), 0f, 100f, v => { pref.Value = v; Save(); });
        }

        // The speech rows. Menu Speech Mode is how the menus are spoken, for the whole machine. A profile's In-game Speech Mode decides
        // how its speech during songs is spoken; "Uses Menu Settings" makes it follow the menu's mode and voice instead.
        static void RegisterSpeech()
        {
            MenuSpeechMode = ModeDropdown("MenuSpeechMode");
            Register("MenuSpeechMode", Loc.T("Menu Speech Mode"),
                Loc.T("How the menus are spoken. Auto: through your screen reader, or the Windows voice when none is running. SAPI: YargAccess speaks with the Menu Voice settings below, on the main output, and does not use the screen reader."), MenuSpeechMode);
            MenuSapiVoice = VoiceDropdown("MenuSapiVoice");
            Register("MenuSapiVoice", Loc.T("Menu Voice"),
                Loc.T("The Windows (SAPI) voice for the menus when Menu Speech Mode is SAPI, and for every profile that uses the menu settings."), MenuSapiVoice);
            MenuSapiRate = PercentSlider("MenuSapiRate", 50f);
            Register("MenuSapiRate", Loc.T("Menu Voice Rate"), Loc.T("How fast the menu voice speaks. 50 is normal."), MenuSapiRate);
            MenuSapiPitch = PercentSlider("MenuSapiPitch", 50f);
            Register("MenuSapiPitch", Loc.T("Menu Voice Pitch"), Loc.T("The pitch of the menu voice. 50 is normal."), MenuSapiPitch);
            MenuSapiVolume = PercentSlider("MenuSapiVolume", 100f);
            Register("MenuSapiVolume", Loc.T("Menu Voice Volume"), Loc.T("How loud the menu voice is."), MenuSapiVolume);
            InGameSpeechMode = ModeDropdown("InGameSpeechMode");
            Register("InGameSpeechMode", Loc.T("In-game Speech Mode"),
                Loc.T("How this profile's speech during songs is spoken. Auto: through the screen reader. SAPI: YargAccess speaks with the voice below, on this player's own cue output."), InGameSpeechMode);
            InGameVoiceFollowsMenu = Toggle("InGameVoiceFollowsMenu", false);
            Register("InGameVoiceFollowsMenu", Loc.T("In-game Voice Uses Menu Settings"),
                Loc.T("On: this profile follows the menu's speech mode and its voice, rate, pitch and volume, and the rows for them below are off. Off: this profile has its own."), InGameVoiceFollowsMenu);
            SapiVoice = VoiceDropdown("SapiVoice");
            Register("SapiVoice", Loc.T("In-game Voice"), Loc.T("The Windows (SAPI) voice for this profile's speech during songs."), SapiVoice);
            SapiRate = PercentSlider("SapiRate", 50f);
            Register("SapiRate", Loc.T("In-game Voice Rate"), Loc.T("How fast this profile's voice speaks. 50 is normal."), SapiRate);
            SapiPitch = PercentSlider("SapiPitch", 50f);
            Register("SapiPitch", Loc.T("In-game Voice Pitch"), Loc.T("The pitch of this profile's voice. 50 is normal."), SapiPitch);
            SapiVolume = PercentSlider("SapiVolume", 100f);
            Register("SapiVolume", Loc.T("In-game Voice Volume"), Loc.T("How loud this profile's voice is."), SapiVolume);
            VisibleCuesSpeech = Toggle("VisibleCuesSpeech", false);
            Register("VisibleCuesSpeech", Loc.T("Speak in Songs with Visible Cues"),
                Loc.T("Visible Cues has no speech during songs. On, with one player only, this profile's speech settings apply in a song even with Visible Cues."), VisibleCuesSpeech);

            Func<string> follows = () => InGameVoiceFollowsMenu.Value ? Loc.T("follows the menu setting") : null;
            Func<string> voiceOff = () => follows() ?? (InGameSpeechMode.Value == "sapi" ? null : Loc.T("In-game Speech Mode is not SAPI"));
            Disable("InGameSpeechMode", follows);
            Disable("SapiVoice", voiceOff);
            Disable("SapiRate", voiceOff);
            Disable("SapiPitch", voiceOff);
            Disable("SapiVolume", voiceOff);
        }

        static NamedDropdown Count(string id)
        {
            var pref = _category.CreateEntry(id, "1");
            int n;
            if (!int.TryParse(pref.Value, out n) || n < 1 || n > 8) pref.Value = "1";
            var d = new NamedDropdown(pref.Value, v => { pref.Value = v; Save(); });
            for (int i = 1; i <= 8; i++) d.Add(i.ToString(), i.ToString());
            return d;
        }

        static readonly Dictionary<string, Func<string>> _disabled = new Dictionary<string, Func<string>>();
        static void Disable(string id, Func<string> why) { _disabled[Prefix + id] = why; }

        // Why a row is disabled, or null when it is not.
        public static string DisabledReason(string key)
        {
            Func<string> f;
            if (key == null || !_disabled.TryGetValue(key, out f)) return null;
            // These reasons look at the live settings (Global): a preset's rows are all open to change.
            if (!PresetView.EditingGlobal) return null;
            try { return f(); } catch { return null; }
        }

        // A row's name as shown and spoken: "Call Length, disabled, only for Listen and Repeat".
        public static bool TryDisplayName(string key, out string name)
        {
            name = null;
            Option o;
            if (key == null || !_options.TryGetValue(key, out o)) return false;
            var why = DisabledReason(key);
            name = why == null ? o.Name : Loc.F("{0}, disabled, {1}", o.Name, why);
            return true;
        }

        static float Clamp100(float v) { return v < 0f ? 0f : (v > 100f ? 100f : v); }

        static ToggleSetting Toggle(string id, bool defaultValue)
        {
            var pref = _category.CreateEntry(id, defaultValue);
            return new ToggleSetting(pref.Value, v =>
            {
                pref.Value = v;
                Save();
            });
        }

        // True while many settings are being set at once (a preset made Global): nothing is saved or played for each one.
        internal static bool Bulk;

        internal static void Save()
        {
            if (Bulk) return;
            try { _category.SaveToFile(false); }
            catch (Exception ex) { ModLog.Warn("ModSettings save", ex); }
            SettingsAccess.RefreshModLabels();
        }

        static int _previewChannel;
        public static void PlayPreview() { PlayPreview(SoundPreview.Value); }
        static void PlayPreview(string id)
        {
            if (Bulk) return;
            Audio.CuePlayer.Stop(_previewChannel);
            // "hb:" is one of the drum hit bar's own sounds (a pad, the kick or a cymbal), heard as Per pad plays it.
            _previewChannel = id != null && id.StartsWith("hb:") ? CueLayer.One.Bank.PlayDrumHitBarSound(id.Substring(3)) : CueLayer.One.Bank.Play(id);
        }

        static void Register(string id, string name, string description, ISettingType setting)
        {
            var key = Prefix + id;
            _options[key] = new Option { Name = name, Description = description, Setting = setting };
            _order.Add(key);
        }

        // Rows YARG shows only when its "show advanced settings" is on, so the main ones are not crowded out.
        static readonly HashSet<string> _advanced = new HashSet<string>();
        static void RegisterAdvanced(string id, string name, string description, ISettingType setting)
        {
            Register(id, name, description, setting);
            _advanced.Add(Prefix + id);
        }

        // The Category dropdown on the YargAccess tab. It is not a row of the list (the panel has its own Category row), only a
        // setting the tab's field resolves by name. Made again each time the tab is built, because the categories listed depend
        // on whether advanced rows are shown.
        public const string CategoryKey = Prefix + "Category";

        internal static void PrepareCategoryDropdown(List<SettingsCategory> cats)
        {
            var d = new NamedDropdown(cats.Count > 0 ? cats[SettingsGroups.IndexOf(cats)].Id : "", v =>
            {
                SettingsGroups.CurrentId = v;
                RebuildTab();   // stays on the Category row, so the next category is one press away
            });
            foreach (var c in cats) d.Add(c.Id, c.Title);
            _options[CategoryKey] = new Option { Name = Loc.T("Category"), Description = Loc.T("Choose which settings are listed below."), Setting = d };
        }

        // Builds the YargAccess tab again when it is on screen (a different category, or a different preset, has other rows). The
        // rebuild selects the first row, which would be read out as well as the new value the caller says: the selection is held
        // back while it rebuilds, so the one thing heard is the new value. With keepPosition, the row that was selected is selected
        // again when it is still listed (a changed preset, or a setting that shows or hides other rows), and the list scrolls to it.
        // A different category keeps the Category row selected.
        public static void RebuildTab(bool keepPosition = true)
        {
            try
            {
                var menu = YARG.Menu.Settings.SettingsMenu.Instance;
                if (menu == null || !menu.gameObject.activeInHierarchy) return;
                string row = keepPosition ? SelectedRowName(menu) : null;
                int was = keepPosition ? SelectedRowIndex(menu) : -1;
                MenuAnnouncer.MuteSelection(3);
                MenuAnnouncer.BeginBatch();
                try
                {
                    // YARG's own redraw that keeps the scroll position and the selected index (its Advanced switch uses it); the
                    // plain Refresh scrolls to the top and selects the first row.
                    if (keepPosition && PatchGuard.Has(typeof(YARG.Menu.Settings.SettingsMenu), "RefreshAndKeepPosition")) menu.RefreshAndKeepPosition();
                    else menu.Refresh();
                }
                catch (Exception ex) { ModLog.Warn("ModSettings.RebuildTab", ex); }
                finally { MenuAnnouncer.DiscardBatch(); MenuAnnouncer.DropSettle(); }
                if (keepPosition) SelectRowAgain(menu, row, was);
            }
            catch (Exception ex) { ModLog.Warn("ModSettings.RebuildTab", ex); }
        }

        static readonly System.Reflection.BindingFlags Inst =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;

        static YARG.Menu.Navigation.NavigationGroup NavGroupOf(YARG.Menu.Settings.SettingsMenu menu)
        {
            var f = typeof(YARG.Menu.Settings.SettingsMenu).GetField("_settingsNavGroup", Inst);
            return f == null ? null : f.GetValue(menu) as YARG.Menu.Navigation.NavigationGroup;
        }

        static List<YARG.Menu.Navigation.NavigatableBehaviour> NavItems(YARG.Menu.Navigation.NavigationGroup group)
        {
            var f = typeof(YARG.Menu.Navigation.NavigationGroup).GetField("_navigatables", Inst);
            return f == null ? null : f.GetValue(group) as List<YARG.Menu.Navigation.NavigatableBehaviour>;
        }

        // The setting name of the selected row ("" when it is not a setting row, such as a button), or null when nothing is selected.
        static string SelectedRowName(YARG.Menu.Settings.SettingsMenu menu)
        {
            try
            {
                var group = NavGroupOf(menu);
                var sel = group == null ? null : group.SelectedBehaviour;
                if (sel == null) return null;
                var vis = sel.GetComponentInChildren<YARG.Menu.Settings.Visuals.BaseSettingVisual>(true);
                return vis == null ? "" : vis.UnlocalizedName;
            }
            catch (Exception ex) { ModLog.Warn("ModSettings.SelectedRowName", ex); return null; }
        }

        static int SelectedRowIndex(YARG.Menu.Settings.SettingsMenu menu)
        {
            try
            {
                var group = NavGroupOf(menu);
                return group == null || group.SelectedIndex == null ? -1 : group.SelectedIndex.Value;
            }
            catch (Exception ex) { ModLog.Warn("ModSettings.SelectedRowIndex", ex); return -1; }
        }

        // After the rebuild: the row with the same setting name, or else the same position counted from the top (a button row, or
        // a row that went away), kept inside the new list. Selected as if navigated to, so the list scrolls to it.
        static void SelectRowAgain(YARG.Menu.Settings.SettingsMenu menu, string row, int was)
        {
            try
            {
                var group = NavGroupOf(menu);
                var items = group == null ? null : NavItems(group);
                if (items == null || items.Count == 0) return;
                int at = -1;
                if (!string.IsNullOrEmpty(row))
                    for (int i = 0; i < items.Count && at < 0; i++)
                    {
                        var vis = items[i] == null ? null : items[i].GetComponentInChildren<YARG.Menu.Settings.Visuals.BaseSettingVisual>(true);
                        if (vis != null && vis.UnlocalizedName == row) at = i;
                    }
                if (at < 0 && was > 0) at = Math.Min(was, items.Count - 1);
                int now = group.SelectedIndex == null ? -1 : group.SelectedIndex.Value;
                MelonLoader.MelonLogger.Msg("Settings redraw: row \"" + row + "\" was " + was + ", found at " + at + ", selected now " + now + ", rows " + items.Count);
                if (at < 0 || at == now) return;
                MenuAnnouncer.MuteSelection(3);
                group.SelectAt(at, YARG.Menu.Navigation.SelectionOrigin.Navigation);
                MenuAnnouncer.DropSettle();
            }
            catch (Exception ex) { ModLog.Warn("ModSettings.SelectRowAgain", ex); }
        }

        public static void InstallTab()
        {
            if (_tabInstalled) return;
            Init();
            try
            {
                var tab = new AccessTab(TabName, "Sound");
                foreach (var key in _order) tab.Add(Row(key));

                var shown = SettingsManager.DisplayedSettingsTabs;
                int at = shown.Count > 0 && shown[shown.Count - 1] is AllSettingsTab ? shown.Count - 1 : shown.Count;
                shown.Insert(at, tab);
                SettingsManager.AllSettingsTabs.Add(tab);

                foreach (var page in _pages)
                {
                    page.Tab = new MetadataTab(page.TabName, "Sound");
                    foreach (var key in page.Keys) page.Tab.Add(new FieldMetadata(key));
                    SettingsManager.AllSettingsTabs.Add(page.Tab);
                }
                _tabInstalled = true;
            }
            catch (Exception ex) { ModLog.Warn("ModSettings.InstallTab", ex); }
        }

        public static bool TryGetSetting(string name, out ISettingType setting)
        {
            setting = null;
            if (name == null || !name.StartsWith(Prefix, StringComparison.Ordinal)) return false;
            Option o;
            if (!_options.TryGetValue(name, out o)) return false;
            setting = PresetView.Shown(name, o.Setting);
            return true;
        }

        public const string TextKey = Prefix + ".Text.";

        public static bool TryLocalize(string key, out string value)
        {
            value = null;
            if (key == null || key.IndexOf(Prefix, StringComparison.Ordinal) < 0) return false;
            // The label after the prefix is the mod's English text (Tutorials.Text, EntryActions.T): translated here.
            if (key.StartsWith(TextKey, StringComparison.Ordinal)) { value = Loc.T(key.Substring(TextKey.Length)); return true; }
            if (key == "Settings.Tab." + TabName) { value = "YargAccess"; return true; }
            foreach (var page in _pages)
                if (key == "Settings.Tab." + page.TabName) { value = page.Title; return true; }
            const string head = "Settings.Setting.";
            if (!key.StartsWith(head, StringComparison.Ordinal)) return false;
            var rest = key.Substring(head.Length);
            int dot = rest.LastIndexOf('.');
            if (dot < 0) return false;
            Option o;
            if (!_options.TryGetValue(rest.Substring(0, dot), out o)) return false;
            var part = rest.Substring(dot + 1);
            if (part == "Name") TryDisplayName(rest.Substring(0, dot), out value);
            else if (part == "Description") value = o.Description;
            return value != null;
        }
    }
}
