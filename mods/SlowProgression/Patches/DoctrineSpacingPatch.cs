using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace CotlMods.SlowProgression
{
    /// <summary>
    /// How often a level-up gives a fragment. In both level-up coroutines of interaction_FollowerInteraction
    /// (LevelUpRoutine — a single level-up, LevelUpRoutineTemple — the mass one after a sermon and in the daycare) the game does
    ///   switch (++DataManager.Instance.SpaceOutDoctrineStones % 3) { case 0: spawn a fragment }
    /// IL (build 27132732): stfld SpaceOutDoctrineStones; ldloc.s N; ldc.i4.3; rem. Only case 0 is used
    /// (interaction_FollowerInteraction.cs:1210-1227), so "ldc.i4.3; rem" is replaced with
    /// "call DoctrineSpacing.Remainder(counter); nop": 0 = give a fragment, 1 = not. That allows a fractional step.
    /// Only all-or-nothing: if the pattern is not found exactly once in each of the two places, the patch is removed
    /// (doctrines stay vanilla) and an error is written to the log.
    /// </summary>
    internal static class DoctrineSpacingPatch
    {
        private const int ExpectedSites = 2;
        private static int _replacedInCurrentMethod;

        internal static void Apply(Harmony harmony)
        {
            FieldInfo field = AccessTools.Field(typeof(DataManager), nameof(DataManager.SpaceOutDoctrineStones));
            List<MethodBase> targets = typeof(interaction_FollowerInteraction)
                .GetNestedTypes(AccessTools.all)
                .Where(t => t.Name.StartsWith("<LevelUpRoutine", StringComparison.Ordinal))
                .Select(t => (MethodBase)AccessTools.Method(t, "MoveNext"))
                .Where(m => m != null && HasPattern(m, field))
                .ToList();

            if (targets.Count != ExpectedSites)
            {
                Plugin.Log.LogError($"doctrines: expected {ExpectedSites} level-up coroutines with \"% 3\", found {targets.Count}. " +
                                    "The fragment rate stays vanilla. Did a game update change the code?");
                return;
            }

            var transpiler = new HarmonyMethod(AccessTools.Method(typeof(DoctrineSpacingPatch), nameof(Transpiler)));
            var patched = new List<MethodBase>();
            int sites = 0;
            try
            {
                foreach (MethodBase m in targets)
                {
                    _replacedInCurrentMethod = 0;
                    harmony.Patch(m, transpiler: transpiler);
                    patched.Add(m);
                    sites += _replacedInCurrentMethod;
                    Plugin.Log.LogInfo($"doctrines: {m.DeclaringType?.Name}.MoveNext — replaced {_replacedInCurrentMethod}");
                }
            }
            catch (Exception e)
            {
                // All or nothing: one coroutine patched and the other not would give two different fragment rates.
                Plugin.Log.LogError($"doctrines: patching failed ({e.GetType().Name}: {e.Message})");
                sites = -1;
            }

            if (sites != ExpectedSites)
            {
                foreach (MethodBase m in patched)
                {
                    harmony.Unpatch(m, HarmonyPatchType.Transpiler, harmony.Id);
                }
                Plugin.Log.LogError($"doctrines: replaced {sites} of {ExpectedSites}; the patch was removed, the fragment rate stays vanilla.");
                return;
            }

            _installed = true;
            Plugin.Log.LogInfo($"doctrines: fragment-rate hook installed in {sites} places");
        }

        private static bool _installed;

        // Cult of QoL Collection (p1xel8ted), checked on 2.4.6: its "Mass Level Up" levels up every other follower with its own
        // copy of the game's level-up code, MassActionEffects.ApplyLevelUp, which has the same "++SpaceOutDoctrineStones % 3"
        // (IL: stfld; ldloc.2; ldc.i4.3; rem; brtrue). Without this its mass level-ups would give a fragment every 3rd time.
        // Plugin.cs declares a soft dependency, so QoL is loaded before this runs.
        internal const string QolGuid = "p1xel8ted.cotl.CultOfQoLCollection";
        private const string QolType = "CultOfQoL.Patches.Followers.MassActionEffects";

        /// <summary>The same step in QoL's mass level-up, if QoL is installed and its code is recognised; else nothing changes.</summary>
        internal static void ApplyQol(Harmony harmony)
        {
            if (!Chainloader.PluginInfos.TryGetValue(QolGuid, out PluginInfo info) || info?.Instance == null)
            {
                return;
            }
            string version = info.Metadata.Version.ToString();
            if (!_installed)
            {
                Plugin.Log.LogWarning($"doctrines: Cult of QoL Collection {version} found, but the game's level-up hook is not installed; its Mass Level Up is left as it is.");
                return;
            }

            FieldInfo field = AccessTools.Field(typeof(DataManager), nameof(DataManager.SpaceOutDoctrineStones));
            Type type = info.Instance.GetType().Assembly.GetType(QolType, false);
            MethodBase method = type == null ? null : AccessTools.Method(type, "ApplyLevelUp");
            if (method == null || !HasPattern(method, field))
            {
                Plugin.Log.LogWarning($"doctrines: Cult of QoL Collection {version}: its Mass Level Up code was not recognised; " +
                                      "fragments from its mass level-ups keep its own rate (every 3rd).");
                return;
            }

            _replacedInCurrentMethod = 0;
            harmony.Patch(method, transpiler: new HarmonyMethod(AccessTools.Method(typeof(DoctrineSpacingPatch), nameof(Transpiler))));
            if (_replacedInCurrentMethod != 1)
            {
                harmony.Unpatch(method, HarmonyPatchType.Transpiler, harmony.Id);
                Plugin.Log.LogWarning($"doctrines: Cult of QoL Collection {version}: replaced {_replacedInCurrentMethod} of 1 in its Mass Level Up; removed, its own rate stays.");
                return;
            }
            Plugin.Log.LogInfo($"doctrines: Cult of QoL Collection {version} Mass Level Up ({type.Name}.ApplyLevelUp) uses the same fragment step");
        }

        private static bool HasPattern(MethodBase method, FieldInfo field)
        {
            try
            {
                List<CodeInstruction> code = PatchProcessor.GetOriginalInstructions(method);
                return FindSites(code, field).Count == 1;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"doctrines: could not read the IL of {method.DeclaringType?.Name}: {e.Message}");
                return false;
            }
        }

        /// <summary>Indices of ldc.i4.3 in the sequence stfld SpaceOutDoctrineStones; (up to 2 instructions); ldc.i4.3; rem.</summary>
        private static List<int> FindSites(List<CodeInstruction> code, FieldInfo field)
        {
            var sites = new List<int>();
            for (int i = 0; i < code.Count; i++)
            {
                if (code[i].opcode != OpCodes.Stfld || !Equals(code[i].operand, field))
                {
                    continue;
                }
                for (int j = i + 1; j <= i + 3 && j + 1 < code.Count; j++)
                {
                    if (code[j].opcode == OpCodes.Ldc_I4_3 && code[j + 1].opcode == OpCodes.Rem)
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
            FieldInfo field = AccessTools.Field(typeof(DataManager), nameof(DataManager.SpaceOutDoctrineStones));
            MethodInfo hook = AccessTools.Method(typeof(DoctrineSpacing), nameof(DoctrineSpacing.Remainder));
            foreach (int j in FindSites(code, field))
            {
                // counter on the stack -> Remainder(counter) -> 0/1; the rem becomes a nop. Labels and blocks are kept.
                var call = new CodeInstruction(OpCodes.Call, hook);
                call.labels.AddRange(code[j].labels);
                call.blocks.AddRange(code[j].blocks);
                code[j] = call;
                var nop = new CodeInstruction(OpCodes.Nop);
                nop.labels.AddRange(code[j + 1].labels);
                nop.blocks.AddRange(code[j + 1].blocks);
                code[j + 1] = nop;
                _replacedInCurrentMethod++;
            }
            return code;
        }
    }

    /// <summary>Whether a level-up gives a fragment. Called from the patched IL: must never throw.</summary>
    public static class DoctrineSpacing
    {
        private const float Vanilla = 3f;
        private static volatile float _step = Vanilla;
        private static SpacingRule _rule;

        internal static void Configure(ModSettings s)
        {
            _step = Math.Max(1f, s.DocLevelUpStep.Value);
            string text = s.DocRule.Value;
            if (string.IsNullOrWhiteSpace(text))
            {
                _rule = null;
            }
            else if (SpacingRule.TryParse(text, out SpacingRule rule, out string error))
            {
                _rule = rule;
            }
            else
            {
                _rule = null;
                Plugin.Log.LogError($"FragmentRule = \"{text}\" cannot be read ({error}); using FragmentEveryNthLevelUp = {_step}");
            }
        }

        internal static string Describe()
        {
            SpacingRule rule = _rule;
            string now = Every.Describe(CurrentStep(), "level-up");
            return rule == null ? now : $"rule \"{rule.Text}\", now {now}";
        }

        /// <summary>The step now: by the rule for the number of the stone being assembled (fragments collected / 3 + 1).</summary>
        internal static float CurrentStep()
        {
            SpacingRule rule = _rule;
            if (rule == null) return _step;
            int fragments = DataManager.Instance != null ? DataManager.Instance.DoctrineStoneTotalCount : 0;
            return rule.StepFor(Math.Max(0, fragments) / 3 + 1);
        }

        /// <summary>Replaces "counter % 3" of the game: 0 = this level-up gives a fragment, 1 = it does not.</summary>
        public static int Remainder(int counter)
        {
            try
            {
                return Every.Gives(counter, CurrentStep()) ? 0 : 1;
            }
            catch
            {
                return counter % 3 == 0 ? 0 : 1;
            }
        }
    }
}
