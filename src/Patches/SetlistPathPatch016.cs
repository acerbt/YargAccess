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

        static void Prefix(ref bool quick)
        {
            try
            {
                if (string.IsNullOrEmpty(PathHelper.SetlistPath) || !Directory.Exists(PathHelper.SetlistPath))
                {
                    var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YARC");
                    if (!Directory.Exists(Path.Combine(root, "Setlists"))) return;
                    PathHelper.SetPathsFromDownloadLocation(root);
                    MelonLogger.Msg("Setlists taken from " + root);
                }

                // The scan at startup only reloads the saved song list, which would leave these songs out
                // until the player thought to scan by hand.
                if (quick && CacheIsMissing(PathHelper.SetlistPath))
                {
                    quick = false;
                    MelonLogger.Msg("The saved song list is missing setlist songs, so the songs are scanned in full");
                }
            }
            catch (Exception ex) { ModLog.Warn("SetlistPathPatch", ex); }
        }

        /// <summary>True if the saved song list has nothing from the setlist folder, or a setlist was installed since.</summary>
        static bool CacheIsMissing(string setlists)
        {
            if (!File.Exists(PathHelper.SongCachePath)) return false;   // The game scans in full by itself.
            var installed = Directory.GetDirectories(setlists);
            if (installed.Length == 0) return false;

            var written = File.GetLastWriteTimeUtc(PathHelper.SongCachePath);
            foreach (var setlist in installed)
            {
                var songs = Path.Combine(setlist, "installation");
                if (Directory.Exists(songs) && Directory.GetLastWriteTimeUtc(songs) > written) return true;
            }

            // Paths are stored in the list as plain UTF-8.
            var cache = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(PathHelper.SongCachePath));
            return cache.IndexOf(setlists, StringComparison.OrdinalIgnoreCase) < 0;
        }
    }
}
