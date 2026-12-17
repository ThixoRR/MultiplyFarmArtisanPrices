using System.Collections.Generic;
using StardewModdingAPI.Utilities;

namespace MultiplyFarmArtisanPrices
{
    public sealed class ModConfig
    {
        /// <summary>Global multiplier applied when <see cref="UseCategoryMultipliers"/> is false (between 0.25 and 10.0).</summary>
        public float PriceMultiplier { get; set; } = 2.0f;

        /// <summary>When true, each enabled category uses its own multiplier instead of <see cref="PriceMultiplier"/>.</summary>
        public bool UseCategoryMultipliers { get; set; } = false;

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

        /// <summary>Hotkey to include the currently held item (multiply its sell price).</summary>
        public KeybindList IncludeHeldItemKey { get; set; } = KeybindList.Parse("Add");

        /// <summary>Hotkey to exclude the currently held item (keep its vanilla sell price).</summary>
        public KeybindList ExcludeHeldItemKey { get; set; } = KeybindList.Parse("OemMinus");

        /// <summary>Hotkey to clear all custom <see cref="IncludeItemIds"/> and <see cref="ExcludeItemIds"/> rules.</summary>
        public KeybindList ClearRulesKey { get; set; } = KeybindList.Parse("LeftAlt + Delete");

        /// <summary>
        /// Optional rules for items to always multiply (even if outside enabled categories).
        /// Supports QualifiedItemId (e.g. "(O)812"), ItemId (e.g. "812"), exact item name, or context tag prefixed with "tag:" (e.g. "tag:forage_item").
        /// </summary>
        public List<string> IncludeItemIds { get; set; } = new();

        /// <summary>
        /// Optional rules for items to never multiply (takes priority over categories and <see cref="IncludeItemIds"/>).
        /// Supports QualifiedItemId (e.g. "(O)348"), ItemId (e.g. "348"), exact item name (e.g. "Starfruit Wine"), or context tag prefixed with "tag:".
        /// </summary>
        public List<string> ExcludeItemIds { get; set; } = new();
    }
}
