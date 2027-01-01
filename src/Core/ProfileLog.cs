using YARG.Core;
using YARG.Input.Bindings;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine.InputSystem;
using YARG.Core.Game;
using YARG.Input;
using YARG.Player;

namespace YargAccess
{
    // Profile details for the log, so a "my buttons don't work" report can be read from the log alone
    // (user, 2026-12-12): every profile when the game starts, a profile's binds when it connects, the
    // controller type picked for a gamepad, and each bind added or removed in the binding editor.
    public static class ProfileLog
    {
        static bool _installed;

        public static void Install()
        {
            if (_installed) return;
            _installed = true;
            LogAll();
        }

        // Every saved profile, and the binds of the connected ones.
        static void LogAll()
        {
            try
            {
                var profiles = PlayerContainer.Profiles;
                var lines = new List<string> { "Profiles: " + profiles.Count };
                foreach (var pr in profiles)
                {
                    var player = PlayerContainer.GetPlayerFromProfile(pr);
                    lines.Add("  " + Describe(pr) + (player != null ? ", connected, devices: " + SessionLog.Devices(player) : ", not connected"));
                }
                MelonLogger.Msg(string.Join("\n", lines.ToArray()));
            }
            catch (Exception ex) { ModLog.Warn("ProfileLog.LogAll", ex); }
        }

        public static string Describe(YargProfile pr)
        {
            return pr.Name + (pr.IsBot ? " (bot)" : "") + ", game mode " + pr.GameMode + ", instrument " + pr.CurrentInstrument;
        }

        // The profile's game mode binds for each of its controllers, one per line, with "none" for a control nothing is
        // bound to.
        public static string Binds(YargPlayer p)
        {
            try
            {
                var lines = new List<string>();
                foreach (var device in YargAccess.Binds.Devices(p))
                {
                    var set = YargAccess.Binds.Set(p, device, p.Profile.GameMode);
                    if (set != null)
                    {
                        lines.Add("  " + SessionLog.DeviceName(device) + ", binds " + set.Name + ":");
                        foreach (var binding in set.Bindings.Values) lines.Add("    " + binding.Name + ": " + Controls(binding, device));
                    }
                    var menu = YargAccess.Binds.Set(p, device, GameMode.Menu);
                    if (menu != null) lines.Add("  menu binds set: " + menu.Bindings.Values.Count(b => YargAccess.Binds.Controls(b, device).Count > 0));
                }
                return lines.Count > 0 ? string.Join("\n", lines.ToArray()) : "  binds: none";
            }
            catch (Exception ex) { return "  binds: unknown (" + ex.GetType().Name + ")"; }
        }

        // "Xbox Controller A, Keyboard 1", or "none".
        static string Controls(ReusableControlBinding binding, InputDevice device)
        {
            var names = YargAccess.Binds.Controls(binding, device).Select(ControlName).ToList();
            return names.Count > 0 ? string.Join(", ", names.ToArray()) : "none";
        }

        static string ControlName(InputControl c) { return SessionLog.DeviceName(c.device) + " " + c.displayName; }
    }
}
