using System;
using MultiplyFarmArtisanPrices.Models;
using MultiplyFarmArtisanPrices.Patches;
using MultiplyFarmArtisanPrices.Rules;
using MultiplyFarmArtisanPrices.Services;
using MultiplyFarmArtisanPrices.UI;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using SObject = StardewValley.Object;

namespace MultiplyFarmArtisanPrices
{
    public sealed class ModEntry : Mod
    {
        private PriceConfigManager ConfigManager = null!;
        private PriceCalculatorService Calculator = null!;
        private MultiplayerSyncService SyncService = null!;
        private ConsoleCommandService ConsoleCommands = null!;
        private GmcmRegistrar Gmcm = null!;

        public override void Entry(IModHelper helper)
        {
            this.ConfigManager = new PriceConfigManager(helper, this.Monitor);
            this.ConfigManager.LoadLocalConfig();

            this.Calculator = new PriceCalculatorService(this.ConfigManager);
            this.SyncService = new MultiplayerSyncService(helper, this.Monitor, this.ModManifest, this.ConfigManager);
            this.ConsoleCommands = new ConsoleCommandService(this.Monitor, this.ConfigManager, this.Calculator, this.SyncService);
            this.Gmcm = new GmcmRegistrar(helper, this.Monitor, this.ModManifest, this.ConfigManager);

            if (!SellPricePatch.Apply(this.ModManifest.UniqueID, this.Calculator, this.Monitor))
                return;

            this.ConfigManager.ActivePricingChanged += () =>
            {
                this.SyncService.BroadcastToFarmhands();
                this.Gmcm.SyncDraftsFromActive();
            };

            this.SyncService.HostConfigSynced += () =>
            {
                this.Gmcm.SyncDraftsFromActive();
                this.ConsoleCommands.LogCurrentStatus(LogLevel.Info);
            };

            helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
            helper.Events.GameLoop.SaveLoaded += this.OnSaveLoaded;
            helper.Events.GameLoop.DayStarted += this.OnDayStarted;
            helper.Events.GameLoop.ReturnedToTitle += this.OnReturnedToTitle;
            helper.Events.Input.ButtonsChanged += this.OnButtonsChanged;
            helper.Events.Multiplayer.PeerConnected += this.OnPeerConnected;
            helper.Events.Multiplayer.ModMessageReceived += this.OnModMessageReceived;

            this.ConsoleCommands.Register(helper.ConsoleCommands);
            this.ConsoleCommands.LogCurrentStatus(LogLevel.Info);
        }

        private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
        {
            this.Gmcm.Register();
        }

        private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
        {
            this.ConfigManager.OnSaveLoaded();
            this.Gmcm.SyncDraftsFromActive();
            this.SyncService.RequestConfigFromHostIfNeeded();

            if (this.ConfigManager.IsPerSaveActive)
                this.ConsoleCommands.LogCurrentStatus(LogLevel.Info);
        }

        private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e)
        {
            this.ConfigManager.OnReturnedToTitle();
            this.Gmcm.SyncDraftsFromActive();
        }

        private void OnPeerConnected(object? sender, PeerConnectedEventArgs e)
        {
            this.SyncService.OnPeerConnected(e);
        }

        private void OnModMessageReceived(object? sender, ModMessageReceivedEventArgs e)
        {
            this.SyncService.OnModMessageReceived(e);
        }

        private void OnDayStarted(object? sender, DayStartedEventArgs e)
        {
            PricingSettings active = this.ConfigManager.ActiveSettings;
            if (!active.UseYearScaling || Game1.dayOfMonth != 1 || Game1.season != Season.Spring)
                return;

            if (Game1.year != 2 && Game1.year != 3)
                return;

            float previous = PriceCalculatorService.GetYearMultiplier(active, Game1.year - 1);
            float current = PriceCalculatorService.GetYearMultiplier(active, Game1.year);
            if (Math.Abs(previous - current) < 0.0001f)
                return;

            this.ShowHudMessage(
                this.Helper.Translation.Get("hud.yearChanged", new
                {
                    year = Game1.year,
                    multiplier = PricingSettings.FormatMultiplier(current)
                }).ToString()
            );
            this.Monitor.Log($"Year {Game1.year} started: year-scaling sell multiplier updated to {PricingSettings.FormatMultiplier(current)}.", LogLevel.Info);
        }

