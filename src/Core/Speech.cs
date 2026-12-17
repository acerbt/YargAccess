using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using MelonLoader;

namespace YargAccess
{
    public static class Speech
    {
        const int SP_ENABLE_NATIVE_SPEECH = 0xFFFF;

        // The engine that says the lines (UniversalSpeech unless the Speech Engine setting says Prism).
        static ISpeechBackend _engine = new UniversalSpeechBackend();
        static string _engineId = SpeechEngines.Universal;
        public static string EngineName { get { return _engine.Name; } }

        // Switches the engine. false, with the old engine kept, when the new one cannot be started.
        internal static bool UseEngine(string id)
        {
            if (id == _engineId) return true;
            ISpeechBackend next = null;
            try { next = SpeechEngines.Make(id); }
            catch (Exception ex) { ModLog.Warn("Speech.UseEngine", ex); }
            if (next == null) return false;
            try { _engine.Stop(); } catch { }
            _engine = next;
            _engineId = id;
            var prism = next as PrismEngine;
            if (prism != null) prism.Probe();
            MelonLogger.Msg("Speech engine: " + next.Name);
            return true;
        }

        static bool _initialized;

        const int HistoryCapacity = 64;
        static readonly List<string> _history = new List<string>(HistoryCapacity);

        public static string LastSpoken => _history.Count > 0 ? _history[_history.Count - 1] : "";

        public static IReadOnlyList<string> History => _history;

        // Test mode (YARGACCESS_QUIET=1 in the environment): lines are recorded in History but not spoken,
        // and Mod mutes all game audio.
        public static readonly bool Quiet = Environment.GetEnvironmentVariable("YARGACCESS_QUIET") == "1";

        static float _quietAt, _nvdaCapAt, _sentAt;
        static bool _viaNvda;

        // With NVDA, the end of each line is heard from NVDA's own audio (NvdaSpeech). Other screen readers,
        // or NVDA before its audio session is found, use an estimate from the text length. The NVDA wait is
        // capped at twice the estimate plus 2 s, in case other NVDA sound (typing echo) keeps it going.
        public static bool Busy
        {
            get
            {
                float now = UnityEngine.Time.unscaledTime;
                if (_viaNvda && NvdaSpeech.Known) return NvdaSpeech.Waiting && now < _nvdaCapAt;
                // A Prism backend that can say whether it is speaking is asked; a line only just sent may not show yet.
                var prism = _engine as PrismEngine;
                if (prism != null && now >= _sentAt + 0.15f)
                {
                    var speaking = prism.Speaking;
                    if (speaking.HasValue) return speaking.Value;
                }
                return now < _quietAt;
            }
        }

        public static void ClearHistory() => _history.Clear();

        public static void Initialize(bool enableSapiFallback = true)
        {
            if (_initialized) return;
            _initialized = true;
            if (enableSapiFallback)
            {
                try { UniversalSpeechBackend.speechSetValue(SP_ENABLE_NATIVE_SPEECH, 1); }
                catch (Exception ex) { ModLog.Warn("Speech.Initialize SAPI toggle failed", ex); }
            }
        }

        // Lines to say, each as its own queued call, right after the next line that contains key
        // (a long dialog: its first sentence goes out with the title, the rest follow). Dropped if that
        // line has not been said within 2 seconds.
        static string _thenKey;
        static List<string> _then;
        static float _thenUntil;

        public static void Then(string key, List<string> rest)
        {
            _thenKey = key;
            _then = rest;
            _thenUntil = UnityEngine.Time.unscaledTime + 2f;
        }

        public static void Say(string text, bool interrupt = true)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            SayOne(text, interrupt);
            if (_then == null) return;
            if (UnityEngine.Time.unscaledTime > _thenUntil) { _then = null; return; }
            if (_thenKey == null || !text.Contains(_thenKey)) return;
            var rest = _then;
            _then = null;
            foreach (var line in rest) SayOne(line, false, false);
            TextReview.Spoken(text + " " + string.Join(" ", rest.ToArray()));
        }

        static void SayOne(string text, bool interrupt, bool review = true)
        {
            if (string.IsNullOrWhiteSpace(text)) return;

            Record(text);
            MelonLogger.Msg("Said: " + text);
            if (review) TextReview.Spoken(text);
            float now = UnityEngine.Time.unscaledTime;
            float estimate = 0.3f + text.Length / 18f;
            _quietAt = (interrupt ? now : Math.Max(now, _quietAt)) + estimate;
            _sentAt = now;
            if (Quiet) { _viaNvda = false; return; }

            try
            {
                if (_engineId == SpeechEngines.Universal && NvdaSpeech.TrySay(text, interrupt))
                {
                    _nvdaCapAt = (interrupt || !_viaNvda ? now : Math.Max(now, _nvdaCapAt)) + estimate * 2f + 2f;
                    _viaNvda = true;
                    return;
                }
                _viaNvda = false;
                _engine.Say(text, interrupt);
            }
            catch (DllNotFoundException)
            {
                MelonLogger.Error(
                    _engine.Name + " could not be loaded. UniversalSpeech needs UniversalSpeech.dll (plus nvdaControllerClient.dll and ZDSRAPI.dll) "
                    + "and Prism needs prism.dll, in the GAME ROOT (not Mods\\).");
            }
            catch (Exception ex)
            {
                ModLog.Warn("Speech.Say failed", ex);
            }
        }

        public static void Stop()
        {
            NvdaSpeech.Stop();
            try { _engine.Stop(); } catch { }
        }

        static void Record(string text)
        {
            if (_history.Count >= HistoryCapacity) _history.RemoveAt(0);
            _history.Add(text);
        }
    }
}
