using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;

namespace CotlMods.SlowProgression
{
    /// <summary>
    /// The three branches that can take their numbers from a table instead of the multiplier (or the "every Nth" step).
    /// Rules, the same for all three:
    ///  - a preset, or a change of the multiplier, fills the table with the same prices, so switching the source changes
    ///    nothing until the table is edited;
    ///  - switching the source never touches the table;
    ///  - an emptied table is filled again; one that cannot be read is ignored (the multiplier is used, the log says why);
    ///  - a table typed in the F1 window counts once the window is closed: the window writes a text setting on every
    ///    keystroke and does not pause the game, so "1, 13, 6" on the way to "60" would be a valid cheap price.
    /// </summary>
    internal static class PriceTables
    {
        internal static BranchTable Technologies { get; private set; }
        internal static BranchTable Steps { get; private set; }
        internal static BranchTable Sermons { get; private set; }

        private static ModSettings _s;
        private static bool _started;

        private static IEnumerable<BranchTable> All => new[] { Technologies, Steps, Sermons };

        internal static void Initialize(ModSettings s)
        {
            _s = s;
            UnlockedPrice.Initialize(s.UnlockedPriceText);
            Technologies = new BranchTable("CostTable", s.TechMultiplier, s.TechTable, () => s.TechSource.Value == PriceSource.Table,
                Tables.TechText, OwnTable.PriceError)
            {
                SetAside = () => TechTrees.AllUnlocked ? "Not used now: every technology is unlocked, the price below applies." : null,
            };
            Steps = new BranchTable("FragmentRule", s.DocLevelUpStep, s.DocRule, () => s.DocSource.Value == StepSource.Table,
                step => OwnTable.Text(step), OwnTable.StepError);
            Sermons = new BranchTable("TargetTable", s.SerMultiplier, s.SerTable, () => s.SerSource.Value == PriceSource.Table,
                Tables.SermonText, OwnTable.ThresholdError);
        }

        /// <summary>Once, when the original tables are known (they are needed to fill ours).</summary>
        internal static void Start()
        {
            _started = true;
            Batch(() =>
            {
                foreach (BranchTable b in All)
                {
                    // Before 0.6 a filled table was in use by itself; there was no source setting.
                    bool wasInUse = _s.SourcesAreNew && b.HasUsableText;
                    b.Start(_s.SourcesAreNew);
                    if (!wasInUse) continue;
                    if (b == Technologies) _s.TechSource.Value = PriceSource.Table;
                    else if (b == Sermons) _s.SerSource.Value = PriceSource.Table;
                    else _s.DocSource.Value = StepSource.Table;
                    Plugin.Log.LogMessage($"config: {b.Name} was filled in by an older version, so its source is set to Table");
                }
                // "Keep slowing when all is unlocked" of 0.5: the mod's price, tripled by the game.
                if (_s.KeptPricesWhenUnlocked) UnlockedPrice.TakeOver(3 * Tables.LastTechPrice(_s));
            });
        }

        /// <summary>A setting was changed by the player: in the F1 window, or in the file (reload = true).</summary>
        internal static void OnChanged(ConfigEntryBase entry, bool reload)
        {
            foreach (BranchTable b in All) b.OnChanged(entry, reload);
            UnlockedPrice.OnChanged(entry);
        }

        /// <summary>For the F1 window: what the mod makes of the text in the field. bad = it cannot be used.</summary>
        internal static string Note(ConfigEntryBase entry, out bool bad)
        {
            foreach (BranchTable b in All)
            {
                if (b.Is(entry)) return b.Note(out bad);
            }
            return UnlockedPrice.Note(out bad);
        }

        /// <summary>A preset was applied: every table gets its prices, also when its multiplier stayed the same.</summary>
        internal static void FillAll()
        {
            foreach (BranchTable b in All) b.RequestFill();
            if (_started) Settle(true);
        }

        /// <returns>true when a table is still being typed in the open F1 window: call again once it is closed.</returns>
        internal static bool Settle(bool windowOpen)
        {
            bool waiting = false;
            Batch(() =>
            {
                foreach (BranchTable b in All) waiting |= b.Settle(windowOpen);
                waiting |= UnlockedPrice.Settle(windowOpen);
            });
            return waiting;
        }

        /// <summary>Several settings, one write of the config file.</summary>
        private static void Batch(Action change)
        {
            bool save = _s.File.SaveOnConfigSet, changed = false;
            EventHandler<SettingChangedEventArgs> note = (_, __) => changed = true;
            _s.File.SaveOnConfigSet = false;
            _s.File.SettingChanged += note;
            try
            {
                change();
            }
            finally
            {
                _s.File.SettingChanged -= note;
                _s.File.SaveOnConfigSet = save;
            }
            if (changed && save) _s.File.Save();
        }
    }

