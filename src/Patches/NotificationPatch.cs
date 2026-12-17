using System;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using YARG.Gameplay.HUD;

namespace YargAccess.Patches
{
    [HarmonyPatch(typeof(TextNotificationQueue), nameof(TextNotificationQueue.Enqueue))]
    static class NotificationPatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(TextNotificationQueue), "Enqueue");

        static string _last;
        static float _lastAt = -10f;

        // Each player's pop-ups have a queue of their own (the TextNotifications of their track or vocals HUD). It is tied to its player
        // when YARG puts the player's name on the HUD, so a pop-up is said for the player it is about. A queue not tied to anyone yet
        // is taken to be player one's, as before.
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, YARG.Player.YargPlayer> _owners =
            new System.Runtime.CompilerServices.ConditionalWeakTable<object, YARG.Player.YargPlayer>();

        internal static void Own(object hud, YARG.Player.YargPlayer player)
        {
            try
            {
                if (hud == null || player == null) return;
                var notifications = AccessTools.Field(hud.GetType(), "_textNotifications")?.GetValue(hud);
                var queue = notifications == null ? null : AccessTools.Field(notifications.GetType(), "_notificationQueue")?.GetValue(notifications);
                if (queue == null) return;
                _owners.Remove(queue);
                _owners.Add(queue, player);
            }
            catch (Exception ex) { ModLog.Warn("NotificationPatch.Own", ex); }
        }

        static void Prefix(TextNotificationQueue __instance, TextNotification notification)
        {
            try
            {
                if (!GameplayContext.InGameplay) return;
                var text = TextUtil.Clean(notification.Text);
                if (string.IsNullOrEmpty(text)) return;
                if (text.ToUpperInvariant() == text && text.ToLowerInvariant() != text)
                    text = SentenceCase(text);

                // Whose pop-up it is: that player's layer. A player with no layer (Visible Cues) has no speech.
                var layer = CueLayer.One;
                YARG.Player.YargPlayer owner;
                if (__instance != null && _owners.TryGetValue(__instance, out owner)) layer = CueLayer.For(owner);
                if (layer == null || !layer.Speaks) return;

                if (!ShouldSpeak(notification.Type, layer)) return;
                float now = Time.unscaledTime;
                string key = layer.GetHashCode() + ":" + text;
                if (key == _last && now - _lastAt < 1f) return;
                _last = key;
                _lastAt = now;
                Speech.Say(text, false, layer);
            }
            catch (Exception ex) { ModLog.Warn("NotificationPatch", ex); }
        }

        // By the notification's type, not its text: YARG shows the text in its own language.
        static bool ShouldSpeak(TextNotificationType type, CueLayer layer)
        {
            var mode = layer.Settings.InSongSpeech;
            if (mode == "off") return false;
            if (mode == "all" || layer.Vocals.Active) return true;
            return type == TextNotificationType.StarPowerReady || type == TextNotificationType.FullCombo || type == TextNotificationType.NewHighScore;
        }

        static string SentenceCase(string text)
        {
            var lower = text.ToLowerInvariant();
            return char.IsLetter(lower[0]) ? char.ToUpperInvariant(lower[0]) + lower.Substring(1) : lower;
        }
    }

    // YARG puts a player's name on their track (or vocals HUD) as the song starts: that ties the pop-up queue of the HUD to the player.
    [HarmonyPatch(typeof(TrackView), "ShowPlayerName")]
    static class TrackViewOwnerPatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(TrackView), "ShowPlayerName");
        static void Postfix(TrackView __instance, YARG.Player.YargPlayer player) { NotificationPatch.Own(__instance, player); }
    }

    [HarmonyPatch(typeof(VocalsPlayerHUD), "ShowPlayerName")]
    static class VocalsHudOwnerPatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(VocalsPlayerHUD), "ShowPlayerName");
        static void Postfix(VocalsPlayerHUD __instance, YARG.Player.YargPlayer player) { NotificationPatch.Own(__instance, player); }
    }
}
