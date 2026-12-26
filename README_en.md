# Seraph Survival Guide

A beginner guide and monitored hands-on tutorial mod for Vintage Story 1.22.7 by HansJack. The project consists of a framework mod and a content mod. Both are universal client-and-server mods at version `1.0.6`.

## Installation

See the bilingual [changelog](CHANGELOG.md) for release history.

| Archive | Mod ID | Purpose |
| --- | --- | --- |
| `seraphguide-1.0.6.zip` | `seraphguide` | Tutorial integration, server-side beginner protection, and handbook tutorial entry points. |
| `seraphguidepackage-1.0.6.zip` | `seraphguidepackage` | Modpack chapters and monitored hands-on tutorials. Requires `seraphguide` 1.0.6. |

The framework can be installed by itself and uses the vanilla first-steps tutorial. Install both archives on the client and server to use this project's modpack lessons. Replace older archives and restart the game or server after updating. When migrating from the legacy `vsssgmod` archive, remove it to prevent duplicate loading.

The project targets Vintage Story `1.22.7`. The framework declares dependencies on game and survival version `1.22.7`. The content package depends on `seraphguide` `1.0.6`.

## Compatibility

The content package detects compatibility by mod ID. When a listed mod is installed, its related chapter, handbook pages, and tutorial goals are enabled. Missing mods remain hidden. The table covers every compatibility entry in the modpack configuration. Display names may vary by version.

| Chapter | Compatible mod IDs |
| --- | --- |
| `quickstart` | `seraphguidepackage` |
| `controls` | `betterhandbook`, `betterentityinteraction`, `precisepickedup`, `extrainfo`, `pinyinsearch`, `betterchinese`, `chineselinebreak`, `fontsettings`, `vscnlangpack`, `vscnlangpackupdater`, `unbindhotkeys`, `hudclockpatch` |
| `tools` | `toolsmith`, `toolsmithweapons` |
| `craft` | `rkncrafting`, `grasstoropes`, `duncansgrass` |
| `water` | `vsslssmod`, `realisticwater`, `tankardsandgoblets` |
| `logging` | `loggingmod` |
| `fire` | `realsmoke`, `realsmokeqppatch`, `candela`, `torchesheat`, `clickuptorches`, `oillampsanywhere`, `pyrogenesiscontinued`, `smokescent`, `rkncrafting`, `vsslssmod`, `portcullis` |
| `climate` | `betterandimprovedweather2`, `dynamicseasonaltemperature`, `condensation`, `comfybeds`, `seasonalflowers` |
| `care` | `downed`, `dead`, `progressivebleeding` |
| `clean` | `soapandlyecontinued` |
| `food` | `foragersgamble`, `primitivesurvival`, `stickroast`, `rusticcookery`, `stonebakeoven`, `slowtox`, `herbalinfusions` |
| `storage` | `foodshelves`, `purposefulstorage`, `storagetweaks`, `offlinenospoil`, `longtermfood`, `ovensmoking`, `fieldsofsalt`, `rusticcookery`, `cottageindustry` |
| `farm` | `chinesefarming`, `farmingrevamped`, `invfarming`, `wildfarmingfork`, `naturalfertilizer`, `ashes` |
| `animals` | `catchlivestock`, `flocks`, `genelib`, `butchering`, `butcheringseraphlevelingcompatibility`, `hideracks`, `bloodtrail` |
| `cloth` | `spinningwheel` |
| `mining` | `visibleoresandminerals`, `stonepickaxe`, `stonequarryrepckfipil`, `em`, `smithingplusplus`, `betternails`, `seraphleveling`, `classesremoved` |
| `build` | `vscngroundworks`, `desirepaths`, `fastpackeddirtpaths`, `easybuilding`, `scaffolding`, `vsroofing`, `chiseltools`, `cbr`, `chiseledwallmounting`, `freeplace`, `kevinsfurniture`, `survivalcomplements` |
| `clay` | `bricklayers`, `brickyard`, `glazedpots` |
| `industry` | `thetruearchimedesscrew`, `realisticrapids`, `tandemwaterwheelfix`, `cottageindustry` |
| `map` | `algernonsterrainsampler`, `watersheds`, `terraprety`, `immersivemaps`, `chinesecompass`, `spyglassfork`, `creaturefootsteps`, `footprints`, `opttageia`, `crawlanddive` |
| `haul` | `carryon`, `carryonlib`, `cartcarryonpatch`, `cartwrightscaravan`, `equusferus`, `jaunt`, `mountlogoutguard`, `shipwright`, `walkableentities`, `ziplines`, `mineshaftelevator` |
| `village` | `vsscsmod`, `vsscpmod`, `simplevoicechat`, `vsmechanicallocks`, `portcullis`, `vsrestraints`, `tranqarrows` |
| `trade` | `vinconomy`, `commercially`, `coinage`, `billposting`, `envelopes` |
| `arts` | `vintagecanvas`, `vsinstrumentsredux`, `vsinstrumentsreduxexpansionc`, `vsdirector`, `vsimgui` |
| `help` | `gui`, `jsonpatcheslib`, `komet`, `launchergoauth`, `serverbridge`, `vsslssmoddebug` |

