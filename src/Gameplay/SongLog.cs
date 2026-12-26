using System;
using System.Collections.Generic;
using MelonLoader;

namespace YargAccess
{
    // Logs each song once it starts: the song, practice / replay and speed, the mod's sound settings,
    // YARG's calibration, and every player (profile, instrument, difficulty, engine preset, modifiers,
    // devices). "It sounds wrong" and "the timing is off" reports mostly come down to these.
    public static class SongLog
    {
        static bool _logged;

        public static void Reset()
        {
            _logged = false;
            InputLog.Finish();
        }

        public static void Tick()
        {
            if (_logged || !GameplayContext.InGameplay) return;
            var gm = GameplayContext.Manager;
            if (gm == null || !gm.IsSongStarted) return;
            _logged = true;
            try { MelonLogger.Msg(Describe(gm)); }
            catch (Exception ex) { ModLog.Warn("SongLog", ex); }
            InputLog.Start(gm);
        }

        static string Describe(YARG.Gameplay.GameManager gm)
        {
            var lines = new List<string>();
            var song = gm.Song;
            lines.Add("Song started: " + (song != null ? song.Name + " by " + song.Artist : "?")
                + (gm.IsPractice ? ", practice" : "") + (gm.IsReplay ? ", replay" : "")
                + ", speed " + Math.Round(gm.SongSpeed * 100) + " %");

            lines.Add("Mod settings: " + Try(() =>
                "Play Style " + (AccessSettings.Current.ListenAndRepeat ? "Listen and Repeat" : AccessSettings.Current.VisibleCues ? "Visible Cues" : "Play What You Hear")
                + ", Call Length " + AccessSettings.Current.CallLength
                + ", Duck Music " + (AccessSettings.Current.DuckMusic ? AccessSettings.Current.DuckAmount + "%" : "off")
                + ", Look-ahead " + CueLead.Describe(false)
                + ", Drums Look-ahead " + CueLead.Describe(true)
                + ", Beat Ticks " + OnOff(AccessSettings.Current.BeatTicks)
                + ", Note Sound Key " + (AccessSettings.Current.FollowSongKey ? "follows the song" : "same for every song")
                + ", Held Note Sound " + (AccessSettings.Current.NoiseHolds ? "noise" : "tone")
                + ", Long Holds " + (AccessSettings.Current.LongHoldsOn
                    ? (AccessSettings.Current.LongHoldBookend ? "bookend" : "start only") + " after " + AccessSettings.Current.LongHoldAfterSeconds
                      + " s to " + Math.Round(AccessSettings.Current.LongHoldLevel * 100) + "% over " + AccessSettings.Current.LongHoldFadeSeconds + " s"
                    : "off")
                + ", Cue Repeated Notes " + OnOff(AccessSettings.Current.CueRepeats)
                + ", hit bar " + (AccessSettings.Current.LaneLeadIn ? "lane lead-in " + AccessSettings.Current.LeadInSeconds * 1000 + " ms from " + AccessSettings.Current.LeadInStartPercent + "%, noise " + AccessSettings.Current.LeadInNoisePercent + "%, click " + (AccessSettings.Current.LeadInClickInLane ? "in lane" : "centred") : "classic sweep")
                + ", Mono Sound " + OnOff(AccessSettings.Current.MonoCues)
                + ", Announce Time Signatures " + OnOff(AccessSettings.Current.TimeSignatureSpeech)
                + ", Speak Stage Events " + OnOff(AccessSettings.Current.StageEventSpeech)
                + ", Pitch Guide " + OnOff(AccessSettings.Current.PitchGuide)
                + ", Pitch Feedback " + OnOff(AccessSettings.Current.PitchFeedback)
                + ", Speech During Songs " + AccessSettings.Current.InSongSpeech
                + ", cues master volume " + AccessSettings.Current.CueVolume
                + ", BASS global volumes (10000 is full): samples " + Try(() => ManagedBass.Bass.GlobalSampleVolume.ToString())
                + ", streams " + Try(() => ManagedBass.Bass.GlobalStreamVolume.ToString())
                + ", output " + Try(() => ManagedBass.Bass.Volume.ToString("0.00"))));

            lines.Add("YARG settings: " + Try(() =>
            {
                var s = YARG.Settings.SettingsManager.Settings;
                return "audio calibration " + s.AudioCalibration.Value + " ms, video calibration "
                    + s.VideoCalibration.Value + " ms, account for hardware latency " + OnOff(s.AccountForHardwareLatency.Value)
                    + ", playback buffer " + s.PlaybackBufferLength.Value;
            }));

            int i = 0;
            foreach (var bp in gm.Players)
            {
                i++;
                var p = bp?.Player;
                if (p == null) continue;
                lines.Add("Player " + i + ": " + Try(() =>
                {
                    var pr = p.Profile;
                    return pr.Name + (pr.IsBot ? " (bot)" : "") + (p.IsReplay ? " (from the replay)" : "") + ", " + pr.CurrentInstrument + ", " + pr.CurrentDifficulty
                        + ", engine " + Try(() => p.EnginePreset != null ? p.EnginePreset.Name : "?")
                        + ", modifiers " + pr.CurrentModifiers
                        + (pr.LeftyFlip ? ", lefty flip" : "")
                        + ", part " + (ListenRepeat.SizeOf(pr) > 0 ? "cut (Listen and Repeat)" : "whole chart")                        + ", input calibration " + pr.InputCalibrationMilliseconds + " ms"
                        + ", devices: " + (p.IsReplay ? "none" : Try(() => SessionLog.Devices(p)));
                }));
            }
            return string.Join("\n  ", lines);
        }

        static string OnOff(bool b) => b ? "on" : "off";

        static string Try(Func<string> f)
        {
            try { return f(); }
            catch (Exception ex) { return "unknown (" + ex.GetType().Name + ")"; }
        }
    }
}
