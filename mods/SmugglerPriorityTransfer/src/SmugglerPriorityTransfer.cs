using System;
using System.Collections.Generic;
using HarmonyLib;

namespace SmugglerPriorityTransfer
{
    public class ModEntry : IMod
    {
        public const string MOD_ID = "smuggler_priority_transfer";

        private static Harmony _harmony;
        private static ConfigEntry<bool> _enabledEntry;
        private static ConfigEntry<bool> _routeContrabandEntry;
        private static ConfigEntry<bool> _routeStolenEntry;
        private static ConfigEntry<bool> _checkContainersEntry;
        private static ConfigEntry<bool> _highRiskFirstEntry;
        private static ConfigEntry<bool> _keepOverflowEntry;

        public static bool Enabled { get { return _enabledEntry == null || _enabledEntry.Value; } }
        public static bool RouteContraband { get { return _routeContrabandEntry == null || _routeContrabandEntry.Value; } }
        public static bool RouteStolen { get { return _routeStolenEntry == null || _routeStolenEntry.Value; } }
        public static bool CheckContainers { get { return _checkContainersEntry == null || _checkContainersEntry.Value; } }
        public static bool HighRiskFirst { get { return _highRiskFirstEntry == null || _highRiskFirstEntry.Value; } }
        public static bool KeepOverflowOnCounter { get { return _keepOverflowEntry != null && _keepOverflowEntry.Value; } }

