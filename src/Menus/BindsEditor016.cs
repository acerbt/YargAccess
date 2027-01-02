using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using YARG.Core;
using YARG.Helpers;
using YARG.Helpers.Extensions;
using YARG.Localization;
using YARG.Input.Bindings;
using YARG.Menu.Navigation;
using YARG.Player;

namespace YargAccess
{
    // A keyboard-driven editor for YARG 0.16's binding sets, opened from a connected profile on the Profiles
    // screen. It works on the same sets as the game's own bindings screen. Three lists: which controller and
    // which controls (gameplay or menu), then the actions, then one action's controls.
    static class BindsEditor
    {
        sealed class Row
        {
            public Func<string> Text;
            public Action Confirm;
            public Action<int> Adjust;
        }

        sealed class Target
        {
            public InputDevice Device;
            public GameMode Mode;
        }

        static YargPlayer _player;
        static Target _target;
        static string _action;
        static int _index;

        // Listening for the control to add.
        static bool _listening, _waitingRelease;
        static float _listenUntil;
        static IDisposable _blocker;
        static readonly Dictionary<ControlItemInfo, InputControl> _watched = new Dictionary<ControlItemInfo, InputControl>();
        static readonly Dictionary<ControlItemInfo, float> _rest = new Dictionary<ControlItemInfo, float>();
        static ControlItemInfo? _heard;
        static InputControl _heardControl;

        public static bool IsActive { get { return _player != null; } }
        public static bool Listening { get { return _listening || _waitingRelease; } }

        public static void Open(YargPlayer player)
        {
            if (Binds.Devices(player).Count == 0) { MenuAnnouncer.SayShown(Loc.T("Add a controller to this profile first.")); return; }
            _player = player;
            _target = null;
            _action = null;
            _index = 0;
            Say(Loc.F("Binds for {0}", player.Profile.Name) + ". ");
        }

        public static void Close()
        {
            StopListening();
            _waitingRelease = false;
            Release();
            _player = null;
        }

        public static void Move(int dir)
        {
            var rows = Rows();
            if (rows.Count == 0) return;
            _index = (_index + dir + rows.Count) % rows.Count;
            Say("");
        }

        public static void Adjust(int dir)
        {
            var row = Current();
            if (row != null && row.Adjust != null) row.Adjust(dir);
        }

        public static void Confirm()
        {
            var row = Current();
            if (row != null && row.Confirm != null) row.Confirm();
        }

        public static bool Back()
        {
            if (_action != null) { var was = _action; _action = null; Select(Template(), was); }
            else if (_target != null) { _target = null; _index = 0; Say(""); }
            else { var name = _player.Profile.Name; Close(); MenuAnnouncer.SayShown(Loc.F("Closed binds for {0}", name)); }
            return true;
        }

        static Row Current()
        {
            var rows = Rows();
            return _index >= 0 && _index < rows.Count ? rows[_index] : null;
        }

        static void Say(string before)
        {
            var rows = Rows();
            if (rows.Count == 0) return;
            _index = Mathf.Clamp(_index, 0, rows.Count - 1);
            MenuAnnouncer.Focused(before + rows[_index].Text() + Keys.Pos(_index, rows.Count));
        }

        static List<string> Template()
        {
            var set = Set();
            if (set == null) return new List<string>();
            return ReusableBindingSetTemplates.GetTemplate(set.Mode).Select(t => t.Key)
                .Where(k => set.Bindings.ContainsKey(k)).ToList();
        }

        static void Select(List<string> actions, string action)
        {
            _index = Math.Max(0, actions.IndexOf(action) + 2);   // After the set and copy rows.
            Say("");
        }

        static ReusableBindingSet Set()
        {
            return _target == null ? null : Binds.Set(_player, _target.Device, _target.Mode);
        }

        static string ModeName(GameMode mode)
        {
            return mode == GameMode.Menu ? Loc.T("menu controls") : Loc.F("{0} controls", mode.ToLocalizedName());
        }

        static List<Row> Rows()
        {
            if (_player == null) return new List<Row>();
            if (_target == null) return TargetRows();
            var set = Set();
            if (set == null) return new List<Row>();
            ReusableControlBinding binding;
            if (_action != null && set.Bindings.TryGetValue(_action, out binding)) return ControlRows(binding);
            return ActionRows(set);
        }

        static List<Row> TargetRows()
        {
            var rows = new List<Row>();
            foreach (var device in Binds.Devices(_player))
                foreach (var mode in new[] { _player.Profile.GameMode, GameMode.Menu })
                {
                    var target = new Target { Device = device, Mode = mode };
                    rows.Add(new Row
                    {
                        Text = () =>
                        {
                            var s = Binds.Set(_player, target.Device, target.Mode);
                            return SessionLog.DeviceName(target.Device) + ", " + ModeName(target.Mode) + ", " + (s != null ? s.Name : Loc.T("none"));
                        },
                        Confirm = () =>
                        {
                            if (Binds.Set(_player, target.Device, target.Mode) == null) return;
                            _target = target;
                            _index = 0;
                            Say("");
                        },
                    });
                }
            return rows;
        }

