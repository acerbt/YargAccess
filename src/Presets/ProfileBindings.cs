using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MelonLoader;
using Newtonsoft.Json.Linq;

namespace YargAccess
{
    // Which accessibility preset each profile uses: UserData\YargAccessPresets\yargaccess.dat, a text (JSON) file
    //   { "format": 1, "profiles": [ { "id": "<profile guid>", "name": "Acer", "preset": "Global" }, ... ] }
    // A profile is found by its id, and its name is kept to read the file by and to tell profiles apart if an id is lost. "preset"
    // is an id from PresetStore: Global, a stock preset ("stock:plain") or a custom preset's file name. A profile not in the file
    // uses Global, so every profile that exists before this file does keeps working as it did.
    public static class ProfileBindings
    {
        public const string FileName = "yargaccess.dat";

        sealed class Entry { public Guid Id; public string Name; public string Preset; }

        static List<Entry> _entries;

        static string FilePath { get { return Path.Combine(PresetStore.Folder, FileName); } }

        static List<Entry> Entries()
        {
            if (_entries != null) return _entries;
            _entries = new List<Entry>();
            try
            {
                if (!File.Exists(FilePath)) return _entries;
                var o = JObject.Parse(File.ReadAllText(FilePath, Encoding.UTF8));
                var arr = o["profiles"] as JArray;
                if (arr == null) return _entries;
                foreach (var t in arr)
                {
                    Guid id;
                    if (!Guid.TryParse((string) t["id"] ?? "", out id)) continue;
                    _entries.Add(new Entry { Id = id, Name = (string) t["name"] ?? "", Preset = (string) t["preset"] ?? AccPreset.GlobalId });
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
                Directory.CreateDirectory(PresetStore.Folder);
                var arr = new JArray();
                foreach (var e in Entries())
                    arr.Add(new JObject { { "id", e.Id.ToString() }, { "name", e.Name }, { "preset", e.Preset } });
                var o = new JObject { { "format", AccPreset.CurrentFormat }, { "profiles", arr } };
                string path = FilePath, temp = path + ".tmp";
                File.WriteAllText(temp, o.ToString(Newtonsoft.Json.Formatting.Indented) + "\n", new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception ex) { ModLog.Warn("ProfileBindings.Save", ex); }
        }
    }
}
