using System;
using YARG.Player;

namespace YargAccess
{
    // Whose part makes note sounds: one player only, player one. That is the first
    // live human in the band's order, else the first live bot, else (watching a replay) the replay's
    // first human, else its first bot. In Play With Replay the replay's players are never player one
    // while anyone plays live. The other players play without note sounds.
    public static class SoundOwner
    {
        // Does this layer skip this player's part? A layer that belongs to a player plays only that player's part; player
        // one's layer (no owner) plays player one's.
        public static bool Skip(YargPlayer p, CueLayer layer)
        {
            if (p == null || p.Profile == null) return true;
            if (layer != null && layer.Owner != null) return !ReferenceEquals(layer.Owner, p);
            return Skip(p);
        }

        public static bool Skip(YargPlayer p)
        {
            if (p == null || p.Profile == null) return true;
            try
            {
                var one = PlayerOne();
                return one != null && !ReferenceEquals(one, p);
            }
            catch (Exception ex) { ModLog.Warn("SoundOwner.Skip", ex); return false; }
        }

        public static YargPlayer PlayerOne()
        {
            var gm = GameplayContext.Manager;
            if (gm == null) return null;
            // While a song is loading the manager can exist before its player list does.
            var players = gm.Players;
            if (players == null) return null;
            YargPlayer best = null;
            int bestRank = -1;
            foreach (var bp in players)
            {
                var q = bp != null ? bp.Player : null;
                if (q == null || q.Profile == null) continue;
                int rank = (q.IsReplay ? 0 : 2) + (q.Profile.IsBot ? 0 : 1);
                if (rank > bestRank) { best = q; bestRank = rank; }
            }
            return best;
        }
    }
}
