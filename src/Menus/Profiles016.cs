using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YARG.Core;
using YARG.Core.Game;
using YARG.Localization;
using YARG.Menu.ProfileList;
using YARG.Player;

namespace YargAccess
{
    // The Profiles screen of YARG 0.16, which the game rebuilt: choose a profile, connect or disconnect it, add or
    // remove its controllers and microphone, and choose its game mode and instrument. Takes the place of the 0.15
    // files this build leaves out (see the csproj). Editing binds and the other profile settings are not read yet.
    static class ProfilesNavigator
    {
        static int _profileIdx;
        static int _action = -1;
        static YargProfile _pendingDelete;
        // Kept for context help, which 0.15's profile settings and device list also answer to.
        internal static bool _inSettings { get { return false; } }
        internal static bool _inDevices { get { return false; } }

        static ProfilesMenu Menu() { return UnityEngine.Object.FindObjectOfType<ProfilesMenu>(); }
        public static bool IsActive { get { return Menu() != null; } }

        public static void Reset() { _profileIdx = 0; _action = -1; _pendingDelete = null; BindsEditor.Close(); }
        public static bool Back() { return BindsEditor.IsActive && BindsEditor.Back(); }

        public static void Move(int dir)
        {
            if (BindsEditor.IsActive) { BindsEditor.Move(dir); return; }
            _action = -1;
            _pendingDelete = null;
            var ps = ProfileViews();
            if (ps.Count == 0) { MenuAnnouncer.SayShown(Loc.T("No profiles. Press Tab for Add Profile or Add Bot.")); return; }
            _profileIdx = Mathf.Clamp(_profileIdx + dir, 0, ps.Count - 1);
            MenuAnnouncer.Focused(ProfileText(ps[_profileIdx]), false);
        }

        public static void AnnounceCurrent()
        {
            if (BindsEditor.IsActive) return;
            var pv = Selected();
            if (pv == null) { MenuAnnouncer.SayItem(Loc.T("No profiles. Press Tab for Add Profile or Add Bot.")); return; }
            MenuAnnouncer.Focused(ProfileText(pv), true);
        }

        public static void Tab(int dir)
        {
            if (BindsEditor.IsActive) return;
            _pendingDelete = null;
            int n = Actions().Count;
            if (_action < 0 || _action >= n) _action = dir > 0 ? 0 : n - 1;
            else _action = (_action + dir + n) % n;
            MenuAnnouncer.Focused(ActionText());
        }

        public static void Adjust(int dir)
        {
            if (BindsEditor.IsActive) { BindsEditor.Adjust(dir); return; }
            var actions = Actions();
            if (_action < 0 || _action >= actions.Count) return;
            if (actions[_action] == "Game mode") CycleMode(dir);
            else if (actions[_action] == "Instrument") CycleInstrument(dir);
        }

        public static void Confirm()
        {
            if (BindsEditor.IsActive) { BindsEditor.Confirm(); return; }
            var actions = Actions();
            var pv = Selected();
            var p = pv != null ? pv.Profile : null;
            if (_action < 0 || _action >= actions.Count)
            {
                if (p != null && GetPlayer(p) == null) Connect(pv);
                else if (p != null) MenuAnnouncer.SayShown(ProfileText(pv));
                return;
            }
            switch (actions[_action])
            {
                case "Add Profile": Menu().AddProfile(); Added(); break;
                case "Add Bot": Menu().AddBotProfile(); Added(); break;
                case "Connect": if (pv != null) Connect(pv); break;
                case "Disconnect": if (pv != null) Disconnect(pv); break;
                case "Edit Binds": if (p != null) BindsEditor.Open(GetPlayer(p)); break;
                case "Add Controller": if (pv != null) pv.PromptAddController().Forget(); break;
                case "Add Microphone": if (pv != null) pv.PromptAddMicrophone().Forget(); break;
                case "Remove Devices": if (p != null) RemoveDevices(p); break;
                case "Move Player Up": if (p != null) MovePlayer(p, -1); break;
                case "Move Player Down": if (p != null) MovePlayer(p, +1); break;
                case "Delete Profile": if (p != null) Delete(p); break;
                default: MenuAnnouncer.Focused(ActionText()); break;
            }
        }

