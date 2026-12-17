using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using YARG.Core.Game;
using YARG.Menu.ProfileList;

namespace YargAccess.Patches
{
    // Profile Settings, the sidebar of the Profiles screen, gets one more row after Engine Preset: Accessibility Preset, the preset this
    // profile plays with (Global, a built-in preset or one of yours). It is made by copying the Engine Preset row, so it looks the same and
    // the mod's own Profiles navigator lists it with the others. The copy's change handlers are cleared first, since the copied ones would
    // change the Engine Preset.
    [HarmonyPatch(typeof(ProfileSidebar), "UpdateSidebar")]
    static class ProfileSidebarPatch
    {
        const string RowName = "Accessibility Preset";

        static GameObject _row;
        static TMP_Dropdown _dropdown;
        static readonly List<string> _ids = new List<string>();
        static YargProfile _profile;
        static bool _refreshing;

        static bool Prepare() => PatchGuard.Has(typeof(ProfileSidebar), "UpdateSidebar");

        static void Postfix(ProfileSidebar __instance, YargProfile profile)
        {
            try
            {
                if (__instance == null || profile == null) return;
                _profile = profile;
                if (_row == null && !Build(__instance)) return;
                Refresh(profile);
            }
            catch (Exception ex) { ModLog.Warn("ProfileSidebarPatch", ex); }
        }

        static bool Build(ProfileSidebar sidebar)
        {
            var engine = AccessTools.Field(typeof(ProfileSidebar), "_engineDropdown")?.GetValue(sidebar) as TMP_Dropdown;
            if (engine == null) { ModLog.Warn("ProfileSidebarPatch", "Engine Preset dropdown not found"); return false; }

            // The row is the nearest parent with an "Option Name" child, the same shape the Profiles navigator looks for.
            Transform row = engine.transform;
            while (row != null && row.Find("Option Name") == null) row = row.parent;
            if (row == null || row.parent == null) { ModLog.Warn("ProfileSidebarPatch", "Engine Preset row not found"); return false; }

            var copy = UnityEngine.Object.Instantiate(row.gameObject, row.parent);
            copy.name = RowName;
            copy.transform.SetSiblingIndex(row.GetSiblingIndex() + 1);

            var label = copy.transform.Find("Option Name");
            var text = label != null ? label.GetComponent<TMP_Text>() : null;
            if (text != null) text.text = Loc.T("Accessibility Preset");

            var dd = copy.GetComponentInChildren<TMP_Dropdown>(true);
            if (dd == null) { UnityEngine.Object.Destroy(copy); ModLog.Warn("ProfileSidebarPatch", "copied row has no dropdown"); return false; }
            dd.onValueChanged = new TMP_Dropdown.DropdownEvent();
            dd.onValueChanged.AddListener(Changed);
            _row = copy;
            _dropdown = dd;
            return true;
        }

        static void Refresh(YargProfile profile)
        {
            _refreshing = true;
            try
            {
                _row.SetActive(true);
                _ids.Clear();
                _dropdown.ClearOptions();
                var options = new List<TMP_Dropdown.OptionData>();
                _ids.Add(AccPreset.GlobalId);
                options.Add(new TMP_Dropdown.OptionData(Loc.T("Global")));
                foreach (var p in PresetStore.All()) { _ids.Add(p.Id); options.Add(new TMP_Dropdown.OptionData(p.Name)); }
                _dropdown.AddOptions(options);

                int at = _ids.IndexOf(ProfilePresets.PresetIdFor(profile.Id));
                _dropdown.SetValueWithoutNotify(at < 0 ? 0 : at);
                _dropdown.RefreshShownValue();
            }
            finally { _refreshing = false; }
        }

        static void Changed(int index)
        {
            if (_refreshing || _profile == null || index < 0 || index >= _ids.Count) return;
            try { ProfilePresets.Set(_profile.Id, _profile.Name, _ids[index]); }
            catch (Exception ex) { ModLog.Warn("ProfileSidebarPatch.Changed", ex); }
        }
    }
}
