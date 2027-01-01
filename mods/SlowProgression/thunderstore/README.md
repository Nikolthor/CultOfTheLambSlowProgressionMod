# Slow Progression

Cult of the Lamb hands out upgrades fast. By the middle of the game most trees are open, and the cult practically runs itself. Slow Progression makes the three progression branches cost more. You spend longer with fewer tools, and every time you have to decide what to unlock next.

How much more is up to you: presets go from ×1.5 to ×4, and you can change every value yourself. The default preset, **Strong**, is ×3.

## What it slows down

- **Technologies.** Divine Inspiration points cost more devotion. The first two points keep their usual price, so the tutorial plays as normal.
- **Weapons, curses and combat upgrades (the sermon tree).** Each level needs more sermon XP.
- **The sacrifice ritual.** It fills a percentage of the current sermon level, and the mod divides that percentage by the sermon multiplier. A follower of level 4 or higher gives 100% of a level in the original game, but only 33% at ×3.
- **Doctrines.** Commandment stone fragments come less often from follower level-ups and from boss and mini-boss chests, and the Night Fox gives fewer of them. Chests still give their gold and other items.

Everything else stays as it is: devotion income, the cost of buildings and rituals, combat, followers.

## Presets

Pick a preset, then adjust any value if you like. A preset only fills in the values. Once you change one by hand, the preset field shows **Custom**, and picking a preset again overwrites your values.

| Preset | Technology cost | Sermon level cost | Fragment from level-ups | Fragment from boss chests | Night Fox fragments | Sacrificing a level 4+ follower fills |
|---|---|---|---|---|---|---|
| Original | ×1 | ×1 | every 3rd | every chest | 3 | 100% of a sermon level |
| Light | ×1.5 | ×1.5 | every 4.5th | every 1.5th | 2 | 67% |
| Medium | ×2 | ×2 | every 6th | every 2nd | 2 | 50% |
| Strong, faster tech | ×2 | ×3 | every 9th | every 3rd | 1 | 33% |
| **Strong** (default) | ×3 | ×3 | every 9th | every 3rd | 1 | 33% |
| Very strong | ×4 | ×4 | every 12th | every 4th | 1 | 25% |

In every preset except **Strong, faster tech**, the three branches slow down about equally, so they open up in the same proportions as in the original game.

Fractional steps work on average: "every 4.5th" means every 4th and every 5th in turn. **Original** switches all slowdowns off without uninstalling the mod.

## Settings

Change the settings in either place:

