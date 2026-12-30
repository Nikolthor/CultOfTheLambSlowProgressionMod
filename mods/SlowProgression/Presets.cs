using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;

namespace CotlMods.SlowProgression
{
    /// <summary>
    /// Presets only write values. Rules:
    ///  - choosing a preset (F1 window, or the config file while the game runs) writes its values, the advanced tables
    ///    are cleared;
    ///  - changing any value by hand sets the preset field to the preset the values now match, or to Custom;
    ///  - choosing Custom changes nothing;
    ///  - at start the preset is not re-applied, so hand edits stay. Exception: the preset field was changed in the file
    ///    while the game was closed (e.g. in r2modman's config editor): it differs from the last applied one kept in
    ///    the state file, so it is applied.
    /// </summary>
    internal sealed class PresetController
    {
        private const string LastKey = "preset.last";

        private sealed class Values
        {
            public float Di, Sermon, LevelUp, Chest;
            public int Fox;
            public bool Sacrifice;
        }

        // The same factor for every source of all three branches; the Night Fox gives whole fragments (3 / factor, rounded).
        // StrongFastTech is Strong with technologies at x2: the technology tree is the
        // longest branch to finish, and it is the one the player feels most.
        private static readonly Dictionary<Preset, Values> Table = new Dictionary<Preset, Values>
        {
            [Preset.Original] = new Values { Di = 1f, Sermon = 1f, LevelUp = 3f, Chest = 1f, Fox = 3, Sacrifice = false },
            [Preset.Light] = new Values { Di = 1.5f, Sermon = 1.5f, LevelUp = 4.5f, Chest = 1.5f, Fox = 2, Sacrifice = true },
            [Preset.Medium] = new Values { Di = 2f, Sermon = 2f, LevelUp = 6f, Chest = 2f, Fox = 2, Sacrifice = true },
            [Preset.StrongFastTech] = new Values { Di = 2f, Sermon = 3f, LevelUp = 9f, Chest = 3f, Fox = 1, Sacrifice = true },
            [Preset.Strong] = new Values { Di = 3f, Sermon = 3f, LevelUp = 9f, Chest = 3f, Fox = 1, Sacrifice = true },
            [Preset.VeryStrong] = new Values { Di = 4f, Sermon = 4f, LevelUp = 12f, Chest = 4f, Fox = 1, Sacrifice = true },
        };

        private readonly ModSettings _s;
        private bool _applying;
        private bool _reloading;
        private bool _presetChangedInReload;
        private int _valuesChangedInReload;

        internal PresetController(ModSettings s)
        {
            _s = s;
            s.File.SettingChanged += OnSettingChanged;
        }

        internal void Initialize()
        {
            try
            {
                Preset label = _s.Preset.Value;
                Preset match = Match();
                string last = StateFile.Get(LastKey);
                if (label != match)
                {
                    if (label != Preset.Custom && last != null && last != label.ToString())
                    {
                        Apply(label, $"the preset was changed in the config file from {last} while the game was closed");
                    }
                    else if (label != Preset.Custom || last == null)
                    {
                        Relabel(match, "the values in the config file do not match the chosen preset");
                    }
                }
                StateFile.Set(LastKey, _s.Preset.Value.ToString());
                Plugin.Log.LogInfo($"preset: {_s.Preset.Value}");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"preset check at start failed, the values are used as they are: {e.Message}");
            }
        }

        /// <summary>Around ConfigFile.Reload(): the reload sets entries one by one, so decide only after all are read.</summary>
        internal void BeginReload()
        {
            _reloading = true;
            _presetChangedInReload = false;
            _valuesChangedInReload = 0;
        }

        /// <returns>How many settings the file edit changed.</returns>
        internal int EndReload()
        {
            _reloading = false;
            int changed = _valuesChangedInReload + (_presetChangedInReload ? 1 : 0);
            if (_presetChangedInReload) Handle(true);
            else if (_valuesChangedInReload > 0) Handle(false);
            return changed;
        }

        private void OnSettingChanged(object sender, SettingChangedEventArgs e)
        {
            if (_applying) return;
            bool isPreset = e.ChangedSetting == _s.Preset;
            if (_reloading)
            {
                if (isPreset) _presetChangedInReload = true;
                else _valuesChangedInReload++;
                return;
            }
            Handle(isPreset);
        }

