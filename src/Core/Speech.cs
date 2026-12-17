using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using MelonLoader;

namespace YargAccess
{
    public static class Speech
    {
        const string Dll = "UniversalSpeech.dll";

        [DllImport(Dll, CharSet = CharSet.Unicode, EntryPoint = "speechSay")]
        static extern int speechSay([MarshalAs(UnmanagedType.LPWStr)] string text, int interrupt);

        [DllImport(Dll, EntryPoint = "speechStop")]
        static extern int speechStop();

        [DllImport(Dll, EntryPoint = "speechSetValue")]
        static extern int speechSetValue(int what, int value);

        const int SP_ENABLE_NATIVE_SPEECH = 0xFFFF;

        static bool _initialized;

        const int HistoryCapacity = 64;
        static readonly List<string> _history = new List<string>(HistoryCapacity);

        public static string LastSpoken => _history.Count > 0 ? _history[_history.Count - 1] : "";

        public static IReadOnlyList<string> History => _history;

        // Test mode (YARGACCESS_QUIET=1 in the environment): lines are recorded in History but not spoken,
        // and Mod mutes all game audio.
        public static readonly bool Quiet = Environment.GetEnvironmentVariable("YARGACCESS_QUIET") == "1";

        static float _quietAt, _nvdaCapAt;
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
                try { speechSetValue(SP_ENABLE_NATIVE_SPEECH, 1); }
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

        // layer: the player's cue layer for a line that is about one player (star power, a streak). It decides where the line goes: the
        // screen reader, or SAPI on that player's own output (see Route). With no layer the line is a menu's, or the whole song's, and
        // the menu speech mode decides.
        public static void Say(string text, bool interrupt = true, CueLayer layer = null)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            SayOne(text, interrupt, true, layer);
            if (_then == null) return;
            if (UnityEngine.Time.unscaledTime > _thenUntil) { _then = null; return; }
            if (_thenKey == null || !text.Contains(_thenKey)) return;
            var rest = _then;
            _then = null;
            foreach (var line in rest) SayOne(line, false, false, layer);
            TextReview.Spoken(text + " " + string.Join(" ", rest.ToArray()));
        }

        static void SayOne(string text, bool interrupt, bool review = true, CueLayer layer = null)
        {
            if (string.IsNullOrWhiteSpace(text)) return;

            Record(text);
            MelonLogger.Msg("Said: " + text);
            if (review && (layer == null || layer.Owner == null)) TextReview.Spoken(text);
            if (!Quiet && ViaSapi(text, interrupt, layer)) return;
            float now = UnityEngine.Time.unscaledTime;
            float estimate = 0.3f + text.Length / 18f;
            _quietAt = (interrupt ? now : Math.Max(now, _quietAt)) + estimate;
            if (Quiet) { _viaNvda = false; return; }

            try
            {
                if (NvdaSpeech.TrySay(text, interrupt))
                {
                    _nvdaCapAt = (interrupt || !_viaNvda ? now : Math.Max(now, _nvdaCapAt)) + estimate * 2f + 2f;
                    _viaNvda = true;
                    return;
                }
                _viaNvda = false;
                speechSay(text, interrupt ? 1 : 0);
            }
            catch (DllNotFoundException)
            {
                MelonLogger.Error(
                    "UniversalSpeech.dll not found. Copy it (plus nvdaControllerClient.dll and ZDSRAPI.dll) "
                    + "to the GAME ROOT (not Mods\\).");
            }
            catch (Exception ex)
            {
                ModLog.Warn("Speech.Say failed", ex);
            }
        }

        // Speaks the line with SAPI when that is where it goes: false when it goes to the screen reader. Never throws.
        //  - A line with no layer is a menu's (or the song's): the Menu Speech Mode decides, and SAPI speaks on the main output.
        //  - A line for a player: the profile's In-game Speech Mode (or the menu's, with "uses menu settings"), on that player's own
        //    output. On the main output unless several people play and some profile's in-song speech is on Auto (see
        //    CueLayer.MainSapiAllowed): a screen reader may be saying lines there, and nothing can tell which output it uses.
        //  - Without prism.dll, or when SAPI will not start, the line goes to the screen reader.
        static bool ViaSapi(string text, bool interrupt, CueLayer layer)
        {
            try
            {
                string mode;
                YargAccess.Audio.SapiConfig voice;
                int device = 0;
                if (layer == null) { mode = ModSettings.MenuMode(); voice = ModSettings.MenuVoice(); }
                else
                {
                    var s = layer.Settings;
                    mode = s.SpeechMode;
                    voice = s.SapiVoice;
                    device = layer.Device;
                    if (device <= 0 && !CueLayer.MainSapiAllowed()) return false;
                }
                if (mode != "sapi") return false;
                return YargAccess.Audio.Sapi.Say(text, interrupt, device, voice);
            }
            catch (Exception ex) { ModLog.Warn("Speech.ViaSapi", ex); return false; }
        }

        public static void Stop()
        {
            try { YargAccess.Audio.Sapi.StopAll(); } catch { }
            NvdaSpeech.Stop();
            try { speechStop(); } catch { }
        }

        static void Record(string text)
        {
            if (_history.Count >= HistoryCapacity) _history.RemoveAt(0);
            _history.Add(text);
        }
    }
}
