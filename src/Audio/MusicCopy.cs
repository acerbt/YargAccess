using System;
using System.IO;
using System.Threading;
using HarmonyLib;
using ManagedBass;
using MelonLoader;

namespace YargAccess.Audio
{
    // A SPIKE, off unless the file UserData\YargAccessDeviceTest.txt exists. Its first line is part of the name of an output device.
    // While it exists, in a song, what YARG's song stream plays is also played on that device, so we can hear and measure whether a
    // copy of the music stays in step with the main output (see ACCESSIBILITY-PRESETS-DESIGN.md, "What each device plays").
    //
    // How: YARG plays the song through one tempo stream (BassStemMixer._tempoStreamHandle, reached through GameManager._mixer). A DSP
    // on that stream sees every block it plays, after YARG's speed change and while it is not paused, and puts it into a push stream
    // on the other device. Every 5 seconds the log says how far behind the copy runs (the data waiting in the push stream) and the
    // device's own latency, so a copy that drifts shows as that number growing or shrinking.
    public static class MusicCopy
    {
        static int _tempo, _push, _dsp, _device = -1;
        static DSPProcedure _proc;
        static string _name = "";
        static string _failedFor;
        static int _fileChecked = -100000;
        static string _fileName = "";
        static double _delayMs;
        static int _frameBytes = 8;
        static string _loggedList;
        static int _bytesPerMs;
        static int _lastLog = -100000;
        static double _lastPos = -1;
        static double _firstBuffered = -1;

        static string FilePath
        {
            get
            {
                string root = Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "";
                return Path.Combine(Path.Combine(root, "UserData"), "YargAccessDeviceTest.txt");
            }
        }

