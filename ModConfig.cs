using System;
using System.Collections.Generic;
using StardewModdingAPI.Utilities;

namespace MultiplyFarmArtisanPrices
{
    public sealed class ModConfig
    {
        /// <summary>
        /// Global multiplier applied when both <see cref="UseYearScaling"/> and <see cref="UseCategoryMultipliers"/> are false (between 0.25 and 10.0).
        /// Also used in per-category mode for whitelisted items outside enabled categories.
        /// </summary>
        public float PriceMultiplier { get; set; } = 2.0f;

        /// <summary>When true (and <see cref="UseYearScaling"/> is false), each enabled category uses its own multiplier instead of <see cref="PriceMultiplier"/>.</summary>
        public bool UseCategoryMultipliers { get; set; } = false;

        /// <summary>When true, uses year-based multipliers (<see cref="Year1Multiplier"/>, <see cref="Year2Multiplier"/>, <see cref="Year3PlusMultiplier"/>) instead of global/per-category multipliers.</summary>
        public bool UseYearScaling { get; set; } = false;

        /// <summary>Multiplier used during Year 1 when <see cref="UseYearScaling"/> is true (between 0.25 and 10.0).</summary>
        public float Year1Multiplier { get; set; } = 2.5f;

        /// <summary>Multiplier used during Year 2 when <see cref="UseYearScaling"/> is true (between 0.25 and 10.0).</summary>
        public float Year2Multiplier { get; set; } = 1.75f;

        /// <summary>Multiplier used during Year 3 and beyond when <see cref="UseYearScaling"/> is true (between 0.25 and 10.0).</summary>
        public float Year3PlusMultiplier { get; set; } = 1.0f;

        /// <summary>Includes vegetables, fruits, flowers, Sweet Gem Berry, and Coffee Bean.</summary>
        public bool IncludeCrops { get; set; } = true;

        /// <summary>Multiplier for crops when <see cref="UseCategoryMultipliers"/> is true (between 0.25 and 10.0).</summary>
        public float CropsMultiplier { get; set; } = 2.0f;

        /// <summary>Includes eggs (including Dinosaur Egg), milk, wool, duck feathers, rabbit's feet, meat, and truffles.</summary>
        public bool IncludeAnimalProducts { get; set; } = true;

        /// <summary>Multiplier for animal products when <see cref="UseCategoryMultipliers"/> is true (between 0.25 and 10.0).</summary>
        public float AnimalProductsMultiplier { get; set; } = 2.0f;

        /// <summary>Includes artisan goods (wine, cheese, mayonnaise, jelly, honey, cloth, oils, smoked fish, dried goods) and syrups.</summary>
        public bool IncludeArtisanGoods { get; set; } = true;

        /// <summary>Multiplier for artisan goods and syrups when <see cref="UseCategoryMultipliers"/> is true (between 0.25 and 10.0).</summary>
        public float ArtisanGoodsMultiplier { get; set; } = 2.0f;

        /// <summary>Optional: includes wild forage and mushrooms (Mushroom Logs, farm cave mushrooms, seasonal forage).</summary>
        public bool IncludeForage { get; set; } = false;

        /// <summary>Multiplier for forage and mushrooms when <see cref="UseCategoryMultipliers"/> is true (between 0.25 and 10.0).</summary>
        public float ForageMultiplier { get; set; } = 2.0f;

        /// <summary>Optional: includes raw Fish Pond outputs (Roe and Squid Ink; Aged Roe and Caviar are already in Artisan Goods).</summary>
        public bool IncludeFishPondRoe { get; set; } = false;

        /// <summary>Multiplier for Fish Pond roe and squid ink when <see cref="UseCategoryMultipliers"/> is true (between 0.25 and 10.0).</summary>
        public float FishPondRoeMultiplier { get; set; } = 2.0f;

        /// <summary>Hotkey to include the currently held item (multiply its sell price).</summary>
        public KeybindList IncludeHeldItemKey { get; set; } = KeybindList.Parse("Add");

        /// <summary>Hotkey to exclude the currently held item (keep its vanilla sell price).</summary>
        public KeybindList ExcludeHeldItemKey { get; set; } = KeybindList.Parse("OemMinus");

        /// <summary>Hotkey to clear all custom <see cref="IncludeItemIds"/>, <see cref="ExcludeItemIds"/>, and <see cref="ItemMultipliers"/> rules.</summary>
        public KeybindList ClearRulesKey { get; set; } = KeybindList.Parse("LeftAlt + Delete");

        /// <summary>Optional hotkey to inspect the currently held item's vanilla vs. final sell price on the HUD (unbound by default; works for farmhands too).</summary>
        public KeybindList InspectHeldItemKey { get; set; } = new();

        /// <summary>
        /// Optional rules for items to always multiply (even if outside enabled categories).
        /// Supports QualifiedItemId (e.g. "(O)812"), flavored ID (e.g. "(O)348/268" for Starfruit Wine), ItemId (e.g. "812"), exact item name, or context tag prefixed with "tag:" (e.g. "tag:forage_item").
        /// Strictly more specific include rules (e.g. exact item or flavored ID) override broader exclude rules (e.g. tag or base ID).
        /// </summary>
        public List<string> IncludeItemIds { get; set; } = new();

        /// <summary>
        /// Optional rules for items to never multiply (takes priority over categories and over include/custom multiplier rules of equal or lower specificity).
        /// Supports QualifiedItemId (e.g. "(O)348"), flavored ID (e.g. "(O)348/268"), ItemId (e.g. "348"), exact item name (e.g. "Starfruit Wine"), or context tag prefixed with "tag:".
        /// </summary>
        public List<string> ExcludeItemIds { get; set; } = new();

        /// <summary>
        /// Optional per-item custom multipliers (0.25 to 10.0) that override category, global, whitelist, and year-scaling multipliers.
        /// Supports QualifiedItemId, flavored ID (e.g. "(O)348/268": 1.25), ItemId, exact item name (e.g. "Ancient Fruit Wine": 1.0), or context tag ("tag:forage_item": 1.5).
        /// </summary>
        public Dictionary<string, float> ItemMultipliers { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        public void EnsureKeybindsInitialized()
        {
            this.IncludeHeldItemKey ??= KeybindList.Parse("Add");
            this.ExcludeHeldItemKey ??= KeybindList.Parse("OemMinus");
            this.ClearRulesKey ??= KeybindList.Parse("LeftAlt + Delete");
            this.InspectHeldItemKey ??= new KeybindList();
        }
    }
}
