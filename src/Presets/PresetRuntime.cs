using System;
using System.Collections.Generic;
using MelonLoader;
using YARG.Core.Game;

namespace YargAccess
{
    // Puts the accessibility preset of player one's profile into effect for a song, and takes it out again afterwards.
    //
    // The game reads the live settings (ModSettings), which are Global. While a song is on, they hold the preset's values instead:
    // each setting a preset holds is set to the preset's value, or to its own default when the preset does not list it, without
    // calling the setting's change handler, so nothing is saved and Global's stored values on disk and in the preferences are never
    // touched. The song's own cue sounds are then rebuilt for the values that need it (ModSettings.ApplyEffects). When the song is
    // over (or the scene changes) Global's values are put back the same way. Only player one's preset is used for now, as the cue
    // sounds, the note sounds and the speech belong to player one until the cue layers (one set of cues for each player) exist;
    // each player will read the preset of their own profile then, and this overlay goes away (ACCESSIBILITY-PRESETS-DESIGN.md).
    //
    // While the editor shows Global during a song, the overlay is lifted (Suspend) so the rows show and change Global itself, and put
    // back when the editor closes (Tick) or another preset is chosen (Resume).
    public static class PresetRuntime
    {
        static AccPreset _active;
        static Dictionary<string, string> _global;
        static bool _suspended;
        static Guid _forProfile;
        static object _forManager;

        // Counts the overlays put on, so the editor can tell a song has started and choose the preset in effect.
        public static int Token { get; private set; }

        // The id of the preset in effect for the song (also while it is lifted for editing Global), null when Global is.
        public static string ActiveId { get { return _active == null ? null : _active.Id; } }

        // True while the live settings hold a preset's values.
        public static bool Overlaid { get { return _active != null && !_suspended; } }

        // The preset a profile is bound to, or null when it uses Global (or its preset is gone).
        static AccPreset Resolve(Guid profile)
        {
            string id = ProfileBindings.PresetIdFor(profile);
            return id == AccPreset.GlobalId ? null : PresetStore.Find(id);
        }

        // Every frame. Applies player one's preset once the song's players are known, and releases it when the song is over.
        public static void Tick(bool inGameplay)
        {
            try
            {
                if (!inGameplay)
                {
                    if (_active != null) Release();
                    _forManager = null;
                    return;
                }
                var gm = GameplayContext.Manager;
                if (gm == null) return;
                if (_suspended)
                {
                    if (!EditorOpen()) Resume();
                    return;
                }
                var one = SoundOwner.PlayerOne();
                if (one == null || one.Profile == null) return;
                Begin(gm, one.Profile, "tick");
            }
            catch (Exception ex) { ModLog.Warn("PresetRuntime.Tick", ex); }
        }

        // The profile whose chart is being made ready, while the song loads: used before the song starts so the settings that change
        // the chart (Play Style, Reduced Note Frequency) already read the preset. Player one only.
        public static void EnsureFor(YargProfile profile)
        {
            try
            {
                if (profile == null || !GameplayContext.InGameplay || !ListenRepeat.IsPlayerOne(profile)) return;
                var gm = GameplayContext.Manager;
                if (gm == null || _suspended) return;
                Begin(gm, profile, "chart");
            }
            catch (Exception ex) { ModLog.Warn("PresetRuntime.EnsureFor", ex); }
        }

        static void Begin(object gm, YargProfile profile, string via)
        {
            Guid id = profile.Id;
            if (ReferenceEquals(_forManager, gm) && _forProfile == id) return;
            if (_active != null) Release();
            _forManager = gm;
            _forProfile = id;
            var p = Resolve(id);
            if (p != null) Apply(p, profile.Name, via);
        }

        static bool EditorOpen()
        {
            if (SettingsPanel.IsOpen) return true;
            try
            {
                var m = YARG.Menu.Settings.SettingsMenu.Instance;
                return m != null && m.gameObject.activeInHierarchy;
            }
            catch { return false; }
        }

        static void Apply(AccPreset p, string profileName, string via)
        {
            var before = new Dictionary<string, string>();
            var changed = new HashSet<string>();
            foreach (var e in PresetStore.PresetSettings())
            {
                string now = PresetValue.Current(e.Setting);
                before[e.Id] = now;
                // The preset's value, else the setting's own default, never Global's value; and never a value the setting refuses.
                string want = p.Get(e.Id, null);
                if (want == null || !PresetValue.Valid(e.Setting, want)) want = PresetDefaults.Of(e.Id);
                if (want == null || !PresetValue.Valid(e.Setting, want)) want = now;
                if (want != now && PresetValue.Apply(e.Setting, want)) changed.Add(e.Id);
            }
            _global = before;
            _active = p;
            _suspended = false;
            Token++;
            ModSettings.ApplyEffects(changed);
            MelonLogger.Msg("PresetRuntime: " + p.Name + " in effect for " + profileName + " (" + changed.Count + " settings differ from Global), from the "
                + via);
        }

        // Puts Global's values back and ends the overlay.
        public static void Release()
        {
            try
            {
                if (_active == null) return;
                var name = _active.Name;
                Restore();
                _active = null;
                _global = null;
                _suspended = false;
                MelonLogger.Msg("PresetRuntime: " + name + " released, Global is back");
            }
            catch (Exception ex) { ModLog.Warn("PresetRuntime.Release", ex); }
        }

        static void Restore()
        {
            if (_global == null) return;
            var changed = new HashSet<string>();
            foreach (var e in PresetStore.PresetSettings())
            {
                string back;
                if (!_global.TryGetValue(e.Id, out back)) continue;
                if (PresetValue.Current(e.Setting) != back && PresetValue.Apply(e.Setting, back)) changed.Add(e.Id);
            }
            ModSettings.ApplyEffects(changed);
        }

        // The editor shows Global: lift the overlay so the live settings are Global's.
        public static void Suspend()
        {
            try
            {
                if (_active == null || _suspended) return;
                Restore();
                _suspended = true;
            }
            catch (Exception ex) { ModLog.Warn("PresetRuntime.Suspend", ex); }
        }

        // Puts the lifted overlay back, with the preset as it is stored now (it may have been edited).
        public static void Resume()
        {
            try
            {
                if (!_suspended || _active == null) return;
                var p = PresetStore.Find(_active.Id);
                var name = _active.Name;
                _active = null;
                _global = null;
                _suspended = false;
                // Global may have been edited while the overlay was lifted: it is read again.
                if (p != null) Apply(p, name, "editor");
            }
            catch (Exception ex) { ModLog.Warn("PresetRuntime.Resume", ex); }
        }

        // A preset was deleted: it is no longer in effect.
        public static void Forget(string presetId)
        {
            if (_active != null && _active.Id == presetId)
            {
                if (_suspended) { _active = null; _global = null; _suspended = false; }
                else Release();
            }
        }

        // The editor changed a value of the preset in effect: the live setting follows at once.
        public static void LiveChanged(string presetId, string id, string text)
        {
            try
            {
                if (_active == null || _suspended || _active.Id != presetId) return;
                _active.Set(id, text);
                foreach (var e in PresetStore.PresetSettings())
                {
                    if (e.Id != id) continue;
                    if (PresetValue.Apply(e.Setting, text)) ModSettings.ApplyEffects(new HashSet<string> { id });
                    return;
                }
            }
            catch (Exception ex) { ModLog.Warn("PresetRuntime.LiveChanged", ex); }
        }
    }
}
