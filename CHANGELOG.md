# Changelog

## 1.4.0

### Added
- **Per-item custom multipliers (`ItemMultipliers`):** configure individual multipliers (`x0.25`–`x10`) for specific items, flavored variants (e.g. `"(O)348/268": 1.25` for Starfruit Wine), item names, or context tags (`"tag:forage_item": 1.5`) in `config.json`, `SaveData`, or via `mfap_set item [rule] <value>`, with full specificity precedence (`FlavoredId > Exact > BaseId > Tag`) and Multiplayer Co-op sync.
- **Optional per-save settings (`SaveData`):** toggle **Per-save settings** in GMCM (or `mfap_set persave on|off`) while loaded into a singleplayer or host farm to store separate multipliers, modes, categories, and custom rules inside that save without modifying global `config.json`. Turning it off deletes the save override and restores `config.json`.
- **In-GMCM custom rules summary:** added a live localized summary paragraph under the Hotkeys section showing active counts of included items, excluded items, and custom multipliers without opening the SMAPI console.
- **Optional HUD item inspection hotkey (`InspectHeldItemKey`, unbound by default):** configure a key in GMCM to display the held item's vanilla vs. final sell price, match source, and active multiplier directly on the HUD — read-only and usable by Co-op farmhands too.

### Improved
- **Modular codebase architecture:** refactored the project into `Models/`, `Rules/`, `Services/`, `Patches/`, and `UI/` with a slim `ModEntry.cs` orchestrator and isolated GMCM draft state (preventing cancel/reset from mutating active config).
- Farmhands connected to a host can now save local keybinds (such as `InspectHeldItemKey`) in GMCM while pricing controls remain locked to the host.
- Updated CI translation validation to scan all `**/*.cs` files recursively and updated all 12 official Stardew Valley translations.

## 1.3.1

### Fixed
- **Flavored item precision for hotkeys & commands:** Including or excluding flavored items in hand (Wine, Jelly, Pickles, Juice, Honey, Roe, Aged Roe, Smoked Fish, Dried Fruit/Mushrooms, Targeted Bait) now records a flavor-specific rule (`<QualifiedItemId>/<PreservedItemId>`, e.g. `(O)348/268` for Starfruit Wine) instead of the shared base ID (`(O)348`), preventing one flavored item from affecting all variants.
- **Specificity-based rule precedence & hotkey feedback:** Strictly more specific rules in `IncludeItemIds` (exact item or flavored ID) now override broader rules in `ExcludeItemIds` (such as `tag:...` or base container IDs), while `ExcludeItemIds` still wins at equal specificity. The include hotkey also no longer reports a false success HUD message if a rule cannot override an active exclusion.

### Improved
- **Consistent GMCM read-only state for Co-op farmhands:** Converted all five category checkboxes in GMCM to dimmed, input-locked `ConditionalCheckbox` controls while synced from a multiplayer host.
- **Whitelist multiplier editing in per-category mode:** In per-category mode, whitelisted items outside enabled categories now consistently use `PriceMultiplier`, and GMCM dynamically unlocks the top slider as **Whitelist multiplier** whenever `IncludeItemIds` has entries (also adjustable via `mfap_set whitelist <value>`).
- **Diagnostics & CI:** `mfap_inspect` now shows the flavored rule ID for preserved items, `mfap_status` displays the whitelist multiplier in per-category mode when active, and CI now checks `{{...}}` placeholder parity across all 12 `i18n/*.json` files.

## 1.3.0

### Added
- **Year progression mode (`UseYearScaling`, off by default):** configure separate multipliers for **Year 1** (`x2.5`), **Year 2** (`x1.75`), and **Year 3+** (`x1.0`) in GMCM, `config.json`, or via `mfap_set year`, with live-locked GMCM sliders, full Multiplayer Co-op sync, and an automatic localized HUD notification on Spring 1 of Year 2 and Year 3 when the multiplier changes.
- **Two optional Stardew 1.6 farm categories (off by default):**
  - **Forage & mushrooms (`IncludeForage`):** covers wild seasonal forage and mushrooms (including Mushroom Logs and farm cave mushrooms).
  - **Fish pond roe (`IncludeFishPondRoe`):** covers raw Fish Pond outputs (Roe `(O)812` and Squid Ink `(O)814`).
  - Both support independent multipliers in per-category mode and `mfap_set forage` / `mfap_set roe`.

### Improved
- Reorganized GMCM layout so **Per-category mode** lives at the top of the **Categories** section, with live mutually exclusive checkboxes (`Year scaling` vs. `Per-category mode`).
- Updated all 12 official Stardew Valley translations with compact labels (zero GMCM overlap) and localized year-transition HUD messages.
- Unified multiplier resolution across global, per-category, year-progression, and custom whitelist modes.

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
