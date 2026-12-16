using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Menu.Navigation;

namespace YargAccess
{
    // An "Accessibility settings" row in a song's pause menus, under YARG's own Settings row, that opens the mod's
    // settings panel. Start cannot open the panel there: Start pauses and resumes the song (user, 2026-12-16). The row is a
    // copy of that Settings row, made the way Tutorials.InstallButton copies Credits on the main menu. The menus that have
    // no Settings row (the one after failing a song) get none.
    public static class PauseAccessButton
    {
        const string Name = "Accessibility";

        public static void Install(Component menu)
        {
            try
            {
                if (menu == null) return;
                Transform settings = null;
                foreach (var t in menu.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == Name) return;
                    if (settings == null && t.name == "Settings" && t.GetComponent<NavigatableButton>() != null) settings = t;
                }
                if (settings == null) { MelonLoader.MelonLogger.Msg("PauseAccessButton: no Settings row in " + menu.name + ", so no Accessibility settings row"); return; }
                var group = settings.GetComponentInParent<NavigationGroup>();
                if (group == null) return;

                var go = UnityEngine.Object.Instantiate(settings.gameObject, settings.parent);
                go.name = Name;
                go.transform.SetSiblingIndex(settings.GetSiblingIndex() + 1);
                foreach (var lt in go.GetComponentsInChildren<YARG.Localization.LocalizeText>(true))
                    UnityEngine.Object.DestroyImmediate(lt);
                foreach (var label in go.GetComponentsInChildren<TMP_Text>(true))
                    label.text = Loc.T("Accessibility settings");

                var nb = go.GetComponent<NavigatableButton>();
                if (nb == null) { UnityEngine.Object.Destroy(go); return; }
                AccessTools.Field(typeof(NavigatableButton), "_onClick").SetValue(nb, new Button.ButtonClickedEvent());
                nb.SetOnClickEvent(SettingsPanel.Open);

                var selected = group.SelectedBehaviour;
                group.AddNavigatable(nb);
                var list = AccessTools.Field(typeof(NavigationGroup), "_navigatables").GetValue(group) as List<NavigatableBehaviour>;
                var settingsNb = settings.GetComponent<NavigatableBehaviour>();
                if (list != null && settingsNb != null)
                {
                    list.Remove(nb);
                    list.Insert(list.IndexOf(settingsNb) + 1, nb);
                    if (selected != null)
                        AccessTools.Property(typeof(NavigationGroup), "SelectedIndex").SetValue(group, (int?) list.IndexOf(selected), null);
                }
            }
            catch (Exception ex) { ModLog.Warn("PauseAccessButton.Install", ex); }
        }
    }
}
