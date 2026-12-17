using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using ManagedBass;
using MelonLoader;

namespace YargAccess
{
    // A test of speech through Prism (https://github.com/ethindp/prism) for the planned in-game speech through SAPI: render one line with
    // SAPI to audio (speak_to_memory) and play it on a chosen output device through BASS. Nothing here is used by the game; it only runs
    // when UserData\YargAccessSpeechTest.txt exists, and again each time that file is saved. prism.dll goes next to YARG.exe.
    //
    // The file's lines, each optional (an empty line keeps the default):
    //   1  part of the name of the output device to play on (empty: the one YARG plays on; "?" only lists the devices in the log)
    //   2  the text to speak (default "Star power ready")
    //   3  the voice number from the list in the log
    //   4  rate, 0 to 1 (0.5 is normal)
    //   5  pitch, 0 to 1 (0.5 is normal)
    //   6  volume, 0 to 1
    // The log says how long the first audio took to arrive and how long the line is, which is what decides whether this can carry
    // in-song speech. See ACCESSIBILITY-PRESETS-DESIGN.md, "In-game speech through SAPI".
    public static class PrismSpike
    {
        const string DllName = "prism.dll";
        const ulong SapiId = 0x1D6DF72422CEEE66UL;
        const ulong OneCoreId = 0x6797D32F0D994CB4UL;

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryW(string path);
        [DllImport("kernel32", CharSet = CharSet.Ansi, ExactSpelling = true)] static extern IntPtr GetProcAddress(IntPtr lib, string name);

