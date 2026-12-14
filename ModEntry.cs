using System;
using System.Globalization;
using HarmonyLib;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using SObject = StardewValley.Object;

namespace MultiplyFarmArtisanPrices
{
    public sealed class ModEntry : Mod
    {
        private const float MinMultiplier = 0.25f;
        private const float MaxMultiplier = 10.0f;
        private const float MultiplierStep = 0.25f;

        private const string UseCategoryMultipliersFieldId = "UseCategoryMultipliers";
        private const string IncludeCropsFieldId = "IncludeCrops";
        private const string IncludeAnimalProductsFieldId = "IncludeAnimalProducts";
        private const string IncludeArtisanGoodsFieldId = "IncludeArtisanGoods";

        // Vanilla farm/animal items whose internal Category does not match standard crop/animal categories.
        private const string SweetGemBerryId = "(O)417";
        private const string CoffeeBeanId = "(O)433";
        private const string TruffleId = "(O)430";
        private const string DinosaurEggId = "(O)107";

        private static ModConfig Config = new();
        private static IMonitor? ModMonitor;

        [ThreadStatic]
        private static bool BypassPricePatch;

        // Live draft toggle state used inside GMCM to enable/lock sliders immediately before saving.
        private bool DraftUseCategoryMultipliers;
        private bool DraftIncludeCrops;
        private bool DraftIncludeAnimalProducts;
        private bool DraftIncludeArtisanGoods;

        private enum ProductGroup
        {
            None,
            Crops,
            AnimalProducts,
            ArtisanGoods
        }

        public override void Entry(IModHelper helper)
        {
            ModMonitor = this.Monitor;
            Config = helper.ReadConfig<ModConfig>();
            ClampConfig(Config);

            var targetMethod = AccessTools.Method(
                typeof(SObject),
                nameof(SObject.sellToStorePrice),
                new[] { typeof(long) }
            );

            if (targetMethod is null)
            {
                this.Monitor.Log(
                    "Could not find StardewValley.Object.sellToStorePrice(long). Price multiplier will not be active.",
                    LogLevel.Error
                );
                return;
            }

            var harmony = new Harmony(this.ModManifest.UniqueID);
            harmony.Patch(
                original: targetMethod,
                postfix: new HarmonyMethod(typeof(ModEntry), nameof(SellToStorePrice_Postfix))
            );

            helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;

            helper.ConsoleCommands.Add(
                "mfap_status",
                "Shows the current Multiply Farm & Artisan Prices configuration.",
                this.OnStatusCommand
            );
            helper.ConsoleCommands.Add(
                "mfap_inspect",
                "Inspects the currently held item and shows whether and how its sell price is multiplied.",
                this.OnInspectCommand
            );
            helper.ConsoleCommands.Add(
                "mfap_set",
                "Updates multipliers. Usage: mfap_set <value> | mfap_set <crops|animal|artisan> <value> | mfap_set global",
                this.OnSetCommand
            );

            this.LogCurrentStatus(LogLevel.Info);
        }

        private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
        {
            var configMenu = this.Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
            if (configMenu is null)
                return;

            this.SyncDraftTogglesFromConfig();

            var globalSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => Config.PriceMultiplier,
                setSavedValue: value => Config.PriceMultiplier = ClampMultiplier(value),
                isEnabled: () => !this.DraftUseCategoryMultipliers,
                formatValue: FormatMultiplier,
                min: MinMultiplier,
                max: MaxMultiplier,
                step: MultiplierStep
            );

            var cropsSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => Config.CropsMultiplier,
                setSavedValue: value => Config.CropsMultiplier = ClampMultiplier(value),
                isEnabled: () => this.DraftUseCategoryMultipliers && this.DraftIncludeCrops,
                formatValue: FormatMultiplier,
                min: MinMultiplier,
                max: MaxMultiplier,
                step: MultiplierStep
            );

