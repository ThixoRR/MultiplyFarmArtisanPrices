namespace MultiplyFarmArtisanPrices
{
    public sealed class ModConfig
    {
        /// <summary>Multiplier applied to the final sell price (between 1.0 and 5.0).</summary>
        public float PriceMultiplier { get; set; } = 2.0f;

        /// <summary>Includes vegetables, fruits, and flowers.</summary>
        public bool IncludeCrops { get; set; } = true;

        /// <summary>Includes eggs, milk, wool, duck feathers, rabbit's feet, and truffles.</summary>
        public bool IncludeAnimalProducts { get; set; } = true;

        /// <summary>Includes artisan goods (wine, cheese, mayonnaise, jelly, honey, cloth, oils) and syrups.</summary>
        public bool IncludeArtisanGoods { get; set; } = true;
    }
}