    /// <summary>
    /// What a Divine Inspiration point costs once every technology is unlocked: one price, whatever the multiplier, the table
    /// and the preset say. A text setting, so that the F1 window can hold a half-typed number; like a table, it counts once
    /// the window is closed.
    /// </summary>
    internal static class UnlockedPrice
    {
        /// <summary>The last price of the original table, 465, x the game's own 3.</summary>
        internal const string Original = "1395";

        private static ConfigEntry<string> _text;
        private static bool _edited;
        private static string _reported;
        private static int _price;  // 0 = as the game has it

        /// <summary>The price the game has to use at this moment; 0 = its own.</summary>
        internal static int Now => TechTrees.AllUnlocked ? _price : 0;

        internal static void Initialize(ConfigEntry<string> text) => _text = text;

        internal static void OnChanged(ConfigEntryBase entry)
        {
            if (entry == _text) _edited = true;
        }

        internal static void TakeOver(int price)
        {
            _text.Value = Math.Min(price, (int)OwnTable.MaxPrice).ToString(CultureInfo.InvariantCulture);
            Plugin.Log.LogMessage($"config: \"SlowWhenAllUnlocked\" of an older version was on, so {_text.Definition.Key} is set to {_text.Value}");
        }

        internal static bool Settle(bool windowOpen)
        {
            if (_edited && windowOpen) return true;
            _edited = false;
            if (string.IsNullOrWhiteSpace(_text.Value)) _text.Value = Original;
            string error = Error(_text.Value);
            if (error != null && _reported != error) Plugin.Log.LogError($"{_text.Definition.Key} is not used: {error}. The original price is used instead.");
            _reported = error;
            // The original is left to the game itself, not forced to 1395.
            _price = error != null || _text.Value.Trim() == Original ? 0 : (int)OwnTable.Values(_text.Value)[0];
            return false;
        }

        internal static string Note(out bool bad)
        {
            string text = _text.Value ?? "";
            string error = string.IsNullOrWhiteSpace(text) ? null : Error(text);
            bad = error != null;
            if (bad) return $"Can't be used: {error}.";
            if (string.IsNullOrWhiteSpace(text)) return $"Empty: the original {Original} comes back when you close this window.";
            if (_edited) return "Will be used when you close this window.";
            return (TechTrees.AllUnlocked ? "In use." : "Not used yet: there are technologies left to unlock.") + $" The original price is {Original}.";
        }

        private static string Error(string text) =>
            OwnTable.TryParse(text, 1f, OwnTable.MaxPrice, true, out List<float> values) ?? (values.Count == 1 ? null : "it has to be one number");
    }

    internal sealed class BranchTable
    {
        private readonly ConfigEntry<float> _number;
        private readonly ConfigEntry<string> _text;
        private readonly Func<bool> _isSource;
        private readonly Func<float, string> _fill;
        private readonly Func<string, string> _error;
        private string _inUse = "";
        private string _reported;
        private bool _edited, _fillRequested, _filling;

        internal BranchTable(string name, ConfigEntry<float> number, ConfigEntry<string> text, Func<bool> isSource, Func<float, string> fill, Func<string, string> error)
        {
            Name = name;
            _number = number;
            _text = text;
            _isSource = isSource;
            _fill = fill;
            _error = error;
        }

        internal string Name { get; }

        /// <summary>Why the table has no effect right now although it is the source; null = it has.</summary>
        internal Func<string> SetAside = () => null;

        private string StateKey => "table." + Name;

        internal bool Is(ConfigEntryBase entry) => entry == _text;

        private string _noted, _notedError;

        internal string Note(out bool bad)
        {
            string text = _text.Value ?? "";
            if (_noted != text)  // asked several times a frame
            {
                _noted = text;
                _notedError = string.IsNullOrWhiteSpace(text) ? null : _error(text);
            }
            bad = _notedError != null;
            if (bad) return $"Can't be used: {_notedError}.";
            if (string.IsNullOrWhiteSpace(text)) return "Empty: it will be filled again when you close this window.";
            if (!_isSource()) return "Not in use: the setting above is not Table.";
            if (_edited) return "Will be used when you close this window.";
            return SetAside() ?? "In use.";
        }

        internal bool HasUsableText => !string.IsNullOrWhiteSpace(_text.Value) && _error(_text.Value) == null;

