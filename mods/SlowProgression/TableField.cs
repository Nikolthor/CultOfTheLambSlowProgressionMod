using BepInEx.Configuration;
using UnityEngine;

namespace CotlMods.SlowProgression
{
    /// <summary>
    /// How a price table (or the one price of PriceWhenAllUnlocked) looks in the F1 window (ConfigurationManagerAttributes.CustomDrawer; both versions of the window call
    /// it). The window's own field is one line without scrolling: of 41 prices only the first dozen can be seen. This one
    /// wraps and grows, can copy and paste the whole table, and says what the mod makes of it.
    /// Not used without the window.
    /// </summary>
    internal static class TableField
    {
        // Unity cannot draw a much longer text in one piece.
        private const int LongestShown = 8000;

        private static readonly GUIContent Copy = new GUIContent("Copy", "Copy the whole table");
        private static readonly GUIContent Paste = new GUIContent("Paste", "Replace the whole table with the text you copied");
        private static readonly Color Bad = new Color(1f, 0.6f, 0.45f);

        private static GUISkin _skin;
        private static GUIStyle _area, _note;

        internal static void DrawTable(ConfigEntryBase entry) => Draw(entry, true);

        internal static void DrawNumber(ConfigEntryBase entry) => Draw(entry, false);

        private static void Draw(ConfigEntryBase entry, bool table)
        {
            if (_skin != GUI.skin)
            {
                _skin = GUI.skin;
                _area = new GUIStyle(GUI.skin.textArea) { wordWrap = true };
                _note = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 12 };
            }

            string before = (string)entry.BoxedValue ?? "", after = before;
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            if (!table && before.Length <= 20) after = GUILayout.TextField(before, 20, GUILayout.MinWidth(50f), GUILayout.ExpandWidth(true));
            else if (before.Length <= LongestShown) after = GUILayout.TextArea(before, _area, GUILayout.MinWidth(50f), GUILayout.ExpandWidth(true));
            else GUILayout.Label($"{before.Length} characters: too long to show here, edit it in the config file.", _note);

            if (table) CopyPaste(before, ref after);

            string note = PriceTables.Note(entry, out bool bad);
            Color color = GUI.color;
            if (bad) GUI.color = Bad;
            GUILayout.Label(note, _note);
            GUI.color = color;
            GUILayout.EndVertical();

            if (after != before) entry.BoxedValue = after;
        }

        private static void CopyPaste(string before, ref string after)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Copy, GUILayout.ExpandWidth(false))) GUIUtility.systemCopyBuffer = before;
            if (GUILayout.Button(Paste, GUILayout.ExpandWidth(false)) && !string.IsNullOrWhiteSpace(GUIUtility.systemCopyBuffer))
            {
                after = GUIUtility.systemCopyBuffer.Trim();
                GUIUtility.keyboardControl = 0;  // a focused field would keep showing its old text
            }
            GUILayout.EndHorizontal();
        }
    }
}
