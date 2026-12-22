using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem.Controls;
using YARG.Assets.Script.Helpers;
using YARG.Core.Chart;

namespace YargAccess
{
    // What the key change editor and the beat editor share for moving around a song: its sections, and key repeat.
    public static class EditorNav
    {
        public struct Sec
        {
            public double Time;
            public string Name;
        }

        // The chart's sections in order, with the names as they are read in the practice menu. Read by name, so a change in the
        // game's chart classes gives an empty list and not a crash.
        public static List<Sec> Sections(SongChart chart)
        {
            var list = new List<Sec>();
            try
            {
                var p = chart.GetType().GetProperty("Sections", BindingFlags.Public | BindingFlags.Instance);
                var en = p != null ? p.GetValue(chart, null) as IEnumerable : null;
                if (en == null) return list;
                foreach (var s in en)
                {
                    if (s == null) continue;
                    object time = Read(s, "Time");
                    if (time == null) continue;
                    list.Add(new Sec { Time = Convert.ToDouble(time), Name = Pretty(Convert.ToString(Read(s, "Name"))) });
                }
                list.Sort((a, b) => a.Time.CompareTo(b.Time));
            }
            catch (Exception ex) { ModLog.Warn("EditorNav.Sections", ex); list.Clear(); }
            return list;
        }

        static object Read(object o, string name)
        {
            var t = o.GetType();
            var p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null) return p.GetValue(o, null);
            var f = t.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            return f != null ? f.GetValue(o) : null;
        }

        static string Pretty(string raw)
        {
            raw = raw ?? "";
            try { return PracticeSectionHelper.ParseSectionName(raw); }
            catch { return Describer.PrettifyName(raw); }
        }

        // The index of the section a time is in (the last one that has started), or -1 before the first.
        public static int SectionAt(List<Sec> list, double time)
        {
            int at = -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Time <= time + 0.0005) at = i; else break;
            }
            return at;
        }

        // The section to go to from a time: the next one, or going back the start of this one, then the one before.
        public static int Step(List<Sec> list, double time, int dir)
        {
            int at = SectionAt(list, time);
            if (dir > 0) return at + 1 < list.Count ? at + 1 : -1;
            if (at < 0) return -1;
            if (time > list[at].Time + 0.05) return at;
            return at > 0 ? at - 1 : -1;
        }

        // The number a digit key stands for: 1 to 9, and 0 is 10. -1 when no digit key was pressed this frame.
        public static int DigitPressed(UnityEngine.InputSystem.Keyboard kb)
        {
            if (kb.digit1Key.wasPressedThisFrame) return 1;
            if (kb.digit2Key.wasPressedThisFrame) return 2;
            if (kb.digit3Key.wasPressedThisFrame) return 3;
            if (kb.digit4Key.wasPressedThisFrame) return 4;
            if (kb.digit5Key.wasPressedThisFrame) return 5;
            if (kb.digit6Key.wasPressedThisFrame) return 6;
            if (kb.digit7Key.wasPressedThisFrame) return 7;
            if (kb.digit8Key.wasPressedThisFrame) return 8;
            if (kb.digit9Key.wasPressedThisFrame) return 9;
            if (kb.digit0Key.wasPressedThisFrame) return 10;
            return -1;
        }

        // ---- key repeat ----

        // The key held down, when its next repeat is due (unscaled time, as the game is paused while the editors are open).
        static KeyControl _held;
        static float _next;
        const float Delay = 0.4f, Every = 0.06f;

        // True when the key was pressed this frame, and again at the repeat rate while it stays down after a short delay.
        public static bool Rep(KeyControl key)
        {
            if (key.wasPressedThisFrame)
            {
                _held = key;
                _next = Time.unscaledTime + Delay;
                return true;
            }
            if (!key.isPressed) { if (ReferenceEquals(_held, key)) _held = null; return false; }
            if (ReferenceEquals(_held, key) && Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + Every;
                return true;
            }
            return false;
        }
    }
}
