# Changelog

## 1.2.0

### Added
- **Multiplayer Co-op Sync (Host → Farmhands):** automatically syncs the host's active configuration (multipliers, category toggles, and custom rules) to connected farmhands on join (`PeerConnected` + `SaveLoaded` fallback) and live whenever updated via GMCM or console commands.
- **Farmhand GMCM protection:** while synced from a host, GMCM displays the host's active values under a localized `General (Host)` section, locks sliders, and leaves the farmhand's local `config.json` untouched (restoring local settings automatically upon returning to the title screen).
- **Custom Whitelist & Blacklist (`IncludeItemIds` / `ExcludeItemIds`):** configure per-item or modded exceptions in `config.json` using `QualifiedItemId` (e.g. `"(O)812"`), `ItemId`, exact item name (e.g. `"Starfruit Wine"`), or context tags (`"tag:forage_item"`). `ExcludeItemIds` takes precedence over categories and `IncludeItemIds`.
- **In-game rule hotkeys:** press `Add` (Numpad `+`) to include the held item, `OemMinus` (`-`) to exclude it, or `LeftAlt + Delete` to clear all custom rules (all rebindable via GMCM) with idempotent behavior and localized HUD notifications across all 12 official languages.
- **New SMAPI console commands:** `mfap_include`, `mfap_exclude`, `mfap_rules`, and `mfap_reload` for live rule management without restarting.

### Improved
- `mfap_inspect` now displays the exact match reason (Category, Whitelist, Blacklist, or Not matched) and lists the held item's context tags.
- `mfap_status` now displays multiplayer sync status and custom rule counts.
- Allocation-free precompiled rule matching (`ItemRuleMatcher`) on the `sellToStorePrice` hot path.
- Added `Nexus:57016` to `UpdateKeys` in `manifest.json` for direct SMAPI update notifications.

## 1.1.0

### Fixed
- **Truffles (`(O)430`)** are now properly included in Animal Products (truffles use category `-17` internally rather than `-18`).
- **Dinosaur Egg (`(O)107`)** is now included in Animal Products.
- **Sweet Gem Berry (`(O)417`)** and **Coffee Bean (`(O)433`)** are now included in Crops.

### Added
- **Per-category multipliers:** optional `UseCategoryMultipliers` toggle with independent multipliers for Crops, Animal Products, and Artisan Goods in GMCM and `config.json`.
- **Expanded multiplier range:** `x0.25` to `x10` (step `0.25`), enabling both harder-economy setups (`< x1`) and higher boosts.
- **SMAPI console commands:** `mfap_status`, `mfap_inspect`, and `mfap_set`.
- **GMCM section titles & live-locked sliders:** organized into `General` and `Categories` with compact labels across all 12 official languages, automatically dimming and locking inactive sliders based on global vs. per-category mode and category toggles.
- **CI validation workflow** checking `manifest.json`, `.csproj` version sync, and translation key parity across all 12 `i18n/*.json` files.

### Improved
- Explicitly targets `StardewValley.Object.sellToStorePrice(long)` with safe error handling if the method is missing.
- Skips rounding when the effective multiplier is `1.0`, clamps results safely to `[1, int.MaxValue]`, and keeps backwards compatibility with `v1.0.0` `config.json` files.

## 1.0.0

- Initial release with configurable `x1`–`x5` sell price multiplier, per-category toggles, GMCM integration, and 12 official Stardew Valley languages.
