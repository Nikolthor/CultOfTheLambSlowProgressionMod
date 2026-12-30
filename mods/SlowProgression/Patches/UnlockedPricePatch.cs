using System;
using System.Reflection;
using HarmonyLib;

namespace CotlMods.SlowProgression
{
    /// <summary>
    /// The price of a Divine Inspiration point once every technology is unlocked. The game takes TargetXP[level] x 3 then
    /// (DataManager.GetTargetXP, DataManager.cs:14210, build 27132732), so an exact price cannot be written into the table.
    /// Postfix on GetTargetXP, which every reader of the price goes through (PlayerFarming.GetXP, HUD_XP, rituals). Its IL is
    /// 24 bytes: above Mono's inlining limit (20), so callers do not inline it.
    /// </summary>
    internal static class UnlockedPricePatch
    {
        internal static void Apply(Harmony harmony)
        {
            MethodInfo target = AccessTools.Method(typeof(DataManager), nameof(DataManager.GetTargetXP), new[] { typeof(int) });
            if (target == null || target.ReturnType != typeof(int))
            {
                Plugin.Log.LogError("price when all is unlocked: DataManager.GetTargetXP(int) not found; the original price stays.");
                return;
            }
            harmony.Patch(target, postfix: new HarmonyMethod(AccessTools.Method(typeof(UnlockedPricePatch), nameof(Postfix))));
            Plugin.Log.LogInfo("price when all is unlocked: hook installed (DataManager.GetTargetXP)");
        }

        private static void Postfix(ref int __result)
        {
            int price = UnlockedPrice.Now;
            if (price > 0) __result = price;
        }
    }
}
