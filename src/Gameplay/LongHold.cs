using System;
using System.Collections.Generic;
using YargAccess.Audio;

namespace YargAccess
{
    // Long Holds: a held note's tone drops to a lower level after some seconds, so a very long hold is less tiring,
    // and with Bookend it comes back up to end at full level. One per held tone; Update runs every frame.
    public sealed class LongHold
    {
        public int Channel;
        // Song times at which the tone starts and stops, and its full volume.
        public double StartAt, StopAt;
        public float Full;
        float _gain = 1f;
        bool _logged;

        // The tone's level, 0 to 1 of full. elapsed and remaining are real seconds since the start and to the end.
        public static float Gain(double elapsed, double remaining, double after, double fade, double floor, bool bookend)
        {
            double gain = 1.0 - (1.0 - floor) * Clamp((elapsed - after) / fade);
            // The way back up ends on the stop. A hold too short to reach the floor only dips part of the way.
            if (bookend) gain = Math.Max(gain, 1.0 - (1.0 - floor) * Clamp(remaining / fade));
            return (float) gain;
        }

        static double Clamp(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        public void Update(AccessSettings settings, double now, double speed)
        {
            if (Channel == 0 || !settings.LongHoldsOn) return;
            if (speed <= 0) speed = 1.0;
            float gain = Gain((now - StartAt) / speed, (StopAt - now) / speed, settings.LongHoldAfterSeconds,
                              settings.LongHoldFadeSeconds, settings.LongHoldLevel, settings.LongHoldBookend);
            if (Math.Abs(gain - _gain) < 0.004f) return;
            _gain = gain;
            bool moved = CuePlayer.SlideTo(Channel, Full * gain, 40);
            // One line for each hold that fades, so a log shows whether it happened and whether BASS took it.
            if (_logged) return;
            _logged = true;
            MelonLoader.MelonLogger.Msg("LongHold: a " + Math.Round((StopAt - StartAt) / speed, 1) + " s tone started fading"
                + (moved ? "" : ", but the volume change failed: " + ManagedBass.Bass.LastError));
        }
    }
}
