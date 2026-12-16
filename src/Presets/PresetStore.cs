using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MelonLoader;
using Newtonsoft.Json.Linq;
using YARG.Settings.Types;

namespace YargAccess
{
    // The accessibility presets on disk: UserData\YargAccessPresets\<name>.accpreset, one text (JSON) file for each custom preset,
    // named after the preset. The file is
    //   { "format": 1, "name": "Copy of Global", "values": { "CallLength": "2", "DuckMusic": "false", ... } }
    // Stock presets are made in code and cannot be changed. Global is not a file: it is the live YargAccess settings.
    public static class PresetStore
    {
        public const string Extension = ".accpreset";

        public static string Folder
        {
            get
            {
                string root = Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "";
                return Path.Combine(Path.Combine(root, "UserData"), "YargAccessPresets");
            }
        }

        // The stock presets, in the order they are listed.
        public static List<AccPreset> Stock()
        {
            var list = new List<AccPreset>();
            // Plain: for a sighted player taking a turn. No cue layers, beat ticks or in-song speech, the chart as charted, and
            // no chart-changing settings. Every setting it does not list takes its own default.
            var plain = new AccPreset { Id = AccPreset.StockPrefix + "plain", Name = Loc.T("Plain"), ReadOnly = true };
            plain.Set("PlayStyle", "visible");
            list.Add(plain);
            return list;
        }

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
            try
            {
                var o = JObject.Parse(File.ReadAllText(path, Encoding.UTF8));
                string id = Path.GetFileNameWithoutExtension(path);
                var p = new AccPreset { Id = id, Name = (string) o["name"] ?? id };
                var values = o["values"] as JObject;
                if (values != null)
                    foreach (var kv in values)
                        if (kv.Value != null && kv.Value.Type != JTokenType.Null) p.Values[kv.Key] = kv.Value.ToString();
                return p;
            }
            catch (Exception ex) { ModLog.Warn("PresetStore.Read " + path, ex); return null; }
        }

        // Writes a custom preset to its file, at once and whole: written beside it first, then put in its place.
        public static bool Save(AccPreset p)
        {
            if (p == null || p.ReadOnly || p.IsGlobal || p.IsStock) return false;
            try
            {
                Directory.CreateDirectory(Folder);
                var values = new JObject();
                foreach (var kv in p.Values) values[kv.Key] = kv.Value;
                var o = new JObject { { "format", AccPreset.CurrentFormat }, { "name", p.Name }, { "values", values } };
                string path = PathFor(p.Id), temp = path + ".tmp";
                File.WriteAllText(temp, o.ToString(Newtonsoft.Json.Formatting.Indented) + "\n", new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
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
                return true;
            }
            catch (Exception ex) { ModLog.Warn("PresetStore.Delete", ex); return false; }
        }

        // Renames a custom preset: its file is written under the new name and the old one removed. The new preset is returned,
        // and ProfileBindings follows the rename.
        public static AccPreset Rename(AccPreset p, string newName)
        {
            string why;
            if (p == null || p.ReadOnly || p.IsGlobal || p.IsStock || !CheckName(newName, p.Id, out why)) return null;
            string file = FileNameFor(newName);
            var renamed = p.CopyAs(file, file);
            if (!Save(renamed)) return null;
            if (!string.Equals(file, p.Id, StringComparison.OrdinalIgnoreCase)) Delete(p);
            ProfileBindings.PresetRenamed(p.Id, file);
            return renamed;
        }

        // A preset made of the live Global settings as they are now: the value of every setting a preset holds.
        public static AccPreset SnapshotGlobal()
        {
            var snap = new AccPreset { Id = AccPreset.GlobalId, Name = Loc.T("Global"), ReadOnly = false };
            foreach (var key in ModSettings.RegisteredKeys())
            {
                string id = key.StartsWith("YargAccess", StringComparison.Ordinal) ? key.Substring("YargAccess".Length) : key;
                var def = SettingsRegistry.Find(id);
                if (def == null || !def.InPreset || def.Kind != SettingKind.Setting) continue;
                string desc; ISettingType setting;
                if (!ModSettings.TryGetRow(key, out desc, out setting) || setting == null) continue;
                string text = AccPreset.ToText(setting.ValueAsObject);
                if (text != null) snap.Values[id] = text;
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
