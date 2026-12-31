namespace MultiplyFarmArtisanPrices.Models
{
    public enum ProductGroup
    {
        None,
        Crops,
        AnimalProducts,
        ArtisanGoods,
        Forage,
        FishPondRoe
    }

    public enum MatchReason
    {
        None,
        Category,
        Whitelist,
        CustomMultiplier,
        Excluded
    }

    public enum RuleSpecificity
    {
        None = 0,
        Tag = 1,
        BaseId = 2,
        Exact = 3,
        FlavoredId = 4
    }

    public readonly record struct PriceEvaluation(
        ProductGroup Group,
        MatchReason Reason,
        float? Multiplier
    );

    public readonly record struct ItemInspectionResult(
        string DisplayName,
        string InternalName,
        string QualifiedItemId,
        string ItemId,
        string? FlavoredRule,
        int Category,
        ProductGroup Group,
        MatchReason Reason,
        float? Multiplier,
        int VanillaPrice,
        int FinalPrice,
        string[] ContextTags
    );
}
