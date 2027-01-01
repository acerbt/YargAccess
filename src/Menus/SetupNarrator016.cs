using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using YARG.Menu.Navigation;

namespace YargAccess
{
    // Speaks YARG 0.16's song setup cards (the "Overshell"): one card for each player, with its own screens for
    // profile, instrument, difficulty, modifiers and so on. The game's classes there are internal, so they are
    // read by name. Each frame the cards are compared with what was last said, and what changed is spoken: a new
    // screen with its highlighted row, a new row or value, adjusting a number, and ready.
    static class SetupNarrator
    {
        sealed class Seen
        {
            public string Title, Screen, Row, Readiness, Pending;
            public float PendingSince;
            public bool Editing;
        }

        static readonly Type ViewType = AccessTools.TypeByName("YARG.Menu.Overshell.CardView");
        static readonly Dictionary<int, Seen> _seen = new Dictionary<int, Seen>();
        static UnityEngine.Object[] _views = new UnityEngine.Object[0];
        static float _findAt;

        // Whether a selected item is a row of a card, which is spoken here and not by the menu announcer.
        public static bool Owns(Component nav)
        {
            return ViewType != null && nav != null && nav.GetComponentInParent(ViewType) != null;
        }

        // While the cards have the keys, the mod's keys go through the game's own menu input: its cards take an
        // action the way a controller's is taken, including adjusting a number and opening a closed card, which
        // choosing rows directly would skip.
        public static bool Press(string action)
        {
            try
            {
                if (!HasKeys()) return false;
                var nav = UnityEngine.Object.FindObjectOfType<Navigator>();
                var dispatch = AccessTools.Method(typeof(Navigator), "InvokeNavigationEvent");
                if (nav == null || dispatch == null) return false;
                var type = dispatch.GetParameters()[0].ParameterType;
                var context = Activator.CreateInstance(type,
                    new object[] { Enum.Parse(typeof(YARG.Core.Input.MenuAction), action), null, false });
                dispatch.Invoke(nav, new[] { context });
                return true;
            }
            catch (Exception ex) { ModLog.Warn("SetupNarrator.Press", ex); return false; }
        }

        // A song's setup is open, or someone's card is open over a menu.
        static bool HasKeys()
        {
            if (ViewType == null) return false;
            var cards = _views.OfType<MonoBehaviour>().Where(v => v != null && v.isActiveAndEnabled)
                .Select(v => Get(v, "Card")).Where(c => c != null).ToList();
            if (cards.Count == 0) return false;
            var stripType = AccessTools.TypeByName("YARG.Menu.Overshell.OvershellStrip");
            var strip = stripType != null ? UnityEngine.Object.FindObjectOfType(stripType) : null;
            var song = Get(strip, "_openSong");
            return song != null || cards.Any(c => (bool) Get(c, "IsExpanded"));
        }

        public static void Tick()
        {
            if (ViewType == null) return;
            try
            {
                float now = Time.unscaledTime;
                if (now >= _findAt)
                {
                    _findAt = now + 0.25f;
                    _views = UnityEngine.Object.FindObjectsOfType(ViewType);
                    if (_views.Length == 0) _seen.Clear();
                }
                var live = _views.OfType<MonoBehaviour>().Where(v => v != null && v.isActiveAndEnabled).ToList();
                foreach (var view in live) Read(view, live.Count > 1, now);
            }
            catch (Exception ex) { ModLog.Warn("SetupNarrator", ex); }
        }

        static object Get(object o, string name)
        {
            if (o == null) return null;
            var t = o.GetType();
            var p = AccessTools.Property(t, name);
            if (p != null) return p.GetValue(o, null);
            var f = AccessTools.Field(t, name);
            return f != null ? f.GetValue(o) : null;
        }

