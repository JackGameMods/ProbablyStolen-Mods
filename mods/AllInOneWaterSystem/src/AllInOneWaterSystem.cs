using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace AllInOneWaterSystem
{
    public class ModEntry : IMod
    {
        public const string MOD_ID = "jackgamemods.all_in_one_water";

        // Legacy Mod IDs for seamless existing-save migration
        public const string LEGACY_UV_MOD_ID = "auto_uv_filter";
        public const string LEGACY_TANK_UNIFIED_ID = "auto_water_tank";
        public const string LEGACY_TANK_BASE_ID = "auto_water_tank_base";
        public const string LEGACY_TANK_HQ_ID = "auto_water_tank_hq";
        public const string LEGACY_TANK_PURE_ID = "auto_water_tank_pure";
        public const string LEGACY_TAG_COLLECTOR_DEVICE = "AUTO_WATER_COLLECTOR_DEVICE";

        // Clean-Room Quantitative Sales Jug item ID (30L base capacity so official transparent water fill levels display naturally; expands dynamically if a customer budget ever exceeds 30L)
        public const string SALES_JUG_ID = "jgm_sales_jug";
        public const int SALES_JUG_CAPACITY_ML = 30000;

        // Expanded Faucet Filter Grid & Water Tank Upgrade Cap constants
        public const int MIN_FILTER_GRID_COLS = 3;
        public const int DEFAULT_FILTER_GRID_COLS = 6;
        public const int MAX_FILTER_GRID_COLS = 12;
        public const int FILTER_GRID_ROWS = 6;

        public const int VANILLA_TANK_MAX_ML = 50000;
        public const int DEFAULT_TANK_MAX_LITERS = 500;
        public const int MAX_SAFE_TANK_LITERS = 2000;

        // Faucet equipment persistence keys (compatible with AutoUVFilter v2/v3 keys)
        public const string KEY_LEGACY_MOUNTED = "faucet_uv_mounted";
        public const string KEY_UV_SLOT_V2 = "faucet_uv_slot_v2";
        public const string KEY_FILTER_GRID_V2 = "faucet_filter_grid_v2";
        public const string KEY_TABLET_GRID_V2 = "faucet_tablet_grid_v2";
        public const string KEY_UV_ITEMS = "faucet_uv_items_v3";
        public const string KEY_FILTER_ITEMS = "faucet_filter_items_v3";
        public const string KEY_TABLET_ITEMS = "faucet_tablet_items_v3";

        // Third-party faucet mod integration IDs (zero reflection, caps=none)
        public const string MOD_ID_FAUCET_FILTER = "faucet_filter";
        public const string MOD_ID_DIRECT_WATER_SUPPLY = "direct_water_supply";
        public const string DWS_UPGRADE_GHOST = "direct_water_supply.base";
        public const string DWS_UPGRADE_BASE = "direct_water_supply.quality";
        public const string DWS_UPGRADE_QUALITY = "direct_water_supply.pure";
        public const string DWS_DATA_SELECTED_WATER = "selected_water";

        // Persistent receive-tier tags on vanilla water_tank (compatible with AutoWaterCollector tags for modes 1..3)
        public const string TAG_COLLECTOR_BASE = "AUTO_WATER_COLLECTOR_BASE";
        public const string TAG_COLLECTOR_HQ = "AUTO_WATER_COLLECTOR_HQ";
        public const string TAG_COLLECTOR_PURE = "AUTO_WATER_COLLECTOR_PURE";
        public const string TAG_COLLECTOR_GHOST = "AUTO_WATER_COLLECTOR_GHOST";
        public const string TAG_COLLECTOR_RUST = "AUTO_WATER_COLLECTOR_RUST";
        public const string TAG_COLLECTOR_GUTTER = "AUTO_WATER_COLLECTOR_GUTTER";

        // Persistent ship-tier tags on water_purifier and moisture_farm
        public const string TAG_SHIP_BASE = "AUTO_WATER_SHIP_BASE";
        public const string TAG_SHIP_HQ = "AUTO_WATER_SHIP_HQ";
        public const string TAG_SHIP_PURE = "AUTO_WATER_SHIP_PURE";
        public const string TAG_SHIP_ANY = "AUTO_WATER_SHIP_ANY";

        // Persistent per-container auto-refill from faucet tags (water tanks & ordinary water bottles)
        public const string TAG_AUTO_REFILL_FAUCET = "JGM_AUTO_REFILL_FAUCET";
        public const string TAG_AUTO_REFILL_SKIP_UV = "JGM_AUTO_REFILL_SKIP_UV";
        public const string TAG_AUTO_REFILL_SKIP_FILTER = "JGM_AUTO_REFILL_SKIP_FILTER";

        // Chemistry & Pin Exclusion reason codes (zero reflection, caps=none)
        public const int EXCLUDE_NONE = 0;
        public const int EXCLUDE_CHEMISTRY_LIQUID = 1;
        public const int EXCLUDE_CHEMISTRY_CONTAINER = 2;
        public const int EXCLUDE_CHEMISTRY_HOST = 3;
        public const int EXCLUDE_PINNED_ITEM = 4;
        public const int EXCLUDE_PINNED_STORAGE = 5;

        private static readonly Color COLOR_SUB_TOGGLE_LOCKED = new Color(0.48f, 0.52f, 0.58f, 1f);

        // 6-tier vivid palette (WaterFeatureHelper indices: 0=Pure, 1=HQ, 2=Base, 3=Ghost, 4=Rust, 5=Gutterflow)
        private static readonly Color COLOR_OFF = new Color(0.55f, 0.60f, 0.68f, 1f);
        private static readonly Color[] TIER_COLORS = new Color[]
        {
            new Color(0.18f, 0.90f, 1.00f, 1f), // 0: Pure Water - Ice Crystal Cyan
            new Color(0.18f, 0.94f, 0.44f, 1f), // 1: High Quality Water - Emerald Green
            new Color(1.00f, 0.86f, 0.20f, 1f), // 2: Base Water - Bright Gold
            new Color(0.80f, 0.34f, 1.00f, 1f), // 3: Ghostwater - Neon Purple
            new Color(1.00f, 0.42f, 0.14f, 1f), // 4: Rustwater - Rust Orange
            new Color(0.78f, 0.16f, 0.18f, 1f)  // 5: Gutterflow - Deep Crimson
        };

        private static Harmony _harmony;

        // =====================================================================
        // ModConfig Entries (27 Granular Settings across 5 Localized Sections)
        // =====================================================================
        private static ConfigEntry<bool> _cfgEnabled;
        private static ConfigEntry<bool> _cfgFixDragOverlay;
        private static ConfigEntry<bool> _cfgFixStuckAudio;

        private static ConfigEntry<bool> _cfgFaucetPurifyEnabled;
        private static ConfigEntry<bool> _cfgFaucetAutoRefill;
        private static ConfigEntry<int> _cfgFaucetFilterGridCols;
        private static ConfigEntry<bool> _cfgFaucetAutoEjectDepleted;
        private static ConfigEntry<bool> _cfgFaucetAutoReceiveHydroreed;

        private static ConfigEntry<bool> _cfgTankAutoCollectEnabled;
        private static ConfigEntry<int> _cfgTankMaxCapacityLiters;
        private static ConfigEntry<bool> _cfgPurifierAutoShipEnabled;
        private static ConfigEntry<bool> _cfgMoistureFarmAutoShipEnabled;
        private static ConfigEntry<bool> _cfgEvaporatorAutoShipEnabled;
        private static ConfigEntry<bool> _cfgHydroponicAutoShipEnabled;

        private static ConfigEntry<bool> _cfgSalesJugEnabled;
        private static ConfigEntry<bool> _cfgSalesJugCapToBudget;
        private static ConfigEntry<bool> _cfgSalesJugOneClickFill;
        private static ConfigEntry<bool> _cfgSalesJugPreferHighestPurity;

        private static ConfigEntry<bool> _cfgVividContainerColors;
        private static ConfigEntry<bool> _cfgVividPurifierColors;
        private static ConfigEntry<bool> _cfgVividMoistureFarmColors;
        private static ConfigEntry<bool> _cfgVividEvaporatorColors;
        private static ConfigEntry<bool> _cfgVividHydroponicColors;
        private static ConfigEntry<bool> _cfgVividTankColors;
        private static ConfigEntry<bool> _cfgVividSalesJugColors;
        private static ConfigEntry<bool> _cfgDirectPourMachines;
        private static ConfigEntry<bool> _cfgDirectUseWaterSupplies;

        public static bool Enabled { get { return _cfgEnabled == null || _cfgEnabled.Value; } }
        public static bool FixDragOverlay { get { return Enabled && (_cfgFixDragOverlay == null || _cfgFixDragOverlay.Value); } }
        public static bool FixStuckAudio { get { return Enabled && (_cfgFixStuckAudio == null || _cfgFixStuckAudio.Value); } }

        public static bool FaucetPurifyEnabled { get { return Enabled && (_cfgFaucetPurifyEnabled == null || _cfgFaucetPurifyEnabled.Value); } }
        public static bool FaucetAutoRefill { get { return Enabled && (_cfgFaucetAutoRefill == null || _cfgFaucetAutoRefill.Value); } }
        public static int FaucetFilterGridCols
        {
            get
            {
                int cols = (_cfgFaucetFilterGridCols != null) ? _cfgFaucetFilterGridCols.Value : DEFAULT_FILTER_GRID_COLS;
                if (cols < MIN_FILTER_GRID_COLS) cols = MIN_FILTER_GRID_COLS;
                if (cols > MAX_FILTER_GRID_COLS) cols = MAX_FILTER_GRID_COLS;
                return cols;
            }
        }
        public static bool FaucetAutoEjectDepleted { get { return FaucetPurifyEnabled && (_cfgFaucetAutoEjectDepleted == null || _cfgFaucetAutoEjectDepleted.Value); } }
        public static bool FaucetAutoReceiveHydroreed { get { return FaucetPurifyEnabled && (_cfgFaucetAutoReceiveHydroreed == null || _cfgFaucetAutoReceiveHydroreed.Value); } }

        public static bool ShouldAutoEjectFilter(bool enabled, bool isRegenerating, int durability)
        {
            return enabled && !isRegenerating && durability <= 0;
        }

        public static bool ShouldAutoReceiveHydroreedFilter(bool enabled, string identifier, int durability)
        {
            return enabled && identifier == "hydroreed_filter" && durability > 0;
        }

        public static bool TankAutoCollectEnabled { get { return Enabled && (_cfgTankAutoCollectEnabled == null || _cfgTankAutoCollectEnabled.Value); } }
        public static int TankMaxCapacityMl
        {
            get
            {
                int liters = (_cfgTankMaxCapacityLiters != null) ? _cfgTankMaxCapacityLiters.Value : DEFAULT_TANK_MAX_LITERS;
                if (liters < 50) liters = 50;
                if (liters > MAX_SAFE_TANK_LITERS) liters = MAX_SAFE_TANK_LITERS;
                return liters * 1000;
            }
        }

        public static int ComputeUpgradedTankCapacityMl(int currentMl, int addMl, int maxMl)
        {
            if (maxMl < VANILLA_TANK_MAX_ML) maxMl = VANILLA_TANK_MAX_ML;
            int hardMaxMl = MAX_SAFE_TANK_LITERS * 1000;
            if (maxMl > hardMaxMl) maxMl = hardMaxMl;
            if (currentMl >= maxMl) return currentMl;
            if (addMl <= 0) return currentMl;
            long next = (long)currentMl + (long)addMl;
            if (next > maxMl) next = maxMl;
            return (int)next;
        }
        public static bool PurifierAutoShipEnabled { get { return Enabled && (_cfgPurifierAutoShipEnabled == null || _cfgPurifierAutoShipEnabled.Value); } }
        public static bool MoistureFarmAutoShipEnabled { get { return Enabled && (_cfgMoistureFarmAutoShipEnabled == null || _cfgMoistureFarmAutoShipEnabled.Value); } }
        public static bool EvaporatorAutoShipEnabled { get { return Enabled && (_cfgEvaporatorAutoShipEnabled == null || _cfgEvaporatorAutoShipEnabled.Value); } }
        public static bool HydroponicAutoShipEnabled { get { return Enabled && (_cfgHydroponicAutoShipEnabled == null || _cfgHydroponicAutoShipEnabled.Value); } }

        public static bool SalesJugEnabled { get { return Enabled && (_cfgSalesJugEnabled == null || _cfgSalesJugEnabled.Value); } }
        public static bool SalesJugCapToBudget { get { return _cfgSalesJugCapToBudget == null || _cfgSalesJugCapToBudget.Value; } }
        public static bool SalesJugOneClickFill { get { return _cfgSalesJugOneClickFill == null || _cfgSalesJugOneClickFill.Value; } }
        public static bool SalesJugPreferHighestPurity { get { return _cfgSalesJugPreferHighestPurity == null || _cfgSalesJugPreferHighestPurity.Value; } }

        public static bool VividContainerColors { get { return Enabled && _cfgVividContainerColors != null && _cfgVividContainerColors.Value; } }
        public static bool VividPurifierColors { get { return Enabled && _cfgVividPurifierColors != null && _cfgVividPurifierColors.Value; } }
        public static bool VividMoistureFarmColors { get { return Enabled && _cfgVividMoistureFarmColors != null && _cfgVividMoistureFarmColors.Value; } }
        public static bool VividEvaporatorColors { get { return Enabled && _cfgVividEvaporatorColors != null && _cfgVividEvaporatorColors.Value; } }
        public static bool VividHydroponicColors { get { return Enabled && _cfgVividHydroponicColors != null && _cfgVividHydroponicColors.Value; } }
        public static bool VividTankColors { get { return Enabled && _cfgVividTankColors != null && _cfgVividTankColors.Value; } }
        public static bool VividSalesJugColors { get { return Enabled && _cfgVividSalesJugColors != null && _cfgVividSalesJugColors.Value; } }
        public static bool DirectPourMachines { get { return Enabled && (_cfgDirectPourMachines == null || _cfgDirectPourMachines.Value); } }
        public static bool DirectUseWaterSupplies { get { return Enabled && (_cfgDirectUseWaterSupplies == null || _cfgDirectUseWaterSupplies.Value); } }

        // =====================================================================
        // Runtime State & Caches (Cleared safely on LoadGame / OnDisable)
        // =====================================================================
        private static bool _isApplyingPurify;
        private static bool _faucetDispensingPending;
        private static bool _isRefillingFromFaucet;
        private static bool _isSimulatingPrice;
        private static bool _isInternalTransfer;
        private static bool _isLoadingGame;
        private static bool _isLoadingFaucet;
        private static bool _faucetContentsLoaded;
        private static bool _handledCurrentLoadCycle;
        private static bool _isSyncingSalesJug;
        private static int _transferAllToInvDepth;
        private static int _batchWaterAudioDepth;
        private static bool _batchFaucetAudioPlayed;

        public static bool IsSimulatingPrice { get { return _isSimulatingPrice; } }
        public static bool IsInternalTransfer { get { return _isInternalTransfer; } }
        public static bool IsLoadingGame { get { return _isLoadingGame; } }
        public static void SetLoadingGame(bool loading) { _isLoadingGame = loading; }
        public static void ResetLoadCycleFlag() { _handledCurrentLoadCycle = false; }
        public static void EnterTransferAllToInv() { _transferAllToInvDepth++; }
        public static void ExitTransferAllToInv() { if (_transferAllToInvDepth > 0) _transferAllToInvDepth--; }
        public static void BeginBatchWaterAudio()
        {
            if (_batchWaterAudioDepth == 0)
            {
                _batchFaucetAudioPlayed = false;
            }
            _batchWaterAudioDepth++;
        }
        public static void EndBatchWaterAudio()
        {
            if (_batchWaterAudioDepth > 0) _batchWaterAudioDepth--;
            if (_batchWaterAudioDepth == 0)
            {
                _batchFaucetAudioPlayed = false;
            }
        }
        public static bool ShouldPlayFaucetAudio(bool inBatch, bool alreadyPlayedInBatch)
        {
            return !inBatch || !alreadyPlayedInBatch;
        }
        public static bool ShouldAllowBatchFaucetAudio(int batchDepth, bool alreadyPlayedInBatch)
        {
            return batchDepth <= 0 || !alreadyPlayedInBatch;
        }
        public static bool ConsumeBatchFaucetAudioPermit()
        {
            if (!ShouldAllowBatchFaucetAudio(_batchWaterAudioDepth, _batchFaucetAudioPlayed))
            {
                return false;
            }
            if (_batchWaterAudioDepth > 0)
            {
                _batchFaucetAudioPlayed = true;
            }
            return true;
        }
        public static bool IsFaucetFilterModActive()
        {
            return IsModActive(MOD_ID_FAUCET_FILTER);
        }
        public static bool IsDirectWaterSupplyModActive()
        {
            return IsModActive(MOD_ID_DIRECT_WATER_SUPPLY);
        }
        public static bool ShouldManageFaucetWindowEval(bool faucetPurifyEnabled, bool faucetFilterModActive)
        {
            return faucetPurifyEnabled && !faucetFilterModActive;
        }
        public static bool ShouldManageFaucetWindow()
        {
            return ShouldManageFaucetWindowEval(FaucetPurifyEnabled, IsFaucetFilterModActive());
        }
        public static bool IsOwnFaucetWindow(PixelWindow win)
        {
            return win != null && win == _faucetContentWindow;
        }
        public static bool ShouldBlockFaucetOpenAction(bool manageFaucetWindow, bool isOwnFaucetWindow)
        {
            return !manageFaucetWindow && isOwnFaucetWindow;
        }
        public static bool ShouldAttachFaucetForFactoryResult(bool manageFaucetWindow, bool storeReady, bool currentStoreFaucetIsNull, bool isSameAsStoreFaucet)
        {
            return manageFaucetWindow && storeReady && (currentStoreFaucetIsNull || isSameAsStoreFaucet);
        }
        public static int ComputeDirectWaterSupplyPurity(int todayRustwaterPurity, int minPurity, int maxPurity)
        {
            int clamped = todayRustwaterPurity;
            if (clamped < 9000) clamped = 9000;
            if (clamped > 9150) clamped = 9150;
            return minPurity + ((clamped - 9000) * (maxPurity - minPurity)) / 150;
        }
        public static bool ShouldMigrateLiveFaucetItemsOnRebuild(bool hasPrevWindow, bool prevWindowHandlerAlive)
        {
            return hasPrevWindow && prevWindowHandlerAlive;
        }
        public static bool DidItemMoveIntoTargetInventory(
            int remainingUnaccepted,
            int currentUnitCount,
            bool parentEqualsTarget,
            bool hadPrevParent,
            bool parentChangedFromPrev)
        {
            return remainingUnaccepted <= 0
                || currentUnitCount <= 0
                || parentEqualsTarget
                || (hadPrevParent && parentChangedFromPrev);
        }
        public static int ResolveFaucetTapGrade(string dwsKey)
        {
            if (dwsKey == "ultrapure" || dwsKey == "pure") return 0;
            if (dwsKey == "base") return 2;
            if (dwsKey == "ghost") return 3;
            return 1;
        }
        public static bool UsesBaseWaterContaminantDistribution(int tapGrade)
        {
            return tapGrade == 2;
        }
        public static int ComputeAddWaterPartsFromPurity(int sampleTotal, int rawPurity)
        {
            if (sampleTotal <= 0 || rawPurity <= 0) return 0;
            int waterParts = (int)(((long)sampleTotal * (long)rawPurity + 9999L) / 10000L);
            if (waterParts < 0) waterParts = 0;
            if (waterParts > sampleTotal) waterParts = sampleTotal;
            return waterParts;
        }
        public static string ResolveDirectWaterSupplyKey(
            bool rustUnlocked,
            bool ghostUpgradeUnlocked,
            bool baseUpgradeUnlocked,
            bool qualityUpgradeUnlocked,
            bool allowPureWater,
            string savedSelectedKey)
        {
            if (!rustUnlocked) return null;
            if (qualityUpgradeUnlocked)
            {
                if (!string.IsNullOrEmpty(savedSelectedKey))
                {
                    if (savedSelectedKey == "gutterflow" || savedSelectedKey == "rust"
                        || savedSelectedKey == "ghost" || savedSelectedKey == "base"
                        || savedSelectedKey == "quality")
                    {
                        return savedSelectedKey;
                    }
                    if (allowPureWater && (savedSelectedKey == "pure" || savedSelectedKey == "ultrapure"))
                    {
                        return savedSelectedKey;
                    }
                }
                return "quality";
            }
            if (baseUpgradeUnlocked) return "base";
            if (ghostUpgradeUnlocked) return "ghost";
            return null;
        }
        public static bool ShouldBlockTransferAllItemId(string identifier, bool inTransferAll)
        {
            return inTransferAll && identifier == SALES_JUG_ID;
        }
        public static bool ShouldBlockTransferAllItem(GraphNodeStorage currentNode, GameItem item)
        {
            if (!Enabled || _transferAllToInvDepth <= 0 || item == null || item.identifier != SALES_JUG_ID)
                return false;
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry != null && currentNode == entry.backInvinvElement)
                return false;
            return true;
        }

        // Faucet window inventories & controls
        private static GameSlotInventory _uvSlot;
        private static GameGridInventory _filterGrid;
        private static MachineryRadioButton _faucetAutoEjectToggle;
        private static MachineryRadioButton _faucetAutoReceiveToggle;
        private static MachineryRadioList _faucetDirectSupplyRadio;
        private static bool _faucetHasDirectSupplyPanel;
        private static bool _faucetDirectSupplyAllowPure;
        private static PixelWindow _faucetContentWindow;
        private static PixelWindow _dwsStandbyWindow;
        private static ConfigEntry<bool> _hookedDwsAllowPureCfg;
        private static GameItem _attachedFaucet;
        private static int _filterGridCols;
        private static readonly HashSet<GameItem> _hookedFaucets = new HashSet<GameItem>();

        // Machine & Tank UI / Visual tracking (in-memory only, never persistent tags)
        private static readonly HashSet<GameItem> _attachedPurifiers = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _attachedMoistureFarms = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _attachedEvaporators = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _attachedHydroponics = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _attachedTankWindows = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _attachedBottleWindows = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _ownCreatedBottleWindows = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _pendingEmptyRefillOnWindowClose = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _hookedPurifierVisuals = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _hookedMoistureVisuals = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _hookedEvaporatorVisuals = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _hookedHydroponicVisuals = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _hookedTankVisuals = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _hookedSupplyContainers = new HashSet<GameItem>();
        private static readonly HashSet<string> _loggedNeutralFillMisses = new HashSet<string>();

        private static readonly Dictionary<GameItem, MachineryRadioList> _purifierRadios = new Dictionary<GameItem, MachineryRadioList>();
        private static readonly Dictionary<GameItem, MachineryRadioList> _moistureRadios = new Dictionary<GameItem, MachineryRadioList>();
        private static readonly Dictionary<GameItem, MachineryRadioList> _evaporatorRadios = new Dictionary<GameItem, MachineryRadioList>();
        private static readonly Dictionary<GameItem, MachineryRadioList> _hydroponicRadios = new Dictionary<GameItem, MachineryRadioList>();
        private static readonly Dictionary<GameItem, MachineryRadioList> _tankRadios = new Dictionary<GameItem, MachineryRadioList>();
        private static readonly Dictionary<GameItem, MachineryRadioButton> _tankRefillToggles = new Dictionary<GameItem, MachineryRadioButton>();
        private static readonly Dictionary<GameItem, MachineryRadioButton> _tankSkipUvToggles = new Dictionary<GameItem, MachineryRadioButton>();
        private static readonly Dictionary<GameItem, MachineryRadioButton> _tankSkipFilterToggles = new Dictionary<GameItem, MachineryRadioButton>();
        private static readonly Dictionary<GameItem, MachineryRadioButton> _bottleRefillToggles = new Dictionary<GameItem, MachineryRadioButton>();
        private static readonly Dictionary<GameItem, MachineryRadioButton> _bottleSkipUvToggles = new Dictionary<GameItem, MachineryRadioButton>();
        private static readonly Dictionary<GameItem, MachineryRadioButton> _bottleSkipFilterToggles = new Dictionary<GameItem, MachineryRadioButton>();

        // Procedural & extracted sprite caches
        private static Sprite _cachedUvSprite;
        private static bool _purifierMaskAttempted;
        private static Sprite _purifierTubeMaskSprite;
        private static bool _moistureMaskAttempted;
        private static Sprite _moistureMaskSprite;
        private static bool _evaporatorMaskAttempted;
        private static Sprite _evaporatorMaskSprite;
        private static bool _hydroponicMaskAttempted;
        private static Sprite _hydroponicMaskSprite;
        private static bool _tankSpritesBuilt;
        private static Sprite _tankBadgeSprite;
        private static Sprite[] _tankFillSprites;
        private static readonly Dictionary<string, Sprite> _neutralContainerFillSprites = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> _cachedAtlasSprites = new Dictionary<string, Sprite>();
        private static Func<GameItem, List<ItemSpriteModifier>> _salesJugSpriteModifierFunc;
        private static Func<GameItem, List<ItemSpriteModifier>> _generalContainerSpriteModifierFunc;
        private static readonly List<Graphic> _reusableGraphics = new List<Graphic>(16);

        // Cached water liquid index & client/capacity/preview caches for O(1) sales jug performance
        private static int _cachedWaterLiquidIndex = -2;
        private static StoreClient _lastProbedWaterClient;
        private static int _lastProbedWaterClientTierMask;
        private static bool _previewRefPartsValid;
        private static bool _previewRefPartsPreferHigh;
        private static int _previewRefPartsClientMask = -1;
        private static int[] _cachedPreviewRefParts;
        private static int _cachedPreviewRefPurity = -1;

        private static GameItem _capSyncJug;
        private static StoreClient _capSyncClient;
        private static int _capSyncVol = -1;
        private static int _capSyncRemBudget = -1;
        private static long _capSyncDealProbe = -1L;
        private static int _capSyncRefPurity = -1;
        private static int _capSyncAppliedCap = -1;
        private static string _capSyncVisualStep;
        private static int _capSyncVisualTier = -2;

        // Drag & select stability state (anti-bounce, hologram hover guard, tint restore guard)
        private static bool _inRestoreSpriteColors;

        // Per-frame tooltip budget cache to eliminate micro-stutter while hovering/dragging over sales jug
        private static int _cachedTooltipFrame = -1;
        private static GameItem _cachedTooltipJug;
        private static int _cachedTooltipRemBudget;
        private static long _cachedTooltipCurPrice;

        // Cached vanilla water_tank metadata for legacy save migration
        private static string _vanillaTankName;
        private static string _vanillaTankDesc;

        // =====================================================================
        // Lifecycle & Configuration
        // =====================================================================
        public void Init(ModManifest modManifest)
        {
            ModConfig cfg = ModHelper.GetConfig(modManifest.ID);
            if (cfg == null) return;

            string secGeneral = "sec_general";
            string secFaucet = "sec_faucet";
            string secLogistics = "sec_logistics";
            string secSalesJug = "sec_sales_jug";
            string secVisuals = "sec_visuals";

            _cfgEnabled = cfg.Define("enabled", true, secGeneral,
                delegate { return L("cfg_enabled", "啟用水商一條龍系統"); },
                delegate { return L("cfg_enabled_desc", "模組總開關。關閉時暫停本模組所有自動化與視覺功能。"); }, false);

            _cfgFixDragOverlay = cfg.Define("fix_drag_overlay", true, secGeneral,
                delegate { return L("cfg_fix_drag_overlay", "修復拖曳中斷與指示條分離問題"); },
                delegate { return L("cfg_fix_drag_overlay_desc", "修復遊戲原生疊加圖層阻擋滑鼠射線導致拖曳中斷，以及拖曳時指示條懸浮於原格位的問題。"); }, false);

            _cfgFixStuckAudio = cfg.Define("fix_stuck_audio", true, secGeneral,
                delegate { return L("cfg_fix_stuck_audio", "修復讀檔後卡住持續音效問題"); },
                delegate { return L("cfg_fix_stuck_audio_desc", "讀檔進入店鋪時自動重置並停止異常卡住的非環境音效通道（例如需手動倒水才會消失的殘留音效）。"); }, false);

            _cfgFaucetPurifyEnabled = cfg.Define("faucet_purify_enabled", true, secFaucet,
                delegate { return L("cfg_faucet_purify_enabled", "啟用水龍頭淨水裝備視窗與自動淨化"); },
                delegate { return L("cfg_faucet_purify_enabled_desc", "雙擊牆上水龍頭可開啟紫外線燈、濾水器與淨水片插槽，裝入裝備後接水時自動依序過濾、殺菌與投片（高級濾水器過夜自動回耐久）。"); }, false);

            _cfgFaucetAutoRefill = cfg.Define("faucet_auto_refill_on_tank_pour", true, secFaucet,
                delegate { return L("cfg_faucet_auto_refill", "倒入儲水槽清空水瓶後自動從水龍頭補水"); },
                delegate { return L("cfg_faucet_auto_refill_desc", "手持水瓶或水桶倒入儲水槽並清空時，自動從已解鎖的水龍頭補滿並套用水龍頭淨化。"); }, false);

            _cfgFaucetFilterGridCols = cfg.Define("faucet_filter_grid_cols", DEFAULT_FILTER_GRID_COLS, secFaucet,
                delegate { return L("cfg_faucet_filter_cols", "水龍頭濾水器格子欄數（寬度）"); },
                MIN_FILTER_GRID_COLS, MAX_FILTER_GRID_COLS,
                delegate { return L("cfg_faucet_filter_cols_desc", "擴大水龍頭濾水器插槽寬度（高度固定 6 格，每欄可放 2 支濾水器；預設 6 欄＝12 支，最高 12 欄＝24 支，調整後即時生效）。"); }, false);

            _cfgFaucetAutoEjectDepleted = cfg.Define("faucet_auto_eject_depleted", true, secFaucet,
                delegate { return L("cfg_faucet_auto_eject", "用完的消耗性濾芯自動退回物品欄"); },
                delegate { return L("cfg_faucet_auto_eject_desc", "水培蘆葦濾芯、一般濾水器等不會過夜自回耐久的濾芯耗盡（0 耐久）時，自動移出濾水器槽並退回物品欄（滿則放後櫃檯）；高級自回耐久濾水器保留在槽內。"); }, false);

            _cfgFaucetAutoReceiveHydroreed = cfg.Define("faucet_auto_receive_hydroreed", true, secFaucet,
                delegate { return L("cfg_faucet_auto_receive_hydroreed", "自動從水耕箱接收水培蘆葦濾芯"); },
                delegate { return L("cfg_faucet_auto_receive_hydroreed_desc", "過夜收成或濾芯槽出現空位時，自動將水耕箱輸出格內的新鮮水培蘆葦濾芯收入水龍頭濾水器槽。"); }, false);

            _cfgTankAutoCollectEnabled = cfg.Define("tank_auto_collect_enabled", true, secLogistics,
                delegate { return L("cfg_tank_auto_collect", "啟用原生儲水槽雙擊設定與自動接收"); },
                delegate { return L("cfg_tank_auto_collect_desc", "直接賦予遊戲內原生儲水槽雙擊設定視窗（支援 6 種水質自動接收與立即蒐集按鈕），無須額外購買模組水桶。"); }, false);

            _cfgTankMaxCapacityLiters = cfg.Define("tank_max_capacity_liters", DEFAULT_TANK_MAX_LITERS, secLogistics,
                delegate { return L("cfg_tank_max_capacity_liters", "儲水槽金屬升級容量上限（公升）"); },
                50, MAX_SAFE_TANK_LITERS,
                delegate { return L("cfg_tank_max_capacity_liters_desc", "提高以廢金屬或金屬錠升級原生儲水槽的最大容量上限（原版為 50L；預設提高至 500L，最高可調至 2000L）。"); }, false);

            _cfgPurifierAutoShipEnabled = cfg.Define("purifier_auto_ship_enabled", true, secLogistics,
                delegate { return L("cfg_purifier_auto_ship", "啟用淨水器自動出貨面板"); },
                delegate { return L("cfg_purifier_auto_ship_desc", "在淨水器視窗附加目標水質自動出貨設定與立即出貨按鈕，睡覺結算後自動送入對應儲水槽。"); }, false);

            _cfgMoistureFarmAutoShipEnabled = cfg.Define("moisture_farm_auto_ship_enabled", true, secLogistics,
                delegate { return L("cfg_moisture_auto_ship", "啟用產水器自動出貨面板"); },
                delegate { return L("cfg_moisture_auto_ship_desc", "在產水器視窗附加自動出貨面板（支援指定水質或自動配對任意儲水槽），過夜產水後自動歸倉。"); }, false);

            _cfgEvaporatorAutoShipEnabled = cfg.Define("evaporator_auto_ship_enabled", true, secLogistics,
                delegate { return L("cfg_evaporator_auto_ship", "啟用蒸發器（蒸餾純水）自動出貨與空瓶補水"); },
                delegate { return L("cfg_evaporator_auto_ship_desc", "在蒸發器視窗附加自動出貨面板：裝上「+品質」模組並於「餾出液」放入空桶即可蒸餾回收 100% 純水，過夜自動將餾出液送入儲水槽，且若「容器」輸入瓶已完全蒸乾無化學殘留則自動從水龍頭補水。"); }, false);

            _cfgHydroponicAutoShipEnabled = cfg.Define("hydroponic_auto_ship_enabled", true, secLogistics,
                delegate { return L("cfg_hydroponic_auto_ship", "啟用水耕箱（水蘆葦淨水）自動出貨與補水"); },
                delegate { return L("cfg_hydroponic_auto_ship_desc", "在水耕箱視窗附加自動出貨面板：種植水蘆葦（或具淨水基因植物）將水格內的水淨化達標後，過夜自動送入對應儲水槽並從水龍頭補滿新水，同時支援將收割的水蘆葦濾芯放入水龍頭過濾槽。"); }, false);

            _cfgSalesJugEnabled = cfg.Define("sales_jug_enabled", true, secSalesJug,
                delegate { return L("cfg_sales_jug_enabled", "啟用定量售水專用桶自動放置與回收"); },
                delegate { return L("cfg_sales_jug_enabled_desc", "收購水的顧客到訪時自動在櫃檯放置售水專用桶；未售出離開時自動將餘水退回儲水槽並回收空桶。"); }, false);

            _cfgSalesJugCapToBudget = cfg.Define("sales_jug_cap_to_budget", true, secSalesJug,
                delegate { return L("cfg_sales_jug_cap_budget", "倒水入售水桶時自動截斷至顧客剩餘預算"); },
                delegate { return L("cfg_sales_jug_cap_budget_desc", "將水倒入定量售水桶時，自動計算議價倍率、香水與事件加成，精準截斷水量使售價不超過顧客剩餘預算。"); }, false);

            _cfgSalesJugOneClickFill = cfg.Define("sales_jug_one_click_fill", true, secSalesJug,
                delegate { return L("cfg_sales_jug_one_click", "雙擊售水桶一鍵從儲水槽精準抽水／退水"); },
                delegate { return L("cfg_sales_jug_one_click_desc", "雙擊櫃檯上的定量售水桶即可自動從店內儲水槽抽水至顧客預算上限；若調高議價導致超額，再次雙擊可自動將超額水量退回儲水槽。"); }, false);

            _cfgSalesJugPreferHighestPurity = cfg.Define("sales_jug_prefer_highest_purity", true, secSalesJug,
                delegate { return L("cfg_sales_jug_prefer_pure", "一鍵抽水時優先抽取最高純度儲水槽"); },
                delegate { return L("cfg_sales_jug_prefer_pure_desc", "開啟時優先抽取純水／優質水等高單價儲水槽；關閉時優先清出低純度儲水槽。"); }, false);

            _cfgVividContainerColors = cfg.Define("vivid_container_colors", false, secVisuals,
                delegate { return L("cfg_vivid_containers", "一般水桶、水瓶與機器內儲水容器 6 階鮮明配色"); },
                delegate { return L("cfg_vivid_containers_desc", "讓所有一般透明水桶、水瓶、濾水壺及機器內的儲水容器同步顯示 6 階鮮明水質顏色（混合化學藥劑或酒類時自動保留原版液體顏色）。"); }, false);

            _cfgVividPurifierColors = cfg.Define("vivid_purifier_colors", false, secVisuals,
                delegate { return L("cfg_vivid_purifier", "淨水器燈管 6 階水質鮮明配色"); },
                delegate { return L("cfg_vivid_purifier_desc", "依內部水瓶目前水質為淨水器燈管動態著色（純水冰藍／優質翠綠／基礎金黃／幽靈紫／鐵鏽橘／溝渠紅）。"); }, false);

            _cfgVividMoistureFarmColors = cfg.Define("vivid_moisture_farm_colors", false, secVisuals,
                delegate { return L("cfg_vivid_moisture", "產水器 6 階水質鮮明配色"); },
                delegate { return L("cfg_vivid_moisture_desc", "依內部水瓶目前水質為產水器冷凝視窗動態著色。"); }, false);

            _cfgVividEvaporatorColors = cfg.Define("vivid_evaporator_colors", false, secVisuals,
                delegate { return L("cfg_vivid_evaporator", "蒸發器（餾出液）6 階水質鮮明配色"); },
                delegate { return L("cfg_vivid_evaporator_desc", "依蒸發器「餾出液」水瓶目前水質為蒸發器冷凝區動態著色。"); }, false);

            _cfgVividHydroponicColors = cfg.Define("vivid_hydroponic_colors", false, secVisuals,
                delegate { return L("cfg_vivid_hydroponic", "水耕箱（水蘆葦水槽）6 階水質鮮明配色"); },
                delegate { return L("cfg_vivid_hydroponic_desc", "依水耕箱「水」格水瓶目前水質於底座顯示 6 階水質狀態燈條。"); }, false);

            _cfgVividTankColors = cfg.Define("vivid_tank_colors", false, secVisuals,
                delegate { return L("cfg_vivid_tank", "原生儲水槽水位視窗與接收狀態條配色"); },
                delegate { return L("cfg_vivid_tank_desc", "在儲水槽正面顯示 10 段式 6 階水質水位計，並於頂部顯示自動接收目標水質指示燈條。"); }, false);

            _cfgVividSalesJugColors = cfg.Define("vivid_sales_jug_colors", false, secVisuals,
                delegate { return L("cfg_vivid_sales_jug", "定量售水專用桶 6 階水質鮮明配色"); },
                delegate { return L("cfg_vivid_sales_jug_desc", "開啟時售水桶內的水體會使用與淨水器、儲水槽一致的 6 階鮮明水質顏色（套用於官方原生透明水桶水體形狀與反光，無額外指示線）；關閉則顯示原版水色。"); }, false);

            _cfgDirectPourMachines = cfg.Define("direct_pour_from_machines", true, secVisuals,
                delegate { return L("cfg_direct_pour", "支援直接拿淨水器／產水器／蒸發器／水耕箱對容器倒水"); },
                delegate { return L("cfg_direct_pour_desc", "無須雙擊打開機器視窗取出水瓶，直接選取或拖曳機器對準儲水槽或售水桶即可倒出內部水體（蒸發器優先倒出餾出液）。"); }, false);

            _cfgDirectUseWaterSupplies = cfg.Define("direct_use_water_supplies", true, secVisuals,
                delegate { return L("cfg_direct_use_supplies", "支援直接拖曳水質檢驗組與瓶裝淨水錠至水瓶使用"); },
                delegate { return L("cfg_direct_use_supplies_desc", "無須先雙擊點開容器取出試紙或淨水錠，直接將水質檢驗組或瓶裝淨水錠拖曳到有水的水瓶／水桶上即可立即檢驗或投錠淨化。"); }, false);
        }

        public void OnEnable()
        {
            if (_harmony == null)
            {
                _harmony = new Harmony(MOD_ID);
                _harmony.PatchAll(typeof(ModEntry).Assembly);
            }

            ModHook.OnModItemDirectoryInit += OnRegisterItems;
            ModHook.OnGoingSleepLate += OnGoingSleepLate;
            ModHook.OnGameLoadedLate += OnGameLoadedLate;
            ModHook.OnNewGameStarted += OnNewGameStarted;
            ModHook.OnLeavingStoreEarly += OnLeavingStoreEarly;
            ModHook.OnReturningStoreLate += OnReturningStoreLate;
            ModHook.OnNetworkUpgradeUnlocked += OnNetworkUpgradeUnlocked;
            ModHook.OnCreateTooltipLate += OnCreateTooltipLate;
            if (_cfgEnabled != null)
            {
                _cfgEnabled.OnChanged -= OnMasterEnabledChanged;
                _cfgEnabled.OnChanged += OnMasterEnabledChanged;
            }
            if (_cfgFaucetPurifyEnabled != null)
            {
                _cfgFaucetPurifyEnabled.OnChanged -= OnFaucetPurifyEnabledChanged;
                _cfgFaucetPurifyEnabled.OnChanged += OnFaucetPurifyEnabledChanged;
            }
            if (_cfgFaucetFilterGridCols != null)
            {
                _cfgFaucetFilterGridCols.OnChanged -= OnFaucetFilterGridColsChanged;
                _cfgFaucetFilterGridCols.OnChanged += OnFaucetFilterGridColsChanged;
            }
            if (_cfgFaucetAutoEjectDepleted != null)
            {
                _cfgFaucetAutoEjectDepleted.OnChanged -= OnFaucetAutoToggleConfigChanged;
                _cfgFaucetAutoEjectDepleted.OnChanged += OnFaucetAutoToggleConfigChanged;
            }
            if (_cfgFaucetAutoReceiveHydroreed != null)
            {
                _cfgFaucetAutoReceiveHydroreed.OnChanged -= OnFaucetAutoToggleConfigChanged;
                _cfgFaucetAutoReceiveHydroreed.OnChanged += OnFaucetAutoToggleConfigChanged;
            }
            SyncDirectWaterSupplyConfigHook(true);

            SetupFaucet();
            AttachAllExistingItems();
            RefreshAllVisuals();
        }

        private static void OnMasterEnabledChanged(bool newVal)
        {
            OnFaucetPurifyEnabledChanged(newVal);
            RefreshAllVisuals();
        }

        private static void SyncDirectWaterSupplyConfigHook(bool subscribe)
        {
            try
            {
                if (_hookedDwsAllowPureCfg != null)
                {
                    _hookedDwsAllowPureCfg.OnChanged -= OnDirectWaterSupplyPureAllowedChanged;
                    _hookedDwsAllowPureCfg = null;
                }
                if (!subscribe || !IsDirectWaterSupplyModActive()) return;
                ModConfig cfg = ModConfig.Find(MOD_ID_DIRECT_WATER_SUPPLY);
                if (cfg == null) return;
                ConfigEntry<bool> pureCfg = cfg.Get("allow_pure_water") as ConfigEntry<bool>;
                if (pureCfg != null)
                {
                    pureCfg.OnChanged -= OnDirectWaterSupplyPureAllowedChanged;
                    pureCfg.OnChanged += OnDirectWaterSupplyPureAllowedChanged;
                    _hookedDwsAllowPureCfg = pureCfg;
                }
            }
            catch
            {
            }
        }

        private static void OnDirectWaterSupplyPureAllowedChanged(bool allowPure)
        {
            if (!IsStoreSceneReady()) return;
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null || entry.faucet == null) return;
            if (ShouldManageFaucetWindow())
            {
                SetupFaucet();
            }
            else if (_dwsStandbyWindow != null && entry.faucet.contentWindow == _dwsStandbyWindow)
            {
                DestroyDwsStandbyWindow(entry.faucet);
                AttachDwsStandbyWindowIfNeeded(entry.faucet);
            }
            RefreshItemVisual(entry.faucet);
        }

        private static void OnFaucetPurifyEnabledChanged(bool newVal)
        {
            if (!IsStoreSceneReady()) return;
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null || entry.faucet == null) return;
            if (!ShouldManageFaucetWindow())
            {
                DetachFaucetWindowAndReturnItems(entry.faucet, true);
            }
            else
            {
                SetupFaucet();
                if (!_faucetContentsLoaded)
                {
                    LoadFaucetContents();
                }
            }
            RefreshItemVisual(entry.faucet);
        }

        private static void OnFaucetFilterGridColsChanged(int newCols)
        {
            SetupFaucet();
        }

        private static void OnFaucetAutoToggleConfigChanged(bool newVal)
        {
            SyncFaucetAutoTogglesUI();
            if (newVal) MaintainFaucetFilters(false);
        }

        public static void HandleNewGameStarted()
        {
            _faucetContentsLoaded = true;
            SyncDirectWaterSupplyConfigHook(true);
            SetupFaucet();
            RefreshAllVisuals();
        }

        private static void OnNewGameStarted(string arg)
        {
            HandleNewGameStarted();
        }

        private static void OnLeavingStoreEarly()
        {
            try
            {
                if (!IsStoreSceneReady()) return;
                if (_isLoadingGame || _isLoadingFaucet) return;
                if (ShouldManageFaucetWindow() && _uvSlot != null && _filterGrid != null)
                {
                    SaveFaucetContents();
                }
            }
            catch
            {
            }
        }

        private static void OnReturningStoreLate()
        {
            try
            {
                if (!IsStoreSceneReady()) return;
                if (!ShouldManageFaucetWindow()) return;

                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry == null || entry.faucet == null) return;

                EnsureFaucetWindow(entry.faucet);

                // Safety net: if an external mod somehow wiped live faucet items while outside, restore from our ModData backup
                int liveUv = (_uvSlot != null && _uvSlot.childItems != null) ? _uvSlot.childItems.Count : 0;
                int liveFilters = (_filterGrid != null && _filterGrid.childItems != null) ? _filterGrid.childItems.Count : 0;
                if (liveUv == 0 && liveFilters == 0)
                {
                    int savedUv = ModHelper.GetModDataInt(MOD_ID, KEY_UV_ITEMS + "_count", 0);
                    int savedFilters = ModHelper.GetModDataInt(MOD_ID, KEY_FILTER_ITEMS + "_count", 0);
                    if (savedUv > 0 || savedFilters > 0)
                    {
                        Debug.LogWarning("[AllInOneWaterSystem] Faucet items were empty upon returning to store; restoring from ModData backup (UV=" + savedUv + ", Filters=" + savedFilters + ").");
                        LoadFaucetContents();
                    }
                }
                RefreshItemVisual(entry.faucet);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] OnReturningStoreLate error: " + ex.Message);
            }
        }

        private static void OnNetworkUpgradeUnlocked(string upgradeId)
        {
            if (string.IsNullOrEmpty(upgradeId)) return;
            if (upgradeId == DWS_UPGRADE_QUALITY || upgradeId == DWS_UPGRADE_BASE || upgradeId == DWS_UPGRADE_GHOST || upgradeId == "RUSTWATER_TAP" || upgradeId == "GUTTERFLOW_TAP")
            {
                SetupFaucet();
            }
        }

        public void OnDisable()
        {
            if (IsStoreSceneReady() && !_isLoadingGame && !_isLoadingFaucet && ShouldManageFaucetWindow())
            {
                SaveFaucetContents();
            }

            ModHook.OnModItemDirectoryInit -= OnRegisterItems;
            ModHook.OnGoingSleepLate -= OnGoingSleepLate;
            ModHook.OnGameLoadedLate -= OnGameLoadedLate;
            ModHook.OnNewGameStarted -= OnNewGameStarted;
            ModHook.OnLeavingStoreEarly -= OnLeavingStoreEarly;
            ModHook.OnReturningStoreLate -= OnReturningStoreLate;
            ModHook.OnNetworkUpgradeUnlocked -= OnNetworkUpgradeUnlocked;
            ModHook.OnCreateTooltipLate -= OnCreateTooltipLate;
            if (_cfgEnabled != null)
            {
                _cfgEnabled.OnChanged -= OnMasterEnabledChanged;
            }
            if (_cfgFaucetPurifyEnabled != null)
            {
                _cfgFaucetPurifyEnabled.OnChanged -= OnFaucetPurifyEnabledChanged;
            }
            if (_cfgFaucetFilterGridCols != null)
            {
                _cfgFaucetFilterGridCols.OnChanged -= OnFaucetFilterGridColsChanged;
            }
            if (_cfgFaucetAutoEjectDepleted != null)
            {
                _cfgFaucetAutoEjectDepleted.OnChanged -= OnFaucetAutoToggleConfigChanged;
            }
            if (_cfgFaucetAutoReceiveHydroreed != null)
            {
                _cfgFaucetAutoReceiveHydroreed.OnChanged -= OnFaucetAutoToggleConfigChanged;
            }
            SyncDirectWaterSupplyConfigHook(false);

            if (_harmony != null)
            {
                _harmony.UnpatchAll(MOD_ID);
                _harmony = null;
            }

            DestroyMaintenanceHost();
            ClearRuntimeCaches();
            RefreshAllVisuals();
        }

        private static bool IsLiveGameItem(GameItem it)
        {
            if (it == null || it.unitCount <= 0) return false;
            GameItemElement elem = it as GameItemElement;
            return elem == null || elem.handler != null;
        }

        private static bool IsStoreSceneReady()
        {
            EmporiumEntry entry = EmporiumEntry.Instance;
            RenderHandler rh = RenderHandler.current;
            return entry != null && entry.isActiveAndEnabled && rh != null && rh.tempRoot != null;
        }

        public static void ClearRuntimeCaches()
        {
            if (_faucetContentWindow != null)
            {
                try
                {
                    if (_attachedFaucet != null && _attachedFaucet.contentWindow == _faucetContentWindow)
                    {
                        _attachedFaucet.SetContentWindow(null);
                    }
                }
                catch
                {
                }
                try { _faucetContentWindow.Destroy(); } catch { }
            }
            DestroyDwsStandbyWindow(_attachedFaucet);
            _hookedFaucets.Clear();
            _attachedFaucet = null;
            _uvSlot = null;
            _filterGrid = null;
            _faucetContentWindow = null;
            _dwsStandbyWindow = null;
            _filterGridCols = 0;
            _faucetAutoEjectToggle = null;
            _faucetAutoReceiveToggle = null;
            _faucetDirectSupplyRadio = null;
            _faucetHasDirectSupplyPanel = false;
            _faucetDirectSupplyAllowPure = false;
            _faucetContentsLoaded = false;
            _isLoadingFaucet = false;
            _isRefillingFromFaucet = false;
            _attachedPurifiers.Clear();
            _attachedMoistureFarms.Clear();
            _attachedEvaporators.Clear();
            _attachedHydroponics.Clear();
            _attachedTankWindows.Clear();
            _attachedBottleWindows.Clear();
            _ownCreatedBottleWindows.Clear();
            _pendingEmptyRefillOnWindowClose.Clear();
            _hookedPurifierVisuals.Clear();
            _hookedMoistureVisuals.Clear();
            _hookedEvaporatorVisuals.Clear();
            _hookedHydroponicVisuals.Clear();
            _hookedTankVisuals.Clear();
            _hookedSupplyContainers.Clear();
            _purifierRadios.Clear();
            _moistureRadios.Clear();
            _evaporatorRadios.Clear();
            _hydroponicRadios.Clear();
            _tankRadios.Clear();
            _tankRefillToggles.Clear();
            _tankSkipUvToggles.Clear();
            _tankSkipFilterToggles.Clear();
            _bottleRefillToggles.Clear();
            _bottleSkipUvToggles.Clear();
            _bottleSkipFilterToggles.Clear();
            _faucetDispensingPending = false;
            _isApplyingPurify = false;
            _isSimulatingPrice = false;
            _isInternalTransfer = false;
            _isSyncingSalesJug = false;
            _transferAllToInvDepth = 0;
            _batchWaterAudioDepth = 0;
            _batchFaucetAudioPlayed = false;
            _cachedTooltipFrame = -1;
            _cachedTooltipJug = null;
            _lastProbedWaterClient = null;
            _lastProbedWaterClientTierMask = 0;
            _previewRefPartsValid = false;
            _previewRefPartsClientMask = -1;
            _cachedPreviewRefParts = null;
            _cachedPreviewRefPurity = -1;
            InvalidateSalesJugSyncCache();
        }

        public static void InvalidateSalesJugSyncCache()
        {
            _capSyncJug = null;
            _capSyncClient = null;
            _capSyncVol = -1;
            _capSyncRemBudget = -1;
            _capSyncDealProbe = -1L;
            _capSyncRefPurity = -1;
            _capSyncAppliedCap = -1;
            _capSyncVisualStep = null;
            _capSyncVisualTier = -2;
        }

        public static void InvalidatePreviewReferenceWaterCache()
        {
            _previewRefPartsValid = false;
        }

        // =====================================================================
        // Smart 3-Way Localization (zh-TW with ZhTW mod / zh-CN vanilla / en)
        // =====================================================================
        private static bool IsModActive(string targetModId)
        {
            try
            {
                List<LoadedMod> mods = ModLoader.Mods;
                if (mods == null) return false;
                for (int i = 0; i < mods.Count; i++)
                {
                    LoadedMod m = mods[i];
                    if (m != null && m.IsEnabled && m.Manifest != null && m.Manifest.ID == targetModId)
                    {
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static bool IsTraditionalChineseModActive()
        {
            return IsModActive("jackgamemods.zh_tw") || IsModActive("seacucu.zh-tw");
        }

        private static bool IsOurLocalizationLoaded()
        {
            try
            {
                List<LoadedMod> mods = ModLoader.Mods;
                if (mods == null) return false;
                for (int i = 0; i < mods.Count; i++)
                {
                    LoadedMod m = mods[i];
                    if (m != null && m.Manifest != null && m.Manifest.ID == MOD_ID)
                    {
                        return m.Localization != null && m.Localization.Count > 0;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static string TryGetModLocaleEntry(string localeCode, string key)
        {
            try
            {
                List<LoadedMod> mods = ModLoader.Mods;
                if (mods == null) return null;
                for (int i = 0; i < mods.Count; i++)
                {
                    LoadedMod m = mods[i];
                    if (m != null && m.Manifest != null && m.Manifest.ID == MOD_ID && m.Localization != null)
                    {
                        Dictionary<string, string> table;
                        if (m.Localization.TryGetValue(localeCode, out table) && table != null)
                        {
                            string val;
                            if (table.TryGetValue(key, out val) && !string.IsNullOrEmpty(val))
                            {
                                return val;
                            }
                        }
                        break;
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public static string L(string key, string fallback)
        {
            try
            {
                if (!IsOurLocalizationLoaded()) return fallback;

                string probe = ModHelper.GetLocalized(MOD_ID, "__locale_probe__");
                if (probe == "zh" && IsTraditionalChineseModActive())
                {
                    string tw = TryGetModLocaleEntry("zh-TW", key);
                    if (!string.IsNullOrEmpty(tw)) return tw;
                }

                string val = ModHelper.GetLocalized(MOD_ID, key);
                if (!string.IsNullOrEmpty(val) && val != key) return val;
            }
            catch
            {
            }
            return fallback;
        }

        private static void SetSectionHeader(CustomUIWindow win, string secKey, string fallback)
        {
            if (win == null) return;
            CustomUIElement el = win.Get("section_" + secKey);
            if (el != null && el.IsAlive)
            {
                el.SetText(L(secKey, fallback));
            }
        }

        public static void LocalizeConfigWindowHeaders(CustomUIWindow win)
        {
            if (win == null) return;
            try
            {
                SetSectionHeader(win, "sec_general", "1. 總開關與系統修復");
                SetSectionHeader(win, "sec_faucet", "2. 水龍頭淨水與自動補水");
                SetSectionHeader(win, "sec_logistics", "3. 儲水槽與淨水／產水／蒸發／水蘆葦自動收發");
                SetSectionHeader(win, "sec_sales_jug", "4. 定量售水專用桶");
                SetSectionHeader(win, "sec_visuals", "5. 鮮明水質配色與直覺倒水");
            }
            catch
            {
            }
        }

        public static void StopStuckLoadAudio()
        {
            if (!FixStuckAudio) return;
            try
            {
                AudioManager am = AudioManager.Exists ? AudioManager.Instance : null;
                StoreSoundPlayer ssp = StoreSoundPlayer.Instance;
                EmporiumAudioPlayer eap = EmporiumAudioPlayer.Instance;

                if (am != null)
                {
                    if (am.audioSource != null)
                    {
                        am.audioSource.loop = false;
                        am.audioSource.playOnAwake = false;
                        if (am.audioSource.isPlaying) am.audioSource.Stop();
                    }
                    if (am.audioSource2 != null)
                    {
                        am.audioSource2.loop = false;
                        am.audioSource2.playOnAwake = false;
                        if (am.audioSource2.isPlaying)
                        {
                            string clipName = am.audioSource2.clip != null ? am.audioSource2.clip.name : "null";
                            Debug.Log("[AllInOneWaterSystem] Stopped stuck audioSource2 clip=" + clipName);
                            am.audioSource2.Stop();
                        }
                    }
                    if (am.audioSource3 != null)
                    {
                        am.audioSource3.loop = false;
                        am.audioSource3.playOnAwake = false;
                        if (am.audioSource3.isPlaying)
                        {
                            string clipName = am.audioSource3.clip != null ? am.audioSource3.clip.name : "null";
                            Debug.Log("[AllInOneWaterSystem] Stopped stuck audioSource3 clip=" + clipName);
                            am.audioSource3.Stop();
                        }
                    }
                }

                if (eap != null && eap.dumpWater != null && eap.dumpWater.isPlaying)
                {
                    eap.dumpWater.Stop();
                }

                NotebookUIManager nb = NotebookUIManager.Instance;
                if (nb != null && nb.audioSourceWriting != null && nb.audioSourceWriting.isPlaying)
                {
                    nb.audioSourceWriting.Stop();
                }

                AudioSource[] allSources = UnityEngine.Object.FindObjectsOfType<AudioSource>();
                if (allSources != null)
                {
                    for (int i = 0; i < allSources.Length; i++)
                    {
                        AudioSource src = allSources[i];
                        if (src == null || !src.isPlaying) continue;
                        if (am != null && (src == am.audioSourceAmbient || src == am.audioSourceMusic)) continue;
                        if (ssp != null && (src == ssp.ambianceAudioSource || src == ssp.musicAudioSource || src == ssp.gameOverAudioSource)) continue;

                        string clipName = src.clip != null ? src.clip.name : "null";
                        if (src.loop || clipName.IndexOf("writing", StringComparison.OrdinalIgnoreCase) >= 0 || clipName.IndexOf("Tape", StringComparison.OrdinalIgnoreCase) >= 0 || clipName.IndexOf("water", StringComparison.OrdinalIgnoreCase) >= 0 || clipName.IndexOf("faucet", StringComparison.OrdinalIgnoreCase) >= 0 || clipName.IndexOf("pour", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            src.loop = false;
                            src.Stop();
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static GameObject _maintenanceHostObj;
        private static WaterMaintenanceHost _maintenanceHost;

        private static WaterMaintenanceHost EnsureMaintenanceHost()
        {
            if (!Enabled) return null;
            if (_maintenanceHost != null && _maintenanceHostObj != null) return _maintenanceHost;
            try
            {
                _maintenanceHostObj = new GameObject("AllInOneWaterSystem_MaintenanceHost");
                _maintenanceHost = _maintenanceHostObj.AddComponent<WaterMaintenanceHost>();
                _maintenanceHost.enabled = false;
            }
            catch
            {
                _maintenanceHostObj = null;
                _maintenanceHost = null;
            }
            return _maintenanceHost;
        }

        private static void DestroyMaintenanceHost()
        {
            _visualRefreshPending = false;
            if (_maintenanceHostObj != null)
            {
                try { UnityEngine.Object.Destroy(_maintenanceHostObj); } catch { }
                _maintenanceHostObj = null;
                _maintenanceHost = null;
            }
        }

        public static void SchedulePostLoadMaintenance()
        {
            StopStuckLoadAudio();
            TrySpawnSalesJugForArrivedClient();
            WaterMaintenanceHost host = EnsureMaintenanceHost();
            if (host != null)
            {
                host.SchedulePostLoadChecks();
            }
        }

        // =====================================================================
        // Section 1: Engine Drag & Floating Overlay Bugfix
        // =====================================================================
        public static void FixInnateOverlayNodes(GameItemElement elem)
        {
            if (!FixDragOverlay || elem == null) return;
            try
            {
                bool bgEnabled = elem.background == null || elem.background.image == null || elem.background.image.enabled;
                bool fakeBgEnabled = elem.fakeBackground != null && elem.fakeBackground.image != null && elem.fakeBackground.image.enabled;
                RectTransform bgRt = elem.background != null ? elem.background.rectTransform : null;
                RectTransform fakeBgRt = elem.fakeBackground != null ? elem.fakeBackground.rectTransform : null;

                // 0. Eliminate transparent handle-hole & neck cutout raycast dead-zones on solid rectangular water containers/machines
                if (IsSolidRectWaterItem(elem))
                {
                    if (elem.background != null && elem.background.image != null && elem.background.image.alphaHitTestMinimumThreshold > 0f)
                    {
                        elem.background.image.alphaHitTestMinimumThreshold = 0f;
                    }
                    if (elem.fakeBackground != null && elem.fakeBackground.image != null && elem.fakeBackground.image.alphaHitTestMinimumThreshold > 0f)
                    {
                        elem.fakeBackground.image.alphaHitTestMinimumThreshold = 0f;
                    }
                }

                // 1. Disable raycastTarget on ALL overlay Graphics under rotator (except elem.background itself)
                // so Unity's EventSystem always binds pointerDrag to elem.background and never drops drag when overlays toggle!
                if (elem.rotator != null && elem.rotator.rectTransform != null)
                {
                    RectTransform rotRt = elem.rotator.rectTransform;
                    int count = rotRt.childCount;
                    for (int i = 0; i < count; i++)
                    {
                        Transform child = rotRt.GetChild(i);
                        if (child == null || child == bgRt) continue;
                        Image img = child.GetComponent<Image>();
                        if (img != null)
                        {
                            if (img.raycastTarget) img.raycastTarget = false;
                            if (!bgEnabled && child.gameObject.activeSelf && img.enabled)
                            {
                                img.enabled = false;
                            }
                        }
                    }
                }

                // 2. Disable raycastTarget on ALL Graphics inside fakeMiddle (the floating drag ghost)
                // using a reusable list buffer so zero heap array is allocated per sprite update.
                if (elem.fakeMiddle != null && elem.fakeMiddle.rectTransform != null)
                {
                    _reusableGraphics.Clear();
                    elem.fakeMiddle.rectTransform.GetComponentsInChildren<Graphic>(true, _reusableGraphics);
                    for (int i = 0; i < _reusableGraphics.Count; i++)
                    {
                        Graphic g = _reusableGraphics[i];
                        if (g != null && g.raycastTarget)
                        {
                            g.raycastTarget = false;
                        }
                    }
                    _reusableGraphics.Clear();
                }

                if (elem.fakeRotator != null && elem.fakeRotator.rectTransform != null)
                {
                    RectTransform fakeRt = elem.fakeRotator.rectTransform;
                    int count = fakeRt.childCount;
                    for (int i = 0; i < count; i++)
                    {
                        Transform child = fakeRt.GetChild(i);
                        if (child == null || child == fakeBgRt) continue;
                        Image img = child.GetComponent<Image>();
                        if (img != null)
                        {
                            if (img.raycastTarget) img.raycastTarget = false;
                            if (child.gameObject.activeSelf && img.enabled != fakeBgEnabled)
                            {
                                img.enabled = fakeBgEnabled;
                            }
                        }
                    }
                }
            }
            catch
            {
            }
        }

        public static bool IsSolidRectWaterItem(GameItem item)
        {
            if (item == null) return false;
            string id = item.identifier;
            if (id == SALES_JUG_ID || id == "water_tank" || id == "water_purifier" || id == "moisture_farm" || id == "water_jug" || id == "water_pitcher")
            {
                return true;
            }
            return WaterTankHelper.IsTank(item) || item.IsTag(WaterHelper.LIQUID_CONTAINER_TAG);
        }

        public static bool ShouldRestoreTintedOverlays(GameItem item)
        {
            if (item == null) return false;
            string id = item.identifier;
            return id == SALES_JUG_ID
                || id == "water_tank"
                || id == "water_purifier"
                || id == "moisture_farm"
                || id == "evaporator"
                || id == "hydroponic"
                || id == "faucet"
                || WaterTankHelper.IsTank(item)
                || item.IsTag(WaterHelper.LIQUID_CONTAINER_TAG);
        }

        public static void RestoreOverlaysAfterToggleBackground(GameItemElement elem, bool enabled, float opacity, float lightness)
        {
            if (_inRestoreSpriteColors || _isSimulatingPrice || elem == null) return;
            FixInnateOverlayNodes(elem);
            if (!enabled || opacity < 0.99f || lightness < 0.99f) return;
            if (elem.rotator == null || elem.rotator.rectTransform == null || elem.rotator.rectTransform.childCount <= 1) return;
            if (!ShouldRestoreTintedOverlays(elem)) return;

            _inRestoreSpriteColors = true;
            try
            {
                elem.HandleInnateModSprite();
            }
            catch
            {
            }
            finally
            {
                _inRestoreSpriteColors = false;
            }
        }

        // =====================================================================
        // Section 2: Item Registration & Legacy Tank Save Migration
        // =====================================================================
        private static void OnRegisterItems(ModItemDirectory directory)
        {
            if (directory == null) return;
            try
            {
                // Clean-Room Quantitative Sales Jug
                directory.Add(SALES_JUG_ID, CreateSalesJug);

                // Legacy AutoWaterCollector shims (never sold in shops; converts existing saved tanks to vanilla water_tank)
                directory.Add(LEGACY_TANK_UNIFIED_ID, CreateMigratedVanillaTankMode0);
                directory.Add(LEGACY_TANK_PURE_ID, CreateMigratedVanillaTankMode1);
                directory.Add(LEGACY_TANK_HQ_ID, CreateMigratedVanillaTankMode2);
                directory.Add(LEGACY_TANK_BASE_ID, CreateMigratedVanillaTankMode3);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] OnRegisterItems error: " + ex.Message);
            }
        }

        private static GameItem CreateMigratedVanillaTankMode0() { return CreateMigratedVanillaTank(0); }
        private static GameItem CreateMigratedVanillaTankMode1() { return CreateMigratedVanillaTank(1); }
        private static GameItem CreateMigratedVanillaTankMode2() { return CreateMigratedVanillaTank(2); }
        private static GameItem CreateMigratedVanillaTankMode3() { return CreateMigratedVanillaTank(3); }

        private static GameItem CreateMigratedVanillaTank(int defaultMode)
        {
            GameItem tank = WaterTankHelper.Create();
            if (tank != null)
            {
                CacheVanillaTankStrings(tank);
                tank.identifier = "water_tank";
                if (defaultMode > 0 && GetTankReceiveMode(tank) == 0)
                {
                    SetTankReceiveMode(tank, defaultMode);
                }
                ConfigureVanillaWaterTank(tank);
            }
            return tank;
        }

        private static void CacheVanillaTankStrings(GameItem vanillaTank)
        {
            if (vanillaTank == null) return;
            if (string.IsNullOrEmpty(_vanillaTankName) && !string.IsNullOrEmpty(vanillaTank.name))
            {
                _vanillaTankName = vanillaTank.name;
            }
            if (string.IsNullOrEmpty(_vanillaTankDesc) && !string.IsNullOrEmpty(vanillaTank.shortDescription))
            {
                _vanillaTankDesc = vanillaTank.shortDescription;
            }
        }

        private static bool IsLegacyCollectorTankId(string id)
        {
            return id == LEGACY_TANK_UNIFIED_ID
                || id == LEGACY_TANK_BASE_ID
                || id == LEGACY_TANK_HQ_ID
                || id == LEGACY_TANK_PURE_ID;
        }

        private static void MigrateLegacyTankIfNeeded(GameItem item)
        {
            if (item == null) return;
            string id = item.identifier;
            bool isLegacy = IsLegacyCollectorTankId(id) || item.IsTag(LEGACY_TAG_COLLECTOR_DEVICE);
            if (!isLegacy) return;

            if (GetTankReceiveMode(item) == 0)
            {
                if (id == LEGACY_TANK_PURE_ID) SetTankReceiveMode(item, 1);
                else if (id == LEGACY_TANK_HQ_ID) SetTankReceiveMode(item, 2);
                else if (id == LEGACY_TANK_BASE_ID) SetTankReceiveMode(item, 3);
            }

            if (string.IsNullOrEmpty(_vanillaTankName))
            {
                try
                {
                    GameItem probe = WaterTankHelper.Create();
                    if (probe != null)
                    {
                        CacheVanillaTankStrings(probe);
                        probe.Destroy();
                    }
                }
                catch
                {
                }
            }

            item.identifier = "water_tank";
            item.EnableTag(WaterTankHelper.WATER_TANK_TAG, true);
            item.DisableTag(LEGACY_TAG_COLLECTOR_DEVICE, true);
            if (!string.IsNullOrEmpty(_vanillaTankName)) item.name = _vanillaTankName;
            if (!string.IsNullOrEmpty(_vanillaTankDesc)) item.shortDescription = _vanillaTankDesc;
        }

        // =====================================================================
        // Section 3: Faucet Purification Equipment & Auto-Refill
        // =====================================================================
        public static bool IsUvInSlot()
        {
            if (_uvSlot == null || _uvSlot.childItems == null) return false;
            for (int i = 0; i < _uvSlot.childItems.Count; i++)
            {
                GameItem it = _uvSlot.childItems[i];
                if (it != null && it.identifier == "uv_filter") return true;
            }
            return false;
        }

        public static Sprite GetUvSprite()
        {
            if (_cachedUvSprite != null) return _cachedUvSprite;
            try
            {
                Sprite[] sprites = Resources.LoadAll<Sprite>("Items/items_amenities");
                if (sprites != null)
                {
                    for (int i = 0; i < sprites.Length; i++)
                    {
                        if (sprites[i] != null && sprites[i].name == "uv")
                        {
                            _cachedUvSprite = sprites[i];
                            break;
                        }
                    }
                }
            }
            catch
            {
            }
            return _cachedUvSprite;
        }

        private static bool IsDirectWaterSupplyPureAllowed()
        {
            try
            {
                ModConfig cfg = ModConfig.Find(MOD_ID_DIRECT_WATER_SUPPLY);
                if (cfg == null) return false;
                ConfigEntry entry = cfg.Get("allow_pure_water");
                if (entry == null) return false;
                object boxed = entry.BoxedValue;
                if (boxed is bool) return (bool)boxed;
            }
            catch
            {
            }
            return false;
        }

        private static bool IsDirectWaterSupplySwitchable()
        {
            if (!IsDirectWaterSupplyModActive()) return false;
            try
            {
                return NetworkUpgrade.IsUnlocked("RUSTWATER_TAP") && NetworkUpgrade.IsUnlocked(DWS_UPGRADE_QUALITY);
            }
            catch
            {
                return false;
            }
        }

        private static string[] GetDirectWaterSupplySourceKeys(bool allowPure)
        {
            if (allowPure)
            {
                return new string[] { "gutterflow", "rust", "ghost", "base", "quality", "pure", "ultrapure" };
            }
            return new string[] { "gutterflow", "rust", "ghost", "base", "quality" };
        }

        private static string[] GetDirectWaterSupplySourceLabels(bool allowPure)
        {
            if (allowPure)
            {
                return new string[]
                {
                    L("tier_gutter", "溝渠水"),
                    L("tier_rust", "鐵鏽水"),
                    L("tier_ghost", "幽靈水"),
                    L("tier_base", "基礎水"),
                    L("tier_hq", "優質水"),
                    L("tier_pure", "純水"),
                    L("tier_ultrapure", "超純水 (100%)")
                };
            }
            return new string[]
            {
                L("tier_gutter", "溝渠水"),
                L("tier_rust", "鐵鏽水"),
                L("tier_ghost", "幽靈水"),
                L("tier_base", "基礎水"),
                L("tier_hq", "優質水")
            };
        }

        private static int GetDirectWaterSupplySelectedIndex(bool allowPure)
        {
            string[] keys = GetDirectWaterSupplySourceKeys(allowPure);
            string saved = ModHelper.GetModData(MOD_ID_DIRECT_WATER_SUPPLY, DWS_DATA_SELECTED_WATER, "");
            string resolved = ResolveDirectWaterSupplyKey(true, true, true, true, allowPure, saved);
            if (string.IsNullOrEmpty(resolved)) resolved = "quality";
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] == resolved) return i;
            }
            return 4;
        }

        private static void SyncDirectWaterSupplyRadioUI()
        {
            try
            {
                if (_faucetDirectSupplyRadio != null && _faucetHasDirectSupplyPanel)
                {
                    int idx = GetDirectWaterSupplySelectedIndex(_faucetDirectSupplyAllowPure);
                    _faucetDirectSupplyRadio.Select(idx, false);
                }
            }
            catch
            {
            }
        }

        private static void EnsureItemDurabilityFeatureSynced(GameItem item, bool forceSyncDisplay)
        {
            if (item == null || !item.IsTag("DURABILITY_TAG")) return;
            try
            {
                bool added = false;
                if (item.FindItemFeatureByID("DURABILITY_TAG") == null)
                {
                    item.AddItemFeature(DurabilityHelper.FeatureDurability());
                    added = true;
                }
                if (added || forceSyncDisplay)
                {
                    int real = DurabilityHelper.GetRealDurability(item);
                    int fake = DurabilityHelper.GetFakeDurability(item);
                    int max = DurabilityHelper.GetMaxDurability(item);
                    int def = DurabilityHelper.GetDefDurability(item);
                    if (max <= 0) max = (def > 0) ? def : (real > 0 ? real : 1);
                    if (def <= 0) def = max;
                    DurabilityHelper.SetDurability(item, real, fake, max, def);
                }
            }
            catch
            {
            }
        }

        private static void DestroyDwsStandbyWindow(GameItem faucet)
        {
            if (_dwsStandbyWindow == null) return;
            try
            {
                if (faucet != null && faucet.contentWindow == _dwsStandbyWindow)
                {
                    faucet.SetContentWindow(null);
                }
                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry != null && entry.faucet != null && entry.faucet.contentWindow == _dwsStandbyWindow)
                {
                    entry.faucet.SetContentWindow(null);
                }
            }
            catch
            {
            }
            try { _dwsStandbyWindow.Hide(); } catch { }
            try { _dwsStandbyWindow.Destroy(); } catch { }
            _dwsStandbyWindow = null;
        }

        private static void AttachDwsStandbyWindowIfNeeded(GameItem faucet)
        {
            if (faucet == null) return;
            if (ShouldManageFaucetWindow() || IsFaucetFilterModActive() || !IsDirectWaterSupplySwitchable())
            {
                DestroyDwsStandbyWindow(faucet);
                return;
            }
            // Respect DirectWaterSupply's own native PixelWindow if it is already attached
            if (faucet.contentWindow != null && faucet.contentWindow != _dwsStandbyWindow)
            {
                return;
            }
            try
            {
                if (_dwsStandbyWindow != null && _dwsStandbyWindow.handler != null)
                {
                    if (faucet.contentWindow != _dwsStandbyWindow)
                    {
                        faucet.SetContentWindow(_dwsStandbyWindow);
                        faucet.DisableTag("IS_TOOLTIP_DISABLED_TAG", true);
                    }
                    return;
                }

                DestroyDwsStandbyWindow(faucet);
                bool standbyAllowPure = IsDirectWaterSupplyPureAllowed();
                string[] sourceKeys = GetDirectWaterSupplySourceKeys(standbyAllowPure);
                string[] sourceLabels = GetDirectWaterSupplySourceLabels(standbyAllowPure);
                int selectedIdx = GetDirectWaterSupplySelectedIndex(standbyAllowPure);
                MachineryRadioList standbyRadio = new MachineryRadioList(sourceLabels, selectedIdx, delegate (int idx)
                {
                    if (idx >= 0 && idx < sourceKeys.Length)
                    {
                        ModHelper.SetModData(MOD_ID_DIRECT_WATER_SUPPLY, DWS_DATA_SELECTED_WATER, sourceKeys[idx]);
                        RefreshItemVisual(faucet);
                    }
                });
                MachineryPanel srcPanel = MachineHelper.Panel(L("panel_water_source", "供水水源"), standbyRadio, "water_source", true);
                _dwsStandbyWindow = MachineHelper.CreateMachineryWindow(true, new MachineryPanel[] { srcPanel });
                _dwsStandbyWindow.openCallback = delegate
                {
                    if (!IsDirectWaterSupplySwitchable() || IsFaucetFilterModActive() || ShouldManageFaucetWindow())
                    {
                        SetupFaucet();
                        return;
                    }
                    bool curPure = IsDirectWaterSupplyPureAllowed();
                    if (curPure != standbyAllowPure)
                    {
                        DestroyDwsStandbyWindow(faucet);
                        AttachDwsStandbyWindowIfNeeded(faucet);
                        if (_dwsStandbyWindow != null)
                        {
                            try { _dwsStandbyWindow.Show(); } catch { }
                        }
                        return;
                    }
                    try { standbyRadio.Select(GetDirectWaterSupplySelectedIndex(standbyAllowPure), false); } catch { }
                };
                faucet.SetContentWindow(_dwsStandbyWindow);
                faucet.DisableTag("IS_TOOLTIP_DISABLED_TAG", true);
            }
            catch
            {
            }
        }

        private static void ClearSavedFaucetModData(string targetModId)
        {
            try
            {
                ClearSavedKeyGroup(targetModId, KEY_UV_ITEMS);
                ClearSavedKeyGroup(targetModId, KEY_FILTER_ITEMS);
                ModHelper.RemoveModData(targetModId, KEY_UV_SLOT_V2);
                ModHelper.RemoveModData(targetModId, KEY_FILTER_GRID_V2);
                if (ModHelper.HasModData(targetModId, KEY_LEGACY_MOUNTED))
                {
                    ModHelper.SetModDataBool(targetModId, KEY_LEGACY_MOUNTED, false);
                    ModHelper.RemoveModData(targetModId, KEY_LEGACY_MOUNTED);
                }
            }
            catch
            {
            }
        }

        private static void ClearAllSavedFaucetModData()
        {
            ClearSavedFaucetModData(MOD_ID);
            ClearSavedFaucetModData(LEGACY_UV_MOD_ID);
        }

        private static bool HasSavedFaucetModDataForId(string targetModId)
        {
            if (ModHelper.GetModDataInt(targetModId, KEY_UV_ITEMS + "_count", 0) > 0) return true;
            if (ModHelper.GetModDataInt(targetModId, KEY_FILTER_ITEMS + "_count", 0) > 0) return true;
            if (!string.IsNullOrEmpty(ModHelper.GetModData(targetModId, KEY_UV_SLOT_V2, ""))) return true;
            if (!string.IsNullOrEmpty(ModHelper.GetModData(targetModId, KEY_FILTER_GRID_V2, ""))) return true;
            if (ModHelper.GetModDataBool(targetModId, KEY_LEGACY_MOUNTED, false)) return true;
            return false;
        }

        private static bool HasAnySavedFaucetModData()
        {
            return HasSavedFaucetModDataForId(MOD_ID) || HasSavedFaucetModDataForId(LEGACY_UV_MOD_ID);
        }

        private static void ClearSavedKeyGroup(string targetModId, string keyPrefix)
        {
            if (!ModHelper.HasModData(targetModId, keyPrefix + "_count")) return;
            int oldCount = ModHelper.GetModDataInt(targetModId, keyPrefix + "_count", 0);
            for (int i = 0; i < oldCount; i++)
            {
                ModHelper.RemoveModData(targetModId, keyPrefix + "_" + i);
            }
            ModHelper.SetModDataInt(targetModId, keyPrefix + "_count", 0);
        }

        private static int RescueSavedItemsToPlayer(string sourceModId, string keyPrefix)
        {
            int rescued = 0;
            try
            {
                if (!ModHelper.HasModData(sourceModId, keyPrefix + "_count")) return 0;
                int count = ModHelper.GetModDataInt(sourceModId, keyPrefix + "_count", 0);
                List<string> unplacedJsons = new List<string>();
                for (int i = 0; i < count; i++)
                {
                    string json = ModHelper.GetModData(sourceModId, keyPrefix + "_" + i, "");
                    if (string.IsNullOrEmpty(json)) continue;
                    try
                    {
                        SaveState state = JsonUtility.FromJson<SaveState>(json);
                        if (state != null && state.saveItems != null && state.saveItems.Count > 0)
                        {
                            GameItem restored = SaveManager.DecodeNodes(state.saveItems);
                            if (restored != null)
                            {
                                ModHelper.SetItemOwnerShip(restored, true);
                                EnsureItemDurabilityFeatureSynced(restored, true);
                                if (MoveItemToPlayerInventoryOrCounter(restored))
                                {
                                    rescued++;
                                }
                                else
                                {
                                    unplacedJsons.Add(json);
                                    try { restored.Destroy(); } catch { }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        unplacedJsons.Add(json);
                        Debug.LogWarning("[AllInOneWaterSystem] Failed to rescue saved faucet item " + keyPrefix + "_" + i + ": " + ex.Message);
                    }
                }
                for (int i = 0; i < unplacedJsons.Count; i++)
                {
                    ModHelper.SetModData(sourceModId, keyPrefix + "_" + i, unplacedJsons[i]);
                }
                for (int i = unplacedJsons.Count; i < count; i++)
                {
                    ModHelper.RemoveModData(sourceModId, keyPrefix + "_" + i);
                }
                ModHelper.SetModDataInt(sourceModId, keyPrefix + "_count", unplacedJsons.Count);
            }
            catch
            {
            }
            return rescued;
        }

        private static int RescueLegacyFaucetV2ItemsToPlayer(PlayerStore store, string sourceModId)
        {
            int rescued = 0;
            if (store == null) return 0;
            try
            {
                EmporiumEntry entry = EmporiumEntry.Instance;
                GameInventory target = (entry != null && entry.invElement != null)
                    ? (GameInventory)entry.invElement
                    : (entry != null ? (GameInventory)entry.backInvinvElement : null);

                string uvV2 = ModHelper.GetModData(sourceModId, KEY_UV_SLOT_V2, "");
                if (!string.IsNullOrEmpty(uvV2) && target != null)
                {
                    int before = (target.childItems != null) ? target.childItems.Count : 0;
                    store.DecodeSaveItem(uvV2, target);
                    int after = (target.childItems != null) ? target.childItems.Count : 0;
                    if (after > before)
                    {
                        rescued += (after - before);
                        ModHelper.RemoveModData(sourceModId, KEY_UV_SLOT_V2);
                    }
                }
                if (ModHelper.GetModDataBool(sourceModId, KEY_LEGACY_MOUNTED, false))
                {
                    GameItem uv = ModHelper.SpawnItem("uv_filter");
                    if (uv != null)
                    {
                        ModHelper.SetItemOwnerShip(uv, true);
                        if (MoveItemToPlayerInventoryOrCounter(uv))
                        {
                            rescued++;
                            ModHelper.SetModDataBool(sourceModId, KEY_LEGACY_MOUNTED, false);
                            ModHelper.RemoveModData(sourceModId, KEY_LEGACY_MOUNTED);
                        }
                        else
                        {
                            try { uv.Destroy(); } catch { }
                        }
                    }
                }
                string filterV2 = ModHelper.GetModData(sourceModId, KEY_FILTER_GRID_V2, "");
                if (!string.IsNullOrEmpty(filterV2) && target != null)
                {
                    int before = (target.childItems != null) ? target.childItems.Count : 0;
                    store.DecodeSaveItem(filterV2, target);
                    int after = (target.childItems != null) ? target.childItems.Count : 0;
                    if (after > before)
                    {
                        for (int i = before; i < after; i++)
                        {
                            EnsureItemDurabilityFeatureSynced(target.childItems[i], true);
                        }
                        rescued += (after - before);
                        ModHelper.RemoveModData(sourceModId, KEY_FILTER_GRID_V2);
                    }
                }
            }
            catch
            {
            }
            return rescued;
        }

        private static void DetachFaucetWindowAndReturnItems(GameItem faucet, bool rescueSavedIfNoLiveWindow)
        {
            bool prevLoading = _isLoadingFaucet;
            _isLoadingFaucet = true;
            try
            {
                bool hadLiveWindow = (_faucetContentWindow != null || _uvSlot != null || _filterGrid != null);
                bool wasLoadedBeforeDetach = _faucetContentsLoaded;
                int returnedLive = 0;

                if (_uvSlot != null && _uvSlot.childItems != null && _uvSlot.childItems.Count > 0)
                {
                    List<GameItem> liveUv = new List<GameItem>(_uvSlot.childItems);
                    for (int i = 0; i < liveUv.Count; i++)
                    {
                        EnsureItemDurabilityFeatureSynced(liveUv[i], true);
                        if (MoveItemToPlayerInventoryOrCounter(liveUv[i])) returnedLive++;
                    }
                }
                if (_filterGrid != null && _filterGrid.childItems != null && _filterGrid.childItems.Count > 0)
                {
                    List<GameItem> liveFilters = new List<GameItem>(_filterGrid.childItems);
                    for (int i = 0; i < liveFilters.Count; i++)
                    {
                        EnsureItemDurabilityFeatureSynced(liveFilters[i], true);
                        if (MoveItemToPlayerInventoryOrCounter(liveFilters[i])) returnedLive++;
                    }
                }

                int remainingUv = (_uvSlot != null && _uvSlot.childItems != null) ? _uvSlot.childItems.Count : 0;
                int remainingFilters = (_filterGrid != null && _filterGrid.childItems != null) ? _filterGrid.childItems.Count : 0;
                int remainingLive = remainingUv + remainingFilters;

                if (IsStoreSceneReady() && hadLiveWindow)
                {
                    if (remainingLive > 0)
                    {
                        PlayerStore store = PlayerStore.Instance;
                        if (store != null)
                        {
                            SaveInventoryItems(store, KEY_UV_ITEMS, _uvSlot);
                            SaveInventoryItems(store, KEY_FILTER_ITEMS, _filterGrid);
                            ClearSavedFaucetModData(LEGACY_UV_MOD_ID);
                        }
                        Debug.LogWarning("[AllInOneWaterSystem] Player inventories full while detaching faucet window; preserved " + remainingLive + " remaining faucet item(s) in ModData.");
                    }
                    else if (returnedLive > 0 || wasLoadedBeforeDetach)
                    {
                        // All live items were returned to player inventory; clear saved ModData (both current and legacy) to prevent duplication on reload
                        ClearAllSavedFaucetModData();
                        if (returnedLive > 0)
                        {
                            Debug.Log("[AllInOneWaterSystem] Returned " + returnedLive + " faucet item(s) to player inventory.");
                        }
                    }
                }

                if (faucet != null && _faucetContentWindow != null && faucet.contentWindow == _faucetContentWindow)
                {
                    try { faucet.SetContentWindow(null); } catch { }
                }
                if (_attachedFaucet != null && _attachedFaucet != faucet && _faucetContentWindow != null && _attachedFaucet.contentWindow == _faucetContentWindow)
                {
                    try { _attachedFaucet.SetContentWindow(null); } catch { }
                }
                if (_faucetContentWindow != null)
                {
                    try { _faucetContentWindow.Hide(); } catch { }
                    try { _faucetContentWindow.Destroy(); } catch { }
                }

                _faucetContentWindow = null;
                _uvSlot = null;
                _filterGrid = null;
                _attachedFaucet = null;
                _filterGridCols = 0;
                _faucetAutoEjectToggle = null;
                _faucetAutoReceiveToggle = null;
                _faucetDirectSupplyRadio = null;
                _faucetHasDirectSupplyPanel = false;
                _faucetDirectSupplyAllowPure = false;
                if (hadLiveWindow)
                {
                    _faucetContentsLoaded = false;
                }

                if (IsStoreSceneReady())
                {
                    if (!hadLiveWindow && rescueSavedIfNoLiveWindow)
                    {
                        int rescued = 0;
                        rescued += RescueSavedItemsToPlayer(MOD_ID, KEY_UV_ITEMS);
                        rescued += RescueSavedItemsToPlayer(MOD_ID, KEY_FILTER_ITEMS);
                        rescued += RescueSavedItemsToPlayer(LEGACY_UV_MOD_ID, KEY_UV_ITEMS);
                        rescued += RescueSavedItemsToPlayer(LEGACY_UV_MOD_ID, KEY_FILTER_ITEMS);
                        PlayerStore store = PlayerStore.Instance;
                        if (store != null)
                        {
                            rescued += RescueLegacyFaucetV2ItemsToPlayer(store, MOD_ID);
                            rescued += RescueLegacyFaucetV2ItemsToPlayer(store, LEGACY_UV_MOD_ID);
                            MigrateLegacyTabletItemsToPlayer(store, MOD_ID);
                            MigrateLegacyTabletItemsToPlayer(store, LEGACY_UV_MOD_ID);
                        }
                        if (rescued > 0)
                        {
                            Debug.Log("[AllInOneWaterSystem] Yielded faucet window (faucet_filter active or disabled) and returned " + rescued + " saved faucet item(s) to player inventory.");
                        }
                    }

                    if (!ShouldManageFaucetWindow())
                    {
                        AttachDwsStandbyWindowIfNeeded(faucet);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] DetachFaucetWindowAndReturnItems error: " + ex.Message);
            }
            finally
            {
                _isLoadingFaucet = prevLoading;
            }
        }

        private static void TrySyncFaucetModData()
        {
            if (_isLoadingGame || _isLoadingFaucet || !ShouldManageFaucetWindow()) return;
            if (!IsStoreSceneReady()) return;
            if (_uvSlot == null || _filterGrid == null) return;
            SaveFaucetContents();
        }

        private static void EnsureFaucetSpriteModifierHooked(GameItem faucet)
        {
            if (faucet == null || _hookedFaucets.Contains(faucet)) return;
            _hookedFaucets.Add(faucet);
            Func<GameItem, List<ItemSpriteModifier>> origSpriteMod = faucet.getItemSpriteModifierForItemFunc;
            faucet.getItemSpriteModifierForItemFunc = delegate (GameItem item)
            {
                List<ItemSpriteModifier> list = origSpriteMod != null
                    ? origSpriteMod(item)
                    : new List<ItemSpriteModifier>();
                if (list == null) list = new List<ItemSpriteModifier>();

                if (ShouldManageFaucetWindow() && IsUvInSlot())
                {
                    Sprite uvSprite = GetUvSprite();
                    if (uvSprite != null)
                    {
                        list.Add(new ItemSpriteModifier(
                            uvSprite,
                            new Vector2(34f, -5f),
                            0,
                            false,
                            10,
                            false,
                            new Color(0.85f, 0.72f, 1f, 1f)
                        ));
                    }
                }
                return list;
            };
        }

        public static void SetupFaucet()
        {
            try
            {
                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry == null || entry.faucet == null) return;
                EnsureFaucetWindow(entry.faucet);
                RefreshItemVisual(entry.faucet);
            }
            catch
            {
            }
        }

        private static void SyncFaucetAutoTogglesUI()
        {
            try
            {
                if (_faucetAutoEjectToggle != null)
                {
                    _faucetAutoEjectToggle.SetOn(_cfgFaucetAutoEjectDepleted == null || _cfgFaucetAutoEjectDepleted.Value, false);
                }
                if (_faucetAutoReceiveToggle != null)
                {
                    _faucetAutoReceiveToggle.SetOn(_cfgFaucetAutoReceiveHydroreed == null || _cfgFaucetAutoReceiveHydroreed.Value, false);
                }
                SyncDirectWaterSupplyRadioUI();
            }
            catch
            {
            }
        }

        public static void EnsureFaucetWindow(GameItem faucet)
        {
            if (faucet == null) return;

            // Never allow stray / icon-probe / third-party clone faucets to hijack the real store wall faucet
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry != null && entry.faucet != null && entry.faucet != faucet)
            {
                return;
            }

            // Yield faucet window cleanly when disabled or when FaucetFilter (更好的水龙头) is installed
            if (!ShouldManageFaucetWindow())
            {
                if (_faucetContentWindow != null || _uvSlot != null || _filterGrid != null)
                {
                    DetachFaucetWindowAndReturnItems(faucet, false);
                }
                else if (IsStoreSceneReady())
                {
                    AttachDwsStandbyWindowIfNeeded(faucet);
                }
                return;
            }

            DestroyDwsStandbyWindow(faucet);

            int desiredCols = FaucetFilterGridCols;
            bool wantDws = IsDirectWaterSupplySwitchable();
            bool wantDwsPure = wantDws && IsDirectWaterSupplyPureAllowed();

            // Fast-path REUSE: even if the faucet GameItem reference changed or contentWindow was detached,
            // re-attach the existing live _faucetContentWindow so zero UV lamps / filters are ever lost!
            if (_faucetContentWindow != null
                && _faucetContentWindow.handler != null
                && _uvSlot != null
                && _filterGrid != null
                && _filterGridCols == desiredCols
                && _faucetHasDirectSupplyPanel == wantDws
                && _faucetDirectSupplyAllowPure == wantDwsPure)
            {
                _attachedFaucet = faucet;
                if (faucet.contentWindow != _faucetContentWindow)
                {
                    if (faucet.contentWindow != null)
                    {
                        PixelWindow foreign = faucet.contentWindow;
                        try { foreign.Hide(); } catch { }
                        try { foreign.Destroy(); } catch { }
                    }
                    faucet.SetContentWindow(_faucetContentWindow);
                    faucet.DisableTag("IS_TOOLTIP_DISABLED_TAG", true);
                }
                EnsureFaucetSpriteModifierHooked(faucet);
                SyncFaucetAutoTogglesUI();
                return;
            }

            bool prevLoading = _isLoadingFaucet;
            _isLoadingFaucet = true;
            try
            {
                // Preserve existing live items across active in-scene rebuilds (resize, DirectWaterSupply panel toggle, or faucet instance swap),
                // while rejecting dead items from an unloaded previous scene (prevWindow.handler == null) to prevent cross-save New Game contamination.
                List<GameItem> prevUvItems = null;
                List<GameItem> prevFilterItems = null;
                PixelWindow prevWindow = _faucetContentWindow;
                bool canMigratePrevLive = ShouldMigrateLiveFaucetItemsOnRebuild(prevWindow != null, prevWindow != null && prevWindow.handler != null);
                bool prevWasVisible = false;
                Vector2 prevAnchoredPos = Vector2.zero;
                if (canMigratePrevLive)
                {
                    try
                    {
                        prevWasVisible = prevWindow.IsVisible();
                        if (prevWindow.rectTransform != null)
                        {
                            prevAnchoredPos = prevWindow.rectTransform.anchoredPosition;
                        }
                    }
                    catch
                    {
                        prevWasVisible = false;
                    }
                    if (_uvSlot != null && _uvSlot.childItems != null && _uvSlot.childItems.Count > 0)
                    {
                        prevUvItems = new List<GameItem>();
                        for (int i = 0; i < _uvSlot.childItems.Count; i++)
                        {
                            GameItem it = _uvSlot.childItems[i];
                            if (IsLiveGameItem(it)) prevUvItems.Add(it);
                        }
                    }
                    if (_filterGrid != null && _filterGrid.childItems != null && _filterGrid.childItems.Count > 0)
                    {
                        prevFilterItems = new List<GameItem>();
                        for (int i = 0; i < _filterGrid.childItems.Count; i++)
                        {
                            GameItem it = _filterGrid.childItems[i];
                            if (IsLiveGameItem(it)) prevFilterItems.Add(it);
                        }
                    }
                }

                _attachedFaucet = faucet;
                _filterGridCols = desiredCols;
                _faucetHasDirectSupplyPanel = wantDws;
                _faucetDirectSupplyAllowPure = wantDwsPure;
                _faucetDirectSupplyRadio = null;

                _uvSlot = new GameSlotInventory();
                _uvSlot.mayInventoryAddItemFunc = delegate (GameItem item, GameInventory inv)
                {
                    return item != null && item.identifier == "uv_filter";
                };
                _uvSlot.onSlotAddItemEndFunc = delegate (GameItem item, GameInventory inv, SlotMarker slot)
                {
                    RefreshFaucetVisual();
                    TrySyncFaucetModData();
                };
                _uvSlot.onSlotRemoveItemEndFunc = delegate (GameItem item, GameInventory inv, SlotMarker slot)
                {
                    RefreshFaucetVisual();
                    TrySyncFaucetModData();
                };

                _filterGrid = new GameGridInventory(desiredCols, FILTER_GRID_ROWS);
                _filterGrid.mayInventoryAddItemFunc = delegate (GameItem item, GameInventory inv)
                {
                    return item != null && item.IsTag("WATER_FILTER") && item.identifier != "uv_filter";
                };
                _filterGrid.onSlotAddItemEndFunc = delegate (GameItem item, GameInventory inv, SlotMarker slot)
                {
                    EnsureItemDurabilityFeatureSynced(item, false);
                    TrySyncFaucetModData();
                };
                _filterGrid.onSlotRemoveItemEndFunc = delegate (GameItem item, GameInventory inv, SlotMarker slot)
                {
                    TrySyncFaucetModData();
                };

                _faucetAutoEjectToggle = new MachineryRadioButton(
                    L("faucet_toggle_eject", "自動退還廢芯"),
                    _cfgFaucetAutoEjectDepleted == null || _cfgFaucetAutoEjectDepleted.Value,
                    delegate (bool isOn)
                    {
                        if (_cfgFaucetAutoEjectDepleted != null) _cfgFaucetAutoEjectDepleted.Set(isOn);
                        if (isOn) MaintainFaucetFilters(false);
                    }
                ).SetDescription(L("faucet_toggle_eject_desc", "0 耐久消耗芯自動退回（保留高級濾芯）"));

                _faucetAutoReceiveToggle = new MachineryRadioButton(
                    L("faucet_toggle_receive_hydroreed", "自動接收蘆葦芯"),
                    _cfgFaucetAutoReceiveHydroreed == null || _cfgFaucetAutoReceiveHydroreed.Value,
                    delegate (bool isOn)
                    {
                        if (_cfgFaucetAutoReceiveHydroreed != null) _cfgFaucetAutoReceiveHydroreed.Set(isOn);
                        if (isOn) MaintainFaucetFilters(false);
                    }
                );

                MachineryButton syncBtn = new MachineryButton(
                    L("btn_sync_filters", "立即整理濾芯"),
                    delegate
                    {
                        MaintainFaucetFilters(true);
                    },
                    0,
                    0
                ).SetFillWidth(true);

                MachineryStack autoStack = MachineryStack.Vertical(new PixelElement[]
                {
                    _faucetAutoEjectToggle,
                    _faucetAutoReceiveToggle,
                    syncBtn
                }).SetAlign(MachineryStack.Align.Start);

                List<MachineryPanel> panelList = new List<MachineryPanel>();
                panelList.Add(MachineHelper.Panel(L("panel_uv", "紫外線燈"), _uvSlot, "uv_slot", true));
                panelList.Add(MachineHelper.Panel(L("panel_filters", "濾水器"), _filterGrid, "filter_grid", true));
                panelList.Add(MachineHelper.Panel(L("panel_faucet_auto", "自動管理"), autoStack, "faucet_auto", false));

                if (wantDws)
                {
                    bool pureAllowedSnapshot = wantDwsPure;
                    string[] sourceKeys = GetDirectWaterSupplySourceKeys(pureAllowedSnapshot);
                    string[] sourceLabels = GetDirectWaterSupplySourceLabels(pureAllowedSnapshot);
                    int selectedIdx = GetDirectWaterSupplySelectedIndex(pureAllowedSnapshot);
                    _faucetDirectSupplyRadio = new MachineryRadioList(sourceLabels, selectedIdx, delegate (int idx)
                    {
                        if (idx >= 0 && idx < sourceKeys.Length)
                        {
                            ModHelper.SetModData(MOD_ID_DIRECT_WATER_SUPPLY, DWS_DATA_SELECTED_WATER, sourceKeys[idx]);
                            RefreshFaucetVisual();
                        }
                    });
                    MachineryPanel srcPanel = MachineHelper.Panel(L("panel_water_source", "供水水源"), _faucetDirectSupplyRadio, "water_source", true);
                    panelList.Add(srcPanel);
                }

                _faucetContentWindow = MachineHelper.CreateMachineryWindow(true, panelList.ToArray());
                _faucetContentWindow.openCallback = delegate
                {
                    bool curDws = IsDirectWaterSupplySwitchable();
                    bool curPure = curDws && IsDirectWaterSupplyPureAllowed();
                    if (curDws != _faucetHasDirectSupplyPanel || curPure != _faucetDirectSupplyAllowPure)
                    {
                        SetupFaucet();
                        return;
                    }
                    SyncFaucetAutoTogglesUI();
                };

                if (faucet.contentWindow != null && faucet.contentWindow != _faucetContentWindow && faucet.contentWindow != prevWindow)
                {
                    PixelWindow foreign = faucet.contentWindow;
                    try { foreign.Hide(); } catch { }
                    try { foreign.Destroy(); } catch { }
                }
                faucet.SetContentWindow(_faucetContentWindow);
                faucet.DisableTag("IS_TOOLTIP_DISABLED_TAG", true);

                if (prevUvItems != null && prevUvItems.Count > 0)
                {
                    MigrateInventoryItems(prevUvItems, _uvSlot);
                }
                if (prevFilterItems != null && prevFilterItems.Count > 0)
                {
                    MigrateInventoryItems(prevFilterItems, _filterGrid);
                }
                if (prevWindow != null && prevWindow != _faucetContentWindow)
                {
                    try { prevWindow.Hide(); } catch { }
                    try { prevWindow.Destroy(); } catch { }
                }

                if (prevWasVisible && _faucetContentWindow != null)
                {
                    try
                    {
                        _faucetContentWindow.Show();
                        if (_faucetContentWindow.rectTransform != null)
                        {
                            _faucetContentWindow.rectTransform.anchoredPosition = prevAnchoredPos;
                            _faucetContentWindow.FixBounds();
                        }
                    }
                    catch
                    {
                    }
                }

                EnsureFaucetSpriteModifierHooked(faucet);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] EnsureFaucetWindow error: " + ex.Message);
            }
            finally
            {
                _isLoadingFaucet = prevLoading;
            }
        }

        public static void RefreshFaucetVisual()
        {
            try
            {
                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry == null || entry.faucet == null) return;
                EnsureFaucetWindow(entry.faucet);
                RefreshItemVisual(entry.faucet);
            }
            catch
            {
            }
        }

        public static bool TryQuickInsertIntoFaucet(GameItem item)
        {
            if (!ShouldManageFaucetWindow() || item == null) return false;
            try
            {
                SetupFaucet();
                if (item.identifier == "uv_filter" && _uvSlot != null && !IsUvInSlot())
                {
                    GameInventory prevInv = item.parentInventory;
                    int rem = GraphUtils.TryAcceptAll(_uvSlot, item, -1);
                    if (rem <= 0 || item.unitCount <= 0 || item.parentInventory == _uvSlot || item.parentInventory != prevInv)
                    {
                        RefreshFaucetVisual();
                        TrySyncFaucetModData();
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static string EncodeSingleItemSafely(PlayerStore store, GameItem item)
        {
            if (store == null || item == null) return null;
            if (store.savedItemFeatureList == null)
            {
                store.savedItemFeatureList = new List<ItemFeature>();
            }
            int featCountBefore = store.savedItemFeatureList.Count;
            try
            {
                return store.EncodeItem(item);
            }
            finally
            {
                if (store.savedItemFeatureList != null && store.savedItemFeatureList.Count > featCountBefore)
                {
                    store.savedItemFeatureList.RemoveRange(featCountBefore, store.savedItemFeatureList.Count - featCountBefore);
                }
            }
        }

        private static void SaveInventoryItems(PlayerStore store, string keyPrefix, GameInventory inv)
        {
            if (store == null || inv == null) return;
            int oldCount = ModHelper.GetModDataInt(MOD_ID, keyPrefix + "_count", 0);
            int count = (inv.childItems != null) ? inv.childItems.Count : 0;
            int saved = 0;
            for (int i = 0; i < count; i++)
            {
                GameItem child = inv.childItems[i];
                if (child == null) continue;
                EnsureItemDurabilityFeatureSynced(child, false);
                string json = EncodeSingleItemSafely(store, child);
                if (!string.IsNullOrEmpty(json))
                {
                    ModHelper.SetModData(MOD_ID, keyPrefix + "_" + saved, json);
                    saved++;
                }
            }
            ModHelper.SetModDataInt(MOD_ID, keyPrefix + "_count", saved);
            for (int i = saved; i < oldCount; i++)
            {
                ModHelper.RemoveModData(MOD_ID, keyPrefix + "_" + i);
            }
        }

        private static bool LoadInventoryItemsFromModId(string sourceModId, string keyPrefix, GameInventory inv)
        {
            if (inv == null) return false;
            if (!ModHelper.HasModData(sourceModId, keyPrefix + "_count")) return false;
            int count = ModHelper.GetModDataInt(sourceModId, keyPrefix + "_count", 0);
            for (int i = 0; i < count; i++)
            {
                string json = ModHelper.GetModData(sourceModId, keyPrefix + "_" + i, "");
                if (string.IsNullOrEmpty(json)) continue;
                try
                {
                    SaveState state = JsonUtility.FromJson<SaveState>(json);
                    if (state != null && state.saveItems != null && state.saveItems.Count > 0)
                    {
                        GameItem restored = SaveManager.DecodeNodes(state.saveItems);
                        if (restored != null)
                        {
                            ModHelper.SetItemOwnerShip(restored, true);
                            EnsureItemDurabilityFeatureSynced(restored, true);
                            int rem = GraphUtils.TryAcceptAll(inv, restored, -1);
                            if (rem > 0 && restored.unitCount > 0 && restored.parentInventory != inv)
                            {
                                if (!MoveItemToPlayerInventoryOrCounter(restored))
                                {
                                    Debug.LogWarning("[AllInOneWaterSystem] Player inventories full while overflowing faucet item " + sourceModId + ":" + keyPrefix + "_" + i);
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[AllInOneWaterSystem] Failed to restore faucet item " + sourceModId + ":" + keyPrefix + "_" + i + ": " + ex.Message);
                }
            }
            return true;
        }

        public static void SaveFaucetContents()
        {
            if (_isLoadingGame || _isLoadingFaucet) return;
            if (!ShouldManageFaucetWindow()) return;
            if (_uvSlot == null || _filterGrid == null) return;
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store == null) return;
                SaveInventoryItems(store, KEY_UV_ITEMS, _uvSlot);
                SaveInventoryItems(store, KEY_FILTER_ITEMS, _filterGrid);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] SaveFaucetContents error: " + ex.Message);
            }
        }

        private static bool TryMoveItemToInventory(GameItem item, GameInventory targetInv)
        {
            if (item == null || item.unitCount <= 0 || targetInv == null) return false;
            GameInventory prevInv = item.parentInventory;
            int rem = GraphUtils.TryAcceptAll(targetInv, item, -1);
            return DidItemMoveIntoTargetInventory(
                rem,
                item.unitCount,
                item.parentInventory == targetInv,
                prevInv != null,
                item.parentInventory != prevInv);
        }

        private static bool MoveItemToPlayerInventoryOrCounter(GameItem item)
        {
            if (item == null || item.unitCount <= 0) return false;
            try
            {
                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry == null) return false;
                if (TryMoveItemToInventory(item, entry.invElement)) return true;
                if (TryMoveItemToInventory(item, entry.backInvinvElement)) return true;
                if (TryMoveItemToInventory(item, entry.showcaseElement)) return true;
                return false;
            }
            catch
            {
                return false;
            }
        }

        private static void MigrateLegacyTabletItemsToPlayer(PlayerStore store, string sourceModId)
        {
            if (store == null) return;
            try
            {
                if (ModHelper.HasModData(sourceModId, KEY_TABLET_ITEMS + "_count"))
                {
                    int count = ModHelper.GetModDataInt(sourceModId, KEY_TABLET_ITEMS + "_count", 0);
                    for (int i = 0; i < count; i++)
                    {
                        string json = ModHelper.GetModData(sourceModId, KEY_TABLET_ITEMS + "_" + i, "");
                        ModHelper.RemoveModData(sourceModId, KEY_TABLET_ITEMS + "_" + i);
                        if (string.IsNullOrEmpty(json)) continue;
                        try
                        {
                            SaveState state = JsonUtility.FromJson<SaveState>(json);
                            if (state != null && state.saveItems != null && state.saveItems.Count > 0)
                            {
                                GameItem restored = SaveManager.DecodeNodes(state.saveItems);
                                if (restored != null)
                                {
                                    ModHelper.SetItemOwnerShip(restored, true);
                                    MoveItemToPlayerInventoryOrCounter(restored);
                                }
                            }
                        }
                        catch
                        {
                        }
                    }
                    ModHelper.RemoveModData(sourceModId, KEY_TABLET_ITEMS + "_count");
                }
                string legacyV2 = ModHelper.GetModData(sourceModId, KEY_TABLET_GRID_V2, "");
                if (!string.IsNullOrEmpty(legacyV2))
                {
                    EmporiumEntry entry = EmporiumEntry.Instance;
                    GameInventory target = (entry != null && entry.invElement != null)
                        ? (GameInventory)entry.invElement
                        : (entry != null ? (GameInventory)entry.backInvinvElement : null);
                    if (target != null)
                    {
                        store.DecodeSaveItem(legacyV2, target);
                    }
                    ModHelper.RemoveModData(sourceModId, KEY_TABLET_GRID_V2);
                }
            }
            catch
            {
            }
        }

        private static void MigrateInventoryItems(List<GameItem> items, GameInventory targetInv)
        {
            if (items == null || targetInv == null) return;
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];
                if (item == null || item.unitCount <= 0) continue;
                try
                {
                    if (!TryMoveItemToInventory(item, targetInv))
                    {
                        MoveItemToPlayerInventoryOrCounter(item);
                    }
                }
                catch
                {
                }
            }
        }

        private static void ClearInventory(GameInventory inv)
        {
            if (inv == null || inv.childItems == null) return;
            List<GameItem> copy = new List<GameItem>(inv.childItems);
            for (int i = 0; i < copy.Count; i++)
            {
                if (copy[i] != null)
                {
                    try { copy[i].Destroy(); } catch { }
                }
            }
        }

        public static void LoadFaucetContents()
        {
            bool prevLoading = _isLoadingFaucet;
            _isLoadingFaucet = true;
            try
            {
                if (!IsStoreSceneReady()) return;

                EmporiumEntry entry = EmporiumEntry.Instance;
                if (!ShouldManageFaucetWindow())
                {
                    DetachFaucetWindowAndReturnItems(entry != null ? entry.faucet : null, true);
                    _faucetContentsLoaded = !HasAnySavedFaucetModData();
                    return;
                }

                _hookedFaucets.Clear();
                SetupFaucet();
                PlayerStore store = PlayerStore.Instance;
                if (store == null) return;

                ClearInventory(_uvSlot);
                ClearInventory(_filterGrid);

                // 1. UV Slot (new MOD_ID -> legacy auto_uv_filter v3 -> legacy v2 -> legacy v1)
                if (!LoadInventoryItemsFromModId(MOD_ID, KEY_UV_ITEMS, _uvSlot))
                {
                    if (!LoadInventoryItemsFromModId(LEGACY_UV_MOD_ID, KEY_UV_ITEMS, _uvSlot))
                    {
                        string uvJson = ModHelper.GetModData(LEGACY_UV_MOD_ID, KEY_UV_SLOT_V2, "");
                        if (!string.IsNullOrEmpty(uvJson) && _uvSlot != null)
                        {
                            store.DecodeSaveItem(uvJson, _uvSlot);
                        }
                        else if (ModHelper.GetModDataBool(LEGACY_UV_MOD_ID, KEY_LEGACY_MOUNTED, false) && _uvSlot != null)
                        {
                            GameItem uv = ModHelper.SpawnItem("uv_filter");
                            if (uv != null)
                            {
                                ModHelper.SetItemOwnerShip(uv, true);
                                GraphUtils.TryAcceptAll(_uvSlot, uv, -1);
                            }
                            ModHelper.SetModDataBool(LEGACY_UV_MOD_ID, KEY_LEGACY_MOUNTED, false);
                        }
                    }
                }

                // 2. Filter Grid (new MOD_ID -> legacy auto_uv_filter v3 -> legacy v2)
                if (!LoadInventoryItemsFromModId(MOD_ID, KEY_FILTER_ITEMS, _filterGrid))
                {
                    if (!LoadInventoryItemsFromModId(LEGACY_UV_MOD_ID, KEY_FILTER_ITEMS, _filterGrid))
                    {
                        string filterJson = ModHelper.GetModData(LEGACY_UV_MOD_ID, KEY_FILTER_GRID_V2, "");
                        if (!string.IsNullOrEmpty(filterJson) && _filterGrid != null)
                        {
                            store.DecodeSaveItem(filterJson, _filterGrid);
                            if (_filterGrid.childItems != null)
                            {
                                for (int i = 0; i < _filterGrid.childItems.Count; i++)
                                {
                                    EnsureItemDurabilityFeatureSynced(_filterGrid.childItems[i], true);
                                }
                            }
                        }
                    }
                }

                // 3. Safely migrate any legacy v0.9.7-or-earlier faucet tablets back to player inventory/counter
                MigrateLegacyTabletItemsToPlayer(store, MOD_ID);
                MigrateLegacyTabletItemsToPlayer(store, LEGACY_UV_MOD_ID);

                _faucetContentsLoaded = true;
                RefreshFaucetVisual();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] LoadFaucetContents error: " + ex.Message);
            }
            finally
            {
                _isLoadingFaucet = prevLoading;
            }
        }

        public static bool CanAutoUV()
        {
            return ShouldManageFaucetWindow() && IsUvInSlot();
        }

        public static bool IsRegeneratingFilter(GameItem filter)
        {
            if (filter == null) return false;
            return filter.onCycleEndSlotItemFunc != null || filter.identifier == "water_filter_adv";
        }

        public static List<int> OrderFilterIndicesByLoadBalance(bool[] isRegen, int[] durabilities)
        {
            List<int> order = new List<int>();
            if (durabilities == null) return order;
            for (int i = 0; i < durabilities.Length; i++)
            {
                if (durabilities[i] > 0) order.Add(i);
            }
            order.Sort(delegate (int a, int b)
            {
                bool ra = (isRegen != null && a < isRegen.Length && isRegen[a]);
                bool rb = (isRegen != null && b < isRegen.Length && isRegen[b]);
                if (ra != rb) return ra ? -1 : 1;
                int da = durabilities[a];
                int db = durabilities[b];
                if (da != db) return db.CompareTo(da);
                return a.CompareTo(b);
            });
            return order;
        }

        public static bool IsFaucetDispensingPending { get { return _faucetDispensingPending; } }

        public static int ComputeFaucetFilterAddedDelta(int currentPart, int baselinePart)
        {
            if (currentPart <= 0) return 0;
            int cleanBase = baselinePart > 0 ? baselinePart : 0;
            int added = currentPart - cleanBase;
            return added > 0 ? added : 0;
        }

        private static bool ApplyFaucetFilters(GameItem container, int[] baselineParts)
        {
            if (_filterGrid == null || _filterGrid.childItems == null || _filterGrid.childItems.Count == 0)
                return false;

            List<GameItem> candidates = new List<GameItem>();
            for (int i = 0; i < _filterGrid.childItems.Count; i++)
            {
                GameItem f = _filterGrid.childItems[i];
                if (f == null || !f.IsTag("WATER_FILTER") || f.identifier == "uv_filter")
                    continue;
                EnsureItemDurabilityFeatureSynced(f, false);
                if (DurabilityHelper.GetRealDurability(f) <= 0)
                    continue;
                candidates.Add(f);
            }
            if (candidates.Count == 0) return false;

            bool changed = false;
            bool[] isRegen = new bool[candidates.Count];
            int[] durs = new int[candidates.Count];
            for (int i = 0; i < candidates.Count; i++)
            {
                isRegen[i] = IsRegeneratingFilter(candidates[i]);
            }

            List<Liquid> liquids = Liquid.Liquids;
            for (int i = 0; i < liquids.Count; i++)
            {
                Liquid liq = liquids[i];
                if (liq == null || liq.identifier == "water" || liq.identifier == "microbe")
                    continue;

                int curTotal = container.GetTagReadonly(liq.currentPart).GetInt();
                if (curTotal <= 0) continue;

                int basePart = (baselineParts != null && i < baselineParts.Length && baselineParts[i] > 0) ? baselineParts[i] : 0;
                int added = ComputeFaucetFilterAddedDelta(curTotal, basePart);
                if (added <= 0) continue;

                // Spread durability consumption evenly across multiple filters (regenerating filters prioritized, highest durability first)
                for (int f = 0; f < candidates.Count; f++)
                {
                    durs[f] = DurabilityHelper.GetRealDurability(candidates[f]);
                }
                List<int> order = OrderFilterIndicesByLoadBalance(isRegen, durs);
                int remAdded = added;
                for (int k = 0; k < order.Count; k++)
                {
                    if (remAdded <= 0) break;
                    GameItem filter = candidates[order[k]];
                    int after = WaterHelper.HandleFilter(liq.identifier, remAdded, container, filter);
                    if (after < remAdded)
                    {
                        remAdded = after;
                        int finalVal = basePart + after;
                        container.ModifyTag(liq.currentPart, delegate (TagState ts) { ts.SetInt(finalVal); }, false);
                        changed = true;
                    }
                }
            }
            return changed;
        }

        public static int EjectDepletedFaucetFilters()
        {
            if (!FaucetAutoEjectDepleted || !IsStoreSceneReady() || _filterGrid == null || _filterGrid.childItems == null || _filterGrid.childItems.Count == 0)
                return 0;

            int ejected = 0;
            try
            {
                List<GameItem> snapshot = new List<GameItem>(_filterGrid.childItems);
                for (int i = 0; i < snapshot.Count; i++)
                {
                    GameItem f = snapshot[i];
                    if (f == null || f.parentInventory != _filterGrid) continue;
                    int dur = DurabilityHelper.GetRealDurability(f);
                    if (!ShouldAutoEjectFilter(true, IsRegeneratingFilter(f), dur)) continue;

                    if (MoveItemToPlayerInventoryOrCounter(f) && f.parentInventory != _filterGrid)
                    {
                        ejected++;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] EjectDepletedFaucetFilters error: " + ex.Message);
            }
            return ejected;
        }

        public static int PullHydroreedFiltersFromHydroponics()
        {
            if (!FaucetAutoReceiveHydroreed || !IsStoreSceneReady() || _filterGrid == null) return 0;

            int pulled = 0;
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store == null) return 0;
                List<GameItem> all = store.FindAllItem(true);
                if (all == null || all.Count == 0) return 0;

                for (int i = 0; i < all.Count; i++)
                {
                    GameItem machine = all[i];
                    if (machine == null || machine.identifier != "hydroponic") continue;
                    if (!IsItemOwnedActiveAndUnlocked(machine)) continue;

                    GameGridInventory outGrid = MachineHydroponic.GetOutputSlot(machine);
                    if (outGrid == null || outGrid.childItems == null || outGrid.childItems.Count == 0) continue;

                    List<GameItem> outputs = new List<GameItem>(outGrid.childItems);
                    for (int j = 0; j < outputs.Count; j++)
                    {
                        GameItem cand = outputs[j];
                        if (cand == null || cand.parentInventory != outGrid) continue;
                        if (!ShouldAutoReceiveHydroreedFilter(true, cand.identifier, DurabilityHelper.GetRealDurability(cand)))
                            continue;

                        GameInventory prevInv = cand.parentInventory;
                        int rem = GraphUtils.TryAcceptAll(_filterGrid, cand, -1);
                        if (rem <= 0 || cand.unitCount <= 0 || cand.parentInventory == _filterGrid || cand.parentInventory != prevInv)
                        {
                            pulled++;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] PullHydroreedFiltersFromHydroponics error: " + ex.Message);
            }
            return pulled;
        }

        public static int MaintainFaucetFilters(bool playFeedback)
        {
            if (!ShouldManageFaucetWindow() || !IsStoreSceneReady()) return 0;
            int ejected = EjectDepletedFaucetFilters();
            int pulled = PullHydroreedFiltersFromHydroponics();
            int total = ejected + pulled;
            if (total > 0)
            {
                TrySyncFaucetModData();
            }
            if (playFeedback)
            {
                AudioHelper.UIAudioClicked();
            }
            return total;
        }

        public static void TryPurifyItem(GameItem item, bool applyFiltersAndTablets)
        {
            TryPurifyItem(item, applyFiltersAndTablets, null);
        }

        public static void TryPurifyItem(GameItem item, bool applyFiltersAndTablets, int[] baselineParts)
        {
            if (_isApplyingPurify || _isSimulatingPrice || item == null) return;
            try
            {
                if (!ShouldManageFaucetWindow()) return;
                // Ignore detached simulation clones (e.g. ItemDetails.WaterAdvice probes where parentInventory == null)
                if (item.parentInventory == null) return;
                if (!GeneralHelper.IsItemOwned(item) || IsInTrash(item)) return;
                if (WaterHelper.IsEmpty(item)) return;
                if (!item.IsTag(WaterHelper.LIQUID_CONTAINER_TAG) || item.IsTag("WINE_CONTAINER_TAG")) return;
                if (IsContainerExcludedFromWaterAutomation(item, true)) return;

                _isApplyingPurify = true;
                try
                {
                    bool anyChanged = false;
                    bool skipFilters = ShouldApplyContainerSkipFilter(applyFiltersAndTablets, IsContainerAutoRefillFaucetEnabled(item), IsContainerAutoRefillSkipFilterEnabled(item));
                    bool skipUv = ShouldApplyContainerSkipUv(IsContainerAutoRefillFaucetEnabled(item), IsContainerAutoRefillSkipUvEnabled(item));

                    if (applyFiltersAndTablets && !skipFilters && ApplyFaucetFilters(item, baselineParts))
                    {
                        anyChanged = true;
                        MaintainFaucetFilters(false);
                    }

                    if (!skipUv && CanAutoUV())
                    {
                        string microbeTag = Liquid.GetCurrentPartFromId("microbe");
                        if (!string.IsNullOrEmpty(microbeTag))
                        {
                            int microbe = item.GetTagReadonly(microbeTag).GetInt();
                            if (microbe > 0)
                            {
                                WaterHelper.OnUVUsed(item);
                                anyChanged = true;
                            }
                        }
                    }

                    if (anyChanged)
                    {
                        if (applyFiltersAndTablets)
                        {
                            WaterFeatureHelper.InitWaterFeature(item, true);
                        }
                        else
                        {
                            WaterFeatureHelper.OnLiquidChanged(item, false);
                            WaterFeatureHelper.UpdateWaterFeature(item, false);
                        }
                    }
                }
                finally
                {
                    _isApplyingPurify = false;
                }
            }
            catch
            {
                _isApplyingPurify = false;
            }
        }

        public static GameItem GetDirectContainerOwnerItem(GameItem item)
        {
            if (item == null || item.parentInventory == null) return null;
            try
            {
                GameInventory startInv = item.parentInventory;
                GameItem directParent = startInv.parent as GameItem;
                if (directParent != null && directParent != item) return directParent;

                GameItem parentViaGraph = startInv.GetParentItem();
                if (parentViaGraph != null && parentViaGraph != item) return parentViaGraph;

                List<GraphNodeStorage> visited = new List<GraphNodeStorage>(8);
                visited.Add(startInv);
                int idx = 0;
                while (idx < visited.Count && visited.Count < 16)
                {
                    GraphNodeStorage node = visited[idx++];
                    if (node == null) continue;

                    GameItem asItem = node as GameItem;
                    if (asItem != null && asItem != item)
                    {
                        return asItem;
                    }

                    GraphNodeWindow gnw = node as GraphNodeWindow;
                    if (gnw != null && gnw.parentItems != null)
                    {
                        for (int i = 0; i < gnw.parentItems.Count; i++)
                        {
                            GameItem pi = gnw.parentItems[i];
                            if (pi != null && pi != item) return pi;
                        }
                    }

                    GameInventory gi = node as GameInventory;
                    if (gi != null && gi.parent != null && !visited.Contains(gi.parent))
                    {
                        visited.Add(gi.parent);
                    }

                    if (node.parents != null)
                    {
                        for (int i = 0; i < node.parents.Count; i++)
                        {
                            GraphNodeStorage pn = node.parents[i];
                            if (pn != null && !visited.Contains(pn)) visited.Add(pn);
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public static bool IsMachineOwnerEval(
            string ownerId,
            bool isSupportedWaterMachine,
            bool isDedicatedChemHost,
            bool hasMachineTag)
        {
            if (string.IsNullOrEmpty(ownerId) && !isSupportedWaterMachine && !isDedicatedChemHost && !hasMachineTag)
            {
                return false;
            }
            if (ownerId == "storage_bay_chem" || IsMachineBayId(ownerId))
            {
                return false;
            }
            return isSupportedWaterMachine || isDedicatedChemHost || hasMachineTag;
        }

        private static bool IsBottleInsideMachine(GameItem item)
        {
            GameItem owner = GetDirectContainerOwnerItem(item);
            if (owner == null) return false;
            return IsMachineOwnerEval(
                owner.identifier,
                IsSupportedWaterMachine(owner),
                IsDedicatedChemistryHostId(owner.identifier),
                owner.IsTag("MACHINE") || owner.IsGameItemType("MACHINE"));
        }

        public static bool IsEligibleForFaucetAutoRefillToggleEval(
            string identifier,
            bool isSalesJug,
            bool hasLiquidContainerTag,
            bool isWaterTank,
            bool hasChemProductTag,
            bool hasDropperTag,
            bool hasWineTag,
            bool hasRasTankTag)
        {
            if (isSalesJug || !hasLiquidContainerTag) return false;
            if (isWaterTank) return true;
            if (hasWineTag || hasRasTankTag || identifier == "ras_water_tank") return false;
            if (IsProtectedChemistryContainerIdentity(
                identifier,
                hasChemProductTag,
                hasDropperTag,
                hasWineTag,
                hasRasTankTag))
            {
                return false;
            }
            return true;
        }

        public static bool IsEligibleForFaucetAutoRefillToggle(GameItem item)
        {
            if (item == null) return false;
            return IsEligibleForFaucetAutoRefillToggleEval(
                item.identifier,
                IsSalesJugItem(item),
                item.IsTag(WaterHelper.LIQUID_CONTAINER_TAG),
                WaterTankHelper.IsTank(item),
                item.IsTag("CHEMICAL_PRODUCT_TAG"),
                item.IsTag("LIQUID_CONTAINER_DROPPER_TAG"),
                item.IsTag("WINE_CONTAINER_TAG"),
                item.IsTag("RAS_WATER_TANK_TAG"));
        }

        public static int ComputeMaxFaucetRefillPasses(int capacityParts)
        {
            const int VANILLA_SINGLE_DRAW_PARTS = 9999999;
            if (capacityParts <= VANILLA_SINGLE_DRAW_PARTS) return 1;
            int passes = (int)(((long)capacityParts + (long)VANILLA_SINGLE_DRAW_PARTS - 1L) / (long)VANILLA_SINGLE_DRAW_PARTS) + 1;
            if (passes < 1) passes = 1;
            if (passes > 256) passes = 256;
            return passes;
        }

        public static bool ShouldAllowAutoRefillSubOptionEval(bool autoRefillEnabled)
        {
            return autoRefillEnabled;
        }

        public static bool ShouldApplyContainerSkipUv(bool autoRefillEnabled, bool skipUvTag)
        {
            return autoRefillEnabled && skipUvTag;
        }

        public static bool ShouldApplyContainerSkipFilter(bool applyFiltersAndTablets, bool autoRefillEnabled, bool skipFilterTag)
        {
            return applyFiltersAndTablets && autoRefillEnabled && skipFilterTag;
        }

        public static bool IsContainerAutoRefillFaucetEnabled(GameItem item)
        {
            return item != null && item.IsTag(TAG_AUTO_REFILL_FAUCET);
        }

        public static bool IsContainerAutoRefillSkipUvEnabled(GameItem item)
        {
            return item != null && item.IsTag(TAG_AUTO_REFILL_FAUCET) && item.IsTag(TAG_AUTO_REFILL_SKIP_UV);
        }

        public static bool IsContainerAutoRefillSkipFilterEnabled(GameItem item)
        {
            return item != null && item.IsTag(TAG_AUTO_REFILL_FAUCET) && item.IsTag(TAG_AUTO_REFILL_SKIP_FILTER);
        }

        public static void SyncContainerWindowToggles(GameItem item)
        {
            if (item == null) return;
            if (WaterTankHelper.IsTank(item))
            {
                SyncTankRadio(item);
            }
            else
            {
                SyncBottleRefillToggle(item);
            }
        }

        public static void SetContainerAutoRefillSkipUv(GameItem item, bool skipUv)
        {
            if (item == null) return;
            if (!ShouldAllowAutoRefillSubOptionEval(IsContainerAutoRefillFaucetEnabled(item)))
            {
                item.DisableTag(TAG_AUTO_REFILL_SKIP_UV, false);
                SyncContainerWindowToggles(item);
                return;
            }
            if (skipUv) item.EnableTag(TAG_AUTO_REFILL_SKIP_UV, false);
            else item.DisableTag(TAG_AUTO_REFILL_SKIP_UV, false);
            SyncContainerWindowToggles(item);
        }

        public static void SetContainerAutoRefillSkipFilter(GameItem item, bool skipFilter)
        {
            if (item == null) return;
            if (!ShouldAllowAutoRefillSubOptionEval(IsContainerAutoRefillFaucetEnabled(item)))
            {
                item.DisableTag(TAG_AUTO_REFILL_SKIP_FILTER, false);
                SyncContainerWindowToggles(item);
                return;
            }
            if (skipFilter) item.EnableTag(TAG_AUTO_REFILL_SKIP_FILTER, false);
            else item.DisableTag(TAG_AUTO_REFILL_SKIP_FILTER, false);
            SyncContainerWindowToggles(item);
        }

        public static void SetContainerAutoRefillFaucet(GameItem item, bool enabled, bool deferEmptyRefillUntilWindowClose)
        {
            if (item == null) return;
            if (enabled)
            {
                item.EnableTag(TAG_AUTO_REFILL_FAUCET, false);
                SyncContainerWindowToggles(item);
                if (WaterHelper.IsEmpty(item) && GeneralHelper.IsItemOwned(item) && !IsInTrash(item))
                {
                    if (deferEmptyRefillUntilWindowClose)
                    {
                        _pendingEmptyRefillOnWindowClose.Add(item);
                    }
                    else
                    {
                        _pendingEmptyRefillOnWindowClose.Remove(item);
                        TryRefillContainerFromFaucet(item);
                    }
                }
            }
            else
            {
                _pendingEmptyRefillOnWindowClose.Remove(item);
                item.DisableTag(TAG_AUTO_REFILL_FAUCET, false);
                item.DisableTag(TAG_AUTO_REFILL_SKIP_UV, false);
                item.DisableTag(TAG_AUTO_REFILL_SKIP_FILTER, false);
                SyncContainerWindowToggles(item);
            }
        }

        public static void OnContainerConfigWindowClosed(GameItem item)
        {
            if (item == null) return;
            if (!_pendingEmptyRefillOnWindowClose.Remove(item)) return;
            if (!IsStoreSceneReady() || _isLoadingGame || SaveManager.IsDecoding) return;
            if (!IsLiveGameItem(item) || !IsContainerAutoRefillFaucetEnabled(item)) return;
            if (WaterHelper.IsEmpty(item) && GeneralHelper.IsItemOwned(item) && !IsInTrash(item))
            {
                TryRefillContainerFromFaucet(item);
            }
        }

        public static void TryRefillContainerFromFaucet(GameItem container)
        {
            TryRefillContainerFromFaucet(container, true);
        }

        public static void TryRefillContainerFromFaucetNowManual(GameItem container)
        {
            if (container == null) return;
            _pendingEmptyRefillOnWindowClose.Remove(container);
            int beforeVol = WaterHelper.GetTotalVolume(container);
            TryRefillContainerFromFaucet(container, false);
            int afterVol = WaterHelper.GetTotalVolume(container);
            if (afterVol <= beforeVol)
            {
                AudioHelper.UIAudioClicked();
            }
        }

        public static void TryRefillContainerFromFaucet(GameItem container, bool requireEmpty)
        {
            if (_isApplyingPurify || _isSimulatingPrice || _isInternalTransfer || _isRefillingFromFaucet || _isLoadingGame || SaveManager.IsDecoding || container == null) return;
            _isRefillingFromFaucet = true;
            try
            {
                if (!Enabled) return;
                if (!IsEligibleForFaucetAutoRefillToggle(container)) return;
                if (IsBottleInsideMachine(container) && !IsBottleRefillableInMachine(container)) return;
                if (!GeneralHelper.IsItemOwned(container)) return;
                if (IsInTrash(container)) return;
                bool isEmpty = WaterHelper.IsEmpty(container);
                if (requireEmpty)
                {
                    if (!isEmpty) return;
                }
                else
                {
                    if (WaterHelper.GetFreeCapacity(container) <= 0) return;
                }
                if (IsContainerExcludedFromWaterAutomation(container, !isEmpty)) return;

                NetworkUpgrade rustTap = NetworkUpgrade.GetUpgradeById("RUSTWATER_TAP");
                NetworkUpgrade gutterTap = NetworkUpgrade.GetUpgradeById("GUTTERFLOW_TAP");
                bool rustUnlocked = rustTap != null && rustTap.IsUnlocked();
                bool gutterUnlocked = gutterTap != null && gutterTap.IsUnlocked();
                if (!rustUnlocked && !gutterUnlocked) return;

                EmporiumEntry entry = EmporiumEntry.Instance;
                GameItem faucet = entry != null ? entry.faucet : null;
                if (faucet != null)
                {
                    int maxPasses = ComputeMaxFaucetRefillPasses(WaterHelper.GetTotalCapacity(container));
                    bool coalesceAudio = maxPasses > 1;
                    if (coalesceAudio) BeginBatchWaterAudio();
                    try
                    {
                        for (int pass = 0; pass < maxPasses && WaterHelper.GetFreeCapacity(container) > 0; pass++)
                        {
                            int beforeVol = WaterHelper.GetTotalVolume(container);
                            container.Target(faucet);
                            int afterVol = WaterHelper.GetTotalVolume(container);
                            if (afterVol <= beforeVol) break;
                        }
                    }
                    finally
                    {
                        if (coalesceAudio) EndBatchWaterAudio();
                    }
                    if (!WaterHelper.IsEmpty(container))
                    {
                        WaterHelper.UpdateWaterBottleSound(container);
                        SpriteHelper.UpdateWaterContainerSprite(container);
                        RefreshSingleLiquidTargetVisual(container);
                        return;
                    }
                }

                StoreStation station = StoreStation.Instance;
                if (station == null) return;

                int purity = -1;
                if (!WaterHelper.IsFaucetOnGutterflow() && rustUnlocked)
                {
                    purity = station.todayRustwaterPurity;
                }
                else if (gutterUnlocked)
                {
                    purity = station.todayGutterflowPurity;
                }
                else
                {
                    return;
                }

                AudioHelper.UseFaucet();
                WaterHelper.AddWater(container, 1, -1, true, purity, purity, true);
                WaterHelper.UpdateWaterBottleSound(container);
                SpriteHelper.UpdateWaterContainerSprite(container);
                RefreshSingleLiquidTargetVisual(container);
            }
            catch (Exception ex)
            {
                _faucetDispensingPending = false;
                Debug.LogWarning("[AllInOneWaterSystem] TryRefillContainerFromFaucet error: " + ex.Message);
            }
            finally
            {
                _isRefillingFromFaucet = false;
            }
        }

        public static void TryRefillSourceFromFaucet(GameItem source, GameItem target)
        {
            if (_isApplyingPurify || _isSimulatingPrice || _isInternalTransfer || _isRefillingFromFaucet || source == null) return;

            bool perContainerEnabled = IsContainerAutoRefillFaucetEnabled(source);
            if (!perContainerEnabled)
            {
                if (target == null) return;
                if (!FaucetAutoRefill) return;
                if (!WaterTankHelper.IsTank(target)) return;
                if (WaterTankHelper.IsTank(source)) return;
                if (!GeneralHelper.IsItemOwned(target) || IsInTrash(target)) return;
            }

            TryRefillContainerFromFaucet(source);
        }

        public static void MarkFaucetDispensing()
        {
            if (!_isSimulatingPrice)
            {
                _faucetDispensingPending = true;
            }
        }

        public static void OnWaterAdded(GameItem waterContainer, int[] baselineParts)
        {
            if (!_isSimulatingPrice && waterContainer != null && waterContainer.IsTag(WaterHelper.LIQUID_CONTAINER_TAG))
            {
                EnsureContainerVividTintAttached(waterContainer);
                RefreshItemVisual(waterContainer);
            }
            if (!_faucetDispensingPending) return;
            _faucetDispensingPending = false;
            if (_isSimulatingPrice || waterContainer == null) return;
            TryPurifyItem(waterContainer, true, baselineParts);
        }

        public static void RunFaucetCycleEnd()
        {
            if (!ShouldManageFaucetWindow()) return;
            try
            {
                if (_filterGrid == null || _filterGrid.childItems == null) return;
                List<GameItem> items = new List<GameItem>(_filterGrid.childItems);
                for (int i = 0; i < items.Count; i++)
                {
                    GameItem item = items[i];
                    if (item == null) continue;
                    EnsureItemDurabilityFeatureSynced(item, false);
                    if (item.onCycleEndSlotItemFunc != null)
                    {
                        item.onCycleEndSlotItemFunc(item, _filterGrid, null);
                    }
                    else if (item.identifier == "water_filter_adv")
                    {
                        DurabilityHelper.ChangeDurability(item, 50);
                    }
                }
                MaintainFaucetFilters(false);
            }
            catch
            {
            }
        }

        public static bool ShouldAutoSterilizeMachineOutputEval(
            bool canAutoUv,
            string machineId,
            bool machineAutoShipCfgEnabled,
            int shipMode,
            bool isManualClick,
            bool hasPurifyingPlant,
            bool hasSolventModule)
        {
            if (!canAutoUv || !machineAutoShipCfgEnabled || shipMode <= 0) return false;
            if (machineId == "evaporator") return !hasSolventModule;
            if (machineId == "hydroponic")
            {
                if (shipMode == 4 && !isManualClick && !hasPurifyingPlant) return false;
                return true;
            }
            return machineId == "water_purifier" || machineId == "moisture_farm";
        }

        public static void SterilizeSingleMachineOutputIfEligible(GameItem machine, bool isManualClick)
        {
            if (_isApplyingPurify || _isSimulatingPrice || machine == null) return;
            try
            {
                if (!CanAutoUV() || !IsItemOwnedActiveAndUnlocked(machine) || !IsSupportedWaterMachine(machine)) return;
                string mId = machine.identifier;
                bool allowAny = MachineAllowsAnyMatchMode(mId);
                int shipMode = GetMachineShipMode(machine, allowAny);
                bool hasPurifying = (mId == "hydroponic") && IsPurifyingPlantInHydroponic(machine);
                bool hasSolvent = (mId == "evaporator") && HasEvaporatorSolventModule(machine);
                if (!ShouldAutoSterilizeMachineOutputEval(true, mId, IsMachineAutoShipConfigEnabled(mId), shipMode, isManualClick, hasPurifying, hasSolvent))
                {
                    return;
                }
                GameItem bottle = FindBottleInMachine(machine, true);
                if (bottle != null)
                {
                    TryPurifyItem(bottle, false);
                }
            }
            catch
            {
            }
        }

        public static void SterilizeEligibleAutoShipOutputs()
        {
            if (_isApplyingPurify || _isSimulatingPrice) return;
            try
            {
                if (!CanAutoUV()) return;
                PlayerStore store = PlayerStore.Instance;
                if (store == null) return;
                List<GameItem> items = store.FindAllItem(true);
                if (items == null) return;
                for (int i = 0; i < items.Count; i++)
                {
                    GameItem m = items[i];
                    if (m != null && IsSupportedWaterMachine(m))
                    {
                        SterilizeSingleMachineOutputIfEligible(m, false);
                    }
                }
            }
            catch
            {
            }
        }

        // =====================================================================
        // Section 4: Vanilla Water Tank, Purifier, Moisture Farm, Evaporator & Hydroponic Auto Logistics
        // =====================================================================
        // Tank receive modes (sorted strictly by water quality High -> Low):
        // 0=Off, 1=Pure (200c/L), 2=HQ (100c/L), 3=Base (40c/L), 4=Ghost (27c/L), 5=Rust (20c/L), 6=Gutter (10c/L)
        public static int GetTankReceiveMode(GameItem tank)
        {
            if (tank == null) return 0;
            if (tank.IsTag(TAG_COLLECTOR_PURE)) return 1;
            if (tank.IsTag(TAG_COLLECTOR_HQ)) return 2;
            if (tank.IsTag(TAG_COLLECTOR_BASE)) return 3;
            if (tank.IsTag(TAG_COLLECTOR_GHOST)) return 4;
            if (tank.IsTag(TAG_COLLECTOR_RUST)) return 5;
            if (tank.IsTag(TAG_COLLECTOR_GUTTER)) return 6;
            return 0;
        }

        public static void SetTankReceiveMode(GameItem tank, int mode)
        {
            if (tank == null) return;
            tank.DisableTag(TAG_COLLECTOR_PURE, true);
            tank.DisableTag(TAG_COLLECTOR_HQ, true);
            tank.DisableTag(TAG_COLLECTOR_BASE, true);
            tank.DisableTag(TAG_COLLECTOR_GHOST, true);
            tank.DisableTag(TAG_COLLECTOR_RUST, true);
            tank.DisableTag(TAG_COLLECTOR_GUTTER, true);

            if (mode == 1) tank.EnableTag(TAG_COLLECTOR_PURE, false);
            else if (mode == 2) tank.EnableTag(TAG_COLLECTOR_HQ, false);
            else if (mode == 3) tank.EnableTag(TAG_COLLECTOR_BASE, false);
            else if (mode == 4) tank.EnableTag(TAG_COLLECTOR_GHOST, false);
            else if (mode == 5) tank.EnableTag(TAG_COLLECTOR_RUST, false);
            else if (mode == 6) tank.EnableTag(TAG_COLLECTOR_GUTTER, false);
            else tank.DisableTag(TAG_COLLECTOR_PURE, false);

            RefreshItemVisual(tank);
        }

        public static int TankModeToWaterIndex(int mode)
        {
            if (mode == 1) return WaterFeatureHelper.PURE_WATER_INDEX;
            if (mode == 2) return WaterFeatureHelper.HIGH_QUALITY_WATER_INDEX;
            if (mode == 3) return WaterFeatureHelper.BASE_WATER_INDEX;
            if (mode == 4) return WaterFeatureHelper.GHOST_WATER_INDEX;
            if (mode == 5) return WaterFeatureHelper.RUST_WATER_INDEX;
            if (mode == 6) return WaterFeatureHelper.GUTTERFLOW_WATER_INDEX;
            return -1;
        }

        public static int GetTankTargetTier(GameItem tank)
        {
            if (!TankAutoCollectEnabled || tank == null || !WaterTankHelper.IsTank(tank)) return -1;
            return TankModeToWaterIndex(GetTankReceiveMode(tank));
        }

        // Machine ship modes (sorted strictly by water quality High -> Low):
        // 0=Off, 1=Pure, 2=HQ, 3=Base, 4=Auto-Match Any Tank (Moisture Farm / Evaporator / Hydroponic)
        public static int GetMachineShipMode(GameItem machine, bool allowAnyMode)
        {
            if (machine == null) return 0;
            if (allowAnyMode && machine.IsTag(TAG_SHIP_ANY)) return 4;
            if (machine.IsTag(TAG_SHIP_PURE)) return 1;
            if (machine.IsTag(TAG_SHIP_HQ)) return 2;
            if (machine.IsTag(TAG_SHIP_BASE)) return 3;
            return 0;
        }

        public static void SetMachineShipMode(GameItem machine, int mode)
        {
            if (machine == null) return;
            machine.DisableTag(TAG_SHIP_PURE, true);
            machine.DisableTag(TAG_SHIP_HQ, true);
            machine.DisableTag(TAG_SHIP_BASE, true);
            machine.DisableTag(TAG_SHIP_ANY, true);

            if (mode == 1) machine.EnableTag(TAG_SHIP_PURE, false);
            else if (mode == 2) machine.EnableTag(TAG_SHIP_HQ, false);
            else if (mode == 3) machine.EnableTag(TAG_SHIP_BASE, false);
            else if (mode == 4) machine.EnableTag(TAG_SHIP_ANY, false);
            else machine.DisableTag(TAG_SHIP_PURE, false);
        }

        public static string GetTierLabel(int waterIndex)
        {
            if (waterIndex == WaterFeatureHelper.PURE_WATER_INDEX) return L("tier_pure", "純水");
            if (waterIndex == WaterFeatureHelper.HIGH_QUALITY_WATER_INDEX) return L("tier_hq", "優質水");
            if (waterIndex == WaterFeatureHelper.BASE_WATER_INDEX) return L("tier_base", "基礎水");
            if (waterIndex == WaterFeatureHelper.GHOST_WATER_INDEX) return L("tier_ghost", "幽靈水");
            if (waterIndex == WaterFeatureHelper.RUST_WATER_INDEX) return L("tier_rust", "鐵鏽水");
            if (waterIndex == WaterFeatureHelper.GUTTERFLOW_WATER_INDEX) return L("tier_gutter", "溝渠水");
            return L("tier_off", "關閉");
        }

        public static Color GetTierColor(int waterIndex)
        {
            if (waterIndex >= 0 && waterIndex < TIER_COLORS.Length) return TIER_COLORS[waterIndex];
            return COLOR_OFF;
        }

        public static string GetTierHex(int waterIndex)
        {
            if (waterIndex == WaterFeatureHelper.PURE_WATER_INDEX) return "#2EE6FF";
            if (waterIndex == WaterFeatureHelper.HIGH_QUALITY_WATER_INDEX) return "#2EF070";
            if (waterIndex == WaterFeatureHelper.BASE_WATER_INDEX) return "#FFDB33";
            if (waterIndex == WaterFeatureHelper.GHOST_WATER_INDEX) return "#CC57FF";
            if (waterIndex == WaterFeatureHelper.RUST_WATER_INDEX) return "#FF6B24";
            if (waterIndex == WaterFeatureHelper.GUTTERFLOW_WATER_INDEX) return "#D9383D";
            return "#9AA4B2";
        }

        public static void ConfigureVanillaWaterTank(GameItem tank)
        {
            if (tank == null || !WaterTankHelper.IsTank(tank)) return;
            CacheVanillaTankStrings(tank);
            AttachTankConfigWindow(tank);
            AttachTankOverlay(tank);
        }

        public static void AttachTankConfigWindow(GameItem tank)
        {
            if (tank == null || !WaterTankHelper.IsTank(tank)) return;
            if (_attachedTankWindows.Contains(tank) && tank.contentWindow != null)
            {
                SyncTankRadio(tank);
                return;
            }

            try
            {
                List<string> labels = new List<string>
                {
                    L("tier_off", "關閉"),
                    L("tier_pure", "純水"),
                    L("tier_hq", "優質水"),
                    L("tier_base", "基礎水"),
                    L("tier_ghost", "幽靈水"),
                    L("tier_rust", "鐵鏽水"),
                    L("tier_gutter", "溝渠水")
                };

                int currentMode = GetTankReceiveMode(tank);
                MachineryRadioList radio = new MachineryRadioList(labels, currentMode, delegate (int selectedIdx)
                {
                    SetTankReceiveMode(tank, selectedIdx);
                });

                MachineryButton collectNowBtn = new MachineryButton(
                    L("btn_collect_now", "立即蒐集"),
                    delegate
                    {
                        TryCollectIntoSingleTankNow(tank);
                    },
                    0,
                    0
                );
                collectNowBtn.SetFillWidth(true);

                bool refillOn = IsContainerAutoRefillFaucetEnabled(tank);

                MachineryRadioButton refillToggle = new MachineryRadioButton(
                    L("toggle_container_auto_refill", "空時自動補水"),
                    refillOn,
                    delegate (bool isOn)
                    {
                        SetContainerAutoRefillFaucet(tank, isOn, true);
                    }
                );

                MachineryRadioButton skipUvToggle = new MachineryRadioButton(
                    L("toggle_container_skip_uv", "不照 UV"),
                    IsContainerAutoRefillSkipUvEnabled(tank),
                    delegate (bool isOn)
                    {
                        SetContainerAutoRefillSkipUv(tank, isOn);
                    }
                ).SetTextColor(refillOn ? (Color?)null : COLOR_SUB_TOGGLE_LOCKED);

                MachineryRadioButton skipFilterToggle = new MachineryRadioButton(
                    L("toggle_container_skip_filter", "不經過濾器"),
                    IsContainerAutoRefillSkipFilterEnabled(tank),
                    delegate (bool isOn)
                    {
                        SetContainerAutoRefillSkipFilter(tank, isOn);
                    }
                ).SetTextColor(refillOn ? (Color?)null : COLOR_SUB_TOGGLE_LOCKED);

                MachineryStack stack = MachineryStack.Vertical(new PixelElement[] { radio, refillToggle, skipUvToggle, skipFilterToggle, collectNowBtn }).SetAlign(MachineryStack.Align.Start);
                MachineryPanel panel = MachineHelper.Panel(L("panel_auto_receive", "自動接收品質"), stack, "auto_water_receive", false);
                PixelWindow win = MachineHelper.CreateMachineryWindow(true, new MachineryPanel[] { panel });

                Action origOpen = win.openCallback;
                win.openCallback = delegate
                {
                    if (origOpen != null) origOpen();
                    SyncTankRadio(tank);
                };
                Action origClose = win.closeCallback;
                win.closeCallback = delegate
                {
                    if (origClose != null) origClose();
                    OnContainerConfigWindowClosed(tank);
                };

                tank.SetContentWindow(win);
                _attachedTankWindows.Add(tank);
                _tankRadios[tank] = radio;
                _tankRefillToggles[tank] = refillToggle;
                _tankSkipUvToggles[tank] = skipUvToggle;
                _tankSkipFilterToggles[tank] = skipFilterToggle;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] AttachTankConfigWindow error: " + ex.Message);
            }
        }

        public static void SyncTankRadio(GameItem tank)
        {
            if (tank == null) return;
            MachineryRadioList radio;
            if (_tankRadios.TryGetValue(tank, out radio) && radio != null)
            {
                int mode = GetTankReceiveMode(tank);
                if (radio.selected != mode)
                {
                    radio.Select(mode, false);
                }
            }
            bool refillOn = IsContainerAutoRefillFaucetEnabled(tank);
            MachineryRadioButton refillToggle;
            if (_tankRefillToggles.TryGetValue(tank, out refillToggle) && refillToggle != null)
            {
                refillToggle.SetOn(refillOn, false);
            }
            MachineryRadioButton skipUvToggle;
            if (_tankSkipUvToggles.TryGetValue(tank, out skipUvToggle) && skipUvToggle != null)
            {
                skipUvToggle.SetOn(refillOn && IsContainerAutoRefillSkipUvEnabled(tank), false);
                skipUvToggle.SetTextColor(refillOn ? (Color?)null : COLOR_SUB_TOGGLE_LOCKED);
            }
            MachineryRadioButton skipFilterToggle;
            if (_tankSkipFilterToggles.TryGetValue(tank, out skipFilterToggle) && skipFilterToggle != null)
            {
                skipFilterToggle.SetOn(refillOn && IsContainerAutoRefillSkipFilterEnabled(tank), false);
                skipFilterToggle.SetTextColor(refillOn ? (Color?)null : COLOR_SUB_TOGGLE_LOCKED);
            }
        }

        public static bool IsOwnCreatedBottleWindow(GameItem item)
        {
            return item != null && item.contentWindow != null && _ownCreatedBottleWindows.Contains(item);
        }

        public static bool IsOwnAttachedTankWindow(GameItem item)
        {
            return item != null && WaterTankHelper.IsTank(item) && item.contentWindow != null && _attachedTankWindows.Contains(item);
        }

        public static void AttachWaterContainerConfigWindow(GameItem container)
        {
            if (container == null || WaterTankHelper.IsTank(container)) return;
            if (!IsEligibleForFaucetAutoRefillToggle(container)) return;
            if (_attachedBottleWindows.Contains(container) && container.contentWindow != null)
            {
                SyncBottleRefillToggle(container);
                return;
            }

            try
            {
                bool refillOn = IsContainerAutoRefillFaucetEnabled(container);

                MachineryRadioButton refillToggle = new MachineryRadioButton(
                    L("toggle_container_auto_refill", "空時自動補水"),
                    refillOn,
                    delegate (bool isOn)
                    {
                        SetContainerAutoRefillFaucet(container, isOn, true);
                    }
                );

                MachineryRadioButton skipUvToggle = new MachineryRadioButton(
                    L("toggle_container_skip_uv", "不照 UV"),
                    IsContainerAutoRefillSkipUvEnabled(container),
                    delegate (bool isOn)
                    {
                        SetContainerAutoRefillSkipUv(container, isOn);
                    }
                ).SetTextColor(refillOn ? (Color?)null : COLOR_SUB_TOGGLE_LOCKED);

                MachineryRadioButton skipFilterToggle = new MachineryRadioButton(
                    L("toggle_container_skip_filter", "不經過濾器"),
                    IsContainerAutoRefillSkipFilterEnabled(container),
                    delegate (bool isOn)
                    {
                        SetContainerAutoRefillSkipFilter(container, isOn);
                    }
                ).SetTextColor(refillOn ? (Color?)null : COLOR_SUB_TOGGLE_LOCKED);

                MachineryStack stack = MachineryStack.Vertical(new PixelElement[] { refillToggle, skipUvToggle, skipFilterToggle }).SetAlign(MachineryStack.Align.Start);
                MachineryPanel refillPanel = MachineHelper.Panel(null, stack, "auto_water_refill", false);

                if (container.contentWindow == null)
                {
                    PixelWindow win = MachineHelper.CreateMachineryWindow(true, new MachineryPanel[] { refillPanel });
                    Action origOpen = win.openCallback;
                    win.openCallback = delegate
                    {
                        if (origOpen != null) origOpen();
                        SyncBottleRefillToggle(container);
                    };
                    Action origClose = win.closeCallback;
                    win.closeCallback = delegate
                    {
                        if (origClose != null) origClose();
                        OnContainerConfigWindowClosed(container);
                    };

                    container.SetContentWindow(win);
                    _ownCreatedBottleWindows.Add(container);
                    _attachedBottleWindows.Add(container);
                    _bottleRefillToggles[container] = refillToggle;
                    _bottleSkipUvToggles[container] = skipUvToggle;
                    _bottleSkipFilterToggles[container] = skipFilterToggle;
                    return;
                }

                PixelWindow existingWin = container.contentWindow;
                GameSlotInventory filterSlot = existingWin.childElement as GameSlotInventory;
                if (filterSlot != null && (container.IsTag("FILTER_CONTAINER_TAG") || container.identifier == "water_pitcher"))
                {
                    MachineryPanel filterPanel = MachineHelper.Panel(L("panel_filters", "濾水器"), filterSlot, "pitcher_filter", false);
                    MachineryPanelRow newRow = new MachineryPanelRow(new MachineryPanel[] { filterPanel, refillPanel });
                    existingWin.Attach(newRow);

                    Action origOpen = existingWin.openCallback;
                    existingWin.openCallback = delegate
                    {
                        if (origOpen != null) origOpen();
                        SyncBottleRefillToggle(container);
                    };
                    Action origClose = existingWin.closeCallback;
                    existingWin.closeCallback = delegate
                    {
                        if (origClose != null) origClose();
                        OnContainerConfigWindowClosed(container);
                    };

                    existingWin.Validate();
                    _attachedBottleWindows.Add(container);
                    _bottleRefillToggles[container] = refillToggle;
                    _bottleSkipUvToggles[container] = skipUvToggle;
                    _bottleSkipFilterToggles[container] = skipFilterToggle;
                    return;
                }

                MachineryPanelRow existingRow = existingWin.childElement as MachineryPanelRow;
                if (existingRow != null && existingRow.Panels != null)
                {
                    for (int i = 0; i < existingRow.Panels.Count; i++)
                    {
                        if (existingRow.Panels[i] != null && existingRow.Panels[i].role == "auto_water_refill")
                        {
                            _attachedBottleWindows.Add(container);
                            return;
                        }
                    }

                    existingRow.Add(refillPanel);
                    Action origOpen = existingWin.openCallback;
                    existingWin.openCallback = delegate
                    {
                        if (origOpen != null) origOpen();
                        SyncBottleRefillToggle(container);
                    };
                    Action origClose = existingWin.closeCallback;
                    existingWin.closeCallback = delegate
                    {
                        if (origClose != null) origClose();
                        OnContainerConfigWindowClosed(container);
                    };

                    existingWin.Validate();
                    _attachedBottleWindows.Add(container);
                    _bottleRefillToggles[container] = refillToggle;
                    _bottleSkipUvToggles[container] = skipUvToggle;
                    _bottleSkipFilterToggles[container] = skipFilterToggle;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] AttachWaterContainerConfigWindow error: " + ex.Message);
            }
        }

        public static void SyncBottleRefillToggle(GameItem container)
        {
            if (container == null) return;
            bool refillOn = IsContainerAutoRefillFaucetEnabled(container);
            MachineryRadioButton refillToggle;
            if (_bottleRefillToggles.TryGetValue(container, out refillToggle) && refillToggle != null)
            {
                refillToggle.SetOn(refillOn, false);
            }
            MachineryRadioButton skipUvToggle;
            if (_bottleSkipUvToggles.TryGetValue(container, out skipUvToggle) && skipUvToggle != null)
            {
                skipUvToggle.SetOn(refillOn && IsContainerAutoRefillSkipUvEnabled(container), false);
                skipUvToggle.SetTextColor(refillOn ? (Color?)null : COLOR_SUB_TOGGLE_LOCKED);
            }
            MachineryRadioButton skipFilterToggle;
            if (_bottleSkipFilterToggles.TryGetValue(container, out skipFilterToggle) && skipFilterToggle != null)
            {
                skipFilterToggle.SetOn(refillOn && IsContainerAutoRefillSkipFilterEnabled(container), false);
                skipFilterToggle.SetTextColor(refillOn ? (Color?)null : COLOR_SUB_TOGGLE_LOCKED);
            }
        }

        public static bool IsSupportedWaterMachine(GameItem item)
        {
            if (item == null) return false;
            string id = item.identifier;
            return id == "water_purifier"
                || id == "moisture_farm"
                || id == "evaporator"
                || id == "hydroponic";
        }

        public static bool MachineAllowsAnyMatchMode(string machineId)
        {
            return machineId == "moisture_farm"
                || machineId == "evaporator"
                || machineId == "hydroponic";
        }

        private static HashSet<GameItem> GetAttachedMachineSet(string machineId)
        {
            if (machineId == "moisture_farm") return _attachedMoistureFarms;
            if (machineId == "evaporator") return _attachedEvaporators;
            if (machineId == "hydroponic") return _attachedHydroponics;
            return _attachedPurifiers;
        }

        private static Dictionary<GameItem, MachineryRadioList> GetMachineRadioMap(string machineId)
        {
            if (machineId == "moisture_farm") return _moistureRadios;
            if (machineId == "evaporator") return _evaporatorRadios;
            if (machineId == "hydroponic") return _hydroponicRadios;
            return _purifierRadios;
        }

        private static HashSet<GameItem> GetHookedMachineVisualSet(string machineId)
        {
            if (machineId == "moisture_farm") return _hookedMoistureVisuals;
            if (machineId == "evaporator") return _hookedEvaporatorVisuals;
            if (machineId == "hydroponic") return _hookedHydroponicVisuals;
            return _hookedPurifierVisuals;
        }

        public static void ConfigurePurifier(GameItem purifier)
        {
            if (purifier == null || purifier.identifier != "water_purifier") return;
            AttachMachineShipPanel(purifier);
            AttachMachineOverlayAndDirectPour(purifier);
        }

        public static void ConfigureMoistureFarm(GameItem farm)
        {
            if (farm == null || farm.identifier != "moisture_farm") return;
            AttachMachineShipPanel(farm);
            AttachMachineOverlayAndDirectPour(farm);
        }

        public static void ConfigureEvaporator(GameItem evaporator)
        {
            if (evaporator == null || evaporator.identifier != "evaporator") return;
            AttachMachineShipPanel(evaporator);
            AttachMachineOverlayAndDirectPour(evaporator);
        }

        public static void ConfigureHydroponic(GameItem hydroponic)
        {
            if (hydroponic == null || hydroponic.identifier != "hydroponic") return;
            AttachMachineShipPanel(hydroponic);
            AttachMachineOverlayAndDirectPour(hydroponic);
        }

        public static void AttachMachineShipPanel(GameItem machine)
        {
            if (machine == null || machine.contentWindow == null || !IsSupportedWaterMachine(machine)) return;
            string mId = machine.identifier;
            bool allowAny = MachineAllowsAnyMatchMode(mId);
            HashSet<GameItem> attachedSet = GetAttachedMachineSet(mId);
            Dictionary<GameItem, MachineryRadioList> radioMap = GetMachineRadioMap(mId);

            if (attachedSet.Contains(machine))
            {
                SyncMachineRadio(machine);
                return;
            }

            try
            {
                MachineryPanelRow row = machine.contentWindow.childElement as MachineryPanelRow;
                if (row == null) return;
                if (row.GetPanel("auto_water_ship") != null)
                {
                    attachedSet.Add(machine);
                    return;
                }

                List<string> labels = new List<string>
                {
                    L("tier_off", "關閉"),
                    L("tier_pure", "純水"),
                    L("tier_hq", "優質水"),
                    L("tier_base", "基礎水")
                };
                if (allowAny)
                {
                    labels.Add(L("tier_any_match", "自動配對儲水槽"));
                }

                int currentMode = GetMachineShipMode(machine, allowAny);
                MachineryRadioList radio = new MachineryRadioList(labels, currentMode, delegate (int selectedIdx)
                {
                    SetMachineShipMode(machine, selectedIdx);
                });

                MachineryButton shipNowBtn = new MachineryButton(
                    L("btn_ship_now", "立即出貨"),
                    delegate
                    {
                        TryShipSingleMachineNow(machine);
                    },
                    0,
                    0
                );
                shipNowBtn.SetFillWidth(true);

                MachineryStack stack = MachineryStack.Vertical(new PixelElement[] { radio, shipNowBtn });
                MachineryPanel panel = MachineHelper.Panel(L("panel_auto_ship", "自動出貨"), stack, "auto_water_ship", false);
                row.Add(panel);

                Action origOpen = machine.contentWindow.openCallback;
                machine.contentWindow.openCallback = delegate
                {
                    if (origOpen != null) origOpen();
                    SyncMachineRadio(machine);
                };

                machine.contentWindow.Validate();
                attachedSet.Add(machine);
                radioMap[machine] = radio;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] AttachMachineShipPanel error: " + ex.Message);
            }
        }

        public static void SyncMachineRadio(GameItem machine)
        {
            if (machine == null || !IsSupportedWaterMachine(machine)) return;
            string mId = machine.identifier;
            Dictionary<GameItem, MachineryRadioList> radioMap = GetMachineRadioMap(mId);
            MachineryRadioList radio;
            if (radioMap.TryGetValue(machine, out radio) && radio != null)
            {
                int mode = GetMachineShipMode(machine, MachineAllowsAnyMatchMode(mId));
                if (radio.selected != mode)
                {
                    radio.Select(mode, false);
                }
            }
        }

        public static bool IsNaturalWaterOrContaminantId(string liquidId)
        {
            return liquidId == "water"
                || liquidId == "chlorine"
                || liquidId == "heavy_metal"
                || liquidId == "organic_waste"
                || liquidId == "microplastic"
                || liquidId == "microbe"
                || liquidId == "chemical_contaminant"
                || liquidId == "physical_contaminant"
                || liquidId == "mineral"
                || liquidId == "debris";
        }

        public static bool HasNonWaterChemistryLiquids(GameItem container)
        {
            if (container == null) return false;
            try
            {
                List<Liquid> liquids = Liquid.Liquids;
                for (int i = 0; i < liquids.Count; i++)
                {
                    Liquid liq = liquids[i];
                    if (liq == null || IsNaturalWaterOrContaminantId(liq.identifier)) continue;
                    if (container.GetTagReadonly(liq.currentPart).GetInt() > 0)
                    {
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        public static int GetWaterVolumeParts(GameItem container)
        {
            if (container == null) return 0;
            try
            {
                string waterTag = Liquid.GetCurrentPartFromId("water");
                if (string.IsNullOrEmpty(waterTag)) return 0;
                return container.GetTagReadonly(waterTag).GetInt();
            }
            catch
            {
                return 0;
            }
        }

        public static bool IsMachineBayId(string id)
        {
            return id == "machine_bay" || id == "machine_bay_ext";
        }

        public static bool IsDedicatedChemistryHostId(string id)
        {
            return id == "storage_bay_chem"
                || id == "blender"
                || id == "heating_plate"
                || id == "chem_finisher"
                || id == "ras"
                || id == "dna_manipulator";
        }

        public static bool IsProtectedChemistryContainerIdentity(
            string identifier,
            bool hasChemProductTag,
            bool hasDropperTag,
            bool hasWineTag,
            bool hasRasTankTag)
        {
            if (hasChemProductTag || hasDropperTag || hasWineTag || hasRasTankTag) return true;
            if (string.IsNullOrEmpty(identifier)) return false;
            if (identifier == "1ml_dropper" || identifier == "5ml_dropper" || identifier == "ras_water_tank")
            {
                return true;
            }
            return identifier.StartsWith("med_bottle_", StringComparison.Ordinal);
        }

        public static bool IsProtectedChemistryLiquidContent(
            int totalVolumeParts,
            int waterParts,
            bool hasNonWaterChemistryLiquids)
        {
            if (hasNonWaterChemistryLiquids) return true;
            if (totalVolumeParts > 0 && waterParts <= 0) return true;
            return false;
        }

        public static int EvaluateAncestorContainerExclusion(
            string ancestorId,
            bool ancestorIsPinned,
            bool ancestorIsSupportedWaterMachine,
            bool ancestorIsWaterTank,
            bool evaporatorHasSolventModule)
        {
            if (IsDedicatedChemistryHostId(ancestorId)) return EXCLUDE_CHEMISTRY_HOST;
            if (ancestorId == "evaporator" && evaporatorHasSolventModule) return EXCLUDE_CHEMISTRY_HOST;
            if (ancestorIsSupportedWaterMachine || ancestorIsWaterTank || IsMachineBayId(ancestorId))
            {
                return EXCLUDE_NONE;
            }
            if (ancestorIsPinned && ancestorId != "storage_bay_gun")
            {
                return EXCLUDE_PINNED_STORAGE;
            }
            return EXCLUDE_NONE;
        }

        public static bool IsPinnableExclusionStorageHost(GameItem host)
        {
            if (host == null) return false;
            string id = host.identifier;
            if (IsMachineBayId(id) || IsDedicatedChemistryHostId(id) || id == "storage_bay_gun") return false;
            if (IsSupportedWaterMachine(host) || WaterTankHelper.IsTank(host) || IsSalesJugItem(host)) return false;
            if (host.IsTag(WaterHelper.LIQUID_CONTAINER_TAG)) return false;
            return host.IsTag("CONTAINER_TAG") || host.IsGameItemType("STORAGE") || host.contentWindow != null;
        }

        public static int GetContainerExclusionReason(GameItem container, bool checkLiquidContents)
        {
            if (container == null) return EXCLUDE_CHEMISTRY_CONTAINER;
            try
            {
                string id = container.identifier;
                if (id == SALES_JUG_ID)
                {
                    if (checkLiquidContents && !WaterHelper.IsEmpty(container))
                    {
                        int jugTotal = WaterHelper.GetTotalVolume(container);
                        int jugWater = GetWaterVolumeParts(container);
                        if (IsProtectedChemistryLiquidContent(jugTotal, jugWater, HasNonWaterChemistryLiquids(container)))
                        {
                            return EXCLUDE_CHEMISTRY_LIQUID;
                        }
                    }
                    return EXCLUDE_NONE;
                }

                if (WaterTankHelper.IsTank(container))
                {
                    if (ItemPinHelper.IsPinned(container))
                    {
                        return EXCLUDE_PINNED_ITEM;
                    }
                    if (checkLiquidContents && !WaterHelper.IsEmpty(container))
                    {
                        int tankTotal = WaterHelper.GetTotalVolume(container);
                        int tankWater = GetWaterVolumeParts(container);
                        if (IsProtectedChemistryLiquidContent(tankTotal, tankWater, HasNonWaterChemistryLiquids(container)))
                        {
                            return EXCLUDE_CHEMISTRY_LIQUID;
                        }
                    }
                }
                else
                {
                    bool isWine = container.IsTag("WINE_CONTAINER_TAG");
                    bool isRasTank = container.IsTag("RAS_WATER_TANK_TAG") || id == "ras_water_tank";
                    if (isWine || isRasTank) return EXCLUDE_CHEMISTRY_CONTAINER;

                    if (ItemPinHelper.IsPinned(container))
                    {
                        return EXCLUDE_PINNED_ITEM;
                    }

                    if (checkLiquidContents && !WaterHelper.IsEmpty(container))
                    {
                        int totalVol = WaterHelper.GetTotalVolume(container);
                        int waterVol = GetWaterVolumeParts(container);
                        if (IsProtectedChemistryLiquidContent(totalVol, waterVol, HasNonWaterChemistryLiquids(container)))
                        {
                            return EXCLUDE_CHEMISTRY_LIQUID;
                        }
                    }

                    if (IsProtectedChemistryContainerIdentity(
                        id,
                        container.IsTag("CHEMICAL_PRODUCT_TAG"),
                        container.IsTag("LIQUID_CONTAINER_DROPPER_TAG"),
                        isWine,
                        isRasTank))
                    {
                        return EXCLUDE_CHEMISTRY_CONTAINER;
                    }
                }

                GameInventory startInv = container.parentInventory;
                if (startInv != null)
                {
                    List<GraphNodeStorage> visited = new List<GraphNodeStorage>(8);
                    visited.Add(startInv);
                    int idx = 0;
                    while (idx < visited.Count && visited.Count < 32)
                    {
                        GraphNodeStorage node = visited[idx++];
                        if (node == null) continue;

                        GameItem ancestor = node as GameItem;
                        if (ancestor != null && ancestor != container)
                        {
                            bool isWaterMachine = IsSupportedWaterMachine(ancestor);
                            bool isWaterTank = WaterTankHelper.IsTank(ancestor);
                            bool evapSolvent = (ancestor.identifier == "evaporator") && HasEvaporatorSolventModule(ancestor);
                            int ancReason = EvaluateAncestorContainerExclusion(
                                ancestor.identifier,
                                ItemPinHelper.IsPinned(ancestor),
                                isWaterMachine,
                                isWaterTank,
                                evapSolvent);
                            if (ancReason != EXCLUDE_NONE) return ancReason;

                            // Bottle belongs directly to a Water Machine (which has its own Auto-Ship toggle);
                            // do not inherit Pin state from an outer Storage/Machine Bay pinned solely for grid sorting.
                            if (isWaterMachine) continue;
                        }

                        GraphNodeWindow gnw = node as GraphNodeWindow;
                        if (gnw != null && gnw.parentItems != null)
                        {
                            for (int i = 0; i < gnw.parentItems.Count; i++)
                            {
                                GameItem pi = gnw.parentItems[i];
                                if (pi != null && !visited.Contains(pi)) visited.Add(pi);
                            }
                        }

                        GameInventory gi = node as GameInventory;
                        if (gi != null && gi.parent != null && !visited.Contains(gi.parent))
                        {
                            visited.Add(gi.parent);
                        }

                        if (node.parents != null)
                        {
                            for (int i = 0; i < node.parents.Count; i++)
                            {
                                GraphNodeStorage pn = node.parents[i];
                                if (pn != null && !visited.Contains(pn)) visited.Add(pn);
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            return EXCLUDE_NONE;
        }

        public static bool IsContainerExcludedFromWaterAutomation(GameItem container, bool checkLiquidContents)
        {
            return GetContainerExclusionReason(container, checkLiquidContents) != EXCLUDE_NONE;
        }

        public static GameItem GetEvaporatorInputBottle(GameItem evaporator)
        {
            if (evaporator == null || evaporator.identifier != "evaporator") return null;
            try
            {
                GameSlotInventory slot = MachineHelper.GetBodyStorage(evaporator, 2) as GameSlotInventory;
                if (slot != null && slot.childItem != null && slot.childItem.IsTag(WaterHelper.LIQUID_CONTAINER_TAG) && !slot.childItem.IsTag("WINE_CONTAINER_TAG"))
                {
                    return slot.childItem;
                }
            }
            catch
            {
            }
            return null;
        }

        public static GameItem GetEvaporatorDistillateBottle(GameItem evaporator, bool requireNonEmpty)
        {
            if (evaporator == null || evaporator.identifier != "evaporator") return null;
            if (HasEvaporatorSolventModule(evaporator)) return null;
            try
            {
                GameSlotInventory slot = MachineHelper.GetBodyStorage(evaporator, 3) as GameSlotInventory;
                if (slot != null && slot.childItem != null)
                {
                    GameItem c = slot.childItem;
                    if (c.IsTag(WaterHelper.LIQUID_CONTAINER_TAG) && !c.IsTag("WINE_CONTAINER_TAG"))
                    {
                        bool nonEmpty = !WaterHelper.IsEmpty(c);
                        if ((!requireNonEmpty || nonEmpty) && !IsContainerExcludedFromWaterAutomation(c, nonEmpty))
                        {
                            return c;
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public static bool HasEvaporatorSolventModule(GameItem evaporator)
        {
            if (evaporator == null) return false;
            try
            {
                List<GameItem> mods = MachineHelper.GetModules(evaporator);
                if (mods != null)
                {
                    for (int i = 0; i < mods.Count; i++)
                    {
                        if (mods[i] != null && mods[i].identifier == "evaporator_module_solvent_recovery")
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        public static bool IsPurifyingPlantInHydroponic(GameItem hydroponic)
        {
            if (hydroponic == null || hydroponic.identifier != "hydroponic") return false;
            try
            {
                GameSlotInventory seedSlot = MachineHydroponic.GetInputSlot(hydroponic);
                GameItem seed = seedSlot != null ? seedSlot.childItem : null;
                if (seed == null) return false;
                return PlantGeneticsHelper.GetTraitRank(seed, "purifying") > 0;
            }
            catch
            {
                return false;
            }
        }

        public static GameItem FindBottleInMachine(GameItem machine, bool requireNonEmpty)
        {
            if (machine == null) return null;
            try
            {
                if (machine.identifier == "evaporator")
                {
                    return GetEvaporatorDistillateBottle(machine, requireNonEmpty);
                }
                if (machine.identifier == "hydroponic")
                {
                    GameItem wb = MachineHydroponic.GetWaterSlotItem(machine);
                    if (wb != null && wb.IsTag(WaterHelper.LIQUID_CONTAINER_TAG) && !wb.IsTag("WINE_CONTAINER_TAG"))
                    {
                        bool nonEmpty = !WaterHelper.IsEmpty(wb);
                        if ((!requireNonEmpty || nonEmpty) && !IsContainerExcludedFromWaterAutomation(wb, nonEmpty))
                        {
                            return wb;
                        }
                    }
                    return null;
                }

                List<GameItem> children = machine.FindAllChildItems();
                if (children == null) return null;
                for (int i = 0; i < children.Count; i++)
                {
                    GameItem c = children[i];
                    if (c != null && c.IsTag(WaterHelper.LIQUID_CONTAINER_TAG) && !c.IsTag("WINE_CONTAINER_TAG"))
                    {
                        bool nonEmpty = !WaterHelper.IsEmpty(c);
                        if ((!requireNonEmpty || nonEmpty) && !IsContainerExcludedFromWaterAutomation(c, nonEmpty))
                        {
                            return c;
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        private static GameInventory GetLiveTrashcanGrid(EmporiumEntry entry)
        {
            if (entry == null) return null;
            if (entry.trashcan != null && entry.trashcan.contentWindow != null)
            {
                GameInventory live = entry.trashcan.contentWindow.child as GameInventory;
                if (live != null) return live;
            }
            return entry.trashcanInvElement;
        }

        public static bool IsInTrash(GameItem item)
        {
            if (item == null) return true;
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null) return false;
            if (item.identifier == "smuggler_bay_mod") return false;

            GameInventory inv = item.parentInventory;
            if (inv == null) return false;

            GameInventory liveTrash = GetLiveTrashcanGrid(entry);
            if (entry.trashInvElement != null && inv == entry.trashInvElement) return true;
            if (liveTrash != null && inv == liveTrash) return true;
            if (entry.trashcanInvElement != null && inv == entry.trashcanInvElement) return true;

            List<GraphNodeStorage> visited = new List<GraphNodeStorage>(8);
            visited.Add(inv);
            int idx = 0;
            while (idx < visited.Count && visited.Count < 32)
            {
                GraphNodeStorage node = visited[idx++];
                if (node == null) continue;
                if (entry.trashInvElement != null && node == entry.trashInvElement) return true;
                if (liveTrash != null && node == liveTrash) return true;
                if (entry.trashcanInvElement != null && node == entry.trashcanInvElement) return true;

                GameItem giItem = node as GameItem;
                if (giItem != null && giItem.identifier == "smuggler_bay_mod")
                {
                    continue;
                }

                GraphNodeWindow gnw = node as GraphNodeWindow;
                if (gnw != null && gnw.parentItems != null)
                {
                    for (int i = 0; i < gnw.parentItems.Count; i++)
                    {
                        GameItem pi = gnw.parentItems[i];
                        if (pi != null && !visited.Contains(pi)) visited.Add(pi);
                    }
                }

                GameInventory gi = node as GameInventory;
                if (gi != null && gi.parent != null && !visited.Contains(gi.parent))
                {
                    visited.Add(gi.parent);
                }

                if (node.parents != null)
                {
                    for (int i = 0; i < node.parents.Count; i++)
                    {
                        GraphNodeStorage pn = node.parents[i];
                        if (pn != null && !visited.Contains(pn)) visited.Add(pn);
                    }
                }
            }
            return false;
        }

        public static bool IsItemOwnedActiveAndUnlocked(GameItem item)
        {
            if (item == null) return false;
            if (!GeneralHelper.IsItemOwned(item)) return false;
            if (IsInTrash(item)) return false;
            if (GeneralHelper.IsItemLocked(item) || item.IsTag("ITEM_BEHIND_LOCK_TAG")) return false;
            return true;
        }

        private static bool IsTankOwnedAndReceivable(GameItem tank)
        {
            if (!IsItemOwnedActiveAndUnlocked(tank)) return false;
            if (!WaterTankHelper.IsTank(tank)) return false;
            if (!tank.IsTag(WaterHelper.LIQUID_CONTAINER_TAG)) return false;
            if (GetContainerExclusionReason(tank, !WaterHelper.IsEmpty(tank)) != EXCLUDE_NONE) return false;
            return WaterHelper.GetFreeCapacity(tank) > 0;
        }

        private static int TransferBottleToTank(GameItem bottle, GameItem tank, int targetTier, bool allowRefill)
        {
            if (bottle == null || tank == null || bottle == tank) return 0;
            if (!IsTankOwnedAndReceivable(tank)) return 0;
            if (WaterHelper.IsEmpty(bottle)) return 0;

            int bottleTier = WaterFeatureHelper.GetWaterIndex(bottle);
            if (bottleTier != targetTier) return 0;

            if (!WaterHelper.IsEmpty(tank))
            {
                int existingTier = WaterFeatureHelper.GetWaterIndex(tank);
                if (existingTier != targetTier) return 0;
            }

            int beforeVol = WaterHelper.GetTotalVolume(bottle);
            if (beforeVol <= 0) return 0;

            bool prevInternal = _isInternalTransfer;
            _isInternalTransfer = true;
            try
            {
                WaterHelper.TransferLiquid(bottle, tank);
            }
            finally
            {
                _isInternalTransfer = prevInternal;
            }

            int afterVol = WaterHelper.GetTotalVolume(bottle);
            int moved = beforeVol - afterVol;
            if (moved > 0)
            {
                WaterHelper.UpdateContainerGoodType(tank);
                WaterHelper.UpdateContainerGoodType(bottle);
                if (!WaterHelper.IsEmpty(bottle))
                {
                    WaterFeatureHelper.UpdateWaterFeature(bottle, false);
                }
                RefreshItemVisual(tank);
                RefreshItemVisual(bottle);

                // Purifier or Hydroponic water bottle fully shipped -> refill from faucet so it runs again next night
                if (allowRefill && WaterHelper.IsEmpty(bottle) && IsBottleRefillableInMachine(bottle))
                {
                    bool prev = _isInternalTransfer;
                    _isInternalTransfer = false;
                    try { TryRefillSourceFromFaucet(bottle, tank); }
                    finally { _isInternalTransfer = prev; }
                    GameItem machine = GetBottleParentMachine(bottle);
                    if (machine != null) RefreshItemVisual(machine);
                }
            }
            return moved;
        }

        private static GameItem GetBottleParentMachine(GameItem bottle)
        {
            if (bottle == null || bottle.parentInventory == null) return null;
            try
            {
                GameItem directParent = GetDirectContainerOwnerItem(bottle);
                if (directParent != null && IsSupportedWaterMachine(directParent))
                {
                    return directParent;
                }

                PlayerStore store = PlayerStore.Instance;
                if (store == null) return null;
                List<GameItem> all = store.FindAllItem(true);
                if (all == null) return null;
                for (int i = 0; i < all.Count; i++)
                {
                    GameItem m = all[i];
                    if (m == null || !IsSupportedWaterMachine(m)) continue;
                    if (m.identifier == "evaporator")
                    {
                        if (GetEvaporatorInputBottle(m) == bottle || GetEvaporatorDistillateBottle(m, false) == bottle)
                            return m;
                    }
                    else if (FindBottleInMachine(m, false) == bottle)
                    {
                        return m;
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public static bool IsBottleRefillableInMachine(GameItem bottle)
        {
            GameItem m = GetBottleParentMachine(bottle);
            if (m == null) return false;
            if (m.identifier == "water_purifier") return true;
            if (m.identifier == "hydroponic")
            {
                return MachineHydroponic.GetWaterSlotItem(m) == bottle;
            }
            if (m.identifier == "evaporator")
            {
                // Only the input container (when completely empty & not using solvent recovery) is ever refilled, NEVER the distillate output container!
                return !HasEvaporatorSolventModule(m) && GetEvaporatorInputBottle(m) == bottle;
            }
            return false;
        }

        private static void TryRefillEvaporatorInputIfEmpty(GameItem evaporator, GameItem referenceTank)
        {
            if (evaporator == null || evaporator.identifier != "evaporator" || referenceTank == null) return;
            if (!EvaporatorAutoShipEnabled) return;
            if (GetMachineShipMode(evaporator, true) <= 0) return;
            if (HasEvaporatorSolventModule(evaporator)) return;

            GameItem distBottle = GetEvaporatorDistillateBottle(evaporator, false);
            GameItem inBottle = GetEvaporatorInputBottle(evaporator);
            if (distBottle == null || inBottle == null || !WaterHelper.IsEmpty(inBottle)) return;
            if (!FaucetAutoRefill && !IsContainerAutoRefillFaucetEnabled(inBottle)) return;
            if (IsContainerExcludedFromWaterAutomation(inBottle, false)) return;

            bool prev = _isInternalTransfer;
            _isInternalTransfer = false;
            try
            {
                TryRefillSourceFromFaucet(inBottle, referenceTank);
                RefreshItemVisual(inBottle);
                RefreshItemVisual(evaporator);
            }
            finally
            {
                _isInternalTransfer = prev;
            }
        }

        private static bool IsMachineAutoShipConfigEnabled(string machineId)
        {
            if (machineId == "water_purifier") return PurifierAutoShipEnabled;
            if (machineId == "moisture_farm") return MoistureFarmAutoShipEnabled;
            if (machineId == "evaporator") return EvaporatorAutoShipEnabled;
            if (machineId == "hydroponic") return HydroponicAutoShipEnabled;
            return false;
        }

        private static int ResolveMachineTargetShipTier(GameItem machine, GameItem bottle, bool isManualClick)
        {
            if (machine == null || bottle == null || WaterHelper.IsEmpty(bottle)) return -1;
            string mId = machine.identifier;
            if (!IsMachineAutoShipConfigEnabled(mId)) return -1;

            bool allowAny = MachineAllowsAnyMatchMode(mId);
            int mode = GetMachineShipMode(machine, allowAny);
            if (mode <= 0) return -1;

            // For Hydroponic in Auto-Match Any Tank mode (mode == 4), overnight auto-ship requires a purifying plant (e.g. Hydroreed 水蘆葦) so ordinary crop irrigation water isn't drained accidentally
            if (mId == "hydroponic" && mode == 4 && !isManualClick && !IsPurifyingPlantInHydroponic(machine))
            {
                return -1;
            }

            int actualTier = WaterFeatureHelper.GetWaterIndex(bottle);
            if (actualTier < 0 || actualTier > 5) return -1;

            if (allowAny && mode == 4)
            {
                return actualTier;
            }

            int targetTier = TankModeToWaterIndex(mode);
            return (actualTier == targetTier) ? targetTier : -1;
        }

        private static int ShipMachineToTanks(GameItem machine, Dictionary<int, List<GameItem>> tanksByTier, bool isManualClick)
        {
            if (!IsItemOwnedActiveAndUnlocked(machine)) return 0;
            GameItem bottle = FindBottleInMachine(machine, true);
            int targetTier = ResolveMachineTargetShipTier(machine, bottle, isManualClick);

            int totalMoved = 0;
            GameItem usedTank = null;
            if (targetTier >= 0)
            {
                List<GameItem> tanks;
                if (tanksByTier.TryGetValue(targetTier, out tanks) && tanks != null && tanks.Count > 0)
                {
                    usedTank = tanks[0];
                    for (int i = 0; i < tanks.Count; i++)
                    {
                        int moved = TransferBottleToTank(bottle, tanks[i], targetTier, false);
                        if (moved > 0) usedTank = tanks[i];
                        totalMoved += moved;
                        if (WaterHelper.IsEmpty(bottle)) break;
                    }

                    if (totalMoved > 0 && WaterHelper.IsEmpty(bottle) && IsBottleRefillableInMachine(bottle) && usedTank != null)
                    {
                        bool prev = _isInternalTransfer;
                        _isInternalTransfer = false;
                        try { TryRefillSourceFromFaucet(bottle, usedTank); }
                        finally { _isInternalTransfer = prev; }
                        RefreshItemVisual(bottle);
                    }
                }
            }

            // If this is an Evaporator with Auto-Ship active and its input container evaporated completely dry (zero chemical residue), refill input from faucet
            if (machine.identifier == "evaporator")
            {
                if (usedTank == null)
                {
                    foreach (KeyValuePair<int, List<GameItem>> kv in tanksByTier)
                    {
                        if (kv.Value != null && kv.Value.Count > 0) { usedTank = kv.Value[0]; break; }
                    }
                }
                if (usedTank != null)
                {
                    TryRefillEvaporatorInputIfEmpty(machine, usedTank);
                }
            }

            if (totalMoved > 0)
            {
                if (machine.identifier == "hydroponic")
                {
                    RefreshHydroponicSprite(machine);
                }
                RefreshItemVisual(machine);
            }
            return totalMoved;
        }

        private static void RefreshHydroponicSprite(GameItem hydroponic)
        {
            if (hydroponic == null || hydroponic.identifier != "hydroponic") return;
            try
            {
                GameItem waterBottle = MachineHydroponic.GetWaterSlotItem(hydroponic);
                GameSlotInventory inputSlot = MachineHydroponic.GetInputSlot(hydroponic);
                GameItem seed = inputSlot != null ? inputSlot.childItem : null;
                bool canWater = seed != null && waterBottle != null
                    && WaterHelper.GetCurrentCapacityML(waterBottle) >= HydroponicHelper.GetWaterUsePerCycle(seed);
                bool active = string.Equals(MachineProgressHelper.GetMachineState(hydroponic), "STATE_WORKING", StringComparison.Ordinal)
                    && MachineHelper.CanPower(hydroponic)
                    && canWater;
                hydroponic.SetSpriteAndShape("Items/items_hydroponic_plant", active ? "hydroponic" : "hydroponic_off");
                hydroponic.Validate();
            }
            catch
            {
            }
        }

        private static Dictionary<int, List<GameItem>> CollectOwnedReceivingTanksByTier(out bool anyTank)
        {
            anyTank = false;
            Dictionary<int, List<GameItem>> map = new Dictionary<int, List<GameItem>>();
            for (int t = 0; t < 6; t++)
            {
                map[t] = new List<GameItem>();
            }

            if (!TankAutoCollectEnabled) return map;
            PlayerStore store = PlayerStore.Instance;
            if (store == null) return map;
            List<GameItem> all = store.FindAllItem(true);
            if (all == null) return map;

            for (int i = 0; i < all.Count; i++)
            {
                GameItem item = all[i];
                int tier = GetTankTargetTier(item);
                if (tier >= 0 && tier < 6 && IsTankOwnedAndReceivable(item))
                {
                    map[tier].Add(item);
                    anyTank = true;
                }
            }

            foreach (KeyValuePair<int, List<GameItem>> kv in map)
            {
                kv.Value.Sort(delegate (GameItem a, GameItem b)
                {
                    bool aEmpty = WaterHelper.IsEmpty(a);
                    bool bEmpty = WaterHelper.IsEmpty(b);
                    if (aEmpty != bEmpty) return aEmpty ? 1 : -1;
                    return WaterHelper.GetFreeCapacity(a).CompareTo(WaterHelper.GetFreeCapacity(b));
                });
            }

            return map;
        }

        private static void TryCollectIntoSingleTankNow(GameItem tank)
        {
            if (!TankAutoCollectEnabled || tank == null) return;
            try
            {
                int targetTier = GetTankTargetTier(tank);
                if (targetTier < 0 || !IsTankOwnedAndReceivable(tank))
                {
                    AudioHelper.UIAudioClicked();
                    return;
                }

                PlayerStore store = PlayerStore.Instance;
                if (store == null) return;
                List<GameItem> all = store.FindAllItem(true);
                if (all == null) return;

                int totalMoved = 0;
                BeginBatchWaterAudio();
                try
                {
                    for (int i = 0; i < all.Count; i++)
                    {
                        GameItem item = all[i];
                        if (!IsItemOwnedActiveAndUnlocked(item) || !IsSupportedWaterMachine(item)) continue;

                        SterilizeSingleMachineOutputIfEligible(item, true);
                        GameItem bottle = FindBottleInMachine(item, true);
                        int shipTier = ResolveMachineTargetShipTier(item, bottle, true);
                        if (shipTier != targetTier) continue;

                        int moved = TransferBottleToTank(bottle, tank, targetTier, true);
                        if (moved > 0)
                        {
                            totalMoved += moved;
                            if (item.identifier == "evaporator")
                            {
                                TryRefillEvaporatorInputIfEmpty(item, tank);
                            }
                            if (item.identifier == "hydroponic")
                            {
                                RefreshHydroponicSprite(item);
                            }
                            RefreshItemVisual(item);
                        }
                        if (!IsTankOwnedAndReceivable(tank)) break;
                    }
                }
                finally
                {
                    EndBatchWaterAudio();
                }

                if (totalMoved > 0) AudioHelper.PourWater();
                else AudioHelper.UIAudioClicked();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] TryCollectIntoSingleTankNow error: " + ex.Message);
            }
        }

        private static void TryShipSingleMachineNow(GameItem machine)
        {
            if (!Enabled || machine == null) return;
            try
            {
                bool anyTank;
                Dictionary<int, List<GameItem>> tanks = CollectOwnedReceivingTanksByTier(out anyTank);
                if (!anyTank)
                {
                    AudioHelper.UIAudioClicked();
                    return;
                }

                SterilizeSingleMachineOutputIfEligible(machine, true);
                int moved = ShipMachineToTanks(machine, tanks, true);
                if (moved > 0) AudioHelper.PourWater();
                else AudioHelper.UIAudioClicked();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] TryShipSingleMachineNow error: " + ex.Message);
            }
        }

        private static void OnGoingSleepLate()
        {
            if (!Enabled) return;
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store == null) return;
                List<GameItem> all = store.FindAllItem(true);
                if (all == null || all.Count == 0) return;

                // Maintain faucet filters right after overnight Hydroponic harvest & before machine refills
                MaintainFaucetFilters(false);

                // Ensure any new pure/water outputs inside active auto-shipping water machines are UV-sterilized first (never touching loose containers or chemistry cultures)
                SterilizeEligibleAutoShipOutputs();

                bool anyTank;
                Dictionary<int, List<GameItem>> tanks = CollectOwnedReceivingTanksByTier(out anyTank);
                if (!anyTank) return;

                int totalShippedParts = 0;
                int machineCount = 0;

                BeginBatchWaterAudio();
                try
                {
                    for (int i = 0; i < all.Count; i++)
                    {
                        GameItem item = all[i];
                        if (!IsItemOwnedActiveAndUnlocked(item) || !IsSupportedWaterMachine(item)) continue;

                        int moved = ShipMachineToTanks(item, tanks, false);
                        if (moved > 0)
                        {
                            totalShippedParts += moved;
                            machineCount++;
                        }
                    }
                }
                finally
                {
                    EndBatchWaterAudio();
                }

                if (totalShippedParts > 0)
                {
                    Debug.Log("[AllInOneWaterSystem] Overnight shipped " + (totalShippedParts / 1000000f).ToString("0.##") + "L from " + machineCount + " machine(s).");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] OnGoingSleepLate error: " + ex.Message);
            }
        }

        // =====================================================================
        // Section 5: Clean-Room Quantitative Sales Jug (jgm_sales_jug)
        // =====================================================================
        public static bool IsSalesJugItem(GameItem item)
        {
            if (item == null) return false;
            string id = item.identifier;
            return id == SALES_JUG_ID
                || id == "water_seller_bottle"
                || id == "water_seller_bottle_tiny";
        }

        public static GameItem CreateSalesJug()
        {
            GameItem item = ItemDirectory.CreateEmptyItem(SALES_JUG_ID);
            item.SetSpriteAndShape("Items/water_container4", "xl");
            item.name = L("sales_jug_name", "定量售水專用桶");
            item.shortDescription = L("sales_jug_desc", "自動依顧客剩餘預算截斷水量的售水桶。雙擊可從儲水槽一鍵抽水或退回超額水量，顧客離開時餘水自動退回。");
            item.identifier = SALES_JUG_ID;
            item.SetGameItemType("HOUSEHOLD_GOOD");
            // Use official vanilla transparent container water fill & highlight shapes (isTransparentContainer = true, sheetPage = 4), tinted with our 6-tier vivid palette
            WaterHelper.InitLiquidContainerItem(item, SALES_JUG_CAPACITY_ML, 0, false, false, false, true, 4);
            AudioHelper.InitPlasticBottle(item);
            AttachSalesJugVividTint(item);
            return item;
        }

        private static List<ItemSpriteModifier> BuildSalesJugSpriteModifiers(GameItem item)
        {
            if (item == null || _isSimulatingPrice || WaterHelper.IsEmpty(item) || WaterHelper.GetCurrentCapacityML(item) <= 0) return null;

            string capStr = ComputeSalesJugVisualCapStep(item);
            if (string.IsNullOrEmpty(capStr) || capStr == "0") return null;

            string sp = string.IsNullOrEmpty(item.spritePath) ? "xl" : item.spritePath;
            List<ItemSpriteModifier> result = new List<ItemSpriteModifier>(2);

            if (VividSalesJugColors && !item.IsTag("WINE_CONTAINER_TAG") && !HasNonWaterChemistryLiquids(item))
            {
                int tier = WaterFeatureHelper.GetWaterIndex(item);
                Color vividColor = GetTierColor(tier);
                Sprite neutralFill = GetNeutralContainerFillSprite("Items/water_container4", sp + "_blue_" + capStr);
                if (neutralFill != null)
                {
                    result.Add(new ItemSpriteModifier(neutralFill, Vector2.zero, 0, false, 0, false, vividColor));
                }
                else
                {
                    string tierHex = MetaHelper.ColorToHex(vividColor);
                    Sprite fallbackFill = LoadCachedAtlasSprite("Items/water_container4", sp + "_" + Liquid.GetColorBase(tierHex) + "_" + capStr);
                    if (fallbackFill != null)
                    {
                        result.Add(new ItemSpriteModifier(fallbackFill, Vector2.zero, 0, false, 0, false, vividColor));
                    }
                }

                Sprite vividHl = LoadCachedAtlasSprite("Items/water_container4", sp + "_hl_" + capStr);
                if (vividHl != null)
                {
                    result.Add(new ItemSpriteModifier(vividHl, Vector2.zero, 0, false, 1, false, new Color(1f, 1f, 1f, 0.78f)));
                }
                return result;
            }

            string hex = WaterHelper.GetLiquidContainerColor(item);
            Sprite vanillaFill = LoadCachedAtlasSprite("Items/water_container4", sp + "_" + Liquid.GetColorBase(hex) + "_" + capStr);
            if (vanillaFill != null)
            {
                result.Add(new ItemSpriteModifier(vanillaFill, Vector2.zero, 0, false, 0, false, MetaHelper.HexToColor(hex, 1f)));
            }

            Sprite hlSprite = LoadCachedAtlasSprite("Items/water_container4", sp + "_hl_" + capStr);
            if (hlSprite != null)
            {
                result.Add(new ItemSpriteModifier(hlSprite, Vector2.zero, 0, false, 1, false, Color.white));
            }

            return result;
        }

        public static void AttachSalesJugVividTint(GameItem jug)
        {
            if (jug == null || jug.identifier != SALES_JUG_ID) return;
            if (_salesJugSpriteModifierFunc == null)
            {
                _salesJugSpriteModifierFunc = BuildSalesJugSpriteModifiers;
            }
            if (jug.getItemSpriteModifierForItemFunc != _salesJugSpriteModifierFunc)
            {
                jug.getItemSpriteModifierForItemFunc = _salesJugSpriteModifierFunc;
            }
        }

        private static string ComputeSalesJugVisualCapStep(GameItem item)
        {
            if (item == null) return null;
            int totalParts = WaterHelper.GetTotalVolume(item);
            if (totalParts <= 0) return null;

            int pct = -1;
            StoreClient client = null;
            int remBudget = -1;
            long curVal = -1L;
            try
            {
                client = GetActiveBuyingClient();
                if (client != null && client.useClientBudget)
                {
                    remBudget = GetClientRemainingBudgetForJug(client, item);
                    if (remBudget > 0)
                    {
                        curVal = item.GetNegociatedValue();
                    }
                }
            }
            catch
            {
            }

            // Cache includes curVal and remBudget so bargain percentage changes (-10% / +10%) immediately update fill level
            if (item == _jugPctItem && totalParts == _jugPctParts && client == _jugPctClient && remBudget == _jugPctBudget && curVal == _jugPctCurVal)
            {
                pct = _jugPctValue;
            }
            else
            {
                if (remBudget > 0 && curVal > 0L)
                {
                    pct = Mathf.Clamp(Mathf.CeilToInt((float)curVal * 100f / (float)remBudget), 1, 100);
                }
                _jugPctItem = item;
                _jugPctParts = totalParts;
                _jugPctClient = client;
                _jugPctBudget = remBudget;
                _jugPctCurVal = curVal;
                _jugPctValue = pct;
            }

            // Fallback when no budget-limited client is active: scale against vanilla water_jug 6L (6,000,000 parts) so small volumes never integer-truncate to 0%
            if (pct <= 0)
            {
                pct = Mathf.Clamp(Mathf.CeilToInt((float)totalParts * 100f / 6000000f), 1, 100);
            }

            // Any water at all shows at least the 25% step so the tier colour is clearly visible
            if (pct < 20) pct = 20;
            return SpriteHelper.MapCapacity(pct);
        }

        private static GameItem _jugPctItem;
        private static int _jugPctParts = -1;
        private static StoreClient _jugPctClient;
        private static int _jugPctBudget = -1;
        private static long _jugPctCurVal = -1L;
        private static int _jugPctValue = -1;

        public static Sprite GetNeutralContainerFillSprite(string atlasPath, string spriteName)
        {
            try
            {
                if (string.IsNullOrEmpty(atlasPath) || string.IsNullOrEmpty(spriteName)) return null;
                string cacheKey = atlasPath + ":" + spriteName;

                Sprite cached;
                if (_neutralContainerFillSprites.TryGetValue(cacheKey, out cached) && cached != null)
                {
                    return cached;
                }

                Sprite src = LoadCachedAtlasSprite(atlasPath, spriteName);
                if (src == null) return null;

                int fullW;
                int fullH;
                Color[] pixels = ReadSpritePixelsBottomUp(src, out fullW, out fullH);
                if (pixels == null || fullW <= 2 || fullH <= 2 || pixels.Length != fullW * fullH) return null;

                Color[] neutralPixels = new Color[fullW * fullH];
                int opaqueCount = 0;
                int totalPx = fullW * fullH;
                for (int i = 0; i < totalPx; i++)
                {
                    Color c = pixels[i];
                    if (c.a <= 0.01f)
                    {
                        neutralPixels[i] = Color.clear;
                    }
                    else
                    {
                        opaqueCount++;
                        float maxCh = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                        float lum = 0.25f * c.r + 0.50f * c.g + 0.25f * c.b;
                        float shade = Mathf.Clamp01(0.70f * maxCh + 0.30f * lum + 0.18f);
                        float alpha = Mathf.Clamp(c.a * 1.45f, 0.80f, 0.96f);
                        neutralPixels[i] = new Color(shade, shade, shade, alpha);
                    }
                }

                if (opaqueCount == 0) return null;

                Texture2D tex = new Texture2D(fullW, fullH, TextureFormat.RGBA32, false);
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.SetPixels(neutralPixels);
                tex.Apply(false, false);

                Vector2 pivot = new Vector2(src.pivot.x / fullW, src.pivot.y / fullH);
                Sprite built = Sprite.Create(tex, new Rect(0, 0, fullW, fullH), pivot, src.pixelsPerUnit);
                _neutralContainerFillSprites[cacheKey] = built;
                return built;
            }
            catch
            {
                return null;
            }
        }

        private static Sprite LoadCachedAtlasSprite(string atlasPath, string spriteName)
        {
            if (string.IsNullOrEmpty(atlasPath) || string.IsNullOrEmpty(spriteName)) return null;
            string key = atlasPath + ":" + spriteName;
            Sprite cached;
            if (_cachedAtlasSprites.TryGetValue(key, out cached))
            {
                return cached;
            }
            Sprite loaded = RenderHandler.LoadFromAtlas(atlasPath, spriteName);
            if (loaded == null || loaded == RenderHandler.unknownSprite)
            {
                return null;
            }
            _cachedAtlasSprites[key] = loaded;
            return loaded;
        }

        private static Sprite GetNeutralJugWaterFillSprite(string capStr)
        {
            if (string.IsNullOrEmpty(capStr) || capStr == "0") return null;
            return GetNeutralContainerFillSprite("Items/water_container4", "xl_blue_" + capStr);
        }

        public static bool ResolveVanillaTransparentContainerSpec(GameItem item, out bool isDropper, out int sheetPage)
        {
            isDropper = false;
            sheetPage = 0;
            if (item == null) return false;
            string id = item.identifier;
            if (id == SALES_JUG_ID || WaterTankHelper.IsTank(item)) return false;

            if (id == "1ml_dropper" || id == "5ml_dropper")
            {
                isDropper = true;
                sheetPage = 3;
                return true;
            }
            if (id == "25ml_cylinder" || id == "50ml_cylinder" || id == "100ml_cylinder"
                || id == "mini_bottle" || id == "small_bottled_water" || id == "bottled_water" || id == "large_bottled_water")
            {
                isDropper = false;
                sheetPage = 3;
                return true;
            }
            if (id == "water_jug" || id == "water_pitcher")
            {
                isDropper = false;
                sheetPage = 4;
                return true;
            }
            if (item.IsTag("LIQUID_CONTAINER_DROPPER_TAG"))
            {
                isDropper = true;
                sheetPage = 3;
                return true;
            }
            return false;
        }

        public static void EnsureContainerVividTintAttached(GameItem container)
        {
            if (container == null || _isSimulatingPrice) return;
            if (container.identifier == SALES_JUG_ID)
            {
                AttachSalesJugVividTint(container);
                return;
            }
            if (WaterTankHelper.IsTank(container)) return;
            bool isDrop;
            int page;
            if (ResolveVanillaTransparentContainerSpec(container, out isDrop, out page))
            {
                AttachGeneralContainerVividTint(container, isDrop, page);
            }
        }

        private static List<ItemSpriteModifier> BuildVanillaContainerSpriteModifiers(GameItem item, bool isDropper, int sheetPage, string sp, string capStr)
        {
            try
            {
                string hex = WaterHelper.GetLiquidContainerColor(item);
                string colorBase = Liquid.GetColorBase(hex);
                Color tint = MetaHelper.HexToColor(hex, 1f);

                if (isDropper)
                {
                    Sprite dropSprite = LoadCachedAtlasSprite("Items/water_container3", sp + "_" + colorBase);
                    if (dropSprite == null) return null;
                    List<ItemSpriteModifier> dList = new List<ItemSpriteModifier>(1);
                    dList.Add(new ItemSpriteModifier(dropSprite, Vector2.zero, 0, false, 0, false, tint));
                    return dList;
                }

                string atlas = "Items/water_container" + sheetPage;
                List<ItemSpriteModifier> list = new List<ItemSpriteModifier>(2);
                Sprite fill = LoadCachedAtlasSprite(atlas, sp + "_" + colorBase + "_" + capStr);
                if (fill != null)
                {
                    list.Add(new ItemSpriteModifier(fill, Vector2.zero, 0, false, 0, false, tint));
                }
                Sprite hl = LoadCachedAtlasSprite(atlas, sp + "_hl_" + capStr);
                if (hl != null)
                {
                    list.Add(new ItemSpriteModifier(hl, Vector2.zero, 0, false, 1, false, Color.white));
                }
                return list.Count > 0 ? list : null;
            }
            catch
            {
                return null;
            }
        }

        private static List<ItemSpriteModifier> BuildGeneralContainerSpriteModifiers(GameItem item)
        {
            if (item == null || _isSimulatingPrice || WaterHelper.IsEmpty(item)) return null;

            bool isDropper;
            int sheetPage;
            if (!ResolveVanillaTransparentContainerSpec(item, out isDropper, out sheetPage) || sheetPage <= 0)
            {
                return null;
            }

            int curCap = WaterHelper.GetCurrentCapacity(item);
            if (curCap <= 0 || (!isDropper && WaterHelper.GetCurrentCapacityML(item) <= 0)) return null;
            string capStr = SpriteHelper.MapCapacity(curCap);
            if (string.IsNullOrEmpty(capStr) || capStr == "0") return null;

            string sp = item.spritePath;
            if (string.IsNullOrEmpty(sp)) return null;

            if (!VividContainerColors || item.IsTag("WINE_CONTAINER_TAG") || HasNonWaterChemistryLiquids(item))
            {
                return BuildVanillaContainerSpriteModifiers(item, isDropper, sheetPage, sp, capStr);
            }

            int tier = WaterFeatureHelper.GetWaterIndex(item);
            if (tier < 0 || tier >= TIER_COLORS.Length)
            {
                return BuildVanillaContainerSpriteModifiers(item, isDropper, sheetPage, sp, capStr);
            }
            Color vividColor = TIER_COLORS[tier];

            if (isDropper)
            {
                Sprite dropFill = GetNeutralContainerFillSprite("Items/water_container3", sp + "_blue");
                if (dropFill == null)
                {
                    dropFill = LoadCachedAtlasSprite("Items/water_container3", sp + "_blue");
                }
                if (dropFill != null)
                {
                    List<ItemSpriteModifier> dList = new List<ItemSpriteModifier>(1);
                    dList.Add(new ItemSpriteModifier(dropFill, Vector2.zero, 0, false, 0, false, vividColor));
                    return dList;
                }
                return BuildVanillaContainerSpriteModifiers(item, isDropper, sheetPage, sp, capStr);
            }

            string atlas = "Items/water_container" + sheetPage;
            string spriteName = sp + "_blue_" + capStr;
            Sprite fillSprite = GetNeutralContainerFillSprite(atlas, spriteName);
            if (fillSprite == null)
            {
                string missKey = atlas + ":" + spriteName;
                if (!_loggedNeutralFillMisses.Contains(missKey))
                {
                    _loggedNeutralFillMisses.Add(missKey);
                    Debug.LogWarning("[AllInOneWaterSystem] Neutral fill sprite failed for " + missKey + " (id=" + item.identifier + "); using direct vivid tint fallback.");
                }
                fillSprite = LoadCachedAtlasSprite(atlas, spriteName);
                if (fillSprite == null)
                {
                    string tierHex = MetaHelper.ColorToHex(vividColor);
                    fillSprite = LoadCachedAtlasSprite(atlas, sp + "_" + Liquid.GetColorBase(tierHex) + "_" + capStr);
                }
                if (fillSprite == null)
                {
                    return BuildVanillaContainerSpriteModifiers(item, isDropper, sheetPage, sp, capStr);
                }
            }

            List<ItemSpriteModifier> list = new List<ItemSpriteModifier>(2);
            list.Add(new ItemSpriteModifier(fillSprite, Vector2.zero, 0, false, 0, false, vividColor));

            Sprite hl = LoadCachedAtlasSprite(atlas, sp + "_hl_" + capStr);
            if (hl != null)
            {
                list.Add(new ItemSpriteModifier(hl, Vector2.zero, 0, false, 1, false, new Color(1f, 1f, 1f, 0.78f)));
            }
            return list;
        }

        public static void AttachGeneralContainerVividTint(GameItem container, bool isDropper, int sheetPage)
        {
            if (container == null || container.identifier == SALES_JUG_ID || WaterTankHelper.IsTank(container)) return;
            if (sheetPage <= 0) return;
            if (_generalContainerSpriteModifierFunc == null)
            {
                _generalContainerSpriteModifierFunc = BuildGeneralContainerSpriteModifiers;
            }
            if (container.getItemSpriteModifierForItemFunc != _generalContainerSpriteModifierFunc)
            {
                container.getItemSpriteModifierForItemFunc = _generalContainerSpriteModifierFunc;
            }
        }

        public static StoreClient GetActiveBuyingClient()
        {
            PlayerStore store = PlayerStore.Instance;
            if (store == null || store.currentClientInstance == null) return null;
            StoreClient client = store.currentClientInstance.GetClientBlueprint();
            if (client == null || !client.IsClientBuying() || client.isRegularSellDisable) return null;
            return client;
        }

        private static bool IsTierAcceptedByMask(int tierIdx, int mask)
        {
            return tierIdx >= 0 && tierIdx < 31 && (mask & (1 << tierIdx)) != 0;
        }

        private static int GetClientAcceptedWaterTierMask(StoreClient client)
        {
            if (client == null || !client.IsClientBuying() || client.isRegularSellDisable) return 0;
            if (client == _lastProbedWaterClient)
            {
                return _lastProbedWaterClientTierMask;
            }

            int[] zeroParts = new int[Liquid.Liquids.Count];
            bool prevSim = _isSimulatingPrice;
            _isSimulatingPrice = true;
            GameItem probeJug = null;
            int mask = 0;
            try
            {
                probeJug = CreateSalesJug();
                if (probeJug == null) return 0;

                // Test against all 6 water tiers so both general merchants (BUY / SELLNBUY)
                // and tier-selective water buyers (e.g. waterStockpiler) are recognized accurately.
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    SetRawLiquidParts(probeJug, zeroParts);
                    int tierIdx;
                    if (attempt == 0)
                    {
                        WaterHelper.AddPureWater(probeJug, 1000000);
                        tierIdx = WaterFeatureHelper.PURE_WATER_INDEX;
                    }
                    else if (attempt == 1)
                    {
                        WaterHelper.AddHighQualityWater(probeJug, 1000000);
                        tierIdx = WaterFeatureHelper.HIGH_QUALITY_WATER_INDEX;
                    }
                    else if (attempt == 2)
                    {
                        WaterHelper.AddBaseWater(probeJug, 1000000);
                        tierIdx = WaterFeatureHelper.BASE_WATER_INDEX;
                    }
                    else if (attempt == 3)
                    {
                        WaterHelper.AddGhostWater(probeJug, 1000000);
                        tierIdx = WaterFeatureHelper.GHOST_WATER_INDEX;
                    }
                    else if (attempt == 4)
                    {
                        WaterHelper.AddRustWater(probeJug, 1000000);
                        tierIdx = WaterFeatureHelper.RUST_WATER_INDEX;
                    }
                    else
                    {
                        WaterHelper.AddGutterflow(probeJug, 1000000);
                        tierIdx = WaterFeatureHelper.GUTTERFLOW_WATER_INDEX;
                    }

                    WaterFeatureHelper.InitWaterFeature(probeJug, true);
                    WaterHelper.UpdateContainerGoodType(probeJug);
                    if (client.IsClientBuyingThisItem(probeJug, false) && tierIdx >= 0 && tierIdx < 31)
                    {
                        mask |= (1 << tierIdx);
                    }
                }
            }
            finally
            {
                if (probeJug != null)
                {
                    try { probeJug.Destroy(); } catch { }
                }
                _isSimulatingPrice = prevSim;
            }

            _lastProbedWaterClient = client;
            _lastProbedWaterClientTierMask = mask;
            return mask;
        }

        private static bool DoesClientBuyWater(StoreClient client)
        {
            return GetClientAcceptedWaterTierMask(client) != 0;
        }

        private static bool HasExistingSalesJugOnCounter()
        {
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null || entry.backInvinvElement == null || entry.backInvinvElement.childItems == null)
                return false;

            bool legacyModActive = IsModActive("water_seller");
            List<GameItem> items = entry.backInvinvElement.childItems;
            for (int i = 0; i < items.Count; i++)
            {
                GameItem it = items[i];
                if (it == null || !GeneralHelper.IsItemOwned(it)) continue;
                if (it.identifier == SALES_JUG_ID) return true;
                if (legacyModActive && (it.identifier == "water_seller_bottle" || it.identifier == "water_seller_bottle_tiny"))
                {
                    return true;
                }
            }
            return false;
        }

        private static void PurgeOrphanedLegacySalesBottles(List<GameItem> allItems)
        {
            if (allItems == null || IsModActive("water_seller")) return;
            List<GameItem> orphans = new List<GameItem>();
            for (int i = 0; i < allItems.Count; i++)
            {
                GameItem it = allItems[i];
                if (it != null && (it.identifier == "water_seller_bottle" || it.identifier == "water_seller_bottle_tiny"))
                {
                    orphans.Add(it);
                }
            }
            for (int i = 0; i < orphans.Count; i++)
            {
                GameItem orphan = orphans[i];
                try
                {
                    if (GeneralHelper.IsItemOwned(orphan) && orphan.IsTag(WaterHelper.LIQUID_CONTAINER_TAG) && !WaterHelper.IsEmpty(orphan))
                    {
                        ReturnSalesJugWaterToTanks(orphan);
                    }
                    orphan.Destroy();
                }
                catch
                {
                }
            }
        }

        public static void TrySpawnSalesJugForArrivedClient()
        {
            if (!SalesJugEnabled) return;
            try
            {
                InvalidatePreviewReferenceWaterCache();
                InvalidateSalesJugSyncCache();
                StoreClient client = GetActiveBuyingClient();
                if (client == null) return;
                if (HasExistingSalesJugOnCounter()) return;

                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry == null || entry.backInvinvElement == null) return;

                if (!DoesClientBuyWater(client))
                {
                    return;
                }

                GameItem jug = CreateSalesJug();
                if (jug == null) return;

                ModHelper.SetItemOwnerShip(jug, true);
                int rem = GraphUtils.TryAcceptAll(entry.backInvinvElement, jug, -1);
                if (rem > 0 || jug.parentInventory != entry.backInvinvElement)
                {
                    jug.Destroy();
                    return;
                }

                RefreshSalesJugNegotiation(jug);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] TrySpawnSalesJugForArrivedClient error: " + ex.Message);
            }
        }

        public static void CleanupUnsoldSalesJugs()
        {
            InvalidateSalesJugSyncCache();
            InvalidatePreviewReferenceWaterCache();
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store == null) return;
                List<GameItem> owned = store.FindAllItem(true);
                if (owned == null) return;

                List<GameItem> jugs = new List<GameItem>();
                for (int i = 0; i < owned.Count; i++)
                {
                    GameItem it = owned[i];
                    if (it != null && it.identifier == SALES_JUG_ID && GeneralHelper.IsItemOwned(it))
                    {
                        jugs.Add(it);
                    }
                }

                for (int i = 0; i < jugs.Count; i++)
                {
                    GameItem jug = jugs[i];
                    if (jug == null) continue;
                    if (!WaterHelper.IsEmpty(jug))
                    {
                        ReturnSalesJugWaterToTanks(jug);
                    }
                    // Never destroy player water if all tanks were completely full; only destroy once empty
                    if (WaterHelper.IsEmpty(jug))
                    {
                        jug.Destroy();
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] CleanupUnsoldSalesJugs error: " + ex.Message);
            }
        }

        public static int ReturnSalesJugWaterToTanks(GameItem jug)
        {
            if (jug == null || WaterHelper.IsEmpty(jug)) return 0;
            PlayerStore store = PlayerStore.Instance;
            if (store == null) return 0;
            List<GameItem> all = store.FindAllItem(true);
            if (all == null) return 0;

            int jugTier = WaterFeatureHelper.GetWaterIndex(jug);
            int jugPurity = WaterHelper.GetWaterPurity(jug);

            List<GameItem> sameTierNonEmpty = new List<GameItem>();
            List<GameItem> configuredEmpty = new List<GameItem>();
            List<GameItem> anyEmpty = new List<GameItem>();

            for (int i = 0; i < all.Count; i++)
            {
                GameItem it = all[i];
                if (it == null || it == jug || !IsTankOwnedAndReceivable(it)) continue;

                if (!WaterHelper.IsEmpty(it))
                {
                    if (WaterFeatureHelper.GetWaterIndex(it) == jugTier)
                    {
                        sameTierNonEmpty.Add(it);
                    }
                }
                else
                {
                    int targetTier = GetTankTargetTier(it);
                    if (targetTier == jugTier) configuredEmpty.Add(it);
                    else if (targetTier < 0) anyEmpty.Add(it);
                }
            }

            // Prefer tanks with closest purity first
            sameTierNonEmpty.Sort(delegate (GameItem a, GameItem b)
            {
                int da = Mathf.Abs(WaterHelper.GetWaterPurity(a) - jugPurity);
                int db = Mathf.Abs(WaterHelper.GetWaterPurity(b) - jugPurity);
                return da.CompareTo(db);
            });

            List<GameItem> ordered = new List<GameItem>();
            ordered.AddRange(sameTierNonEmpty);
            ordered.AddRange(configuredEmpty);
            ordered.AddRange(anyEmpty);

            int totalReturned = 0;
            for (int i = 0; i < ordered.Count; i++)
            {
                if (WaterHelper.IsEmpty(jug)) break;
                totalReturned += TransferBottleToTank(jug, ordered[i], jugTier, false);
            }

            if (totalReturned > 0)
            {
                RefreshItemVisual(jug);
            }
            return totalReturned;
        }

        public static int GetClientRemainingBudgetForJug(StoreClient client, GameItem jug)
        {
            if (client == null) return 0;
            if (!client.useClientBudget) return int.MaxValue / 2;

            int budget = client.GetBudget();
            int otherTotal = 0;
            try
            {
                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry != null)
                {
                    List<GameItem> backItems = entry.GetBackInvItems();
                    if (backItems != null)
                    {
                        for (int i = 0; i < backItems.Count; i++)
                        {
                            GameItem it = backItems[i];
                            if (it != null && it != jug && GeneralHelper.IsItemOwned(it) && client.IsClientBuyingThisItem(it))
                            {
                                otherTotal += (int)it.GetNegociatedValue();
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            int rem = budget - otherTotal;
            return rem > 0 ? rem : 0;
        }

        private static int GetWaterLiquidIndex()
        {
            if (_cachedWaterLiquidIndex != -2) return _cachedWaterLiquidIndex;
            List<Liquid> liquids = Liquid.Liquids;
            if (liquids != null)
            {
                for (int i = 0; i < liquids.Count; i++)
                {
                    if (liquids[i] != null && liquids[i].identifier == "water")
                    {
                        _cachedWaterLiquidIndex = i;
                        return i;
                    }
                }
            }
            _cachedWaterLiquidIndex = -1;
            return -1;
        }

        public static void SetContainerCapacityRaw(GameItem container, int capacityParts)
        {
            if (container == null) return;
            int cap = capacityParts > 0 ? capacityParts : 0;
            int cur = container.GetTagReadonly("LIQUID_CONTAINER_CAPACITY").GetInt();
            if (cur == cap) return;
            container.ModifyTag("LIQUID_CONTAINER_CAPACITY", delegate (TagState ts) { ts.SetInt(cap); }, false);
        }

        private static int[] GetRawLiquidParts(GameItem container)
        {
            List<Liquid> liquids = Liquid.Liquids;
            int[] arr = new int[liquids.Count];
            for (int i = 0; i < liquids.Count; i++)
            {
                arr[i] = container.GetTagReadonly(liquids[i].currentPart).GetInt();
            }
            return arr;
        }

        private static void SetRawLiquidParts(GameItem container, int[] parts)
        {
            List<Liquid> liquids = Liquid.Liquids;
            int count = Mathf.Min(liquids.Count, parts.Length);
            for (int i = 0; i < count; i++)
            {
                int val = parts[i];
                string tag = liquids[i].currentPart;
                int cur = container.GetTagReadonly(tag).GetInt();
                if (cur == val) continue;
                container.ModifyTag(tag, delegate (TagState ts) { ts.SetInt(val); }, false);
            }
        }

        private static long ProbeSalesJugDealSignature(GameItem jug)
        {
            if (jug == null) return 0L;
            long savedUnit = jug.unitValue;
            long sig;
            try
            {
                jug.unitValue = 10000L;
                sig = jug.GetNegociatedValue();
            }
            finally
            {
                jug.unitValue = savedUnit;
            }
            return sig;
        }

        private static long EvaluateFastSimulatedWaterPrice(GameItem jug, ItemFeature wf, int totalParts, int purityBasisPoints, ref int lastPurityTierIdx)
        {
            if (wf != null)
            {
                wf.isDisabled = (totalParts <= 0);
                int tierIdx = WaterFeatureHelper.GetPurityArrayIndex(purityBasisPoints);
                if (tierIdx != lastPurityTierIdx)
                {
                    ItemCondition cond = WaterFeatureHelper.GetConditionFromPurity(purityBasisPoints);
                    wf.fakeCondition = cond;
                    wf.realCondition = cond;
                    lastPurityTierIdx = tierIdx;
                }
            }
            jug.unitValue = WaterFeatureHelper.GetWaterPrice(totalParts);
            return jug.GetNegociatedValue();
        }

        private static int[] ScalePartsProportionally(int[] refParts, int targetTotalParts)
        {
            int n = refParts != null ? refParts.Length : 0;
            int[] outParts = new int[n];
            if (n == 0 || targetTotalParts <= 0) return outParts;

            long sumRef = 0L;
            int maxIdx = 0;
            int maxVal = -1;
            for (int i = 0; i < n; i++)
            {
                int v = refParts[i];
                if (v > 0)
                {
                    sumRef += v;
                    if (v > maxVal)
                    {
                        maxVal = v;
                        maxIdx = i;
                    }
                }
            }

            if (sumRef <= 0L)
            {
                outParts[0] = targetTotalParts;
                return outParts;
            }

            long assigned = 0L;
            for (int i = 0; i < n; i++)
            {
                if (refParts[i] <= 0) continue;
                int scaled = (int)((long)refParts[i] * (long)targetTotalParts / sumRef);
                outParts[i] = scaled;
                assigned += scaled;
            }

            long rem = (long)targetTotalParts - assigned;
            if (rem > 0L)
            {
                outParts[maxIdx] += (int)rem;
            }
            return outParts;
        }

        public static int ComputeAffordablePartsForProportions(GameItem jug, int[] refParts, int remainingBudget)
        {
            if (jug == null || refParts == null || remainingBudget <= 0) return 0;

            long refTotal = 0L;
            for (int i = 0; i < refParts.Length; i++)
            {
                if (refParts[i] > 0) refTotal += refParts[i];
            }
            if (refTotal <= 0L) return 0;

            int waterIdx = GetWaterLiquidIndex();
            long refWater = (waterIdx >= 0 && waterIdx < refParts.Length && refParts[waterIdx] > 0) ? refParts[waterIdx] : 0L;
            int refPurity = (int)(refWater * 10000L / refTotal);

            const int MAX_BUDGET_PARTS = 500000000; // 500 L ceiling
            int[] savedParts = GetRawLiquidParts(jug);
            bool wasEmpty = WaterHelper.IsEmpty(jug);
            ItemFeature wfBefore = WaterFeatureHelper.GetWaterFeature(jug);
            bool prevExposed = !wasEmpty && wfBefore != null && wfBefore.IsExposed();
            long savedUnitValue = jug.unitValue;
            bool counterFeaturesSynced = false;

            _isSimulatingPrice = true;
            try
            {
                // Initialize WaterFeature & counter buyer features ONCE outside the binary search loop
                if (wasEmpty)
                {
                    int[] seedParts = ScalePartsProportionally(refParts, 1000000);
                    SetRawLiquidParts(jug, seedParts);
                    WaterFeatureHelper.InitWaterFeature(jug, false);
                    if (jug.IsRootedInBackInv())
                    {
                        jug.OnAddedToWeightedArea(true);
                        jug.AddClientItemBuyingFeature();
                        counterFeaturesSynced = true;
                    }
                }

                ItemFeature wf = WaterFeatureHelper.GetWaterFeature(jug);
                int lastTierIdx = -1;

                long maxPrice = EvaluateFastSimulatedWaterPrice(jug, wf, MAX_BUDGET_PARTS, refPurity, ref lastTierIdx);
                if (maxPrice <= remainingBudget)
                {
                    return MAX_BUDGET_PARTS;
                }

                // Zero-allocation O(1) binary search: updates only jug.unitValue in memory (0 tag writes, 0 sprite rebuilds)
                int lo = 0;
                int hi = MAX_BUDGET_PARTS;
                int best = 0;
                for (int step = 0; step < 30 && lo <= hi; step++)
                {
                    int mid = lo + (hi - lo) / 2;
                    if (mid <= 0)
                    {
                        lo = 1;
                        continue;
                    }

                    long val = EvaluateFastSimulatedWaterPrice(jug, wf, mid, refPurity, ref lastTierIdx);
                    if (val <= remainingBudget)
                    {
                        best = mid;
                        lo = mid + 1;
                    }
                    else
                    {
                        hi = mid - 1;
                    }
                }
                return best;
            }
            finally
            {
                if (wasEmpty)
                {
                    SetRawLiquidParts(jug, savedParts);
                    ItemFeature wf = WaterFeatureHelper.GetWaterFeature(jug);
                    if (wf != null) wf.isDisabled = true;
                    jug.unitValue = 0L;
                    WaterHelper.UpdateContainerGoodType(jug);
                    if (counterFeaturesSynced && jug.IsRootedInBackInv())
                    {
                        jug.OnAddedToWeightedArea(true);
                        jug.AddClientItemBuyingFeature();
                    }
                }
                else
                {
                    jug.unitValue = savedUnitValue;
                    WaterFeatureHelper.InitWaterFeature(jug, prevExposed);
                }
                _isSimulatingPrice = false;
            }
        }

        private static int[] FindPreviewReferenceWaterParts(GameItem excludeJug, StoreClient client, out int outPurity)
        {
            bool preferHigh = SalesJugPreferHighestPurity;
            int acceptedMask = (client != null) ? GetClientAcceptedWaterTierMask(client) : 0;
            if (_previewRefPartsValid && _cachedPreviewRefParts != null
                && _previewRefPartsPreferHigh == preferHigh
                && _previewRefPartsClientMask == acceptedMask)
            {
                outPurity = _cachedPreviewRefPurity;
                return _cachedPreviewRefParts;
            }

            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store != null)
                {
                    List<GameItem> all = store.FindAllItem(true);
                    if (all != null)
                    {
                        GameItem bestTank = null;
                        int bestTankPurity = preferHigh ? -1 : int.MaxValue;
                        GameItem bestAny = null;
                        int bestAnyPurity = preferHigh ? -1 : int.MaxValue;

                        for (int i = 0; i < all.Count; i++)
                        {
                            GameItem it = all[i];
                            if (it == null || it == excludeJug || !IsItemOwnedActiveAndUnlocked(it)) continue;
                            if (!it.IsTag(WaterHelper.LIQUID_CONTAINER_TAG) || it.IsTag("WINE_CONTAINER_TAG")) continue;
                            if (WaterHelper.IsEmpty(it) || IsContainerExcludedFromWaterAutomation(it, true)) continue;
                            if (acceptedMask != 0 && !IsTierAcceptedByMask(WaterFeatureHelper.GetWaterIndex(it), acceptedMask)) continue;

                            int p = WaterHelper.GetWaterPurity(it);
                            if (WaterTankHelper.IsTank(it))
                            {
                                if ((preferHigh && p > bestTankPurity) || (!preferHigh && p < bestTankPurity))
                                {
                                    bestTankPurity = p;
                                    bestTank = it;
                                }
                            }
                            else
                            {
                                if ((preferHigh && p > bestAnyPurity) || (!preferHigh && p < bestAnyPurity))
                                {
                                    bestAnyPurity = p;
                                    bestAny = it;
                                }
                            }
                        }

                        if (bestTank != null)
                        {
                            _cachedPreviewRefParts = WaterHelper.GetLiquidParts(bestTank);
                            _cachedPreviewRefPurity = bestTankPurity;
                            _previewRefPartsPreferHigh = preferHigh;
                            _previewRefPartsClientMask = acceptedMask;
                            _previewRefPartsValid = true;
                            outPurity = bestTankPurity;
                            return _cachedPreviewRefParts;
                        }
                        if (bestAny != null)
                        {
                            _cachedPreviewRefParts = WaterHelper.GetLiquidParts(bestAny);
                            _cachedPreviewRefPurity = bestAnyPurity;
                            _previewRefPartsPreferHigh = preferHigh;
                            _previewRefPartsClientMask = acceptedMask;
                            _previewRefPartsValid = true;
                            outPurity = bestAnyPurity;
                            return _cachedPreviewRefParts;
                        }
                    }
                }
            }
            catch
            {
            }

            // Fallback when player owns no matching water yet: simulate 1L Base Water (~98.5% purity) so -10% / +10% still scales jug capacity dynamically
            List<Liquid> liquids = Liquid.Liquids;
            int[] fallback = new int[liquids.Count];
            for (int i = 0; i < liquids.Count; i++)
            {
                if (liquids[i].identifier == "water") fallback[i] = 985000;
                else if (liquids[i].identifier == "mineral") fallback[i] = 15000;
            }
            _cachedPreviewRefParts = fallback;
            _cachedPreviewRefPurity = 9850;
            _previewRefPartsPreferHigh = preferHigh;
            _previewRefPartsClientMask = acceptedMask;
            _previewRefPartsValid = true;
            outPurity = 9850;
            return fallback;
        }

        public static bool SyncSalesJugCapacityToBudget(GameItem jug)
        {
            if (_isSimulatingPrice || _isSyncingSalesJug || jug == null || jug.identifier != SALES_JUG_ID) return false;
            if (!SalesJugEnabled || !SalesJugCapToBudget) return false;

            _isSyncingSalesJug = true;
            try
            {
                StoreClient client = GetActiveBuyingClient();
                int curVol = WaterHelper.GetTotalVolume(jug);
                int prevCap = WaterHelper.GetTotalCapacity(jug);

                if (client == null || !client.useClientBudget)
                {
                    int targetNoClient = Mathf.Max(SALES_JUG_CAPACITY_ML * 1000, curVol);
                    SetContainerCapacityRaw(jug, targetNoClient);
                    _capSyncJug = jug;
                    _capSyncClient = client;
                    _capSyncVol = curVol;
                    _capSyncRemBudget = -1;
                    _capSyncDealProbe = -1L;
                    _capSyncRefPurity = -1;
                    _capSyncAppliedCap = targetNoClient;
                    return targetNoClient != prevCap;
                }

                int remBudget = GetClientRemainingBudgetForJug(client, jug);
                if (remBudget <= 0)
                {
                    int targetZero = Mathf.Max(1000, curVol);
                    SetContainerCapacityRaw(jug, targetZero);
                    _capSyncJug = jug;
                    _capSyncClient = client;
                    _capSyncVol = curVol;
                    _capSyncRemBudget = 0;
                    _capSyncDealProbe = 0L;
                    _capSyncRefPurity = -1;
                    _capSyncAppliedCap = targetZero;
                    return targetZero != prevCap;
                }

                long dealProbe = ProbeSalesJugDealSignature(jug);
                int refPurity;
                int[] refParts = null;
                if (curVol > 0)
                {
                    refPurity = WaterHelper.GetWaterPurity(jug);
                }
                else
                {
                    refParts = FindPreviewReferenceWaterParts(jug, client, out refPurity);
                }

                // O(1) signature fast-exit: ~0.002 ms when nothing changed!
                if (jug == _capSyncJug
                    && client == _capSyncClient
                    && curVol == _capSyncVol
                    && remBudget == _capSyncRemBudget
                    && dealProbe == _capSyncDealProbe
                    && refPurity == _capSyncRefPurity
                    && _capSyncAppliedCap > 0)
                {
                    if (prevCap != _capSyncAppliedCap)
                    {
                        SetContainerCapacityRaw(jug, _capSyncAppliedCap);
                        return true;
                    }
                    return false;
                }

                if (refParts == null)
                {
                    refParts = GetRawLiquidParts(jug);
                }

                int affordableParts = ComputeAffordablePartsForProportions(jug, refParts, remBudget);
                int targetCap = Mathf.Max(curVol, Mathf.Max(1000, affordableParts));
                SetContainerCapacityRaw(jug, targetCap);

                _capSyncJug = jug;
                _capSyncClient = client;
                _capSyncVol = curVol;
                _capSyncRemBudget = remBudget;
                _capSyncDealProbe = ProbeSalesJugDealSignature(jug);
                _capSyncRefPurity = refPurity;
                _capSyncAppliedCap = targetCap;
                return targetCap != prevCap;
            }
            catch
            {
                return false;
            }
            finally
            {
                _isSyncingSalesJug = false;
            }
        }

        public static void SyncAllCounterSalesJugs()
        {
            if (_isSimulatingPrice || _isSyncingSalesJug) return;
            try
            {
                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry == null || entry.backInvinvElement == null || entry.backInvinvElement.childItems == null) return;
                List<GameItem> back = entry.backInvinvElement.childItems;
                for (int i = 0; i < back.Count; i++)
                {
                    GameItem it = back[i];
                    if (it != null && it.identifier == SALES_JUG_ID)
                    {
                        bool capChanged = SyncSalesJugCapacityToBudget(it);
                        bool hookWasMissing = (_salesJugSpriteModifierFunc == null || it.getItemSpriteModifierForItemFunc != _salesJugSpriteModifierFunc);
                        AttachSalesJugVividTint(it);
                        string newStep = ComputeSalesJugVisualCapStep(it);
                        int newTier = WaterHelper.IsEmpty(it) ? -1 : WaterFeatureHelper.GetWaterIndex(it);
                        if (capChanged || hookWasMissing || newStep != _capSyncVisualStep || newTier != _capSyncVisualTier)
                        {
                            _capSyncVisualStep = newStep;
                            _capSyncVisualTier = newTier;
                            RefreshItemVisual(it);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        public static int ComputeMaxAddPartsForBudget(GameItem jug, GameItem source, int remainingBudget)
        {
            if (jug == null || source == null || remainingBudget <= 0) return 0;
            int srcTotal = WaterHelper.GetTotalVolume(source);
            int curVol = WaterHelper.GetTotalVolume(jug);
            int maxCeilingFree = Mathf.Max(0, 500000000 - curVol);
            int maxPossible = Mathf.Min(srcTotal, maxCeilingFree);
            if (maxPossible <= 0) return 0;

            int[] savedParts = GetRawLiquidParts(jug);
            int[] srcParts = WaterHelper.GetLiquidParts(source);
            int waterIdx = GetWaterLiquidIndex();
            long savedWater = (waterIdx >= 0 && waterIdx < savedParts.Length && savedParts[waterIdx] > 0) ? savedParts[waterIdx] : 0L;
            long srcWater = (waterIdx >= 0 && waterIdx < srcParts.Length && srcParts[waterIdx] > 0) ? srcParts[waterIdx] : 0L;

            bool wasEmpty = WaterHelper.IsEmpty(jug);
            ItemFeature wfBefore = WaterFeatureHelper.GetWaterFeature(jug);
            bool prevExposed = !wasEmpty && wfBefore != null && wfBefore.IsExposed();
            long savedUnitValue = jug.unitValue;
            int[] workParts = new int[savedParts.Length];
            bool counterFeaturesSynced = false;

            _isSimulatingPrice = true;
            try
            {
                // Initialize WaterFeature & counter buyer features ONCE using full candidate mixture
                int[] fullDelta = WaterHelper.SplitProportionally(srcParts, maxPossible);
                for (int k = 0; k < workParts.Length; k++)
                {
                    workParts[k] = savedParts[k] + (k < fullDelta.Length ? fullDelta[k] : 0);
                }
                SetRawLiquidParts(jug, workParts);
                WaterFeatureHelper.InitWaterFeature(jug, prevExposed);
                if (wasEmpty && jug.IsRootedInBackInv())
                {
                    jug.OnAddedToWeightedArea(true);
                    jug.AddClientItemBuyingFeature();
                    counterFeaturesSynced = true;
                }

                long fullPrice = jug.GetNegociatedValue();
                if (fullPrice <= remainingBudget)
                {
                    return maxPossible;
                }

                ItemFeature wf = WaterFeatureHelper.GetWaterFeature(jug);
                int lastTierIdx = -1;

                // Zero-allocation O(1) binary search (0 tag writes, 0 array allocations, 0 sprite rebuilds)
                int lo = 0;
                int hi = maxPossible;
                int best = 0;
                for (int step = 0; step < 30 && lo <= hi; step++)
                {
                    int mid = lo + (hi - lo) / 2;
                    if (mid <= 0)
                    {
                        lo = 1;
                        continue;
                    }

                    long addWater = srcTotal > 0 ? (srcWater * (long)mid / (long)srcTotal) : 0L;
                    int candTotal = curVol + mid;
                    int candPurity = candTotal > 0 ? (int)((savedWater + addWater) * 10000L / (long)candTotal) : 0;

                    long val = EvaluateFastSimulatedWaterPrice(jug, wf, candTotal, candPurity, ref lastTierIdx);
                    if (val <= remainingBudget)
                    {
                        best = mid;
                        lo = mid + 1;
                    }
                    else
                    {
                        hi = mid - 1;
                    }
                }
                return best;
            }
            finally
            {
                SetRawLiquidParts(jug, savedParts);
                if (wasEmpty)
                {
                    ItemFeature wf = WaterFeatureHelper.GetWaterFeature(jug);
                    if (wf != null) wf.isDisabled = true;
                    jug.unitValue = 0L;
                    WaterHelper.UpdateContainerGoodType(jug);
                    if (counterFeaturesSynced && jug.IsRootedInBackInv())
                    {
                        jug.OnAddedToWeightedArea(true);
                        jug.AddClientItemBuyingFeature();
                    }
                }
                else
                {
                    jug.unitValue = savedUnitValue;
                    WaterFeatureHelper.InitWaterFeature(jug, prevExposed);
                }
                _isSimulatingPrice = false;
            }
        }

        private static int ComputeMaxKeepPartsForBudget(GameItem jug, int remainingBudget)
        {
            if (jug == null || WaterHelper.IsEmpty(jug) || remainingBudget <= 0) return 0;
            int totalParts = WaterHelper.GetTotalVolume(jug);
            if (totalParts <= 0) return 0;

            int curPurity = WaterHelper.GetWaterPurity(jug);
            long savedUnitValue = jug.unitValue;
            ItemFeature wf = WaterFeatureHelper.GetWaterFeature(jug);
            ItemCondition savedFakeCond = wf != null ? wf.fakeCondition : default(ItemCondition);
            ItemCondition savedRealCond = wf != null ? wf.realCondition : default(ItemCondition);
            bool savedDisabled = wf != null && wf.isDisabled;
            int lastTierIdx = -1;

            _isSimulatingPrice = true;
            try
            {
                if (jug.GetNegociatedValue() <= remainingBudget) return totalParts;

                // Zero-allocation O(1) binary search (0 tag writes, 0 array allocations, 0 sprite rebuilds)
                int lo = 0;
                int hi = totalParts;
                int best = 0;
                for (int step = 0; step < 30 && lo <= hi; step++)
                {
                    int mid = lo + (hi - lo) / 2;
                    if (mid <= 0)
                    {
                        lo = 1;
                        continue;
                    }

                    long val = EvaluateFastSimulatedWaterPrice(jug, wf, mid, curPurity, ref lastTierIdx);
                    if (val <= remainingBudget)
                    {
                        best = mid;
                        lo = mid + 1;
                    }
                    else
                    {
                        hi = mid - 1;
                    }
                }
                return best;
            }
            finally
            {
                jug.unitValue = savedUnitValue;
                if (wf != null)
                {
                    wf.isDisabled = savedDisabled;
                    wf.fakeCondition = savedFakeCond;
                    wf.realCondition = savedRealCond;
                }
                _isSimulatingPrice = false;
            }
        }

        public static int TransferExactParts(GameItem source, GameItem target, int partsToMove)
        {
            if (source == null || target == null || source == target || partsToMove <= 0) return 0;
            int sourceVol = WaterHelper.GetTotalVolume(source);
            int targetCurVol = WaterHelper.GetTotalVolume(target);
            int origTargetCap = WaterHelper.GetTotalCapacity(target);
            int freeCap = origTargetCap - targetCurVol;
            int clamped = Mathf.Min(partsToMove, Mathf.Min(sourceVol, freeCap));
            if (clamped <= 0) return 0;

            bool prevInternal = _isInternalTransfer;
            _isInternalTransfer = true;
            SetContainerCapacityRaw(target, targetCurVol + clamped);
            try
            {
                WaterHelper.TransferLiquid(source, target);
            }
            finally
            {
                SetContainerCapacityRaw(target, origTargetCap);
                _isInternalTransfer = prevInternal;
            }

            int afterVol = WaterHelper.GetTotalVolume(target);
            int moved = afterVol - targetCurVol;
            if (moved > 0)
            {
                WaterHelper.UpdateContainerGoodType(target);
                WaterHelper.UpdateContainerGoodType(source);
                RefreshItemVisual(source);
                RefreshItemVisual(target);
            }
            return moved;
        }

        public static void RefreshSalesJugNegotiation(GameItem jug)
        {
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store != null)
                {
                    store.RefreshCounterItem();
                }
                if (jug != null && jug.IsRootedInBackInv())
                {
                    jug.AddClientItemBuyingFeature();
                }
                SyncSalesJugCapacityToBudget(jug);
                NegociationUIManager ui = NegociationUIManager.Instance;
                if (ui != null)
                {
                    ui.RefreshUI();
                }
                RefreshItemVisual(jug);
            }
            catch
            {
            }
        }

        public static void AutoAdjustSalesJugToBudget(GameItem jug)
        {
            if (jug == null || jug.identifier != SALES_JUG_ID || !GeneralHelper.IsItemOwned(jug)) return;
            try
            {
                StoreClient client = GetActiveBuyingClient();
                if (client == null)
                {
                    int returned = ReturnSalesJugWaterToTanks(jug);
                    if (returned > 0) AudioHelper.PourWater();
                    else AudioHelper.UIAudioClicked();
                    return;
                }

                PlayerStore store = PlayerStore.Instance;
                if (store == null) return;
                store.RefreshCounterItem();

                int remainingBudget = GetClientRemainingBudgetForJug(client, jug);
                if (remainingBudget <= 0)
                {
                    int returned = ReturnSalesJugWaterToTanks(jug);
                    RefreshSalesJugNegotiation(jug);
                    if (returned > 0) AudioHelper.PourWater();
                    else AudioHelper.UIAudioClicked();
                    return;
                }

                long curVal = WaterHelper.IsEmpty(jug) ? 0L : jug.GetNegociatedValue();

                // Case 1: Sales jug currently exceeds customer's remaining budget -> trim excess back into tanks
                if (curVal > remainingBudget)
                {
                    int keepParts = ComputeMaxKeepPartsForBudget(jug, remainingBudget);
                    int excessParts = WaterHelper.GetTotalVolume(jug) - keepParts;
                    int movedBack = ReturnExcessPartsFromJugToTanks(jug, excessParts);
                    RefreshSalesJugNegotiation(jug);
                    if (movedBack > 0) AudioHelper.PourWater();
                    else AudioHelper.UIAudioClicked();
                    return;
                }

                // Case 2: Sales jug is already at exact remaining budget
                if (curVal == remainingBudget)
                {
                    AudioHelper.UIAudioClicked();
                    return;
                }

                // Case 3: Pull matching water from owned water_tanks up to remainingBudget
                List<GameItem> all = store.FindAllItem(true);
                if (all == null)
                {
                    AudioHelper.UIAudioClicked();
                    return;
                }

                bool jugEmpty = WaterHelper.IsEmpty(jug);
                int requiredTier = jugEmpty ? -1 : WaterFeatureHelper.GetWaterIndex(jug);
                int acceptedTierMask = GetClientAcceptedWaterTierMask(client);
                if (acceptedTierMask == 0 || (!jugEmpty && !IsTierAcceptedByMask(requiredTier, acceptedTierMask)))
                {
                    AudioHelper.UIAudioClicked();
                    return;
                }

                List<GameItem> candidates = new List<GameItem>();
                for (int i = 0; i < all.Count; i++)
                {
                    GameItem it = all[i];
                    if (it == null || it == jug || !WaterTankHelper.IsTank(it)) continue;
                    if (!IsItemOwnedActiveAndUnlocked(it) || WaterHelper.IsEmpty(it)) continue;
                    if (IsContainerExcludedFromWaterAutomation(it, true)) continue;
                    int tankTier = WaterFeatureHelper.GetWaterIndex(it);
                    if (!IsTierAcceptedByMask(tankTier, acceptedTierMask)) continue;
                    if (!jugEmpty && tankTier != requiredTier) continue;
                    candidates.Add(it);
                }

                if (candidates.Count == 0)
                {
                    AudioHelper.UIAudioClicked();
                    return;
                }

                bool preferHigh = SalesJugPreferHighestPurity;
                candidates.Sort(delegate (GameItem a, GameItem b)
                {
                    int pa = WaterHelper.GetWaterPurity(a);
                    int pb = WaterHelper.GetWaterPurity(b);
                    if (pa != pb) return preferHigh ? pb.CompareTo(pa) : pa.CompareTo(pb);
                    return WaterHelper.GetTotalVolume(a).CompareTo(WaterHelper.GetTotalVolume(b));
                });

                if (jugEmpty)
                {
                    requiredTier = WaterFeatureHelper.GetWaterIndex(candidates[0]);
                }

                // Ensure generous ceiling up to 500L before pulling water, then SyncSalesJugCapacityToBudget snaps capacity to exact budget volume
                if (WaterHelper.GetTotalCapacity(jug) < 500000000)
                {
                    SetContainerCapacityRaw(jug, 500000000);
                }

                int totalPulled = 0;
                List<GameItem> emptiedAutoRefillTanks = new List<GameItem>();
                for (int i = 0; i < candidates.Count; i++)
                {
                    GameItem tank = candidates[i];
                    if (WaterFeatureHelper.GetWaterIndex(tank) != requiredTier) continue;
                    if (WaterHelper.GetFreeCapacity(jug) <= 0) break;

                    int addParts = ComputeMaxAddPartsForBudget(jug, tank, remainingBudget);
                    if (addParts <= 0) break;

                    int moved = TransferExactParts(tank, jug, addParts);
                    if (moved > 0)
                    {
                        totalPulled += moved;
                        if (WaterHelper.IsEmpty(tank) && IsContainerAutoRefillFaucetEnabled(tank) && !emptiedAutoRefillTanks.Contains(tank))
                        {
                            emptiedAutoRefillTanks.Add(tank);
                        }
                        store.RefreshCounterItem();
                        if (jug.IsRootedInBackInv()) jug.AddClientItemBuyingFeature();
                    }

                    if (!WaterHelper.IsEmpty(jug) && jug.GetNegociatedValue() >= remainingBudget)
                    {
                        break;
                    }
                }

                RefreshSalesJugNegotiation(jug);

                // Safety trim in case global negotiation UI refreshed a deal multiplier after filling from empty
                if (client.useClientBudget && !WaterHelper.IsEmpty(jug) && jug.GetNegociatedValue() > remainingBudget)
                {
                    int keepParts = ComputeMaxKeepPartsForBudget(jug, remainingBudget);
                    int excess = WaterHelper.GetTotalVolume(jug) - keepParts;
                    if (excess > 0)
                    {
                        ReturnExcessPartsFromJugToTanks(jug, excess);
                        RefreshSalesJugNegotiation(jug);
                    }
                }

                if (emptiedAutoRefillTanks.Count > 0)
                {
                    BeginBatchWaterAudio();
                    try
                    {
                        for (int i = 0; i < emptiedAutoRefillTanks.Count; i++)
                        {
                            GameItem emptiedTank = emptiedAutoRefillTanks[i];
                            if (emptiedTank != null && WaterHelper.IsEmpty(emptiedTank) && IsContainerAutoRefillFaucetEnabled(emptiedTank))
                            {
                                TryRefillContainerFromFaucet(emptiedTank);
                            }
                        }
                    }
                    finally
                    {
                        EndBatchWaterAudio();
                    }
                }

                if (totalPulled > 0) AudioHelper.PourWater();
                else AudioHelper.UIAudioClicked();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] AutoAdjustSalesJugToBudget error: " + ex.Message);
            }
        }

        private static int ReturnExcessPartsFromJugToTanks(GameItem jug, int excessParts)
        {
            if (jug == null || excessParts <= 0 || WaterHelper.IsEmpty(jug)) return 0;
            PlayerStore store = PlayerStore.Instance;
            if (store == null) return 0;
            List<GameItem> all = store.FindAllItem(true);
            if (all == null) return 0;

            int jugTier = WaterFeatureHelper.GetWaterIndex(jug);
            List<GameItem> matchingTanks = new List<GameItem>();
            List<GameItem> emptyTanks = new List<GameItem>();

            for (int i = 0; i < all.Count; i++)
            {
                GameItem it = all[i];
                if (it == null || it == jug || !IsTankOwnedAndReceivable(it)) continue;
                if (!WaterHelper.IsEmpty(it))
                {
                    if (WaterFeatureHelper.GetWaterIndex(it) == jugTier) matchingTanks.Add(it);
                }
                else
                {
                    int targetTier = GetTankTargetTier(it);
                    if (targetTier == jugTier || targetTier < 0) emptyTanks.Add(it);
                }
            }

            List<GameItem> targets = new List<GameItem>();
            targets.AddRange(matchingTanks);
            targets.AddRange(emptyTanks);

            int remainingToReturn = excessParts;
            int totalMoved = 0;
            for (int i = 0; i < targets.Count && remainingToReturn > 0; i++)
            {
                int moved = TransferExactParts(jug, targets[i], remainingToReturn);
                totalMoved += moved;
                remainingToReturn -= moved;
            }
            return totalMoved;
        }

        // =====================================================================
        // Section 6: Vivid 6-Tier Overlays & Direct-Pour Targeting
        // =====================================================================
        private static Sprite FindAtlasSprite(string atlasPath, string spriteName)
        {
            try
            {
                Sprite[] sprites = Resources.LoadAll<Sprite>(atlasPath);
                if (sprites != null)
                {
                    for (int i = 0; i < sprites.Length; i++)
                    {
                        if (sprites[i] != null && sprites[i].name == spriteName)
                        {
                            return sprites[i];
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        private static Color[] ReadSpritePixelsBottomUp(Sprite baseSprite, out int w, out int h)
        {
            w = 0;
            h = 0;
            if (baseSprite == null || baseSprite.texture == null) return null;
            Texture2D srcTex = baseSprite.texture;
            // Always use baseSprite.rect (the full untrimmed sprite slice matching the item's native size)
            Rect r = baseSprite.rect;
            int x0 = Mathf.RoundToInt(r.x);
            int y0 = Mathf.RoundToInt(r.y);
            w = Mathf.RoundToInt(r.width);
            h = Mathf.RoundToInt(r.height);
            if (w <= 2 || h <= 2) return null;
            if (x0 < 0 || y0 < 0 || x0 + w > srcTex.width || y0 + h > srcTex.height) return null;

            // Fast exact path: Probably Stolen item atlases are RGBA32 with isReadable == true (same path as GameItem.BuildShapeFromSprite)
            if (srcTex.isReadable)
            {
                return srcTex.GetPixels(x0, y0, w, h);
            }

            // Fallback if a custom non-readable texture is ever encountered: read full texture so bottom-left (0,0) coordinates stay exact
            RenderTexture rt = RenderTexture.GetTemporary(srcTex.width, srcTex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture prev = RenderTexture.active;
            Texture2D readable = new Texture2D(srcTex.width, srcTex.height, TextureFormat.RGBA32, false);
            Color[] pixels;
            try
            {
                Graphics.Blit(srcTex, rt);
                RenderTexture.active = rt;
                readable.ReadPixels(new Rect(0, 0, srcTex.width, srcTex.height), 0, 0);
                readable.Apply();
                pixels = readable.GetPixels(x0, y0, w, h);
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.Destroy(readable);
            }
            return pixels;
        }

        public static Sprite GetPurifierTubeMaskSprite()
        {
            if (_purifierMaskAttempted) return _purifierTubeMaskSprite;
            _purifierMaskAttempted = true;

            try
            {
                Sprite baseSprite = FindAtlasSprite("Items/items_tool2", "purifier_w");
                int w;
                int h;
                Color[] pixels = ReadSpritePixelsBottomUp(baseSprite, out w, out h);
                if (pixels == null) return null;

                int lowTeal = 0;
                int highTeal = 0;
                int halfH = h / 2;
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        Color c = pixels[y * w + x];
                        if (c.a > 0.5f && c.g > c.r + 0.09f && c.b > c.r + 0.05f && c.g > 0.30f)
                        {
                            if (y < halfH) lowTeal++;
                            else highTeal++;
                        }
                    }
                }

                bool flipY = highTeal > lowTeal;
                Color[] maskPixels = new Color[w * h];
                int maxTubeY = Mathf.RoundToInt(h * 0.62f);

                for (int y = 0; y < h; y++)
                {
                    int srcY = flipY ? (h - 1 - y) : y;
                    for (int x = 0; x < w; x++)
                    {
                        int dstIdx = y * w + x;
                        if (y > maxTubeY)
                        {
                            maskPixels[dstIdx] = Color.clear;
                            continue;
                        }
                        Color c = pixels[srcY * w + x];
                        if (c.a > 0.5f && c.g > c.r + 0.09f && c.b > c.r + 0.05f && c.g > 0.30f)
                        {
                            float lum = 0.25f * c.r + 0.50f * c.g + 0.25f * c.b;
                            float shade = Mathf.Clamp01(lum * 1.40f + 0.10f);
                            maskPixels[dstIdx] = new Color(shade, shade, shade, c.a);
                        }
                        else
                        {
                            maskPixels[dstIdx] = Color.clear;
                        }
                    }
                }

                Texture2D maskTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                maskTex.filterMode = FilterMode.Point;
                maskTex.wrapMode = TextureWrapMode.Clamp;
                maskTex.SetPixels(maskPixels);
                maskTex.Apply(false, false);

                Vector2 pivot = new Vector2(baseSprite.pivot.x / w, baseSprite.pivot.y / h);
                _purifierTubeMaskSprite = Sprite.Create(maskTex, new Rect(0, 0, w, h), pivot, baseSprite.pixelsPerUnit);
            }
            catch
            {
                _purifierTubeMaskSprite = null;
            }
            return _purifierTubeMaskSprite;
        }

        public static Sprite GetMoistureFarmMaskSprite()
        {
            if (_moistureMaskAttempted) return _moistureMaskSprite;
            _moistureMaskAttempted = true;

            try
            {
                Sprite baseSprite = FindAtlasSprite("Items/items_tool", "moisture_farm");
                if (baseSprite == null) baseSprite = FindAtlasSprite("Items/items_tool2", "moisture_farm");
                int w;
                int h;
                Color[] pixels = ReadSpritePixelsBottomUp(baseSprite, out w, out h);
                if (pixels == null) return null;

                Color[] maskPixels = new Color[w * h];
                int matched = 0;
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        Color c = pixels[y * w + x];
                        if (c.a > 0.5f && (c.b > c.r + 0.08f || c.g > c.r + 0.09f) && (c.b > 0.28f || c.g > 0.28f))
                        {
                            float lum = 0.25f * c.r + 0.45f * c.g + 0.30f * c.b;
                            float shade = Mathf.Clamp01(lum * 1.35f + 0.15f);
                            maskPixels[y * w + x] = new Color(shade, shade, shade, c.a);
                            matched++;
                        }
                        else
                        {
                            maskPixels[y * w + x] = Color.clear;
                        }
                    }
                }

                // Clean fallback indicator bar if sprite palette has fewer than 10 cool-toned pixels
                if (matched < 10)
                {
                    int x0 = Mathf.RoundToInt(w * 0.30f);
                    int x1 = Mathf.RoundToInt(w * 0.70f);
                    int y0 = Mathf.RoundToInt(h * 0.22f);
                    int y1 = Mathf.Max(y0 + 2, Mathf.RoundToInt(h * 0.30f));
                    for (int y = y0; y <= y1 && y < h; y++)
                    {
                        for (int x = x0; x <= x1 && x < w; x++)
                        {
                            float shade = (y == y1) ? 1.0f : 0.82f;
                            if (x == x0 || x == x1) shade *= 0.78f;
                            maskPixels[y * w + x] = new Color(shade, shade, shade, 1f);
                        }
                    }
                }

                Texture2D maskTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                maskTex.filterMode = FilterMode.Point;
                maskTex.wrapMode = TextureWrapMode.Clamp;
                maskTex.SetPixels(maskPixels);
                maskTex.Apply(false, false);

                Vector2 pivot = new Vector2(baseSprite.pivot.x / w, baseSprite.pivot.y / h);
                _moistureMaskSprite = Sprite.Create(maskTex, new Rect(0, 0, w, h), pivot, baseSprite.pixelsPerUnit);
            }
            catch
            {
                _moistureMaskSprite = null;
            }
            return _moistureMaskSprite;
        }

        private static void EnsureTankSprites()
        {
            if (_tankSpritesBuilt) return;
            _tankSpritesBuilt = true;

            try
            {
                Sprite baseSprite = FindAtlasSprite("Items/items_tool2", "water_tank");
                int w = baseSprite != null ? Mathf.RoundToInt(baseSprite.rect.width) : 56;
                int h = baseSprite != null ? Mathf.RoundToInt(baseSprite.rect.height) : 64;
                float ppu = baseSprite != null ? baseSprite.pixelsPerUnit : 16f;
                Vector2 pivot = baseSprite != null
                    ? new Vector2(baseSprite.pivot.x / w, baseSprite.pivot.y / h)
                    : new Vector2(0.5f, 0.5f);

                // 1. Top auto-receive tier indicator badge
                {
                    Color[] bpx = new Color[w * h];
                    int bx0 = Mathf.RoundToInt(w * 0.28f);
                    int bx1 = Mathf.RoundToInt(w * 0.72f);
                    int by0 = Mathf.Clamp(h - 5, 1, h - 2);
                    int by1 = Mathf.Clamp(h - 3, by0, h - 1);
                    for (int y = by0; y <= by1; y++)
                    {
                        for (int x = bx0; x <= bx1; x++)
                        {
                            float shade = (y == by1) ? 1.0f : 0.82f;
                            if (x == bx0 || x == bx1) shade *= 0.75f;
                            bpx[y * w + x] = new Color(shade, shade, shade, 1f);
                        }
                    }
                    Texture2D btex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    btex.filterMode = FilterMode.Point;
                    btex.wrapMode = TextureWrapMode.Clamp;
                    btex.SetPixels(bpx);
                    btex.Apply(false, false);
                    _tankBadgeSprite = Sprite.Create(btex, new Rect(0, 0, w, h), pivot, ppu);
                }

                // 2. Exact center gauge window 10-step water fill (0.365..0.640 x 0.205..0.445)
                int xMin = Mathf.RoundToInt(w * 0.365f);
                int xMax = Mathf.RoundToInt(w * 0.640f);
                int yMin = Mathf.RoundToInt(h * 0.205f);
                int yMax = Mathf.RoundToInt(h * 0.445f);
                int winH = Mathf.Max(2, yMax - yMin + 1);

                _tankFillSprites = new Sprite[10];
                for (int step = 0; step < 10; step++)
                {
                    float frac = (step + 1) / 10f;
                    int fillTop = yMin + Mathf.Max(1, Mathf.RoundToInt(winH * frac)) - 1;
                    if (fillTop > yMax) fillTop = yMax;

                    Color[] px = new Color[w * h];
                    for (int y = yMin; y <= fillTop; y++)
                    {
                        float vNorm = (fillTop > yMin) ? (float)(y - yMin) / (fillTop - yMin) : 1f;
                        for (int x = xMin; x <= xMax; x++)
                        {
                            float shade = 0.72f + 0.22f * vNorm;
                            if (y == fillTop) shade = 1.00f;
                            else if (x == xMin || x == xMax || y == yMin) shade *= 0.80f;
                            px[y * w + x] = new Color(shade, shade, shade, 1f);
                        }
                    }

                    Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    tex.filterMode = FilterMode.Point;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.SetPixels(px);
                    tex.Apply(false, false);
                    _tankFillSprites[step] = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, ppu);
                }
            }
            catch
            {
                _tankBadgeSprite = null;
                _tankFillSprites = null;
            }
        }

        private static readonly Color[] VANILLA_TIER_COLORS = new Color[]
        {
            new Color(0.48f, 0.84f, 1.00f, 1f), // 0: Pure Water - Vanilla Clean Blue
            new Color(0.42f, 0.77f, 0.88f, 1f), // 1: High Quality Water - Vanilla Aqua
            new Color(0.36f, 0.66f, 0.72f, 1f), // 2: Base Water - Vanilla Teal
            new Color(0.49f, 0.60f, 0.55f, 1f), // 3: Ghostwater - Vanilla Murky Pale
            new Color(0.66f, 0.48f, 0.30f, 1f), // 4: Rustwater - Vanilla Rust Brown
            new Color(0.43f, 0.35f, 0.24f, 1f)  // 5: Gutterflow - Vanilla Gutter Brown
        };

        private static Color GetVanillaTierColor(int waterIndex)
        {
            if (waterIndex >= 0 && waterIndex < VANILLA_TIER_COLORS.Length)
                return VANILLA_TIER_COLORS[waterIndex];
            return COLOR_OFF;
        }

        public static void AttachTankOverlay(GameItem tank)
        {
            if (tank == null || !WaterTankHelper.IsTank(tank)) return;
            if (_hookedTankVisuals.Contains(tank)) return;
            _hookedTankVisuals.Add(tank);

            try
            {
                Func<GameItem, List<ItemSpriteModifier>> origMod = tank.getItemSpriteModifierForItemFunc;
                tank.getItemSpriteModifierForItemFunc = delegate (GameItem item)
                {
                    List<ItemSpriteModifier> list = origMod != null
                        ? origMod(item)
                        : new List<ItemSpriteModifier>();
                    if (list == null) list = new List<ItemSpriteModifier>();
                    if (!Enabled || item == null) return list;

                    EnsureTankSprites();

                    if (TankAutoCollectEnabled && _tankBadgeSprite != null)
                    {
                        int targetTier = TankModeToWaterIndex(GetTankReceiveMode(item));
                        if (targetTier >= 0)
                        {
                            Color badgeColor = VividTankColors ? GetTierColor(targetTier) : GetVanillaTierColor(targetTier);
                            list.Add(new ItemSpriteModifier(_tankBadgeSprite, Vector2.zero, 0, false, 11, false, badgeColor));
                        }
                    }

                    if (_tankFillSprites != null && !WaterHelper.IsEmpty(item) && WaterHelper.GetCurrentCapacityML(item) > 0)
                    {
                        int vol = WaterHelper.GetTotalVolume(item);
                        Color fillColor;
                        if (VividTankColors
                            && !item.IsTag("WINE_CONTAINER_TAG")
                            && !IsProtectedChemistryLiquidContent(vol, GetWaterVolumeParts(item), HasNonWaterChemistryLiquids(item)))
                        {
                            int actualTier = WaterFeatureHelper.GetWaterIndex(item);
                            fillColor = GetTierColor(actualTier);
                        }
                        else
                        {
                            string vanillaHex = WaterHelper.GetLiquidContainerColor(item);
                            fillColor = !string.IsNullOrEmpty(vanillaHex)
                                ? MetaHelper.HexToColor(vanillaHex, 1f)
                                : GetVanillaTierColor(WaterFeatureHelper.GetWaterIndex(item));
                        }
                        int cap = Mathf.Max(1, WaterHelper.GetTotalCapacity(item));
                        float ratio = Mathf.Clamp01((float)vol / cap);
                        int idx = Mathf.Clamp(Mathf.CeilToInt(ratio * 10f) - 1, 0, 9);
                        Sprite fillSprite = _tankFillSprites[idx];
                        if (fillSprite != null)
                        {
                            list.Add(new ItemSpriteModifier(fillSprite, Vector2.zero, 0, false, 10, false, fillColor));
                        }
                    }

                    return list;
                };
            }
            catch
            {
            }
        }

        public static Sprite GetEvaporatorMaskSprite()
        {
            if (_evaporatorMaskAttempted) return _evaporatorMaskSprite;
            _evaporatorMaskAttempted = true;

            try
            {
                Sprite baseSprite = FindAtlasSprite("Items/items_tool2", "evaporator");
                int w;
                int h;
                Color[] pixels = ReadSpritePixelsBottomUp(baseSprite, out w, out h);
                if (pixels == null) return null;

                Color[] maskPixels = new Color[w * h];
                int matched = 0;
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        Color c = pixels[y * w + x];
                        if (c.a > 0.5f && (c.b > c.r + 0.08f || c.g > c.r + 0.09f) && (c.b > 0.28f || c.g > 0.28f))
                        {
                            float lum = 0.25f * c.r + 0.45f * c.g + 0.30f * c.b;
                            float shade = Mathf.Clamp01(lum * 1.35f + 0.15f);
                            maskPixels[y * w + x] = new Color(shade, shade, shade, c.a);
                            matched++;
                        }
                        else
                        {
                            maskPixels[y * w + x] = Color.clear;
                        }
                    }
                }

                if (matched < 10)
                {
                    int x0 = Mathf.RoundToInt(w * 0.30f);
                    int x1 = Mathf.RoundToInt(w * 0.70f);
                    int y0 = Mathf.RoundToInt(h * 0.18f);
                    int y1 = Mathf.Max(y0 + 2, Mathf.RoundToInt(h * 0.26f));
                    for (int y = y0; y <= y1 && y < h; y++)
                    {
                        for (int x = x0; x <= x1 && x < w; x++)
                        {
                            float shade = (y == y1) ? 1.0f : 0.82f;
                            if (x == x0 || x == x1) shade *= 0.78f;
                            maskPixels[y * w + x] = new Color(shade, shade, shade, 1f);
                        }
                    }
                }

                Texture2D maskTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                maskTex.filterMode = FilterMode.Point;
                maskTex.wrapMode = TextureWrapMode.Clamp;
                maskTex.SetPixels(maskPixels);
                maskTex.Apply(false, false);

                Vector2 pivot = new Vector2(baseSprite.pivot.x / w, baseSprite.pivot.y / h);
                _evaporatorMaskSprite = Sprite.Create(maskTex, new Rect(0, 0, w, h), pivot, baseSprite.pixelsPerUnit);
            }
            catch
            {
                _evaporatorMaskSprite = null;
            }
            return _evaporatorMaskSprite;
        }

        public static Sprite GetHydroponicMaskSprite()
        {
            if (_hydroponicMaskAttempted) return _hydroponicMaskSprite;
            _hydroponicMaskAttempted = true;

            try
            {
                Sprite baseSprite = FindAtlasSprite("Items/items_hydroponic_plant", "hydroponic");
                int w = baseSprite != null ? Mathf.RoundToInt(baseSprite.rect.width) : 64;
                int h = baseSprite != null ? Mathf.RoundToInt(baseSprite.rect.height) : 64;
                float ppu = baseSprite != null ? baseSprite.pixelsPerUnit : 16f;
                Vector2 pivot = baseSprite != null
                    ? new Vector2(baseSprite.pivot.x / w, baseSprite.pivot.y / h)
                    : new Vector2(0.5f, 0.5f);

                Color[] maskPixels = new Color[w * h];
                int x0 = Mathf.RoundToInt(w * 0.24f);
                int x1 = Mathf.RoundToInt(w * 0.76f);
                int y0 = Mathf.Clamp(4, 1, h - 4);
                int y1 = Mathf.Clamp(6, y0 + 1, h - 2);
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        float shade = (y == y1) ? 1.0f : 0.82f;
                        if (x == x0 || x == x1) shade *= 0.75f;
                        maskPixels[y * w + x] = new Color(shade, shade, shade, 1f);
                    }
                }

                Texture2D maskTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                maskTex.filterMode = FilterMode.Point;
                maskTex.wrapMode = TextureWrapMode.Clamp;
                maskTex.SetPixels(maskPixels);
                maskTex.Apply(false, false);

                _hydroponicMaskSprite = Sprite.Create(maskTex, new Rect(0, 0, w, h), pivot, ppu);
            }
            catch
            {
                _hydroponicMaskSprite = null;
            }
            return _hydroponicMaskSprite;
        }

        private static bool ShouldShowMachineVividOverlay(string machineId)
        {
            if (machineId == "water_purifier") return VividPurifierColors;
            if (machineId == "moisture_farm") return VividMoistureFarmColors;
            if (machineId == "evaporator") return VividEvaporatorColors;
            if (machineId == "hydroponic") return VividHydroponicColors;
            return false;
        }

        private static Sprite GetMachineMaskSprite(string machineId)
        {
            if (machineId == "water_purifier") return GetPurifierTubeMaskSprite();
            if (machineId == "moisture_farm") return GetMoistureFarmMaskSprite();
            if (machineId == "evaporator") return GetEvaporatorMaskSprite();
            if (machineId == "hydroponic") return GetHydroponicMaskSprite();
            return null;
        }

        public static void AttachMachineOverlayAndDirectPour(GameItem machine)
        {
            if (machine == null || !IsSupportedWaterMachine(machine)) return;
            HashSet<GameItem> hookedSet = GetHookedMachineVisualSet(machine.identifier);
            if (hookedSet.Contains(machine)) return;
            hookedSet.Add(machine);

            try
            {
                Func<GameItem, List<ItemSpriteModifier>> origMod = machine.getItemSpriteModifierForItemFunc;
                machine.getItemSpriteModifierForItemFunc = delegate (GameItem item)
                {
                    List<ItemSpriteModifier> list = origMod != null
                        ? origMod(item)
                        : new List<ItemSpriteModifier>();
                    if (list == null) list = new List<ItemSpriteModifier>();
                    if (item == null || !ShouldShowMachineVividOverlay(item.identifier)) return list;

                    GameItem bottle = FindBottleInMachine(item, true);
                    if (bottle == null) return list;

                    int tier = WaterFeatureHelper.GetWaterIndex(bottle);
                    if (tier < 0 || tier >= TIER_COLORS.Length) return list;

                    Sprite mask = GetMachineMaskSprite(item.identifier);
                    if (mask == null) return list;

                    list.Add(new ItemSpriteModifier(mask, Vector2.zero, 0, false, 12, false, TIER_COLORS[tier]));
                    return list;
                };

                Func<GameItem, GameItem, bool> origMay = machine.mayThisTargetItemFunc;
                Func<GameItem, GameItem, bool> origCan = machine.canThisTargetItemFunc;
                Action<GameItem, GameItem> origOn = machine.onThisTargetItemFunc;

                machine.mayThisTargetItemFunc = delegate (GameItem src, GameItem target)
                {
                    if (CanMachineDirectPourInto(src, target)) return true;
                    return origMay != null && origMay(src, target);
                };

                machine.canThisTargetItemFunc = delegate (GameItem src, GameItem target)
                {
                    if (CanMachineDirectPourInto(src, target)) return true;
                    return origCan != null && origCan(src, target);
                };

                machine.onThisTargetItemFunc = delegate (GameItem src, GameItem target)
                {
                    if (CanMachineDirectPourInto(src, target))
                    {
                        PourMachineDirectlyInto(src, target);
                        return;
                    }
                    if (origOn != null) origOn(src, target);
                };
            }
            catch
            {
            }
        }

        public static bool CanMachineDirectPourInto(GameItem machine, GameItem target)
        {
            if (!DirectPourMachines) return false;
            if (machine == null || target == null || machine == target) return false;
            if (!IsItemOwnedActiveAndUnlocked(machine) || !IsItemOwnedActiveAndUnlocked(target)) return false;
            if (!target.IsTag(WaterHelper.LIQUID_CONTAINER_TAG) || target.IsTag("WINE_CONTAINER_TAG")) return false;
            return FindBottleInMachine(machine, true) != null;
        }

        public static void PourMachineDirectlyInto(GameItem machine, GameItem target)
        {
            try
            {
                GameItem bottle = FindBottleInMachine(machine, true);
                if (bottle == null) return;
                AudioHelper.PourWater();
                WaterHelper.TransferLiquid(bottle, target);
                WaterHelper.UpdateWaterBottleSound(bottle);
                WaterHelper.UpdateWaterBottleSound(target);
                RefreshItemVisual(machine);
                RefreshItemVisual(target);
            }
            catch
            {
            }
        }

        public static void RefreshItemVisual(GameItem item)
        {
            if (_isSimulatingPrice || item == null) return;
            try
            {
                // Never reset innate/fake sprite layers while the item is actively being dragged!
                if (ItemMouseDragHandler.current != null && ItemMouseDragHandler.current.IsDraggingItem && ItemMouseDragHandler.current.GetCurrentItem() == item)
                {
                    return;
                }
                if (ItemMultiSelectHandler.current != null && ItemMultiSelectHandler.current.IsGroupDraggingItem(item))
                {
                    return;
                }

                GameItemElement elem = item as GameItemElement;
                if (elem != null)
                {
                    elem.HandleInnateModSprite();
                }
            }
            catch
            {
            }
        }

        public static void RefreshSingleLiquidTargetVisual(GameItem item)
        {
            if (_isSimulatingPrice || item == null) return;
            try
            {
                if (WaterTankHelper.IsTank(item))
                {
                    InvalidatePreviewReferenceWaterCache();
                    ConfigureVanillaWaterTank(item);
                    RefreshItemVisual(item);
                }
                else if (item.identifier == SALES_JUG_ID)
                {
                    AttachSalesJugVividTint(item);
                    RefreshItemVisual(item);
                }
                else if (IsSupportedWaterMachine(item))
                {
                    RefreshItemVisual(item);
                }
                else if (item.IsTag(WaterHelper.LIQUID_CONTAINER_TAG))
                {
                    bool isDrop;
                    int page;
                    if (ResolveVanillaTransparentContainerSpec(item, out isDrop, out page))
                    {
                        AttachGeneralContainerVividTint(item, isDrop, page);
                    }
                    RefreshItemVisual(item);
                }

                if (item.parentInventory != null)
                {
                    GameItem parent = item.parentInventory.GetParentItem();
                    if (parent != null && IsSupportedWaterMachine(parent))
                    {
                        RefreshItemVisual(parent);
                    }
                }
            }
            catch
            {
            }
        }

        // =====================================================================
        // Direct-Use Water Supply Containers (Test Kit & Tablet Bottle)
        // =====================================================================
        private static GameItem FindUsableWaterTestStrip(GameItem container)
        {
            if (container == null) return null;
            try
            {
                List<GameItem> children = container.FindAllChildItems();
                if (children == null) return null;
                for (int i = 0; i < children.Count; i++)
                {
                    GameItem c = children[i];
                    if (c != null && c.IsTag("WATER_TESTING_STRIP_TAG") && !c.IsTag("IS_SPENT"))
                    {
                        return c;
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        private static GameItem FindUsableWaterTablet(GameItem container)
        {
            if (container == null) return null;
            try
            {
                List<GameItem> children = container.FindAllChildItems();
                if (children == null) return null;
                for (int i = 0; i < children.Count; i++)
                {
                    GameItem c = children[i];
                    if (c != null && (c.IsTag("WATER_PURIFICATION_TABLET") || c.identifier == "water_tablet"))
                    {
                        return c;
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public static bool CanDirectUseSupplyOnTarget(GameItem src, GameItem target)
        {
            if (!DirectUseWaterSupplies) return false;
            if (src == null || target == null || src == target) return false;
            if (!GeneralHelper.IsItemOwned(src)) return false;
            if (!target.IsTag(WaterHelper.LIQUID_CONTAINER_TAG) || WaterHelper.IsEmpty(target)) return false;

            if (src.identifier == "water_test_container")
            {
                return FindUsableWaterTestStrip(src) != null;
            }
            if (src.identifier == "water_tablet_container")
            {
                if (!GeneralHelper.IsItemOwned(target)) return false;
                return FindUsableWaterTablet(src) != null;
            }
            return false;
        }

        public static bool ExecuteDirectUseSupplyOnTarget(GameItem src, GameItem target)
        {
            if (!CanDirectUseSupplyOnTarget(src, target)) return false;
            try
            {
                if (src.identifier == "water_test_container")
                {
                    GameItem strip = FindUsableWaterTestStrip(src);
                    if (strip == null) return false;
                    if (strip.onThisTargetItemFunc != null)
                    {
                        strip.onThisTargetItemFunc(strip, target);
                    }
                    else
                    {
                        strip.SetSpriteAndShape("Items/items_amenities", "strip_used");
                        WaterTestHelper.HandleWaterCheckTestingStrip(target, strip);
                        if (WaterStripUIManager.Instance != null)
                        {
                            WaterStripUIManager.Instance.Open(strip);
                        }
                    }
                    return true;
                }
                if (src.identifier == "water_tablet_container")
                {
                    GameItem tablet = FindUsableWaterTablet(src);
                    if (tablet == null) return false;
                    ChemicalHelper.DissolveInto(tablet, target);
                    RefreshSingleLiquidTargetVisual(target);
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] ExecuteDirectUseSupplyOnTarget error: " + ex.Message);
            }
            return false;
        }

        public static void AttachDirectUseSupplyContainer(GameItem container)
        {
            if (container == null) return;
            if (container.identifier != "water_test_container" && container.identifier != "water_tablet_container") return;
            if (_hookedSupplyContainers.Contains(container)) return;
            _hookedSupplyContainers.Add(container);

            try
            {
                if (container.identifier == "water_test_container")
                {
                    container.EnableTag("CAN_USE_ON_NON_OWNED_TAG", false);
                }
                Func<GameItem, GameItem, bool> origMay = container.mayThisTargetItemFunc;
                Func<GameItem, GameItem, bool> origCan = container.canThisTargetItemFunc;
                Action<GameItem, GameItem> origOn = container.onThisTargetItemFunc;

                container.mayThisTargetItemFunc = delegate (GameItem src, GameItem target)
                {
                    if (CanDirectUseSupplyOnTarget(src, target)) return true;
                    return origMay != null && origMay(src, target);
                };

                container.canThisTargetItemFunc = delegate (GameItem src, GameItem target)
                {
                    if (CanDirectUseSupplyOnTarget(src, target)) return true;
                    return origCan != null && origCan(src, target);
                };

                container.onThisTargetItemFunc = delegate (GameItem src, GameItem target)
                {
                    if (ExecuteDirectUseSupplyOnTarget(src, target)) return;
                    if (origOn != null) origOn(src, target);
                };
            }
            catch
            {
            }
        }

        public static void AttachAllExistingItems()
        {
            try
            {
                if (!IsStoreSceneReady()) return;
                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry == null || entry.backInvinvElement == null || entry.frontInvinvElement == null) return;
                PlayerStore store = PlayerStore.Instance;
                if (store == null) return;
                List<GameItem> all = store.FindAllItem(false);
                if (all == null) return;

                PurgeOrphanedLegacySalesBottles(all);

                for (int i = 0; i < all.Count; i++)
                {
                    GameItem item = all[i];
                    if (item == null) continue;
                    try
                    {
                        if (item.IsTag("DURABILITY_TAG"))
                        {
                            EnsureItemDurabilityFeatureSynced(item, false);
                        }
                        MigrateLegacyTankIfNeeded(item);

                        if (item.identifier == "water_purifier")
                        {
                            ConfigurePurifier(item);
                            SyncMachineRadio(item);
                        }
                        else if (item.identifier == "moisture_farm")
                        {
                            ConfigureMoistureFarm(item);
                            SyncMachineRadio(item);
                        }
                        else if (item.identifier == "evaporator")
                        {
                            ConfigureEvaporator(item);
                            SyncMachineRadio(item);
                        }
                        else if (item.identifier == "hydroponic")
                        {
                            ConfigureHydroponic(item);
                            SyncMachineRadio(item);
                        }
                        else if (WaterTankHelper.IsTank(item))
                        {
                            ConfigureVanillaWaterTank(item);
                            SyncTankRadio(item);
                        }
                        else if (item.identifier == SALES_JUG_ID)
                        {
                            AttachSalesJugVividTint(item);
                            SyncSalesJugCapacityToBudget(item);
                            RefreshItemVisual(item);
                        }
                        else if (item.identifier == "water_test_container" || item.identifier == "water_tablet_container")
                        {
                            AttachDirectUseSupplyContainer(item);
                        }
                        else if (item.IsTag(WaterHelper.LIQUID_CONTAINER_TAG))
                        {
                            if (!WaterHelper.IsEmpty(item) && item.IsTag("WATER") && !item.IsTag("WINE_CONTAINER_TAG") && WaterFeatureHelper.GetWaterFeature(item) == null)
                            {
                                WaterFeatureHelper.InitWaterFeature(item, false);
                            }
                            bool isDrop;
                            int page;
                            if (ResolveVanillaTransparentContainerSpec(item, out isDrop, out page))
                            {
                                AttachGeneralContainerVividTint(item, isDrop, page);
                                RefreshItemVisual(item);
                            }
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] AttachAllExistingItems error: " + ex.Message);
            }
        }

        private static bool _visualRefreshPending;

        // Coalesces bursts of global visual refresh requests ~0.25s later using a mod-owned MonoBehaviour
        // (immediately destroyed in OnDisable; zero StartCoroutine on external game MonoBehaviours).
        public static void RequestVisualRefresh()
        {
            if (_isSimulatingPrice || _visualRefreshPending || !Enabled) return;
            WaterMaintenanceHost host = EnsureMaintenanceHost();
            if (host == null) return;
            _visualRefreshPending = true;
            host.ScheduleVisualRefresh(0.25f);
        }

        internal static void ExecutePendingVisualRefresh()
        {
            _visualRefreshPending = false;
            if (!Enabled) return;
            ItemMouseDragHandler drag = ItemMouseDragHandler.current;
            if (drag != null && (drag.IsDraggingItem || drag.GetCurrentItem() != null))
            {
                RequestVisualRefresh();
                return;
            }
            RefreshAllVisuals();
        }

        public static void RefreshAllVisuals()
        {
            if (_isSimulatingPrice) return;
            try
            {
                if (!IsStoreSceneReady()) return;
                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry == null || entry.backInvinvElement == null) return;
                PlayerStore store = PlayerStore.Instance;
                if (store == null) return;
                List<GameItem> items = store.FindAllItem(true);
                if (items == null) return;

                for (int i = 0; i < items.Count; i++)
                {
                    GameItem it = items[i];
                    if (it == null) continue;
                    if (it.identifier == "water_purifier")
                    {
                        ConfigurePurifier(it);
                        RefreshItemVisual(it);
                    }
                    else if (it.identifier == "moisture_farm")
                    {
                        ConfigureMoistureFarm(it);
                        RefreshItemVisual(it);
                    }
                    else if (it.identifier == "evaporator")
                    {
                        ConfigureEvaporator(it);
                        RefreshItemVisual(it);
                    }
                    else if (it.identifier == "hydroponic")
                    {
                        ConfigureHydroponic(it);
                        RefreshItemVisual(it);
                    }
                    else if (WaterTankHelper.IsTank(it))
                    {
                        ConfigureVanillaWaterTank(it);
                        RefreshItemVisual(it);
                    }
                    else if (it.identifier == SALES_JUG_ID)
                    {
                        AttachSalesJugVividTint(it);
                        RefreshItemVisual(it);
                    }
                    else if (it.IsTag(WaterHelper.LIQUID_CONTAINER_TAG))
                    {
                        bool isDrop;
                        int page;
                        if (ResolveVanillaTransparentContainerSpec(it, out isDrop, out page))
                        {
                            AttachGeneralContainerVividTint(it, isDrop, page);
                        }
                        RefreshItemVisual(it);
                    }

                    // Also refresh any liquid container nested inside machine slots (e.g. Purifier / Moisture Farm / Evaporator / Hydroponic "儲水容器")
                    if (IsSupportedWaterMachine(it))
                    {
                        List<GameItem> nested = it.FindAllChildItems();
                        if (nested != null)
                        {
                            for (int j = 0; j < nested.Count; j++)
                            {
                                GameItem c = nested[j];
                                if (c != null && c.IsTag(WaterHelper.LIQUID_CONTAINER_TAG))
                                {
                                    bool isDrop2;
                                    int page2;
                                    if (ResolveVanillaTransparentContainerSpec(c, out isDrop2, out page2))
                                    {
                                        AttachGeneralContainerVividTint(c, isDrop2, page2);
                                    }
                                    RefreshItemVisual(c);
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
            }
        }

        public static void HandleGameLoadedOnce()
        {
            if (_handledCurrentLoadCycle) return;
            _handledCurrentLoadCycle = true;
            ClearRuntimeCaches();
            SyncDirectWaterSupplyConfigHook(true);
            LoadFaucetContents();
            AttachAllExistingItems();
            RefreshAllVisuals();
            SchedulePostLoadMaintenance();
        }

        private static void OnGameLoadedLate()
        {
            // During normal PlayerStore.LoadGame, Patch_PlayerStore_LoadGame.Postfix runs HandleGameLoadedOnce()
            // immediately after FireOnGameLoadedLate() returns, avoiding double-loading and letting other mods finish first.
            if (!_isLoadingGame)
            {
                HandleGameLoadedOnce();
            }
        }

        public static int SimulateSingleFilterPass(
            int amount,
            int filterSize,
            int particleSize,
            double filterMinPurity,
            int filterVolumeRemoved,
            int filterDurabilityUsage,
            ref int simDurability)
        {
            if (amount <= 0 || simDurability <= 0) return amount;
            if (filterSize > particleSize) return amount;
            if (filterVolumeRemoved <= 0) return amount;

            int initial = amount;
            int minRem = (int)((double)initial * filterMinPurity);
            int cur = amount;
            int steps = 0;
            while (simDurability > 0 && cur > minRem && steps < 10000)
            {
                simDurability -= filterDurabilityUsage;
                cur -= filterVolumeRemoved;
                steps++;
            }
            if (cur < minRem) cur = minRem;
            if (cur > initial) cur = initial;
            if (cur < 0) cur = 0;
            return cur;
        }

        private static bool TryAppendFaucetFilteredPreview(RichTextBuilder builder)
        {
            if (!ShouldManageFaucetWindow() || builder == null) return false;

            // Collect active purification equipment without mutating any state
            List<GameItem> filters = new List<GameItem>();
            if (_filterGrid != null && _filterGrid.childItems != null)
            {
                for (int i = 0; i < _filterGrid.childItems.Count; i++)
                {
                    GameItem f = _filterGrid.childItems[i];
                    if (f == null || !f.IsTag("WATER_FILTER") || f.identifier == "uv_filter") continue;
                    if (DurabilityHelper.GetRealDurability(f) <= 0) continue;
                    filters.Add(f);
                }
            }
            bool hasUv = CanAutoUV();
            if (filters.Count == 0 && !hasUv) return false;

            StoreStation station = StoreStation.Instance;
            if (station == null) return false;

            int rawPurity = -1;
            string activeTapKey = null;
            NetworkUpgrade rustTap = NetworkUpgrade.GetUpgradeById("RUSTWATER_TAP");
            NetworkUpgrade gutterTap = NetworkUpgrade.GetUpgradeById("GUTTERFLOW_TAP");
            bool rustUnlocked = rustTap != null && rustTap.IsUnlocked();
            bool gutterUnlocked = gutterTap != null && gutterTap.IsUnlocked();

            if (IsDirectWaterSupplyModActive() && rustUnlocked)
            {
                string dwsKey = ResolveDirectWaterSupplyKey(
                    rustUnlocked,
                    NetworkUpgrade.IsUnlocked(DWS_UPGRADE_GHOST),
                    NetworkUpgrade.IsUnlocked(DWS_UPGRADE_BASE),
                    NetworkUpgrade.IsUnlocked(DWS_UPGRADE_QUALITY),
                    IsDirectWaterSupplyPureAllowed(),
                    ModHelper.GetModData(MOD_ID_DIRECT_WATER_SUPPLY, DWS_DATA_SELECTED_WATER, ""));
                if (dwsKey == "ultrapure")
                {
                    rawPurity = 10000;
                    activeTapKey = dwsKey;
                }
                else if (dwsKey == "pure")
                {
                    rawPurity = ComputeDirectWaterSupplyPurity(station.todayRustwaterPurity, 9990, 9999);
                    activeTapKey = dwsKey;
                }
                else if (dwsKey == "quality")
                {
                    rawPurity = ComputeDirectWaterSupplyPurity(station.todayRustwaterPurity, 9900, 9980);
                    activeTapKey = dwsKey;
                }
                else if (dwsKey == "base")
                {
                    rawPurity = ComputeDirectWaterSupplyPurity(station.todayRustwaterPurity, 9800, 9890);
                    activeTapKey = dwsKey;
                }
                else if (dwsKey == "ghost")
                {
                    rawPurity = ComputeDirectWaterSupplyPurity(station.todayRustwaterPurity, 9600, 9790);
                    activeTapKey = dwsKey;
                }
                else if (dwsKey == "rust")
                {
                    rawPurity = station.todayRustwaterPurity;
                    activeTapKey = dwsKey;
                }
                else if (dwsKey == "gutterflow")
                {
                    rawPurity = station.todayGutterflowPurity;
                    activeTapKey = dwsKey;
                }
            }

            if (rawPurity < 0)
            {
                if (!WaterHelper.IsFaucetOnGutterflow() && rustUnlocked)
                {
                    rawPurity = station.todayRustwaterPurity;
                    activeTapKey = "rust";
                }
                else if (gutterUnlocked)
                {
                    rawPurity = station.todayGutterflowPurity;
                    activeTapKey = "gutterflow";
                }
                else
                {
                    return false;
                }
            }

            int tapGrade = ResolveFaucetTapGrade(activeTapKey);
            Dictionary<string, float> dist = UsesBaseWaterContaminantDistribution(tapGrade)
                ? WaterPremadeHelper.baseWaterContaminantDistribution
                : WaterPremadeHelper.waterContaminantDistribution;

            if (rawPurity < 0 || dist == null) return false;

            // Simulate a 1L (1,000,000 parts) tap water sample matching WaterHelper.AddWater IL exactly
            const int sampleTotal = 1000000;
            int waterParts = ComputeAddWaterPartsFromPurity(sampleTotal, rawPurity);
            int contamBudget = sampleTotal - waterParts;

            Dictionary<string, int> contamByPartTag = new Dictionary<string, int>();
            int contamSum = 0;
            string firstDistKey = null;
            foreach (KeyValuePair<string, float> kv in dist)
            {
                if (firstDistKey == null) firstDistKey = kv.Key;
                int amt = (int)((float)contamBudget * kv.Value);
                contamByPartTag[kv.Key] = amt;
                contamSum += amt;
            }
            int remainder = contamBudget - contamSum;
            if (remainder > 0 && !string.IsNullOrEmpty(firstDistKey))
            {
                contamByPartTag[firstDistKey] = contamByPartTag[firstDistKey] + remainder;
            }

            Dictionary<string, int> parts = new Dictionary<string, int>();
            parts["water"] = waterParts;

            List<Liquid> liquids = Liquid.Liquids;
            if (liquids == null) return false;

            for (int i = 0; i < liquids.Count; i++)
            {
                Liquid liq = liquids[i];
                if (liq == null || string.IsNullOrEmpty(liq.identifier) || liq.identifier == "water") continue;
                int amt;
                if (!string.IsNullOrEmpty(liq.currentPart) && contamByPartTag.TryGetValue(liq.currentPart, out amt) && amt > 0)
                {
                    parts[liq.identifier] = amt;
                }
            }

            // Stage 1: Simulate faucet filters (exact mirror of ApplyFaucetFilters + WaterHelper.HandleFilter)
            if (filters.Count > 0)
            {
                bool[] isRegen = new bool[filters.Count];
                int[] simDurs = new int[filters.Count];
                int[] filterSizes = new int[filters.Count];
                for (int i = 0; i < filters.Count; i++)
                {
                    isRegen[i] = IsRegeneratingFilter(filters[i]);
                    simDurs[i] = DurabilityHelper.GetRealDurability(filters[i]);
                    filterSizes[i] = filters[i].GetTagReadonly(Liquid.FILTER_SIZE_TAG).GetInt();
                }

                for (int i = 0; i < liquids.Count; i++)
                {
                    Liquid liq = liquids[i];
                    if (liq == null || liq.identifier == "water" || liq.identifier == "microbe") continue;
                    int cur;
                    if (!parts.TryGetValue(liq.identifier, out cur) || cur <= 0) continue;

                    List<int> order = OrderFilterIndicesByLoadBalance(isRegen, simDurs);
                    for (int k = 0; k < order.Count; k++)
                    {
                        if (cur <= 0) break;
                        int idx = order[k];
                        cur = SimulateSingleFilterPass(
                            cur,
                            filterSizes[idx],
                            liq.particleSize,
                            liq.filterMinimumPurity,
                            liq.filterVolumeRemoved,
                            liq.filterDurabilityUsage,
                            ref simDurs[idx]);
                    }
                    parts[liq.identifier] = cur;
                }
            }

            // Stage 2: Simulate UV Lamp (exact mirror of WaterHelper.OnUVUsed)
            if (hasUv)
            {
                int mic;
                if (parts.TryGetValue("microbe", out mic) && mic > 0)
                {
                    parts["water"] = parts["water"] + mic;
                    parts["microbe"] = 0;
                }
            }

            long totalAfter = 0L;
            foreach (KeyValuePair<string, int> kv in parts)
            {
                if (kv.Value > 0) totalAfter += kv.Value;
            }
            if (totalAfter <= 0L) return false;

            int finalWater = parts["water"];
            int postPurity = (int)((long)finalWater * 10000L / totalAfter);
            int postTier = WaterFeatureHelper.GetPurityArrayIndex(postPurity);
            string tierHex = GetTierHex(postTier);
            string tierName = (postTier >= 0) ? GetTierLabel(postTier) : WaterFeatureHelper.GetWaterDisplayName(postPurity);
            string pctText = ((double)finalWater * 100.0 / (double)totalAfter).ToString("0.00") + "%";

            builder.AddLine("<color=" + tierHex + ">" + L("tooltip_faucet_filtered_water", "濾後出水水質：") + tierName + " (" + pctText + ")</color>");

            // Build concise remaining contaminants summary (sorted descending)
            List<KeyValuePair<string, double>> remList = new List<KeyValuePair<string, double>>();
            for (int i = 0; i < liquids.Count; i++)
            {
                Liquid liq = liquids[i];
                if (liq == null || liq.identifier == "water") continue;
                int val;
                if (parts.TryGetValue(liq.identifier, out val) && val > 0)
                {
                    double pct = (double)val * 100.0 / (double)totalAfter;
                    if (pct >= 0.005)
                    {
                        string label = !string.IsNullOrEmpty(liq.displayName) ? liq.displayName : liq.identifier;
                        remList.Add(new KeyValuePair<string, double>(label, pct));
                    }
                }
            }

            if (remList.Count == 0)
            {
                builder.AddLine("<color=#2EE6FF>" + L("tooltip_faucet_remaining_contam", "濾後殘留：") + L("tooltip_faucet_no_contam", "無") + "</color>");
            }
            else
            {
                remList.Sort(delegate (KeyValuePair<string, double> a, KeyValuePair<string, double> b)
                {
                    return b.Value.CompareTo(a.Value);
                });
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                for (int i = 0; i < remList.Count; i++)
                {
                    if (i > 0) sb.Append(" / ");
                    sb.Append(remList[i].Key);
                    sb.Append(" ");
                    sb.Append(remList[i].Value.ToString("0.00"));
                    sb.Append("%");
                }
                builder.AddLine("<color=#B8C4D4>" + L("tooltip_faucet_remaining_contam", "濾後殘留：") + sb.ToString() + "</color>");
            }

            return true;
        }

        // =====================================================================
        // Section 7: Tooltips
        // =====================================================================
        private static string BuildAutoRefillTooltipLine(GameItem item)
        {
            string line = L("tooltip_faucet_auto_refill_on", "空時自動補水：開啟");
            bool skipUv = IsContainerAutoRefillSkipUvEnabled(item);
            bool skipFilter = IsContainerAutoRefillSkipFilterEnabled(item);
            if (skipUv && skipFilter)
            {
                return line + " (" + L("toggle_container_skip_uv", "不照 UV") + " / " + L("toggle_container_skip_filter", "不經過濾器") + ")";
            }
            if (skipUv)
            {
                return line + " (" + L("toggle_container_skip_uv", "不照 UV") + ")";
            }
            if (skipFilter)
            {
                return line + " (" + L("toggle_container_skip_filter", "不經過濾器") + ")";
            }
            return line;
        }

        private static void OnCreateTooltipLate(RichTextBuilder builder, GameItem item)
        {
            if (!Enabled || builder == null || item == null) return;
            try
            {
                if (WaterHelper.IsFaucet(item))
                {
                    TryAppendFaucetFilteredPreview(builder);
                }
                else if (IsSupportedWaterMachine(item) && IsMachineAutoShipConfigEnabled(item.identifier))
                {
                    bool allowAny = MachineAllowsAnyMatchMode(item.identifier);
                    int mode = GetMachineShipMode(item, allowAny);
                    if (allowAny && mode == 4)
                    {
                        builder.AddLine("<color=#7CE8FF>" + L("tooltip_ship_target", "自動出貨目標：") + L("tier_any_match", "自動配對儲水槽") + "</color>");
                    }
                    else
                    {
                        int targetTier = TankModeToWaterIndex(mode);
                        if (targetTier >= 0)
                        {
                            builder.AddLine("<color=" + GetTierHex(targetTier) + ">" + L("tooltip_ship_target", "自動出貨目標：") + GetTierLabel(targetTier) + "</color>");
                        }
                    }
                }
                else if (WaterTankHelper.IsTank(item))
                {
                    if (TankAutoCollectEnabled)
                    {
                        int targetTier = TankModeToWaterIndex(GetTankReceiveMode(item));
                        if (targetTier >= 0)
                        {
                            builder.AddLine("<color=" + GetTierHex(targetTier) + ">" + L("tooltip_tank_target", "自動接收水質：") + GetTierLabel(targetTier) + "</color>");
                        }
                    }
                    if (GeneralHelper.IsItemOwned(item))
                    {
                        if (IsContainerAutoRefillFaucetEnabled(item))
                        {
                            builder.AddLine("<color=#2EE6FF>" + BuildAutoRefillTooltipLine(item) + "</color>");
                        }
                        int tankReason = GetContainerExclusionReason(item, !WaterHelper.IsEmpty(item));
                        if (tankReason == EXCLUDE_PINNED_ITEM)
                        {
                            builder.AddLine("<color=#FFB84D>" + L("tooltip_excluded_pinned_item", "已排除自動收補水（已固定）") + "</color>");
                        }
                        else if (tankReason == EXCLUDE_PINNED_STORAGE)
                        {
                            builder.AddLine("<color=#FFB84D>" + L("tooltip_excluded_pinned_storage", "已排除自動收補水（所在容器已固定）") + "</color>");
                        }
                    }
                }
                else if (item.identifier == SALES_JUG_ID)
                {
                    StoreClient client = GetActiveBuyingClient();
                    if (client != null && client.useClientBudget)
                    {
                        int frame = Time.frameCount;
                        int remBudget;
                        long curPrice;
                        if (_cachedTooltipFrame == frame && _cachedTooltipJug == item)
                        {
                            remBudget = _cachedTooltipRemBudget;
                            curPrice = _cachedTooltipCurPrice;
                        }
                        else
                        {
                            remBudget = GetClientRemainingBudgetForJug(client, item);
                            curPrice = WaterHelper.IsEmpty(item) ? 0L : item.GetNegociatedValue();
                            _cachedTooltipFrame = frame;
                            _cachedTooltipJug = item;
                            _cachedTooltipRemBudget = remBudget;
                            _cachedTooltipCurPrice = curPrice;
                        }
                        builder.AddLine("<color=#2EE6FF>" + L("tooltip_jug_budget", "此桶可用預算上限：") + curPrice + "¢ / " + remBudget + "¢</color>");
                    }
                }
                else if (IsPinnableExclusionStorageHost(item) && ItemPinHelper.IsPinned(item))
                {
                    builder.AddLine("<color=#FFB84D>" + L("tooltip_storage_pinned_excluded", "此容器內水瓶已排除自動收補水（已固定）") + "</color>");
                }
                else if (item.IsTag(WaterHelper.LIQUID_CONTAINER_TAG)
                    && !WaterTankHelper.IsTank(item)
                    && !IsSalesJugItem(item)
                    && !item.IsTag("WINE_CONTAINER_TAG")
                    && !item.IsTag("RAS_WATER_TANK_TAG")
                    && item.identifier != "ras_water_tank"
                    && GeneralHelper.IsItemOwned(item))
                {
                    int reason = GetContainerExclusionReason(item, !WaterHelper.IsEmpty(item));
                    if (reason == EXCLUDE_PINNED_ITEM)
                    {
                        builder.AddLine("<color=#FFB84D>" + L("tooltip_excluded_pinned_item", "已排除自動收補水（已固定）") + "</color>");
                    }
                    else if (reason == EXCLUDE_PINNED_STORAGE)
                    {
                        builder.AddLine("<color=#FFB84D>" + L("tooltip_excluded_pinned_storage", "已排除自動收補水（所在容器已固定）") + "</color>");
                    }
                    if (IsContainerAutoRefillFaucetEnabled(item))
                    {
                        builder.AddLine("<color=#2EE6FF>" + BuildAutoRefillTooltipLine(item) + "</color>");
                    }
                }
            }
            catch
            {
            }
        }
    }

    // =========================================================================
    // Harmony Patches (Zero Reflection, caps=none)
    // =========================================================================

    [HarmonyPatch(typeof(ModConfigWindow), "Open")]
    public static class Patch_ModConfigWindow_Open
    {
        public static void Postfix(LoadedMod mod, CustomUIWindow __result)
        {
            if (mod != null && mod.Manifest != null && mod.Manifest.ID == ModEntry.MOD_ID && __result != null)
            {
                ModEntry.LocalizeConfigWindowHeaders(__result);
            }
        }
    }

    [HarmonyPatch(typeof(GameItemElement), "HandleInnateModSprite")]
    public static class Patch_GameItemElement_HandleInnateModSprite
    {
        public static void Prefix(GameItemElement __instance)
        {
            if (__instance == null || ModEntry.IsSimulatingPrice) return;
            if (__instance.IsTag(WaterHelper.LIQUID_CONTAINER_TAG))
            {
                ModEntry.EnsureContainerVividTintAttached(__instance);
            }
        }

        public static void Postfix(GameItemElement __instance)
        {
            ModEntry.FixInnateOverlayNodes(__instance);
        }
    }

    [HarmonyPatch(typeof(GameItemElement), "ToggleBackground", new Type[] { typeof(bool), typeof(float), typeof(float) })]
    public static class Patch_GameItemElement_ToggleBackground
    {
        public static void Postfix(GameItemElement __instance, bool enabled, float opacity, float lightness)
        {
            ModEntry.RestoreOverlaysAfterToggleBackground(__instance, enabled, opacity, lightness);
        }
    }

    [HarmonyPatch(typeof(GameItemElement), "ToggleFakeBackground", new Type[] { typeof(bool), typeof(Vector4) })]
    public static class Patch_GameItemElement_ToggleFakeBackground
    {
        public static void Postfix(GameItemElement __instance)
        {
            ModEntry.FixInnateOverlayNodes(__instance);
        }
    }

    [HarmonyPatch(typeof(AmenitiesItemDirectory), "WaterTestKit")]
    public static class Patch_AmenitiesItemDirectory_WaterTestKit
    {
        public static void Postfix(GameItem __result)
        {
            if (__result == null) return;
            if (string.IsNullOrEmpty(__result.identifier)) __result.identifier = "water_test_container";
            ModEntry.AttachDirectUseSupplyContainer(__result);
        }
    }

    [HarmonyPatch(typeof(AmenitiesItemDirectory), "WaterPurificationTabletContainer")]
    public static class Patch_AmenitiesItemDirectory_WaterPurificationTabletContainer
    {
        public static void Postfix(GameItem __result)
        {
            if (__result == null) return;
            if (string.IsNullOrEmpty(__result.identifier)) __result.identifier = "water_tablet_container";
            ModEntry.AttachDirectUseSupplyContainer(__result);
        }
    }

    [HarmonyPatch(typeof(AmenitiesItemDirectory), "UVFilter")]
    public static class Patch_AmenitiesItemDirectory_UVFilter
    {
        public static void Postfix(GameItem __result)
        {
            if (__result == null) return;
            // Vanilla UVFilter registers bottle sterilization on mayItemTargetItemFunc/can/on (leaving mayThisTargetItemFunc null).
            // Wrapping mayItemTargetItemFunc directly avoids vetoing vanilla water-bottle sterilization via GameItem.MayTarget's AND-combine.
            Func<GameItem, GameItem, bool> origMay = __result.mayItemTargetItemFunc;
            Func<GameItem, GameItem, bool> origCan = __result.canItemTargetItemFunc;
            Action<GameItem, GameItem> origOn = __result.onItemTargetItemFunc;

            __result.mayItemTargetItemFunc = delegate (GameItem uv, GameItem target)
            {
                if (uv == __result && ModEntry.ShouldManageFaucetWindow() && target != null && target.identifier == "faucet" && !ModEntry.IsUvInSlot())
                {
                    return true;
                }
                return origMay != null && origMay(uv, target);
            };

            __result.canItemTargetItemFunc = delegate (GameItem uv, GameItem target)
            {
                if (uv == __result && ModEntry.ShouldManageFaucetWindow() && target != null && target.identifier == "faucet" && !ModEntry.IsUvInSlot())
                {
                    return true;
                }
                return origCan != null && origCan(uv, target);
            };

            __result.onItemTargetItemFunc = delegate (GameItem uv, GameItem target)
            {
                if (uv == __result && ModEntry.ShouldManageFaucetWindow() && target != null && target.identifier == "faucet" && !ModEntry.IsUvInSlot())
                {
                    if (ModEntry.TryQuickInsertIntoFaucet(uv)) return;
                }
                if (origOn != null) origOn(uv, target);
            };
        }
    }

    [HarmonyPatch(typeof(MiscItemDirectory), "Faucet")]
    public static class Patch_MiscItemDirectory_Faucet
    {
        public static void Postfix(GameItem __result)
        {
            if (__result == null) return;
            EmporiumEntry entry = EmporiumEntry.Instance;
            bool storeReady = entry != null && entry.isActiveAndEnabled;
            bool currentNull = entry != null && entry.faucet == null;
            bool sameAsStore = entry != null && entry.faucet == __result;
            if (ModEntry.ShouldAttachFaucetForFactoryResult(ModEntry.ShouldManageFaucetWindow(), storeReady, currentNull, sameAsStore))
            {
                ModEntry.EnsureFaucetWindow(__result);
            }
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "ApplyFaucetState")]
    public static class Patch_EmporiumEntry_ApplyFaucetState
    {
        public static void Postfix()
        {
            ModEntry.RefreshFaucetVisual();
        }
    }

    [HarmonyPatch(typeof(AudioHelper), "UseFaucet")]
    public static class Patch_AudioHelper_UseFaucet
    {
        public static void Postfix()
        {
            ModEntry.MarkFaucetDispensing();
        }
    }

    [HarmonyPatch(typeof(WaterHelper), "AddWater")]
    public static class Patch_WaterHelper_AddWater
    {
        public static void Prefix(GameItem waterContainer, ref int[] __state)
        {
            if (ModEntry.IsFaucetDispensingPending && !ModEntry.IsSimulatingPrice && waterContainer != null)
            {
                try { __state = WaterHelper.GetLiquidParts(waterContainer); } catch { __state = null; }
            }
        }

        public static void Postfix(GameItem waterContainer, int[] __state)
        {
            ModEntry.OnWaterAdded(waterContainer, __state);
        }
    }

    [HarmonyPatch(typeof(WaterHelper), "InitLiquidContainerItem")]
    public static class Patch_WaterHelper_InitLiquidContainerItem
    {
        public static void Postfix(GameItem item, bool isDropper, bool isTransparentContainer, int sheetPage)
        {
            if (item == null) return;
            if (item.identifier == ModEntry.SALES_JUG_ID)
            {
                ModEntry.AttachSalesJugVividTint(item);
                return;
            }
            if (isDropper || isTransparentContainer)
            {
                ModEntry.AttachGeneralContainerVividTint(item, isDropper, sheetPage);
            }
        }
    }

    [HarmonyPatch(typeof(SpriteHelper), "UpdateWaterContainerSprite")]
    public static class Patch_SpriteHelper_UpdateWaterContainerSprite
    {
        public static bool Prefix()
        {
            return !ModEntry.IsSimulatingPrice;
        }

        public static void Postfix(GameItem gameItem)
        {
            if (ModEntry.IsSimulatingPrice || gameItem == null) return;
            ModEntry.RefreshSingleLiquidTargetVisual(gameItem);
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "RefreshCounterItem")]
    public static class Patch_PlayerStore_RefreshCounterItem
    {
        public static void Postfix()
        {
            ModEntry.SyncAllCounterSalesJugs();
        }
    }

    [HarmonyPatch(typeof(NegociationUIManager), "UpdateUI", new Type[] { typeof(GameItem) })]
    public static class Patch_NegociationUIManager_UpdateUI_Item
    {
        public static void Postfix()
        {
            ModEntry.SyncAllCounterSalesJugs();
        }
    }

    [HarmonyPatch(typeof(NegociationUIManager), "UpdateUI", new Type[0])]
    public static class Patch_NegociationUIManager_UpdateUI_Void
    {
        public static void Postfix()
        {
            ModEntry.SyncAllCounterSalesJugs();
        }
    }

    [HarmonyPatch(typeof(NegociationUIManager), "SellItem")]
    public static class Patch_NegociationUIManager_SellItem
    {
        public static void Postfix()
        {
            ModEntry.SyncAllCounterSalesJugs();
        }
    }

    [HarmonyPatch(typeof(NegociationUIManager), "SellMultiple")]
    public static class Patch_NegociationUIManager_SellMultiple
    {
        public static void Postfix()
        {
            ModEntry.SyncAllCounterSalesJugs();
        }
    }

    [HarmonyPatch(typeof(NegociationUIManager), "BuyItem")]
    public static class Patch_NegociationUIManager_BuyItem
    {
        public static void Postfix()
        {
            ModEntry.SyncAllCounterSalesJugs();
        }
    }

    [HarmonyPatch(typeof(NegociationUIManager), "BuyMultipleItem")]
    public static class Patch_NegociationUIManager_BuyMultipleItem
    {
        public static void Postfix()
        {
            ModEntry.SyncAllCounterSalesJugs();
        }
    }

    [HarmonyPatch(typeof(WaterTankHelper), "Create")]
    public static class Patch_WaterTankHelper_Create
    {
        public static void Postfix(GameItem __result)
        {
            ModEntry.ConfigureVanillaWaterTank(__result);
        }
    }

    [HarmonyPatch(typeof(WaterTankHelper), "CanUpgrade")]
    public static class Patch_WaterTankHelper_CanUpgrade
    {
        public static bool Prefix(GameItem tank, ref bool __result)
        {
            if (!ModEntry.Enabled) return true;
            int maxMl = ModEntry.TankMaxCapacityMl;
            if (maxMl <= WaterTankHelper.MAX_ML) return true;
            __result = WaterTankHelper.IsTank(tank)
                && GeneralHelper.IsItemOwned(tank)
                && WaterTankHelper.GetCapacityMl(tank) < maxMl;
            return false;
        }
    }

    [HarmonyPatch(typeof(WaterTankHelper), "Upgrade")]
    public static class Patch_WaterTankHelper_Upgrade
    {
        public static bool Prefix(GameItem tank, GameItem material)
        {
            if (!ModEntry.Enabled) return true;
            int maxMl = ModEntry.TankMaxCapacityMl;
            if (maxMl <= WaterTankHelper.MAX_ML) return true;
            if (!WaterTankHelper.CanUpgrade(tank) || material == null || !GeneralHelper.IsItemOwned(material))
            {
                return false;
            }
            int addMl = material.IsID("scrap_metal")
                ? WaterTankHelper.SCRAP_ML
                : WaterTankHelper.GetIngotMl(material);
            int capacity = ModEntry.ComputeUpgradedTankCapacityMl(
                WaterTankHelper.GetCapacityMl(tank),
                addMl,
                maxMl);
            tank.ModifyTag(WaterHelper.LIQUID_CONTAINER_CAPACITY, delegate (TagState s)
            {
                s.Enable();
                s.SetInt(capacity * 1000);
            }, false);
            tank.unitValue += material.unitValue;
            StartingPerkContent.ConsumeUpgradeMaterial(material);
            if (EmporiumAudioPlayer.Instance != null && EmporiumAudioPlayer.Instance.ratchet != null)
            {
                EmporiumAudioPlayer.Instance.ratchet.Play();
            }
            tank.Validate();
            ModEntry.RefreshItemVisual(tank);
            return false;
        }
    }

    [HarmonyPatch(typeof(MachinePurifier), "WaterPurifier")]
    public static class Patch_MachinePurifier_WaterPurifier
    {
        public static void Postfix(GameItem __result)
        {
            ModEntry.ConfigurePurifier(__result);
        }
    }

    [HarmonyPatch(typeof(MachinePurifier), "PurifyContainer")]
    public static class Patch_MachinePurifier_PurifyContainer
    {
        public static void Postfix(GameItem machine)
        {
            ModEntry.RefreshItemVisual(machine);
        }
    }

    [HarmonyPatch(typeof(MachineMoistureFarm), "MoistureFarm")]
    public static class Patch_MachineMoistureFarm_MoistureFarm
    {
        public static void Postfix(GameItem __result)
        {
            ModEntry.ConfigureMoistureFarm(__result);
        }
    }

    [HarmonyPatch(typeof(MachineEvaporator), "Evaporator")]
    public static class Patch_MachineEvaporator_Evaporator
    {
        public static void Postfix(GameItem __result)
        {
            ModEntry.ConfigureEvaporator(__result);
        }
    }

    [HarmonyPatch(typeof(MachineHydroponic), "Hydroponic")]
    public static class Patch_MachineHydroponic_Hydroponic
    {
        public static void Postfix(GameItem __result)
        {
            ModEntry.ConfigureHydroponic(__result);
        }
    }

    [HarmonyPatch(typeof(GameItem), "SetSpriteAndShape", new Type[] { typeof(string), typeof(string) })]
    public static class Patch_GameItem_SetSpriteAndShape
    {
        public static void Postfix(GameItem __instance)
        {
            if (ModEntry.IsSimulatingPrice || __instance == null) return;
            if (__instance.identifier == "water_purifier")
            {
                ModEntry.ConfigurePurifier(__instance);
                ModEntry.RefreshItemVisual(__instance);
            }
            else if (__instance.identifier == "moisture_farm")
            {
                ModEntry.ConfigureMoistureFarm(__instance);
                ModEntry.RefreshItemVisual(__instance);
            }
            else if (__instance.identifier == "evaporator")
            {
                ModEntry.ConfigureEvaporator(__instance);
                ModEntry.RefreshItemVisual(__instance);
            }
            else if (__instance.identifier == "hydroponic")
            {
                ModEntry.ConfigureHydroponic(__instance);
                ModEntry.RefreshItemVisual(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(WaterHelper), "TransferLiquid")]
    public static class Patch_WaterHelper_TransferLiquid
    {
        public static bool Prefix(GameItem sourceContainer, GameItem targetContainer, ref int __state)
        {
            __state = -1;
            if (ModEntry.IsSimulatingPrice || ModEntry.IsInternalTransfer) return true;

            if (ModEntry.SalesJugEnabled
                && ModEntry.SalesJugCapToBudget
                && targetContainer != null
                && targetContainer.identifier == ModEntry.SALES_JUG_ID
                && sourceContainer != null)
            {
                StoreClient client = ModEntry.GetActiveBuyingClient();
                if (client != null && client.useClientBudget)
                {
                    int remainingBudget = ModEntry.GetClientRemainingBudgetForJug(client, targetContainer);
                    int allowedAdd = ModEntry.ComputeMaxAddPartsForBudget(targetContainer, sourceContainer, remainingBudget);
                    if (allowedAdd <= 0)
                    {
                        return false;
                    }

                    int curVol = WaterHelper.GetTotalVolume(targetContainer);
                    __state = curVol + allowedAdd;
                    ModEntry.SetContainerCapacityRaw(targetContainer, curVol + allowedAdd);
                }
            }
            return true;
        }

        public static void Postfix(GameItem sourceContainer, GameItem targetContainer, ref int __state)
        {
            __state = -1;

            if (ModEntry.IsSimulatingPrice) return;

            if (!ModEntry.IsInternalTransfer)
            {
                ModEntry.TryRefillSourceFromFaucet(sourceContainer, targetContainer);
            }

            if (targetContainer != null && targetContainer.identifier == ModEntry.SALES_JUG_ID)
            {
                ModEntry.RefreshSalesJugNegotiation(targetContainer);
            }
            else if (sourceContainer != null && sourceContainer.identifier == ModEntry.SALES_JUG_ID)
            {
                ModEntry.RefreshSalesJugNegotiation(sourceContainer);
            }

            ModEntry.RefreshSingleLiquidTargetVisual(sourceContainer);
            ModEntry.RefreshSingleLiquidTargetVisual(targetContainer);
        }

        public static Exception Finalizer(Exception __exception, GameItem targetContainer, ref int __state)
        {
            if (__state > 0 && targetContainer != null && __exception != null)
            {
                ModEntry.SyncSalesJugCapacityToBudget(targetContainer);
                __state = -1;
            }
            return __exception;
        }
    }

    [HarmonyPatch(typeof(WaterFeatureHelper), "OnLiquidChanged")]
    public static class Patch_WaterFeatureHelper_OnLiquidChanged
    {
        [HarmonyPriority(Priority.High)]
        public static void Postfix(GameItem target)
        {
            if (ModEntry.IsSimulatingPrice || target == null || target.parentInventory == null) return;
            ModEntry.RefreshSingleLiquidTargetVisual(target);
            if (!ModEntry.IsLoadingGame
                && !SaveManager.IsDecoding
                && !ModEntry.IsInternalTransfer
                && ModEntry.IsContainerAutoRefillFaucetEnabled(target)
                && WaterHelper.IsEmpty(target))
            {
                ModEntry.TryRefillContainerFromFaucet(target);
            }
        }
    }

    [HarmonyPatch(typeof(WaterFeatureHelper), "OnLiquidContainerPourOutOf")]
    public static class Patch_WaterFeatureHelper_OnLiquidContainerPourOutOf
    {
        public static void Postfix(GameItem gameItem)
        {
            if (ModEntry.IsSimulatingPrice || ModEntry.IsLoadingGame || SaveManager.IsDecoding || ModEntry.IsInternalTransfer) return;
            if (gameItem == null || gameItem.parentInventory == null) return;
            if (ModEntry.IsContainerAutoRefillFaucetEnabled(gameItem) && WaterHelper.IsEmpty(gameItem))
            {
                ModEntry.TryRefillContainerFromFaucet(gameItem);
            }
        }
    }

    [HarmonyPatch(typeof(WaterFeatureHelper), "InitWaterFeature")]
    public static class Patch_WaterFeatureHelper_InitWaterFeature
    {
        public static void Postfix(GameItem gameItem)
        {
            if (ModEntry.IsSimulatingPrice || gameItem == null || gameItem.parentInventory == null) return;
            ModEntry.RefreshSingleLiquidTargetVisual(gameItem);
        }
    }

    [HarmonyPatch(typeof(PixelWindow), "Hide")]
    public static class Patch_PixelWindow_Hide
    {
        public static void Postfix(PixelWindow __instance)
        {
            if (__instance == null || __instance.parentItems == null) return;
            for (int i = 0; i < __instance.parentItems.Count; i++)
            {
                GameItem owner = __instance.parentItems[i];
                if (owner != null)
                {
                    ModEntry.OnContainerConfigWindowClosed(owner);
                }
            }
        }
    }

    [HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "DoubleClickAction")]
    public static class Patch_ItemMouseDoubleClickHandler_DoubleClickAction
    {
        public static bool Prefix(ItemMouseDoubleClickHandler __instance, GameItem newItem, Vector2 mousePosition)
        {
            if (ModEntry.Enabled
                && newItem != null
                && !WaterTankHelper.IsTank(newItem)
                && newItem.identifier != ModEntry.SALES_JUG_ID
                && GeneralHelper.IsItemOwned(newItem)
                && ModEntry.IsEligibleForFaucetAutoRefillToggle(newItem))
            {
                ModEntry.AttachWaterContainerConfigWindow(newItem);
                if (EmporiumOption.SingleClickInteract && newItem.contentWindow != null && __instance != null)
                {
                    if (newItem.contentWindow.IsVisible())
                    {
                        newItem.CloseContentWindow(false);
                    }
                    else
                    {
                        __instance.OpenContentAction(newItem, mousePosition);
                    }
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "ClickAction")]
    public static class Patch_ItemMouseDoubleClickHandler_ClickAction
    {
        public static bool Prefix(GameItem newItem, bool interact)
        {
            if (interact && newItem != null && GeneralHelper.IsItemOwned(newItem))
            {
                if (newItem.identifier == ModEntry.SALES_JUG_ID)
                {
                    if (ModEntry.SalesJugEnabled && ModEntry.SalesJugOneClickFill)
                    {
                        ModEntry.AutoAdjustSalesJugToBudget(newItem);
                        return false;
                    }
                }
                else if (ModEntry.Enabled && EmporiumOption.SingleClickInteract && ModEntry.IsOwnCreatedBottleWindow(newItem))
                {
                    if (ItemSelectHandler.current != null)
                    {
                        ItemSelectHandler.current.TrySelectItem(newItem);
                    }
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ItemContextHandler), "UpdateConditions")]
    public static class Patch_ItemContextHandler_UpdateConditions
    {
        public static void Prefix(GameItem ___currentItem)
        {
            if (ModEntry.Enabled
                && ___currentItem != null
                && !WaterTankHelper.IsTank(___currentItem)
                && ___currentItem.identifier != ModEntry.SALES_JUG_ID
                && GeneralHelper.IsItemOwned(___currentItem)
                && ModEntry.IsEligibleForFaucetAutoRefillToggle(___currentItem))
            {
                ModEntry.AttachWaterContainerConfigWindow(___currentItem);
            }
        }

        public static void Postfix(GameItem ___currentItem, ref bool ___canOpen, ref bool ___canUnload)
        {
            if (___currentItem == null) return;
            if (ModEntry.IsOwnCreatedBottleWindow(___currentItem) || ModEntry.IsOwnAttachedTankWindow(___currentItem))
            {
                ___canUnload = false;
                if (!ModEntry.Enabled)
                {
                    ___canOpen = false;
                }
            }
        }
    }

    [HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "OpenContentAction")]
    public static class Patch_ItemMouseDoubleClickHandler_OpenContentAction
    {
        public static bool Prefix(GameItem newItem)
        {
            if (newItem == null) return true;

            if (newItem.identifier == ModEntry.SALES_JUG_ID && GeneralHelper.IsItemOwned(newItem))
            {
                if (ModEntry.SalesJugEnabled && ModEntry.SalesJugOneClickFill)
                {
                    ModEntry.AutoAdjustSalesJugToBudget(newItem);
                    return false;
                }
            }

            if (WaterTankHelper.IsTank(newItem) && !ModEntry.Enabled)
            {
                return false;
            }

            if (ModEntry.IsOwnCreatedBottleWindow(newItem) && !ModEntry.Enabled)
            {
                return false;
            }

            if (ModEntry.Enabled
                && !WaterTankHelper.IsTank(newItem)
                && newItem.identifier != ModEntry.SALES_JUG_ID
                && GeneralHelper.IsItemOwned(newItem)
                && ModEntry.IsEligibleForFaucetAutoRefillToggle(newItem))
            {
                ModEntry.AttachWaterContainerConfigWindow(newItem);
            }

            if (newItem.identifier == "faucet" && ModEntry.ShouldBlockFaucetOpenAction(ModEntry.ShouldManageFaucetWindow(), ModEntry.IsOwnFaucetWindow(newItem.contentWindow)))
            {
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(AudioManager), "Play")]
    public static class Patch_AudioManager_Play
    {
        public static bool Prefix()
        {
            if (!ModEntry.FixStuckAudio) return true;
            try
            {
                if (AudioManager.Exists && AudioManager.Instance != null && AudioManager.Instance.audioSource != null)
                {
                    AudioManager.Instance.audioSource.loop = false;
                }
            }
            catch
            {
            }
            return !ModEntry.IsLoadingGame;
        }
    }

    [HarmonyPatch(typeof(AudioManager), "Play2")]
    public static class Patch_AudioManager_Play2
    {
        public static bool Prefix(string identifier, ref bool __result)
        {
            if (identifier == "use_faucet" && !ModEntry.ConsumeBatchFaucetAudioPermit())
            {
                __result = false;
                return false;
            }
            if (!ModEntry.FixStuckAudio) return true;
            try
            {
                if (AudioManager.Exists && AudioManager.Instance != null && AudioManager.Instance.audioSource2 != null)
                {
                    AudioManager.Instance.audioSource2.loop = false;
                }
            }
            catch
            {
            }
            return !ModEntry.IsLoadingGame;
        }
    }

    [HarmonyPatch(typeof(AudioManager), "Play3")]
    public static class Patch_AudioManager_Play3
    {
        public static bool Prefix()
        {
            if (!ModEntry.FixStuckAudio) return true;
            try
            {
                if (AudioManager.Exists && AudioManager.Instance != null && AudioManager.Instance.audioSource3 != null)
                {
                    AudioManager.Instance.audioSource3.loop = false;
                }
            }
            catch
            {
            }
            return !ModEntry.IsLoadingGame;
        }
    }

    [HarmonyPatch(typeof(StoreUIManager), "OnNextClientArrived")]
    public static class Patch_StoreUIManager_OnNextClientArrived
    {
        public static void Postfix()
        {
            ModEntry.TrySpawnSalesJugForArrivedClient();
        }
    }

    [HarmonyPatch(typeof(StoreClientMono), "OnArrived")]
    public static class Patch_StoreClientMono_OnArrived
    {
        public static void Postfix()
        {
            ModEntry.TrySpawnSalesJugForArrivedClient();
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "DismissCurrentClient")]
    public static class Patch_PlayerStore_DismissCurrentClient
    {
        public static void Prefix()
        {
            ModEntry.CleanupUnsoldSalesJugs();
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "TryAddDirectSellingItemToTable", new Type[] { typeof(GameItem), typeof(bool), typeof(bool), typeof(bool), typeof(int) })]
    public static class Patch_PlayerStore_TryAddDirectSellingItemToTable
    {
        public static void Postfix(GameItem gameItem, bool __result)
        {
            if (!__result || gameItem == null || ModEntry.IsSimulatingPrice) return;
            if (gameItem.IsTag(WaterHelper.LIQUID_CONTAINER_TAG))
            {
                ModEntry.EnsureContainerVividTintAttached(gameItem);
                ModEntry.RefreshItemVisual(gameItem);
            }
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "BuyItem")]
    public static class Patch_PlayerStore_BuyItem
    {
        public static void Postfix(GameItem item)
        {
            if (item == null) return;
            if (WaterTankHelper.IsTank(item))
            {
                ModEntry.ConfigureVanillaWaterTank(item);
            }
            else if (item.identifier == "water_purifier")
            {
                ModEntry.ConfigurePurifier(item);
            }
            else if (item.identifier == "moisture_farm")
            {
                ModEntry.ConfigureMoistureFarm(item);
            }
            else if (item.identifier == "evaporator")
            {
                ModEntry.ConfigureEvaporator(item);
            }
            else if (item.identifier == "hydroponic")
            {
                ModEntry.ConfigureHydroponic(item);
            }
            else if (item.identifier == "water_test_container" || item.identifier == "water_tablet_container")
            {
                ModEntry.AttachDirectUseSupplyContainer(item);
            }
            else if (item.IsTag(WaterHelper.LIQUID_CONTAINER_TAG))
            {
                ModEntry.EnsureContainerVividTintAttached(item);
                ModEntry.RefreshItemVisual(item);
            }
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "EndDay")]
    public static class Patch_PlayerStore_EndDay
    {
        public static void Prefix()
        {
            ModEntry.CleanupUnsoldSalesJugs();
        }

        public static void Postfix()
        {
            ModEntry.RunFaucetCycleEnd();
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "BeginDay")]
    public static class Patch_PlayerStore_BeginDay
    {
        public static void Postfix()
        {
            ModEntry.RefreshFaucetVisual();
            ModEntry.MaintainFaucetFilters(false);
            ModEntry.RefreshAllVisuals();
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "SaveGame")]
    public static class Patch_PlayerStore_SaveGame
    {
        public static void Prefix()
        {
            ModEntry.CleanupUnsoldSalesJugs();
            ModEntry.SaveFaucetContents();
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "StartNewGame")]
    public static class Patch_PlayerStore_StartNewGame
    {
        public static void Prefix()
        {
            ModEntry.ResetLoadCycleFlag();
            ModEntry.ClearRuntimeCaches();
        }

        public static void Postfix()
        {
            ModEntry.HandleNewGameStarted();
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "LoadGame")]
    public static class Patch_PlayerStore_LoadGame
    {
        public static void Prefix()
        {
            ModEntry.SetLoadingGame(true);
            ModEntry.ResetLoadCycleFlag();
        }

        public static void Postfix()
        {
            ModEntry.SetLoadingGame(false);
            ModEntry.HandleGameLoadedOnce();
        }

        public static Exception Finalizer(Exception __exception)
        {
            ModEntry.SetLoadingGame(false);
            return __exception;
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "TransferOwnedItemBackToInv")]
    public static class Patch_EmporiumEntry_TransferOwnedItemBackToInv
    {
        [HarmonyPriority(Priority.First)]
        public static void Prefix()
        {
            ModEntry.EnterTransferAllToInv();
        }

        [HarmonyPriority(Priority.Last)]
        public static Exception Finalizer(Exception __exception)
        {
            ModEntry.ExitTransferAllToInv();
            return __exception;
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "TransferOwnedItemFrontToInv")]
    public static class Patch_EmporiumEntry_TransferOwnedItemFrontToInv
    {
        [HarmonyPriority(Priority.First)]
        public static void Prefix()
        {
            ModEntry.EnterTransferAllToInv();
        }

        [HarmonyPriority(Priority.Last)]
        public static Exception Finalizer(Exception __exception)
        {
            ModEntry.ExitTransferAllToInv();
            return __exception;
        }
    }

    [HarmonyPatch(typeof(GraphUtils), "TryAcceptAll")]
    public static class Patch_GraphUtils_TryAcceptAll
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix(GraphNodeStorage currentNode, GameItem item, int amount, ref int __result)
        {
            if (ModEntry.ShouldBlockTransferAllItem(currentNode, item))
            {
                __result = (amount > 0) ? amount : ((item != null) ? item.unitCount : 1);
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(GraphUtils), "TryAcceptAllMid")]
    public static class Patch_GraphUtils_TryAcceptAllMid
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix(GameGridInventory currentNode, GameItem item, int amount, ref int __result)
        {
            if (ModEntry.ShouldBlockTransferAllItem(currentNode, item))
            {
                __result = (amount > 0) ? amount : ((item != null) ? item.unitCount : 1);
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(GraphUtils), "TryAccept")]
    public static class Patch_GraphUtils_TryAccept
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix(GraphNodeStorage currentNode, GameItem item, ref int __result)
        {
            if (ModEntry.ShouldBlockTransferAllItem(currentNode, item))
            {
                __result = (item != null) ? item.unitCount : 1;
                return false;
            }
            return true;
        }
    }

    // Mod-owned timer MonoBehaviour (replaces external MonoBehaviour.StartCoroutine calls so 100% of background
    // timers terminate immediately on ModEntry.OnDisable and pass Dec 10 ModScanner with 0 Pending / 0 DeprecatedCapabilities).
    public class WaterMaintenanceHost : MonoBehaviour
    {
        private float _postLoadFastTimer = -1f;
        private float _postLoadSlowTimer = -1f;
        private float _visualRefreshTimer = -1f;

        public void SchedulePostLoadChecks()
        {
            _postLoadFastTimer = 0.25f;
            _postLoadSlowTimer = 1.0f;
            enabled = true;
        }

        public void ScheduleVisualRefresh(float delaySeconds)
        {
            _visualRefreshTimer = delaySeconds > 0f ? delaySeconds : 0.05f;
            enabled = true;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_postLoadFastTimer > 0f)
            {
                _postLoadFastTimer -= dt;
                if (_postLoadFastTimer <= 0f)
                {
                    _postLoadFastTimer = -1f;
                    ModEntry.StopStuckLoadAudio();
                    ModEntry.TrySpawnSalesJugForArrivedClient();
                }
            }

            if (_postLoadSlowTimer > 0f)
            {
                _postLoadSlowTimer -= dt;
                if (_postLoadSlowTimer <= 0f)
                {
                    _postLoadSlowTimer = -1f;
                    ModEntry.StopStuckLoadAudio();
                }
            }

            if (_visualRefreshTimer > 0f)
            {
                _visualRefreshTimer -= dt;
                if (_visualRefreshTimer <= 0f)
                {
                    _visualRefreshTimer = -1f;
                    ModEntry.ExecutePendingVisualRefresh();
                }
            }

            if (_postLoadFastTimer <= 0f && _postLoadSlowTimer <= 0f && _visualRefreshTimer <= 0f)
            {
                enabled = false;
            }
        }
    }
}
