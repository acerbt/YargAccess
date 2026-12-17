using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MelonLoader;

namespace YargAccess
{
    // Which accessibility preset each profile uses: UserData\YargAccessProfiles.txt, plain text in the style of YargAccessKeys.txt:
    //   # comment lines start with #
    //   format 1
    //   profile <profile guid> <profile name>
    //   preset <preset id>
    // A profile is found by its id (YARG's profile Id); its name is kept to read the file by and to tell profiles apart if an id is lost.
    // The preset is an id from PresetStore: Global, a stock preset (stock:plain) or a custom preset's file name. A profile not in the
    // file uses Global, so every profile that exists before this file does keeps working as it did.
    public static class ProfileBindings
    {
        public const string FileName = "YargAccessProfiles.txt";

        sealed class Entry { public Guid Id; public string Name; public string Preset; }

        static List<Entry> _entries;

        static string FilePath
        {
            get
            {
                string root = Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "";
                return Path.Combine(Path.Combine(root, "UserData"), FileName);
            }
        }

        static List<Entry> Entries()
        {
            if (_entries != null) return _entries;
            _entries = new List<Entry>();
            try
            {
                if (!File.Exists(FilePath)) return _entries;
                Entry cur = null;
                foreach (var raw in File.ReadAllText(FilePath, Encoding.UTF8).Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    int sp = line.IndexOfAny(new[] { ' ', '\t' });
                    string word = sp < 0 ? line : line.Substring(0, sp), rest = sp < 0 ? "" : line.Substring(sp + 1).Trim();
                    if (word == "profile")
                    {
                        int sp2 = rest.IndexOfAny(new[] { ' ', '\t' });
                        Guid id;
                        cur = Guid.TryParse(sp2 < 0 ? rest : rest.Substring(0, sp2), out id)
                            ? new Entry { Id = id, Name = sp2 < 0 ? "" : rest.Substring(sp2 + 1).Trim(), Preset = AccPreset.GlobalId } : null;
                        if (cur != null) _entries.Add(cur);
                    }
                    else if (word == "preset" && cur != null && rest.Length > 0) cur.Preset = rest;
                }
            }
            catch (Exception ex) { ModLog.Warn("ProfileBindings.Entries", ex); }
            return _entries;
        }

        // The id of the preset a profile uses: Global unless it was given another. A preset that no longer exists is Global too.
        public static string PresetIdFor(Guid profile)
        {
            foreach (var e in Entries())
                if (e.Id == profile)
                {
                    if (e.Preset == AccPreset.GlobalId || PresetStore.Find(e.Preset) != null) return e.Preset;
                    return AccPreset.GlobalId;
                }
            return AccPreset.GlobalId;
        }

        // Gives a profile a preset (Global included) and saves. The name is kept up to date with the profile's.
        public static void Set(Guid profile, string profileName, string presetId)
        {
            var list = Entries();
            Entry found = null;
            foreach (var e in list) if (e.Id == profile) { found = e; break; }
            if (found == null) { found = new Entry { Id = profile }; list.Add(found); }
            found.Name = profileName ?? "";
            found.Preset = string.IsNullOrEmpty(presetId) ? AccPreset.GlobalId : presetId;
            Save();
        }

        // A preset was renamed: the profiles that used it use it under its new name.
        public static void PresetRenamed(string oldId, string newId)
        {
            bool changed = false;
            foreach (var e in Entries()) if (e.Preset == oldId) { e.Preset = newId; changed = true; }
            if (changed) Save();
        }

        // A preset was deleted: the profiles that used it use Global.
        public static void PresetDeleted(string id)
        {
            bool changed = false;
            foreach (var e in Entries()) if (e.Preset == id) { e.Preset = AccPreset.GlobalId; changed = true; }
            if (changed) Save();
        }

        static void Save()
        {
            try
            {
                var sb = new StringBuilder();
                sb.Append("# YargAccess: the accessibility preset each profile uses. Lines starting with # are ignored.\n");
                sb.Append("# A profile is found by its guid, and its name is only to read the file by. A profile that is not here uses Global.\n");
                sb.Append("format ").Append(AccPreset.CurrentFormat).Append('\n');
                foreach (var e in Entries())
                    sb.Append("profile ").Append(e.Id).Append(' ').Append((e.Name ?? "").Replace("\r", " ").Replace("\n", " ").Trim()).Append('\n')
                      .Append("preset ").Append(e.Preset).Append('\n');
                string path = FilePath, temp = path + ".tmp";
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(temp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
                AccessSettings.Invalidate();
            }
            catch (Exception ex) { ModLog.Warn("ProfileBindings.Save", ex); }
        }
    }
}
