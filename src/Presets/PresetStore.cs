using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MelonLoader;
using YARG.Settings.Types;

namespace YargAccess
{
    // The accessibility presets on disk: UserData\YargAccessPresets\<name>.txt, one plain text file for each custom preset, named after
    // the preset, in the style of the mod's other text files (YargAccessKeys.txt, YargAccessBeatTicks\<name>.txt):
    //   # comment lines start with #
    //   format 1
    //   name Copy of Global
    //   DuckMusic false
    // A line is a word and the rest of the line. "format" and "name" are the file's own; any other word is a setting's id, and the
    // rest of the line is its value. Stock presets are made in code and cannot be changed. Global is not a file: it is the live
    // YargAccess settings. An exported preset has the same text under the extension .accpreset, so a copy of one meant for sharing
    // is not mistaken for a file the game reads from its own folder.
    public static class PresetStore
    {
        // The files the game keeps and reads in its own folder.
        public const string Extension = ".txt";
        // Exported presets, for sharing: the same text, a different name.
        public const string ExportExtension = ".accpreset";

        public static string Folder
        {
            get
            {
                string root = Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "";
                return Path.Combine(Path.Combine(root, "UserData"), "YargAccessPresets");
            }
        }

        // The stock presets, in the order they are listed. There are few on purpose (PRESET-PROPOSALS.md).
        public static List<AccPreset> Stock()
        {
            var list = new List<AccPreset>();
            // Original YargAccess is listed first, right after Global: the settings as the upstream mod (MichaelJohann1/YargAccess) has them in the latest
            // release merged here, now 0.1.11. Where this mod has a setting upstream does not, the value that plays as upstream does: beat ticks
            // off, and the classic sweep for the hit bar. Every setting is listed, so a default changed later here does not change this
            // preset. Merging a new upstream release updates it to that release's defaults.
            var original = new AccPreset { Id = AccPreset.StockPrefix + "original", Name = Loc.T("Original YargAccess"), ReadOnly = true };
            foreach (var kv in OriginalValues) original.Set(kv.Key, kv.Value);
            list.Add(original);

            // The presets from upstream 0.1.11's volume-only Accessibility Preset row, in this mod's format. Each lists every setting, as the
            // defaults were in 0.1.11 (DefaultValues), so a later change to a default does not change them. A cue volume that is not listed is
            // at full. Karaoke cannot lower YARG's own vocals volume, as upstream's did: a preset holds the mod's settings only.
            list.Add(Built("default", Loc.T("Default")));
            list.Add(Built("music", Loc.T("Follow the Music"), P("Volume_hit", "0")));
            list.Add(Built("oneear", Loc.T("One Ear"), P("MonoCues", "true")));
            list.Add(Built("karaoke", Loc.T("Karaoke"), P("Volume_vocalguide", "50"), P("Volume_pitchup", "50"), P("Volume_pitchdown", "50"),
                P("Volume_vocalperc", "50"), P("Volume_vocaltalk", "50")));
            return list;
        }

        // A built-in preset: every setting at its 0.1.11 default, with the given values on top.
        static AccPreset Built(string name, string shown, params KeyValuePair<string, string>[] changes)
        {
            var p = new AccPreset { Id = AccPreset.StockPrefix + name, Name = shown, ReadOnly = true };
            foreach (var kv in DefaultValues) p.Set(kv.Key, kv.Value);
            foreach (var kv in changes) p.Set(kv.Key, kv.Value);
            return p;
        }

