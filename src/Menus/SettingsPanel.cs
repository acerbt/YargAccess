using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using YARG.Settings.Types;

namespace YargAccess
{
    // F3 in the menus and pause menus: the YargAccess settings as the mod's own list, read and shown in the caption panel
    // like the F1 help, without opening YARG's Settings menu (user, 2026-12-12). The rows are the
    // YargAccess tab's; a volume page row opens that page's sliders. Changes save at once, as on the tab.
    // Up / Down move, Left / Right change a value, Enter turns a checkbox on or off or opens a page,
    // Escape or Backspace go back, F3 closes.
    public static class SettingsPanel
    {
        public static bool IsOpen { get; private set; }

        static IReadOnlyList<string> _keys;
        static ModSettings.Page _page;
        static int _idx, _mainIdx;
        static int _openedFrame = -1, _closedFrame = -1;

        // In a song's pause menu YARG resumes on Escape by itself: not while the panel is open, or on the
        // Escape that closed it.
        public static bool HoldsEscape => IsOpen || Time.frameCount == _closedFrame;

        static string Title => _page != null ? _page.Title : Loc.T("YargAccess settings");

        public static void Open()
        {
            try
            {
                ModSettings.Init();
                _page = null;
                _keys = ModSettings.MainKeys;
                if (_keys == null || _keys.Count == 0) return;
                _idx = 0;
                IsOpen = true;
                _openedFrame = Time.frameCount;
                Say(Loc.F("{0}, {1} settings.", Title, _keys.Count) + " " + Row(_idx));
            }
            catch (Exception ex) { ModLog.Warn("SettingsPanel.Open", ex); IsOpen = false; }
        }

        public static void Reset() { IsOpen = false; _page = null; }

        static void Say(string text) { Captions.SayIn(Title, () => IsOpen, text, true); }

        static ISettingType Setting(string key)
        {
            string d; ISettingType s;
            return ModSettings.TryGetRow(key, out d, out s) ? s : null;
        }

        static string Row(int i)
        {
            string key = _keys[i];
            string name, desc; ISettingType s;
            ModSettings.TryDisplayName(key, out name);
            ModSettings.TryGetRow(key, out desc, out s);
            string text = name ?? key;
            if (_page == null && ModSettings.PageForRow(key) != null) text += Keys.Role("button");
            else
            {
                var rv = RoleAndValue(s);
                if (!string.IsNullOrEmpty(rv)) text += ", " + rv;
            }
            text += Keys.Pos(i, _keys.Count);
            if (ModSettings.ReadDescriptions.Value && !string.IsNullOrEmpty(desc)) text += ". " + desc;
            return text;
        }

        static string RoleAndValue(ISettingType s)
        {
            if (s is ToggleSetting t) return Keys.RoleThen("checkbox", ValueText(s));
            if (s is SliderSetting) return Keys.RoleThen("slider", ValueText(s));
            if (s is ModSettings.NamedDropdown) return Keys.RoleThen("dropdown", ValueText(s));
            return ValueText(s);
        }

        static string ValueText(ISettingType s)
        {
            if (s is ToggleSetting t) return t.Value ? Loc.T("checked") : Loc.T("not checked");
            if (s is SliderSetting sl)
            {
                float v = sl.Value;
                return Mathf.Approximately(v, Mathf.Round(v)) ? Mathf.RoundToInt(v).ToString() : v.ToString("0.##");
            }
            if (s is ModSettings.NamedDropdown d) return d.ValueToString(d.Value);
            return "";
        }

        static void Move(int to)
        {
            _idx = Mathf.Clamp(to, 0, _keys.Count - 1);
            Say(Row(_idx));
        }

        // False (and says why) when the row is disabled with the other settings as they are.
        static bool Allowed(string key)
        {
            var why = ModSettings.DisabledReason(key);
            if (why == null) return true;
            MenuAnnouncer.SayShown(Loc.F("Disabled, {0}", why));
            return false;
        }

        static void Adjust(int dir)
        {
            string key = _keys[_idx];
            var s = Setting(key);
            if (s == null || (_page == null && ModSettings.PageForRow(key) != null) || s is ToggleSetting) return;
            if (!Allowed(key)) return;
            if (s is ModSettings.NamedDropdown d)
            {
                int i = d.CurrentIndex, n = Mathf.Clamp(i + dir, 0, d.PossibleValues.Count - 1);
                if (n != i) d.Value = d.PossibleValues[n];
            }
            else if (s is SliderSetting sl)
            {
                float step = Mathf.Max(1f, Mathf.Round((sl.Max - sl.Min) / 20f));
                float n = Mathf.Clamp(sl.Value + dir * step, sl.Min, sl.Max);
                if (!Mathf.Approximately(n, sl.Value)) sl.Value = n;
            }
            Say(ValueText(s));
        }

        static void Activate()
        {
            string key = _keys[_idx];
            var page = _page == null ? ModSettings.PageForRow(key) : null;
            if (page != null)
            {
                _mainIdx = _idx;
                _page = page;
                _keys = page.Keys;
                _idx = 0;
                if (_keys.Count == 0) { Back(); return; }
                Say(Loc.F("{0}, {1} settings.", Title, _keys.Count) + " " + Row(_idx));
                return;
            }
            if (Setting(key) is ToggleSetting t)
            {
                if (!Allowed(key)) return;
                t.Value = !t.Value;
                Say(ValueText(t));
                return;
            }
            Say(Row(_idx));
        }

        static void Back()
        {
            if (_page == null) { Close(); return; }
            _page = null;
            _keys = ModSettings.MainKeys;
            Move(_mainIdx);
        }

