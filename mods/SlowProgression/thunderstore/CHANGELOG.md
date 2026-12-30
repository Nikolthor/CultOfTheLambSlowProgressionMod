# Changelog

## 0.5.1

- Works with Cult of QoL Collection: its Mass Level Up now gives fragments at this mod's step too (before, every 3rd mass level-up gave one), and its Uncap Level Benefits no longer undoes the slowed sacrifice.
- The README lists what was checked with other popular mods, and that COTL_API does not save new achievements by default.

## 0.5.0

- Once nothing is left to unlock in the technology trees, Divine Inspiration goes back to the original price (the game itself still triples it then). Before, the mod's multiplier stayed on top, which made God Tears from spare points much slower to get after the final boss. To keep the old behaviour, turn on the new setting `SlowWhenAllUnlocked` (off by default). Presets do not change it.

## 0.4.0

- New preset between Medium and Strong: **Strong, faster tech** (x3, technologies x2). The technology tree is the longest branch to finish, and the one you feel most. Strong stays the default.

## 0.3.1

- Robustness: if one patch fails to install (after a game update), the others and the live config still work; the level-up patch stays all-or-nothing.
- The live config also notices editors that save through a temporary file.
- Changes are applied once the values settle (typing a table in the F1 window no longer applies every half-typed value).
- The state file is replaced atomically.

## 0.3.0

- Presets: Original, Light (×1.5), Medium (×2), Strong (×3, default), Very strong (×4). A preset only writes the values; changing one by hand shows Custom.
- The settings are ready for the in-game window of BepInEx Configuration Manager (F1, optional): English names and descriptions, sliders with ranges (from the original up to ×10), advanced settings hidden.
- New: the Night Fox reward is slowed too (`NightFoxFragments`, 1 of 3 in Strong).
- Fragment steps may be fractional, on average (`FragmentEveryNthLevelUp = 4.5`, `BossChestFragmentEveryNth = 1.5`).
- The step-by-stone-number rule moved to its own advanced setting, `FragmentRule`.
- The per-branch `Enabled` switches are gone: ×1 is the original. An old `Enabled = false` is turned into the original values of that branch.
- The log says which kind of boss chest (small or big) gave or held back a fragment.

## 0.2.0

- The same ×3 for every source: sermon targets ×3 (was ×2), a fragment every 9th level-up (was 6th).
- New: boss and mini-boss chests give a doctrine fragment in every 3rd such chest (`BossChestFragmentEveryNth`). The counter is kept per save slot in a small file next to the config, not in the save.
- New: the sacrifice ritual gives the original amount of sermon XP (a share of the original target, not of the slowed one) (`SlowSacrifice`).
- Existing configs keep their values: set `TargetMultiplier = 3` and `FragmentEveryNthLevelUp = 9` by hand to get the new defaults.

## 0.1.0

- First version: the Strong preset (Divine Inspiration ×3, a fragment every 6th level-up, sermons ×2), live config.
