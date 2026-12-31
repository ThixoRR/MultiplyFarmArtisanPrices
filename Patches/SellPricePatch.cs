using System;
using HarmonyLib;
using MultiplyFarmArtisanPrices.Models;
using MultiplyFarmArtisanPrices.Services;
using StardewModdingAPI;
using SObject = StardewValley.Object;

namespace MultiplyFarmArtisanPrices.Patches
{
    /// <summary>Harmony postfix on <see cref="SObject.sellToStorePrice(long)"/> that scales sell prices while leaving buy prices untouched.</summary>
    internal static class SellPricePatch
    {
        private static PriceCalculatorService? Calculator;
        private static IMonitor? Monitor;

        [ThreadStatic]
        private static bool BypassPricePatch;

        public static bool Apply(string uniqueId, PriceCalculatorService calculator, IMonitor monitor)
        {
            Calculator = calculator;
            Monitor = monitor;

            var targetMethod = AccessTools.Method(
                typeof(SObject),
                nameof(SObject.sellToStorePrice),
                new[] { typeof(long) }
            );

            if (targetMethod is null)
            {
                monitor.Log(
                    "Could not find StardewValley.Object.sellToStorePrice(long). Price multiplier will not be active.",
                    LogLevel.Error
                );
                return false;
            }

            var harmony = new Harmony(uniqueId);
            harmony.Patch(
                original: targetMethod,
                postfix: new HarmonyMethod(typeof(SellPricePatch), nameof(SellToStorePrice_Postfix))
            );

            return true;
        }

        public static T RunWithoutPatch<T>(Func<T> action)
        {
            bool previous = BypassPricePatch;
            try
            {
                BypassPricePatch = true;
                return action();
            }
            finally
            {
                BypassPricePatch = previous;
            }
        }

        private static void SellToStorePrice_Postfix(SObject __instance, ref int __result)
        {
            try
            {
                if (BypassPricePatch || __result <= 0 || __instance is null || Calculator is null)
                    return;

                PriceEvaluation evaluation = Calculator.Evaluate(__instance);
                if (evaluation.Multiplier is null ||
                    evaluation.Multiplier.Value <= 0f ||
                    Math.Abs(evaluation.Multiplier.Value - 1.0f) < 0.0001f)
                {
                    return;
                }

                double scaled = Math.Round(__result * (double)evaluation.Multiplier.Value, MidpointRounding.AwayFromZero);
                __result = (int)Math.Clamp(scaled, 1d, int.MaxValue);
            }
            catch (Exception ex)
            {
                Monitor?.LogOnce($"Error calculating sell price for '{__instance?.Name}': {ex}", LogLevel.Error);
            }
        }
    }
}
