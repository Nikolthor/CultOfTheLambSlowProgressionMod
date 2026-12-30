using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace CotlMods.SlowProgression
{
    /// <summary>
    /// Doctrine fragments from boss and mini-boss chests. Interaction_Chest.GiveBossReward (a coroutine) gives a fragment
    /// in two places (small chest, Interaction_Chest.cs:634; big chest, :837, build 27132732):
    ///   if (TrySermonsStillAvailable() && TryGetStillDoctrineStone() && DataManager.Instance.GetVariable(FirstDoctrineStone))
    ///   { ... InventoryItem.Spawn(DOCTRINE_STONE, 1, ...) ... }
    /// After the GetVariable call (a bool on the stack) the transpiler inserts "ldc.i4 site; call BossChestSpacing.Allow(bool, int)":
    /// it passes only every Nth chest that would give a fragment. The rest of the chest (gold, items) is not touched.
    /// Only all-or-nothing: if the pattern is not found exactly twice, the patch is removed (chests stay vanilla).
    /// The "forced item" of a chest (ForceIncludeItem, :619-625) is game data and is not touched.
    /// </summary>
    internal static class BossChestPatch
    {
        private const int ExpectedSites = 2;
        private static int _inserted;

        internal static void Apply(Harmony harmony)
        {
            List<MethodBase> targets = typeof(Interaction_Chest)
                .GetNestedTypes(AccessTools.all)
                .Where(t => t.Name.StartsWith("<GiveBossReward>", StringComparison.Ordinal))
                .Select(t => (MethodBase)AccessTools.Method(t, "MoveNext"))
                .Where(m => m != null && CountSites(m) > 0)
                .ToList();

            int found = targets.Sum(CountSites);
            if (targets.Count != 1 || found != ExpectedSites)
            {
                Plugin.Log.LogError($"boss chests: expected {ExpectedSites} fragment checks in GiveBossReward, found {found} " +
                                    $"in {targets.Count} method(s). Chests stay vanilla. Did a game update change the code?");
                return;
            }

            MethodBase target = targets[0];
            _inserted = 0;
            harmony.Patch(target, transpiler: new HarmonyMethod(AccessTools.Method(typeof(BossChestPatch), nameof(Transpiler))));
            if (_inserted != ExpectedSites)
            {
                harmony.Unpatch(target, HarmonyPatchType.Transpiler, harmony.Id);
                Plugin.Log.LogError($"boss chests: inserted {_inserted} of {ExpectedSites}; the patch was removed, chests stay vanilla.");
                return;
            }
            Plugin.Log.LogInfo($"boss chests: fragment hook installed in {_inserted} places ({target.DeclaringType?.Name}.MoveNext)");
        }

        private static int CountSites(MethodBase method)
        {
            try
            {
                return FindSites(PatchProcessor.GetOriginalInstructions(method)).Count;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"boss chests: could not read the IL of {method.DeclaringType?.Name}: {e.Message}");
                return 0;
            }
        }

        /// <summary>
        /// Indices of "callvirt DataManager.GetVariable" that follow "call TryGetStillDoctrineStone" (within 6 instructions),
        /// are followed by a conditional branch, and lead to "InventoryItem.Spawn" with the DOCTRINE_STONE constant
        /// within 16 instructions.
        /// </summary>
        private static List<int> FindSites(List<CodeInstruction> code)
        {
            var sites = new List<int>();
            MethodInfo stillStone = AccessTools.Method(typeof(DoctrineUpgradeSystem), nameof(DoctrineUpgradeSystem.TryGetStillDoctrineStone));
            int stoneType = (int)InventoryItem.ITEM_TYPE.DOCTRINE_STONE;
            for (int i = 0; i < code.Count; i++)
            {
                if (!code[i].Calls(stillStone))
                {
                    continue;
                }
                for (int j = i + 1; j <= i + 6 && j + 1 < code.Count; j++)
                {
                    if (!(code[j].operand is MethodInfo m) || m.Name != nameof(DataManager.GetVariable) || m.DeclaringType != typeof(DataManager))
                    {
                        continue;
                    }
                    if (!code[j + 1].Branches(out _))
                    {
                        break;
                    }
                    bool stone = false;
                    for (int k = j + 2; k <= j + 16 && k < code.Count; k++)
                    {
                        if (code[k].LoadsConstant(stoneType)) stone = true;
                        if (stone && code[k].operand is MethodInfo s && s.Name == nameof(InventoryItem.Spawn) && s.DeclaringType == typeof(InventoryItem))
                        {
                            sites.Add(j);
                            break;
                        }
                    }
                    break;
                }
            }
            return sites;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = instructions.ToList();
            MethodInfo hook = AccessTools.Method(typeof(BossChestSpacing), nameof(BossChestSpacing.Allow));
            List<int> sites = FindSites(code).OrderBy(x => x).ToList();
            // Insert from the end so the earlier indices stay valid. bool -> Allow(bool, site) -> bool: the stack is
            // unchanged. Site 1 = the first check in IL order (small chest, :634), site 2 = the big chest (:837).
            for (int n = sites.Count - 1; n >= 0; n--)
            {
                code.Insert(sites[n] + 1, new CodeInstruction(OpCodes.Ldc_I4, n + 1));
                code.Insert(sites[n] + 2, new CodeInstruction(OpCodes.Call, hook));
                _inserted++;
            }
            return code;
        }
    }

    /// <summary>
    /// Every Nth boss chest that would give a fragment gives it (fractional N on average). The counter is kept per save
    /// slot in the state file next to the config (not in the save, see StateFile). Like SpaceOutDoctrineStones it
    /// starts at -1, so the first such chest gives a fragment. Chests are counted at any setting, also at 1, so the pace
    /// report knows how many fragments the original would have given. Called from the patched IL: must never throw.
    /// </summary>
    public static class BossChestSpacing
    {
        private const string KeyPrefix = "chest.slot_";
        private static volatile float _every = 1f;

        internal static void Configure(ModSettings s) => _every = Math.Max(1f, s.BossChestEveryNth.Value);

        internal static string Describe() => Every.Describe(_every, "chest");

        /// <summary>For PaceLogger (read by reflection): the chest counter of the current slot, -1 if there was none.</summary>
        public static int CounterForCurrentSlot
        {
            get
            {
                try
                {
                    return Read(SaveAndLoad.SAVE_SLOT);
                }
                catch
                {
                    return -1;
                }
            }
        }

        /// <summary>wouldGive = the game's own check (stones still needed etc.). Counts only chests that would give.</summary>
        public static bool Allow(bool wouldGive, int site)
        {
            if (!wouldGive)
            {
                return false;
            }
            try
            {
                float every = _every;
                int slot = SaveAndLoad.SAVE_SLOT;
                int counter = Read(slot) + 1;
                StateFile.Set(KeyPrefix + slot.ToString(CultureInfo.InvariantCulture), counter.ToString(CultureInfo.InvariantCulture));
                bool give = Every.Gives(counter, every);
                string kind = site == 2 ? "big chest" : "small chest";
                Plugin.Log.LogInfo($"boss chest #{counter + 1} in this slot ({kind}): fragment {(give ? "given" : "held back")} ({Every.Describe(every, "chest")})");
                return give;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"boss chest gate failed, the fragment is given as in the original: {e.Message}");
                return true;
            }
        }

        private static int Read(int slot)
        {
            string v = StateFile.Get(KeyPrefix + slot.ToString(CultureInfo.InvariantCulture));
            return v != null && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int c) ? c : -1;
        }
    }
}
