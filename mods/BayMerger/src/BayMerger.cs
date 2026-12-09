using System;
using System.Collections.Generic;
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
            if (_harmony != null)
            {
                _harmony.UnpatchAll(MOD_ID);
            }
            Debug.Log("[BayMerger] Disabled.");
        }
    }

    internal static class BayMergeCore
    {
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

        public static string DefaultTabName(int index)
        {
            return LocHelper.GetLocalizedMechanic("mech_storage_bay_tab", new object[] { index + 1 });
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

            StorageExpansionHelper.InitTabNames(bay);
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
                state.valueInt = val;
            }, false);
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

                // Capture source tab names before modifying anything.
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

            StorageExpansionHelper.InitTabNames(item);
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
            bool showTabs = totalTabs > 1 || BayMergeCore.GetKitTabs(item) > 0;
            if (!showTabs) return false;

            string fmt = ModEntry.L(
                "tooltip_tabs_unlimited",
                "Tabs: {0} (Unlimited)",
                "分頁數：{0}（無上限）",
                "分页数：{0}（无上限）"
            );
            builder.AddLine(
                string.Format(fmt, totalTabs),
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
