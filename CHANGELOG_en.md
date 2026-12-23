# Changelog

This file records confirmed release information for both mods. The version is defined by each mod’s `modinfo.json`.

## [1.0.2] - 2026-12-23

### Fixed

- Fixed handbook tutorials so they can be cancelled after starting.
- The top button now calls the native stop-tutorial operation, saves progress, and closes the upper-right tutorial HUD.
- Changed the active button label to “Stop tutorial” in English and Chinese.

## [1.0.1] - 2026-12-23

### Changed

- Removed the handbook visualization button, visualization dialog, and dedicated visualization strings.
- Replaced the handbook entry with “Start tutorial” and registered the modpack’s hands-on content with the native tutorial system.
- Added tutorial pages and upper-right HUD tracking for practical goals.
- Added detectable goals for inventory items, held items, placed blocks, looked-at blocks, and hotkeys.
- Renamed tutorials with searchable action names and generated collection or placement goals for chapter recipes.
- Updated documentation, translations, and automated checks.

## [1.0.0] - 2026-12-16

### Added

- `seraphguide` framework mod with first-steps integration, beginner protection, and handbook tutorial entry points.
- `seraphguidepackage` content mod with modpack chapters, tutorial steps, and practical content.
- Universal client-and-server support for Vintage Story 1.22.7.
