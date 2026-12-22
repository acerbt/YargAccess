using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using YARG.Menu.DifficultySelect;
using YARG.Menu.Navigation;

namespace YargAccess
{
    // "Accessibility Modifiers" on the difficulty screen, under YARG's Modifiers and built from the same
    // items: Enter opens a list (Call Length, Tone Key, Key change editor (advanced), Done), Enter on a row opens its choices, Enter on
    // a choice picks it. The values are kept per song (SongModifiers). Only player one gets the item:
    // the call length and the note sounds are player one's.
    //
    // YARG's menu knows nothing of these lists. While one is open its state is set to Modifiers, so
    // YARG's own Back rebuilds the main list, and the patch below turns that into "one level back".
    public static class AccessibilityModifiers
    {
        enum Level { None, List, Call, Key, Editor, Beats, Mode, Output }

        const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly Type MenuType = typeof(DifficultySelectMenu);
        static readonly int[] CallChoices = { 0, 1, 2, 4 };

        static Level _level;
        static Level _from;

        public static void Reset() { _level = Level.None; _from = Level.None; }

        // Runs after YARG has built the main list: Play Style and Cue Output (both needed to play with others), then Accessibility Modifiers.
        public static void AfterMainMenu(DifficultySelectMenu menu)
        {
            if (_level == Level.Call || _level == Level.Key)
            {
                // Back from a list of choices: to the Accessibility Modifiers list.
                _from = _level;
                ShowList(menu);
                return;
            }
            bool back = _level == Level.List;
            bool backOutput = _level == Level.Output;
            bool backMode = _level == Level.Mode;
            _level = Level.None;
            if (!Offered(menu)) return;

            var group = Group(menu);
            var here = Here(menu);
            // Everyone but player one starts on Visible Cues until they pick a cue output (which gives them their own style back).
            if (!IsOne(menu) && OutputShown(menu)) AccessSettings.DefaultToVisible(here.Profile);
            int modeIndex = AddMainItem(menu, Loc.T("Play Style, this run"), ModeText(here), () => ShowChoices(menu, Level.Mode));
            int outIndex = -1;
            if (OutputShown(menu))
            {
                if (AccessSettings.For(here.Profile).AudioOn || AccessSettings.RunStyleIsAuto(here.Profile))
                    outIndex = AddMainItem(menu, Loc.T("Cue Output"), AudioDevices(here), () => ShowChoices(menu, Level.Output));
                else
                {
                    // Visible Cues has no cues to send anywhere: the row stays, disabled with its reason, as Call Length does.
                    string why = Loc.T("only with audio cues");
                    outIndex = AddMainItem(menu, Loc.F("{0}, disabled, {1}", Loc.T("Cue Output"), why), ModeText(here),
                        () => MenuAnnouncer.SayShown(Loc.F("Disabled, {0}", why)));
                }
            }
            int index = AddMainItem(menu, Loc.T("Accessibility Modifiers"), Summary(menu), () => { _from = Level.None; ShowList(menu); });
            if (index < 0) return;
            if (backMode && modeIndex >= 0) group.SelectAt(modeIndex, SelectionOrigin.Programmatically);
            else if (backOutput && outIndex >= 0) group.SelectAt(outIndex, SelectionOrigin.Programmatically);
            else if (back) group.SelectAt(index, SelectionOrigin.Programmatically);
        }

        // Adds an item to the main list and returns its place, or -1. With more players Sit Out and Disconnect end the list: the item goes
        // above them, under Modifiers.
        static int AddMainItem(DifficultySelectMenu menu, string header, string body, Action action)
        {
            var group = Group(menu);
            var container = Container(menu);
            int before = group.Count;
            Create(menu, header, body, false, action);
            if (group.Count != before + 1) return -1;

            int index = group.Count - 1;
            if (YARG.Player.PlayerContainer.Players.Count != 1 && group.Count >= 3)
            {
                var list = AccessTools.Field(typeof(NavigationGroup), "_navigatables")?.GetValue(group) as IList;
                if (list != null)
                {
                    var item = list[list.Count - 1];
                    list.RemoveAt(list.Count - 1);
                    index = list.Count - 2;
                    list.Insert(index, item);
                    var t = container.GetChild(container.childCount - 1);
                    t.SetSiblingIndex(container.childCount - 3);
                }
            }
            return index;
        }

        // The item is offered to every human player when the song has a part for them, so a wrong key or the play mode can be
        // fixed from any player's screen without going back to player one's.
        static bool Offered(DifficultySelectMenu menu)
        {
            var instruments = AccessTools.Field(MenuType, "_possibleInstruments")?.GetValue(menu) as ICollection;
            if (instruments == null || instruments.Count == 0) return false;
            var player = Here(menu);
            return player != null && player.Profile != null && !player.Profile.IsBot;
        }

