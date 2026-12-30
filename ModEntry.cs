using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using SObject = StardewValley.Object;

namespace MultiplyFarmArtisanPrices
{
    public sealed class ModEntry : Mod
    {
        private const float MinMultiplier = 0.25f;
        private const float MaxMultiplier = 10.0f;
        private const float MultiplierStep = 0.25f;

        private const string SyncConfigMessageType = "SyncConfig";
        private const string RequestConfigMessageType = "RequestConfig";

        // Vanilla farm/animal/pond items whose internal Category does not match standard crop/animal/artisan categories.
        private const string SweetGemBerryId = "(O)417";
        private const string CoffeeBeanId = "(O)433";
        private const string TruffleId = "(O)430";
        private const string DinosaurEggId = "(O)107";
        private const string RoeId = "(O)812";
        private const string SquidInkId = "(O)814";

        private static ModConfig LocalConfig = new();
        private static ModConfig? SyncedHostConfig;
        private static ItemRuleMatcher ActiveIncludeMatcher = ItemRuleMatcher.Empty;
        private static ItemRuleMatcher ActiveExcludeMatcher = ItemRuleMatcher.Empty;
        private static IMonitor? ModMonitor;

        [ThreadStatic]
        private static bool BypassPricePatch;

        // Live draft toggle state used inside GMCM to enable/lock sliders immediately before saving.
        private bool DraftUseCategoryMultipliers;
        private bool DraftUseYearScaling;
        private bool DraftIncludeCrops;
        private bool DraftIncludeAnimalProducts;
        private bool DraftIncludeArtisanGoods;
        private bool DraftIncludeForage;
        private bool DraftIncludeFishPondRoe;

        private static bool IsHostSynced =>
            Context.IsWorldReady && !Context.IsMainPlayer && SyncedHostConfig is not null;

        private static ModConfig ActiveConfig =>
            IsHostSynced ? SyncedHostConfig! : LocalConfig;

        private enum ProductGroup
        {
            None,
            Crops,
            AnimalProducts,
            ArtisanGoods,
            Forage,
            FishPondRoe
        }

        private enum MatchReason
        {
            None,
            Category,
            Whitelist,
            Excluded
        }

        /// <summary>Serializable subset of <see cref="ModConfig"/> transmitted from host to farmhands (excludes local-only keybinds).</summary>
        private sealed class SyncedConfigPayload
        {
            public float PriceMultiplier { get; set; } = 2.0f;
            public bool UseCategoryMultipliers { get; set; }
            public bool UseYearScaling { get; set; }
            public float Year1Multiplier { get; set; } = 2.5f;
            public float Year2Multiplier { get; set; } = 1.75f;
            public float Year3PlusMultiplier { get; set; } = 1.0f;
            public bool IncludeCrops { get; set; } = true;
            public float CropsMultiplier { get; set; } = 2.0f;
            public bool IncludeAnimalProducts { get; set; } = true;
            public float AnimalProductsMultiplier { get; set; } = 2.0f;
            public bool IncludeArtisanGoods { get; set; } = true;
            public float ArtisanGoodsMultiplier { get; set; } = 2.0f;
            public bool IncludeForage { get; set; }
            public float ForageMultiplier { get; set; } = 2.0f;
            public bool IncludeFishPondRoe { get; set; }
            public float FishPondRoeMultiplier { get; set; } = 2.0f;
            public List<string> IncludeItemIds { get; set; } = new();
            public List<string> ExcludeItemIds { get; set; } = new();

            public static SyncedConfigPayload FromConfig(ModConfig config)
            {
                return new SyncedConfigPayload
                {
                    PriceMultiplier = config.PriceMultiplier,
                    UseCategoryMultipliers = config.UseCategoryMultipliers,
                    UseYearScaling = config.UseYearScaling,
                    Year1Multiplier = config.Year1Multiplier,
                    Year2Multiplier = config.Year2Multiplier,
                    Year3PlusMultiplier = config.Year3PlusMultiplier,
                    IncludeCrops = config.IncludeCrops,
                    CropsMultiplier = config.CropsMultiplier,
                    IncludeAnimalProducts = config.IncludeAnimalProducts,
                    AnimalProductsMultiplier = config.AnimalProductsMultiplier,
                    IncludeArtisanGoods = config.IncludeArtisanGoods,
                    ArtisanGoodsMultiplier = config.ArtisanGoodsMultiplier,
                    IncludeForage = config.IncludeForage,
                    ForageMultiplier = config.ForageMultiplier,
                    IncludeFishPondRoe = config.IncludeFishPondRoe,
                    FishPondRoeMultiplier = config.FishPondRoeMultiplier,
                    IncludeItemIds = new List<string>(config.IncludeItemIds),
                    ExcludeItemIds = new List<string>(config.ExcludeItemIds)
                };
            }

            public ModConfig ToModConfig(ModConfig localFallback)
            {
                return new ModConfig
                {
                    PriceMultiplier = this.PriceMultiplier,
                    UseCategoryMultipliers = this.UseCategoryMultipliers,
                    UseYearScaling = this.UseYearScaling,
                    Year1Multiplier = this.Year1Multiplier,
                    Year2Multiplier = this.Year2Multiplier,
                    Year3PlusMultiplier = this.Year3PlusMultiplier,
                    IncludeCrops = this.IncludeCrops,
                    CropsMultiplier = this.CropsMultiplier,
                    IncludeAnimalProducts = this.IncludeAnimalProducts,
                    AnimalProductsMultiplier = this.AnimalProductsMultiplier,
                    IncludeArtisanGoods = this.IncludeArtisanGoods,
                    ArtisanGoodsMultiplier = this.ArtisanGoodsMultiplier,
                    IncludeForage = this.IncludeForage,
                    ForageMultiplier = this.ForageMultiplier,
                    IncludeFishPondRoe = this.IncludeFishPondRoe,
                    FishPondRoeMultiplier = this.FishPondRoeMultiplier,
                    IncludeHeldItemKey = localFallback.IncludeHeldItemKey,
                    ExcludeHeldItemKey = localFallback.ExcludeHeldItemKey,
                    ClearRulesKey = localFallback.ClearRulesKey,
                    IncludeItemIds = new List<string>(this.IncludeItemIds ?? new List<string>()),
                    ExcludeItemIds = new List<string>(this.ExcludeItemIds ?? new List<string>())
                };
            }
        }

