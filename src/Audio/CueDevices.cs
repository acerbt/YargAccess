using System;
using System.Collections.Generic;
using ManagedBass;
using MelonLoader;
using YARG.Core.Game;

namespace YargAccess.Audio
{
    // Which output device each player's cues play on. Every player in an audio cue mode has a device of their own, and no two share one,
    // the main output (the one YARG plays on) included. A player picks on their difficulty screen (Cue Output); what they have not picked
    // is worked out in the order of the players: the first without a pick of their own takes the main output if it is free, and any
    // other is left with no device, which is shown as "Please select a device, or use Visible Cues" until they choose. The picks are not
    // part of a preset (a device is hardware on this computer) and are kept in memory for the session. See
    // ACCESSIBILITY-PRESETS-DESIGN.md, "Output devices and claims".
    public static class CueDevices
    {
        public enum Kind { Main, Device, Unset }

        public struct Assignment
        {
            public Kind Kind;
            public string Name;   // the device's name when Kind is Device
        }

        public sealed class Entry
        {
            public int Id;        // the BASS device number, 0 for the main output
            public string Name;   // as Windows names it, null for the main output
        }

        // What each player picked: a device name, "" for the main output. A player who has picked nothing has no entry.
        static readonly Dictionary<Guid, string> _choice = new Dictionary<Guid, string>();

        // Forgets every pick, so the next song starts with nobody holding a device. Called when a song ends for any reason.
        public static void Reset() { _choice.Clear(); }

