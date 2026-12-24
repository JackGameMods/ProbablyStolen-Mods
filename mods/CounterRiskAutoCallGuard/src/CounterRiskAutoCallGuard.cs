using System;
using System.Collections.Generic;
using HarmonyLib;

namespace CounterRiskAutoCallGuard
{
    public class ModEntry : IMod
    {
        public const string MOD_ID = "counter_risk_autocall_guard";

        private static Harmony _harmony;
        private static ConfigEntry<bool> _enabledEntry;
        private static ConfigEntry<bool> _pauseOnStolenEntry;
        private static ConfigEntry<bool> _pauseOnContrabandEntry;
        private static ConfigEntry<bool> _checkContainersEntry;

        public static bool Enabled { get { return _enabledEntry == null || _enabledEntry.Value; } }
        public static bool PauseOnStolen { get { return _pauseOnStolenEntry == null || _pauseOnStolenEntry.Value; } }
        public static bool PauseOnContraband { get { return _pauseOnContrabandEntry == null || _pauseOnContrabandEntry.Value; } }
        public static bool CheckContainers { get { return _checkContainersEntry == null || _checkContainersEntry.Value; } }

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
                string sec = "Counter Risk Auto-Call Guard";
                _enabledEntry = cfg.Define("enabled", true, sec,
                    delegate { return L("cfg_enabled", "啟用櫃檯風險物防誤叫客"); },
                    delegate { return L("cfg_enabled_desc", "送走客人時，若櫃檯上仍有未收起的贓物或違禁品，自動暫停叫下一位客人。"); }, false);
                _pauseOnStolenEntry = cfg.Define("pause_on_stolen", true, sec,
                    delegate { return L("cfg_pause_stolen", "桌上有贓物時暫停自動叫號"); },
                    delegate { return L("cfg_pause_stolen_desc", "送走客人時，若櫃檯（含未上鎖容器內）仍有贓物，暫停自動呼叫下一位客人，避免安檢員進門抓包。"); }, false);
                _pauseOnContrabandEntry = cfg.Define("pause_on_contraband", true, sec,
                    delegate { return L("cfg_pause_contraband", "桌上有違禁品時暫停自動叫號"); },
                    delegate { return L("cfg_pause_contraband_desc", "送走客人時，若櫃檯（含未上鎖容器內）仍有違禁品，暫停自動呼叫下一位客人。"); }, false);
                _checkContainersEntry = cfg.Define("check_containers", true, sec,
                    delegate { return L("cfg_check_containers", "檢查未上鎖容器內容物"); },
                    delegate { return L("cfg_check_containers_desc", "一併檢查放在櫃檯上且未上鎖的容器（如箱子、瓶罐）內部是否裝有贓物或違禁品。"); }, false);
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

        private static bool IsSmugglerCompartment(GameItem item)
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

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool IsShopReady()
        {
            EmporiumEntry entry = EmporiumEntry.Instance;
            RenderHandler rh = RenderHandler.current;
            return entry != null && entry.isActiveAndEnabled && rh != null && rh.tempRoot != null;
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

        private static bool InventoryHasCounterRisk(GameInventory inv, bool checkStolen, bool checkContraband)
        {
            if (inv == null || inv.childItems == null || inv.childItems.Count == 0) return false;
            for (int i = 0; i < inv.childItems.Count; i++)
            {
                GameItem it = inv.childItems[i];
                if (it == null) continue;
                if (IsSmugglerCompartment(it)) continue;

                if (checkStolen && StolenHelper.IsStolenItem(it)) return true;
                if (checkContraband && IsActiveContraband(it)) return true;

                // Contraband/stolen items inside sealed keycard crates are concealed from inspection
                // (ContrabandHelper.IsConcealedFromInspection), whereas unlocked containers (including stealUI pouches) remain risky.
                if (CheckContainers && !GeneralHelper.IsItemLocked(it) && !IsSealedOrLockedContainer(it))
                {
                    List<GameItem> inner = GraphUtils.FindAllChildrenType<GameItem>(
                        it,
                        null,
                        delegate (GameItem node)
                        {
                            return node != null && !IsSealedOrLockedContainer(node) && !IsSmugglerCompartment(node);
                        });
                    if (inner != null)
                    {
                        for (int j = 0; j < inner.Count; j++)
                        {
                            GameItem c = inner[j];
                            if (c == null || c == it || IsOwnerGameplayLocked(c)) continue;
                            if (checkStolen && StolenHelper.IsStolenItem(c)) return true;
                            if (checkContraband && IsActiveContraband(c)) return true;
                        }
                    }
                }
            }
            return false;
        }

        public static void GuardAutoCallNextOnCounterRisk()
        {
            if (!Enabled) return;
            if (!PauseOnStolen && !PauseOnContraband) return;
            try
            {
                if (!IsShopReady()) return;
                PlayerStore store = PlayerStore.Instance;
                if (store == null || !store.callNextWhenPossible) return;

                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry == null) return;

                bool hasRisk = InventoryHasCounterRisk(entry.backInvinvElement, PauseOnStolen, PauseOnContraband)
                    || InventoryHasCounterRisk(entry.frontInvinvElement, PauseOnStolen, PauseOnContraband);

                if (hasRisk)
                {
                    store.callNextWhenPossible = false;
                    StoreUIManager ui = StoreUIManager.Instance;
                    if (ui != null)
                    {
                        string msg = L("notify_paused_autocall", "櫃檯仍有贓物／違禁品，已暫停自動叫號");
                        if (!string.IsNullOrEmpty(msg))
                        {
                            ui.Notify(msg, "default");
                        }
                    }
                }
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(StoreClientMono), "OnLeft")]
    public static class Patch_ClientOnLeft
    {
        public static void Prefix()
        {
            ModEntry.GuardAutoCallNextOnCounterRisk();
        }
    }
}
