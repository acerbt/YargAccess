using System;

namespace YargAccess
{
    // What belongs to one run only: the cue output each player picked and the play style they were given for it.
    public static class RunSetup
    {
        // Set when the song is handing off to another run of the gameplay scene (Restart, Play Again): the setup stays for it.
        public static bool KeepForNext;

        public static void Forget()
        {
            try
            {
                YargAccess.Audio.CueDevices.Reset();
                AccessSettings.ClearRunStyles();
            }
            catch (Exception ex) { ModLog.Warn("RunSetup.Forget", ex); }
        }
    }
}
