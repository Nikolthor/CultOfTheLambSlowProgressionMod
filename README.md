# Slow Progression for Cult of the Lamb

A BepInEx mod that makes the cult's progression slower: technologies, doctrines, and weapon and combat upgrades all cost more, so you spend longer with fewer tools and every unlock is a choice. By default every branch is three times slower, so they still open up in the same order and proportions as in the original game. Presets go from ×1.5 to ×4, and every value can be changed in game (F1).

- **What it does, presets, settings, compatibility:** [mods/SlowProgression/thunderstore/README.md](mods/SlowProgression/thunderstore/README.md) (this is also the mod's page on Thunderstore).
- **Changes by version:** [mods/SlowProgression/thunderstore/CHANGELOG.md](mods/SlowProgression/thunderstore/CHANGELOG.md).

Players: install it from [Thunderstore](https://thunderstore.io/c/cult-of-the-lamb/p/Nikolthor/SlowProgression/) with a mod manager (r2modman, Thunderstore Mod Manager, Gale). You don't need anything from this repository.

## Building

You need the [.NET SDK](https://dotnet.microsoft.com/download) 8 or newer and Cult of the Lamb installed. The game's assemblies are referenced from your own installation; none of them are included here.

1. Copy `GamePath.user.props.example` to `GamePath.user.props` and set `GameDir` to your game folder.
2. Build: `dotnet build SlowProgression.sln -c Release`. The plugin is `mods/SlowProgression/bin/Release/SlowProgression.dll`; put it into `BepInEx/plugins`.
3. Thunderstore package (optional): `pwsh tools/package.ps1` makes `dist/SlowProgression-<version>.zip`.

Build **Release**. A Debug build depends on the author's private test harness (it blocks Steam achievements and redirects saves while testing), and BepInEx will not load it without that.

Checked against game version 1.5.26 (build 27132732). Packages come from nuget.org and nuget.bepinex.dev (`NuGet.config`); the game assembly is publicized at build time by BepInEx.AssemblyPublicizer.

## How it works

The mod writes nothing to the save and does not touch the game's achievement code.

- Technologies and sermons: it replaces the contents of the game's cost tables (`DataManager.TargetXP`, `DataManager.PlayerUpgradeTargetXP`) from the settings, live.
- Doctrines: Harmony transpilers change the "every 3rd level-up" and "every boss chest" fragment checks and the Night Fox reward.
- Sacrifice: a postfix keeps its sermon XP at the original amount.

Each patch is installed on its own; if a game update breaks one, the others keep working and the log says which one stayed vanilla.

## License

[MIT](LICENSE).
