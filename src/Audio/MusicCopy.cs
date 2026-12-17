using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using ManagedBass;
using MelonLoader;

namespace YargAccess.Audio
{
    // Plays what YARG's song stream plays on every other device that has a player on it, so everybody in the session hears the song, the
    // crowd stem and the rest of the mix, each on their own output (see ACCESSIBILITY-PRESETS-DESIGN.md, "What each device plays").
    //
    // How: YARG plays the song through one tempo stream (BassStemMixer._tempoStreamHandle, reached through GameManager._mixer). A DSP on
    // that stream sees every block it plays, after YARG's speed change and only while it is not paused, and puts it into a push stream on
    // each other device. The devices are those of the cue layers (CueLayer.Device), plus the one named in the test file
    // UserData\YargAccessDeviceTest.txt when that exists: its first line is part of a device name and its second an optional delay in
    // milliseconds for that copy. With the file empty the log only lists the output devices.
    public static class MusicCopy
    {
        sealed class Copy
        {
            public int Device;
            public int Push;
            public double DelayMs;
            public int BytesPerMs;
            public int FrameBytes;
            public double FirstBuffered = -1;
        }

        static int _tempo, _dsp;
        static DSPProcedure _proc;
        static Copy[] _copies = new Copy[0];
        static string _key = "";
        static string _failedFor;
        static int _lastLog = -100000;
        static double _lastPos = -1;

        static int _fileChecked = -100000;
        static string _fileName = "";
        static double _delayMs;
        static string _loggedList;

        static string FilePath
        {
            get
            {
                string root = Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "";
                return Path.Combine(Path.Combine(root, "UserData"), "YargAccessDeviceTest.txt");
            }
        }

        // The test file: the device name asked for ("" for no file) and the delay. Read at most once a second.
        static string Wanted()
        {
            int now = Environment.TickCount;
            if (now - _fileChecked < 1000) return _fileName;
            _fileChecked = now;
            try
            {
                _fileName = "";
                _delayMs = 0;
                if (File.Exists(FilePath))
                {
                    bool first = true;
                    foreach (var line in File.ReadAllLines(FilePath))
                    {
                        string t = line.Trim();
                        if (t.Length == 0) continue;
                        if (first) { _fileName = t; first = false; continue; }
                        double ms;
                        if (double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ms) && ms >= 0 && ms <= 500) _delayMs = ms;
                        break;
                    }
                    // An empty file still counts as asking: it only lists the devices.
                    if (_fileName == "") _fileName = "?";
                }
            }
            catch { _fileName = ""; }
            return _fileName;
        }

        // For the test: the device named in the file (opened if need be), for a layer that is to play there; 0 when the test is off or the
        // device is not found.
        public static int TestDevice()
        {
            try
            {
                string want = Wanted();
                if (want == "" || want == "?") return 0;
                int dev = FindDevice(want);
                if (dev < 0) return 0;
                if (!CueDevices.Open(dev)) return 0;
                return dev;
            }
            catch (Exception ex) { ModLog.Warn("MusicCopy.TestDevice", ex); return 0; }
        }

        // Called every frame in a song, from the main thread.
        // The song has handed off to the score screen or the menu: the copy stays off for this GameManager, which lives on a moment
        // while the next scene loads.
        static object _endedFor;
        public static bool Ended { get { return _endedFor != null && ReferenceEquals(_endedFor, GameplayContext.Manager); } }

        public static void End()
        {
            _endedFor = GameplayContext.Manager;
            Stop();
        }