        public static void Choose(YargProfile profile, string deviceName)
        {
            if (profile == null) return;
            _choice[profile.Id] = deviceName ?? "";
            // The device is ready for the song's sounds before the song starts.
            try { int id = DeviceFor(profile); if (id > 0) SfxMirror.Prepare(id); }
            catch (Exception ex) { ModLog.Warn("CueDevices.Choose", ex); }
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

        // The name of the Windows output the main output really is: YARG's device, or when that is BASS's "Default", the one Windows
        // has as its default. Null when it cannot be told. That endpoint is the main output, so it is never offered as a device of its own.
        static string MainName()
        {
            try
            {
                int dev = Bass.CurrentDevice;
                DeviceInfo info;
                if (dev < 0 || !Bass.GetDeviceInfo(dev, out info)) return null;
                if (!string.Equals(info.Name, "Default", StringComparison.OrdinalIgnoreCase)) return info.Name;
                for (int i = 1; Bass.GetDeviceInfo(i, out info); i++)
                    if (info.IsDefault && !string.Equals(info.Name, "Default", StringComparison.OrdinalIgnoreCase)) return info.Name;
            }
            catch (Exception ex) { ModLog.Warn("CueDevices.MainName", ex); }
            return null;
        }

        // Opens a BASS device without changing the device this thread is on. Bass.Init makes the device it opens the current one, and
        // everything loaded afterwards with no device given (YARG's own sounds, the main layer's cues) would land on it.
        public static bool Open(int id)
        {
            int previous = Bass.CurrentDevice;
            try
            {
                return Bass.Init(id, 44100, DeviceInitFlags.Default | DeviceInitFlags.Latency, IntPtr.Zero) || Bass.LastError == Errors.Already;
            }
            finally { if (previous > 0 && Bass.CurrentDevice != previous) Bass.CurrentDevice = previous; }
        }

        static bool Exists(string name)
        {
            foreach (var e in All()) if (string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // The assignment of every human player in an audio cue mode, in the order of the players.
        static Dictionary<Guid, Assignment> Assignments()
        {
            var result = new Dictionary<Guid, Assignment>();
            try
            {
                var players = new List<YargProfile>();
                foreach (var p in YARG.Player.PlayerContainer.Players)
                    if (p != null && p.Profile != null && !p.Profile.IsBot && AccessSettings.For(p.Profile).AudioOn) players.Add(p.Profile);

                var held = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                bool mainHeld = false;
                string mainName = MainName();

                // Their own picks first: a device that is not there, or is already held, leaves the player with none.
                foreach (var pr in players)
                {
                    string pick;
                    if (!_choice.TryGetValue(pr.Id, out pick)) continue;
                    // The endpoint the main output is on is the main output.
                    if (pick != "" && mainName != null && string.Equals(pick, mainName, StringComparison.OrdinalIgnoreCase)) pick = "";
                    if (pick == "")
                    {
                        if (mainHeld) { result[pr.Id] = new Assignment { Kind = Kind.Unset }; continue; }
                        mainHeld = true;
                        result[pr.Id] = new Assignment { Kind = Kind.Main };
                    }
                    else if (held.Contains(pick) || !Exists(pick)) result[pr.Id] = new Assignment { Kind = Kind.Unset };
                    else
                    {
                        held.Add(pick);
                        result[pr.Id] = new Assignment { Kind = Kind.Device, Name = pick };
                    }
                }
                // Then the main output to the first player without a pick; the rest have none.
                foreach (var pr in players)
                {
                    if (result.ContainsKey(pr.Id)) continue;
                    if (!mainHeld) { mainHeld = true; result[pr.Id] = new Assignment { Kind = Kind.Main }; }
                    else result[pr.Id] = new Assignment { Kind = Kind.Unset };
                }
            }
            catch (Exception ex) { ModLog.Warn("CueDevices.Assignments", ex); }
            return result;
        }

        public static Assignment Of(YargProfile profile)
        {
            Assignment a;
            if (profile != null && Assignments().TryGetValue(profile.Id, out a)) return a;
            // Not in an audio cue mode (Visible Cues, a bot): no device.
            return new Assignment { Kind = Kind.Unset };
        }

        // What this player can pick: the main output unless another player holds it, then every device no other player holds. The
        // one they are on now is always in the list.
        public static List<Entry> Available(YargProfile profile)
        {
            var result = new List<Entry>();
            var all = Assignments();
            bool mainHeld = false;
            var held = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in all)
            {
                if (profile != null && kv.Key == profile.Id) continue;
                if (kv.Value.Kind == Kind.Main) mainHeld = true;
                else if (kv.Value.Kind == Kind.Device) held.Add(kv.Value.Name);
            }
            if (!mainHeld) result.Add(new Entry { Id = 0, Name = null });
            // The endpoint Main is on is Main's: it is not listed again as a device (whether or not somebody holds Main).
            string mainName = MainName();
            foreach (var e in All())
            {
                if (held.Contains(e.Name)) continue;
                if (mainName != null && string.Equals(e.Name, mainName, StringComparison.OrdinalIgnoreCase)) continue;
                result.Add(e);
            }
            return result;
        }

        // Is this entry the one the player is on now?
        public static bool IsCurrent(YargProfile profile, Entry entry)
        {
            var a = Of(profile);
            if (a.Kind == Kind.Main) return entry.Name == null;
            return a.Kind == Kind.Device && string.Equals(entry.Name, a.Name, StringComparison.OrdinalIgnoreCase);
        }

        public static string NameOf(YargProfile profile)
        {
            var a = Of(profile);
            if (a.Kind == Kind.Main) return Loc.T("Main output");
            if (a.Kind == Kind.Device) return a.Name;
            return Loc.T("Please select a device, or use Visible Cues");
        }

        // The BASS device a profile's layer plays on: 0 for the main output, -1 when the player has no device (they get no layer).
        // Opens the device.
        public static int DeviceFor(YargProfile profile)
        {
            var a = Of(profile);
            if (a.Kind == Kind.Main) return 0;
            if (a.Kind == Kind.Unset) return -1;
            try
            {
                foreach (var e in All())
                {
                    if (!string.Equals(e.Name, a.Name, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!Open(e.Id))
                    {
                        MelonLogger.Msg("CueDevices: could not open " + a.Name + ": " + Bass.LastError);
                        return -1;
                    }
                    return e.Id;
                }
            }
            catch (Exception ex) { ModLog.Warn("CueDevices.DeviceFor", ex); }
            return -1;
        }
    }
}
