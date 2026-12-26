using System;
using System.Collections.Generic;
using System.Globalization;
using MelonLoader;
using YARG.Settings.Types;

namespace YargAccess
{
    // Each accessibility setting's own default, as the text a preset keeps. YARG's settings do not remember a default, and a preset
    // that does not list a setting takes that setting's default, never Global's value (ACCESSIBILITY-PRESETS-DESIGN.md), so the
    // defaults are written down here, one for each setting a preset holds. These are the values the settings start with when nothing
    // is saved. SelfTest checks at start that every one of them is a value its setting accepts.
    public static class PresetDefaults
    {
        static readonly Dictionary<string, string> _defaults = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "PlayStyle", "hear" }, { "CallLength", "2" }, { "CutHolds", "off" }, { "DuckMusic", "false" }, { "DuckAmount", "50" },
            { "LookAhead", "300" }, { "LookAheadCount", "1" }, { "DrumLookAhead", "200" }, { "DrumLookAheadCount", "1" },
            { "LargerBars", "compress" }, { "SmartBarMode", "broad" }, { "BarLineSource", "auto" }, { "ReducedFrequency", "off" }, { "NoSimultaneous", "off" }, { "NoHolds", "false" },
            { "CueKey", "fixed" }, { "KeyChangeTiming", "note" }, { "HoldSound", "noise" }, { "LongHolds", "off" }, { "LongHoldAfter", "3000" }, { "LongHoldLevel", "35" }, { "LongHoldFade", "2000" }, { "LoudnessBalance", "off" }, { "MonoCues", "false" },
            { "CueRepeats", "true" }, { "CueVolume", "100" },
            { "HitBarCue", "lane" }, { "LeadInStart", "20" }, { "LeadInLength", "300" }, { "LeadInNoise", "0" }, { "LeadInClick", "center" },
            { "DrumHitBar", "off" }, { "DrumHitBarCue", "off" }, { "DrumRollEnd", "rattle" }, { "DrumLeadInStart", "20" }, { "DrumLeadInLength", "300" },
            { "DrumLeadInNoise", "0" },
            { "BeatTicks", "true" }, { "BeatTickInterval", "chart" }, { "BeatTickSound", "woodblock" }, { "BeatTickStop", "false" }, { "TimeSigSource", "midi" },
            { "DefaultWave", "regular" }, { "WaveFiveFret", "default" }, { "WaveProKeys", "default" }, { "WaveDrums", "default" },
            { "WaveVocals", "default" }, { "WaveHit", "default" },
            { "NoteDecay", "100" }, { "GlideDistance", "12" }, { "GlideTime", "100" }, { "PreemptiveTaps", "true" },
            { "TapGap", "50" }, { "DrumDecay", "70" }, { "CymbalShimmer", "100" },
            { "PitchGuide", "true" }, { "PitchFeedback", "true" },
            { "InSongSpeech", "important" }, { "TimeSignatureSpeech", "true" }, { "TimeSigStyle", "full" }, { "StageEventSpeech", "false" },
            { "InGameSpeechMode", "auto" }, { "InGameVoiceFollowsMenu", "false" }, { "SapiVoice", "default" }, { "SapiRate", "50" },
            { "SapiPitch", "50" }, { "SapiVolume", "100" }, { "VisibleCuesSpeech", "false" },
        };

        // The default of a setting by its registry id (without the "YargAccess" prefix), or null when there is none written down.
        public static string Of(string id)
        {
            string v;
            if (id != null && _defaults.TryGetValue(id, out v)) return v;
            // Every cue's volume starts at full.
            if (id != null && id.StartsWith("Volume_", StringComparison.Ordinal)) return "100";
            return null;
        }

        // Once at start: one log line says whether each setting a preset holds has a default its setting accepts.
        public static void SelfTest()
        {
            try
            {
                int checkedCount = 0, problems = 0;
                foreach (var e in PresetStore.PresetSettings())
                {
                    checkedCount++;
                    string def = Of(e.Id);
                    if (def == null) { problems++; ModLog.Warn("PresetDefaults", "no default for " + e.Id); }
                    else if (!PresetValue.Valid(e.Setting, def)) { problems++; ModLog.Warn("PresetDefaults", "default '" + def + "' is not valid for " + e.Id); }
                }
                MelonLogger.Msg("PresetDefaults: " + checkedCount + " settings checked, " + problems + " problems");
            }
            catch (Exception ex) { ModLog.Warn("PresetDefaults.SelfTest", ex); }
        }
    }

    // A value kept as text, put into a setting. A value its setting does not accept is refused, so a preset file edited by hand, or
    // written by an older version, cannot put a setting into a state its menu cannot show.
    public static class PresetValue
    {
        public static bool Valid(ISettingType setting, string text)
        {
            if (setting == null || text == null) return false;
            if (setting is ToggleSetting) { bool b; return bool.TryParse(text, out b); }
            var slider = setting as SliderSetting;
            if (slider != null)
            {
                float f;
                return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f >= slider.Min && f <= slider.Max;
            }
            var drop = setting as ModSettings.NamedDropdown;
            if (drop != null)
            {
                if (drop.Open) return text.Length > 0 && text.Length <= 60;
                foreach (var v in drop.PossibleValues) if (v == text) return true;
                return false;
            }
            return false;
        }

        // Sets the setting to the value without calling its change handler: nothing is saved and no sound plays. false when the text is
        // not a value the setting accepts.
        public static bool Apply(ISettingType setting, string text)
        {
            if (!Valid(setting, text)) return false;
            var toggle = setting as ToggleSetting;
            if (toggle != null) { toggle.SetValueWithoutNotify(bool.Parse(text)); return true; }
            var slider = setting as SliderSetting;
            if (slider != null) { slider.SetValueWithoutNotify(float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture)); return true; }
            var drop = setting as ModSettings.NamedDropdown;
            if (drop != null) { drop.Ensure(text); drop.SetValueWithoutNotify(text); return true; }
            return false;
        }

        public static string Current(ISettingType setting)
        {
            return setting == null ? null : AccPreset.ToText(setting.ValueAsObject);
        }
    }
}