        static YARG.Player.YargPlayer Here(DifficultySelectMenu menu)
        {
            return AccessTools.Property(MenuType, "CurrentPlayer")?.GetValue(menu, null) as YARG.Player.YargPlayer;
        }

        // Call Length and Tone Key are player one's for now: the note sounds and Listen and Repeat run for one player.
        static bool IsOne(DifficultySelectMenu menu)
        {
            var p = Here(menu);
            return p != null && ListenRepeat.IsPlayerOne(p.Profile);
        }

        // The Cue Output row is on the list when more than one person is playing; it is disabled for a player on Visible Cues.
        static bool OutputShown(DifficultySelectMenu menu)
        {
            var p = Here(menu);
            if (p == null || p.Profile == null) return false;
            int humans = 0;
            foreach (var q in YARG.Player.PlayerContainer.Players) if (q != null && q.Profile != null && !q.Profile.IsBot) humans++;
            return humans > 1;
        }

        static string AudioDevices(YARG.Player.YargPlayer p)
        {
            if (AccessSettings.RunStyleIsAuto(p.Profile)) return Loc.T("Please select a device, or use Visible Cues");
            return YargAccess.Audio.CueDevices.NameOf(p.Profile);
        }

        static string ModeName(string style)
        {
            switch (style)
            {
                case "repeat": return Loc.T("Listen and Repeat");
                case "hear": return Loc.T("Play What You Hear");
                default: return Loc.T("Visible Cues");
            }
        }

        // What this player's mode is this run: the run's own, else what the preset says.
        static string ModeText(YARG.Player.YargPlayer p)
        {
            string run = AccessSettings.RunStyle(p.Profile);
            if (run != null) return ModeName(run);
            return Loc.F("The preset's own, {0}", ModeName(AccessSettings.For(p.Profile).PlayStyle));
        }

        static string Summary(DifficultySelectMenu menu)
        {
            string hash = SongModifiers.CurrentHash;
            var lines = new List<string>();
            var here = Here(menu);
            if (IsOne(menu))
            {
                if (AccessSettings.ForPlayerOne().ListenAndRepeat) lines.Add(Loc.T("Call Length") + ": " + CallText(SongModifiers.CallLength(hash)));
                lines.Add(Loc.T("Tone Key") + ": " + KeyText(SongModifiers.Key(hash)));
            }
            lines.Add(Loc.T("Key change editor (advanced)") + ": " + EditorText(hash));
            lines.Add(Loc.T("Beat editor (advanced)") + ": " + BeatText(hash));
            return string.Join(".\n", lines.ToArray());
        }

        static void ShowList(DifficultySelectMenu menu)
        {
            try
            {
                _level = Level.List;
                Clear(menu);
                string hash = SongModifiers.CurrentHash;
                if (IsOne(menu))
                {
                    // Call Length stays in the list with Play What You Hear, disabled, as on the YargAccess tab.
                    if (AccessSettings.ForPlayerOne().ListenAndRepeat)
                        Create(menu, Loc.T("Call Length"), CallText(SongModifiers.CallLength(hash)), _from == Level.Call, () => ShowChoices(menu, Level.Call));
                    else
                    {
                        string why = Loc.T("only for Listen and Repeat");
                        Create(menu, Loc.F("{0}, disabled, {1}", Loc.T("Call Length"), why), CallText(SongModifiers.CallLength(hash)), false,
                            () => MenuAnnouncer.SayShown(Loc.F("Disabled, {0}", why)));
                    }
                    Create(menu, Loc.T("Tone Key"), KeyText(SongModifiers.Key(hash)), _from == Level.Key, () => ShowChoices(menu, Level.Key));
                }
                Create(menu, Loc.T("Key change editor (advanced)"), EditorText(hash), _from == Level.Editor, () => OpenEditor());
                Create(menu, Loc.T("Beat editor (advanced)"), BeatText(hash), _from == Level.Beats, () => OpenBeatEditor());
                CreateDone(menu, () => ToMain(menu));
                var group = Group(menu);
                if (_from == Level.None) group.SelectFirst();
            }
            catch (Exception ex) { ModLog.Warn("AccessibilityModifiers.ShowList", ex); }
        }

