using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine.UI;

namespace AutoFillAppraisal
{
    public class ModEntry : IMod
    {
        public const string MOD_ID = "auto_fill_appraisal";

        private static Harmony _harmony;
        private static ConfigEntry<bool> _enabledEntry;
        private static ConfigEntry<bool> _useOptimalEntry;
        private static ConfigEntry<bool> _ultimateLazyEntry;
        private static ConfigEntry<bool> _autoPreselectConfrontEntry;
        private static ConfigEntry<bool> _doubleClickInspectEntry;

        public static bool Enabled { get { return _enabledEntry == null || _enabledEntry.Value; } }
        public static bool UseOptimalQuote { get { return _useOptimalEntry == null || _useOptimalEntry.Value; } }
        public static bool UltimateLazyMode { get { return _ultimateLazyEntry == null || _ultimateLazyEntry.Value; } }
        public static bool AutoPreselectConfront { get { return _autoPreselectConfrontEntry == null || _autoPreselectConfrontEntry.Value; } }
        public static bool DoubleClickInspectWithMagnifier { get { return _doubleClickInspectEntry == null || _doubleClickInspectEntry.Value; } }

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
                string sec = "Auto Appraisal";
                _enabledEntry = cfg.Define("enabled", true, sec,
                    delegate { return L("cfg_enabled", "啟用鑑定自動估價（預填金額／免開面板）"); },
                    delegate { return L("cfg_enabled_desc", "控制鑑定委託物品的自動預填金額與免開面板秒結算；關閉後將回歸手動估價，但不會影響下方的雙擊檢視與真偽瑕疵預勾。"); }, false);
                _useOptimalEntry = cfg.Define("use_optimal_quote", true, sec,
                    delegate { return L("cfg_optimal", "使用最優報價（+5% 滿評級上限）"); },
                    delegate { return L("cfg_optimal_desc", "開啟時填入不影響完美評級的最高金額（標價 × 105%）以最大化鑑定費；關閉時則填入原標價。"); }, false);
                _ultimateLazyEntry = cfg.Define("ultimate_lazy_mode", true, sec,
                    delegate { return L("cfg_ultimate_lazy", "究極偷懶模式（免開介面直接完成鑑定）"); },
                    delegate { return L("cfg_ultimate_lazy_desc", "需開啟上方「啟用鑑定自動估價」：檢視鑑定委託物品時免開面板直接完成鑑定；關閉時則開啟面板並自動預填金額（保留手動輸入與加減微調）。"); }, false);
                _autoPreselectConfrontEntry = cfg.Define("auto_preselect_confront", true, sec,
                    delegate { return L("cfg_auto_preselect_confront", "真偽對質面板自動單選預勾正確瑕疵"); },
                    delegate { return L("cfg_auto_preselect_confront_desc", "開啟香菸／郵票／注射器等真偽鑑定對質面板時，自動單選預勾正確瑕疵項目（真品不亂勾，可獨立於自動估價開關）。"); }, false);
                _doubleClickInspectEntry = cfg.Define("double_click_inspect_with_magnifier", true, sec,
                    delegate { return L("cfg_dblclick_inspect", "持有放大鏡時雙擊可檢視物品直接開啟檢視"); },
                    delegate { return L("cfg_dblclick_inspect_desc", "只要店內擁有放大鏡，雙擊鑑定委託物品、香菸、郵票、注射器等可檢視物品即可直接開啟檢視（無須手動拖曳放大鏡，可獨立啟用）。"); }, false);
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

