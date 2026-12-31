using System;
using System.Collections.Generic;
using System.Globalization;
using MultiplyFarmArtisanPrices.Rules;

namespace MultiplyFarmArtisanPrices.Models
{
    /// <summary>
    /// Serializable pricing settings shared across global <c>config.json</c>, optional per-save <c>SaveData</c>,
    /// and multiplayer host-to-farmhand sync (excludes local-only keybinds).
    /// </summary>
    public sealed class PricingSettings
    {
        public const float MinMultiplier = 0.25f;
        public const float MaxMultiplier = 10.0f;
        public const float MultiplierStep = 0.25f;

        public float PriceMultiplier { get; set; } = 2.0f;
        public bool UseCategoryMultipliers { get; set; } = false;
        public bool UseYearScaling { get; set; } = false;
        public float Year1Multiplier { get; set; } = 2.5f;
        public float Year2Multiplier { get; set; } = 1.75f;
        public float Year3PlusMultiplier { get; set; } = 1.0f;

        public bool IncludeCrops { get; set; } = true;
        public float CropsMultiplier { get; set; } = 2.0f;

        public bool IncludeAnimalProducts { get; set; } = true;
        public float AnimalProductsMultiplier { get; set; } = 2.0f;

        public bool IncludeArtisanGoods { get; set; } = true;
        public float ArtisanGoodsMultiplier { get; set; } = 2.0f;

        public bool IncludeForage { get; set; } = false;
        public float ForageMultiplier { get; set; } = 2.0f;

        public bool IncludeFishPondRoe { get; set; } = false;
        public float FishPondRoeMultiplier { get; set; } = 2.0f;

