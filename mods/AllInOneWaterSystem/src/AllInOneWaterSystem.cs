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
        public const string KEY_DEPLETED_FILTER_ITEMS = "faucet_depleted_filter_items_v1";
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

        // Persistent per-pitcher filter/cloth auto-replacement mode tags (mutually exclusive)
        public const string TAG_PITCHER_AUTO_FILTER = "JGM_PITCHER_AUTO_FILTER";
        public const string TAG_PITCHER_AUTO_CLOTH = "JGM_PITCHER_AUTO_CLOTH";
        public const int PITCHER_REPLACE_OFF = 0;
        public const int PITCHER_REPLACE_FILTER = 1;
        public const int PITCHER_REPLACE_CLOTH = 2;

        // Centralized Water Container Manager categories & grid dimensions
        public const int FAUCET_TAB_PURIFY = 0;
        public const int FAUCET_TAB_FILTERS = 1;
        public const int FAUCET_TAB_CONTAINERS = 2;
        public const int CONTAINER_HUB_TAB_ALL = 0;
        public const int CONTAINER_HUB_TAB_TANK = 1;
        public const int CONTAINER_HUB_TAB_PITCHER = 2;
        public const int CONTAINER_HUB_TAB_BOTTLE = 3;
        public const int CONTAINER_GRID_COLS = 5;
        public const int CONTAINER_GRID_ROWS = 4;
        public const int CONTAINER_HUB_PAGE_SIZE = 20;
        public const int CONTAINER_TILE_PX = 28;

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
        private static ConfigEntry<bool> _cfgRasAutoReplaceFilters;
        private static ConfigEntry<bool> _cfgAutoDiscardDepletedHydroreed;
        private static ConfigEntry<bool> _cfgAutoBarterDepletedWaterFilter;
        private static ConfigEntry<KeyCode> _cfgFilterHubHotkey;

        private static ConfigEntry<bool> _cfgTankAutoCollectEnabled;
        private static ConfigEntry<int> _cfgTankMaxCapacityLiters;
        private static ConfigEntry<bool> _cfgPurifierAutoShipEnabled;
        private static ConfigEntry<bool> _cfgMoistureFarmAutoShipEnabled;
        private static ConfigEntry<bool> _cfgEvaporatorAutoShipEnabled;
        private static ConfigEntry<bool> _cfgHydroponicAutoShipEnabled;
        private static ConfigEntry<bool> _cfgPitcherAutoMultiPass;
        private static ConfigEntry<KeyCode> _cfgContainerHubHotkey;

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
        public static bool RasAutoReplaceFilters { get { return Enabled && (_cfgRasAutoReplaceFilters == null || _cfgRasAutoReplaceFilters.Value); } }
        public static bool AutoDiscardDepletedHydroreed { get { return Enabled && (_cfgAutoDiscardDepletedHydroreed == null || _cfgAutoDiscardDepletedHydroreed.Value); } }
        public static bool AutoBarterDepletedWaterFilter { get { return Enabled && (_cfgAutoBarterDepletedWaterFilter == null || _cfgAutoBarterDepletedWaterFilter.Value); } }
        public static bool PitcherAutoMultiPass { get { return Enabled && (_cfgPitcherAutoMultiPass == null || _cfgPitcherAutoMultiPass.Value); } }
        public static KeyCode FilterHubHotkey { get { return (_cfgFilterHubHotkey != null) ? _cfgFilterHubHotkey.Value : KeyCode.None; } }
        public static KeyCode ContainerHubHotkey { get { return (_cfgContainerHubHotkey != null) ? _cfgContainerHubHotkey.Value : KeyCode.None; } }

        public static bool ShouldAutoEjectFilter(bool enabled, bool isRegenerating, int durability)
        {
            return enabled && !isRegenerating && durability <= 0;
        }

        public static bool ShouldAutoReceiveHydroreedFilter(bool enabled, string identifier, int durability)
        {
            return enabled && identifier == "hydroreed_filter" && durability > 0;
        }

        public static bool IsFineWaterFilterIdentity(string identifier, bool hasWaterFilterTag, int filterSize)
        {
            if (!hasWaterFilterTag || string.IsNullOrEmpty(identifier)) return false;
            if (identifier == "uv_filter" || identifier == "kotton_fabric") return false;
            return filterSize <= 0 || filterSize <= 40;
        }

        public static bool IsFilterClothIdentity(string identifier, bool hasWaterFilterTag)
        {
            return hasWaterFilterTag && identifier == "kotton_fabric";
        }

        public static int ResolvePitcherReplaceMode(bool hasAutoFilterTag, bool hasAutoClothTag)
        {
            if (hasAutoFilterTag) return PITCHER_REPLACE_FILTER;
            if (hasAutoClothTag) return PITCHER_REPLACE_CLOTH;
            return PITCHER_REPLACE_OFF;
        }

        public static bool MatchesPitcherReplaceMode(int mode, string identifier, bool hasWaterFilterTag, int filterSize, int durability)
        {
            if (durability <= 0) return false;
            if (mode == PITCHER_REPLACE_FILTER)
            {
                return IsFineWaterFilterIdentity(identifier, hasWaterFilterTag, filterSize);
            }
            if (mode == PITCHER_REPLACE_CLOTH)
            {
                return IsFilterClothIdentity(identifier, hasWaterFilterTag);
            }
            return false;
        }

        public static bool ShouldAutoDiscardDepletedFilterEval(bool discardHydroreedEnabled, string identifier, bool isRegenerating, int durability)
        {
            return discardHydroreedEnabled && !isRegenerating && durability <= 0 && identifier == "hydroreed_filter";
        }

        public static bool ShouldCollectLooseFilterToHubEval(string identifier, bool hasWaterFilterTag, int filterSize, bool isRegenerating, int durability)
        {
            if (!hasWaterFilterTag || string.IsNullOrEmpty(identifier) || identifier == "uv_filter") return false;
            if (!isRegenerating && durability <= 0) return true;
            return IsFineWaterFilterIdentity(identifier, hasWaterFilterTag, filterSize);
        }

        public static bool MayAddItemToGoodFilterGridEval(
            string identifier,
            bool hasWaterFilterTag,
            int filterSize,
            bool isRegenerating,
            int durability,
            bool isLoading)
        {
            if (!hasWaterFilterTag || string.IsNullOrEmpty(identifier) || identifier == "uv_filter") return false;
            if (isLoading) return true;
            if (!IsFineWaterFilterIdentity(identifier, hasWaterFilterTag, filterSize)) return false;
            return isRegenerating || durability > 0;
        }

        public static bool IsRasManagedByExternalFishFarmEval(string parentInvIdentifier, string ancestorOwnerIdentifier)
        {
            if (!string.IsNullOrEmpty(parentInvIdentifier) && parentInvIdentifier.StartsWith("aff_ras_", StringComparison.Ordinal))
                return true;
            return ancestorOwnerIdentifier == "auto_fish_farm";
        }

        public static bool ShouldCheckLiquidContentsForAutomationEval(bool isFilterPitcher, bool forTapWaterFill)
        {
            return forTapWaterFill || !isFilterPitcher;
        }

        public static bool ShouldServiceRasMachineEval(bool autoReplaceEnabled, bool isPinned, bool hasWater, bool hasFish, bool hadDepletedFilterEjected)
        {
            return autoReplaceEnabled && !isPinned && (hasWater || hasFish || hadDepletedFilterEjected);
        }

        public static int ComputeNightlyFilterBarterStageCount(
            bool autoBarterEnabled,
            bool janitorialUnlocked,
            bool janitorialUsing,
            bool exchangeUnlocked,
            bool bmDistrusted,
            int existingTrashWaterFilters,
            int availableDepletedWaterFilters)
        {
            if (!autoBarterEnabled || !janitorialUnlocked || !janitorialUsing || !exchangeUnlocked || bmDistrusted)
            {
                return 0;
            }
            int inTrash = existingTrashWaterFilters < 0 ? 0 : existingTrashWaterFilters;
            if (inTrash >= 3) return 0;
            int needed = 3 - inTrash;
            if (availableDepletedWaterFilters < needed) return 0;
            return needed;
        }

        public static int ClassifyContainerHubCategory(
            bool isWaterTank,
            bool isFilterPitcher,
            bool isEligibleForAutoRefill,
            bool isInsideMachine,
            int exclusionReason)
        {
            if (!isEligibleForAutoRefill || isInsideMachine || exclusionReason != EXCLUDE_NONE)
            {
                return -1;
            }
            if (isWaterTank) return CONTAINER_HUB_TAB_TANK;
            if (isFilterPitcher) return CONTAINER_HUB_TAB_PITCHER;
            return CONTAINER_HUB_TAB_BOTTLE;
        }

        public static bool MatchesContainerHubTab(int tab, int category)
        {
            if (category <= 0) return false;
            return tab == CONTAINER_HUB_TAB_ALL || tab == category;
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
        private static bool _isFilteringPitcher;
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
        private static int _deferFaucetSyncDepth;
        private static bool _faucetSyncPending;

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

        // Faucet Unified 2-View Window inventories & controls
        private static GameSlotInventory _uvSlot;
        private static GameGridInventory _filterGrid;
        private static GameGridInventory _depletedFilterGrid;
        private static MachineryPanelRow _faucetPurifyFilterRow;
        private static MachineryButton _faucetHeaderSwitchBtn;
        private static int _faucetActiveTabIndex;
        private static MachineryText _filterHubStatusText;
        private static MachineryRadioButton _faucetAutoEjectToggle;
        private static MachineryRadioButton _rasAutoReplaceToggle;
        private static MachineryRadioButton _faucetAutoReceiveToggle;
        private static MachineryRadioButton _autoDiscardHydroreedToggle;
        private static MachineryRadioButton _autoBarterFilterToggle;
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
        private static readonly HashSet<GameItem> _attachedRasMachines = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _attachedTankWindows = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _attachedBottleWindows = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> _ownCreatedBottleWindows = new HashSet<GameItem>();
        private static readonly HashSet<GameSlotInventory> _hookedPitcherSlots = new HashSet<GameSlotInventory>();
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
        private static readonly Dictionary<GameItem, MachineryRadioList> _pitcherReplaceRadios = new Dictionary<GameItem, MachineryRadioList>();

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
                delegate { return L("cfg_faucet_auto_receive_hydroreed_desc", "過夜收成或濾芯槽出現空位時，自動將水耕箱輸出格內的新鮮水培蘆葦濾芯收入好濾芯庫。"); }, false);

            _cfgRasAutoReplaceFilters = cfg.Define("ras_auto_replace_filters", true, secFaucet,
                delegate { return L("cfg_ras_auto_replace", "水產養殖槽（魚缸）自動換下廢芯與補新芯"); },
                delegate { return L("cfg_ras_auto_replace_desc", "自動抽走運作中水產養殖槽內 0 耐久的消耗性廢濾芯至廢濾芯區，並從好濾芯庫（或未固定背包）補上細濾芯。已固定或乾燥閒置空魚缸不會被塞入濾芯。"); }, false);

            _cfgAutoDiscardDepletedHydroreed = cfg.Define("auto_discard_depleted_hydroreed", true, secFaucet,
                delegate { return L("cfg_auto_discard_hydroreed", "廢水蘆葦濾芯（0 耐久）自動丟棄"); },
                delegate { return L("cfg_auto_discard_hydroreed_desc", "水蘆葦濾芯耗盡後無法參與地下三換一交易，開啟後自動清除銷毀，不再佔用格子。"); }, false);

            _cfgAutoBarterDepletedWaterFilter = cfg.Define("auto_barter_depleted_water_filter", true, secFaucet,
                delegate { return L("cfg_auto_barter_filter", "一般廢濾芯（0 耐久）過夜自動三換一"); },
                delegate { return L("cfg_auto_barter_filter_desc", "將一般廢濾芯集中保存在廢濾芯區；每晚啟用清潔服務且已解鎖地下交易時，自動精準送出剛好 3 個廢濾芯至垃圾桶兌換 1 個全新濾芯並收回好濾芯庫（未滿 3 個絕不誤丟避免被清空）。"); }, false);

            _cfgFilterHubHotkey = cfg.DefineEnum<KeyCode>("filter_hub_hotkey", KeyCode.None, secFaucet,
                delegate { return L("cfg_filter_hub_hotkey", "濾芯管理分頁快捷鍵"); },
                delegate { return L("cfg_filter_hub_hotkey_desc", "在店內一鍵開關水龍頭「濾芯管理」分頁（預設 None，亦可直接雙擊牆上水龍頭切換分頁）。"); }, false);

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

            _cfgPitcherAutoMultiPass = cfg.Define("pitcher_auto_multipass_filter", true, secLogistics,
                delegate { return L("cfg_pitcher_multipass", "濾水壺倒水自動多輪一次濾淨"); },
                delegate { return L("cfg_pitcher_multipass_desc", "將水倒入濾水壺或裝入濾芯／濾布時，自動連續耗用耐久將壺內雜質一次過濾至該濾材上限（搭配壺內自動換芯／換濾布免來回互倒）。"); }, false);

            _cfgContainerHubHotkey = cfg.DefineEnum<KeyCode>("container_hub_hotkey", KeyCode.None, secLogistics,
                delegate { return L("cfg_container_hub_hotkey", "水容器管理分頁快捷鍵"); },
                delegate { return L("cfg_container_hub_hotkey_desc", "在店內一鍵開關水龍頭「水容器管理」分頁（預設 None，亦可直接雙擊牆上水龍頭切換分頁）。"); }, false);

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
            if (_cfgRasAutoReplaceFilters != null)
            {
                _cfgRasAutoReplaceFilters.OnChanged -= OnFaucetAutoToggleConfigChanged;
                _cfgRasAutoReplaceFilters.OnChanged += OnFaucetAutoToggleConfigChanged;
            }
            if (_cfgAutoDiscardDepletedHydroreed != null)
            {
                _cfgAutoDiscardDepletedHydroreed.OnChanged -= OnFaucetAutoToggleConfigChanged;
                _cfgAutoDiscardDepletedHydroreed.OnChanged += OnFaucetAutoToggleConfigChanged;
            }
            if (_cfgAutoBarterDepletedWaterFilter != null)
            {
                _cfgAutoBarterDepletedWaterFilter.OnChanged -= OnFaucetAutoToggleConfigChanged;
                _cfgAutoBarterDepletedWaterFilter.OnChanged += OnFaucetAutoToggleConfigChanged;
            }
            if (_cfgFilterHubHotkey != null)
            {
                _cfgFilterHubHotkey.OnChanged -= OnHotkeyConfigChanged;
                _cfgFilterHubHotkey.OnChanged += OnHotkeyConfigChanged;
            }
            if (_cfgContainerHubHotkey != null)
            {
                _cfgContainerHubHotkey.OnChanged -= OnHotkeyConfigChanged;
                _cfgContainerHubHotkey.OnChanged += OnHotkeyConfigChanged;
            }
            SyncDirectWaterSupplyConfigHook(true);
            SyncHotkeyHostState();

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

        private static void OnHotkeyConfigChanged(KeyCode newKey)
        {
            SyncHotkeyHostState();
        }

        public static void SyncHotkeyHostState()
        {
            if (!Enabled) return;
            if (FilterHubHotkey != KeyCode.None || ContainerHubHotkey != KeyCode.None)
            {
                WaterMaintenanceHost host = EnsureMaintenanceHost();
                if (host != null) host.enabled = true;
            }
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
                int liveDepleted = (_depletedFilterGrid != null && _depletedFilterGrid.childItems != null) ? _depletedFilterGrid.childItems.Count : 0;
                if (liveUv == 0 && liveFilters == 0 && liveDepleted == 0)
                {
                    int savedUv = ModHelper.GetModDataInt(MOD_ID, KEY_UV_ITEMS + "_count", 0);
                    int savedFilters = ModHelper.GetModDataInt(MOD_ID, KEY_FILTER_ITEMS + "_count", 0);
                    int savedDepleted = ModHelper.GetModDataInt(MOD_ID, KEY_DEPLETED_FILTER_ITEMS + "_count", 0);
                    if (savedUv > 0 || savedFilters > 0 || savedDepleted > 0)
                    {
                        Debug.LogWarning("[AllInOneWaterSystem] Faucet items were empty upon returning to store; restoring from ModData backup (UV=" + savedUv + ", Filters=" + savedFilters + ", Depleted=" + savedDepleted + ").");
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
            if (_cfgRasAutoReplaceFilters != null)
            {
                _cfgRasAutoReplaceFilters.OnChanged -= OnFaucetAutoToggleConfigChanged;
            }
            if (_cfgAutoDiscardDepletedHydroreed != null)
            {
                _cfgAutoDiscardDepletedHydroreed.OnChanged -= OnFaucetAutoToggleConfigChanged;
            }
            if (_cfgAutoBarterDepletedWaterFilter != null)
            {
                _cfgAutoBarterDepletedWaterFilter.OnChanged -= OnFaucetAutoToggleConfigChanged;
            }
            if (_cfgFilterHubHotkey != null)
            {
                _cfgFilterHubHotkey.OnChanged -= OnHotkeyConfigChanged;
            }
            if (_cfgContainerHubHotkey != null)
            {
                _cfgContainerHubHotkey.OnChanged -= OnHotkeyConfigChanged;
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

        private static void DestroyDetachedRowIfAny(PixelElement row, PixelWindow win)
        {
            if (row == null) return;
            if (win != null && win.childElement == row) return;
            try
            {
                if (row.handler != null && row.handler.gameObject != null)
                {
                    UnityEngine.Object.Destroy(row.handler.gameObject);
                }
            }
            catch
            {
            }
        }

        public static void ClearRuntimeCaches()
        {
            DestroyDetachedRowIfAny(_faucetPurifyFilterRow, _faucetContentWindow);
            DestroyDetachedRowIfAny(_containerHubTabRoot, _faucetContentWindow);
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
            ResetContainerHubTabRefs();
            ClearContainerTileSpriteCache();
            DestroyDwsStandbyWindow(_attachedFaucet);
            _hookedFaucets.Clear();
            _attachedFaucet = null;
            _uvSlot = null;
            _filterGrid = null;
            _depletedFilterGrid = null;
            _faucetPurifyFilterRow = null;
            _faucetHeaderSwitchBtn = null;
            _faucetContentWindow = null;
            _dwsStandbyWindow = null;
            _filterGridCols = 0;
            _filterHubStatusText = null;
            _faucetAutoEjectToggle = null;
            _rasAutoReplaceToggle = null;
            _faucetAutoReceiveToggle = null;
            _autoDiscardHydroreedToggle = null;
            _autoBarterFilterToggle = null;
            _faucetDirectSupplyRadio = null;
            _faucetHasDirectSupplyPanel = false;
            _faucetDirectSupplyAllowPure = false;
            _faucetContentsLoaded = false;
            _isLoadingFaucet = false;
            _isRefillingFromFaucet = false;
            _isFilteringPitcher = false;
            _attachedPurifiers.Clear();
            _attachedMoistureFarms.Clear();
            _attachedEvaporators.Clear();
            _attachedHydroponics.Clear();
            _attachedRasMachines.Clear();
            _attachedTankWindows.Clear();
            _attachedBottleWindows.Clear();
            _ownCreatedBottleWindows.Clear();
            _hookedPitcherSlots.Clear();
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
            _pitcherReplaceRadios.Clear();
            _faucetDispensingPending = false;
            _isApplyingPurify = false;
            _isSimulatingPrice = false;
            _isInternalTransfer = false;
            _isSyncingSalesJug = false;
            _transferAllToInvDepth = 0;
            _batchWaterAudioDepth = 0;
            _batchFaucetAudioPlayed = false;
            _deferFaucetSyncDepth = 0;
            _faucetSyncPending = false;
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
                ClearSavedKeyGroup(targetModId, KEY_DEPLETED_FILTER_ITEMS);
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
            if (ModHelper.GetModDataInt(targetModId, KEY_DEPLETED_FILTER_ITEMS + "_count", 0) > 0) return true;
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
                bool hadLiveWindow = (_faucetContentWindow != null || _uvSlot != null || _filterGrid != null || _depletedFilterGrid != null);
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
                if (_depletedFilterGrid != null && _depletedFilterGrid.childItems != null && _depletedFilterGrid.childItems.Count > 0)
                {
                    List<GameItem> liveDepleted = new List<GameItem>(_depletedFilterGrid.childItems);
                    for (int i = 0; i < liveDepleted.Count; i++)
                    {
                        EnsureItemDurabilityFeatureSynced(liveDepleted[i], true);
                        if (MoveItemToPlayerInventoryOrCounter(liveDepleted[i])) returnedLive++;
                    }
                }

                int remainingUv = (_uvSlot != null && _uvSlot.childItems != null) ? _uvSlot.childItems.Count : 0;
                int remainingFilters = (_filterGrid != null && _filterGrid.childItems != null) ? _filterGrid.childItems.Count : 0;
                int remainingDepleted = (_depletedFilterGrid != null && _depletedFilterGrid.childItems != null) ? _depletedFilterGrid.childItems.Count : 0;
                int remainingLive = remainingUv + remainingFilters + remainingDepleted;

                if (IsStoreSceneReady() && hadLiveWindow)
                {
                    if (remainingLive > 0)
                    {
                        PlayerStore store = PlayerStore.Instance;
                        if (store != null)
                        {
                            SaveInventoryItems(store, KEY_UV_ITEMS, _uvSlot);
                            SaveInventoryItems(store, KEY_FILTER_ITEMS, _filterGrid);
                            SaveInventoryItems(store, KEY_DEPLETED_FILTER_ITEMS, _depletedFilterGrid);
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
                DestroyDetachedRowIfAny(_faucetPurifyFilterRow, _faucetContentWindow);
                DestroyDetachedRowIfAny(_containerHubTabRoot, _faucetContentWindow);
                if (_faucetContentWindow != null)
                {
                    try { _faucetContentWindow.Hide(); } catch { }
                    try { _faucetContentWindow.Destroy(); } catch { }
                }

                ResetContainerHubTabRefs();
                _faucetContentWindow = null;
                _faucetPurifyFilterRow = null;
                _faucetHeaderSwitchBtn = null;
                _uvSlot = null;
                _filterGrid = null;
                _depletedFilterGrid = null;
                _attachedFaucet = null;
                _filterGridCols = 0;
                _filterHubStatusText = null;
                _faucetAutoEjectToggle = null;
                _rasAutoReplaceToggle = null;
                _faucetAutoReceiveToggle = null;
                _autoDiscardHydroreedToggle = null;
                _autoBarterFilterToggle = null;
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
                        rescued += RescueSavedItemsToPlayer(MOD_ID, KEY_DEPLETED_FILTER_ITEMS);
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

        private static void BeginDeferFaucetSync()
        {
            _deferFaucetSyncDepth++;
        }

        private static void EndDeferFaucetSync()
        {
            if (_deferFaucetSyncDepth > 0) _deferFaucetSyncDepth--;
            if (_deferFaucetSyncDepth == 0)
            {
                if (_faucetSyncPending)
                {
                    _faucetSyncPending = false;
                    TrySyncFaucetModData();
                }
                RefreshFilterHubStatusText();
                RefreshContainerHubIfVisible();
            }
        }

        private static void PlayGuaranteedRefillWaterSfx()
        {
            try
            {
                if (_isLoadingGame || SaveManager.IsDecoding) return;
                if (AudioManager.Exists && AudioManager.Instance != null)
                {
                    AudioSource src2 = AudioManager.Instance.audioSource2;
                    if (src2 != null)
                    {
                        src2.mute = false;
                        src2.loop = false;
                        if (src2.volume <= 0.01f)
                        {
                            src2.volume = 1f;
                        }
                        if (src2.isPlaying && src2.clip != null && src2.clip.name == "SFX_Faucet_Use" && src2.time < 0.15f)
                        {
                            return;
                        }
                    }
                }
                AudioHelper.UseFaucet();
            }
            catch
            {
            }
        }

        private static void TrySyncFaucetModData()
        {
            if (_isLoadingGame || _isLoadingFaucet || !ShouldManageFaucetWindow()) return;
            if (!IsStoreSceneReady()) return;
            if (_uvSlot == null || _filterGrid == null) return;
            if (_deferFaucetSyncDepth > 0)
            {
                _faucetSyncPending = true;
                return;
            }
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
                if (_rasAutoReplaceToggle != null)
                {
                    _rasAutoReplaceToggle.SetOn(_cfgRasAutoReplaceFilters == null || _cfgRasAutoReplaceFilters.Value, false);
                }
                if (_faucetAutoReceiveToggle != null)
                {
                    _faucetAutoReceiveToggle.SetOn(_cfgFaucetAutoReceiveHydroreed == null || _cfgFaucetAutoReceiveHydroreed.Value, false);
                }
                if (_autoDiscardHydroreedToggle != null)
                {
                    _autoDiscardHydroreedToggle.SetOn(_cfgAutoDiscardDepletedHydroreed == null || _cfgAutoDiscardDepletedHydroreed.Value, false);
                }
                if (_autoBarterFilterToggle != null)
                {
                    _autoBarterFilterToggle.SetOn(_cfgAutoBarterDepletedWaterFilter == null || _cfgAutoBarterDepletedWaterFilter.Value, false);
                }
                SyncDirectWaterSupplyRadioUI();
                RefreshFilterHubStatusText();
            }
            catch
            {
            }
        }

        public static void RefreshFilterHubStatusText()
        {
            if (_deferFaucetSyncDepth > 0) return;
            try
            {
                int goodCount = (_filterGrid != null && _filterGrid.childItems != null) ? _filterGrid.childItems.Count : 0;
                int depCount = (_depletedFilterGrid != null && _depletedFilterGrid.childItems != null) ? _depletedFilterGrid.childItems.Count : 0;
                int barterReady = 0;
                if (_depletedFilterGrid != null && _depletedFilterGrid.childItems != null)
                {
                    for (int i = 0; i < _depletedFilterGrid.childItems.Count; i++)
                    {
                        GameItem it = _depletedFilterGrid.childItems[i];
                        if (it != null && it.identifier == "water_filter" && DurabilityHelper.GetRealDurability(it) <= 0)
                        {
                            barterReady++;
                        }
                    }
                }

                if (_filterHubStatusText != null)
                {
                    string hubSummary = L("label_filter_hub_summary_short", "好芯: ") + goodCount
                        + " | " + L("label_filter_hub_depleted_short", "廢芯: ") + depCount
                        + " (" + L("label_filter_hub_barter_count", "三換一待換: ") + barterReady + ")";
                    _filterHubStatusText.SetText(hubSummary);
                }
            }
            catch
            {
            }
        }

        private static void SetFaucetActiveView(int tabIdx, bool preserveAnchorPos)
        {
            if (_faucetContentWindow == null || _faucetPurifyFilterRow == null || _containerHubTabRoot == null)
                return;

            bool wantContainers = (tabIdx == FAUCET_TAB_CONTAINERS);
            _faucetActiveTabIndex = wantContainers ? FAUCET_TAB_CONTAINERS : FAUCET_TAB_FILTERS;

            if (_faucetHeaderSwitchBtn != null)
            {
                _faucetHeaderSwitchBtn.SetText(wantContainers
                    ? L("btn_faucet_view_filters", "淨水與濾芯")
                    : L("btn_faucet_view_containers", "水容器管理"));
            }

            PixelElement desiredRow = wantContainers ? (PixelElement)_containerHubTabRoot : (PixelElement)_faucetPurifyFilterRow;
            Vector2 anchorPos = (_faucetContentWindow.rectTransform != null)
                ? _faucetContentWindow.rectTransform.anchoredPosition
                : Vector2.zero;

            if (_faucetContentWindow.childElement != desiredRow)
            {
                _faucetContentWindow.Attach(desiredRow);
            }
            if (wantContainers && _faucetPurifyFilterRow != null)
            {
                if (_faucetPurifyFilterRow.parents == null || !_faucetPurifyFilterRow.parents.Contains(_faucetContentWindow))
                {
                    _faucetPurifyFilterRow.AddParent(_faucetContentWindow);
                }
            }

            if (wantContainers)
            {
                _needsContainerHubRelayout = true;
                RefreshContainerHubUI(true);
            }
            else
            {
                _hoveredContainerGridCellIdx = -1;
                SyncFaucetAutoTogglesUI();
                RelayoutMachineryWindow(_faucetContentWindow);
            }

            if (preserveAnchorPos && _faucetContentWindow.rectTransform != null)
            {
                _faucetContentWindow.rectTransform.anchoredPosition = anchorPos;
                if (_faucetContentWindow.IsVisible())
                {
                    _faucetContentWindow.FixBounds();
                }
            }
        }

        public static void OpenFaucetAtTab(int tabIdx)
        {
            try
            {
                if (!Enabled || !IsStoreSceneReady() || !ShouldManageFaucetWindow()) return;
                SetupFaucet();
                EmporiumEntry entry = EmporiumEntry.Instance;
                GameItem faucet = entry != null ? entry.faucet : null;
                if (_faucetContentWindow == null || _faucetPurifyFilterRow == null || faucet == null) return;

                bool alreadyVisible = _faucetContentWindow.IsVisible();
                SetFaucetActiveView(tabIdx, alreadyVisible);

                if (alreadyVisible)
                {
                    _faucetContentWindow.ToFront(true);
                    return;
                }

                _faucetContentWindow.Show(Input.mousePosition, Vector2.zero, false);
                faucet.RestoreContentWindowPosition();
                RelayoutMachineryWindow(_faucetContentWindow);
                _faucetContentWindow.ToFront(true);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] OpenFaucetAtTab error: " + ex.Message);
            }
        }

        public static void ToggleFaucetAtTab(int tabIdx)
        {
            try
            {
                if (!Enabled || !IsStoreSceneReady() || !ShouldManageFaucetWindow()) return;
                SetupFaucet();
                bool wantContainers = (tabIdx == FAUCET_TAB_CONTAINERS);
                bool curContainers = (_faucetActiveTabIndex == FAUCET_TAB_CONTAINERS);
                if (_faucetContentWindow != null && _faucetContentWindow.IsVisible())
                {
                    if (curContainers != wantContainers)
                    {
                        SetFaucetActiveView(tabIdx, true);
                        _faucetContentWindow.ToFront(true);
                    }
                    else
                    {
                        _faucetContentWindow.Hide();
                    }
                }
                else
                {
                    OpenFaucetAtTab(tabIdx);
                }
            }
            catch
            {
            }
        }

        public static void OpenFilterHubWindow()
        {
            OpenFaucetAtTab(FAUCET_TAB_FILTERS);
        }

        public static void ToggleFilterHubWindow()
        {
            ToggleFaucetAtTab(FAUCET_TAB_FILTERS);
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
                if (_faucetContentWindow != null || _uvSlot != null || _filterGrid != null || _depletedFilterGrid != null)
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

            // Fast-path REUSE: keep existing unified 2-view _faucetContentWindow alive across refreshes
            if (_faucetContentWindow != null
                && _faucetContentWindow.handler != null
                && _faucetPurifyFilterRow != null
                && _containerHubTabRoot != null
                && _uvSlot != null
                && _filterGrid != null
                && _depletedFilterGrid != null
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
                List<GameItem> prevUvItems = null;
                List<GameItem> prevFilterItems = null;
                List<GameItem> prevDepletedItems = null;
                PixelWindow prevWindow = _faucetContentWindow;
                MachineryPanelRow prevFilterRow = _faucetPurifyFilterRow;
                MachineryPanelRow prevContainerRow = _containerHubTabRoot;
                bool canMigratePrevLive = ShouldMigrateLiveFaucetItemsOnRebuild(prevWindow != null, prevWindow != null && prevWindow.handler != null);
                bool prevWasVisible = false;
                Vector2 prevAnchoredPos = Vector2.zero;
                int prevSelectedTab = _faucetActiveTabIndex;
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
                    if (_depletedFilterGrid != null && _depletedFilterGrid.childItems != null && _depletedFilterGrid.childItems.Count > 0)
                    {
                        prevDepletedItems = new List<GameItem>();
                        for (int i = 0; i < _depletedFilterGrid.childItems.Count; i++)
                        {
                            GameItem it = _depletedFilterGrid.childItems[i];
                            if (IsLiveGameItem(it)) prevDepletedItems.Add(it);
                        }
                    }
                }

                _attachedFaucet = faucet;
                _filterGridCols = desiredCols;
                _faucetHasDirectSupplyPanel = wantDws;
                _faucetDirectSupplyAllowPure = wantDwsPure;
                _faucetDirectSupplyRadio = null;

                // -----------------------------------------------------------------
                // View 0 (Default): Unified Faucet Purification & Filter Hub Row
                // (Flush native MachineryPanelRow: UV + [Source] + Good + Spent + Auto)
                // -----------------------------------------------------------------
                _uvSlot = new GameSlotInventory();
                _uvSlot.mayInventoryAddItemFunc = delegate (GameItem item, GameInventory inv)
                {
                    return item != null && item.identifier == "uv_filter";
                };
                _uvSlot.onSlotAddItemEndFunc = delegate (GameItem item, GameInventory inv, SlotMarker slot)
                {
                    RefreshFaucetVisual();
                    RefreshFilterHubStatusText();
                    TrySyncFaucetModData();
                };
                _uvSlot.onSlotRemoveItemEndFunc = delegate (GameItem item, GameInventory inv, SlotMarker slot)
                {
                    RefreshFaucetVisual();
                    RefreshFilterHubStatusText();
                    TrySyncFaucetModData();
                };

                _filterGrid = new GameGridInventory(desiredCols, FILTER_GRID_ROWS);
                _filterGrid.mayInventoryAddItemFunc = delegate (GameItem item, GameInventory inv)
                {
                    if (item == null) return false;
                    bool loading = _isLoadingFaucet || _isLoadingGame || SaveManager.IsDecoding;
                    int fSize = loading ? 0 : item.ReadTagInt(Liquid.FILTER_SIZE_TAG);
                    int dur = loading ? 1 : DurabilityHelper.GetRealDurability(item);
                    return MayAddItemToGoodFilterGridEval(
                        item.identifier,
                        item.IsTag("WATER_FILTER"),
                        fSize,
                        !loading && IsRegeneratingFilter(item),
                        dur,
                        loading);
                };
                _filterGrid.onSlotAddItemEndFunc = delegate (GameItem item, GameInventory inv, SlotMarker slot)
                {
                    EnsureItemDurabilityFeatureSynced(item, false);
                    RefreshFilterHubStatusText();
                    TrySyncFaucetModData();
                };
                _filterGrid.onSlotRemoveItemEndFunc = delegate (GameItem item, GameInventory inv, SlotMarker slot)
                {
                    RefreshFilterHubStatusText();
                    TrySyncFaucetModData();
                };

                _depletedFilterGrid = new GameGridInventory(desiredCols, FILTER_GRID_ROWS);
                _depletedFilterGrid.mayInventoryAddItemFunc = delegate (GameItem item, GameInventory inv)
                {
                    if (item == null || !item.IsTag("WATER_FILTER") || item.identifier == "uv_filter") return false;
                    if (_isLoadingFaucet || _isLoadingGame || SaveManager.IsDecoding) return true;
                    return !IsRegeneratingFilter(item) && DurabilityHelper.GetRealDurability(item) <= 0;
                };
                _depletedFilterGrid.onSlotAddItemEndFunc = delegate (GameItem item, GameInventory inv, SlotMarker slot)
                {
                    EnsureItemDurabilityFeatureSynced(item, false);
                    RefreshFilterHubStatusText();
                    TrySyncFaucetModData();
                };
                _depletedFilterGrid.onSlotRemoveItemEndFunc = delegate (GameItem item, GameInventory inv, SlotMarker slot)
                {
                    RefreshFilterHubStatusText();
                    TrySyncFaucetModData();
                };

                _filterHubStatusText = new MachineryText("", MachineryStyle.TEXT_SIZE, TMPro.HorizontalAlignmentOptions.Left, false)
                    .SetColor(new Color(0.76f, 0.88f, 1f, 1f));

                _faucetAutoEjectToggle = new MachineryRadioButton(
                    L("faucet_toggle_eject", "自動回收廢芯"),
                    _cfgFaucetAutoEjectDepleted == null || _cfgFaucetAutoEjectDepleted.Value,
                    delegate (bool isOn)
                    {
                        if (_cfgFaucetAutoEjectDepleted != null) _cfgFaucetAutoEjectDepleted.Set(isOn);
                        if (isOn) MaintainFaucetFilters(false);
                    }
                ).SetDescription(L("faucet_toggle_eject_desc", "好濾芯庫內 0 耐久消耗芯自動移至廢濾芯區（保留高級自回耐久濾芯）"));

                _rasAutoReplaceToggle = new MachineryRadioButton(
                    L("filter_hub_toggle_ras", "養殖槽自動換芯"),
                    _cfgRasAutoReplaceFilters == null || _cfgRasAutoReplaceFilters.Value,
                    delegate (bool isOn)
                    {
                        if (_cfgRasAutoReplaceFilters != null) _cfgRasAutoReplaceFilters.Set(isOn);
                        if (isOn) MaintainFaucetFilters(false);
                    }
                ).SetDescription(L("filter_hub_toggle_ras_desc", "自動抽走運作中水產養殖槽的 0 耐久廢芯至廢濾芯區，並從好濾芯庫補上細濾芯"));

                _faucetAutoReceiveToggle = new MachineryRadioButton(
                    L("faucet_toggle_receive_hydroreed", "自動接收蘆葦芯"),
                    _cfgFaucetAutoReceiveHydroreed == null || _cfgFaucetAutoReceiveHydroreed.Value,
                    delegate (bool isOn)
                    {
                        if (_cfgFaucetAutoReceiveHydroreed != null) _cfgFaucetAutoReceiveHydroreed.Set(isOn);
                        if (isOn) MaintainFaucetFilters(false);
                    }
                ).SetDescription(L("cfg_faucet_auto_receive_hydroreed_desc", "自動將水耕箱收成的新鮮水蘆葦濾芯收入好濾芯庫"));

                _autoDiscardHydroreedToggle = new MachineryRadioButton(
                    L("filter_hub_toggle_discard_hydroreed", "廢蘆葦芯自動丟棄"),
                    _cfgAutoDiscardDepletedHydroreed == null || _cfgAutoDiscardDepletedHydroreed.Value,
                    delegate (bool isOn)
                    {
                        if (_cfgAutoDiscardDepletedHydroreed != null) _cfgAutoDiscardDepletedHydroreed.Set(isOn);
                        if (isOn) MaintainFaucetFilters(false);
                    }
                ).SetDescription(L("cfg_auto_discard_hydroreed_desc", "自動清除 0 耐久水蘆葦濾芯，不佔用廢濾芯區空間"));

                _autoBarterFilterToggle = new MachineryRadioButton(
                    L("filter_hub_toggle_barter", "一般廢芯自動三換一"),
                    _cfgAutoBarterDepletedWaterFilter == null || _cfgAutoBarterDepletedWaterFilter.Value,
                    delegate (bool isOn)
                    {
                        if (_cfgAutoBarterDepletedWaterFilter != null) _cfgAutoBarterDepletedWaterFilter.Set(isOn);
                    }
                ).SetDescription(L("cfg_auto_barter_filter_desc", "每晚啟用清潔服務且已解鎖地下交易時，自動送剛好 3 個廢一般濾芯進垃圾桶換回 1 個新濾芯入庫"));

                MachineryButton hubSyncBtn = new MachineryButton(
                    L("btn_sync_filters_short", "整理濾芯"),
                    delegate
                    {
                        MaintainFaucetFilters(true);
                    },
                    0,
                    0
                );

                MachineryButton hubCollectBagBtn = new MachineryButton(
                    L("btn_collect_filters_short", "收納濾芯"),
                    delegate
                    {
                        CollectLooseFiltersToHub(true);
                    },
                    0,
                    0
                ).SetDescription(L("btn_collect_bag_filters_desc", "將背包與未固定儲物區中散落的好濾芯與廢濾芯一鍵歸入好濾芯庫／廢濾芯區"));

                MachineryStack filterBtnRow = MachineryStack.Horizontal(new PixelElement[]
                {
                    hubSyncBtn,
                    hubCollectBagBtn
                });

                MachineryStack hubControlStack = MachineryStack.Vertical(new PixelElement[]
                {
                    _filterHubStatusText,
                    _faucetAutoEjectToggle,
                    _rasAutoReplaceToggle,
                    _faucetAutoReceiveToggle,
                    _autoDiscardHydroreedToggle,
                    _autoBarterFilterToggle,
                    filterBtnRow
                }).SetAlign(MachineryStack.Align.Start).SetMainAlign(MachineryStack.Align.Start);

                List<MachineryPanel> filterViewPanels = new List<MachineryPanel>();
                filterViewPanels.Add(MachineHelper.Panel(L("panel_uv", "紫外線燈"), _uvSlot, "uv_slot", true));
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
                    _faucetDirectSupplyRadio.SetMainAlign(MachineryStack.Align.Start);
                    filterViewPanels.Add(MachineHelper.Panel(L("panel_water_source", "供水水源"), _faucetDirectSupplyRadio, "water_source", true));
                }
                filterViewPanels.Add(MachineHelper.Panel(L("panel_good_filters", "好濾芯庫"), _filterGrid, "good_filter_grid", true));
                filterViewPanels.Add(MachineHelper.Panel(L("panel_depleted_filters", "廢濾芯區"), _depletedFilterGrid, "depleted_filter_grid", true));
                filterViewPanels.Add(MachineHelper.Panel(L("panel_faucet_auto", "自動管理"), hubControlStack, "filter_hub_auto", false));

                _faucetPurifyFilterRow = new MachineryPanelRow(filterViewPanels.ToArray());

                // -----------------------------------------------------------------
                // View 1: Water Container Manager Row (5x4 Visual Grid + Settings)
                // -----------------------------------------------------------------
                BuildFaucetContainerManagerTabPage();

                // -----------------------------------------------------------------
                // Native Flush Faucet Window + Titlebar View-Switch Header Button
                // -----------------------------------------------------------------
                _faucetContentWindow = new PixelWindow(true, null, WindowStyle.Machinery);
                _faucetContentWindow.Attach(_faucetPurifyFilterRow);

                _faucetHeaderSwitchBtn = new MachineryButton(
                    L("btn_faucet_view_containers", "水容器管理"),
                    delegate
                    {
                        int nextTab = (_faucetActiveTabIndex == FAUCET_TAB_CONTAINERS)
                            ? FAUCET_TAB_FILTERS
                            : FAUCET_TAB_CONTAINERS;
                        AudioHelper.UIAudioClicked();
                        SetFaucetActiveView(nextTab, true);
                    },
                    0,
                    14
                ).SetDescription(L("btn_open_container_hub_desc", "切換檢視「淨水與濾芯」與「水容器管理」面板"));
                _faucetContentWindow.AddHeaderButton(_faucetHeaderSwitchBtn);

                if (prevWasVisible && prevSelectedTab == FAUCET_TAB_CONTAINERS)
                {
                    SetFaucetActiveView(FAUCET_TAB_CONTAINERS, false);
                }
                else
                {
                    _faucetActiveTabIndex = FAUCET_TAB_FILTERS;
                    RelayoutMachineryWindow(_faucetContentWindow);
                }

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
                    if (_faucetActiveTabIndex == FAUCET_TAB_CONTAINERS)
                    {
                        _needsContainerHubRelayout = true;
                        RefreshContainerHubUI(true);
                    }
                    else
                    {
                        RelayoutMachineryWindow(_faucetContentWindow);
                    }
                };
                _faucetContentWindow.closeCallback = delegate
                {
                    FlushAllPendingEmptyRefills();
                    if (_faucetActiveTabIndex == FAUCET_TAB_CONTAINERS && _faucetContentWindow != null && _faucetPurifyFilterRow != null)
                    {
                        SetFaucetActiveView(FAUCET_TAB_FILTERS, true);
                    }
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
                if (prevDepletedItems != null && prevDepletedItems.Count > 0)
                {
                    MigrateInventoryItems(prevDepletedItems, _depletedFilterGrid);
                }
                DestroyDetachedRowIfAny(prevFilterRow, prevWindow);
                DestroyDetachedRowIfAny(prevContainerRow, prevWindow);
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
                RefreshFilterHubStatusText();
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
                        RefreshFilterHubStatusText();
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
                if (_depletedFilterGrid != null)
                {
                    SaveInventoryItems(store, KEY_DEPLETED_FILTER_ITEMS, _depletedFilterGrid);
                }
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
                ClearInventory(_depletedFilterGrid);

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

                // 3. Depleted Filter Grid (v0.10.0+)
                if (_depletedFilterGrid != null)
                {
                    LoadInventoryItemsFromModId(MOD_ID, KEY_DEPLETED_FILTER_ITEMS, _depletedFilterGrid);
                }

                // 4. Safely migrate any legacy v0.9.7-or-earlier faucet tablets back to player inventory/counter
                MigrateLegacyTabletItemsToPlayer(store, MOD_ID);
                MigrateLegacyTabletItemsToPlayer(store, LEGACY_UV_MOD_ID);

                // 5. Return any filter cloth (kotton_fabric) from older saves out of Good Filter Grid back to player inventory
                int returnedCloth = ReturnNonFineFiltersFromGoodGrid();

                _faucetContentsLoaded = true;
                if (returnedCloth > 0)
                {
                    SaveFaucetContents();
                }
                RefreshFaucetVisual();
                RefreshFilterHubStatusText();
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

        private static bool RouteDepletedFilter(GameItem depleted)
        {
            if (depleted == null || depleted.unitCount <= 0) return false;
            EnsureItemDurabilityFeatureSynced(depleted, false);
            int dur = DurabilityHelper.GetRealDurability(depleted);
            bool regen = IsRegeneratingFilter(depleted);
            if (regen || dur > 0) return false;

            if (ShouldAutoDiscardDepletedFilterEval(AutoDiscardDepletedHydroreed, depleted.identifier, regen, dur))
            {
                try
                {
                    depleted.Destroy();
                    return true;
                }
                catch
                {
                }
            }

            if (ShouldManageFaucetWindow())
            {
                SetupFaucet();
                if (_depletedFilterGrid != null && depleted.parentInventory != _depletedFilterGrid)
                {
                    if (TryMoveItemToInventory(depleted, _depletedFilterGrid))
                    {
                        return true;
                    }
                }
            }

            GameInventory prevInv = depleted.parentInventory;
            if (MoveItemToPlayerInventoryOrCounter(depleted) && depleted.parentInventory != prevInv)
            {
                return true;
            }
            return false;
        }

        public static int DiscardDepletedHydroreedInHub()
        {
            if (!AutoDiscardDepletedHydroreed || !IsStoreSceneReady() || _depletedFilterGrid == null || _depletedFilterGrid.childItems == null || _depletedFilterGrid.childItems.Count == 0)
                return 0;

            int discarded = 0;
            try
            {
                List<GameItem> snapshot = new List<GameItem>(_depletedFilterGrid.childItems);
                for (int i = 0; i < snapshot.Count; i++)
                {
                    GameItem f = snapshot[i];
                    if (f == null || f.parentInventory != _depletedFilterGrid) continue;
                    EnsureItemDurabilityFeatureSynced(f, false);
                    int dur = DurabilityHelper.GetRealDurability(f);
                    if (ShouldAutoDiscardDepletedFilterEval(true, f.identifier, IsRegeneratingFilter(f), dur))
                    {
                        try
                        {
                            f.Destroy();
                            discarded++;
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch
            {
            }
            return discarded;
        }

        public static int ReturnNonFineFiltersFromGoodGrid()
        {
            if (!IsStoreSceneReady() || _filterGrid == null || _filterGrid.childItems == null || _filterGrid.childItems.Count == 0)
                return 0;

            int moved = 0;
            try
            {
                List<GameItem> snapshot = new List<GameItem>(_filterGrid.childItems);
                for (int i = 0; i < snapshot.Count; i++)
                {
                    GameItem f = snapshot[i];
                    if (f == null || f.parentInventory != _filterGrid) continue;
                    int fSize = f.ReadTagInt(Liquid.FILTER_SIZE_TAG);
                    if (IsFineWaterFilterIdentity(f.identifier, f.IsTag("WATER_FILTER"), fSize))
                        continue;

                    EnsureItemDurabilityFeatureSynced(f, false);
                    if (!IsRegeneratingFilter(f) && DurabilityHelper.GetRealDurability(f) <= 0)
                    {
                        if (RouteDepletedFilter(f) && (f.unitCount <= 0 || f.parentInventory != _filterGrid))
                        {
                            moved++;
                        }
                    }
                    else if (MoveItemToPlayerInventoryOrCounter(f) && f.parentInventory != _filterGrid)
                    {
                        moved++;
                    }
                }
            }
            catch
            {
            }
            return moved;
        }

        public static int RescueNonDepletedFiltersFromDepletedGrid()
        {
            if (!IsStoreSceneReady() || _depletedFilterGrid == null || _filterGrid == null || _depletedFilterGrid.childItems == null || _depletedFilterGrid.childItems.Count == 0)
                return 0;

            int rescued = 0;
            try
            {
                List<GameItem> snapshot = new List<GameItem>(_depletedFilterGrid.childItems);
                for (int i = 0; i < snapshot.Count; i++)
                {
                    GameItem f = snapshot[i];
                    if (f == null || f.parentInventory != _depletedFilterGrid) continue;
                    EnsureItemDurabilityFeatureSynced(f, false);
                    if (IsRegeneratingFilter(f) || DurabilityHelper.GetRealDurability(f) > 0)
                    {
                        int fSize = f.ReadTagInt(Liquid.FILTER_SIZE_TAG);
                        if (IsFineWaterFilterIdentity(f.identifier, f.IsTag("WATER_FILTER"), fSize))
                        {
                            if (TryMoveItemToInventory(f, _filterGrid))
                            {
                                rescued++;
                            }
                        }
                        else if (MoveItemToPlayerInventoryOrCounter(f) && f.parentInventory != _depletedFilterGrid)
                        {
                            rescued++;
                        }
                    }
                }
            }
            catch
            {
            }
            return rescued;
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
                    EnsureItemDurabilityFeatureSynced(f, false);
                    int dur = DurabilityHelper.GetRealDurability(f);
                    if (!ShouldAutoEjectFilter(true, IsRegeneratingFilter(f), dur)) continue;

                    if (RouteDepletedFilter(f) && (f.unitCount <= 0 || f.parentInventory != _filterGrid))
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

        private static bool IsFilterSittingInActiveConsumer(GameItem filter)
        {
            if (filter == null || filter.parentInventory == null) return true;
            if (filter.parentInventory == _filterGrid || filter.parentInventory == _depletedFilterGrid || filter.parentInventory == _uvSlot)
                return true;
            if (filter.parentInventory.IsTag("RAS_FILTER_SLOT_TAG")) return true;

            GameItem owner = GetDirectContainerOwnerItem(filter);
            if (owner != null)
            {
                if (IsFilterPitcherItem(owner) || owner.identifier == "ras" || owner.IsTag("RAS_TAG") || owner.identifier == "auto_fish_farm")
                    return true;
                if (owner.IsTag("MACHINE") || owner.IsGameItemType("MACHINE"))
                    return true;
            }
            return false;
        }

        private static bool IsLooseFilterEligibleForPull(GameItem filter)
        {
            if (!IsItemOwnedActiveAndUnlocked(filter)) return false;
            if (!filter.IsTag("WATER_FILTER") || filter.identifier == "uv_filter") return false;
            if (ItemPinHelper.IsPinned(filter)) return false;
            if (IsFilterSittingInActiveConsumer(filter)) return false;

            // Protect items currently offered on the counter when an active customer wants to buy them
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry != null && entry.backInvinvElement != null && filter.parentInventory == entry.backInvinvElement)
            {
                StoreClient client = GetActiveBuyingClient();
                if (client != null && client.IsClientBuyingThisItem(filter))
                {
                    return false;
                }
            }

            // Respect pinned storage bays & dedicated chemistry bays
            GameInventory startInv = filter.parentInventory;
            if (startInv != null)
            {
                List<GraphNodeStorage> visited = new List<GraphNodeStorage>(8);
                visited.Add(startInv);
                int idx = 0;
                while (idx < visited.Count && visited.Count < 24)
                {
                    GraphNodeStorage node = visited[idx++];
                    if (node == null) continue;
                    GameItem anc = node as GameItem;
                    if (anc != null && anc != filter)
                    {
                        if (IsDedicatedChemistryHostId(anc.identifier) || anc.identifier == "auto_fish_farm") return false;
                        if (ItemPinHelper.IsPinned(anc) && !IsMachineBayId(anc.identifier) && anc.identifier != "storage_bay_gun")
                        {
                            return false;
                        }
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
                    if (gi != null && gi.parent != null && !visited.Contains(gi.parent)) visited.Add(gi.parent);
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
            return true;
        }

        private static int ComputeReplacementFilterScore(GameItem cand, int mode)
        {
            if (cand == null) return -1;
            // Never pull self-regenerating water_filter_adv out of Faucet Good Filter Grid or bag into expendable slots
            if (IsRegeneratingFilter(cand)) return -1;
            EnsureItemDurabilityFeatureSynced(cand, false);
            int dur = DurabilityHelper.GetRealDurability(cand);
            int fSize = cand.ReadTagInt(Liquid.FILTER_SIZE_TAG);
            if (!MatchesPitcherReplaceMode(mode, cand.identifier, cand.IsTag("WATER_FILTER"), fSize, dur))
                return -1;

            // For fine filters: prefer free renewable hydroreed_filter first, then water_filter, highest durability first
            int typeBonus = (cand.identifier == "hydroreed_filter") ? 100000 : 50000;
            return typeBonus + dur;
        }

        private static bool TrySupplyReplacementFilterToSlot(GameSlotInventory targetSlot, int replaceMode)
        {
            if (targetSlot == null || targetSlot.childItem != null || replaceMode <= 0 || !IsStoreSceneReady())
                return false;

            GameItem best = null;
            int bestScore = -1;

            // 1. Search Good Filter Hub (_filterGrid) first
            if (ShouldManageFaucetWindow() && _filterGrid != null && _filterGrid.childItems != null)
            {
                for (int i = 0; i < _filterGrid.childItems.Count; i++)
                {
                    GameItem cand = _filterGrid.childItems[i];
                    if (cand == null || cand.parentInventory != _filterGrid) continue;
                    int score = ComputeReplacementFilterScore(cand, replaceMode);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = cand;
                    }
                }
            }

            // 2. Fallback: search loose owned unpinned store inventories
            if (best == null)
            {
                PlayerStore store = PlayerStore.Instance;
                List<GameItem> all = (store != null) ? store.FindAllItem(true) : null;
                if (all != null)
                {
                    for (int i = 0; i < all.Count; i++)
                    {
                        GameItem cand = all[i];
                        if (!IsLooseFilterEligibleForPull(cand)) continue;
                        int score = ComputeReplacementFilterScore(cand, replaceMode);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = cand;
                        }
                    }
                }
            }

            if (best == null) return false;

            bool fromHub = (_filterGrid != null && best.parentInventory == _filterGrid);
            int rem = GraphUtils.TryAcceptAll(targetSlot, best, 1);
            bool placed = (targetSlot.childItem != null) || (rem <= 0);
            if (placed && fromHub)
            {
                RefreshFilterHubStatusText();
                TrySyncFaucetModData();
            }
            return targetSlot.childItem != null;
        }

        public static int CollectLooseFiltersToHub(bool playFeedback)
        {
            if (!ShouldManageFaucetWindow() || !IsStoreSceneReady())
            {
                if (playFeedback) AudioHelper.UIAudioClicked();
                return 0;
            }

            SetupFaucet();
            if (_filterGrid == null || _depletedFilterGrid == null) return 0;

            int moved = 0;
            try
            {
                PlayerStore store = PlayerStore.Instance;
                List<GameItem> all = (store != null) ? store.FindAllItem(true) : null;
                if (all != null)
                {
                    for (int i = 0; i < all.Count; i++)
                    {
                        GameItem cand = all[i];
                        if (!IsLooseFilterEligibleForPull(cand)) continue;
                        EnsureItemDurabilityFeatureSynced(cand, false);
                        int dur = DurabilityHelper.GetRealDurability(cand);
                        bool regen = IsRegeneratingFilter(cand);
                        int fSize = cand.ReadTagInt(Liquid.FILTER_SIZE_TAG);
                        if (!ShouldCollectLooseFilterToHubEval(cand.identifier, cand.IsTag("WATER_FILTER"), fSize, regen, dur))
                            continue;

                        if (regen || dur > 0)
                        {
                            if (TryMoveItemToInventory(cand, _filterGrid)) moved++;
                        }
                        else
                        {
                            if (ShouldAutoDiscardDepletedFilterEval(AutoDiscardDepletedHydroreed, cand.identifier, regen, dur))
                            {
                                try { cand.Destroy(); moved++; } catch { }
                            }
                            else if (TryMoveItemToInventory(cand, _depletedFilterGrid))
                            {
                                moved++;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] CollectLooseFiltersToHub error: " + ex.Message);
            }

            if (moved > 0)
            {
                RefreshFilterHubStatusText();
                TrySyncFaucetModData();
            }
            if (playFeedback)
            {
                AudioHelper.UIAudioClicked();
            }
            return moved;
        }

        public static void ConfigureRasMachine(GameItem ras)
        {
            if (ras == null || (ras.identifier != "ras" && !ras.IsTag("RAS_TAG"))) return;
            if (ras.contentWindow == null || _attachedRasMachines.Contains(ras)) return;

            try
            {
                // Unified Faucet entry policy: do NOT add jump buttons onto RAS windows; silently maintain filters on open.
                Action origOpen = ras.contentWindow.openCallback;
                ras.contentWindow.openCallback = delegate
                {
                    if (origOpen != null) origOpen();
                    if (Enabled && RasAutoReplaceFilters && IsItemOwnedActiveAndUnlocked(ras))
                    {
                        if (MaintainSingleRasMachine(ras) > 0)
                        {
                            RefreshFilterHubStatusText();
                            TrySyncFaucetModData();
                        }
                    }
                };

                _attachedRasMachines.Add(ras);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] ConfigureRasMachine error: " + ex.Message);
            }
        }

        private static bool IsRasInsideExternalFishFarm(GameItem ras)
        {
            if (ras == null) return false;
            GameInventory parentInv = ras.parentInventory;
            if (parentInv == null) return false;

            string invId = parentInv.identifier;
            GameItem directOwner = null;
            try { directOwner = parentInv.GetParentItem(); } catch { }
            if (IsRasManagedByExternalFishFarmEval(invId, directOwner != null ? directOwner.identifier : null))
                return true;

            List<GraphNodeStorage> visited = new List<GraphNodeStorage>(8);
            visited.Add(parentInv);
            int idx = 0;
            while (idx < visited.Count && visited.Count < 24)
            {
                GraphNodeStorage node = visited[idx++];
                if (node == null) continue;
                GameItem anc = node as GameItem;
                if (anc != null && anc != ras && IsRasManagedByExternalFishFarmEval(null, anc.identifier))
                {
                    return true;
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
                if (gi != null && gi.parent != null && !visited.Contains(gi.parent)) visited.Add(gi.parent);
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

        public static int MaintainSingleRasMachine(GameItem ras)
        {
            if (!RasAutoReplaceFilters || !IsStoreSceneReady() || ras == null) return 0;
            if (ras.identifier != "ras" && !ras.IsTag("RAS_TAG")) return 0;
            if (!IsItemOwnedActiveAndUnlocked(ras) || ItemPinHelper.IsPinned(ras) || IsRasInsideExternalFishFarm(ras)) return 0;

            int changes = 0;
            try
            {
                GridPixelElement fg = MachineRAS.GetFilterGrid(ras);
                if (fg == null) return 0;

                bool ejectedAny = false;
                for (int x = 0; x < 4; x++)
                {
                    GameSlotInventory slot = fg.GetElement(x, 0) as GameSlotInventory;
                    if (slot == null || slot.childItem == null) continue;
                    GameItem cur = slot.childItem;
                    EnsureItemDurabilityFeatureSynced(cur, false);
                    int dur = DurabilityHelper.GetRealDurability(cur);
                    if (dur <= 0 && !IsRegeneratingFilter(cur))
                    {
                        if (RouteDepletedFilter(cur) && slot.childItem == null)
                        {
                            ejectedAny = true;
                            changes++;
                        }
                    }
                }

                bool hasWater = MachineRAS.HasWater(ras);
                bool hasFish = MachineRAS.HasFish(ras);
                if (ShouldServiceRasMachineEval(true, false, hasWater, hasFish, ejectedAny))
                {
                    for (int x = 0; x < 4; x++)
                    {
                        GameSlotInventory slot = fg.GetElement(x, 0) as GameSlotInventory;
                        if (slot != null && slot.childItem == null)
                        {
                            if (TrySupplyReplacementFilterToSlot(slot, PITCHER_REPLACE_FILTER))
                            {
                                changes++;
                            }
                        }
                    }
                }

                if (changes > 0)
                {
                    MachineRAS.UpdateSprite(ras);
                    ras.Validate();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] MaintainSingleRasMachine error: " + ex.Message);
            }
            return changes;
        }

        public static int MaintainAllRasMachines()
        {
            if (!RasAutoReplaceFilters || !IsStoreSceneReady()) return 0;
            int total = 0;
            try
            {
                PlayerStore store = PlayerStore.Instance;
                List<GameItem> all = (store != null) ? store.FindAllItem(true) : null;
                if (all == null) return 0;
                for (int i = 0; i < all.Count; i++)
                {
                    GameItem it = all[i];
                    if (it != null && (it.identifier == "ras" || it.IsTag("RAS_TAG")))
                    {
                        ConfigureRasMachine(it);
                        total += MaintainSingleRasMachine(it);
                    }
                }
            }
            catch
            {
            }
            return total;
        }

        public static bool IsFilterPitcherItem(GameItem item)
        {
            return item != null && (item.identifier == "water_pitcher" || item.IsTag("FILTER_CONTAINER_TAG"));
        }

        public static int GetPitcherReplaceMode(GameItem pitcher)
        {
            if (pitcher == null) return PITCHER_REPLACE_OFF;
            return ResolvePitcherReplaceMode(pitcher.IsTag(TAG_PITCHER_AUTO_FILTER), pitcher.IsTag(TAG_PITCHER_AUTO_CLOTH));
        }

        public static void SetPitcherReplaceMode(GameItem pitcher, int mode)
        {
            if (pitcher == null) return;
            pitcher.DisableTag(TAG_PITCHER_AUTO_FILTER, true);
            pitcher.DisableTag(TAG_PITCHER_AUTO_CLOTH, true);
            if (mode == PITCHER_REPLACE_FILTER)
            {
                pitcher.EnableTag(TAG_PITCHER_AUTO_FILTER, false);
            }
            else if (mode == PITCHER_REPLACE_CLOTH)
            {
                pitcher.EnableTag(TAG_PITCHER_AUTO_CLOTH, false);
            }
            else
            {
                pitcher.DisableTag(TAG_PITCHER_AUTO_FILTER, false);
            }
            SyncBottleRefillToggle(pitcher);
            if (mode > PITCHER_REPLACE_OFF && IsStoreSceneReady() && !_isLoadingGame && !SaveManager.IsDecoding)
            {
                MaintainSinglePitcherFilter(pitcher);
                if (!WaterHelper.IsEmpty(pitcher))
                {
                    ApplyPitcherMultiPassFiltration(pitcher);
                }
            }
            RefreshContainerHubIfVisible();
        }

        public static int NormalizePitcherSaveNodeOnEncode(SaveItemNode node)
        {
            if (node == null || node.identifier != "water_pitcher" || node.childItemInventoryNode == null)
                return 0;
            int normalized = 0;
            for (int i = 0; i < node.childItemInventoryNode.Count; i++)
            {
                if (node.childItemInventoryNode[i] == 2)
                {
                    node.childItemInventoryNode[i] = 1;
                    normalized++;
                }
            }
            return normalized;
        }

        public static int HealLegacyPitcherChildInventoryIndex(string itemIdentifier, int savedInvNodeId)
        {
            if (itemIdentifier == "water_pitcher" && savedInvNodeId == 2)
            {
                return 1;
            }
            return savedInvNodeId;
        }

        public static int HealLegacyPitcherSaveNodes(List<SaveItemNode> savedItems)
        {
            if (savedItems == null || savedItems.Count == 0) return 0;
            int healed = 0;
            for (int i = 0; i < savedItems.Count; i++)
            {
                SaveItemNode node = savedItems[i];
                if (node == null || node.identifier != "water_pitcher" || node.childItemInventoryNode == null)
                    continue;
                for (int k = 0; k < node.childItemInventoryNode.Count; k++)
                {
                    int cur = node.childItemInventoryNode[k];
                    int fixedId = HealLegacyPitcherChildInventoryIndex(node.identifier, cur);
                    if (fixedId != cur)
                    {
                        node.childItemInventoryNode[k] = fixedId;
                        healed++;
                    }
                }
            }
            return healed;
        }

        public static void HookWaterPitcherSlotOnCreate(GameItem pitcher)
        {
            if (pitcher == null || _isSimulatingPrice) return;
            GameSlotInventory slot = GetPitcherFilterSlot(pitcher);
            if (slot != null)
            {
                EnsurePitcherFilterSlotHooked(pitcher, slot);
            }
        }

        private static GameSlotInventory GetPitcherFilterSlot(GameItem pitcher)
        {
            if (!IsFilterPitcherItem(pitcher) || pitcher.contentWindow == null) return null;
            GameSlotInventory direct = pitcher.contentWindow.childElement as GameSlotInventory;
            if (direct != null) return direct;

            GameSlotInventory viaChild = pitcher.contentWindow.child as GameSlotInventory;
            if (viaChild != null) return viaChild;

            List<GraphNodeStorage> collected = MachineryContainerUtils.Collect(pitcher.contentWindow.childElement);
            if (collected != null)
            {
                for (int i = 0; i < collected.Count; i++)
                {
                    GameSlotInventory gs = collected[i] as GameSlotInventory;
                    if (gs != null) return gs;
                    MachineryPanelRow row = collected[i] as MachineryPanelRow;
                    if (row != null)
                    {
                        List<GraphNodeStorage> rowList = row.children;
                        if (rowList != null)
                        {
                            for (int j = 0; j < rowList.Count; j++)
                            {
                                GameSlotInventory rgs = rowList[j] as GameSlotInventory;
                                if (rgs != null) return rgs;
                            }
                        }
                    }
                }
            }
            return null;
        }

        private static void EnsurePitcherFilterSlotHooked(GameItem pitcher, GameSlotInventory filterSlot)
        {
            if (pitcher == null || filterSlot == null || _hookedPitcherSlots.Contains(filterSlot)) return;
            _hookedPitcherSlots.Add(filterSlot);
            Action<GameItem, GameInventory, SlotMarker> origAdd = filterSlot.onSlotAddItemEndFunc;
            filterSlot.onSlotAddItemEndFunc = delegate (GameItem added, GameInventory inv, SlotMarker slot)
            {
                if (origAdd != null) origAdd(added, inv, slot);
                if (!_isLoadingGame && !SaveManager.IsDecoding && !_isSimulatingPrice && PitcherAutoMultiPass && !WaterHelper.IsEmpty(pitcher))
                {
                    ApplyPitcherMultiPassFiltration(pitcher);
                }
                RefreshContainerHubIfVisible();
            };
        }

        public static int MaintainSinglePitcherFilter(GameItem pitcher)
        {
            if (!Enabled || !IsStoreSceneReady() || !IsFilterPitcherItem(pitcher)) return 0;
            if (!IsItemOwnedActiveAndUnlocked(pitcher)) return 0;
            if (IsContainerExcludedFromWaterAutomation(pitcher, ShouldCheckLiquidContentsForAutomationEval(true, false))) return 0;

            int mode = GetPitcherReplaceMode(pitcher);
            if (mode <= PITCHER_REPLACE_OFF) return 0;

            GameSlotInventory slot = GetPitcherFilterSlot(pitcher);
            if (slot == null) return 0;

            int changes = 0;
            GameItem cur = slot.childItem;
            if (cur != null)
            {
                EnsureItemDurabilityFeatureSynced(cur, false);
                int dur = DurabilityHelper.GetRealDurability(cur);
                if (dur <= 0 && !IsRegeneratingFilter(cur))
                {
                    if (RouteDepletedFilter(cur) && slot.childItem == null)
                    {
                        changes++;
                    }
                }
            }

            if (slot.childItem == null)
            {
                if (TrySupplyReplacementFilterToSlot(slot, mode))
                {
                    changes++;
                }
            }
            return changes;
        }

        public static int MaintainAllPitcherFilters()
        {
            if (!Enabled || !IsStoreSceneReady()) return 0;
            int total = 0;
            try
            {
                PlayerStore store = PlayerStore.Instance;
                List<GameItem> all = (store != null) ? store.FindAllItem(true) : null;
                if (all == null) return 0;
                for (int i = 0; i < all.Count; i++)
                {
                    GameItem it = all[i];
                    if (IsFilterPitcherItem(it) && GetPitcherReplaceMode(it) > PITCHER_REPLACE_OFF)
                    {
                        int c = MaintainSinglePitcherFilter(it);
                        total += c;
                        if (c > 0 && PitcherAutoMultiPass && !WaterHelper.IsEmpty(it))
                        {
                            ApplyPitcherMultiPassFiltration(it);
                        }
                    }
                }
            }
            catch
            {
            }
            return total;
        }

        public static void ApplyPitcherMultiPassFiltration(GameItem pitcher)
        {
            if (_isFilteringPitcher || _isSimulatingPrice || _isLoadingGame || SaveManager.IsDecoding) return;
            if (!PitcherAutoMultiPass || !IsStoreSceneReady() || !IsFilterPitcherItem(pitcher)) return;
            if (!IsItemOwnedActiveAndUnlocked(pitcher) || WaterHelper.IsEmpty(pitcher)) return;
            if (IsContainerExcludedFromWaterAutomation(pitcher, ShouldCheckLiquidContentsForAutomationEval(true, false))) return;

            _isFilteringPitcher = true;
            try
            {
                MaintainSinglePitcherFilter(pitcher);

                bool anyChanged = false;
                List<Liquid> liquids = Liquid.Liquids;
                if (liquids == null) return;

                for (int pass = 0; pass < 64; pass++)
                {
                    GameItem filter = WaterHelper.GetFilterItem(pitcher);
                    if (filter == null) break;
                    EnsureItemDurabilityFeatureSynced(filter, false);
                    if (DurabilityHelper.GetRealDurability(filter) <= 0)
                    {
                        MaintainSinglePitcherFilter(pitcher);
                        filter = WaterHelper.GetFilterItem(pitcher);
                        if (filter == null || DurabilityHelper.GetRealDurability(filter) <= 0) break;
                    }

                    bool passRemoved = false;
                    for (int i = 0; i < liquids.Count; i++)
                    {
                        Liquid liq = liquids[i];
                        if (liq == null || liq.identifier == "water" || liq.identifier == "microbe") continue;

                        int cur = pitcher.GetTagReadonly(liq.currentPart).GetInt();
                        if (cur <= 0) continue;

                        int after = WaterHelper.HandleFilter(liq.identifier, cur, pitcher, filter);
                        if (after < cur)
                        {
                            int nextVal = after;
                            pitcher.ModifyTag(liq.currentPart, delegate (TagState ts)
                            {
                                ts.Enable();
                                ts.SetInt(nextVal);
                            }, false);
                            passRemoved = true;
                            anyChanged = true;
                        }

                        if (DurabilityHelper.GetRealDurability(filter) <= 0)
                        {
                            MaintainSinglePitcherFilter(pitcher);
                            filter = WaterHelper.GetFilterItem(pitcher);
                            if (filter == null || DurabilityHelper.GetRealDurability(filter) <= 0)
                            {
                                break;
                            }
                        }
                    }

                    if (!passRemoved) break;
                }

                MaintainSinglePitcherFilter(pitcher);

                if (anyChanged)
                {
                    WaterFeatureHelper.OnLiquidChanged(pitcher, false);
                    if (!HasNonWaterChemistryLiquids(pitcher))
                    {
                        WaterFeatureHelper.UpdateWaterFeature(pitcher, false);
                    }
                    WaterHelper.UpdateContainerGoodType(pitcher);
                    SpriteHelper.UpdateWaterContainerSprite(pitcher);
                    RefreshSingleLiquidTargetVisual(pitcher);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] ApplyPitcherMultiPassFiltration error: " + ex.Message);
            }
            finally
            {
                _isFilteringPitcher = false;
            }
        }

        public static bool TryStageNightlyDepletedWaterFilterBarter(PlayerStore store)
        {
            if (!Enabled || !AutoBarterDepletedWaterFilter || !ShouldManageFaucetWindow() || !IsStoreSceneReady())
                return false;

            try
            {
                SetupFaucet();
                MaintainFaucetFilters(false);
                StoreService jan = StoreService.GetJanitorialService();
                bool janUnlocked = jan != null && jan.unlocked;
                bool janUsing = jan != null && jan.isUsing;
                bool exchUnlocked = store != null && store.exchangeManager != null && store.exchangeManager.isExchangeUnlocked;
                bool distrusted = StoreReputation.IsPerkUnlocked("BM_DISTRUSTED");

                EmporiumEntry entry = EmporiumEntry.Instance;
                GameInventory liveTrash = GetLiveTrashcanGrid(entry);
                if (entry == null || entry.trashcan == null || liveTrash == null) return false;

                GameGridInventory liveTrashGrid = liveTrash as GameGridInventory;
                if (liveTrashGrid != null && entry.trashcanInvElement != liveTrashGrid)
                {
                    entry.trashcanInvElement = liveTrashGrid;
                }

                int existingInTrash = 0;
                if (liveTrash.childItems != null)
                {
                    for (int i = 0; i < liveTrash.childItems.Count; i++)
                    {
                        GameItem ti = liveTrash.childItems[i];
                        if (ti != null && ti.identifier == "water_filter")
                        {
                            existingInTrash++;
                        }
                    }
                }

                List<GameItem> candidates = new List<GameItem>();
                if (_depletedFilterGrid != null && _depletedFilterGrid.childItems != null)
                {
                    for (int i = 0; i < _depletedFilterGrid.childItems.Count; i++)
                    {
                        GameItem f = _depletedFilterGrid.childItems[i];
                        if (f != null && f.identifier == "water_filter" && DurabilityHelper.GetRealDurability(f) <= 0)
                        {
                            candidates.Add(f);
                        }
                    }
                }
                if (_filterGrid != null && _filterGrid.childItems != null)
                {
                    for (int i = 0; i < _filterGrid.childItems.Count; i++)
                    {
                        GameItem f = _filterGrid.childItems[i];
                        if (f != null && f.identifier == "water_filter" && DurabilityHelper.GetRealDurability(f) <= 0 && !candidates.Contains(f))
                        {
                            candidates.Add(f);
                        }
                    }
                }

                int toStage = ComputeNightlyFilterBarterStageCount(
                    true,
                    janUnlocked,
                    janUsing,
                    exchUnlocked,
                    distrusted,
                    existingInTrash,
                    candidates.Count);
                if (toStage <= 0) return false;

                List<GameItem> staged = new List<GameItem>(toStage);
                List<GameInventory> origins = new List<GameInventory>(toStage);
                for (int i = 0; i < toStage && i < candidates.Count; i++)
                {
                    GameItem cand = candidates[i];
                    GameInventory origInv = cand.parentInventory;
                    if (TryMoveItemToInventory(cand, liveTrash))
                    {
                        staged.Add(cand);
                        origins.Add(origInv);
                    }
                }

                if (existingInTrash + staged.Count < 3)
                {
                    // Trashcan lacked space for all required filters -> atomic rollback so ClearTrash() never destroys partial filters!
                    for (int i = 0; i < staged.Count; i++)
                    {
                        GameInventory back = origins[i] != null ? origins[i] : (GameInventory)_depletedFilterGrid;
                        if (back != null) TryMoveItemToInventory(staged[i], back);
                    }
                    return false;
                }

                RefreshFilterHubStatusText();
                TrySyncFaucetModData();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] TryStageNightlyDepletedWaterFilterBarter error: " + ex.Message);
                return false;
            }
        }

        public static void TryCollectNightlyBarteredWaterFilter(PlayerStore store)
        {
            if (!Enabled || !AutoBarterDepletedWaterFilter || !ShouldManageFaucetWindow() || !IsStoreSceneReady())
                return;

            try
            {
                SetupFaucet();
                if (_filterGrid == null) return;
                EmporiumEntry entry = EmporiumEntry.Instance;
                GameInventory liveTrash = GetLiveTrashcanGrid(entry);
                if (liveTrash == null || liveTrash.childItems == null || liveTrash.childItems.Count == 0) return;

                List<GameItem> snapshot = new List<GameItem>(liveTrash.childItems);
                int collected = 0;
                for (int i = 0; i < snapshot.Count; i++)
                {
                    GameItem it = snapshot[i];
                    if (it == null || it.identifier != "water_filter") continue;
                    EnsureItemDurabilityFeatureSynced(it, true);
                    if (DurabilityHelper.GetRealDurability(it) <= 0) continue;

                    ModHelper.SetItemOwnerShip(it, true);
                    if (TryMoveItemToInventory(it, _filterGrid))
                    {
                        collected++;
                    }
                    else if (MoveItemToPlayerInventoryOrCounter(it) && it.parentInventory != liveTrash)
                    {
                        collected++;
                    }
                }

                if (collected > 0)
                {
                    RefreshFilterHubStatusText();
                    TrySyncFaucetModData();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] TryCollectNightlyBarteredWaterFilter error: " + ex.Message);
            }
        }

        public static int MaintainFaucetFilters(bool playFeedback)
        {
            if (!Enabled || !IsStoreSceneReady()) return 0;
            int total = 0;
            if (ShouldManageFaucetWindow())
            {
                SetupFaucet();
                total += ReturnNonFineFiltersFromGoodGrid();
                total += RescueNonDepletedFiltersFromDepletedGrid();
                total += EjectDepletedFaucetFilters();
                total += DiscardDepletedHydroreedInHub();
                total += PullHydroreedFiltersFromHydroponics();
            }
            total += MaintainAllRasMachines();
            total += MaintainAllPitcherFilters();
            if (ShouldManageFaucetWindow())
            {
                total += DiscardDepletedHydroreedInHub();
                RefreshFilterHubStatusText();
                if (total > 0)
                {
                    TrySyncFaucetModData();
                }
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

        private static int MaintainLocalFaucetFiltersOnDispense()
        {
            if (!FaucetAutoEjectDepleted || !IsStoreSceneReady() || _filterGrid == null || _filterGrid.childItems == null || _filterGrid.childItems.Count == 0)
                return 0;

            List<GameItem> depleted = null;
            for (int i = 0; i < _filterGrid.childItems.Count; i++)
            {
                GameItem f = _filterGrid.childItems[i];
                if (f == null || f.parentInventory != _filterGrid) continue;
                if (IsRegeneratingFilter(f)) continue;
                if (DurabilityHelper.GetRealDurability(f) <= 0)
                {
                    if (depleted == null) depleted = new List<GameItem>(4);
                    depleted.Add(f);
                }
            }
            if (depleted == null) return 0;

            int moved = 0;
            for (int i = 0; i < depleted.Count; i++)
            {
                GameItem f = depleted[i];
                if (f != null && f.parentInventory == _filterGrid)
                {
                    if (RouteDepletedFilter(f) && (f.unitCount <= 0 || f.parentInventory != _filterGrid))
                    {
                        moved++;
                    }
                }
            }
            if (moved > 0)
            {
                RefreshFilterHubStatusText();
                TrySyncFaucetModData();
            }
            return moved;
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
                        MaintainLocalFaucetFiltersOnDispense();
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
            RefreshContainerHubIfVisible();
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
            _pendingEmptyRefillOnWindowClose.Remove(item);
            if (!IsStoreSceneReady() || _isLoadingGame || SaveManager.IsDecoding) return;
            if (!IsLiveGameItem(item) || !IsContainerAutoRefillFaucetEnabled(item)) return;
            if (WaterHelper.IsEmpty(item) && GeneralHelper.IsItemOwned(item) && !IsInTrash(item))
            {
                int beforeVol = WaterHelper.GetTotalVolume(item);
                TryRefillContainerFromFaucet(item, true);
                if (WaterHelper.GetTotalVolume(item) > beforeVol)
                {
                    PlayGuaranteedRefillWaterSfx();
                }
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
            if (afterVol > beforeVol)
            {
                PlayGuaranteedRefillWaterSfx();
            }
            else
            {
                AudioHelper.UIAudioClicked();
            }
        }

        public static void TryRefillContainerFromFaucet(GameItem container, bool requireEmpty)
        {
            if (_isApplyingPurify || _isSimulatingPrice || _isInternalTransfer || _isRefillingFromFaucet || _isLoadingGame || SaveManager.IsDecoding || container == null) return;
            _isRefillingFromFaucet = true;
            BeginDeferFaucetSync();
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
                        RefreshFilterHubStatusText();
                        RefreshContainerHubIfVisible();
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
                RefreshFilterHubStatusText();
                RefreshContainerHubIfVisible();
            }
            catch (Exception ex)
            {
                _faucetDispensingPending = false;
                Debug.LogWarning("[AllInOneWaterSystem] TryRefillContainerFromFaucet error: " + ex.Message);
            }
            finally
            {
                _isRefillingFromFaucet = false;
                EndDeferFaucetSync();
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
                if (_deferFaucetSyncDepth <= 0)
                {
                    RefreshItemVisual(waterContainer);
                }
            }
            bool wasFaucetDispense = _faucetDispensingPending;
            if (_faucetDispensingPending)
            {
                _faucetDispensingPending = false;
                if (!_isSimulatingPrice && waterContainer != null)
                {
                    TryPurifyItem(waterContainer, true, baselineParts);
                }
            }
            if (!_isSimulatingPrice && !_isLoadingGame && !SaveManager.IsDecoding && waterContainer != null && IsFilterPitcherItem(waterContainer))
            {
                if (PitcherAutoMultiPass)
                {
                    ApplyPitcherMultiPassFiltration(waterContainer);
                }
                else
                {
                    MaintainSinglePitcherFilter(waterContainer);
                }
            }
            if (wasFaucetDispense && !_isSimulatingPrice && _deferFaucetSyncDepth <= 0)
            {
                RefreshFilterHubStatusText();
                RefreshContainerHubIfVisible();
            }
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
            SyncTankRadio(tank);
            RefreshContainerHubIfVisible();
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

        private static void ResetElementNaturalSize(PixelElement el)
        {
            if (el == null) return;
            MachineryPanelRow row = el as MachineryPanelRow;
            if (row != null)
            {
                if (row.Panels != null)
                {
                    for (int i = 0; i < row.Panels.Count; i++)
                    {
                        ResetElementNaturalSize(row.Panels[i]);
                    }
                }
                row.ResizePixels(0, 0);
                return;
            }
            MachineryPanel panel = el as MachineryPanel;
            if (panel != null)
            {
                ResetElementNaturalSize(panel.content);
                panel.ResizePixels(0, 0);
                return;
            }
            MachineryIntake intake = el as MachineryIntake;
            if (intake != null)
            {
                ResetElementNaturalSize(intake.content);
                intake.ResizePixels(0, 0);
                return;
            }
            MachineryStack stack = el as MachineryStack;
            if (stack != null)
            {
                if (stack.elements != null)
                {
                    for (int i = 0; i < stack.elements.Count; i++)
                    {
                        ResetElementNaturalSize(stack.elements[i]);
                    }
                }
                stack.ResizePixels(0, 0);
                return;
            }
        }

        private static void RelayoutMachineryWindow(PixelWindow win)
        {
            if (win == null) return;
            ResetElementNaturalSize(win.childElement);
            win.ResizePixels(0, 0);
            if (win.IsVisible())
            {
                win.FixBounds();
            }
        }

        private static void SetPixelElementHidden(PixelElement el, bool hidden)
        {
            if (el == null) return;
            MachineryPanel panel = el as MachineryPanel;
            if (panel != null)
            {
                panel.SetHidden(hidden);
                return;
            }
            SelectableElement sel = el as SelectableElement;
            if (sel != null)
            {
                sel.SetHidden(hidden);
            }
            MachineryStack stack = el as MachineryStack;
            if (stack != null && stack.elements != null)
            {
                for (int i = 0; i < stack.elements.Count; i++)
                {
                    SetPixelElementHidden(stack.elements[i], hidden);
                }
            }
            if (el.handler != null && el.handler.gameObject != null)
            {
                if (el.handler.gameObject.activeSelf == hidden)
                {
                    el.handler.gameObject.SetActive(!hidden);
                }
            }
        }

        public static void ConfigureVanillaWaterTank(GameItem tank)
        {
            if (tank == null || !WaterTankHelper.IsTank(tank)) return;
            CacheVanillaTankStrings(tank);
            AttachTankConfigWindow(tank);
            AttachTankOverlay(tank);
        }

        public static bool ShouldRelayoutContainerPopupWindowEval(bool hasWindow, bool isWindowVisible)
        {
            return hasWindow && isWindowVisible;
        }

        public static void AttachTankConfigWindow(GameItem tank)
        {
            if (tank == null || !WaterTankHelper.IsTank(tank)) return;
            if (_attachedTankWindows.Contains(tank) && tank.contentWindow != null)
            {
                if (ShouldRelayoutContainerPopupWindowEval(true, tank.contentWindow.IsVisible()))
                {
                    SyncTankRadio(tank);
                }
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
                radio.SetMainAlign(MachineryStack.Align.Start);

                MachineryButton collectNowBtn = new MachineryButton(
                    L("btn_collect_now", "立即蒐集"),
                    delegate
                    {
                        TryCollectIntoSingleTankNow(tank);
                    },
                    0,
                    0
                ).SetFillWidth(true);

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
                    refillOn && IsContainerAutoRefillSkipUvEnabled(tank),
                    delegate (bool isOn)
                    {
                        SetContainerAutoRefillSkipUv(tank, isOn);
                    }
                );
                skipUvToggle.SetDisabled(!refillOn);

                MachineryRadioButton skipFilterToggle = new MachineryRadioButton(
                    L("toggle_container_skip_filter", "不經過濾器"),
                    refillOn && IsContainerAutoRefillSkipFilterEnabled(tank),
                    delegate (bool isOn)
                    {
                        SetContainerAutoRefillSkipFilter(tank, isOn);
                    }
                );
                skipFilterToggle.SetDisabled(!refillOn);

                MachineryStack leftStack = MachineryStack.Vertical(new PixelElement[] { radio, collectNowBtn })
                    .SetAlign(MachineryStack.Align.Start)
                    .SetMainAlign(MachineryStack.Align.Start);
                MachineryStack rightStack = MachineryStack.Vertical(new PixelElement[] { refillToggle, skipUvToggle, skipFilterToggle })
                    .SetAlign(MachineryStack.Align.Start)
                    .SetMainAlign(MachineryStack.Align.Start);

                MachineryPanel receivePanel = MachineHelper.Panel(L("panel_auto_receive", "自動接收品質"), leftStack, "auto_water_receive", false);
                MachineryPanel refillPanel = MachineHelper.Panel(L("panel_auto_refill_short", "自動補水"), rightStack, "auto_water_refill", false);
                PixelWindow win = MachineHelper.CreateMachineryWindow(true, new MachineryPanel[] { receivePanel, refillPanel });
                RelayoutMachineryWindow(win);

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
                skipUvToggle.SetDisabled(!refillOn);
            }
            MachineryRadioButton skipFilterToggle;
            if (_tankSkipFilterToggles.TryGetValue(tank, out skipFilterToggle) && skipFilterToggle != null)
            {
                skipFilterToggle.SetOn(refillOn && IsContainerAutoRefillSkipFilterEnabled(tank), false);
                skipFilterToggle.SetDisabled(!refillOn);
            }
            if (ShouldRelayoutContainerPopupWindowEval(tank.contentWindow != null, tank.contentWindow != null && tank.contentWindow.IsVisible()))
            {
                RelayoutMachineryWindow(tank.contentWindow);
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
                if (ShouldRelayoutContainerPopupWindowEval(true, container.contentWindow.IsVisible()))
                {
                    SyncBottleRefillToggle(container);
                }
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
                    refillOn && IsContainerAutoRefillSkipUvEnabled(container),
                    delegate (bool isOn)
                    {
                        SetContainerAutoRefillSkipUv(container, isOn);
                    }
                );
                skipUvToggle.SetDisabled(!refillOn);

                MachineryRadioButton skipFilterToggle = new MachineryRadioButton(
                    L("toggle_container_skip_filter", "不經過濾器"),
                    refillOn && IsContainerAutoRefillSkipFilterEnabled(container),
                    delegate (bool isOn)
                    {
                        SetContainerAutoRefillSkipFilter(container, isOn);
                    }
                );
                skipFilterToggle.SetDisabled(!refillOn);

                MachineryStack stack = MachineryStack.Vertical(new PixelElement[] { refillToggle, skipUvToggle, skipFilterToggle })
                    .SetAlign(MachineryStack.Align.Start)
                    .SetMainAlign(MachineryStack.Align.Start);

                if (container.contentWindow == null)
                {
                    // Ordinary water bottles / jugs: sleek borderless popup (titlebar already names the container)
                    MachineryPanel borderlessRefillPanel = MachineHelper.Panel(null, stack, "auto_water_refill", false);
                    PixelWindow win = MachineHelper.CreateMachineryWindow(true, new MachineryPanel[] { borderlessRefillPanel });
                    RelayoutMachineryWindow(win);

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

                MachineryPanel titledRefillPanel = MachineHelper.Panel(L("panel_auto_refill_short", "自動補水"), stack, "auto_water_refill", false);
                PixelWindow existingWin = container.contentWindow;
                GameSlotInventory filterSlot = existingWin.childElement as GameSlotInventory;
                if (filterSlot != null && IsFilterPitcherItem(container))
                {
                    EnsurePitcherFilterSlotHooked(container, filterSlot);

                    List<string> pitcherModeLabels = new List<string>
                    {
                        L("tier_off", "關閉"),
                        L("pitcher_mode_filter", "自動換濾芯"),
                        L("pitcher_mode_cloth", "自動換濾布")
                    };
                    MachineryRadioList pitcherRadio = new MachineryRadioList(
                        pitcherModeLabels,
                        GetPitcherReplaceMode(container),
                        delegate (int idx)
                        {
                            SetPitcherReplaceMode(container, idx);
                        }
                    );
                    pitcherRadio.SetMainAlign(MachineryStack.Align.Start);

                    // Flush native MachineryPanelRow (SaveManager.EncodeNode Postfix normalizes Inv ID 2 -> 1 on save!)
                    existingWin.Detach(filterSlot);
                    MachineryPanel filterPanel = MachineHelper.Panel(L("panel_filters", "濾水器"), filterSlot, "pitcher_filter", true);
                    MachineryPanel replacePanel = MachineHelper.Panel(L("panel_pitcher_auto_replace", "自動換濾材"), pitcherRadio, "pitcher_auto_replace", false);
                    MachineryPanelRow newRow = new MachineryPanelRow(new MachineryPanel[] { filterPanel, replacePanel, titledRefillPanel });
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

                    RelayoutMachineryWindow(existingWin);
                    _attachedBottleWindows.Add(container);
                    _bottleRefillToggles[container] = refillToggle;
                    _bottleSkipUvToggles[container] = skipUvToggle;
                    _bottleSkipFilterToggles[container] = skipFilterToggle;
                    _pitcherReplaceRadios[container] = pitcherRadio;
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

                    if (IsFilterPitcherItem(container) && existingRow.GetPanel("pitcher_auto_replace") == null)
                    {
                        GameSlotInventory slotInRow = GetPitcherFilterSlot(container);
                        if (slotInRow != null) EnsurePitcherFilterSlotHooked(container, slotInRow);

                        List<string> pitcherModeLabels = new List<string>
                        {
                            L("tier_off", "關閉"),
                            L("pitcher_mode_filter", "自動換濾芯"),
                            L("pitcher_mode_cloth", "自動換濾布")
                        };
                        MachineryRadioList pitcherRadio = new MachineryRadioList(
                            pitcherModeLabels,
                            GetPitcherReplaceMode(container),
                            delegate (int idx)
                            {
                                SetPitcherReplaceMode(container, idx);
                            }
                        );
                        existingRow.Add(MachineHelper.Panel(L("panel_pitcher_auto_replace", "自動換濾材"), pitcherRadio, "pitcher_auto_replace", false));
                        _pitcherReplaceRadios[container] = pitcherRadio;
                    }

                    existingRow.Add(titledRefillPanel);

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

                    RelayoutMachineryWindow(existingWin);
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
                skipUvToggle.SetDisabled(!refillOn);
            }
            MachineryRadioButton skipFilterToggle;
            if (_bottleSkipFilterToggles.TryGetValue(container, out skipFilterToggle) && skipFilterToggle != null)
            {
                skipFilterToggle.SetOn(refillOn && IsContainerAutoRefillSkipFilterEnabled(container), false);
                skipFilterToggle.SetDisabled(!refillOn);
            }
            MachineryRadioList pitcherRadio;
            if (_pitcherReplaceRadios.TryGetValue(container, out pitcherRadio) && pitcherRadio != null)
            {
                int pMode = GetPitcherReplaceMode(container);
                if (pitcherRadio.selected != pMode)
                {
                    pitcherRadio.Select(pMode, false);
                }
            }
            if (ShouldRelayoutContainerPopupWindowEval(container.contentWindow != null, container.contentWindow != null && container.contentWindow.IsVisible()))
            {
                RelayoutMachineryWindow(container.contentWindow);
            }
        }

        // =====================================================================
        // Section 4b: Unified Faucet Tab 2 — Visual Container Grid & Inspector
        // =====================================================================
        private class ContainerTileSpriteSet
        {
            public Sprite Normal;
            public Sprite Hover;
            public Sprite Pressed;
            public Sprite Disabled;
            public readonly List<Texture2D> Textures = new List<Texture2D>(4);

            public void DestroyAll()
            {
                if (Normal != null) { try { UnityEngine.Object.Destroy(Normal); } catch { } Normal = null; }
                if (Hover != null) { try { UnityEngine.Object.Destroy(Hover); } catch { } Hover = null; }
                if (Pressed != null) { try { UnityEngine.Object.Destroy(Pressed); } catch { } Pressed = null; }
                if (Disabled != null) { try { UnityEngine.Object.Destroy(Disabled); } catch { } Disabled = null; }
                for (int i = 0; i < Textures.Count; i++)
                {
                    if (Textures[i] != null)
                    {
                        try { UnityEngine.Object.Destroy(Textures[i]); } catch { }
                    }
                }
                Textures.Clear();
            }
        }

        public const int CONTAINER_INSPECTOR_MIN_WIDTH = 136;
        public const float CONTAINER_HUB_REFRESH_DEBOUNCE_SEC = 0.18f;

        private class ContainerGridCellSlot
        {
            public GameItem BoundItem;
            public int FilteredIndex = -1;
            public MachineryButton TileBtn;
            public string LastSpriteKey;
            public bool LastDisabled = true;
        }

        private struct ContainerSortEntry
        {
            public GameItem Item;
            public int Category;
            public int ModeKey;
            public bool ModeActive;
            public int TotalCapMl;
            public int CurCapMl;
            public int UniqueId;
        }

        private static readonly Dictionary<string, ContainerTileSpriteSet> _containerTileCache = new Dictionary<string, ContainerTileSpriteSet>();
        private static ContainerTileSpriteSet _emptyContainerTileSprites;

        private static MachineryPanelRow _containerHubTabRoot;
        private static ContainerGridCellSlot[] _containerHubGridCells;
        private static int _containerHubActiveTab = CONTAINER_HUB_TAB_ALL;
        private static int _containerGridRowOffset = 0;
        private static bool _isSyncingContainerHub = false;
        private static bool _containerHubDirty = false;
        private static bool _needsContainerHubRelayout = true;
        private static int _hoveredContainerGridCellIdx = -1;
        private static readonly HashSet<GameItem> _selectedContainers = new HashSet<GameItem>();
        private static GameItem _lastClickedContainer;
        private static readonly List<GameItem> _lastAllManagedContainers = new List<GameItem>();
        private static readonly List<GameItem> _lastFilteredContainers = new List<GameItem>();
        private static int _lastManagedTankCount = 0;
        private static int _lastManagedPitcherCount = 0;
        private static int _lastManagedBottleCount = 0;
        private static int _lastManagedExcludedCount = 0;

        private static MachineryButton _chTabAllBtn;
        private static MachineryButton _chTabTankBtn;
        private static MachineryButton _chTabPitcherBtn;
        private static MachineryButton _chTabBottleBtn;
        private static MachineryButton _chSelectAllBtn;
        private static MachineryButton _chScrollUpBtn;
        private static MachineryButton _chScrollDownBtn;
        private static MachineryText _chGridSummaryText;

        private static string _lastTabAllText;
        private static string _lastTabTankText;
        private static string _lastTabPitcherText;
        private static string _lastTabBottleText;
        private static string _lastSelectAllText;
        private static string _lastGridSummaryText;
        private static int _lastSelectAllDisabled = -1;
        private static int _lastScrollUpDisabled = -1;
        private static int _lastScrollDownDisabled = -1;

        private static MachineryText _chSelTitleText;
        private static MachineryText _chSelSubText;
        private static MachineryText _chSelDetailText;
        private static TMPro.TextMeshProUGUI _chSelTitleTmp;
        private static TMPro.TextMeshProUGUI _chSelSubTmp;
        private static TMPro.TextMeshProUGUI _chSelDetailTmp;
        private static string _lastSelTitleStr;
        private static string _lastSelSubStr;
        private static string _lastSelDetailStr;
        private static Color _lastSelTitleCol;
        private static Color _lastSelSubCol;
        private static Color _lastSelDetailCol;

        private static MachineryPanel _chTankPanel;
        private static MachineryRadioList _chTankRadioList;
        private static MachineryPanel _chPitcherPanel;
        private static MachineryRadioList _chPitcherRadioList;
        private static MachineryRadioButton _chInspRefillToggle;
        private static MachineryRadioButton _chInspSkipUvToggle;
        private static MachineryRadioButton _chInspSkipFilterToggle;
        private static MachineryButton _chInspFillNowBtn;
        private static MachineryButton _chInspCollectNowBtn;
        private static MachineryButton _chInspLocateBtn;

        private static void ResetContainerHubTabRefs()
        {
            _containerHubTabRoot = null;
            _containerHubGridCells = null;
            _chTabAllBtn = null;
            _chTabTankBtn = null;
            _chTabPitcherBtn = null;
            _chTabBottleBtn = null;
            _chSelectAllBtn = null;
            _chScrollUpBtn = null;
            _chScrollDownBtn = null;
            _chGridSummaryText = null;
            _lastTabAllText = null;
            _lastTabTankText = null;
            _lastTabPitcherText = null;
            _lastTabBottleText = null;
            _lastSelectAllText = null;
            _lastGridSummaryText = null;
            _lastSelectAllDisabled = -1;
            _lastScrollUpDisabled = -1;
            _lastScrollDownDisabled = -1;
            _chSelTitleText = null;
            _chSelSubText = null;
            _chSelDetailText = null;
            _chSelTitleTmp = null;
            _chSelSubTmp = null;
            _chSelDetailTmp = null;
            _lastSelTitleStr = null;
            _lastSelSubStr = null;
            _lastSelDetailStr = null;
            _lastSelTitleCol = Color.clear;
            _lastSelSubCol = Color.clear;
            _lastSelDetailCol = Color.clear;
            _chTankPanel = null;
            _chTankRadioList = null;
            _chPitcherPanel = null;
            _chPitcherRadioList = null;
            _chInspRefillToggle = null;
            _chInspSkipUvToggle = null;
            _chInspSkipFilterToggle = null;
            _chInspFillNowBtn = null;
            _chInspCollectNowBtn = null;
            _chInspLocateBtn = null;
            _lastAllManagedContainers.Clear();
            _lastFilteredContainers.Clear();
            _lastManagedTankCount = 0;
            _lastManagedPitcherCount = 0;
            _lastManagedBottleCount = 0;
            _lastManagedExcludedCount = 0;
            _selectedContainers.Clear();
            _lastClickedContainer = null;
            _hoveredContainerGridCellIdx = -1;
            _containerHubDirty = false;
            _needsContainerHubRelayout = true;
            _isSyncingContainerHub = false;
        }

        private static int ParseHexNibble(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return 10 + (c - 'a');
            if (c >= 'A' && c <= 'F') return 10 + (c - 'A');
            return -1;
        }

        public static string QuantizeLiquidColorCacheKey(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return "DEF";
            int start = (hex[0] == '#') ? 1 : 0;
            int len = hex.Length - start;
            if (len < 6) return "DEF";
            int rHi = ParseHexNibble(hex[start]);
            int gHi = ParseHexNibble(hex[start + 2]);
            int bHi = ParseHexNibble(hex[start + 4]);
            if (rHi < 0 || gHi < 0 || bHi < 0) return "DEF";
            const string HEX_CHARS = "0123456789ABCDEF";
            char[] buf = new char[3];
            buf[0] = HEX_CHARS[rHi];
            buf[1] = HEX_CHARS[gHi];
            buf[2] = HEX_CHARS[bHi];
            return new string(buf);
        }

        public static bool ShouldScheduleDebouncedTimerEval(float currentTimerRemaining)
        {
            return currentTimerRemaining <= 0f;
        }

        private static void ClearContainerTileSpriteCache()
        {
            foreach (KeyValuePair<string, ContainerTileSpriteSet> kv in _containerTileCache)
            {
                if (kv.Value != null) kv.Value.DestroyAll();
            }
            _containerTileCache.Clear();
            if (_emptyContainerTileSprites != null)
            {
                _emptyContainerTileSprites.DestroyAll();
                _emptyContainerTileSprites = null;
            }
        }

        private static Sprite CreateContainerTileFaceSprite(Color[] px, List<Texture2D> ownerList)
        {
            Texture2D tex = new Texture2D(CONTAINER_TILE_PX, CONTAINER_TILE_PX, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels(px);
            tex.Apply(false, false);
            if (ownerList != null) ownerList.Add(tex);
            return Sprite.Create(tex, new Rect(0, 0, CONTAINER_TILE_PX, CONTAINER_TILE_PX), new Vector2(0.5f, 0.5f), 16f);
        }

        private static ContainerTileSpriteSet GetEmptyContainerTileSpriteSet()
        {
            if (_emptyContainerTileSprites != null && _emptyContainerTileSprites.Normal != null)
            {
                return _emptyContainerTileSprites;
            }
            int sz = CONTAINER_TILE_PX;
            Color[] px = new Color[sz * sz];
            Color bg = new Color(0.09f, 0.10f, 0.13f, 1f);
            Color topShadow = new Color(0.05f, 0.06f, 0.08f, 1f);
            Color botRim = new Color(0.15f, 0.18f, 0.22f, 1f);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    Color c = bg;
                    if (y == sz - 1 || x == 0) c = topShadow;
                    else if (y == 0 || x == sz - 1) c = botRim;
                    px[y * sz + x] = c;
                }
            }
            ContainerTileSpriteSet set = new ContainerTileSpriteSet();
            Sprite s = CreateContainerTileFaceSprite(px, set.Textures);
            set.Normal = s;
            set.Hover = s;
            set.Pressed = s;
            set.Disabled = s;
            _emptyContainerTileSprites = set;
            return set;
        }

        private static Color AlphaBlendOver(Color dst, Color src)
        {
            float sa = Mathf.Clamp01(src.a);
            if (sa <= 0.001f) return dst;
            if (sa >= 0.999f) return new Color(src.r, src.g, src.b, 1f);
            float da = Mathf.Clamp01(dst.a);
            float outA = sa + da * (1f - sa);
            if (outA <= 0.001f) return Color.clear;
            float r = (src.r * sa + dst.r * da * (1f - sa)) / outA;
            float g = (src.g * sa + dst.g * da * (1f - sa)) / outA;
            float b = (src.b * sa + dst.b * da * (1f - sa)) / outA;
            return new Color(r, g, b, outA);
        }

        private static Sprite GetContainerBaseSprite(GameItem item)
        {
            if (item == null) return null;
            GameItemElement elem = item as GameItemElement;
            if (elem != null && elem.handler != null && elem.handler.image != null && elem.handler.image.sprite != null)
            {
                return elem.handler.image.sprite;
            }
            if (!string.IsNullOrEmpty(item.spriteAtlasPath) && !string.IsNullOrEmpty(item.spritePath))
            {
                return LoadCachedAtlasSprite(item.spriteAtlasPath, item.spritePath);
            }
            return null;
        }

        private static Color[] ComposeTrimmedContainerIcon(GameItem item, out int trimW, out int trimH)
        {
            trimW = 0;
            trimH = 0;
            Sprite baseSpr = GetContainerBaseSprite(item);
            if (item == null || baseSpr == null) return null;

            int w, h;
            Color[] basePx = ReadSpritePixelsBottomUp(baseSpr, out w, out h);
            if (basePx == null || w <= 2 || h <= 2 || basePx.Length != w * h) return null;

            Color[] comp = new Color[basePx.Length];
            Array.Copy(basePx, comp, basePx.Length);

            bool hasWater = !WaterHelper.IsEmpty(item) && WaterHelper.GetCurrentCapacityML(item) > 0;
            if (WaterTankHelper.IsTank(item))
            {
                int targetTier = TankModeToWaterIndex(GetTankReceiveMode(item));
                if (targetTier >= 0)
                {
                    Color badgeCol = VividTankColors ? GetTierColor(targetTier) : GetVanillaTierColor(targetTier);
                    int bx0 = Mathf.RoundToInt(w * 0.28f);
                    int bx1 = Mathf.RoundToInt(w * 0.72f);
                    int by0 = Mathf.Clamp(h - 5, 1, h - 2);
                    int by1 = Mathf.Clamp(h - 3, by0, h - 1);
                    for (int y = by0; y <= by1; y++)
                    {
                        for (int x = bx0; x <= bx1 && x < w; x++)
                        {
                            if (x >= 0) comp[y * w + x] = badgeCol;
                        }
                    }
                }
                if (hasWater)
                {
                    int tier = WaterFeatureHelper.GetWaterIndex(item);
                    Color fillCol;
                    if (VividTankColors && tier >= 0 && !item.IsTag("WINE_CONTAINER_TAG") && !HasNonWaterChemistryLiquids(item))
                    {
                        fillCol = GetTierColor(tier);
                    }
                    else
                    {
                        string vanillaHex = WaterHelper.GetLiquidContainerColor(item);
                        fillCol = !string.IsNullOrEmpty(vanillaHex)
                            ? MetaHelper.HexToColor(vanillaHex, 1f)
                            : GetVanillaTierColor(tier);
                    }
                    int vol = WaterHelper.GetTotalVolume(item);
                    int cap = Mathf.Max(1, WaterHelper.GetTotalCapacity(item));
                    float ratio = Mathf.Clamp01((float)vol / (float)cap);
                    int xMin = Mathf.RoundToInt(w * 0.365f);
                    int xMax = Mathf.RoundToInt(w * 0.640f);
                    int yMin = Mathf.RoundToInt(h * 0.205f);
                    int yMax = Mathf.RoundToInt(h * 0.445f);
                    int winH = Mathf.Max(2, yMax - yMin + 1);
                    int fillTop = yMin + Mathf.Max(1, Mathf.RoundToInt(winH * ratio)) - 1;
                    if (fillTop > yMax) fillTop = yMax;
                    for (int y = yMin; y <= fillTop && y < h; y++)
                    {
                        for (int x = xMin; x <= xMax && x < w; x++)
                        {
                            if (x >= 0 && y >= 0)
                            {
                                Color c = (y == fillTop) ? Color.Lerp(fillCol, Color.white, 0.28f) : fillCol;
                                comp[y * w + x] = c;
                            }
                        }
                    }
                }
            }
            else if (hasWater)
            {
                bool isDropper;
                int sheetPage;
                if (ResolveVanillaTransparentContainerSpec(item, out isDropper, out sheetPage) && sheetPage > 0 && !string.IsNullOrEmpty(item.spritePath))
                {
                    string sp = item.spritePath;
                    string capStr = isDropper ? "" : SpriteHelper.MapCapacity(WaterHelper.GetCurrentCapacity(item));
                    if (isDropper || (!string.IsNullOrEmpty(capStr) && capStr != "0"))
                    {
                        int tier = WaterFeatureHelper.GetWaterIndex(item);
                        Color waterTint;
                        if (VividContainerColors && tier >= 0 && !item.IsTag("WINE_CONTAINER_TAG") && !HasNonWaterChemistryLiquids(item))
                        {
                            waterTint = GetTierColor(tier);
                        }
                        else
                        {
                            string hex = WaterHelper.GetLiquidContainerColor(item);
                            waterTint = !string.IsNullOrEmpty(hex) ? MetaHelper.HexToColor(hex, 1f) : ((tier >= 0) ? GetTierColor(tier) : new Color(0.45f, 0.80f, 1f, 1f));
                        }

                        string atlas = "Items/water_container" + sheetPage;
                        string fillName = isDropper ? (sp + "_blue") : (sp + "_blue_" + capStr);
                        Sprite fillSpr = GetNeutralContainerFillSprite(atlas, fillName);
                        if (fillSpr == null) fillSpr = LoadCachedAtlasSprite(atlas, fillName);
                        if (fillSpr != null)
                        {
                            int fw, fh;
                            Color[] fillPx = ReadSpritePixelsBottomUp(fillSpr, out fw, out fh);
                            if (fillPx != null && fw == w && fh == h)
                            {
                                for (int i = 0; i < comp.Length; i++)
                                {
                                    Color fp = fillPx[i];
                                    if (fp.a > 0.02f)
                                    {
                                        Color tinted = new Color(fp.r * waterTint.r, fp.g * waterTint.g, fp.b * waterTint.b, fp.a);
                                        comp[i] = AlphaBlendOver(comp[i], tinted);
                                    }
                                }
                            }
                        }

                        if (!isDropper)
                        {
                            Sprite hlSpr = LoadCachedAtlasSprite(atlas, sp + "_hl_" + capStr);
                            if (hlSpr != null)
                            {
                                int hw, hh;
                                Color[] hlPx = ReadSpritePixelsBottomUp(hlSpr, out hw, out hh);
                                if (hlPx != null && hw == w && hh == h)
                                {
                                    for (int i = 0; i < comp.Length; i++)
                                    {
                                        Color hp = hlPx[i];
                                        if (hp.a > 0.02f)
                                        {
                                            comp[i] = AlphaBlendOver(comp[i], new Color(hp.r, hp.g, hp.b, hp.a * 0.75f));
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

            int minX = w, maxX = -1, minY = h, maxY = -1;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (comp[y * w + x].a > 0.05f)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            if (maxX < minX || maxY < minY) return null;

            trimW = maxX - minX + 1;
            trimH = maxY - minY + 1;
            Color[] trimmed = new Color[trimW * trimH];
            for (int ty = 0; ty < trimH; ty++)
            {
                for (int tx = 0; tx < trimW; tx++)
                {
                    trimmed[ty * trimW + tx] = comp[(minY + ty) * w + (minX + tx)];
                }
            }
            return trimmed;
        }

        private static void DrawTileDot(Color[] px, int sz, int x0, int y0, Color dotColor)
        {
            Color outline = new Color(0.06f, 0.07f, 0.09f, 1f);
            for (int dy = -1; dy <= 3; dy++)
            {
                for (int dx = -1; dx <= 3; dx++)
                {
                    int x = x0 + dx;
                    int y = y0 + dy;
                    if (x <= 0 || x >= sz - 1 || y <= 0 || y >= sz - 1) continue;
                    if (dx >= 0 && dx < 3 && dy >= 0 && dy < 3)
                    {
                        px[y * sz + x] = (dy == 2 && dx == 0) ? Color.Lerp(dotColor, Color.white, 0.30f) : dotColor;
                    }
                    else
                    {
                        px[y * sz + x] = outline;
                    }
                }
            }
        }

        private static Color[] RenderContainerTileVariant(
            Color[] trimmedIcon,
            int trimW,
            int trimH,
            Color bgCol,
            Color borderCol,
            bool isSelected,
            int barWidthPx,
            Color barColor,
            bool hasTlDot,
            Color tlDotColor,
            bool hasTrDot,
            Color trDotColor)
        {
            int sz = CONTAINER_TILE_PX;
            Color[] px = new Color[sz * sz];
            Color innerGlow = new Color(0.18f, 0.44f, 0.58f, 1f);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    Color c = bgCol;
                    if (x == 0 || x == sz - 1 || y == 0 || y == sz - 1)
                    {
                        c = borderCol;
                    }
                    else if (isSelected && (x == 1 || x == sz - 2 || y == 1 || y == sz - 2))
                    {
                        c = Color.Lerp(bgCol, innerGlow, 0.55f);
                    }
                    px[y * sz + x] = c;
                }
            }

            // Centered 20x18 icon area (x: 4..23, y: 6..23) leaving room for 2px bottom water bar at y=2..3
            if (trimmedIcon != null && trimW > 0 && trimH > 0)
            {
                const int maxW = 20;
                const int maxH = 18;
                float scale = Mathf.Min(1f, Mathf.Min((float)maxW / (float)trimW, (float)maxH / (float)trimH));
                int dstW = Mathf.Max(1, Mathf.RoundToInt(trimW * scale));
                int dstH = Mathf.Max(1, Mathf.RoundToInt(trimH * scale));
                int offX = (sz - dstW) / 2;
                int offY = 5 + (maxH - dstH) / 2;

                for (int dy = 0; dy < dstH; dy++)
                {
                    float sy0 = (float)dy * (float)trimH / (float)dstH;
                    float sy1 = (float)(dy + 1) * (float)trimH / (float)dstH;
                    int iy0 = Mathf.Clamp(Mathf.FloorToInt(sy0), 0, trimH - 1);
                    int iy1 = Mathf.Clamp(Mathf.CeilToInt(sy1) - 1, iy0, trimH - 1);

                    for (int dx = 0; dx < dstW; dx++)
                    {
                        float sx0 = (float)dx * (float)trimW / (float)dstW;
                        float sx1 = (float)(dx + 1) * (float)trimW / (float)dstW;
                        int ix0 = Mathf.Clamp(Mathf.FloorToInt(sx0), 0, trimW - 1);
                        int ix1 = Mathf.Clamp(Mathf.CeilToInt(sx1) - 1, ix0, trimW - 1);

                        float sumR = 0f, sumG = 0f, sumB = 0f, sumA = 0f;
                        int count = 0;
                        for (int sy = iy0; sy <= iy1; sy++)
                        {
                            for (int sx = ix0; sx <= ix1; sx++)
                            {
                                Color sc = trimmedIcon[sy * trimW + sx];
                                sumR += sc.r * sc.a;
                                sumG += sc.g * sc.a;
                                sumB += sc.b * sc.a;
                                sumA += sc.a;
                                count++;
                            }
                        }
                        if (count > 0 && sumA > 0.02f)
                        {
                            float avgA = Mathf.Clamp01(sumA / (float)count);
                            Color outCol = new Color(sumR / sumA, sumG / sumA, sumB / sumA, Mathf.Clamp01(avgA * 1.15f));
                            int pxX = offX + dx;
                            int pxY = offY + dy;
                            if (pxX > 0 && pxX < sz - 1 && pxY > 0 && pxY < sz - 1)
                            {
                                px[pxY * sz + pxX] = AlphaBlendOver(px[pxY * sz + pxX], outCol);
                            }
                        }
                    }
                }
            }

            // 2px Bottom Water Level Gauge Bar (x = 3..24, y = 2..3 -> width 22px)
            Color trackCol = new Color(0.07f, 0.08f, 0.10f, 1f);
            for (int bx = 0; bx < 22; bx++)
            {
                int x = 3 + bx;
                Color c2 = (bx < barWidthPx) ? Color.Lerp(barColor, Color.black, 0.18f) : trackCol;
                Color c3 = (bx < barWidthPx) ? barColor : trackCol;
                px[2 * sz + x] = c2;
                px[3 * sz + x] = c3;
            }

            // Top-left mode badge (Tank Receive Tier or Pitcher Filter/Cloth Mode)
            if (hasTlDot)
            {
                DrawTileDot(px, sz, 3, sz - 6, tlDotColor);
            }
            // Top-right auto-refill badge
            if (hasTrDot)
            {
                DrawTileDot(px, sz, sz - 6, sz - 6, trDotColor);
            }

            return px;
        }

        private static ContainerTileSpriteSet GetOrCreateContainerTileSpriteSet(GameItem item, bool isSelected, out string outCacheKey)
        {
            if (item == null)
            {
                outCacheKey = "EMPTY";
                return GetEmptyContainerTileSpriteSet();
            }

            bool isTank = WaterTankHelper.IsTank(item);
            bool isPitcher = !isTank && IsFilterPitcherItem(item);
            bool useVivid = isTank ? VividTankColors : VividContainerColors;
            bool hasWater = !WaterHelper.IsEmpty(item) && WaterHelper.GetCurrentCapacityML(item) > 0;
            int curMl = hasWater ? WaterHelper.GetCurrentCapacityML(item) : 0;
            int capMl = Mathf.Max(1, WaterHelper.GetTotalCapacityML(item));
            int barPx = hasWater ? Mathf.Clamp(Mathf.CeilToInt((float)curMl * 22f / (float)capMl), 1, 22) : 0;
            int waterTier = hasWater ? WaterFeatureHelper.GetWaterIndex(item) : -1;
            Color barColor;
            if (!hasWater)
            {
                barColor = new Color(0.42f, 0.78f, 0.96f, 1f);
            }
            else if (useVivid && waterTier >= 0 && !item.IsTag("WINE_CONTAINER_TAG") && !HasNonWaterChemistryLiquids(item))
            {
                barColor = GetTierColor(waterTier);
            }
            else
            {
                string vanillaHex = WaterHelper.GetLiquidContainerColor(item);
                barColor = !string.IsNullOrEmpty(vanillaHex)
                    ? MetaHelper.HexToColor(vanillaHex, 1f)
                    : ((waterTier >= 0) ? GetVanillaTierColor(waterTier) : new Color(0.42f, 0.78f, 0.96f, 1f));
            }

            bool hasTlDot = false;
            Color tlColor = Color.clear;
            int modeKey = 0;
            if (isTank)
            {
                int rMode = GetTankReceiveMode(item);
                modeKey = rMode;
                int targetTier = TankModeToWaterIndex(rMode);
                if (targetTier >= 0)
                {
                    hasTlDot = true;
                    tlColor = VividTankColors ? GetTierColor(targetTier) : GetVanillaTierColor(targetTier);
                }
            }
            else if (isPitcher)
            {
                int pMode = GetPitcherReplaceMode(item);
                modeKey = 10 + pMode;
                if (pMode == PITCHER_REPLACE_FILTER)
                {
                    hasTlDot = true;
                    tlColor = new Color(0.22f, 0.95f, 0.55f, 1f);
                }
                else if (pMode == PITCHER_REPLACE_CLOTH)
                {
                    hasTlDot = true;
                    tlColor = new Color(1.00f, 0.72f, 0.30f, 1f);
                }
            }

            bool refillOn = IsContainerAutoRefillFaucetEnabled(item);
            bool skipUv = refillOn && IsContainerAutoRefillSkipUvEnabled(item);
            bool skipFilter = refillOn && IsContainerAutoRefillSkipFilterEnabled(item);
            Color trColor = (skipUv || skipFilter)
                ? new Color(1.00f, 0.84f, 0.32f, 1f)
                : new Color(0.18f, 0.90f, 1.00f, 1f);

            Sprite baseSpr = GetContainerBaseSprite(item);
            string sprName = (baseSpr != null) ? baseSpr.name : item.identifier;
            string capStep = isTank ? ((barPx + 1) / 2).ToString() : (hasWater ? SpriteHelper.MapCapacity(WaterHelper.GetCurrentCapacity(item)) : "0");
            string vividKey = (VividTankColors ? "T" : "t") + (VividContainerColors ? "C" : "c");
            string waterHex = hasWater ? (useVivid ? ("V" + waterTier) : ("N" + QuantizeLiquidColorCacheKey(WaterHelper.GetLiquidContainerColor(item)))) : "E";
            string cacheKey = sprName + "|" + item.spritePath + "|" + vividKey + "|" + capStep + "|" + waterHex + "|" + barPx + "|" + modeKey + "|" + (refillOn ? (skipUv ? "U" : "") + (skipFilter ? "F" : "R") : "0") + "|" + (isSelected ? "1" : "0");
            outCacheKey = cacheKey;

            ContainerTileSpriteSet cached;
            if (_containerTileCache.TryGetValue(cacheKey, out cached) && cached != null && cached.Normal != null)
            {
                return cached;
            }

            if (_containerTileCache.Count >= 512)
            {
                ClearContainerTileSpriteCache();
            }

            int trimW, trimH;
            Color[] trimmed = ComposeTrimmedContainerIcon(item, out trimW, out trimH);

            Color bgNormal = isSelected ? new Color(0.13f, 0.23f, 0.31f, 1f) : new Color(0.12f, 0.14f, 0.17f, 1f);
            Color bgHover = isSelected ? new Color(0.17f, 0.29f, 0.39f, 1f) : new Color(0.17f, 0.20f, 0.25f, 1f);
            Color bgPressed = isSelected ? new Color(0.10f, 0.18f, 0.25f, 1f) : new Color(0.09f, 0.11f, 0.14f, 1f);
            Color borderNormal = isSelected ? new Color(0.24f, 0.91f, 1.00f, 1f) : new Color(0.21f, 0.24f, 0.30f, 1f);
            Color borderHover = isSelected ? new Color(0.55f, 0.96f, 1.00f, 1f) : new Color(0.36f, 0.42f, 0.50f, 1f);

            ContainerTileSpriteSet built = new ContainerTileSpriteSet();
            built.Normal = CreateContainerTileFaceSprite(
                RenderContainerTileVariant(trimmed, trimW, trimH, bgNormal, borderNormal, isSelected, barPx, barColor, hasTlDot, tlColor, refillOn, trColor),
                built.Textures);
            built.Hover = CreateContainerTileFaceSprite(
                RenderContainerTileVariant(trimmed, trimW, trimH, bgHover, borderHover, isSelected, barPx, barColor, hasTlDot, tlColor, refillOn, trColor),
                built.Textures);
            built.Pressed = CreateContainerTileFaceSprite(
                RenderContainerTileVariant(trimmed, trimW, trimH, bgPressed, borderNormal, isSelected, barPx, barColor, hasTlDot, tlColor, refillOn, trColor),
                built.Textures);
            built.Disabled = built.Normal;

            _containerTileCache[cacheKey] = built;
            return built;
        }

        public static void FlushAllPendingEmptyRefills()
        {
            if (!IsStoreSceneReady() || _isLoadingGame || SaveManager.IsDecoding) return;
            List<GameItem> candidates = new List<GameItem>();
            if (_pendingEmptyRefillOnWindowClose.Count > 0)
            {
                candidates.AddRange(_pendingEmptyRefillOnWindowClose);
                _pendingEmptyRefillOnWindowClose.Clear();
            }
            for (int i = 0; i < _lastFilteredContainers.Count; i++)
            {
                GameItem it = _lastFilteredContainers[i];
                if (it != null && !candidates.Contains(it) && IsContainerAutoRefillFaucetEnabled(it) && WaterHelper.IsEmpty(it))
                {
                    candidates.Add(it);
                }
            }
            if (candidates.Count == 0) return;

            int filled = 0;
            BeginBatchWaterAudio();
            BeginDeferFaucetSync();
            try
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    GameItem item = candidates[i];
                    if (item == null || !IsLiveGameItem(item) || !IsContainerAutoRefillFaucetEnabled(item)) continue;
                    if (!WaterHelper.IsEmpty(item) || !GeneralHelper.IsItemOwned(item) || IsInTrash(item)) continue;
                    int before = WaterHelper.GetTotalVolume(item);
                    TryRefillContainerFromFaucet(item, true);
                    if (WaterHelper.GetTotalVolume(item) > before) filled++;
                }
            }
            finally
            {
                EndDeferFaucetSync();
                EndBatchWaterAudio();
            }
            if (filled > 0)
            {
                PlayGuaranteedRefillWaterSfx();
            }
        }

        private static string ResolveContainerLocationLabel(GameItem item)
        {
            if (item == null || item.parentInventory == null) return "";
            EmporiumEntry entry = EmporiumEntry.Instance;
            GameInventory inv = item.parentInventory;
            if (entry != null)
            {
                if (inv == entry.invElement) return L("loc_main_inv", "主物品欄");
                if (inv == entry.backInvinvElement) return L("loc_counter", "後櫃檯");
                if (inv == entry.showcaseElement) return L("loc_showcase", "展示櫃");
            }
            GameItem owner = GetDirectContainerOwnerItem(item);
            if (owner != null)
            {
                string nm = owner.GetDisplayName();
                if (!string.IsNullOrEmpty(nm)) return nm;
                return owner.identifier;
            }
            return L("loc_storage", "儲物區");
        }

        private static string GetPitcherReplaceModeShortLabel(int mode)
        {
            if (mode == PITCHER_REPLACE_FILTER) return L("pitcher_mode_filter", "自動換濾芯");
            if (mode == PITCHER_REPLACE_CLOTH) return L("pitcher_mode_cloth", "自動換濾布");
            return L("tier_off", "關閉");
        }

        public static void LocateContainerInStore(GameItem target)
        {
            if (target == null || !IsLiveGameItem(target) || !IsStoreSceneReady()) return;
            try
            {
                GameInventory directInv = target.parentInventory;
                if (directInv != null)
                {
                    List<GraphNodeStorage> visited = new List<GraphNodeStorage>(12);
                    visited.Add(directInv);
                    int idx = 0;
                    while (idx < visited.Count && visited.Count < 32)
                    {
                        GraphNodeStorage node = visited[idx++];
                        if (node == null) continue;

                        MachineryTabs tabs = node as MachineryTabs;
                        if (tabs != null)
                        {
                            for (int t = 0; t < 24; t++)
                            {
                                GameInventory tabInv = null;
                                try { tabInv = tabs.GetTabInventory(t); } catch { break; }
                                if (tabInv == null) continue;
                                if (tabInv == directInv)
                                {
                                    tabs.Select(t, true);
                                    break;
                                }
                            }
                        }

                        GameItem ancItem = node as GameItem;
                        if (ancItem != null && ancItem != target && ancItem.contentWindow != null)
                        {
                            PixelWindow ancWin = ancItem.contentWindow;
                            bool isInnate = StoreUIManager.Instance != null && StoreUIManager.Instance.IsInnateWindow(ancWin);
                            if (ancWin.canMove && !isInnate)
                            {
                                if (ancWin.IsVisible())
                                {
                                    ancWin.ToFront(true);
                                }
                                else
                                {
                                    ancWin.Show(Input.mousePosition, Vector2.zero, false);
                                    ancItem.RestoreContentWindowPosition();
                                    ancWin.FixBounds();
                                    ancWin.ToFront(true);
                                }
                            }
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
                        if (gi != null && gi.parent != null && !visited.Contains(gi.parent)) visited.Add(gi.parent);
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

                if (WaterTankHelper.IsTank(target))
                {
                    ConfigureVanillaWaterTank(target);
                }
                else if (IsEligibleForFaucetAutoRefillToggle(target))
                {
                    AttachWaterContainerConfigWindow(target);
                }

                // Clear any existing pouring/targeting selection so we do NOT trigger blue MayTarget highlights on all shop water containers!
                if (ItemSelectHandler.current != null)
                {
                    try { ItemSelectHandler.current.EndSelect(false); } catch { }
                }

                if (target.contentWindow != null)
                {
                    PixelWindow targetWin = target.contentWindow;
                    if (targetWin.IsVisible())
                    {
                        targetWin.ToFront(true);
                    }
                    else
                    {
                        targetWin.Show(Input.mousePosition, Vector2.zero, false);
                        target.RestoreContentWindowPosition();
                        RelayoutMachineryWindow(targetWin);
                        targetWin.ToFront(true);
                    }
                }
                AudioHelper.UIAudioClicked();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] LocateContainerInStore error: " + ex.Message);
            }
        }

        private static List<GameItem> CollectManagedWaterContainers(
            out int tankCount,
            out int pitcherCount,
            out int bottleCount,
            out int excludedCount)
        {
            tankCount = 0;
            pitcherCount = 0;
            bottleCount = 0;
            excludedCount = 0;
            List<GameItem> result = new List<GameItem>();
            if (!IsStoreSceneReady()) return result;

            PlayerStore store = PlayerStore.Instance;
            List<GameItem> all = (store != null) ? store.FindAllItem(true) : null;
            if (all == null || all.Count == 0) return result;

            HashSet<GameItem> seen = new HashSet<GameItem>();
            for (int i = 0; i < all.Count; i++)
            {
                GameItem it = all[i];
                if (it == null || !it.IsTag(WaterHelper.LIQUID_CONTAINER_TAG)) continue;
                if (!seen.Add(it)) continue;
                if (IsSalesJugItem(it)) continue;
                if (!IsItemOwnedActiveAndUnlocked(it)) continue;
                if (!IsEligibleForFaucetAutoRefillToggle(it)) continue;

                bool isTank = WaterTankHelper.IsTank(it);
                bool isPitcher = !isTank && IsFilterPitcherItem(it);
                bool insideMachine = !isTank && IsBottleInsideMachine(it);
                bool checkLiq = ShouldCheckLiquidContentsForAutomationEval(isPitcher, false) && !WaterHelper.IsEmpty(it);
                int reason = GetContainerExclusionReason(it, checkLiq);

                int cat = ClassifyContainerHubCategory(isTank, isPitcher, true, insideMachine, reason);
                if (cat < 0)
                {
                    if (!insideMachine && reason != EXCLUDE_NONE) excludedCount++;
                    continue;
                }

                if (cat == CONTAINER_HUB_TAB_TANK) tankCount++;
                else if (cat == CONTAINER_HUB_TAB_PITCHER) pitcherCount++;
                else bottleCount++;

                result.Add(it);
            }

            SortManagedContainersInPlace(result);
            return result;
        }

        private static void SortManagedContainersInPlace(List<GameItem> items)
        {
            if (items == null || items.Count <= 1) return;
            ContainerSortEntry[] entries = new ContainerSortEntry[items.Count];
            for (int i = 0; i < items.Count; i++)
            {
                GameItem it = items[i];
                ContainerSortEntry e = new ContainerSortEntry();
                e.Item = it;
                if (it != null)
                {
                    bool isTank = WaterTankHelper.IsTank(it);
                    bool isPitcher = !isTank && IsFilterPitcherItem(it);
                    e.Category = isTank ? 1 : (isPitcher ? 2 : 3);
                    if (isTank)
                    {
                        int tm = GetTankReceiveMode(it);
                        e.ModeActive = tm > 0;
                        e.ModeKey = tm;
                    }
                    else if (isPitcher)
                    {
                        e.ModeKey = GetPitcherReplaceMode(it);
                    }
                    e.TotalCapMl = WaterHelper.GetTotalCapacityML(it);
                    e.CurCapMl = WaterHelper.IsEmpty(it) ? 0 : WaterHelper.GetCurrentCapacityML(it);
                    e.UniqueId = it.uniqueId;
                }
                else
                {
                    e.Category = 99;
                }
                entries[i] = e;
            }

            Array.Sort(entries, delegate (ContainerSortEntry a, ContainerSortEntry b)
            {
                if (a.Category != b.Category) return a.Category.CompareTo(b.Category);
                if (a.Category == 1)
                {
                    if (a.ModeActive != b.ModeActive) return a.ModeActive ? -1 : 1;
                    if (a.ModeKey != b.ModeKey) return a.ModeKey.CompareTo(b.ModeKey);
                }
                else if (a.Category == 2)
                {
                    if (a.ModeKey != b.ModeKey) return b.ModeKey.CompareTo(a.ModeKey);
                }
                if (a.TotalCapMl != b.TotalCapMl) return b.TotalCapMl.CompareTo(a.TotalCapMl);
                if (a.CurCapMl != b.CurCapMl) return b.CurCapMl.CompareTo(a.CurCapMl);
                return a.UniqueId.CompareTo(b.UniqueId);
            });

            for (int i = 0; i < entries.Length; i++)
            {
                items[i] = entries[i].Item;
            }
        }

        private static List<GameItem> FilterContainersByActiveTab(List<GameItem> allManaged, int tab)
        {
            if (tab == CONTAINER_HUB_TAB_ALL) return allManaged;
            List<GameItem> filtered = new List<GameItem>();
            for (int i = 0; i < allManaged.Count; i++)
            {
                GameItem it = allManaged[i];
                int cat = WaterTankHelper.IsTank(it)
                    ? CONTAINER_HUB_TAB_TANK
                    : (IsFilterPitcherItem(it) ? CONTAINER_HUB_TAB_PITCHER : CONTAINER_HUB_TAB_BOTTLE);
                if (MatchesContainerHubTab(tab, cat))
                {
                    filtered.Add(it);
                }
            }
            return filtered;
        }

        private static List<GameItem> GetActiveSelectedContainers()
        {
            List<GameItem> res = new List<GameItem>();
            for (int i = 0; i < _lastFilteredContainers.Count; i++)
            {
                GameItem it = _lastFilteredContainers[i];
                if (it != null && IsLiveGameItem(it) && _selectedContainers.Contains(it))
                {
                    res.Add(it);
                }
            }
            return res;
        }

        private static void OnContainerTileLeftClicked(int cellIdx)
        {
            if (_containerHubGridCells == null || cellIdx < 0 || cellIdx >= _containerHubGridCells.Length) return;
            ContainerGridCellSlot slot = _containerHubGridCells[cellIdx];
            if (slot == null || slot.BoundItem == null || !IsLiveGameItem(slot.BoundItem)) return;

            GameItem clicked = slot.BoundItem;
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)
                || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);

            if (shift && _lastClickedContainer != null && _lastFilteredContainers.Contains(_lastClickedContainer))
            {
                int idxA = _lastFilteredContainers.IndexOf(_lastClickedContainer);
                int idxB = _lastFilteredContainers.IndexOf(clicked);
                if (idxA >= 0 && idxB >= 0)
                {
                    if (!ctrl) _selectedContainers.Clear();
                    int lo = Mathf.Min(idxA, idxB);
                    int hi = Mathf.Max(idxA, idxB);
                    for (int i = lo; i <= hi; i++)
                    {
                        _selectedContainers.Add(_lastFilteredContainers[i]);
                    }
                }
                else
                {
                    _selectedContainers.Clear();
                    _selectedContainers.Add(clicked);
                    _lastClickedContainer = clicked;
                }
            }
            else if (ctrl)
            {
                if (_selectedContainers.Contains(clicked))
                {
                    if (_selectedContainers.Count > 1) _selectedContainers.Remove(clicked);
                }
                else
                {
                    _selectedContainers.Add(clicked);
                }
                _lastClickedContainer = clicked;
            }
            else
            {
                _selectedContainers.Clear();
                _selectedContainers.Add(clicked);
                _lastClickedContainer = clicked;
            }

            RefreshContainerHubUI(false);
        }

        private static void WireContainerTilePointerEvents(MachineryButton btn, int cellIdx)
        {
            if (btn == null || btn.handler == null || btn.handler.rectTransform == null) return;
            if (btn.handler.rectTransform.childCount <= 0) return;
            Transform plateTf = btn.handler.rectTransform.GetChild(0);
            if (plateTf == null) return;
            TreeNodeRender plateNode = plateTf.GetComponent<TreeNodeRender>();
            if (plateNode == null) return;
            plateNode.InitEventHandler();
            if (plateNode.eventHandler == null) return;

            if (plateNode.eventHandler.mouseEnterFunc != null)
            {
                plateNode.eventHandler.mouseEnterFunc.Add(delegate (UnityEngine.EventSystems.PointerEventData evt)
                {
                    if (_hoveredContainerGridCellIdx != cellIdx)
                    {
                        _hoveredContainerGridCellIdx = cellIdx;
                        UpdateContainerHubInspectorReadout();
                    }
                    return false;
                });
            }

            if (plateNode.eventHandler.mouseExitFunc != null)
            {
                plateNode.eventHandler.mouseExitFunc.Add(delegate (UnityEngine.EventSystems.PointerEventData evt)
                {
                    if (_hoveredContainerGridCellIdx == cellIdx)
                    {
                        _hoveredContainerGridCellIdx = -1;
                        UpdateContainerHubInspectorReadout();
                    }
                    return false;
                });
            }

            if (plateNode.eventHandler.mouseClickFunc != null)
            {
                plateNode.eventHandler.mouseClickFunc.Add(delegate (UnityEngine.EventSystems.PointerEventData evt)
                {
                    if (evt != null && evt.button == UnityEngine.EventSystems.PointerEventData.InputButton.Right)
                    {
                        if (_containerHubGridCells != null && cellIdx >= 0 && cellIdx < _containerHubGridCells.Length)
                        {
                            GameItem bound = _containerHubGridCells[cellIdx].BoundItem;
                            if (bound != null)
                            {
                                LocateContainerInStore(bound);
                                return true;
                            }
                        }
                    }
                    return false;
                });
            }

            if (plateNode.eventHandler.mouseScrollFunc != null)
            {
                plateNode.eventHandler.mouseScrollFunc.Add(delegate (UnityEngine.EventSystems.PointerEventData evt)
                {
                    if (evt != null && Mathf.Abs(evt.scrollDelta.y) > 0.01f)
                    {
                        int deltaRow = (evt.scrollDelta.y > 0f) ? -1 : 1;
                        int nextRow = _containerGridRowOffset + deltaRow;
                        int totalRows = (_lastFilteredContainers.Count <= 0) ? 1 : ((_lastFilteredContainers.Count + CONTAINER_GRID_COLS - 1) / CONTAINER_GRID_COLS);
                        int maxOffset = Mathf.Max(0, totalRows - CONTAINER_GRID_ROWS);
                        nextRow = Mathf.Clamp(nextRow, 0, maxOffset);
                        if (nextRow != _containerGridRowOffset)
                        {
                            _containerGridRowOffset = nextRow;
                            RefreshContainerHubUI(false);
                        }
                        return true;
                    }
                    return false;
                });
            }
        }

        private static void ApplySelectedTanksReceiveMode(int mode)
        {
            List<GameItem> sel = GetActiveSelectedContainers();
            bool any = false;
            BeginDeferFaucetSync();
            try
            {
                for (int i = 0; i < sel.Count; i++)
                {
                    GameItem it = sel[i];
                    if (it != null && WaterTankHelper.IsTank(it))
                    {
                        SetTankReceiveMode(it, mode);
                        any = true;
                    }
                }
            }
            finally
            {
                EndDeferFaucetSync();
            }
            if (any)
            {
                SortManagedContainersInPlace(_lastAllManagedContainers);
                AudioHelper.UIAudioClicked();
            }
            RefreshContainerHubUI(false);
        }

        private static void ApplySelectedPitchersReplaceMode(int mode)
        {
            List<GameItem> sel = GetActiveSelectedContainers();
            bool any = false;
            BeginDeferFaucetSync();
            try
            {
                for (int i = 0; i < sel.Count; i++)
                {
                    GameItem it = sel[i];
                    if (it != null && !WaterTankHelper.IsTank(it) && IsFilterPitcherItem(it))
                    {
                        AttachWaterContainerConfigWindow(it);
                        SetPitcherReplaceMode(it, mode);
                        any = true;
                    }
                }
            }
            finally
            {
                EndDeferFaucetSync();
            }
            if (any)
            {
                SortManagedContainersInPlace(_lastAllManagedContainers);
                AudioHelper.UIAudioClicked();
            }
            RefreshContainerHubUI(false);
        }

        private static void ApplySelectedContainersAutoRefill(bool enableRefill)
        {
            List<GameItem> sel = GetActiveSelectedContainers();
            BeginDeferFaucetSync();
            try
            {
                for (int i = 0; i < sel.Count; i++)
                {
                    if (sel[i] != null)
                    {
                        SetContainerAutoRefillFaucet(sel[i], enableRefill, true);
                    }
                }
            }
            finally
            {
                EndDeferFaucetSync();
            }
            RefreshContainerHubUI(false);
        }

        private static void SetSelectedContainersSkipUv(bool skipUv)
        {
            List<GameItem> sel = GetActiveSelectedContainers();
            BeginDeferFaucetSync();
            try
            {
                for (int i = 0; i < sel.Count; i++)
                {
                    if (sel[i] != null && IsContainerAutoRefillFaucetEnabled(sel[i]))
                    {
                        SetContainerAutoRefillSkipUv(sel[i], skipUv);
                    }
                }
            }
            finally
            {
                EndDeferFaucetSync();
            }
            RefreshContainerHubUI(false);
        }

        private static void SetSelectedContainersSkipFilter(bool skipFilter)
        {
            List<GameItem> sel = GetActiveSelectedContainers();
            BeginDeferFaucetSync();
            try
            {
                for (int i = 0; i < sel.Count; i++)
                {
                    if (sel[i] != null && IsContainerAutoRefillFaucetEnabled(sel[i]))
                    {
                        SetContainerAutoRefillSkipFilter(sel[i], skipFilter);
                    }
                }
            }
            finally
            {
                EndDeferFaucetSync();
            }
            RefreshContainerHubUI(false);
        }

        private static void BatchFillSelectedContainersNow()
        {
            List<GameItem> sel = GetActiveSelectedContainers();
            if (sel.Count == 0)
            {
                AudioHelper.UIAudioClicked();
                return;
            }
            int filled = 0;
            BeginBatchWaterAudio();
            BeginDeferFaucetSync();
            try
            {
                for (int i = 0; i < sel.Count; i++)
                {
                    GameItem it = sel[i];
                    if (it == null) continue;
                    _pendingEmptyRefillOnWindowClose.Remove(it);
                    int before = WaterHelper.GetTotalVolume(it);
                    TryRefillContainerFromFaucet(it, false);
                    if (WaterHelper.GetTotalVolume(it) > before) filled++;
                }
            }
            finally
            {
                EndDeferFaucetSync();
                EndBatchWaterAudio();
            }
            if (filled > 0)
            {
                PlayGuaranteedRefillWaterSfx();
            }
            else
            {
                AudioHelper.UIAudioClicked();
            }
            RefreshContainerHubUI(false);
        }

        private static void BatchCollectSelectedTanksNow()
        {
            List<GameItem> sel = GetActiveSelectedContainers();
            int movedTanks = 0;
            BeginDeferFaucetSync();
            try
            {
                for (int i = 0; i < sel.Count; i++)
                {
                    GameItem it = sel[i];
                    if (it != null && WaterTankHelper.IsTank(it) && GetTankReceiveMode(it) > 0)
                    {
                        int before = WaterHelper.GetTotalVolume(it);
                        TryCollectIntoSingleTankNow(it);
                        if (WaterHelper.GetTotalVolume(it) > before) movedTanks++;
                    }
                }
            }
            finally
            {
                EndDeferFaucetSync();
            }
            if (movedTanks == 0) AudioHelper.UIAudioClicked();
            RefreshContainerHubUI(true);
        }

        private static PixelElement BuildFaucetContainerManagerTabPage()
        {
            ResetContainerHubTabRefs();

            // Panel 1: Compact Category Filter Bar + 5x4 Visual Sprite Tile Grid + Footer
            _chTabAllBtn = new MachineryButton("", delegate
            {
                _containerHubActiveTab = CONTAINER_HUB_TAB_ALL;
                _containerGridRowOffset = 0;
                AudioHelper.UIAudioClicked();
                RefreshContainerHubUI(false);
            }, 0, 0);

            _chTabTankBtn = new MachineryButton("", delegate
            {
                _containerHubActiveTab = CONTAINER_HUB_TAB_TANK;
                _containerGridRowOffset = 0;
                AudioHelper.UIAudioClicked();
                RefreshContainerHubUI(false);
            }, 0, 0);

            _chTabPitcherBtn = new MachineryButton("", delegate
            {
                _containerHubActiveTab = CONTAINER_HUB_TAB_PITCHER;
                _containerGridRowOffset = 0;
                AudioHelper.UIAudioClicked();
                RefreshContainerHubUI(false);
            }, 0, 0);

            _chTabBottleBtn = new MachineryButton("", delegate
            {
                _containerHubActiveTab = CONTAINER_HUB_TAB_BOTTLE;
                _containerGridRowOffset = 0;
                AudioHelper.UIAudioClicked();
                RefreshContainerHubUI(false);
            }, 0, 0);

            MachineryStack filterBar = MachineryStack.Horizontal(new PixelElement[]
            {
                _chTabAllBtn,
                _chTabTankBtn,
                _chTabPitcherBtn,
                _chTabBottleBtn
            });

            GridPixelElement tileGrid = new GridPixelElement(CONTAINER_GRID_COLS, CONTAINER_GRID_ROWS, false).SetSpacing(2, 2);
            _containerHubGridCells = new ContainerGridCellSlot[CONTAINER_HUB_PAGE_SIZE];
            ContainerTileSpriteSet emptySprites = GetEmptyContainerTileSpriteSet();

            for (int r = 0; r < CONTAINER_GRID_ROWS; r++)
            {
                for (int c = 0; c < CONTAINER_GRID_COLS; c++)
                {
                    int idx = r * CONTAINER_GRID_COLS + c;
                    ContainerGridCellSlot slot = new ContainerGridCellSlot();
                    MachineryButton btn = new MachineryButton(
                        "",
                        delegate { OnContainerTileLeftClicked(idx); },
                        CONTAINER_TILE_PX,
                        CONTAINER_TILE_PX
                    );
                    btn.SetFaceSprites(emptySprites.Normal, emptySprites.Hover, emptySprites.Pressed, emptySprites.Disabled);
                    btn.SetDisabled(true);
                    btn.SetDescription(null);
                    WireContainerTilePointerEvents(btn, idx);
                    slot.TileBtn = btn;
                    slot.LastSpriteKey = "EMPTY";
                    slot.LastDisabled = true;
                    _containerHubGridCells[idx] = slot;
                    tileGrid.AttachPos(btn, c, r);
                }
            }

            MachineryIntake gridFrame = new MachineryIntake(tileGrid, false, false);

            _chScrollUpBtn = new MachineryButton("▲", delegate
            {
                if (_containerGridRowOffset > 0)
                {
                    _containerGridRowOffset--;
                    AudioHelper.UIAudioClicked();
                    RefreshContainerHubUI(false);
                }
            }, 20, 0);

            _chGridSummaryText = new MachineryText("", MachineryStyle.TEXT_SIZE, TMPro.HorizontalAlignmentOptions.Center, false)
                .SetColor(new Color(0.76f, 0.88f, 1f, 1f));

            _chScrollDownBtn = new MachineryButton("▼", delegate
            {
                _containerGridRowOffset++;
                AudioHelper.UIAudioClicked();
                RefreshContainerHubUI(false);
            }, 20, 0);

            _chSelectAllBtn = new MachineryButton(L("btn_select_all", "全選"), delegate
            {
                if (_lastFilteredContainers.Count > 0)
                {
                    bool allAlready = true;
                    for (int i = 0; i < _lastFilteredContainers.Count; i++)
                    {
                        if (!_selectedContainers.Contains(_lastFilteredContainers[i]))
                        {
                            allAlready = false;
                            break;
                        }
                    }
                    _selectedContainers.Clear();
                    if (allAlready)
                    {
                        _selectedContainers.Add(_lastFilteredContainers[0]);
                        _lastClickedContainer = _lastFilteredContainers[0];
                    }
                    else
                    {
                        for (int i = 0; i < _lastFilteredContainers.Count; i++)
                        {
                            _selectedContainers.Add(_lastFilteredContainers[i]);
                        }
                        _lastClickedContainer = _lastFilteredContainers[0];
                    }
                }
                AudioHelper.UIAudioClicked();
                RefreshContainerHubUI(false);
            }, 0, 0).SetDescription(L("btn_select_all_desc", "一次全選目前分類的所有水容器以便批次設定"));

            MachineryStack footerRow = MachineryStack.Horizontal(new PixelElement[]
            {
                _chScrollUpBtn,
                _chGridSummaryText,
                _chScrollDownBtn,
                _chSelectAllBtn
            });

            MachineryStack leftStack = MachineryStack.Vertical(new PixelElement[]
            {
                filterBar,
                gridFrame,
                footerRow
            }).SetAlign(MachineryStack.Align.Center).SetMainAlign(MachineryStack.Align.Start);

            MachineryPanel leftPanel = MachineHelper.Panel(L("panel_container_grid", "店內水容器"), leftStack, "container_hub_grid", false);

            // Panel 2 (Contextual): Tank Receive Quality (native MachineryRadioList + Collect Now)
            List<string> tankTierLabels = new List<string>
            {
                L("tier_off", "關閉"),
                L("tier_pure", "純水"),
                L("tier_hq", "優質水"),
                L("tier_base", "基礎水"),
                L("tier_ghost", "幽靈水"),
                L("tier_rust", "鐵鏽水"),
                L("tier_gutter", "溝渠水")
            };
            _chTankRadioList = new MachineryRadioList(tankTierLabels, 0, delegate (int idx)
            {
                if (_isSyncingContainerHub) return;
                ApplySelectedTanksReceiveMode(idx);
            });
            _chTankRadioList.SetMainAlign(MachineryStack.Align.Start);
            _chInspCollectNowBtn = new MachineryButton(
                L("btn_collect_now", "立即蒐集"),
                delegate { BatchCollectSelectedTanksNow(); },
                0,
                0
            ).SetFillWidth(true);
            MachineryStack tankPanelStack = MachineryStack.Vertical(new PixelElement[]
            {
                _chTankRadioList,
                _chInspCollectNowBtn
            }).SetAlign(MachineryStack.Align.Start).SetMainAlign(MachineryStack.Align.Start);
            _chTankPanel = MachineHelper.Panel(L("panel_auto_receive", "自動接收品質"), tankPanelStack, "container_hub_tank_mode", false);

            // Panel 3 (Contextual): Pitcher Auto-Replace Mode (native MachineryRadioList)
            List<string> pitcherLabels = new List<string>
            {
                L("tier_off", "關閉"),
                L("pitcher_mode_filter", "自動換濾芯"),
                L("pitcher_mode_cloth", "自動換濾布")
            };
            _chPitcherRadioList = new MachineryRadioList(pitcherLabels, 0, delegate (int idx)
            {
                if (_isSyncingContainerHub) return;
                ApplySelectedPitchersReplaceMode(idx);
            });
            _chPitcherRadioList.SetMainAlign(MachineryStack.Align.Start);
            _chPitcherPanel = MachineHelper.Panel(L("panel_pitcher_auto_replace", "自動換濾材"), _chPitcherRadioList, "container_hub_pitcher_mode", false);

            // Panel 4: Selected / Hovered Info (direct TMP readout — zero per-frame OverlayHandler tooltip storm) + Native LED Auto-Refill Checkboxes + Actions
            _chSelTitleText = new MachineryText(" ", MachineryStyle.TEXT_SIZE, TMPro.HorizontalAlignmentOptions.Left, false)
                .SetMinHeight(10)
                .SetColor(new Color(0.92f, 0.96f, 1f, 1f));
            _chSelSubText = new MachineryText(" ", MachineryStyle.TEXT_SIZE, TMPro.HorizontalAlignmentOptions.Left, false)
                .SetMinHeight(10)
                .SetColor(new Color(0.70f, 0.82f, 0.94f, 1f));
            _chSelDetailText = new MachineryText(" ", MachineryStyle.TEXT_SIZE, TMPro.HorizontalAlignmentOptions.Left, false)
                .SetMinHeight(10)
                .SetColor(new Color(0.58f, 0.66f, 0.76f, 1f));

            _chSelTitleText.ResizePixels(CONTAINER_INSPECTOR_MIN_WIDTH, 10);
            _chSelSubText.ResizePixels(CONTAINER_INSPECTOR_MIN_WIDTH, 10);
            _chSelDetailText.ResizePixels(CONTAINER_INSPECTOR_MIN_WIDTH, 10);

            _chInspRefillToggle = new MachineryRadioButton(
                L("toggle_container_auto_refill", "空時自動補水"),
                false,
                delegate (bool isOn)
                {
                    if (_isSyncingContainerHub) return;
                    ApplySelectedContainersAutoRefill(isOn);
                }
            );

            _chInspSkipUvToggle = new MachineryRadioButton(
                L("toggle_container_skip_uv", "不照 UV"),
                false,
                delegate (bool isOn)
                {
                    if (_isSyncingContainerHub) return;
                    SetSelectedContainersSkipUv(isOn);
                }
            );

            _chInspSkipFilterToggle = new MachineryRadioButton(
                L("toggle_container_skip_filter", "不經過濾器"),
                false,
                delegate (bool isOn)
                {
                    if (_isSyncingContainerHub) return;
                    SetSelectedContainersSkipFilter(isOn);
                }
            );

            _chInspFillNowBtn = new MachineryButton(
                L("btn_fill_now_short", "立即補滿"),
                delegate { BatchFillSelectedContainersNow(); },
                0,
                0
            ).SetFillWidth(true);

            _chInspLocateBtn = new MachineryButton(
                L("btn_hub_locate", "定位"),
                delegate
                {
                    List<GameItem> sel = GetActiveSelectedContainers();
                    if (sel.Count > 0) LocateContainerInStore(sel[0]);
                },
                0,
                0
            ).SetFillWidth(true).SetDescription(L("btn_hub_locate_desc", "開啟並聚焦此容器所在的儲物區分頁並選取該容器"));

            MachineryStack rightStack = MachineryStack.Vertical(new PixelElement[]
            {
                _chSelTitleText,
                _chSelSubText,
                _chSelDetailText,
                _chInspRefillToggle,
                _chInspSkipUvToggle,
                _chInspSkipFilterToggle,
                _chInspFillNowBtn,
                _chInspLocateBtn
            }).SetAlign(MachineryStack.Align.Start).SetMainAlign(MachineryStack.Align.Start);

            MachineryPanel rightPanel = MachineHelper.Panel(L("panel_container_inspector", "所選設定"), rightStack, "container_hub_inspector", false);

            _containerHubTabRoot = new MachineryPanelRow(new MachineryPanel[]
            {
                leftPanel,
                _chTankPanel,
                _chPitcherPanel,
                rightPanel
            });
            return _containerHubTabRoot;
        }

        private static TMPro.TextMeshProUGUI ResolveMachineryTextTmp(MachineryText mt, ref TMPro.TextMeshProUGUI cached)
        {
            if (cached != null) return cached;
            if (mt == null || mt.handler == null || mt.handler.rectTransform == null) return null;
            if (mt.handler.rectTransform.childCount <= 0) return null;
            Transform tf = mt.handler.rectTransform.GetChild(0);
            if (tf == null) return null;
            cached = tf.GetComponent<TMPro.TextMeshProUGUI>();
            if (cached != null)
            {
                cached.enableWordWrapping = false;
                cached.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            }
            return cached;
        }

        private static void SetMachineryTextFast(
            MachineryText mt,
            ref TMPro.TextMeshProUGUI cachedTmp,
            ref string lastText,
            ref Color lastColor,
            string newText,
            Color newColor)
        {
            if (mt == null) return;
            string safe = string.IsNullOrEmpty(newText) ? " " : newText;
            TMPro.TextMeshProUGUI tmp = ResolveMachineryTextTmp(mt, ref cachedTmp);
            if (tmp != null)
            {
                if (lastText != safe)
                {
                    tmp.text = safe;
                    lastText = safe;
                }
                if (lastColor != newColor)
                {
                    tmp.color = newColor;
                    lastColor = newColor;
                }
            }
            else if (lastText != safe)
            {
                mt.SetText(safe).SetColor(newColor);
                lastText = safe;
                lastColor = newColor;
            }
        }

        private static string BuildSingleContainerDetailLine(GameItem it)
        {
            if (it == null) return L("hub_hint_short", "左鍵選取 · 右鍵定位");
            bool isTank = WaterTankHelper.IsTank(it);
            bool isPitcher = !isTank && IsFilterPitcherItem(it);
            bool refillOn = IsContainerAutoRefillFaucetEnabled(it);

            if (isTank)
            {
                int rMode = GetTankReceiveMode(it);
                int targetTier = TankModeToWaterIndex(rMode);
                string recvPart = L("tooltip_tank_target", "自動接收水質：") + (rMode > 0 ? GetTierLabel(targetTier) : L("tier_off", "關閉"));
                if (refillOn) return recvPart + " · " + L("panel_auto_refill_short", "自動補水");
                return recvPart;
            }
            if (isPitcher)
            {
                int pMode = GetPitcherReplaceMode(it);
                string repPart = L("tooltip_pitcher_auto_replace", "自動換濾材：") + GetPitcherReplaceModeShortLabel(pMode);
                if (refillOn) return repPart + " · " + L("panel_auto_refill_short", "自動補水");
                return repPart;
            }
            if (refillOn)
            {
                return BuildAutoRefillTooltipLine(it);
            }
            return L("hub_hint_short", "左鍵選取 · 右鍵定位");
        }

        private static void UpdateContainerHubInspectorReadout()
        {
            if (_chSelTitleText == null || _chSelSubText == null || _chSelDetailText == null) return;

            GameItem hoveredItem = null;
            int hoveredOneBasedIdx = -1;
            if (_hoveredContainerGridCellIdx >= 0 && _containerHubGridCells != null && _hoveredContainerGridCellIdx < _containerHubGridCells.Length)
            {
                ContainerGridCellSlot hSlot = _containerHubGridCells[_hoveredContainerGridCellIdx];
                if (hSlot != null && hSlot.BoundItem != null && IsLiveGameItem(hSlot.BoundItem))
                {
                    hoveredItem = hSlot.BoundItem;
                    hoveredOneBasedIdx = hSlot.FilteredIndex + 1;
                }
            }

            if (hoveredItem != null)
            {
                bool isAlsoSingleSelected = (_selectedContainers.Count == 1 && _selectedContainers.Contains(hoveredItem));
                string prefix = isAlsoSingleSelected ? "" : L("hub_preview_tag", "[預覽] ");
                string nm = hoveredItem.GetDisplayName();
                if (string.IsNullOrEmpty(nm)) nm = hoveredItem.identifier;
                string loc = ResolveContainerLocationLabel(hoveredItem);
                string titleStr = prefix + "#" + hoveredOneBasedIdx + " " + nm + (!string.IsNullOrEmpty(loc) ? (" (" + loc + ")") : "");
                Color titleCol = isAlsoSingleSelected ? new Color(0.92f, 0.96f, 1f, 1f) : new Color(0.56f, 0.93f, 1f, 1f);

                bool hasW = !WaterHelper.IsEmpty(hoveredItem) && WaterHelper.GetCurrentCapacityML(hoveredItem) > 0;
                int curMl = hasW ? WaterHelper.GetCurrentCapacityML(hoveredItem) : 0;
                int capMl = WaterHelper.GetTotalCapacityML(hoveredItem);
                string volTxt = (curMl / 1000f).ToString("0.#") + " / " + (capMl / 1000f).ToString("0.#") + " L";
                string subStr;
                Color subCol;
                if (!hasW)
                {
                    subStr = L("hub_status_empty", "空") + " · " + volTxt;
                    subCol = new Color(0.68f, 0.74f, 0.82f, 1f);
                }
                else
                {
                    int tier = WaterFeatureHelper.GetWaterIndex(hoveredItem);
                    subStr = GetTierLabel(tier) + " · " + volTxt;
                    subCol = (tier >= 0) ? GetTierColor(tier) : new Color(0.76f, 0.88f, 1f, 1f);
                }

                string detailStr = BuildSingleContainerDetailLine(hoveredItem);
                Color detailCol = IsContainerAutoRefillFaucetEnabled(hoveredItem)
                    ? new Color(0.45f, 0.88f, 0.98f, 1f)
                    : new Color(0.62f, 0.70f, 0.80f, 1f);

                SetMachineryTextFast(_chSelTitleText, ref _chSelTitleTmp, ref _lastSelTitleStr, ref _lastSelTitleCol, titleStr, titleCol);
                SetMachineryTextFast(_chSelSubText, ref _chSelSubTmp, ref _lastSelSubStr, ref _lastSelSubCol, subStr, subCol);
                SetMachineryTextFast(_chSelDetailText, ref _chSelDetailTmp, ref _lastSelDetailStr, ref _lastSelDetailCol, detailStr, detailCol);
                return;
            }

            List<GameItem> sel = GetActiveSelectedContainers();
            if (sel.Count == 0)
            {
                SetMachineryTextFast(_chSelTitleText, ref _chSelTitleTmp, ref _lastSelTitleStr, ref _lastSelTitleCol,
                    L("hub_no_container_title", "尚無可用水容器"), new Color(0.92f, 0.96f, 1f, 1f));
                SetMachineryTextFast(_chSelSubText, ref _chSelSubTmp, ref _lastSelSubStr, ref _lastSelSubCol,
                    L("hub_no_container_sub", "固定或化學容器已自動保護排除"), new Color(0.68f, 0.74f, 0.82f, 1f));
                SetMachineryTextFast(_chSelDetailText, ref _chSelDetailTmp, ref _lastSelDetailStr, ref _lastSelDetailCol,
                    " ", new Color(0.58f, 0.66f, 0.76f, 1f));
            }
            else if (sel.Count == 1)
            {
                GameItem one = sel[0];
                int oneIdx = _lastFilteredContainers.IndexOf(one);
                string idxPrefix = (oneIdx >= 0) ? ("#" + (oneIdx + 1) + " ") : "";
                string nm = one.GetDisplayName();
                if (string.IsNullOrEmpty(nm)) nm = one.identifier;
                string loc = ResolveContainerLocationLabel(one);
                string titleStr = idxPrefix + nm + (!string.IsNullOrEmpty(loc) ? (" (" + loc + ")") : "");

                bool hasW = !WaterHelper.IsEmpty(one) && WaterHelper.GetCurrentCapacityML(one) > 0;
                int curMl = hasW ? WaterHelper.GetCurrentCapacityML(one) : 0;
                int capMl = WaterHelper.GetTotalCapacityML(one);
                string volTxt = (curMl / 1000f).ToString("0.#") + " / " + (capMl / 1000f).ToString("0.#") + " L";
                string subStr;
                Color subCol;
                if (!hasW)
                {
                    subStr = L("hub_status_empty", "空") + " · " + volTxt;
                    subCol = new Color(0.68f, 0.74f, 0.82f, 1f);
                }
                else
                {
                    int tier = WaterFeatureHelper.GetWaterIndex(one);
                    subStr = GetTierLabel(tier) + " · " + volTxt;
                    subCol = (tier >= 0) ? GetTierColor(tier) : new Color(0.76f, 0.88f, 1f, 1f);
                }

                string detailStr = BuildSingleContainerDetailLine(one);
                Color detailCol = IsContainerAutoRefillFaucetEnabled(one)
                    ? new Color(0.45f, 0.88f, 0.98f, 1f)
                    : new Color(0.62f, 0.70f, 0.80f, 1f);

                SetMachineryTextFast(_chSelTitleText, ref _chSelTitleTmp, ref _lastSelTitleStr, ref _lastSelTitleCol, titleStr, new Color(0.92f, 0.96f, 1f, 1f));
                SetMachineryTextFast(_chSelSubText, ref _chSelSubTmp, ref _lastSelSubStr, ref _lastSelSubCol, subStr, subCol);
                SetMachineryTextFast(_chSelDetailText, ref _chSelDetailTmp, ref _lastSelDetailStr, ref _lastSelDetailCol, detailStr, detailCol);
            }
            else
            {
                long totalCurMl = 0L;
                long totalCapMl = 0L;
                for (int i = 0; i < sel.Count; i++)
                {
                    GameItem it = sel[i];
                    if (!WaterHelper.IsEmpty(it))
                    {
                        int ml = WaterHelper.GetCurrentCapacityML(it);
                        if (ml > 0) totalCurMl += ml;
                    }
                    totalCapMl += WaterHelper.GetTotalCapacityML(it);
                }
                string titleStr = L("hub_multi_selected_prefix", "已選取 ") + sel.Count + L("hub_multi_selected_suffix", " 個容器");
                string sumVol = L("hub_total_water_prefix", "合計 ") + (totalCurMl / 1000f).ToString("0.#") + " / " + (totalCapMl / 1000f).ToString("0.#") + " L";
                SetMachineryTextFast(_chSelTitleText, ref _chSelTitleTmp, ref _lastSelTitleStr, ref _lastSelTitleCol,
                    titleStr, new Color(0.92f, 0.96f, 1f, 1f));
                SetMachineryTextFast(_chSelSubText, ref _chSelSubTmp, ref _lastSelSubStr, ref _lastSelSubCol,
                    sumVol, new Color(0.76f, 0.88f, 1f, 1f));
                SetMachineryTextFast(_chSelDetailText, ref _chSelDetailTmp, ref _lastSelDetailStr, ref _lastSelDetailCol,
                    L("hub_hint_short", "左鍵選取 · 右鍵定位"), new Color(0.58f, 0.66f, 0.76f, 1f));
            }
        }

        public static void RefreshContainerHubIfVisible()
        {
            if (_deferFaucetSyncDepth > 0 || _isSyncingContainerHub || _faucetContentWindow == null) return;
            try
            {
                if (_faucetContentWindow.IsVisible() && _faucetActiveTabIndex == FAUCET_TAB_CONTAINERS)
                {
                    _containerHubDirty = true;
                    EnsureMaintenanceHost().ScheduleContainerHubRefresh(CONTAINER_HUB_REFRESH_DEBOUNCE_SEC);
                }
            }
            catch
            {
            }
        }

        public static void ExecutePendingContainerHubRefresh()
        {
            if (!_containerHubDirty) return;
            _containerHubDirty = false;
            if (_deferFaucetSyncDepth > 0 || _isSyncingContainerHub || _faucetContentWindow == null) return;
            try
            {
                if (_faucetContentWindow.IsVisible() && _faucetActiveTabIndex == FAUCET_TAB_CONTAINERS)
                {
                    RefreshContainerHubUI(true);
                }
            }
            catch
            {
            }
        }

        public static void RefreshContainerHubUI()
        {
            RefreshContainerHubUI(true);
        }

        public static void RefreshContainerHubUI(bool rescanStore)
        {
            if (_isSyncingContainerHub || _containerHubTabRoot == null || _containerHubGridCells == null || !IsStoreSceneReady())
                return;

            _isSyncingContainerHub = true;
            _containerHubDirty = false;
            try
            {
                if (!rescanStore)
                {
                    if (_lastAllManagedContainers.Count == 0)
                    {
                        rescanStore = true;
                    }
                    else
                    {
                        for (int i = 0; i < _lastAllManagedContainers.Count; i++)
                        {
                            if (!IsLiveGameItem(_lastAllManagedContainers[i]))
                            {
                                rescanStore = true;
                                break;
                            }
                        }
                    }
                }

                int tankCount, pitcherCount, bottleCount, excludedCount;
                List<GameItem> allManaged;
                if (rescanStore)
                {
                    allManaged = CollectManagedWaterContainers(out tankCount, out pitcherCount, out bottleCount, out excludedCount);
                    _lastAllManagedContainers.Clear();
                    _lastAllManagedContainers.AddRange(allManaged);
                    _lastManagedTankCount = tankCount;
                    _lastManagedPitcherCount = pitcherCount;
                    _lastManagedBottleCount = bottleCount;
                    _lastManagedExcludedCount = excludedCount;
                }
                else
                {
                    allManaged = _lastAllManagedContainers;
                    tankCount = _lastManagedTankCount;
                    pitcherCount = _lastManagedPitcherCount;
                    bottleCount = _lastManagedBottleCount;
                    excludedCount = _lastManagedExcludedCount;
                }

                List<GameItem> filtered = FilterContainersByActiveTab(allManaged, _containerHubActiveTab);

                _lastFilteredContainers.Clear();
                _lastFilteredContainers.AddRange(filtered);

                // Prune stale selections not in current filtered view, and auto-select first item if none selected
                HashSet<GameItem> validSet = new HashSet<GameItem>(filtered);
                List<GameItem> toRemove = null;
                foreach (GameItem s in _selectedContainers)
                {
                    if (!validSet.Contains(s))
                    {
                        if (toRemove == null) toRemove = new List<GameItem>();
                        toRemove.Add(s);
                    }
                }
                if (toRemove != null)
                {
                    for (int i = 0; i < toRemove.Count; i++) _selectedContainers.Remove(toRemove[i]);
                }
                if (_selectedContainers.Count == 0 && filtered.Count > 0)
                {
                    _selectedContainers.Add(filtered[0]);
                    _lastClickedContainer = filtered[0];
                }

                bool layoutChanged = _needsContainerHubRelayout;

                if (_chTabAllBtn != null)
                {
                    string txt = (_containerHubActiveTab == CONTAINER_HUB_TAB_ALL ? "*" : "") + L("hub_tab_all", "全部") + " " + allManaged.Count;
                    if (_lastTabAllText != txt) { _chTabAllBtn.SetText(txt); _lastTabAllText = txt; layoutChanged = true; }
                }
                if (_chTabTankBtn != null)
                {
                    string txt = (_containerHubActiveTab == CONTAINER_HUB_TAB_TANK ? "*" : "") + L("hub_filter_tanks_short", "儲水罐") + " " + tankCount;
                    if (_lastTabTankText != txt) { _chTabTankBtn.SetText(txt); _lastTabTankText = txt; layoutChanged = true; }
                }
                if (_chTabPitcherBtn != null)
                {
                    string txt = (_containerHubActiveTab == CONTAINER_HUB_TAB_PITCHER ? "*" : "") + L("hub_tab_pitchers", "濾水壺") + " " + pitcherCount;
                    if (_lastTabPitcherText != txt) { _chTabPitcherBtn.SetText(txt); _lastTabPitcherText = txt; layoutChanged = true; }
                }
                if (_chTabBottleBtn != null)
                {
                    string txt = (_containerHubActiveTab == CONTAINER_HUB_TAB_BOTTLE ? "*" : "") + L("hub_filter_bottles_short", "水瓶") + " " + bottleCount;
                    if (_lastTabBottleText != txt) { _chTabBottleBtn.SetText(txt); _lastTabBottleText = txt; layoutChanged = true; }
                }
                if (_chSelectAllBtn != null)
                {
                    bool allSel = filtered.Count > 1 && _selectedContainers.Count >= filtered.Count;
                    string selTxt = allSel ? L("btn_select_first", "單選") : L("btn_select_all", "全選");
                    if (_lastSelectAllText != selTxt) { _chSelectAllBtn.SetText(selTxt); _lastSelectAllText = selTxt; layoutChanged = true; }
                    int disInt = (filtered.Count == 0) ? 1 : 0;
                    if (_lastSelectAllDisabled != disInt) { _chSelectAllBtn.SetDisabled(filtered.Count == 0); _lastSelectAllDisabled = disInt; }
                }

                int totalRows = (filtered.Count <= 0) ? 1 : ((filtered.Count + CONTAINER_GRID_COLS - 1) / CONTAINER_GRID_COLS);
                int maxOffset = Mathf.Max(0, totalRows - CONTAINER_GRID_ROWS);
                if (_containerGridRowOffset > maxOffset) _containerGridRowOffset = maxOffset;
                if (_containerGridRowOffset < 0) _containerGridRowOffset = 0;

                int startIdx = _containerGridRowOffset * CONTAINER_GRID_COLS;
                ContainerTileSpriteSet emptySprites = GetEmptyContainerTileSpriteSet();

                for (int i = 0; i < CONTAINER_HUB_PAGE_SIZE; i++)
                {
                    ContainerGridCellSlot slot = _containerHubGridCells[i];
                    int itemIdx = startIdx + i;
                    if (itemIdx >= filtered.Count)
                    {
                        slot.BoundItem = null;
                        slot.FilteredIndex = -1;
                        if (slot.LastSpriteKey != "EMPTY")
                        {
                            slot.TileBtn.SetFaceSprites(emptySprites.Normal, emptySprites.Hover, emptySprites.Pressed, emptySprites.Disabled);
                            slot.LastSpriteKey = "EMPTY";
                        }
                        if (!slot.LastDisabled)
                        {
                            slot.TileBtn.SetDisabled(true);
                            slot.LastDisabled = true;
                        }
                        continue;
                    }

                    GameItem it = filtered[itemIdx];
                    bool isSel = _selectedContainers.Contains(it);
                    slot.BoundItem = it;
                    slot.FilteredIndex = itemIdx;

                    string spriteKey;
                    ContainerTileSpriteSet sprites = GetOrCreateContainerTileSpriteSet(it, isSel, out spriteKey);
                    if (slot.LastDisabled)
                    {
                        slot.TileBtn.SetDisabled(false);
                        slot.LastDisabled = false;
                    }
                    if (slot.LastSpriteKey != spriteKey)
                    {
                        slot.TileBtn.SetFaceSprites(sprites.Normal, sprites.Hover, sprites.Pressed, sprites.Disabled);
                        slot.LastSpriteKey = spriteKey;
                    }
                }

                if (_chScrollUpBtn != null)
                {
                    int upDis = (_containerGridRowOffset <= 0) ? 1 : 0;
                    if (_lastScrollUpDisabled != upDis) { _chScrollUpBtn.SetDisabled(_containerGridRowOffset <= 0); _lastScrollUpDisabled = upDis; }
                }
                if (_chScrollDownBtn != null)
                {
                    int dnDis = (_containerGridRowOffset >= maxOffset) ? 1 : 0;
                    if (_lastScrollDownDisabled != dnDis) { _chScrollDownBtn.SetDisabled(_containerGridRowOffset >= maxOffset); _lastScrollDownDisabled = dnDis; }
                }
                if (_chGridSummaryText != null)
                {
                    int shownEnd = Mathf.Min(filtered.Count, startIdx + CONTAINER_HUB_PAGE_SIZE);
                    string rangePart = (filtered.Count <= 0)
                        ? "0 / 0"
                        : ((startIdx + 1) + "-" + shownEnd + " / " + filtered.Count);
                    string exclPart = (excludedCount > 0)
                        ? (" (" + L("hub_excluded_short", "排除 ") + excludedCount + ")")
                        : "";
                    string summaryStr = rangePart + exclPart;
                    if (_lastGridSummaryText != summaryStr)
                    {
                        _chGridSummaryText.SetText(summaryStr);
                        _lastGridSummaryText = summaryStr;
                        layoutChanged = true;
                    }
                }

                // Update Right Inspector Panel controls based on current selection
                List<GameItem> sel = GetActiveSelectedContainers();
                int selTanks = 0, selPitchers = 0, selBottles = 0;
                int sharedTankMode = -2;
                int sharedPitcherMode = -2;
                int refillOnCount = 0;
                int skipUvCount = 0;
                int skipFilterCount = 0;

                for (int i = 0; i < sel.Count; i++)
                {
                    GameItem it = sel[i];
                    if (WaterTankHelper.IsTank(it))
                    {
                        selTanks++;
                        int tm = GetTankReceiveMode(it);
                        if (sharedTankMode == -2) sharedTankMode = tm;
                        else if (sharedTankMode != tm) sharedTankMode = -1;
                    }
                    else if (IsFilterPitcherItem(it))
                    {
                        selPitchers++;
                        int pm = GetPitcherReplaceMode(it);
                        if (sharedPitcherMode == -2) sharedPitcherMode = pm;
                        else if (sharedPitcherMode != pm) sharedPitcherMode = -1;
                    }
                    else
                    {
                        selBottles++;
                    }

                    if (IsContainerAutoRefillFaucetEnabled(it))
                    {
                        refillOnCount++;
                        if (IsContainerAutoRefillSkipUvEnabled(it)) skipUvCount++;
                        if (IsContainerAutoRefillSkipFilterEnabled(it)) skipFilterCount++;
                    }
                }

                // Contextual Tank Panel (native MachineryRadioList + Collect Now)
                bool wantTankHidden = (selTanks == 0);
                if (_chTankPanel != null && _chTankPanel.isHidden != wantTankHidden)
                {
                    _chTankPanel.SetHidden(wantTankHidden);
                    layoutChanged = true;
                }
                if (selTanks > 0 && _chTankRadioList != null)
                {
                    if (sharedTankMode >= 0 && sharedTankMode < 7)
                    {
                        if (_chTankRadioList.selected != sharedTankMode)
                        {
                            _chTankRadioList.Select(sharedTankMode, false);
                        }
                    }
                    else
                    {
                        for (int m = 0; m < 7; m++)
                        {
                            MachineryRadioButton rb = _chTankRadioList.Get(m);
                            if (rb != null && rb.isOn) rb.SetOn(false, false);
                        }
                    }
                }

                // Contextual Pitcher Panel (native MachineryRadioList)
                bool wantPitcherHidden = (selPitchers == 0);
                if (_chPitcherPanel != null && _chPitcherPanel.isHidden != wantPitcherHidden)
                {
                    _chPitcherPanel.SetHidden(wantPitcherHidden);
                    layoutChanged = true;
                }
                if (selPitchers > 0 && _chPitcherRadioList != null)
                {
                    if (sharedPitcherMode >= 0 && sharedPitcherMode < 3)
                    {
                        if (_chPitcherRadioList.selected != sharedPitcherMode)
                        {
                            _chPitcherRadioList.Select(sharedPitcherMode, false);
                        }
                    }
                    else
                    {
                        for (int pm = 0; pm < 3; pm++)
                        {
                            MachineryRadioButton rb = _chPitcherRadioList.Get(pm);
                            if (rb != null && rb.isOn) rb.SetOn(false, false);
                        }
                    }
                }

                // Native LED Auto-Refill Checkboxes (always visible when selected; sub-options greyed out when Auto-Refill is OFF)
                bool hasSel = sel.Count > 0;
                bool anyRefillOn = refillOnCount > 0;
                bool allRefillOn = hasSel && refillOnCount == sel.Count;
                if (_chInspRefillToggle != null)
                {
                    if (_chInspRefillToggle.isHidden != !hasSel) { _chInspRefillToggle.SetHidden(!hasSel); layoutChanged = true; }
                    if (_chInspRefillToggle.isOn != allRefillOn) _chInspRefillToggle.SetOn(allRefillOn, false);
                }
                if (_chInspSkipUvToggle != null)
                {
                    if (_chInspSkipUvToggle.isHidden != !hasSel) { _chInspSkipUvToggle.SetHidden(!hasSel); layoutChanged = true; }
                    if (_chInspSkipUvToggle.isDisabled != !anyRefillOn) _chInspSkipUvToggle.SetDisabled(!anyRefillOn);
                    bool wantUvOn = anyRefillOn && skipUvCount == refillOnCount;
                    if (_chInspSkipUvToggle.isOn != wantUvOn) _chInspSkipUvToggle.SetOn(wantUvOn, false);
                }
                if (_chInspSkipFilterToggle != null)
                {
                    if (_chInspSkipFilterToggle.isHidden != !hasSel) { _chInspSkipFilterToggle.SetHidden(!hasSel); layoutChanged = true; }
                    if (_chInspSkipFilterToggle.isDisabled != !anyRefillOn) _chInspSkipFilterToggle.SetDisabled(!anyRefillOn);
                    bool wantFlOn = anyRefillOn && skipFilterCount == refillOnCount;
                    if (_chInspSkipFilterToggle.isOn != wantFlOn) _chInspSkipFilterToggle.SetOn(wantFlOn, false);
                }

                // Action buttons
                if (_chInspFillNowBtn != null)
                {
                    bool wantHideFill = (sel.Count == 0);
                    if (_chInspFillNowBtn.isHidden != wantHideFill) { _chInspFillNowBtn.SetHidden(wantHideFill); layoutChanged = true; }
                }
                if (_chInspLocateBtn != null)
                {
                    bool wantHideLocate = (sel.Count != 1);
                    if (_chInspLocateBtn.isHidden != wantHideLocate) { _chInspLocateBtn.SetHidden(wantHideLocate); layoutChanged = true; }
                }

                if (layoutChanged)
                {
                    _needsContainerHubRelayout = false;
                    TMPro.TextMeshProUGUI t1 = ResolveMachineryTextTmp(_chSelTitleText, ref _chSelTitleTmp);
                    TMPro.TextMeshProUGUI t2 = ResolveMachineryTextTmp(_chSelSubText, ref _chSelSubTmp);
                    TMPro.TextMeshProUGUI t3 = ResolveMachineryTextTmp(_chSelDetailText, ref _chSelDetailTmp);
                    if (t1 != null) t1.text = " ";
                    if (t2 != null) t2.text = " ";
                    if (t3 != null) t3.text = " ";
                    _chSelTitleText.ResizePixels(CONTAINER_INSPECTOR_MIN_WIDTH, 10);
                    _chSelSubText.ResizePixels(CONTAINER_INSPECTOR_MIN_WIDTH, 10);
                    _chSelDetailText.ResizePixels(CONTAINER_INSPECTOR_MIN_WIDTH, 10);
                    _lastSelTitleStr = null;
                    _lastSelSubStr = null;
                    _lastSelDetailStr = null;

                    if (_faucetContentWindow != null && _faucetContentWindow.childElement == _containerHubTabRoot)
                    {
                        RelayoutMachineryWindow(_faucetContentWindow);
                    }
                    else
                    {
                        _containerHubTabRoot.Validate();
                    }
                }

                UpdateContainerHubInspectorReadout();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AllInOneWaterSystem] RefreshContainerHubUI error: " + ex.Message);
            }
            finally
            {
                _isSyncingContainerHub = false;
            }
        }

        public static void OpenContainerHubWindow()
        {
            OpenFaucetAtTab(FAUCET_TAB_CONTAINERS);
        }

        public static void ToggleContainerHubWindow()
        {
            ToggleFaucetAtTab(FAUCET_TAB_CONTAINERS);
        }

        public static bool CanAcceptHubHotkeyInput()
        {
            if (!Enabled || !IsStoreSceneReady()) return false;
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store == null || store.storeState == PlayerStore.StoreState.CLOSED) return false;

                MapUIManager map = MapUIManager.Instance;
                if (map != null && map.isOutside) return false;

                InspectionUIManager insp = InspectionUIManager.Instance;
                if (insp != null && insp.isEditingAppraisalField) return false;

                UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
                if (es != null && es.currentSelectedGameObject != null)
                {
                    GameObject sel = es.currentSelectedGameObject;
                    if (sel.GetComponent<TMPro.TMP_InputField>() != null || sel.GetComponent<InputField>() != null)
                    {
                        return false;
                    }
                }
                return true;
            }
            catch
            {
                return false;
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
                        else if (item.identifier == "ras" || item.IsTag("RAS_TAG"))
                        {
                            ConfigureRasMachine(item);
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
                            if (IsFilterPitcherItem(item))
                            {
                                HookWaterPitcherSlotOnCreate(item);
                            }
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
                    else if (it.identifier == "ras" || it.IsTag("RAS_TAG"))
                    {
                        ConfigureRasMachine(it);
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
                    if (IsFilterPitcherItem(item))
                    {
                        int pMode = GetPitcherReplaceMode(item);
                        if (pMode > PITCHER_REPLACE_OFF)
                        {
                            builder.AddLine("<color=#7CE8FF>" + L("tooltip_pitcher_auto_replace", "自動換濾材：") + GetPitcherReplaceModeShortLabel(pMode) + "</color>");
                        }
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

    [HarmonyPatch(typeof(AmenitiesItemDirectory), "WaterPitcher")]
    public static class Patch_AmenitiesItemDirectory_WaterPitcher
    {
        public static void Postfix(GameItem __result)
        {
            ModEntry.HookWaterPitcherSlotOnCreate(__result);
        }
    }

    [HarmonyPatch(typeof(SaveManager), "EncodeNode")]
    public static class Patch_SaveManager_EncodeNode
    {
        public static void Postfix(GameItem firstNode, SaveItemNode __result)
        {
            if (firstNode != null && firstNode.identifier == "water_pitcher")
            {
                ModEntry.NormalizePitcherSaveNodeOnEncode(__result);
            }
        }
    }

    [HarmonyPatch(typeof(SaveManager), "DecodeNodes")]
    public static class Patch_SaveManager_DecodeNodes
    {
        public static void Prefix(List<SaveItemNode> savedItems)
        {
            int healed = ModEntry.HealLegacyPitcherSaveNodes(savedItems);
            if (healed > 0)
            {
                Debug.Log("[AllInOneWaterSystem] Rescued " + healed + " filter(s)/cloth(s) from legacy v0.9.14 water_pitcher Inv ID 2 -> 1.");
            }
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

    [HarmonyPatch(typeof(MachineRAS), "CreateRAS")]
    public static class Patch_MachineRAS_CreateRAS
    {
        public static void Postfix(GameItem __result)
        {
            ModEntry.ConfigureRasMachine(__result);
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

            if (sourceContainer != null && ModEntry.IsFilterPitcherItem(sourceContainer))
            {
                ModEntry.ApplyPitcherMultiPassFiltration(sourceContainer);
            }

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
                if (targetContainer != null && ModEntry.IsFilterPitcherItem(targetContainer))
                {
                    ModEntry.ApplyPitcherMultiPassFiltration(targetContainer);
                }
                if (sourceContainer != null && ModEntry.IsFilterPitcherItem(sourceContainer))
                {
                    ModEntry.MaintainSinglePitcherFilter(sourceContainer);
                }
                ModEntry.TryRefillSourceFromFaucet(sourceContainer, targetContainer);
            }

            ModEntry.RefreshContainerHubIfVisible();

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
            if (!ModEntry.IsLoadingGame && !SaveManager.IsDecoding && !ModEntry.IsInternalTransfer)
            {
                if (ModEntry.IsContainerAutoRefillFaucetEnabled(target) && WaterHelper.IsEmpty(target))
                {
                    ModEntry.TryRefillContainerFromFaucet(target);
                }
                ModEntry.RefreshContainerHubIfVisible();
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
            if (__instance == null) return;
            if (ModEntry.IsOwnFaucetWindow(__instance))
            {
                ModEntry.FlushAllPendingEmptyRefills();
                return;
            }
            if (__instance.parentItems == null) return;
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
            else if (item.identifier == "ras" || item.IsTag("RAS_TAG"))
            {
                ModEntry.ConfigureRasMachine(item);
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

    [HarmonyPatch(typeof(PlayerStore), "HandleJanitorial")]
    public static class Patch_PlayerStore_HandleJanitorial
    {
        public static void Prefix(PlayerStore __instance, ref bool __state)
        {
            __state = ModEntry.TryStageNightlyDepletedWaterFilterBarter(__instance);
        }

        public static void Postfix(PlayerStore __instance, bool __state)
        {
            if (__state)
            {
                ModEntry.TryCollectNightlyBarteredWaterFilter(__instance);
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
        private float _containerHubRefreshTimer = -1f;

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

        public void ScheduleContainerHubRefresh(float delaySeconds)
        {
            if (ModEntry.ShouldScheduleDebouncedTimerEval(_containerHubRefreshTimer))
            {
                _containerHubRefreshTimer = delaySeconds > 0f ? delaySeconds : 0.18f;
            }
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

            if (_containerHubRefreshTimer > 0f)
            {
                _containerHubRefreshTimer -= dt;
                if (_containerHubRefreshTimer <= 0f)
                {
                    _containerHubRefreshTimer = -1f;
                    ModEntry.ExecutePendingContainerHubRefresh();
                }
            }

            KeyCode filterKey = ModEntry.FilterHubHotkey;
            KeyCode containerKey = ModEntry.ContainerHubHotkey;
            if (filterKey != KeyCode.None && Input.GetKeyDown(filterKey) && ModEntry.CanAcceptHubHotkeyInput())
            {
                ModEntry.ToggleFilterHubWindow();
            }
            if (containerKey != KeyCode.None && containerKey != filterKey && Input.GetKeyDown(containerKey) && ModEntry.CanAcceptHubHotkeyInput())
            {
                ModEntry.ToggleContainerHubWindow();
            }

            if (_postLoadFastTimer <= 0f && _postLoadSlowTimer <= 0f && _visualRefreshTimer <= 0f
                && _containerHubRefreshTimer <= 0f
                && filterKey == KeyCode.None && containerKey == KeyCode.None)
            {
                enabled = false;
            }
        }
    }
}
