# Multiply Farm & Artisan Prices

A lightweight **SMAPI** mod for **Stardew Valley 1.6+** that multiplies the **sell price** of farm and artisan products (configurable from `x0.25` to `x10`, globally or per category), while keeping shop buy prices untouched and preserving quality (Silver, Gold, Iridium) and profession multipliers.

## Features

- **Sell-price only:** Patches `StardewValley.Object.sellToStorePrice(long)`, so buying seeds or items from shops stays at vanilla prices.
- **Stacks with vanilla bonuses:** Quality tiers and professions (Tiller, Rancher, Artisan, Tapper, etc.) apply normally before the multiplier.
- **Flexible multipliers (`x0.25` – `x10`):** Defaults to `x2.0`, adjustable in `0.25` steps via **Generic Mod Config Menu (GMCM)**, `config.json`, or SMAPI console commands. Supports both economy boosts (`> x1`) and challenge nerfs (`< x1`).
- **Global or per-category mode:** Use one global multiplier or set independent multipliers for **Crops**, **Animal Products**, and **Artisan Goods**. Inactive sliders automatically dim and lock in GMCM.
- **Multiplayer Co-op Sync (Host → Farmhands):** When farmhands also have this mod installed, the host automatically syncs active settings on join and whenever changed live (via GMCM or console commands). Farmhands' local `config.json` is never modified, and GMCM shows read-only host values while connected.
- **Custom Whitelist / Blacklist (`IncludeItemIds` & `ExcludeItemIds`):** Fine-tune specific items or modded content (SVE, Ridgeside Village, Cornucopia, etc.) by `QualifiedItemId` (e.g. `"(O)812"` for Roe), `ItemId` (`"812"`), exact item name (e.g. `"Starfruit Wine"`), or context tag (`"tag:forage_item"`). `ExcludeItemIds` always takes precedence over categories and `IncludeItemIds`.
- **In-game hotkeys (configurable via GMCM):** Hold any item in your hotbar and press **`Add`** (Numpad `+`) to include it or **`OemMinus`** (`-`) to exclude it, or press **`LeftAlt + Delete`** to clear all custom rules — with instant localized HUD feedback (and live sync to farmhands when hosting).
- **Accurate Stardew 1.6 coverage:**
  - **Crops:** vegetables, fruits, flowers, Sweet Gem Berry, and Coffee Bean.
  - **Animal Products:** eggs (including Dinosaur Egg), milk, wool, duck feathers, rabbit's feet, meat, and truffles.
  - **Artisan Goods:** artisan goods (wine, cheese, mayonnaise, jelly, honey, cloth, oils, smoked fish, dried goods, aged roe, caviar) and syrups (maple syrup, oak resin, pine tar, mystic syrup).
- **Console commands:** Inspect items, manage rules, and tweak settings live without restarting:
  - `mfap_status` — show active mode, multipliers, multiplayer sync state, and custom rule counts.
  - `mfap_inspect` — inspect your currently held item (ID, category, context tags, matched rule, vanilla sell price vs. final price).
  - `mfap_set <value>` / `mfap_set <crops|animal|artisan> <value>` / `mfap_set global` — update multipliers on the fly.
  - `mfap_include [id|tag:<name>]` — add the held item or a rule to `IncludeItemIds`.
  - `mfap_exclude [id|tag:<name>]` — add the held item or a rule to `ExcludeItemIds`.
  - `mfap_rules` / `mfap_rules remove <rule>` / `mfap_rules clear` — view, remove, or clear custom include/exclude rules.
  - `mfap_reload` — reload `config.json` from disk live (and sync to connected farmhands if hosting).
- **Full game localization:** Includes translations for all 12 official Stardew Valley languages (`default`/`en`, `es`, `pt`, `fr`, `de`, `it`, `ja`, `ko`, `ru`, `zh`, `tr`, `hu`).

## Custom rules example (`config.json`)

```json
{
  "PriceMultiplier": 2.0,
  "UseCategoryMultipliers": false,
  "IncludeCrops": true,
  "CropsMultiplier": 2.0,
  "IncludeAnimalProducts": true,
  "AnimalProductsMultiplier": 2.0,
  "IncludeArtisanGoods": true,
  "ArtisanGoodsMultiplier": 2.0,
  "IncludeHeldItemKey": "Add",
  "ExcludeHeldItemKey": "OemMinus",
  "ClearRulesKey": "LeftAlt + Delete",
  "IncludeItemIds": [
    "(O)812",
    "tag:forage_item"
  ],
  "ExcludeItemIds": [
    "Starfruit Wine",
    "Ancient Fruit Wine"
  ]
}
```

## Download

- [Nexus Mods](https://www.nexusmods.com/stardewvalley/mods/57016)
- [GitHub Releases](https://github.com/ThixoRR/MultiplyFarmArtisanPrices/releases)

## Requirements

- [Stardew Valley](https://www.stardewvalley.net/) 1.6.14+
- [SMAPI](https://smapi.io/) 4.0.0+
- *(Optional)* [Generic Mod Config Menu](https://www.nexusmods.com/stardewvalley/mods/5098) for in-game configuration

## Building from source

1. Install the **.NET 6.0+ SDK** and SMAPI.
2. Clone this repository and open a terminal inside the project folder.
3. Run:
   ```bash
   dotnet build
   ```
   `Pathoschild.Stardew.ModBuildConfig` automatically detects your Stardew Valley installation, builds the `.dll`, and deploys the mod (including `i18n/`) into your `Mods` folder.

## Changelog

See [CHANGELOG.md](CHANGELOG.md).

## Development Note

This mod is developed using an AI-assisted workflow, with all features, releases, and in-game behavior directed, reviewed, and tested by the author.

## License

MIT License — see [LICENSE](LICENSE).