        public static int CalculateQuoteValue(GameItem item)
        {
            if (item == null || !item.IsTag("APPRAISAL_ITEM")) return 0;
            int correctValue = AppraisalHelper.GetCorrectBaseValue(item);
            if (correctValue <= 0) return 0;

            int fillValue = correctValue;
            if (UseOptimalQuote)
            {
                int opt = RNG.CalculatePercentage(correctValue, 105);
                if (opt > correctValue)
                {
                    fillValue = opt;
                }
            }
            return fillValue;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool IsShopReady()
        {
            EmporiumEntry emp = EmporiumEntry.Instance;
            RenderHandler rh = RenderHandler.current;
            return emp != null && emp.isActiveAndEnabled && rh != null && rh.tempRoot != null;
        }

        private static GameInventory GetLiveTrashcanGrid(EmporiumEntry emp)
        {
            if (emp == null) return null;
            try
            {
                if (emp.trashcan != null && emp.trashcan.contentWindow != null)
                {
                    GameInventory live = emp.trashcan.contentWindow.child as GameInventory;
                    if (live == null)
                        live = emp.trashcan.contentWindow.childElement as GameInventory;
                    if (live != null)
                    {
                        GameGridInventory liveGrid = live as GameGridInventory;
                        if (liveGrid != null && emp.trashcanInvElement != liveGrid)
                        {
                            emp.trashcanInvElement = liveGrid;
                        }
                        return live;
                    }
                }
            }
            catch { }
            return emp.trashcanInvElement;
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
        private static bool IsInTrashOrLocked(GameItem item, EmporiumEntry emp)
        {
            if (item == null) return true;
            if (IsOwnerGameplayLocked(item)) return true;

            GameInventory startInv = item.parentInventory;
            if (startInv == null) return false;

            GameInventory liveTrash = GetLiveTrashcanGrid(emp);
            List<GraphNodeStorage> nodes = new List<GraphNodeStorage>(8);
            nodes.Add(startInv);

            int head = 0;
            while (head < nodes.Count && head < 64)
            {
                GraphNodeStorage node = nodes[head++];
                if (node == null) continue;

                if (emp != null)
                {
                    if (node == emp.trashInvElement) return true;
                    if (liveTrash != null && node == liveTrash) return true;
                    if (emp.trashcanInvElement != null && node == emp.trashcanInvElement) return true;
                    if (emp.trashcan != null && node == emp.trashcan) return true;
                }

                GameItem gi = node as GameItem;
                if (gi != null)
                {
                    if (IsOwnerGameplayLocked(gi)) return true;
                    if (gi.identifier == "smuggler_bay_mod") continue;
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
                    nodes.Add(ginv.parent);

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

        public static bool IsActiveAppraisalCommission(GameItem item)
        {
            if (item == null || !item.IsTag("APPRAISAL_ITEM")) return false;
            try
            {
                if (!IsShopReady()) return false;
                if (GeneralHelper.IsItemOwned(item)) return false;

                PlayerStore store = PlayerStore.Instance;
                if (store == null || store.currentClientInstance == null) return false;

                StoreClient client = store.currentClientInstance.GetClientBlueprint();
                if (client == null) return false;
                if (client.clientIntent != StoreClient.ClientIntent.APPRAISAL_SERVICE) return false;
                if (client.isBusinessComplete) return false;

                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool HasDialogueConsequences(Dialogue current)
        {
            if (current == null) return false;
            if (current.priority > Dialogue.DEFAULT_PRIORITY) return true;
            if (current.endAction != null && !current.isEndActionExecuted) return true;
            if (current.choices != null && current.choices.Count > 0) return true;

            Dialogue node = current.nextDialogue;
            int guard = 0;
            while (node != null && guard < 64)
            {
                guard++;
                if (node.startAction != null) return true;
                if (node.endAction != null && !node.isEndActionExecuted) return true;
                if (node.choices != null && node.choices.Count > 0) return true;
                node = node.nextDialogue;
            }
            return false;
        }

        private static bool TryPrepareDialogueForEstimate()
        {
            DialogUIManager dlg = DialogUIManager.Instance;
            if (dlg == null || dlg.currentDialog == null) return true;

            if (HasDialogueConsequences(dlg.currentDialog))
            {
                return false;
            }

            dlg.InterruptDialog();
            return true;
        }

        private static void ClearFrontInventoryHighlight()
        {
            EmporiumEntry emp = EmporiumEntry.Instance;
            if (emp != null && emp.frontInvinvElement != null)
            {
                emp.frontInvinvElement.ClearHighlight();
            }
        }

        private static void CloseInspectionUiIfOpen(InspectionUIManager ui)
        {
            if (ui == null) return;
            if (ui.panel != null && ui.panel.activeSelf)
            {
                ui.CloseUI();
            }
            else
            {
                ui.currentInspectingItem = null;
            }
        }

        public static bool TryUltimateLazyAppraise(InspectionUIManager ui, GameItem gameItem)
        {
            if (!Enabled || !UltimateLazyMode || gameItem == null) return false;
            try
            {
                if (!IsActiveAppraisalCommission(gameItem)) return false;
                int quote = CalculateQuoteValue(gameItem);
                if (quote <= 0) return false;

                // Ensure an in-progress non-consequential thank-you line from a previous item
                // never blocks StartDialogue() for the final item's DismissCurrentClient chain.
                if (!TryPrepareDialogueForEstimate()) return false;

                ClearFrontInventoryHighlight();

                AppraisalServiceHelper.OnEstimate(gameItem, quote);
                CloseInspectionUiIfOpen(ui);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool PlayerOwnsMagnifier()
        {
            try
            {
                if (!IsShopReady()) return false;
                PlayerStore store = PlayerStore.Instance;
                if (store == null) return false;
                List<GameItem> owned = store.FindAllItem(true);
                if (owned == null) return false;

                EmporiumEntry emp = EmporiumEntry.Instance;
                for (int i = 0; i < owned.Count; i++)
                {
                    GameItem it = owned[i];
                    if (it == null || it.unitCount <= 0) continue;
                    if (it.identifier != "magnifier" && !it.IsTag("MAGNIFYING_GLASS")) continue;
                    if (!GeneralHelper.IsItemOwned(it)) continue;
                    if (IsInTrashOrLocked(it, emp)) continue;
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        private static bool HasItemPopupWindow(GameItem item)
        {
            return item.contentWindow != null || item.examineWindow != null;
        }

        private static bool IsInspectionUiOpen(InspectionUIManager ui)
        {
            return ui != null && ui.panel != null && ui.panel.activeSelf;
        }

        public static bool TryDoubleClickInspect(GameItem item, bool activate)
        {
            if (!DoubleClickInspectWithMagnifier || item == null) return false;
            try
            {
                if (!item.IsTag("INSPECTABLE_TAG")) return false;
                if (GeneralHelper.IsDisplayOnly(item)) return false;
                if (HasItemPopupWindow(item)) return false;
                // Yield unconditionally to activatable/selectable/toggleable items (e.g. owned food stamps,
                // cigarettes, immunivax) even when SingleClickInteract=true passes activate=false.
                if (!MachineHelper.HasCancelAction(item) && item.MayActivateSlotItem() && item.CanActivateSlotItem()) return false;
                if (item.MaySelectSlotItem() && item.CanSelectSlotItem()) return false;
                if (item.MayToggleSlotItem() && item.CanToggleSlotItem()) return false;
                if (!PlayerOwnsMagnifier()) return false;

                InspectionUIManager ui = InspectionUIManager.Instance;
                if (ui == null || IsInspectionUiOpen(ui)) return false;

                ui.OnInspectItem(item);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void SelectSingleToggle(InspectionUIManager ui, int index)
        {
            if (ui == null) return;
            Toggle[] toggles = new Toggle[] { ui.toggle1, ui.toggle2, ui.toggle3, ui.toggle4, ui.toggle5 };
            for (int i = 0; i < toggles.Length; i++)
            {
                if (toggles[i] != null && toggles[i].gameObject != null && toggles[i].gameObject.activeSelf)
                {
                    toggles[i].isOn = (i == index);
                }
            }
        }

        private static bool IsGenuineByFeatureOrFallback(GameItem item, string featureCategory, string genuineConditionId, bool anyDefectFallback)
        {
            if (item != null)
            {
                ItemFeature feat = item.FindItemFeatureByCategory(featureCategory);
                if (feat != null && feat.realCondition != null && !string.IsNullOrEmpty(feat.realCondition.identifier))
                {
                    return string.Equals(feat.realCondition.identifier, genuineConditionId, StringComparison.Ordinal);
                }
            }
            return !anyDefectFallback;
        }

        public static void AutoPreselectCigaretteIssue(InspectionUIManager ui, GameItem item)
        {
            if (!AutoPreselectConfront || ui == null || item == null) return;
            try
            {
                if (ui.confrontPanel == null || !ui.confrontPanel.activeSelf) return;

                string[] issues = new string[]
                {
                    "CIGARETTE_LETTERING_ISSUE",
                    "CIGARETTE_COLOR_ISSUE",
                    "CIGARETTE_SEAL_ISSUE",
                    "CIGARETTE_LOGO_ISSUE",
                    "CIGARETTE_BOX_ISSUE"
                };

                bool isFiveOptionMode = (ui.toggle2 != null && ui.toggle2.gameObject != null && ui.toggle2.gameObject.activeSelf);
                if (isFiveOptionMode)
                {
                    for (int i = 0; i < issues.Length; i++)
                    {
                        if (InsCigaretteHelper.IsConfrontCorrect(issues[i], item))
                        {
                            SelectSingleToggle(ui, i);
                            return;
                        }
                    }
                    SelectSingleToggle(ui, -1);
                }
                else
                {
                    bool anyDefect = false;
                    for (int i = 0; i < issues.Length; i++)
                    {
                        if (InsCigaretteHelper.IsConfrontCorrect(issues[i], item))
                        {
                            anyDefect = true;
                            break;
                        }
                    }
                    bool isRealGenuine = IsGenuineByFeatureOrFallback(item, "CATEGORY_GENUINE_CIGARETTE", "genuineCigarette", anyDefect);
                    SelectSingleToggle(ui, isRealGenuine ? 0 : -1);
                }
            }
            catch
            {
            }
        }

        public static void AutoPreselectStampIssue(InspectionUIManager ui, GameItem item)
        {
            if (!AutoPreselectConfront || ui == null || item == null) return;
            try
            {
                if (ui.confrontPanel == null || !ui.confrontPanel.activeSelf) return;

                string[] issues = new string[]
                {
                    "STAMP_LETTERING_ISSUE",
                    "STAMP_LOGO_ISSUE",
                    "STAMP_SEAL_ISSUE",
                    "STAMP_AMOUNT_ISSUE",
                    "STAMP_CHIP_ISSUE"
                };

                bool isFiveOptionMode = (ui.toggle2 != null && ui.toggle2.gameObject != null && ui.toggle2.gameObject.activeSelf);
                if (isFiveOptionMode)
                {
                    for (int i = 0; i < issues.Length; i++)
                    {
                        if (InspectableHelper.IsConfrontCorrect(issues[i], item))
                        {
                            SelectSingleToggle(ui, i);
                            return;
                        }
                    }
                    SelectSingleToggle(ui, -1);
                }
                else
                {
                    bool anyDefect = false;
                    for (int i = 0; i < issues.Length; i++)
                    {
                        if (InspectableHelper.IsConfrontCorrect(issues[i], item))
                        {
                            anyDefect = true;
                            break;
                        }
                    }
                    bool isRealGenuine = IsGenuineByFeatureOrFallback(item, "CATEGORY_GENUINE_STAMP", "genuineStamp", anyDefect);
                    SelectSingleToggle(ui, isRealGenuine ? 0 : -1);
                }
            }
            catch
            {
            }
        }

        public static void AutoPreselectInjectorIssue(InspectionUIManager ui, GameItem item)
        {
            if (!AutoPreselectConfront || ui == null || item == null) return;
            try
            {
                if (ui.confrontPanel == null || !ui.confrontPanel.activeSelf) return;

                bool isFiveOptionMode = (ui.toggle2 != null && ui.toggle2.gameObject != null && ui.toggle2.gameObject.activeSelf);
                if (!isFiveOptionMode) return;

                string[] issues = new string[]
                {
                    "ISSUE_INDICATOR",
                    "ISSUE_LABEL",
                    "ISSUE_SERIAL",
                    "ISSUE_BODY",
                    "ISSUE_COLOR"
                };

                for (int i = 0; i < issues.Length; i++)
                {
                    if (InspectableHelper.IsConfrontCorrect(issues[i], item))
                    {
                        SelectSingleToggle(ui, i);
                        return;
                    }
                }
                SelectSingleToggle(ui, -1);
            }
            catch
            {
            }
        }

        public static void EnforceConfrontPreselect(InspectionUIManager ui)
        {
            if (!AutoPreselectConfront || ui == null) return;
            try
            {
                if (ui.panel == null || !ui.panel.activeSelf) return;
                if (ui.confrontPanel == null || !ui.confrontPanel.activeSelf) return;
                GameItem item = ui.currentInspectingItem;
                if (item == null) return;

                if (item.IsTag("CIGARETTE_TAG"))
                {
                    AutoPreselectCigaretteIssue(ui, item);
                }
                else if (item.IsTag("FOOD_STAMP_TAG"))
                {
                    AutoPreselectStampIssue(ui, item);
                }
                else if (item.IsTag("INS_INJECTOR_TAG"))
                {
                    AutoPreselectInjectorIssue(ui, item);
                }
            }
            catch
            {
            }
        }

        public static void ApplyCorrectAppraisalValue(InspectionUIManager ui)
        {
            if (!Enabled || ui == null) return;
            try
            {
                if (ui.panel == null || !ui.panel.activeSelf) return;
                if (ui.isEditingAppraisalField) return;
                if (ui.appraisalPanel == null || !ui.appraisalPanel.activeSelf) return;
                if (ui.apprisalServiceInputField == null) return;

                GameItem item = ui.currentInspectingItem;
                if (!IsActiveAppraisalCommission(item)) return;

                int fillValue = CalculateQuoteValue(item);
                if (fillValue > 0)
                {
                    // Set APPRAISAL_DEFAULT_VALUE once on panel open instead of fighting UpdateAppraisalPanel()
                    // every frame, so manual typing and +/- buttons continue to work normally.
                    item.ModifyTag("APPRAISAL_DEFAULT_VALUE", delegate (TagState s)
                    {
                        s.Enable().SetInt(fillValue);
                    }, false);

                    string targetText = fillValue.ToString();
                    if (ui.apprisalServiceInputField.text != targetText)
                    {
                        ui.apprisalServiceInputField.SetTextWithoutNotify(targetText);
                    }
                }
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(InspectionUIManager), "OnInspectItem")]
    public static class Patch_OnInspectItem
    {
        public static bool Prefix(InspectionUIManager __instance, GameItem gameItem)
        {
            if (ModEntry.TryUltimateLazyAppraise(__instance, gameItem))
            {
                return false;
            }
            return true;
        }

        [HarmonyPriority(Priority.Last)]
        public static void Postfix(InspectionUIManager __instance)
        {
            ModEntry.ApplyCorrectAppraisalValue(__instance);
            ModEntry.EnforceConfrontPreselect(__instance);
        }
    }

    [HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "ClickAction")]
    public static class Patch_DoubleClickInspect
    {
        public static bool Prefix(GameItem newItem, bool interact, bool activate)
        {
            if (interact && ModEntry.TryDoubleClickInspect(newItem, activate))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(InspectionUIManager), "OpenCigaretteConfrontPanel")]
    public static class Patch_OpenCigaretteConfrontPanel
    {
        public static void Postfix(InspectionUIManager __instance, GameItem gameItem)
        {
            ModEntry.AutoPreselectCigaretteIssue(__instance, gameItem);
        }
    }

    [HarmonyPatch(typeof(InspectionUIManager), "OpenStampConfrontPanel")]
    public static class Patch_OpenStampConfrontPanel
    {
        public static void Postfix(InspectionUIManager __instance, GameItem gameItem)
        {
            ModEntry.AutoPreselectStampIssue(__instance, gameItem);
        }
    }

    [HarmonyPatch(typeof(InspectionUIManager), "OpenInjectorConfrontPanel")]
    public static class Patch_OpenInjectorConfrontPanel
    {
        public static void Postfix(InspectionUIManager __instance, GameItem gameItem)
        {
            ModEntry.AutoPreselectInjectorIssue(__instance, gameItem);
        }
    }
}