        // Every setting as release 0.1.11 starts it (cue volumes are all 100 and are not listed).
        static readonly KeyValuePair<string, string>[] DefaultValues =
        {
            P("PlayStyle", "hear"), P("CallLength", "2"), P("DuckMusic", "false"), P("DuckAmount", "50"), P("LookAhead", "300"),
            P("LookAheadCount", "1"), P("DrumLookAhead", "200"), P("DrumLookAheadCount", "1"), P("LargerBars", "compress"),
            P("ReducedFrequency", "off"), P("NoSimultaneous", "off"), P("NoHolds", "false"), P("CueKey", "fixed"), P("HoldSound", "noise"),
            P("LoudnessBalance", "off"), P("MonoCues", "false"), P("CueRepeats", "true"), P("CueVolume", "100"), P("HitBarCue", "lane"),
            P("LeadInStart", "20"), P("LeadInLength", "300"), P("LeadInNoise", "0"), P("LeadInClick", "center"), P("DrumHitBar", "off"),
            P("DrumHitBarCue", "off"), P("DrumLeadInStart", "20"), P("DrumLeadInLength", "300"), P("DrumLeadInNoise", "0"),
            P("BeatTicks", "true"), P("BeatTickInterval", "chart"), P("DefaultWave", "regular"), P("WaveFiveFret", "default"),
            P("WaveProKeys", "default"), P("WaveDrums", "default"), P("WaveVocals", "default"), P("WaveHit", "default"),
            P("NoteDecay", "100"), P("GlideDistance", "12"), P("GlideTime", "100"), P("PreemptiveTaps", "true"), P("TapGap", "50"),
            P("DrumDecay", "70"), P("CymbalShimmer", "100"), P("PitchGuide", "true"), P("PitchFeedback", "true"),
            P("InSongSpeech", "important"), P("TimeSignatureSpeech", "true"), P("StageEventSpeech", "false"), P("InGameSpeechMode", "auto"),
            P("InGameVoiceFollowsMenu", "false"), P("SapiVoice", "default"), P("SapiRate", "50"), P("SapiPitch", "50"),
            P("SapiVolume", "100"), P("VisibleCuesSpeech", "false"),
        };

        static readonly KeyValuePair<string, string>[] OriginalValues =
        {
            P("PlayStyle", "hear"), P("CallLength", "2"), P("DuckMusic", "false"), P("DuckAmount", "50"),
            P("LookAhead", "300"), P("LookAheadCount", "1"), P("DrumLookAhead", "200"), P("DrumLookAheadCount", "1"),
            P("LargerBars", "compress"), P("ReducedFrequency", "off"), P("NoSimultaneous", "off"), P("NoHolds", "false"),
            P("CueKey", "fixed"), P("HoldSound", "noise"), P("LoudnessBalance", "off"), P("MonoCues", "false"),
            P("CueRepeats", "true"), P("CueVolume", "100"),
            P("HitBarCue", "classic"), P("LeadInStart", "20"), P("LeadInLength", "300"), P("LeadInNoise", "0"), P("LeadInClick", "center"),
            P("DrumHitBar", "off"), P("DrumHitBarCue", "off"), P("DrumLeadInStart", "20"), P("DrumLeadInLength", "300"), P("DrumLeadInNoise", "0"),
            P("BeatTicks", "false"), P("BeatTickInterval", "chart"),
            P("DefaultWave", "regular"), P("WaveFiveFret", "default"), P("WaveProKeys", "default"), P("WaveDrums", "default"),
            P("WaveVocals", "default"), P("WaveHit", "default"),
            P("NoteDecay", "100"), P("GlideDistance", "12"), P("GlideTime", "100"), P("PreemptiveTaps", "true"),
            P("TapGap", "50"), P("DrumDecay", "70"), P("CymbalShimmer", "100"),
            P("PitchGuide", "true"), P("PitchFeedback", "true"),
            P("InSongSpeech", "important"), P("TimeSignatureSpeech", "true"), P("StageEventSpeech", "false"),
            P("InGameSpeechMode", "auto"), P("InGameVoiceFollowsMenu", "false"), P("SapiVoice", "default"), P("SapiRate", "50"),
            P("SapiPitch", "50"), P("SapiVolume", "100"), P("VisibleCuesSpeech", "false"),
        };

        static KeyValuePair<string, string> P(string id, string value) { return new KeyValuePair<string, string>(id, value); }

