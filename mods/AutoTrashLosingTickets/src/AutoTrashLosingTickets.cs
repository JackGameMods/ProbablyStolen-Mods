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
        private static readonly HashSet<GameItem> _pendingScratchers = new HashSet<GameItem>();
        private static GameItem _lastOpenScratcher;
        private static bool _wasScratcherUIOpen;
        private static int _lastTrashFullNotifyFrame = -1;
        private static float _lastTrashFullNotifyTime = -999f;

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
                        if (id == "seacucu.zh-tw"
                            || id == "jackgamemods.zh_tw"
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
            ResetTrackingState();
        }

        public static void ResetTrackingState()
        {
            _pendingScratchers.Clear();
            _lastOpenScratcher = null;
            _wasScratcherUIOpen = false;
            _lastTrashFullNotifyFrame = -1;
            _lastTrashFullNotifyTime = -999f;
        }

        public static void NotifyTrashFull()
        {
            try
            {
                int frame = UnityEngine.Time.frameCount;
                float now = UnityEngine.Time.unscaledTime;
                if (frame == _lastTrashFullNotifyFrame || (now >= _lastTrashFullNotifyTime && (now - _lastTrashFullNotifyTime) < 0.6f))
                {
                    return;
                }
                _lastTrashFullNotifyFrame = frame;
                _lastTrashFullNotifyTime = now;

                string msg = L("notify_trash_full", "垃圾桶已滿，無法移入未中獎票券");
                StoreUIManager sui = StoreUIManager.Instance;
                if (sui != null)
                {
                    sui.Notify(msg, "sec");
                }
                else if (ReputationUIManager.Instance != null)
                {
                    ReputationUIManager.Instance.Notify(msg, "sec");
                }
            }
            catch
            {
            }
        }

        public static GameInventory ResolveTrashcanInventory(EmporiumEntry entry)
        {
            if (entry == null) return null;
            try
            {
                // Always prefer entry.trashcan.contentWindow.child (authoritative live & saved trashcan grid).
                // Vanilla MiscItemDirectory.Trashcan() overwrites EmporiumEntry.Instance.trashcanInvElement
                // whenever any mod or catalog instantiates a dummy "trashcan" prototype, causing items sent
                // directly to trashcanInvElement to vanish into an invisible, unsaved detached grid!
                GameItem trashcanItem = entry.trashcan;
                if (trashcanItem != null && trashcanItem.contentWindow != null)
                {
                    GameInventory liveInv = trashcanItem.contentWindow.child as GameInventory;
                    if (liveInv != null)
                    {
                        GameGridInventory liveGrid = liveInv as GameGridInventory;
                        if (liveGrid != null && entry.trashcanInvElement != liveGrid)
                        {
                            entry.trashcanInvElement = liveGrid;
                        }
                        return liveInv;
                    }
                }

                if (entry.trashInvElement != null && entry.trashInvElement.childItem != null &&
                    entry.trashInvElement.childItem.contentWindow != null)
                {
                    GameInventory slotInv = entry.trashInvElement.childItem.contentWindow.child as GameInventory;
                    if (slotInv != null)
                    {
                        return slotInv;
                    }
                }
            }
            catch
            {
            }
            return entry.trashcanInvElement;
        }

        public static bool IsAlreadyInTrash(GameItem item)
        {
            if (item == null) return true;
            try
            {
                EmporiumEntry entry = EmporiumEntry.Instance;
                if (entry == null) return false;

                GameInventory liveTrashInv = ResolveTrashcanInventory(entry);
                GameGridInventory trashcanInv = entry.trashcanInvElement;
                GameSlotInventory trashSlotInv = entry.trashInvElement;
                GameItem trashcanItem = entry.trashcan;
                PixelWindow trashWin = entry.trashInvWindow;
                PixelWindow trashContentWin = (trashcanItem != null) ? trashcanItem.contentWindow : null;

                GameInventory directParent = item.parentInventory;
                if (directParent == null) return false;
                if (liveTrashInv != null && directParent == liveTrashInv) return true;
                if (trashcanInv != null && directParent == trashcanInv) return true;
                if (trashSlotInv != null && directParent == trashSlotInv) return true;

                // Walk strict container-ownership ancestors (GameItem -> parentInventory -> PixelWindow -> parentItems)
                // so tickets inside a container in the trashcan stay untouched without false-positives from non-containment graph edges.
                Queue<GraphNodeStorage> queue = new Queue<GraphNodeStorage>();
                HashSet<GraphNodeStorage> visited = new HashSet<GraphNodeStorage>();
                visited.Add(item);
                visited.Add(directParent);
                queue.Enqueue(directParent);

                int guard = 0;
                while (queue.Count > 0 && guard < 64)
                {
                    guard++;
                    GraphNodeStorage node = queue.Dequeue();
                    if (node == null) continue;

                    if ((liveTrashInv != null && node == liveTrashInv) ||
                        (trashcanInv != null && node == trashcanInv) ||
                        (trashSlotInv != null && node == trashSlotInv) ||
                        (trashcanItem != null && node == trashcanItem) ||
                        (trashWin != null && node == trashWin) ||
                        (trashContentWin != null && node == trashContentWin))
                    {
                        return true;
                    }

                    GameItem gi = node as GameItem;
                    if (gi != null && gi.parentInventory != null && visited.Add(gi.parentInventory))
                    {
                        queue.Enqueue(gi.parentInventory);
                    }

                    GraphNodeWindow gnw = node as GraphNodeWindow;
                    if (gnw != null && gnw.parentItems != null)
                    {
                        for (int i = 0; i < gnw.parentItems.Count; i++)
                        {
                            GameItem pi = gnw.parentItems[i];
                            if (pi != null && visited.Add(pi)) queue.Enqueue(pi);
                        }
                    }

                    GameInventory ginv = node as GameInventory;
                    if (ginv != null && ginv.parent != null && visited.Add(ginv.parent))
                    {
                        queue.Enqueue(ginv.parent);
                    }
                }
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
                if (!item.IsTag(LotteryHelper.LOTTERY_TICKET_TAG)) return false;
                if (item.IsTag(LotteryHelper.LOTTERY_IS_WINNING_TAG)) return false;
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
                if (!item.IsTag(ScratcherHelper.SCRATCHER_TAG) &&
                    !item.IsTag("SCRATCHER_STATE1") &&
                    !item.IsTag("SCRATCHER_STATE2") &&
                    !item.IsTag("SCRATCHER_STATE3"))
                {
                    // Fallback: check via ScratcherHelper only on items that are actually scratchers
                    if (item.identifier == null || item.identifier.IndexOf("scratch", StringComparison.OrdinalIgnoreCase) < 0)
                        return false;
                }
                if (!ScratcherHelper.IsFullyScratched(item)) return false;
                if (ScratcherHelper.CanRedeemPrize(item)) return false;
                if (LotteryHelper.CanRedeemPrize(item)) return false;
                if (item.IsTag(LotteryHelper.LOTTERY_IS_WINNING_TAG))
                {
                    int refreshedReward = ScratcherHelper.UpdateValue(item);
                    if (refreshedReward > 0 || item.unitValue > 0L) return false;
                }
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

        public static void CloseScratcherUIIfShowing(GameItem item)
        {
            if (item == null) return;
            try
            {
                ScratcherUIManager ui = ScratcherUIManager.Instance;
                if (ui != null && ui.ui != null && ui.ui.activeInHierarchy && ui.currentActiveScratcherItem == item)
                {
                    ui.CloseUI();
                }
            }
            catch
            {
            }
        }

        public static bool DisposeTicket(GameItem item)
        {
            if (item == null) return false;
            try
            {
                if (SaveManager.IsDecoding) return false;
                if (!GeneralHelper.IsItemOwned(item)) return false;
                if (GeneralHelper.IsItemLocked(item) || item.IsTag("ITEM_BEHIND_LOCK_TAG")) return false;
                if (IsAlreadyInTrash(item)) return false;

                if (DestroyInstead)
                {
                    item.Destroy();
                    return true;
                }
                else
                {
                    EmporiumEntry entry = EmporiumEntry.Instance;
                    GameInventory trashInv = ResolveTrashcanInventory(entry);
                    if (trashInv != null)
                    {
                        int before = item.unitCount;
                        GameInventory prevParent = item.parentInventory;
                        int rem = GraphUtils.TryAcceptAll(trashInv, item, -1);
                        bool moved = (rem <= 0 || item.unitCount < before || item.parentInventory == trashInv ||
                                      (prevParent != null && item.parentInventory != prevParent));
                        if (moved)
                        {
                            if (OverlayHandler.current != null)
                            {
                                OverlayHandler.current.UpdateInventoryStateUI();
                            }
                        }
                        else
                        {
                            NotifyTrashFull();
                        }
                        return moved;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        public static void FlushPreviousBeforeSwitch(ScratcherUIManager ui, GameItem incomingItem)
        {
            try
            {
                if (!TrashScratchers) return;

                List<GameItem> toFlush = new List<GameItem>();

                if (_pendingScratchers.Count > 0)
                {
                    foreach (GameItem p in _pendingScratchers)
                    {
                        if (p != null && p != incomingItem)
                        {
                            toFlush.Add(p);
                        }
                    }
                }

                if (_lastOpenScratcher != null && _lastOpenScratcher != incomingItem && !toFlush.Contains(_lastOpenScratcher))
                {
                    toFlush.Add(_lastOpenScratcher);
                }

                GameItem active = (ui != null) ? ui.currentActiveScratcherItem : null;
                if (active != null && active != incomingItem && !toFlush.Contains(active))
                {
                    toFlush.Add(active);
                }

                for (int i = 0; i < toFlush.Count; i++)
                {
                    GameItem oldTicket = toFlush[i];
                    _pendingScratchers.Remove(oldTicket);
                    if (IsLosingScratcher(oldTicket))
                    {
                        DisposeTicket(oldTicket);
                    }
                }

                if (_lastOpenScratcher != incomingItem)
                {
                    _lastOpenScratcher = null;
                }
            }
            catch
            {
            }
        }

        public static void SafeCloseScratcherUI(ScratcherUIManager ui)
        {
            if (ui == null) ui = ScratcherUIManager.Instance;
            if (ui == null) return;
            try
            {
                ui.CloseUI();
            }
            catch
            {
                try
                {
                    if (ui.ui != null) ui.ui.SetActive(false);
                    ui.currentActiveScratcherItem = null;
                    ScratchInput.isScratching = false;
                }
                catch
                {
                }
            }
        }

        public static void QuickScratchCurrent(ScratcherUIManager ui)
        {
            if (ui == null) return;
            try
            {
                GameItem item = ui.currentActiveScratcherItem;
                if (item == null) return;

                bool alreadyInTrash = IsAlreadyInTrash(item);

                if (!ScratcherHelper.IsFullyScratched(item))
                {
                    // Mirror vanilla ScratchInput.OnAnyScratch() strictly once per new scratcher so
                    // SCRATCHER_NEW_TAG and LOTTERY type are properly cleared and scratchersStartedTotal is never double-counted.
                    if (item.IsTag(ScratcherHelper.SCRATCHER_NEW_TAG))
                    {
                        item.DisableTag(ScratcherHelper.SCRATCHER_NEW_TAG, false);
                        item.unitValue = 0L;
                        item.RemoveGameItemType("LOTTERY");
                        LotteryHelper.OnScratcherStarted();
                    }

                    List<ScratchInput> inputs = ui.scratchInputs;
                    if (inputs != null)
                    {
                        for (int i = 0; i < inputs.Count; i++)
                        {
                            ScratchInput inp = inputs[i];
                            if (inp != null)
                            {
                                try
                                {
                                    inp.RevealAll();
                                }
                                catch
                                {
                                }
                            }
                        }
                    }

                    for (int slot = 1; slot <= 3; slot++)
                    {
                        if (item.GetTagReadonly(ScratcherHelper.SCRATCHER_STATE + slot).GetInt() != 1)
                        {
                            try
                            {
                                ui.OnScratchComplete(slot);
                            }
                            catch
                            {
                            }
                            if (item.GetTagReadonly(ScratcherHelper.SCRATCHER_STATE + slot).GetInt() != 1)
                            {
                                try
                                {
                                    ScratcherHelper.MarkSymbolScratched(item, slot);
                                }
                                catch
                                {
                                }
                            }
                        }
                    }
                }
                else if (!ScratcherHelper.CanRedeemPrize(item))
                {
                    try
                    {
                        ScratcherHelper.UpdateValue(item);
                    }
                    catch
                    {
                    }
                }

                // Scratchers already inside the trashcan can be opened in vanilla to inspect their symbols;
                // never auto-close them on open ("only sound, no window").
                if (!alreadyInTrash && AutoCloseLosing && TrashScratchers && IsLosingScratcher(item))
                {
                    _pendingScratchers.Add(item);
                    SafeCloseScratcherUI(ui);
                    FlushClosedScratcher(ui);
                    if (!IsAlreadyInTrash(item) && item.parentInventory != null)
                    {
                        DisposeTicket(item);
                    }
                }
            }
            catch
            {
            }
        }

        public static bool ShouldTriggerQuickScratch(ScratcherUIManager ui, bool spacePressed, bool rightClickPressed)
        {
            if (ui == null || ui.ui == null || !ui.ui.activeInHierarchy) return false;
            if (!spacePressed && !rightClickPressed) return false;
            if (ui.back != null && ui.back.activeSelf) return false;
            if (IsPauseOrOptionMenuOpen()) return false;

            if (spacePressed && !IsTypingInInputField())
            {
                return true;
            }

            if (rightClickPressed && !IsDraggingAnything() && IsPointerOverScratcherUI(ui))
            {
                return true;
            }

            return false;
        }

        private static bool IsPauseOrOptionMenuOpen()
        {
            try
            {
                GameOptionUIManager opt = GameOptionUIManager.Instance;
                if (opt != null && opt.IsOpen) return true;

                StoreUIManager sui = StoreUIManager.Instance;
                if (sui != null && sui.escapeUIManager != null && sui.escapeUIManager.menuPanel != null &&
                    sui.escapeUIManager.menuPanel.activeInHierarchy)
                {
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        private static bool IsTypingInInputField()
        {
            try
            {
                InspectionUIManager insp = InspectionUIManager.Instance;
                if (insp != null && insp.isEditingAppraisalField) return true;

                UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
                if (es == null || es.currentSelectedGameObject == null) return false;
                if (es.currentSelectedGameObject.GetComponent<TMPro.TMP_InputField>() != null) return true;
                if (es.currentSelectedGameObject.GetComponent<UnityEngine.UI.InputField>() != null) return true;
            }
            catch
            {
            }
            return false;
        }

        private static bool IsDraggingAnything()
        {
            try
            {
                if (UIDragHandler.isDraggingAnyUI) return true;
                if (ItemMouseDragHandler.current != null && ItemMouseDragHandler.current.IsDraggingItem) return true;
            }
            catch
            {
            }
            return false;
        }

        private static UnityEngine.Camera ResolveUICamera(ScratcherUIManager ui)
        {
            try
            {
                if (ui != null && ui.scratchInputs != null)
                {
                    for (int i = 0; i < ui.scratchInputs.Count; i++)
                    {
                        if (ui.scratchInputs[i] != null && ui.scratchInputs[i].uiCamera != null)
                        {
                            return ui.scratchInputs[i].uiCamera;
                        }
                    }
                }
                if (ui != null && ui.ui != null)
                {
                    UnityEngine.Canvas canvas = ui.ui.GetComponentInParent<UnityEngine.Canvas>();
                    if (canvas != null)
                    {
                        UnityEngine.Canvas root = canvas.rootCanvas;
                        if (root != null && root.renderMode != UnityEngine.RenderMode.ScreenSpaceOverlay)
                        {
                            return root.worldCamera;
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        private static bool IsPointerOverScratcherUI(ScratcherUIManager ui)
        {
            if (ui == null || ui.ui == null) return false;
            try
            {
                UnityEngine.Vector2 mousePos = UnityEngine.Input.mousePosition;
                UnityEngine.Camera cam = ResolveUICamera(ui);

                bool checkedAnyRect = false;
                UnityEngine.UI.Graphic[] graphics = ui.ui.GetComponentsInChildren<UnityEngine.UI.Graphic>(false);
                if (graphics != null)
                {
                    for (int i = 0; i < graphics.Length; i++)
                    {
                        UnityEngine.UI.Graphic g = graphics[i];
                        if (g == null || !g.gameObject.activeInHierarchy) continue;
                        UnityEngine.RectTransform grt = g.rectTransform;
                        if (grt == null || grt.rect.width <= 1f || grt.rect.height <= 1f) continue;
                        checkedAnyRect = true;
                        if (UnityEngine.RectTransformUtility.RectangleContainsScreenPoint(grt, mousePos, cam))
                        {
                            return true;
                        }
                    }
                }

                UnityEngine.RectTransform rootRt = ui.ui.GetComponent<UnityEngine.RectTransform>();
                if (rootRt != null && rootRt.rect.width > 1f && rootRt.rect.height > 1f)
                {
                    checkedAnyRect = true;
                    if (UnityEngine.RectTransformUtility.RectangleContainsScreenPoint(rootRt, mousePos, cam))
                    {
                        return true;
                    }
                }

                return !checkedAnyRect;
            }
            catch
            {
                return true;
            }
        }

        public static void OnScratcherFinished(GameItem ticket, int reward)
        {
            if (!TrashScratchers || ticket == null || reward > 0) return;
            try
            {
                if (IsAlreadyInTrash(ticket)) return;
                if (!ScratcherHelper.IsFullyScratched(ticket)) return;
                if (ticket.IsTag(LotteryHelper.LOTTERY_IS_WINNING_TAG)) return;
                if (ScratcherHelper.CanRedeemPrize(ticket)) return;

                ScratcherUIManager ui = ScratcherUIManager.Instance;
                if (ui != null && ui.ui != null && ui.ui.activeInHierarchy && ui.currentActiveScratcherItem == ticket)
                {
                    _pendingScratchers.Add(ticket);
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
            List<GameItem> candidates = new List<GameItem>();
            if (_pendingScratchers.Count > 0)
            {
                foreach (GameItem p in _pendingScratchers)
                {
                    if (p != null && !candidates.Contains(p))
                    {
                        candidates.Add(p);
                    }
                }
            }
            if (_lastOpenScratcher != null && !candidates.Contains(_lastOpenScratcher))
            {
                candidates.Add(_lastOpenScratcher);
            }
            GameItem active = (ui != null) ? ui.currentActiveScratcherItem : null;
            if (active != null && !candidates.Contains(active))
            {
                candidates.Add(active);
            }

            _pendingScratchers.Clear();
            _lastOpenScratcher = null;
            _wasScratcherUIOpen = false;

            if (ui != null && (ui.ui == null || !ui.ui.activeInHierarchy) && ui.currentActiveScratcherItem != null)
            {
                ui.currentActiveScratcherItem = null;
            }

            if (!TrashScratchers) return;

            for (int i = 0; i < candidates.Count; i++)
            {
                GameItem candidate = candidates[i];
                if (candidate != null && IsLosingScratcher(candidate))
                {
                    DisposeTicket(candidate);
                }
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
        public static bool Prefix(ScratcherUIManager __instance, GameItem gameItem)
        {
            ModEntry.FlushPreviousBeforeSwitch(__instance, gameItem);

            if (ModEntry.TrashScratchers && gameItem != null && GeneralHelper.IsItemOwned(gameItem) && !ModEntry.IsAlreadyInTrash(gameItem) && ModEntry.IsLosingScratcher(gameItem))
            {
                if (ModEntry.DisposeTicket(gameItem))
                {
                    ModEntry.CloseScratcherUIIfOpen();
                    if (__instance != null && (__instance.ui == null || !__instance.ui.activeInHierarchy))
                    {
                        __instance.currentActiveScratcherItem = null;
                    }
                    return false;
                }
                if (ModEntry.AutoCloseLosing)
                {
                    return false;
                }
            }
            return true;
        }

        public static void Postfix(ScratcherUIManager __instance, bool __runOriginal)
        {
            if (!__runOriginal) return;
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
                ModEntry.CloseScratcherUIIfShowing(gameItem);
            }
        }
    }

    [HarmonyPatch(typeof(CommissaryUIManager), "OnRedeemAllLottery")]
    public static class Patch_CommissaryRedeemAllLottery
    {
        public static void Prefix(out bool __state)
        {
            __state = false;
            try
            {
                ScratcherUIManager ui = ScratcherUIManager.Instance;
                if (ui != null && ui.ui != null && ui.ui.activeInHierarchy && ui.currentActiveScratcherItem != null)
                {
                    GameItem active = ui.currentActiveScratcherItem;
                    if (GeneralHelper.IsItemOwned(active) && active.IsTag(LotteryHelper.LOTTERY_IS_WINNING_TAG))
                    {
                        __state = true;
                    }
                }
            }
            catch
            {
            }
        }

        public static void Postfix(bool __state)
        {
            if (__state)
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

            bool spacePressed = UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Space);
            bool rightClickPressed = UnityEngine.Input.GetMouseButtonDown(1);
            if (!spacePressed && !rightClickPressed) return;

            if (ModEntry.ShouldTriggerQuickScratch(__instance, spacePressed, rightClickPressed))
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
        public static void Postfix(ScratcherUIManager __instance)
        {
            ModEntry.FlushClosedScratcher(__instance != null ? __instance : ScratcherUIManager.Instance);
        }
    }

    [HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "ClickAction")]
    public static class Patch_DoubleClickTicket
    {
        public static void Postfix(GameItem newItem, bool interact, bool activate)
        {
            if (newItem == null || (!interact && !activate)) return;
            try
            {
                if (!GeneralHelper.IsItemOwned(newItem) || ModEntry.IsAlreadyInTrash(newItem)) return;
                if (ModEntry.TrashLottery && ModEntry.IsLosingLotteryTicket(newItem))
                {
                    ModEntry.DisposeTicket(newItem);
                }
                else if (ModEntry.TrashScratchers && ModEntry.IsLosingScratcher(newItem))
                {
                    ScratcherUIManager ui = ScratcherUIManager.Instance;
                    if (ui != null && ui.ui != null && ui.ui.activeInHierarchy && ui.currentActiveScratcherItem == newItem)
                    {
                        if (!ModEntry.AutoCloseLosing) return;
                        ModEntry.SafeCloseScratcherUI(ui);
                    }
                    ModEntry.DisposeTicket(newItem);
                }
            }
            catch
            {
            }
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
            ModEntry.ResetTrackingState();
            ModEntry.CleanupAllOwnedLosingTickets();
        }
    }
}
