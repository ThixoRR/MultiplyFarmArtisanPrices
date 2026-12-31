using System;
using System.Linq;
using MultiplyFarmArtisanPrices.Models;
using MultiplyFarmArtisanPrices.Patches;
using MultiplyFarmArtisanPrices.Rules;
using StardewModdingAPI;
using StardewValley;
using SObject = StardewValley.Object;

namespace MultiplyFarmArtisanPrices.Services
{
    /// <summary>Evaluates effective sell-price multipliers and inspects individual Stardew objects.</summary>
    internal sealed class PriceCalculatorService
    {
        private readonly PriceConfigManager ConfigManager;

        public PriceCalculatorService(PriceConfigManager configManager)
        {
            this.ConfigManager = configManager;
        }

        public PriceEvaluation Evaluate(SObject item)
        {
            PricingSettings settings = this.ConfigManager.ActiveSettings;
            ProductGroup group = ProductClassifier.GetProductGroup(item);
            bool categoryEnabled = IsCategoryEnabled(settings, group);

            RuleSpecificity excludeSpec = this.ConfigManager.ActiveExcludeMatcher.GetMatchSpecificity(item);
            RuleSpecificity customSpec = this.ConfigManager.ActiveMultiplierMatcher.TryGetMultiplier(item, out float customMult);
            RuleSpecificity includeSpec = this.ConfigManager.ActiveIncludeMatcher.GetMatchSpecificity(item);

            if (excludeSpec != RuleSpecificity.None)
            {
                // A strictly more specific include or custom-multiplier rule overrides a broader exclude rule (e.g. tag or base ID).
                // At equal or higher specificity, ExcludeItemIds always wins.
                RuleSpecificity strongestPositive = customSpec >= includeSpec ? customSpec : includeSpec;
                if (strongestPositive <= excludeSpec)
                    return new PriceEvaluation(group, MatchReason.Excluded, null);
            }

            if (customSpec != RuleSpecificity.None && customSpec >= includeSpec)
                return new PriceEvaluation(group, MatchReason.CustomMultiplier, customMult);

            if (categoryEnabled)
            {
                MatchReason reason = excludeSpec != RuleSpecificity.None ? MatchReason.Whitelist : MatchReason.Category;
                return new PriceEvaluation(group, reason, ResolveMultiplier(settings, group, categoryEnabled: true));
            }

            if (includeSpec != RuleSpecificity.None)
                return new PriceEvaluation(group, MatchReason.Whitelist, ResolveMultiplier(settings, group, categoryEnabled: false));

            return new PriceEvaluation(group, MatchReason.None, null);
        }

        public int GetVanillaSellPrice(SObject item)
        {
            return SellPricePatch.RunWithoutPatch(() => item.sellToStorePrice());
        }

        public ItemInspectionResult Inspect(SObject item)
        {
            PriceEvaluation eval = this.Evaluate(item);
            int vanillaPrice = this.GetVanillaSellPrice(item);
            int finalPrice = item.sellToStorePrice();
            string? preservedId = ItemRuleMatcher.GetPreservedItemId(item);
            string? flavoredRule = preservedId is not null ? ItemRuleMatcher.GetHeldItemRule(item) : null;
            string[] tags = item.GetContextTags().OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToArray();

            return new ItemInspectionResult(
                DisplayName: item.DisplayName,
                InternalName: item.Name,
                QualifiedItemId: item.QualifiedItemId,
                ItemId: item.ItemId,
                FlavoredRule: flavoredRule,
                Category: item.Category,
                Group: eval.Group,
                Reason: eval.Reason,
                Multiplier: eval.Multiplier,
                VanillaPrice: vanillaPrice,
                FinalPrice: finalPrice,
                ContextTags: tags
            );
        }

        public static int GetCurrentGameYear()
        {
            return Context.IsWorldReady ? Math.Max(1, Game1.year) : 1;
        }

        public static float GetYearMultiplier(PricingSettings settings, int year)
        {
            return year switch
            {
                <= 1 => settings.Year1Multiplier,
                2 => settings.Year2Multiplier,
                _ => settings.Year3PlusMultiplier
            };
        }

        private static bool IsCategoryEnabled(PricingSettings settings, ProductGroup group)
        {
            return group switch
            {
                ProductGroup.Crops => settings.IncludeCrops,
                ProductGroup.AnimalProducts => settings.IncludeAnimalProducts,
                ProductGroup.ArtisanGoods => settings.IncludeArtisanGoods,
                ProductGroup.Forage => settings.IncludeForage,
                ProductGroup.FishPondRoe => settings.IncludeFishPondRoe,
                _ => false
            };
        }

        private static float ResolveMultiplier(PricingSettings settings, ProductGroup group, bool categoryEnabled)
        {
            if (settings.UseYearScaling)
                return GetYearMultiplier(settings, GetCurrentGameYear());

            if (!settings.UseCategoryMultipliers || !categoryEnabled)
                return settings.PriceMultiplier;

            return group switch
            {
                ProductGroup.Crops => settings.CropsMultiplier,
                ProductGroup.AnimalProducts => settings.AnimalProductsMultiplier,
                ProductGroup.ArtisanGoods => settings.ArtisanGoodsMultiplier,
                ProductGroup.Forage => settings.ForageMultiplier,
                ProductGroup.FishPondRoe => settings.FishPondRoeMultiplier,
                _ => settings.PriceMultiplier
            };
        }
    }
}