        public static string PathFor(string id) { return Path.Combine(Folder, id + Extension); }

        // The file name a custom preset is stored under: the preset's name, without what a file name cannot hold.
        public static string FileNameFor(string name)
        {
            var bad = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder();
            foreach (char c in (name ?? "").Trim())
                if (Array.IndexOf(bad, c) < 0 && !char.IsControl(c)) sb.Append(c);
            string s = sb.ToString().Trim().TrimEnd('.');
            return s.Length > 60 ? s.Substring(0, 60).TrimEnd() : s;
        }

        // False, and why, for a name a custom preset cannot have.
        public static bool CheckName(string name, string exceptId, out string why)
        {
            why = null;
            string file = FileNameFor(name);
            if (file.Length == 0) { why = Loc.T("A preset needs a name."); return false; }
            if (string.Equals(file, AccPreset.GlobalId, StringComparison.OrdinalIgnoreCase) || IsStockName(file))
            { why = Loc.T("That name is taken by a built-in preset."); return false; }
            if (!string.Equals(file, exceptId, StringComparison.OrdinalIgnoreCase) && File.Exists(PathFor(file)))
            { why = Loc.T("A preset with that name already exists."); return false; }
            return true;
        }

        static bool IsStockName(string file)
        {
            foreach (var s in Stock()) if (string.Equals(s.Name, file, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // A name nothing has yet: the wanted name, or the wanted name with a number after it.
        public static string UniqueName(string wanted)
        {
            string baseName = FileNameFor(wanted);
            if (baseName.Length == 0) baseName = FileNameFor(Loc.T("Preset"));
            string why;
            if (CheckName(baseName, null, out why)) return baseName;
            for (int n = 2; n < 1000; n++)
            {
                string tryName = FileNameFor(baseName + " " + n);
                if (CheckName(tryName, null, out why)) return tryName;
            }
            return baseName + " " + Guid.NewGuid().ToString("N").Substring(0, 6);
        }

        // Every preset in the order the dropdown lists them: the stock presets, then the custom ones by name. Global is the
        // dropdown's first entry and is not in this list.
        public static List<AccPreset> All()
        {
            var list = Stock();
            list.AddRange(Custom());
            return list;
        }

        public static List<AccPreset> Custom()
        {
            var list = new List<AccPreset>();
            try
            {
                if (!Directory.Exists(Folder)) return list;
                var files = Directory.GetFiles(Folder, "*" + Extension);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (var f in files)
                {
                    var p = Read(f);
                    if (p != null) list.Add(p);
                }
            }
            catch (Exception ex) { ModLog.Warn("PresetStore.Custom", ex); }
            return list;
        }

        // The preset an id names: Global is not a preset file, so it is not found here.
        public static AccPreset Find(string id)
        {
            if (string.IsNullOrEmpty(id) || id == AccPreset.GlobalId) return null;
            foreach (var s in Stock()) if (s.Id == id) return s;
            if (id.StartsWith(AccPreset.StockPrefix, StringComparison.Ordinal)) return null;
            string path = PathFor(id);
            return File.Exists(path) ? Read(path) : null;
        }

        static AccPreset Read(string path)
        {
            try { return Parse(File.ReadAllText(path, Encoding.UTF8), Path.GetFileNameWithoutExtension(path)); }
            catch (Exception ex) { ModLog.Warn("PresetStore.Read " + path, ex); return null; }
        }

        // A preset from its text. The id is the file's name; the name is the "name" line, or the id when there is none. A line that is
        // not a word and a value, or whose word is a number, is skipped.
        public static AccPreset Parse(string text, string id)
        {
            var p = new AccPreset { Id = id, Name = id };
            foreach (var raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int sp = line.IndexOfAny(new[] { ' ', '\t' });
                if (sp <= 0) continue;
                string word = line.Substring(0, sp), rest = line.Substring(sp + 1).Trim();
                if (word == "format") continue;
                if (word == "name") { if (rest.Length > 0) p.Name = rest; continue; }
                p.Values[word] = rest;
            }
            return p;
        }

        // The text of a preset, as it is kept in a file and exported.
        public static string ToText(AccPreset p)
        {
            var sb = new StringBuilder();
            sb.Append("# A YargAccess accessibility preset. Lines starting with # are ignored.\n");
            sb.Append("# Each line after name is a setting's id and its value: true or false, a number, or the choice's id. A setting not listed\n");
            sb.Append("# here takes its own default, not the value Global has.\n");
            sb.Append("format ").Append(AccPreset.CurrentFormat).Append('\n');
            sb.Append("name ").Append(OneLine(p.Name)).Append('\n');
            foreach (var kv in p.Values) sb.Append(kv.Key).Append(' ').Append(OneLine(kv.Value)).Append('\n');
            return sb.ToString();
        }

        static string OneLine(string s) { return (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim(); }

        // Writes a custom preset to its file, at once and whole: written beside it first, then put in its place.
        public static bool Save(AccPreset p)
        {
            if (p == null || p.ReadOnly || p.IsGlobal || p.IsStock) return false;
            try
            {
                Directory.CreateDirectory(Folder);
                string path = PathFor(p.Id), temp = path + ".tmp";
                File.WriteAllText(temp, ToText(p), new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
                AccessSettings.Invalidate();
                return true;
            }
            catch (Exception ex) { ModLog.Warn("PresetStore.Save", ex); return false; }
        }

        // A new custom preset made from another, Global included: "Copy of <its name>", saved. null if it could not be saved.
        public static AccPreset CopyOf(AccPreset source)
        {
            var from = source != null && !source.IsGlobal ? source : SnapshotGlobal();
            string name = UniqueName(Loc.F("Copy of {0}", from.Name));
            var copy = from.CopyAs(name, name);
            return Save(copy) ? copy : null;
        }

        public static bool Delete(AccPreset p)
        {
            if (p == null || p.ReadOnly || p.IsGlobal || p.IsStock) return false;
            try
            {
                string path = PathFor(p.Id);
                if (File.Exists(path)) File.Delete(path);
                ProfilePresets.PresetDeleted(p.Id);
                AccessSettings.Invalidate();
                return true;
            }
            catch (Exception ex) { ModLog.Warn("PresetStore.Delete", ex); return false; }
        }

        // Renames a custom preset: its file is written under the new name and the old one removed. The new preset is returned,
        // and ProfilePresets follows the rename.
        public static AccPreset Rename(AccPreset p, string newName)
        {
            string why;
            if (p == null || p.ReadOnly || p.IsGlobal || p.IsStock || !CheckName(newName, p.Id, out why)) return null;
            string file = FileNameFor(newName);
            var renamed = p.CopyAs(file, file);
            if (!Save(renamed)) return null;
            // The bindings move to the new name first: deleting the old file would send them back to Global.
            ProfilePresets.PresetRenamed(p.Id, file);
            if (!string.Equals(file, p.Id, StringComparison.OrdinalIgnoreCase)) Delete(p);
            return renamed;
        }

        // The saved copy of Global, kept before Global is made to match a preset: UserData\YargAccessGlobalBackup.txt, the text of a preset.
        public static string BackupPath
        {
            get
            {
                string root = Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "";
                return Path.Combine(Path.Combine(root, "UserData"), "YargAccessGlobalBackup.txt");
            }
        }

        public static bool HasGlobalBackup { get { try { return File.Exists(BackupPath); } catch { return false; } } }

        // Saves Global as it is now (or the preset given) as the backup, whole or not at all. false when it could not be written.
        public static bool WriteGlobalBackup(AccPreset what = null)
        {
            try
            {
                var p = what ?? SnapshotGlobal();
                p.Name = Loc.T("Global backup");
                string path = BackupPath, temp = path + ".tmp";
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(temp, ToText(p), new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
                return true;
            }
            catch (Exception ex) { ModLog.Warn("PresetStore.WriteGlobalBackup", ex); return false; }
        }

        public static AccPreset ReadGlobalBackup()
        {
            try { return HasGlobalBackup ? Parse(File.ReadAllText(BackupPath, Encoding.UTF8), "GlobalBackup") : null; }
            catch (Exception ex) { ModLog.Warn("PresetStore.ReadGlobalBackup", ex); return null; }
        }

        // Writes a preset (Global and the stock presets too) to a file for sharing, with the extension .accpreset.
        public static bool Export(AccPreset p, string path)
        {
            if (p == null || string.IsNullOrEmpty(path)) return false;
            try
            {
                var from = p.IsGlobal ? SnapshotGlobal() : p;
                if (!path.EndsWith(ExportExtension, StringComparison.OrdinalIgnoreCase)) path += ExportExtension;
                File.WriteAllText(path, ToText(from), new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex) { ModLog.Warn("PresetStore.Export", ex); return false; }
        }

        // Makes a custom preset from an exported file, under its name or a numbered one if that is taken. null if it could not be read.
        public static AccPreset Import(string path)
        {
            try
            {
                var read = Parse(File.ReadAllText(path, Encoding.UTF8), Path.GetFileNameWithoutExtension(path));
                string name = UniqueName(read.Name);
                var p = read.CopyAs(name, name);
                return Save(p) ? p : null;
            }
            catch (Exception ex) { ModLog.Warn("PresetStore.Import", ex); return null; }
        }

        // One setting a preset holds: its row key ("YargAccess" prefix), its registry id, and the live setting object.
        public sealed class PresetSetting { public string Key, Id; public ISettingType Setting; }

        // Every setting a preset holds, as the live settings (not the ones the editor shows for a chosen preset).
        public static List<PresetSetting> PresetSettings()
        {
            var list = new List<PresetSetting>();
            foreach (var key in ModSettings.RegisteredKeys())
            {
                string id = key.StartsWith("YargAccess", StringComparison.Ordinal) ? key.Substring("YargAccess".Length) : key;
                var def = SettingsRegistry.Find(id);
                if (def == null || !def.InPreset || def.Kind != SettingKind.Setting) continue;
                ISettingType setting;
                if (!ModSettings.TryGetLive(key, out setting) || setting == null) continue;
                list.Add(new PresetSetting { Key = key, Id = id, Setting = setting });
            }
            return list;
        }

        // A preset made of the live Global settings as they are now: the value of every setting a preset holds.
        public static AccPreset SnapshotGlobal()
        {
            var snap = new AccPreset { Id = AccPreset.GlobalId, Name = Loc.T("Global"), ReadOnly = false };
            foreach (var e in PresetSettings())
            {
                string text = AccPreset.ToText(e.Setting.ValueAsObject);
                if (text != null) snap.Values[e.Id] = text;
            }
            return snap;
        }

        // Once at start: one log line says whether the files and the snapshot work, so a problem is seen without digging.
        public static void SelfTest()
        {
            try
            {
                var snap = SnapshotGlobal();
                var p = snap.CopyAs("selftest", "selftest");
                p.Set("Probe", "a\"b");
                p.Set("ProbeBool", true);
                p.Set("ProbeFloat", 0.5f);
                bool ok = Save(p);
                var back = ok ? Find("selftest") : null;
                bool same = back != null && back.Values.Count == p.Values.Count && back.Get("Probe", "") == "a\"b"
                    && back.GetBool("ProbeBool", false) && Math.Abs(back.GetFloat("ProbeFloat", 0f) - 0.5f) < 0.0001f;
                if (back != null) Delete(back);
                MelonLogger.Msg("PresetStore: self-test " + (same ? "ok" : "FAILED") + ", " + snap.Values.Count + " settings in a copy of Global, folder "
                    + Folder);
            }
            catch (Exception ex) { ModLog.Warn("PresetStore.SelfTest", ex); }
        }
    }
}
