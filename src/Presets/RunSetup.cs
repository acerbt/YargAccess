using System;

namespace YargAccess
{
    // What belongs to one visit to the ready menu: the cue output each player picked and the play style they were given for it. It lasts
    // through restarts, the score screen and the next songs of a show or setlist, and is forgotten when a new ready menu opens or the
    // song library is shown again.
    public static class RunSetup
    {
        public static void Forget()
        {
            try
            {
                YargAccess.Audio.CueDevices.Reset();
                YargAccess.Audio.SfxMirror.Forget();
                AccessSettings.ClearRunStyles();
            }
            catch (Exception ex) { ModLog.Warn("RunSetup.Forget", ex); }
        }
    }
}
