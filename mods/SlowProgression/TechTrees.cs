using System;
using UnityEngine;

namespace CotlMods.SlowProgression
{
    /// <summary>
    /// "Nothing left to unlock" in the technology trees, decided the way the game decides it: !GameManager.HasUnlockAvailable()
    /// (the base tree, plus the Woolhaven tree once WinterSystem is unlocked; nodes hidden behind a system that is not open yet
    /// do not count; GameManager.cs:1895-1910, UpgradeTreeConfiguration.cs:180-229, build 27132732). The same condition makes
    /// the game triple the price of a point itself (DataManager.AllUnlockedMultiplier, DataManager.cs:11216-11226) and, after
    /// the final boss, turn spare points into God Tears at the shrine (BuildingShrine.cs:478-490, 808-830).
    /// Polled once a second: buying a node or a story reveal changes it, and the check is a short loop over the tree.
    /// </summary>
    internal static class TechTrees
    {
        private const float PollSec = 1f;
        private static float _nextPoll;
        private static bool _warned;

        internal static bool AllUnlocked { get; private set; }

        /// <returns>true when the state changed.</returns>
        internal static bool Poll()
        {
            if (Time.realtimeSinceStartup < _nextPoll) return false;
            _nextPoll = Time.realtimeSinceStartup + PollSec;

            // No GameManager (main menu, between scenes): keep the last state rather than flip on every transition.
            if (GameManager.GetInstance() == null) return false;
            bool now;
            try
            {
                now = !GameManager.HasUnlockAvailable();
            }
            catch (Exception e)
            {
                if (!_warned)
                {
                    _warned = true;
                    Plugin.Log.LogWarning($"technology trees: the check failed, the last state is kept ({e.GetType().Name}: {e.Message})");
                }
                return false;
            }
            if (now == AllUnlocked) return false;
            AllUnlocked = now;
            return true;
        }

        /// <summary>The devotion the next point costs now, with the game's own x3; -1 if it cannot be read.</summary>
        internal static int NextPointCost()
        {
            try
            {
                if (DataManager.Instance == null || DataManager.TargetXP.Count == 0) return -1;
                int index = Mathf.Clamp(DataManager.Instance.Level, 0, DataManager.TargetXP.Count - 1);
                return DataManager.GetTargetXP(index);
            }
            catch
            {
                return -1;
            }
        }
    }
}
