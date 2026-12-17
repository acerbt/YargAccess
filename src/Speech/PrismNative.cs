using System;
using System.Runtime.InteropServices;

namespace YargAccess
{
    // The C API of Prism (ethindp/prism, MPL-2.0, include/prism.h), called directly because the .NET binding does not target net472.
    // Declarations follow prism.h by name and order. Strings are UTF-8, bool is one byte, size_t is UIntPtr, the calling convention is
    // cdecl. The DLL is looked up like UniversalSpeech.dll: in the game root.
    internal static class PrismNative
    {
        public const string Dll = "prism.dll";

        // PrismConfig, field for field. prism_config_init fills in the defaults and the version.
        [StructLayout(LayoutKind.Sequential)]
        public struct Config
        {
            public byte Version;
            public IntPtr Registry;
            public IntPtr AvailabilityCallback;
            public IntPtr AvailabilityUserdata;
            public uint AvailabilityPollIntervalMs;
            public uint AvailabilityDebounceSamples;
            public uint AvailabilityBackoffMaxMs;
            public byte AvailabilityAutoPowerManage;
            public IntPtr AvailabilityBaselineCallback;
        }

        public const int ConfigVersion = 4;

        // PrismError
        public const int Ok = 0;

        // Backend ids (PRISM_BACKEND_*).
        public const ulong BackendInvalid = 0;
        public const ulong BackendSapi = 0x1D6DF72422CEEE66UL;
        public const ulong BackendNvda = 0x89CC19C5C4AC1A56UL;
        public const ulong BackendJaws = 0xAC3D60E9BD84B53EUL;
        public const ulong BackendOneCore = 0x6797D32F0D994CB4UL;
        public const ulong BackendUia = 0x6238F019DB678F8EUL;

        // PrismBackendFeature bits.
        public const ulong FeatureSpeak = 1UL << 2;
        public const ulong FeatureSpeakToMemory = 1UL << 3;
        public const ulong FeatureBraille = 1UL << 4;
        public const ulong FeatureOutput = 1UL << 5;
        public const ulong FeatureIsSpeaking = 1UL << 6;
        public const ulong FeatureStop = 1UL << 7;
        public const ulong FeatureSetVolume = 1UL << 10;
        public const ulong FeatureSetRate = 1UL << 12;
        public const ulong FeatureSetPitch = 1UL << 14;
        public const ulong FeatureCountVoices = 1UL << 17;
        public const ulong FeatureGetVoiceName = 1UL << 18;
        public const ulong FeatureSetVoice = 1UL << 21;
        public const ulong FeatureIsScreenReader = 1UL << 56;
        public const ulong FeatureIsSpeechEngine = 1UL << 57;
        public const ulong FeatureRequiresExplicitSelection = 1UL << 58;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void AudioCallback(IntPtr userdata, IntPtr samples, UIntPtr sampleCount, UIntPtr channels, UIntPtr sampleRate);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern Config prism_config_init();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr prism_init(ref Config cfg);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void prism_shutdown(IntPtr ctx);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern UIntPtr prism_registry_count(IntPtr ctx);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern ulong prism_registry_id_at(IntPtr ctx, UIntPtr index);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr prism_registry_name(IntPtr ctx, ulong id);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_registry_priority(IntPtr ctx, ulong id);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.U1)] public static extern bool prism_registry_exists(IntPtr ctx, ulong id);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr prism_registry_get(IntPtr ctx, ulong id);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr prism_registry_create(IntPtr ctx, ulong id);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr prism_registry_create_best(IntPtr ctx);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr prism_registry_acquire(IntPtr ctx, ulong id);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr prism_registry_acquire_best(IntPtr ctx);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void prism_backend_free(IntPtr backend);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr prism_backend_name(IntPtr backend);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern ulong prism_backend_get_features(IntPtr backend);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_initialize(IntPtr backend);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_speak(IntPtr backend, byte[] utf8Text, [MarshalAs(UnmanagedType.U1)] bool interrupt);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_speak_to_memory(IntPtr backend, byte[] utf8Text, AudioCallback callback, IntPtr userdata);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_output(IntPtr backend, byte[] utf8Text, [MarshalAs(UnmanagedType.U1)] bool interrupt);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_stop(IntPtr backend);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_is_speaking(IntPtr backend, out byte speaking);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_set_volume(IntPtr backend, float volume);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_set_rate(IntPtr backend, float rate);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_set_pitch(IntPtr backend, float pitch);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_get_volume(IntPtr backend, out float volume);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_get_rate(IntPtr backend, out float rate);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_get_pitch(IntPtr backend, out float pitch);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_refresh_voices(IntPtr backend);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_count_voices(IntPtr backend, out UIntPtr count);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_get_voice_name(IntPtr backend, UIntPtr voiceId, out IntPtr name);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_get_voice_language(IntPtr backend, UIntPtr voiceId, out IntPtr language);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_set_voice(IntPtr backend, UIntPtr voiceId);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_get_voice(IntPtr backend, out UIntPtr voiceId);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_get_channels(IntPtr backend, out UIntPtr channels);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_get_sample_rate(IntPtr backend, out UIntPtr sampleRate);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int prism_backend_get_bit_depth(IntPtr backend, out UIntPtr bitDepth);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr prism_error_string(int error);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr prism_version_string();

        public static byte[] Utf8(string text)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(text ?? "");
            var z = new byte[bytes.Length + 1];
            Buffer.BlockCopy(bytes, 0, z, 0, bytes.Length);
            return z;
        }

        public static string FromUtf8(IntPtr p)
        {
            if (p == IntPtr.Zero) return null;
            int n = 0;
            while (Marshal.ReadByte(p, n) != 0) n++;
            var bytes = new byte[n];
            Marshal.Copy(p, bytes, 0, n);
            return System.Text.Encoding.UTF8.GetString(bytes);
        }

        public static string Error(int code)
        {
            try { return code + " " + (FromUtf8(prism_error_string(code)) ?? ""); }
            catch { return code.ToString(); }
        }
    }
}