        private void OnButtonsChanged(object? sender, ButtonsChangedEventArgs e)
        {
            if (!Context.IsPlayerFree)
                return;

            ModConfig keys = this.ConfigManager.KeybindConfig;
            bool inspectPressed = keys.InspectHeldItemKey.JustPressed();
            bool includePressed = keys.IncludeHeldItemKey.JustPressed();
            bool excludePressed = keys.ExcludeHeldItemKey.JustPressed();
            bool clearPressed = keys.ClearRulesKey.JustPressed();

            if (!inspectPressed && !includePressed && !excludePressed && !clearPressed)
                return;

            // Inspection is read-only and works for farmhands too.
            if (inspectPressed)
            {
                this.HandleInspectHotkey();
                return;
            }

            if (this.ConfigManager.IsHostSynced)
            {
                this.ShowHudMessage(this.Helper.Translation.Get("hud.hostControlled").ToString(), isError: true);
                Game1.playSound("cancel");
                return;
            }

            if (clearPressed)
            {
                this.HandleClearRulesHotkey();
                return;
            }

            SObject? held = Game1.player?.ActiveObject;
            if (held is null || string.IsNullOrWhiteSpace(held.QualifiedItemId))
            {
                this.ShowHudMessage(this.Helper.Translation.Get("hud.holdItem").ToString(), isError: true);
                Game1.playSound("cancel");
                return;
            }

            if (includePressed)
                this.HandleIncludeHotkey(held);
            else
                this.HandleExcludeHotkey(held);
        }

        private void HandleInspectHotkey()
        {
            SObject? held = Game1.player?.ActiveObject;
            if (held is null || string.IsNullOrWhiteSpace(held.QualifiedItemId))
            {
                this.ShowHudMessage(this.Helper.Translation.Get("hud.holdItem").ToString(), isError: true);
                Game1.playSound("cancel");
                return;
            }

            ItemInspectionResult info = this.Calculator.Inspect(held);
            string sourceLabel = info.Reason switch
            {
                MatchReason.Category => this.GetLocalizedGroupName(info.Group),
                MatchReason.Whitelist => this.Helper.Translation.Get("hud.inspect.source.whitelist").ToString(),
                MatchReason.CustomMultiplier => this.Helper.Translation.Get("hud.inspect.source.custom").ToString(),
                MatchReason.Excluded => this.Helper.Translation.Get("hud.inspect.source.excluded").ToString(),
                _ => this.Helper.Translation.Get("hud.inspect.source.notAffected").ToString()
            };

            string text = info.Multiplier is not null
                ? this.Helper.Translation.Get("hud.inspect.multiplied", new
                {
                    item = info.DisplayName,
                    vanilla = info.VanillaPrice,
                    final = info.FinalPrice,
                    source = sourceLabel,
                    multiplier = PricingSettings.FormatMultiplier(info.Multiplier.Value)
                }).ToString()
                : this.Helper.Translation.Get("hud.inspect.vanilla", new
                {
                    item = info.DisplayName,
                    vanilla = info.VanillaPrice,
                    source = sourceLabel
                }).ToString();

            this.ShowHudMessage(text);
            Game1.playSound("smallSelect");
        }

        private void HandleIncludeHotkey(SObject held)
        {
            string rule = ItemRuleMatcher.GetHeldItemRule(held);
            if (rule.Length == 0)
                return;

            string displayName = held.DisplayName;
            PriceEvaluation current = this.Calculator.Evaluate(held);
            if (current.Multiplier is not null)
            {
                this.ShowHudMessage(
                    this.Helper.Translation.Get("hud.alreadyIncluded", new
                    {
                        item = displayName,
                        multiplier = PricingSettings.FormatMultiplier(current.Multiplier.Value)
                    }).ToString()
                );
                Game1.playSound("smallSelect");
                return;
            }

            PricingSettings active = this.ConfigManager.ActiveSettings;
            ItemRuleMatcher.RemoveMatchingItemRules(active.ExcludeItemIds, held);
            this.ConfigManager.RebuildMatchers();

            PriceEvaluation afterUnexclude = this.Calculator.Evaluate(held);
            bool addedIncludeRule = false;
            if (afterUnexclude.Multiplier is null)
            {
                addedIncludeRule = ItemRuleMatcher.AddRule(active.IncludeItemIds, rule);
                this.ConfigManager.RebuildMatchers();
                afterUnexclude = this.Calculator.Evaluate(held);
            }

            if (afterUnexclude.Multiplier is null)
            {
                if (addedIncludeRule)
                    ItemRuleMatcher.RemoveRule(active.IncludeItemIds, rule);

                this.ConfigManager.SaveActivePricingSettings();
                this.ShowHudMessage(
                    this.Helper.Translation.Get("hud.stillExcluded", new { item = displayName }).ToString(),
                    isError: true
                );
                Game1.playSound("cancel");
                this.Monitor.Log($"Hotkey: could not include '{displayName}' ({rule}) because a matching exclude rule still takes precedence.", LogLevel.Warn);
                return;
            }

            this.ConfigManager.SaveActivePricingSettings();

            string appliedText = PricingSettings.FormatMultiplier(afterUnexclude.Multiplier.Value);
            this.ShowHudMessage(
                this.Helper.Translation.Get("hud.included", new { item = displayName, multiplier = appliedText }).ToString()
            );
            Game1.playSound("smallSelect");
            this.Monitor.Log($"Hotkey: included '{displayName}' ({rule}) -> {appliedText}.", LogLevel.Info);
        }