        static void ShowChoices(DifficultySelectMenu menu, Level level)
        {
            try
            {
                _level = level;
                Clear(menu);
                string hash = SongModifiers.CurrentHash;
                bool any = false;
                if (level == Level.Output)
                {
                    var here = Here(menu);
                    if (here == null) return;
                    foreach (var d in YargAccess.Audio.CueDevices.Available(here.Profile))
                    {
                        string name = d.Name;
                        bool on = YargAccess.Audio.CueDevices.IsCurrent(here.Profile, d);
                        any |= on;
                        Create(menu, null, name ?? Loc.T("Main output"), on, () =>
                        {
                            YargAccess.Audio.CueDevices.Choose(here.Profile, name);
                            // A device is the answer to "select or use Visible Cues": back to the style of their profile.
                            if (AccessSettings.RunStyleIsAuto(here.Profile)) AccessSettings.SetRunStyle(here.Profile, null);
                            ToMain(menu);
                        });
                    }
                }
                else if (level == Level.Mode)
                {
                    var here = Here(menu);
                    if (here == null) return;
                    string now = AccessSettings.RunStyle(here.Profile);
                    var choices = new string[] { null, "repeat", "hear", "visible" };
                    foreach (string c in choices)
                    {
                        string choice = c;
                        bool on = choice == now;
                        any |= on;
                        string text = choice == null ? Loc.F("The preset's own, {0}", ModeName(AccessSettings.For(here.Profile).PlayStyle)) : ModeName(choice);
                        Create(menu, null, text, on, () => { AccessSettings.SetRunStyle(here.Profile, choice); ToMain(menu); });
                    }
                }
                else if (level == Level.Call)
                {
                    int now = SongModifiers.CallLength(hash);
                    foreach (int c in CallChoices)
                    {
                        int choice = c;
                        any |= choice == now;
                        Create(menu, null, CallText(choice), choice == now, () => { SongModifiers.SetCallLength(hash, choice); Picked(menu, level); });
                    }
                }
                else
                {
                    int now = SongModifiers.Key(hash);
                    for (int k = -1; k < 24; k++)
                    {
                        int choice = k;
                        any |= choice == now;
                        Create(menu, null, KeyText(choice), choice == now, () => { SongModifiers.SetKey(hash, choice); Picked(menu, level); });
                    }
                }
                if (!any) Group(menu).SelectFirst();
            }
            catch (Exception ex) { ModLog.Warn("AccessibilityModifiers.ShowChoices", ex); }
        }

        static void Picked(DifficultySelectMenu menu, Level level)
        {
            _from = level;
            ShowList(menu);
        }

        // Done: back to the main list, as YARG's own Done does. AfterMainMenu then selects the item.
        static void ToMain(DifficultySelectMenu menu)
        {
            SetState(menu, 0);
            AccessTools.Method(MenuType, "UpdateForPlayer").Invoke(menu, null);
        }

