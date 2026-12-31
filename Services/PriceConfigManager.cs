using System;
using MultiplyFarmArtisanPrices.Models;
using MultiplyFarmArtisanPrices.Rules;
using StardewModdingAPI;

namespace MultiplyFarmArtisanPrices.Services
{
    /// <summary>
    /// Manages the three layered configuration sources:
    /// local global <c>config.json</c> -&gt; optional per-save <c>SaveData</c> -&gt; multiplayer host-synced settings.
    /// </summary>
    internal sealed class PriceConfigManager
    {
        public const string SaveDataKey = "pricing-settings";

        private readonly IModHelper Helper;
        private readonly IMonitor Monitor;

        private ModConfig LocalConfig = new();
        private PricingSettings LocalGlobalSettings = new();
        private PricingSettings? PerSaveSettings;
        private PricingSettings? SyncedHostSettings;

        public event Action? ActivePricingChanged;

        public ItemRuleMatcher ActiveIncludeMatcher { get; private set; } = ItemRuleMatcher.Empty;
        public ItemRuleMatcher ActiveExcludeMatcher { get; private set; } = ItemRuleMatcher.Empty;
        public ItemMultiplierMatcher ActiveMultiplierMatcher { get; private set; } = ItemMultiplierMatcher.Empty;

        public ModConfig KeybindConfig => this.LocalConfig;

        public bool IsHostSynced =>
            Context.IsWorldReady && !Context.IsMainPlayer && this.SyncedHostSettings is not null;

        public bool CanUsePerSaveSettings =>
            Context.IsWorldReady && Context.IsMainPlayer;

        public bool IsPerSaveActive =>
            this.CanUsePerSaveSettings && this.PerSaveSettings is not null;

        public PricingSettings ActiveSettings =>
            this.IsHostSynced
                ? this.SyncedHostSettings!
                : (this.IsPerSaveActive ? this.PerSaveSettings! : this.LocalGlobalSettings);

        public PricingSettings GlobalSettingsSnapshot => this.LocalGlobalSettings.Clone();

        public PriceConfigManager(IModHelper helper, IMonitor monitor)
        {
            this.Helper = helper;
            this.Monitor = monitor;
        }

        public void LoadLocalConfig()
        {
            this.LocalConfig = this.Helper.ReadConfig<ModConfig>() ?? new ModConfig();
            this.LocalConfig.EnsureKeybindsInitialized();
            this.LocalGlobalSettings = PricingSettings.FromModConfig(this.LocalConfig);
            this.LocalGlobalSettings.CopyToModConfig(this.LocalConfig);
            this.RebuildMatchers();
        }

        public void OnSaveLoaded()
        {
            if (Context.IsMainPlayer)
            {
                this.SyncedHostSettings = null;
                PricingSettings? saved = this.Helper.Data.ReadSaveData<PricingSettings>(SaveDataKey);
                if (saved is not null)
                {
                    saved.Normalize();
                    this.PerSaveSettings = saved;
                    this.Monitor.Log("Loaded per-save pricing override for this farm.", LogLevel.Info);
                }
                else
                {
                    this.PerSaveSettings = null;
                }

                this.RebuildMatchers();
                return;
            }

            this.PerSaveSettings = null;
            this.RebuildMatchers();
        }

        public void OnReturnedToTitle()
        {
            bool wasSynced = this.SyncedHostSettings is not null;
            bool wasPerSave = this.PerSaveSettings is not null;

            this.SyncedHostSettings = null;
            this.PerSaveSettings = null;
            this.RebuildMatchers();

            if (wasSynced)
                this.Monitor.Log("Returned to title screen; restored your local config.json settings.", LogLevel.Info);
            else if (wasPerSave)
                this.Monitor.Log("Returned to title screen; restored global config.json settings.", LogLevel.Debug);
        }

        public void ApplyHostSyncedSettings(PricingSettings incoming)
        {
            PricingSettings normalized = incoming.Clone();
            normalized.Normalize();
            this.SyncedHostSettings = normalized;
            this.RebuildMatchers();
        }

        public void SaveLocalKeybinds()
        {
            this.LocalConfig.EnsureKeybindsInitialized();
            this.LocalGlobalSettings.CopyToModConfig(this.LocalConfig);
            this.Helper.WriteConfig(this.LocalConfig);
        }

        public void SaveGlobalSettings(PricingSettings updated)
        {
            PricingSettings normalized = updated.Clone();
            normalized.Normalize();
            this.LocalGlobalSettings = normalized;
            this.LocalGlobalSettings.CopyToModConfig(this.LocalConfig);
            this.LocalConfig.EnsureKeybindsInitialized();
            this.Helper.WriteConfig(this.LocalConfig);
            this.RebuildMatchers();
            this.ActivePricingChanged?.Invoke();
        }

        public bool EnablePerSaveSettings(PricingSettings? seed = null)
        {
            if (!this.CanUsePerSaveSettings)
                return false;

            PricingSettings normalized = (seed ?? this.ActiveSettings).Clone();
            normalized.Normalize();
            this.PerSaveSettings = normalized;
            this.Helper.Data.WriteSaveData(SaveDataKey, this.PerSaveSettings);
            this.RebuildMatchers();
            this.ActivePricingChanged?.Invoke();
            return true;
        }

        public bool DisablePerSaveSettings()
        {
            if (!this.CanUsePerSaveSettings)
                return false;

            this.PerSaveSettings = null;
            this.Helper.Data.WriteSaveData<PricingSettings>(SaveDataKey, null);
            this.RebuildMatchers();
            this.ActivePricingChanged?.Invoke();
            return true;
        }

        public void SaveActivePricingSettings()
        {
            if (this.IsHostSynced)
                return;

            if (this.IsPerSaveActive)
            {
                this.PerSaveSettings!.Normalize();
                this.Helper.Data.WriteSaveData(SaveDataKey, this.PerSaveSettings);
                this.RebuildMatchers();
                this.ActivePricingChanged?.Invoke();
                return;
            }

            this.LocalGlobalSettings.Normalize();
            this.LocalGlobalSettings.CopyToModConfig(this.LocalConfig);
            this.LocalConfig.EnsureKeybindsInitialized();
            this.Helper.WriteConfig(this.LocalConfig);
            this.RebuildMatchers();
            this.ActivePricingChanged?.Invoke();
        }

        public void MutateActiveSettings(Action<PricingSettings> mutate)
        {
            if (this.IsHostSynced)
                return;

            mutate(this.ActiveSettings);
            this.SaveActivePricingSettings();
        }

        public void RebuildMatchers()
        {
            PricingSettings active = this.ActiveSettings;
            this.ActiveIncludeMatcher = new ItemRuleMatcher(active.IncludeItemIds);
            this.ActiveExcludeMatcher = new ItemRuleMatcher(active.ExcludeItemIds);
            this.ActiveMultiplierMatcher = new ItemMultiplierMatcher(active.ItemMultipliers);
        }
    }
}
