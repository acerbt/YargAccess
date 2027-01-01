using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.InputSystem;
using YARG.Core;
using YARG.Helpers;
using YARG.Input;
using YARG.Input.Bindings;
using YARG.Player;

namespace YargAccess
{
    // YARG 0.16 keeps a player's controllers and microphone in PlayerDeviceInfo (p.DeviceInfo), and the binds in
    // binding sets that any profile can use, one for each controller family and game mode. The mod's questions
    // about a player's binds are all answered here.
    public static class Binds
    {
        static readonly List<InputDevice> None = new List<InputDevice>();

        public static IReadOnlyList<InputDevice> Devices(YargPlayer p)
        {
            return p != null && p.DeviceInfo != null ? (IReadOnlyList<InputDevice>) p.DeviceInfo.Controllers : None;
        }

        public static YARG.Core.Audio.MicDevice Mic(YargPlayer p)
        {
            return p != null && p.DeviceInfo != null ? p.DeviceInfo.Microphone : null;
        }

        // The binding set one of the player's controllers uses in a mode: the one picked for it, else the first
        // set the game has for that kind of controller.
        public static ReusableBindingSet Set(YargPlayer p, InputDevice device, GameMode mode)
        {
            if (p == null || device == null) return null;
            try
            {
                ReusableBindingSet set = null;
                var info = p.DeviceInfo;
                if (info != null && mode == GameMode.Menu) set = info.GetActiveMenuBindingsForController(device);
                else if (info != null && mode == p.Profile.GameMode) set = info.GetSelectedGameplayBindingsForController(device);
                if (set != null) return set;
                var family = LayoutHelper.InputDeviceToControllerFamily(device);
                return BindingsContainer.GetBindingSetsForControllerInMode(family, mode).FirstOrDefault();
            }
            catch (Exception ex) { ModLog.Warn("Binds.Set", ex); return null; }
        }

        // The controls a bind is set to on a controller.
        public static List<InputControl> Controls(ReusableControlBinding binding, InputDevice device)
        {
            var list = new List<InputControl>();
            var singles = binding.GetType().GetProperty("Bindings")?.GetValue(binding, null) as IEnumerable;
            if (singles == null) return list;
            foreach (var single in singles)
            {
                var control = (single as ReusableSingleBinding)?.FindControl(device);
                if (control != null) list.Add(control);
            }
            return list;
        }

        public static bool HasBinds(YargPlayer p, InputDevice device, GameMode mode)
        {
            var set = Set(p, device, mode);
            return set != null && set.Bindings.Values.Any(b => Controls(b, device).Count > 0);
        }

        // Listens to a player's controllers with the binds of a mode, whether or not a song has run: the game
        // only turns gameplay binds on inside one, and only for the profile's own mode. Dispose to stop.
        public static IDisposable Listen(YargPlayer p, GameMode mode, GameInputProcessed handler)
        {
            var listener = new Listener(handler);
            foreach (var device in Devices(p))
            {
                var set = Set(p, device, mode);
                if (set == null) continue;
                try { listener.Add(set.GetRuntimeBindings(p.Profile, device)); }
                catch (Exception ex) { ModLog.Warn("Binds.Listen", ex); }
            }
            return listener;
        }

        sealed class Listener : IDisposable
        {
            readonly GameInputProcessed _handler;
            readonly List<RuntimeBindingSet> _sets = new List<RuntimeBindingSet>();
            bool _hooked;

            public Listener(GameInputProcessed handler) { _handler = handler; }

            public void Add(RuntimeBindingSet set)
            {
                set.InputProcessed += _handler;
                set.EnableInputs();
                _sets.Add(set);
                if (_hooked) return;
                InputSystem.onAfterUpdate += Update;
                _hooked = true;
            }

            // Debounced and repeating binds finish their work once a frame.
            void Update()
            {
                try { foreach (var set in _sets) set.UpdateBindingsForFrame(InputManager.InputUpdateTime); }
                catch (Exception ex) { ModLog.Warn("Binds.Update", ex); }
            }

            public void Dispose()
            {
                if (_hooked) InputSystem.onAfterUpdate -= Update;
                _hooked = false;
                foreach (var set in _sets)
                {
                    try { set.InputProcessed -= _handler; set.Dispose(); }
                    catch (Exception ex) { ModLog.Warn("Binds.Dispose", ex); }
                }
                _sets.Clear();
            }
        }
    }
}
