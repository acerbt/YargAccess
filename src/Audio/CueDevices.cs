using System;
using System.Collections.Generic;
using ManagedBass;
using MelonLoader;
using YARG.Core.Game;

namespace YargAccess.Audio
{
    // Which output device each player's cues play on. A player in an audio cue mode picks one on their difficulty screen (Accessibility
    // Modifiers, Cue Output); a device one player has picked is not offered to the others. Not part of a preset: a device is hardware on
    // this computer. Kept in memory for the session. A player who has picked nothing plays on the main output, the one YARG plays on.
    // See ACCESSIBILITY-PRESETS-DESIGN.md, "Output devices and claims".
    public static class CueDevices
    {
        public sealed class Entry
        {
            public int Id;        // the BASS device number, 0 for the main output
            public string Name;   // as Windows names it
        }

        // The player's pick by profile: a device name, or absent for the main output.
        static readonly Dictionary<Guid, string> _choice = new Dictionary<Guid, string>();

        public static string ChoiceOf(YargProfile profile)
        {
            string name;
            return profile != null && _choice.TryGetValue(profile.Id, out name) ? name : null;
        }

        // The device names in use by every player but this one.
        static HashSet<string> TakenByOthers(YargProfile profile)
        {
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in _choice)
                if (profile == null || kv.Key != profile.Id) taken.Add(kv.Value);
            return taken;
        }

        // Every output device Windows has, as BASS counts them (the entry named Default is the main output, so it is left out).
        static List<Entry> All()
        {
            var list = new List<Entry>();
            DeviceInfo info;
            for (int i = 1; Bass.GetDeviceInfo(i, out info); i++)
            {
                if (!info.IsEnabled || info.IsLoopback || string.IsNullOrEmpty(info.Name)) continue;
                if (string.Equals(info.Name, "Default", StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(new Entry { Id = i, Name = info.Name });
            }
            return list;
        }

        // What this player can pick: the main output when nobody else plays their cues there, then every other device nobody else has.
        public static List<Entry> Available(YargProfile profile)
        {
            var result = new List<Entry>();
            var taken = TakenByOthers(profile);
            // A player always has the device they are on now in their list, the main output included; otherwise Main only when
            // nobody else is on it.
            if (ChoiceOf(profile) == null || !MainTaken(profile)) result.Add(new Entry { Id = 0, Name = null });
            foreach (var e in All()) if (!taken.Contains(e.Name)) result.Add(e);
            return result;
        }

        // The main output carries the cues of anybody in an audio cue mode who has not picked another device, so it is theirs.
        static bool MainTaken(YargProfile profile)
        {
            try
            {
                foreach (var p in YARG.Player.PlayerContainer.Players)
                {
                    if (p == null || p.Profile == null || p.Profile.IsBot || p.Profile.Id == profile.Id) continue;
                    if (ChoiceOf(p.Profile) == null && AccessSettings.For(p.Profile).AudioOn) return true;
                }
            }
            catch (Exception ex) { ModLog.Warn("CueDevices.MainTaken", ex); }
            return false;
        }

        public static void Choose(YargProfile profile, string deviceName)
        {
            if (profile == null) return;
            if (deviceName == null) _choice.Remove(profile.Id); else _choice[profile.Id] = deviceName;
        }

        // The BASS device a profile's layer plays on, 0 for the main output (also when the pick is gone). Opens the device.
        public static int DeviceFor(YargProfile profile)
        {
            string name = ChoiceOf(profile);
            if (name == null) return 0;
            try
            {
                foreach (var e in All())
                {
                    if (!string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!Bass.Init(e.Id, 44100, DeviceInitFlags.Default | DeviceInitFlags.Latency, IntPtr.Zero) && Bass.LastError != Errors.Already)
                    {
                        MelonLogger.Msg("CueDevices: could not open " + name + ": " + Bass.LastError);
                        return 0;
                    }
                    return e.Id;
                }
                MelonLogger.Msg("CueDevices: " + name + " is not there, the cues play on the main output");
            }
            catch (Exception ex) { ModLog.Warn("CueDevices.DeviceFor", ex); }
            return 0;
        }

        public static string NameOf(YargProfile profile)
        {
            return ChoiceOf(profile) ?? Loc.T("Main output");
        }
    }
}
