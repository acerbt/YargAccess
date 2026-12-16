using System;
using YARG.Menu.Settings;

namespace YargAccess
{
    // F3 in the menus opens YARG's Settings on the YargAccess tab, from any menu (user, 2026-12-12).
    // Not during a song: F3 slows the song in practice there, and the mod stays out of the way.
    public static class SettingsShortcut
    {
        public static void Open()
        {
            try
            {
                var menu = SettingsMenu.Instance;
                if (menu == null) return;
                if (menu.gameObject.activeInHierarchy && menu.CurrentTab != null && menu.CurrentTab.Name == ModSettings.TabName)
                {
                    MenuAnnouncer.SayShown(Loc.T("Already on the YargAccess settings"));
                    return;
                }
                if (!menu.gameObject.activeSelf) { EntryActions.StopLibraryPreview(); menu.gameObject.SetActive(true); }
                menu.SelectTabByName(ModSettings.TabName);
            }
            catch (Exception ex) { ModLog.Warn("SettingsShortcut.Open", ex); }
        }
    }
}
