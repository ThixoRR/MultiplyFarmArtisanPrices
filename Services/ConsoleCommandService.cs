using System;
using System.Linq;
using MultiplyFarmArtisanPrices.Models;
using MultiplyFarmArtisanPrices.Rules;
using StardewModdingAPI;
using StardewValley;
using SObject = StardewValley.Object;

namespace MultiplyFarmArtisanPrices.Services
{
    /// <summary>Registers and executes all <c>mfap_*</c> SMAPI console commands.</summary>
    internal sealed class ConsoleCommandService
    {
        private readonly IMonitor Monitor;
        private readonly PriceConfigManager ConfigManager;
        private readonly PriceCalculatorService Calculator;
        private readonly MultiplayerSyncService SyncService;

        public ConsoleCommandService(
            IMonitor monitor,
            PriceConfigManager configManager,
            PriceCalculatorService calculator,
            MultiplayerSyncService syncService
        )
        {
            this.Monitor = monitor;
            this.ConfigManager = configManager;
            this.Calculator = calculator;
            this.SyncService = syncService;
        }

        public void Register(ICommandHelper commands)
        {
            commands.Add(
                "mfap_status",
                "Shows the current Multiply Farm & Artisan Prices configuration, save-override state, and multiplayer sync state.",
                this.OnStatusCommand
            );
            commands.Add(
                "mfap_inspect",
                "Inspects the currently held item and shows its ID, context tags, rule match, and vanilla vs. final sell price.",
                this.OnInspectCommand
            );
            commands.Add(
                "mfap_set",
                "Updates multipliers or mode. Usage: mfap_set <val> | mfap_set <crops|animal|artisan|forage|roe|whitelist> <val> | mfap_set item [rule] <val> | mfap_set year [1|2|3 <val> | <y1> <y2> <y3>] | mfap_set persave <on|off> | mfap_set global",
                this.OnSetCommand
            );
            commands.Add(
                "mfap_include",
                "Adds the held item or a specific ID/context tag to IncludeItemIds. Usage: mfap_include [id|tag:<name>]",
                this.OnIncludeCommand
            );
            commands.Add(
                "mfap_exclude",
                "Adds the held item or a specific ID/context tag to ExcludeItemIds. Usage: mfap_exclude [id|tag:<name>]",
                this.OnExcludeCommand
            );
            commands.Add(
                "mfap_rules",
                "Lists, removes, or clears custom rules (include, exclude, and item multipliers). Usage: mfap_rules | mfap_rules remove <rule> | mfap_rules clear",
                this.OnRulesCommand
            );
            commands.Add(
                "mfap_reload",
                "Reloads config.json from disk and syncs to connected farmhands if hosting.",
                this.OnReloadCommand
            );
        }

