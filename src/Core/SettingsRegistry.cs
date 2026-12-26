using System;
using System.Collections.Generic;

namespace YargAccess
{
    // Where a setting sits in the accessibility settings, and whether a preset holds it. This is the one list the
    // F3 / Start panel and the YargAccess tab in YARG's Settings are both to be generated from, so a new setting is
    // declared once (see ACCESSIBILITY-PRESETS-DESIGN.md). For now it changes no behavior: it is the table, and
    // Validate, which logs a warning for any setting ModSettings registers that the table does not list, and any
    // listed row ModSettings does not register, so the two cannot drift apart unseen.
    public enum SettingGroup
    {
        Playing,
        CueSounds,
        Speech,
        Vocals,
        Output,
        // Which accessibility preset each profile plays with.
        Profiles,
        Help,
        // Not a per player accessibility setting: menu reading and navigation options.
        Machine
    }

    public enum SettingKind { Setting, Page, Action }

    public sealed class SettingDef
    {
        // The id ModSettings registers the row with, without the "YargAccess" prefix.
        public readonly string Id;
        public readonly SettingGroup Group;
        // A preset holds this setting's value (a complete snapshot of every such setting).
        public readonly bool InPreset;
        public readonly SettingKind Kind;
        // False for a setting that is stored but has no row of its own (for example Note Sounds).
        public readonly bool HasRow;

        public SettingDef(string id, SettingGroup group, bool inPreset, SettingKind kind = SettingKind.Setting, bool hasRow = true)
        {
            Id = id; Group = group; InPreset = inPreset; Kind = kind; HasRow = hasRow;
        }
    }

    public static class SettingsRegistry
    {
        const string Prefix = "YargAccess";

        static readonly List<SettingDef> _all = new List<SettingDef>();
        static readonly Dictionary<string, SettingDef> _byId = new Dictionary<string, SettingDef>(StringComparer.Ordinal);

        static void P(SettingGroup g, params string[] ids) { foreach (var id in ids) Add(new SettingDef(id, g, true)); }
        static void M(SettingGroup g, params string[] ids) { foreach (var id in ids) Add(new SettingDef(id, g, false)); }
        static void Add(SettingDef d) { _all.Add(d); _byId[d.Id] = d; }

        static SettingsRegistry()
        {
            // Playing: how the song is played and what the chart is.
            P(SettingGroup.Playing, "PlayStyle", "CallLength", "CutHolds", "DuckMusic", "DuckAmount", "LookAhead", "LookAheadCount",
                "DrumLookAhead", "DrumLookAheadCount", "LargerBars", "SmartBarMode", "BarLineSource", "ReducedFrequency", "NoSimultaneous", "NoHolds");

            // Cue sounds: what the cues are and how they sound.
            P(SettingGroup.CueSounds, "CueKey", "KeyChangeTiming", "HoldSound", "LongHolds", "LongHoldAfter", "LongHoldLevel", "LongHoldFade", "LoudnessBalance", "MonoCues", "CueRepeats", "CueVolume",
                "HitBarCue", "LeadInStart", "LeadInLength", "LeadInNoise", "LeadInClick",
                "DrumHitBar", "DrumHitBarCue", "DrumRollEnd", "DrumLeadInStart", "DrumLeadInLength", "DrumLeadInNoise",
                "BeatTicks", "BeatTickInterval", "BeatTickSound", "BeatTickStop", "TimeSigSource",
                "DefaultWave", "WaveFiveFret", "WaveProKeys", "WaveDrums", "WaveVocals", "WaveHit",
                "NoteDecay", "GlideDistance", "GlideTime", "PreemptiveTaps", "TapGap", "DrumDecay", "CymbalShimmer");
            Add(new SettingDef("NoteSounds", SettingGroup.CueSounds, true, SettingKind.Setting, false));
            // The tab's Category dropdown: a setting the tab resolves by name, not a row of the list.
            Add(new SettingDef("Category", SettingGroup.Machine, false, SettingKind.Setting, false));
            // The preset editor's rows above the Category row (PresetView), and the Profiles category.
            Add(new SettingDef("Preset", SettingGroup.Machine, false, SettingKind.Setting, false));
            Add(new SettingDef("PresetCopy", SettingGroup.Machine, false, SettingKind.Action, false));
            Add(new SettingDef("PresetRename", SettingGroup.Machine, false, SettingKind.Action, false));
            Add(new SettingDef("PresetDelete", SettingGroup.Machine, false, SettingKind.Action, false));
            Add(new SettingDef("PresetUseGlobal", SettingGroup.Machine, false, SettingKind.Action, false));
            Add(new SettingDef("PresetRestore", SettingGroup.Machine, false, SettingKind.Action, false));
            M(SettingGroup.Profiles, "ProfileChoice", "ProfilePreset");
            foreach (var page in new[] { "FiveFretVolumes", "DrumVolumes", "VocalVolumes", "SharedVolumes", "SoundDesign" })
                Add(new SettingDef(page, SettingGroup.CueSounds, false, SettingKind.Page));
            Add(new SettingDef("SoundDesignRestore", SettingGroup.CueSounds, false, SettingKind.Action));

            P(SettingGroup.Vocals, "PitchGuide", "PitchFeedback");

            // Speech: the in-song announcements are in a preset but a player's own values apply only with SAPI
            // multi-out speech; reading and announcing in menus is machine-wide.
            P(SettingGroup.Speech, "InSongSpeech", "TimeSignatureSpeech", "TimeSigStyle", "StageEventSpeech", "InGameSpeechMode", "InGameVoiceFollowsMenu", "SapiVoice", "SapiRate",
                "SapiPitch", "SapiVolume", "VisibleCuesSpeech");
            // How the menus are spoken: for the whole machine, not a preset.
            M(SettingGroup.Speech, "MenuSpeechMode", "MenuSapiVoice", "MenuSapiRate", "MenuSapiPitch", "MenuSapiVolume");
            M(SettingGroup.Machine, "ReadPosition", "ReadRoles", "AnnounceMusic");
            foreach (var id in new[] { "ReadDescriptions", "AnnounceSections", "BumpersSwitchTabs" })
                Add(new SettingDef(id, SettingGroup.Machine, false, SettingKind.Setting, false));
        }

