using System;
using UnityEngine;
using YARG.Menu.Navigation;
using YARG.Settings.Metadata;

namespace YargAccess
{
    // The YargAccess tab in YARG's Settings, laid out as the F3 panel is: a Category dropdown, then the rows of the category it
    // is set to, as YARG's own preset tab shows the settings of the game mode its sub-section dropdown is set to. The tab still
    // holds every row, so the settings search finds them all; only what is built on screen is the chosen category.
    public sealed class AccessTab : MetadataTab
    {
        public AccessTab(string name, string icon) : base(name, icon) { }

        public override void BuildSettingTab(Transform settingContainer, NavigationGroup navGroup)
        {
            try
            {
                var cats = SettingsGroups.VisibleCategories();
                if (cats.Count == 0) { base.BuildSettingTab(settingContainer, navGroup); return; }
                ModSettings.PrepareCategoryDropdown(cats);
                var view = new MetadataTab(Name, Icon);
                view.Add(new FieldMetadata(ModSettings.CategoryKey));
                foreach (var key in cats[SettingsGroups.IndexOf(cats)].Keys)
                    view.Add(new FieldMetadata(key, isAdvanced: ModSettings.IsAdvanced(key)));
                view.BuildSettingTab(settingContainer, navGroup);
            }
            catch (Exception ex)
            {
                // Never leave the tab empty: show every row as before.
                ModLog.Warn("AccessTab.BuildSettingTab", ex);
                base.BuildSettingTab(settingContainer, navGroup);
            }
        }
    }
}