        private void Handle(bool presetChanged)
        {
            try
            {
                if (presetChanged)
                {
                    if (_s.Preset.Value != Preset.Custom) Apply(_s.Preset.Value, "chosen");
                    else StateFile.Set(LastKey, Preset.Custom.ToString());
                    return;
                }
                Preset match = Match();
                if (match != _s.Preset.Value) Relabel(match, "a value was changed by hand");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"preset handling failed, the values are used as they are: {e.Message}");
            }
        }

        private void Apply(Preset p, string why)
        {
            Values v = Table[p];
            bool save = _s.File.SaveOnConfigSet;
            _applying = true;
            try
            {
                _s.File.SaveOnConfigSet = false;
                _s.TechMultiplier.Value = v.Di;
                _s.TechTable.Value = "";
                _s.DocLevelUpStep.Value = v.LevelUp;
                _s.DocRule.Value = "";
                _s.BossChestEveryNth.Value = v.Chest;
                _s.NightFoxFragments.Value = v.Fox;
                _s.SerMultiplier.Value = v.Sermon;
                _s.SerTable.Value = "";
                _s.SlowSacrifice.Value = v.Sacrifice;
                if (_s.Preset.Value != p) _s.Preset.Value = p;
            }
            finally
            {
                _s.File.SaveOnConfigSet = save;
                _applying = false;
            }
            _s.File.Save();
            StateFile.Set(LastKey, p.ToString());
            Plugin.Log.LogMessage($"preset {p} applied ({why})");
        }

        private void Relabel(Preset match, string why)
        {
            _applying = true;
            try
            {
                _s.Preset.Value = match;
            }
            finally
            {
                _applying = false;
            }
            StateFile.Set(LastKey, match.ToString());
            Plugin.Log.LogInfo($"preset field set to {match} ({why})");
        }

        internal Preset Match()
        {
            foreach (KeyValuePair<Preset, Values> p in Table)
            {
                if (Matches(p.Value)) return p.Key;
            }
            return Preset.Custom;
        }

        private bool Matches(Values v) =>
            Near(_s.TechMultiplier.Value, v.Di) && string.IsNullOrWhiteSpace(_s.TechTable.Value) &&
            Near(_s.DocLevelUpStep.Value, v.LevelUp) && string.IsNullOrWhiteSpace(_s.DocRule.Value) &&
            Near(_s.BossChestEveryNth.Value, v.Chest) && _s.NightFoxFragments.Value == v.Fox &&
            Near(_s.SerMultiplier.Value, v.Sermon) && string.IsNullOrWhiteSpace(_s.SerTable.Value) &&
            _s.SlowSacrifice.Value == v.Sacrifice;

        private static bool Near(float a, float b) => Math.Abs(a - b) < 0.001f;
    }

    /// <summary>
    /// Config files of 0.1-0.2 had an "Enabled" switch per branch; 0.3 has none (x1 = the original). An old
    /// "Enabled = false" is turned into the original values of that branch, then the old keys are removed.
    /// </summary>
    internal static class ConfigMigration
    {
        internal static void Run(ModSettings s)
        {
            try
            {
                var orphans = AccessTools.Property(typeof(ConfigFile), "OrphanedEntries")?.GetValue(s.File) as Dictionary<ConfigDefinition, string>;
                if (orphans == null) return;
                var old = orphans.Keys.Where(d => d.Key == "Enabled" &&
                                                  (d.Section == "1. Technologies" || d.Section == "2. Doctrines" || d.Section == "3. Sermons")).ToList();
                if (old.Count == 0) return;

                bool save = s.File.SaveOnConfigSet;
                s.File.SaveOnConfigSet = false;
                try
                {
                    foreach (ConfigDefinition d in old)
                    {
                        if (string.Equals(orphans[d]?.Trim(), "false", StringComparison.OrdinalIgnoreCase))
                        {
                            switch (d.Section)
                            {
                                case "1. Technologies":
                                    s.TechMultiplier.Value = 1f;
                                    s.TechTable.Value = "";
                                    break;
                                case "2. Doctrines":
                                    s.DocLevelUpStep.Value = 3f;
                                    s.DocRule.Value = "";
                                    s.BossChestEveryNth.Value = 1f;
                                    s.NightFoxFragments.Value = 3;
                                    break;
                                case "3. Sermons":
                                    s.SerMultiplier.Value = 1f;
                                    s.SerTable.Value = "";
                                    s.SlowSacrifice.Value = false;
                                    break;
                            }
                            Plugin.Log.LogMessage($"config: [{d.Section}] Enabled = false from an older version -> the original values of that branch");
                        }
                        orphans.Remove(d);
                    }
                }
                finally
                {
                    s.File.SaveOnConfigSet = save;
                }
                s.File.Save();
                Plugin.Log.LogInfo($"config: removed {old.Count} old \"Enabled\" switch(es) (0.3 uses x1 for the original)");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"config migration skipped: {e.Message}");
            }
        }
    }
}
