# Multiply Farm & Artisan Prices

A lightweight **SMAPI** mod for **Stardew Valley 1.6+** that multiplies the **sell price** of farm and artisan products (configurable from `x0.25` to `x10`, globally or per category), while keeping shop buy prices untouched and preserving quality (Silver, Gold, Iridium) and profession multipliers.

## Features

- **Sell-price only:** Patches `StardewValley.Object.sellToStorePrice(long)`, so buying seeds or items from shops stays at vanilla prices.
- **Stacks with vanilla bonuses:** Quality tiers and professions (Tiller, Rancher, Artisan, Tapper, etc.) apply normally before the multiplier.
- **Flexible multipliers (`x0.25` – `x10`):** Defaults to `x2.0`, adjustable in `0.25` steps via **Generic Mod Config Menu (GMCM)**, `config.json`, or SMAPI console commands. Supports both economy boosts (`> x1`) and challenge nerfs (`< x1`).
- **Global or per-category mode:** Use one global multiplier or set independent multipliers for **Crops**, **Animal Products**, and **Artisan Goods**.
- **Accurate Stardew 1.6 coverage:**
  - **Crops:** vegetables, fruits, flowers, Sweet Gem Berry, and Coffee Bean.
  - **Animal Products:** eggs (including Dinosaur Egg), milk, wool, duck feathers, rabbit's feet, meat, and truffles.
  - **Artisan Goods:** artisan goods (wine, cheese, mayonnaise, jelly, honey, cloth, oils, smoked fish, dried goods, aged roe, caviar) and syrups (maple syrup, oak resin, pine tar, mystic syrup).
- **Console commands:** Inspect items and tweak settings live without restarting:
  - `mfap_status` — show active mode, multipliers, and enabled categories.
  - `mfap_inspect` — inspect your currently held item (ID, category, group, vanilla sell price vs. final price).
  - `mfap_set <value>` / `mfap_set <crops|animal|artisan> <value>` / `mfap_set global` — update multipliers on the fly.
- **Full game localization:** Includes translations for all 12 official Stardew Valley languages (`default`/`en`, `es`, `pt`, `fr`, `de`, `it`, `ja`, `ko`, `ru`, `zh`, `tr`, `hu`).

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
