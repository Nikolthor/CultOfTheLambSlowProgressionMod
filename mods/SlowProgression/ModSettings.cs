using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;

namespace CotlMods.SlowProgression
{
    /// <summary>
    /// Ready-made sets of values. Choosing one writes its values into the settings; see Presets.
    /// The config file keeps the name, not the number, so members may be inserted anywhere.
    /// </summary>
    public enum Preset
    {
        [Description("Original (no slowdown)")] Original,
        [Description("Light (x1.5)")] Light,
        [Description("Medium (x2)")] Medium,
        [Description("Strong, faster tech (x3, tech x2)")] StrongFastTech,
        [Description("Strong (x3)")] Strong,
        [Description("Very strong (x4)")] VeryStrong,
        [Description("Custom")] Custom,
    }

    /// <summary>
    /// Mod settings. Defaults = the Strong preset: the same x3 for every source of all three branches, so the branches keep the original proportions, only slower. Every value is a "how many times
    /// slower than the original" kind of number; 1 (or the original step) means vanilla. Ranges: from the original to
    /// x10; past x10 a branch would take over a year of in-game days even at the fastest income.
    /// Section names stay as in 0.1-0.2 so existing config files keep their values.
    /// </summary>
    internal sealed class ModSettings
    {
        private const string Pre = "0. Preset";
        private const string Tech = "1. Technologies";
        private const string Doc = "2. Doctrines";
        private const string Ser = "3. Sermons";

        public readonly ConfigFile File;
        public readonly ConfigEntry<Preset> Preset;
        public readonly ConfigEntry<float> TechMultiplier;
        public readonly ConfigEntry<string> TechTable;
        public readonly ConfigEntry<bool> SlowWhenAllUnlocked;
        public readonly ConfigEntry<float> DocLevelUpStep;
        public readonly ConfigEntry<string> DocRule;
        public readonly ConfigEntry<float> BossChestEveryNth;
        public readonly ConfigEntry<int> NightFoxFragments;
        public readonly ConfigEntry<float> SerMultiplier;
        public readonly ConfigEntry<string> SerTable;
        public readonly ConfigEntry<bool> SlowSacrifice;

        /// <summary>The settings a preset writes, in display order.</summary>
        public IEnumerable<ConfigEntryBase> PresetManaged => new ConfigEntryBase[]
        {
            TechMultiplier, TechTable, DocLevelUpStep, DocRule, BossChestEveryNth, NightFoxFragments, SerMultiplier, SerTable, SlowSacrifice,
        };

        public ModSettings(ConfigFile c)
        {
            File = c;

            Preset = c.Bind(Pre, "Preset", global::CotlMods.SlowProgression.Preset.Strong, Desc(
                "Sets all the values below at once. After that any value can still be changed by hand; this field then shows " +
                "Custom. Choosing a preset again overwrites the values (including the advanced tables). " +
                "Original = no slowdown. Light / Medium / Strong / Very strong = x1.5 / x2 / x3 / x4 for every source. " +
                "Strong, faster tech = Strong, but technologies x2: the technology tree is the longest branch to finish.",
                null, 100, "Preset"));

            TechMultiplier = c.Bind(Tech, "CostMultiplier", 3f, Desc(
                "How many times more devotion a Divine Inspiration point costs (original = 1). The first two points always keep " +
                "the original price: the tutorial needs them.",
                new AcceptableValueRange<float>(1f, 10f), 10, "Divine Inspiration cost (x)"));
            TechTable = c.Bind(Tech, "CostTable", "", Desc(
                "Advanced. Your own price of each Divine Inspiration point in devotion, comma-separated integers; empty = the " +
                "original prices x the multiplier above. The first two values always stay original (1, 13). May be longer than " +
                "the game's 41 values: past the end the last one applies. A preset clears it.",
                null, 9, "Own price table", advanced: true));
            // Not written by presets: a switch of its own, off by default.
            SlowWhenAllUnlocked = c.Bind(Tech, "SlowWhenAllUnlocked", false, Desc(
                "When nothing is left to unlock in the technology trees (the base tree and, once it opens, the Woolhaven " +
                "tree), the game itself triples the price of a Divine Inspiration point, and after the final boss the spare " +
                "points turn into God Tears at the shrine. Off (default): the mod's price goes back to the original then, so " +
                "only the game's own x3 applies. On: the mod's multiplier stays on top of it. As soon as something new can " +
                "be unlocked, the mod's price is back (this can also happen mid-game, when every visible node is bought and " +
                "the next ones are still hidden by the story). Presets do not change this setting.",
                null, 8, "Keep slowing when all is unlocked"));

            DocLevelUpStep = c.Bind(Doc, "FragmentEveryNthLevelUp", 9f, Desc(
                "A commandment stone fragment for every Nth follower level-up (original = 3). Fractions work on average: " +
                "4.5 = every 4th or 5th in turn. Three fragments still make a stone.",
                new AcceptableValueRange<float>(3f, 30f), 10, "Fragment every Nth level-up"));
            DocRule = c.Bind(Doc, "FragmentRule", "", Desc(
                "Advanced. The level-up step by the number of the stone being assembled, e.g. \"1-8:6; 9-:9\" = stones 1-8 every " +
                "6th level-up, from the 9th every 9th. Steps may be fractional. Empty = the value above for every stone. " +
                "A preset clears it.",
                null, 9, "Step by stone number", advanced: true));
            BossChestEveryNth = c.Bind(Doc, "BossChestFragmentEveryNth", 3f, Desc(
                "A fragment from every Nth boss or mini-boss chest that would give one (original = 1, every chest). Fractions " +
                "work on average. Gold and the rest of the chest are not changed. The chest counter is kept per save slot in " +
                "nikolthor.cotl.slowprogression.state.txt next to this file; the save is not changed.",
                new AcceptableValueRange<float>(1f, 10f), 8, "Fragment from every Nth boss chest"));
            NightFoxFragments = c.Bind(Doc, "NightFoxFragments", 1, Desc(
                "Fragments for the last (third) Night Fox encounter (original = 3, a whole stone).",
                new AcceptableValueRange<int>(0, 3), 7, "Night Fox reward (fragments)"));

            SerMultiplier = c.Bind(Ser, "TargetMultiplier", 3f, Desc(
                "How many times more sermon XP each level of the sermon tree (weapons, curses, combat upgrades) needs " +
                "(original = 1). Thresholds are rounded to 0.1, as the game compares them.",
                new AcceptableValueRange<float>(1f, 10f), 10, "Sermon level cost (x)"));
            SlowSacrifice = c.Bind(Ser, "SlowSacrifice", true, Desc(
                "The sacrifice ritual gives the same sermon XP as in the original: a share of the original threshold, not of " +
                "the slowed one. Off = the original behaviour, where sacrificing a follower of level 4+ gives a whole level at " +
                "any multiplier.",
                null, 9, "Slow the sacrifice ritual too"));
            SerTable = c.Bind(Ser, "TargetTable", "", Desc(
                "Advanced. Your own XP threshold of each sermon level, comma-separated, dot as the decimal separator (original: " +
                "0.3, 0.4, 1.1, ... 10). Empty = the original x the multiplier above. At least 10 values; past the end the last " +
                "one applies. A preset clears it.",
                null, 8, "Own threshold table", advanced: true));
        }