        public static void Tick()
        {
            try
            {
                if (Ended) { if (_copies.Length > 0) Stop(); return; }
                string want = Wanted();
                if (want != "") ListDevices(want);

                var devices = new SortedDictionary<int, double>();
                foreach (var layer in CueLayer.All) if (layer.Device > 0) devices[layer.Device] = 0;
                if (want != "" && want != "?")
                {
                    int dev = FindDevice(want);
                    if (dev > 0) devices[dev] = _delayMs;
                }
                if (devices.Count == 0) { if (_copies.Length > 0) Stop(); return; }

                int tempo = TempoHandle();
                if (tempo == 0) return;
                string key = tempo + ":";
                foreach (var kv in devices) key += kv.Key + "/" + kv.Value + ";";
                if (key != _key)
                {
                    Stop();
                    if (_failedFor == key) return;
                    Start(tempo, devices);
                    if (_copies.Length == 0) { _failedFor = key; return; }
                    _key = key;
                }
                if (_copies.Length > 0) Follow();
            }
            catch (Exception ex) { ModLog.Warn("MusicCopy.Tick", ex); Stop(); }
        }

        // The song is over (or the scene changed): let go of the copies.
        public static void Stop()
        {
            var copies = _copies;
            _copies = new Copy[0];
            try
            {
                if (_dsp != 0 && _tempo != 0) Bass.ChannelRemoveDSP(_tempo, _dsp);
                foreach (var c in copies) if (c.Push != 0) Bass.StreamFree(c.Push);
            }
            catch { }
            _dsp = 0; _tempo = 0; _proc = null; _lastPos = -1; _key = "";
        }

        static int TempoHandle()
        {
            var gm = GameplayContext.Manager;
            if (gm == null) return 0;
            var mixerField = AccessTools.Field(gm.GetType(), "_mixer");
            var mixer = mixerField != null ? mixerField.GetValue(gm) : null;
            if (mixer == null) return 0;
            var f = AccessTools.Field(mixer.GetType(), "_tempoStreamHandle");
            if (f == null) return 0;
            return (int) f.GetValue(mixer);
        }

        // Logs every output device once per change of the file's line, so the name can be picked.
        static void ListDevices(string want)
        {
            if (_loggedList == want) return;
            _loggedList = want;
            var sb = new System.Text.StringBuilder("MusicCopy: output devices:");
            DeviceInfo info;
            for (int i = 1; Bass.GetDeviceInfo(i, out info); i++)
            {
                if (!info.IsEnabled || info.IsLoopback) continue;
                sb.Append("\n  ").Append(i).Append(": ").Append(info.Name);
            }
            MelonLogger.Msg(sb.ToString());
        }

        static int FindDevice(string part)
        {
            DeviceInfo info;
            for (int i = 1; Bass.GetDeviceInfo(i, out info); i++)
            {
                if (!info.IsEnabled || info.IsLoopback) continue;
                if (info.Name != null && info.Name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) return i;
            }
            return -1;
        }

