using System;
using ManagedBass;
using MelonLoader;

namespace YargAccess.Audio
{
    public static class CuePlayer
    {
        public const int SampleRate = 44100;

        const int MaxPolyphony = 16;

        // What is loaded now, so the memory plan for per-player sound sets rests on a number. Bytes are the
        // samples' PCM data (16-bit mono), which is what BASS keeps for each one on the device that loaded it.
        static readonly object _statsLock = new object();
        static readonly System.Collections.Generic.Dictionary<int, int> _live = new System.Collections.Generic.Dictionary<int, int>();
        static long _liveBytes, _peakBytes;
        static int _peakCount;

        static void Track(int handle, int bytes)
        {
            if (handle == 0) return;
            lock (_statsLock)
            {
                int old;
                if (_live.TryGetValue(handle, out old)) _liveBytes -= old;
                _live[handle] = bytes;
                _liveBytes += bytes;
                if (_liveBytes > _peakBytes) _peakBytes = _liveBytes;
                if (_live.Count > _peakCount) _peakCount = _live.Count;
            }
        }

        static void Untrack(int handle)
        {
            lock (_statsLock)
            {
                int old;
                if (_live.TryGetValue(handle, out old)) { _liveBytes -= old; _live.Remove(handle); }
            }
        }

        // One line in the MelonLoader log: how many cue samples are loaded and their size, now and at the most so far.
        public static void LogStats(string when)
        {
            try
            {
                int n, peakN; long b, peakB;
                lock (_statsLock) { n = _live.Count; b = _liveBytes; peakN = _peakCount; peakB = _peakBytes; }
                MelonLogger.Msg("Cue samples (" + when + "): " + n + " loaded, " + (b / 1024) + " KB; most so far " + peakN + ", " + (peakB / 1024) + " KB");
            }
            catch (Exception ex) { ModLog.Warn("CuePlayer.LogStats", ex); }
        }

        public static bool Ready
        {
            get
            {
                try { return Bass.CurrentDevice >= 0; }
                catch { return false; }
            }
        }

        public static int CreateTone(double frequencyHz, double seconds, double amplitude = 0.5)
        {
            try
            {
                if (!Ready) return 0;
                var wav = BuildSineWav(frequencyHz, seconds, amplitude);
                int handle = Bass.SampleLoad(wav, 0, wav.Length, MaxPolyphony, BassFlags.Default);
                if (handle == 0) MelonLogger.Warning("CuePlayer.CreateTone: SampleLoad failed - " + Bass.LastError);
                Track(handle, wav.Length - 44);
                return handle;
            }
            catch (Exception ex)
            {
                ModLog.Warn("CuePlayer.CreateTone", ex);
                return 0;
            }
        }

        // Set by ReplayControls around its seek and speed calls (YARG's own replay bar is mouse-only).
        internal static bool ReplaySeeking;

        public static int Play(int sampleHandle, float pan = 0f, float volume = 1f, AccessSettings settings = null)
        {
            try
            {
                if (sampleHandle == 0 || !Ready) return 0;
                // A replay seek (or speed change) re-runs every input up to the new time in one call, which
                // fires the hit, miss and other engine sounds for all of it at once.
                if (ReplaySeeking) return 0;

                int channel = Bass.SampleGetChannel(sampleHandle);
                if (channel == 0)
                {
                    ModLog.Warn("CuePlayer.Play", "SampleGetChannel failed - " + Bass.LastError);
                    return 0;
                }

                // Mono Sound: every cue in the centre.
                if ((settings ?? AccessSettings.Current).MonoCues) pan = 0f;
                Bass.ChannelSetAttribute(channel, ChannelAttribute.Pan, Clamp(pan, -1f, 1f));
                Bass.ChannelSetAttribute(channel, ChannelAttribute.Volume, Scaled(volume));
                if (!Bass.ChannelPlay(channel, false))
                {
                    ModLog.Warn("CuePlayer.Play", "ChannelPlay failed - " + Bass.LastError);
                    return 0;
                }
                return channel;
            }
            catch (Exception ex)
            {
                ModLog.Warn("CuePlayer.Play", ex);
                return 0;
            }
        }

        // The cues ignore YARG's master music volume: only the Accessibility Cues volumes set their level.
        // YARG's master music volume is a BASS global sample and stream volume, and BASS plays a channel at its own
        // volume times the global one. The global is left alone (YARG's crowd sounds are samples too), so each cue's
        // channel volume is divided by the global instead, and what you hear is the cue's own level: never louder
        // than with the music at full, and never quieter as the music goes down. At a master music volume of 0
        // BASS plays nothing, cues included.
        static float Scaled(float volume)
        {
            float v = Clamp(volume, 0f, 1f);
            try
            {
                int global = Bass.GlobalSampleVolume;
                if (global > 0 && global < 10000) v *= 10000f / global;
            }
            catch { }
            return v;
        }

        public static bool Beep(double frequencyHz, double seconds, float pan = 0f, float volume = 0.5f)
        {
            int sample = CreateTone(frequencyHz, seconds);
            if (sample == 0) return false;
            bool ok = Play(sample, pan, volume) != 0;
            Free(sample);
            return ok;
        }

        public static void Free(int sampleHandle)
        {
            try { if (sampleHandle != 0) { Bass.SampleFree(sampleHandle); Untrack(sampleHandle); } } catch { }
        }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);