        /// <summary>The table in effect, or null: the multiplier is the source, or the table cannot be read.</summary>
        internal string Active
        {
            get
            {
                if (!_isSource() || _inUse.Length == 0) return null;
                string error = _error(_inUse);
                if (error == null)
                {
                    _reported = null;
                    return _inUse;
                }
                if (_reported != error)
                {
                    _reported = error;
                    Plugin.Log.LogError($"{Name} is not used: {error}. {_number.Definition.Key} ({OwnTable.Text(_number.Value)}) is used instead.");
                }
                return null;
            }
        }

        /// <summary>For the preset name: the prices are those of this multiplier, whichever source is chosen.</summary>
        internal bool Gives(float number) => !_isSource() || OwnTable.Same(_inUse, _fill(number));

        /// <summary>
        /// The file may have been edited while the game was closed. The state file remembers the multiplier and the table of
        /// the last run: only the multiplier is new -> fill the table; the table is new -> it is the player's.
        /// </summary>
        internal void Start(bool firstRunWithSources)
        {
            string last = StateFile.Get(StateKey);
            bool sameText = last != null && last.EndsWith("|" + Hash(_text.Value), StringComparison.Ordinal);
            bool sameNumber = last != null && last.StartsWith(OwnTable.Text(_number.Value) + "|", StringComparison.Ordinal);
            _fillRequested = string.IsNullOrWhiteSpace(_text.Value) || (sameText && !sameNumber) || (firstRunWithSources && !HasUsableText);
            Settle(false);
        }

        internal void OnChanged(ConfigEntryBase entry, bool reload)
        {
            if (_filling) return;
            if (entry == _text)
            {
                _edited = true;
                _fillRequested = false;
            }
            else if (entry == _number && !(reload && _edited))  // both changed in the file: the table is what was meant
            {
                RequestFill();
            }
        }

        internal void RequestFill()
        {
            _fillRequested = true;
            _edited = false;
        }

        /// <returns>true when the edit has to wait for the F1 window to be closed.</returns>
        internal bool Settle(bool windowOpen)
        {
            if (_edited && windowOpen) return true;
            _edited = false;
            if (_fillRequested || string.IsNullOrWhiteSpace(_text.Value))
            {
                _fillRequested = false;
                _filling = true;
                try
                {
                    _text.Value = _fill(_number.Value);
                }
                finally
                {
                    _filling = false;
                }
            }
            _inUse = _text.Value.Trim();
            StateFile.Set(StateKey, OwnTable.Text(_number.Value) + "|" + Hash(_text.Value));
            return false;
        }

