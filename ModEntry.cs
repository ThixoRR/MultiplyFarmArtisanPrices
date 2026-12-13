using System;
using HarmonyLib;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using SObject = StardewValley.Object;

namespace MultiplyFarmArtisanPrices
{
    public sealed class ModEntry : Mod
    {
        private const float MinMultiplier = 1.0f;
        private const float MaxMultiplier = 5.0f;

        private static ModConfig Config = new();
        private static IMonitor? ModMonitor;

        public override void Entry(IModHelper helper)
        {
            ModMonitor = this.Monitor;
            Config = helper.ReadConfig<ModConfig>();
            Config.PriceMultiplier = Math.Clamp(Config.PriceMultiplier, MinMultiplier, MaxMultiplier);

            var harmony = new Harmony(this.ModManifest.UniqueID);
            harmony.Patch(
                original: AccessTools.Method(typeof(SObject), nameof(SObject.sellToStorePrice)),
                postfix: new HarmonyMethod(typeof(ModEntry), nameof(SellToStorePrice_Postfix))
            );

            helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;

            this.Monitor.Log(
                $"Active with multiplier x{Config.PriceMultiplier:0.##} (Crops: {Config.IncludeCrops}, Animal: {Config.IncludeAnimalProducts}, Artisan: {Config.IncludeArtisanGoods}).",
                LogLevel.Info
            );
        }

        private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
        {
            var configMenu = this.Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
            if (configMenu is null)
                return;

            configMenu.Register(
                mod: this.ModManifest,
                reset: () => Config = new ModConfig(),
                save: () =>
                {
                    Config.PriceMultiplier = Math.Clamp(Config.PriceMultiplier, MinMultiplier, MaxMultiplier);
                    this.Helper.WriteConfig(Config);
                }
            );

            configMenu.AddNumberOption(
                mod: this.ModManifest,
                name: () => this.Helper.Translation.Get("config.multiplier.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.multiplier.tooltip").ToString(),
                getValue: () => Config.PriceMultiplier,
                setValue: value => Config.PriceMultiplier = Math.Clamp(value, MinMultiplier, MaxMultiplier),
                min: MinMultiplier,
                max: MaxMultiplier,
                interval: 0.25f,
                formatValue: value => $"x{value:0.##}"
            );

            configMenu.AddBoolOption(
                mod: this.ModManifest,
                name: () => this.Helper.Translation.Get("config.crops.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.crops.tooltip").ToString(),
                getValue: () => Config.IncludeCrops,
                setValue: value => Config.IncludeCrops = value
            );

            configMenu.AddBoolOption(
                mod: this.ModManifest,
                name: () => this.Helper.Translation.Get("config.animal.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.animal.tooltip").ToString(),
                getValue: () => Config.IncludeAnimalProducts,
                setValue: value => Config.IncludeAnimalProducts = value
            );

            configMenu.AddBoolOption(
                mod: this.ModManifest,
                name: () => this.Helper.Translation.Get("config.artisan.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.artisan.tooltip").ToString(),
                getValue: () => Config.IncludeArtisanGoods,
                setValue: value => Config.IncludeArtisanGoods = value
            );
        }

        private static void SellToStorePrice_Postfix(SObject __instance, ref int __result)
        {
            try
            {
                if (__result <= 0 || __instance is null || Config.PriceMultiplier <= 0f)
                    return;

                if (!ShouldMultiply(__instance))
                    return;

                __result = (int)Math.Round(__result * Config.PriceMultiplier, MidpointRounding.AwayFromZero);
            }
            catch (Exception ex)
            {
                ModMonitor?.LogOnce($"Error calculating sell price for '{__instance?.Name}': {ex}", LogLevel.Error);
            }
        }

        private static bool ShouldMultiply(SObject item)
        {
            int cat = item.Category;

            if (Config.IncludeCrops && (
                cat == SObject.VegetableCategory ||
                cat == SObject.FruitsCategory ||
                cat == SObject.flowersCategory))
            {
                return true;
            }

            if (Config.IncludeAnimalProducts && (
                cat == SObject.EggCategory ||
                cat == SObject.MilkCategory ||
                cat == SObject.sellAtPierresAndMarnies ||
                cat == SObject.meatCategory))
            {
                return true;
            }

            if (Config.IncludeArtisanGoods && (
                cat == SObject.artisanGoodsCategory ||
                cat == SObject.syrupCategory))
            {
                return true;
            }

            return false;
        }
    }
}
