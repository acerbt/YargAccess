using System;
using System.Collections.Generic;
using UnityEngine;
using YARG.Player;
using YARG.Settings.Types;

namespace YargAccess
{
    // The preset editor behind the rows at the top of the accessibility settings, in the F3 panel and in the YargAccess tab alike:
    // a Preset dropdown that chooses what the rows below edit (Global, a built-in preset or one you made), Copy Preset and Delete
    // Preset, and, in the Profiles category, which preset each profile plays with.
    //
    // Choosing Global shows the live settings. Choosing a preset shows a second set of settings for it (a "shadow" of each live
    // setting, the same kind with the same choices) that hold the preset's values and write to its file when changed; the live
    // settings are not touched, so editing a preset never changes how Global sounds. A built-in preset shows its values and refuses
    // changes. Which preset a profile plays with is a separate choice (ProfilePresets): choosing a preset here does not bind it.
    public static class PresetView
    {
        public const string PresetId = "Preset";
        public const string CopyId = "PresetCopy";
        public const string DeleteId = "PresetDelete";
        public const string RenameId = "PresetRename";
        public const string UseGlobalId = "PresetUseGlobal";
        public const string RestoreId = "PresetRestore";
        public const string ProfileChoiceId = "ProfileChoice";
        public const string ProfilePresetId = "ProfilePreset";

        const string Prefix = "YargAccess";
        // The rows above the Category row: the Preset dropdown and its actions. Restore Global Backup is there once there is a backup.
        public static IReadOnlyList<string> TopKeys
        {
            get
            {
                var list = new List<string> { Prefix + PresetId, Prefix + CopyId, Prefix + RenameId, Prefix + DeleteId, Prefix + UseGlobalId };
                if (PresetStore.HasGlobalBackup) list.Add(Prefix + RestoreId);
                return list;
            }
        }

        static string _chosenId = AccPreset.GlobalId;
        // The preset being edited, or null for Global (and for a preset that is gone).
        static AccPreset _chosen;
        static readonly Dictionary<string, ISettingType> _shadows = new Dictionary<string, ISettingType>(StringComparer.Ordinal);
        static int _syncedToken = -1;

        static ModSettings.NamedDropdown _preset, _profile, _bound;
        static Guid _profileId;

        public static ISettingType PresetSetting { get { return _preset; } }
        public static ISettingType ProfileSetting { get { return _profile; } }
        public static ISettingType BoundSetting { get { return _bound; } }
        public static bool EditingGlobal { get { return _chosen == null; } }
        public static bool CanDelete { get { return _chosen != null && !_chosen.ReadOnly && !_chosen.IsStock; } }

        // Makes the dropdowns. Called once by ModSettings.Init, before the rows are registered.
        public static void CreateSettings()
        {
            _preset = new ModSettings.NamedDropdown(AccPreset.GlobalId, v => Choose(v));
            _profile = new ModSettings.NamedDropdown("", v =>
            {
                Guid g;
                if (!Guid.TryParse(v, out g)) return;
                _profileId = g;
                ShowBinding();
            });
            _bound = new ModSettings.NamedDropdown(AccPreset.GlobalId, v => Bind(v));
            // Something to show until the lists are read (RefreshRows runs whenever a list of rows is made).
            _preset.Add(AccPreset.GlobalId, Loc.T("Global"));
            _bound.Add(AccPreset.GlobalId, Loc.T("Global"));
            _profile.Add("", Loc.T("No profiles"));
        }

