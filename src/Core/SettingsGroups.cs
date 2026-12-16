using System;
using System.Collections.Generic;

namespace YargAccess
{
    // One heading of the accessibility settings: a list of rows, some of which are groups of their own. The panel opens a
    // group like a page and Back leaves it (ACCESSIBILITY-PRESETS-DESIGN.md, Settings menu layout). The groups are made from
    // the registry's table and the rows ModSettings registered, so a row cannot be in the tab and missing from a group.
    public sealed class SettingsGroup
    {
        // Stands in the row lists as the row that opens this group.
        public string RowKey;
        public string Title;
        public readonly List<string> Keys = new List<string>();
    }

    public static class SettingsGroups
    {
        const string Marker = "\u001Fgroup:";

        static readonly Dictionary<string, SettingsGroup> _byRow = new Dictionary<string, SettingsGroup>(StringComparer.Ordinal);
        static List<string> _top;
        static IReadOnlyList<string> _builtFrom;
        static int _builtCount = -1;

        public static bool IsGroup(string rowKey) { return rowKey != null && rowKey.StartsWith(Marker, StringComparison.Ordinal); }

        public static SettingsGroup Get(string rowKey)
        {
            SettingsGroup g;
            return rowKey != null && _byRow.TryGetValue(rowKey, out g) ? g : null;
        }

        // The top level: one row for each group that has rows, in the table's order.
        public static IReadOnlyList<string> Top(IReadOnlyList<string> mainKeys)
        {
            if (_top == null || !ReferenceEquals(_builtFrom, mainKeys) || _builtCount != mainKeys.Count) Build(mainKeys);
            return _top;
        }

        static void Build(IReadOnlyList<string> mainKeys)
        {
            _byRow.Clear();
            _top = new List<string>();
            _builtFrom = mainKeys;
            _builtCount = mainKeys.Count;
            var byGroup = new Dictionary<SettingGroup, SettingsGroup>();
            var subs = new Dictionary<string, SettingsGroup>(StringComparer.Ordinal);
            foreach (SettingGroup id in Enum.GetValues(typeof(SettingGroup)))
            {
                var g = new SettingsGroup { RowKey = Marker + id, Title = SettingsRegistry.GroupTitle(id) };
                byGroup[id] = g;
                _byRow[g.RowKey] = g;
            }
            foreach (var key in mainKeys)
            {
                var def = SettingsRegistry.Find(IdOf(key));
                // A row the table does not list stays reachable, under Menus and announcements.
                var group = byGroup[def != null ? def.Group : SettingGroup.Machine];
                string sub = def != null ? SettingsRegistry.SubGroupOf(def.Id) : null;
                if (sub == null) { group.Keys.Add(key); continue; }
                SettingsGroup s;
                string subId = group.RowKey + "/" + sub;
                if (!subs.TryGetValue(subId, out s))
                {
                    s = new SettingsGroup { RowKey = subId, Title = SettingsRegistry.SubGroupTitle(sub) };
                    subs[subId] = s;
                    _byRow[subId] = s;
                    group.Keys.Add(subId);
                }
                s.Keys.Add(key);
            }
            foreach (SettingGroup id in Enum.GetValues(typeof(SettingGroup)))
                if (byGroup[id].Keys.Count > 0) _top.Add(byGroup[id].RowKey);
        }

        static string IdOf(string key)
        {
            const string prefix = "YargAccess";
            return key.StartsWith(prefix, StringComparison.Ordinal) ? key.Substring(prefix.Length) : key;
        }
    }
}
