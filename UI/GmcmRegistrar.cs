using System;
using MultiplyFarmArtisanPrices.Models;
using MultiplyFarmArtisanPrices.Services;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;

namespace MultiplyFarmArtisanPrices.UI
{
    /// <summary>Registers and manages the Generic Mod Config Menu UI, draft state, and live control locking.</summary>
    internal sealed class GmcmRegistrar
    {
        private readonly IModHelper Helper;
        private readonly IMonitor Monitor;
        private readonly IManifest Manifest;
        private readonly PriceConfigManager ConfigManager;

        // Isolated draft copies edited inside GMCM until Save is pressed.
        private PricingSettings DraftSettings = new();
        private bool DraftUsePerSaveSettings;
        private KeybindList DraftIncludeKey = KeybindList.Parse("Add");
        private KeybindList DraftExcludeKey = KeybindList.Parse("OemMinus");
        private KeybindList DraftClearRulesKey = KeybindList.Parse("LeftAlt + Delete");
        private KeybindList DraftInspectKey = new();

        private bool IsRevertingPerSaveToGlobal =>
            this.ConfigManager.IsPerSaveActive && !this.DraftUsePerSaveSettings;

        private bool ArePricingControlsEditable =>
            !this.ConfigManager.IsHostSynced && !this.IsRevertingPerSaveToGlobal;

        private bool IsWhitelistFallbackSliderActive =>
            !this.DraftSettings.UseYearScaling &&
            this.DraftSettings.UseCategoryMultipliers &&
            this.DraftSettings.IncludeItemIds.Count > 0;

        public GmcmRegistrar(
            IModHelper helper,
            IMonitor monitor,
            IManifest manifest,
            PriceConfigManager configManager
        )
        {
            this.Helper = helper;
            this.Monitor = monitor;
            this.Manifest = manifest;
            this.ConfigManager = configManager;
        }

        public void SyncDraftsFromActive()
        {
            this.DraftSettings = this.ConfigManager.ActiveSettings.Clone();
            this.DraftUsePerSaveSettings = this.ConfigManager.IsPerSaveActive;
            this.SyncDraftKeybindsFromLocal();
        }

        public void Register()
        {
            var configMenu = this.Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
            if (configMenu is null)
                return;

            this.SyncDraftsFromActive();

            var perSaveCheckbox = new ConditionalCheckbox(
                getDraftValue: () => this.DraftUsePerSaveSettings,
                setDraftValue: value => this.DraftUsePerSaveSettings = value,
                syncDraftFromSaved: static () => { },
                commitDraftToSaved: static () => { },
                isEnabled: () => this.ConfigManager.CanUsePerSaveSettings
            );

            var globalSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => this.DraftSettings.PriceMultiplier,
                setSavedValue: value => this.DraftSettings.PriceMultiplier = PricingSettings.ClampMultiplier(value),
                isEnabled: () => this.ArePricingControlsEditable && !this.DraftSettings.UseYearScaling &&
                                 (!this.DraftSettings.UseCategoryMultipliers || this.DraftSettings.IncludeItemIds.Count > 0),
                formatValue: PricingSettings.FormatMultiplier,
                min: PricingSettings.MinMultiplier,
                max: PricingSettings.MaxMultiplier,
                step: PricingSettings.MultiplierStep
            );

            var yearScalingCheckbox = new ConditionalCheckbox(
                getDraftValue: () => this.DraftSettings.UseYearScaling,
                setDraftValue: value =>
                {
                    this.DraftSettings.UseYearScaling = value;
                    if (value)
                        this.DraftSettings.UseCategoryMultipliers = false;
                },
                syncDraftFromSaved: static () => { },
                commitDraftToSaved: static () => { },
                isEnabled: () => this.ArePricingControlsEditable
            );

            var year1Slider = new ConditionalMultiplierSlider(
                getSavedValue: () => this.DraftSettings.Year1Multiplier,
                setSavedValue: value => this.DraftSettings.Year1Multiplier = PricingSettings.ClampMultiplier(value),
                isEnabled: () => this.ArePricingControlsEditable && this.DraftSettings.UseYearScaling,
                formatValue: PricingSettings.FormatMultiplier,
                min: PricingSettings.MinMultiplier,
                max: PricingSettings.MaxMultiplier,
                step: PricingSettings.MultiplierStep
            );

