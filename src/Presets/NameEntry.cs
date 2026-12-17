using System;
using System.Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace YargAccess
{
    // Typing a short name where the game has no text box to type into (the preset names in the settings panel). Characters arrive from the
    // keyboard's text input, are said as they are typed, and Enter saves, Escape cancels, Backspace deletes the last one, Up or Down reads
    // what is there. It needs a computer keyboard; the on-screen keyboard that edits the game's own text boxes is tied to those boxes.
    public static class NameEntry
    {
        static bool _active;
        static string _label;
        static readonly StringBuilder _text = new StringBuilder();
        static Action<string> _commit;
        static bool _hooked;

        public static bool IsActive { get { return _active; } }

        public static void Begin(string label, string initial, Action<string> commit)
        {
            var kb = Keyboard.current;
            if (kb == null) { MenuAnnouncer.SayShown(Loc.T("Renaming needs a computer keyboard.")); return; }
            _label = label;
            _text.Length = 0;
            _text.Append(initial ?? "");
            _commit = commit;
            _active = true;
            if (!_hooked) { kb.onTextInput += OnChar; _hooked = true; }
            MenuAnnouncer.Focused(Loc.F("Editing {0}, {1}.", label, _text.Length == 0 ? Loc.T("blank") : _text.ToString()) + " "
                + Loc.T("Type a new value to replace it, or Backspace to edit it. Enter to save, Escape to cancel.")
                + (InputDriver.LastDevice == Keys.Device.Keyboard ? "" : " " + Loc.T("On a gamepad, B goes back; on a guitar, the red fret does.")));
            _fresh = true;
        }

        // The first character typed replaces the old name, as in the game's own text boxes; Backspace edits it instead.
        static bool _fresh;

        static void OnChar(char c)
        {
            if (!_active || char.IsControl(c)) return;
            if (_fresh) { _text.Length = 0; _fresh = false; }
            if (_text.Length >= 48) return;
            _text.Append(c);
            Speech.Say(c == ' ' ? Loc.T("space") : c.ToString(), true);
        }

        // Returns true while a name is being typed, so nothing else reacts to the keys.
        public static bool Tick()
        {
            if (!_active) return false;
            try
            {
                var kb = Keyboard.current;
                if (kb == null) { End(); return false; }
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                {
                    string text = _text.ToString().Trim();
                    var commit = _commit;
                    End();
                    if (commit != null) commit(text);
                    return true;
                }
                if (kb.escapeKey.wasPressedThisFrame || BackPressed()) { End(); MenuAnnouncer.SayShown(Loc.T("Canceled")); return true; }
                if (kb.backspaceKey.wasPressedThisFrame)
                {
                    _fresh = false;
                    if (_text.Length > 0)
                    {
                        char gone = _text[_text.Length - 1];
                        _text.Length--;
                        Speech.Say(Loc.F("Deleted {0}.", gone == ' ' ? Loc.T("space") : gone.ToString()), true);
                    }
                    return true;
                }
                if (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
                {
                    Speech.Say(_text.Length == 0 ? Loc.T("blank") : _text.ToString(), true);
                    return true;
                }
            }
            catch (Exception ex) { ModLog.Warn("NameEntry.Tick", ex); End(); }
            return true;
        }

        // B on a gamepad (A on a Switch Pro controller, as in the menus) or the red fret on a guitar backs out, so
        // a player without a keyboard to hand is never stuck in the entry.
        static bool BackPressed()
        {
            var gp = Gamepad.current;
            if (gp != null)
            {
                bool sw = gp is UnityEngine.InputSystem.Switch.SwitchProControllerHID;
                if ((sw ? gp.buttonSouth : gp.buttonEast).wasPressedThisFrame) return true;
            }
            foreach (var dev in InputSystem.devices)
            {
                if (dev == null || dev is Keyboard || dev is Mouse || dev is Gamepad) continue;
                if (dev.GetType().Name.IndexOf("Guitar", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var red = dev.TryGetChildControl<ButtonControl>("redFret");
                if (red != null && red.wasPressedThisFrame) return true;
            }
            return false;
        }

        static void End()
        {
            _active = false;
            _commit = null;
            var kb = Keyboard.current;
            if (_hooked && kb != null) kb.onTextInput -= OnChar;
            _hooked = false;
        }
    }
}
