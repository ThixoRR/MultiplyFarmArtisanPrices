# Multiply Farm & Artisan Prices

A lightweight **SMAPI** mod for **Stardew Valley 1.6+** that multiplies the **sell price** of farm and artisan products (configurable from `x1` to `x5`), while keeping shop buy prices untouched and preserving quality (Silver, Gold, Iridium) and profession multipliers.

## Features

- **Sell-price only:** Patches `StardewValley.Object.sellToStorePrice`, so buying seeds or items from shops stays at vanilla prices.
- **Stacks with vanilla bonuses:** Quality tiers and professions (Tiller, Rancher, Artisan, etc.) apply normally before the multiplier.
- **Configurable multiplier (`x1` – `x5`):** Defaults to `x2.0`, adjustable in `0.25` steps via **Generic Mod Config Menu (GMCM)** or `config.json`.
- **Category toggles:** Individually enable or disable Crops, Animal Products, and Artisan Goods.
- **Full game localization:** Includes translations for all 12 official Stardew Valley languages (`default`/`en`, `es`, `pt`, `fr`, `de`, `it`, `ja`, `ko`, `ru`, `zh`, `tr`, `hu`).

## Requirements

- [Stardew Valley](https://www.stardewvalley.net/) 1.6.14+
- [SMAPI](https://smapi.io/) 4.0.0+
- *(Optional)* [Generic Mod Config Menu](https://www.nexusmods.com/stardewvalley/mods/5098) for in-game configuration

## Building from source

1. Install the **.NET 6.0 SDK** and SMAPI.
2. Clone this repository and open a terminal inside the project folder.
3. Run:
   ```bash
   dotnet build
   ```
   `Pathoschild.Stardew.ModBuildConfig` automatically detects your Stardew Valley installation, builds the `.dll`, and deploys the mod (including `i18n/`) into your `Mods` folder.

## License

MIT License — see [LICENSE](LICENSE).
