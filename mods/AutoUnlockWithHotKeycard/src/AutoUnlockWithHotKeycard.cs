using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace AutoUnlockWithHotKeycard
{
    public class ModEntry : IMod
    {
        public const string MOD_ID = "auto_unlock_hot_keycard";

        private static Harmony _harmony;
        private static ConfigEntry<bool> _enabledEntry;
        private static ConfigEntry<bool> _useHackedEntry;
        private static ConfigEntry<bool> _unlockSwipersEntry;
        private static ConfigEntry<bool> _unscrewEntry;
        private static ConfigEntry<bool> _cutPanelsEntry;
        private static ConfigEntry<bool> _cutWiresEntry;
        private static ConfigEntry<bool> _extractAntiTamperEntry;
        private static ConfigEntry<bool> _extractModulesEntry;
        private static ConfigEntry<bool> _safeDismantleGuardEntry;
        private static ConfigEntry<bool> _allowCleanEntry;
        private static ConfigEntry<bool> _allowCmdFallbackEntry;
        private static ConfigEntry<bool> _searchSmugglerBaysEntry;

        public static bool Enabled { get { return _enabledEntry == null || _enabledEntry.Value; } }
        public static bool UseHackedKeycards { get { return _useHackedEntry == null || _useHackedEntry.Value; } }
        public static bool UnlockCardSwipers { get { return _unlockSwipersEntry == null || _unlockSwipersEntry.Value; } }
        public static bool UnscrewOnDoubleClick { get { return _unscrewEntry == null || _unscrewEntry.Value; } }
        public static bool CutStructuralPanels { get { return _cutPanelsEntry == null || _cutPanelsEntry.Value; } }
        public static bool CutWiresOnDoubleClick { get { return _cutWiresEntry == null || _cutWiresEntry.Value; } }
        public static bool ExtractAntiTamperOnDoubleClick { get { return _extractAntiTamperEntry == null || _extractAntiTamperEntry.Value; } }
        public static bool ExtractStuckModules { get { return _extractModulesEntry == null || _extractModulesEntry.Value; } }
        public static bool SafeDismantleGuard { get { return _safeDismantleGuardEntry != null && _safeDismantleGuardEntry.Value; } }
        public static bool AllowCleanKeycards { get { return _allowCleanEntry == null || _allowCleanEntry.Value; } }
        public static bool AllowCommandFallback { get { return _allowCmdFallbackEntry != null && _allowCmdFallbackEntry.Value; } }
        public static bool SearchSmugglerBays { get { return _searchSmugglerBaysEntry == null || _searchSmugglerBaysEntry.Value; } }

        private static bool IsTraditionalChineseModActive()
        {
            try
            {
                List<LoadedMod> mods = ModLoader.Mods;
                if (mods == null) return false;
                for (int i = 0; i < mods.Count; i++)
                {
                    LoadedMod m = mods[i];
                    if (m != null && m.IsEnabled && m.Manifest != null)
                    {
                        string id = m.Manifest.ID;
                        if (id == "jackgamemods.zh_tw" || id == "seacucu.zh-tw")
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
                string sec = "Double-Click Unlock Crate";
                _enabledEntry = cfg.Define("enabled", true, sec,
                    delegate { return L("cfg_enabled", "啟用雙擊開鎖與拆解"); },
                    delegate { return L("cfg_enabled_desc", "雙擊擁有的上鎖物資箱或報廢機器內的刷卡鎖、螺絲組、結構面板、電線、防拆裝置與卡死模組時，自動尋找店內對應門禁卡或工具處理。"); }, false);
                _useHackedEntry = cfg.Define("use_hacked_keycards", true, sec,
                    delegate { return L("cfg_use_hacked", "支援空白門禁卡（已破解）"); },
                    delegate { return L("cfg_use_hacked_desc", "允許消耗「空白門禁卡（已破解）」內儲存的對應部門認證次數開鎖（仍會優先消耗店內的贓物實體門禁卡；即使將破解卡常駐於垃圾桶或密碼解序器內也可使用）。"); }, false);
                _unlockSwipersEntry = cfg.Define("unlock_card_swipers", true, sec,
                    delegate { return L("cfg_unlock_swipers", "支援報廢機器刷卡鎖"); },
                    delegate { return L("cfg_unlock_swipers_desc", "雙擊報廢機器內上鎖的「刷卡鎖」時，自動尋找對應門禁卡或破解卡認證次數解鎖。"); }, false);
                _unscrewEntry = cfg.Define("unscrew_on_double_click", true, sec,
                    delegate { return L("cfg_unscrew", "雙擊拆除報廢機器螺絲"); },
                    delegate { return L("cfg_unscrew_desc", "雙擊報廢機器內的「螺絲組」時，若店內擁有「零件收納盒」或「螺絲起子」，自動拆下螺絲（優先使用有空間的零件收納盒自動收納螺絲）。"); }, false);
                _cutPanelsEntry = cfg.Define("cut_structural_panels", true, sec,
                    delegate { return L("cfg_cut_panels", "雙擊切割結構面板與收納蓋板"); },
                    delegate { return L("cfg_cut_panels_desc", "雙擊報廢機器的「結構面板」時，自動使用店內的「廢鐵壓縮機」或「電漿切割機」切除（優先使用有空間的廢鐵壓縮機自動收納廢鐵；撬開檢修蓋板時若有空間亦自動壓縮收納）。"); }, false);
                _cutWiresEntry = cfg.Define("cut_wires_on_double_click", true, sec,
                    delegate { return L("cfg_cut_wires", "雙擊剪斷報廢機器電線"); },
                    delegate { return L("cfg_cut_wires_desc", "雙擊報廢機器內的「電線」時，自動使用店內的「捲線器」或「剪線鉗」剪斷（優先使用有空間的捲線器自動收納電線，並遵循捲線器目前的整串／逐段切換狀態；注意剪錯活線仍會依原版規則引爆防拆裝置）。"); }, false);
                _extractAntiTamperEntry = cfg.Define("extract_antitamper_on_double_click", true, sec,
                    delegate { return L("cfg_extract_antitamper", "雙擊拆除防拆裝置"); },
                    delegate { return L("cfg_extract_antitamper_desc", "雙擊報廢機器內的「防拆裝置」時，自動使用店內的「零件收納盒」或「螺絲起子」拆除（優先使用有空間的零件收納盒自動收納電子零件；注意未斷電／未解除就強拆仍會依原版規則引爆自毀）。"); }, false);
                _extractModulesEntry = cfg.Define("extract_stuck_modules", true, sec,
                    delegate { return L("cfg_extract_modules", "雙擊自動使用模組提取器"); },
                    delegate { return L("cfg_extract_modules_desc", "雙擊報廢機器或設備內「已卡住」的模組時，若店內擁有「模組提取器」，自動解除卡住狀態（優先使用無限次數的高階提取器，其次消耗剩餘次數較少的基礎提取器）。"); }, false);
                _safeDismantleGuardEntry = cfg.Define("safe_dismantle_guard", false, sec,
                    delegate { return L("cfg_safe_dismantle_guard", "防拆警報防爆保護（解謎輔助，預設關閉）"); },
                    delegate { return L("cfg_safe_dismantle_guard_desc", "開啟後，雙擊剪線、切面板、撬蓋板、拆螺絲或拆防拆裝置前，若該動作會引爆仍通電警戒中的防拆裝置，將發出提示音並阻止執行（含解謎提示性質，預設關閉以保留原版拆解樂趣）。"); }, false);
                _allowCleanEntry = cfg.Define("allow_clean_keycards", true, sec,
                    delegate { return L("cfg_allow_clean", "無贓物卡時使用乾淨門禁卡"); },
                    delegate { return L("cfg_allow_clean_desc", "若店內沒有帶贓物標籤的對應實體門禁卡，是否自動改用一般乾淨的對應實體門禁卡開鎖。"); }, false);
                _allowCmdFallbackEntry = cfg.Define("allow_command_fallback", false, sec,
                    delegate { return L("cfg_allow_cmd_fallback", "允許改用萬用指揮卡（Command）"); },
                    delegate { return L("cfg_allow_cmd_fallback_desc", "當店內沒有該部門專屬門禁卡或認證次數時，是否允許改用萬用的指揮部門禁卡或指揮認證次數開鎖（預設關閉，避免誤耗指揮權限）。"); }, false);
                _searchSmugglerBaysEntry = cfg.Define("search_smuggler_bays", true, sec,
                    delegate { return L("cfg_search_smuggler", "包含走私暗格內的門禁卡與工具"); },
                    delegate { return L("cfg_search_smuggler_desc", "搜尋門禁卡、破解卡與各類拆解工具時是否一併包含放在走私暗格裡的物品（同條件時仍優先使用暗格外的物品）。"); }, false);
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

        public static string GetKeycardLockIdByIdentifier(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id == "sec_keycard") return "LOCK_ID_SEC";
            if (id == "sci_keycard") return "LOCK_ID_SCI";
            if (id == "cmd_keycard") return "LOCK_ID_COMMAND";
            if (id == "med_keycard") return "LOCK_ID_MED";
            if (id == "eng_keycard") return "LOCK_ID_ENG";
            if (id == "ser_keycard") return "LOCK_ID_SER";
            if (id == "sup_keycard") return "LOCK_ID_SUP";
            try
            {
                return HackedKeycardHelper.GetKeycardLockId(id);
            }
            catch
            {
                return null;
            }
        }

        private static string GetKeycardLockId(GameItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.identifier)) return null;
            return GetKeycardLockIdByIdentifier(item.identifier);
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

        private static bool IsInTrash(GameItem item)
        {
            if (item == null) return true;
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null) return false;

            GameInventory startInv = item.parentInventory;
            if (startInv == null) return false;

            GameInventory liveTrash = GetLiveTrashcanGrid(entry);
            if (startInv == entry.trashInvElement) return true;
            if (liveTrash != null && startInv == liveTrash) return true;
            if (entry.trashcanInvElement != null && startInv == entry.trashcanInvElement) return true;

            // Walk upward across GraphNodeWindow.parentItems, GameInventory.parent, and GraphNodeStorage.parents.
            // Stop walking upward past smuggler_bay_mod (which permanently lives inside the Trashcan via
            // PlayerStore.IsNeverCleared), so cards/tools stored inside smuggler_bay_mod are treated as Smuggler Bay
            // inventory rather than discarded trash.
            List<GraphNodeStorage> nodes = new List<GraphNodeStorage>(8);
            nodes.Add(startInv);

            int head = 0;
            while (head < nodes.Count && head < 64)
            {
                GraphNodeStorage node = nodes[head++];
                if (node == null) continue;

                if (node == entry.trashInvElement) return true;
                if (liveTrash != null && node == liveTrash) return true;
                if (entry.trashcanInvElement != null && node == entry.trashcanInvElement) return true;
                if (entry.trashcan != null && node == entry.trashcan) return true;

                GameItem gi = node as GameItem;
                if (gi != null && gi.identifier == "smuggler_bay_mod")
                {
                    continue;
                }

                GraphNodeWindow gnw = node as GraphNodeWindow;
                if (gnw != null && gnw.parentItems != null)
                {
                    for (int i = 0; i < gnw.parentItems.Count; i++)
                    {
                        GameItem pi = gnw.parentItems[i];
                        if (pi != null && !nodes.Contains(pi)) nodes.Add(pi);
                    }
                }

                GameInventory ginv = node as GameInventory;
                if (ginv != null && ginv.parent != null && !nodes.Contains(ginv.parent))
                {
                    nodes.Add(ginv.parent);
                }

                if (node.parents != null)
                {
                    for (int i = 0; i < node.parents.Count; i++)
                    {
                        GraphNodeStorage p = node.parents[i];
                        if (p != null && !nodes.Contains(p)) nodes.Add(p);
                    }
                }
            }

            return false;
        }

        public static bool IsOwnerGameplayLocked(GameItem owner)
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

        public static bool ShouldTreatWindowLockAsGameplayLock(bool windowIsLocked, bool hasUnlockedStealUiOwner)
        {
            if (!windowIsLocked) return false;
            if (hasUnlockedStealUiOwner) return false;
            return true;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static bool IsWindowLockedForGameplay(PixelWindow pw)
        {
            if (pw == null || !pw.isLocked) return false;

            // GameSlotInventory with stealUI == true (such as afterhourPocketSlotInvBackpack at the Dumping Ground,
            // Modular Backpack pouch slots, and EmporiumEntry.trashInvElement holding the Trashcan) embeds
            // owner.contentWindow.childElement inline and calls pw.Lock() solely to suppress opening a duplicate
            // floating PixelWindow. That UI-embedding lock is NOT a gameplay lock on the container's contents.
            bool hasUnlockedStealUiOwner = false;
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
                            hasUnlockedStealUiOwner = true;
                            break;
                        }
                    }
                }
            }

            return ShouldTreatWindowLockAsGameplayLock(pw.isLocked, hasUnlockedStealUiOwner);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool IsInLocalReach(GameItem item)
        {
            if (item == null) return false;
            MapUIManager map = MapUIManager.Instance;
            if (map == null || !map.isOutside) return true;

            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null || entry.afterhourWindow == null) return false;
            if (entry.afterhourInventory != null && item.parentInventory == entry.afterhourInventory)
                return true;
            return GraphUtils.FindParentEquals(item, entry.afterhourWindow);
        }

        private static bool IsBlockedByAncestorLockOrSelf(GameItem item, GameItem targetBox)
        {
            if (item == null) return true;
            if (targetBox != null && item == targetBox) return true;

            GameInventory startInv = item.parentInventory;
            if (startInv == null) return false;

            List<GraphNodeStorage> nodes = new List<GraphNodeStorage>(8);
            nodes.Add(startInv);

            int head = 0;
            while (head < nodes.Count && head < 64)
            {
                GraphNodeStorage node = nodes[head++];
                if (node == null) continue;

                GameItem gi = node as GameItem;
                if (gi != null)
                {
                    if (targetBox != null && gi == targetBox) return true;
                    if (IsOwnerGameplayLocked(gi)) return true;
                }

                PixelWindow pw = node as PixelWindow;
                if (IsWindowLockedForGameplay(pw)) return true;

                GraphNodeWindow gnw = node as GraphNodeWindow;
                if (gnw != null && gnw.parentItems != null)
                {
                    for (int i = 0; i < gnw.parentItems.Count; i++)
                    {
                        GameItem pi = gnw.parentItems[i];
                        if (pi != null && !nodes.Contains(pi)) nodes.Add(pi);
                    }
                }

                GameInventory ginv = node as GameInventory;
                if (ginv != null && ginv.parent != null && !nodes.Contains(ginv.parent))
                {
                    nodes.Add(ginv.parent);
                }

                if (node.parents != null)
                {
                    for (int i = 0; i < node.parents.Count; i++)
                    {
                        GraphNodeStorage p = node.parents[i];
                        if (p != null && !nodes.Contains(p)) nodes.Add(p);
                    }
                }
            }

            return false;
        }

        private static int GetHeat(GameItem item)
        {
            if (item == null || !StolenHelper.IsStolenItem(item)) return 0;
            TagState ts = item.GetTagReadonly("STOLEN_VALUE_INT");
            if (ts == null) return 1;
            int h = ts.GetInt();
            return h > 0 ? h : 1;
        }

        private static int GetRemainingUses(GameItem item)
        {
            if (item == null) return 0;
            TagState ts = item.GetTagReadonly("CURRENT_USE_COUNT_INT");
            if (ts == null) return 0;
            int u = ts.GetInt();
            return u > 0 ? u : 0;
        }

        private static bool HasCompactorRoom(GameItem tool, string compactorId, string materialId)
        {
            if (tool == null || string.IsNullOrEmpty(compactorId) || tool.identifier != compactorId) return false;
            try
            {
                MaterialCompactorHelper.Kind kind = MaterialCompactorHelper.KindOfToolFor(tool, materialId);
                return kind != null && MaterialCompactorHelper.HasRoom(tool, kind, null);
            }
            catch
            {
                return false;
            }
        }

        public static int CompareCandidateSpecs(
            string lockA, bool isHackedA, bool stolenA, int heatA, int contraA, bool inTrashA, bool hiddenA,
            string lockB, bool isHackedB, bool stolenB, int heatB, int contraB, bool inTrashB, bool hiddenB,
            string requiredLockId)
        {
            return CompareCandidateSpecs(
                lockA, isHackedA, stolenA, heatA, contraA, true, inTrashA, hiddenA,
                lockB, isHackedB, stolenB, heatB, contraB, true, inTrashB, hiddenB,
                requiredLockId);
        }

        public static int CompareCandidateSpecs(
            string lockA, bool isHackedA, bool stolenA, int heatA, int contraA, bool inReachA, bool inTrashA, bool hiddenA,
            string lockB, bool isHackedB, bool stolenB, int heatB, int contraB, bool inReachB, bool inTrashB, bool hiddenB,
            string requiredLockId)
        {
            // 1. Exact department match beats Command master fallback
            bool exactA = (lockA == requiredLockId);
            bool exactB = (lockB == requiredLockId);
            if (exactA != exactB) return exactA ? -1 : 1;

            // 2. Stolen disposable physical cards beat clean/hacked cards (destroys stolen item & removes shop heat)
            bool stolenDispA = (!isHackedA && stolenA);
            bool stolenDispB = (!isHackedB && stolenB);
            if (stolenDispA != stolenDispB) return stolenDispA ? -1 : 1;

            // 3. Higher Heat (贓物度) first among stolen disposable cards
            int effHeatA = stolenDispA ? (heatA > 0 ? heatA : 1) : 0;
            int effHeatB = stolenDispB ? (heatB > 0 ? heatB : 1) : 0;
            if (effHeatA != effHeatB) return effHeatB.CompareTo(effHeatA);

            // 4. Higher Contraband level first (reduces inspection risk faster)
            if (contraA != contraB) return contraB.CompareTo(contraA);

            // 5. Disposable physical cards beat Hacked Blank Keycard stored charges
            //    (frees inventory slots & preserves stored Underground Exchange charges)
            if (isHackedA != isHackedB) return isHackedA ? 1 : -1;

            // 6. When outside (e.g. Dumping Ground), prefer cards carried with the player in afterhourWindow
            if (inReachA != inReachB) return inReachA ? -1 : 1;

            // 7. Non-Trashcan cards beat Trashcan-parked Hacked Blank Keycards
            //    (preserves Trashcan-parked card for Underground Exchange when player owns multiple)
            if (inTrashA != inTrashB) return inTrashA ? 1 : -1;

            // 8. Exposed outside Smuggler Bay first (reduces inspection risk faster when heat is tied)
            if (hiddenA != hiddenB) return hiddenA ? 1 : -1;

            return 0;
        }

        public static int CompareScrewToolSpecs(
            bool isOrganizerA, bool hasRoomA, bool hiddenA,
            bool isOrganizerB, bool hasRoomB, bool hiddenB)
        {
            return CompareScrewToolSpecs(
                isOrganizerA, hasRoomA, true, hiddenA,
                isOrganizerB, hasRoomB, true, hiddenB);
        }

        public static int CompareScrewToolSpecs(
            bool isOrganizerA, bool hasRoomA, bool inReachA, bool hiddenA,
            bool isOrganizerB, bool hasRoomB, bool inReachB, bool hiddenB)
        {
            // 1. Material Compactor tool (Parts Organizer / Scrap Compactor / Wire Spooler) with room
            //    beats standard single-purpose tool (auto-absorbs salvaged materials)
            bool roomOrgA = (isOrganizerA && hasRoomA);
            bool roomOrgB = (isOrganizerB && hasRoomB);
            if (roomOrgA != roomOrgB) return roomOrgA ? -1 : 1;

            // 2. Compactor tool tie-break before standard tool
            if (isOrganizerA != isOrganizerB) return isOrganizerA ? -1 : 1;

            // 3. When outside (e.g. Dumping Ground), prefer tools carried in the player's Backpack/Pockets
            //    so salvaged materials absorb into the compactor on hand first
            if (inReachA != inReachB) return inReachA ? -1 : 1;

            // 4. Outside Smuggler Bay before hidden inside Smuggler Bay
            if (hiddenA != hiddenB) return hiddenA ? 1 : -1;
            return 0;
        }

        public static int CompareExtractorSpecs(
            bool isAdvancedA, int usesA, bool hiddenA,
            bool isAdvancedB, int usesB, bool hiddenB)
        {
            return CompareExtractorSpecs(
                isAdvancedA, usesA, true, hiddenA,
                isAdvancedB, usesB, true, hiddenB);
        }

        public static int CompareExtractorSpecs(
            bool isAdvancedA, int usesA, bool inReachA, bool hiddenA,
            bool isAdvancedB, int usesB, bool inReachB, bool hiddenB)
        {
            // 1. Advanced Module Extractor (infinite uses, 0 charge cost) always beats Basic Module Extractor
            if (isAdvancedA != isAdvancedB) return isAdvancedA ? -1 : 1;

            // 2. Among Basic Module Extractors, consume the one with fewer remaining charges first
            //    to keep brand-new 6/6 extractors pristine
            if (!isAdvancedA && usesA != usesB)
            {
                return usesA.CompareTo(usesB);
            }

            // 3. When outside (e.g. Dumping Ground), prefer extractors carried with the player
            if (inReachA != inReachB) return inReachA ? -1 : 1;

            // 4. Outside Smuggler Bay before hidden inside Smuggler Bay
            if (hiddenA != hiddenB) return hiddenA ? 1 : -1;
            return 0;
        }

        /// <summary>
        /// Pure circuit-topology simulator matching RuinedMachineHelper.GetConnectedComponents +
        /// GetTriggeredAntiTampers + GetWireRun + FireAntiTampers:
        /// Returns true iff cutting targetWireIdx (or its connected wire run when cutConnectedRun == true)
        /// leaves at least one connected, currently armed Anti-Tamper still receiving power from a live battery.
        /// </summary>
        public static bool WouldWireCutDetonateCircuit(
            int targetWireIdx,
            int[][] adj,
            bool[] isWire,
            bool[] isLivePower,
            bool[] isArmedAntiTamper,
            bool cutConnectedRun)
        {
            if (adj == null || isWire == null || isLivePower == null || isArmedAntiTamper == null)
                return false;
            int n = adj.Length;
            if (targetWireIdx < 0 || targetWireIdx >= n || !isWire[targetWireIdx])
                return false;

            // 1. Identify which armed Anti-Tampers are currently connected to targetWireIdx before the cut
            List<int> triggered = new List<int>(4);
            bool[] visited = new bool[n];
            int[] queue = new int[n];

            for (int at = 0; at < n; at++)
            {
                if (!isArmedAntiTamper[at]) continue;

                for (int k = 0; k < n; k++) visited[k] = false;
                int head = 0;
                int tail = 0;
                visited[at] = true;
                queue[tail++] = at;

                bool reachesTarget = false;
                while (head < tail)
                {
                    int cur = queue[head++];
                    if (cur != at && !isWire[cur]) continue;

                    int[] neighbors = adj[cur];
                    if (neighbors == null) continue;
                    for (int j = 0; j < neighbors.Length; j++)
                    {
                        int nb = neighbors[j];
                        if (nb < 0 || nb >= n || visited[nb]) continue;
                        if (nb == targetWireIdx)
                        {
                            reachesTarget = true;
                            break;
                        }
                        visited[nb] = true;
                        queue[tail++] = nb;
                    }
                    if (reachesTarget) break;
                }

                if (reachesTarget)
                {
                    triggered.Add(at);
                }
            }

            if (triggered.Count == 0) return false;

            // 2. Mark wire(s) removed by this cut
            bool[] removed = new bool[n];
            removed[targetWireIdx] = true;
            if (cutConnectedRun)
            {
                int head = 0;
                int tail = 0;
                queue[tail++] = targetWireIdx;
                while (head < tail)
                {
                    int cur = queue[head++];
                    int[] neighbors = adj[cur];
                    if (neighbors == null) continue;
                    for (int j = 0; j < neighbors.Length; j++)
                    {
                        int nb = neighbors[j];
                        if (nb < 0 || nb >= n || removed[nb] || !isWire[nb]) continue;
                        removed[nb] = true;
                        queue[tail++] = nb;
                    }
                }
            }

            // 3. Check whether any triggered Anti-Tamper still reaches a live power cell without removed wires
            for (int t = 0; t < triggered.Count; t++)
            {
                int at = triggered[t];
                if (removed[at]) continue;

                for (int k = 0; k < n; k++) visited[k] = false;
                int head = 0;
                int tail = 0;
                visited[at] = true;
                queue[tail++] = at;

                while (head < tail)
                {
                    int cur = queue[head++];
                    if (cur != at && !isWire[cur]) continue;

                    int[] neighbors = adj[cur];
                    if (neighbors == null) continue;
                    for (int j = 0; j < neighbors.Length; j++)
                    {
                        int nb = neighbors[j];
                        if (nb < 0 || nb >= n || removed[nb] || visited[nb]) continue;
                        if (isLivePower[nb])
                        {
                            return true;
                        }
                        visited[nb] = true;
                        queue[tail++] = nb;
                    }
                }
            }

            return false;
        }

        private static bool WouldTriggerAntiTamperDirect(GameItem target, bool includeSelfIfAntiTamper)
        {
            if (target == null) return false;
            if (includeSelfIfAntiTamper && RuinedMachineHelper.IsAntiTamperArmed(target))
            {
                return true;
            }
            List<GameItem> triggered = RuinedMachineHelper.GetTriggeredAntiTampers(target);
            return triggered != null && triggered.Count > 0;
        }

        private static bool WouldTriggerAntiTamperOnWireCut(GameItem wire, bool cutConnectedRun)
        {
            if (wire == null) return false;
            GameInventory grid = wire.parentInventory;
            if (grid == null) return false;

            List<GameItem> items = grid.childItems;
            if (items == null || items.Count == 0) return false;

            int n = items.Count;
            int targetIdx = -1;
            bool anyArmed = false;

            bool[] isWire = new bool[n];
            bool[] isLivePower = new bool[n];
            bool[] isArmedAt = new bool[n];

            for (int i = 0; i < n; i++)
            {
                GameItem it = items[i];
                if (it == null) continue;
                if (it == wire) targetIdx = i;
                isWire[i] = it.IsTag("RUINED_WIRE_TAG");
                if (RuinedMachineHelper.IsAntiTamperArmed(it))
                {
                    isArmedAt[i] = true;
                    anyArmed = true;
                }
                if (it.IsTag("power_source_item"))
                {
                    TagState ts = it.GetTagReadonly("power_source_item_energy");
                    if (ts != null && ts.GetInt() > 0)
                    {
                        isLivePower[i] = true;
                    }
                }
            }

            if (targetIdx < 0 || !anyArmed) return false;

            int[][] adj = new int[n][];
            for (int i = 0; i < n; i++)
            {
                if (!isWire[i] && !isArmedAt[i]) continue;
                GameItem it = items[i];
                if (it == null) continue;
                List<GameItem> adjItems = it.FindAdjacentType<GameItem>();
                if (adjItems == null || adjItems.Count == 0) continue;

                List<int> idxs = new List<int>(adjItems.Count);
                for (int j = 0; j < adjItems.Count; j++)
                {
                    int found = items.IndexOf(adjItems[j]);
                    if (found >= 0) idxs.Add(found);
                }
                adj[i] = idxs.ToArray();
            }

            return WouldWireCutDetonateCircuit(targetIdx, adj, isWire, isLivePower, isArmedAt, cutConnectedRun);
        }

        private static int CompareKeycardCandidates(
            GameItem a, string lockA, bool isHackedA, bool inTrashA,
            GameItem b, string lockB, bool isHackedB, bool inTrashB,
            string requiredLockId)
        {
            bool stolenA = (!isHackedA && StolenHelper.IsStolenItem(a));
            bool stolenB = (!isHackedB && StolenHelper.IsStolenItem(b));
            int heatA = stolenA ? GetHeat(a) : 0;
            int heatB = stolenB ? GetHeat(b) : 0;
            int contraA = isHackedA ? 0 : ContrabandHelper.GetContrabandLevelInInt(a);
            int contraB = isHackedB ? 0 : ContrabandHelper.GetContrabandLevelInInt(b);
            bool inReachA = IsInLocalReach(a);
            bool inReachB = IsInLocalReach(b);
            bool hiddenA = a.IsRootedInSmugglerBay();
            bool hiddenB = b.IsRootedInSmugglerBay();

            return CompareCandidateSpecs(
                lockA, isHackedA, stolenA, heatA, contraA, inReachA, inTrashA, hiddenA,
                lockB, isHackedB, stolenB, heatB, contraB, inReachB, inTrashB, hiddenB,
                requiredLockId);
        }

        private static GameItem FindBestDismantleTool(GameItem target, string compactorId, string basicToolId, string yieldMaterialId)
        {
            PlayerStore store = PlayerStore.Instance;
            if (store == null) return null;

            List<GameItem> allOwned = store.FindAllItem(true);
            if (allOwned == null || allOwned.Count == 0) return null;

            GameItem bestTool = null;
            bool bestIsCompactor = false;
            bool bestHasRoom = false;
            bool bestInReach = false;
            bool bestHidden = false;

            for (int i = 0; i < allOwned.Count; i++)
            {
                GameItem tool = allOwned[i];
                if (tool == null || tool == target) continue;
                if (tool.unitCount <= 0) continue;

                string id = tool.identifier;
                bool isCompactor = (!string.IsNullOrEmpty(compactorId) && id == compactorId);
                bool isBasic = (!string.IsNullOrEmpty(basicToolId) && id == basicToolId);
                if (!isCompactor && !isBasic) continue;

                if (!GeneralHelper.IsItemOwned(tool)) continue;
                if (IsOwnerGameplayLocked(tool)) continue;
                if (IsBlockedByAncestorLockOrSelf(tool, target)) continue;
                if (IsInTrash(tool)) continue;

                bool hidden = tool.IsRootedInSmugglerBay();
                if (!SearchSmugglerBays && hidden) continue;

                bool hasRoom = isCompactor && HasCompactorRoom(tool, compactorId, yieldMaterialId);
                bool inReach = IsInLocalReach(tool);
                if (bestTool == null || CompareScrewToolSpecs(isCompactor, hasRoom, inReach, hidden, bestIsCompactor, bestHasRoom, bestInReach, bestHidden) < 0)
                {
                    bestTool = tool;
                    bestIsCompactor = isCompactor;
                    bestHasRoom = hasRoom;
                    bestInReach = inReach;
                    bestHidden = hidden;
                }
            }

            return bestTool;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool IsShopReady()
        {
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null || !entry.isActiveAndEnabled) return false;
            if (RenderHandler.current == null || RenderHandler.current.tempRoot == null) return false;
            return true;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void PlayExtractorAudio()
        {
            EmporiumAudioPlayer audio = EmporiumAudioPlayer.Instance;
            if (audio != null && audio.ratchet2 != null)
            {
                audio.ratchet2.Play();
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void PlayBlockedGuardAudio()
        {
            EmporiumAudioPlayer audio = EmporiumAudioPlayer.Instance;
            if (audio != null && audio.audioNegativeTwoBeep != null)
            {
                audio.audioNegativeTwoBeep.Play();
            }
        }

        public static void TryAutoUnlockBox(GameItem box)
        {
            TryAutoUnlockTarget(box);
        }

        public static bool TryAutoUnlockTarget(GameItem box)
        {
            if (!Enabled || box == null) return false;
            try
            {
                if (!IsShopReady()) return false;
                if (!GeneralHelper.IsItemOwned(box)) return false;

                bool isSwiper = RuinedMachineHelper.IsLockedSwiper(box);
                if (isSwiper && !UnlockCardSwipers) return false;

                if (IsInTrash(box)) return false;
                if (IsBlockedByAncestorLockOrSelf(box, null)) return false;
                if (!LockHelper.IsCurrentlyLocked(box)) return false;

                string requiredLockId = LockHelper.GetLock(box);
                if (string.IsNullOrEmpty(requiredLockId)) return false;

                PlayerStore store = PlayerStore.Instance;
                if (store == null) return false;

                List<GameItem> allOwned = store.FindAllItem(true);
                if (allOwned == null || allOwned.Count == 0) return false;

                GameItem bestCard = null;
                string bestCardLockId = null;
                bool bestIsHacked = false;
                bool bestInTrash = false;

                for (int i = 0; i < allOwned.Count; i++)
                {
                    GameItem card = allOwned[i];
                    if (card == null || card == box) continue;
                    if (card.unitCount <= 0) continue;

                    bool isHacked = HackedKeycardHelper.IsHackedKeycard(card);
                    string cardLockId = null;

                    if (isHacked)
                    {
                        if (!UseHackedKeycards) continue;
                        if (HackedKeycardHelper.GetCharges(card, requiredLockId) > 0 && LockHelper.CanOpenLock(box, requiredLockId))
                        {
                            cardLockId = requiredLockId;
                        }
                        else if (requiredLockId != "LOCK_ID_COMMAND" && AllowCommandFallback
                            && HackedKeycardHelper.GetCharges(card, "LOCK_ID_COMMAND") > 0
                            && LockHelper.CanOpenLock(box, "LOCK_ID_COMMAND"))
                        {
                            cardLockId = "LOCK_ID_COMMAND";
                        }
                        if (cardLockId == null) continue;
                    }
                    else
                    {
                        cardLockId = GetKeycardLockId(card);
                        if (cardLockId == null) continue;

                        bool isExact = (cardLockId == requiredLockId);
                        bool isCmdFallback = (!isExact && cardLockId == "LOCK_ID_COMMAND" && AllowCommandFallback);
                        if (!isExact && !isCmdFallback) continue;

                        if (!LockHelper.CanOpenLock(box, cardLockId)) continue;

                        bool isStolen = StolenHelper.IsStolenItem(card);
                        if (!isStolen && !AllowCleanKeycards) continue;
                    }

                    if (!GeneralHelper.IsItemOwned(card)) continue;
                    if (GeneralHelper.IsItemLocked(card) || card.IsTag("ITEM_BEHIND_LOCK_TAG")) continue;
                    if (IsBlockedByAncestorLockOrSelf(card, box)) continue;

                    bool inTrash = IsInTrash(card);
                    if (inTrash && !isHacked) continue;

                    if (!SearchSmugglerBays && card.IsRootedInSmugglerBay()) continue;

                    if (bestCard == null || CompareKeycardCandidates(
                        card, cardLockId, isHacked, inTrash,
                        bestCard, bestCardLockId, bestIsHacked, bestInTrash,
                        requiredLockId) < 0)
                    {
                        bestCard = card;
                        bestCardLockId = cardLockId;
                        bestIsHacked = isHacked;
                        bestInTrash = inTrash;
                    }
                }

                if (bestCard != null && bestCardLockId != null)
                {
                    if (bestIsHacked)
                    {
                        HackedKeycardHelper.UseOnLock(bestCard, box);
                    }
                    else
                    {
                        // Calling LockHelper.TryOpenLock natively triggers KeycardStack.OpenLockPatch.Prefix,
                        // which splits exactly 1 card from a stack so stacked keycards are fully preserved!
                        LockHelper.TryOpenLock(bestCard, box, bestCardLockId);
                    }
                    return !LockHelper.IsCurrentlyLocked(box);
                }
            }
            catch
            {
            }
            return false;
        }

        public static bool TryAutoUnscrew(GameItem screw)
        {
            if (!Enabled || !UnscrewOnDoubleClick || screw == null) return false;
            try
            {
                if (!IsShopReady()) return false;
                if (!RuinedMachineHelper.IsInstalledScrew(screw)) return false;
                if (!GeneralHelper.IsItemOwned(screw)) return false;
                if (IsInTrash(screw)) return false;
                if (IsBlockedByAncestorLockOrSelf(screw, null)) return false;

                GameItem bestTool = FindBestDismantleTool(screw, "parts_organizer", "screwdriver", "nuts_metal");
                if (bestTool != null)
                {
                    if (SafeDismantleGuard && WouldTriggerAntiTamperDirect(screw, false))
                    {
                        PlayBlockedGuardAudio();
                        return true;
                    }
                    RuinedMachineHelper.OnScrewdriverUsed(screw, bestTool);
                    bestTool.Validate();
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        public static bool TryAutoCutStructuralPanel(GameItem panel)
        {
            if (!Enabled || !CutStructuralPanels || panel == null) return false;
            try
            {
                if (!IsShopReady()) return false;
                if (!panel.IsTag("RUINED_STRUCTURAL_PANEL_TAG")) return false;
                if (!GeneralHelper.IsItemOwned(panel)) return false;
                if (IsInTrash(panel)) return false;
                if (IsBlockedByAncestorLockOrSelf(panel, null)) return false;

                GameItem bestTool = FindBestDismantleTool(panel, "scrap_compactor", "welder", "scrap_metal");
                if (bestTool != null)
                {
                    if (SafeDismantleGuard && WouldTriggerAntiTamperDirect(panel, false))
                    {
                        PlayBlockedGuardAudio();
                        return true;
                    }
                    RuinedMachineHelper.OnWelderUsed(panel, bestTool);
                    bestTool.Validate();
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        public static bool IsAccessPanelToPry(GameItem panel)
        {
            return panel != null && panel.IsTag("RUINED_ACCESS_PANEL_TAG") && !RuinedMachineHelper.IsRemoved(panel);
        }

        public static bool TryAutoPryAccessPanel(GameItem panel)
        {
            if (!Enabled || panel == null) return false;
            try
            {
                if (!IsShopReady()) return false;
                if (!IsAccessPanelToPry(panel)) return false;
                if (!GeneralHelper.IsItemOwned(panel)) return false;
                if (IsInTrash(panel)) return false;
                if (IsBlockedByAncestorLockOrSelf(panel, null)) return false;
                if (RuinedMachineHelper.IsFrozenInPlace(panel)) return false;

                if (SafeDismantleGuard && WouldTriggerAntiTamperDirect(panel, false))
                {
                    PlayBlockedGuardAudio();
                    return true;
                }

                if (CutStructuralPanels)
                {
                    GameItem bestCompactor = FindBestDismantleTool(panel, "scrap_compactor", null, "scrap_metal");
                    if (bestCompactor != null && HasCompactorRoom(bestCompactor, "scrap_compactor", "scrap_metal"))
                    {
                        RuinedMachineHelper.PryAccessPanel(panel, bestCompactor);
                        bestCompactor.Validate();
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        public static bool TryAutoCutWire(GameItem wire)
        {
            if (!Enabled || !CutWiresOnDoubleClick || wire == null) return false;
            try
            {
                if (!IsShopReady()) return false;
                if (!wire.IsTag("RUINED_WIRE_TAG")) return false;
                if (!GeneralHelper.IsItemOwned(wire)) return false;
                if (IsInTrash(wire)) return false;
                if (IsBlockedByAncestorLockOrSelf(wire, null)) return false;

                GameItem bestTool = FindBestDismantleTool(wire, "wire_spooler", "wire_cutter", "wire");
                if (bestTool != null)
                {
                    bool cutConnectedRun = (bestTool.identifier == "wire_spooler" && MaterialCompactorHelper.CutsConnectedWires(bestTool));
                    if (SafeDismantleGuard && WouldTriggerAntiTamperOnWireCut(wire, cutConnectedRun))
                    {
                        PlayBlockedGuardAudio();
                        return true;
                    }

                    if (cutConnectedRun)
                    {
                        RuinedMachineHelper.OnWireSpoolerUsed(wire, bestTool);
                    }
                    else
                    {
                        RuinedMachineHelper.OnWireCutterUsed(wire, bestTool);
                    }
                    bestTool.Validate();
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        public static bool TryAutoExtractAntiTamper(GameItem device)
        {
            if (!Enabled || !ExtractAntiTamperOnDoubleClick || device == null) return false;
            try
            {
                if (!IsShopReady()) return false;
                if (!device.IsTag("RUINED_ANTI_TAMPER_TAG")) return false;
                if (!GeneralHelper.IsItemOwned(device)) return false;
                if (IsInTrash(device)) return false;
                if (IsBlockedByAncestorLockOrSelf(device, null)) return false;

                GameItem bestTool = FindBestDismantleTool(device, "parts_organizer", "screwdriver", "common_electronic");
                if (bestTool != null)
                {
                    if (SafeDismantleGuard && WouldTriggerAntiTamperDirect(device, true))
                    {
                        PlayBlockedGuardAudio();
                        return true;
                    }
                    RuinedMachineHelper.OnScrewdriverUsed(device, bestTool);
                    bestTool.Validate();
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        public static bool TryAutoExtractStuckModule(GameItem moduleItem)
        {
            if (!Enabled || !ExtractStuckModules || moduleItem == null) return false;
            try
            {
                if (!IsShopReady()) return false;
                if (!moduleItem.IsTag("MODULE_STUCK_TAG")) return false;
                if (!GeneralHelper.IsItemOwned(moduleItem)) return false;
                if (GeneralHelper.IsItemLocked(moduleItem)) return false;
                if (IsInTrash(moduleItem)) return false;
                if (IsBlockedByAncestorLockOrSelf(moduleItem, null)) return false;

                PlayerStore store = PlayerStore.Instance;
                if (store == null) return false;

                List<GameItem> allOwned = store.FindAllItem(true);
                if (allOwned == null || allOwned.Count == 0) return false;

                GameItem bestExtractor = null;
                bool bestIsAdv = false;
                int bestUses = 0;
                bool bestInReach = false;
                bool bestHidden = false;

                for (int i = 0; i < allOwned.Count; i++)
                {
                    GameItem tool = allOwned[i];
                    if (tool == null || tool == moduleItem) continue;
                    if (tool.unitCount <= 0) continue;

                    string id = tool.identifier;
                    bool isAdv = (id == "module_extractor_advanced");
                    bool isBasic = (id == "module_extractor");
                    if (!isAdv && !isBasic) continue;

                    if (isBasic && !UseCountHelper.CanUse(tool, 1)) continue;

                    if (!GeneralHelper.IsItemOwned(tool)) continue;
                    if (IsOwnerGameplayLocked(tool)) continue;
                    if (IsBlockedByAncestorLockOrSelf(tool, moduleItem)) continue;
                    if (IsInTrash(tool)) continue;

                    bool hidden = tool.IsRootedInSmugglerBay();
                    if (!SearchSmugglerBays && hidden) continue;

                    int uses = isBasic ? GetRemainingUses(tool) : int.MaxValue;
                    bool inReach = IsInLocalReach(tool);
                    if (bestExtractor == null || CompareExtractorSpecs(isAdv, uses, inReach, hidden, bestIsAdv, bestUses, bestInReach, bestHidden) < 0)
                    {
                        bestExtractor = tool;
                        bestIsAdv = isAdv;
                        bestUses = uses;
                        bestInReach = inReach;
                        bestHidden = hidden;
                    }
                }

                if (bestExtractor != null)
                {
                    ModuleHelper.SetModuleUnstuck(moduleItem);
                    PlayExtractorAudio();
                    if (!bestIsAdv)
                    {
                        UseCountHelper.Use(bestExtractor, 1);
                    }
                    moduleItem.Validate();
                    bestExtractor.Validate();
                    return !moduleItem.IsTag("MODULE_STUCK_TAG");
                }
            }
            catch
            {
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "OpenContentAction")]
    public static class Patch_OpenContentAction
    {
        public static void Prefix(GameItem newItem, Vector2 mousePosition)
        {
            ModEntry.TryAutoUnlockBox(newItem);
        }
    }

    [HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "DoubleClickAction")]
    public static class Patch_DoubleClickAction
    {
        public static bool Prefix(GameItem newItem, Vector2 mousePosition)
        {
            if (newItem == null || newItem.contentWindow != null) return true;

            if (RuinedMachineHelper.IsLockedSwiper(newItem))
            {
                if (ModEntry.TryAutoUnlockTarget(newItem)) return false;
                return true;
            }

            if (RuinedMachineHelper.IsInstalledScrew(newItem))
            {
                if (ModEntry.TryAutoUnscrew(newItem)) return false;
                return true;
            }

            if (newItem.IsTag("RUINED_STRUCTURAL_PANEL_TAG"))
            {
                if (ModEntry.TryAutoCutStructuralPanel(newItem)) return false;
                return true;
            }

            if (ModEntry.IsAccessPanelToPry(newItem))
            {
                if (ModEntry.TryAutoPryAccessPanel(newItem)) return false;
                return true;
            }

            if (newItem.IsTag("RUINED_WIRE_TAG"))
            {
                if (ModEntry.TryAutoCutWire(newItem)) return false;
                return true;
            }

            if (newItem.IsTag("RUINED_ANTI_TAMPER_TAG"))
            {
                if (ModEntry.TryAutoExtractAntiTamper(newItem)) return false;
                return true;
            }

            if (newItem.IsTag("MODULE_STUCK_TAG"))
            {
                if (ModEntry.TryAutoExtractStuckModule(newItem)) return false;
                return true;
            }

            return true;
        }
    }
}
