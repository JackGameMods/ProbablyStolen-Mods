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
                    if (m != null && m.IsEnabled && m.Manifest != null && m.Manifest.ID == "seacucu.zh-tw")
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

        public static bool IsSupportedBay(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return id == "storage_bay"
                || id == "storage_bay_large"
                || id == "storage_bay_gun"
                || id == "storage_bay_chem"
                || id == "hypertech_bay"
                || id == "machine_bay"
                || id == "machine_bay_ext";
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
            return false;
        }

        public static int GetKitTabs(GameItem bay)
        {
            if (bay == null) return 0;
            string id = bay.identifier;
            if (id == "storage_bay" || id == "storage_bay_gun" || id == "storage_bay_chem")
                return StorageExpansionHelper.STORAGE_BAY_KIT_TABS;
            if (id == "storage_bay_large")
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
                    if (g != null) result.Add(g);
                }
                return result;
            }

            GameGridInventory single = bay.contentWindow.childElement as GameGridInventory;
            if (single != null)
            {
                result.Add(single);
            }
            return result;
        }

        public static int GetTabCount(GameItem bay)
        {
            MachineryTabs tabs = GetTabs(bay);
            if (tabs != null) return tabs.count;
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

            for (int i = 0; i < grids.Count; i++)
            {
                GameGridInventory g = grids[i];
                if (g == null) continue;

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
                    g.SetShape(halfLockedShape, expW);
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

        public static bool IsInTrash(GameItem item)
        {
            if (item == null) return false;
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null) return false;
            if (entry.trashcanInvElement != null && GraphUtils.FindParentEquals(item, entry.trashcanInvElement))
                return true;
            if (entry.trashInvElement != null && GraphUtils.FindParentEquals(item, entry.trashInvElement))
                return true;
            return false;
        }

        public static bool CanMergeBays(GameItem src, GameItem dst)
        {
            if (src == null || dst == null || src == dst) return false;
            if (src.contentWindow == null || dst.contentWindow == null) return false;
            if (string.IsNullOrEmpty(src.identifier) || src.identifier != dst.identifier) return false;
            if (!IsSupportedBay(src.identifier)) return false;

            if (GameMaster.current != null && GameMaster.current.InCombat()) return false;
            if (!GeneralHelper.IsItemOwned(src, dst)) return false;
            if (IsInTrash(src) || IsInTrash(dst)) return false;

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
            if (bay == null || bay.contentWindow == null) return false;

            int baseW, baseH, expW, expH, offsetX, offsetY;
            if (!GetExpandedBayLayout(bay.identifier, out baseW, out baseH, out expW, out expH, out offsetX, out offsetY))
                return false;

            if (!GeneralHelper.IsItemOwned(bay) || IsInTrash(bay)) return false;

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
            bay.SetSpriteAndShape("Items/items_tool2", "machine_bay" + total.ToString());
        }

        private static void HookMachineBaySpriteCallbacks(GameItem bay, GameGridInventory grid)
        {
            if (bay == null || grid == null || bay.identifier != "machine_bay") return;
            GameItem capturedBay = bay;
            Action<GameItem, GameInventory, SlotMarker> refresh = delegate(GameItem it, GameInventory inv, SlotMarker slot)
            {
                UpdateMachineBaySprite(capturedBay);
            };
            grid.onSlotAddItemEndFunc = refresh;
            grid.onSlotRemoveItemEndFunc = refresh;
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

            GameGridInventory template = GetGridFromPage(tabs.GetPage(0));
            if (template == null) return addedGrids;

            int width;
            int height;
            if (!GetBayGridSize(bay.identifier, out width, out height)) return addedGrids;

            for (int i = 0; i < count; i++)
            {
                GameGridInventory next = new GameGridInventory(width, height).SetMachineryStyle();
                next.mayInventoryAddItemFunc = template.mayInventoryAddItemFunc;
                HookMachineBaySpriteCallbacks(bay, next);
                tabs.AddTab(DefaultTabName(tabs.count), MachineHelper.WrapInIntake(next, true));
                addedGrids.Add(next);
            }

            ApplyPageShapes(bay);
            StorageExpansionHelper.InitTabNames(bay);
            EnsureHeaderButton(bay);

            MachineryPanelRow row = win.childElement as MachineryPanelRow;
            if (row != null) row.Validate();
            win.Validate();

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

        public static void ExecutePageMerge(GameItem bay, int idxA, int idxB)
        {
            if (bay == null || bay.contentWindow == null) return;
            if (GameMaster.current != null && GameMaster.current.InCombat()) return;
            if (!GeneralHelper.IsItemOwned(bay) || IsInTrash(bay)) return;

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

                // Step 1: Expand gridA to full expW x expH so items from gridB can move into the second half.
                gridA.renderDynamicBackground = false;
                gridA.SetShape(expW, expH);

                // Step 2: Transfer all items from gridB into gridA (preferring preserved orientation).
                if (gridB.childItems != null && gridB.childItems.Count > 0)
                {
                    List<GameItem> snapshot = new List<GameItem>(gridB.childItems);
                    for (int j = 0; j < snapshot.Count; j++)
                    {
                        GameItem item = snapshot[j];
                        if (item == null || item.parentInventory != gridB) continue;

                        SlotMarker marker = gridA.TryFindOneValidInventorySlot(item, true);
                        if (marker != null)
                        {
                            marker.item = item;
                            marker.inventory = gridA;
                            marker.numTransfer = item.unitCount;
                            marker.TryAcceptOnce(-1);
                        }

                        if (item.parentInventory == gridB)
                        {
                            GraphUtils.TryAcceptAll(gridA, item, item.unitCount);
                        }
                    }
                }

                // Step 3: Strict safety check — never drop gridB if any item failed to transfer!
                if (CountGridItems(gridB) > 0)
                {
                    Debug.LogError("[BayMerger] Aborted page merge because items remained in absorbed tab.");
                    ApplyPageShapes(bay);
                    if (OverlayHandler.current != null) OverlayHandler.current.UpdateInventoryStateUI();
                    return;
                }

                // Step 4: Build surviving lists (idxA becomes tier 2; idxB is removed).
                List<GameGridInventory> survivingGrids = new List<GameGridInventory>();
                List<int> survivingTiers = new List<int>();
                List<string> survivingNames = new List<string>();
                int newSelectedIdx = 0;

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
                PixelElement oldRoot = win.childElement;
                if (oldRoot != null)
                {
                    win.Detach(oldRoot);
                }

                if (survivingGrids.Count == 1)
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
                    MachineryPanel panel = MachineHelper.Panel(
                        LocHelper.GetLocalizedMechanic("type_storage", new object[0]),
                        newTabs,
                        "storage",
                        true
                    );
                    win.Attach(new MachineryPanelRow(new MachineryPanel[] { panel }));
                    newTabs.Select(newSelectedIdx, false);
                }

                // Step 6: Persist tiers, extra tab count, and compacted custom tab names.
                SetPageTiers(bay, survivingTiers);
                SetExtraTabsTag(bay, survivingGrids.Count - GetBaseTabCount(bay));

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

                ApplyPageShapes(bay);
                StorageExpansionHelper.InitTabNames(bay);
                EnsureHeaderButton(bay);
                UpdateMachineBaySprite(bay);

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
            string bayName = string.IsNullOrEmpty(dst.name) ? dst.identifier : dst.name;

            string bodyFmt = ModEntry.L(
                "confirm_merge_body",
                "Merge {0} ({1} tab(s), {2} item(s)) into target {0} ({3} tab(s))?\n\nResult: {4} tabs total. All items inside will be safely transferred and the dragged bay will be consumed.",
                "確定要將「{0}」（{1} 頁、內含 {2} 件物品）合併進目標「{0}」（{3} 頁）嗎？\n\n合併後將擁有 {4} 頁，所有物品與位置會完整轉移，不會遺失，來源倉儲區將會消耗。",
                "确定要将「{0}」（{1} 页、内含 {2} 件物品）合并进目标「{0}」（{3} 页）吗？\n\n合并后将拥有 {4} 页，所有物品与位置会完整转移，不会丢失，来源仓储区将会消耗。"
            );
            string confirmText = ModEntry.L("confirm_merge_yes", "Merge", "確認合併", "确认合并");
            string cancelText = ModEntry.L("confirm_merge_no", "Cancel", "取消", "取消");

            string bodyText = string.Format(bodyFmt.Replace("\\n", "\n"), bayName, srcTabs, srcItems, dstTabs, finalTabs);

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

                int dstOldTabs = GetTabCount(dst);
                int addCount = srcGrids.Count;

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

                // Transfer all items tab-by-tab, preserving exact grid position and rotation.
                for (int k = 0; k < srcGrids.Count; k++)
                {
                    GameGridInventory sGrid = srcGrids[k];
                    GameGridInventory dGrid = newDstGrids[k];
                    if (sGrid == null || dGrid == null || sGrid.childItems == null) continue;

                    List<GameItem> snapshot = new List<GameItem>(sGrid.childItems);
                    for (int j = 0; j < snapshot.Count; j++)
                    {
                        GameItem item = snapshot[j];
                        if (item == null || item.parentInventory != sGrid) continue;

                        SlotMarker marker = sGrid.GetItemInventorySlot(item);
                        if (marker != null)
                        {
                            marker.item = item;
                            marker.inventory = dGrid;
                            marker.numTransfer = item.unitCount;
                            marker.TryAcceptOnce(-1);
                        }

                        // Fallback to auto-placement in dGrid if exact shape failed (e.g. modded grid size mismatch).
                        if (item.parentInventory == sGrid)
                        {
                            GraphUtils.TryAcceptAll(dGrid, item, item.unitCount);
                        }
                    }
                }

                // Strict safety verification: NEVER destroy src if any item remains inside it!
                int remaining = CountItems(srcGrids);
                if (remaining > 0)
                {
                    Debug.LogError("[BayMerger] Aborted destroying source bay because " + remaining + " item(s) could not be transferred.");
                    StorageExpansionHelper.InitTabNames(dst);
                    EnsureHeaderButton(dst);
                    if (OverlayHandler.current != null) OverlayHandler.current.UpdateInventoryStateUI();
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

                // Preserve combined value, update sprite, and destroy empty source bay.
                dst.unitValue += src.unitValue;
                UpdateMachineBaySprite(dst);
                src.Destroy();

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

    [HarmonyPatch(typeof(StorageExpansionHelper), "CanExpand")]
    internal static class Patch_StorageExpansionHelper_CanExpand
    {
        static bool Prefix(GameItem bay, ref bool __result)
        {
            if (bay == null || BayMergeCore.GetKitTabs(bay) <= 0)
            {
                __result = false;
                return false;
            }

            if (StorageExpansionHelper.GetExtraTabs(bay) > 0)
            {
                __result = BayMergeCore.GetTabs(bay) != null;
                return false;
            }

            __result = bay.contentWindow != null && bay.contentWindow.childElement is GameGridInventory;
            return false;
        }
    }

    [HarmonyPatch(typeof(StorageExpansionHelper), "Expand")]
    internal static class Patch_StorageExpansionHelper_Expand
    {
        static bool Prefix(GameItem bay, GameItem kit)
        {
            if (bay == null || kit == null) return false;
            if (!StorageExpansionHelper.CanExpand(bay)) return false;

            int added = BayMergeCore.GetKitTabs(bay);
            if (added <= 0) return false;

            int newExtra = StorageExpansionHelper.GetExtraTabs(bay) + added;
            BayMergeCore.SetExtraTabsTag(bay, newExtra);
            BayMergeCore.AddTabs(bay, added);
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