        private static ConfigDescription Desc(string text, AcceptableValueBase range, int order, string name, bool advanced = false) =>
            new ConfigDescription(text, range, new ConfigurationManagerAttributes { Order = order, DispName = name, IsAdvanced = advanced ? true : (bool?)null });

        public static List<int> ParseInts(string s) =>
            Split(s).Select(x => int.Parse(x, NumberStyles.Integer, CultureInfo.InvariantCulture)).ToList();

        public static List<float> ParseFloats(string s) =>
            Split(s).Select(x => float.Parse(x, NumberStyles.Float, CultureInfo.InvariantCulture)).ToList();

        private static IEnumerable<string> Split(string s) =>
            (s ?? "").Split(new[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>Rule "N" or "1-8:6; 9-:4.5": the step depends on the 1-based number of the stone being assembled.</summary>
    internal sealed class SpacingRule
    {
        private readonly List<(int From, int To, float Step)> _ranges = new List<(int, int, float)>();
        public string Text { get; }

        private SpacingRule(string text) => Text = text;

        public static bool TryParse(string text, out SpacingRule rule, out string error)
        {
            rule = new SpacingRule((text ?? "").Trim());
            error = null;
            string t = rule.Text;
            if (TryStep(t, out float single))
            {
                rule._ranges.Add((1, int.MaxValue, single));
                return true;
            }

            foreach (string part in t.Split(';').Select(p => p.Trim()).Where(p => p.Length > 0))
            {
                string[] kv = part.Split(':');
                if (kv.Length != 2 || !TryStep(kv[1].Trim(), out float step))
                {
                    error = $"bad part \"{part}\" (expected \"from-to:step\", step >= 1)";
                    return false;
                }
                string[] range = kv[0].Trim().Split('-');
                if (!int.TryParse(range[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int from))
                {
                    error = $"bad range in \"{part}\"";
                    return false;
                }
                int to = from;
                if (range.Length == 2 && range[1].Trim().Length > 0 &&
                    !int.TryParse(range[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out to))
                {
                    error = $"bad range in \"{part}\"";
                    return false;
                }
                if (range.Length == 2 && range[1].Trim().Length == 0) to = int.MaxValue;
                rule._ranges.Add((from, to, step));
            }

            if (rule._ranges.Count == 0) { error = "empty rule"; return false; }
            return true;
        }

        private static bool TryStep(string s, out float step) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out step) && step >= 1f && step <= 1000f;

        /// <summary>Step for the stone with this number; outside every range the nearest range's step is used.</summary>
        public float StepFor(int stoneNumber)
        {
            foreach (var r in _ranges)
            {
                if (stoneNumber >= r.From && stoneNumber <= r.To) return r.Step;
            }
            var nearest = _ranges.OrderBy(r => Math.Min(Math.Abs((long)stoneNumber - r.From), Math.Abs((long)stoneNumber - r.To))).First();
            return nearest.Step;
        }
    }

    /// <summary>
    /// "Every Nth" with a fractional N, on average: item number c (0-based) is given when floor(c / N) grows. For a whole
    /// N this is exactly c % N == 0, as the game does it; c = 0 is always given (the game's counters start at -1).
    /// </summary>
    internal static class Every
    {
        public static bool Gives(int c, double n)
        {
            if (n <= 1.0) return true;
            const double eps = 1e-9;
            return Math.Floor(c / n + eps) > Math.Floor((c - 1) / n + eps);
        }

        /// <summary>"every 9th", "on average every 4.5th".</summary>
        public static string Describe(double n, string what)
        {
            if (n <= 1.0) return $"every {what}";
            if (Math.Abs(n - Math.Round(n)) < 1e-6) return $"every {Ordinal.Of((int)Math.Round(n))} {what}";
            return $"on average every {n.ToString("0.##", CultureInfo.InvariantCulture)}th {what}";
        }
    }

    internal static class Ordinal
    {
        /// <summary>1st, 2nd, 3rd, 4th, 11th, 12th, 13th, 21st…</summary>
        public static string Of(int n)
        {
            int tens = n % 100;
            string suffix = tens >= 11 && tens <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
            return n.ToString(CultureInfo.InvariantCulture) + suffix;
        }
    }
}