        public List<string> IncludeItemIds { get; set; } = new();
        public List<string> ExcludeItemIds { get; set; } = new();
        public Dictionary<string, float> ItemMultipliers { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        public PricingSettings Clone()
        {
            return new PricingSettings
            {
                PriceMultiplier = this.PriceMultiplier,
                UseCategoryMultipliers = this.UseCategoryMultipliers,
                UseYearScaling = this.UseYearScaling,
                Year1Multiplier = this.Year1Multiplier,
                Year2Multiplier = this.Year2Multiplier,
                Year3PlusMultiplier = this.Year3PlusMultiplier,
                IncludeCrops = this.IncludeCrops,
                CropsMultiplier = this.CropsMultiplier,
                IncludeAnimalProducts = this.IncludeAnimalProducts,
                AnimalProductsMultiplier = this.AnimalProductsMultiplier,
                IncludeArtisanGoods = this.IncludeArtisanGoods,
                ArtisanGoodsMultiplier = this.ArtisanGoodsMultiplier,
                IncludeForage = this.IncludeForage,
                ForageMultiplier = this.ForageMultiplier,
                IncludeFishPondRoe = this.IncludeFishPondRoe,
                FishPondRoeMultiplier = this.FishPondRoeMultiplier,
                IncludeItemIds = new List<string>(this.IncludeItemIds ?? new List<string>()),
                ExcludeItemIds = new List<string>(this.ExcludeItemIds ?? new List<string>()),
                ItemMultipliers = this.ItemMultipliers is not null
                    ? new Dictionary<string, float>(this.ItemMultipliers, StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
            };
        }

        public void Normalize()
        {
            if (this.UseYearScaling && this.UseCategoryMultipliers)
                this.UseCategoryMultipliers = false;

            this.PriceMultiplier = ClampMultiplier(this.PriceMultiplier);
            this.Year1Multiplier = ClampMultiplier(this.Year1Multiplier);
            this.Year2Multiplier = ClampMultiplier(this.Year2Multiplier);
            this.Year3PlusMultiplier = ClampMultiplier(this.Year3PlusMultiplier);
            this.CropsMultiplier = ClampMultiplier(this.CropsMultiplier);
            this.AnimalProductsMultiplier = ClampMultiplier(this.AnimalProductsMultiplier);
            this.ArtisanGoodsMultiplier = ClampMultiplier(this.ArtisanGoodsMultiplier);
            this.ForageMultiplier = ClampMultiplier(this.ForageMultiplier);
            this.FishPondRoeMultiplier = ClampMultiplier(this.FishPondRoeMultiplier);

            this.IncludeItemIds = ItemRuleMatcher.SanitizeRuleList(this.IncludeItemIds);
            this.ExcludeItemIds = ItemRuleMatcher.SanitizeRuleList(this.ExcludeItemIds);
            this.ItemMultipliers = ItemMultiplierMatcher.SanitizeMultiplierMap(this.ItemMultipliers);
        }

        public static PricingSettings FromModConfig(ModConfig config)
        {
            var settings = new PricingSettings
            {
                PriceMultiplier = config.PriceMultiplier,
                UseCategoryMultipliers = config.UseCategoryMultipliers,
                UseYearScaling = config.UseYearScaling,
                Year1Multiplier = config.Year1Multiplier,
                Year2Multiplier = config.Year2Multiplier,
                Year3PlusMultiplier = config.Year3PlusMultiplier,
                IncludeCrops = config.IncludeCrops,
                CropsMultiplier = config.CropsMultiplier,
                IncludeAnimalProducts = config.IncludeAnimalProducts,
                AnimalProductsMultiplier = config.AnimalProductsMultiplier,
                IncludeArtisanGoods = config.IncludeArtisanGoods,
                ArtisanGoodsMultiplier = config.ArtisanGoodsMultiplier,
                IncludeForage = config.IncludeForage,
                ForageMultiplier = config.ForageMultiplier,
                IncludeFishPondRoe = config.IncludeFishPondRoe,
                FishPondRoeMultiplier = config.FishPondRoeMultiplier,
                IncludeItemIds = new List<string>(config.IncludeItemIds ?? new List<string>()),
                ExcludeItemIds = new List<string>(config.ExcludeItemIds ?? new List<string>()),
                ItemMultipliers = config.ItemMultipliers is not null
                    ? new Dictionary<string, float>(config.ItemMultipliers, StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
            };
            settings.Normalize();
            return settings;
        }

        public void CopyToModConfig(ModConfig config)
        {
            this.Normalize();
            config.PriceMultiplier = this.PriceMultiplier;
            config.UseCategoryMultipliers = this.UseCategoryMultipliers;
            config.UseYearScaling = this.UseYearScaling;
            config.Year1Multiplier = this.Year1Multiplier;
            config.Year2Multiplier = this.Year2Multiplier;
            config.Year3PlusMultiplier = this.Year3PlusMultiplier;
            config.IncludeCrops = this.IncludeCrops;
            config.CropsMultiplier = this.CropsMultiplier;
            config.IncludeAnimalProducts = this.IncludeAnimalProducts;
            config.AnimalProductsMultiplier = this.AnimalProductsMultiplier;
            config.IncludeArtisanGoods = this.IncludeArtisanGoods;
            config.ArtisanGoodsMultiplier = this.ArtisanGoodsMultiplier;
            config.IncludeForage = this.IncludeForage;
            config.ForageMultiplier = this.ForageMultiplier;
            config.IncludeFishPondRoe = this.IncludeFishPondRoe;
            config.FishPondRoeMultiplier = this.FishPondRoeMultiplier;
            config.IncludeItemIds = new List<string>(this.IncludeItemIds);
            config.ExcludeItemIds = new List<string>(this.ExcludeItemIds);
            config.ItemMultipliers = new Dictionary<string, float>(this.ItemMultipliers, StringComparer.OrdinalIgnoreCase);
        }

        public static float ClampMultiplier(float value)
        {
            if (!float.IsFinite(value))
                return 1.0f;

            return Math.Clamp(value, MinMultiplier, MaxMultiplier);
        }

        public static string FormatMultiplier(float value)
        {
            return $"x{value.ToString("0.##", CultureInfo.InvariantCulture)}";
        }

        public static bool TryParseMultiplier(string raw, out float value)
        {
            string normalized = raw.Trim().TrimStart('x', 'X').Replace(',', '.');
            return float.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && float.IsFinite(value);
        }
    }
}
