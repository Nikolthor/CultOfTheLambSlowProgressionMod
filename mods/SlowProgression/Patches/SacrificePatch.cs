using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CotlMods.SlowProgression
{
    /// <summary>
    /// The sacrifice ritual gives sermon XP = the CURRENT level target x GetDevotionGain(level)/100
    /// (RitualSacrifice.cs:289, build 27132732): 40-100 %, a whole level for a follower of level 4+.
    /// With slowed targets it would stay a whole level, so the sacrifice would not be slowed at all.
    /// Postfix on RitualSacrifice.GetDevotionGain divides the percentage by (modded target / vanilla target) of the
    /// current level, so the sacrifice gives the vanilla amount of XP. The same method feeds the preview card
    /// (SacrificeFollowerInfoCard.cs:34) and the follower list (RitualSacrifice.cs:80, 106), so all of them agree.
    /// The method is ~29 bytes of IL: above Mono's inlining limit (20), so callers do not inline it.
    /// </summary>
    internal static class SacrificePatch
    {
        internal static void Apply(Harmony harmony)
        {
            MethodInfo target = AccessTools.Method(typeof(RitualSacrifice), nameof(RitualSacrifice.GetDevotionGain), new[] { typeof(int) });
            if (target == null || target.ReturnType != typeof(int))
            {
                Plugin.Log.LogError("sacrifice: RitualSacrifice.GetDevotionGain(int) not found; the sacrifice stays vanilla (a share of the slowed target).");
                return;
            }
            // Last: another mod's postfix may rewrite the percentage (Cult of QoL Collection 2.4.6, "Uncap Level Benefits");
            // the share must be taken of the final value, whatever the load order.
            harmony.Patch(target, postfix: new HarmonyMethod(AccessTools.Method(typeof(SacrificePatch), nameof(Postfix))) { priority = Priority.Last });
            Plugin.Log.LogInfo("sacrifice: share of the vanilla target hook installed (RitualSacrifice.GetDevotionGain)");
        }

        private static void Postfix(ref int __result)
        {
            try
            {
                __result = SacrificeScaling.Scale(__result);
            }
            catch
            {
                // keep the game's value
            }
        }
    }

    internal static class SacrificeScaling
    {
        private static volatile bool _enabled;

        internal static void Configure(ModSettings s) => _enabled = s.SlowSacrifice.Value;

        internal static string Describe() => _enabled ? "share of the vanilla target" : "share of the current target (original)";

        /// <summary>Percent of the current target -> percent that gives the same XP as in the original.</summary>
        internal static int Scale(int percent)
        {
            if (!_enabled || DataManager.Instance == null)
            {
                return percent;
            }
            float ratio = Tables.CurrentSermonRatio();
            if (ratio <= 1.0001f)
            {
                return percent;
            }
            return Math.Max(1, Mathf.RoundToInt(percent / ratio));
        }
    }
}