            var year2Slider = new ConditionalMultiplierSlider(
                getSavedValue: () => this.DraftSettings.Year2Multiplier,
                setSavedValue: value => this.DraftSettings.Year2Multiplier = PricingSettings.ClampMultiplier(value),
                isEnabled: () => this.ArePricingControlsEditable && this.DraftSettings.UseYearScaling,
                formatValue: PricingSettings.FormatMultiplier,
                min: PricingSettings.MinMultiplier,
                max: PricingSettings.MaxMultiplier,
                step: PricingSettings.MultiplierStep
            );

            var year3PlusSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => this.DraftSettings.Year3PlusMultiplier,
                setSavedValue: value => this.DraftSettings.Year3PlusMultiplier = PricingSettings.ClampMultiplier(value),
                isEnabled: () => this.ArePricingControlsEditable && this.DraftSettings.UseYearScaling,
                formatValue: PricingSettings.FormatMultiplier,
                min: PricingSettings.MinMultiplier,
                max: PricingSettings.MaxMultiplier,
                step: PricingSettings.MultiplierStep
            );

            var categoryModeCheckbox = new ConditionalCheckbox(
                getDraftValue: () => this.DraftSettings.UseCategoryMultipliers,
                setDraftValue: value =>
                {
                    this.DraftSettings.UseCategoryMultipliers = value;
                    if (value)
                        this.DraftSettings.UseYearScaling = false;
                },
                syncDraftFromSaved: static () => { },
                commitDraftToSaved: static () => { },
                isEnabled: () => this.ArePricingControlsEditable
            );

            var cropsCheckbox = new ConditionalCheckbox(
                getDraftValue: () => this.DraftSettings.IncludeCrops,
                setDraftValue: value => this.DraftSettings.IncludeCrops = value,
                syncDraftFromSaved: static () => { },
                commitDraftToSaved: static () => { },
                isEnabled: () => this.ArePricingControlsEditable
            );