        static void Clear(DifficultySelectMenu menu)
        {
            // Any state but Main: YARG's Back then goes "back to the main list" instead of leaving the screen.
            SetState(menu, 3);
            Group(menu).ClearNavigatables();
            var container = Container(menu);
            for (int i = container.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(container.GetChild(i).gameObject);
        }

        static void SetState(DifficultySelectMenu menu, int state)
        {
            var f = AccessTools.Field(MenuType, "_menuState");
            f.SetValue(menu, Enum.ToObject(f.FieldType, state));
        }

        static NavigationGroup Group(DifficultySelectMenu menu) => (NavigationGroup) AccessTools.Field(MenuType, "_navGroup").GetValue(menu);
        static Transform Container(DifficultySelectMenu menu) => (Transform) AccessTools.Field(MenuType, "_container").GetValue(menu);

        static void Create(DifficultySelectMenu menu, string header, string body, bool selected, Action action)
        {
            UnityAction a = () =>
            {
                try { action(); }
                catch (Exception ex) { ModLog.Warn("AccessibilityModifiers", ex); }
            };
            if (header != null)
                AccessTools.Method(MenuType, "CreateItem", new[] { typeof(string), typeof(string), typeof(bool), typeof(UnityAction) })
                    .Invoke(menu, new object[] { header, body, selected, a });
            else
                AccessTools.Method(MenuType, "CreateItem", new[] { typeof(string), typeof(bool), typeof(UnityAction) })
                    .Invoke(menu, new object[] { body, selected, a });
        }

        static void CreateDone(DifficultySelectMenu menu, Action action)
        {
            var green = AccessTools.Field(MenuType, "_difficultyGreenPrefab").GetValue(menu);
            UnityAction a = () =>
            {
                try { action(); }
                catch (Exception ex) { ModLog.Warn("AccessibilityModifiers", ex); }
            };
            AccessTools.Method(MenuType, "CreateItem", new[] { typeof(string), typeof(bool), typeof(DifficultyItem), typeof(UnityAction) })
                .Invoke(menu, new object[] { YARG.Localization.Localize.Key("Menu.DifficultySelect", "Done"), false, green, a });
        }

        // The key change editor opens over the difficulty screen for this song; when it closes the list is shown again.
        static void OpenEditor()
        {
            KeyEditor.OpenFor(YARG.GlobalVariables.State.CurrentSong);
        }

        static void OpenBeatEditor()
        {
            BeatEditor.OpenFor(YARG.GlobalVariables.State.CurrentSong);
        }

        static string BeatText(string hash)
        {
            return hash != null && BeatOverrides.For(hash) != null ? Loc.T("Edited") : Loc.T("The chart's own beats");
        }

        public static void EditorClosed(bool beats = false)
        {
            try
            {
                var menu = UnityEngine.Object.FindObjectOfType<DifficultySelectMenu>();
                if (menu == null || !menu.gameObject.activeInHierarchy || _level != Level.List) return;
                _from = beats ? Level.Beats : Level.Editor;
                ShowList(menu);
                var nb = Group(menu).SelectedBehaviour;
                if (nb != null) MenuAnnouncer.Announce(nb, true);
            }
            catch (Exception ex) { ModLog.Warn("AccessibilityModifiers.EditorClosed", ex); }
        }

        static string EditorText(string hash)
        {
            var saved = hash != null ? KeyOverrides.For(hash) : null;
            return saved != null ? Loc.F("{0} key changes set", saved.Count) : Loc.T("Detected from the song");
        }

        static string CallText(int bars) => bars > 0 ? ListenRepeat.SizeName(bars)
            : Loc.F("The Call Length setting, {0}", ListenRepeat.SizeName(AccessSettings.ForPlayerOne().CallLength));

        static string KeyText(int key) => key < 0 ? Loc.T("Follow the song") : KeyName(key);

        // Every name is a literal so each language can name the key its own way.
        static string KeyName(int key)
        {
            switch (key)
            {
                case 0: return Loc.T("C major");
                case 1: return Loc.T("C minor");
                case 2: return Loc.T("C sharp major");
                case 3: return Loc.T("C sharp minor");
                case 4: return Loc.T("D major");
                case 5: return Loc.T("D minor");
                case 6: return Loc.T("E flat major");
                case 7: return Loc.T("E flat minor");
                case 8: return Loc.T("E major");
                case 9: return Loc.T("E minor");
                case 10: return Loc.T("F major");
                case 11: return Loc.T("F minor");
                case 12: return Loc.T("F sharp major");
                case 13: return Loc.T("F sharp minor");
                case 14: return Loc.T("G major");
                case 15: return Loc.T("G minor");
                case 16: return Loc.T("A flat major");
                case 17: return Loc.T("A flat minor");
                case 18: return Loc.T("A major");
                case 19: return Loc.T("A minor");
                case 20: return Loc.T("B flat major");
                case 21: return Loc.T("B flat minor");
                case 22: return Loc.T("B major");
                default: return Loc.T("B minor");
            }
        }
    }
}

namespace YargAccess.Patches
{
    [HarmonyPatch(typeof(DifficultySelectMenu), "CreateMainMenu")]
    static class AccessibilityModifiersPatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(DifficultySelectMenu), "CreateMainMenu");

        static void Postfix(DifficultySelectMenu __instance)
        {
            try { AccessibilityModifiers.AfterMainMenu(__instance); }
            catch (Exception ex) { ModLog.Warn("AccessibilityModifiersPatch", ex); }
        }
    }

    [HarmonyPatch(typeof(DifficultySelectMenu), "OnEnable")]
    static class AccessibilityModifiersOpenPatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(DifficultySelectMenu), "OnEnable");

        // A song was chosen and its setup begins: nobody holds a device, nobody has a run style from before.
        static void Prefix() { AccessibilityModifiers.Reset(); RunSetup.Forget(); }
    }

    // Back in the song library (after a song, the score screen, a pause and exit, or backing out of the ready menu): the setup of the
    // last run is forgotten.
    [HarmonyPatch(typeof(YARG.Menu.MusicLibrary.MusicLibraryMenu), "OnEnable")]
    static class RunSetupLibraryPatch
    {
        static bool Prepare() => PatchGuard.Has(typeof(YARG.Menu.MusicLibrary.MusicLibraryMenu), "OnEnable");

        static void Prefix() { RunSetup.Forget(); }
    }
}