        static List<ProfileView> ProfileViews()
        {
            // YARG's RefreshList destroys the old rows at the end of the frame and adds new ones in the
            // same frame, so for one frame each profile can have two rows: keep the newest (later in the
            // hierarchy). Rows are ordered by the hierarchy, as the layout shows them (new rows have no
            // position yet).
            var newest = new Dictionary<YargProfile, ProfileView>();
            var list = new List<ProfileView>();
            foreach (var pv in UnityEngine.Object.FindObjectsOfType<ProfileView>())
            {
                if (pv == null || !pv.isActiveAndEnabled) continue;
                if (pv.Profile == null) { list.Add(pv); continue; }
                ProfileView old;
                if (!newest.TryGetValue(pv.Profile, out old) || ComparePath(pv, old) > 0) newest[pv.Profile] = pv;
            }
            list.AddRange(newest.Values);
            list.Sort(ComparePath);
            if (_profileIdx >= list.Count) _profileIdx = Mathf.Max(0, list.Count - 1);
            return list;
        }

        // Hierarchy order: compare the sibling indices from the root down.
        static int ComparePath(ProfileView a, ProfileView b)
        {
            var pa = SiblingPath(a.transform);
            var pb = SiblingPath(b.transform);
            for (int i = 0; i < pa.Count && i < pb.Count; i++)
                if (pa[i] != pb[i]) return pa[i].CompareTo(pb[i]);
            return pa.Count.CompareTo(pb.Count);
        }

        static List<int> SiblingPath(Transform t)
        {
            var path = new List<int>();
            for (; t != null; t = t.parent) path.Insert(0, t.GetSiblingIndex());
            return path;
        }

        static ProfileView Selected()
        {
            var ps = ProfileViews();
            return (ps.Count > 0 && _profileIdx < ps.Count) ? ps[_profileIdx] : null;
        }

        static YargProfile SelectedProfile() { var pv = Selected(); return pv != null ? pv.Profile : null; }

        internal static string ProfileNameOr(string fallback) { var p = SelectedProfile(); return p != null ? p.Name : fallback; }

        static void Follow(YargProfile p)
        {
            if (p == null) return;
            var ps = ProfileViews();
            for (int i = 0; i < ps.Count; i++) if (ps[i].Profile == p) { _profileIdx = i; return; }
        }

        static YargPlayer GetPlayer(YargProfile p)
        {
            return p == null ? null : PlayerContainer.Players.FirstOrDefault(x => x.Profile == p);
        }

        static string ProfileText(ProfileView pv)
        {
            var p = pv.Profile;
            var sb = new System.Text.StringBuilder();
            sb.Append(p != null ? p.Name : Describer.GetLabel(pv.gameObject));
            if (p != null)
            {
                if (p.IsBot) sb.Append(Loc.T(", bot"));
                sb.Append(", ").Append(p.GameMode.ToLocalizedName());
                sb.Append(", ").Append(Playability.InstrumentName(p.PreferredInstrument));
                sb.Append(", ").Append(ConnectionInfo(p));
            }
            return sb + Keys.Pos(_profileIdx, ProfileViews().Count);
        }

        static string ConnectionInfo(YargProfile p)
        {
            var player = GetPlayer(p);
            if (player == null) return Loc.T("not connected");
            if (p.IsBot) return Loc.T("connected");
            var names = Binds.Devices(player).Select(SessionLog.DeviceName).ToList();
            if (Binds.Mic(player) != null) names.Add(Binds.Mic(player).DisplayName);
            return names.Count == 0 ? Loc.T("connected") : Loc.T("connected") + ", " + string.Join(", ", names.ToArray());
        }