        static List<Row> ActionRows(ReusableBindingSet set)
        {
            var rows = new List<Row>
            {
                new Row
                {
                    Text = () => Loc.F("Binding set, {0}, {1} to change", Set().Name, Keys.LeftRight) + (Set().IsHardcoded ? ". " + Loc.T("Built in: changing it makes your own copy") : ""),
                    Adjust = CycleSet,
                }
            };
            rows.Add(new Row
            {
                Text = () => Loc.T("Make a copy of this set"),
                Confirm = () => { var made = Copy(); Say(Loc.F("Made your own copy, {0}", made.Name) + ". "); },
            });
            foreach (var key in Template())
            {
                var action = key;
                rows.Add(new Row
                {
                    Text = () => Set().Bindings[action].Name + ": " + Bound(Set().Bindings[action]),
                    Confirm = () => { _action = action; _index = 0; Say(""); },
                });
            }
            return rows;
        }

        static List<ReusableSingleBinding> Singles(ReusableControlBinding binding)
        {
            var list = binding.GetType().GetProperty("Bindings")?.GetValue(binding, null) as System.Collections.IEnumerable;
            return list == null ? new List<ReusableSingleBinding>() : list.Cast<ReusableSingleBinding>().ToList();
        }

        static string ControlName(ReusableSingleBinding single)
        {
            return !string.IsNullOrEmpty(single.DisplayName) ? single.DisplayName : single.ControlPath ?? Loc.T("none");
        }

        static string Bound(ReusableControlBinding binding)
        {
            var names = Singles(binding).Where(s => !string.IsNullOrEmpty(s.ControlPath)).Select(ControlName).ToArray();
            return names.Length == 0 ? Loc.T("not bound") : string.Join(", ", names);
        }

        static List<Row> ControlRows(ReusableControlBinding binding)
        {
            var rows = new List<Row>
            {
                new Row { Text = () => Loc.F("{0}, add a control", binding.Name), Confirm = StartListening }
            };
            var singles = Singles(binding);
            for (int i = 0; i < singles.Count; i++)
            {
                int at = i;
                var name = ControlName(singles[i]);
                rows.Add(new Row { Text = () => Loc.F("Remove {0}", name), Confirm = () => Remove(at) });
            }
            if (binding is ReusableButtonBinding)
                rows.Add(new Row
                {
                    Text = () => Loc.F("Debounce, {0} milliseconds, {1} to change", ((ReusableButtonBinding) Set().Bindings[_action]).DebounceThreshold, Keys.LeftRight),
                    Adjust = dir =>
                    {
                        var set = Editable();
                        var button = (ReusableButtonBinding) set.Bindings[_action];
                        button.DebounceThreshold = Math.Max(0, button.DebounceThreshold + dir * 5);
                        Save();
                        MenuAnnouncer.Focused(Loc.F("{0} milliseconds", button.DebounceThreshold));
                    },
                });
            return rows;
        }

        static void Assign(ReusableBindingSet set)
        {
            if (_target.Mode == GameMode.Menu) _player.DeviceInfo.SetMenuBindingsForController(_target.Device, set);
            else _player.DeviceInfo.SetGameplayBindingsForController(_target.Device, set);
        }

        static void CycleSet(int dir)
        {
            var family = LayoutHelper.InputDeviceToControllerFamily(_target.Device);
            var sets = BindingsContainer.GetBindingSetsForControllerInMode(family, _target.Mode);
            if (sets.Count == 0) return;
            int i = Math.Max(0, sets.IndexOf(Set()));
            var next = sets[(i + dir + sets.Count) % sets.Count];
            Assign(next);
            Save();
            MenuAnnouncer.Focused(next.Name + Keys.Pos(sets.IndexOf(next), sets.Count));
        }

        // Built-in sets can't be changed, so the first change to one makes the player's own copy and uses it.
        static ReusableBindingSet Editable()
        {
            var set = Set();
            if (!set.IsHardcoded) return set;
            var made = Copy();
            MenuAnnouncer.SayShown(Loc.F("Made your own copy, {0}", made.Name));
            return made;
        }

        // A new set with the same controls, used by this controller from now on.
        static ReusableBindingSet Copy()
        {
            var set = Set();
            var copy = new ReusableBindingSet(set);
            BindingsContainer.AddBindingSet(copy);
            Assign(copy);
            Save();
            return copy;
        }

        static void Save()
        {
            try { BindingsContainer.SaveBindings(); }
            catch (Exception ex) { ModLog.Warn("BindsEditor.Save", ex); }
        }

        static void Remove(int at)
        {
            var binding = Editable().Bindings[_action];
            var singles = Singles(binding);
            if (at >= singles.Count) return;
            var single = singles[at];
            var name = ControlName(single);
            if (binding is ReusableButtonBinding button) button.RemoveBinding((ReusableSingleButtonBinding) single);
            else if (binding is ReusableAxisBinding axis) axis.RemoveBinding((ReusableSingleAxisBinding) single);
            else if (binding is ReusableIntegerBinding number) number.RemoveBinding((ReusableSingleIntegerBinding) single);
            Save();
            _index = 0;
            Say(Loc.F("Removed {0}", name) + ". ");
        }