        public void LogCurrentStatus(LogLevel level)
        {
            PricingSettings active = this.ConfigManager.ActiveSettings;
            string source = this.GetConfigSourceLabel();
            string rulesSummary =
                $"Rules: +{this.ConfigManager.ActiveIncludeMatcher.RuleCount} / " +
                $"-{this.ConfigManager.ActiveExcludeMatcher.RuleCount} / " +
                $"*{this.ConfigManager.ActiveMultiplierMatcher.RuleCount}";

            if (active.UseYearScaling)
            {
                int currentYear = PriceCalculatorService.GetCurrentGameYear();
                float currentMult = PriceCalculatorService.GetYearMultiplier(active, currentYear);
                this.Monitor.Log(
                    $"Active ({source}, year scaling — Year {currentYear}: {PricingSettings.FormatMultiplier(currentMult)}) " +
                    $"[Y1: {PricingSettings.FormatMultiplier(active.Year1Multiplier)}, Y2: {PricingSettings.FormatMultiplier(active.Year2Multiplier)}, Y3+: {PricingSettings.FormatMultiplier(active.Year3PlusMultiplier)}] " +
                    $"(Crops: {active.IncludeCrops}, Animal: {active.IncludeAnimalProducts}, Artisan: {active.IncludeArtisanGoods}, Forage: {active.IncludeForage}, Roe: {active.IncludeFishPondRoe}) | {rulesSummary}.",
                    level
                );
            }
            else if (active.UseCategoryMultipliers)
            {
                string whitelistNote = this.ConfigManager.ActiveIncludeMatcher.RuleCount > 0
                    ? $", Whitelist: {PricingSettings.FormatMultiplier(active.PriceMultiplier)}"
                    : string.Empty;

                this.Monitor.Log(
                    $"Active ({source}, per-category mode) — Crops: {(active.IncludeCrops ? PricingSettings.FormatMultiplier(active.CropsMultiplier) : "off")}, " +
                    $"Animal: {(active.IncludeAnimalProducts ? PricingSettings.FormatMultiplier(active.AnimalProductsMultiplier) : "off")}, " +
                    $"Artisan: {(active.IncludeArtisanGoods ? PricingSettings.FormatMultiplier(active.ArtisanGoodsMultiplier) : "off")}, " +
                    $"Forage: {(active.IncludeForage ? PricingSettings.FormatMultiplier(active.ForageMultiplier) : "off")}, " +
                    $"Roe: {(active.IncludeFishPondRoe ? PricingSettings.FormatMultiplier(active.FishPondRoeMultiplier) : "off")}{whitelistNote} | {rulesSummary}.",
                    level
                );
            }
            else
            {
                this.Monitor.Log(
                    $"Active ({source}, global mode) — Multiplier: {PricingSettings.FormatMultiplier(active.PriceMultiplier)} " +
                    $"(Crops: {active.IncludeCrops}, Animal: {active.IncludeAnimalProducts}, Artisan: {active.IncludeArtisanGoods}, Forage: {active.IncludeForage}, Roe: {active.IncludeFishPondRoe}) | {rulesSummary}.",
                    level
                );
            }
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

            ItemInspectionResult info = this.Calculator.Inspect(held);
            string multiplierText = info.Multiplier is not null
                ? PricingSettings.FormatMultiplier(info.Multiplier.Value)
                : "none (not affected)";
            string reasonText = info.Reason switch
            {
                MatchReason.Category => $"Category ({info.Group})",
                MatchReason.Whitelist => "Whitelist (IncludeItemIds)",
                MatchReason.CustomMultiplier => "Custom multiplier (ItemMultipliers)",
                MatchReason.Excluded => "Blacklist (ExcludeItemIds)",
                _ => "Not matched"
            };
            string yearNote = this.ConfigManager.ActiveSettings.UseYearScaling && info.Reason != MatchReason.CustomMultiplier && info.Multiplier is not null
                ? $" (Year {PriceCalculatorService.GetCurrentGameYear()} scaling)"
                : string.Empty;
            string flavoredNote = info.FlavoredRule is not null ? $", Flavored rule: {info.FlavoredRule}" : string.Empty;

            this.Monitor.Log(
                $"Item: {info.DisplayName} ({info.InternalName}) | ID: {info.QualifiedItemId} (ItemId: {info.ItemId}{flavoredNote}) | Category: {info.Category} | " +
                $"Group: {info.Group} | Match: {reasonText} | Effective multiplier: {multiplierText}{yearNote} | Vanilla sell price: {info.VanillaPrice}g -> Final: {info.FinalPrice}g",
                LogLevel.Info
            );

            if (info.ContextTags.Length > 0)
                this.Monitor.Log($"Context tags: {string.Join(", ", info.ContextTags)}", LogLevel.Info);
        }