        /// <summary>FNV-1a: string.GetHashCode is not promised to be the same in the next run.</summary>
        private static string Hash(string s)
        {
            ulong h = 14695981039346656037UL;
            foreach (char c in (s ?? "").Trim())
            {
                h = unchecked((h ^ c) * 1099511628211UL);
            }
            return h.ToString("x16", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// The text of a table: values in order, the last one goes on. All or nothing: one value that cannot be used rejects the
    /// whole table. Skipping or correcting it would shift the later ones or make a level almost free without the player
    /// noticing. The upper limits keep the game's arithmetic in range: it triples a point's price (DataManager.GetTargetXP)
    /// and compares sermon XP as RoundToInt(x * 10); past int.MaxValue both turn negative, and then every bit of XP is a level.
    /// </summary>
    internal static class OwnTable
    {
        internal const float MaxPrice = 1_000_000f;
        private const float MaxThreshold = 100_000f;
        internal const float MaxStep = 1000f;

        /// <summary>null = usable.</summary>
        internal static string PriceError(string text)
        {
            string error = TryParse(text, 1f, MaxPrice, true, out List<float> values);
            // The first two are always the game's own: with fewer than three values the table says nothing.
            return error ?? (values.Count < 3 ? $"it needs at least 3 prices, found {values.Count} (the first two always stay original)" : null);
        }

        internal static string ThresholdError(string text) => TryParse(text, 0.1f, MaxThreshold, false, out _);

        internal static string StepError(string text) => StepTable.TryParse(text, out _);

        /// <summary>The values of a text that has passed its check.</summary>
        internal static List<float> Values(string text)
        {
            TryParse(text, 0f, float.MaxValue, false, out List<float> values);
            return values;
        }

        /// <returns>null, or what is wrong.</returns>
        internal static string TryParse(string text, float min, float max, bool whole, out List<float> values)
        {
            values = new List<float>();
            foreach (string part in Parts(text ?? ""))
            {
                if (part.Any(char.IsWhiteSpace)) return $"\"{Short(part)}\" has a space inside: separate the numbers with commas and write 1250, not 1 250";
                NumberStyles style = whole ? NumberStyles.None : NumberStyles.AllowDecimalPoint;
                // NaN fails both comparisons, so the range is checked as "inside", not as "not outside".
                bool ok = float.TryParse(part, style, CultureInfo.InvariantCulture, out float v) && v >= min && v <= max;
                if (!ok) return $"\"{Short(part)}\" is not a {(whole ? "whole " : "")}number from {Text(min)} to {Text(max)}";
                values.Add(v);
            }
            return values.Count == 0 ? "there are no numbers in it" : null;
        }

        /// <summary>
        /// Numbers are separated by commas (or semicolons, or lines and tabs, as pasted from a spreadsheet); spaces around them
        /// do not matter, no-break ones from a web page included. Without any of these, spaces separate. Otherwise a space
        /// inside a number is a mistake: "1 250" read as 1 and 250 would make a point almost free.
        /// </summary>
        private static IEnumerable<string> Parts(string text)
        {
            char[] separators = { ',', ';', '\n', '\r', '\t' };
            return text.IndexOfAny(separators) < 0
                ? text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)
                : text.Split(separators).Select(p => p.Trim()).Where(p => p.Length > 0);
        }

        internal static bool Same(string a, string b)
        {
            if (a == b) return true;
            if (TryParse(a, 0f, float.MaxValue, false, out List<float> x) != null || TryParse(b, 0f, float.MaxValue, false, out List<float> y) != null) return false;
            return x.Count == y.Count && x.Zip(y, (p, q) => Math.Abs(p - q) < 0.001f).All(same => same);
        }

        internal static string Text(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        internal static string Text(IEnumerable<float> values) => string.Join(", ", values.Select(Text));

        /// <summary>For the log: the setting may hold anything, of any length.</summary>
        internal static string Short(string s) => s.Length <= 40 ? s : s.Substring(0, 40) + "…";
    }

    /// <summary>
    /// How many level-ups give a fragment, by the 1-based number of the stone being assembled: "6, 6, 9" = the 1st and the 2nd
    /// stone every 6th, from the 3rd on every 9th. The notation of 0.1-0.5 also works: "1-8:6; 9-:9".
    /// </summary>
    internal sealed class StepTable
    {
        private readonly List<(int From, int To, float Step)> _ranges = new List<(int, int, float)>();
        internal string Text { get; }

        private StepTable(string text) => Text = text;

        /// <returns>null, or what is wrong.</returns>
        internal static string TryParse(string text, out StepTable table)
        {
            table = new StepTable((text ?? "").Trim());
            if (table.Text.IndexOf(':') < 0)
            {
                string error = OwnTable.TryParse(table.Text, 1f, OwnTable.MaxStep, false, out List<float> steps);
                if (error != null) return error;
                for (int i = 0; i < steps.Count; i++) table._ranges.Add((i + 1, i == steps.Count - 1 ? int.MaxValue : i + 1, steps[i]));
                return null;
            }

            foreach (string part in table.Text.Split(';').Select(p => p.Trim()).Where(p => p.Length > 0))
            {
                string[] kv = part.Split(':');
                if (kv.Length != 2 || OwnTable.TryParse(kv[1], 1f, OwnTable.MaxStep, false, out List<float> step) != null || step.Count != 1)
                {
                    return $"\"{OwnTable.Short(part)}\" is not \"from-to:step\" with a step from 1 to {OwnTable.Text(OwnTable.MaxStep)} (parts are separated by \";\")";
                }
                if (!TryRange(kv[0], out int from, out int to))
                {
                    return $"\"{OwnTable.Short(kv[0].Trim())}\" is not a range of stone numbers (like 5, 1-8 or 9-)";
                }
                table._ranges.Add((from, to, step[0]));
            }
            return table._ranges.Count == 0 ? "there are no numbers in it" : null;
        }

        /// <summary>"5" = one stone, "1-8" = a range, "9-" = from the 9th on.</summary>
        private static bool TryRange(string s, out int from, out int to)
        {
            to = 0;
            string[] ends = s.Split('-');
            if (!TryStone(ends[0], out from) || ends.Length > 2) return false;
            if (ends.Length == 1)
            {
                to = from;
                return true;
            }
            if (ends[1].Trim().Length == 0)
            {
                to = int.MaxValue;
                return true;
            }
            return TryStone(ends[1], out to) && to >= from;
        }

        private static bool TryStone(string s, out int stone) =>
            int.TryParse(s.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out stone) && stone >= 1;

        /// <summary>Step for the stone with this number; outside every range the nearest range's step is used.</summary>
        internal float StepFor(int stoneNumber)
        {
            foreach (var r in _ranges)
            {
                if (stoneNumber >= r.From && stoneNumber <= r.To) return r.Step;
            }
            return _ranges.OrderBy(r => Math.Min(Math.Abs((long)stoneNumber - r.From), Math.Abs((long)stoneNumber - r.To))).First().Step;
        }
    }
}
