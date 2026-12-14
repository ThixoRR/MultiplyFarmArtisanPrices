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
    }
}