## Player guide

With the content package installed, the single first-steps tutorial in the vanilla handbook starts after the character is created and named. Open the handbook's Tutorials tab to review steps, skip a step, stop, continue, or replay. Stopping prevents automatic restart. Existing worlds and players retain saved tutorial progress.

Key prompts use the player's current control bindings. Some steps update after the game confirms the relevant action, such as drinking or opening the civilization menu. Crafting steps check inventory items or the block the player is looking at. Follow the in-game step text, since other mods and server settings can change interaction details.

Practical handbook chapters, mod pages, and related item pages show a “Start tutorial” button. Matching tasks appear in the handbook Tutorials tab and track progress in the upper-right HUD. Goals check inventory items, held items, placed blocks, the targeted block, or a specific key. Progress is saved for the current world and player. Tutorial titles use searchable action names.

## Beginner protection

After first startup, edit `ModConfig/seraphguide.json` in the server data directory and restart the server to change the setting.

```json
{
  "BeginnerProtection": true
}
```

Each player gets up to **30 minutes** of protection on their first beginner tutorial in a world. The tutorial HUD shows the countdown and restrictions in red. Hiding and showing the HUD, advancing steps, or sending another start request cannot reset the timer. When time runs out, protection and restrictions end together. The tutorial continues from the current step.

Creatures ignore protected players. Other players cannot see their character model or nameplate. Ordinary damage is blocked and healing still works. Protected players cannot attack creatures or other players, or use or break storage containers such as chests, crates, and barrels. Personal inventory, crafting surfaces, and firepits remain available.

Completing, stopping, or restarting the tutorial, dying, or disconnecting ends protection early. Reconnecting cannot restore it. The client confirms the active tutorial every five seconds. The server ends protection after twenty seconds without confirmation. Starting the tutorial while protection is disabled still consumes the one-time eligibility.

The server tracks eligibility by connection identity and first-use records. Tutorial step progress uses the vanilla client tutorial interface. Third-party mods that directly change health, implement custom creature perception, or draw their own markers may not be covered.

## Maintaining lesson content

Modpack content is under `package/assets/seraphguidepackage/`. Chapters, tutorial goals, and translations are JSON and can be updated independently of the framework source. Only goals with a detectable in-game completion condition should be added.

See the [lesson content guide](CONTENT-GUIDE.md) for fields, motion types, recipe resolution, and validation. Keep `lang/zh-cn.json` and `lang/en.json` in sync, and recheck steps after game or modpack updates.

## Development and tests

The project uses the .NET 10 SDK and requires Vintage Story 1.22.7 assemblies. The default game directory is `D:\MVL\Release\1.22.7`. Override it with the `GameDir` MSBuild property if needed.

```powershell
$env:PATH = "D:\MVL\Release\1.22.7\Lib;$env:PATH"
dotnet run --project tests/Checks.csproj -- --layout --gl
dotnet build -c Release
```

Tests cover tutorial steps and progress, configuration and protection, language keys, layout, and rendering checks. A Release build creates both archives using the versions in their respective `modinfo.json` files and deploys them to `D:\MVL\Modpack\第一轮测试\Mods`. Documentation-only changes do not require packaging.

## Documents

- [简体中文说明](README.md)
- [Changelog](CHANGELOG.md)
- [Lesson content guide](CONTENT-GUIDE.md)
- [Copyright and usage restrictions](LICENSE)
- [Third-party notices](THIRD-PARTY-NOTICES.md)

Copyright (c) 2026 HansJack. All rights reserved. The project's original code, documentation, and configuration may not be redistributed without prior written permission. Third-party dependencies, game assemblies, and game or mod resources accessed at runtime remain with their respective rights holders. See the [third-party notices](THIRD-PARTY-NOTICES.md).
