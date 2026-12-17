using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using ManagedBass;
using MelonLoader;
using YARG.Core.Audio;

namespace YargAccess.Audio
{
    // Plays what YARG plays besides the song stream on every other cue device too: its sound effects (crowd, clap, star power, miss,
    // overstrum, rewind), the drum kit and vocal samples and the metronome. YARG plays each of them once, on its own device; here the
    // same file is loaded on each device a layer uses and played when YARG plays it. Mod sounds are not touched (they are played by the
    // mod, never by YARG's own sample channels). See ACCESSIBILITY-PRESETS-DESIGN.md, "What each device plays".
    public static class SfxMirror
    {
        static readonly object _lock = new object();
        // "device|path" -> BASS sample handle (0 when it would not load; a valid handle can be negative, so only 0 means failure).
        static readonly Dictionary<string, int> _samples = new Dictionary<string, int>();
        // "device|path" -> the channel last started, for stop, pause and resume.
        static readonly Dictionary<string, int> _channels = new Dictionary<string, int>();
        static readonly Dictionary<string, long> _last = new Dictionary<string, long>();
        static readonly HashSet<int> _preloaded = new HashSet<int>();
        // path -> when YARG started that looping sound (_clock ms), so a device that is ready late starts it at the same place in the loop.
        static readonly Dictionary<string, long> _loopStart = new Dictionary<string, long>();
        // Devices whose sounds are all loaded, and devices already caught up with this song's loops.
        static readonly HashSet<int> _ready = new HashSet<int>();
        static readonly HashSet<int> _caught = new HashSet<int>();
        static int _generation;
        static int _failuresLogged;
        static readonly Stopwatch _clock = Stopwatch.StartNew();

        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly FieldInfo PathField = typeof(SampleChannel).GetField("_path", Inst);
        static readonly FieldInfo DrumPathField = typeof(DrumSampleChannel).GetField("_path", Inst);
        static readonly FieldInfo VoxPathField = typeof(VoxSampleChannel).GetField("_path", Inst);
        static readonly FieldInfo HiPathField = typeof(MetronomeSampleChannel).GetField("_hiPath", Inst);
        static readonly FieldInfo LoPathField = typeof(MetronomeSampleChannel).GetField("_loPath", Inst);

        static List<int> Devices()
        {
            var list = new List<int>();
            foreach (var layer in CueLayer.All) if (layer.Device > 0 && !list.Contains(layer.Device)) list.Add(layer.Device);
            return list;
        }

        static string PathOf(FieldInfo f, object o) { try { return f != null ? f.GetValue(o) as string : null; } catch { return null; } }

        // Once per device that a layer plays on, load every sound YARG has (off the main thread, so no hitch when the first one plays).
        public static void Tick()
        {
            try
            {
                if (MusicCopy.Ended) return;
                foreach (int device in Devices())
                {
                    bool catchUp;
                    lock (_lock) catchUp = _ready.Contains(device) && _caught.Add(device);
                    // The crowd starts with the song, before this device has a layer: start it here, once the layer is there.
                    if (catchUp) CatchUp(device, _generation);
                    lock (_lock) { if (!_preloaded.Add(device)) continue; }
                    int gen = _generation, dev = device;
                    ThreadPool.QueueUserWorkItem(_ => Preload(dev, gen));
                }
            }
            catch (Exception ex) { ModLog.Warn("SfxMirror.Tick", ex); }
        }

        // A device was picked in the menu: load every sound on it now, so it is ready long before the song starts.
        public static void Prepare(int device)
        {
            try
            {
                if (device <= 0) return;
                lock (_lock) { if (!_preloaded.Add(device)) return; }
                int gen = _generation, dev = device;
                ThreadPool.QueueUserWorkItem(_ => Preload(dev, gen));
            }
            catch (Exception ex) { ModLog.Warn("SfxMirror.Prepare", ex); }
        }

        static void Preload(int device, int gen)
        {
            try
            {
                var sw = Stopwatch.StartNew();
                int count = 0;
                var paths = AllPaths();
                if (paths.Count == 0) MelonLogger.Msg("SfxMirror: YARG's audio manager listed no sample files, so nothing to load on device " + device);
                foreach (var path in paths)
                {
                    if (gen != _generation)
                    {
                        MelonLogger.Msg("SfxMirror: preload for device " + device + " cancelled");
                        lock (_lock) { _preloaded.Remove(device); _ready.Remove(device); }   // the sounds already loaded stay; the rest load next time
                        return;
                    }
                    if (Handle(device, path, gen) != 0) count++;
                }
                lock (_lock) { if (gen == _generation) _ready.Add(device); }
                MelonLogger.Msg("SfxMirror: " + count + " of " + paths.Count + " sounds ready on device " + device + " in " + sw.ElapsedMilliseconds + " ms");
                CatchUp(device, gen);
            }
            catch (Exception ex) { ModLog.Warn("SfxMirror.Preload", ex); }
        }

