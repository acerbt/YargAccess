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

        // _source is the list as registered; _keys is what the panel shows of it, without the advanced rows unless they are on.
        static IReadOnlyList<string> _source;
        static IReadOnlyList<string> _keys;
        static ModSettings.Page _page;
        static int _idx;
        static string _title;
        // The Category dropdown at the top of the list: which category's rows are listed below it.
        const string CategoryRow = "\u001Fcategory";

        // Where Back returns to: the list that opened the one on screen, and the row it was on.
        sealed class Frame { public IReadOnlyList<string> Source; public ModSettings.Page Page; public string Title, Key; }
        static readonly List<Frame> _trail = new List<Frame>();
        static int _openedFrame = -1, _closedFrame = -1;

        // In a song's pause menu YARG resumes on Escape by itself: not while the panel is open, or on the
        // Escape that closed it.
        public static bool HoldsEscape => IsOpen || Time.frameCount == _closedFrame;

        // While the panel is open YARG's own menu input is switched off, so a press the panel reads (Back, Select, Start,
        // the D-pad) is not also read by the screen underneath: in a song's pause menu Back would resume the song and Select
        // would press the highlighted row again. It is switched back on two frames after the panel closes, so the press that
        // closed it is not read either. Only a switch this panel turned off is turned on again.
        static bool _holding;
        static int _releaseFrame = -1;

        static void HoldMenuInput()
        {
            _releaseFrame = -1;
            try
            {
                var nav = YARG.Menu.Navigation.Navigator.Instance;
                if (nav != null && !nav.DisableMenuInputs) { nav.DisableMenuInputs = true; _holding = true; }
            }
            catch (Exception ex) { ModLog.Warn("SettingsPanel.HoldMenuInput", ex); }
        }

        // Every frame, first thing in InputDriver.Tick: gives YARG's menu input back after the panel has closed.
        public static void TickRelease()
        {
            if (_holding && !IsOpen && _releaseFrame >= 0 && Time.frameCount >= _releaseFrame) ReleaseMenuInput();
        }

        static void ReleaseMenuInput()
        {
            _releaseFrame = -1;
            if (!_holding) return;
            _holding = false;
            try { YARG.Menu.Navigation.Navigator.Instance.DisableMenuInputs = false; }
            catch (Exception ex) { ModLog.Warn("SettingsPanel.ReleaseMenuInput", ex); }
        }

        static string Title => _title ?? Loc.T("YargAccess settings");

        public static void Open()
        {
            try
            {
                ModSettings.Init();
                _page = null;
                _title = null;
                _trail.Clear();
                SetKeys(TopList());
                if (_keys == null || _keys.Count <= Head) return;
                _idx = 0;
                IsOpen = true;
                HoldMenuInput();
                _openedFrame = Time.frameCount;
                Say(Loc.F("{0}, {1} settings.", Title, _keys.Count - Head) + " " + Row(_idx));
            }
            catch (Exception ex) { ModLog.Warn("SettingsPanel.Open", ex); IsOpen = false; }
        }

        public static void Reset() { IsOpen = false; _page = null; _title = null; _trail.Clear(); ReleaseMenuInput(); }

        static void SetKeys(IReadOnlyList<string> source)
        {
            _source = source;
            if (source == null) { _keys = source; return; }
            var list = new List<string>();
            foreach (var k in source) if (Visible(k)) list.Add(k);
            _keys = list;
        }

        static bool Visible(string key) { return key == CategoryRow || SettingsGroups.Visible(key); }

        // The rows above the category's: the preset editor's (the Preset dropdown, Copy Preset, Delete Preset), then the Category row.
        static int Head { get { return PresetView.TopKeys.Count + 1; } }

        // The top list: the preset editor's rows, the Category dropdown, then the rows of the category it is set to.
        static IReadOnlyList<string> TopList()
        {
            PresetView.RefreshRows();
            var cats = SettingsGroups.VisibleCategories();
            var list = new List<string>(PresetView.TopKeys) { CategoryRow };
            if (cats.Count == 0) return list;
            list.AddRange(cats[SettingsGroups.IndexOf(cats)].Keys);
            return list;
        }

        static string CategoryTitle()
        {
            var cats = SettingsGroups.VisibleCategories();
            return cats.Count == 0 ? "" : cats[SettingsGroups.IndexOf(cats)].Title;
        }

        // The top list is made again (a preset or the Global backup came or went), with the cursor where it was.
        public static void RefreshList()
        {
            try
            {
                if (!IsOpen || _trail.Count > 0) return;
                string current = _idx >= 0 && _keys != null && _idx < _keys.Count ? _keys[_idx] : null;
                SetKeys(TopList());
                int at = 0;
                for (int i = 0; current != null && i < _keys.Count; i++) if (_keys[i] == current) at = i;
                _idx = Mathf.Clamp(at, 0, Mathf.Max(0, _keys.Count - 1));
            }
            catch (Exception ex) { ModLog.Warn("SettingsPanel.RefreshList", ex); }
        }

        // Left and Right on the Category dropdown, or the page keys and bumpers from any row of the top list: another
        // category, with the cursor on the dropdown and the row count said.
        static void ChangeCategory(int dir)
        {
            if (_trail.Count > 0) return;
            var cats = SettingsGroups.VisibleCategories();
            if (cats.Count == 0) return;
            int at = SettingsGroups.IndexOf(cats), to = Mathf.Clamp(at + dir, 0, cats.Count - 1);
            if (to == at) { Say(CategoryTitle()); return; }
            SettingsGroups.CurrentId = cats[to].Id;
            SetKeys(TopList());
            _idx = PresetView.TopKeys.Count;
            Say(Loc.F("{0}, {1} settings.", cats[to].Title, _keys.Count - Head));
        }

        // Fret 4 (Blue): show or hide the advanced rows, staying on the same row when it is still listed.
        static void ToggleAdvanced()
        {
            string current = _idx >= 0 && _idx < _keys.Count ? _keys[_idx] : null;
            ModSettings.ShowAdvanced = !ModSettings.ShowAdvanced;
            SetKeys(_trail.Count == 0 ? TopList() : _source);
            int at = 0;
            for (int i = 0; current != null && i < _keys.Count; i++) if (_keys[i] == current) at = i;
            _idx = Mathf.Clamp(at, 0, Mathf.Max(0, _keys.Count - 1));
            // The label YARG's own Settings menu gives this button, in the game's language: what was just done.
            Say(YARG.Localization.Localize.Key(ModSettings.ShowAdvanced ? "Menu.Settings.ShowAdvanced" : "Menu.Settings.HideAdvanced") + ". " + Row(_idx));
        }

        static void Say(string text) { Captions.SayIn(Title, () => IsOpen, text, true); }

        static ISettingType Setting(string key)
        {
            string d; ISettingType s;
            return ModSettings.TryGetRow(key, out d, out s) ? s : null;
        }

        static string Row(int i)
        {
            string key = _keys[i];
            if (key == CategoryRow) return Loc.T("Category") + ", " + Keys.RoleThen("dropdown", CategoryTitle()) + Keys.Pos(i, _keys.Count);
            string name, desc; ISettingType s;
            ModSettings.TryDisplayName(key, out name);
            ModSettings.TryGetRow(key, out desc, out s);
            string text = name ?? key;
            if ((_page == null && ModSettings.PageForRow(key) != null) || ModSettings.IsAction(key)) text += Keys.Role("button");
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
            if (key == CategoryRow) { ChangeCategory(dir); return; }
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
            if (key == CategoryRow) { Say(Row(_idx)); return; }
            var page = _page == null ? ModSettings.PageForRow(key) : null;
            if (page != null) { Enter(page.Title, page, page.Keys); return; }
            if (ModSettings.IsAction(key)) { ModSettings.RunAction(key); return; }
            if (Setting(key) is ToggleSetting t)
            {
                if (!Allowed(key)) return;
                t.Value = !t.Value;
                Say(ValueText(t));
                return;
            }
            Say(Row(_idx));
        }

        // Opens a group or a page on top of the list on screen. Back returns to the row it was opened from.
        static void Enter(string title, ModSettings.Page page, IReadOnlyList<string> keys)
        {
            _trail.Add(new Frame { Source = _source, Page = _page, Title = _title, Key = _idx >= 0 && _idx < _keys.Count ? _keys[_idx] : null });
            _page = page;
            _title = title;
            SetKeys(keys);
            _idx = 0;
            if (_keys.Count == 0) { Back(); return; }
            Say(Loc.F("{0}, {1} settings.", Title, _keys.Count) + " " + Row(_idx));
        }

        static void Back()
        {
            if (_trail.Count == 0) { Close(); return; }
            var f = _trail[_trail.Count - 1];
            _trail.RemoveAt(_trail.Count - 1);
            _page = f.Page;
            _title = f.Title;
            SetKeys(_trail.Count == 0 ? TopList() : f.Source);
            int at = 0;
            for (int i = 0; f.Key != null && i < _keys.Count; i++) if (_keys[i] == f.Key) at = i;
            Move(at);
        }

        static void Close()
        {
            IsOpen = false;
            _closedFrame = Time.frameCount;
            _releaseFrame = Time.frameCount + 2;
            _page = null;
            _title = null;
            _trail.Clear();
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
                    else if (kb.pageUpKey.wasPressedThisFrame) ChangeCategory(-1);
                    else if (kb.pageDownKey.wasPressedThisFrame) ChangeCategory(+1);
                    else if (kb.homeKey.wasPressedThisFrame) Move(0);
                    else if (kb.endKey.wasPressedThisFrame) Move(_keys.Count - 1);
                    else if (kb.leftArrowKey.wasPressedThisFrame) Adjust(-1);
                    else if (kb.rightArrowKey.wasPressedThisFrame) Adjust(+1);
                    else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Activate();
                    else if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) Back();
                    else if (kb.digit4Key.wasPressedThisFrame) ToggleAdvanced();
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
                    else if (gp.leftShoulder.wasPressedThisFrame) ChangeCategory(-1);
                    else if (gp.rightShoulder.wasPressedThisFrame) ChangeCategory(+1);
                    else if (gp.dpad.left.wasPressedThisFrame) Adjust(-1);
                    else if (gp.dpad.right.wasPressedThisFrame) Adjust(+1);
                    else if ((sw ? gp.buttonEast : gp.buttonSouth).wasPressedThisFrame) Activate();
                    else if ((sw ? gp.buttonSouth : gp.buttonEast).wasPressedThisFrame) Back();
                    else if ((sw ? gp.buttonNorth : gp.buttonWest).wasPressedThisFrame) ToggleAdvanced();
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
                    var blue = dev.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("blueFret");
                    var start = dev.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("startButton");
                    var sel = dev.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("selectButton");
                    if (dpad != null && dpad.up.wasPressedThisFrame) Move(_idx - 1);
                    else if (dpad != null && dpad.down.wasPressedThisFrame) Move(_idx + 1);
                    else if (dpad != null && dpad.left.wasPressedThisFrame) Adjust(-1);
                    else if (dpad != null && dpad.right.wasPressedThisFrame) Adjust(+1);
                    else if (green != null && green.wasPressedThisFrame) Activate();
                    else if (red != null && red.wasPressedThisFrame) Back();
                    else if (blue != null && blue.wasPressedThisFrame) ToggleAdvanced();
                    else if ((start != null && start.wasPressedThisFrame) || (sel != null && sel.wasPressedThisFrame)) Close();
                    if (!IsOpen) return true;
                }
            }
            catch (Exception ex) { ModLog.Warn("SettingsPanel.Tick", ex); IsOpen = false; ReleaseMenuInput(); }
            return true;
        }

        // Start on a controller or a guitar opens the panel in the menus, on a screen whose own controls do not use
        // Start (a screen that does keeps it). F3 opens it from the keyboard; a song's pause menu has a row instead.
        public static void PollStart(bool inGameplay, bool typing)
        {
            if (IsOpen || inGameplay || typing) return;
            try
            {
                if (FileBrowserNavigator.IsActive || DialogNavigator.IsActive || HelpList.IsOpen || KeyEditor.IsOpen || BeatEditor.IsOpen) return;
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