        public override void Entry(IModHelper helper)
        {
            ModMonitor = this.Monitor;
            LocalConfig = helper.ReadConfig<ModConfig>();
            NormalizeConfig(LocalConfig);
            RebuildActiveMatchers();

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
            helper.Events.GameLoop.SaveLoaded += this.OnSaveLoaded;
            helper.Events.GameLoop.DayStarted += this.OnDayStarted;
            helper.Events.GameLoop.ReturnedToTitle += this.OnReturnedToTitle;
            helper.Events.Input.ButtonsChanged += this.OnButtonsChanged;
            helper.Events.Multiplayer.PeerConnected += this.OnPeerConnected;
            helper.Events.Multiplayer.ModMessageReceived += this.OnModMessageReceived;

            helper.ConsoleCommands.Add(
                "mfap_status",
                "Shows the current Multiply Farm & Artisan Prices configuration and multiplayer sync state.",
                this.OnStatusCommand
            );
            helper.ConsoleCommands.Add(
                "mfap_inspect",
                "Inspects the currently held item and shows its ID, context tags, rule match, and vanilla vs. final sell price.",
                this.OnInspectCommand
            );
            helper.ConsoleCommands.Add(
                "mfap_set",
                "Updates multipliers. Usage: mfap_set <value> | mfap_set <crops|animal|artisan|forage|roe|whitelist> <value> | mfap_set year [1|2|3 <val> | <y1> <y2> <y3>] | mfap_set global",
                this.OnSetCommand
            );
            helper.ConsoleCommands.Add(
                "mfap_include",
                "Adds the held item or a specific ID/context tag to IncludeItemIds. Usage: mfap_include [id|tag:<name>]",
                this.OnIncludeCommand
            );
            helper.ConsoleCommands.Add(
                "mfap_exclude",
                "Adds the held item or a specific ID/context tag to ExcludeItemIds. Usage: mfap_exclude [id|tag:<name>]",
                this.OnExcludeCommand
            );
            helper.ConsoleCommands.Add(
                "mfap_rules",
                "Lists, removes, or clears whitelist/blacklist rules. Usage: mfap_rules | mfap_rules remove <rule> | mfap_rules clear",
                this.OnRulesCommand
            );
            helper.ConsoleCommands.Add(
                "mfap_reload",
                "Reloads config.json from disk and syncs to connected farmhands if hosting.",
                this.OnReloadCommand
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
                getSavedValue: () => ActiveConfig.PriceMultiplier,
                setSavedValue: value =>
                {
                    if (!IsHostSynced)
                        LocalConfig.PriceMultiplier = ClampMultiplier(value);
                },
                isEnabled: () => !IsHostSynced && !this.DraftUseYearScaling && (!this.DraftUseCategoryMultipliers || ActiveIncludeMatcher.RuleCount > 0),
                formatValue: FormatMultiplier,
                min: MinMultiplier,
                max: MaxMultiplier,
                step: MultiplierStep
            );

            var year1Slider = new ConditionalMultiplierSlider(
                getSavedValue: () => ActiveConfig.Year1Multiplier,
                setSavedValue: value =>
                {
                    if (!IsHostSynced)
                        LocalConfig.Year1Multiplier = ClampMultiplier(value);
                },
                isEnabled: () => !IsHostSynced && this.DraftUseYearScaling,
                formatValue: FormatMultiplier,
                min: MinMultiplier,
                max: MaxMultiplier,
                step: MultiplierStep
            );

            var year2Slider = new ConditionalMultiplierSlider(
                getSavedValue: () => ActiveConfig.Year2Multiplier,
                setSavedValue: value =>
                {
                    if (!IsHostSynced)
                        LocalConfig.Year2Multiplier = ClampMultiplier(value);
                },
                isEnabled: () => !IsHostSynced && this.DraftUseYearScaling,
                formatValue: FormatMultiplier,
                min: MinMultiplier,
                max: MaxMultiplier,
                step: MultiplierStep
            );

            var year3PlusSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => ActiveConfig.Year3PlusMultiplier,
                setSavedValue: value =>
                {
                    if (!IsHostSynced)
                        LocalConfig.Year3PlusMultiplier = ClampMultiplier(value);
                },
                isEnabled: () => !IsHostSynced && this.DraftUseYearScaling,
                formatValue: FormatMultiplier,
                min: MinMultiplier,
                max: MaxMultiplier,
                step: MultiplierStep
            );

            var cropsSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => ActiveConfig.CropsMultiplier,
                setSavedValue: value =>
                {
                    if (!IsHostSynced)
                        LocalConfig.CropsMultiplier = ClampMultiplier(value);
                },
                isEnabled: () => !IsHostSynced && !this.DraftUseYearScaling && this.DraftUseCategoryMultipliers && this.DraftIncludeCrops,
                formatValue: FormatMultiplier,
                min: MinMultiplier,
                max: MaxMultiplier,
                step: MultiplierStep
            );

