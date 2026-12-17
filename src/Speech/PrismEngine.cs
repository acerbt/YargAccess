using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace YargAccess
{
    // One Prism backend as the mod uses it: a screen reader or a speech engine such as SAPI. The Prism context is made once; each engine is
    // a backend from it. Open(id) takes the shared instance, Create(id) a private one (its own voice, rate and volume), which is what a
    // player's own voice will be.
    internal sealed class PrismEngine : ISpeechBackend, IDisposable
    {
        static IntPtr _ctx;
        static bool _tried;

        readonly IntPtr _backend;
        readonly bool _owned;
        public string Name { get; private set; }
        public ulong Features { get; private set; }

        PrismEngine(IntPtr backend, bool owned)
        {
            _backend = backend;
            _owned = owned;
            Name = PrismNative.FromUtf8(PrismNative.prism_backend_name(backend)) ?? "Prism";
            Features = PrismNative.prism_backend_get_features(backend);
        }

        public bool Has(ulong feature) { return (Features & feature) == feature; }

        // false (and a log line) when the DLL is missing or will not start.
        static bool EnsureContext()
        {
            if (_ctx != IntPtr.Zero) return true;
            if (_tried) return false;
            _tried = true;
            try
            {
                var cfg = PrismNative.prism_config_init();
                _ctx = PrismNative.prism_init(ref cfg);
                if (_ctx == IntPtr.Zero) { ModLog.Warn("Prism", "prism_init returned no context"); return false; }
                MelonLoader.MelonLogger.Msg("Prism " + (PrismNative.FromUtf8(PrismNative.prism_version_string()) ?? "?") + " started; " + DescribeRegistry());
                return true;
            }
            catch (DllNotFoundException) { ModLog.Warn("Prism", PrismNative.Dll + " not found. Copy it to the game root, next to UniversalSpeech.dll."); }
            catch (EntryPointNotFoundException ex) { ModLog.Warn("Prism", ex); }
            catch (BadImageFormatException ex) { ModLog.Warn("Prism", ex); }
            catch (Exception ex) { ModLog.Warn("Prism.EnsureContext", ex); }
            return false;
        }

        static string DescribeRegistry()
        {
            var sb = new StringBuilder();
            int n = (int) (ulong) PrismNative.prism_registry_count(_ctx);
            sb.Append(n).Append(" backends:");
            for (int i = 0; i < n; i++)
            {
                ulong id = PrismNative.prism_registry_id_at(_ctx, (UIntPtr) (uint) i);
                sb.Append(i == 0 ? " " : "; ")
                  .Append(PrismNative.FromUtf8(PrismNative.prism_registry_name(_ctx, id)))
                  .Append(" (priority ").Append(PrismNative.prism_registry_priority(_ctx, id)).Append(')');
            }
            return sb.ToString();
        }

        // The shared backend with this id, or the best available one when id is 0. Null when there is none.
        public static PrismEngine Open(ulong id)
        {
            try
            {
                if (!EnsureContext()) return null;
                IntPtr b = id == 0 ? PrismNative.prism_registry_acquire_best(_ctx) : PrismNative.prism_registry_acquire(_ctx, id);
                if (b == IntPtr.Zero) { ModLog.Warn("Prism", "no backend " + (id == 0 ? "available" : "0x" + id.ToString("X"))); return null; }
                var e = new PrismEngine(b, false);
                MelonLoader.MelonLogger.Msg("Prism: using " + e.Name + " (features 0x" + e.Features.ToString("X") + ")");
                return e;
            }
            catch (Exception ex) { ModLog.Warn("PrismEngine.Open", ex); return null; }
        }

        // A private instance of a backend (a player's own SAPI voice). Freed by Dispose.
        public static PrismEngine Create(ulong id)
        {
            try
            {
                if (!EnsureContext()) return null;
                IntPtr b = id == 0 ? PrismNative.prism_registry_create_best(_ctx) : PrismNative.prism_registry_create(_ctx, id);
                if (b == IntPtr.Zero) { ModLog.Warn("Prism", "could not create backend " + (id == 0 ? "best" : "0x" + id.ToString("X"))); return null; }
                int r = PrismNative.prism_backend_initialize(b);
                if (r != PrismNative.Ok) { ModLog.Warn("Prism", "initialize failed: " + PrismNative.Error(r)); PrismNative.prism_backend_free(b); return null; }
                return new PrismEngine(b, true);
            }
            catch (Exception ex) { ModLog.Warn("PrismEngine.Create", ex); return null; }
        }

        public bool Say(string text, bool interrupt)
        {
            var z = PrismNative.Utf8(text);
            int r = Has(PrismNative.FeatureOutput) ? PrismNative.prism_backend_output(_backend, z, interrupt)
                                                   : PrismNative.prism_backend_speak(_backend, z, interrupt);
            if (r != PrismNative.Ok) { ModLog.Warn("Prism", Name + " could not speak: " + PrismNative.Error(r)); return false; }
            return true;
        }

        public void Stop()
        {
            try { PrismNative.prism_backend_stop(_backend); } catch { }
        }

        // Whether the backend is still speaking; null when it cannot say.
        public bool? Speaking
        {
            get
            {
                if (!Has(PrismNative.FeatureIsSpeaking)) return null;
                byte s;
                return PrismNative.prism_backend_is_speaking(_backend, out s) == PrismNative.Ok ? (bool?) (s != 0) : null;
            }
        }

        public int VoiceCount
        {
            get { UIntPtr n; return Has(PrismNative.FeatureCountVoices) && PrismNative.prism_backend_count_voices(_backend, out n) == PrismNative.Ok ? (int) (ulong) n : 0; }
        }

        public string VoiceName(int i)
        {
            IntPtr p;
            return Has(PrismNative.FeatureGetVoiceName) && PrismNative.prism_backend_get_voice_name(_backend, (UIntPtr) (uint) i, out p) == PrismNative.Ok ? PrismNative.FromUtf8(p) : null;
        }

        public bool SetVoice(int i) { return Has(PrismNative.FeatureSetVoice) && PrismNative.prism_backend_set_voice(_backend, (UIntPtr) (uint) i) == PrismNative.Ok; }
        public bool SetRate(float v) { return Has(PrismNative.FeatureSetRate) && PrismNative.prism_backend_set_rate(_backend, v) == PrismNative.Ok; }
        public bool SetVolume(float v) { return Has(PrismNative.FeatureSetVolume) && PrismNative.prism_backend_set_volume(_backend, v) == PrismNative.Ok; }

        // The text as audio: 32-bit float samples with their channel count and rate. What the callback's sample count counts (frames or
        // all samples) is not in prism.h, so both it and the call count are kept as reported; the first run logs them (Probe).
        public sealed class Rendered
        {
            public readonly List<float> Samples = new List<float>();
            public int Channels, SampleRate, Calls;
            public ulong LastReportedCount;
            public double Milliseconds;
            public int ThreadId, CallerThreadId;
        }

        public Rendered Render(string text)
        {
            if (!Has(PrismNative.FeatureSpeakToMemory)) return null;
            var result = new Rendered { CallerThreadId = System.Threading.Thread.CurrentThread.ManagedThreadId };
            PrismNative.AudioCallback cb = (user, samples, count, channels, rate) =>
            {
                try
                {
                    result.Calls++;
                    result.ThreadId = System.Threading.Thread.CurrentThread.ManagedThreadId;
                    result.Channels = (int) (ulong) channels;
                    result.SampleRate = (int) (ulong) rate;
                    result.LastReportedCount = (ulong) count;
                    int n = (int) (ulong) count;
                    if (samples == IntPtr.Zero || n <= 0) return;
                    var buf = new float[n];
                    Marshal.Copy(samples, buf, 0, n);
                    result.Samples.AddRange(buf);
                }
                catch (Exception ex) { ModLog.Warn("PrismEngine.Render callback", ex); }
            };
            var sw = Stopwatch.StartNew();
            int r = PrismNative.prism_backend_speak_to_memory(_backend, PrismNative.Utf8(text), cb, IntPtr.Zero);
            sw.Stop();
            GC.KeepAlive(cb);
            result.Milliseconds = sw.Elapsed.TotalMilliseconds;
            if (r != PrismNative.Ok) { ModLog.Warn("Prism", Name + " could not render: " + PrismNative.Error(r)); return null; }
            return result;
        }

        // One-off facts for the log, so what Prism does here is known before anything is built on it.
        public void Probe()
        {
            try
            {
                var sb = new StringBuilder("Prism probe: " + Name + ", " + VoiceCount + " voices");
                string v = VoiceName(0);
                if (v != null) sb.Append(", first \"").Append(v).Append('"');
                sb.Append(", speaking=").Append(Speaking.HasValue ? Speaking.Value.ToString() : "unknown");
                MelonLoader.MelonLogger.Msg(sb.ToString());
                var r = Render("Test, one two three.");
                if (r == null) { MelonLoader.MelonLogger.Msg("Prism probe: " + Name + " cannot render to memory"); return; }
                MelonLoader.MelonLogger.Msg("Prism probe: rendered " + r.Samples.Count + " floats in " + r.Calls + " calls, " + r.Channels + " channels at "
                    + r.SampleRate + " Hz, last count " + r.LastReportedCount + ", " + r.Milliseconds.ToString("0.0") + " ms, callback thread "
                    + r.ThreadId + " (caller " + r.CallerThreadId + ")");
            }
            catch (Exception ex) { ModLog.Warn("PrismEngine.Probe", ex); }
        }

        public void Dispose()
        {
            if (_owned) { try { PrismNative.prism_backend_free(_backend); } catch { } }
        }
    }
}
