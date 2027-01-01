using YARG.Input.Bindings;
using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using YARG.Core.Input;
using YARG.Input;
using YARG.Player;

namespace YargAccess
{
    // Counts each human player's button presses during a song, by bind, and writes one line per player
    // when the song ends: "Inputs, New Profile: Green Fret 40, Strum Down 3". It shows at once whether
    // someone strummed, pressed the wrong buttons, or nothing reached the game.
    public static class InputLog
    {
        class Watch
        {
            public YargPlayer Player;
            public GameInputProcessed Handler;
            public readonly Dictionary<int, int> Presses = new Dictionary<int, int>();
            public int Other;
        }

        static readonly List<Watch> _watches = new List<Watch>();

        public static void Start(YARG.Gameplay.GameManager gm)
        {
            Finish();
            try
            {
                foreach (var bp in gm.Players)
                {
                    var p = bp != null ? bp.Player : null;
                    if (p == null || p.Profile.IsBot || p.IsReplay || p.DeviceInfo == null) continue;
                    var w = new Watch { Player = p };
                    w.Handler = (ref GameInput input) =>
                    {
                        if (input.Button)
                        {
                            int n;
                            w.Presses.TryGetValue(input.Action, out n);
                            w.Presses[input.Action] = n + 1;
                        }
                        else if (input.Integer != 0 || input.Axis != 0f) w.Other++;
                    };
                    p.DeviceInfo.SubscribeToGameplayInputs(w.Handler);
                    _watches.Add(w);
                }
            }
            catch (Exception ex) { ModLog.Warn("InputLog.Start", ex); }
        }

        public static void Finish()
        {
            foreach (var w in _watches)
            {
                try
                {
                    var p = w.Player;
                    p.DeviceInfo.UnsubscribeFromGameplayInputs(w.Handler);
                    var sets = Binds.Devices(p).Select(d => Binds.Set(p, d, p.Profile.GameMode)).Where(s => s != null).ToList();
                    var parts = w.Presses.OrderBy(kv => kv.Key).Select(kv =>
                    {
                        var b = sets.SelectMany(s => s.Bindings.Values).FirstOrDefault(x => x.Action == kv.Key);
                        return (b != null ? b.Name : "action " + kv.Key) + " " + kv.Value;
                    }).ToList();
                    if (w.Other > 0) parts.Add("other input changes " + w.Other);
                    MelonLogger.Msg("Inputs, " + p.Profile.Name + ": " + (parts.Count > 0 ? string.Join(", ", parts.ToArray()) : "no presses reached the game"));
                }
                catch (Exception ex) { ModLog.Warn("InputLog.Finish", ex); }
            }
            _watches.Clear();
        }
    }
}