        static byte[] BuildSineWav(double frequencyHz, double seconds, double amplitude)
        {
            int frames = Math.Max(1, (int) (SampleRate * seconds));
            int dataBytes = frames * 2;
            var buf = new byte[44 + dataBytes];

            WriteAscii(buf, 0, "RIFF");
            WriteInt32(buf, 4, 36 + dataBytes);
            WriteAscii(buf, 8, "WAVE");
            WriteAscii(buf, 12, "fmt ");
            WriteInt32(buf, 16, 16);
            WriteInt16(buf, 20, 1);
            WriteInt16(buf, 22, 1);
            WriteInt32(buf, 24, SampleRate);
            WriteInt32(buf, 28, SampleRate * 2);
            WriteInt16(buf, 32, 2);
            WriteInt16(buf, 34, 16);
            WriteAscii(buf, 36, "data");
            WriteInt32(buf, 40, dataBytes);

            int fade = Math.Min(frames / 2, SampleRate / 200);
            for (int i = 0; i < frames; i++)
            {
                double env = 1.0;
                if (fade > 0)
                {
                    if (i < fade) env = (double) i / fade;
                    else if (i >= frames - fade) env = (double) (frames - i) / fade;
                }
                double v = Math.Sin(2.0 * Math.PI * frequencyHz * i / SampleRate) * amplitude * env;
                short s = (short) Math.Max(short.MinValue, Math.Min(short.MaxValue, v * short.MaxValue));
                buf[44 + i * 2] = (byte) (s & 0xFF);
                buf[44 + i * 2 + 1] = (byte) ((s >> 8) & 0xFF);
            }
            return buf;
        }

        public static int Load(float[] data, bool loop = false, int device = 0)
        {
            try
            {
                if (!Ready || data == null || data.Length == 0) return 0;
                int frames = data.Length, dataBytes = frames * 2;
                var buf = new byte[44 + dataBytes];
                WriteAscii(buf, 0, "RIFF"); WriteInt32(buf, 4, 36 + dataBytes); WriteAscii(buf, 8, "WAVE");
                WriteAscii(buf, 12, "fmt "); WriteInt32(buf, 16, 16); WriteInt16(buf, 20, 1); WriteInt16(buf, 22, 1);
                WriteInt32(buf, 24, SampleRate); WriteInt32(buf, 28, SampleRate * 2); WriteInt16(buf, 32, 2); WriteInt16(buf, 34, 16);
                WriteAscii(buf, 36, "data"); WriteInt32(buf, 40, dataBytes);
                for (int i = 0; i < frames; i++)
                {
                    float v = Math.Max(-1f, Math.Min(1f, data[i]));
                    short s = (short) (v * short.MaxValue);
                    buf[44 + i * 2] = (byte) (s & 0xFF);
                    buf[44 + i * 2 + 1] = (byte) ((s >> 8) & 0xFF);
                }
                // A sample lives on the device that is current when it is loaded: a layer on its own device loads there.
                int previous = device > 0 ? Bass.CurrentDevice : -1;
                int handle;
                try
                {
                    if (device > 0) Bass.CurrentDevice = device;
                    handle = Bass.SampleLoad(buf, 0, buf.Length, MaxPolyphony, loop ? BassFlags.Loop : BassFlags.Default);
                }
                finally { if (previous > 0) Bass.CurrentDevice = previous; }
                if (handle == 0) MelonLogger.Warning("CuePlayer.Load: SampleLoad failed - " + Bass.LastError);
                Track(handle, dataBytes);
                return handle;
            }
            catch (Exception ex)
            {
                ModLog.Warn("CuePlayer.Load", ex);
                return 0;
            }
        }

        public static int PlayFadeIn(int sampleHandle, float pan, float volume, int milliseconds, AccessSettings settings = null)
        {
            int ch = Play(sampleHandle, pan, 0f, settings);
            try { if (ch != 0) Bass.ChannelSlideAttribute(ch, ChannelAttribute.Volume, Scaled(volume), milliseconds); } catch { }
            return ch;
        }

        // Moves a playing sound to a new volume, on the same scale as Play's.
        public static bool SlideTo(int channel, float volume, int milliseconds)
        {
            try { return channel != 0 && Bass.ChannelSlideAttribute(channel, ChannelAttribute.Volume, Scaled(volume), milliseconds); }
            catch { return false; }
        }

        public static void Stop(int channel)
        {
            try { if (channel != 0) Bass.ChannelStop(channel); } catch { }
        }

        public static void FadeOut(int channel, int milliseconds = 5)
        {
            try { if (channel != 0) Bass.ChannelSlideAttribute(channel, ChannelAttribute.Volume, -1f, milliseconds); } catch { }
        }

        static void WriteAscii(byte[] b, int off, string s)
        {
            for (int i = 0; i < s.Length; i++) b[off + i] = (byte) s[i];
        }

        static void WriteInt32(byte[] b, int off, int v)
        {
            b[off] = (byte) v; b[off + 1] = (byte) (v >> 8); b[off + 2] = (byte) (v >> 16); b[off + 3] = (byte) (v >> 24);
        }

        static void WriteInt16(byte[] b, int off, int v)
        {
            b[off] = (byte) v; b[off + 1] = (byte) (v >> 8);
        }
    }
}