        [StructLayout(LayoutKind.Sequential)]
        struct PrismConfig
        {
            public byte Version;
            public IntPtr Registry;
            public IntPtr AvailabilityCallback;
            public IntPtr AvailabilityUserdata;
            public uint PollIntervalMs;
            public uint DebounceSamples;
            public uint BackoffMaxMs;
            public byte AutoPowerManage;
            public IntPtr BaselineCallback;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr InitFn(ref PrismConfig cfg);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void PtrFn(IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr CreateFn(IntPtr ctx, ulong id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int BackendFn(IntPtr backend);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate ulong FeaturesFn(IntPtr backend);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FloatFn(IntPtr backend, float value);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int CountFn(IntPtr backend, out UIntPtr count);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NameFn(IntPtr backend, UIntPtr id, out IntPtr name);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SetVoiceFn(IntPtr backend, UIntPtr id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr ErrorFn(int error);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void AudioCallback(IntPtr userdata, IntPtr samples, UIntPtr count, UIntPtr channels, UIntPtr rate);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SpeakToMemoryFn(IntPtr backend, IntPtr utf8, AudioCallback callback, IntPtr userdata);

        static IntPtr _lib;
        static bool _tried;
        static InitFn _init;
        static PtrFn _shutdown, _free;
        static CreateFn _create;
        static BackendFn _initialize;
        static FeaturesFn _features;
        static FloatFn _setVolume, _setRate, _setPitch;
        static CountFn _countVoices;
        static NameFn _voiceName;
        static SetVoiceFn _setVoice;
        static ErrorFn _errorString;
        static SpeakToMemoryFn _speakToMemory;
        static AudioCallback _callback;   // kept in a field so it is not collected while Prism holds it

        sealed class Job
        {
            public Stopwatch Clock = Stopwatch.StartNew();
            public int Device;            // the BASS device to play on
            public int Stream;
            public bool Started;
            public long FirstMs = -1, LastMs;
            public long Samples;
            public int Rate, Channels;
        }
        static Job _job;

        static string _stamp = "";
        static long _checkedAt;
        static readonly Stopwatch _clock = Stopwatch.StartNew();
        static int _running;

        static string FilePath
        {
            get { return Path.Combine(Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "", "UserData", "YargAccessSpeechTest.txt"); }
        }

        // Called from the main thread every frame; cheap.
        public static void Tick()
        {
            try
            {
                long now = _clock.ElapsedMilliseconds;
                if (now - _checkedAt < 1000) return;
                _checkedAt = now;
                string path = FilePath;
                if (!File.Exists(path)) { _stamp = ""; return; }
                string stamp = File.GetLastWriteTimeUtc(path).Ticks.ToString();
                if (stamp == _stamp || Interlocked.CompareExchange(ref _running, 1, 0) != 0) return;
                _stamp = stamp;
                var lines = File.ReadAllLines(path);
                int mainDevice = Bass.CurrentDevice;   // the main thread is on the device YARG plays on
                var t = new Thread(() => { try { Run(lines, mainDevice); } finally { Interlocked.Exchange(ref _running, 0); } });
                t.IsBackground = true;
                t.Start();
            }
            catch (Exception ex) { ModLog.Warn("PrismSpike.Tick", ex); }
        }

        static string Line(string[] lines, int i) { return i < lines.Length ? lines[i].Trim() : ""; }

        static T Get<T>(string name) where T : class
        {
            IntPtr p = GetProcAddress(_lib, name);
            if (p == IntPtr.Zero) { MelonLogger.Msg("SpeechSpike: " + DllName + " has no " + name); return null; }
            return Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T;
        }

        static bool Load()
        {
            if (_tried) return _speakToMemory != null;
            _tried = true;
            string path = Path.Combine(Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "", DllName);
            if (!File.Exists(path)) { MelonLogger.Msg("SpeechSpike: " + DllName + " not found next to YARG.exe (" + path + ")"); return false; }
            _lib = LoadLibraryW(path);
            if (_lib == IntPtr.Zero) { MelonLogger.Msg("SpeechSpike: could not load " + DllName + ", Windows error " + Marshal.GetLastWin32Error()); return false; }
            _init = Get<InitFn>("prism_init");
            _shutdown = Get<PtrFn>("prism_shutdown");
            _free = Get<PtrFn>("prism_backend_free");
            _create = Get<CreateFn>("prism_registry_create");
            _initialize = Get<BackendFn>("prism_backend_initialize");
            _features = Get<FeaturesFn>("prism_backend_get_features");
            _setVolume = Get<FloatFn>("prism_backend_set_volume");
            _setRate = Get<FloatFn>("prism_backend_set_rate");
            _setPitch = Get<FloatFn>("prism_backend_set_pitch");
            _countVoices = Get<CountFn>("prism_backend_count_voices");
            _voiceName = Get<NameFn>("prism_backend_get_voice_name");
            _setVoice = Get<SetVoiceFn>("prism_backend_set_voice");
            _errorString = Get<ErrorFn>("prism_error_string");
            _speakToMemory = Get<SpeakToMemoryFn>("prism_backend_speak_to_memory");
            if (_init == null || _create == null || _initialize == null || _speakToMemory == null)
            {
                MelonLogger.Msg("SpeechSpike: " + DllName + " is missing functions this test needs");
                _speakToMemory = null;
                return false;
            }
            _callback = OnAudio;
            MelonLogger.Msg("SpeechSpike: " + DllName + " loaded");
            return true;
        }

        static string Err(int code)
        {
            try { if (_errorString != null) { var p = _errorString(code); if (p != IntPtr.Zero) return code + " " + Marshal.PtrToStringAnsi(p); } } catch { }
            return code.ToString();
        }

        static int FindDevice(string part)
        {
            DeviceInfo info;
            for (int i = 1; Bass.GetDeviceInfo(i, out info); i++)
            {
                if (!info.IsEnabled || info.IsLoopback || info.Name == null) continue;
                if (string.Equals(info.Name, "Default", StringComparison.OrdinalIgnoreCase)) continue;
                if (info.Name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) return i;
            }
            return -1;
        }

        static void Run(string[] lines, int mainDevice)
        {
            IntPtr ctx = IntPtr.Zero, backend = IntPtr.Zero, text = IntPtr.Zero;
            try
            {
                if (!Load()) return;

                string devicePart = Line(lines, 0);
                if (devicePart == "?")
                {
                    var sb = new StringBuilder("SpeechSpike: output devices:");
                    DeviceInfo di;
                    for (int i = 1; Bass.GetDeviceInfo(i, out di); i++) if (di.IsEnabled && !di.IsLoopback) sb.Append("\n  ").Append(i).Append(": ").Append(di.Name);
                    MelonLogger.Msg(sb.ToString());
                    return;
                }
                int device = mainDevice;
                if (devicePart != "")
                {
                    int found = FindDevice(devicePart);
                    if (found < 0) { MelonLogger.Msg("SpeechSpike: no output device with \"" + devicePart + "\" in its name"); return; }
                    if (!YargAccess.Audio.CueDevices.Open(found)) { MelonLogger.Msg("SpeechSpike: could not open device " + found + ": " + Bass.LastError); return; }
                    device = found;
                }

                // Zero in the optional fields selects Prism's defaults, and with no availability callback it starts no background thread.
                var cfg = new PrismConfig { Version = 4 };
                ctx = _init(ref cfg);
                if (ctx == IntPtr.Zero) { MelonLogger.Msg("SpeechSpike: prism_init failed"); return; }

                string name = "SAPI";
                backend = _create(ctx, SapiId);
                if (backend == IntPtr.Zero) { name = "OneCore"; backend = _create(ctx, OneCoreId); }
                if (backend == IntPtr.Zero) { MelonLogger.Msg("SpeechSpike: Prism could not create a SAPI or OneCore backend"); return; }
                int err = _initialize(backend);
                if (err != 0) { MelonLogger.Msg("SpeechSpike: " + name + " would not start: " + Err(err)); return; }
                ulong features = _features != null ? _features(backend) : 0;
                MelonLogger.Msg("SpeechSpike: " + name + " ready; speaks to memory: " + ((features & (1UL << 3)) != 0) + ", sets voice/rate/pitch/volume: "
                    + ((features & (1UL << 21)) != 0) + "/" + ((features & (1UL << 12)) != 0) + "/" + ((features & (1UL << 14)) != 0) + "/" + ((features & (1UL << 10)) != 0));

                if (_countVoices != null && _voiceName != null)
                {
                    UIntPtr count;
                    if (_countVoices(backend, out count) == 0)
                    {
                        var sb = new StringBuilder("SpeechSpike: " + (ulong) count + " voices:");
                        for (ulong v = 0; v < (ulong) count && v < 30; v++)
                        {
                            IntPtr n;
                            if (_voiceName(backend, (UIntPtr) v, out n) == 0 && n != IntPtr.Zero) sb.Append("\n  ").Append(v).Append(": ").Append(Marshal.PtrToStringAnsi(n));
                        }
                        MelonLogger.Msg(sb.ToString());
                    }
                }

                float f;
                if (Line(lines, 2) != "" && _setVoice != null)
                {
                    ulong v;
                    if (ulong.TryParse(Line(lines, 2), out v)) { int e = _setVoice(backend, (UIntPtr) v); if (e != 0) MelonLogger.Msg("SpeechSpike: voice " + v + ": " + Err(e)); }
                }
                if (Line(lines, 3) != "" && float.TryParse(Line(lines, 3), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f) && _setRate != null) _setRate(backend, f);
                if (Line(lines, 4) != "" && float.TryParse(Line(lines, 4), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f) && _setPitch != null) _setPitch(backend, f);
                if (Line(lines, 5) != "" && float.TryParse(Line(lines, 5), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f) && _setVolume != null) _setVolume(backend, f);

                string say = Line(lines, 1);
                if (say == "") say = "Star power ready";
                var bytes = Encoding.UTF8.GetBytes(say);
                text = Marshal.AllocHGlobal(bytes.Length + 1);
                Marshal.Copy(bytes, 0, text, bytes.Length);
                Marshal.WriteByte(text, bytes.Length, 0);

                var job = new Job { Device = device };
                _job = job;
                int result = _speakToMemory(backend, text, _callback, IntPtr.Zero);
                long returned = job.Clock.ElapsedMilliseconds;
                if (result != 0) { MelonLogger.Msg("SpeechSpike: speaking failed: " + Err(result)); return; }

                // The audio may arrive during the call or a little after it, on another thread: wait until it has stopped coming.
                while (job.Clock.ElapsedMilliseconds < 8000 && (job.FirstMs < 0 || job.Clock.ElapsedMilliseconds - job.LastMs < 300)) Thread.Sleep(20);

                if (job.FirstMs < 0) { MelonLogger.Msg("SpeechSpike: no audio came back for \"" + say + "\""); return; }
                double audioMs = job.Samples / (double) Math.Max(1, job.Channels) / Math.Max(1, job.Rate) * 1000.0;
                MelonLogger.Msg("SpeechSpike: \"" + say + "\": first audio after " + job.FirstMs + " ms, the call returned after " + returned + " ms, last audio at "
                    + job.LastMs + " ms; " + job.Samples + " samples at " + job.Rate + " Hz, " + job.Channels + " ch = " + (int) audioMs + " ms of speech, played on device " + device);
                Thread.Sleep((int) audioMs + 300);
            }
            catch (Exception ex) { ModLog.Warn("PrismSpike.Run", ex); }
            finally
            {
                var job = _job;
                _job = null;
                try { if (job != null && job.Stream != 0) Bass.StreamFree(job.Stream); } catch { }
                try { if (text != IntPtr.Zero) Marshal.FreeHGlobal(text); } catch { }
                try { if (backend != IntPtr.Zero && _free != null) _free(backend); } catch { }
                try { if (ctx != IntPtr.Zero && _shutdown != null) _shutdown(ctx); } catch { }
            }
        }

        // Prism calls this with the rendered audio, possibly from a thread of its own.
        static void OnAudio(IntPtr userdata, IntPtr samples, UIntPtr count, UIntPtr channels, UIntPtr rate)
        {
            var job = _job;
            if (job == null) return;
            try
            {
                long n = (long) (ulong) count;
                if (n <= 0 || samples == IntPtr.Zero) return;
                lock (job)
                {
                    long now = job.Clock.ElapsedMilliseconds;
                    if (job.FirstMs < 0)
                    {
                        job.FirstMs = now;
                        job.Rate = (int) (ulong) rate;
                        job.Channels = (int) (ulong) channels;
                        Bass.CurrentDevice = job.Device;
                        job.Stream = Bass.CreateStream(job.Rate, job.Channels, BassFlags.Float, StreamProcedureType.Push);
                        if (job.Stream == 0) MelonLogger.Msg("SpeechSpike: could not make the stream: " + Bass.LastError);
                    }
                    job.LastMs = now;
                    job.Samples += n;
                    if (job.Stream != 0)
                    {
                        Bass.StreamPutData(job.Stream, samples, (int) (n * 4));
                        if (!job.Started) { job.Started = true; Bass.ChannelPlay(job.Stream); }
                    }
                }
            }
            catch (Exception ex) { ModLog.Warn("PrismSpike.OnAudio", ex); }
        }
    }
}
