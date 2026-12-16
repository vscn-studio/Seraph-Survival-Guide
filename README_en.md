# Seraph Survival Guide

A beginner guide and hands-on handbook visualization mod for Vintage Story 1.22.7 by HansJack. The project consists of a framework mod and a content mod. Both are universal client-and-server mods at version `1.0.0`.

## Installation

| Archive | Mod ID | Purpose |
| --- | --- | --- |
| `seraphguide-1.0.0.zip` | `seraphguide` | Tutorial integration, server-side beginner protection, handbook entry points, and the visualization framework. |
| `seraphguidepackage-1.0.0.zip` | `seraphguidepackage` | Modpack tutorial chapters and practical demonstrations. Requires `seraphguide` 1.0.0. |

The framework can be installed by itself and uses the vanilla first-steps tutorial. Install both archives on the client and server to use this project's modpack lessons. Replace older archives and restart the game or server after updating. When migrating from the legacy `vsssgmod` archive, remove it to prevent duplicate loading.

The project targets Vintage Story `1.22.7`. The framework declares dependencies on game and survival version `1.22.7`. The content package depends on `seraphguide` `1.0.0`.

## Player guide

With the content package installed, the single first-steps tutorial in the vanilla handbook starts after the character is created and named. Open the handbook's Tutorials tab to review steps, skip a step, stop, continue, or replay. Stopping prevents automatic restart. Existing worlds and players retain saved tutorial progress.

Key prompts use the player's current control bindings. Some steps update after the game confirms the relevant action, such as drinking or opening the civilization menu. Crafting steps check inventory items or the block the player is looking at. Follow the in-game step text, since other mods and server settings can change interaction details.

Supported practical handbook chapters, mod pages, and related item pages show a “Visual” entry at the top. The tutorial index can also open any loaded demonstration. The window supports topic selection, orbit and zoom, playback controls, seeking, and step-by-step review. Demonstrations run only in the interface and do not change the world or inventory or activate beginner protection.

Scenes use registered game item, block, and player models where available, and read applicable recipe data. Some operations use hand-authored 3D scenes. Scale, placement, and playback duration may be adjusted for readability, so these scenes illustrate the operation order and item states. Use the step text and in-game interface for exact quantities, placement, and timing. An unavailable recipe or model may result in a materials-only view or a missing-content notice.

## Beginner protection

After first startup, edit `ModConfig/seraphguide.json` in the server data directory and restart the server to change the setting.

```json
{
  "BeginnerProtection": true
}
```

Protection applies only during each player's first beginner tutorial in a world, once per player. Creatures ignore protected players, their character model and nameplate are hidden from other clients, and ordinary damage is blocked while healing remains enabled. Completing or stopping the tutorial, restarting it, dying, or disconnecting ends protection. The client confirms the active tutorial every five seconds, and the server also recovers protection after twenty seconds without confirmation. Starting the tutorial while protection is disabled still consumes the one-time eligibility.

The server tracks eligibility by connection identity and first-use records. Tutorial step progress uses the vanilla client tutorial interface. Third-party mods that directly change health, implement custom creature perception, or draw their own markers may not be covered.

## Maintaining lesson content

Modpack content is under `package/assets/seraphguidepackage/`. Chapters, demonstrations, and translations are JSON and can be updated independently of the framework source.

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
- [MIT License](LICENSE)
- [Third-party notices](THIRD-PARTY-NOTICES.md)

Original code, documentation, and configuration in this project are released under the MIT License, copyright HansJack. Third-party dependencies, game assemblies, and game or mod resources accessed at runtime remain with their respective rights holders. See the [third-party notices](THIRD-PARTY-NOTICES.md).
