using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace CotlMods.SlowProgression
{
    /// <summary>
    /// Replaces the CONTENTS of the game's static tables (the list objects stay the same).
    /// Every reader of a table (HUD, bars, rituals, info cards) reads the list itself, so the UI stays consistent.
    /// The tables are not saved: removing the mod brings back the original thresholds.
    /// </summary>
    internal static class Tables
    {
        private static List<int> _vanillaDi;
        private static List<float> _vanillaSermon;

        /// <summary>The DI table in effect is the original one because nothing is left to unlock (TechTrees).</summary>
        internal static bool DiOriginal { get; private set; }

        internal static void Apply(ModSettings s)
        {
            if (_vanillaDi == null)
            {
                _vanillaDi = new List<int>(DataManager.TargetXP);
                _vanillaSermon = new List<float>(DataManager.PlayerUpgradeTargetXP);
                Plugin.Log.LogInfo($"vanilla tables captured: DI {_vanillaDi.Count} values, sermons {_vanillaSermon.Count} values");
            }

            // Nothing left to unlock: the game already triples the price itself; by default the mod steps aside then.
            DiOriginal = TechTrees.AllUnlocked && !s.SlowWhenAllUnlocked.Value;
            List<int> di = DiOriginal ? new List<int>(_vanillaDi) : BuildDi(s);
            DataManager.TargetXP.Clear();
            DataManager.TargetXP.AddRange(di);

            List<float> sermon = BuildSermon(s);
            DataManager.PlayerUpgradeTargetXP.Clear();
            DataManager.PlayerUpgradeTargetXP.AddRange(sermon);

            DoctrineSpacing.Configure(s);
            BossChestSpacing.Configure(s);
            NightFoxReward.Configure(s);
            SacrificeScaling.Configure(s);
        }

        /// <summary>One log line with what is in effect. Called once the values settle (a slider sends many changes).</summary>
        internal static void LogSummary(ModSettings s)
        {
            if (_vanillaDi == null) return;
            int next = GameManager.GetInstance() != null ? TechTrees.NextPointCost() : -1;
            Plugin.Log.LogMessage(
                $"applied (preset {s.Preset.Value}). DI ({DataManager.TargetXP.Count}{(DiOriginal ? ", original: nothing left to unlock" : "")}" +
                $"{(next >= 0 ? $"; next point {next} devotion" : "")}): {Preview(DataManager.TargetXP.Select(v => v.ToString(CultureInfo.InvariantCulture)))} | " +
                $"sermons ({DataManager.PlayerUpgradeTargetXP.Count}): {Preview(DataManager.PlayerUpgradeTargetXP.Select(v => v.ToString("0.0", CultureInfo.InvariantCulture)))} | " +
                $"doctrine fragment: {DoctrineSpacing.Describe()}; boss chest fragment: {BossChestSpacing.Describe()}; " +
                $"night fox: {NightFoxReward.Describe()} | sacrifice: {SacrificeScaling.Describe()}");
        }

        /// <summary>
        /// Modded / vanilla sermon target of the current level, as DoctrineUpgradeSystem.GetXPTargetBySermon(PlayerUpgrade)
        /// indexes the table: Min(level, Count - 1). 1 when the tables are not applied yet.
        /// </summary>
        internal static float CurrentSermonRatio()
        {
            List<float> vanilla = _vanillaSermon;
            List<float> current = DataManager.PlayerUpgradeTargetXP;
            if (vanilla == null || vanilla.Count == 0 || current == null || current.Count == 0)
            {
                return 1f;
            }
            int level = DoctrineUpgradeSystem.GetLevelBySermon(SermonCategory.PlayerUpgrade);
            float now = current[Mathf.Clamp(level, 0, current.Count - 1)];
            float original = vanilla[Mathf.Clamp(level, 0, vanilla.Count - 1)];
            return original > 0f ? now / original : 1f;
        }

        private static List<int> BuildDi(ModSettings s)
        {
            List<int> result;
            string custom = s.TechTable.Value;
            if (!string.IsNullOrWhiteSpace(custom))
            {
                try
                {
                    result = ModSettings.ParseInts(custom).Select(v => Math.Max(1, v)).ToList();
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError($"CostTable cannot be read ({e.Message}); using the original x CostMultiplier");
                    result = Scaled(s);
                }
            }
            else
            {
                result = Scaled(s);
            }

            // The tutorial needs the first two points (TargetXP[0..1]); they always stay vanilla.
            while (result.Count < 2) result.Add(_vanillaDi[result.Count]);
            result[0] = _vanillaDi[0];
            result[1] = _vanillaDi[1];
            return result;
        }

        private static List<int> Scaled(ModSettings s)
        {
            float k = Mathf.Max(0.01f, s.TechMultiplier.Value);
            return _vanillaDi.Select(v => Math.Max(1, Mathf.FloorToInt(v * k))).ToList();
        }

        private static List<float> BuildSermon(ModSettings s)
        {
            List<float> result;
            string custom = s.SerTable.Value;
            if (!string.IsNullOrWhiteSpace(custom))
            {
                try
                {
                    result = ModSettings.ParseFloats(custom);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError($"TargetTable cannot be read ({e.Message}); using the original x TargetMultiplier");
                    result = _vanillaSermon.Select(v => v * s.SerMultiplier.Value).ToList();
                }
            }
            else
            {
                result = _vanillaSermon.Select(v => v * Mathf.Max(0.01f, s.SerMultiplier.Value)).ToList();
            }

            // The game compares Mathf.RoundToInt(x * 10): keep multiples of 0.1, at least 0.1, non-decreasing.
            float prev = 0f;
            for (int i = 0; i < result.Count; i++)
            {
                float v = Mathf.Max(0.1f, Mathf.Round(result[i] * 10f) / 10f);
                if (v < prev)
                {
                    Plugin.Log.LogWarning($"sermon threshold {i + 1} ({v}) is below the previous one ({prev}); raised to {prev}");
                    v = prev;
                }
                result[i] = v;
                prev = v;
            }

            // At least 10 values: for Pleasure/Winter the game indexes this table up to DoctrineTargetXP.Count-1 = 9.
            while (result.Count < 10) result.Add(result.Count > 0 ? result[result.Count - 1] : _vanillaSermon[result.Count]);
            return result;
        }

        private static string Preview(IEnumerable<string> values)
        {
            List<string> all = values.ToList();
            return all.Count <= 16 ? string.Join(", ", all) : string.Join(", ", all.Take(12)) + ", …, " + string.Join(", ", all.Skip(all.Count - 3));
        }
    }
}