            var cropsSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => this.DraftSettings.CropsMultiplier,
                setSavedValue: value => this.DraftSettings.CropsMultiplier = PricingSettings.ClampMultiplier(value),
                isEnabled: () => this.ArePricingControlsEditable && !this.DraftSettings.UseYearScaling &&
                                 this.DraftSettings.UseCategoryMultipliers && this.DraftSettings.IncludeCrops,
                formatValue: PricingSettings.FormatMultiplier,
                min: PricingSettings.MinMultiplier,
                max: PricingSettings.MaxMultiplier,
                step: PricingSettings.MultiplierStep
            );

            var animalCheckbox = new ConditionalCheckbox(
                getDraftValue: () => this.DraftSettings.IncludeAnimalProducts,
                setDraftValue: value => this.DraftSettings.IncludeAnimalProducts = value,
                syncDraftFromSaved: static () => { },
                commitDraftToSaved: static () => { },
                isEnabled: () => this.ArePricingControlsEditable
            );

            var animalSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => this.DraftSettings.AnimalProductsMultiplier,
                setSavedValue: value => this.DraftSettings.AnimalProductsMultiplier = PricingSettings.ClampMultiplier(value),
                isEnabled: () => this.ArePricingControlsEditable && !this.DraftSettings.UseYearScaling &&
                                 this.DraftSettings.UseCategoryMultipliers && this.DraftSettings.IncludeAnimalProducts,
                formatValue: PricingSettings.FormatMultiplier,
                min: PricingSettings.MinMultiplier,
                max: PricingSettings.MaxMultiplier,
                step: PricingSettings.MultiplierStep
            );

            var artisanCheckbox = new ConditionalCheckbox(
                getDraftValue: () => this.DraftSettings.IncludeArtisanGoods,
                setDraftValue: value => this.DraftSettings.IncludeArtisanGoods = value,
                syncDraftFromSaved: static () => { },
                commitDraftToSaved: static () => { },
                isEnabled: () => this.ArePricingControlsEditable
            );

            var artisanSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => this.DraftSettings.ArtisanGoodsMultiplier,
                setSavedValue: value => this.DraftSettings.ArtisanGoodsMultiplier = PricingSettings.ClampMultiplier(value),
                isEnabled: () => this.ArePricingControlsEditable && !this.DraftSettings.UseYearScaling &&
                                 this.DraftSettings.UseCategoryMultipliers && this.DraftSettings.IncludeArtisanGoods,
                formatValue: PricingSettings.FormatMultiplier,
                min: PricingSettings.MinMultiplier,
                max: PricingSettings.MaxMultiplier,
                step: PricingSettings.MultiplierStep
            );

            var forageCheckbox = new ConditionalCheckbox(
                getDraftValue: () => this.DraftSettings.IncludeForage,
                setDraftValue: value => this.DraftSettings.IncludeForage = value,
                syncDraftFromSaved: static () => { },
                commitDraftToSaved: static () => { },
                isEnabled: () => this.ArePricingControlsEditable
            );

            var forageSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => this.DraftSettings.ForageMultiplier,
                setSavedValue: value => this.DraftSettings.ForageMultiplier = PricingSettings.ClampMultiplier(value),
                isEnabled: () => this.ArePricingControlsEditable && !this.DraftSettings.UseYearScaling &&
                                 this.DraftSettings.UseCategoryMultipliers && this.DraftSettings.IncludeForage,
                formatValue: PricingSettings.FormatMultiplier,
                min: PricingSettings.MinMultiplier,
                max: PricingSettings.MaxMultiplier,
                step: PricingSettings.MultiplierStep
            );

            var roeCheckbox = new ConditionalCheckbox(
                getDraftValue: () => this.DraftSettings.IncludeFishPondRoe,
                setDraftValue: value => this.DraftSettings.IncludeFishPondRoe = value,
                syncDraftFromSaved: static () => { },
                commitDraftToSaved: static () => { },
                isEnabled: () => this.ArePricingControlsEditable
            );

            var roeSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => this.DraftSettings.FishPondRoeMultiplier,
                setSavedValue: value => this.DraftSettings.FishPondRoeMultiplier = PricingSettings.ClampMultiplier(value),
                isEnabled: () => this.ArePricingControlsEditable && !this.DraftSettings.UseYearScaling &&
                                 this.DraftSettings.UseCategoryMultipliers && this.DraftSettings.IncludeFishPondRoe,
                formatValue: PricingSettings.FormatMultiplier,
                min: PricingSettings.MinMultiplier,
                max: PricingSettings.MaxMultiplier,
                step: PricingSettings.MultiplierStep
            );

            configMenu.Register(
                mod: this.Manifest,
                reset: this.OnGmcmReset,
                save: this.OnGmcmSave
            );

            configMenu.AddSectionTitle(
                mod: this.Manifest,
                text: () => this.ConfigManager.IsHostSynced
                    ? this.Helper.Translation.Get("config.section.general.farmhand").ToString()
                    : this.Helper.Translation.Get("config.section.general").ToString(),
                tooltip: () => this.ConfigManager.IsHostSynced
                    ? this.Helper.Translation.Get("config.section.general.farmhand.tooltip").ToString()
                    : string.Empty
            );

            this.RegisterConditionalCheckbox(
                configMenu,
                perSaveCheckbox,
                name: () => this.Helper.Translation.Get("config.perSave.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.perSave.tooltip").ToString(),
                onMenuOpenedExtra: this.SyncDraftsFromActive
            );

            this.RegisterConditionalSlider(
                configMenu,
                globalSlider,
                name: () => this.IsWhitelistFallbackSliderActive
                    ? this.Helper.Translation.Get("config.whitelistMultiplier.name").ToString()
                    : this.Helper.Translation.Get("config.multiplier.name").ToString(),
                tooltip: () => this.IsWhitelistFallbackSliderActive
                    ? this.Helper.Translation.Get("config.whitelistMultiplier.tooltip").ToString()
                    : this.Helper.Translation.Get("config.multiplier.tooltip").ToString(),
                onMenuClosedExtra: this.SyncDraftsFromActive
            );

            configMenu.AddSectionTitle(
                mod: this.Manifest,
                text: () => this.Helper.Translation.Get("config.section.yearScaling").ToString()
            );

            this.RegisterConditionalCheckbox(
                configMenu,
                yearScalingCheckbox,
                name: () => this.Helper.Translation.Get("config.useYearScaling.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.useYearScaling.tooltip").ToString()
            );

            this.RegisterConditionalSlider(
                configMenu,
                year1Slider,
                name: () => this.Helper.Translation.Get("config.year1Multiplier.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.year1Multiplier.tooltip").ToString()
            );

            this.RegisterConditionalSlider(
                configMenu,
                year2Slider,
                name: () => this.Helper.Translation.Get("config.year2Multiplier.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.year2Multiplier.tooltip").ToString()
            );

            this.RegisterConditionalSlider(
                configMenu,
                year3PlusSlider,
                name: () => this.Helper.Translation.Get("config.year3PlusMultiplier.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.year3PlusMultiplier.tooltip").ToString()
            );

            configMenu.AddSectionTitle(
                mod: this.Manifest,
                text: () => this.Helper.Translation.Get("config.section.categories").ToString()
            );

            this.RegisterConditionalCheckbox(
                configMenu,
                categoryModeCheckbox,
                name: () => this.Helper.Translation.Get("config.useCategoryMultipliers.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.useCategoryMultipliers.tooltip").ToString()
            );

            this.RegisterConditionalCheckbox(
                configMenu,
                cropsCheckbox,
                name: () => this.Helper.Translation.Get("config.crops.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.crops.tooltip").ToString()
            );

            this.RegisterConditionalSlider(
                configMenu,
                cropsSlider,
                name: () => this.Helper.Translation.Get("config.cropsMultiplier.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.cropsMultiplier.tooltip").ToString()
            );

            this.RegisterConditionalCheckbox(
                configMenu,
                animalCheckbox,
                name: () => this.Helper.Translation.Get("config.animal.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.animal.tooltip").ToString()
            );

            this.RegisterConditionalSlider(
                configMenu,
                animalSlider,
                name: () => this.Helper.Translation.Get("config.animalMultiplier.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.animalMultiplier.tooltip").ToString()
            );

            this.RegisterConditionalCheckbox(
                configMenu,
                artisanCheckbox,
                name: () => this.Helper.Translation.Get("config.artisan.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.artisan.tooltip").ToString()
            );

            this.RegisterConditionalSlider(
                configMenu,
                artisanSlider,
                name: () => this.Helper.Translation.Get("config.artisanMultiplier.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.artisanMultiplier.tooltip").ToString()
            );

            this.RegisterConditionalCheckbox(
                configMenu,
                forageCheckbox,
                name: () => this.Helper.Translation.Get("config.forage.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.forage.tooltip").ToString()
            );

            this.RegisterConditionalSlider(
                configMenu,
                forageSlider,
                name: () => this.Helper.Translation.Get("config.forageMultiplier.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.forageMultiplier.tooltip").ToString()
            );

            this.RegisterConditionalCheckbox(
                configMenu,
                roeCheckbox,
                name: () => this.Helper.Translation.Get("config.roe.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.roe.tooltip").ToString()
            );

            this.RegisterConditionalSlider(
                configMenu,
                roeSlider,
                name: () => this.Helper.Translation.Get("config.roeMultiplier.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.roeMultiplier.tooltip").ToString()
            );

            configMenu.AddSectionTitle(
                mod: this.Manifest,
                text: () => this.Helper.Translation.Get("config.section.hotkeys").ToString()
            );

            configMenu.AddParagraph(
                mod: this.Manifest,
                text: this.GetRulesSummaryText
            );

            configMenu.AddKeybindList(
                mod: this.Manifest,
                name: () => this.Helper.Translation.Get("config.includeKey.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.includeKey.tooltip").ToString(),
                getValue: () => this.DraftIncludeKey,
                setValue: value => this.DraftIncludeKey = value
            );

            configMenu.AddKeybindList(
                mod: this.Manifest,
                name: () => this.Helper.Translation.Get("config.excludeKey.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.excludeKey.tooltip").ToString(),
                getValue: () => this.DraftExcludeKey,
                setValue: value => this.DraftExcludeKey = value
            );

            configMenu.AddKeybindList(
                mod: this.Manifest,
                name: () => this.Helper.Translation.Get("config.clearRulesKey.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.clearRulesKey.tooltip").ToString(),
                getValue: () => this.DraftClearRulesKey,
                setValue: value => this.DraftClearRulesKey = value
            );

            configMenu.AddKeybindList(
                mod: this.Manifest,
                name: () => this.Helper.Translation.Get("config.inspectKey.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.inspectKey.tooltip").ToString(),
                getValue: () => this.DraftInspectKey,
                setValue: value => this.DraftInspectKey = value
            );
        }

        private void OnGmcmReset()
        {
            var defaults = new ModConfig();
            this.DraftIncludeKey = defaults.IncludeHeldItemKey;
            this.DraftExcludeKey = defaults.ExcludeHeldItemKey;
            this.DraftClearRulesKey = defaults.ClearRulesKey;
            this.DraftInspectKey = defaults.InspectHeldItemKey;

            if (this.ConfigManager.IsHostSynced)
                return;

            this.DraftSettings = new PricingSettings();
            this.DraftUsePerSaveSettings = this.ConfigManager.IsPerSaveActive;
        }

        private void OnGmcmSave()
        {
            // Keybinds are always local to this player (including InspectHeldItemKey for farmhands).
            ModConfig keybinds = this.ConfigManager.KeybindConfig;
            keybinds.IncludeHeldItemKey = this.DraftIncludeKey ?? KeybindList.Parse("Add");
            keybinds.ExcludeHeldItemKey = this.DraftExcludeKey ?? KeybindList.Parse("OemMinus");
            keybinds.ClearRulesKey = this.DraftClearRulesKey ?? KeybindList.Parse("LeftAlt + Delete");
            keybinds.InspectHeldItemKey = this.DraftInspectKey ?? new KeybindList();

            if (this.ConfigManager.IsHostSynced)
            {
                this.ConfigManager.SaveLocalKeybinds();
                this.Monitor.Log(
                    "Pricing settings are synced from the multiplayer host during this session. Only local keybinds were saved to config.json.",
                    LogLevel.Info
                );
                return;
            }

            if (this.ConfigManager.CanUsePerSaveSettings)
            {
                if (this.DraftUsePerSaveSettings)
                {
                    this.ConfigManager.SaveLocalKeybinds();
                    this.ConfigManager.EnablePerSaveSettings(this.DraftSettings);
                    return;
                }

                if (this.ConfigManager.IsPerSaveActive)
                {
                    this.ConfigManager.SaveLocalKeybinds();
                    this.ConfigManager.DisablePerSaveSettings();
                    this.Monitor.Log("Disabled per-save settings for this farm; restored global config.json settings.", LogLevel.Info);
                    return;
                }
            }

            this.ConfigManager.SaveGlobalSettings(this.DraftSettings);
        }

        private string GetRulesSummaryText()
        {
            int included = this.DraftSettings.IncludeItemIds.Count;
            int excluded = this.DraftSettings.ExcludeItemIds.Count;
            int custom = this.DraftSettings.ItemMultipliers.Count;

            if (included == 0 && excluded == 0 && custom == 0)
                return this.Helper.Translation.Get("config.rulesSummary.empty").ToString();

            return this.Helper.Translation.Get("config.rulesSummary.counts", new
            {
                included,
                excluded,
                custom
            }).ToString();
        }

        private void SyncDraftKeybindsFromLocal()
        {
            ModConfig local = this.ConfigManager.KeybindConfig;
            local.EnsureKeybindsInitialized();
            this.DraftIncludeKey = local.IncludeHeldItemKey;
            this.DraftExcludeKey = local.ExcludeHeldItemKey;
            this.DraftClearRulesKey = local.ClearRulesKey;
            this.DraftInspectKey = local.InspectHeldItemKey;
        }

        private void RegisterConditionalSlider(
            IGenericModConfigMenuApi configMenu,
            ConditionalMultiplierSlider slider,
            Func<string> name,
            Func<string> tooltip,
            Action? onMenuOpenedExtra = null,
            Action? onMenuClosedExtra = null
        )
        {
            configMenu.AddComplexOption(
                mod: this.Manifest,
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
                beforeMenuClosed: () =>
                {
                    slider.OnMenuClosed();
                    onMenuClosedExtra?.Invoke();
                }
            );
        }

        private void RegisterConditionalCheckbox(
            IGenericModConfigMenuApi configMenu,
            ConditionalCheckbox checkbox,
            Func<string> name,
            Func<string> tooltip,
            Action? onMenuOpenedExtra = null
        )
        {
            configMenu.AddComplexOption(
                mod: this.Manifest,
                name: name,
                tooltip: tooltip,
                draw: checkbox.Draw,
                beforeMenuOpened: () =>
                {
                    onMenuOpenedExtra?.Invoke();
                    checkbox.OnMenuOpened();
                },
                beforeSave: checkbox.OnBeforeSave,
                afterReset: checkbox.OnAfterReset
            );
        }
    }
}