        // Every sample channel YARG's audio manager holds, found by looking at its arrays of channels.
        static List<object> Channels()
        {
            var items = new List<object>();
            try
            {
                var gh = typeof(GlobalAudioHandler).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic);
                object manager = gh != null ? gh.GetValue(null) : null;
                if (manager == null) return items;
                for (var t = manager.GetType(); t != null; t = t.BaseType)
                    foreach (var f in t.GetFields(Inst | BindingFlags.DeclaredOnly))
                    {
                        var arr = f.GetValue(manager) as IEnumerable;
                        if (arr == null || f.FieldType == typeof(string)) continue;
                        foreach (var item in arr)
                            if (item is SampleChannel || item is DrumSampleChannel || item is VoxSampleChannel || item is MetronomeSampleChannel) items.Add(item);
                    }
            }
            catch (Exception ex) { ModLog.Warn("SfxMirror.Channels", ex); }
            return items;
        }

        // Every file those channels were loaded from.
        static List<string> AllPaths()
        {
            var paths = new List<string>();
            foreach (var item in Channels())
            {
                if (item is SampleChannel) Add(paths, PathOf(PathField, item));
                else if (item is DrumSampleChannel) Add(paths, PathOf(DrumPathField, item));
                else if (item is VoxSampleChannel) Add(paths, PathOf(VoxPathField, item));
                else if (item is MetronomeSampleChannel) { Add(paths, PathOf(HiPathField, item)); Add(paths, PathOf(LoPathField, item)); }
            }
            return paths;
        }

        // Looping sounds YARG started before this device was ready (the crowd, which starts with the song) begin here now.
        static void CatchUp(int device, int gen)
        {
            try
            {
                // In a menu nothing is caught up: only a loop YARG started in this song counts.
                if (!GameplayContext.InGameplay || MusicCopy.Ended) return;
                foreach (var item in Channels())
                {
                    var c = item as SampleChannel;
                    if (c == null || gen != _generation) continue;
                    var s = AudioHelpers.SfxSamples[(int) c.Sample];
                    if (!s.CanLoop) continue;
                    string path = PathOf(PathField, c);
                    double offset = 0;
                    long started;
                    lock (_lock)
                    {
                        if (path == null || !_loopStart.TryGetValue(path, out started)) continue;
                        int have;
                        if (_channels.TryGetValue(device + "|" + path, out have) && Bass.ChannelIsActive(have) == PlaybackState.Playing) continue;
                        offset = (_clock.ElapsedMilliseconds - started) / 1000.0;
                    }
                    PlayAll(path, s.Volume * GlobalAudioHandler.GetTrueVolume(SongStem.Sfx), true, 0, device, offset);
                }
            }
            catch (Exception ex) { ModLog.Warn("SfxMirror.CatchUp", ex); }
        }

        static void Add(List<string> list, string path) { if (!string.IsNullOrEmpty(path) && !list.Contains(path)) list.Add(path); }

        static int Handle(int device, string path, int gen)
        {
            string key = device + "|" + path;
            lock (_lock)
            {
                int h;
                if (_samples.TryGetValue(key, out h)) return h;
            }
            int handle = 0;
            int previous = Bass.CurrentDevice;
            string failure = null;
            try
            {
                Bass.CurrentDevice = device;
                if (Bass.CurrentDevice != device) failure = "could not switch to the device (on " + Bass.CurrentDevice + "): " + Bass.LastError;
                else
                {
                    handle = Bass.SampleLoad(path, 0, 0, 2, BassFlags.Default);
                    if (handle == 0) failure = "load failed: " + Bass.LastError;
                }
            }
            finally { if (previous > 0) Bass.CurrentDevice = previous; }
            if (failure != null && _failuresLogged++ < 5) MelonLogger.Msg("SfxMirror: " + System.IO.Path.GetFileName(path) + " on device " + device + ": " + failure);
            lock (_lock)
            {
                if (gen != _generation)
                {
                    if (handle != 0) Bass.SampleFree(handle);
                    return 0;
                }
                int existing;
                if (_samples.TryGetValue(key, out existing)) { if (handle != 0) Bass.SampleFree(handle); return existing; }
                _samples[key] = handle;
                return handle;
            }
        }

