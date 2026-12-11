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
        public static ToggleSetting NoteSounds { get; private set; }
        public static NamedDropdown SoundPreview { get; private set; }
        public static NamedDropdown PlayStyle { get; private set; }
        public static NamedDropdown CallLengthSetting { get; private set; }
        public static ToggleSetting DuckMusic { get; private set; }
        public static SliderSetting DuckAmount { get; private set; }
        // Look-ahead is a unit (milliseconds, a note length or beats) and a step from 1 to 8 in it; see CueLead.
        public static NamedDropdown LookAheadUnit { get; private set; }
        public static NamedDropdown LookAhead { get; private set; }
        public static NamedDropdown DrumLookAheadUnit { get; private set; }
        public static NamedDropdown DrumLookAhead { get; private set; }

        public static bool ListenAndRepeat => PlayStyle == null || PlayStyle.Value != "hear";
        public static int CallLength
        {
            get
            {
                int n;
                return CallLengthSetting != null && int.TryParse(CallLengthSetting.Value, out n) && n > 0 ? n : 2;
            }
        }
        public static ToggleSetting CueRepeats { get; private set; }
        public static ToggleSetting MonoCues { get; private set; }
        public static ToggleSetting CuesFollowMusicVolume { get; private set; }
        public static ToggleSetting HoldReleases { get; private set; }
        // Hold Releases Follow Look-ahead applies to Play What You Hear only.
        public static bool HoldReleasesFollowLookAhead => HoldReleases != null && HoldReleases.Value && !ListenAndRepeat;
        // The hit bar cue: Classic sweep or Lane lead-in (Play What You Hear only; Listen and Repeat keeps the classic sweep).
        public static NamedDropdown HitBarCue { get; private set; }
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
        public static ToggleSetting SingleKnockTaps { get; private set; }
        static int IntOf(NamedDropdown d, int fallback) { int n; return d != null && int.TryParse(d.Value, out n) ? n : fallback; }
        public static double NoteDecaySeconds => IntOf(_noteDecay, 100) / 1000.0;
        public static int GlideSemitones => IntOf(_glideDistance, 12);
        public static double GlideSeconds => IntOf(_glideTime, 100) / 1000.0;
        public static double TapGapSeconds => IntOf(_tapGap, 50) / 1000.0;
        public static double DrumDecaySeconds => IntOf(_drumDecay, 70) / 1000.0;
        public static double ShimmerLevel => IntOf(_shimmer, 100) / 100.0;

        // The waveform for a group of sounds: regular, sine, triangle, square or saw. A group left on
        // "default" follows Default Waveform, so one change moves every such group.
        public static string WaveFor(string group)
        {
            NamedDropdown d;
            string v = _waves.TryGetValue(group, out d) ? d.Value : "default";
            if (v == "default") v = DefaultWave != null ? DefaultWave.Value : "regular";
            return v;
        }
        public static NamedDropdown LeadInClick { get; private set; }
        // The click that cuts off a lane lead-in: in the centre, or in the note's lane.
        public static bool LeadInClickInLane => LeadInClick != null && LeadInClick.Value == "lane";
        public static int LeadInNoisePercent
        {
            get { int n; return LeadInNoise != null && int.TryParse(LeadInNoise.Value, out n) ? n : 0; }
        }
        public static bool LaneLeadIn => HitBarCue != null && HitBarCue.Value == "lane" && !ListenAndRepeat;
        public static int LeadInStartPercent
        {
            get { int n; return LeadInStart != null && int.TryParse(LeadInStart.Value, out n) ? n : 20; }
        }
        public static double LeadInSeconds
        {
            get { int n; return (LeadInLength != null && int.TryParse(LeadInLength.Value, out n) ? n : 300) / 1000.0; }
        }
        // Changes when anything the lead-ins are scheduled or made from changes.
        public static string LeadInKey => (LaneLeadIn ? "lane" : "classic") + ":" + LeadInStartPercent + ":" + (int) Math.Round(LeadInSeconds * 1000);
        public static ToggleSetting TimeSignatureSpeech { get; private set; }
        public static ToggleSetting BeatTicks { get; private set; }
        public static ToggleSetting PitchGuide { get; private set; }
        public static ToggleSetting PitchFeedback { get; private set; }

        public static SliderSetting CueVolume { get; private set; }

        // The look-ahead in seconds where there is no chart to count along (see CueLead.NominalSeconds).
        public static double LookAheadSeconds => CueLead.NominalSeconds(false);
        public static double DrumLookAheadSeconds => CueLead.NominalSeconds(true);

        public static Page GlossaryPage => _glossaryPage;
        public static MelonPreferences_Entry<bool> TutorialsOffered { get; private set; }
        public static MelonPreferences_Entry<string> ListenRepeatBest { get; private set; }
        public static MelonPreferences_Entry<string> SongModifiersPref { get; private set; }

        public static Page PageForRow(string row) => row == null ? null : _pages.Find(p => p.Row == row);
        public static int RowIndex(string row) => _order.IndexOf(row);
        public static bool IsGlossaryDropdown(string name) => name != null && _glossary.ContainsKey(name);

        public class NamedDropdown : DropdownSetting<string>
        {
            readonly Dictionary<string, string> _names = new Dictionary<string, string>();
            readonly Dictionary<string, Func<string>> _live = new Dictionary<string, Func<string>>();
            public NamedDropdown(string value, Action<string> onChange) : base(value, onChange, localizable: false) { }
            public void Add(string id, string name) { _names[id] = name; Add(id); }
            public void Add(string id, Func<string> name) { _live[id] = name; Add(id); }
            public override string ValueToString(string value)
            {
                string n;
                Func<string> f;
                if (value != null && _live.TryGetValue(value, out f)) return f();
                return value != null && _names.TryGetValue(value, out n) ? n : value;
            }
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

            var playStyle = _category.CreateEntry("PlayMode", "repeat");
            if (playStyle.Value != "repeat" && playStyle.Value != "hear") playStyle.Value = "repeat";
            PlayStyle = new NamedDropdown(playStyle.Value, v => { playStyle.Value = v; Save(); });
            PlayStyle.Add("repeat", Loc.T("Listen and Repeat"));
            PlayStyle.Add("hear", Loc.T("Play What You Hear"));
            Register("PlayStyle", Loc.T("Play Style"),
                Loc.T("Listen and Repeat: a few bars play, then you play them back in the same rhythm. The notes in the bars where a pattern plays are taken out, so you play about half of a chart: "
                + "your score is lower than a full play and can't be compared with one, its best scores are kept apart, and there are no full combos. "
                + "Play What You Hear: every note of the chart plays its sound a Look-ahead before you hit it; harder, the song as charted, and full combos count. Starts with the next song.")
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

            var duck = _category.CreateEntry("DuckMusic", false);
            DuckMusic = new ToggleSetting(duck.Value, v => { duck.Value = v; Save(); });
            Register("DuckMusic", Loc.T("Duck Music During Listen"),
                Loc.T("Listen and Repeat: the song plays quieter while a pattern plays, so its notes are easier to hear, and comes back up for your turn."), DuckMusic);

            var duckAmount = _category.CreateEntry("DuckAmount", 50f);
            DuckAmount = new SliderSetting(Clamp100(duckAmount.Value), 0f, 100f, v => { duckAmount.Value = v; Save(); });
            Register("DuckAmount", Loc.T("Ducking Amount"),
                Loc.T("How much quieter the song gets while a pattern plays, when Duck Music During Listen is on. 100% silences it."), DuckAmount);

            NamedDropdown ahead, drumAhead;
            LookAheadUnit = AddLookAhead("LookAhead", Loc.T("Look-ahead"), Loc.T("Look-ahead Unit"), "LookAheadMs", 300, out ahead,
                Loc.T("How far ahead of a note its sound plays, for guitar, bass and keys, in the unit set above. In milliseconds this is a fixed offset: play what you hear as soon as you hear it, and raise it if you hit late or lower it if you hit early. 300 is recommended: time to hear the note, reach the fret and strum. In a note length or beats it is a dynamic offset: that many of them ahead, at the song's tempo at that moment."));
            LookAhead = ahead;
            DrumLookAheadUnit = AddLookAhead("DrumLookAhead", Loc.T("Drums Look-ahead"), Loc.T("Drums Look-ahead Unit"), "DrumLookAheadMs", 200, out drumAhead,
                Loc.T("How far ahead of a drum note its sound plays, in the unit set above. In milliseconds this is a fixed offset: hit what you hear as soon as you hear it. 200 is recommended: drums have no fret to reach, so the sound can come closer to the hit than on guitar. In a note length or beats it is a dynamic offset: that many of them ahead, at the song's tempo at that moment."));
            DrumLookAhead = drumAhead;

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

            var tsig = _category.CreateEntry("TimeSignatureSpeech", true);
            TimeSignatureSpeech = new ToggleSetting(tsig.Value, v => { tsig.Value = v; Save(); });
            Register("TimeSignatureSpeech", Loc.T("Announce Time Signatures"),
                Loc.T("A bar before the song changes time signature, says the new one, for example \"7 4 time next bar\". Not said when Speech During Songs is Off."), TimeSignatureSpeech);

            var repeats = _category.CreateEntry("CueRepeats", false);
            CueRepeats = new ToggleSetting(repeats.Value, v => { repeats.Value = v; Save(); });
            Register("CueRepeats", Loc.T("Cue Repeated Notes"),
                Loc.T("On: every note plays its sound ahead. Off: a run of the same fret or chord plays only the first one and holds its tone through the run, so busy passages stay readable: keep the fret down and strum on the hit bar sounds. Drums always play every note."), CueRepeats);

            HoldReleases = Toggle("HoldReleasesFollowLookAhead", true);
            Register("HoldReleasesFollowLookAhead", Loc.T("Hold Releases Follow Look-ahead"),
                Loc.T("Recommended on. On: a held note's tone follows the Look-ahead you set for the mode: it stops one Look-ahead before the end of the hold, just as it started one Look-ahead before the note, so the whole hold is cued ahead of time and holds on one fret don't pile up and blur. Off: the tone doesn't follow the Look-ahead at its end and lasts until the end of the hold. This does not change how long you must hold a note: the Let go chime still plays at the real end of the hold, and you keep holding until you hear it. For guitar, bass, keys and pro keys, in Play What You Hear only. Listen and Repeat is not changed."), HoldReleases);

            var mono = _category.CreateEntry("MonoCues", false);
            MonoCues = new ToggleSetting(mono.Value, v => { mono.Value = v; Save(); });
            Register("MonoCues", Loc.T("Mono Sound"),
                Loc.T("On: every accessibility cue plays in the centre, the same in both ears, for players who hear with one ear or play on one speaker. Lanes are still told apart by pitch, which rises from left to right. YARG's own sounds and the song are not changed."), MonoCues);

            var follow = _category.CreateEntry("CuesFollowMusicVolume", false);
            CuesFollowMusicVolume = new ToggleSetting(follow.Value, v => { follow.Value = v; Save(); });
            Register("CuesFollowMusicVolume", Loc.T("Cues Follow Music Volume"),
                Loc.T("Off, the default: the accessibility cues keep their own level when you lower YARG's master music volume, so you can turn the music down to hear the cues better. Use Accessibility Cues Master Volume to set their level. On: the master music volume scales the cues along with everything else. Off works by raising the cues to cancel the master music volume's scaling, so it has a limit: below about 10 percent the cues start to fall again."), CuesFollowMusicVolume);

            // Note sounds always match the song's key; A minor until a song sets one.
            Audio.CueBank.SetKey(9, true);

            _glossaryPage = new Page { TabName = GlossaryTabName, Title = Loc.T("Sound Glossary") };
            _pages.Add(_glossaryPage);

            SoundPreview = Glossary("FiveFret", Loc.T("Five-Fret"), Loc.T("Guitar, co-op guitar, rhythm, bass and keys."),
                Items(Audio.CueBank.All.FindAll(c => !c.Yarg.HasValue && c.Group == "fivefret")));
            var drums = Items(Audio.CueBank.All.FindAll(c => c.Group == "drums"));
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
            Glossary("ProDrums", Loc.T("Pro Drums"), Loc.T("The cymbals. Pro drums has the same four lanes as plain four-lane drums, but yellow, blue and green can each be a tom or a cymbal; plain four-lane has no cymbals. Five-lane has two cymbal lanes, yellow and orange."),
                Items(Audio.CueBank.All.FindAll(c => c.Group == "prodrums")));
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

            Register("ReadPosition", Loc.T("Read Position In Lists"), Loc.T("Say where you are in a menu or list, such as 3 of 10."), ReadPosition);
            Register("ReadRoles", Loc.T("Read Control Types"), Loc.T("Say what kind of control each item is, such as button, slider, dropdown, checkbox or heading. Values such as checked or 75% are always read."), ReadRoles);
            Register("AnnounceMusic", Loc.T("Announce Menu Music"), Loc.T("Say the name of each song the menu music player starts."), AnnounceMusic);

            var all = _category.CreateEntry("CueVolume", 100f);
            CueVolume = new SliderSetting(Clamp100(all.Value), 0f, 100f, v =>
            {
                all.Value = v;
                Audio.CueBank.MasterVolume = v / 100f;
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
                    cue.Volume = v / 100f;
                    Save();
                    PlayPreview(cue.Id);
                });
                cue.Volume = slider.Value / 100f;
                var page = cue.Group == "vocals" ? vocalPage : cue.Group == "prokeys" ? fiveFret : cue.Group != "fivefret" ? drumPage : (SharedCues.Contains(cue.Id) ? shared : fiveFret);
                RegisterIn(page, "Volume_" + cue.Id, Loc.F("{0} Volume", cue.Name), "", slider);
            }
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
            if (_restoring) return;
            Audio.CueBank.Rebuild();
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
            var single = _category.CreateEntry("SingleKnockTaps", false);
            SingleKnockTaps = new ToggleSetting(single.Value, v => { single.Value = v; Save(); Redo("tap"); });
            _restore.Add(() => { single.Value = false; SingleKnockTaps.Value = false; });
            RegisterIn(page, "SingleKnockTaps", Loc.T("Single Knock Taps"),
                Loc.T("Off, the default: a tap is two wooden knocks and the note. On: a tap is one knock that sounds together with the note, which is simpler to read, since one knock is a strong marker by itself. Preemptive Taps and Tap Knock Gap do not apply to it: a knock before the note could be mistaken for a strum note."), SingleKnockTaps);
            var pre = _category.CreateEntry("PreemptiveTaps", true);
            PreemptiveTaps = new ToggleSetting(pre.Value, v => { pre.Value = v; Save(); Redo("tap"); });
            _restore.Add(() => { pre.Value = true; PreemptiveTaps.Value = true; });
            RegisterIn(page, "PreemptiveTaps", Loc.T("Preemptive Taps"),
                Loc.T("A tap is two wooden knocks and the note. On, the default: the first knock comes before the note, so the second knock and the note sound together, and the first knock warns you it is a tap. Off: the first knock and the note sound together, and the second knock comes later, while the note rings. Not used with Single Knock Taps, whose one knock always sounds with the note. The note itself always sounds at its cue time, a Look-ahead before the hit, and the knock before it starts a little earlier. Hammer-ons and pull-offs are not changed."), PreemptiveTaps);
            _tapGap = ChoiceRow(page, "TapGap", Loc.T("Tap Knock Gap"),
                Loc.T("The time between a tap's two knocks. With Preemptive Taps on, a smaller gap puts the first knock closer to the note, so it comes less far before it. With Preemptive Taps off, a smaller gap brings the second knock sooner after the note. Not used with Single Knock Taps. 50 milliseconds is the default."),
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
            Audio.CueBank.Rebuild();
            SoundGlossaryPage.Refresh(page, page.Keys.Count - 1);
            Speech.Say(Loc.T("Sound Design restored to its defaults."));
        }

        // The unit row and the step row of one look-ahead. The step row always has the steps 1 to 8 and says
        // what each is in the unit chosen, so changing the unit changes what the steps mean and keeps the
        // step. A look-ahead saved in milliseconds before there were units becomes the same step in milliseconds.
        static NamedDropdown AddLookAhead(string id, string name, string unitRowName, string legacyKey, int legacyMs,
            out NamedDropdown steps, string description)
        {
            var unitPref = _category.CreateEntry(id + "Unit", "ms");
            if (!CueLead.IsUnit(unitPref.Value)) unitPref.Value = "ms";
            var unit = new NamedDropdown(unitPref.Value, v => { unitPref.Value = v; Save(); });
            unit.Add("ms", Loc.T("Milliseconds"));
            unit.Add("sixteenth", Loc.T("Sixteenth notes"));
            unit.Add("eighth", Loc.T("Eighth notes"));
            unit.Add("quarter", Loc.T("Quarter notes"));
            unit.Add("half", Loc.T("Half notes"));
            unit.Add("beat", Loc.T("Beats of the time signature"));
            Register(id + "Unit", unitRowName,
                Loc.T("Look-ahead is either a fixed offset or a dynamic one. Milliseconds is fixed: every sound plays the same amount of time before you hit it, whatever the tempo. A note length or beats is dynamic: every sound plays that many note lengths before you hit it, at the tempo the song has at that moment. When the song speeds up the time gets shorter and when it slows down the time gets longer, but the sound always sits the same distance ahead in the music. Beats are those of the time signature, an eighth note in 6 8 time and a quarter note in 4 4, and change where the time signature changes. The next setting sets how many."), unit);

            var legacy = _category.CreateEntry(legacyKey, legacyMs.ToString());
            var stepPref = _category.CreateEntry(id + "Step", "");
            int step;
            if (!int.TryParse(stepPref.Value, out step) || step < 1 || step > CueLead.Steps)
            {
                int ms, at = int.TryParse(legacy.Value, out ms) ? Array.IndexOf(CueLead.MsSteps, ms) : -1;
                step = at >= 0 ? at + 1 : Array.IndexOf(CueLead.MsSteps, legacyMs) + 1;
                stepPref.Value = step.ToString();
            }
            int recommended = Array.IndexOf(CueLead.MsSteps, legacyMs) + 1;
            steps = new NamedDropdown(step.ToString(), v => { stepPref.Value = v; Save(); });
            for (int i = 1; i <= CueLead.Steps; i++)
            {
                int n = i;
                steps.Add(n.ToString(), () => StepName(unit.Value, n, n == recommended));
            }
            Register(id, name, description, steps);
            return unit;
        }

        // The look-ahead as it reads in a sentence, such as "300 milliseconds" or "2 quarter notes".
        public static string LookAheadText(bool drums) { return StepName(CueLead.Unit(drums), CueLead.Step(drums), false); }

        static string StepName(string unit, int n, bool recommended)
        {
            switch (unit)
            {
                case "sixteenth": return n == 1 ? Loc.F("{0} sixteenth note", n) : Loc.F("{0} sixteenth notes", n);
                case "eighth": return n == 1 ? Loc.F("{0} eighth note", n) : Loc.F("{0} eighth notes", n);
                case "quarter": return n == 1 ? Loc.F("{0} quarter note", n) : Loc.F("{0} quarter notes", n);
                case "half": return n == 1 ? Loc.F("{0} half note", n) : Loc.F("{0} half notes", n);
                case "beat": return n == 1 ? Loc.F("{0} beat", n) : Loc.F("{0} beats", n);
            }
            int ms = CueLead.MsSteps[n - 1];
            return recommended ? Loc.F("{0} milliseconds, recommended", ms) : Loc.F("{0} milliseconds", ms);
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

        internal static void Save()
        {
            try { _category.SaveToFile(false); }
            catch (Exception ex) { ModLog.Warn("ModSettings save", ex); }
        }

        static int _previewChannel;
        public static void PlayPreview() { PlayPreview(SoundPreview.Value); }
        static void PlayPreview(string id)
        {
            Audio.CuePlayer.Stop(_previewChannel);
            _previewChannel = Audio.CueBank.Play(id);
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

        public static void InstallTab()
        {
            if (_tabInstalled) return;
            Init();
            try
            {
                var tab = new MetadataTab(TabName, "Sound");
                foreach (var key in _order) tab.Add(new FieldMetadata(key, isAdvanced: _advanced.Contains(key)));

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
            setting = o.Setting;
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
            if (part == "Name") value = o.Name;
            else if (part == "Description") value = o.Description;
            return value != null;
        }
    }
}