        // The device name asked for, "" for none. Read at most once a second.
        static string Wanted()
        {
            int now = Environment.TickCount;
            if (now - _fileChecked < 1000) return _fileName;
            _fileChecked = now;
            try
            {
                _fileName = "";
                if (File.Exists(FilePath))
                {
                    // The first line names the device; the next is how many milliseconds to delay the copy (a number, may have decimals).
                    _delayMs = 0;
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

        // Called every frame in a song, from the main thread.
        public static void Tick()
        {
            try
            {
                string want = Wanted();
                if (want == "") { if (_push != 0) Stop(); return; }
                ListDevices(want);
                if (want == "?") return;

                int tempo = TempoHandle();
                if (tempo == 0) return;
                if (tempo != _tempo || want != _name)
                {
                    Stop();
                    if (_failedFor == want + "|" + tempo) return;
                    Start(tempo, want);
                    if (_push == 0) { _failedFor = want + "|" + tempo; return; }
                }
                if (_push == 0) return;
                Follow();
            }
            catch (Exception ex) { ModLog.Warn("MusicCopy.Tick", ex); Stop(); }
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
                if (!Bass.Init(dev, 44100, DeviceInitFlags.Default | DeviceInitFlags.Latency, IntPtr.Zero) && Bass.LastError != Errors.Already) return 0;
                return dev;
            }
            catch (Exception ex) { ModLog.Warn("MusicCopy.TestDevice", ex); return 0; }
        }

        // The song is over (or the scene changed): let go of the copy.
        public static void Stop()
        {
            try
            {
                if (_dsp != 0 && _tempo != 0) Bass.ChannelRemoveDSP(_tempo, _dsp);
                if (_push != 0) Bass.StreamFree(_push);
            }
            catch { }
            _dsp = 0; _push = 0; _tempo = 0; _proc = null; _lastPos = -1; _firstBuffered = -1;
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

        static void Start(int tempo, string name)
        {
            int dev = FindDevice(name);
            if (dev < 0) { MelonLogger.Msg("MusicCopy: no output device with \"" + name + "\" in its name"); return; }

            int previous = Bass.CurrentDevice;
            try
            {
                if (!Bass.Init(dev, 44100, DeviceInitFlags.Default | DeviceInitFlags.Latency, IntPtr.Zero) && Bass.LastError != Errors.Already)
                {
                    MelonLogger.Msg("MusicCopy: could not open the device: " + Bass.LastError);
                    return;
                }
                Bass.CurrentDevice = dev;

                var ci = Bass.ChannelGetInfo(tempo);
                if (ci.Frequency == 0) { MelonLogger.Msg("MusicCopy: no stream info: " + Bass.LastError); return; }
                bool isFloat = (ci.Flags & BassFlags.Float) != 0;
                int push = Bass.CreateStream(ci.Frequency, ci.Channels, isFloat ? BassFlags.Float : BassFlags.Default, StreamProcedureType.Push);
                if (push == 0) { MelonLogger.Msg("MusicCopy: could not make the copy: " + Bass.LastError); return; }

                _bytesPerMs = Math.Max(1, ci.Frequency * ci.Channels * (isFloat ? 4 : 2) / 1000);
                _frameBytes = ci.Channels * (isFloat ? 4 : 2);
                _push = push;
                _tempo = tempo;
                _name = name;
                _device = dev;
                _proc = (h, channel, buffer, length, user) =>
                {
                    int p = _push;
                    if (p != 0 && length > 0) Bass.StreamPutData(p, buffer, length);
                };
                // The DSP runs on BASS's thread, on the device of the stream it is set on (the main output).
                Bass.CurrentDevice = previous > 0 ? previous : Bass.CurrentDevice;
                _dsp = Bass.ChannelSetDSP(tempo, _proc, IntPtr.Zero, 0);
                if (_dsp == 0) { MelonLogger.Msg("MusicCopy: could not hook the song stream: " + Bass.LastError); Stop(); return; }

                Bass.CurrentDevice = dev;
                Prefill();
                Bass.ChannelPlay(push, false);
                var bi = Bass.Info;
                MelonLogger.Msg("MusicCopy: copying the song to device " + dev + ", " + ci.Frequency + " Hz, " + ci.Channels + " ch, "
                    + (isFloat ? "float" : "16 bit") + "; delayed by " + _delayMs + " ms; that device's latency is " + bi.Latency + " ms, its minimum buffer " + bi.MinBufferLength + " ms");
            }
            finally
            {
                if (previous > 0) Bass.CurrentDevice = previous;
            }
        }

        // Puts the delay from the file into the copy as silence ahead of the song, so it plays that much later than it would.
        static void Prefill()
        {
            if (_delayMs <= 0 || _push == 0) return;
            long frames = (long) Math.Round(_delayMs / 1000.0 * (_bytesPerMs * 1000.0 / _frameBytes));
            int bytes = (int) (frames * _frameBytes);
            if (bytes > 0) Bass.StreamPutData(_push, new byte[bytes], bytes);
        }

        // While copying: keeps the copy's volume with the song's, restarts it when the song jumps back, and logs.
        static void Follow()
        {
            float volume;
            if (Bass.ChannelGetAttribute(_tempo, ChannelAttribute.Volume, out volume)) Bass.ChannelSetAttribute(_push, ChannelAttribute.Volume, volume);

            double pos = Bass.ChannelBytes2Seconds(_tempo, Bass.ChannelGetPosition(_tempo));
            if (_lastPos >= 0 && pos < _lastPos - 0.5)
            {
                // A restart or a seek back: what is waiting in the copy is from the wrong place.
                Bass.ChannelSetPosition(_push, 0);
                Prefill();
                Bass.ChannelPlay(_push, false);
                MelonLogger.Msg("MusicCopy: the song jumped back to " + Math.Round(pos, 1) + " s, the copy was cleared");
            }
            _lastPos = pos;

            int now = Environment.TickCount;
            if (now - _lastLog < 5000) return;
            _lastLog = now;
            int queued = Bass.ChannelGetData(_push, IntPtr.Zero, (int) DataFlags.Available);
            double ms = queued > 0 ? queued / (double) _bytesPerMs : 0;
            if (_firstBuffered < 0) _firstBuffered = ms;
            MelonLogger.Msg("MusicCopy: song at " + Math.Round(pos, 1) + " s, the copy has " + Math.Round(ms) + " ms waiting"
                + " (" + (ms - _firstBuffered >= 0 ? "+" : "") + Math.Round(ms - _firstBuffered) + " since the first reading), "
                + (Bass.ChannelIsActive(_push) == PlaybackState.Playing ? "playing" : "not playing"));
        }
    }
}
