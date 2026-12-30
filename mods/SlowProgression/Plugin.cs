using System;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CotlMods.SlowProgression
{
    /// <summary>
    /// Slow Progression. Checked against game build 27132732 (1.5.26).
    ///  - Technologies: replaces the contents of DataManager.TargetXP (the first 2 entries stay vanilla: the tutorial needs them).
    ///    When nothing is left to unlock (TechTrees), the original table is put back and PriceWhenAllUnlocked applies.
    ///  - Sermons: replaces the contents of DataManager.PlayerUpgradeTargetXP.
    ///  - Doctrines: transpiler on the "% 3" of the level-up coroutines (DoctrineSpacingPatch), a gate on the fragment
    ///    of boss chests (BossChestPatch; its counter is in a state file next to the config, not in the save) and the
    ///    Night Fox reward count (NightFoxPatch).
    ///  - Sacrifice: its sermon XP is a share of the vanilla target, not of the slowed one (SacrificePatch).
    ///  - Presets write the values (Presets.cs); the F1 window of BepInEx.ConfigurationManager shows the settings if it
    ///    is installed (not a dependency).
    /// Writes nothing to DataManager or the save. Never touches the achievement code (AchievementsWrapper, Steamworks).
    /// The config is applied live: the F1 window and editing the .cfg while the game runs both reapply the tables.
    /// </summary>
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    // Optional: when Cult of QoL Collection is installed, it loads first, so its mass level-up can get the fragment step.
    [BepInDependency(DoctrineSpacingPatch.QolGuid, BepInDependency.DependencyFlags.SoftDependency)]
#if DEBUG
    // A Debug build runs only next to DevSafety, the author's private test harness (blocks achievements, sends saves to a
    // sandbox), so testing can never unlock an achievement. Without it BepInEx will not load a Debug build. Do not remove;
    // build Release to play.
    [BepInDependency("cotl.dev.devsafety", BepInDependency.DependencyFlags.HardDependency)]
#endif
    public sealed class Plugin : BaseUnityPlugin
    {
        private const float SummaryDelaySec = 1.5f;
        // A change is applied once the values settle: a slider sends many, and saving the config makes the watcher reload it.
        private const float ApplyDelaySec = 0.75f;

        internal static ManualLogSource Log;
        internal static ModSettings Settings;

        private PresetController _presets;
        private FileSystemWatcher _watcher;
        private volatile bool _fileChanged;
        private bool _dirty = true;
        private bool _tableWaits;
        private float _applyAt;
        private float _summaryAt = -1f;

        private void Awake()
        {
            Log = Logger;
            Settings = new ModSettings(Config);
            ConfigMigration.Run(Settings);
            PriceTables.Initialize(Settings);
            _applyAt = 0f; // the first application is right away

            DoctrineSpacing.Configure(Settings);
            BossChestSpacing.Configure(Settings);
            NightFoxReward.Configure(Settings);
            SacrificeScaling.Configure(Settings);
            var harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            // Each patch on its own: if one throws (a game update), the others and the config watcher still go in.
            SafePatch("doctrines", () => DoctrineSpacingPatch.Apply(harmony));
            SafePatch("doctrines (Cult of QoL Collection)", () => DoctrineSpacingPatch.ApplyQol(harmony));
            SafePatch("boss chests", () => BossChestPatch.Apply(harmony));
            SafePatch("night fox", () => NightFoxPatch.Apply(harmony));
            SafePatch("sacrifice", () => SacrificePatch.Apply(harmony));
            SafePatch("price when all is unlocked", () => UnlockedPricePatch.Apply(harmony));
            WatchConfigFile();

            Log.LogInfo($"{MyPluginInfo.PLUGIN_NAME} {MyPluginInfo.PLUGIN_VERSION} loaded; config: {Config.ConfigFilePath}");
        }

        /// <summary>In the first Update: the tables are filled from the game's original ones.</summary>
        private void StartSettings()
        {
            _presets = new PresetController(Settings);
            try
            {
                Tables.Capture();
                PriceTables.Start();
            }
            catch (Exception e)
            {
                Log.LogError($"reading the original tables failed: {e}");
            }
            _presets.Initialize();
            Config.SettingChanged += (_, __) => MarkDirty();
        }

        private void MarkDirty()
        {
            _dirty = true;
            _applyAt = Time.realtimeSinceStartup + ApplyDelaySec;
        }

        private static void SafePatch(string what, Action apply)
        {
            try
            {
                apply();
            }
            catch (Exception e)
            {
                Log.LogError($"{what}: patching failed, this part stays vanilla: {e.GetType().Name}: {e.Message}");
            }
        }

        // The tables are applied in Update, not in Awake: by then Unity and the game's static classes are ready.
        private void Update()
        {
            if (_presets == null) StartSettings();

            // Not while the F1 window is open: it saves the file on every keystroke, and reading it back would cut the space
            // just typed at the end of a table.
            if (_fileChanged && !SettingsWindow.IsOpen())
            {
                _fileChanged = false;
                // The watcher also fires for our own saves; then nothing changes and nothing is logged.
                _presets.BeginReload();
                try
                {
                    Config.Reload();
                }
                catch (Exception e)
                {
                    Log.LogError($"config reload failed: {e.Message}");
                }
                int changed = _presets.EndReload();
                if (changed > 0) Log.LogInfo($"config file edited: {changed} setting(s) changed");
            }

            if (TechTrees.Poll())
            {
                Log.LogMessage(TechTrees.AllUnlocked
                    ? $"technology trees: nothing left to unlock -> a point costs {Settings.UnlockedPriceText.Value} (PriceWhenAllUnlocked)"
                    : "technology trees: something can be unlocked again -> the mod's Divine Inspiration price");
                _dirty = true;
                _applyAt = 0f;
            }

            // A table typed in the F1 window waits until the window is closed; everything else applies meanwhile.
            if (_tableWaits && !SettingsWindow.IsOpen())
            {
                _dirty = true;
                _applyAt = 0f;
            }

            if (_dirty && Time.realtimeSinceStartup >= _applyAt)
            {
                try
                {
                    _tableWaits = PriceTables.Settle(SettingsWindow.IsOpen());
                    _presets.Refresh(_tableWaits);
                    Tables.Apply(Settings);
                    Tables.RedrawDevotionBar();
                }
                catch (Exception e)
                {
                    Log.LogError($"applying tables failed, vanilla values kept where possible: {e}");
                }
                _dirty = false;  // last: filling a table changes a setting too
                _summaryAt = Time.realtimeSinceStartup + SummaryDelaySec;
            }

            if (_summaryAt >= 0f && Time.realtimeSinceStartup >= _summaryAt)
            {
                _summaryAt = -1f;
                try
                {
                    Tables.LogSummary(Settings);
                }
                catch (Exception e)
                {
                    Log.LogWarning($"summary failed: {e.Message}");
                }
            }
        }

        private void WatchConfigFile()
        {
            try
            {
                string path = Config.ConfigFilePath;
                _watcher = new FileSystemWatcher(Path.GetDirectoryName(path), Path.GetFileName(path))
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                    EnableRaisingEvents = true,
                };
                // Some editors save by writing a temp file and renaming it over the config: Created / Renamed.
                _watcher.Changed += (_, __) => _fileChanged = true;
                _watcher.Created += (_, __) => _fileChanged = true;
                _watcher.Renamed += (_, __) => _fileChanged = true;
            }
            catch (Exception e)
            {
                Log.LogWarning($"config file watcher unavailable (changes apply after a restart): {e.Message}");
            }
        }

        private void OnDestroy() => _watcher?.Dispose();
    }
}
