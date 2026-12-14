# Changelog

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
