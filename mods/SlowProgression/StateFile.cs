using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;

namespace CotlMods.SlowProgression
{
    /// <summary>
    /// The mod's own small state, next to the config, not in the save: nikolthor.cotl.slowprogression.state.txt.
    /// Lines "key = value": boss chest counters per save slot ("chest.slot_N"), the last applied preset ("preset.last") and
    /// what each table was last filled for ("table.*", see BranchTable.Start). Deleting the file only restarts the counters.
    /// Never throws.
    /// </summary>
    internal static class StateFile
    {
        private static readonly object Sync = new object();
        private static Dictionary<string, string> _values;

        private static string StatePath => Path.Combine(Paths.ConfigPath, MyPluginInfo.PLUGIN_GUID + ".state.txt");

        public static string Get(string key)
        {
            lock (Sync)
            {
                Load();
                return _values.TryGetValue(key, out string v) ? v : null;
            }
        }

        public static void Set(string key, string value)
        {
            lock (Sync)
            {
                Load();
                if (_values.TryGetValue(key, out string old) && old == value) return;
                _values[key] = value;
                Save();
            }
        }

        private static void Load()
        {
            if (_values != null) return;
            _values = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                // A crash between writing the temp file and replacing the main one leaves only the temp file.
                string path = File.Exists(StatePath) ? StatePath : File.Exists(StatePath + ".tmp") ? StatePath + ".tmp" : null;
                if (path == null) return;
                foreach (string line in File.ReadAllLines(path))
                {
                    if (line.TrimStart().StartsWith("#", StringComparison.Ordinal)) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    _values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"state file cannot be read, starting over: {e.Message}");
            }
        }

        private static void Save()
        {
            try
            {
                var lines = new List<string>
                {
                    "# SlowProgression state, not part of the save. chest.slot_N: boss chests that would give a doctrine",
                    "# fragment in save slot N (0-based). preset.last: the last preset applied. table.*: the multiplier and a checksum",
                    "# of each price table. Deleting this file restarts them.",
                };
                lines.AddRange(_values.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key} = {p.Value}"));
                string tmp = StatePath + ".tmp";
                File.WriteAllLines(tmp, lines);
                if (!File.Exists(StatePath))
                {
                    File.Move(tmp, StatePath);
                    return;
                }
                try
                {
                    File.Replace(tmp, StatePath, null); // atomic on NTFS
                }
                catch (Exception)
                {
                    if (!File.Exists(tmp)) return; // Replace got as far as taking the temp file: nothing to redo
                    File.Delete(StatePath);
                    File.Move(tmp, StatePath);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"state file cannot be written: {e.Message}");
            }
        }
    }
}
