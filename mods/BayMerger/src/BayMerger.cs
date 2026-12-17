using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace BayMerger
{
    public class ModEntry : IMod
    {
        public const string MOD_ID = "jackgamemods.bay_merger";

        private static Harmony _harmony;

        private static bool IsTraditionalChineseModActive()
        {
            try
            {
                List<LoadedMod> mods = ModLoader.Mods;
                if (mods == null) return false;
                for (int i = 0; i < mods.Count; i++)
                {
                    LoadedMod m = mods[i];
                    if (m != null && m.IsEnabled && m.Manifest != null
                        && (m.Manifest.ID == "seacucu.zh-tw" || m.Manifest.ID == "jackgamemods.zh_tw"))
                        return true;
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

        public static string L(string key, string fallbackEn, string fallbackTw, string fallbackCn)
        {
            try
            {
                string probe = ModHelper.GetLocalized(MOD_ID, "__bay_merger_locale_probe__");
                if (probe == "zh")
                {
                    if (IsTraditionalChineseModActive())
                    {
                        string tw = TryGetModLocaleEntry("zh-TW", key);
                        if (!string.IsNullOrEmpty(tw)) return tw;
                        return fallbackTw;
                    }
                    string cn = ModHelper.GetLocalized(MOD_ID, key);
                    if (!string.IsNullOrEmpty(cn) && cn != key) return cn;
                    return fallbackCn;
                }

                string val = ModHelper.GetLocalized(MOD_ID, key);
                if (!string.IsNullOrEmpty(val) && val != key) return val;
            }
            catch { }

            return fallbackEn;
        }

        public void Init(ModManifest manifest)
        {
        }

        public void OnEnable()
        {
            if (_harmony == null)
            {
                _harmony = new Harmony(MOD_ID);
            }
            _harmony.PatchAll(typeof(ModEntry).Assembly);
            Debug.Log("[BayMerger] Enabled.");
        }

        public void OnDisable()
        {
            BayMergeCore.RemoveAllHeaderButtons();
            BayMergeCore.UnhookAllMachineBaySpriteCallbacks();
            BayMergeCore.UnhookAllSmugglerBarters();
            if (_harmony != null)
            {
                _harmony.UnpatchAll(MOD_ID);
            }
            Debug.Log("[BayMerger] Disabled.");
        }
    }

    internal static class BayMergeCore
    {
        public const string BAY_MERGER_PAGE_TIERS_STRING = "bay_merger_page_tiers";

        private static readonly Dictionary<PixelWindow, MachineryButton> _headerButtons =
            new Dictionary<PixelWindow, MachineryButton>();

        private static readonly Dictionary<GameGridInventory, Action<GameItem, GameInventory, SlotMarker>> _machineBaySpriteHooks =
            new Dictionary<GameGridInventory, Action<GameItem, GameInventory, SlotMarker>>();

        private static readonly HashSet<ExchangeBarter> _hookedSmugglerBarters =
            new HashSet<ExchangeBarter>();

        private sealed class MoveRollbackRecord
        {
            public GameItem Item;
            public GameGridInventory OrigGrid;
            public GameGridInventory DstGrid;
            public SlotMarker OrigSlot;
        }

        private sealed class StackRollbackRecord
        {
            public GameItem Source;
            public GameItem Target;
            public int Amount;
            public GameGridInventory OrigGrid;
            public SlotMarker OrigSlot;
        }

        private sealed class SplitRollbackRecord
        {
            public GameItem Source;
            public GameItem SplitClone;
            public GameGridInventory OrigGrid;
            public SlotMarker OrigSlot;
        }

        public static bool IsSupportedBay(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return id == "storage_bay"
                || id == "storage_bay_large"
                || id == "storage_bay_gun"
                || id == "storage_bay_chem"
                || id == "hypertech_bay"
                || id == "machine_bay"
                || id == "machine_bay_ext"
                || id == "smuggler_bay"
                || id == "smuggler_bay_mod"
                || id == "be_xuxu_mini_storage"
                || id == "be_multi_storage"
                || id == "be_compact_smuggler_bay";
        }

        public static bool IsHiddenSmugglerSupportedBay(string id)
        {
            return id == "smuggler_bay"
                || id == "smuggler_bay_mod"
                || id == "be_multi_storage"
                || id == "be_compact_smuggler_bay";
        }

        public static bool IsBrewingHiddenStashBay(string id)
        {
            return id == "be_multi_storage" || id == "be_compact_smuggler_bay";
        }

        public static bool AreCompatibleBayTypes(string srcId, string dstId)
        {
            if (string.IsNullOrEmpty(srcId) || string.IsNullOrEmpty(dstId)) return false;
            if (!IsSupportedBay(srcId) || !IsSupportedBay(dstId)) return false;
            if (srcId == dstId) return true;
            if (IsBrewingHiddenStashBay(srcId) && IsBrewingHiddenStashBay(dstId))
                return true;
            return false;
        }

        public static bool ShouldBlockInsertingBayIntoContainer(GameItem draggedItem, GameItem containerOwner)
        {
            if (draggedItem == null || containerOwner == null) return false;
            if (CanMergeBays(draggedItem, containerOwner)) return true;
            if (IsSupportedBay(draggedItem.identifier)
                && (IsSupportedBay(containerOwner.identifier) || ContrabandHelper.IsSmugglerBay(containerOwner)))
            {
                return true;
            }
            return false;
        }

        public static void GetUnlockedTabDimensions(string bayId, int tier, out int unlW, out int unlH)
        {
            int bw, bh;
            if (!GetBayGridSize(bayId, out bw, out bh))
            {
                unlW = 10;
                unlH = 10;
                return;
            }
            if (tier >= 2)
            {
                int ebw, ebh, ew, eh, ox, oy;
                if (GetExpandedBayLayout(bayId, out ebw, out ebh, out ew, out eh, out ox, out oy))
                {
                    unlW = ew;
                    unlH = eh;
                    return;
                }
            }
            unlW = bw;
            unlH = bh;
        }

        public static bool GetBayGridSize(string id, out int width, out int height)
        {
            if (id == "storage_bay") { width = 10; height = 10; return true; }
            if (id == "storage_bay_large") { width = 17; height = 10; return true; }
            if (id == "storage_bay_gun") { width = 17; height = 10; return true; }
            if (id == "storage_bay_chem") { width = 17; height = 10; return true; }
            if (id == "hypertech_bay") { width = 16; height = 30; return true; }
            if (id == "machine_bay") { width = 6; height = 8; return true; }
            if (id == "machine_bay_ext") { width = 11; height = 14; return true; }
            if (id == "smuggler_bay") { width = 5; height = 5; return true; }
            if (id == "smuggler_bay_mod") { width = 8; height = 8; return true; }
            if (id == "be_xuxu_mini_storage") { width = 12; height = 20; return true; }
            if (id == "be_multi_storage") { width = 15; height = 20; return true; }
            if (id == "be_compact_smuggler_bay") { width = 12; height = 12; return true; }
            width = 10;
            height = 10;
            return false;
        }

        /// <summary>
        /// Returns 2-into-1 expanded page dimensions and item offset for supported bays.
        /// hypertech_bay (16x30) is excluded because it is already near screen height limit.
        /// </summary>
        public static bool GetExpandedBayLayout(
            string id,
            out int baseW,
            out int baseH,
            out int expW,
            out int expH,
            out int offsetX,
            out int offsetY)
        {
            baseW = 10; baseH = 10;
            expW = 20; expH = 10;
            offsetX = 10; offsetY = 0;

            if (id == "storage_bay")
            {
                baseW = 10; baseH = 10;
                expW = 20; expH = 10;
                offsetX = 10; offsetY = 0;
                return true;
            }
            if (id == "storage_bay_large" || id == "storage_bay_gun" || id == "storage_bay_chem")
            {
                baseW = 17; baseH = 10;
                expW = 17; expH = 20;
                offsetX = 0; offsetY = 10;
                return true;
            }
            if (id == "machine_bay")
            {
                baseW = 6; baseH = 8;
                expW = 12; expH = 8;
                offsetX = 6; offsetY = 0;
                return true;
            }
            if (id == "machine_bay_ext")
            {
                baseW = 11; baseH = 14;
                expW = 22; expH = 14;
                offsetX = 11; offsetY = 0;
                return true;
            }
            if (id == "smuggler_bay")
            {
                baseW = 5; baseH = 5;
                expW = 10; expH = 5;
                offsetX = 5; offsetY = 0;
                return true;
            }
            if (id == "smuggler_bay_mod")
            {
                baseW = 8; baseH = 8;
                expW = 16; expH = 8;
                offsetX = 8; offsetY = 0;
                return true;
            }
            if (id == "be_xuxu_mini_storage")
            {
                baseW = 12; baseH = 20;
                expW = 24; expH = 20;
                offsetX = 12; offsetY = 0;
                return true;
            }
            if (id == "be_multi_storage")
            {
                baseW = 15; baseH = 20;
                expW = 30; expH = 20;
                offsetX = 15; offsetY = 0;
                return true;
            }
            if (id == "be_compact_smuggler_bay")
            {
                baseW = 12; baseH = 12;
                expW = 24; expH = 12;
                offsetX = 12; offsetY = 0;
                return true;
            }
            return false;
        }

        public static int GetKitTabs(GameItem bay)
        {
            if (bay == null) return 0;
            string id = bay.identifier;
            if (id == "storage_bay" || id == "storage_bay_gun" || id == "storage_bay_chem")
                return StorageExpansionHelper.STORAGE_BAY_KIT_TABS;
            if (id == "storage_bay_large"
                || id == "smuggler_bay"
                || id == "smuggler_bay_mod"
                || id == "be_xuxu_mini_storage"
                || id == "be_multi_storage"
                || id == "be_compact_smuggler_bay")
                return StorageExpansionHelper.STORAGE_BAY_LARGE_KIT_TABS;
            return 0;
        }

        public static int GetBaseTabCount(GameItem bay)
        {
            if (bay != null && bay.identifier == "hypertech_bay")
                return 2;
            return 1;
        }

        public static MachineryTabs GetTabs(GameItem bay)
        {
            if (bay == null || bay.contentWindow == null) return null;
            MachineryPanelRow row = bay.contentWindow.childElement as MachineryPanelRow;
            if (row == null) return null;
            MachineryPanel panel = row.GetPanel("storage");
            if (panel == null) return null;
            return panel.content as MachineryTabs;
        }

        public static GameGridInventory GetGridFromPage(PixelElement page)
        {
            if (page == null) return null;
            GameGridInventory direct = page as GameGridInventory;
            if (direct != null) return direct;
            MachineryIntake intake = page as MachineryIntake;
            if (intake != null) return intake.content as GameGridInventory;
            return null;
        }

        public static bool IsSpecialModTab(GameGridInventory grid)
        {
            return grid != null && grid.identifier == "vge_chip_page";
        }

        public static GameGridInventory GetSpecialModTabGrid(GameItem bay)
        {
            MachineryTabs tabs = GetTabs(bay);
            if (tabs == null) return null;
            for (int i = tabs.count - 1; i >= 0; i--)
            {
                GameGridInventory g = GetGridFromPage(tabs.GetPage(i));
                if (IsSpecialModTab(g)) return g;
            }
            return null;
        }

        public static List<GameGridInventory> GetAllGrids(GameItem bay)
        {
            List<GameGridInventory> result = new List<GameGridInventory>();
            if (bay == null || bay.contentWindow == null) return result;

            MachineryTabs tabs = GetTabs(bay);
            if (tabs != null)
            {
                int count = tabs.count;
                for (int i = 0; i < count; i++)
                {
                    GameGridInventory g = GetGridFromPage(tabs.GetPage(i));
                    if (g != null && !IsSpecialModTab(g)) result.Add(g);
                }
                return result;
            }

            GameGridInventory single = bay.contentWindow.childElement as GameGridInventory;
            if (single != null && !IsSpecialModTab(single))
            {
                result.Add(single);
            }
            return result;
        }

        public static int GetTabCount(GameItem bay)
        {
            MachineryTabs tabs = GetTabs(bay);
            if (tabs != null)
            {
                int normalCount = 0;
                for (int i = 0; i < tabs.count; i++)
                {
                    GameGridInventory g = GetGridFromPage(tabs.GetPage(i));
                    if (g != null && !IsSpecialModTab(g)) normalCount++;
                }
                return normalCount;
            }
            if (bay != null && bay.contentWindow != null && bay.contentWindow.childElement is GameGridInventory)
                return 1;
            return GetBaseTabCount(bay);
        }

        public static List<int> GetPageTiers(GameItem bay, int expectedCount)
        {
            List<int> tiers = new List<int>();
            if (expectedCount < 0) expectedCount = 0;

            string raw = null;
            if (bay != null)
            {
                TagState ts = bay.GetTagReadonly(BAY_MERGER_PAGE_TIERS_STRING);
                if (ts != null) raw = ts.valueString;
            }

            if (!string.IsNullOrEmpty(raw))
            {
                string[] parts = raw.Split(',');
                for (int i = 0; i < parts.Length && tiers.Count < expectedCount; i++)
                {
                    int val;
                    if (int.TryParse(parts[i], out val) && val >= 2)
                        tiers.Add(2);
                    else
                        tiers.Add(1);
                }
            }

            while (tiers.Count < expectedCount)
            {
                tiers.Add(1);
            }
            return tiers;
        }

        public static void SetPageTiers(GameItem bay, List<int> tiers)
        {
            if (bay == null) return;
            bool anyExpanded = false;
            StringBuilder sb = new StringBuilder();
            if (tiers != null)
            {
                for (int i = 0; i < tiers.Count; i++)
                {
                    int t = (tiers[i] >= 2) ? 2 : 1;
                    if (t >= 2) anyExpanded = true;
                    if (i > 0) sb.Append(',');
                    sb.Append(t);
                }
            }

            string encoded = anyExpanded ? sb.ToString() : string.Empty;
            bay.ModifyTag(BAY_MERGER_PAGE_TIERS_STRING, delegate(TagState state)
            {
                if (anyExpanded)
                {
                    state.Enable().SetString(encoded);
                }
                else
                {
                    state.Disable().SetString(string.Empty);
                }
            }, false);
        }

        public static int CountExpandedPages(GameItem bay)
        {
            if (bay == null) return 0;
            int count = GetTabCount(bay);
            List<int> tiers = GetPageTiers(bay, count);
            int expanded = 0;
            for (int i = 0; i < tiers.Count; i++)
            {
                if (tiers[i] >= 2) expanded++;
            }
            return expanded;
        }

        public static string BuildHalfLockedShape(int baseW, int baseH, int expW, int expH)
        {
            StringBuilder sb = new StringBuilder(expW * expH);
            for (int y = 0; y < expH; y++)
            {
                for (int x = 0; x < expW; x++)
                {
                    if (x < baseW && y < baseH)
                        sb.Append('0');
                    else
                        sb.Append('1');
                }
            }
            return sb.ToString();
        }

        public static string BuildSecondHalfOnlyShape(int baseW, int baseH, int expW, int expH)
        {
            StringBuilder sb = new StringBuilder(expW * expH);
            for (int y = 0; y < expH; y++)
            {
                for (int x = 0; x < expW; x++)
                {
                    if (x < baseW && y < baseH)
                        sb.Append('1');
                    else
                        sb.Append('0');
                }
            }
            return sb.ToString();
        }

        private static int EstimateItemPixelArea(GameItem item)
        {
            GameItemElement elem = item as GameItemElement;
            if (elem == null) return 256;
            int w = elem.widthPixels > 0 ? elem.widthPixels : 16;
            int h = elem.heightPixels > 0 ? elem.heightPixels : 16;
            return w * h;
        }

        private static int EstimateItemMaxSide(GameItem item)
        {
            GameItemElement elem = item as GameItemElement;
            if (elem == null) return 16;
            int w = elem.widthPixels > 0 ? elem.widthPixels : 16;
            int h = elem.heightPixels > 0 ? elem.heightPixels : 16;
            return (w >= h) ? w : h;
        }

        private static bool SaveAndResetWindowScale(PixelWindow win, out Vector3 savedScale)
        {
            savedScale = Vector3.one;
            if (win == null || win.handler == null || win.rectTransform == null) return false;
            Vector3 cur = win.rectTransform.localScale;
            if (Mathf.Abs(cur.x - 1f) > 0.0001f || Mathf.Abs(cur.y - 1f) > 0.0001f || Mathf.Abs(cur.z - 1f) > 0.0001f)
            {
                savedScale = cur;
                win.rectTransform.localScale = Vector3.one;
                return true;
            }
            return false;
        }

        private static void RestoreWindowScale(PixelWindow win, Vector3 savedScale, bool wasScaled)
        {
            if (!wasScaled) return;
            if (win == null || win.handler == null || win.rectTransform == null) return;
            win.rectTransform.localScale = savedScale;
        }

        public static void ApplyPageShapes(GameItem bay)
        {
            if (bay == null || bay.contentWindow == null) return;

            int baseW, baseH, expW, expH, offsetX, offsetY;
            if (!GetExpandedBayLayout(bay.identifier, out baseW, out baseH, out expW, out expH, out offsetX, out offsetY))
                return;

            List<GameGridInventory> grids = GetAllGrids(bay);
            if (grids.Count == 0) return;

            List<int> tiers = GetPageTiers(bay, grids.Count);
            bool anyExpanded = false;
            for (int i = 0; i < tiers.Count; i++)
            {
                if (tiers[i] >= 2) { anyExpanded = true; break; }
            }

            string halfLockedShape = anyExpanded ? BuildHalfLockedShape(baseW, baseH, expW, expH) : null;

            int cellPx = (UISettings.current != null && UISettings.current.gridSize > 0)
                ? UISettings.current.gridSize
                : 16;
            int basePxW = baseW * cellPx;
            int basePxH = baseH * cellPx;
            int expPxW = expW * cellPx;
            int expPxH = expH * cellPx;

            bool isHiddenSmuggler = IsHiddenSmugglerSupportedBay(bay.identifier);

            for (int i = 0; i < grids.Count; i++)
            {
                GameGridInventory g = grids[i];
                if (g == null) continue;

                if (isHiddenSmuggler && string.IsNullOrEmpty(g.identifier))
                {
                    g.identifier = "smuggler_bay";
                }

                if (!anyExpanded)
                {
                    if (g.renderDynamicBackground || g.widthPixels != basePxW || g.heightPixels != basePxH)
                    {
                        g.renderDynamicBackground = false;
                        g.SetShape(baseW, baseH);
                    }
                }
                else if (tiers[i] >= 2)
                {
                    if (g.renderDynamicBackground || g.widthPixels != expPxW || g.heightPixels != expPxH)
                    {
                        g.renderDynamicBackground = false;
                        g.SetShape(expW, expH);
                    }
                }
                else
                {
                    // 1x tab inside a bay that has at least one 2x tab:
                    // keep uniform expW x expH frame with locked cells on the unused half.
                    if (!g.renderDynamicBackground || g.widthPixels != expPxW || g.heightPixels != expPxH)
                    {
                        g.SetShape(halfLockedShape, expW);
                    }
                }
            }

            MachineryPanelRow row = bay.contentWindow.childElement as MachineryPanelRow;
            if (row != null) row.Validate();
            bay.contentWindow.Validate();
        }

        public static int CountItems(List<GameGridInventory> grids)
        {
            int total = 0;
            if (grids == null) return 0;
            for (int i = 0; i < grids.Count; i++)
            {
                GameGridInventory g = grids[i];
                if (g != null && g.childItems != null)
                    total += g.childItems.Count;
            }
            return total;
        }

        public static int CountGridItems(GameGridInventory grid)
        {
            if (grid == null || grid.childItems == null) return 0;
            return grid.childItems.Count;
        }

        public static bool IsDestroyed(GameItem item)
        {
            if (item == null || item.contentWindow == null) return true;
            GameItemElement elem = item as GameItemElement;
            if (elem != null && elem.IsDestroyed()) return true;
            return false;
        }

        public static bool IsInTrash(GameItem item)
        {
            if (item == null) return false;
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null) return false;
            // Allow bays stored inside EmporiumEntry.trashcanInvElement (the shop Trashcan grid),
            // because smuggler_bay_mod is permanently kept inside the Trashcan (PlayerStore.IsNeverCleared)
            // and Underground Exchange delivers upgraded smuggler_bay_mod directly into the Trashcan.
            // Only guard against targeting the trashcan fixture item itself.
            if (entry.trashcan != null && item == entry.trashcan)
                return true;
            return false;
        }

        public static bool IsOnCounter(GameItem item)
        {
            if (item == null) return false;
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null) return false;
            // Only block customer-side trade/offer counter (frontInvinvElement).
            // The player's own desk/counter (backInvinvElement / backInvinvElementCounter) is
            // allowed for organizing, merging, and 2-in-1 (all items still require IS_OWNED_TAG).
            if (entry.frontInvinvElement != null && GraphUtils.FindParentEquals(item, entry.frontInvinvElement))
                return true;
            return false;
        }

        public static bool IsLockedOrAppraising(GameItem item)
        {
            if (item == null) return false;
            if (LockHelper.IsLockedContainer(item)) return true;
            if (item.IsTag(LockHelper.LOCKED_CONTAINER_TAG)) return true;
            if (item.IsTag(LockHelper.ITEM_BEHIND_LOCK_TAG)) return true;
            if (item.IsTag(AppraisalHelper.APPRAISAL_ITEM)) return true;
            return false;
        }

        public static bool HasStolenOrContrabandMismatch(GameItem src, GameItem dst)
        {
            if (src == null || dst == null) return true;
            if (StolenHelper.IsStolenItem(src) != StolenHelper.IsStolenItem(dst)) return true;
            if (ContrabandHelper.IsContraband(src) != ContrabandHelper.IsContraband(dst)) return true;
            return false;
        }

        public static bool CanMergeBays(GameItem src, GameItem dst)
        {
            if (src == null || dst == null || src == dst) return false;
            if (IsDestroyed(src) || IsDestroyed(dst)) return false;
            if (src.parentInventory == null || dst.parentInventory == null) return false;
            if (!AreCompatibleBayTypes(src.identifier, dst.identifier)) return false;

            if (GameMaster.current != null && GameMaster.current.InCombat()) return false;
            if (!GeneralHelper.IsItemOwned(src, dst)) return false;
            if (IsInTrash(src) || IsInTrash(dst)) return false;
            if (IsOnCounter(src) || IsOnCounter(dst)) return false;
            if (IsLockedOrAppraising(src) || IsLockedOrAppraising(dst)) return false;
            if (HasStolenOrContrabandMismatch(src, dst)) return false;

            // Prevent circular nesting (e.g. merging a parent bay into a child bay or vice versa).
            if (GraphUtils.FindChildEquals(src, dst) || GraphUtils.FindChildEquals(dst, src))
                return false;

            // Both bays must have valid grid(s).
            if (GetAllGrids(src).Count == 0 || GetAllGrids(dst).Count == 0)
                return false;

            return true;
        }

        public static bool FindMergeableTabPair(GameItem bay, out int idxA, out int idxB)
        {
            idxA = -1;
            idxB = -1;
            if (IsDestroyed(bay)) return false;

            int baseW, baseH, expW, expH, offsetX, offsetY;
            if (!GetExpandedBayLayout(bay.identifier, out baseW, out baseH, out expW, out expH, out offsetX, out offsetY))
                return false;

            if (!GeneralHelper.IsItemOwned(bay) || IsInTrash(bay) || IsOnCounter(bay) || IsLockedOrAppraising(bay))
                return false;

            List<GameGridInventory> grids = GetAllGrids(bay);
            if (grids.Count < 2) return false;

            List<int> tiers = GetPageTiers(bay, grids.Count);
            MachineryTabs tabs = GetTabs(bay);
            int sel = (tabs != null) ? tabs.selected : 0;

            if (sel >= 0 && sel < tiers.Count && tiers[sel] == 1)
            {
                idxA = sel;
            }
            else
            {
                for (int i = 0; i < tiers.Count; i++)
                {
                    if (tiers[i] == 1) { idxA = i; break; }
                }
            }

            if (idxA < 0) return false;

            for (int step = 1; step < tiers.Count; step++)
            {
                int candidate = (idxA + step) % tiers.Count;
                if (tiers[candidate] == 1)
                {
                    idxB = candidate;
                    return true;
                }
            }

            return false;
        }

        public static string DefaultTabName(int index)
        {
            return LocHelper.GetLocalizedMechanic("mech_storage_bay_tab", new object[] { index + 1 });
        }

        private static string DisplayTabName(GameItem bay, int index)
        {
            string custom = StorageExpansionHelper.GetTabName(bay, index);
            if (!string.IsNullOrEmpty(custom)) return custom;
            return DefaultTabName(index);
        }

        private static void UpdateMachineBaySprite(GameItem bay)
        {
            if (bay == null || bay.identifier != "machine_bay") return;
            int total = CountItems(GetAllGrids(bay));
            if (total < 0) total = 0;
            if (total > 4) total = 4;
            string desired = "machine_bay" + total.ToString();
            if (bay.spritePath == desired && bay.spriteAtlasPath == "Items/items_tool2") return;
            bay.SetSpriteAndShape("Items/items_tool2", desired);
        }

        private static void PruneDeadMachineBaySpriteHooks()
        {
            List<GameGridInventory> dead = null;
            foreach (KeyValuePair<GameGridInventory, Action<GameItem, GameInventory, SlotMarker>> kv in _machineBaySpriteHooks)
            {
                if (kv.Key == null || kv.Key.handler == null)
                {
                    if (dead == null) dead = new List<GameGridInventory>();
                    dead.Add(kv.Key);
                }
            }
            if (dead != null)
            {
                for (int i = 0; i < dead.Count; i++)
                {
                    _machineBaySpriteHooks.Remove(dead[i]);
                }
            }
        }

        private static void HookMachineBaySpriteCallbacks(GameItem bay, GameGridInventory grid)
        {
            if (bay == null || grid == null || bay.identifier != "machine_bay") return;
            PruneDeadMachineBaySpriteHooks();
            if (_machineBaySpriteHooks.ContainsKey(grid)) return;

            GameItem capturedBay = bay;
            Action<GameItem, GameInventory, SlotMarker> refresh = delegate(GameItem it, GameInventory inv, SlotMarker slot)
            {
                UpdateMachineBaySprite(capturedBay);
            };
            _machineBaySpriteHooks[grid] = refresh;
            grid.onSlotAddItemEndFunc += refresh;
            grid.onSlotRemoveItemEndFunc += refresh;
        }

        private static void UnhookMachineBaySpriteCallback(GameGridInventory grid)
        {
            if (grid == null) return;
            Action<GameItem, GameInventory, SlotMarker> cb;
            if (_machineBaySpriteHooks.TryGetValue(grid, out cb))
            {
                if (cb != null)
                {
                    grid.onSlotAddItemEndFunc -= cb;
                    grid.onSlotRemoveItemEndFunc -= cb;
                }
                _machineBaySpriteHooks.Remove(grid);
            }
        }

        public static void UnhookAllMachineBaySpriteCallbacks()
        {
            foreach (KeyValuePair<GameGridInventory, Action<GameItem, GameInventory, SlotMarker>> kv in _machineBaySpriteHooks)
            {
                try
                {
                    if (kv.Key != null && kv.Value != null)
                    {
                        kv.Key.onSlotAddItemEndFunc -= kv.Value;
                        kv.Key.onSlotRemoveItemEndFunc -= kv.Value;
                    }
                }
                catch { }
            }
            _machineBaySpriteHooks.Clear();
        }

        public static void RemoveAllHeaderButtons()
        {
            foreach (KeyValuePair<PixelWindow, MachineryButton> kv in _headerButtons)
            {
                try
                {
                    if (kv.Key != null && kv.Value != null)
                    {
                        kv.Key.RemoveHeaderButton(kv.Value);
                    }
                }
                catch { }
            }
            _headerButtons.Clear();
        }

        private static void PruneDeadHeaderButtons()
        {
            List<PixelWindow> dead = null;
            foreach (KeyValuePair<PixelWindow, MachineryButton> kv in _headerButtons)
            {
                if (kv.Key == null || kv.Key.handler == null || kv.Value == null)
                {
                    if (dead == null) dead = new List<PixelWindow>();
                    dead.Add(kv.Key);
                }
            }
            if (dead != null)
            {
                for (int i = 0; i < dead.Count; i++)
                {
                    _headerButtons.Remove(dead[i]);
                }
            }
        }

        public static void EnsureHeaderButton(GameItem bay)
        {
            if (bay == null || bay.contentWindow == null) return;
            if (!IsSupportedBay(bay.identifier)) return;

            PruneDeadHeaderButtons();
            PixelWindow win = bay.contentWindow;

            int idxA, idxB;
            bool canMergePages = FindMergeableTabPair(bay, out idxA, out idxB);

            MachineryButton btn;
            bool exists = _headerButtons.TryGetValue(win, out btn) && btn != null;

            if (!canMergePages)
            {
                if (exists)
                {
                    if (!btn.isHidden)
                    {
                        btn.SetHidden(true);
                        win.Validate();
                    }
                }
                return;
            }

            string label = ModEntry.L("btn_merge_tabs", "2in1", "2合1", "2合1");
            string desc = ModEntry.L(
                "btn_merge_tabs_desc",
                "Merge 2 standard tabs into 1 double-size page (unused half on other tabs will be locked).",
                "將 2 個標準分頁合併成 1 個雙倍空間單頁（其餘未合併分頁的空出區域會以鎖定格填充）。",
                "将 2 个标准分页合并成 1 个双倍空间单页（其余未合并分页的空出区域会以锁定格填充）。"
            );

            if (!exists)
            {
                GameItem capturedBay = bay;
                btn = new MachineryButton(
                    label,
                    delegate() { OpenPageMergeConfirm(capturedBay); },
                    -1,
                    14
                ).SetFillWidth(false).SetDescription(desc);
                _headerButtons[win] = btn;
                win.AddHeaderButton(btn);
            }
            else
            {
                btn.SetText(label);
                btn.SetDescription(desc);
                if (btn.isHidden)
                {
                    btn.SetHidden(false);
                }
                win.Validate();
            }
        }

        public static List<GameGridInventory> AddTabs(GameItem bay, int count)
        {
            List<GameGridInventory> addedGrids = new List<GameGridInventory>();
            if (bay == null || bay.contentWindow == null || count <= 0) return addedGrids;

            PixelWindow win = bay.contentWindow;
            Vector3 savedScale;
            bool wasScaled = SaveAndResetWindowScale(win, out savedScale);

            try
            {
                MachineryTabs tabs = GetTabs(bay);
                if (tabs == null)
                {
                    GameGridInventory first = win.childElement as GameGridInventory;
                    if (first == null) return addedGrids;

                    win.Detach(first);
                    tabs = new MachineryTabs();
                    tabs.AddTab(DefaultTabName(0), MachineHelper.WrapInIntake(first, true));
                    MachineryPanel panel = MachineHelper.Panel(
                        LocHelper.GetLocalizedMechanic("type_storage", new object[0]),
                        tabs,
                        "storage",
                        true
                    );
                    win.Attach(new MachineryPanelRow(new MachineryPanel[] { panel }));
                    HookMachineBaySpriteCallbacks(bay, first);
                }

                // Preserve trailing special mod tabs (e.g. VanillaGunExpansion's vge_chip_page) at the very end.
                List<PixelElement> liftedSpecialPages = null;
                while (tabs.count > 0)
                {
                    PixelElement lastPage = tabs.GetPage(tabs.count - 1);
                    if (!IsSpecialModTab(GetGridFromPage(lastPage))) break;
                    if (liftedSpecialPages == null) liftedSpecialPages = new List<PixelElement>();
                    tabs.Detach(lastPage);
                    liftedSpecialPages.Add(lastPage);
                }

                GameGridInventory template = GetGridFromPage(tabs.GetPage(0));
                if (template == null)
                {
                    if (liftedSpecialPages != null)
                    {
                        for (int r = liftedSpecialPages.Count - 1; r >= 0; r--)
                            tabs.AddTab(null, liftedSpecialPages[r]);
                    }
                    return addedGrids;
                }

                int width;
                int height;
                if (!GetBayGridSize(bay.identifier, out width, out height))
                {
                    if (liftedSpecialPages != null)
                    {
                        for (int r = liftedSpecialPages.Count - 1; r >= 0; r--)
                            tabs.AddTab(null, liftedSpecialPages[r]);
                    }
                    return addedGrids;
                }

                string templateInvId = !string.IsNullOrEmpty(template.identifier)
                    ? template.identifier
                    : (IsHiddenSmugglerSupportedBay(bay.identifier) ? "smuggler_bay" : null);
                if (!string.IsNullOrEmpty(templateInvId) && string.IsNullOrEmpty(template.identifier))
                {
                    template.identifier = templateInvId;
                }

                for (int i = 0; i < count; i++)
                {
                    GameGridInventory next = new GameGridInventory(width, height).SetMachineryStyle();
                    if (!string.IsNullOrEmpty(templateInvId))
                    {
                        next.identifier = templateInvId;
                    }
                    next.mayInventoryAddItemFunc = template.mayInventoryAddItemFunc;
                    HookMachineBaySpriteCallbacks(bay, next);
                    tabs.AddTab(DefaultTabName(tabs.count), MachineHelper.WrapInIntake(next, true));
                    addedGrids.Add(next);
                }

                if (liftedSpecialPages != null)
                {
                    for (int r = liftedSpecialPages.Count - 1; r >= 0; r--)
                    {
                        tabs.AddTab(null, liftedSpecialPages[r]);
                    }
                }

                ApplyPageShapes(bay);
                StorageExpansionHelper.InitTabNames(bay);
                EnsureHeaderButton(bay);

                MachineryPanelRow row = win.childElement as MachineryPanelRow;
                if (row != null) row.Validate();
                win.Validate();
            }
            finally
            {
                if (wasScaled)
                {
                    RestoreWindowScale(win, savedScale, true);
                    win.Validate();
                }
            }

            return addedGrids;
        }

        public static void SetExtraTabsTag(GameItem bay, int extraTabs)
        {
            if (bay == null) return;
            int val = extraTabs < 0 ? 0 : extraTabs;
            bay.ModifyTag(StorageExpansionHelper.STORAGE_EXPANSION_TABS_INT, delegate(TagState state)
            {
                if (val > 0)
                {
                    state.Enable().SetInt(val);
                }
                else
                {
                    state.Disable().SetInt(0);
                }
            }, false);
        }

        public static void OpenPageMergeConfirm(GameItem bay)
        {
            if (bay == null || bay.contentWindow == null) return;
            if (GameMaster.current != null && GameMaster.current.InCombat()) return;

            int idxA, idxB;
            if (!FindMergeableTabPair(bay, out idxA, out idxB))
            {
                EnsureHeaderButton(bay);
                return;
            }

            int baseW, baseH, expW, expH, offsetX, offsetY;
            if (!GetExpandedBayLayout(bay.identifier, out baseW, out baseH, out expW, out expH, out offsetX, out offsetY))
                return;

            List<GameGridInventory> grids = GetAllGrids(bay);
            string nameA = DisplayTabName(bay, idxA);
            string nameB = DisplayTabName(bay, idxB);
            int itemsA = CountGridItems(grids[idxA]);
            int itemsB = CountGridItems(grids[idxB]);

            GenericConfirmationUIManager ui = GenericConfirmationUIManager.Instance;
            if (ui == null)
            {
                ExecutePageMerge(bay, idxA, idxB);
                return;
            }

            string bodyFmt = ModEntry.L(
                "confirm_page_merge_body",
                "Merge tabs \"{0}\" ({1} item(s)) and \"{2}\" ({3} item(s)) into 1 expanded page ({4}x{5} -> {6}x{7})?\n\nAll items will keep their layout. Remaining unmerged tabs will show locked cells on the unused half until paired.",
                "確定要將分頁「{0}」（{1} 件物品）與「{2}」（{3} 件物品）合併為 1 個雙倍單頁（{4}×{5} → {6}×{7}）嗎？\n\n所有物品會完整保留並平移擺放；其餘未合併分頁的空出區域將以鎖定格填充，直到再次 2 合 1 解鎖。",
                "确定要将分页「{0}」（{1} 件物品）与「{2}」（{3} 件物品）合并为 1 个双倍单页（{4}×{5} → {6}×{7}）吗？\n\n所有物品会完整保留并平移摆放；其余未合并分页的空出区域将以锁定格填充，直到再次 2 合 1 解锁。"
            );
            string confirmText = ModEntry.L("confirm_page_merge_yes", "Merge Tabs", "合併分頁", "合并分页");
            string cancelText = ModEntry.L("confirm_merge_no", "Cancel", "取消", "取消");

            string bodyText = string.Format(
                bodyFmt.Replace("\\n", "\n"),
                nameA, itemsA, nameB, itemsB, baseW, baseH, expW, expH
            );

            GameItem capturedBay = bay;
            int capturedA = idxA;
            int capturedB = idxB;

            ui.OpenPanel(
                bodyText,
                confirmText,
                cancelText,
                delegate()
                {
                    ExecutePageMerge(capturedBay, capturedA, capturedB);
                },
                null
            );
        }

        private static void TryTransferItemForPageMerge(
            GameItem item,
            GameGridInventory srcGrid,
            GameGridInventory dstGrid,
            bool keepOrientation,
            Dictionary<GameItem, SlotMarker> origSlots,
            HashSet<GameItem> preExistingDst,
            List<MoveRollbackRecord> moveRecords,
            List<StackRollbackRecord> stackRecords,
            List<SplitRollbackRecord> splitRecords)
        {
            int safety = 0;
            while (item != null && item.parentInventory == srcGrid && item.unitCount > 0 && safety < 64)
            {
                safety++;
                SlotMarker marker = dstGrid.TryFindOneValidInventorySlot(item, keepOrientation);
                if (marker == null || !marker.IsValid()) break;

                // Never overwrite marker.numTransfer (which enforces max stack capacity on targetItem!).
                int allowed = marker.numTransfer;
                if (allowed <= 0) break;
                if (allowed > item.unitCount) allowed = item.unitCount;

                SlotMarker origSlot;
                origSlots.TryGetValue(item, out origSlot);

                GameItem stackTarget = marker.targetItem;
                int beforeUnits = item.unitCount;
                int moved = marker.TryAcceptOnce(allowed);
                if (moved <= 0) break;

                if (stackTarget != null)
                {
                    StackRollbackRecord sr = new StackRollbackRecord();
                    sr.Source = item;
                    sr.Target = stackTarget;
                    sr.Amount = moved;
                    sr.OrigGrid = srcGrid;
                    sr.OrigSlot = origSlot;
                    stackRecords.Add(sr);
                }
                else if (moved < beforeUnits)
                {
                    GameItem foundClone = null;
                    if (dstGrid.childItems != null)
                    {
                        for (int ci = dstGrid.childItems.Count - 1; ci >= 0; ci--)
                        {
                            GameItem cand = dstGrid.childItems[ci];
                            if (cand != null && cand != item && !preExistingDst.Contains(cand))
                            {
                                foundClone = cand;
                                preExistingDst.Add(cand);
                                break;
                            }
                        }
                    }
                    if (foundClone != null)
                    {
                        SplitRollbackRecord sp = new SplitRollbackRecord();
                        sp.Source = item;
                        sp.SplitClone = foundClone;
                        sp.OrigGrid = srcGrid;
                        sp.OrigSlot = origSlot;
                        splitRecords.Add(sp);
                    }
                }
                else
                {
                    MoveRollbackRecord mr = new MoveRollbackRecord();
                    mr.Item = item;
                    mr.OrigGrid = srcGrid;
                    mr.DstGrid = dstGrid;
                    mr.OrigSlot = origSlot;
                    moveRecords.Add(mr);
                    preExistingDst.Add(item);
                }
            }
        }

        private static void RestoreItemToOrigGrid(GameItem item, GameGridInventory origGrid, SlotMarker origSlot)
        {
            if (item == null || origGrid == null || item.parentInventory == origGrid) return;
            if (item.parentInventory != null)
            {
                item.parentInventory.Expel(item);
            }
            if (origSlot != null)
            {
                origSlot.item = item;
                origSlot.inventory = origGrid;
                origSlot.targetItem = null;
                origSlot.numTransfer = item.unitCount;
                origSlot.AcceptUnchecked();
            }
            if (item.parentInventory != origGrid)
            {
                GraphUtils.TryAcceptAll(origGrid, item, item.unitCount);
            }
        }

        private static void RollbackPageMergeTransfers(
            GameGridInventory gridA,
            GameGridInventory gridB,
            List<MoveRollbackRecord> moveRecords,
            List<StackRollbackRecord> stackRecords,
            List<SplitRollbackRecord> splitRecords)
        {
            // Restore whole-item moves first so partially stacked + moved sources are back in their original grids.
            for (int i = moveRecords.Count - 1; i >= 0; i--)
            {
                MoveRollbackRecord mr = moveRecords[i];
                if (mr == null || mr.Item == null) continue;
                GameGridInventory dGrid = (mr.DstGrid != null) ? mr.DstGrid : gridA;
                GameGridInventory oGrid = (mr.OrigGrid != null) ? mr.OrigGrid : gridB;
                if (dGrid != null && mr.Item.parentInventory == dGrid)
                {
                    dGrid.Expel(mr.Item);
                }
                else if (mr.Item.parentInventory != null && mr.Item.parentInventory != oGrid)
                {
                    mr.Item.parentInventory.Expel(mr.Item);
                }
                RestoreItemToOrigGrid(mr.Item, oGrid, mr.OrigSlot);
            }

            for (int i = splitRecords.Count - 1; i >= 0; i--)
            {
                SplitRollbackRecord sp = splitRecords[i];
                if (sp == null || sp.SplitClone == null || sp.Source == null) continue;
                GameGridInventory oGrid = (sp.OrigGrid != null) ? sp.OrigGrid : gridB;
                int units = sp.SplitClone.unitCount;
                if (units > 0)
                {
                    SlotMarker.StackItemUnchecked(sp.SplitClone, sp.Source, units);
                }
                if (sp.SplitClone.unitCount <= 0)
                {
                    sp.SplitClone.Destroy();
                }
                RestoreItemToOrigGrid(sp.Source, oGrid, sp.OrigSlot);
            }

            for (int i = stackRecords.Count - 1; i >= 0; i--)
            {
                StackRollbackRecord sr = stackRecords[i];
                if (sr == null || sr.Source == null || sr.Target == null || sr.Amount <= 0) continue;
                GameGridInventory oGrid = (sr.OrigGrid != null) ? sr.OrigGrid : gridB;
                SlotMarker.StackItemUnchecked(sr.Target, sr.Source, sr.Amount);
                RestoreItemToOrigGrid(sr.Source, oGrid, sr.OrigSlot);
            }
        }

        public static void ExecutePageMerge(GameItem bay, int idxA, int idxB)
        {
            if (IsDestroyed(bay) || bay.parentInventory == null) return;
            if (GameMaster.current != null && GameMaster.current.InCombat()) return;
            if (!GeneralHelper.IsItemOwned(bay) || IsInTrash(bay) || IsOnCounter(bay) || IsLockedOrAppraising(bay))
                return;

            int baseW, baseH, expW, expH, offsetX, offsetY;
            if (!GetExpandedBayLayout(bay.identifier, out baseW, out baseH, out expW, out expH, out offsetX, out offsetY))
                return;

            try
            {
                PixelWindow win = bay.contentWindow;
                MachineryTabs oldTabs = GetTabs(bay);
                if (oldTabs == null) return;

                List<GameGridInventory> grids = GetAllGrids(bay);
                if (grids.Count < 2) return;
                if (idxA < 0 || idxA >= grids.Count || idxB < 0 || idxB >= grids.Count || idxA == idxB) return;

                List<int> tiers = GetPageTiers(bay, grids.Count);
                if (tiers[idxA] != 1 || tiers[idxB] != 1) return;

                GameGridInventory gridA = grids[idxA];
                GameGridInventory gridB = grids[idxB];
                if (gridA == null || gridB == null) return;

                // Capture custom tab names before modifying tab structure.
                List<string> oldNames = new List<string>();
                for (int i = 0; i < grids.Count; i++)
                {
                    oldNames.Add(StorageExpansionHelper.GetTabName(bay, i));
                }

                // Snapshot gridB items and their exact original slots for atomic rollback safety,
                // sorted largest-first to avoid Tetris fragmentation inside the second half.
                List<GameItem> snapshot = new List<GameItem>();
                Dictionary<GameItem, SlotMarker> origSlots = new Dictionary<GameItem, SlotMarker>();
                if (gridB.childItems != null && gridB.childItems.Count > 0)
                {
                    for (int j = 0; j < gridB.childItems.Count; j++)
                    {
                        GameItem it = gridB.childItems[j];
                        if (it == null || it.parentInventory != gridB) continue;
                        snapshot.Add(it);
                        SlotMarker orig = gridB.GetItemInventorySlot(it);
                        if (orig != null) origSlots[it] = orig;
                    }
                    snapshot.Sort(delegate(GameItem a, GameItem b)
                    {
                        int cmp = EstimateItemPixelArea(b).CompareTo(EstimateItemPixelArea(a));
                        if (cmp != 0) return cmp;
                        return EstimateItemMaxSide(b).CompareTo(EstimateItemMaxSide(a));
                    });
                }

                HashSet<GameItem> preExistingGridA = new HashSet<GameItem>();
                if (gridA.childItems != null)
                {
                    for (int j = 0; j < gridA.childItems.Count; j++)
                    {
                        if (gridA.childItems[j] != null) preExistingGridA.Add(gridA.childItems[j]);
                    }
                }

                List<MoveRollbackRecord> moveRecords = new List<MoveRollbackRecord>();
                List<StackRollbackRecord> stackRecords = new List<StackRollbackRecord>();
                List<SplitRollbackRecord> splitRecords = new List<SplitRollbackRecord>();

                // Step 1: Temporarily lock the first half of gridA so gridB items stay cleanly separated
                // in the second half (respecting stack caps and keeping orientation).
                if (snapshot.Count > 0)
                {
                    string secondHalfOnly = BuildSecondHalfOnlyShape(baseW, baseH, expW, expH);
                    gridA.SetShape(secondHalfOnly, expW);

                    for (int j = 0; j < snapshot.Count; j++)
                    {
                        TryTransferItemForPageMerge(
                            snapshot[j], gridB, gridA, true,
                            origSlots, preExistingGridA, moveRecords, stackRecords, splitRecords
                        );
                    }
                }

                // Step 2: Unlock full expW x expH on gridA; retry any leftover gridB items
                // (first preserving orientation, then allowing rotation) without ever exceeding stack caps.
                gridA.renderDynamicBackground = false;
                gridA.SetShape(expW, expH);

                if (CountGridItems(gridB) > 0)
                {
                    for (int j = 0; j < snapshot.Count; j++)
                    {
                        TryTransferItemForPageMerge(
                            snapshot[j], gridB, gridA, true,
                            origSlots, preExistingGridA, moveRecords, stackRecords, splitRecords
                        );
                    }
                }
                if (CountGridItems(gridB) > 0)
                {
                    for (int j = 0; j < snapshot.Count; j++)
                    {
                        TryTransferItemForPageMerge(
                            snapshot[j], gridB, gridA, false,
                            origSlots, preExistingGridA, moveRecords, stackRecords, splitRecords
                        );
                    }
                }

                // Step 3: Strict safety check — if any item remained in gridB, roll back EVERY transfer
                // to its exact original slot in gridB BEFORE restoring gridA's shape!
                if (CountGridItems(gridB) > 0)
                {
                    Debug.LogError("[BayMerger] Aborted page merge because items remained in absorbed tab; rolling back transfers.");
                    RollbackPageMergeTransfers(gridA, gridB, moveRecords, stackRecords, splitRecords);
                    ApplyPageShapes(bay);
                    if (OverlayHandler.current != null) OverlayHandler.current.UpdateInventoryStateUI();
                    return;
                }

                // Step 4: Build surviving lists (idxA becomes tier 2; idxB is removed).
                List<GameGridInventory> survivingGrids = new List<GameGridInventory>();
                List<int> survivingTiers = new List<int>();
                List<string> survivingNames = new List<string>();
                int newSelectedIdx = 0;

                Vector3 savedScale;
                bool wasScaled = SaveAndResetWindowScale(win, out savedScale);
                PixelElement oldRoot = win.childElement;

                List<PixelElement> liftedSpecialPages = null;

                try
                {
                    // Lift trailing special mod tabs (e.g. VanillaGunExpansion's vge_chip_page) before detaching oldRoot.
                    while (oldTabs.count > 0)
                    {
                        PixelElement lastPage = oldTabs.GetPage(oldTabs.count - 1);
                        if (!IsSpecialModTab(GetGridFromPage(lastPage))) break;
                        if (liftedSpecialPages == null) liftedSpecialPages = new List<PixelElement>();
                        oldTabs.Detach(lastPage);
                        liftedSpecialPages.Add(lastPage);
                    }

                    for (int i = 0; i < grids.Count; i++)
                    {
                        if (i == idxB) continue;

                        // Detach surviving grid from its old MachineryIntake so it isn't orphaned or destroyed.
                        PixelElement oldPage = oldTabs.GetPage(i);
                        MachineryIntake oldIntake = oldPage as MachineryIntake;
                        if (oldIntake != null)
                        {
                            oldIntake.Detach(grids[i]);
                        }

                        if (i == idxA)
                        {
                            newSelectedIdx = survivingGrids.Count;
                            survivingTiers.Add(2);
                        }
                        else
                        {
                            survivingTiers.Add(tiers[i]);
                        }

                        survivingGrids.Add(grids[i]);
                        survivingNames.Add(oldNames[i]);
                    }

                    // Step 5: Rebuild window child hierarchy cleanly.
                    if (oldRoot != null)
                    {
                        win.Detach(oldRoot);
                    }

                    bool hasSpecialPages = liftedSpecialPages != null && liftedSpecialPages.Count > 0;
                    if (survivingGrids.Count == 1 && !hasSpecialPages)
                    {
                        win.Attach(survivingGrids[0]);
                        HookMachineBaySpriteCallbacks(bay, survivingGrids[0]);
                    }
                    else
                    {
                        MachineryTabs newTabs = new MachineryTabs();
                        for (int k = 0; k < survivingGrids.Count; k++)
                        {
                            string cap = string.IsNullOrEmpty(survivingNames[k])
                                ? DefaultTabName(k)
                                : survivingNames[k];
                            newTabs.AddTab(cap, MachineHelper.WrapInIntake(survivingGrids[k], true));
                            HookMachineBaySpriteCallbacks(bay, survivingGrids[k]);
                        }
                        if (hasSpecialPages)
                        {
                            for (int r = liftedSpecialPages.Count - 1; r >= 0; r--)
                            {
                                newTabs.AddTab(null, liftedSpecialPages[r]);
                            }
                        }
                        MachineryPanel panel = MachineHelper.Panel(
                            LocHelper.GetLocalizedMechanic("type_storage", new object[0]),
                            newTabs,
                            "storage",
                            true
                        );
                        win.Attach(new MachineryPanelRow(new MachineryPanel[] { panel }));
                        newTabs.Select(newSelectedIdx, false);
                    }

                    // Step 5b: Destroy detached UI hierarchy & absorbed gridB to prevent GameObject & MachineryTabs.all leaks.
                    UnhookMachineBaySpriteCallback(gridB);
                    if (oldRoot != null && oldRoot.handler != null && oldRoot.handler.gameObject != null)
                    {
                        Transform oldRootTx = oldRoot.handler.transform;
                        bool safeToDestroy = true;
                        for (int k = 0; k < survivingGrids.Count; k++)
                        {
                            if (survivingGrids[k] != null && survivingGrids[k].handler != null
                                && survivingGrids[k].handler.transform.IsChildOf(oldRootTx))
                            {
                                safeToDestroy = false;
                                break;
                            }
                        }
                        if (safeToDestroy && hasSpecialPages)
                        {
                            for (int r = 0; r < liftedSpecialPages.Count; r++)
                            {
                                if (liftedSpecialPages[r] != null && liftedSpecialPages[r].handler != null
                                    && liftedSpecialPages[r].handler.transform.IsChildOf(oldRootTx))
                                {
                                    safeToDestroy = false;
                                    break;
                                }
                            }
                        }
                        if (safeToDestroy)
                        {
                            UnityEngine.Object.Destroy(oldRoot.handler.gameObject);
                        }
                    }

                    // Step 6: Persist tiers, extra tab count, compacted custom tab names (including 1-tab collapse),
                    // and remembered active tab selection.
                    SetPageTiers(bay, survivingTiers);
                    SetExtraTabsTag(bay, survivingGrids.Count - GetBaseTabCount(bay));

                    if (survivingGrids.Count == 1)
                    {
                        string keptName = (survivingNames.Count > 0 && !string.IsNullOrEmpty(survivingNames[0]))
                            ? survivingNames[0].Replace('\n', ' ').Trim()
                            : string.Empty;
                        if (keptName.Length > StorageExpansionHelper.TAB_NAME_MAX_LENGTH)
                        {
                            keptName = keptName.Substring(0, StorageExpansionHelper.TAB_NAME_MAX_LENGTH);
                        }
                        bay.ModifyTag(StorageExpansionHelper.STORAGE_TAB_NAMES_STRING, delegate(TagState state)
                        {
                            if (!string.IsNullOrEmpty(keptName))
                                state.Enable().SetString(keptName);
                            else
                                state.Disable().SetString(string.Empty);
                        }, false);

                        bay.ModifyTag(GameItem.CONTENT_TABS_STRING, delegate(TagState state)
                        {
                            state.Disable().SetString(string.Empty);
                        }, false);
                    }
                    else
                    {
                        bay.ModifyTag(StorageExpansionHelper.STORAGE_TAB_NAMES_STRING, delegate(TagState state)
                        {
                            state.Disable().SetString(string.Empty);
                        }, false);
                        for (int k = 0; k < survivingNames.Count; k++)
                        {
                            if (!string.IsNullOrEmpty(survivingNames[k]))
                            {
                                StorageExpansionHelper.SetTabName(bay, k, survivingNames[k]);
                            }
                        }

                        string selStr = newSelectedIdx.ToString();
                        bay.ModifyTag(GameItem.CONTENT_TABS_STRING, delegate(TagState state)
                        {
                            state.Enable().SetString(selStr);
                        }, false);
                    }

                    ApplyPageShapes(bay);
                    StorageExpansionHelper.InitTabNames(bay);
                    EnsureHeaderButton(bay);
                    UpdateMachineBaySprite(bay);
                }
                finally
                {
                    if (wasScaled)
                    {
                        RestoreWindowScale(win, savedScale, true);
                        win.Validate();
                    }
                }

                if (EmporiumAudioPlayer.Instance != null && EmporiumAudioPlayer.Instance.ratchet != null)
                {
                    EmporiumAudioPlayer.Instance.ratchet.Play();
                }

                if (OverlayHandler.current != null)
                {
                    OverlayHandler.current.UpdateInventoryStateUI();
                }

                Debug.Log("[BayMerger] Merged 2 tabs into 1 expanded page on " + bay.identifier + " -> remaining tabs: " + survivingGrids.Count);
            }
            catch (Exception ex)
            {
                Debug.LogError("[BayMerger] ExecutePageMerge exception: " + ex);
            }
        }

        private static void RollbackTargetBayAddedTabs(
            GameItem dst,
            List<GameGridInventory> origDstGrids,
            List<GameGridInventory> addedDstGrids,
            bool dstOriginallyHadTabs,
            int dstOrigSelectedTab,
            List<int> dstOrigTiers,
            int dstOrigExtraTabs,
            bool dstOrigTabNamesEnabled,
            string dstOrigTabNamesRaw,
            bool dstOrigContentTabsEnabled,
            string dstOrigContentTabsRaw)
        {
            if (dst == null || dst.contentWindow == null || origDstGrids == null || origDstGrids.Count == 0)
                return;

            PixelWindow win = dst.contentWindow;
            Vector3 savedScale;
            bool wasScaled = SaveAndResetWindowScale(win, out savedScale);
            PixelElement curRoot = win.childElement;

            try
            {
                MachineryTabs curTabs = GetTabs(dst);
                List<PixelElement> liftedSpecialPages = null;
                if (curTabs != null)
                {
                    while (curTabs.count > 0)
                    {
                        PixelElement lastPage = curTabs.GetPage(curTabs.count - 1);
                        if (!IsSpecialModTab(GetGridFromPage(lastPage))) break;
                        if (liftedSpecialPages == null) liftedSpecialPages = new List<PixelElement>();
                        curTabs.Detach(lastPage);
                        liftedSpecialPages.Add(lastPage);
                    }

                    for (int i = 0; i < curTabs.count; i++)
                    {
                        PixelElement page = curTabs.GetPage(i);
                        MachineryIntake intake = page as MachineryIntake;
                        GameGridInventory g = GetGridFromPage(page);
                        if (intake != null && g != null && origDstGrids.Contains(g))
                        {
                            intake.Detach(g);
                        }
                    }
                }

                if (addedDstGrids != null)
                {
                    for (int i = 0; i < addedDstGrids.Count; i++)
                    {
                        UnhookMachineBaySpriteCallback(addedDstGrids[i]);
                    }
                }

                if (curRoot != null)
                {
                    win.Detach(curRoot);
                }

                bool hasSpecialPages = liftedSpecialPages != null && liftedSpecialPages.Count > 0;
                if (!dstOriginallyHadTabs && origDstGrids.Count == 1 && !hasSpecialPages)
                {
                    win.Attach(origDstGrids[0]);
                    HookMachineBaySpriteCallbacks(dst, origDstGrids[0]);
                }
                else
                {
                    MachineryTabs restoredTabs = new MachineryTabs();
                    for (int k = 0; k < origDstGrids.Count; k++)
                    {
                        restoredTabs.AddTab(DefaultTabName(k), MachineHelper.WrapInIntake(origDstGrids[k], true));
                        HookMachineBaySpriteCallbacks(dst, origDstGrids[k]);
                    }
                    if (hasSpecialPages)
                    {
                        for (int r = liftedSpecialPages.Count - 1; r >= 0; r--)
                        {
                            restoredTabs.AddTab(null, liftedSpecialPages[r]);
                        }
                    }
                    MachineryPanel panel = MachineHelper.Panel(
                        LocHelper.GetLocalizedMechanic("type_storage", new object[0]),
                        restoredTabs,
                        "storage",
                        true
                    );
                    win.Attach(new MachineryPanelRow(new MachineryPanel[] { panel }));
                    if (dstOrigSelectedTab >= 0 && dstOrigSelectedTab < origDstGrids.Count)
                    {
                        restoredTabs.Select(dstOrigSelectedTab, false);
                    }
                }

                if (curRoot != null && curRoot.handler != null && curRoot.handler.gameObject != null)
                {
                    Transform curRootTx = curRoot.handler.transform;
                    bool safeToDestroy = true;
                    for (int k = 0; k < origDstGrids.Count; k++)
                    {
                        if (origDstGrids[k] != null && origDstGrids[k].handler != null
                            && origDstGrids[k].handler.transform.IsChildOf(curRootTx))
                        {
                            safeToDestroy = false;
                            break;
                        }
                    }
                    if (safeToDestroy && hasSpecialPages)
                    {
                        for (int r = 0; r < liftedSpecialPages.Count; r++)
                        {
                            if (liftedSpecialPages[r] != null && liftedSpecialPages[r].handler != null
                                && liftedSpecialPages[r].handler.transform.IsChildOf(curRootTx))
                            {
                                safeToDestroy = false;
                                break;
                            }
                        }
                    }
                    if (safeToDestroy)
                    {
                        UnityEngine.Object.Destroy(curRoot.handler.gameObject);
                    }
                }

                SetPageTiers(dst, dstOrigTiers);
                SetExtraTabsTag(dst, dstOrigExtraTabs);
                dst.ModifyTag(StorageExpansionHelper.STORAGE_TAB_NAMES_STRING, delegate(TagState state)
                {
                    if (dstOrigTabNamesEnabled && !string.IsNullOrEmpty(dstOrigTabNamesRaw))
                        state.Enable().SetString(dstOrigTabNamesRaw);
                    else
                        state.Disable().SetString(string.Empty);
                }, false);
                dst.ModifyTag(GameItem.CONTENT_TABS_STRING, delegate(TagState state)
                {
                    if (dstOrigContentTabsEnabled && !string.IsNullOrEmpty(dstOrigContentTabsRaw))
                        state.Enable().SetString(dstOrigContentTabsRaw);
                    else
                        state.Disable().SetString(string.Empty);
                }, false);

                ApplyPageShapes(dst);
                StorageExpansionHelper.InitTabNames(dst);
                EnsureHeaderButton(dst);
                UpdateMachineBaySprite(dst);
            }
            finally
            {
                if (wasScaled)
                {
                    RestoreWindowScale(win, savedScale, true);
                    win.Validate();
                }
            }
        }

        public static void OpenMergeConfirm(GameItem src, GameItem dst)
        {
            if (!CanMergeBays(src, dst)) return;

            GenericConfirmationUIManager ui = GenericConfirmationUIManager.Instance;
            if (ui == null)
            {
                ExecuteMerge(src, dst);
                return;
            }

            List<GameGridInventory> srcGrids = GetAllGrids(src);
            List<GameGridInventory> dstGrids = GetAllGrids(dst);
            int srcTabs = srcGrids.Count;
            int dstTabs = dstGrids.Count;
            int srcItems = CountItems(srcGrids);
            int finalTabs = dstTabs + srcTabs;
            string srcName = string.IsNullOrEmpty(src.name) ? src.identifier : src.name;
            string dstName = string.IsNullOrEmpty(dst.name) ? dst.identifier : dst.name;

            string bodyText;
            if (src.identifier != dst.identifier)
            {
                int dstW, dstH;
                GetBayGridSize(dst.identifier, out dstW, out dstH);
                string crossFmt = ModEntry.L(
                    "confirm_merge_cross_body",
                    "Merge \"{0}\" ({1} tab(s), {2} item(s)) into target \"{5}\" ({3} tab(s), {6}x{7} per tab)?\n\nResult: \"{5}\" will have {4} tabs total. All items inside will be safely transferred and \"{0}\" will be consumed.",
                    "確定要將「{0}」（{1} 頁、內含 {2} 件物品）合併進目標「{5}」（{3} 頁，單頁 {6}×{7}）嗎？\n\n合併後目標「{5}」將擁有 {4} 頁，所有物品會安全轉移不遺失，來源「{0}」將會消耗。",
                    "确定要将「{0}」（{1} 页、内含 {2} 件物品）合并进目标「{5}」（{3} 页，单页 {6}×{7}）吗？\n\n合并后目标「{5}」将拥有 {4} 页，所有物品会安全转移不丢失，来源「{0}」将会消耗。"
                );
                bodyText = string.Format(
                    crossFmt.Replace("\\n", "\n"),
                    srcName, srcTabs, srcItems, dstTabs, finalTabs, dstName, dstW, dstH
                );
            }
            else
            {
                string bodyFmt = ModEntry.L(
                    "confirm_merge_body",
                    "Merge {0} ({1} tab(s), {2} item(s)) into target {0} ({3} tab(s))?\n\nResult: {4} tabs total. All items inside will be safely transferred and the dragged bay will be consumed.",
                    "確定要將「{0}」（{1} 頁、內含 {2} 件物品）合併進目標「{0}」（{3} 頁）嗎？\n\n合併後將擁有 {4} 頁，所有物品與位置會完整轉移，不會遺失，來源倉儲區將會消耗。",
                    "确定要将「{0}」（{1} 页、内含 {2} 件物品）合并进目标「{0}」（{3} 页）吗？\n\n合并后将拥有 {4} 页，所有物品与位置会完整转移，不会丢失，来源仓储区将会消耗。"
                );
                bodyText = string.Format(bodyFmt.Replace("\\n", "\n"), dstName, srcTabs, srcItems, dstTabs, finalTabs);
            }

            string confirmText = ModEntry.L("confirm_merge_yes", "Merge", "確認合併", "确认合并");
            string cancelText = ModEntry.L("confirm_merge_no", "Cancel", "取消", "取消");

            GameItem capturedSrc = src;
            GameItem capturedDst = dst;

            ui.OpenPanel(
                bodyText,
                confirmText,
                cancelText,
                delegate()
                {
                    ExecuteMerge(capturedSrc, capturedDst);
                },
                null
            );
        }

        public static void ExecuteMerge(GameItem src, GameItem dst)
        {
            if (!CanMergeBays(src, dst)) return;

            try
            {
                src.CloseContentWindow(true);

                List<GameGridInventory> srcGrids = GetAllGrids(src);
                if (srcGrids.Count == 0) return;

                List<GameGridInventory> origDstGrids = GetAllGrids(dst);
                MachineryTabs origDstTabsObj = GetTabs(dst);
                bool dstOriginallyHadTabs = origDstTabsObj != null;
                int dstOrigSelectedTab = (origDstTabsObj != null) ? origDstTabsObj.selected : 0;
                int dstOldTabs = GetTabCount(dst);
                int addCount = srcGrids.Count;
                int dstOrigExtraTabs = StorageExpansionHelper.GetExtraTabs(dst);

                TagState origNamesTag = dst.GetTagReadonly(StorageExpansionHelper.STORAGE_TAB_NAMES_STRING);
                bool dstOrigTabNamesEnabled = origNamesTag != null && origNamesTag.valueEnabled;
                string dstOrigTabNamesRaw = (origNamesTag != null) ? origNamesTag.valueString : string.Empty;

                TagState origContentTag = dst.GetTagReadonly(GameItem.CONTENT_TABS_STRING);
                bool dstOrigContentTabsEnabled = origContentTag != null && origContentTag.valueEnabled;
                string dstOrigContentTabsRaw = (origContentTag != null) ? origContentTag.valueString : string.Empty;

                // Capture source tab names and both bays' page tiers before modifying anything.
                List<int> dstTiers = GetPageTiers(dst, dstOldTabs);
                List<int> srcTiers = GetPageTiers(src, addCount);

                List<string> srcTabNames = new List<string>();
                for (int i = 0; i < srcGrids.Count; i++)
                {
                    srcTabNames.Add(StorageExpansionHelper.GetTabName(src, i));
                }

                // Expand target bay by addCount new tabs.
                List<GameGridInventory> newDstGrids = AddTabs(dst, addCount);
                if (newDstGrids.Count < addCount)
                {
                    Debug.LogError("[BayMerger] Failed to add expected tabs to target bay; aborting merge safely.");
                    return;
                }

                // Persist combined page tiers & apply shapes BEFORE transferring items
                // so any 2x pages from src already have expW x expH dimensions in dst.
                List<int> combinedTiers = new List<int>(dstTiers);
                combinedTiers.AddRange(srcTiers);
                SetPageTiers(dst, combinedTiers);
                ApplyPageShapes(dst);

                // Update target's persisted extra-tab count immediately so even partial state is save-safe.
                int dstNewTotalTabs = GetTabCount(dst);
                SetExtraTabsTag(dst, dstNewTotalTabs - GetBaseTabCount(dst));

                // Track original slots & transfers for atomic rollback safety (critical when merging larger
                // Multi-Storage Unit 15x20 into smaller Compact Stash 12x12).
                Dictionary<GameItem, SlotMarker> origSlots = new Dictionary<GameItem, SlotMarker>();
                Dictionary<GameGridInventory, HashSet<GameItem>> preExistingByDst =
                    new Dictionary<GameGridInventory, HashSet<GameItem>>();
                List<GameGridInventory> allDstGrids = GetAllGrids(dst);
                for (int di = 0; di < allDstGrids.Count; di++)
                {
                    GameGridInventory dg = allDstGrids[di];
                    if (dg == null || preExistingByDst.ContainsKey(dg)) continue;
                    HashSet<GameItem> existing = new HashSet<GameItem>();
                    if (dg.childItems != null)
                    {
                        for (int ci = 0; ci < dg.childItems.Count; ci++)
                        {
                            if (dg.childItems[ci] != null) existing.Add(dg.childItems[ci]);
                        }
                    }
                    preExistingByDst[dg] = existing;
                }

                List<MoveRollbackRecord> moveRecords = new List<MoveRollbackRecord>();
                List<StackRollbackRecord> stackRecords = new List<StackRollbackRecord>();
                List<SplitRollbackRecord> splitRecords = new List<SplitRollbackRecord>();

                // Pass 1: Transfer items tab-by-tab, preserving exact grid position and rotation when unlocked bounds fit.
                for (int k = 0; k < srcGrids.Count; k++)
                {
                    GameGridInventory sGrid = srcGrids[k];
                    GameGridInventory dGrid = newDstGrids[k];
                    if (sGrid == null || dGrid == null || sGrid.childItems == null) continue;

                    HashSet<GameItem> preExistingDst;
                    if (!preExistingByDst.TryGetValue(dGrid, out preExistingDst))
                    {
                        preExistingDst = new HashSet<GameItem>();
                        preExistingByDst[dGrid] = preExistingDst;
                    }

                    int srcUnlW, srcUnlH, dstUnlW, dstUnlH;
                    GetUnlockedTabDimensions(src.identifier, srcTiers[k], out srcUnlW, out srcUnlH);
                    GetUnlockedTabDimensions(dst.identifier, srcTiers[k], out dstUnlW, out dstUnlH);

                    int cellPx = (UISettings.current != null && UISettings.current.gridSize > 0)
                        ? UISettings.current.gridSize
                        : 16;
                    bool sameGridGeometry = (sGrid.widthPixels == dGrid.widthPixels)
                        && (sGrid.heightPixels == dGrid.heightPixels)
                        && (sGrid.renderDynamicBackground == dGrid.renderDynamicBackground);
                    bool unlockedBoundsFit = (srcUnlW <= dstUnlW)
                        && (srcUnlH <= dstUnlH)
                        && (dGrid.widthPixels >= dstUnlW * cellPx)
                        && (dGrid.heightPixels >= dstUnlH * cellPx);

                    List<GameItem> snapshot = new List<GameItem>();
                    for (int j = 0; j < sGrid.childItems.Count; j++)
                    {
                        GameItem it = sGrid.childItems[j];
                        if (it == null || it.parentInventory != sGrid) continue;
                        snapshot.Add(it);
                        SlotMarker orig = sGrid.GetItemInventorySlot(it);
                        if (orig != null) origSlots[it] = orig;
                    }

                    if (sameGridGeometry || unlockedBoundsFit)
                    {
                        for (int j = 0; j < snapshot.Count; j++)
                        {
                            GameItem item = snapshot[j];
                            if (item == null || item.parentInventory != sGrid) continue;

                            // Build a separate SlotMarker instance so mutating marker.inventory never corrupts origSlots[item].
                            SlotMarker xferMarker = sGrid.GetItemInventorySlot(item);
                            if (xferMarker != null && xferMarker.IsValid())
                            {
                                xferMarker.item = item;
                                xferMarker.inventory = dGrid;
                                xferMarker.targetItem = null;
                                xferMarker.numTransfer = item.unitCount;
                                int moved = xferMarker.TryAcceptOnce(-1);
                                if (moved > 0 && item.parentInventory == dGrid)
                                {
                                    MoveRollbackRecord mr = new MoveRollbackRecord();
                                    mr.Item = item;
                                    mr.OrigGrid = sGrid;
                                    mr.DstGrid = dGrid;
                                    SlotMarker origSlot;
                                    origSlots.TryGetValue(item, out origSlot);
                                    mr.OrigSlot = origSlot;
                                    moveRecords.Add(mr);
                                    preExistingDst.Add(item);
                                }
                            }
                        }
                    }

                    // Safe validated largest-first fallback when geometry is smaller (e.g. 15x20 -> 12x12) or exact transfer didn't move item.
                    if (CountGridItems(sGrid) > 0)
                    {
                        snapshot.Sort(delegate(GameItem a, GameItem b)
                        {
                            int cmp = EstimateItemPixelArea(b).CompareTo(EstimateItemPixelArea(a));
                            if (cmp != 0) return cmp;
                            return EstimateItemMaxSide(b).CompareTo(EstimateItemMaxSide(a));
                        });

                        for (int j = 0; j < snapshot.Count; j++)
                        {
                            GameItem item = snapshot[j];
                            if (item == null || item.parentInventory != sGrid) continue;
                            TryTransferItemForPageMerge(
                                item, sGrid, dGrid, true,
                                origSlots, preExistingDst, moveRecords, stackRecords, splitRecords
                            );
                        }
                        if (CountGridItems(sGrid) > 0)
                        {
                            for (int j = 0; j < snapshot.Count; j++)
                            {
                                GameItem item = snapshot[j];
                                if (item == null || item.parentInventory != sGrid) continue;
                                TryTransferItemForPageMerge(
                                    item, sGrid, dGrid, false,
                                    origSlots, preExistingDst, moveRecords, stackRecords, splitRecords
                                );
                            }
                        }
                    }
                }

                // Pass 2: If merging a larger bay (e.g. 15x20) into a smaller bay (e.g. 12x12) left overflow items on a tab,
                // spill overflow items into any other newly added tabs first, then any existing target tabs.
                if (CountItems(srcGrids) > 0)
                {
                    List<GameGridInventory> fallbackTargets = new List<GameGridInventory>();
                    for (int ni = 0; ni < newDstGrids.Count; ni++)
                    {
                        if (newDstGrids[ni] != null) fallbackTargets.Add(newDstGrids[ni]);
                    }
                    for (int oi = 0; oi < origDstGrids.Count; oi++)
                    {
                        if (origDstGrids[oi] != null && !fallbackTargets.Contains(origDstGrids[oi]))
                            fallbackTargets.Add(origDstGrids[oi]);
                    }

                    for (int k = 0; k < srcGrids.Count; k++)
                    {
                        GameGridInventory sGrid = srcGrids[k];
                        if (CountGridItems(sGrid) <= 0) continue;

                        List<GameItem> leftover = new List<GameItem>(sGrid.childItems);
                        leftover.Sort(delegate(GameItem a, GameItem b)
                        {
                            int cmp = EstimateItemPixelArea(b).CompareTo(EstimateItemPixelArea(a));
                            if (cmp != 0) return cmp;
                            return EstimateItemMaxSide(b).CompareTo(EstimateItemMaxSide(a));
                        });

                        for (int li = 0; li < leftover.Count; li++)
                        {
                            GameItem item = leftover[li];
                            if (item == null || item.parentInventory != sGrid) continue;

                            for (int rotPass = 0; rotPass < 2 && item.parentInventory == sGrid; rotPass++)
                            {
                                bool keepOri = (rotPass == 0);
                                for (int fi = 0; fi < fallbackTargets.Count && item.parentInventory == sGrid; fi++)
                                {
                                    GameGridInventory fbGrid = fallbackTargets[fi];
                                    HashSet<GameItem> preSet;
                                    if (!preExistingByDst.TryGetValue(fbGrid, out preSet))
                                    {
                                        preSet = new HashSet<GameItem>();
                                        preExistingByDst[fbGrid] = preSet;
                                    }
                                    TryTransferItemForPageMerge(
                                        item, sGrid, fbGrid, keepOri,
                                        origSlots, preSet, moveRecords, stackRecords, splitRecords
                                    );
                                }
                            }
                        }
                    }
                }

                // Transfer any items from special mod tabs (e.g. VanillaGunExpansion's vge_chip_page)
                // and preserve the higher chip-page upgrade level before destroying src.
                GameGridInventory srcSpecial = GetSpecialModTabGrid(src);
                GameGridInventory dstSpecial = GetSpecialModTabGrid(dst);
                if (srcSpecial != null && dstSpecial != null && CountItems(srcGrids) == 0)
                {
                    TagState srcChipTag = src.GetTagReadonly("VGE_CHIP_PAGE_INT");
                    TagState dstChipTag = dst.GetTagReadonly("VGE_CHIP_PAGE_INT");
                    int srcChipLv = (srcChipTag != null && srcChipTag.valueEnabled) ? srcChipTag.GetInt() : 0;
                    int dstChipLv = (dstChipTag != null && dstChipTag.valueEnabled) ? dstChipTag.GetInt() : 0;
                    if (srcChipLv > dstChipLv)
                    {
                        int targetLv = srcChipLv;
                        dst.ModifyTag("VGE_CHIP_PAGE_INT", delegate(TagState st)
                        {
                            st.Enable().SetInt(targetLv);
                        }, false);
                        dstSpecial.SetShape(17, 2 + targetLv);
                    }

                    if (srcSpecial.childItems != null && srcSpecial.childItems.Count > 0)
                    {
                        List<GameItem> chipSnap = new List<GameItem>(srcSpecial.childItems);
                        for (int j = 0; j < chipSnap.Count; j++)
                        {
                            GameItem chip = chipSnap[j];
                            if (chip == null || chip.parentInventory != srcSpecial) continue;
                            GraphUtils.TryAcceptAll(dstSpecial, chip, chip.unitCount);
                            if (chip.parentInventory == srcSpecial && EmporiumEntry.Instance != null)
                            {
                                if (EmporiumEntry.Instance.invElement != null)
                                    GraphUtils.TryAcceptAll(EmporiumEntry.Instance.invElement, chip, chip.unitCount);
                                if (chip.parentInventory == srcSpecial && EmporiumEntry.Instance.backInvinvElement != null)
                                    GraphUtils.TryAcceptAll(EmporiumEntry.Instance.backInvinvElement, chip, chip.unitCount);
                            }
                        }
                    }
                }

                // Strict atomic safety verification: if any item still remained in src (e.g. merging a packed 15x20 bay
                // into a 12x12 bay with insufficient space), roll back ALL transfers AND added tabs cleanly!
                int remaining = CountItems(srcGrids) + CountGridItems(srcSpecial);
                if (remaining > 0)
                {
                    Debug.LogWarning("[BayMerger] Target bay had insufficient grid space for " + remaining + " item(s); atomically rolling back merge.");
                    RollbackPageMergeTransfers(null, null, moveRecords, stackRecords, splitRecords);
                    RollbackTargetBayAddedTabs(
                        dst, origDstGrids, newDstGrids, dstOriginallyHadTabs, dstOrigSelectedTab,
                        dstTiers, dstOrigExtraTabs,
                        dstOrigTabNamesEnabled, dstOrigTabNamesRaw,
                        dstOrigContentTabsEnabled, dstOrigContentTabsRaw
                    );
                    if (OverlayHandler.current != null) OverlayHandler.current.UpdateInventoryStateUI();

                    if (GenericConfirmationUIManager.Instance != null)
                    {
                        int dstW, dstH;
                        GetBayGridSize(dst.identifier, out dstW, out dstH);
                        string srcDisplay = string.IsNullOrEmpty(src.name) ? src.identifier : src.name;
                        string dstDisplay = string.IsNullOrEmpty(dst.name) ? dst.identifier : dst.name;
                        string overflowFmt = ModEntry.L(
                            "merge_overflow_body",
                            "Target \"{0}\" ({1}x{2} per tab) does not have enough space to fit all items from \"{3}\".\n\nMerge was safely cancelled with no changes. Try dragging the smaller bay onto the larger bay, or free up some items first.",
                            "目標「{0}」（單頁 {1}×{2}）空間不足以容納來源「{3}」內的所有物品。\n\n已安全取消合併（無任何物品變動）；建議改將小暗格拖曳合併進多功能收納倉，或先騰出部分物品。",
                            "目标「{0}」（单页 {1}×{2}）空间不足以容纳来源「{3}」内的所有物品。\n\n已安全取消合并（无任何物品变动）；建议改将小暗格拖拽合并进多功能收纳仓，或先腾出部分物品。"
                        );
                        string okLabel = ModEntry.L("merge_overflow_ok", "OK", "確定", "确定");
                        GenericConfirmationUIManager.Instance.OpenPanelSingleButton(
                            string.Format(overflowFmt.Replace("\\n", "\n"), dstDisplay, dstW, dstH, srcDisplay),
                            okLabel,
                            null
                        );
                    }
                    return;
                }

                // Copy custom tab names from source bay onto the newly added tabs.
                for (int k = 0; k < srcTabNames.Count; k++)
                {
                    string customName = srcTabNames[k];
                    if (!string.IsNullOrEmpty(customName))
                    {
                        StorageExpansionHelper.SetTabName(dst, dstOldTabs + k, customName);
                    }
                }
                StorageExpansionHelper.InitTabNames(dst);
                EnsureHeaderButton(dst);

                // Preserve combined value, higher stolen heat (when both bays are stolen), update sprite, and destroy empty source bay.
                if (StolenHelper.IsStolenItem(src) && StolenHelper.IsStolenItem(dst))
                {
                    int srcHeat = StolenHelper.GetFoundChance(src);
                    int dstHeat = StolenHelper.GetFoundChance(dst);
                    if (srcHeat > dstHeat)
                    {
                        StolenHelper.SetHeat(dst, srcHeat);
                    }
                }
                dst.unitValue += src.unitValue;
                UpdateMachineBaySprite(dst);
                src.Destroy();

                EmporiumEntry counterEntry = EmporiumEntry.Instance;
                if (counterEntry != null && counterEntry.backInvinvElement != null
                    && GraphUtils.FindParentEquals(dst, counterEntry.backInvinvElement)
                    && PlayerStore.Instance != null)
                {
                    PlayerStore.Instance.OnWeightedAreaChanged();
                }

                if (EmporiumAudioPlayer.Instance != null && EmporiumAudioPlayer.Instance.ratchet != null)
                {
                    EmporiumAudioPlayer.Instance.ratchet.Play();
                }

                if (OverlayHandler.current != null)
                {
                    OverlayHandler.current.UpdateInventoryStateUI();
                }

                Debug.Log("[BayMerger] Merged " + dst.identifier + " -> total tabs: " + dstNewTotalTabs);
            }
            catch (Exception ex)
            {
                Debug.LogError("[BayMerger] ExecuteMerge exception: " + ex);
            }
        }

        public static void EnsureSmugglerBarterHook(ExchangeBarter barter)
        {
            if (barter == null || barter.identifier != "smuggler_barter") return;
            if (_hookedSmugglerBarters.Contains(barter)) return;
            _hookedSmugglerBarters.Add(barter);
            barter.onAccept += OnSmugglerBarterAccept;
        }

        public static void UnhookAllSmugglerBarters()
        {
            foreach (ExchangeBarter b in _hookedSmugglerBarters)
            {
                try
                {
                    if (b != null)
                    {
                        b.onAccept -= OnSmugglerBarterAccept;
                    }
                }
                catch { }
            }
            _hookedSmugglerBarters.Clear();
        }

        public static void OnSmugglerBarterAccept(List<GameItem> paidItems)
        {
            try
            {
                if (paidItems == null || paidItems.Count == 0) return;
                if (EmporiumEntry.Instance == null || !EmporiumEntry.Instance.isActiveAndEnabled) return;
                if (RenderHandler.current == null || RenderHandler.current.tempRoot == null) return;
                PlayerStore store = PlayerStore.Instance;
                if (store == null || store.exchangeManager == null || store.exchangeManager.itemsBuffer == null)
                    return;

                GameItem oldBay = null;
                for (int i = 0; i < paidItems.Count; i++)
                {
                    GameItem cand = paidItems[i];
                    if (cand != null && cand.identifier == "smuggler_bay")
                    {
                        oldBay = cand;
                        break;
                    }
                }
                if (oldBay == null) return;

                List<GameItem> buffer = store.exchangeManager.itemsBuffer;
                GameItem newModBay = null;
                for (int i = buffer.Count - 1; i >= 0; i--)
                {
                    GameItem cand = buffer[i];
                    if (cand != null && cand.identifier == "smuggler_bay_mod")
                    {
                        newModBay = cand;
                        break;
                    }
                }
                if (newModBay == null) return;

                UpgradeSmugglerBayToModified(oldBay, newModBay);
            }
            catch (Exception ex)
            {
                Debug.LogError("[BayMerger] OnSmugglerBarterAccept exception: " + ex);
            }
        }

        /// <summary>
        /// Transfers all expanded tabs, 2-in-1 page tiers, custom tab names, invested value, and any stored items
        /// from a 5x5 smuggler_bay onto a newly bartered 8x8 smuggler_bay_mod, upgrading every 5x5 tab to 8x8
        /// and every 10x5 2-in-1 tab to 16x8 so zero cells or items are ever lost on barter upgrade.
        /// </summary>
        public static void UpgradeSmugglerBayToModified(GameItem oldBay, GameItem newModBay)
        {
            if (oldBay == null || newModBay == null) return;
            List<GameGridInventory> oldGrids = GetAllGrids(oldBay);
            if (oldGrids.Count == 0) return;

            int tabCount = oldGrids.Count;
            List<int> oldTiers = GetPageTiers(oldBay, tabCount);
            List<string> oldNames = new List<string>();
            for (int i = 0; i < tabCount; i++)
            {
                oldNames.Add(StorageExpansionHelper.GetTabName(oldBay, i));
            }
            TagState singleNameTag = oldBay.GetTagReadonly(StorageExpansionHelper.STORAGE_TAB_NAMES_STRING);
            string singleNameRaw = (singleNameTag != null && singleNameTag.valueEnabled) ? singleNameTag.valueString : string.Empty;

            TagState oldContentTag = oldBay.GetTagReadonly(GameItem.CONTENT_TABS_STRING);
            bool oldContentEnabled = oldContentTag != null && oldContentTag.valueEnabled;
            string oldContentRaw = (oldContentTag != null) ? oldContentTag.valueString : string.Empty;

            if (tabCount > 1)
            {
                AddTabs(newModBay, tabCount - 1);
            }

            SetPageTiers(newModBay, oldTiers);
            SetExtraTabsTag(newModBay, tabCount - GetBaseTabCount(newModBay));
            ApplyPageShapes(newModBay);

            if (tabCount == 1)
            {
                if (!string.IsNullOrEmpty(singleNameRaw))
                {
                    newModBay.ModifyTag(StorageExpansionHelper.STORAGE_TAB_NAMES_STRING, delegate(TagState st)
                    {
                        st.Enable().SetString(singleNameRaw);
                    }, false);
                }
            }
            else
            {
                for (int k = 0; k < oldNames.Count; k++)
                {
                    if (!string.IsNullOrEmpty(oldNames[k]))
                    {
                        StorageExpansionHelper.SetTabName(newModBay, k, oldNames[k]);
                    }
                }
                if (oldContentEnabled && !string.IsNullOrEmpty(oldContentRaw))
                {
                    newModBay.ModifyTag(GameItem.CONTENT_TABS_STRING, delegate(TagState st)
                    {
                        st.Enable().SetString(oldContentRaw);
                    }, false);
                }
            }

            StorageExpansionHelper.InitTabNames(newModBay);
            EnsureHeaderButton(newModBay);

            // Preserve extra value invested via expansion kits or merged bays beyond base 250-credit smuggler_bay.
            long extraValue = oldBay.unitValue - 250L;
            if (extraValue > 0L)
            {
                newModBay.unitValue += extraValue;
            }

            // Transfer any items remaining inside oldBay directly into the upgraded 8x8 / 16x8 tabs
            // (5x5 fits inside 8x8 and 10x5 fits inside 16x8, preserving exact (x, y) coordinates!).
            List<GameGridInventory> newGrids = GetAllGrids(newModBay);
            for (int k = 0; k < oldGrids.Count && k < newGrids.Count; k++)
            {
                GameGridInventory sGrid = oldGrids[k];
                GameGridInventory dGrid = newGrids[k];
                if (sGrid == null || dGrid == null || sGrid.childItems == null || sGrid.childItems.Count == 0)
                    continue;

                List<GameItem> snap = new List<GameItem>(sGrid.childItems);
                for (int j = 0; j < snap.Count; j++)
                {
                    GameItem item = snap[j];
                    if (item == null || item.parentInventory != sGrid) continue;

                    SlotMarker xfer = sGrid.GetItemInventorySlot(item);
                    if (xfer != null && xfer.IsValid())
                    {
                        xfer.item = item;
                        xfer.inventory = dGrid;
                        xfer.targetItem = null;
                        xfer.numTransfer = item.unitCount;
                        xfer.TryAcceptOnce(-1);
                    }
                    if (item.parentInventory == sGrid)
                    {
                        GraphUtils.TryAcceptAll(dGrid, item, item.unitCount);
                    }
                }
            }

            Debug.Log("[BayMerger] Upgraded smuggler_bay -> smuggler_bay_mod via Underground Exchange preserving " + tabCount + " tab(s) at full 8x8 / 16x8 modified size.");
        }
    }

    [HarmonyPatch(typeof(GameItem), "MayHaveValidInventorySlot")]
    internal static class Patch_GameItem_MayHaveValidInventorySlot
    {
        static bool Prefix(GameItem __instance, GameItem item, ref bool __result)
        {
            if (BayMergeCore.ShouldBlockInsertingBayIntoContainer(item, __instance))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(GameGridInventory), "MayHaveValidInventorySlot")]
    internal static class Patch_GameGridInventory_MayHaveValidInventorySlot
    {
        static bool Prefix(GameGridInventory __instance, GameItem item, ref bool __result)
        {
            if (__instance != null && item != null && BayMergeCore.IsSupportedBay(item.identifier))
            {
                GameItem owner = __instance.GetParentItem();
                if (BayMergeCore.ShouldBlockInsertingBayIntoContainer(item, owner))
                {
                    __result = false;
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ExchangeBarter), "TryAccept")]
    internal static class Patch_ExchangeBarter_TryAccept
    {
        static void Prefix(ExchangeBarter __instance)
        {
            if (__instance != null && __instance.identifier == "smuggler_barter")
            {
                BayMergeCore.EnsureSmugglerBarterHook(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(GameItem), "MayTarget")]
    internal static class Patch_GameItem_MayTarget
    {
        static void Postfix(GameItem __instance, GameItem targetItem, ref bool __result)
        {
            if (!__result && BayMergeCore.CanMergeBays(__instance, targetItem))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(GameItem), "CanTarget")]
    internal static class Patch_GameItem_CanTarget
    {
        static void Postfix(GameItem __instance, GameItem targetItem, ref bool __result)
        {
            if (!__result && BayMergeCore.CanMergeBays(__instance, targetItem))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(GameItem), "Target")]
    internal static class Patch_GameItem_Target
    {
        static bool Prefix(GameItem __instance, GameItem targetItem)
        {
            if (BayMergeCore.CanMergeBays(__instance, targetItem))
            {
                BayMergeCore.OpenMergeConfirm(__instance, targetItem);
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(PixelWindow), "RestoreOwnersContentTabs")]
    internal static class Patch_PixelWindow_RestoreOwnersContentTabs
    {
        static void Postfix(PixelWindow __instance)
        {
            if (__instance == null || __instance.parentItems == null) return;
            for (int i = 0; i < __instance.parentItems.Count; i++)
            {
                GameItem owner = __instance.parentItems[i];
                if (owner != null && owner.contentWindow == __instance && BayMergeCore.IsSupportedBay(owner.identifier))
                {
                    BayMergeCore.EnsureHeaderButton(owner);
                    break;
                }
            }
        }
    }

    [HarmonyPatch(typeof(StorageExpansionHelper), "InitTabNames")]
    internal static class Patch_StorageExpansionHelper_InitTabNames
    {
        static void Postfix(GameItem bay)
        {
            if (bay != null && BayMergeCore.IsSupportedBay(bay.identifier))
            {
                BayMergeCore.EnsureHeaderButton(bay);
            }
        }
    }

    [HarmonyPatch(typeof(StorageExpansionHelper), "GetKitTabs")]
    internal static class Patch_StorageExpansionHelper_GetKitTabs
    {
        static void Postfix(GameItem bay, ref int __result)
        {
            if (__result <= 0 && bay != null
                && (bay.identifier == "smuggler_bay" || bay.identifier == "smuggler_bay_mod"))
            {
                __result = StorageExpansionHelper.STORAGE_BAY_LARGE_KIT_TABS;
            }
        }
    }

    [HarmonyPatch(typeof(StorageExpansionHelper), "CanExpand")]
    internal static class Patch_StorageExpansionHelper_CanExpand
    {
        static bool Prefix(GameItem bay, ref bool __result)
        {
            if (bay == null)
            {
                __result = false;
                return false;
            }
            if (!BayMergeCore.IsSupportedBay(bay.identifier))
            {
                return true;
            }
            if (BayMergeCore.GetKitTabs(bay) <= 0)
            {
                __result = false;
                return false;
            }

            if (StorageExpansionHelper.GetExtraTabs(bay) > 0)
            {
                __result = BayMergeCore.GetTabs(bay) != null;
                return false;
            }

            __result = bay.contentWindow != null
                && (BayMergeCore.GetTabs(bay) != null || bay.contentWindow.childElement is GameGridInventory);
            return false;
        }
    }

    [HarmonyPatch(typeof(StorageExpansionHelper), "Expand")]
    internal static class Patch_StorageExpansionHelper_Expand
    {
        static bool Prefix(GameItem bay, GameItem kit)
        {
            if (bay == null || kit == null) return false;
            if (!BayMergeCore.IsSupportedBay(bay.identifier))
            {
                return true;
            }
            if (!StorageExpansionHelper.CanExpand(bay)) return false;

            int added = BayMergeCore.GetKitTabs(bay);
            if (added <= 0) return false;

            List<GameGridInventory> addedGrids = BayMergeCore.AddTabs(bay, added);
            if (addedGrids.Count <= 0) return false;

            int newExtra = BayMergeCore.GetTabCount(bay) - BayMergeCore.GetBaseTabCount(bay);
            BayMergeCore.SetExtraTabsTag(bay, newExtra);
            bay.unitValue += kit.unitValue;
            kit.Destroy();

            if (EmporiumAudioPlayer.Instance != null && EmporiumAudioPlayer.Instance.ratchet != null)
            {
                EmporiumAudioPlayer.Instance.ratchet.Play();
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(StorageExpansionHelper), "RestoreTabs")]
    internal static class Patch_StorageExpansionHelper_RestoreTabs
    {
        static bool Prefix(GameItem item)
        {
            if (item == null) return false;
            if (!BayMergeCore.IsSupportedBay(item.identifier))
            {
                return true;
            }

            int extra = StorageExpansionHelper.GetExtraTabs(item);
            if (extra <= 0)
            {
                // Recover legacy v1.0.0 saves where STORAGE_EXPANSION_TABS_INT had valueInt > 0
                // while valueEnabled was left false (commonly on merged Machine Bays).
                TagState ts = item.GetTagReadonly(StorageExpansionHelper.STORAGE_EXPANSION_TABS_INT);
                if (ts != null && ts.GetInt() > 0)
                {
                    extra = ts.GetInt();
                    BayMergeCore.SetExtraTabsTag(item, extra);
                }
            }
            if (extra > 0)
            {
                int desiredTotal = BayMergeCore.GetBaseTabCount(item) + extra;
                int currentTotal = BayMergeCore.GetTabCount(item);
                int missing = desiredTotal - currentTotal;
                if (missing > 0)
                {
                    BayMergeCore.AddTabs(item, missing);
                }
            }

            BayMergeCore.ApplyPageShapes(item);
            StorageExpansionHelper.InitTabNames(item);
            BayMergeCore.EnsureHeaderButton(item);
            return false;
        }
    }

    [HarmonyPatch(typeof(StorageExpansionHelper), "CreateTooltip")]
    internal static class Patch_StorageExpansionHelper_CreateTooltip
    {
        static bool Prefix(RichTextBuilder builder, GameItem item)
        {
            if (builder == null || item == null) return false;
            if (!BayMergeCore.IsSupportedBay(item.identifier))
            {
                return true;
            }

            int totalTabs = BayMergeCore.GetTabCount(item);
            int expandedCount = BayMergeCore.CountExpandedPages(item);
            bool showTabs = totalTabs > 1 || expandedCount > 0 || BayMergeCore.GetKitTabs(item) > 0;
            if (!showTabs) return false;

            string line;
            if (expandedCount > 0)
            {
                string fmt = ModEntry.L(
                    "tooltip_tabs_expanded",
                    "Tabs: {0} ({1} 2-in-1, Unlimited)",
                    "分頁數：{0}（含 {1} 頁 2合1，無上限）",
                    "分页数：{0}（含 {1} 页 2合1，无上限）"
                );
                line = string.Format(fmt, totalTabs, expandedCount);
            }
            else
            {
                string fmt = ModEntry.L(
                    "tooltip_tabs_unlimited",
                    "Tabs: {0} (Unlimited)",
                    "分頁數：{0}（無上限）",
                    "分页数：{0}（无上限）"
                );
                line = string.Format(fmt, totalTabs);
            }

            builder.AddLine(
                line,
                true,
                (RenderHandler.ColorPalette)4367018,
                false, false, false, false,
                (RenderHandler.ColorPalette)(-1),
                (RenderHandler.ColorPalette)(-1),
                (RenderHandler.ColorPalette)(-1)
            );
            return false;
        }
    }
}