        // English names, switched on above; ActionWord gives how they are read.
        internal static List<string> Actions()
        {
            var list = new List<string> { "Add Profile", "Add Bot" };
            var pv = Selected();
            var p = pv != null ? pv.Profile : null;
            if (p == null) return list;
            var player = GetPlayer(p);
            if (player != null)
            {
                list.Add("Disconnect");
                if (!p.IsBot) { list.Add("Edit Binds"); list.Add("Add Controller"); list.Add("Add Microphone"); list.Add("Remove Devices"); }
                int idx = PlayerContainer.Players.ToList().IndexOf(player);
                if (idx > 0) list.Add("Move Player Up");
                if (idx >= 0 && idx < PlayerContainer.Players.Count - 1) list.Add("Move Player Down");
            }
            else
            {
                var menu = Menu();
                if (menu == null || menu.CanConnectProfile) list.Add("Connect");
                list.Add("Delete Profile");
            }
            list.Add("Game mode");
            list.Add("Instrument");
            return list;
        }

        static string ActionText()
        {
            var actions = Actions();
            if (_action < 0 || _action >= actions.Count) return "";
            var name = actions[_action];
            var pv = Selected();
            var p = pv != null ? pv.Profile : null;
            string pos = Keys.Pos(_action, actions.Count);
            if (name == "Game mode" && p != null) return Loc.F("Game mode, {0}, {1} to change", p.GameMode.ToLocalizedName(), Keys.LeftRight) + pos;
            if (name == "Instrument" && p != null) return Loc.F("Instrument, {0}, {1} to change", Playability.InstrumentName(p.PreferredInstrument), Keys.LeftRight) + pos;
            return ActionWord(name) + Keys.Role("button") + pos;
        }

        static string ActionWord(string a)
        {
            switch (a)
            {
                case "Add Profile": return Loc.T("Add Profile");
                case "Add Bot": return Loc.T("Add Bot");
                case "Connect": return Loc.T("Connect");
                case "Disconnect": return Loc.T("Disconnect");
                case "Edit Binds": return Loc.T("Edit Binds");
                case "Add Controller": return Loc.T("Add Controller");
                case "Add Microphone": return Loc.T("Add Microphone");
                case "Remove Devices": return Loc.T("Remove Devices");
                case "Move Player Up": return Loc.T("Move Player Up");
                case "Move Player Down": return Loc.T("Move Player Down");
                case "Delete Profile": return Loc.T("Delete Profile");
                default: return a;
            }
        }

        static void Added()
        {
            var ps = ProfileViews();
            if (ps.Count == 0) return;
            var newest = PlayerContainer.Profiles.LastOrDefault();
            Follow(newest);
            _action = -1;
            var pv = Selected();
            if (pv != null) MenuAnnouncer.SayShown(Loc.F("Added. {0}", ProfileText(pv)));
        }

        // The game asks for a controller or microphone in its own list when the profile has none.
        static void Connect(ProfileView pv)
        {
            var menu = Menu();
            if (menu != null && !menu.CanConnectProfile) { MenuAnnouncer.SayShown(Loc.T("Can't connect another profile. Disconnect one first.")); return; }
            var p = pv.Profile;
            MenuAnnouncer.BeginBatch();
            pv.ConnectButtonAction();
            MenuAnnouncer.DiscardBatch();
            Follow(p);
            _action = -1;
            if (p != null && GetPlayer(p) != null && !DialogNavigator.IsActive)
                MenuAnnouncer.SayShown(Loc.F("Connected {0}", p.Name) + ", " + ConnectionInfo(p));
        }