        // Starts the file on every device. duration > 0 fades in; loop for the looping crowd sounds.
        static void PlayAll(string path, double volume, bool loop, double duration, int only = 0, double offset = 0)
        {
            if (string.IsNullOrEmpty(path) || MusicCopy.Ended) return;
            var targets = Devices();
            if (only > 0) { targets = new List<int>(); targets.Add(only); }
            foreach (int device in targets)
            {
                try
                {
                    string key = device + "|" + path;
                    long now = _clock.ElapsedMilliseconds;
                    lock (_lock)
                    {
                        long last;
                        // YARG ignores a repeat of the same sample within 50 ms; so does the mirror.
                        if (_last.TryGetValue(key, out last) && now - last < 50) continue;
                        _last[key] = now;
                    }
                    int handle = Handle(device, path, _generation);
                    if (handle == 0) continue;
                    int ch;
                    bool have;
                    lock (_lock) have = _channels.TryGetValue(key, out ch);
                    ChannelInfo info;
                    if (!have || !Bass.ChannelGetInfo(ch, out info)) ch = Bass.SampleGetChannel(handle);
                    if (ch == 0) continue;
                    if (loop) Bass.ChannelAddFlag(ch, BassFlags.Loop); else Bass.ChannelRemoveFlag(ch, BassFlags.Loop);
                    if (duration > 0)
                    {
                        Bass.ChannelSetAttribute(ch, ChannelAttribute.Volume, 0);
                        Bass.ChannelSlideAttribute(ch, ChannelAttribute.Volume, (float) volume, (int) Math.Round(duration * 1000));
                    }
                    else Bass.ChannelSetAttribute(ch, ChannelAttribute.Volume, (float) volume);
                    if (loop && offset > 0.05)
                    {
                        // Started late: begin where YARG's own loop is by now, not at the start of the file.
                        double length = Bass.ChannelBytes2Seconds(ch, Bass.ChannelGetLength(ch));
                        if (length > 0.5) Bass.ChannelSetPosition(ch, Bass.ChannelSeconds2Bytes(ch, offset % length));
                    }
                    Bass.ChannelPlay(ch, true);
                    lock (_lock) _channels[key] = ch;
                }
                catch (Exception ex) { ModLog.Warn("SfxMirror.PlayAll", ex); }
            }
        }

        static void Each(string path, Action<int> act)
        {
            if (string.IsNullOrEmpty(path)) return;
            foreach (int device in Devices())
            {
                int ch;
                lock (_lock) { if (!_channels.TryGetValue(device + "|" + path, out ch)) continue; }
                try { act(ch); } catch (Exception ex) { ModLog.Warn("SfxMirror.Each", ex); }
            }
        }

        // Song over (or restarting): every mirrored sound stops. The loaded samples stay, so a restart or the next song of a setlist
        // starts with the second device ready.
        public static void Clear()
        {
            try
            {
                lock (_lock)
                {
                    _generation++;
                    foreach (var ch in _channels.Values) Bass.ChannelStop(ch);
                    _channels.Clear(); _last.Clear(); _loopStart.Clear(); _caught.Clear();
                }
            }
            catch (Exception ex) { ModLog.Warn("SfxMirror.Clear", ex); }
        }

        // Back in the song library, or a new ready menu: nobody holds a device any more, so the samples are given back.
        public static void Forget()
        {
            try
            {
                lock (_lock)
                {
                    _generation++;
                    foreach (var ch in _channels.Values) Bass.ChannelStop(ch);
                    foreach (var h in _samples.Values) if (h != 0) Bass.SampleFree(h);
                    _channels.Clear(); _samples.Clear(); _last.Clear(); _preloaded.Clear(); _loopStart.Clear(); _ready.Clear(); _caught.Clear();
                }
            }
            catch (Exception ex) { ModLog.Warn("SfxMirror.Forget", ex); }
        }

        // ---- called from the patches below ----

        internal static void SfxPlay(SampleChannel c, double duration)
        {
            try
            {
                var s = AudioHelpers.SfxSamples[(int) c.Sample];
                string path = PathOf(PathField, c);
                if (s.CanLoop && path != null) lock (_lock) _loopStart[path] = _clock.ElapsedMilliseconds;
                if (Devices().Count == 0) return;
                PlayAll(path, s.Volume * GlobalAudioHandler.GetTrueVolume(SongStem.Sfx), s.CanLoop, duration);
            }
            catch (Exception ex) { ModLog.Warn("SfxMirror.SfxPlay", ex); }
        }

        internal static void SfxStop(SampleChannel c, double duration)
        {
            try
            {
                string path = PathOf(PathField, c);
                if (path != null) lock (_lock) _loopStart.Remove(path);
                Each(path, ch =>
                {
                    if (duration > 0)
                    {
                        Bass.ChannelRemoveFlag(ch, BassFlags.Loop);
                        Bass.ChannelSlideAttribute(ch, ChannelAttribute.Volume, 0, (int) Math.Round(duration * 1000));
                    }
                    else Bass.ChannelStop(ch);
                });
            }
            catch (Exception ex) { ModLog.Warn("SfxMirror.SfxStop", ex); }
        }

