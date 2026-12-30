# Slow Progression

Cult of the Lamb hands out upgrades fast. By the middle of the game most trees are open, and the cult practically runs itself. Slow Progression makes the three progression branches cost more. You spend longer with fewer tools, and every time you have to decide what to unlock next.

With the default **Strong** preset, each branch is three times slower, so they still open up in the same order and proportions as in the original game:

- **Technologies.** Each Divine Inspiration point costs three times as much devotion. The first two points keep their usual price, so the tutorial plays as normal.
- **Weapons, curses and combat upgrades (the sermon tree).** Each level needs three times as much sermon XP. The sacrifice ritual gives the same XP as in the original game, so it doesn't turn into a shortcut.
- **Doctrines.** You get a commandment stone fragment from every 9th follower level-up (instead of every 3rd) and from every 3rd boss or mini-boss chest (instead of every chest). The Night Fox gives 1 fragment instead of a whole stone. Chests still give their gold and other items.

Everything else stays as it is: devotion income, the cost of buildings and rituals, combat, followers.

## What to expect

The mod was played through a full Extra Hard run with the Woolhaven DLC on the Strong preset: about 58 hours over 252 in-game days. Against the same income in the original game, the technology trees, the sermon tree and the doctrines each took about twice as long. It isn't three times, because your income keeps growing while you save up.

The early game is lean: some rituals and buildings arrive much later than usual, and you have to plan for that. Things pick up after the third tier of the technology tree, but there is still not enough to buy everything at once. If technologies feel too slow, the **Strong, faster tech** preset makes only them cheaper.

## Presets

Pick a preset, then adjust any value if you like. A preset only fills in the values. Once you change one by hand, the preset field shows **Custom**, and picking a preset again overwrites your values.

| Preset | Technologies and sermons | Fragment every Nth level-up | Fragment every Nth boss chest | Night Fox | Sacrifice |
|---|---|---|---|---|---|
| Original | ×1 | 3rd | every chest | 3 | as in the original |
| Light | ×1.5 | 4.5th | 1.5th | 2 | slowed |
| Medium | ×2 | 6th | 2nd | 2 | slowed |
| Strong, faster tech | technologies ×2, sermons ×3 | 9th | 3rd | 1 | slowed |
| **Strong** (default) | ×3 | 9th | 3rd | 1 | slowed |
| Very strong | ×4 | 12th | 4th | 1 | slowed |

Fractional steps work on average: "every 4.5th" means every 4th and every 5th in turn. **Original** switches all slowdowns off without uninstalling the mod.

## Settings

Change the settings in either place:

- **In the game:** press **F1**. This needs [BepInEx Configuration Manager](https://thunderstore.io/c/cult-of-the-lamb/p/p1xel8ted/BepInEx_Configuration_Manager/); the mod also works without it.
- **In the config:** edit `BepInEx/config/nikolthor.cotl.slowprogression.cfg`, or use your mod manager's config editor.

Changes take effect right away, without restarting the game.

Every value can be set anywhere from the original up to ×10. Advanced settings, hidden by default in the F1 window, let you enter your own price tables and a doctrine step that changes as you collect more stones.

**Keep slowing when all is unlocked** (off by default, presets don't change it). Once nothing is left to unlock in the technology trees, the game itself triples the price of a point. After the final boss, spare points become God Tears at the shrine. By default the mod steps aside at that point, so God Tears come at the original game's rate. Turn this on to keep the slowdown on top. The game can also reach "nothing left to unlock" for a while mid-game, when you have bought every visible node and the next ones are still locked by the story.

## Installation

- **Mod manager** (r2modman, Thunderstore Mod Manager, Gale): install the mod. BepInEx comes with it.
- **By hand:** install [BepInExPack for Cult of the Lamb](https://thunderstore.io/c/cult-of-the-lamb/p/BepInEx/BepInExPack_CultOfTheLamb/), then put `SlowProgression.dll` into the `...\Cult of the Lamb\BepInEx\plugins` folder.
- **Optional:** [BepInEx Configuration Manager](https://thunderstore.io/c/cult-of-the-lamb/p/p1xel8ted/BepInEx_Configuration_Manager/), to change the settings in game with F1.

You can add the mod to an existing save or remove it at any time. Nothing is written to your save, and whatever you have unlocked stays unlocked.

## Achievements

Steam achievements keep working: the playtest unlocked new ones with the mod installed. Achievements tied to these three branches, including the platinum, just take longer to get.

## Compatibility

Tested on game version 1.5.26 (build 27132732), with the Woolhaven DLC, on both BepInEx packs: BepInExPack 5.4.2101 from Thunderstore and Cult of the Lamb BepInEx 5 Pack 5.4.23.4 from Nexus Mods.

The mod was checked against the 30 most downloaded Cult of the Lamb mods on Thunderstore (December 2026). With their default settings, none of them gets in its way.

- **Cult of QoL Collection** (2.4.6, tested together in game): with **Mass Level Up** on, mass level-ups give fragments at this mod's rate too. With **Uncap Level Benefits** on, the sacrifice is still slowed.
- **Mods that need COTL_API:** note that COTL_API doesn't save new achievements by default. To get achievements, turn off `Disable new achievement` (section `Miscellaneous`) in its config. This mod doesn't need COTL_API.
- **Settings window:** both the official BepInEx Configuration Manager and p1xel8ted's version show this mod's settings (tested in game).