            var animalSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => Config.AnimalProductsMultiplier,
                setSavedValue: value => Config.AnimalProductsMultiplier = ClampMultiplier(value),
                isEnabled: () => this.DraftUseCategoryMultipliers && this.DraftIncludeAnimalProducts,
                formatValue: FormatMultiplier,
                min: MinMultiplier,
                max: MaxMultiplier,
                step: MultiplierStep
            );

            var artisanSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => Config.ArtisanGoodsMultiplier,
                setSavedValue: value => Config.ArtisanGoodsMultiplier = ClampMultiplier(value),
                isEnabled: () => this.DraftUseCategoryMultipliers && this.DraftIncludeArtisanGoods,
                formatValue: FormatMultiplier,
                min: MinMultiplier,
                max: MaxMultiplier,
                step: MultiplierStep
            );

            configMenu.Register(
                mod: this.ModManifest,
                reset: () =>
                {
                    Config = new ModConfig();
                    this.SyncDraftTogglesFromConfig();
                },
                save: () =>
                {
                    ClampConfig(Config);
                    this.Helper.WriteConfig(Config);
                }
            );

            configMenu.OnFieldChanged(
                mod: this.ModManifest,
                onChange: (fieldId, newValue) =>
                {
                    if (newValue is not bool boolValue)
                        return;

                    switch (fieldId)
                    {
                        case UseCategoryMultipliersFieldId:
                            this.DraftUseCategoryMultipliers = boolValue;
                            break;
                        case IncludeCropsFieldId:
                            this.DraftIncludeCrops = boolValue;
                            break;
                        case IncludeAnimalProductsFieldId:
                            this.DraftIncludeAnimalProducts = boolValue;
                            break;
                        case IncludeArtisanGoodsFieldId:
                            this.DraftIncludeArtisanGoods = boolValue;
                            break;
                    }
                }
            );

            configMenu.AddSectionTitle(
                mod: this.ModManifest,
                text: () => this.Helper.Translation.Get("config.section.general").ToString()
            );

            this.RegisterConditionalSlider(
                configMenu,
                globalSlider,
                name: () => this.Helper.Translation.Get("config.multiplier.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.multiplier.tooltip").ToString(),
                onMenuOpenedExtra: this.SyncDraftTogglesFromConfig
            );

            configMenu.AddBoolOption(
                mod: this.ModManifest,
                name: () => this.Helper.Translation.Get("config.useCategoryMultipliers.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.useCategoryMultipliers.tooltip").ToString(),
                getValue: () => Config.UseCategoryMultipliers,
                setValue: value => Config.UseCategoryMultipliers = value,
                fieldId: UseCategoryMultipliersFieldId
            );

            configMenu.AddSectionTitle(
                mod: this.ModManifest,
                text: () => this.Helper.Translation.Get("config.section.categories").ToString()
            );

            configMenu.AddBoolOption(
                mod: this.ModManifest,
                name: () => this.Helper.Translation.Get("config.crops.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.crops.tooltip").ToString(),
                getValue: () => Config.IncludeCrops,
                setValue: value => Config.IncludeCrops = value,
                fieldId: IncludeCropsFieldId
            );

            this.RegisterConditionalSlider(
                configMenu,
                cropsSlider,
                name: () => this.Helper.Translation.Get("config.cropsMultiplier.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.cropsMultiplier.tooltip").ToString()
            );

            configMenu.AddBoolOption(
                mod: this.ModManifest,
                name: () => this.Helper.Translation.Get("config.animal.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.animal.tooltip").ToString(),
                getValue: () => Config.IncludeAnimalProducts,
                setValue: value => Config.IncludeAnimalProducts = value,
                fieldId: IncludeAnimalProductsFieldId
            );

            this.RegisterConditionalSlider(
                configMenu,
                animalSlider,
                name: () => this.Helper.Translation.Get("config.animalMultiplier.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.animalMultiplier.tooltip").ToString()
            );

            configMenu.AddBoolOption(
                mod: this.ModManifest,
                name: () => this.Helper.Translation.Get("config.artisan.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.artisan.tooltip").ToString(),
                getValue: () => Config.IncludeArtisanGoods,
                setValue: value => Config.IncludeArtisanGoods = value,
                fieldId: IncludeArtisanGoodsFieldId
            );

            this.RegisterConditionalSlider(
                configMenu,
                artisanSlider,
                name: () => this.Helper.Translation.Get("config.artisanMultiplier.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.artisanMultiplier.tooltip").ToString()
            );
        }

        private void RegisterConditionalSlider(
            IGenericModConfigMenuApi configMenu,
            ConditionalMultiplierSlider slider,
            Func<string> name,
            Func<string> tooltip,
            Action? onMenuOpenedExtra = null
        )
        {
            configMenu.AddComplexOption(
                mod: this.ModManifest,
                name: name,
                tooltip: tooltip,
                draw: slider.Draw,
                beforeMenuOpened: () =>
                {
                    onMenuOpenedExtra?.Invoke();
                    slider.OnMenuOpened();
                },
                beforeSave: slider.OnBeforeSave,
                afterReset: slider.OnAfterReset,
                beforeMenuClosed: slider.OnMenuClosed
            );
        }

        private void SyncDraftTogglesFromConfig()
        {
            this.DraftUseCategoryMultipliers = Config.UseCategoryMultipliers;
            this.DraftIncludeCrops = Config.IncludeCrops;
            this.DraftIncludeAnimalProducts = Config.IncludeAnimalProducts;
            this.DraftIncludeArtisanGoods = Config.IncludeArtisanGoods;
        }

        private void OnStatusCommand(string command, string[] args)
        {
            this.LogCurrentStatus(LogLevel.Info);
        }

        private void OnInspectCommand(string command, string[] args)
        {
            if (!Context.IsWorldReady)
            {
                this.Monitor.Log("Load a save first to inspect your currently held item.", LogLevel.Warn);
                return;
            }

            SObject? held = Game1.player?.ActiveObject;
            if (held is null)
            {
                this.Monitor.Log("Hold an object in your active hotbar slot and run 'mfap_inspect' again.", LogLevel.Info);
                return;
            }

            float? multiplier = GetEffectiveMultiplier(held, out ProductGroup group);

            int vanillaPrice;
            try
            {
                BypassPricePatch = true;
                vanillaPrice = held.sellToStorePrice();
            }
            finally
            {
                BypassPricePatch = false;
            }

            int finalPrice = held.sellToStorePrice();
            string multiplierText = multiplier is not null ? FormatMultiplier(multiplier.Value) : "none (not affected)";

            this.Monitor.Log(
                $"Item: {held.DisplayName} ({held.Name}) | ID: {held.QualifiedItemId} | Category: {held.Category} | " +
                $"Group: {group} | Effective multiplier: {multiplierText} | Vanilla sell price: {vanillaPrice}g -> Final: {finalPrice}g",
                LogLevel.Info
            );
        }

        private void OnSetCommand(string command, string[] args)
        {
            if (args.Length == 1 && args[0].Equals("global", StringComparison.OrdinalIgnoreCase))
            {
                Config.UseCategoryMultipliers = false;
                this.Helper.WriteConfig(Config);
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            if (args.Length == 1 && TryParseMultiplier(args[0], out float globalValue))
            {
                Config.PriceMultiplier = ClampMultiplier(globalValue);
                Config.UseCategoryMultipliers = false;
                this.Helper.WriteConfig(Config);
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            if (args.Length == 2 && TryParseMultiplier(args[1], out float categoryValue))
            {
                float clamped = ClampMultiplier(categoryValue);
                switch (args[0].ToLowerInvariant())
                {
                    case "crops":
                        Config.CropsMultiplier = clamped;
                        break;
                    case "animal":
                    case "animals":
                        Config.AnimalProductsMultiplier = clamped;
                        break;
                    case "artisan":
                        Config.ArtisanGoodsMultiplier = clamped;
                        break;
                    default:
                        this.Monitor.Log("Unknown category. Use 'crops', 'animal', or 'artisan'.", LogLevel.Warn);
                        return;
                }

                Config.UseCategoryMultipliers = true;
                this.Helper.WriteConfig(Config);
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            this.Monitor.Log(
                $"Usage: mfap_set <{MinMultiplier:0.##}-{MaxMultiplier:0.##}> | mfap_set <crops|animal|artisan> <{MinMultiplier:0.##}-{MaxMultiplier:0.##}> | mfap_set global",
                LogLevel.Info
            );
        }

        private void LogCurrentStatus(LogLevel level)
        {
            if (Config.UseCategoryMultipliers)
            {
                this.Monitor.Log(
                    $"Active (per-category mode) — Crops: {(Config.IncludeCrops ? FormatMultiplier(Config.CropsMultiplier) : "off")}, " +
                    $"Animal: {(Config.IncludeAnimalProducts ? FormatMultiplier(Config.AnimalProductsMultiplier) : "off")}, " +
                    $"Artisan: {(Config.IncludeArtisanGoods ? FormatMultiplier(Config.ArtisanGoodsMultiplier) : "off")}.",
                    level
                );
            }
            else
            {
                this.Monitor.Log(
                    $"Active (global mode) — Multiplier: {FormatMultiplier(Config.PriceMultiplier)} " +
                    $"(Crops: {Config.IncludeCrops}, Animal: {Config.IncludeAnimalProducts}, Artisan: {Config.IncludeArtisanGoods}).",
                    level
                );
            }
        }

        private static void SellToStorePrice_Postfix(SObject __instance, ref int __result)
        {
            try
            {
                if (BypassPricePatch || __result <= 0 || __instance is null)
                    return;

                float? multiplier = GetEffectiveMultiplier(__instance, out _);
                if (multiplier is null || multiplier.Value <= 0f || Math.Abs(multiplier.Value - 1.0f) < 0.0001f)
                    return;

                double scaled = Math.Round(__result * (double)multiplier.Value, MidpointRounding.AwayFromZero);
                __result = (int)Math.Clamp(scaled, 1d, int.MaxValue);
            }
            catch (Exception ex)
            {
                ModMonitor?.LogOnce($"Error calculating sell price for '{__instance?.Name}': {ex}", LogLevel.Error);
            }
        }

        private static float? GetEffectiveMultiplier(SObject item, out ProductGroup group)
        {
            group = GetProductGroup(item);

            return group switch
            {
                ProductGroup.Crops when Config.IncludeCrops
                    => Config.UseCategoryMultipliers ? Config.CropsMultiplier : Config.PriceMultiplier,
                ProductGroup.AnimalProducts when Config.IncludeAnimalProducts
                    => Config.UseCategoryMultipliers ? Config.AnimalProductsMultiplier : Config.PriceMultiplier,
                ProductGroup.ArtisanGoods when Config.IncludeArtisanGoods
                    => Config.UseCategoryMultipliers ? Config.ArtisanGoodsMultiplier : Config.PriceMultiplier,
                _ => null
            };
        }

        private static ProductGroup GetProductGroup(SObject item)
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

            return ProductGroup.None;
        }

        private static void ClampConfig(ModConfig config)
        {
            config.PriceMultiplier = ClampMultiplier(config.PriceMultiplier);
            config.CropsMultiplier = ClampMultiplier(config.CropsMultiplier);
            config.AnimalProductsMultiplier = ClampMultiplier(config.AnimalProductsMultiplier);
            config.ArtisanGoodsMultiplier = ClampMultiplier(config.ArtisanGoodsMultiplier);
        }

        private static float ClampMultiplier(float value)
        {
            return Math.Clamp(value, MinMultiplier, MaxMultiplier);
        }

        private static string FormatMultiplier(float value)
        {
            return $"x{value.ToString("0.##", CultureInfo.InvariantCulture)}";
        }

        private static bool TryParseMultiplier(string raw, out float value)
        {
            string normalized = raw.Trim().TrimStart('x', 'X').Replace(',', '.');
            return float.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && float.IsFinite(value);
        }
    }
}
