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
        private static ConfigEntry<bool> _allowCleanEntry;
        private static ConfigEntry<bool> _allowCmdFallbackEntry;
        private static ConfigEntry<bool> _searchSmugglerBaysEntry;

        public static bool Enabled { get { return _enabledEntry == null || _enabledEntry.Value; } }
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
                    delegate { return L("cfg_enabled", "啟用雙擊開上鎖箱"); },
                    delegate { return L("cfg_enabled_desc", "點開上鎖物資箱時，自動從店內尋找對應門禁卡開鎖（優先消耗贓物度最高的卡）。"); }, false);
                _allowCleanEntry = cfg.Define("allow_clean_keycards", true, sec,
                    delegate { return L("cfg_allow_clean", "無贓物卡時使用乾淨門禁卡"); },
                    delegate { return L("cfg_allow_clean_desc", "若店內沒有帶贓物標籤的對應門禁卡，是否自動改用一般乾淨的對應門禁卡開鎖。"); }, false);
                _allowCmdFallbackEntry = cfg.Define("allow_command_fallback", false, sec,
                    delegate { return L("cfg_allow_cmd_fallback", "允許改用萬用指揮卡（Command）"); },
                    delegate { return L("cfg_allow_cmd_fallback_desc", "當店內沒有該部門專屬門禁卡時，是否允許改用萬用的指揮部門禁卡開鎖（預設關閉）。"); }, false);
                _searchSmugglerBaysEntry = cfg.Define("search_smuggler_bays", true, sec,
                    delegate { return L("cfg_search_smuggler", "包含走私暗格內的門禁卡"); },
                    delegate { return L("cfg_search_smuggler_desc", "搜尋門禁卡時是否一併包含放在走私暗格裡的卡片（同贓物度時仍優先消耗暗格外的卡）。"); }, false);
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

        private static string GetKeycardLockId(GameItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.identifier)) return null;
            string id = item.identifier;
            if (id == "sec_keycard") return "LOCK_ID_SEC";
            if (id == "sci_keycard") return "LOCK_ID_SCI";
            if (id == "cmd_keycard") return "LOCK_ID_COMMAND";
            if (id == "med_keycard") return "LOCK_ID_MED";
            if (id == "eng_keycard") return "LOCK_ID_ENG";
            if (id == "ser_keycard") return "LOCK_ID_SER";
            if (id == "sup_keycard") return "LOCK_ID_SUP";
            return null;
        }

        private static bool IsInTrash(GameItem item)
        {
            if (item == null) return true;
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null) return false;
            if (entry.trashcanInvElement != null && item.parentInventory == entry.trashcanInvElement) return true;
            if (entry.trashInvElement != null && item.parentInventory == entry.trashInvElement) return true;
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

        private static int CompareKeycardCandidates(GameItem a, string lockA, GameItem b, string lockB, string requiredLockId)
        {
            // 1. Exact department match beats Command master fallback
            bool exactA = (lockA == requiredLockId);
            bool exactB = (lockB == requiredLockId);
            if (exactA != exactB) return exactA ? -1 : 1;

            // 2. Stolen cards beat clean cards
            bool stolenA = StolenHelper.IsStolenItem(a);
            bool stolenB = StolenHelper.IsStolenItem(b);
            if (stolenA != stolenB) return stolenA ? -1 : 1;

            // 3. Higher Heat (贓物度) first
            int heatA = GetHeat(a);
            int heatB = GetHeat(b);
            if (heatA != heatB) return heatB.CompareTo(heatA);

            // 4. Higher Contraband level first
            int contraA = ContrabandHelper.GetContrabandLevelInInt(a);
            int contraB = ContrabandHelper.GetContrabandLevelInInt(b);
            if (contraA != contraB) return contraB.CompareTo(contraA);

            // 5. Exposed outside smuggler bay first (reduces inspection risk faster when heat is tied)
            bool hiddenA = a.IsRootedInSmugglerBay();
            bool hiddenB = b.IsRootedInSmugglerBay();
            if (hiddenA != hiddenB) return hiddenA ? 1 : -1;

            return 0;
        }

        public static void TryAutoUnlockBox(GameItem box)
        {
            if (!Enabled || box == null) return;
            try
            {
                if (!GeneralHelper.IsItemOwned(box)) return;
                if (IsInTrash(box)) return;
                if (!LockHelper.IsCurrentlyLocked(box)) return;

                string requiredLockId = LockHelper.GetLock(box);
                if (string.IsNullOrEmpty(requiredLockId)) return;

                PlayerStore store = PlayerStore.Instance;
                if (store == null) return;

                List<GameItem> allOwned = store.FindAllItem(true);
                if (allOwned == null || allOwned.Count == 0) return;

                GameItem bestCard = null;
                string bestCardLockId = null;

                for (int i = 0; i < allOwned.Count; i++)
                {
                    GameItem card = allOwned[i];
                    if (card == null || card == box) continue;
                    if (card.unitCount <= 0) continue;
                    if (!GeneralHelper.IsItemOwned(card)) continue;
                    if (IsInTrash(card)) continue;
                    if (GeneralHelper.IsItemLocked(card) || card.IsTag("ITEM_BEHIND_LOCK_TAG")) continue;
                    if (!SearchSmugglerBays && card.IsRootedInSmugglerBay()) continue;

                    string cardLockId = GetKeycardLockId(card);
                    if (cardLockId == null) continue;

                    bool isExact = (cardLockId == requiredLockId);
                    bool isCmdFallback = (!isExact && cardLockId == "LOCK_ID_COMMAND" && AllowCommandFallback);
                    if (!isExact && !isCmdFallback) continue;

                    if (!LockHelper.CanOpenLock(box, cardLockId)) continue;

                    bool isStolen = StolenHelper.IsStolenItem(card);
                    if (!isStolen && !AllowCleanKeycards) continue;

                    if (bestCard == null || CompareKeycardCandidates(card, cardLockId, bestCard, bestCardLockId, requiredLockId) < 0)
                    {
                        bestCard = card;
                        bestCardLockId = cardLockId;
                    }
                }

                if (bestCard != null && bestCardLockId != null)
                {
                    // Calling LockHelper.TryOpenLock natively triggers KeycardStack.OpenLockPatch.Prefix,
                    // which splits exactly 1 card from a stack so stacked keycards are fully preserved!
                    LockHelper.TryOpenLock(bestCard, box, bestCardLockId);
                }
            }
            catch
            {
            }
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
}
