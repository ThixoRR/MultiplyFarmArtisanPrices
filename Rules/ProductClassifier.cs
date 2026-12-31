using MultiplyFarmArtisanPrices.Models;
using SObject = StardewValley.Object;

namespace MultiplyFarmArtisanPrices.Rules
{
    /// <summary>Classifies Stardew Valley 1.6 objects into the mod's farm &amp; artisan product groups.</summary>
    internal static class ProductClassifier
    {
        // Vanilla farm/animal/pond items whose internal Category does not match standard crop/animal/artisan categories.
        private const string SweetGemBerryId = "(O)417";
        private const string CoffeeBeanId = "(O)433";
        private const string TruffleId = "(O)430";
        private const string DinosaurEggId = "(O)107";
        private const string RoeId = "(O)812";
        private const string SquidInkId = "(O)814";

        public static ProductGroup GetProductGroup(SObject item)
        {
            int cat = item.Category;
            string qualifiedId = item.QualifiedItemId;

            if (cat == SObject.VegetableCategory ||
                cat == SObject.FruitsCategory ||
                cat == SObject.flowersCategory ||
                qualifiedId == SweetGemBerryId ||
                qualifiedId == CoffeeBeanId)
            {
                return ProductGroup.Crops;
            }

            if (cat == SObject.EggCategory ||
                cat == SObject.MilkCategory ||
                cat == SObject.sellAtPierresAndMarnies ||
                cat == SObject.meatCategory ||
                qualifiedId == TruffleId ||
                qualifiedId == DinosaurEggId)
            {
                return ProductGroup.AnimalProducts;
            }

            if (cat == SObject.artisanGoodsCategory ||
                cat == SObject.syrupCategory)
            {
                return ProductGroup.ArtisanGoods;
            }

            if (cat == SObject.GreensCategory)
            {
                return ProductGroup.Forage;
            }

            if (qualifiedId == RoeId || qualifiedId == SquidInkId)
            {
                return ProductGroup.FishPondRoe;
            }

            return ProductGroup.None;
        }
    }
}