        static void Read(MonoBehaviour view, bool several, float now)
        {
            var card = Get(view, "Card");
            var rows = Get(view, "_rows") as IEnumerable;
            if (card == null || rows == null) return;

            var heading = Get(view, "_heading") as TMP_Text;
            string title = heading != null ? TextUtil.Clean(heading.text) : "";
            var nav = Get(view, "_nav") as NavigationGroup;

            // Text that can't be selected (why something is off, a warning) is said with the screen.
            var labels = new List<string>();
            foreach (var r in rows)
            {
                var s = Get(r, "Shown");
                if (s == null || Get(s, "Kind").ToString() != "Label") continue;
                var body = TextUtil.Clean(Get(s, "Body") as string);
                if (body.Length > 0) labels.Add(body);
            }

            var selected = Get(view, "SelectedRow");
            string row = RowText(Get(selected, "Shown"), nav);
            bool editing = Get(view, "_editing") != null;
            string readiness = Get(card, "Readiness").ToString();
            string name = ScreenName(Get(card, "Screen").ToString());
            string screen = string.Join(". ", new[] { title, name }.Concat(labels).Where(x => x.Length > 0).ToArray());

            Seen seen;
            int id = view.GetInstanceID();
            if (!_seen.TryGetValue(id, out seen)) _seen[id] = seen = new Seen { Readiness = "Open" };

            // A redraw takes a frame or two to settle on its row.
            string state = screen + "|" + row + "|" + readiness + "|" + editing;
            if (state != seen.Pending) { seen.Pending = state; seen.PendingSince = now; return; }
            if (now - seen.PendingSince < 0.06f) return;

            var parts = new List<string>();
            var player = Get(card, "Player") as YARG.Player.YargPlayer;
            string who = player != null && player.Profile != null ? player.Profile.Name : "";
            bool first = seen.Screen == null;
            if (readiness != seen.Readiness)
            {
                if (readiness == "Ready") parts.Add(Loc.F("{0}, ready", who));
                else if (readiness == "Collapsed") parts.Add(Loc.F("{0}, card closed. {1} opens it", who, Keys.Ok));
            }
            if (readiness != "Collapsed")
            {
                if (screen != seen.Screen)
                {
                    // Moving between one player's screens doesn't repeat their name.
                    if (title != seen.Title) parts.Add(title);
                    parts.Add(name);
                    parts.AddRange(labels);
                    parts.Add(row);
                }
                else if (editing && !seen.Editing) parts.Add(Loc.F("Adjusting, {0} to change", Keys.UpDown));
                else if (row != seen.Row) parts.Add(row);
            }
            seen.Title = title;
            seen.Screen = screen;
            seen.Row = row;
            seen.Readiness = readiness;
            seen.Editing = editing;

            parts.RemoveAll(string.IsNullOrEmpty);
            if (parts.Count == 0) return;
            if (several && who.Length > 0 && !parts[0].StartsWith(who, StringComparison.Ordinal)) parts.Insert(0, who);
            // A card just opened waits its turn, after the name of the menu it opened on.
            Speech.Say(string.Join(". ", parts.ToArray()), !first);
        }

        // The game's own word for a screen under a player's name; none for their first screen, or where the
        // heading already says it.
        static string ScreenName(string screen)
        {
            string key;
            switch (screen)
            {
                case "Difficulty": case "Instrument": case "Modifiers": case "Accessibility": case "Adjustments":
                    key = screen; break;
                case "OpenLane": key = "DedicatedOpenLane"; break;
                case "Microphones": key = "Band.Microphones"; break;
                default: return "";
            }
            return TextUtil.Clean(YARG.Localization.Localize.Key("Menu.DifficultySelect." + key));
        }

        static string RowText(object shown, NavigationGroup nav)
        {
            if (shown == null) return "";
            var parts = new List<string>();
            foreach (var name in new[] { "Header", "Body", "StepperText", "Reason" })
            {
                var s = TextUtil.Clean(Get(shown, name) as string);
                if (s.Length > 0) parts.Add(s);
            }
            string text = string.Join(", ", parts.ToArray());
            var kind = Get(shown, "Kind").ToString();
            if (kind == "Toggle") text += ", " + ((bool) Get(shown, "ToggleOn") ? Loc.T("checked") : Loc.T("not checked"));
            if ((bool) Get(shown, "IsCurrent")) text += Loc.T(", selected");
            if (nav != null && nav.SelectedIndex.HasValue) text += Keys.Pos(nav.SelectedIndex.Value, nav.Count);
            return text;
        }
    }
}
