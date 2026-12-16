using System;
using System.Collections.Generic;
using System.Globalization;

namespace YargAccess
{
    // One accessibility preset: a name and the value of each accessibility setting it holds (ACCESSIBILITY-PRESETS-DESIGN.md).
    // A value is kept as text, so a preset file is plain text the launcher can read and edit: "true" or "false", a number in
    // invariant culture, or the id of a dropdown's choice. A setting a preset does not list takes that setting's own default,
    // never Global's value, so an older preset still works after a setting is added.
    public sealed class AccPreset
    {
        public const string GlobalId = "Global";
        public const string StockPrefix = "stock:";
        public const int CurrentFormat = 1;

        // How bindings and the dropdown name this preset: GlobalId, StockPrefix + a stock name, or a custom preset's file name.
        public string Id;
        // What is shown. A stock preset's is translated; a custom preset's is the name it was given.
        public string Name;
        public bool ReadOnly;
        public bool IsGlobal { get { return Id == GlobalId; } }
        public bool IsStock { get { return Id != null && Id.StartsWith(StockPrefix, StringComparison.Ordinal); } }

        // The setting id (the registry's, without the "YargAccess" prefix) to its value as text.
        public readonly SortedDictionary<string, string> Values = new SortedDictionary<string, string>(StringComparer.Ordinal);

        public bool TryGet(string id, out string value) { return Values.TryGetValue(id, out value); }

        public string Get(string id, string fallback)
        {
            string v;
            return Values.TryGetValue(id, out v) ? v : fallback;
        }

        public bool GetBool(string id, bool fallback)
        {
            string v;
            if (!Values.TryGetValue(id, out v)) return fallback;
            bool b;
            return bool.TryParse(v, out b) ? b : fallback;
        }

        public float GetFloat(string id, float fallback)
        {
            string v;
            if (!Values.TryGetValue(id, out v)) return fallback;
            float f;
            return float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f) ? f : fallback;
        }

        public void Set(string id, string value) { Values[id] = value; }
        public void Set(string id, bool value) { Values[id] = value ? "true" : "false"; }
        public void Set(string id, float value) { Values[id] = value.ToString("R", CultureInfo.InvariantCulture); }

        // A copy that can be edited: not read-only, not Global, with the given id and name.
        public AccPreset CopyAs(string id, string name)
        {
            var c = new AccPreset { Id = id, Name = name, ReadOnly = false };
            foreach (var kv in Values) c.Values[kv.Key] = kv.Value;
            return c;
        }

        // The text a value of a setting is kept as. null for a kind of setting a preset does not hold.
        public static string ToText(object value)
        {
            if (value is bool) return (bool) value ? "true" : "false";
            if (value is float) return ((float) value).ToString("R", CultureInfo.InvariantCulture);
            if (value is double) return ((double) value).ToString("R", CultureInfo.InvariantCulture);
            if (value is int) return ((int) value).ToString(CultureInfo.InvariantCulture);
            if (value is string) return (string) value;
            return null;
        }

        // The value a stored text stands for, as the type the setting holds. null when it does not fit that type.
        public static object FromText(string text, Type type)
        {
            if (text == null || type == null) return null;
            if (type == typeof(bool)) { bool b; return bool.TryParse(text, out b) ? (object) b : null; }
            if (type == typeof(float)) { float f; return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out f) ? (object) f : null; }
            if (type == typeof(double)) { double d; return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? (object) d : null; }
            if (type == typeof(int)) { int i; return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out i) ? (object) i : null; }
            if (type == typeof(string)) return text;
            return null;
        }
    }
}
