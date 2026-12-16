using System;
using System.Collections.Generic;

namespace YargAccess
{
    // One category of the accessibility settings: the rows the Category dropdown shows below it, as YARG's own preset tab
    // shows only the settings of the game mode its sub-section dropdown is set to (ACCESSIBILITY-PRESETS-DESIGN.md).
    public sealed class SettingsCategory
    {
        public string Id;
        public string Title;
        public readonly List<string> Keys = new List<string>();
    }

    // Makes the categories from the registry's table and the rows ModSettings registered, so a row cannot be in the tab and
    // missing from a category. The panel and the YargAccess tab both use these.
    public static class SettingsGroups
    {
        static List<SettingsCategory> _cats;
        static IReadOnlyList<string> _builtFrom;
        static int _builtCount = -1;

        // The category chosen in the panel's Category row and the YargAccess tab's Category dropdown: one choice for both.
        public static string CurrentId;

        // An advanced row only while YARG's show-advanced flag is on.
        public static bool Visible(string key) { return ModSettings.ShowAdvanced || !ModSettings.IsAdvanced(key); }

        // The categories that have a row to show now: one with only advanced rows is not listed while they are hidden.
        public static List<SettingsCategory> VisibleCategories()
        {
            var list = new List<SettingsCategory>();
            foreach (var c in Categories(ModSettings.MainKeys))
                foreach (var k in c.Keys) if (Visible(k)) { list.Add(c); break; }
            return list;
        }

        // Where CurrentId is in the list, the first one when it is not there (and CurrentId follows).
        public static int IndexOf(List<SettingsCategory> cats)
        {
            for (int i = 0; i < cats.Count; i++) if (cats[i].Id == CurrentId) return i;
            if (cats.Count > 0) CurrentId = cats[0].Id;
            return 0;
        }

        public static IReadOnlyList<SettingsCategory> Categories(IReadOnlyList<string> mainKeys)
        {
            if (_cats == null || !ReferenceEquals(_builtFrom, mainKeys) || _builtCount != mainKeys.Count) Build(mainKeys);
            return _cats;
        }

        static void Build(IReadOnlyList<string> mainKeys)
        {
            _builtFrom = mainKeys;
            _builtCount = mainKeys.Count;
            var groups = new Dictionary<SettingGroup, SettingsCategory>();
            var subs = new Dictionary<SettingGroup, List<SettingsCategory>>();
            foreach (SettingGroup id in Enum.GetValues(typeof(SettingGroup)))
            {
                groups[id] = new SettingsCategory { Id = id.ToString(), Title = SettingsRegistry.GroupTitle(id) };
                subs[id] = new List<SettingsCategory>();
            }
            foreach (var key in mainKeys)
            {
                var def = SettingsRegistry.Find(IdOf(key));
                // A row the table does not list stays reachable, under Menus and announcements.
                var group = def != null ? def.Group : SettingGroup.Machine;
                string sub = def != null ? SettingsRegistry.SubGroupOf(def.Id) : null;
                if (sub == null) { groups[group].Keys.Add(key); continue; }
                var list = subs[group];
                var cat = list.Find(c => c.Id == group + "/" + sub);
                if (cat == null)
                {
                    cat = new SettingsCategory { Id = group + "/" + sub, Title = SettingsRegistry.SubGroupTitle(sub) };
                    list.Add(cat);
                }
                cat.Keys.Add(key);
            }
            _cats = new List<SettingsCategory>();
            foreach (SettingGroup id in Enum.GetValues(typeof(SettingGroup)))
            {
                if (groups[id].Keys.Count > 0) _cats.Add(groups[id]);
                _cats.AddRange(subs[id]);
            }
        }

        static string IdOf(string key)
        {
            const string prefix = "YargAccess";
            return key.StartsWith(prefix, StringComparison.Ordinal) ? key.Substring(prefix.Length) : key;
        }
    }
}