        static void Start(int tempo, SortedDictionary<int, double> devices)
        {
            int previous = Bass.CurrentDevice;
            var made = new List<Copy>();
            try
            {
                var ci = Bass.ChannelGetInfo(tempo);
                if (ci.Frequency == 0) { MelonLogger.Msg("MusicCopy: no stream info: " + Bass.LastError); return; }
                bool isFloat = (ci.Flags & BassFlags.Float) != 0;

                foreach (var kv in devices)
                {
                    int dev = kv.Key;
                    if (!Bass.Init(dev, 44100, DeviceInitFlags.Default | DeviceInitFlags.Latency, IntPtr.Zero) && Bass.LastError != Errors.Already)
                    {
                        MelonLogger.Msg("MusicCopy: could not open device " + dev + ": " + Bass.LastError);
                        continue;
                    }
                    Bass.CurrentDevice = dev;
                    int push = Bass.CreateStream(ci.Frequency, ci.Channels, isFloat ? BassFlags.Float : BassFlags.Default, StreamProcedureType.Push);
                    if (push == 0) { MelonLogger.Msg("MusicCopy: could not make the copy for device " + dev + ": " + Bass.LastError); continue; }
                    var c = new Copy
                    {
                        Device = dev, Push = push, DelayMs = kv.Value,
                        BytesPerMs = Math.Max(1, ci.Frequency * ci.Channels * (isFloat ? 4 : 2) / 1000),
                        FrameBytes = ci.Channels * (isFloat ? 4 : 2)
                    };
                    Prefill(c);
                    Bass.ChannelPlay(push, false);
                    var bi = Bass.Info;
                    MelonLogger.Msg("MusicCopy: copying the song to device " + dev + ", " + ci.Frequency + " Hz, " + ci.Channels + " ch, "
                        + (isFloat ? "float" : "16 bit") + "; delayed by " + c.DelayMs + " ms; that device's latency is " + bi.Latency + " ms, its minimum buffer " + bi.MinBufferLength + " ms");
                    made.Add(c);
                }
                if (made.Count == 0) return;

                _copies = made.ToArray();
                _tempo = tempo;
                _proc = (h, channel, buffer, length, user) =>
                {
                    var list = _copies;
                    if (length <= 0) return;
                    for (int i = 0; i < list.Length; i++) { int p = list[i].Push; if (p != 0) Bass.StreamPutData(p, buffer, length); }
                };
                // The DSP runs on BASS's thread, on the device of the stream it is set on (the main output).
                if (previous > 0) Bass.CurrentDevice = previous;
                _dsp = Bass.ChannelSetDSP(tempo, _proc, IntPtr.Zero, 0);
                if (_dsp == 0) { MelonLogger.Msg("MusicCopy: could not hook the song stream: " + Bass.LastError); Stop(); }
            }
            finally
            {
                if (previous > 0) Bass.CurrentDevice = previous;
            }
        }

        // Puts a copy's delay in as silence ahead of the song, so it plays that much later than it would.
        static void Prefill(Copy c)
        {
            if (c.DelayMs <= 0 || c.Push == 0) return;
            long frames = (long) Math.Round(c.DelayMs / 1000.0 * (c.BytesPerMs * 1000.0 / c.FrameBytes));
            int bytes = (int) (frames * c.FrameBytes);
            if (bytes > 0) Bass.StreamPutData(c.Push, new byte[bytes], bytes);
        }

        // While copying: keeps each copy's volume with the song's, restarts them when the song jumps back, and logs.
        static void Follow()
        {
            var copies = _copies;
            float volume;
            bool haveVolume = Bass.ChannelGetAttribute(_tempo, ChannelAttribute.Volume, out volume);
            if (haveVolume) foreach (var c in copies) Bass.ChannelSetAttribute(c.Push, ChannelAttribute.Volume, volume);

            double pos = Bass.ChannelBytes2Seconds(_tempo, Bass.ChannelGetPosition(_tempo));
            if (_lastPos >= 0 && pos < _lastPos - 0.5)
            {
                // A restart or a seek back: what is waiting in the copies is from the wrong place.
                foreach (var c in copies)
                {
                    Bass.ChannelSetPosition(c.Push, 0);
                    Prefill(c);
                    Bass.ChannelPlay(c.Push, false);
                }
                MelonLogger.Msg("MusicCopy: the song jumped back to " + Math.Round(pos, 1) + " s, the copies were cleared");
            }
            _lastPos = pos;

            int now = Environment.TickCount;
            if (now - _lastLog < 5000) return;
            _lastLog = now;
            foreach (var c in copies)
            {
                int queued = Bass.ChannelGetData(c.Push, IntPtr.Zero, (int) DataFlags.Available);
                double ms = queued > 0 ? queued / (double) c.BytesPerMs : 0;
                if (c.FirstBuffered < 0) c.FirstBuffered = ms;
                MelonLogger.Msg("MusicCopy: device " + c.Device + ", song at " + Math.Round(pos, 1) + " s, the copy has " + Math.Round(ms) + " ms waiting"
                    + " (" + (ms - c.FirstBuffered >= 0 ? "+" : "") + Math.Round(ms - c.FirstBuffered) + " since the first reading), "
                    + (Bass.ChannelIsActive(c.Push) == PlaybackState.Playing ? "playing" : "not playing"));
            }
        }
    }
}
