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

    /// <summary>Technologies and sermons: the original prices x the multiplier, or the table.</summary>
    public enum PriceSource
    {
        [Description("Multiplier")] Multiplier,
        [Description("Table")] Table,
    }

    /// <summary>Doctrine fragments from level-ups: one step for every stone, or the table.</summary>
    public enum StepSource
    {
        [Description("Every Nth level-up")] EveryNth,
        [Description("Table")] Table,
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
        public readonly ConfigEntry<PriceSource> TechSource;
        public readonly ConfigEntry<string> TechTable;
        public readonly ConfigEntry<string> UnlockedPriceText;
        public readonly ConfigEntry<float> DocLevelUpStep;
        public readonly ConfigEntry<StepSource> DocSource;
        public readonly ConfigEntry<string> DocRule;
        public readonly ConfigEntry<float> BossChestEveryNth;
        public readonly ConfigEntry<int> NightFoxFragments;
        public readonly ConfigEntry<float> SerMultiplier;
        public readonly ConfigEntry<PriceSource> SerSource;
        public readonly ConfigEntry<string> SerTable;
        public readonly ConfigEntry<bool> SlowSacrifice;

        /// <summary>The config file comes from before 0.6, when a filled table was in use by itself.</summary>
        public readonly bool SourcesAreNew;

        /// <summary>0.5 had a switch, SlowWhenAllUnlocked, instead of PriceWhenAllUnlocked, and it was on.</summary>
        public readonly bool KeptPricesWhenUnlocked;

        public ModSettings(ConfigFile c)
        {
            File = c;
            SourcesAreNew = !ConfigMigration.InFile(c, Tech, "CostSource");
            KeptPricesWhenUnlocked = string.Equals(ConfigMigration.Take(c, Tech, "SlowWhenAllUnlocked"), "true", StringComparison.OrdinalIgnoreCase) &&
                                     !ConfigMigration.InFile(c, Tech, "PriceWhenAllUnlocked");

            Preset = c.Bind(Pre, "Preset", global::CotlMods.SlowProgression.Preset.Strong, Desc(
                "Sets all the values below at once. After that any value can still be changed by hand; this field then shows " +
                "Custom. Choosing a preset again overwrites the values and fills the advanced tables with the same prices. " +
                "Original = no slowdown. Light / Medium / Strong / Very strong = x1.5 / x2 / x3 / x4 for every source. " +
                "Strong, faster tech = Strong, but technologies x2: the technology tree is the longest branch to finish.",
                null, 100, "Preset"));

            TechMultiplier = c.Bind(Tech, "CostMultiplier", 3f, Desc(
                "How many times more devotion a Divine Inspiration point costs (original = 1). The first two points always keep " +
                "the original price: the tutorial needs them. " + Refills,
                new AcceptableValueRange<float>(1f, 10f), 10, "Divine Inspiration cost (x)"));
            TechSource = c.Bind(Tech, "CostSource", PriceSource.Multiplier, Desc(
                "Advanced. Where the prices come from: the multiplier above or the table below. Both hold the same prices until " +
                "you edit the table, so switching changes nothing by itself. Presets do not change this choice.",
                null, 9, "Prices from", advanced: true));
            TechTable = c.Bind(Tech, "CostTable", "", Desc(
                "Advanced. The devotion price of each Divine Inspiration point, in order: the 1st number is the 1st point. In use when " +
                "\"Prices from\" is Table. Whole numbers, at least 3, separated by commas (write 1250, not 1,250); the first two always stay original (1, 13). " +
                "Once every technology is unlocked, \"Point price when all is unlocked\" applies instead. " + TableRules,
                null, 8, "Price table", advanced: true, table: true));
            // Not written by presets.
            UnlockedPriceText = c.Bind(Tech, "PriceWhenAllUnlocked", UnlockedPrice.Original, Desc(
                "What a Divine Inspiration point costs, in devotion, once every technology is unlocked (the base tree and, once it " +
                "opens, the Woolhaven tree). After the final boss these points turn into God Tears at the shrine. " + UnlockedPrice.Original +
                " = as in the original game. The multiplier, the table and the presets do not change this price. A whole number from 1 " +
                "to 1000000. Typed in the F1 window, it counts once you close the window.",
                null, 7, "Point price when all is unlocked", field: true));

            DocLevelUpStep = c.Bind(Doc, "FragmentEveryNthLevelUp", 9f, Desc(
                "A commandment stone fragment for every Nth follower level-up (original = 3). Fractions work on average: " +
                "4.5 = every 4th or 5th in turn. Three fragments still make a stone. " + Refills,
                new AcceptableValueRange<float>(3f, 30f), 10, "Fragment every Nth level-up"));
            DocSource = c.Bind(Doc, "FragmentStepSource", StepSource.EveryNth, Desc(
                "Advanced. Where the level-up step comes from: the same step for every stone (the value above) or the table below. " +
                "Both hold the same step until you edit the table, so switching changes nothing by itself. Presets do not change this choice.",
                null, 9, "Level-up step from", advanced: true));
            DocRule = c.Bind(Doc, "FragmentRule", "", Desc(
                "Advanced. The level-up step for each commandment stone, in order: the 1st number is used while the 1st stone is " +
                "being put together. In use when \"Level-up step from\" is Table. 6, 6, 9 = a fragment every 6th level-up for the " +
                "first two stones, then every 9th. Numbers from 1 to 1000, separated by commas, with a dot for decimals (4.5 works on average). " + TableRules,
                null, 8, "Step table", advanced: true, table: true));
            BossChestEveryNth = c.Bind(Doc, "BossChestFragmentEveryNth", 3f, Desc(
                "A fragment from every Nth boss or mini-boss chest that would give one (original = 1, every chest). Fractions " +
                "work on average. Gold and the rest of the chest are not changed. The chest counter is kept per save slot in " +
                "nikolthor.cotl.slowprogression.state.txt next to this file; the save is not changed.",
                new AcceptableValueRange<float>(1f, 10f), 7, "Fragment from every Nth boss chest"));
            NightFoxFragments = c.Bind(Doc, "NightFoxFragments", 1, Desc(
                "Fragments for the last (third) Night Fox encounter (original = 3, a whole stone).",
                new AcceptableValueRange<int>(0, 3), 6, "Night Fox reward (fragments)"));

            SerMultiplier = c.Bind(Ser, "TargetMultiplier", 3f, Desc(
                "How many times more sermon XP each level of the sermon tree (weapons, curses, combat upgrades) needs " +
                "(original = 1). Costs are rounded to 0.1, as the game compares them. " + Refills,
                new AcceptableValueRange<float>(1f, 10f), 10, "Sermon level cost (x)"));
            SlowSacrifice = c.Bind(Ser, "SlowSacrifice", true, Desc(
                "The sacrifice ritual fills a percentage of the current sermon level: 100% for a follower of level 4+. On = that " +
                "percentage is divided by how many times more the level costs (33% at x3). Off = the original percentage at any cost.",
                null, 7, "Slow the sacrifice ritual too"));
            SerSource = c.Bind(Ser, "TargetSource", PriceSource.Multiplier, Desc(
                "Advanced. Where the level costs come from: the multiplier above or the table below. Both hold the same costs until " +
                "you edit the table, so switching changes nothing by itself. Presets do not change this choice.",
                null, 9, "Level costs from", advanced: true));
            SerTable = c.Bind(Ser, "TargetTable", "", Desc(
                "Advanced. The XP cost of each level of the sermon tree, in order: the 1st number is the 1st level. In use when \"Level " +
                "costs from\" is Table. Numbers from 0.1, separated by commas, with a dot for decimals; the bar in the game shows them " +
                "ten times larger (2.5 is 25). A level cannot cost less than the one before it: a smaller number is raised to it. " + TableRules,
                null, 8, "Level cost table", advanced: true, table: true));
        }

        private const string Refills = "Changing it fills the table (an advanced setting) again, over your own numbers.";

        /// <summary>What the three tables have in common: PriceTables, OwnTable.</summary>
        private const string TableRules =
            "The last number goes on for everything after it. Any length. A preset or a change of the value above fills the table " +
            "again; so does emptying it. Typed in the F1 window, it counts once you close the window. If any part cannot be read, " +
            "the table is not used and BepInEx/LogOutput.log says why.";

        private static ConfigDescription Desc(string text, AcceptableValueBase range, int order, string name, bool advanced = false, bool table = false, bool field = false) =>
            new ConfigDescription(text, range, new ConfigurationManagerAttributes
            {
                Order = order, DispName = name, IsAdvanced = advanced ? true : (bool?)null,
                CustomDrawer = table ? TableField.DrawTable : field ? TableField.DrawNumber : (Action<ConfigEntryBase>)null,
            });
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