- **In the game:** press **F1**. This needs [BepInEx Configuration Manager](https://thunderstore.io/c/cult-of-the-lamb/p/p1xel8ted/BepInEx_Configuration_Manager/); the mod also works without it.
- **In the config:** edit `BepInEx/config/nikolthor.cotl.slowprogression.cfg`, or use your mod manager's config editor.

Changes take effect right away, without restarting the game.

Every value can be set anywhere from the original up to ×10. For finer control, there are price tables, see below.

**Point price when all is unlocked** (1395 by default, presets don't change it). What a Divine Inspiration point costs once nothing is left to unlock in the technology trees. After the final boss these points become God Tears at the shrine. 1395 is what the original game asks. Only this price counts then; the multiplier and the table don't.

### Price tables

Technologies, sermon levels and fragments from level-ups can each take their numbers from a table instead of one multiplier. In the F1 window, tick **Advanced settings**, and each of the three gets a switch and a table.

1. Set the switch to **Table**. Nothing changes yet: the table is already filled with the same prices as your preset or multiplier.
2. Edit the numbers. They go in order: the first number is the first point, the second number is the second, and so on. The last number goes on for everything after it, so a table can be as short or as long as you like.
3. Close the window. That is when a table you typed takes effect. Under each table there is a line that says whether it is in use, or what is wrong with it. **Copy** and **Paste** let you edit a long table in a text editor.

| Switch | Table | What one number means |
|---|---|---|
| **Prices from** (`CostSource`) | **Price table** (`CostTable`) | The devotion for one Divine Inspiration point. Whole numbers, at least three, separated by commas: write 1250, not 1,250. The first two always stay 1 and 13. |
| **Level costs from** (`TargetSource`) | **Level cost table** (`TargetTable`) | The XP for one sermon level, with a dot for decimals. The game shows it ten times larger: 2.5 is 25 on the bar. A level can't cost less than the one before it, so a smaller number is raised. |
| **Level-up step from** (`FragmentStepSource`) | **Step table** (`FragmentRule`) | How many follower level-ups give a fragment while you put together one commandment stone. A stone takes three fragments, and fragments from chests count too. The original game has one step for all stones: every 3rd level-up. |

For example, the price table `1, 13, 60, 90, 120`:

| Point | Devotion |
|---|---|
| 1st | 1 |
| 2nd | 13 |
| 3rd | 60 |
| 4th | 90 |
| 5th and every one after | 120 |

Each price is for that point alone, not a running total.

Good to know:

- **Your table is overwritten** when you choose a preset or change the multiplier. Flipping the switch back and forth keeps it.
- **If something in a table can't be read** (a letter, a zero, a space inside a number like `1 250`), the mod ignores the whole table, uses the multiplier and writes the reason to `BepInEx/LogOutput.log`. Nothing breaks, and your save isn't touched.
- **Once every technology is open,** the price table rests, and **Point price when all is unlocked** applies.

## Playtest

The author played one full game with the mod on the **Strong** preset: Extra Hard with the Woolhaven DLC, about 58 hours over 252 in-game days. Sermons and doctrines were slowed a little less for the first 25 days, and technologies were on ×2 for a short while. The other presets haven't been played through.

**Three times the cost was not three times the wait.** Each branch took about twice as many days as the same income would have needed at the original prices, because income keeps growing while you save up. This is calculated from the income logged during that game, not from a second playthrough without the mod.

**The early game is lean.** Some rituals and buildings arrive much later than usual, and you have to plan for that. Things pick up after the third tier of the technology tree, but there is still not enough to buy everything at once. If technologies feel too slow, **Strong, faster tech** makes only them cheaper.

## Rare bugs in the game itself

With slower progression you spend longer in situations that usually pass quickly, so you may notice bugs in the game itself that are easy to miss at the normal pace.

The playtest ran into one: [while Midas is hiding at your base, other followers almost stop becoming elderly](https://steamcommunity.com/app/1313140/discussions/1/239418299899995582/). The cause is in the game's own code, but the Wolf Trap that catches him costs a Divine Inspiration point, and with this mod those take longer to earn. If Midas runs off, unlock the trap early.

**Seen something strange?** Report it [on GitHub](https://github.com/Nikolthor/CultOfTheLambSlowProgressionMod/issues) or in the comments [on Nexus Mods](https://www.nexusmods.com/cultofthelamb/mods/143?tab=posts). I'll gladly look into it, even if the bug turns out to be in the game itself or in another mod. A list of your mods and the file `BepInEx/LogOutput.log` help a lot.

To narrow it down, back up your saves (`%USERPROFILE%\AppData\LocalLow\Massive Monster\Cult Of The Lamb\saves`), then turn your mods off one at a time, this one included. The **Original** preset is not enough for that: it removes the slowdowns, but the mod's code still runs. If the problem stays with every mod off, a mod may still be behind it, because progress made at an unusual pace is already in your save. So report it either way, and say what you have tried.

## Installation

- **Mod manager** (r2modman, Thunderstore Mod Manager, Gale): install the mod. BepInEx comes with it.
- **By hand:** install [BepInExPack for Cult of the Lamb](https://thunderstore.io/c/cult-of-the-lamb/p/BepInEx/BepInExPack_CultOfTheLamb/), then put `SlowProgression.dll` into the `...\Cult of the Lamb\BepInEx\plugins` folder.
- **Optional:** [BepInEx Configuration Manager](https://thunderstore.io/c/cult-of-the-lamb/p/p1xel8ted/BepInEx_Configuration_Manager/), to change the settings in game with F1.

You can add the mod to an existing save or remove it at any time. The mod adds no data of its own to your save, but the progress you made with it stays, including everything you have unlocked.

## Achievements

Steam achievements keep working: the playtest unlocked new ones with the mod installed. Achievements tied to these three branches, including the platinum, just take longer to get.

## Compatibility

Tested on game version 1.5.26 (build 27132732), with the Woolhaven DLC, on both BepInEx packs: BepInExPack 5.4.2101 from Thunderstore and Cult of the Lamb BepInEx 5 Pack 5.4.23.4 from Nexus Mods.

The mod was checked against the 30 most downloaded Cult of the Lamb mods on Thunderstore (December 2026). With their default settings, none of them gets in its way.

- **Cult of QoL Collection** (2.4.6, tested together in game): with **Mass Level Up** on, mass level-ups give fragments at this mod's rate too. With **Uncap Level Benefits** on, the sacrifice is still slowed.
- **Mods that need COTL_API:** note that COTL_API doesn't save new achievements by default. To get achievements, turn off `Disable new achievement` (section `Miscellaneous`) in its config. This mod doesn't need COTL_API.
- **Settings window:** both the official BepInEx Configuration Manager and p1xel8ted's version show this mod's settings (tested in game).
