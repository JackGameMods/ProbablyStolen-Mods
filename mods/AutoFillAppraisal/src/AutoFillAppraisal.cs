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
        private static ConfigEntry<bool> _doubleClickInspectEntry;

        public static bool Enabled { get { return _enabledEntry == null || _enabledEntry.Value; } }
        public static bool UseOptimalQuote { get { return _useOptimalEntry == null || _useOptimalEntry.Value; } }
        public static bool UltimateLazyMode { get { return _ultimateLazyEntry == null || _ultimateLazyEntry.Value; } }
        public static bool DoubleClickInspectWithMagnifier { get { return _doubleClickInspectEntry == null || _doubleClickInspectEntry.Value; } }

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
                string sec = "Auto Appraisal";
                _enabledEntry = cfg.Define("enabled", true, sec,
                    delegate { return L("cfg_enabled", "啟用自動鑑定預填估價"); },
                    delegate { return L("cfg_enabled_desc", "開啟鑑定物品面板時，自動在估價輸入框中預先填入該物品的鑑定金額。"); }, false);
                _useOptimalEntry = cfg.Define("use_optimal_quote", true, sec,
                    delegate { return L("cfg_optimal", "使用最優報價（+5% 滿評級上限）"); },
                    delegate { return L("cfg_optimal_desc", "開啟時填入不影響完美評級的最高金額（標價 × 105%）以最大化鑑定費；關閉時則填入原標價。"); }, false);
                _ultimateLazyEntry = cfg.Define("ultimate_lazy_mode", true, sec,
                    delegate { return L("cfg_ultimate_lazy", "究極偷懶模式（免開介面直接完成鑑定＋自動預選瑕疵）"); },
                    delegate { return L("cfg_ultimate_lazy_desc", "開啟後，檢視鑑定委託物品時免開面板直接完成鑑定；檢視香菸／郵票／注射器等真偽鑑定對質面板時，也會自動單選預勾正確瑕疵項目。"); }, false);
                _doubleClickInspectEntry = cfg.Define("double_click_inspect_with_magnifier", true, sec,
                    delegate { return L("cfg_dblclick_inspect", "持有放大鏡時雙擊可鑑定物品直接開啟檢視"); },
                    delegate { return L("cfg_dblclick_inspect_desc", "只要店內擁有放大鏡，雙擊鑑定委託物品、香菸、郵票等可檢視物品即可直接開啟檢視（無須手動拖曳放大鏡）。"); }, false);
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

        public static bool TryUltimateLazyAppraise(InspectionUIManager ui, GameItem gameItem)
        {
            if (!Enabled || !UltimateLazyMode || gameItem == null) return false;
            try
            {
                if (!gameItem.IsTag("APPRAISAL_ITEM")) return false;
                int quote = CalculateQuoteValue(gameItem);
                if (quote <= 0) return false;

                AppraisalServiceHelper.OnEstimate(gameItem, quote);
                if (ui != null)
                {
                    ui.CloseUI();
                }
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
                PlayerStore store = PlayerStore.Instance;
                if (store == null) return false;
                List<GameItem> owned = store.FindAllItem(true);
                if (owned == null) return false;

                EmporiumEntry emp = EmporiumEntry.Instance;
                for (int i = 0; i < owned.Count; i++)
                {
                    GameItem it = owned[i];
                    if (it == null || it.identifier != "magnifier") continue;
                    if (!GeneralHelper.IsItemOwned(it) || GeneralHelper.IsItemLocked(it)) continue;
                    if (emp != null && emp.trashcanInvElement != null && it.parentInventory == emp.trashcanInvElement) continue;
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        public static bool TryDoubleClickInspect(GameItem item, bool activate)
        {
            if (!Enabled || !DoubleClickInspectWithMagnifier || item == null) return false;
            try
            {
                if (!item.IsTag("INSPECTABLE_TAG")) return false;
                if (item.contentWindow != null) return false;
                if (item.examineWindow != null) return false;
                if (activate && !MachineHelper.HasCancelAction(item) && item.MayActivateSlotItem() && item.CanActivateSlotItem()) return false;
                if (item.MayToggleSlotItem() && item.CanToggleSlotItem()) return false;
                if (!PlayerOwnsMagnifier()) return false;

                InspectionUIManager ui = InspectionUIManager.Instance;
                if (ui == null) return false;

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

        public static void AutoPreselectCigaretteIssue(InspectionUIManager ui, GameItem item)
        {
            if (!Enabled || !UltimateLazyMode || ui == null || item == null) return;
            try
            {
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
                    SelectSingleToggle(ui, anyDefect ? -1 : 0);
                }
            }
            catch
            {
            }
        }

        public static void AutoPreselectStampIssue(InspectionUIManager ui, GameItem item)
        {
            if (!Enabled || !UltimateLazyMode || ui == null || item == null) return;
            try
            {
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
                    SelectSingleToggle(ui, anyDefect ? -1 : 0);
                }
            }
            catch
            {
            }
        }

        public static void AutoPreselectInjectorIssue(InspectionUIManager ui, GameItem item)
        {
            if (!Enabled || !UltimateLazyMode || ui == null || item == null) return;
            try
            {
                string[] issues = new string[]
                {
                    "ISSUE_INDICATOR",
                    "ISSUE_LABEL",
                    "ISSUE_SERIAL",
                    "ISSUE_BODY",
                    "ISSUE_COLOR"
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
                    SelectSingleToggle(ui, anyDefect ? -1 : 0);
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
                if (ui.isEditingAppraisalField) return;
                if (ui.appraisalPanel == null || !ui.appraisalPanel.activeSelf) return;
                if (ui.apprisalServiceInputField == null) return;

                GameItem item = ui.currentInspectingItem;
                int fillValue = CalculateQuoteValue(item);
                if (fillValue > 0)
                {
                    string targetText = fillValue.ToString();
                    if (ui.apprisalServiceInputField.text != targetText)
                    {
                        ui.apprisalServiceInputField.text = targetText;
                    }
                }
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(InspectionUIManager), "UpdateAppraisalPanel")]
    public static class Patch_UpdateAppraisalPanel
    {
        public static void Postfix(InspectionUIManager __instance)
        {
            ModEntry.ApplyCorrectAppraisalValue(__instance);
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

        public static void Postfix(InspectionUIManager __instance)
        {
            ModEntry.ApplyCorrectAppraisalValue(__instance);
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
