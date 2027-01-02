using System;
using System.IO;
using HarmonyLib;
using MelonLoader;
using YARG.Helpers;

namespace YargAccess.Patches
{
    // YARG 0.16 only looks for setlists where its own new launcher says, or where -download-location does. A
    // copy started by hand is told neither, so before a song scan it is pointed at the usual content folder.
    [HarmonyPatch(typeof(YARG.Song.SongContainer), "RunRefresh")]
    static class SetlistPathPatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(YARG.Song.SongContainer), "RunRefresh");

        static void Prefix()
        {
            try
            {
                if (!string.IsNullOrEmpty(PathHelper.SetlistPath) && Directory.Exists(PathHelper.SetlistPath)) return;
                var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YARC");
                if (!Directory.Exists(Path.Combine(root, "Setlists"))) return;
                PathHelper.SetPathsFromDownloadLocation(root);
                MelonLogger.Msg("Setlists taken from " + root);
            }
            catch (Exception ex) { ModLog.Warn("SetlistPathPatch", ex); }
        }
    }
}