        static void Add(ControlItemInfo control)
        {
            var binding = Editable().Bindings[_action];
            ReusableSingleBinding single = null;
            if (binding is ReusableButtonBinding) single = new ReusableSingleButtonBinding();
            else if (binding is ReusableAxisBinding) single = new ReusableSingleAxisBinding();
            else if (binding is ReusableIntegerBinding) single = new ReusableSingleIntegerBinding();
            if (single == null) return;
            single.ControlPath = control.ControlPath;
            single.DisplayName = control.DisplayName;
            single.SourceLayout = control.SourceLayout;
            if (binding is ReusableButtonBinding button) button.AddBinding((ReusableSingleButtonBinding) single);
            else if (binding is ReusableAxisBinding axis) axis.AddBinding((ReusableSingleAxisBinding) single);
            else if (binding is ReusableIntegerBinding number) number.AddBinding((ReusableSingleIntegerBinding) single);
            Save();
            _index = 0;
            Say(Loc.F("Added {0}", ControlName(single)) + ". ");
        }

        static float Read(InputControl control)
        {
            try { return Convert.ToSingle(control.ReadValueAsObject()); }
            catch { return 0f; }
        }

        static void StartListening()
        {
            var family = LayoutHelper.InputDeviceToControllerFamily(_target.Device);
            _watched.Clear();
            _rest.Clear();
            _heard = null;
            _heardControl = null;
            foreach (var info in LayoutHelper.GetAllControlsForControllerFamily(family))
            {
                var control = InputControlPath.TryFindControl(_target.Device, "*/" + info.ControlPath);
                if (control == null) continue;
                _watched[info] = control;
                _rest[info] = Read(control);
            }
            if (_watched.Count == 0) { MenuAnnouncer.Say(Loc.T("This controller has no controls to bind.")); return; }
            // The game must not act on the press that is being recorded.
            if (_blocker == null && Navigator.Instance != null) _blocker = Navigator.Instance.PushInputBlocker();
            _listening = true;
            _listenUntil = Time.unscaledTime + 10f;
            InputSystem.onEvent += OnEvent;
            MenuAnnouncer.Say(Loc.T("Press the control to add. Escape cancels."));
        }

        // Read from each event, not once a frame, so a drum hit that is over within a frame is still heard.
        static void OnEvent(InputEventPtr e, InputDevice device)
        {
            if (!_listening || _heard != null || _target == null || device != _target.Device) return;
            if (!e.IsA<StateEvent>() && !e.IsA<DeltaStateEvent>()) return;
            try
            {
                foreach (var changed in e.EnumerateChangedControls(device, 0f))
                    foreach (var pair in _watched)
                    {
                        if (pair.Value != changed) continue;
                        float value;
                        var axis = changed as InputControl<float>;
                        if (axis != null) value = axis.ReadValueFromEvent(e);
                        else
                        {
                            var number = changed as InputControl<int>;
                            if (number == null) continue;
                            value = number.ReadValueFromEvent(e);
                        }
                        // A button counts when it goes down: the Enter that started this is still being let go.
                        if (changed is UnityEngine.InputSystem.Controls.ButtonControl)
                        {
                            if (value < 0.5f) { _rest[pair.Key] = 0f; continue; }
                            if (_rest[pair.Key] >= 0.5f) continue;
                        }
                        else if (Math.Abs(value - _rest[pair.Key]) < (axis != null ? 0.5f : 1f)) continue;
                        _heard = pair.Key;
                        _heardControl = changed;
                        return;
                    }
            }
            catch (Exception ex) { ModLog.Warn("BindsEditor.OnEvent", ex); }
        }

        static void StopListening()
        {
            if (!_listening) return;
            _listening = false;
            InputSystem.onEvent -= OnEvent;
            _waitingRelease = true;
        }

        static void Release()
        {
            if (_blocker != null) _blocker.Dispose();
            _blocker = null;
        }

        // True while the editor has the keys to itself: listening, and until what was pressed is let go.
        public static bool Tick()
        {
            if (_player != null && UnityEngine.Object.FindObjectOfType<YARG.Menu.ProfileList.ProfilesMenu>() == null) Close();
            if (_listening)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.escapeKey.isPressed) { StopListening(); MenuAnnouncer.Say(Loc.T("Cancelled")); }
                else if (_heard != null) { var control = _heard.Value; StopListening(); Add(control); }
                else if (Time.unscaledTime > _listenUntil) { StopListening(); MenuAnnouncer.Say(Loc.T("Cancelled")); }
                return true;
            }
            if (!_waitingRelease) return false;
            var keys = Keyboard.current;
            bool held = (keys != null && keys.anyKey.isPressed)
                || (_heardControl is UnityEngine.InputSystem.Controls.ButtonControl b && b.isPressed);
            if (!held) { _waitingRelease = false; Release(); }
            return true;
        }
    }
}