        private void HandleExcludeHotkey(SObject held)
        {
            string rule = ItemRuleMatcher.GetHeldItemRule(held);
            if (rule.Length == 0)
                return;

            string displayName = held.DisplayName;
            PriceEvaluation current = this.Calculator.Evaluate(held);
            if (current.Multiplier is null)
            {
                this.ShowHudMessage(
                    this.Helper.Translation.Get("hud.alreadyExcluded", new { item = displayName }).ToString()
                );
                Game1.playSound("cancel");
                return;
            }

            PricingSettings active = this.ConfigManager.ActiveSettings;
            ItemRuleMatcher.RemoveMatchingItemRules(active.IncludeItemIds, held);
            ItemMultiplierMatcher.RemoveMatchingItemRules(active.ItemMultipliers, held);
            this.ConfigManager.RebuildMatchers();

            PriceEvaluation remaining = this.Calculator.Evaluate(held);
            if (remaining.Multiplier is not null)
                ItemRuleMatcher.AddRule(active.ExcludeItemIds, rule);

            this.ConfigManager.SaveActivePricingSettings();

            this.ShowHudMessage(
                this.Helper.Translation.Get("hud.excluded", new { item = displayName }).ToString()
            );
            Game1.playSound("cancel");
            this.Monitor.Log($"Hotkey: excluded '{displayName}' ({rule}) -> vanilla price.", LogLevel.Info);
        }

        private void HandleClearRulesHotkey()
        {
            PricingSettings active = this.ConfigManager.ActiveSettings;
            int count = active.IncludeItemIds.Count + active.ExcludeItemIds.Count + active.ItemMultipliers.Count;
            if (count == 0)
            {
                this.ShowHudMessage(this.Helper.Translation.Get("hud.rulesAlreadyEmpty").ToString());
                Game1.playSound("cancel");
                return;
            }

            this.ConfigManager.MutateActiveSettings(s =>
            {
                s.IncludeItemIds.Clear();
                s.ExcludeItemIds.Clear();
                s.ItemMultipliers.Clear();
            });

            this.ShowHudMessage(
                this.Helper.Translation.Get("hud.rulesCleared", new { count }).ToString()
            );
            Game1.playSound("smallSelect");
            this.Monitor.Log($"Hotkey: cleared {count} custom rule(s).", LogLevel.Info);
        }

        private string GetLocalizedGroupName(ProductGroup group)
        {
            return group switch
            {
                ProductGroup.Crops => this.Helper.Translation.Get("config.crops.name").ToString(),
                ProductGroup.AnimalProducts => this.Helper.Translation.Get("config.animal.name").ToString(),
                ProductGroup.ArtisanGoods => this.Helper.Translation.Get("config.artisan.name").ToString(),
                ProductGroup.Forage => this.Helper.Translation.Get("config.forage.name").ToString(),
                ProductGroup.FishPondRoe => this.Helper.Translation.Get("config.roe.name").ToString(),
                _ => this.Helper.Translation.Get("hud.inspect.source.notAffected").ToString()
            };
        }

        private void ShowHudMessage(string text, bool isError = false)
        {
            HUDMessage message = isError
                ? new HUDMessage(text, HUDMessage.error_type)
                : new HUDMessage(text) { noIcon = true, timeLeft = 2800f };

            Game1.addHUDMessage(message);
        }
    }
}