        private void OnSetCommand(string command, string[] args)
        {
            if (this.RejectIfFarmhandControlled())
                return;

            if (args.Length == 1 && args[0].Equals("global", StringComparison.OrdinalIgnoreCase))
            {
                this.ConfigManager.MutateActiveSettings(s =>
                {
                    s.UseCategoryMultipliers = false;
                    s.UseYearScaling = false;
                });
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            if (args.Length == 1 && args[0].Equals("year", StringComparison.OrdinalIgnoreCase))
            {
                this.ConfigManager.MutateActiveSettings(s =>
                {
                    s.UseYearScaling = true;
                    s.UseCategoryMultipliers = false;
                });
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            if (args.Length == 1 && PricingSettings.TryParseMultiplier(args[0], out float globalValue))
            {
                float clamped = PricingSettings.ClampMultiplier(globalValue);
                this.ConfigManager.MutateActiveSettings(s =>
                {
                    s.PriceMultiplier = clamped;
                    s.UseCategoryMultipliers = false;
                    s.UseYearScaling = false;
                });
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            if (args.Length == 2 && (args[0].Equals("persave", StringComparison.OrdinalIgnoreCase) || args[0].Equals("save", StringComparison.OrdinalIgnoreCase)))
            {
                this.HandleSetPerSaveCommand(args[1]);
                return;
            }

            if (args.Length >= 2 && args[0].Equals("item", StringComparison.OrdinalIgnoreCase))
            {
                this.HandleSetItemMultiplierCommand(args);
                return;
            }

            if (args.Length == 3 && args[0].Equals("year", StringComparison.OrdinalIgnoreCase) && PricingSettings.TryParseMultiplier(args[2], out float yearValue))
            {
                float clamped = PricingSettings.ClampMultiplier(yearValue);
                string tier = args[1].ToLowerInvariant();
                if (tier is not ("1" or "y1" or "2" or "y2" or "3" or "3+" or "y3" or "y3+"))
                {
                    this.Monitor.Log("Unknown year tier. Use '1', '2', or '3'.", LogLevel.Warn);
                    return;
                }

                this.ConfigManager.MutateActiveSettings(s =>
                {
                    switch (tier)
                    {
                        case "1":
                        case "y1":
                            s.Year1Multiplier = clamped;
                            break;
                        case "2":
                        case "y2":
                            s.Year2Multiplier = clamped;
                            break;
                        default:
                            s.Year3PlusMultiplier = clamped;
                            break;
                    }

                    s.UseYearScaling = true;
                    s.UseCategoryMultipliers = false;
                });
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            if (args.Length == 4 && args[0].Equals("year", StringComparison.OrdinalIgnoreCase) &&
                PricingSettings.TryParseMultiplier(args[1], out float y1) &&
                PricingSettings.TryParseMultiplier(args[2], out float y2) &&
                PricingSettings.TryParseMultiplier(args[3], out float y3))
            {
                this.ConfigManager.MutateActiveSettings(s =>
                {
                    s.Year1Multiplier = PricingSettings.ClampMultiplier(y1);
                    s.Year2Multiplier = PricingSettings.ClampMultiplier(y2);
                    s.Year3PlusMultiplier = PricingSettings.ClampMultiplier(y3);
                    s.UseYearScaling = true;
                    s.UseCategoryMultipliers = false;
                });
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            if (args.Length == 2 && PricingSettings.TryParseMultiplier(args[1], out float categoryValue))
            {
                float clamped = PricingSettings.ClampMultiplier(categoryValue);
                string target = args[0].ToLowerInvariant();
                if (target == "whitelist")
                {
                    this.ConfigManager.MutateActiveSettings(s => s.PriceMultiplier = clamped);
                    this.LogCurrentStatus(LogLevel.Info);
                    return;
                }

                if (target is not ("crops" or "animal" or "animals" or "artisan" or "forage" or "mushrooms" or "roe" or "pond" or "fishpond"))
                {
                    this.Monitor.Log("Unknown category. Use 'crops', 'animal', 'artisan', 'forage', 'roe', or 'whitelist'.", LogLevel.Warn);
                    return;
                }

                this.ConfigManager.MutateActiveSettings(s =>
                {
                    switch (target)
                    {
                        case "crops":
                            s.CropsMultiplier = clamped;
                            break;
                        case "animal":
                        case "animals":
                            s.AnimalProductsMultiplier = clamped;
                            break;
                        case "artisan":
                            s.ArtisanGoodsMultiplier = clamped;
                            break;
                        case "forage":
                        case "mushrooms":
                            s.ForageMultiplier = clamped;
                            break;
                        case "roe":
                        case "pond":
                        case "fishpond":
                            s.FishPondRoeMultiplier = clamped;
                            break;
                    }

                    s.UseCategoryMultipliers = true;
                    s.UseYearScaling = false;
                });
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            this.Monitor.Log(
                $"Usage: mfap_set <{PricingSettings.MinMultiplier:0.##}-{PricingSettings.MaxMultiplier:0.##}> | mfap_set <crops|animal|artisan|forage|roe|whitelist> <val> | mfap_set item [rule] <val> | mfap_set year [1|2|3 <val> | <y1> <y2> <y3>] | mfap_set persave <on|off> | mfap_set global",
                LogLevel.Info
            );
        }

        private void HandleSetPerSaveCommand(string flag)
        {
            if (!this.ConfigManager.CanUsePerSaveSettings)
            {
                this.Monitor.Log("Load a save as singleplayer or multiplayer host first to toggle per-save settings.", LogLevel.Warn);
                return;
            }

            string normalized = flag.Trim().ToLowerInvariant();
            if (normalized is "on" or "true" or "1")
            {
                if (this.ConfigManager.IsPerSaveActive)
                {
                    this.Monitor.Log("Per-save settings are already enabled for this farm.", LogLevel.Info);
                    return;
                }

                this.ConfigManager.EnablePerSaveSettings();
                this.Monitor.Log("Enabled per-save settings for this farm (copied current pricing settings into SaveData; config.json will remain unchanged).", LogLevel.Info);
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            if (normalized is "off" or "false" or "0")
            {
                if (!this.ConfigManager.IsPerSaveActive)
                {
                    this.Monitor.Log("Per-save settings are already disabled; this farm is using global config.json.", LogLevel.Info);
                    return;
                }

                this.ConfigManager.DisablePerSaveSettings();
                this.Monitor.Log("Disabled per-save settings for this farm; restored global config.json settings.", LogLevel.Info);
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            this.Monitor.Log("Usage: mfap_set persave <on|off>", LogLevel.Warn);
        }

        private void HandleSetItemMultiplierCommand(string[] args)
        {
            if (!PricingSettings.TryParseMultiplier(args[^1], out float parsedValue))
            {
                this.Monitor.Log("Usage: mfap_set item <val> (uses held item) | mfap_set item <id|name|tag:...> <val>", LogLevel.Warn);
                return;
            }

            float clamped = PricingSettings.ClampMultiplier(parsedValue);
            string[] ruleArgs = args.Length > 2 ? args[1..^1] : Array.Empty<string>();
            if (!this.TryResolveRuleArgument(ruleArgs, out string rule))
                return;

            bool removedFromExclude = false;
            this.ConfigManager.MutateActiveSettings(s =>
            {
                removedFromExclude = ItemRuleMatcher.RemoveRule(s.ExcludeItemIds, rule);
                s.ItemMultipliers[rule] = clamped;
            });

            string extra = removedFromExclude ? " (also removed from ExcludeItemIds)" : string.Empty;
            this.Monitor.Log($"Set custom multiplier for '{rule}' to {PricingSettings.FormatMultiplier(clamped)}{extra}.", LogLevel.Info);
        }

        private void OnIncludeCommand(string command, string[] args)
        {
            if (this.RejectIfFarmhandControlled())
                return;

            if (!this.TryResolveRuleArgument(args, out string rule))
                return;

            bool removedFromExclude = false;
            bool added = false;
            this.ConfigManager.MutateActiveSettings(s =>
            {
                removedFromExclude = ItemRuleMatcher.RemoveRule(s.ExcludeItemIds, rule);
                added = ItemRuleMatcher.AddRule(s.IncludeItemIds, rule);
            });

            if (added)
            {
                string extra = removedFromExclude ? " (also removed from ExcludeItemIds)" : string.Empty;
                this.Monitor.Log($"Added '{rule}' to IncludeItemIds{extra}.", LogLevel.Info);
            }
            else
            {
                this.Monitor.Log($"'{rule}' is already in IncludeItemIds.", LogLevel.Info);
            }
        }

        private void OnExcludeCommand(string command, string[] args)
        {
            if (this.RejectIfFarmhandControlled())
                return;

            if (!this.TryResolveRuleArgument(args, out string rule))
                return;

            bool removedFromInclude = false;
            bool removedFromCustom = false;
            bool added = false;
            this.ConfigManager.MutateActiveSettings(s =>
            {
                removedFromInclude = ItemRuleMatcher.RemoveRule(s.IncludeItemIds, rule);
                removedFromCustom = ItemMultiplierMatcher.RemoveRule(s.ItemMultipliers, rule);
                added = ItemRuleMatcher.AddRule(s.ExcludeItemIds, rule);
            });

            if (added)
            {
                string extra = (removedFromInclude, removedFromCustom) switch
                {
                    (true, true) => " (also removed from IncludeItemIds and ItemMultipliers)",
                    (true, false) => " (also removed from IncludeItemIds)",
                    (false, true) => " (also removed from ItemMultipliers)",
                    _ => string.Empty
                };
                this.Monitor.Log($"Added '{rule}' to ExcludeItemIds{extra}.", LogLevel.Info);
            }
            else
            {
                this.Monitor.Log($"'{rule}' is already in ExcludeItemIds.", LogLevel.Info);
            }
        }

        private void OnRulesCommand(string command, string[] args)
        {
            if (args.Length == 0)
            {
                PricingSettings active = this.ConfigManager.ActiveSettings;
                string source = this.GetConfigSourceLabel();
                string includes = active.IncludeItemIds.Count > 0 ? string.Join(", ", active.IncludeItemIds) : "(none)";
                string excludes = active.ExcludeItemIds.Count > 0 ? string.Join(", ", active.ExcludeItemIds) : "(none)";
                string custom = active.ItemMultipliers.Count > 0
                    ? string.Join(", ", active.ItemMultipliers.Select(kvp => $"{kvp.Key}={PricingSettings.FormatMultiplier(kvp.Value)}"))
                    : "(none)";

                this.Monitor.Log(
                    $"Active rules ({source}) — IncludeItemIds: {includes} | ExcludeItemIds: {excludes} | ItemMultipliers: {custom}",
                    LogLevel.Info
                );
                return;
            }

            if (this.RejectIfFarmhandControlled())
                return;

            if (args.Length == 1 && args[0].Equals("clear", StringComparison.OrdinalIgnoreCase))
            {
                this.ConfigManager.MutateActiveSettings(s =>
                {
                    s.IncludeItemIds.Clear();
                    s.ExcludeItemIds.Clear();
                    s.ItemMultipliers.Clear();
                });
                this.Monitor.Log("Cleared all IncludeItemIds, ExcludeItemIds, and ItemMultipliers rules.", LogLevel.Info);
                return;
            }

            if (args.Length >= 2 && args[0].Equals("remove", StringComparison.OrdinalIgnoreCase))
            {
                string rule = ItemRuleMatcher.NormalizeRule(string.Join(' ', args.Skip(1)));
                if (rule.Length == 0)
                {
                    this.Monitor.Log("Specify a rule to remove. Example: mfap_rules remove (O)348/268", LogLevel.Warn);
                    return;
                }

                bool removedInclude = false;
                bool removedExclude = false;
                bool removedCustom = false;
                this.ConfigManager.MutateActiveSettings(s =>
                {
                    removedInclude = ItemRuleMatcher.RemoveRule(s.IncludeItemIds, rule);
                    removedExclude = ItemRuleMatcher.RemoveRule(s.ExcludeItemIds, rule);
                    removedCustom = ItemMultiplierMatcher.RemoveRule(s.ItemMultipliers, rule);
                });

                if (!removedInclude && !removedExclude && !removedCustom)
                {
                    this.Monitor.Log($"Rule '{rule}' was not found in IncludeItemIds, ExcludeItemIds, or ItemMultipliers.", LogLevel.Warn);
                    return;
                }

                this.Monitor.Log($"Removed '{rule}' from custom rules.", LogLevel.Info);
                return;
            }

            this.Monitor.Log("Usage: mfap_rules | mfap_rules remove <rule> | mfap_rules clear", LogLevel.Info);
        }

        private void OnReloadCommand(string command, string[] args)
        {
            if (this.RejectIfFarmhandControlled())
                return;

            this.ConfigManager.LoadLocalConfig();
            this.SyncService.BroadcastToFarmhands();

            if (this.ConfigManager.IsPerSaveActive)
            {
                this.Monitor.Log(
                    "Reloaded config.json from disk (note: this farm currently has per-save settings enabled; run 'mfap_set persave off' to switch back to config.json).",
                    LogLevel.Info
                );
            }
            else
            {
                this.Monitor.Log("Reloaded config.json from disk.", LogLevel.Info);
            }

            this.LogCurrentStatus(LogLevel.Info);
        }

        private bool RejectIfFarmhandControlled()
        {
            if (!this.ConfigManager.IsHostSynced)
                return false;

            this.Monitor.Log(
                "Cannot modify settings while connected as a farmhand; prices are synced from the multiplayer host.",
                LogLevel.Warn
            );
            return true;
        }

        private bool TryResolveRuleArgument(string[] args, out string rule)
        {
            if (args.Length == 0)
            {
                if (!Context.IsWorldReady || Game1.player?.ActiveObject is null)
                {
                    this.Monitor.Log(
                        "Hold an item in your active hotbar slot, or pass an ID/flavored ID/tag explicitly (e.g. '(O)348/268' or 'tag:forage_item').",
                        LogLevel.Warn
                    );
                    rule = string.Empty;
                    return false;
                }

                rule = ItemRuleMatcher.GetHeldItemRule(Game1.player.ActiveObject);
                return rule.Length > 0;
            }

            rule = ItemRuleMatcher.NormalizeRule(string.Join(' ', args));
            if (rule.Length == 0)
            {
                this.Monitor.Log("Invalid rule. Pass a QualifiedItemId (e.g. '(O)812'), flavored ID (e.g. '(O)348/268'), ItemId, exact name, or context tag (e.g. 'tag:forage_item').", LogLevel.Warn);
                return false;
            }

            return true;
        }

        private string GetConfigSourceLabel()
        {
            if (this.ConfigManager.IsHostSynced)
                return "synced from host";

            string baseScope = this.ConfigManager.IsPerSaveActive ? "per-save" : "local";
            if (Context.IsWorldReady && Context.IsMainPlayer && Context.IsMultiplayer)
            {
                int syncedPeers = this.SyncService.GetSyncedFarmhandCount();
                string hostScope = this.ConfigManager.IsPerSaveActive ? "host, per-save" : "host";
                return syncedPeers > 0 ? $"{hostScope}, {syncedPeers} farmhand(s) synced" : hostScope;
            }

            return baseScope;
        }
    }
}