        private static bool IsTraditionalChineseModActive()
        {
            try
            {
                string locale = LocHelper.GetCurrentLocaleCode();
                if (!string.IsNullOrEmpty(locale))
                {
                    if (locale.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase)
                        || locale.StartsWith("zh_TW", StringComparison.OrdinalIgnoreCase)
                        || locale.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }

                List<LoadedMod> mods = ModLoader.Mods;
                if (mods == null) return false;
                for (int i = 0; i < mods.Count; i++)
                {
                    LoadedMod m = mods[i];
                    if (m != null && m.IsEnabled && m.Manifest != null && !string.IsNullOrEmpty(m.Manifest.ID))
                    {
                        string id = m.Manifest.ID;
                        if (id == "jackgamemods.zh_tw"
                            || id == "seacucu.zh-tw"
                            || id == "elio.lang.zh-TW"
                            || id.IndexOf("zh-tw", StringComparison.OrdinalIgnoreCase) >= 0
                            || id.IndexOf("zh_tw", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        private static bool ShouldYieldToAllInOneStorage()
        {
            try
            {
                List<LoadedMod> mods = ModLoader.Mods;
                if (mods == null) return false;
                for (int i = 0; i < mods.Count; i++)
                {
                    LoadedMod m = mods[i];
                    if (m != null && m.IsEnabled && m.Manifest != null && m.Manifest.ID == "jackgamemods.all_in_one_storage")
                    {
                        ModConfig aioCfg = ModConfig.Find("jackgamemods.all_in_one_storage");
                        if (aioCfg != null)
                        {
                            ConfigEntry<bool> smugCfg = aioCfg.Get("smuggler_enabled") as ConfigEntry<bool>;
                            if (smugCfg != null && !smugCfg.Value)
                                return false;
                        }
                        return true;
                    }
                }
            }
            catch { }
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
                                return val;
                        }
                        break;
                    }
                }
            }
            catch { }
            return null;
        }

        public static string L(string key, string fallback)
        {
            try
            {
                string probe = ModHelper.GetLocalized(MOD_ID, "__locale_probe__");
                if (probe == "zh" && IsTraditionalChineseModActive())
                {
                    string tw = TryGetModLocaleEntry("zh-TW", key);
                    if (!string.IsNullOrEmpty(tw)) return tw;
                }
                string val = ModHelper.GetLocalized(MOD_ID, key);
                if (!string.IsNullOrEmpty(val) && val != key) return val;
            }
            catch { }
            return fallback;
        }

        public void Init(ModManifest modManifest)
        {
            ModConfig cfg = ModHelper.GetConfig(modManifest.ID);
            if (cfg != null)
            {
                string sec = "Smuggler Priority Transfer";
                _enabledEntry = cfg.Define("enabled", true, sec,
                    delegate { return L("cfg_enabled", "啟用暗格優先轉移"); },
                    delegate { return L("cfg_enabled_desc", "點擊「轉移所有物品」按鈕時，自動將贓物與違禁品優先轉移至店內已安裝的走私暗格。"); }, false);
                _routeContrabandEntry = cfg.Define("route_contraband", true, sec,
                    delegate { return L("cfg_contraband", "優先轉移違禁品"); },
                    delegate { return L("cfg_contraband_desc", "將帶有違禁品標籤的物品優先塞入走私暗格。"); }, false);
                _routeStolenEntry = cfg.Define("route_stolen", true, sec,
                    delegate { return L("cfg_stolen", "優先轉移贓物"); },
                    delegate { return L("cfg_stolen_desc", "將帶有贓物標籤的物品優先塞入走私暗格。"); }, false);
                _checkContainersEntry = cfg.Define("check_containers", true, sec,
                    delegate { return L("cfg_containers", "檢查未上鎖容器內容物"); },
                    delegate { return L("cfg_containers_desc", "若櫃檯上未上鎖的容器（如箱子、瓶罐）內裝有贓物或違禁品，也優先將該容器塞入走私暗格。"); }, false);
                _highRiskFirstEntry = cfg.Define("high_risk_first", true, sec,
                    delegate { return L("cfg_high_risk", "高風險物品優先佔位"); },
                    delegate { return L("cfg_high_risk_desc", "當走私暗格空間不足以容納全部物品時，優先保護高危險等級違禁品與高價贓物。"); }, false);
                _keepOverflowEntry = cfg.Define("keep_overflow_on_counter", false, sec,
                    delegate { return L("cfg_keep_overflow", "暗格滿時保留於櫃檯"); },
                    delegate { return L("cfg_keep_overflow_desc", "開啟後，若走私暗格已滿或尚未擁有暗格，超出的贓物與違禁品會保留在櫃檯上而不混入一般倉庫（預設關閉：塞滿後轉入一般倉庫）。"); }, false);
            }
        }

        public void OnEnable()
        {
            if (_harmony == null)
            {
                _harmony = new Harmony(MOD_ID);
                _harmony.PatchAll(typeof(ModEntry).Assembly);
            }
        }

        public void OnDisable()
        {
            if (_harmony != null)
            {
                _harmony.UnpatchAll(MOD_ID);
                _harmony = null;
            }
        }

        private static bool IsActiveContraband(GameItem item)
        {
            if (item == null) return false;
            if (!item.IsTag("CONTRABAND_ITEM_TAG")) return false;
            int lvl = ContrabandHelper.GetContrabandLevelInInt(item);
            if (lvl > 0) return true;
            TagState ts = item.GetTagReadonly("CONTRABAND_LEVEL");
            if (ts != null)
            {
                string s = ts.GetString();
                if (s == "CONTRABAND_LEVEL_NONE") return false;
            }
            return true;
        }

        private static bool IsSingleItemFlagged(GameItem item, out int score)
        {
            score = 0;
            if (item == null) return false;

            bool flagged = false;
            if (RouteContraband && IsActiveContraband(item))
            {
                flagged = true;
                int lvl = ContrabandHelper.GetContrabandLevelInInt(item);
                if (lvl <= 0) lvl = 1;
                score += lvl * 1000;
            }

            if (RouteStolen && StolenHelper.IsStolenItem(item))
            {
                flagged = true;
                long baseVal = item.GetBaseValue();
                if (baseVal >= 140L) score += 2500;
                else if (baseVal >= 85L) score += 2000;
                else if (baseVal >= 50L) score += 1500;
                else if (baseVal > 17L) score += 1000;
                else score += 500;
            }

            if (flagged)
            {
                long val = item.GetNegociatedValue();
                if (val > 999L) val = 999L;
                if (val > 0L) score += (int)val;
            }

            return flagged;
        }

        private static bool IsOwnerGameplayLocked(GameItem owner)
        {
            if (owner == null) return false;
            if (GeneralHelper.IsItemLocked(owner)) return true;
            if (LockHelper.IsCurrentlyLocked(owner)) return true;
            if (owner.IsTag("ITEM_BEHIND_LOCK_TAG")) return true;
            if (HiddenStashHelper.IsStash(owner) && !HiddenStashHelper.IsRepaired(owner)) return true;
            if (owner.IsTag(AmmoBoxHelper.AMMO_BOX_PACKAGED_TAG)) return true;
            if (owner.IsTag(SecuredContainerHelper.LOCK_TYPE)) return true;
            return false;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool IsWindowLockedForGameplay(PixelWindow pw)
        {
            if (pw == null || !pw.isLocked) return false;
            if (pw.parentItems != null)
            {
                for (int i = 0; i < pw.parentItems.Count; i++)
                {
                    GameItem owner = pw.parentItems[i];
                    if (owner != null && owner.contentWindow == pw)
                    {
                        GameSlotInventory slotInv = owner.parentInventory as GameSlotInventory;
                        if (slotInv != null && slotInv.stealUI && !IsOwnerGameplayLocked(owner))
                        {
                            return false;
                        }
                    }
                }
            }
            return true;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool IsSealedOrLockedContainer(GameItem item)
        {
            if (item == null) return false;
            if (IsOwnerGameplayLocked(item)) return true;
            if (IsWindowLockedForGameplay(item.contentWindow)) return true;
            return false;
        }

        public static bool ShouldRouteToSmugglerBay(GameItem item, out int totalScore)
        {
            totalScore = 0;
            if (item == null) return false;

            int selfScore;
            bool shouldRoute = IsSingleItemFlagged(item, out selfScore);
            if (shouldRoute)
            {
                totalScore = selfScore;
            }

            // Do not inspect inside sealed/locked containers (matching ContrabandHelper.IsConcealedFromInspection) or smuggler bays themselves
            if (CheckContainers && !GeneralHelper.IsItemLocked(item) && !IsSealedOrLockedContainer(item) && !IsSmugglerCompartment(item))
            {
                List<GameItem> innerItems = GraphUtils.FindAllChildrenType<GameItem>(
                    item,
                    null,
                    delegate (GameItem node)
                    {
                        return node != null && !IsSealedOrLockedContainer(node) && !IsSmugglerCompartment(node);
                    });

                if (innerItems != null)
                {
                    for (int i = 0; i < innerItems.Count; i++)
                    {
                        GameItem child = innerItems[i];
                        if (child == null || child == item) continue;
                        if (IsOwnerGameplayLocked(child)) continue;

                        int childScore;
                        if (IsSingleItemFlagged(child, out childScore))
                        {
                            shouldRoute = true;
                            if (childScore > totalScore)
                            {
                                totalScore = childScore;
                            }
                        }
                    }
                }
            }

            return shouldRoute;
        }

        public static bool IsSmugglerCompartment(GameItem item)
        {
            if (item == null || !GeneralHelper.IsItemOwned(item)) return false;
            if (ContrabandHelper.IsSmugglerBay(item)) return true;

            string id = item.identifier;
            if (!string.IsNullOrEmpty(id) && id.IndexOf("smuggler_bay", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (item.IsTag("ITEM_HIDDEN_TAG") && item.IsTag("CONTAINER_TAG"))
            {
                return true;
            }

            return false;
        }

        private static int GetSmugglerBayPriority(GameItem bay)
        {
            if (bay == null) return 99;
            string id = bay.identifier;
            if (id == "smuggler_bay_mod") return 0;
            if (id == "be_multi_storage") return 1;
            if (id == "smuggler_bay") return 2;
            if (id == "be_compact_smuggler_bay") return 3;
            if (id == "smuggler_bay_mini") return 4;
            return 5;
        }

        private static GameInventory GetLiveTrashcanGrid(EmporiumEntry entry)
        {
            if (entry == null) return null;
            try
            {
                if (entry.trashcan != null && entry.trashcan.contentWindow != null)
                {
                    GameInventory live = entry.trashcan.contentWindow.child as GameInventory;
                    if (live == null)
                        live = entry.trashcan.contentWindow.childElement as GameInventory;
                    if (live != null)
                    {
                        GameGridInventory liveGrid = live as GameGridInventory;
                        if (liveGrid != null && entry.trashcanInvElement != liveGrid)
                        {
                            entry.trashcanInvElement = liveGrid;
                        }
                        return live;
                    }
                }
            }
            catch { }
            return entry.trashcanInvElement;
        }

        private static bool IsNeverClearedFromTrash(GameItem item)
        {
            if (item == null) return false;
            if (item.identifier == "smuggler_bay_mod") return true;
            if (HackedKeycardHelper.IsHackedKeycard(item)) return true;
            return false;
        }

        private static bool IsInDiscardedTrash(GameItem item, EmporiumEntry entry)
        {
            if (item == null) return true;
            if (entry == null) return false;
            if (entry.trashcan != null && item == entry.trashcan) return true;
            if (IsNeverClearedFromTrash(item)) return false;

            GameInventory liveTrash = GetLiveTrashcanGrid(entry);
            GameItem cur = item;
            int depth = 0;
            while (cur != null && depth++ < 16)
            {
                if (IsNeverClearedFromTrash(cur))
                    return false;

                GameInventory inv = cur.parentInventory;
                if (inv == null) break;

                if ((liveTrash != null && inv == liveTrash)
                    || (entry.trashcanInvElement != null && inv == entry.trashcanInvElement)
                    || (entry.trashInvElement != null && inv == entry.trashInvElement))
                {
                    return true;
                }

                GameItem parentItem = inv.GetParentItem();
                if (parentItem == null && inv.parent != null)
                {
                    PixelWindow pw = inv.parent as PixelWindow;
                    if (pw != null && pw.parentItems != null && pw.parentItems.Count > 0)
                        parentItem = pw.parentItems[0];
                }
                if (parentItem == cur) break;
                cur = parentItem;
            }
            return false;
        }

        private static bool IsProtectedCounterItem(GameItem item)
        {
            if (item == null) return true;
            if (ItemPinHelper.IsPinned(item)) return true;
            if (item.identifier == "jgm_sales_jug" || item.IsTag("JGM_SALES_JUG_TAG")) return true;
            return false;
        }

        private static void CollectSmugglerBaysFromRoot(GraphNodeStorage root, EmporiumEntry entry, HashSet<GameItem> seen, List<GameItem> bays)
        {
            if (root == null) return;
            List<GameItem> items = GraphUtils.FindAllChildrenType<GameItem>(root, null, null);
            if (items == null) return;
            for (int i = 0; i < items.Count; i++)
            {
                GameItem it = items[i];
                if (it == null || seen.Contains(it)) continue;
                if (!IsSmugglerCompartment(it)) continue;
                if (IsSealedOrLockedContainer(it)) continue;
                if (IsInDiscardedTrash(it, entry)) continue;
                seen.Add(it);
                bays.Add(it);
            }
        }

        private static List<GameItem> FindOwnedSmugglerBays(EmporiumEntry entry)
        {
            List<GameItem> bays = new List<GameItem>();
            if (entry == null) return bays;

            HashSet<GameItem> seen = new HashSet<GameItem>();
            // Upgraded smuggler_bay_mod permanently lives inside the Trashcan (PlayerStore.IsNeverCleared)!
            CollectSmugglerBaysFromRoot(GetLiveTrashcanGrid(entry), entry, seen, bays);
            CollectSmugglerBaysFromRoot(entry.invElement, entry, seen, bays);
            CollectSmugglerBaysFromRoot(entry.backInvinvElement, entry, seen, bays);
            CollectSmugglerBaysFromRoot(entry.hiddenElement, entry, seen, bays);
            CollectSmugglerBaysFromRoot(entry.showcaseElement, entry, seen, bays);

            if (bays.Count > 1)
            {
                bays.Sort(delegate (GameItem a, GameItem b)
                {
                    return GetSmugglerBayPriority(a).CompareTo(GetSmugglerBayPriority(b));
                });
            }

            return bays;
        }

        private static bool BayHasStackableMatch(GameItem bay, GameItem item)
        {
            if (bay == null || item == null) return false;
            List<GameItem> children = GraphUtils.FindAllChildrenType<GameItem>(bay, null, null);
            if (children == null) return false;

            for (int i = 0; i < children.Count; i++)
            {
                GameItem c = children[i];
                if (c != null && c != item && item.MayStack(c) && c.MaxNumAdd() > 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static void TryInsertIntoSmugglerBays(GameItem item, GameInventory sourceInv, List<GameItem> smugglerBays)
        {
            if (item == null || smugglerBays == null || smugglerBays.Count == 0) return;

            // Pass 1: consolidate onto existing partial stacks inside any smuggler bay first
            if (smugglerBays.Count > 1)
            {
                for (int i = 0; i < smugglerBays.Count; i++)
                {
                    if (item.parentInventory != sourceInv || item.unitCount <= 0)
                        return;
                    GameItem bay = smugglerBays[i];
                    if (BayHasStackableMatch(bay, item))
                    {
                        int rem = GraphUtils.TryAcceptAll(bay, item, -1);
                        if (rem <= 0 || item.unitCount <= 0 || item.parentInventory != sourceInv)
                            return;
                    }
                }
            }

            // Pass 2: insert into available smuggler bays in order
            for (int i = 0; i < smugglerBays.Count; i++)
            {
                if (item.parentInventory != sourceInv || item.unitCount <= 0)
                    return;
                int rem = GraphUtils.TryAcceptAll(smugglerBays[i], item, -1);
                if (rem <= 0 || item.unitCount <= 0 || item.parentInventory != sourceInv)
                    return;
            }
        }

        private struct ScoredItem
        {
            public GameItem Item;
            public int Score;
            public int OriginalIndex;
        }

        public static bool HandlePriorityTransfer(EmporiumEntry entry, GameInventory sourceInv)
        {
            if (!Enabled || entry == null || sourceInv == null || sourceInv.childItems == null || sourceInv.childItems.Count == 0)
            {
                return true; // Run vanilla
            }
            if (ShouldYieldToAllInOneStorage())
            {
                return true;
            }

            if (!RouteContraband && !RouteStolen)
            {
                return true; // Run vanilla
            }

            try
            {
                List<GameItem> snapshot = new List<GameItem>(sourceInv.childItems);
                List<ScoredItem> flaggedList = new List<ScoredItem>();
                List<GameItem> normalOwnedList = new List<GameItem>();

                for (int i = 0; i < snapshot.Count; i++)
                {
                    GameItem it = snapshot[i];
                    if (it == null || !GeneralHelper.IsItemOwned(it))
                        continue;
                    if (IsProtectedCounterItem(it))
                        continue;

                    int score;
                    if (!IsSmugglerCompartment(it) && ShouldRouteToSmugglerBay(it, out score))
                    {
                        ScoredItem si;
                        si.Item = it;
                        si.Score = score;
                        si.OriginalIndex = i;
                        flaggedList.Add(si);
                    }
                    else
                    {
                        normalOwnedList.Add(it);
                    }
                }

                if (flaggedList.Count == 0)
                {
                    return true; // Nothing flagged, let vanilla handle normal transfer
                }

                if (HighRiskFirst && flaggedList.Count > 1)
                {
                    flaggedList.Sort(delegate (ScoredItem a, ScoredItem b)
                    {
                        int cmp = b.Score.CompareTo(a.Score);
                        if (cmp != 0) return cmp;
                        return a.OriginalIndex.CompareTo(b.OriginalIndex);
                    });
                }

                List<GameItem> smugglerBays = FindOwnedSmugglerBays(entry);
                if (smugglerBays.Count > 0)
                {
                    for (int i = 0; i < flaggedList.Count; i++)
                    {
                        TryInsertIntoSmugglerBays(flaggedList[i].Item, sourceInv, smugglerBays);
                    }
                }

                if (!KeepOverflowOnCounter)
                {
                    // Let vanilla transfer remaining normal items AND any overflow flagged items into invElement
                    return true;
                }

                // KeepOverflowOnCounter == true: transfer only normal owned items to invElement, leave unhidden flagged items on counter
                if (entry.invElement != null)
                {
                    for (int i = 0; i < normalOwnedList.Count; i++)
                    {
                        GameItem norm = normalOwnedList[i];
                        if (norm != null && norm.parentInventory == sourceInv && GeneralHelper.IsItemOwned(norm))
                        {
                            GraphUtils.TryAcceptAll(entry.invElement, norm, -1);
                        }
                    }
                }
                return false;
            }
            catch
            {
                return true;
            }
        }

        public static bool HandleMoveDealItem(GameItem item)
        {
            if (!Enabled || item == null) return true;
            if (!RouteContraband && !RouteStolen) return true;
            if (ShouldYieldToAllInOneStorage()) return true;
            try
            {
                if (!EmporiumOption.MoveBoughtItemsToInventory) return true;
                MapUIManager map = MapUIManager.Instance;
                if (map != null && map.isOutside) return true;

                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry == null) return true;

                if (IsSmugglerCompartment(item)) return true;

                int score;
                if (!ShouldRouteToSmugglerBay(item, out score))
                {
                    return true;
                }

                List<GameItem> smugglerBays = FindOwnedSmugglerBays(entry);
                if (smugglerBays.Count > 0)
                {
                    GameInventory origParent = item.parentInventory;
                    TryInsertIntoSmugglerBays(item, origParent, smugglerBays);
                    if (item.unitCount <= 0 || item.IsRootedInSmugglerBay() || item.parentInventory != origParent)
                    {
                        return false;
                    }
                }

                if (KeepOverflowOnCounter)
                {
                    return false;
                }
                return true;
            }
            catch
            {
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "MoveDealItemToInventory")]
    public static class Patch_MoveDealItemToInventory
    {
        public static bool Prefix(GameItem item)
        {
            return ModEntry.HandleMoveDealItem(item);
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "TransferOwnedItemBackToInv")]
    public static class Patch_TransferBack
    {
        public static bool Prefix(EmporiumEntry __instance)
        {
            if (__instance == null) return true;
            return ModEntry.HandlePriorityTransfer(__instance, __instance.backInvinvElement);
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "TransferOwnedItemFrontToInv")]
    public static class Patch_TransferFront
    {
        public static bool Prefix(EmporiumEntry __instance)
        {
            if (__instance == null) return true;
            return ModEntry.HandlePriorityTransfer(__instance, __instance.frontInvinvElement);
        }
    }
}
