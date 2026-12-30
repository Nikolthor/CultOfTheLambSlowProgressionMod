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
        private static string _raisedIn;

        internal static void Capture()
        {
            _vanillaDi = new List<int>(DataManager.TargetXP);
            _vanillaSermon = new List<float>(DataManager.PlayerUpgradeTargetXP);
            Plugin.Log.LogInfo($"vanilla tables captured: DI {_vanillaDi.Count} values, sermons {_vanillaSermon.Count} values");
        }

        internal static void Apply(ModSettings s)
        {
            // Nothing left to unlock: the mod's prices step aside, wherever they come from. The original x the game's own 3
            // applies then, or the price of UnlockedPrice.
            List<int> di = TechTrees.AllUnlocked ? new List<int>(_vanillaDi) : BuildDi(s);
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

        /// <summary>
        /// The devotion bar shows the price it read when devotion last came in. After a change of the price: read it again.
        /// The same method the game calls then (HUD_XP.cs, build 27132732); it only redraws. No bar on the screen: nothing.
        /// </summary>
        internal static void RedrawDevotionBar()
        {
            HUD_XP bar = UnityEngine.Object.FindObjectOfType<HUD_XP>();
            if (bar != null) bar.OnGetXP();
        }

        /// <summary>One log line with what is in effect. Called once the values settle (a slider sends many changes).</summary>
        internal static void LogSummary(ModSettings s)
        {
            if (_vanillaDi == null) return;
            int next = GameManager.GetInstance() != null ? TechTrees.NextPointCost() : -1;
            Plugin.Log.LogMessage(
                $"applied (preset {s.Preset.Value}). DI ({DataManager.TargetXP.Count}{(TechTrees.AllUnlocked ? ", original: nothing left to unlock" : PriceTables.Technologies.Active != null ? " from the table" : "")}" +
                $"{(next >= 0 ? $"; next point {next} devotion" : "")}): {Preview(DataManager.TargetXP.Select(v => v.ToString(CultureInfo.InvariantCulture)))} | " +
                $"sermons ({DataManager.PlayerUpgradeTargetXP.Count}{(PriceTables.Sermons.Active != null ? " from the table" : "")}): {Preview(DataManager.PlayerUpgradeTargetXP.Select(v => v.ToString("0.0", CultureInfo.InvariantCulture)))} | " +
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

        /// <summary>The prices of a multiplier, as the text of CostTable.</summary>
        internal static string TechText(float multiplier) => OwnTable.Text(ScaledDi(multiplier).Select(v => (float)v));

        /// <summary>The level costs of a multiplier, as the text of TargetTable.</summary>
        internal static string SermonText(float multiplier) => OwnTable.Text(ScaledSermon(multiplier));

        private static List<int> BuildDi(ModSettings s)
        {
            string table = PriceTables.Technologies.Active;
            if (table == null) return ScaledDi(s.TechMultiplier.Value);
            return KeepTutorial(OwnTable.Values(table).Select(v => (int)v).ToList());
        }

        internal static int LastTechPrice(ModSettings s) => BuildDi(s).Last();

        private static List<int> ScaledDi(float multiplier)
        {
            float k = Mathf.Max(0.01f, multiplier);
            return KeepTutorial(_vanillaDi.Select(v => Math.Max(1, Mathf.FloorToInt(v * k))).ToList());
        }

        /// <summary>The tutorial needs the first two points (TargetXP[0..1]); they always stay vanilla.</summary>
        private static List<int> KeepTutorial(List<int> prices)
        {
            prices[0] = _vanillaDi[0];
            prices[1] = _vanillaDi[1];
            return prices;
        }

        private static List<float> BuildSermon(ModSettings s)
        {
            string table = PriceTables.Sermons.Active;
            List<float> result = table == null ? ScaledSermon(s.SerMultiplier.Value) : OwnTable.Values(table).Select(Tenths).ToList();

            // A level never costs less than the one before it.
            var raised = new List<string>();
            for (int i = 1; i < result.Count; i++)
            {
                if (result[i] >= result[i - 1]) continue;
                raised.Add($"{i + 1} ({OwnTable.Text(result[i])} -> {OwnTable.Text(result[i - 1])})");
                result[i] = result[i - 1];
            }
            if (raised.Count == 0) _raisedIn = null;
            else if (_raisedIn != table)
            {
                _raisedIn = table;
                Plugin.Log.LogWarning($"TargetTable: a level cannot cost less than the one before it, raised: {OwnTable.Short(string.Join(", ", raised))}");
            }

            // At least 10 values: for Pleasure/Winter the game indexes this table up to DoctrineTargetXP.Count-1 = 9.
            while (result.Count < 10) result.Add(result[result.Count - 1]);
            return result;
        }

        private static List<float> ScaledSermon(float multiplier)
        {
            float k = Mathf.Max(0.01f, multiplier);
            return _vanillaSermon.Select(v => Tenths(v * k)).ToList();
        }

        /// <summary>The game compares Mathf.RoundToInt(x * 10): multiples of 0.1, at least 0.1.</summary>
        private static float Tenths(float v) => Mathf.Max(0.1f, Mathf.Round(v * 10f) / 10f);

        private static string Preview(IEnumerable<string> values)
        {
            List<string> all = values.ToList();
            return all.Count <= 16 ? string.Join(", ", all) : string.Join(", ", all.Take(12)) + ", …, " + string.Join(", ", all.Skip(all.Count - 3));
        }
    }
}
