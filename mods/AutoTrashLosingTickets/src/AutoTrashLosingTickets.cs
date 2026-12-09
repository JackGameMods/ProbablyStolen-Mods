using System;
using System.Collections.Generic;
using HarmonyLib;

namespace AutoTrashLosingTickets
{
    public class ModEntry : IMod
    {
        public const string MOD_ID = "auto_trash_losing_tickets";

        private static Harmony _harmony;
        private static ConfigEntry<bool> _trashScratchersEntry;
        private static ConfigEntry<bool> _trashLotteryEntry;
        private static ConfigEntry<bool> _destroyInsteadEntry;
        private static ConfigEntry<bool> _quickScratchOnOpenEntry;
        private static ConfigEntry<bool> _autoCloseLosingEntry;
        private static GameItem _pendingScratcher;
        private static GameItem _lastOpenScratcher;
        private static bool _wasScratcherUIOpen;

        public static bool TrashScratchers
        {
            get { return _trashScratchersEntry == null || _trashScratchersEntry.Value; }
        }

        public static bool TrashLottery
        {
            get { return _trashLotteryEntry == null || _trashLotteryEntry.Value; }
        }

        public static bool DestroyInstead
        {
            get { return _destroyInsteadEntry != null && _destroyInsteadEntry.Value; }
        }

        public static bool QuickScratchOnOpen
        {
            get { return _quickScratchOnOpenEntry == null || _quickScratchOnOpenEntry.Value; }
        }

        public static bool AutoCloseLosing
        {
            get { return _autoCloseLosingEntry == null || _autoCloseLosingEntry.Value; }
        }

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
                string sec = "One-Click Scratch & Trash";
                _trashScratchersEntry = cfg.Define("trash_losing_scratchers", true, sec,
                    delegate { return L("config_scratchers", "自動清理未中獎刮刮樂"); },
                    delegate { return L("config_scratchers_desc", "刮完且未中獎的刮刮樂自動移入垃圾桶，中獎的會保留。"); }, false);
                _trashLotteryEntry = cfg.Define("trash_losing_lottery", true, sec,
                    delegate { return L("config_lottery", "自動清理未中獎彩券"); },
                    delegate { return L("config_lottery_desc", "開獎後未中獎的彩券自動移入垃圾桶，未開獎與中獎的會保留。"); }, false);
                _destroyInsteadEntry = cfg.Define("destroy_instead_of_trash", false, sec,
                    delegate { return L("config_destroy", "直接銷毀而非移入垃圾桶"); },
                    delegate { return L("config_destroy_desc", "預設關閉（移入垃圾桶）；開啟後直接銷毀未中獎票券。"); }, false);
                _quickScratchOnOpenEntry = cfg.Define("quick_scratch_on_open", true, sec,
                    delegate { return L("config_quick_scratch", "開啟刮刮樂自動一鍵全刮"); },
                    delegate { return L("config_quick_scratch_desc", "打開刮刮樂時立即一次刮開全部 3 格（在刮刮樂介面也可隨時按空白鍵或右鍵全刮）。"); }, false);
                _autoCloseLosingEntry = cfg.Define("auto_close_losing", true, sec,
                    delegate { return L("config_auto_close_losing", "未中獎刮刮樂自動關閉視窗"); },
                    delegate { return L("config_auto_close_losing_desc", "開啟後，一鍵刮完若沒中獎會自動關閉並丟入垃圾桶；有中獎則保持開啟。"); }, false);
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
            _pendingScratcher = null;
            _lastOpenScratcher = null;
            _wasScratcherUIOpen = false;
        }