        static void Close()
        {
            IsOpen = false;
            _closedFrame = Time.frameCount;
            _page = null;
            // Closing is confirmed, then the menu item underneath is read after it (user, 2026-12-12).
            string back = "";
            try
            {
                var g = YARG.Menu.Navigation.NavigationGroup.CurrentNavigationGroup;
                var sel = g != null ? g.SelectedBehaviour : null;
                if (sel != null && sel.isActiveAndEnabled && !DialogNavigator.IsActive) back = Describer.Describe(sel);
            }
            catch (Exception ex) { ModLog.Warn("SettingsPanel.Close", ex); }
            Captions.Say(string.IsNullOrEmpty(back) ? Loc.T("Closed") : Loc.T("Closed") + ". " + back, true);
        }

        // Runs before the menu keys; true while the panel is open, so nothing reaches the menu behind it.
        public static bool Tick()
        {
            if (!IsOpen) return false;
            if (Time.frameCount == _openedFrame) return true;
            try
            {
                var kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.upArrowKey.wasPressedThisFrame) Move(_idx - 1);
                    else if (kb.downArrowKey.wasPressedThisFrame) Move(_idx + 1);
                    else if (kb.homeKey.wasPressedThisFrame) Move(0);
                    else if (kb.endKey.wasPressedThisFrame) Move(_keys.Count - 1);
                    else if (kb.leftArrowKey.wasPressedThisFrame) Adjust(-1);
                    else if (kb.rightArrowKey.wasPressedThisFrame) Adjust(+1);
                    else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Activate();
                    else if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) Back();
                    else if (kb.f3Key.wasPressedThisFrame) Close();
                }
                if (!IsOpen) return true;

                // The mod reads the devices itself here, as the F1 help list does, so a controller or a guitar
                // works in the panel whatever the menu behind it is doing. Up and Down move, Left and Right
                // change a value, the confirm button turns a checkbox or opens a page, B (Red) goes back, and
                // Start or View closes it.
                var gp = Gamepad.current;
                if (gp != null)
                {
                    bool sw = gp is UnityEngine.InputSystem.Switch.SwitchProControllerHID;
                    if (gp.dpad.up.wasPressedThisFrame) Move(_idx - 1);
                    else if (gp.dpad.down.wasPressedThisFrame) Move(_idx + 1);
                    else if (gp.dpad.left.wasPressedThisFrame) Adjust(-1);
                    else if (gp.dpad.right.wasPressedThisFrame) Adjust(+1);
                    else if ((sw ? gp.buttonEast : gp.buttonSouth).wasPressedThisFrame) Activate();
                    else if ((sw ? gp.buttonSouth : gp.buttonEast).wasPressedThisFrame) Back();
                    else if (gp.startButton.wasPressedThisFrame || gp.selectButton.wasPressedThisFrame) Close();
                }
                if (!IsOpen) return true;

                foreach (var dev in UnityEngine.InputSystem.InputSystem.devices)
                {
                    if (dev == null || dev is Keyboard || dev is UnityEngine.InputSystem.Mouse || dev is Gamepad) continue;
                    if (dev.GetType().Name.IndexOf("Guitar", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var dpad = dev.TryGetChildControl<UnityEngine.InputSystem.Controls.DpadControl>("dpad");
                    var green = dev.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("greenFret");
                    var red = dev.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("redFret");
                    var start = dev.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("startButton");
                    var sel = dev.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("selectButton");
                    if (dpad != null && dpad.up.wasPressedThisFrame) Move(_idx - 1);
                    else if (dpad != null && dpad.down.wasPressedThisFrame) Move(_idx + 1);
                    else if (dpad != null && dpad.left.wasPressedThisFrame) Adjust(-1);
                    else if (dpad != null && dpad.right.wasPressedThisFrame) Adjust(+1);
                    else if (green != null && green.wasPressedThisFrame) Activate();
                    else if (red != null && red.wasPressedThisFrame) Back();
                    else if ((start != null && start.wasPressedThisFrame) || (sel != null && sel.wasPressedThisFrame)) Close();
                    if (!IsOpen) return true;
                }
            }
            catch (Exception ex) { ModLog.Warn("SettingsPanel.Tick", ex); IsOpen = false; }
            return true;
        }

        // Start on a controller or a guitar opens the panel in the menus, on a screen whose own controls do not use
        // Start (a screen that does keeps it). F3 opens it from the keyboard; a song's pause menu has a row instead.
        public static void PollStart(bool inGameplay, bool typing)
        {
            if (IsOpen || inGameplay || typing) return;
            try
            {
                if (FileBrowserNavigator.IsActive || DialogNavigator.IsActive || HelpList.IsOpen || KeyEditor.IsOpen) return;
                foreach (var dev in UnityEngine.InputSystem.InputSystem.devices)
                {
                    if (dev == null || dev is Keyboard || dev is UnityEngine.InputSystem.Mouse) continue;
                    if (dev.GetType().Name.IndexOf("Midi", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    var start = dev is Gamepad ? ((Gamepad) dev).startButton : dev.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("startButton");
                    if (start == null || !start.wasPressedThisFrame) continue;
                    if (ContextHelp.HasSchemeAction(YARG.Core.Input.MenuAction.Start)) return;
                    Open();
                    return;
                }
            }
            catch (Exception ex) { ModLog.Warn("SettingsPanel.PollStart", ex); }
        }
    }
}

namespace YargAccess.Patches
{
    [HarmonyLib.HarmonyPatch(typeof(YARG.Gameplay.GameManager), "SetPaused")]
    static class SettingsPanelPausePatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(YARG.Gameplay.GameManager), "SetPaused");

        static bool Prefix() => !SettingsPanel.HoldsEscape;
    }
}
