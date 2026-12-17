using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using ManagedBass;
using MelonLoader;

namespace YargAccess.Audio
{
    // A voice setting for SAPI speech: the voice by name ("default" is the system's own), and rate, pitch and volume from 0 to 1
    // (0.5 is normal for rate and pitch).
    public struct SapiConfig
    {
        public string Voice;
        public float Rate, Pitch, Volume;

        public SapiConfig(string voice, float rate, float pitch, float volume)
        {
            Voice = voice; Rate = rate; Pitch = pitch; Volume = volume;
        }

        public bool Same(SapiConfig o)
        {
            return Voice == o.Voice && Math.Abs(Rate - o.Rate) < 0.001f && Math.Abs(Pitch - o.Pitch) < 0.001f && Math.Abs(Volume - o.Volume) < 0.001f;
        }
    }

    // Speech the mod makes itself: Windows speech (SAPI) through Prism (https://github.com/ethindp/prism), rendered to audio and played
    // through BASS on a chosen output device. One speaker for each device, each with a thread of its own, so a line never holds up the
    // game and the backends (which are not thread safe) are never shared. prism.dll goes next to YARG.exe; without it Available is false
    // and the callers keep using the screen reader. It was made from a one-off test that was removed: a second Prism context that shut down crashed the game.
    public static class Sapi
    {
        const string DllName = "prism.dll";
        const ulong SapiId = 0x1D6DF72422CEEE66UL;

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
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FloatFn(IntPtr backend, float value);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int CountFn(IntPtr backend, out UIntPtr count);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NameFn(IntPtr backend, UIntPtr id, out IntPtr name);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SetVoiceFn(IntPtr backend, UIntPtr id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int GetVoiceFn(IntPtr backend, out UIntPtr id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr ErrorFn(int error);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void AudioCallback(IntPtr userdata, IntPtr samples, UIntPtr count, UIntPtr channels, UIntPtr rate);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SpeakFn(IntPtr backend, IntPtr utf8, [MarshalAs(UnmanagedType.I1)] bool interrupt);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SpeakToMemoryFn(IntPtr backend, IntPtr utf8, AudioCallback callback, IntPtr userdata);

        static readonly object _gate = new object();
        static bool _tried, _ok;
        static string _dllPath;
        static IntPtr _lib, _ctx;
        static InitFn _init;
        static CreateFn _create;
        static BackendFn _initialize;
        static PtrFn _free;
        static FloatFn _setVolume, _setRate, _setPitch;
        static CountFn _countVoices;
        static NameFn _voiceName;
        static SetVoiceFn _setVoice;
        static GetVoiceFn _getVoice;
        static ErrorFn _errorString;
        static SpeakToMemoryFn _speakToMemory;
        static SpeakFn _speak;       // Prism speaks the line itself, on the system's output: for the main output
        static BackendFn _stop;
        static AudioCallback _callback;   // kept in a field so it is not collected while Prism holds it

        static readonly Dictionary<int, Speaker> _speakers = new Dictionary<int, Speaker>();
        static readonly Dictionary<int, Speaker> _byId = new Dictionary<int, Speaker>();
        static int _nextId;
        static int _mainDevice;
        static List<string> _voices;

        // True when prism.dll loaded and has what is needed. Cheap after the first call. Call it from the main thread first, where
        // the game folder is known.
        public static bool Available
        {
            get
            {
                if (!_tried) Load();
                return _ok;
            }
        }

        static T Get<T>(string name, bool required) where T : class
        {
            IntPtr p = GetProcAddress(_lib, name);
            if (p == IntPtr.Zero)
            {
                if (required) MelonLogger.Msg("Sapi: " + DllName + " has no " + name);
                return null;
            }
            return Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T;
        }

        static void Load()
        {
            lock (_gate)
            {
                if (_tried) return;
                _tried = true;
                try
                {
                    _dllPath = Path.Combine(Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "", DllName);
                    if (!File.Exists(_dllPath)) { MelonLogger.Msg("Sapi: " + DllName + " not found next to YARG.exe, so speech stays with the screen reader"); return; }
                    _lib = LoadLibraryW(_dllPath);
                    if (_lib == IntPtr.Zero) { MelonLogger.Msg("Sapi: could not load " + DllName + ", Windows error " + Marshal.GetLastWin32Error()); return; }
                    _init = Get<InitFn>("prism_init", true);
                    _create = Get<CreateFn>("prism_registry_create", true);
                    _initialize = Get<BackendFn>("prism_backend_initialize", true);
                    _free = Get<PtrFn>("prism_backend_free", false);
                    _setVolume = Get<FloatFn>("prism_backend_set_volume", false);
                    _setRate = Get<FloatFn>("prism_backend_set_rate", false);
                    _setPitch = Get<FloatFn>("prism_backend_set_pitch", false);
                    _countVoices = Get<CountFn>("prism_backend_count_voices", false);
                    _voiceName = Get<NameFn>("prism_backend_get_voice_name", false);
                    _setVoice = Get<SetVoiceFn>("prism_backend_set_voice", false);
                    _getVoice = Get<GetVoiceFn>("prism_backend_get_voice", false);
                    _errorString = Get<ErrorFn>("prism_error_string", false);
                    _speakToMemory = Get<SpeakToMemoryFn>("prism_backend_speak_to_memory", true);
                    _speak = Get<SpeakFn>("prism_backend_speak", false);
                    _stop = Get<BackendFn>("prism_backend_stop", false);
                    if (_init == null || _create == null || _initialize == null || _speakToMemory == null)
                    {
                        MelonLogger.Msg("Sapi: " + DllName + " is missing functions it needs, so speech stays with the screen reader");
                        return;
                    }
                    // Zero in the optional fields selects Prism's defaults, and with no availability callback it starts no background thread.
                    var cfg = new PrismConfig { Version = 4 };
                    _ctx = _init(ref cfg);
                    if (_ctx == IntPtr.Zero) { MelonLogger.Msg("Sapi: prism_init failed"); return; }
                    _callback = OnAudio;
                    _ok = true;
                    MelonLogger.Msg("Sapi: " + DllName + " loaded");
                }
                catch (Exception ex) { ModLog.Warn("Sapi.Load", ex); _ok = false; }
            }
        }

        static string Err(int code)
        {
            try { if (_errorString != null) { var p = _errorString(code); if (p != IntPtr.Zero) return code + " " + Marshal.PtrToStringAnsi(p); } } catch { }
            return code.ToString();
        }

        // A SAPI backend, started; IntPtr.Zero when SAPI would not start.
        static IntPtr MakeBackend()
        {
            IntPtr backend = _create(_ctx, SapiId);
            if (backend == IntPtr.Zero) { MelonLogger.Msg("Sapi: Prism could not create a SAPI backend"); return IntPtr.Zero; }
            int err = _initialize(backend);
            if (err != 0)
            {
                MelonLogger.Msg("Sapi: SAPI would not start: " + Err(err));
                try { if (_free != null) _free(backend); } catch { }
                return IntPtr.Zero;
            }
            return backend;
        }

        // The number of the voice a fresh backend speaks with (the system's default), or -1 when Prism cannot say.
        static int CurrentVoice(IntPtr backend)
        {
            try
            {
                if (_getVoice == null) return -1;
                UIntPtr id;
                if (_getVoice(backend, out id) != 0) return -1;
                return (int) (ulong) id;
            }
            catch { return -1; }
        }

        static List<string> VoiceNamesOf(IntPtr backend)
        {
            var list = new List<string>();
            if (_countVoices == null || _voiceName == null) return list;
            UIntPtr count;
            if (_countVoices(backend, out count) != 0) return list;
            for (ulong v = 0; v < (ulong) count; v++)
            {
                IntPtr n;
                string name = null;
                if (_voiceName(backend, (UIntPtr) v, out n) == 0 && n != IntPtr.Zero) name = Marshal.PtrToStringAnsi(n);
                list.Add(name ?? "");
            }
            return list;
        }

        // The names of the installed voices, for the voice rows. Empty without prism.dll. Read once, on a thread of its own (SAPI is
        // started there as it is for speaking), and waited for up to three seconds.
        public static List<string> Voices()
        {
            if (_voices != null) return _voices;
            var found = new List<string>();
            try
            {
                if (Available)
                {
                    var t = new Thread(() =>
                    {
                        IntPtr backend = IntPtr.Zero;
                        try { backend = MakeBackend(); if (backend != IntPtr.Zero) found.AddRange(VoiceNamesOf(backend)); }
                        catch (Exception ex) { ModLog.Warn("Sapi.Voices", ex); }
                        finally { try { if (backend != IntPtr.Zero && _free != null) _free(backend); } catch { } }
                    });
                    t.IsBackground = true;
                    t.Start();
                    if (!t.Join(3000)) MelonLogger.Msg("Sapi: listing the voices took too long");
                }
            }
            catch (Exception ex) { ModLog.Warn("Sapi.Voices", ex); }
            _voices = found;
            MelonLogger.Msg("Sapi: " + found.Count + " voices");
            return _voices;
        }

        // Speaks a line on a BASS output device (0: the one YARG plays on). false when SAPI is not there, so the caller can use the
        // screen reader instead. interrupt: stop what this device is saying and drop what is waiting.
        public static bool Say(string text, bool interrupt, int device, SapiConfig config)
        {
            if (string.IsNullOrEmpty(text) || !Available) return false;
            try
            {
                // The main output (device 0): Prism speaks the line itself on the system's output, with no audio handed back, so
                // nothing of it can be trimmed. Another device: the line is rendered to audio and played there.
                bool direct = device <= 0 && _speak != null;
                if (!direct && _mainDevice <= 0) _mainDevice = Bass.CurrentDevice;   // the main thread is on the device YARG plays on
                int dev = direct ? -1 : (device > 0 ? device : _mainDevice);
                if (dev == 0) return false;
                Speaker sp;
                lock (_gate)
                {
                    if (!_speakers.TryGetValue(dev, out sp))
                    {
                        sp = new Speaker(dev, ++_nextId, direct);
                        _speakers[dev] = sp;
                        _byId[sp.Id] = sp;
                    }
                }
                if (sp.Broken) return false;
                sp.Enqueue(text, interrupt, config);
                return true;
            }
            catch (Exception ex) { ModLog.Warn("Sapi.Say", ex); return false; }
        }

        // Stops every speaker and drops what is waiting.
        public static void StopAll()
        {
            try
            {
                List<Speaker> all;
                lock (_gate) { all = new List<Speaker>(_speakers.Values); }
                foreach (var s in all) s.Stop();
            }
            catch (Exception ex) { ModLog.Warn("Sapi.StopAll", ex); }
        }

        // Prism calls this with the rendered audio, possibly from a thread of its own. userdata is the speaker's id.
        static void OnAudio(IntPtr userdata, IntPtr samples, UIntPtr count, UIntPtr channels, UIntPtr rate)
        {
            Speaker sp;
            lock (_gate) { if (!_byId.TryGetValue((int) userdata, out sp)) return; }
            sp.Audio(samples, (long) (ulong) count, (int) (ulong) channels, (int) (ulong) rate);
        }

        sealed class Item
        {
            public string Text;
            public SapiConfig Config;
            public int Generation;
            public bool Interrupt, StopOnly;
        }

        sealed class Speaker
        {
            public readonly int Id;
            public volatile bool Broken;
            readonly int _device;
            readonly bool _direct;   // Prism speaks the line on the system's output instead of handing back audio to play
            readonly Queue<Item> _queue = new Queue<Item>();
            readonly object _lock = new object();
            int _generation;
            IntPtr _backend;
            List<string> _names;
            int _defaultVoice = -1, _currentVoice = -1;
            bool _haveApplied;
            SapiConfig _applied;

            // The line being rendered or played.
            int _stream;
            long _pushed;
            int _currentGeneration;
            bool _started;
            readonly System.Diagnostics.Stopwatch _sincePush = new System.Diagnostics.Stopwatch();

            public Speaker(int device, int id, bool direct)
            {
                _device = device;
                _direct = direct;
                Id = id;
                var t = new Thread(Run);
                t.IsBackground = true;
                t.Name = "YargAccess SAPI " + device;
                t.Start();
            }

            public void Enqueue(string text, bool interrupt, SapiConfig config)
            {
                lock (_lock)
                {
                    if (interrupt) { _queue.Clear(); _generation++; StopStream(); }
                    _queue.Enqueue(new Item { Text = text, Config = config, Generation = _generation, Interrupt = interrupt });
                    Monitor.Pulse(_lock);
                }
            }

            public void Stop()
            {
                lock (_lock)
                {
                    _queue.Clear(); _generation++; StopStream();
                    // A line Prism is speaking itself is stopped on this speaker's own thread, since a backend is not thread safe.
                    if (_direct) { _queue.Enqueue(new Item { StopOnly = true, Generation = _generation }); Monitor.Pulse(_lock); }
                }
            }

            void StopStream()
            {
                int s = _stream;
                if (s != 0) { try { Bass.ChannelStop(s); } catch { } }
            }

            void Run()
            {
                try
                {
                    _backend = MakeBackend();
                    if (_backend == IntPtr.Zero) { Broken = true; return; }
                    _names = VoiceNamesOf(_backend);
                    _defaultVoice = CurrentVoice(_backend);
                    _currentVoice = _defaultVoice;
                    MelonLogger.Msg("Sapi: the system voice is number " + _defaultVoice + (_defaultVoice >= 0 && _defaultVoice < _names.Count ? ", " + _names[_defaultVoice] : ""));
                }
                catch (Exception ex) { ModLog.Warn("Sapi.Speaker start", ex); Broken = true; return; }
                while (true)
                {
                    Item item;
                    lock (_lock)
                    {
                        while (_queue.Count == 0) Monitor.Wait(_lock);
                        item = _queue.Dequeue();
                    }
                    try { Speak(item); }
                    catch (Exception ex) { ModLog.Warn("Sapi.Speaker", ex); }
                }
            }

            void Apply(SapiConfig c)
            {
                if (_haveApplied && _applied.Same(c)) return;
                if (!_haveApplied || _applied.Voice != c.Voice)
                {
                    // "default" is the voice the system had when this backend started: set by its number, since Prism has no call
                    // for "the default" and a backend made again would break speech.
                    int at = string.IsNullOrEmpty(c.Voice) || c.Voice == "default" ? _defaultVoice : _names.IndexOf(c.Voice);
                    // Not set again when it is the voice already speaking: a backend told to switch to the voice it has can stop speaking.
                    if (at >= 0 && at != _currentVoice && _setVoice != null)
                    {
                        int e = _setVoice(_backend, (UIntPtr) (ulong) at);
                        if (e != 0) MelonLogger.Msg("Sapi: voice \"" + c.Voice + "\": " + Err(e));
                        else _currentVoice = at;
                    }
                }
                if (_setRate != null) _setRate(_backend, Clamp(c.Rate));
                if (_setPitch != null) _setPitch(_backend, Clamp(c.Pitch));
                if (_setVolume != null) _setVolume(_backend, Clamp(c.Volume));
                _applied = c;
                _haveApplied = true;
                MelonLogger.Msg("Sapi: output " + (_device < 0 ? "main" : _device.ToString()) + " now speaks with voice " + (string.IsNullOrEmpty(c.Voice) ? "default" : c.Voice) + ", rate " + c.Rate.ToString("0.00") + ", pitch " + c.Pitch.ToString("0.00") + ", volume " + c.Volume.ToString("0.00"));
            }

            static float Clamp(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }

            void SpeakDirect(Item item)
            {
                if (item.StopOnly) { if (_stop != null) _stop(_backend); return; }
                if (item.Generation != _generation) return;
                Apply(item.Config);
                var bytes = Encoding.UTF8.GetBytes(item.Text);
                IntPtr text = Marshal.AllocHGlobal(bytes.Length + 1);
                try
                {
                    Marshal.Copy(bytes, 0, text, bytes.Length);
                    Marshal.WriteByte(text, bytes.Length, 0);
                    int result = _speak(_backend, text, item.Interrupt);
                    if (result != 0) MelonLogger.Msg("Sapi: speaking failed: " + Err(result));
                }
                finally { try { Marshal.FreeHGlobal(text); } catch { } }
            }

            void Speak(Item item)
            {
                if (_direct) { SpeakDirect(item); return; }
                if (item.Generation != _generation) return;
                Apply(item.Config);
                var bytes = Encoding.UTF8.GetBytes(item.Text);
                IntPtr text = Marshal.AllocHGlobal(bytes.Length + 1);
                try
                {
                    Marshal.Copy(bytes, 0, text, bytes.Length);
                    Marshal.WriteByte(text, bytes.Length, 0);
                    _currentGeneration = item.Generation;
                    _stream = 0; _pushed = 0; _started = false;
                    int result = _speakToMemory(_backend, text, _callback, (IntPtr) Id);
                    if (result != 0) { MelonLogger.Msg("Sapi: speaking failed: " + Err(result)); return; }
                    // The audio may arrive during the call or a little after it: wait until what was pushed has played, a newer line
                    // replaces this one, or ten seconds have passed.
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    while (clock.ElapsedMilliseconds < 10000 && item.Generation == _generation)
                    {
                        int s = _stream;
                        if (s != 0 && _started)
                        {
                            long played = Bass.ChannelGetPosition(s);
                            // Done when everything pushed has played and nothing more has come for a moment: the voice may deliver the
                            // audio in pieces, and freeing the stream between two of them would cut the rest of the line off.
                            if (played >= _pushed && clock.ElapsedMilliseconds > 150 && _sincePush.ElapsedMilliseconds > 300) break;
                            if (Bass.ChannelIsActive(s) == PlaybackState.Stopped) break;
                        }
                        else if (clock.ElapsedMilliseconds > 1500) break;
                        Thread.Sleep(15);
                    }
                }
                finally
                {
                    int s = _stream;
                    _stream = 0;
                    try { if (s != 0) Bass.StreamFree(s); } catch { }
                    try { Marshal.FreeHGlobal(text); } catch { }
                }
            }

            public void Audio(IntPtr samples, long count, int channels, int rate)
            {
                try
                {
                    if (count <= 0 || samples == IntPtr.Zero) return;
                    if (_currentGeneration != _generation) return;
                    if (_stream == 0)
                    {
                        Bass.CurrentDevice = _device;
                        int s = Bass.CreateStream(rate, channels, BassFlags.Float, StreamProcedureType.Push);
                        if (s == 0) { MelonLogger.Msg("Sapi: could not make the stream on device " + _device + ": " + Bass.LastError); return; }
                        _stream = s;
                    }
                    int bytes = (int) (count * 4);
                    Bass.StreamPutData(_stream, samples, bytes);
                    _pushed += bytes;
                    _sincePush.Restart();
                    if (!_started) { _started = true; Bass.ChannelPlay(_stream); }
                }
                catch (Exception ex) { ModLog.Warn("Sapi.Audio", ex); }
            }
        }
    }
}