        public static bool IsAlreadyInTrash(GameItem item)
        {
            if (item == null) return true;
            try
            {
                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry == null) return false;
                if (entry.trashcanInvElement != null && item.parentInventory == entry.trashcanInvElement) return true;
                if (entry.trashInvElement != null && item.parentInventory == entry.trashInvElement) return true;
            }
            catch
            {
            }
            return false;
        }

        public static bool IsLosingLotteryTicket(GameItem item)
        {
            if (item == null) return false;
            try
            {
                if (!item.IsTag("LOTTERY_TICKET_TAG")) return false;
                if (item.IsTag("LOTTERY_IS_WINNING_TAG")) return false;
                if (LotteryHelper.CanRedeemPrize(item)) return false;
                return item.spritePath == "lottery_old";
            }
            catch
            {
                return false;
            }
        }

        public static bool IsLosingScratcher(GameItem item)
        {
            if (item == null) return false;
            try
            {
                if (!item.IsTag("SCRATCHER_STATE1") && !item.IsTag("SCRATCHER_STATE2") && !item.IsTag("SCRATCHER_STATE3"))
                {
                    // Fallback: check via ScratcherHelper only on items that are actually scratchers
                    if (item.identifier == null || item.identifier.IndexOf("scratch", StringComparison.OrdinalIgnoreCase) < 0)
                        return false;
                }
                if (!ScratcherHelper.IsFullyScratched(item)) return false;
                if (ScratcherHelper.CanRedeemPrize(item)) return false;
                if (LotteryHelper.CanRedeemPrize(item)) return false;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void CloseScratcherUIIfOpen()
        {
            try
            {
                ScratcherUIManager ui = ScratcherUIManager.Instance;
                if (ui != null && ui.ui != null && ui.ui.activeInHierarchy)
                {
                    ui.CloseUI();
                }
            }
            catch
            {
            }
        }

        public static void DisposeTicket(GameItem item)
        {
            if (item == null) return;
            try
            {
                if (!GeneralHelper.IsItemOwned(item)) return;
                if (IsAlreadyInTrash(item)) return;

                if (DestroyInstead)
                {
                    item.Destroy();
                }
                else
                {
                    EmporiumEntry entry = EmporiumEntry.Instance;
                    if (entry != null && entry.trashcanInvElement != null)
                    {
                        GraphUtils.TryAcceptAll(entry.trashcanInvElement, item, -1);
                    }
                    else
                    {
                        ModHelper.MoveItemToTrash(item);
                    }
                }
            }
            catch
            {
            }
        }

        public static void QuickScratchCurrent(ScratcherUIManager ui)
        {
            if (ui == null) return;
            try
            {
                GameItem item = ui.currentActiveScratcherItem;
                if (item == null) return;
                if (ScratcherHelper.IsFullyScratched(item)) return;

                LotteryHelper.OnScratcherStarted();

                List<ScratchInput> inputs = ui.scratchInputs;
                if (inputs != null)
                {
                    for (int i = 0; i < inputs.Count; i++)
                    {
                        if (inputs[i] != null)
                        {
                            inputs[i].RevealAll();
                        }
                    }
                }
                for (int slot = 1; slot <= 3; slot++)
                {
                    ui.OnScratchComplete(slot);
                }

                if (AutoCloseLosing && TrashScratchers && IsLosingScratcher(item))
                {
                    _pendingScratcher = item;
                    ui.CloseUI();
                }
            }
            catch
            {
            }
        }

        public static void OnScratcherFinished(GameItem ticket, int reward)
        {
            if (!TrashScratchers || ticket == null || reward > 0) return;
            try
            {
                if (!ScratcherHelper.IsFullyScratched(ticket)) return;
                if (ScratcherHelper.CanRedeemPrize(ticket)) return;

                ScratcherUIManager ui = ScratcherUIManager.Instance;
                if (ui != null && ui.ui != null && ui.ui.activeInHierarchy)
                {
                    _pendingScratcher = ticket;
                }
                else
                {
                    DisposeTicket(ticket);
                }
            }
            catch
            {
            }
        }

        public static void TrackScratcherUIState(ScratcherUIManager ui)
        {
            if (ui == null) return;
            bool isOpen = (ui.ui != null && ui.ui.activeInHierarchy);
            if (isOpen)
            {
                _wasScratcherUIOpen = true;
                if (ui.currentActiveScratcherItem != null)
                {
                    _lastOpenScratcher = ui.currentActiveScratcherItem;
                }
            }
            else if (_wasScratcherUIOpen)
            {
                _wasScratcherUIOpen = false;
                FlushClosedScratcher(ui);
            }
        }

        public static void FlushClosedScratcher(ScratcherUIManager ui)
        {
            GameItem pending = _pendingScratcher;
            GameItem lastOpen = _lastOpenScratcher;
            GameItem active = (ui != null) ? ui.currentActiveScratcherItem : null;

            _pendingScratcher = null;
            _lastOpenScratcher = null;
            _wasScratcherUIOpen = false;

            if (ui != null && (ui.ui == null || !ui.ui.activeInHierarchy) && ui.currentActiveScratcherItem != null)
            {
                ui.currentActiveScratcherItem = null;
            }

            if (!TrashScratchers) return;

            if (pending != null && IsLosingScratcher(pending))
            {
                DisposeTicket(pending);
            }
            if (lastOpen != null && lastOpen != pending && IsLosingScratcher(lastOpen))
            {
                DisposeTicket(lastOpen);
            }
            if (active != null && active != pending && active != lastOpen && IsLosingScratcher(active))
            {
                DisposeTicket(active);
            }
        }

        public static void FlushPendingScratcher()
        {
            FlushClosedScratcher(ScratcherUIManager.Instance);
        }

        public static void CleanupAllOwnedLosingTickets()
        {
            try
            {
                if (!TrashScratchers && !TrashLottery) return;
                PlayerStore store = PlayerStore.Instance;
                if (store == null) return;

                List<GameItem> items = store.FindAllItem(true);
                if (items == null) return;

                List<GameItem> toDispose = new List<GameItem>();
                for (int i = 0; i < items.Count; i++)
                {
                    GameItem it = items[i];
                    if (it == null || IsAlreadyInTrash(it)) continue;

                    if (TrashLottery && IsLosingLotteryTicket(it))
                    {
                        toDispose.Add(it);
                    }
                    else if (TrashScratchers && IsLosingScratcher(it))
                    {
                        toDispose.Add(it);
                    }
                }

                for (int i = 0; i < toDispose.Count; i++)
                {
                    DisposeTicket(toDispose[i]);
                }
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(LotteryHelper), "OnScratcherFinished")]
    public static class Patch_OnScratcherFinished
    {
        public static void Postfix(GameItem ticket, int reward)
        {
            ModEntry.OnScratcherFinished(ticket, reward);
        }
    }

    [HarmonyPatch(typeof(ScratcherUIManager), "OpenUI")]
    public static class Patch_OpenScratcherUI
    {
        public static bool Prefix(GameItem gameItem)
        {
            if (ModEntry.TrashScratchers && gameItem != null && GeneralHelper.IsItemOwned(gameItem) && !ModEntry.IsAlreadyInTrash(gameItem) && ModEntry.IsLosingScratcher(gameItem))
            {
                ModEntry.DisposeTicket(gameItem);
                ModEntry.CloseScratcherUIIfOpen();
                return false;
            }
            return true;
        }

        public static void Postfix(ScratcherUIManager __instance)
        {
            if (ModEntry.QuickScratchOnOpen)
            {
                ModEntry.QuickScratchCurrent(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(LotteryHelper), "TryRedeemPrize")]
    public static class Patch_TryRedeemPrize
    {
        public static void Postfix(GameItem gameItem, bool __result)
        {
            if (__result)
            {
                ModEntry.CloseScratcherUIIfOpen();
            }
        }
    }

    [HarmonyPatch(typeof(ScratcherUIManager), "Update")]
    public static class Patch_UpdateScratcherUI
    {
        public static void Postfix(ScratcherUIManager __instance)
        {
            if (__instance == null) return;
            ModEntry.TrackScratcherUIState(__instance);

            UnityEngine.GameObject uiObj = __instance.ui;
            if (uiObj == null || !uiObj.activeInHierarchy) return;

            if (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Space) || UnityEngine.Input.GetMouseButtonDown(1))
            {
                ModEntry.QuickScratchCurrent(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(StoreUIManager), "CloseTopmostEscapeTarget")]
    public static class Patch_EscapeClose
    {
        public static void Postfix(bool __result)
        {
            if (!__result) return;
            ScratcherUIManager ui = ScratcherUIManager.Instance;
            if (ui != null && (ui.ui == null || !ui.ui.activeInHierarchy))
            {
                ModEntry.FlushClosedScratcher(ui);
            }
        }
    }

    [HarmonyPatch(typeof(ScratcherUIManager), "CloseUI")]
    public static class Patch_CloseScratcherUI
    {
        public static void Postfix()
        {
            ModEntry.FlushPendingScratcher();
        }
    }

    [HarmonyPatch(typeof(LotteryHelper), "CheckTicket")]
    public static class Patch_CheckTicket
    {
        public static void Postfix(GameItem item)
        {
            if (ModEntry.TrashLottery && ModEntry.IsLosingLotteryTicket(item))
            {
                ModEntry.DisposeTicket(item);
            }
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "BeginDay")]
    public static class Patch_BeginDay
    {
        public static void Postfix()
        {
            ModEntry.CleanupAllOwnedLosingTickets();
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "LoadGame")]
    public static class Patch_LoadGame
    {
        public static void Postfix()
        {
            ModEntry.CleanupAllOwnedLosingTickets();
        }
    }
}