        public static IReadOnlyList<SettingDef> All { get { return _all; } }

        // What a group is called when it is read out. Each is a literal Loc.T so the key lists find it.
        public static string GroupTitle(SettingGroup g)
        {
            switch (g)
            {
                case SettingGroup.Playing: return Loc.T("Gameplay");
                case SettingGroup.CueSounds: return Loc.T("Cue sounds");
                case SettingGroup.Speech: return Loc.T("Speech");
                case SettingGroup.Vocals: return Loc.T("Vocals");
                case SettingGroup.Output: return Loc.T("Output");
                case SettingGroup.Profiles: return Loc.T("Profiles");
                case SettingGroup.Help: return Loc.T("Help");
                default: return Loc.T("Menus and announcements");
            }
        }

        // A group inside a group: a heading that holds some of its rows. null for a row that stays directly in its group.
        public static string SubGroupOf(string id)
        {
            switch (id)
            {
                case "HitBarCue": case "LeadInStart": case "LeadInLength": case "LeadInNoise": case "LeadInClick":
                case "DrumHitBar": case "DrumHitBarCue": case "DrumRollEnd": case "DrumLeadInStart": case "DrumLeadInLength": case "DrumLeadInNoise":
                    return "HitBars";
                case "BeatTicks": case "BeatTickInterval": case "BeatTickSound": case "BeatTickStop": case "TimeSigSource":
                    return "BeatTicks";
                default: return null;
            }
        }

        public static string SubGroupTitle(string sub)
        {
            switch (sub)
            {
                case "HitBars": return Loc.T("Hit bars and lead-ins");
                default: return Loc.T("Beat ticks");
            }
        }

        // The definition for a registered id. A cue's volume row ("Volume_<cue>") is a preset setting under Cue
        // sounds, and a glossary row is Help; both are made one for each cue, so they are matched by their prefix.
        public static SettingDef Find(string id)
        {
            SettingDef d;
            if (_byId.TryGetValue(id, out d)) return d;
            if (id.StartsWith("Volume_", StringComparison.Ordinal)) return new SettingDef(id, SettingGroup.CueSounds, true);
            if (id.StartsWith("Glossary", StringComparison.Ordinal)) return new SettingDef(id, SettingGroup.Help, false);
            return null;
        }

        // Logs a warning for every difference between this table and what ModSettings registered. Safe to call once
        // after all the settings are registered.
        public static void Validate()
        {
            try
            {
                var registered = new HashSet<string>(StringComparer.Ordinal);
                int differences = 0;
                foreach (var key in ModSettings.RegisteredKeys())
                {
                    string id = key.StartsWith(Prefix, StringComparison.Ordinal) ? key.Substring(Prefix.Length) : key;
                    registered.Add(id);
                    if (Find(id) == null) { differences++; ModLog.Warn("SettingsRegistry.Validate", "registered but not in the registry: " + id); }
                }
                foreach (var d in _all)
                    if (d.HasRow && !registered.Contains(d.Id))
                    {
                        differences++;
                        ModLog.Warn("SettingsRegistry.Validate", "in the registry but not registered: " + d.Id);
                    }
                MelonLoader.MelonLogger.Msg("SettingsRegistry: " + registered.Count + " rows registered, " + _all.Count + " in the table, "
                    + differences + " differences");
            }
            catch (Exception ex) { ModLog.Warn("SettingsRegistry.Validate", ex); }
        }
    }
}