        static void Disconnect(ProfileView pv)
        {
            var p = pv.Profile;
            MenuAnnouncer.BeginBatch();
            try { pv.Disconnect(); } catch (Exception ex) { ModLog.Warn("ProfilesNavigator.Disconnect", ex); }
            MenuAnnouncer.DiscardBatch();
            Follow(p);
            _action = -1;
            MenuAnnouncer.SayShown(Loc.F("Disconnected {0}", p != null ? p.Name : Loc.T("profile")));
        }

        static void RemoveDevices(YargProfile p)
        {
            var player = GetPlayer(p);
            if (player == null) return;
            foreach (var d in Binds.Devices(player).ToList()) player.DeviceInfo.RemoveController(d);
            player.DeviceInfo.RemoveAllMicrophones();
            MenuAnnouncer.SayShown(Loc.F("Removed the devices from {0}", p.Name));
        }

        static void Delete(YargProfile p)
        {
            if (_pendingDelete != p)
            {
                _pendingDelete = p;
                MenuAnnouncer.SayShown(Loc.F("Delete {0}? Press {1} again to confirm.", p.Name, Keys.Ok));
                return;
            }
            var name = p.Name;
            bool ok = PlayerContainer.RemoveProfile(p);
            if (ok) Menu().RefreshProfileList();
            _pendingDelete = null;
            _action = -1;
            MenuAnnouncer.SayShown(ok ? Loc.F("Deleted {0}", name) : Loc.F("Could not delete {0}", name));
        }

        static void MovePlayer(YargProfile p, int dir)
        {
            if (dir < 0) Menu().MoveProfileUp(p); else Menu().MoveProfileDown(p);
            Follow(p);
            _action = -1;
            int idx = PlayerContainer.Players.ToList().IndexOf(GetPlayer(p));
            MenuAnnouncer.SayShown(Loc.F("{0} is now player {1} of {2}", p.Name, idx + 1, PlayerContainer.Players.Count));
        }

        static void CycleMode(int dir)
        {
            var pv = Selected();
            var p = pv != null ? pv.Profile : null;
            if (p == null) return;
            var modes = Enum.GetValues(typeof(GameMode)).Cast<GameMode>().Where(m => m != GameMode.Menu).ToArray();
            int i = Math.Max(0, Array.IndexOf(modes, p.GameMode));
            p.GameMode = modes[(i + dir + modes.Length) % modes.Length];
            try { p.EnsureValidInstrument(); } catch (Exception ex) { ModLog.Warn("ProfilesNavigator.CycleMode", ex); }
            var player = GetPlayer(p);
            if (player != null) player.DeviceInfo.RefreshGameMode();
            MenuAnnouncer.Focused(p.GameMode.ToLocalizedName());
        }

        static void CycleInstrument(int dir)
        {
            var pv = Selected();
            var p = pv != null ? pv.Profile : null;
            if (p == null) return;
            var instruments = p.GameMode.PossibleInstruments();
            if (instruments.Length == 0) return;
            int i = Math.Max(0, Array.IndexOf(instruments, p.PreferredInstrument));
            p.PreferredInstrument = instruments[(i + dir + instruments.Length) % instruments.Length];
            try { p.EnsureValidInstrument(); } catch (Exception ex) { ModLog.Warn("ProfilesNavigator.CycleInstrument", ex); }
            MenuAnnouncer.Focused(Playability.InstrumentName(p.PreferredInstrument));
        }
    }

    // 0.15's profile settings screen is gone; binds are edited in BindsEditor.
    static class ProfileInfoNavigator
    {
        public static bool IsActive { get { return false; } }
        public static bool ChoosingControl { get { return false; } }
        public static bool Listening { get { return false; } }
        public static void Reset() { }
        public static void Tick() { }
        public static bool Back() { return false; }
        public static void Move(int dir) { }
        public static void Tab(int dir) { }
        public static void Confirm() { }
        public static void AnnounceCurrent() { }
    }

    static class QuickBindAnnouncer
    {
        public static bool IsWaiting { get { return BindsEditor.Listening; } }
        public static bool Tick() { return BindsEditor.Tick(); }
    }
}
