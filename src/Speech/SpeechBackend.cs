using System;
using System.Runtime.InteropServices;

namespace YargAccess
{
    // Something that can say a line: a screen reader through UniversalSpeech, or a Prism backend. Speech keeps the queue, history, review
    // text and timing; a backend only speaks and stops.
    internal interface ISpeechBackend
    {
        string Name { get; }
        bool Say(string text, bool interrupt);
        void Stop();
    }

    // The engine the mod has always used: UniversalSpeech.dll (screen readers, with SAPI as its fallback).
    internal sealed class UniversalSpeechBackend : ISpeechBackend
    {
        const string Dll = "UniversalSpeech.dll";

        [DllImport(Dll, CharSet = CharSet.Unicode, EntryPoint = "speechSay")]
        static extern int speechSay([MarshalAs(UnmanagedType.LPWStr)] string text, int interrupt);

        [DllImport(Dll, EntryPoint = "speechStop")]
        static extern int speechStop();

        [DllImport(Dll, EntryPoint = "speechSetValue")]
        public static extern int speechSetValue(int what, int value);

        public string Name { get { return "UniversalSpeech"; } }

        public bool Say(string text, bool interrupt) { speechSay(text, interrupt ? 1 : 0); return true; }

        public void Stop() { try { speechStop(); } catch { } }
    }

    // Which engine says the lines. The choices are the values of the Speech Engine setting.
    internal static class SpeechEngines
    {
        public const string Universal = "universal";
        public const string PrismAuto = "prism";
        public const string PrismSapi = "prism-sapi";

        // null when the engine cannot be started (the DLL is missing, no such backend); the caller keeps what it had.
        public static ISpeechBackend Make(string id)
        {
            if (id == PrismAuto) return PrismEngine.Open(0);
            if (id == PrismSapi) return PrismEngine.Open(PrismNative.BackendSapi);
            return new UniversalSpeechBackend();
        }
    }
}
