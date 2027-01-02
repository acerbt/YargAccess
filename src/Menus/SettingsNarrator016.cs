using System;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using YARG.Menu.Navigation;
using YARG.Menu.Settings;

namespace YargAccess
{
    // Two things about YARG 0.16's menus that no selection change reports: a dropdown's open list, which isn't
    // made of menu rows, and stepping into or out of a level of the Settings menu, which can leave the same item
    // highlighted as it was.
    static class SettingsNarrator
    {
        static DropdownListCloseWatcher _list;
        static GameObject _heard;
        static bool _wasOpen, _justOpened;

        static NavigationGroup _group;
        static int _groupChangedFrame, _sayRowFrame = -1;

        public static bool ListOpen { get { return _list != null; } }

        public static void Tick()
        {
            try { TickList(); TickLevel(); }
            catch (Exception ex) { ModLog.Warn("SettingsNarrator.Tick", ex); }
        }

        static void TickList()
        {
            _list = UnityEngine.Object.FindObjectOfType<DropdownListCloseWatcher>();
            if (_list == null)
            {
                // Closed: read the row again, once the menu has taken the choice.
                if (_wasOpen) { _wasOpen = false; _sayRowFrame = Time.frameCount + 2; _group = NavigationGroup.CurrentNavigationGroup; }
                return;
            }
            if (!_wasOpen) { _wasOpen = true; _justOpened = true; _heard = null; }

            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null || selected == _heard || !selected.transform.IsChildOf(_list.transform)) return;
            var toggles = _list.GetComponentsInChildren<Toggle>().ToList();
            int at = toggles.FindIndex(t => t.gameObject == selected);
            if (at < 0) return;
            _heard = selected;
            var label = selected.GetComponentInChildren<TMP_Text>();
            var text = label != null ? TextUtil.Clean(label.text) : Describer.GetLabel(selected);
            MenuAnnouncer.Focused((_justOpened ? Loc.T("List") + ", " : "") + text + Keys.Pos(at, toggles.Count));
            _justOpened = false;
        }

        static void TickLevel()
        {
            var menu = SettingsMenu.Instance;
            var group = menu != null && menu.gameObject.activeInHierarchy ? NavigationGroup.CurrentNavigationGroup : null;
            if (group != _group)
            {
                // The first level is read as the menu opens.
                bool moved = _group != null && group != null;
                _group = group;
                if (moved) { _groupChangedFrame = Time.frameCount; _sayRowFrame = Time.frameCount + 2; }
            }
            if (_sayRowFrame < 0 || Time.frameCount < _sayRowFrame || ListOpen || DialogNavigator.IsActive) return;
            _sayRowFrame = -1;
            var current = NavigationGroup.CurrentNavigationGroup;
            var row = current != null ? current.SelectedBehaviour : null;
            if (row == null) return;
            // Already read because its selection changed with the level.
            if (MenuAnnouncer.LastNav == row && MenuAnnouncer.LastNavFrame >= _groupChangedFrame && _groupChangedFrame >= Time.frameCount - 3) return;
            MenuAnnouncer.Announce(row, true);
        }

        /// <summary>A selection made in a level the player isn't in, such as the first section of a newly highlighted category.</summary>
        public static bool InAnotherLevel(NavigatableBehaviour nav)
        {
            if (!(nav is CategoryItemView || nav is SettingsSectionView || nav is BaseSettingNavigatable)) return false;
            return nav.NavigationGroup != NavigationGroup.CurrentNavigationGroup;
        }

        // While a list is open the mod's keys go through the game's menu input, which is what moves the list.
        public static bool Press(string action)
        {
            if (!ListOpen) return false;
            try
            {
                // A searchable list reads Enter, Escape and Backspace from the keyboard itself.
                var keys = Keyboard.current;
                if (keys != null && _list.GetComponent<DropdownTypeaheadSearch>() != null && (action == "Green" || action == "Red")
                    && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame
                        || keys.escapeKey.wasPressedThisFrame || keys.backspaceKey.wasPressedThisFrame))
                    return true;
                var nav = UnityEngine.Object.FindObjectOfType<Navigator>();
                var dispatch = AccessTools.Method(typeof(Navigator), "InvokeNavigationEvent");
                if (nav == null || dispatch == null) return false;
                var context = Activator.CreateInstance(dispatch.GetParameters()[0].ParameterType,
                    new object[] { Enum.Parse(typeof(YARG.Core.Input.MenuAction), action), null, false });
                dispatch.Invoke(nav, new[] { context });
            }
            catch (Exception ex) { ModLog.Warn("SettingsNarrator.Press", ex); }
            return true;
        }

        /// <summary>A row holding a dropdown that isn't an ordinary setting: its label, then the chosen option.</summary>
        public static string DropdownRow(NavigatableBehaviour nav)
        {
            var menu = SettingsMenu.Instance;
            if (menu == null || !nav.transform.IsChildOf(menu.transform)) return null;
            var dropdown = nav.GetComponentInChildren<TMP_Dropdown>();
            if (dropdown == null) return null;
            var labels = nav.GetComponentsInChildren<TMP_Text>()
                .Where(t => !t.transform.IsChildOf(dropdown.transform))
                .Select(t => TextUtil.Clean(t.text)).Where(s => !string.IsNullOrEmpty(s)).ToArray();
            var value = dropdown.captionText != null ? TextUtil.Clean(dropdown.captionText.text) : "";
            return (labels.Length > 0 ? string.Join(", ", labels) + ", " : "") + Keys.RoleThen("dropdown", value);
        }
    }
}