        internal static void SfxPause(SampleChannel c)
        {
            Each(PathOf(PathField, c), ch => { if (Bass.ChannelIsActive(ch) == PlaybackState.Playing) Bass.ChannelPause(ch); });
        }

        internal static void SfxResume(SampleChannel c)
        {
            Each(PathOf(PathField, c), ch => { if (Bass.ChannelIsActive(ch) == PlaybackState.Paused) Bass.ChannelPlay(ch, false); });
        }

        internal static void DrumPlay(DrumSampleChannel c, double volume)
        {
            try
            {
                if (Devices().Count == 0) return;
                PlayAll(PathOf(DrumPathField, c), volume * GlobalAudioHandler.GetTrueVolume(SongStem.DrumSfx), false, 0);
            }
            catch (Exception ex) { ModLog.Warn("SfxMirror.DrumPlay", ex); }
        }

        internal static void VoxPlay(VoxSampleChannel c)
        {
            try
            {
                if (Devices().Count == 0) return;
                PlayAll(PathOf(VoxPathField, c), GlobalAudioHandler.GetTrueVolume(SongStem.VoxSample), false, 0);
            }
            catch (Exception ex) { ModLog.Warn("SfxMirror.VoxPlay", ex); }
        }

        internal static void MetronomePlay(MetronomeSampleChannel c, bool hi)
        {
            try
            {
                if (Devices().Count == 0) return;
                PlayAll(PathOf(hi ? HiPathField : LoPathField, c), GlobalAudioHandler.GetTrueVolume(SongStem.Metronome), false, 0);
            }
            catch (Exception ex) { ModLog.Warn("SfxMirror.MetronomePlay", ex); }
        }
    }
}

namespace YargAccess.Patches
{
    using HarmonyLib;
    using YARG.Core.Audio;
    using YargAccess.Audio;

    [HarmonyPatch(typeof(SampleChannel), "Play")]
    static class SfxMirrorPlayPatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(SampleChannel), "Play");
        static void Postfix(SampleChannel __instance, double duration) { SfxMirror.SfxPlay(__instance, duration); }
    }

    [HarmonyPatch(typeof(SampleChannel), "Stop")]
    static class SfxMirrorStopPatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(SampleChannel), "Stop");
        static void Postfix(SampleChannel __instance, double duration) { SfxMirror.SfxStop(__instance, duration); }
    }

    [HarmonyPatch(typeof(SampleChannel), "Pause")]
    static class SfxMirrorPausePatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(SampleChannel), "Pause");
        static void Postfix(SampleChannel __instance) { SfxMirror.SfxPause(__instance); }
    }

    [HarmonyPatch(typeof(SampleChannel), "Resume")]
    static class SfxMirrorResumePatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(SampleChannel), "Resume");
        static void Postfix(SampleChannel __instance) { SfxMirror.SfxResume(__instance); }
    }

    [HarmonyPatch(typeof(DrumSampleChannel), "Play")]
    static class SfxMirrorDrumPatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(DrumSampleChannel), "Play");
        static void Postfix(DrumSampleChannel __instance, double volume) { SfxMirror.DrumPlay(__instance, volume); }
    }

    [HarmonyPatch(typeof(VoxSampleChannel), "Play")]
    static class SfxMirrorVoxPatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(VoxSampleChannel), "Play");
        static void Postfix(VoxSampleChannel __instance) { SfxMirror.VoxPlay(__instance); }
    }

    [HarmonyPatch(typeof(MetronomeSampleChannel), "PlayHi")]
    static class SfxMirrorMetronomeHiPatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(MetronomeSampleChannel), "PlayHi");
        static void Postfix(MetronomeSampleChannel __instance) { SfxMirror.MetronomePlay(__instance, true); }
    }

    [HarmonyPatch(typeof(MetronomeSampleChannel), "PlayLo")]
    static class SfxMirrorMetronomeLoPatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(MetronomeSampleChannel), "PlayLo");
        static void Postfix(MetronomeSampleChannel __instance) { SfxMirror.MetronomePlay(__instance, false); }
    }

    // The song is handing off to another scene (the score screen, the menu, a restart): the copy and the mirror stop now, not when the
    // game object finally goes away a moment later.
    [HarmonyPatch(typeof(YARG.GlobalVariables), "LoadScene")]
    static class SongHandOffPatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(YARG.GlobalVariables), "LoadScene");
        static void Prefix()
        {
            try
            {
                if (!YargAccess.GameplayContext.InGameplay) return;
                MusicCopy.End();
                SfxMirror.Clear();
                CueLayer.SilenceAll();
            }
            catch (System.Exception ex) { ModLog.Warn("SongHandOffPatch", ex); }
        }
    }
}
