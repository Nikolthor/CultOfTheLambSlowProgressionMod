using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace CotlMods.SlowProgression
{
    /// <summary>
    /// The Night Fox reward: after the last (third) encounter Interaction_NightFox.ExitRoutine gives a whole stone
    /// (Interaction_NightFox.cs:436-453, build 27132732):
    ///   if (TrySermonsStillAvailable() && TryGetStillDoctrineStone() && GetVariable(FirstDoctrineStone))
    ///     for (int i = 3; --i >= 0;) { Spawn(DOCTRINE_STONE, 1, ...).GetComponent&lt;Interaction_DoctrineStone&gt;()...; wait 0.2 s }
    /// IL of the coroutine: ldarg.0; ldc.i4.3; stfld int32 '&lt;i&gt;5__3'. The ldc.i4.3 is replaced with NightFoxReward.Count().
    /// Spawn itself is not touched: the game calls GetComponent on its result without a null check, so a smaller count
    /// is the only safe way. Only all-or-nothing: exactly one such place, otherwise the fox stays vanilla.
    /// </summary>
    internal static class NightFoxPatch
    {
        private static int _replaced;

        internal static void Apply(Harmony harmony)
        {
            List<MethodBase> targets = typeof(Interaction_NightFox)
                .GetNestedTypes(AccessTools.all)
                .Where(t => t.Name.StartsWith("<ExitRoutine>", StringComparison.Ordinal))
                .Select(t => (MethodBase)AccessTools.Method(t, "MoveNext"))
                .Where(m => m != null && CountSites(m) > 0)
                .ToList();

            int found = targets.Sum(CountSites);
            if (targets.Count != 1 || found != 1)
            {
                Plugin.Log.LogError($"night fox: expected 1 reward loop in ExitRoutine, found {found} in {targets.Count} method(s). " +
                                    "The fox reward stays vanilla (3 fragments). Did a game update change the code?");
                return;
            }

            MethodBase target = targets[0];
            _replaced = 0;
            harmony.Patch(target, transpiler: new HarmonyMethod(AccessTools.Method(typeof(NightFoxPatch), nameof(Transpiler))));
            if (_replaced != 1)
            {
                harmony.Unpatch(target, HarmonyPatchType.Transpiler, harmony.Id);
                Plugin.Log.LogError($"night fox: replaced {_replaced} of 1; the patch was removed, the fox reward stays vanilla.");
                return;
            }
            Plugin.Log.LogInfo($"night fox: reward hook installed ({target.DeclaringType?.Name}.MoveNext)");
        }

        private static int CountSites(MethodBase method)
        {
            try
            {
                return FindSites(PatchProcessor.GetOriginalInstructions(method)).Count;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"night fox: could not read the IL of {method.DeclaringType?.Name}: {e.Message}");
                return 0;
            }
        }

        /// <summary>
        /// Indices of "ldc.i4.3" that come within 12 instructions after "call TryGetStillDoctrineStone" and are stored
        /// right away into the coroutine's int loop field ("&lt;i&gt;5__N").
        /// </summary>
        private static List<int> FindSites(List<CodeInstruction> code)
        {
            var sites = new List<int>();
            MethodInfo stillStone = AccessTools.Method(typeof(DoctrineUpgradeSystem), nameof(DoctrineUpgradeSystem.TryGetStillDoctrineStone));
            for (int i = 0; i < code.Count; i++)
            {
                if (!code[i].Calls(stillStone)) continue;
                for (int j = i + 1; j <= i + 12 && j + 1 < code.Count; j++)
                {
                    if (code[j].opcode == OpCodes.Ldc_I4_3 && code[j + 1].opcode == OpCodes.Stfld &&
                        code[j + 1].operand is FieldInfo f && f.FieldType == typeof(int) && f.Name.StartsWith("<i>", StringComparison.Ordinal))
                    {
                        sites.Add(j);
                        break;
                    }
                }
            }
            return sites;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = instructions.ToList();
            MethodInfo hook = AccessTools.Method(typeof(NightFoxReward), nameof(NightFoxReward.Count));
            foreach (int j in FindSites(code))
            {
                var call = new CodeInstruction(OpCodes.Call, hook);
                call.labels.AddRange(code[j].labels);
                call.blocks.AddRange(code[j].blocks);
                code[j] = call;
                _replaced++;
            }
            return code;
        }
    }

    /// <summary>How many fragments the Night Fox gives. Called from the patched IL: must never throw.</summary>
    public static class NightFoxReward
    {
        private const int Vanilla = 3;
        private static volatile int _count = Vanilla;

        internal static void Configure(ModSettings s) => _count = Math.Max(0, Math.Min(Vanilla, s.NightFoxFragments.Value));

        internal static string Describe() => $"{_count} of {Vanilla} fragments";

        public static int Count()
        {
            try
            {
                int c = _count;
                // PaceLogger reads this line (the original count is 3) for the pace report.
                Plugin.Log.LogInfo($"night fox reward: {c} of {Vanilla} fragments given");
                return c;
            }
            catch
            {
                return Vanilla;
            }
        }
    }
}