        // Brings the dropdowns up to date with the presets on disk and the profiles in the game. Called whenever a list of rows is made.
        public static void RefreshRows()
        {
            try
            {
                if (_preset == null) return;
                ModSettings.RefreshBeatTickSounds();
                var presets = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(AccPreset.GlobalId, Loc.T("Global")) };
                foreach (var p in PresetStore.All()) presets.Add(new KeyValuePair<string, string>(p.Id, p.Name));

                // A preset that is gone (deleted by hand) is no longer chosen.
                if (_chosenId != AccPreset.GlobalId && PresetStore.Find(_chosenId) == null) Choose(AccPreset.GlobalId, false);
                SyncToSong();
                _preset.ReplaceOptions(presets, _chosenId);
                _bound.ReplaceOptions(presets, AccPreset.GlobalId);

                var profiles = new List<KeyValuePair<string, string>>();
                var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var pr in PlayerContainer.Profiles)
                {
                    if (pr == null) continue;
                    string name = string.IsNullOrEmpty(pr.Name) ? Loc.T("Profile") : pr.Name, label = name;
                    int n;
                    seen.TryGetValue(name, out n);
                    seen[name] = n + 1;
                    if (n > 0) label = name + " " + (n + 1);
                    profiles.Add(new KeyValuePair<string, string>(pr.Id.ToString(), label));
                }
                if (profiles.Count == 0) profiles.Add(new KeyValuePair<string, string>("", Loc.T("No profiles")));
                string pick = profiles[0].Key;
                foreach (var kv in profiles) if (kv.Key == _profileId.ToString()) pick = kv.Key;
                Guid g;
                _profileId = Guid.TryParse(pick, out g) ? g : Guid.Empty;
                _profile.ReplaceOptions(profiles, pick);
                ShowBinding();
            }
            catch (Exception ex) { ModLog.Warn("PresetView.RefreshRows", ex); }
        }

        // In a song with a preset in effect the editor starts on that preset, so what is on screen is what is playing.
        static void SyncToSong()
        {
            if (_syncedToken == AccessSettings.Changes) return;
            _syncedToken = AccessSettings.Changes;
            var now = AccessSettings.Current;
            if (!now.IsGlobal && now.Id != _chosenId) Choose(now.Id, false);
        }

        // What the Preset for this profile row shows: the preset the chosen profile is bound to.
        static void ShowBinding()
        {
            if (_bound == null) return;
            string id = _profileId == Guid.Empty ? AccPreset.GlobalId : ProfilePresets.PresetIdFor(_profileId);
            _bound.SetValueWithoutNotify(id);
        }

        static void Bind(string presetId)
        {
            if (_profileId == Guid.Empty) { MenuAnnouncer.SayShown(Loc.T("No profiles")); return; }
            string name = "";
            foreach (var pr in PlayerContainer.Profiles) if (pr != null && pr.Id == _profileId) { name = pr.Name; break; }
            ProfilePresets.Set(_profileId, name, presetId);
        }

        // Chooses what the rows below edit. Nothing is swapped into the live settings: a preset in effect in a song is read from its
        // file (AccessSettings), so editing it takes effect at once, and editing Global leaves the song as it is.
        public static void Choose(string id) { Choose(id, true); }

        static void Choose(string id, bool refresh)
        {
            try
            {
                AccPreset p = id == AccPreset.GlobalId || string.IsNullOrEmpty(id) ? null : PresetStore.Find(id);
                if (p == null) id = AccPreset.GlobalId;
                _chosenId = id;
                _chosen = p;
                _shadows.Clear();
                if (refresh) ModSettings.RebuildTab();
            }
            catch (Exception ex) { ModLog.Warn("PresetView.Choose", ex); }
        }

        // The setting a row shows: the live one for Global and for rows that are not in a preset, the preset's shadow of it otherwise.
        public static ISettingType Shown(string key, ISettingType live)
        {
            try
            {
                if (_chosen == null || live == null || key == null) return live;
                if (!key.StartsWith(Prefix, StringComparison.Ordinal)) return live;
                string id = key.Substring(Prefix.Length);
                var def = SettingsRegistry.Find(id);
                if (def == null || !def.InPreset || def.Kind != SettingKind.Setting) return live;
                ISettingType shadow;
                if (_shadows.TryGetValue(key, out shadow)) return shadow;
                shadow = MakeShadow(id, live);
                if (shadow == null) return live;
                _shadows[key] = shadow;
                return shadow;
            }
            catch (Exception ex) { ModLog.Warn("PresetView.Shown", ex); return live; }
        }

        // A setting of the same kind and choices as the live one, holding the chosen preset's value for it.
        static ISettingType MakeShadow(string id, ISettingType live)
        {
            string text = _chosen.Get(id, null);
            if (text == null || !PresetValue.Valid(live, text)) text = PresetDefaults.Of(id);
            if (text == null || !PresetValue.Valid(live, text)) text = PresetValue.Current(live);

            var toggle = live as ToggleSetting;
            if (toggle != null)
            {
                var t = new ToggleSetting(bool.Parse(text), null);
                t.OnChange = v => Edited(id, t, AccPreset.ToText(v));
                return t;
            }
            var slider = live as SliderSetting;
            if (slider != null)
            {
                var s = new SliderSetting(float.Parse(text, System.Globalization.CultureInfo.InvariantCulture), slider.Min, slider.Max, null);
                s.OnChange = v => Edited(id, s, AccPreset.ToText(v));
                return s;
            }
            var drop = live as ModSettings.NamedDropdown;
            if (drop != null)
            {
                ModSettings.NamedDropdown d = null;
                d = drop.CloneWith(text, v => Edited(id, d, v));
                return d;
            }
            return null;
        }

        // A row of the chosen preset was changed: written to its file, and put into effect now when it is the preset in the song.
        // A built-in preset refuses, and the row goes back.
        static void Edited(string id, ISettingType shadow, string text)
        {
            try
            {
                if (_chosen == null || _chosen.ReadOnly || _chosen.IsStock)
                {
                    string old = _chosen == null ? null : _chosen.Get(id, PresetDefaults.Of(id));
                    if (old != null) PresetValue.Apply(shadow, old);
                    MenuAnnouncer.SayShown(Loc.T("Built-in presets can't be changed. Copy it to change it."));
                    return;
                }
                _chosen.Set(id, text);
                if (!PresetStore.Save(_chosen)) MenuAnnouncer.SayShown(Loc.T("The preset could not be saved."));
            }
            catch (Exception ex) { ModLog.Warn("PresetView.Edited", ex); }
        }

        // Copy Preset: a new preset made from the one chosen (Global as it is now, too), named Copy of and its name. It is chosen.
        public static void Copy()
        {
            try
            {
                var copy = PresetStore.CopyOf(_chosen);
                if (copy == null) { MenuAnnouncer.SayShown(Loc.T("The preset could not be saved.")); return; }
                Choose(copy.Id, false);
                Refreshed();
                MenuAnnouncer.SayShown(Loc.F("Created {0}.", copy.Name));
            }
            catch (Exception ex) { ModLog.Warn("PresetView.Copy", ex); }
        }

        static string _armed;
        static float _armedUntil;

        // An action that cannot be undone is pressed twice: the first press says what the second will do, and the second, within six
        // seconds, is the answer. True on the second press.
        static bool Confirmed(string what, string question)
        {
            if (_armed == what && Time.unscaledTime <= _armedUntil) { _armed = null; return true; }
            _armed = what;
            _armedUntil = Time.unscaledTime + 6f;
            MenuAnnouncer.SayShown(question);
            return false;
        }

        // Rename Preset: the name is typed (NameEntry), then the file is moved to it, with the profiles that use it following.
        public static void Rename()
        {
            try
            {
                if (!CanDelete) { MenuAnnouncer.SayShown(Loc.T("Only a preset you made can be renamed.")); return; }
                var preset = _chosen;
                NameEntry.Begin(Loc.T("preset name"), preset.Name, text =>
                {
                    try
                    {
                        string why;
                        if (!PresetStore.CheckName(text, preset.Id, out why)) { MenuAnnouncer.SayShown(why); return; }
                        var renamed = PresetStore.Rename(preset, text);
                        if (renamed == null) { MenuAnnouncer.SayShown(Loc.T("The preset could not be renamed.")); return; }
                        Choose(renamed.Id, false);
                        Refreshed();
                        MenuAnnouncer.SayShown(Loc.F("Renamed to {0}", renamed.Name));
                    }
                    catch (Exception ex) { ModLog.Warn("PresetView.Rename", ex); }
                });
            }
            catch (Exception ex) { ModLog.Warn("PresetView.Rename", ex); }
        }

        // Delete Preset: pressed twice, as the file is gone for good. Profiles that used it use Global.
        public static void Delete()
        {
            try
            {
                if (!CanDelete) { MenuAnnouncer.SayShown(Loc.T("Only a preset you made can be deleted.")); return; }
                string name = _chosen.Name, id = _chosen.Id;
                if (!Confirmed("delete:" + id, Loc.F("Press again to delete {0}.", name))) return;
                if (!PresetStore.Delete(_chosen)) { MenuAnnouncer.SayShown(Loc.T("The preset could not be deleted.")); return; }
                Choose(AccPreset.GlobalId, false);
                Refreshed();
                MenuAnnouncer.SayShown(Loc.F("Deleted {0}.", name));
            }
            catch (Exception ex) { ModLog.Warn("PresetView.Delete", ex); }
        }

        // Use Preset as Global: Global is saved as the backup, then takes every value of the chosen preset.
        public static void UseAsGlobal()
        {
            try
            {
                if (_chosen == null) { MenuAnnouncer.SayShown(Loc.T("Choose a preset first: Global is already Global.")); return; }
                string name = _chosen.Name;
                if (!Confirmed("useglobal:" + _chosen.Id, Loc.F("Press again to make Global match {0}. The current Global is saved first.", name))) return;
                if (!PresetStore.WriteGlobalBackup()) { MenuAnnouncer.SayShown(Loc.T("The current Global could not be saved, so nothing was changed.")); return; }
                ModSettings.ApplyPresetToGlobal(_chosen);
                Refreshed();
                MenuAnnouncer.SayShown(Loc.F("Global now has the settings of {0}. The old Global is saved: Restore Global Backup brings it back.", name));
            }
            catch (Exception ex) { ModLog.Warn("PresetView.UseAsGlobal", ex); }
        }

        // Restore Global Backup: swaps Global with the saved one, so doing it again undoes it.
        public static void RestoreBackup()
        {
            try
            {
                var saved = PresetStore.ReadGlobalBackup();
                if (saved == null) { MenuAnnouncer.SayShown(Loc.T("There is no saved Global.")); return; }
                if (!Confirmed("restore", Loc.T("Press again to restore the saved Global. The current Global is saved in its place."))) return;
                var now = PresetStore.SnapshotGlobal();
                ModSettings.ApplyPresetToGlobal(saved);
                PresetStore.WriteGlobalBackup(now);
                Refreshed();
                MenuAnnouncer.SayShown(Loc.T("Global is back as it was saved. What it was is now the backup."));
            }
            catch (Exception ex) { ModLog.Warn("PresetView.RestoreBackup", ex); }
        }

        // The presets, Global or the backup changed: the dropdown, the rows on screen and the panel's list are brought up to date.
        static void Refreshed()
        {
            RefreshRows();
            ModSettings.RebuildTab();
            SettingsPanel.RefreshList();
        }
    }
}