            var animalSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => ActiveConfig.AnimalProductsMultiplier,
                setSavedValue: value =>
                {
                    if (!IsHostSynced)
                        LocalConfig.AnimalProductsMultiplier = ClampMultiplier(value);
                },
                isEnabled: () => !IsHostSynced && !this.DraftUseYearScaling && this.DraftUseCategoryMultipliers && this.DraftIncludeAnimalProducts,
                formatValue: FormatMultiplier,
                min: MinMultiplier,
                max: MaxMultiplier,
                step: MultiplierStep
            );

            var artisanSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => ActiveConfig.ArtisanGoodsMultiplier,
                setSavedValue: value =>
                {
                    if (!IsHostSynced)
                        LocalConfig.ArtisanGoodsMultiplier = ClampMultiplier(value);
                },
                isEnabled: () => !IsHostSynced && !this.DraftUseYearScaling && this.DraftUseCategoryMultipliers && this.DraftIncludeArtisanGoods,
                formatValue: FormatMultiplier,
                min: MinMultiplier,
                max: MaxMultiplier,
                step: MultiplierStep
            );

            var forageSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => ActiveConfig.ForageMultiplier,
                setSavedValue: value =>
                {
                    if (!IsHostSynced)
                        LocalConfig.ForageMultiplier = ClampMultiplier(value);
                },
                isEnabled: () => !IsHostSynced && !this.DraftUseYearScaling && this.DraftUseCategoryMultipliers && this.DraftIncludeForage,
                formatValue: FormatMultiplier,
                min: MinMultiplier,
                max: MaxMultiplier,
                step: MultiplierStep
            );

            var roeSlider = new ConditionalMultiplierSlider(
                getSavedValue: () => ActiveConfig.FishPondRoeMultiplier,
                setSavedValue: value =>
                {
                    if (!IsHostSynced)
                        LocalConfig.FishPondRoeMultiplier = ClampMultiplier(value);
                },
                isEnabled: () => !IsHostSynced && !this.DraftUseYearScaling && this.DraftUseCategoryMultipliers && this.DraftIncludeFishPondRoe,
                formatValue: FormatMultiplier,
                min: MinMultiplier,
                max: MaxMultiplier,
                step: MultiplierStep
            );

            var yearScalingCheckbox = new ConditionalCheckbox(
                getDraftValue: () => this.DraftUseYearScaling,
                setDraftValue: value =>
                {
                    this.DraftUseYearScaling = value;
                    if (value)
                        this.DraftUseCategoryMultipliers = false;
                },
                syncDraftFromSaved: () => this.DraftUseYearScaling = ActiveConfig.UseYearScaling,
                commitDraftToSaved: () =>
                {
                    if (!IsHostSynced)
                        LocalConfig.UseYearScaling = this.DraftUseYearScaling;
                },
                isEnabled: () => !IsHostSynced
            );

            var categoryModeCheckbox = new ConditionalCheckbox(
                getDraftValue: () => this.DraftUseCategoryMultipliers,
                setDraftValue: value =>
                {
                    this.DraftUseCategoryMultipliers = value;
                    if (value)
                        this.DraftUseYearScaling = false;
                },
                syncDraftFromSaved: () => this.DraftUseCategoryMultipliers = ActiveConfig.UseCategoryMultipliers,
                commitDraftToSaved: () =>
                {
                    if (!IsHostSynced)
                        LocalConfig.UseCategoryMultipliers = this.DraftUseCategoryMultipliers;
                },
                isEnabled: () => !IsHostSynced
            );

            var cropsCheckbox = new ConditionalCheckbox(
                getDraftValue: () => this.DraftIncludeCrops,
                setDraftValue: value => this.DraftIncludeCrops = value,
                syncDraftFromSaved: () => this.DraftIncludeCrops = ActiveConfig.IncludeCrops,
                commitDraftToSaved: () =>
                {
                    if (!IsHostSynced)
                        LocalConfig.IncludeCrops = this.DraftIncludeCrops;
                },
                isEnabled: () => !IsHostSynced
            );

            var animalCheckbox = new ConditionalCheckbox(
                getDraftValue: () => this.DraftIncludeAnimalProducts,
                setDraftValue: value => this.DraftIncludeAnimalProducts = value,
                syncDraftFromSaved: () => this.DraftIncludeAnimalProducts = ActiveConfig.IncludeAnimalProducts,
                commitDraftToSaved: () =>
                {
                    if (!IsHostSynced)
                        LocalConfig.IncludeAnimalProducts = this.DraftIncludeAnimalProducts;
                },
                isEnabled: () => !IsHostSynced
            );

            var artisanCheckbox = new ConditionalCheckbox(
                getDraftValue: () => this.DraftIncludeArtisanGoods,
                setDraftValue: value => this.DraftIncludeArtisanGoods = value,
                syncDraftFromSaved: () => this.DraftIncludeArtisanGoods = ActiveConfig.IncludeArtisanGoods,
                commitDraftToSaved: () =>
                {
                    if (!IsHostSynced)
                        LocalConfig.IncludeArtisanGoods = this.DraftIncludeArtisanGoods;
                },
                isEnabled: () => !IsHostSynced
            );

            var forageCheckbox = new ConditionalCheckbox(
                getDraftValue: () => this.DraftIncludeForage,
                setDraftValue: value => this.DraftIncludeForage = value,
                syncDraftFromSaved: () => this.DraftIncludeForage = ActiveConfig.IncludeForage,
                commitDraftToSaved: () =>
                {
                    if (!IsHostSynced)
                        LocalConfig.IncludeForage = this.DraftIncludeForage;
                },
                isEnabled: () => !IsHostSynced
            );

            var roeCheckbox = new ConditionalCheckbox(
                getDraftValue: () => this.DraftIncludeFishPondRoe,
                setDraftValue: value => this.DraftIncludeFishPondRoe = value,
                syncDraftFromSaved: () => this.DraftIncludeFishPondRoe = ActiveConfig.IncludeFishPondRoe,
                commitDraftToSaved: () =>
                {
                    if (!IsHostSynced)
                        LocalConfig.IncludeFishPondRoe = this.DraftIncludeFishPondRoe;
                },
                isEnabled: () => !IsHostSynced
            );

            configMenu.Register(
                mod: this.ModManifest,
                reset: () =>
                {
                    if (IsHostSynced)
                        return;

                    LocalConfig = new ModConfig();
                    RebuildActiveMatchers();
                    this.SyncDraftTogglesFromConfig();
                },
                save: () =>
                {
                    if (IsHostSynced)
                    {
                        this.Monitor.Log(
                            "Settings are synced from the multiplayer host during this session. Local config.json was not modified.",
                            LogLevel.Info
                        );
                        return;
                    }

                    this.SaveAndBroadcastLocalConfig();
                }
            );

            configMenu.AddSectionTitle(
                mod: this.ModManifest,
                text: () => IsHostSynced
                    ? this.Helper.Translation.Get("config.section.general.farmhand").ToString()
                    : this.Helper.Translation.Get("config.section.general").ToString(),
                tooltip: () => IsHostSynced
                    ? this.Helper.Translation.Get("config.section.general.farmhand.tooltip").ToString()
                    : string.Empty
            );

            this.RegisterConditionalSlider(
                configMenu,
                globalSlider,
                name: () => this.IsWhitelistFallbackSliderActive()
                    ? this.Helper.Translation.Get("config.whitelistMultiplier.name").ToString()
                    : this.Helper.Translation.Get("config.multiplier.name").ToString(),
                tooltip: () => this.IsWhitelistFallbackSliderActive()
                    ? this.Helper.Translation.Get("config.whitelistMultiplier.tooltip").ToString()
                    : this.Helper.Translation.Get("config.multiplier.tooltip").ToString(),
                onMenuOpenedExtra: this.SyncDraftTogglesFromConfig
            );

            configMenu.AddSectionTitle(
                mod: this.ModManifest,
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
                mod: this.ModManifest,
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
                mod: this.ModManifest,
                text: () => this.Helper.Translation.Get("config.section.hotkeys").ToString()
            );

            configMenu.AddKeybindList(
                mod: this.ModManifest,
                name: () => this.Helper.Translation.Get("config.includeKey.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.includeKey.tooltip").ToString(),
                getValue: () => LocalConfig.IncludeHeldItemKey,
                setValue: value =>
                {
                    if (!IsHostSynced)
                        LocalConfig.IncludeHeldItemKey = value;
                }
            );

            configMenu.AddKeybindList(
                mod: this.ModManifest,
                name: () => this.Helper.Translation.Get("config.excludeKey.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.excludeKey.tooltip").ToString(),
                getValue: () => LocalConfig.ExcludeHeldItemKey,
                setValue: value =>
                {
                    if (!IsHostSynced)
                        LocalConfig.ExcludeHeldItemKey = value;
                }
            );

            configMenu.AddKeybindList(
                mod: this.ModManifest,
                name: () => this.Helper.Translation.Get("config.clearRulesKey.name").ToString(),
                tooltip: () => this.Helper.Translation.Get("config.clearRulesKey.tooltip").ToString(),
                getValue: () => LocalConfig.ClearRulesKey,
                setValue: value =>
                {
                    if (!IsHostSynced)
                        LocalConfig.ClearRulesKey = value;
                }
            );
        }

        private void OnDayStarted(object? sender, DayStartedEventArgs e)
        {
            ModConfig active = ActiveConfig;
            if (!active.UseYearScaling || Game1.dayOfMonth != 1 || Game1.season != Season.Spring)
                return;

            if (Game1.year != 2 && Game1.year != 3)
                return;

            float previous = GetYearMultiplier(active, Game1.year - 1);
            float current = GetYearMultiplier(active, Game1.year);
            if (Math.Abs(previous - current) < 0.0001f)
                return;

            this.ShowHudMessage(
                this.Helper.Translation.Get("hud.yearChanged", new { year = Game1.year, multiplier = FormatMultiplier(current) }).ToString()
            );
            this.Monitor.Log($"Year {Game1.year} started: year-scaling sell multiplier updated to {FormatMultiplier(current)}.", LogLevel.Info);
        }

        private void OnButtonsChanged(object? sender, ButtonsChangedEventArgs e)
        {
            if (!Context.IsPlayerFree)
                return;

            bool includePressed = LocalConfig.IncludeHeldItemKey.JustPressed();
            bool excludePressed = LocalConfig.ExcludeHeldItemKey.JustPressed();
            bool clearPressed = LocalConfig.ClearRulesKey.JustPressed();
            if (!includePressed && !excludePressed && !clearPressed)
                return;

            if (IsHostSynced)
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

        private void HandleIncludeHotkey(SObject held)
        {
            string rule = GetHeldItemRule(held);
            if (rule.Length == 0)
                return;

            string displayName = held.DisplayName;

            float? currentMultiplier = GetEffectiveMultiplier(held, out _, out _);
            if (currentMultiplier is not null)
            {
                this.ShowHudMessage(
                    this.Helper.Translation.Get("hud.alreadyIncluded", new { item = displayName, multiplier = FormatMultiplier(currentMultiplier.Value) }).ToString()
                );
                Game1.playSound("smallSelect");
                return;
            }

            RemoveMatchingItemRules(LocalConfig.ExcludeItemIds, held);
            RebuildActiveMatchers();

            float? afterUnexclude = GetEffectiveMultiplier(held, out _, out _);
            bool addedIncludeRule = false;
            if (afterUnexclude is null)
            {
                addedIncludeRule = AddRule(LocalConfig.IncludeItemIds, rule);
                RebuildActiveMatchers();
                afterUnexclude = GetEffectiveMultiplier(held, out _, out _);
            }

            if (afterUnexclude is null)
            {
                if (addedIncludeRule)
                    RemoveRule(LocalConfig.IncludeItemIds, rule);

                this.SaveAndBroadcastLocalConfig();
                this.ShowHudMessage(
                    this.Helper.Translation.Get("hud.stillExcluded", new { item = displayName }).ToString(),
                    isError: true
                );
                Game1.playSound("cancel");
                this.Monitor.Log($"Hotkey: could not include '{displayName}' ({rule}) because a matching exclude rule still takes precedence.", LogLevel.Warn);
                return;
            }

            this.SaveAndBroadcastLocalConfig();

            string appliedText = FormatMultiplier(afterUnexclude.Value);
            this.ShowHudMessage(
                this.Helper.Translation.Get("hud.included", new { item = displayName, multiplier = appliedText }).ToString()
            );
            Game1.playSound("smallSelect");
            this.Monitor.Log($"Hotkey: included '{displayName}' ({rule}) -> {appliedText}.", LogLevel.Info);
        }

        private void HandleExcludeHotkey(SObject held)
        {
            string rule = GetHeldItemRule(held);
            if (rule.Length == 0)
                return;

            string displayName = held.DisplayName;

            float? currentMultiplier = GetEffectiveMultiplier(held, out _, out _);
            if (currentMultiplier is null)
            {
                this.ShowHudMessage(
                    this.Helper.Translation.Get("hud.alreadyExcluded", new { item = displayName }).ToString()
                );
                Game1.playSound("cancel");
                return;
            }

            RemoveMatchingItemRules(LocalConfig.IncludeItemIds, held);
            RebuildActiveMatchers();

            float? remainingMultiplier = GetEffectiveMultiplier(held, out _, out _);
            if (remainingMultiplier is not null)
            {
                AddRule(LocalConfig.ExcludeItemIds, rule);
            }

            this.SaveAndBroadcastLocalConfig();

            this.ShowHudMessage(
                this.Helper.Translation.Get("hud.excluded", new { item = displayName }).ToString()
            );
            Game1.playSound("cancel");
            this.Monitor.Log($"Hotkey: excluded '{displayName}' ({rule}) -> vanilla price.", LogLevel.Info);
        }

        private void HandleClearRulesHotkey()
        {
            int count = LocalConfig.IncludeItemIds.Count + LocalConfig.ExcludeItemIds.Count;
            if (count == 0)
            {
                this.ShowHudMessage(this.Helper.Translation.Get("hud.rulesAlreadyEmpty").ToString());
                Game1.playSound("cancel");
                return;
            }

            LocalConfig.IncludeItemIds.Clear();
            LocalConfig.ExcludeItemIds.Clear();
            this.SaveAndBroadcastLocalConfig();

            this.ShowHudMessage(
                this.Helper.Translation.Get("hud.rulesCleared", new { count }).ToString()
            );
            Game1.playSound("smallSelect");
            this.Monitor.Log($"Hotkey: cleared {count} custom include/exclude rule(s).", LogLevel.Info);
        }

        private void ShowHudMessage(string text, bool isError = false)
        {
            HUDMessage message = isError
                ? new HUDMessage(text, HUDMessage.error_type)
                : new HUDMessage(text) { noIcon = true, timeLeft = 2500f };

            Game1.addHUDMessage(message);
        }

        private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
        {
            if (Context.IsMainPlayer || Context.IsSplitScreen)
            {
                if (Context.IsMainPlayer)
                {
                    SyncedHostConfig = null;
                    RebuildActiveMatchers();
                }
                return;
            }

            // Farmhand fallback: request config from the host in case PeerConnected fired before this client was ready.
            if (SyncedHostConfig is not null)
                return;

            long hostId = Game1.MasterPlayer.UniqueMultiplayerID;
            IMultiplayerPeer? hostPeer = this.Helper.Multiplayer.GetConnectedPlayer(hostId);
            if (hostPeer?.GetMod(this.ModManifest.UniqueID) is not null)
            {
                this.Helper.Multiplayer.SendMessage(
                    message: true,
                    messageType: RequestConfigMessageType,
                    modIDs: new[] { this.ModManifest.UniqueID },
                    playerIDs: new[] { hostId }
                );
            }
            else
            {
                this.Monitor.Log(
                    "Connected to a host without Multiply Farm & Artisan Prices. Shipping bin prices will follow the host (vanilla), while direct shop previews/sales use your local config.",
                    LogLevel.Info
                );
            }
        }

        private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e)
        {
            bool wasSynced = SyncedHostConfig is not null;
            SyncedHostConfig = null;
            RebuildActiveMatchers();
            this.SyncDraftTogglesFromConfig();

            if (wasSynced)
                this.Monitor.Log("Returned to title screen; restored your local config.json settings.", LogLevel.Info);
        }

        private void OnPeerConnected(object? sender, PeerConnectedEventArgs e)
        {
            if (!Context.IsMainPlayer || e.Peer.IsSplitScreen)
                return;

            if (e.Peer.GetMod(this.ModManifest.UniqueID) is not null)
            {
                this.SendConfigToPeers(new[] { e.Peer.PlayerID });
                this.Monitor.Log($"Synced price configuration to connected farmhand (ID: {e.Peer.PlayerID}).", LogLevel.Info);
            }
            else
            {
                this.Monitor.Log(
                    $"Farmhand (ID: {e.Peer.PlayerID}) joined without Multiply Farm & Artisan Prices. Shipping bin totals will still use your multiplier, but direct shop sales by that player will use vanilla prices.",
                    LogLevel.Info
                );
            }
        }

        private void OnModMessageReceived(object? sender, ModMessageReceivedEventArgs e)
        {
            if (e.FromModID != this.ModManifest.UniqueID)
                return;

            if (e.Type == RequestConfigMessageType && Context.IsMainPlayer)
            {
                this.SendConfigToPeers(new[] { e.FromPlayerID });
                return;
            }

            if (e.Type == SyncConfigMessageType && !Context.IsMainPlayer)
            {
                IMultiplayerPeer? senderPeer = this.Helper.Multiplayer.GetConnectedPlayer(e.FromPlayerID);
                bool isFromHost =
                    senderPeer?.IsHost == true ||
                    (Game1.MasterPlayer is not null && e.FromPlayerID == Game1.MasterPlayer.UniqueMultiplayerID);

                if (!isFromHost)
                    return;

                SyncedConfigPayload? payload = e.ReadAs<SyncedConfigPayload>();
                if (payload is null)
                    return;

                ModConfig incoming = payload.ToModConfig(LocalConfig);
                NormalizeConfig(incoming);
                SyncedHostConfig = incoming;
                RebuildActiveMatchers();
                this.SyncDraftTogglesFromConfig();

                this.Monitor.Log("Synced price configuration from multiplayer host. Local config.json is unchanged.", LogLevel.Info);
                this.LogCurrentStatus(LogLevel.Info);
            }
        }

        private void SaveAndBroadcastLocalConfig()
        {
            NormalizeConfig(LocalConfig);
            this.Helper.WriteConfig(LocalConfig);
            RebuildActiveMatchers();
            this.BroadcastConfigToFarmhands();
        }

        private void BroadcastConfigToFarmhands()
        {
            if (!Context.IsWorldReady || !Context.IsMainPlayer || !Context.IsMultiplayer)
                return;

            long[] recipients = this.Helper.Multiplayer
                .GetConnectedPlayers()
                .Where(p => !p.IsSplitScreen && p.GetMod(this.ModManifest.UniqueID) is not null)
                .Select(p => p.PlayerID)
                .ToArray();

            if (recipients.Length == 0)
                return;

            this.SendConfigToPeers(recipients);
            this.Monitor.Log($"Broadcast updated price configuration to {recipients.Length} connected farmhand(s).", LogLevel.Info);
        }

        private void SendConfigToPeers(long[] playerIds)
        {
            this.Helper.Multiplayer.SendMessage(
                message: SyncedConfigPayload.FromConfig(LocalConfig),
                messageType: SyncConfigMessageType,
                modIDs: new[] { this.ModManifest.UniqueID },
                playerIDs: playerIds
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

        private void RegisterConditionalCheckbox(
            IGenericModConfigMenuApi configMenu,
            ConditionalCheckbox checkbox,
            Func<string> name,
            Func<string> tooltip
        )
        {
            configMenu.AddComplexOption(
                mod: this.ModManifest,
                name: name,
                tooltip: tooltip,
                draw: checkbox.Draw,
                beforeMenuOpened: checkbox.OnMenuOpened,
                beforeSave: checkbox.OnBeforeSave,
                afterReset: checkbox.OnAfterReset
            );
        }

        private bool IsWhitelistFallbackSliderActive()
        {
            return !this.DraftUseYearScaling &&
                   this.DraftUseCategoryMultipliers &&
                   ActiveIncludeMatcher.RuleCount > 0;
        }

        private void SyncDraftTogglesFromConfig()
        {
            ModConfig active = ActiveConfig;
            this.DraftUseCategoryMultipliers = active.UseCategoryMultipliers;
            this.DraftUseYearScaling = active.UseYearScaling;
            this.DraftIncludeCrops = active.IncludeCrops;
            this.DraftIncludeAnimalProducts = active.IncludeAnimalProducts;
            this.DraftIncludeArtisanGoods = active.IncludeArtisanGoods;
            this.DraftIncludeForage = active.IncludeForage;
            this.DraftIncludeFishPondRoe = active.IncludeFishPondRoe;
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

            float? multiplier = GetEffectiveMultiplier(held, out ProductGroup group, out MatchReason reason);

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
            string reasonText = reason switch
            {
                MatchReason.Category => $"Category ({group})",
                MatchReason.Whitelist => "Whitelist (IncludeItemIds)",
                MatchReason.Excluded => "Blacklist (ExcludeItemIds)",
                _ => "Not matched"
            };
            string yearNote = ActiveConfig.UseYearScaling ? $" (Year {GetCurrentGameYear()} scaling)" : string.Empty;
            string? preservedId = ItemRuleMatcher.GetPreservedItemId(held);
            string flavoredNote = preservedId is not null ? $", Flavored rule: {GetHeldItemRule(held)}" : string.Empty;

            this.Monitor.Log(
                $"Item: {held.DisplayName} ({held.Name}) | ID: {held.QualifiedItemId} (ItemId: {held.ItemId}{flavoredNote}) | Category: {held.Category} | " +
                $"Group: {group} | Match: {reasonText} | Effective multiplier: {multiplierText}{yearNote} | Vanilla sell price: {vanillaPrice}g -> Final: {finalPrice}g",
                LogLevel.Info
            );

            string[] tags = held.GetContextTags().OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToArray();
            if (tags.Length > 0)
                this.Monitor.Log($"Context tags: {string.Join(", ", tags)}", LogLevel.Info);
        }

        private void OnSetCommand(string command, string[] args)
        {
            if (this.RejectIfFarmhandControlled())
                return;

            if (args.Length == 1 && args[0].Equals("global", StringComparison.OrdinalIgnoreCase))
            {
                LocalConfig.UseCategoryMultipliers = false;
                LocalConfig.UseYearScaling = false;
                this.SaveAndBroadcastLocalConfig();
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            if (args.Length == 1 && args[0].Equals("year", StringComparison.OrdinalIgnoreCase))
            {
                LocalConfig.UseYearScaling = true;
                LocalConfig.UseCategoryMultipliers = false;
                this.SaveAndBroadcastLocalConfig();
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            if (args.Length == 1 && TryParseMultiplier(args[0], out float globalValue))
            {
                LocalConfig.PriceMultiplier = ClampMultiplier(globalValue);
                LocalConfig.UseCategoryMultipliers = false;
                LocalConfig.UseYearScaling = false;
                this.SaveAndBroadcastLocalConfig();
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            if (args.Length == 3 && args[0].Equals("year", StringComparison.OrdinalIgnoreCase) && TryParseMultiplier(args[2], out float yearValue))
            {
                float clamped = ClampMultiplier(yearValue);
                switch (args[1].ToLowerInvariant())
                {
                    case "1":
                    case "y1":
                        LocalConfig.Year1Multiplier = clamped;
                        break;
                    case "2":
                    case "y2":
                        LocalConfig.Year2Multiplier = clamped;
                        break;
                    case "3":
                    case "3+":
                    case "y3":
                    case "y3+":
                        LocalConfig.Year3PlusMultiplier = clamped;
                        break;
                    default:
                        this.Monitor.Log("Unknown year tier. Use '1', '2', or '3'.", LogLevel.Warn);
                        return;
                }

                LocalConfig.UseYearScaling = true;
                LocalConfig.UseCategoryMultipliers = false;
                this.SaveAndBroadcastLocalConfig();
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            if (args.Length == 4 && args[0].Equals("year", StringComparison.OrdinalIgnoreCase) &&
                TryParseMultiplier(args[1], out float y1) &&
                TryParseMultiplier(args[2], out float y2) &&
                TryParseMultiplier(args[3], out float y3))
            {
                LocalConfig.Year1Multiplier = ClampMultiplier(y1);
                LocalConfig.Year2Multiplier = ClampMultiplier(y2);
                LocalConfig.Year3PlusMultiplier = ClampMultiplier(y3);
                LocalConfig.UseYearScaling = true;
                LocalConfig.UseCategoryMultipliers = false;
                this.SaveAndBroadcastLocalConfig();
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            if (args.Length == 2 && TryParseMultiplier(args[1], out float categoryValue))
            {
                float clamped = ClampMultiplier(categoryValue);
                switch (args[0].ToLowerInvariant())
                {
                    case "whitelist":
                        LocalConfig.PriceMultiplier = clamped;
                        this.SaveAndBroadcastLocalConfig();
                        this.LogCurrentStatus(LogLevel.Info);
                        return;
                    case "crops":
                        LocalConfig.CropsMultiplier = clamped;
                        break;
                    case "animal":
                    case "animals":
                        LocalConfig.AnimalProductsMultiplier = clamped;
                        break;
                    case "artisan":
                        LocalConfig.ArtisanGoodsMultiplier = clamped;
                        break;
                    case "forage":
                    case "mushrooms":
                        LocalConfig.ForageMultiplier = clamped;
                        break;
                    case "roe":
                    case "pond":
                    case "fishpond":
                        LocalConfig.FishPondRoeMultiplier = clamped;
                        break;
                    default:
                        this.Monitor.Log("Unknown category. Use 'crops', 'animal', 'artisan', 'forage', 'roe', or 'whitelist'.", LogLevel.Warn);
                        return;
                }

                LocalConfig.UseCategoryMultipliers = true;
                LocalConfig.UseYearScaling = false;
                this.SaveAndBroadcastLocalConfig();
                this.LogCurrentStatus(LogLevel.Info);
                return;
            }

            this.Monitor.Log(
                $"Usage: mfap_set <{MinMultiplier:0.##}-{MaxMultiplier:0.##}> | mfap_set <crops|animal|artisan|forage|roe|whitelist> <val> | mfap_set year [1|2|3 <val> | <y1> <y2> <y3>] | mfap_set global",
                LogLevel.Info
            );
        }

        private void OnIncludeCommand(string command, string[] args)
        {
            if (this.RejectIfFarmhandControlled())
                return;

            if (!this.TryResolveRuleArgument(args, out string rule))
                return;

            bool removedFromExclude = RemoveRule(LocalConfig.ExcludeItemIds, rule);
            bool added = AddRule(LocalConfig.IncludeItemIds, rule);

            this.SaveAndBroadcastLocalConfig();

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

            bool removedFromInclude = RemoveRule(LocalConfig.IncludeItemIds, rule);
            bool added = AddRule(LocalConfig.ExcludeItemIds, rule);

            this.SaveAndBroadcastLocalConfig();

            if (added)
            {
                string extra = removedFromInclude ? " (also removed from IncludeItemIds)" : string.Empty;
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
                ModConfig active = ActiveConfig;
                string source = IsHostSynced ? "host-synced" : "local";
                string includes = active.IncludeItemIds.Count > 0 ? string.Join(", ", active.IncludeItemIds) : "(none)";
                string excludes = active.ExcludeItemIds.Count > 0 ? string.Join(", ", active.ExcludeItemIds) : "(none)";

                this.Monitor.Log($"Active rules ({source}) — IncludeItemIds: {includes} | ExcludeItemIds: {excludes}", LogLevel.Info);
                return;
            }

            if (this.RejectIfFarmhandControlled())
                return;

            if (args.Length == 1 && args[0].Equals("clear", StringComparison.OrdinalIgnoreCase))
            {
                LocalConfig.IncludeItemIds.Clear();
                LocalConfig.ExcludeItemIds.Clear();
                this.SaveAndBroadcastLocalConfig();
                this.Monitor.Log("Cleared all IncludeItemIds and ExcludeItemIds rules.", LogLevel.Info);
                return;
            }

            if (args.Length >= 2 && args[0].Equals("remove", StringComparison.OrdinalIgnoreCase))
            {
                string rule = ItemRuleMatcher.NormalizeRule(string.Join(' ', args.Skip(1)));
                if (rule.Length == 0)
                {
                    this.Monitor.Log("Specify a rule to remove. Example: mfap_rules remove (O)812", LogLevel.Warn);
                    return;
                }

                bool removedInclude = RemoveRule(LocalConfig.IncludeItemIds, rule);
                bool removedExclude = RemoveRule(LocalConfig.ExcludeItemIds, rule);

                if (!removedInclude && !removedExclude)
                {
                    this.Monitor.Log($"Rule '{rule}' was not found in IncludeItemIds or ExcludeItemIds.", LogLevel.Warn);
                    return;
                }

                this.SaveAndBroadcastLocalConfig();
                this.Monitor.Log($"Removed '{rule}' from custom rules.", LogLevel.Info);
                return;
            }

            this.Monitor.Log("Usage: mfap_rules | mfap_rules remove <rule> | mfap_rules clear", LogLevel.Info);
        }

        private void OnReloadCommand(string command, string[] args)
        {
            if (this.RejectIfFarmhandControlled())
                return;

            LocalConfig = this.Helper.ReadConfig<ModConfig>();
            NormalizeConfig(LocalConfig);
            RebuildActiveMatchers();
            this.SyncDraftTogglesFromConfig();
            this.BroadcastConfigToFarmhands();

            this.Monitor.Log("Reloaded config.json from disk.", LogLevel.Info);
            this.LogCurrentStatus(LogLevel.Info);
        }

        private bool RejectIfFarmhandControlled()
        {
            if (!IsHostSynced)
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
                        "Hold an item in your active hotbar slot, or pass an ID/tag explicitly (e.g. '(O)812' or 'tag:forage_item').",
                        LogLevel.Warn
                    );
                    rule = string.Empty;
                    return false;
                }

                rule = GetHeldItemRule(Game1.player.ActiveObject);
                return rule.Length > 0;
            }

            rule = ItemRuleMatcher.NormalizeRule(string.Join(' ', args));
            if (rule.Length == 0)
            {
                this.Monitor.Log("Invalid rule. Pass a QualifiedItemId (e.g. '(O)812'), ItemId (e.g. '812'), or context tag (e.g. 'tag:forage_item').", LogLevel.Warn);
                return false;
            }

            return true;
        }

        private void LogCurrentStatus(LogLevel level)
        {
            ModConfig active = ActiveConfig;
            string source = this.GetConfigSourceLabel();
            string rulesSummary = $"Rules: +{ActiveIncludeMatcher.RuleCount} / -{ActiveExcludeMatcher.RuleCount}";

            if (active.UseYearScaling)
            {
                int currentYear = GetCurrentGameYear();
                float currentMult = GetYearMultiplier(active, currentYear);
                this.Monitor.Log(
                    $"Active ({source}, year scaling — Year {currentYear}: {FormatMultiplier(currentMult)}) " +
                    $"[Y1: {FormatMultiplier(active.Year1Multiplier)}, Y2: {FormatMultiplier(active.Year2Multiplier)}, Y3+: {FormatMultiplier(active.Year3PlusMultiplier)}] " +
                    $"(Crops: {active.IncludeCrops}, Animal: {active.IncludeAnimalProducts}, Artisan: {active.IncludeArtisanGoods}, Forage: {active.IncludeForage}, Roe: {active.IncludeFishPondRoe}) | {rulesSummary}.",
                    level
                );
            }
            else if (active.UseCategoryMultipliers)
            {
                string whitelistNote = ActiveIncludeMatcher.RuleCount > 0
                    ? $", Whitelist: {FormatMultiplier(active.PriceMultiplier)}"
                    : string.Empty;

                this.Monitor.Log(
                    $"Active ({source}, per-category mode) — Crops: {(active.IncludeCrops ? FormatMultiplier(active.CropsMultiplier) : "off")}, " +
                    $"Animal: {(active.IncludeAnimalProducts ? FormatMultiplier(active.AnimalProductsMultiplier) : "off")}, " +
                    $"Artisan: {(active.IncludeArtisanGoods ? FormatMultiplier(active.ArtisanGoodsMultiplier) : "off")}, " +
                    $"Forage: {(active.IncludeForage ? FormatMultiplier(active.ForageMultiplier) : "off")}, " +
                    $"Roe: {(active.IncludeFishPondRoe ? FormatMultiplier(active.FishPondRoeMultiplier) : "off")}{whitelistNote} | {rulesSummary}.",
                    level
                );
            }
            else
            {
                this.Monitor.Log(
                    $"Active ({source}, global mode) — Multiplier: {FormatMultiplier(active.PriceMultiplier)} " +
                    $"(Crops: {active.IncludeCrops}, Animal: {active.IncludeAnimalProducts}, Artisan: {active.IncludeArtisanGoods}, Forage: {active.IncludeForage}, Roe: {active.IncludeFishPondRoe}) | {rulesSummary}.",
                    level
                );
            }
        }

        private string GetConfigSourceLabel()
        {
            if (IsHostSynced)
                return "synced from host";

            if (Context.IsWorldReady && Context.IsMainPlayer && Context.IsMultiplayer)
            {
                int syncedPeers = this.Helper.Multiplayer
                    .GetConnectedPlayers()
                    .Count(p => !p.IsSplitScreen && p.GetMod(this.ModManifest.UniqueID) is not null);

                return syncedPeers > 0 ? $"host, {syncedPeers} farmhand(s) synced" : "host";
            }

            return "local";
        }

        private static void SellToStorePrice_Postfix(SObject __instance, ref int __result)
        {
            try
            {
                if (BypassPricePatch || __result <= 0 || __instance is null)
                    return;

                float? multiplier = GetEffectiveMultiplier(__instance, out _, out _);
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

        private static float? GetEffectiveMultiplier(SObject item, out ProductGroup group, out MatchReason reason)
        {
            ModConfig config = ActiveConfig;
            group = GetProductGroup(item);

            bool categoryEnabled = group switch
            {
                ProductGroup.Crops => config.IncludeCrops,
                ProductGroup.AnimalProducts => config.IncludeAnimalProducts,
                ProductGroup.ArtisanGoods => config.IncludeArtisanGoods,
                ProductGroup.Forage => config.IncludeForage,
                ProductGroup.FishPondRoe => config.IncludeFishPondRoe,
                _ => false
            };

            RuleSpecificity excludeSpec = ActiveExcludeMatcher.GetMatchSpecificity(item);
            RuleSpecificity includeSpec = ActiveIncludeMatcher.GetMatchSpecificity(item);

            if (excludeSpec != RuleSpecificity.None)
            {
                // A strictly more specific include rule (e.g. exact item or flavored ID) overrides a broader exclude rule (e.g. tag or base ID).
                // At equal or higher specificity, ExcludeItemIds always wins.
                if (includeSpec > excludeSpec)
                {
                    reason = MatchReason.Whitelist;
                    return ResolveMultiplier(config, group, categoryEnabled);
                }

                reason = MatchReason.Excluded;
                return null;
            }

            if (categoryEnabled)
            {
                reason = MatchReason.Category;
                return ResolveMultiplier(config, group, categoryEnabled: true);
            }

            if (includeSpec != RuleSpecificity.None)
            {
                reason = MatchReason.Whitelist;
                return ResolveMultiplier(config, group, categoryEnabled: false);
            }

            reason = MatchReason.None;
            return null;
        }

        private static float ResolveMultiplier(ModConfig config, ProductGroup group, bool categoryEnabled)
        {
            if (config.UseYearScaling)
                return GetYearMultiplier(config, GetCurrentGameYear());

            if (!config.UseCategoryMultipliers || !categoryEnabled)
                return config.PriceMultiplier;

            return group switch
            {
                ProductGroup.Crops => config.CropsMultiplier,
                ProductGroup.AnimalProducts => config.AnimalProductsMultiplier,
                ProductGroup.ArtisanGoods => config.ArtisanGoodsMultiplier,
                ProductGroup.Forage => config.ForageMultiplier,
                ProductGroup.FishPondRoe => config.FishPondRoeMultiplier,
                _ => config.PriceMultiplier
            };
        }

        private static int GetCurrentGameYear()
        {
            return Context.IsWorldReady ? Math.Max(1, Game1.year) : 1;
        }

        private static float GetYearMultiplier(ModConfig config, int year)
        {
            return year switch
            {
                <= 1 => config.Year1Multiplier,
                2 => config.Year2Multiplier,
                _ => config.Year3PlusMultiplier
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

        private static void RebuildActiveMatchers()
        {
            ModConfig active = ActiveConfig;
            ActiveIncludeMatcher = new ItemRuleMatcher(active.IncludeItemIds);
            ActiveExcludeMatcher = new ItemRuleMatcher(active.ExcludeItemIds);
        }

        private static void NormalizeConfig(ModConfig config)
        {
            if (config.UseYearScaling && config.UseCategoryMultipliers)
                config.UseCategoryMultipliers = false;

            config.PriceMultiplier = ClampMultiplier(config.PriceMultiplier);
            config.Year1Multiplier = ClampMultiplier(config.Year1Multiplier);
            config.Year2Multiplier = ClampMultiplier(config.Year2Multiplier);
            config.Year3PlusMultiplier = ClampMultiplier(config.Year3PlusMultiplier);
            config.CropsMultiplier = ClampMultiplier(config.CropsMultiplier);
            config.AnimalProductsMultiplier = ClampMultiplier(config.AnimalProductsMultiplier);
            config.ArtisanGoodsMultiplier = ClampMultiplier(config.ArtisanGoodsMultiplier);
            config.ForageMultiplier = ClampMultiplier(config.ForageMultiplier);
            config.FishPondRoeMultiplier = ClampMultiplier(config.FishPondRoeMultiplier);
            config.IncludeHeldItemKey ??= KeybindList.Parse("Add");
            config.ExcludeHeldItemKey ??= KeybindList.Parse("OemMinus");
            config.ClearRulesKey ??= KeybindList.Parse("LeftAlt + Delete");
            config.IncludeItemIds = ItemRuleMatcher.SanitizeRuleList(config.IncludeItemIds);
            config.ExcludeItemIds = ItemRuleMatcher.SanitizeRuleList(config.ExcludeItemIds);
        }

        private static string GetHeldItemRule(SObject held)
        {
            string qualifiedId = ItemRuleMatcher.NormalizeRule(held.QualifiedItemId);
            if (qualifiedId.Length == 0)
                return string.Empty;

            string? preservedId = ItemRuleMatcher.GetPreservedItemId(held);
            return preservedId is not null ? $"{qualifiedId}/{preservedId}" : qualifiedId;
        }

        private static void RemoveMatchingItemRules(List<string> list, SObject item)
        {
            string? preservedId = ItemRuleMatcher.GetPreservedItemId(item);
            if (preservedId is not null)
            {
                var baseData = ItemRegistry.GetData(item.QualifiedItemId);
                bool hasSpecificName =
                    !string.IsNullOrEmpty(item.Name) &&
                    !item.Name.Equals(baseData?.InternalName, StringComparison.OrdinalIgnoreCase);
                bool hasSpecificDisplayName =
                    !string.IsNullOrEmpty(item.DisplayName) &&
                    !item.DisplayName.Equals(baseData?.DisplayName, StringComparison.OrdinalIgnoreCase);

                list.RemoveAll(existing =>
                {
                    if (ItemRuleMatcher.TryParseFlavoredRule(existing, out string baseKey, out string rulePreservedId))
                    {
                        bool baseMatches =
                            (!string.IsNullOrEmpty(item.QualifiedItemId) && baseKey.Equals(item.QualifiedItemId, StringComparison.OrdinalIgnoreCase)) ||
                            (!string.IsNullOrEmpty(item.ItemId) && baseKey.Equals(item.ItemId, StringComparison.OrdinalIgnoreCase));

                        return baseMatches && rulePreservedId.Equals(preservedId, StringComparison.OrdinalIgnoreCase);
                    }

                    return (hasSpecificName && existing.Equals(item.Name, StringComparison.OrdinalIgnoreCase)) ||
                           (hasSpecificDisplayName && existing.Equals(item.DisplayName, StringComparison.OrdinalIgnoreCase));
                });

                return;
            }

            list.RemoveAll(existing =>
                (!string.IsNullOrEmpty(item.QualifiedItemId) && existing.Equals(item.QualifiedItemId, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(item.ItemId) && existing.Equals(item.ItemId, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(item.Name) && existing.Equals(item.Name, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(item.DisplayName) && existing.Equals(item.DisplayName, StringComparison.OrdinalIgnoreCase))
            );
        }

        private static bool AddRule(List<string> list, string normalizedRule)
        {
            if (list.Any(existing => existing.Equals(normalizedRule, StringComparison.OrdinalIgnoreCase)))
                return false;

            list.Add(normalizedRule);
            return true;
        }

        private static bool RemoveRule(List<string> list, string normalizedRule)
        {
            int removed = list.RemoveAll(existing => existing.Equals(normalizedRule, StringComparison.OrdinalIgnoreCase));
            return removed > 0;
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
