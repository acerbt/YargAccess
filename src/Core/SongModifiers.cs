using System;
using System.Collections.Generic;

namespace YargAccess
{
    // Settings kept per song, set on the difficulty screen: the Listen and Repeat call length and the
    // key the note sounds play in. Saved by song hash in the SongModifiers preference as
    // "hash=call,key;...", where call 0 is the Call Length setting and key -1 follows the song.
    public static class SongModifiers
    {
        class Entry { public int Call; public int Key = -1; }

        static Dictionary<string, Entry> _all;

        static Dictionary<string, Entry> All()
        {
            if (_all != null) return _all;
            _all = new Dictionary<string, Entry>();
            var raw = ModSettings.SongModifiersPref != null ? ModSettings.SongModifiersPref.Value : "";
            foreach (var item in (raw ?? "").Split(';'))
            {
                int eq = item.LastIndexOf('=');
                if (eq <= 0) continue;
                var v = item.Substring(eq + 1).Split(',');
                int call, key;
                if (v.Length < 2 || !int.TryParse(v[0], out call) || !int.TryParse(v[1], out key)) continue;
                if (call != 1 && call != 2 && call != 4) call = 0;
                if (key < 0 || key > 23) key = -1;
                _all[item.Substring(0, eq)] = new Entry { Call = call, Key = key };
            }
            return _all;
        }

        static void Save()
        {
            var parts = new List<string>();
            foreach (var kv in All())
                if (kv.Value.Call != 0 || kv.Value.Key != -1) parts.Add(kv.Key + "=" + kv.Value.Call + "," + kv.Value.Key);
            ModSettings.SongModifiersPref.Value = string.Join(";", parts.ToArray());
            ModSettings.Save();
        }

        // The hash of the song chosen in the library (the one the difficulty screen is for, or playing).
        public static string CurrentHash
        {
            get
            {
                try
                {
                    var song = YARG.GlobalVariables.State.CurrentSong;
                    return song != null ? song.Hash.ToString() : null;
                }
                catch { return null; }
            }
        }

        static Entry Get(string hash)
        {
            Entry e;
            return hash != null && All().TryGetValue(hash, out e) ? e : null;
        }

        static Entry GetOrAdd(string hash)
        {
            Entry e;
            if (!All().TryGetValue(hash, out e)) All()[hash] = e = new Entry();
            return e;
        }

        // This song's call length in bars, or 0 when it uses the Call Length setting.
        public static int CallLength(string hash) { var e = Get(hash); return e != null ? e.Call : 0; }

        // The call length a song is played with: its own, else the Call Length setting.
        public static int EffectiveCallLength(string hash)
        {
            int own = CallLength(hash);
            return own > 0 ? own : AccessSettings.ForPlayerOne().CallLength;
        }

        // This song's key for the note sounds as tonic * 2 + (1 for minor), or -1 to follow the song.
        public static int Key(string hash) { var e = Get(hash); return e != null ? e.Key : -1; }

        public static void SetCallLength(string hash, int bars)
        {
            if (hash == null) return;
            GetOrAdd(hash).Call = bars;
            Save();
        }

        public static void SetKey(string hash, int key)
        {
            if (hash == null) return;
            GetOrAdd(hash).Key = key;
            Save();
        }
    }
}
