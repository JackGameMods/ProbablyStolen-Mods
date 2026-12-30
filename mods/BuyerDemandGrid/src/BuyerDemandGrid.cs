using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BuyerDemandGrid
{
    public enum PanelDisplayMode
    {
        Auto = 0,
        Pinned = 1,
        Manual = 2
    }

    public enum SortMode
    {
        PriceDesc = 0,
        PriceAsc = 1,
        Source = 2,
        LowDensity = 3,
        QuantityDesc = 4
    }

    public enum MarketFilterMode
    {
        All = 0,
        SurgeOnly = 1,
        HideDiscount = 2,
        DiscountOnly = 3
    }

    public class ModEntry : IMod
    {
        public const string MOD_ID = "jackgamemods.buyer_demand_grid";

        private static Harmony _harmony;
        private static GameObject _hostObj;
        private static BuyerDemandGridController _controller;

        private static ModConfig _config;
        private static ConfigEntry<bool> _enabledEntry;
        private static ConfigEntry<bool> _autoPopupEntry;
        private static ConfigEntry<bool> _pinWindowEntry;
        private static ConfigEntry<bool> _includeShowcaseEntry;
        private static ConfigEntry<bool> _includeSmugglerEntry;
        private static ConfigEntry<bool> _includeStolenEntry;
        private static ConfigEntry<bool> _includeContrabandEntry;
        private static ConfigEntry<int> _sortModeEntry;
        private static ConfigEntry<int> _marketFilterEntry;
        private static ConfigEntry<int> _uiScaleEntry;
        private static ConfigEntry<int> _uiOpacityEntry;
        private static ConfigEntry<bool> _junkFirstEntry;
        private static ConfigEntry<bool> _autoStockTopPinnedFirstEntry;
        private static ConfigEntry<string> _topPinnedIdsEntry;
        private static ConfigEntry<bool> _protectPerfumesEntry;
        private static ConfigEntry<bool> _bellControlsShutterEntry;
        private static ConfigEntry<bool> _adaptiveHeightEntry;
        private static ConfigEntry<int> _panelPosXEntry;
        private static ConfigEntry<int> _panelPosYEntry;
        private static ConfigEntry<string> _toggleHotkeyEntry;
        private static string _cachedHotkeyName;
        private static KeyCode _cachedHotkeyCode = KeyCode.F6;
        private static string _cachedTopPinnedRaw = "";
        private static readonly List<string> _topPinnedOrder = new List<string>();
        private static readonly Dictionary<string, int> _topPinnedRankMap = new Dictionary<string, int>(StringComparer.Ordinal);
        private static int _topPinnedVersion;
        private static bool _tcModCacheValid;
        private static bool _tcModActiveCached;
        private static float _tcModCacheExpireTime;

        public const int DEFAULT_PANEL_POS_X = -12;
        public const int DEFAULT_PANEL_POS_Y = -52;

        private static readonly string[] HOTKEY_CHOICES = new string[]
        {
            "F6", "F7", "F8", "F9", "F10", "F11", "F12",
            "F1", "F2", "F3", "F4", "F5",
            "B", "G", "H", "J", "K", "L", "N", "O", "P", "T", "V", "X", "Z",
            "Tab", "BackQuote", "None"
        };

        public static KeyCode ToggleHotkey
        {
            get
            {
                string raw = (_toggleHotkeyEntry != null && !string.IsNullOrEmpty(_toggleHotkeyEntry.Value))
                    ? _toggleHotkeyEntry.Value.Trim()
                    : "F6";
                if (!string.Equals(raw, _cachedHotkeyName, StringComparison.Ordinal))
                {
                    _cachedHotkeyName = raw;
                    if (string.Equals(raw, "None", StringComparison.OrdinalIgnoreCase))
                    {
                        _cachedHotkeyCode = KeyCode.None;
                    }
                    else
                    {
                        KeyCode parsed;
                        if (Enum.TryParse<KeyCode>(raw, true, out parsed))
                            _cachedHotkeyCode = parsed;
                        else
                            _cachedHotkeyCode = KeyCode.F6;
                    }
                }
                return _cachedHotkeyCode;
            }
        }

        public static string ToggleHotkeyDisplayName
        {
            get
            {
                KeyCode k = ToggleHotkey;
                return (k == KeyCode.None) ? L("hotkey_none", "無") : k.ToString();
            }
        }

        public static bool Enabled
        {
            get { return _enabledEntry == null || _enabledEntry.Value; }
        }

        private static void SaveConfigSafe()
        {
            try { if (_config != null) _config.Save(); } catch { }
        }

        public static bool AutoPopup
        {
            get { return _autoPopupEntry == null || _autoPopupEntry.Value; }
            set { if (_autoPopupEntry != null) { _autoPopupEntry.Set(value); SaveConfigSafe(); } }
        }

        public static bool PinWindowOpen
        {
            get { return _pinWindowEntry != null && _pinWindowEntry.Value; }
            set { if (_pinWindowEntry != null) { _pinWindowEntry.Set(value); SaveConfigSafe(); } }
        }

        public static PanelDisplayMode DisplayMode
        {
            get
            {
                if (PinWindowOpen) return PanelDisplayMode.Pinned;
                return AutoPopup ? PanelDisplayMode.Auto : PanelDisplayMode.Manual;
            }
            set
            {
                if (value == PanelDisplayMode.Pinned)
                {
                    PinWindowOpen = true;
                    AutoPopup = true;
                }
                else if (value == PanelDisplayMode.Auto)
                {
                    PinWindowOpen = false;
                    AutoPopup = true;
                }
                else
                {
                    PinWindowOpen = false;
                    AutoPopup = false;
                }
            }
        }

        public static bool IncludeShowcase
        {
            get { return _includeShowcaseEntry != null && _includeShowcaseEntry.Value; }
            set { if (_includeShowcaseEntry != null) { _includeShowcaseEntry.Set(value); SaveConfigSafe(); } }
        }

        public static bool IncludeSmuggler
        {
            get { return _includeSmugglerEntry == null || _includeSmugglerEntry.Value; }
            set { if (_includeSmugglerEntry != null) { _includeSmugglerEntry.Set(value); SaveConfigSafe(); } }
        }

        public static bool IncludeStolen
        {
            get { return _includeStolenEntry != null && _includeStolenEntry.Value; }
            set { if (_includeStolenEntry != null) { _includeStolenEntry.Set(value); SaveConfigSafe(); } }
        }

        public static bool IncludeContraband
        {
            get { return _includeContrabandEntry != null && _includeContrabandEntry.Value; }
            set { if (_includeContrabandEntry != null) { _includeContrabandEntry.Set(value); SaveConfigSafe(); } }
        }

        public static SortMode CurrentSortMode
        {
            get
            {
                int v = (_sortModeEntry != null) ? _sortModeEntry.Value : 0;
                if (v < 0 || v > 4) v = 0;
                return (SortMode)v;
            }
            set
            {
                if (_sortModeEntry != null) { _sortModeEntry.Set((int)value); SaveConfigSafe(); }
            }
        }

        public static bool AutoStockTopPinnedFirst
        {
            get { return _autoStockTopPinnedFirstEntry != null && _autoStockTopPinnedFirstEntry.Value; }
            set { if (_autoStockTopPinnedFirstEntry != null) { _autoStockTopPinnedFirstEntry.Set(value); SaveConfigSafe(); } }
        }

        private static void RebuildTopPinnedFromRaw(string raw)
        {
            _topPinnedOrder.Clear();
            _topPinnedRankMap.Clear();
            if (!string.IsNullOrEmpty(raw))
            {
                string[] parts = raw.Split(new char[] { ',', ';', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                {
                    string id = parts[i].Trim();
                    if (id.Length == 0 || _topPinnedRankMap.ContainsKey(id)) continue;
                    _topPinnedRankMap[id] = _topPinnedOrder.Count;
                    _topPinnedOrder.Add(id);
                }
            }
            _cachedTopPinnedRaw = raw ?? "";
            _topPinnedVersion++;
        }

        private static void SyncTopPinnedCacheIfNeeded()
        {
            if (_topPinnedIdsEntry == null) return;
            string raw = _topPinnedIdsEntry.Value ?? "";
            if (string.Equals(raw, _cachedTopPinnedRaw, StringComparison.Ordinal)) return;
            RebuildTopPinnedFromRaw(raw);
        }

        private static void PersistTopPinnedOrder()
        {
            _topPinnedRankMap.Clear();
            for (int i = 0; i < _topPinnedOrder.Count; i++)
            {
                _topPinnedRankMap[_topPinnedOrder[i]] = i;
            }
            string joined = (_topPinnedOrder.Count > 0) ? string.Join(",", _topPinnedOrder.ToArray()) : "";
            _cachedTopPinnedRaw = joined;
            _topPinnedVersion++;
            if (_topPinnedIdsEntry != null)
            {
                _topPinnedIdsEntry.Set(joined);
                SaveConfigSafe();
            }
        }

        public static int TopPinnedVersion
        {
            get
            {
                SyncTopPinnedCacheIfNeeded();
                return _topPinnedVersion;
            }
        }

        public static int TopPinnedCount
        {
            get
            {
                SyncTopPinnedCacheIfNeeded();
                return _topPinnedOrder.Count;
            }
        }

        public static int GetTopPinRank(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return -1;
            SyncTopPinnedCacheIfNeeded();
            int rank;
            return _topPinnedRankMap.TryGetValue(itemId, out rank) ? rank : -1;
        }

        public static bool IsTopPinnedId(string itemId)
        {
            return GetTopPinRank(itemId) >= 0;
        }

        public static bool ToggleTopPinnedId(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            string clean = itemId.Trim();
            if (clean.Length == 0) return false;
            SyncTopPinnedCacheIfNeeded();
            bool nowPinned;
            if (_topPinnedRankMap.ContainsKey(clean))
            {
                _topPinnedOrder.Remove(clean);
                nowPinned = false;
            }
            else
            {
                _topPinnedOrder.Add(clean);
                nowPinned = true;
            }
            PersistTopPinnedOrder();
            return nowPinned;
        }

        public static int ClearTopPinnedIds()
        {
            SyncTopPinnedCacheIfNeeded();
            int prev = _topPinnedOrder.Count;
            if (prev == 0 && string.IsNullOrEmpty(_cachedTopPinnedRaw)) return 0;
            _topPinnedOrder.Clear();
            PersistTopPinnedOrder();
            return prev;
        }

        public static MarketFilterMode CurrentMarketFilter
        {
            get
            {
                int v = (_marketFilterEntry != null) ? _marketFilterEntry.Value : 0;
                if (v < 0 || v > 3) v = 0;
                return (MarketFilterMode)v;
            }
            set
            {
                if (_marketFilterEntry != null) { _marketFilterEntry.Set((int)value); SaveConfigSafe(); }
            }
        }

        public static int UiScalePercent
        {
            get
            {
                int v = (_uiScaleEntry != null) ? _uiScaleEntry.Value : 100;
                if (v < 65) v = 65;
                if (v > 140) v = 140;
                return v;
            }
            set
            {
                if (value < 65) value = 65;
                if (value > 140) value = 140;
                if (_uiScaleEntry != null) { _uiScaleEntry.Set(value); SaveConfigSafe(); }
            }
        }

        public static int UiOpacityPercent
        {
            get
            {
                int v = (_uiOpacityEntry != null) ? _uiOpacityEntry.Value : 30;
                if (v < 30) v = 30;
                if (v > 100) v = 100;
                return v;
            }
            set
            {
                if (value < 30) value = 30;
                if (value > 100) value = 100;
                if (_uiOpacityEntry != null) { _uiOpacityEntry.Set(value); SaveConfigSafe(); }
            }
        }

        public static bool JunkFirstAutoStock
        {
            get { return _junkFirstEntry != null && _junkFirstEntry.Value; }
            set { if (_junkFirstEntry != null) { _junkFirstEntry.Set(value); SaveConfigSafe(); } }
        }

        public static bool ProtectDeskPerfumes
        {
            get { return _protectPerfumesEntry == null || _protectPerfumesEntry.Value; }
            set { if (_protectPerfumesEntry != null) { _protectPerfumesEntry.Set(value); SaveConfigSafe(); } }
        }

        public static bool BellControlsShutter
        {
            get { return _bellControlsShutterEntry == null || _bellControlsShutterEntry.Value; }
            set { if (_bellControlsShutterEntry != null) { _bellControlsShutterEntry.Set(value); SaveConfigSafe(); } }
        }

        public static bool AdaptiveHeight
        {
            get { return _adaptiveHeightEntry == null || _adaptiveHeightEntry.Value; }
            set { if (_adaptiveHeightEntry != null) { _adaptiveHeightEntry.Set(value); SaveConfigSafe(); } }
        }

        public static int PanelPosX
        {
            get { return (_panelPosXEntry != null) ? _panelPosXEntry.Value : DEFAULT_PANEL_POS_X; }
            set
            {
                if (value < -1920) value = -1920;
                if (value > 1920) value = 1920;
                if (_panelPosXEntry != null) { _panelPosXEntry.Set(value); SaveConfigSafe(); }
            }
        }

        public static int PanelPosY
        {
            get { return (_panelPosYEntry != null) ? _panelPosYEntry.Value : DEFAULT_PANEL_POS_Y; }
            set
            {
                if (value < -1080) value = -1080;
                if (value > 1080) value = 1080;
                if (_panelPosYEntry != null) { _panelPosYEntry.Set(value); SaveConfigSafe(); }
            }
        }

        public static void SetPanelPosition(int x, int y)
        {
            if (x < -1920) x = -1920;
            if (x > 1920) x = 1920;
            if (y < -1080) y = -1080;
            if (y > 1080) y = 1080;
            if (_panelPosXEntry != null) _panelPosXEntry.Set(x);
            if (_panelPosYEntry != null) _panelPosYEntry.Set(y);
            SaveConfigSafe();
        }

        public static void ResetPanelPosition()
        {
            SetPanelPosition(DEFAULT_PANEL_POS_X, DEFAULT_PANEL_POS_Y);
        }

        private static bool IsTraditionalChineseModActive()
        {
            float now = 0f;
            try { now = Time.unscaledTime; } catch { }
            if (_tcModCacheValid && now < _tcModCacheExpireTime)
                return _tcModActiveCached;

            bool active = false;
            try
            {
                List<LoadedMod> mods = ModLoader.Mods;
                if (mods != null)
                {
                    for (int i = 0; i < mods.Count; i++)
                    {
                        LoadedMod m = mods[i];
                        if (m != null && m.IsEnabled && m.Manifest != null
                            && (m.Manifest.ID == "seacucu.zh-tw" || m.Manifest.ID == "jackgamemods.zh_tw"))
                        {
                            active = true;
                            break;
                        }
                    }
                }
            }
            catch { }
            _tcModActiveCached = active;
            _tcModCacheValid = true;
            _tcModCacheExpireTime = now + 2.0f;
            return active;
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

        public static string L(string key, string fallbackTw)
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
            return fallbackTw;
        }

        public void Init(ModManifest modManifest)
        {
            ModConfig cfg = ModHelper.GetConfig(modManifest.ID);
            _config = cfg;
            if (cfg != null)
            {
                string sec = "Buyer Demand Grid";
                _enabledEntry = cfg.Define("enabled", true, sec,
                    delegate { return L("cfg_enabled", "啟用買家需求虛擬物品欄"); },
                    delegate { return L("cfg_enabled_desc", "在右側顯示符合當前買家需求的虛擬物品格，支援一鍵依預算上貨與點擊送櫃台。"); }, false);
                _autoPopupEntry = cfg.Define("auto_popup", true, sec,
                    delegate { return L("cfg_auto_popup", "買家到店時自動在右側彈出"); },
                    delegate { return L("cfg_auto_popup_desc", "當有購買意願的客人抵達櫃台時自動展開虛擬物品欄，離開時自動隱藏（也可在視窗標題列即時切換）。"); }, false);
                _pinWindowEntry = cfg.Define("pin_window", false, sec,
                    delegate { return L("cfg_pin_window", "固定常駐視窗（不隨客人離開關閉）"); },
                    delegate { return L("cfg_pin_window_desc", "開啟後視窗會持續固定在畫面右側，不會在客人進出間反覆開關，等待時也可直接按鈴鐺叫下一位。"); }, false);
                _includeShowcaseEntry = cfg.Define("include_showcase", false, sec,
                    delegate { return L("cfg_include_showcase", "包含展示櫃物品"); },
                    delegate { return L("cfg_include_showcase_desc", "是否將擺在展示櫃內的商品納入列表與自動上貨（預設關閉，避免誤賣展示品）。"); }, false);
                _includeSmugglerEntry = cfg.Define("include_smuggler", true, sec,
                    delegate { return L("cfg_include_smuggler", "包含暗格與海報密室物品"); },
                    delegate { return L("cfg_include_smuggler_desc", "是否將暗格儲藏區與海報後方暗格的物品納入列表與自動上貨。"); }, false);
                _includeStolenEntry = cfg.Define("include_stolen", false, sec,
                    delegate { return L("cfg_include_stolen", "包含贓物"); },
                    delegate { return L("cfg_include_stolen_desc", "是否將帶有贓物熱度的物品納入列表與自動上貨。"); }, false);
                _includeContrabandEntry = cfg.Define("include_contraband", false, sec,
                    delegate { return L("cfg_include_contraband", "包含違禁品"); },
                    delegate { return L("cfg_include_contraband_desc", "是否將違禁品納入列表與自動上貨（仍會自動排除拒收違禁品的客人）。"); }, false);
                _sortModeEntry = cfg.Define("sort_mode", 0, sec,
                    delegate { return L("cfg_sort_mode", "預設排序 (0=價高 1=價低 2=來源 3=清空間 4=數量)"); },
                    0, 4,
                    delegate { return L("cfg_sort_mode_desc", "虛擬物品欄的預設排序方式（4=按商品堆疊與總數量由多到少排序，適合後期大量販售）。"); }, false);
                _marketFilterEntry = cfg.Define("market_filter_mode", 0, sec,
                    delegate { return L("cfg_market_filter", "市價篩選 (0=全部 1=漲價 2=不降 3=降價)"); },
                    0, 3,
                    delegate { return L("cfg_market_filter_desc", "篩選目前受市場事件漲價或降價影響的商品（0=全部 1=僅漲價 2=排除降價 3=僅降價）。"); }, false);
                _uiScaleEntry = cfg.Define("ui_scale", 100, sec,
                    delegate { return L("cfg_ui_scale", "視窗縮放比例 (%)"); },
                    65, 140,
                    delegate { return L("cfg_ui_scale_desc", "虛擬物品欄視窗的縮放百分比（也可點左上角圖示輸入數值並套用）。"); }, false);
                _uiOpacityEntry = cfg.Define("ui_opacity", 30, sec,
                    delegate { return L("cfg_ui_opacity", "視窗不透明度 (%)"); },
                    30, 100,
                    delegate { return L("cfg_ui_opacity_desc", "視窗與格網背景的不透明度百分比（預設 30%，呈現半透明質感）。"); }, false);
                _junkFirstEntry = cfg.Define("auto_stock_junk_first", false, sec,
                    delegate { return L("cfg_junk_first", "按預算上貨優先清垃圾（低性價比優先）"); },
                    delegate { return L("cfg_junk_first_desc", "開啟後按預算上貨會優先挑選「每格單價最低」的佔空間低價品先賣掉，關閉則以 0/1 背包最大化總金額。"); }, false);
                _autoStockTopPinnedFirstEntry = cfg.Define("auto_stock_top_pinned_first", false, sec,
                    delegate { return L("cfg_top_pin_autostock", "自動上貨優先置頂商品"); },
                    delegate { return L("cfg_top_pin_autostock_desc", "開啟後點擊「上貨」會先將已置頂（頂）的商品依置頂順序填入預算；預設關閉（建議直接對置頂格按 Alt+左鍵 單獨批量賣出）。"); }, false);
                _topPinnedIdsEntry = cfg.Define("top_pinned_ids", "", sec,
                    delegate { return L("cfg_top_pinned_ids", "已置頂商品 ID 清單"); },
                    (string[])null,
                    delegate { return L("cfg_top_pinned_ids_desc", "以逗號分隔的置頂商品 ID（遊戲內可直接對商品格按 Ctrl+左鍵 切換置頂，或在左上角視窗設定一鍵清除）。"); }, false);
                SyncTopPinnedCacheIfNeeded();
                _protectPerfumesEntry = cfg.Define("protect_desk_perfumes", true, sec,
                    delegate { return L("cfg_protect_perfumes", "預設保護功能香水（自動上貨略過）"); },
                    delegate { return L("cfg_protect_perfumes_desc", "預設將費洛蒙香水、自動回充香水與神經活性香水視為受保護物品，自動上貨時不會誤賣。"); }, false);
                _bellControlsShutterEntry = cfg.Define("bell_controls_shutter", true, sec,
                    delegate { return L("cfg_bell_shutter", "鈴鐺連動鐵門開關（開店／打烊）"); },
                    delegate { return L("cfg_bell_shutter_desc", "早晨未開店時按鈴等同拉起鐵門開店；當日客人全數接待完畢後按鈴等同拉下鐵門打烊（同時支援需求欄綠鈴與櫃台原版鈴鐺）。"); }, false);
                _adaptiveHeightEntry = cfg.Define("adaptive_height", true, sec,
                    delegate { return L("cfg_adaptive_height", "視窗高度依商品數量自動伸縮"); },
                    delegate { return L("cfg_adaptive_height_desc", "開啟後等待買家或商品列數較少時自動收短視窗高度，減少遮擋右側店面；關閉則維持固定高度。"); }, false);
                _panelPosXEntry = cfg.Define("panel_pos_x", DEFAULT_PANEL_POS_X, sec,
                    delegate { return L("cfg_panel_pos_x", "視窗水平位置偏移 (X)"); },
                    -1920, 1920,
                    delegate { return L("cfg_panel_pos_x_desc", "視窗右上角相對於畫面右緣的水平偏移（可直接拖曳標題列調整，雙擊標題列重設）。"); }, false);
                _panelPosYEntry = cfg.Define("panel_pos_y", DEFAULT_PANEL_POS_Y, sec,
                    delegate { return L("cfg_panel_pos_y", "視窗垂直位置偏移 (Y)"); },
                    -1080, 1080,
                    delegate { return L("cfg_panel_pos_y_desc", "視窗右上角相對於畫面頂端的垂直偏移（可直接拖曳標題列調整，雙擊標題列重設）。"); }, false);
                _toggleHotkeyEntry = cfg.Define("toggle_hotkey", "F6", sec,
                    delegate { return L("cfg_toggle_hotkey", "開關面板快捷鍵"); },
                    HOTKEY_CHOICES,
                    delegate { return L("cfg_toggle_hotkey_desc", "手動開啟／收合買家需求虛擬物品欄的快捷鍵（預設 F6，選 None 可停用快捷鍵避免與其他模組衝突）。"); }, false);
            }
        }

        public void OnEnable()
        {
            if (_harmony == null)
            {
                _harmony = new Harmony(MOD_ID);
                _harmony.PatchAll(typeof(ModEntry).Assembly);
            }
            EnsureHost();
            Debug.Log("[BuyerDemandGrid] Enabled.");
        }

        public void OnDisable()
        {
            if (_controller != null)
            {
                _controller.CleanupUI();
                _controller = null;
            }
            BuyerDemandGridController.RemoveChineseFontFallback();
            if (_hostObj != null)
            {
                UnityEngine.Object.Destroy(_hostObj);
                _hostObj = null;
            }
            if (_harmony != null)
            {
                _harmony.UnpatchAll(MOD_ID);
                _harmony = null;
            }
            Debug.Log("[BuyerDemandGrid] Disabled.");
        }

        public static void EnsureHost()
        {
            if (_hostObj == null)
            {
                _hostObj = new GameObject("BuyerDemandGridHost");
                UnityEngine.Object.DontDestroyOnLoad(_hostObj);
                _controller = _hostObj.AddComponent<BuyerDemandGridController>();
            }
        }

        public static void NotifyClientChanged(bool arrived)
        {
            EnsureHost();
            if (_controller != null)
            {
                _controller.OnClientEvent(arrived);
            }
        }

        public static void RequestRefresh()
        {
            if (_controller != null)
            {
                _controller.MarkDirty();
            }
        }

        public static void RequestPassiveRefresh()
        {
            if (_controller != null)
            {
                _controller.MarkPassiveDirty();
            }
        }

        public static void NotifyBargainApplied(Func<ItemFeature> creator, string featureId)
        {
            if (_controller != null)
            {
                _controller.OnBargainFeatureApplied(creator, featureId);
            }
        }

        public static bool TryConsumeEscape()
        {
            if (_controller != null)
            {
                return _controller.TryConsumeEscapeKey();
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(StoreClientMono), "OnArrived")]
    public static class Patch_ClientArrived
    {
        public static void Postfix()
        {
            ModEntry.NotifyClientChanged(true);
        }
    }

    [HarmonyPatch(typeof(StoreClientMono), "OnLeft")]
    public static class Patch_ClientLeft
    {
        public static void Postfix()
        {
            ModEntry.NotifyClientChanged(false);
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "SellAllItemFromTable")]
    public static class Patch_SellAll
    {
        public static void Postfix()
        {
            ModEntry.RequestRefresh();
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "SellItemFromTable")]
    public static class Patch_SellOne
    {
        public static void Postfix()
        {
            ModEntry.RequestRefresh();
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "RefreshCounterItem")]
    public static class Patch_RefreshCounterItem
    {
        public static void Postfix()
        {
            ModEntry.RequestRefresh();
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "BuyItem")]
    public static class Patch_BuyItem
    {
        public static void Postfix()
        {
            ModEntry.RequestRefresh();
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "BuyAllItemFromTable")]
    public static class Patch_BuyAllItemFromTable
    {
        public static void Postfix()
        {
            ModEntry.RequestRefresh();
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "TransferOwnedItemBackToInv")]
    public static class Patch_TransferBackToInv
    {
        public static void Postfix()
        {
            ModEntry.RequestRefresh();
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "TransferOwnedItemFrontToInv")]
    public static class Patch_TransferFrontToInv
    {
        public static void Postfix()
        {
            ModEntry.RequestRefresh();
        }
    }

    [HarmonyPatch(typeof(GraphUtils), "TryAcceptAll")]
    public static class Patch_TryAcceptAll
    {
        public static void Prefix(GameItem item, int amount, out int __state)
        {
            __state = (amount < 0 && item != null) ? item.unitCount : amount;
        }

        public static void Postfix(int __result, int __state)
        {
            if (__state > 0 && __result < __state) ModEntry.RequestPassiveRefresh();
        }
    }

    [HarmonyPatch(typeof(GraphUtils), "TryAccept")]
    public static class Patch_TryAccept
    {
        public static void Postfix(int __result)
        {
            if (__result > 0) ModEntry.RequestPassiveRefresh();
        }
    }

    [HarmonyPatch(typeof(BargainUIManager), "ApplyOwnedItemFeature")]
    public static class Patch_Bargain_ApplyOwnedItemFeature
    {
        public static void Postfix(Func<ItemFeature> creator, string featureId)
        {
            ModEntry.NotifyBargainApplied(creator, featureId);
        }
    }

    [HarmonyPatch(typeof(StoreUIManager), "CloseTopmostEscapeTarget")]
    public static class Patch_StoreUIManager_Escape
    {
        public static bool Prefix(ref bool __result)
        {
            if (ModEntry.TryConsumeEscape())
            {
                __result = true;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(StoreBell), "RingBell")]
    public static class Patch_StoreBell_RingBell_Shutter
    {
        public static void Postfix()
        {
            if (!ModEntry.Enabled || !ModEntry.BellControlsShutter) return;
            BuyerDemandGridController.TryBellShutterAction(false);
        }
    }

    [HarmonyPatch(typeof(PlayerStore), "LoadGame")]
    public static class Patch_PlayerStore_LoadGame
    {
        public static void Postfix()
        {
            ModEntry.RequestRefresh();
        }
    }

    [HarmonyPatch(typeof(ItemTooltipHandler), "OnEventUpdate")]
    public static class Patch_ItemTooltipHandler_OnEventUpdate
    {
        public static bool Prefix(ItemTooltipHandler __instance, ref bool __result)
        {
            if (BuyerDemandGridController.ShouldSuppressWorldItemTooltip())
            {
                try
                {
                    if (OverlayHandler.current != null) OverlayHandler.current.HideTooltip();
                }
                catch { }
                __result = false;
                return false;
            }
            return true;
        }
    }

    // Block world item & interactable clicks/hovers/drags from passing through our UI panel
    // (RenderHandler.RaycastElement<T> skips UI elements without TreeNodeRender!)
    [HarmonyPatch(typeof(ItemMouseHandler), "OnEventUpdate")]
    public static class Patch_ItemMouseHandler_OnEventUpdate
    {
        public static bool Prefix(ref bool __result)
        {
            if (BuyerDemandGridController.IsPointerOverPanel())
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ItemMouseHandler), "OnEventPress")]
    public static class Patch_ItemMouseHandler_OnEventPress
    {
        public static bool Prefix() { return !BuyerDemandGridController.IsPointerOverPanel(); }
    }

    [HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "OnEventPress")]
    public static class Patch_ItemMouseDoubleClickHandler_OnEventPress
    {
        public static bool Prefix() { return !BuyerDemandGridController.IsPointerOverPanel(); }
    }

    [HarmonyPatch(typeof(ItemMouseDragHandler), "OnEventPress")]
    public static class Patch_ItemMouseDragHandler_OnEventPress
    {
        public static bool Prefix() { return !BuyerDemandGridController.IsPointerOverPanel(); }
    }

    [HarmonyPatch(typeof(ItemContextHandler), "OnEventPress")]
    public static class Patch_ItemContextHandler_OnEventPress
    {
        public static bool Prefix() { return !BuyerDemandGridController.IsPointerOverPanel(); }
    }

    [HarmonyPatch(typeof(ItemMultiSelectHandler), "OnEventPress")]
    public static class Patch_ItemMultiSelectHandler_OnEventPress
    {
        public static bool Prefix() { return !BuyerDemandGridController.IsPointerOverPanel(); }
    }

    [HarmonyPatch(typeof(ItemQuickTransferHandler), "OnEventPress")]
    public static class Patch_ItemQuickTransferHandler_OnEventPress
    {
        public static bool Prefix() { return !BuyerDemandGridController.IsPointerOverPanel(); }
    }

    [HarmonyPatch(typeof(ItemDefaultActivateHandler), "OnEventPress")]
    public static class Patch_ItemDefaultActivateHandler_OnEventPress
    {
        public static bool Prefix() { return !BuyerDemandGridController.IsPointerOverPanel(); }
    }

    [HarmonyPatch(typeof(ItemSelectHandler), "OnEventPress")]
    public static class Patch_ItemSelectHandler_OnEventPress
    {
        public static bool Prefix() { return !BuyerDemandGridController.IsPointerOverPanel(); }
    }

    [HarmonyPatch(typeof(SelectableElementHandler), "OnEventPress")]
    public static class Patch_SelectableElementHandler_OnEventPress
    {
        public static bool Prefix() { return !BuyerDemandGridController.IsPointerOverPanel(); }
    }

    [HarmonyPatch(typeof(TooltipManager), "SetAndShowTooltip", new Type[] { typeof(string), typeof(Component) })]
    public static class Patch_TooltipManager_SetAndShow2
    {
        public static bool Prefix(Component owner)
        {
            if (BuyerDemandGridController.ShouldSuppressWorldItemTooltip()
                && !(owner is VirtualSlotHandler)
                && !(owner is SimpleHoverTooltip))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(TooltipManager), "SetAndShowTooltip", new Type[] { typeof(string) })]
    public static class Patch_TooltipManager_SetAndShow1
    {
        public static bool Prefix()
        {
            if (BuyerDemandGridController.ShouldSuppressWorldItemTooltip())
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(TooltipManager), "HideTooltip", new Type[] { typeof(Component) })]
    public static class Patch_TooltipManager_Hide2
    {
        public static bool Prefix(Component owner)
        {
            if (BuyerDemandGridController.ShouldSuppressWorldItemTooltip()
                && !BuyerDemandGridController.IsInternalTooltipHide
                && !(owner is VirtualSlotHandler)
                && !(owner is SimpleHoverTooltip))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(TooltipManager), "HideTooltip", new Type[0])]
    public static class Patch_TooltipManager_Hide0
    {
        public static bool Prefix()
        {
            if (BuyerDemandGridController.ShouldSuppressWorldItemTooltip()
                && !BuyerDemandGridController.IsInternalTooltipHide)
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(OverlayHandler), "ShowTooltip", new Type[] { typeof(Vector2), typeof(RichText), typeof(int) })]
    public static class Patch_OverlayHandler_ShowTooltip3
    {
        public static bool Prefix()
        {
            if (BuyerDemandGridController.ShouldSuppressWorldItemTooltip())
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(OverlayHandler), "ShowTooltip", new Type[] { typeof(Vector2), typeof(Vector2), typeof(RichText), typeof(int) })]
    public static class Patch_OverlayHandler_ShowTooltip4
    {
        public static bool Prefix()
        {
            if (BuyerDemandGridController.ShouldSuppressWorldItemTooltip())
            {
                return false;
            }
            return true;
        }
    }

    internal class RightClickTrigger : MonoBehaviour, IPointerClickHandler
    {
        public Action OnRightClick;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button == PointerEventData.InputButton.Right)
            {
                if (OnRightClick != null) OnRightClick();
            }
        }
    }

    internal class DemandItemGroup
    {
        public readonly List<GameItem> Items = new List<GameItem>();
        public GameItem PrimaryItem { get { return Items.Count > 0 ? Items[0] : null; } }
        public string ItemId = "";
        public string SpritePath = "";
        public int TopPinRank = -1;
        public bool IsTopPinned { get { return TopPinRank >= 0; } }
        public long EstimatedPrice;
        public bool OnCounter;
        public bool IsStolen;
        public int StolenHeat;
        public bool IsContraband;
        public int ContrabandLevel;
        public bool IsPinned;
        public bool IsProtectedPerfume;
        public bool HasFakeLabel;
        public bool WillBeExposed;
        public bool IsRepRisk;
        public int MarketEventMod;
        public int GridCells;
        public string LabelSignature;
        public string SourceLabel;
        public int SourceOrder;
        public int TotalUnits;
        public int TotalProductUnits;
    }

    internal struct DemandItemInfo
    {
        public GameItem Item;
        public long EstimatedPrice;
        public bool OnCounter;
        public bool IsStolen;
        public bool IsContraband;
        public bool IsPinned;
        public bool IsProtectedPerfume;
        public bool HasFakeLabel;
        public bool WillBeExposed;
        public bool IsRepRisk;
        public int MarketEventMod;
        public string LabelSignature;
        public string SourceLabel;
        public int SourceOrder;
        public int GridCells;
    }

    internal struct InvClassification
    {
        public bool IsExcluded;
        public bool IsLocked;
        public bool IsInsideSellableContainer;
        public bool IsInsideRetailPackage;
        public bool InShowcase;
        public bool InSmuggler;
        public string SourceLabel;
        public int SourceOrder;
    }

    internal class BuyerDemandGridController : MonoBehaviour
    {
        private const float PANEL_WIDTH = 304f;
        private const float PANEL_MAX_HEIGHT = 424f;
        private const float PANEL_MIN_BUYER_HEIGHT = 246f;
        private const float PANEL_WAIT_HEIGHT = 164f;
        private const float PANEL_CHROME_HEIGHT = 130f;
        private const float CELL_SIZE = 44f;
        private const float CELL_SPACING = 2f;
        private const string MOD_LOCK_TAG = "JGM_BDG_LOCKED";
        private const string SALES_JUG_ID = "jgm_sales_jug";

        private GameObject _rootObj;
        private Canvas _rootCanvas;
        private GameObject _panelObj;
        private RectTransform _panelRt;
        private GameObject _dockBtnObj;
        private RectTransform _dockRt;
        private TextMeshProUGUI _dockBtnText;

        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _budgetLeftText;
        private TextMeshProUGUI _budgetRightText;
        private GameObject _budgetProgressTrack;
        private Image _budgetProgressFill;
        private TextMeshProUGUI _statusText;
        private GameObject _offerPagerObj;
        private TextMeshProUGUI _offerPagerText;

        private GameObject _scalePopoverObj;
        private RectTransform _popoverRt;
        private RectTransform _zoomBtnRt;
        private TMP_InputField _scaleInput;
        private TMP_InputField _opacityInput;
        private Button _clearTopPinsBtn;
        private TextMeshProUGUI _clearTopPinsText;
        private Image _panelBgImg;
        private Image _headerBgImg;
        private Image _budgetBarBgImg;
        private Image _actionBarBgImg;
        private Image _scrollBgImg;
        private WheelOnlyScrollRect _scrollRect;
        private GameObject _scrollbarObj;

        private Button _autoToggleBtn;
        private TextMeshProUGUI _autoToggleText;
        private Image _autoToggleBg;

        private Button _autoStockBtn;
        private Button _junkModeBtn;
        private Image _junkModeBg;
        private TextMeshProUGUI _junkModeText;
        private Button _returnAllBtn;
        private Button _nextClientBtn;

        private Button _fltShowcaseBtn;
        private Image _fltShowcaseBg;
        private TextMeshProUGUI _fltShowcaseText;
        private Image _fltShowcaseBar;

        private Button _fltSmugglerBtn;
        private Image _fltSmugglerBg;
        private TextMeshProUGUI _fltSmugglerText;
        private Image _fltSmugglerBar;

        private Button _fltStolenBtn;
        private Image _fltStolenBg;
        private TextMeshProUGUI _fltStolenText;
        private Image _fltStolenBar;

        private Button _fltContrabandBtn;
        private Image _fltContrabandBg;
        private TextMeshProUGUI _fltContrabandText;
        private Image _fltContrabandBar;

        private Button _fltMarketBtn;
        private Image _fltMarketBg;
        private TextMeshProUGUI _fltMarketText;
        private Image _fltMarketBar;

        private Button _sortBtn;
        private TextMeshProUGUI _sortBtnText;

        private Transform _gridContent;
        private readonly List<GameObject> _cellPool = new List<GameObject>();
        private readonly Dictionary<GameItem, GameInventory> _originMap = new Dictionary<GameItem, GameInventory>();
        private readonly Dictionary<string, int> _appliedBargainMods = new Dictionary<string, int>(StringComparer.Ordinal);

        private StoreClient _lastClient;
        private bool _dismissedForCurrentClient;
        private bool _manualOpen;
        private bool _dirty;
        private int _lastBackCounterCount = -1;
        private int _lastBudget = -1;
        private int _lastPerfumeInfluence = int.MinValue;
        private int _lastClientTagCount = -1;
        private int _lastClientIdCount = -1;
        private bool _lastClientIntroduced;
        private int _bargainVersion;
        private int _lastBargainVersion = -1;
        private float _nextBargainSyncTime;
        private int _lastConfigMask = int.MinValue;
        private int _lastTopPinnedVersion = -1;
        private KeyCode _lastHotkeyApplied = (KeyCode)(-1);
        private int _lastScaleApplied = -1;
        private int _lastOpacityApplied = -1;
        private int _lastPosXApplied = int.MinValue;
        private int _lastPosYApplied = int.MinValue;
        private int _emptyRetryRemaining;
        private float _nextEmptyRetryTime;
        private bool _lastOfferPagerShow;
        private int _lastOfferPagerCur = -1;
        private int _lastOfferPagerTotal = -1;
        private string _lastOfferPagerCustomText = "";
        private GameObject _holoPagingObj;
        private Button _holoPrevBtn;
        private Button _holoNextBtn;
        private TextMeshProUGUI _holoPageText;
        private float _nextHoloProbeTime;
        private float _nextOfferPagerCheckTime;
        private float _nextAllowedRefreshTime;
        private bool _pendingPassiveOnly;
        private float _lastPanelHeight = -1f;

        private static Sprite _solidSprite;
        private static Sprite _bevelBtnSprite;
        private static Sprite _tabSprite;
        private static Sprite _zoomIconSprite;
        private static Sprite _closeIconSprite;
        private static Sprite _nextClientSprite;
        private static TMP_FontAsset _cachedFont;
        private static Material _cachedFontMat;
        private static TMP_FontAsset _registeredFallbackFont;
        private static BuyerDemandGridController _activeInstance;
        private GridMarqueeSelector _marqueeSelector;
        private RectTransform _gridViewportRt;
        private int _suppressSlotClickFrame = -1;
        private static bool _isPointerOverPanel;
        private static bool _isInternalTooltipHide;
        private static int _cachedPointerOverFrame = -1;
        private static Vector2 _cachedPointerOverPos;
        private static bool _cachedPointerOverResult;
        private static EventSystem _sharedPointerEventSystem;
        private static PointerEventData _sharedPointerData;
        private static readonly List<RaycastResult> _sharedRaycastResults = new List<RaycastResult>(16);

        private Camera GetCanvasCamera()
        {
            if (_rootCanvas == null && _rootObj != null)
            {
                try { _rootCanvas = _rootObj.GetComponentInParent<Canvas>(); } catch { }
            }
            if (_rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                return _rootCanvas.worldCamera;
            }
            return null;
        }

        public static void InvalidatePointerCache()
        {
            _cachedPointerOverFrame = -1;
        }

        public static bool IsPointerOverPanel()
        {
            BuyerDemandGridController inst = _activeInstance;
            if (inst == null || inst._rootObj == null || !inst._rootObj.activeInHierarchy) return false;

            Camera cam = inst.GetCanvasCamera();
            Vector2 mp = Input.mousePosition;

            // Fast 2D bounding-box reject before doing any UI raycast
            bool inRect = false;
            if (inst._panelObj != null && inst._panelObj.activeInHierarchy && inst._panelRt != null
                && RectTransformUtility.RectangleContainsScreenPoint(inst._panelRt, mp, cam))
            {
                inRect = true;
            }
            else if (inst._scalePopoverObj != null && inst._scalePopoverObj.activeInHierarchy && inst._popoverRt != null
                && RectTransformUtility.RectangleContainsScreenPoint(inst._popoverRt, mp, cam))
            {
                inRect = true;
            }
            else if (inst._dockBtnObj != null && inst._dockBtnObj.activeInHierarchy && inst._dockRt != null
                && RectTransformUtility.RectangleContainsScreenPoint(inst._dockRt, mp, cam))
            {
                inRect = true;
            }

            if (!inRect) return false;

            // Per-frame cache so multiple Harmony patches in the same frame share one RaycastAll
            int frame = Time.frameCount;
            if (_cachedPointerOverFrame == frame && _cachedPointerOverPos == mp)
            {
                return _cachedPointerOverResult;
            }

            // Z-order occlusion check: if a higher-layer window (e.g. movable Storage Bay / PixelWindow
            // on UIFamilyLayer) is rendered ABOVE BuyerDemandGrid at the cursor, do NOT block it!
            bool result = false;
            EventSystem es = EventSystem.current;
            if (es != null)
            {
                if (_sharedPointerData == null || _sharedPointerEventSystem != es)
                {
                    _sharedPointerData = new PointerEventData(es);
                    _sharedPointerEventSystem = es;
                }
                _sharedPointerData.position = mp;
                _sharedRaycastResults.Clear();
                es.RaycastAll(_sharedPointerData, _sharedRaycastResults);

                RenderHandler rh = RenderHandler.current;
                Transform overlayTf = (rh != null && rh.overlayRootObject != null) ? rh.overlayRootObject.transform : null;
                Transform rootTf = inst._rootObj.transform;

                for (int i = 0; i < _sharedRaycastResults.Count; i++)
                {
                    GameObject hitGo = _sharedRaycastResults[i].gameObject;
                    if (hitGo == null) continue;
                    Transform hitTf = hitGo.transform;

                    if (hitTf == rootTf || hitTf.IsChildOf(rootTf))
                    {
                        result = true;
                        break;
                    }

                    // Skip passive non-TreeNodeRender overlays inside overlayRootObject (e.g. tooltips)
                    if (overlayTf != null && hitTf.IsChildOf(overlayTf) && hitGo.GetComponent<TreeNodeRender>() == null)
                    {
                        continue;
                    }

                    // Another interactive UI/window is in front of BuyerDemandGrid at this position
                    result = false;
                    break;
                }
            }
            else
            {
                result = _isPointerOverPanel;
            }

            _cachedPointerOverFrame = frame;
            _cachedPointerOverPos = mp;
            _cachedPointerOverResult = result;
            return result;
        }

        public static bool ShouldSuppressWorldItemTooltip()
        {
            return IsPointerOverPanel();
        }

        public static bool IsInternalTooltipHide
        {
            get { return _isInternalTooltipHide; }
        }

        public static void SetPointerOverPanel(bool over)
        {
            _isPointerOverPanel = over;
        }

        public void OnClientEvent(bool arrived)
        {
            _dismissedForCurrentClient = false;
            _appliedBargainMods.Clear();
            _bargainVersion++;
            CloseScalePopover();
            if (!arrived)
            {
                _manualOpen = false;
                _originMap.Clear();
            }
            _pendingPassiveOnly = false;
            _dirty = true;
        }

        public void OnBargainFeatureApplied(Func<ItemFeature> creator, string featureId)
        {
            if (string.IsNullOrEmpty(featureId)) return;
            try
            {
                ItemFeature feat = (creator != null) ? creator() : null;
                if (feat != null)
                {
                    int mod = feat.GetCurrentValueMod();
                    int prev;
                    if (!_appliedBargainMods.TryGetValue(featureId, out prev) || prev != mod)
                    {
                        _appliedBargainMods[featureId] = mod;
                        _bargainVersion++;
                    }
                    _pendingPassiveOnly = false;
                    _dirty = true;
                }
            }
            catch { }
        }

        public bool TryConsumeEscapeKey()
        {
            if (_scalePopoverObj != null && _scalePopoverObj.activeInHierarchy)
            {
                CloseScalePopover();
                return true;
            }
            return false;
        }

        private void CloseScalePopover()
        {
            if (_scalePopoverObj != null && _scalePopoverObj.activeSelf)
            {
                _scalePopoverObj.SetActive(false);
            }
        }

        public void MarkDirty()
        {
            _pendingPassiveOnly = false;
            _dirty = true;
        }

        public void MarkPassiveDirty()
        {
            // Ignore passive machine/storage transfers when panel is hidden or waiting for a buyer
            if (_lastClient == null || _panelObj == null || !_panelObj.activeInHierarchy)
                return;
            if (!_dirty)
            {
                _pendingPassiveOnly = true;
                _dirty = true;
            }
        }

        public void CleanupUI()
        {
            HideTooltipSafe();
            _isPointerOverPanel = false;
            InvalidatePointerCache();
            if (_activeInstance == this) _activeInstance = null;
            if (_rootObj != null)
            {
                UnityEngine.Object.Destroy(_rootObj);
                _rootObj = null;
            }
            _rootCanvas = null;
            _panelObj = null;
            _panelRt = null;
            _dockBtnObj = null;
            _dockRt = null;
            _scalePopoverObj = null;
            _popoverRt = null;
            _zoomBtnRt = null;
            _cellPool.Clear();
            _originMap.Clear();
            _appliedBargainMods.Clear();
        }

        private void OnEnable()
        {
            _activeInstance = this;
        }

        private void OnDestroy()
        {
            if (_activeInstance == this) _activeInstance = null;
            _isPointerOverPanel = false;
            InvalidatePointerCache();
        }

        private static bool EvaluateSceneVisibility(PlayerStore store, EmporiumEntry entry, RenderHandler rh)
        {
            if (store == null || entry == null || rh == null) return false;
            if (store.storeState == PlayerStore.StoreState.CLOSED) return false;

            try
            {
                MapUIManager map = MapUIManager.Instance;
                if (map != null && map.isOutside) return false;
            }
            catch { }

            try
            {
                StoreUIManager sui = StoreUIManager.Instance;
                if (sui != null)
                {
                    if (sui.isShootingMode || sui.isMagnifyingMode) return false;
                    if (sui.mainCamera != null && !sui.mainCamera.activeInHierarchy) return false;
                    if (sui.inventoryCanvas != null && !sui.inventoryCanvas.activeInHierarchy) return false;
                }
            }
            catch { }

            if (rh.windowRootObject != null && !rh.windowRootObject.activeInHierarchy) return false;
            if (entry.storePhysical != null && !entry.storePhysical.activeInHierarchy) return false;
            if (entry.storeInteractables != null && !entry.storeInteractables.activeInHierarchy) return false;
            if (entry.invWindow != null && !entry.invWindow.IsVisible()) return false;
            if (entry.backInvWindow != null && !entry.backInvWindow.IsVisible()) return false;
            return true;
        }

        private void SyncBargainState(EmporiumEntry entry)
        {
            // Sync deterministic discount offer (always succeeds in vanilla)
            try
            {
                BargainUIManager bu = BargainUIManager.Instance;
                if (bu != null && bu.DiscountOffered && bu.DiscountPercent > 0)
                {
                    int disc = -Math.Abs(bu.DiscountPercent);
                    int prev;
                    if (!_appliedBargainMods.TryGetValue("bargainDiscount", out prev) || prev != disc)
                    {
                        _appliedBargainMods["bargainDiscount"] = disc;
                        _bargainVersion++;
                    }
                }
            }
            catch { }

            // Also scan any owned counter item in case the mod was enabled/reloaded mid-client after a bargain
            try
            {
                if (entry != null && entry.backInvinvElement != null && entry.backInvinvElement.childItems != null)
                {
                    List<GameItem> list = entry.backInvinvElement.childItems;
                    for (int i = 0; i < list.Count; i++)
                    {
                        GameItem gi = list[i];
                        if (gi == null || gi.itemFeatures == null || !GeneralHelper.IsItemOwned(gi)) continue;
                        for (int j = 0; j < gi.itemFeatures.Count; j++)
                        {
                            ItemFeature f = gi.itemFeatures[j];
                            if (f == null || f.isDisabled) continue;
                            string id = f.identifier;
                            if (id == "bargainMarkup" || id == "bargainDiscount" || id == "blackmailMarkup" || id == "threatenMarkup")
                            {
                                int mod = f.GetCurrentValueMod();
                                int prev;
                                if (!_appliedBargainMods.TryGetValue(id, out prev) || prev != mod)
                                {
                                    _appliedBargainMods[id] = mod;
                                    _bargainVersion++;
                                }
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private double ComputeBargainFinalFactor()
        {
            double factor = 1.0;
            foreach (KeyValuePair<string, int> kv in _appliedBargainMods)
            {
                factor *= Math.Max(0.0, 1.0 + kv.Value / 100.0);
            }
            return factor;
        }

        private void SyncExternalConfigChanges()
        {
            int sc = ModEntry.UiScalePercent;
            int op = ModEntry.UiOpacityPercent;
            int px = ModEntry.PanelPosX;
            int py = ModEntry.PanelPosY;

            if (sc != _lastScaleApplied || op != _lastOpacityApplied)
            {
                _lastScaleApplied = sc;
                _lastOpacityApplied = op;
                ApplyScale();
                _pendingPassiveOnly = false;
                _dirty = true;
            }

            if (px != _lastPosXApplied || py != _lastPosYApplied)
            {
                _lastPosXApplied = px;
                _lastPosYApplied = py;
                if (_panelRt != null)
                {
                    _panelRt.anchoredPosition = new Vector2(px, py);
                    ClampPanelToParent();
                }
            }

            // Zero-allocation bitmask check (was allocating 12+ strings every frame)
            int cfgMask = (ModEntry.IncludeShowcase ? 1 : 0)
                | (ModEntry.IncludeSmuggler ? (1 << 1) : 0)
                | (ModEntry.IncludeStolen ? (1 << 2) : 0)
                | (ModEntry.IncludeContraband ? (1 << 3) : 0)
                | (ModEntry.JunkFirstAutoStock ? (1 << 4) : 0)
                | (ModEntry.ProtectDeskPerfumes ? (1 << 5) : 0)
                | (ModEntry.AdaptiveHeight ? (1 << 6) : 0)
                | (ModEntry.AutoStockTopPinnedFirst ? (1 << 7) : 0)
                | (((int)ModEntry.CurrentSortMode & 0x7) << 8)
                | (((int)ModEntry.CurrentMarketFilter & 0x7) << 12)
                | (((int)ModEntry.DisplayMode & 0x7) << 16);
            KeyCode curHotkey = ModEntry.ToggleHotkey;
            int topPinVer = ModEntry.TopPinnedVersion;
            if (cfgMask != _lastConfigMask || curHotkey != _lastHotkeyApplied || topPinVer != _lastTopPinnedVersion)
            {
                _lastConfigMask = cfgMask;
                _lastHotkeyApplied = curHotkey;
                _lastTopPinnedVersion = topPinVer;
                UpdateToggleVisuals();
                _pendingPassiveOnly = false;
                _dirty = true;
            }
        }

        private void Update()
        {
            if (!ModEntry.Enabled)
            {
                if (_rootObj != null && _rootObj.activeSelf)
                {
                    CloseScalePopover();
                    _rootObj.SetActive(false);
                    HideTooltipSafe();
                }
                return;
            }

            EmporiumEntry entry = EmporiumEntry.Instance;
            RenderHandler rh = RenderHandler.current;

            // IMPORTANT: Check EmporiumEntry & RenderHandler BEFORE touching PlayerStore.Instance!
            // PlayerStore.Instance is a lazy singleton whose ctor calls TreeNodeRender.Instantiate()
            // -> RenderHandler.current.tempRoot. Accessing it on the main menu throws NRE every frame.
            if (entry == null || !entry.isActiveAndEnabled || rh == null || rh.windowUICanvas == null || rh.tempRoot == null)
            {
                if (_rootObj != null && _rootObj.activeSelf)
                {
                    CloseScalePopover();
                    _rootObj.SetActive(false);
                    HideTooltipSafe();
                }
                return;
            }

            PlayerStore store = PlayerStore.Instance;
            if (store == null)
            {
                if (_rootObj != null && _rootObj.activeSelf)
                {
                    CloseScalePopover();
                    _rootObj.SetActive(false);
                    HideTooltipSafe();
                }
                return;
            }

            bool sceneVisible = EvaluateSceneVisibility(store, entry, rh);
            if (!sceneVisible)
            {
                if (_rootObj != null && _rootObj.activeSelf)
                {
                    CloseScalePopover();
                    _rootObj.SetActive(false);
                    HideTooltipSafe();
                }
                return;
            }

            if (_rootObj == null)
            {
                BuildUI(rh);
            }
            else if (_rootObj.transform.parent != rh.windowUICanvas.transform)
            {
                AttachToCanvas(_rootObj, rh);
                _rootCanvas = null;
            }

            SyncExternalConfigChanges();

            // Toggle hotkey works ANYTIME in the shop scene (even when no buyer is present!)
            KeyCode toggleKey = ModEntry.ToggleHotkey;
            if (toggleKey != KeyCode.None && Input.GetKeyDown(toggleKey) && !IsTypingInInputField())
            {
                TogglePanelVisibility();
            }

            // Close ScalePopover when clicking outside it or pressing Escape
            if (_scalePopoverObj != null && _scalePopoverObj.activeInHierarchy)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    CloseScalePopover();
                }
                else if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))
                {
                    Camera cam = GetCanvasCamera();
                    Vector2 mp = Input.mousePosition;
                    bool overPop = (_popoverRt != null && RectTransformUtility.RectangleContainsScreenPoint(_popoverRt, mp, cam));
                    bool overZoom = (_zoomBtnRt != null && RectTransformUtility.RectangleContainsScreenPoint(_zoomBtnRt, mp, cam));
                    if (!overPop && !overZoom)
                    {
                        CloseScalePopover();
                    }
                }
            }

            StoreClient activeBuyer = GetActiveBuyingClient(store);
            if (activeBuyer != _lastClient)
            {
                _lastClient = activeBuyer;
                _lastClientTagCount = -1;
                _lastClientIdCount = -1;
                _lastClientIntroduced = false;
                _lastBargainVersion = -1;
                _appliedBargainMods.Clear();
                _bargainVersion++;
                _nextBargainSyncTime = 0f;
                CloseScalePopover();
                _emptyRetryRemaining = 2;
                _nextEmptyRetryTime = 0f;
                _dismissedForCurrentClient = false;
                if (!ModEntry.PinWindowOpen)
                {
                    _manualOpen = false;
                }
                _originMap.Clear();
                _pendingPassiveOnly = false;
                _dirty = true;
                // Stagger initial scan by 0.25s so it doesn't stack on top of customer arrival animations / portrait loading
                _nextAllowedRefreshTime = Time.unscaledTime + 0.25f;
            }

            bool pinnedMode = ModEntry.PinWindowOpen;
            bool hasBuyer = (activeBuyer != null);
            bool showRoot = hasBuyer || pinnedMode || _manualOpen;

            if (_rootObj != null && _rootObj.activeSelf != showRoot)
            {
                _rootObj.SetActive(showRoot);
                if (!showRoot)
                {
                    CloseScalePopover();
                    HideTooltipSafe();
                }
            }

            if (!showRoot)
            {
                return;
            }

            bool shouldShowPanel = pinnedMode
                ? !_dismissedForCurrentClient
                : (_manualOpen || (hasBuyer && ModEntry.AutoPopup && !_dismissedForCurrentClient));

            if (_panelObj != null && _panelObj.activeSelf != shouldShowPanel)
            {
                _panelObj.SetActive(shouldShowPanel);
                if (shouldShowPanel)
                {
                    ClampPanelToParent();
                    _dirty = true;
                }
                else
                {
                    CloseScalePopover();
                    HideTooltipSafe();
                }
            }

            if (_dockBtnObj != null)
            {
                bool showDock = !shouldShowPanel;
                if (_dockBtnObj.activeSelf != showDock)
                {
                    _dockBtnObj.SetActive(showDock);
                }
            }

            if (shouldShowPanel)
            {
                float now = Time.unscaledTime;
                if (!hasBuyer)
                {
                    if (_dirty)
                    {
                        _dirty = false;
                        _pendingPassiveOnly = false;
                        RefreshEmptyWaitingState();
                    }
                    if (now >= _nextOfferPagerCheckTime)
                    {
                        _nextOfferPagerCheckTime = now + 0.25f;
                        UpdateClientOfferPager(store);
                    }
                    return;
                }

                int curBackCount = (entry.backInvinvElement != null && entry.backInvinvElement.childItems != null)
                    ? entry.backInvinvElement.childItems.Count : 0;

                if (curBackCount != _lastBackCounterCount || now >= _nextBargainSyncTime)
                {
                    _nextBargainSyncTime = now + 0.4f;
                    SyncBargainState(entry);
                }

                int curBudget = activeBuyer.useClientBudget ? activeBuyer.GetBudget() : -1;
                int curPerfume = activeBuyer.perfumeInfluence;
                int curTagCount = (activeBuyer.clientBuyingTagList != null) ? activeBuyer.clientBuyingTagList.Count : 0;
                int curIdCount = (activeBuyer.clientBuyingIdList != null) ? activeBuyer.clientBuyingIdList.Count : 0;
                bool curIntroduced = activeBuyer.isIntroduced;

                if (curBackCount != _lastBackCounterCount
                    || curBudget != _lastBudget
                    || curPerfume != _lastPerfumeInfluence
                    || curTagCount != _lastClientTagCount
                    || curIdCount != _lastClientIdCount
                    || curIntroduced != _lastClientIntroduced
                    || _bargainVersion != _lastBargainVersion)
                {
                    _lastBackCounterCount = curBackCount;
                    _lastBudget = curBudget;
                    _lastPerfumeInfluence = curPerfume;
                    _lastClientTagCount = curTagCount;
                    _lastClientIdCount = curIdCount;
                    _lastClientIntroduced = curIntroduced;
                    _lastBargainVersion = _bargainVersion;
                    _pendingPassiveOnly = false;
                    _dirty = true;
                }

                // One-shot bounded retry if initial scan returned 0 (e.g. client tags or save items finished loading a few frames later)
                if (!_dirty && _emptyRetryRemaining > 0 && _nextEmptyRetryTime > 0f && now >= _nextEmptyRetryTime)
                {
                    _emptyRetryRemaining--;
                    _nextEmptyRetryTime = 0f;
                    _pendingPassiveOnly = false;
                    _dirty = true;
                }

                // Event-driven refresh with 0.12s debounce for user actions, 0.35s coalesce for passive background transfers
                float minRefreshTime = _pendingPassiveOnly ? (_nextAllowedRefreshTime + 0.23f) : _nextAllowedRefreshTime;
                if (_dirty && now >= minRefreshTime)
                {
                    _dirty = false;
                    _pendingPassiveOnly = false;
                    _nextAllowedRefreshTime = now + 0.12f;
                    _nextOfferPagerCheckTime = now + 0.25f;
                    RefreshPanel(store, entry, activeBuyer);
                }
                else if (now >= _nextOfferPagerCheckTime)
                {
                    _nextOfferPagerCheckTime = now + 0.25f;
                    UpdateClientOfferPager(store);
                }
            }
        }

        private static bool IsTypingInInputField()
        {
            EventSystem es = EventSystem.current;
            if (es == null || es.currentSelectedGameObject == null) return false;
            if (es.currentSelectedGameObject.GetComponent<TMP_InputField>() != null) return true;
            if (es.currentSelectedGameObject.GetComponent<InputField>() != null) return true;
            return false;
        }

        private static StoreClient GetActiveBuyingClient(PlayerStore store)
        {
            if (store == null || !store.IsClientPresent() || !store.isClientArrived) return null;
            if (store.currentClientInstance == null) return null;
            StoreClient client = store.currentClientInstance.GetClientBlueprint();
            if (client == null) return null;
            if (!client.IsClientBuying()) return null;
            return client;
        }

        private void TogglePanelVisibility()
        {
            bool currentlyOpen = (_panelObj != null && _panelObj.activeInHierarchy);
            if (currentlyOpen)
            {
                _manualOpen = false;
                _dismissedForCurrentClient = true;
                CloseScalePopover();
                if (_panelObj != null) _panelObj.SetActive(false);
                HideTooltipSafe();
            }
            else
            {
                _manualOpen = true;
                _dismissedForCurrentClient = false;
                if (_rootObj != null && !_rootObj.activeSelf) _rootObj.SetActive(true);
                if (_panelObj != null) _panelObj.SetActive(true);
                ClampPanelToParent();
                _dirty = true;
            }
        }

        private static void AttachToCanvas(GameObject obj, RenderHandler rh)
        {
            Transform canvasTf = rh.windowUICanvas.transform;
            obj.transform.SetParent(canvasTf, false);

            // Place right before overlayRootObject so native tooltips always render above our panel
            if (rh.overlayRootObject != null && rh.overlayRootObject.transform.parent == canvasTf)
            {
                int ovIdx = rh.overlayRootObject.transform.GetSiblingIndex();
                int curIdx = obj.transform.GetSiblingIndex();
                int targetIdx = (curIdx < ovIdx) ? (ovIdx - 1) : ovIdx;
                if (targetIdx < 0) targetIdx = 0;
                obj.transform.SetSiblingIndex(targetIdx);
            }
        }

        private static Sprite GetSolidSprite()
        {
            if (_solidSprite == null)
            {
                Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                tex.filterMode = FilterMode.Point;
                Color[] cols = new Color[16];
                for (int i = 0; i < 16; i++) cols[i] = Color.white;
                tex.SetPixels(cols);
                tex.Apply(false, false);
                _solidSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            }
            return _solidSprite;
        }

        private static Sprite GetBevelBtnSprite()
        {
            if (_bevelBtnSprite != null) return _bevelBtnSprite;
            int w = 12, h = 12;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color rim = new Color(0.15f, 0.14f, 0.17f, 1f);
            Color hi = new Color(0.84f, 0.83f, 0.75f, 1f);
            Color sh = new Color(0.49f, 0.49f, 0.47f, 1f);
            Color fill = new Color(0.65f, 0.66f, 0.63f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool corner = (x == 0 || x == w - 1) && (y == 0 || y == h - 1);
                    if (corner) { tex.SetPixel(x, y, clear); continue; }
                    if (x == 0 || x == w - 1 || y == 0 || y == h - 1) { tex.SetPixel(x, y, rim); continue; }
                    if (y == h - 2 && x >= 2 && x <= w - 3) { tex.SetPixel(x, y, hi); continue; }
                    if (x == 1 || x == w - 2 || y == 1) { tex.SetPixel(x, y, sh); continue; }
                    tex.SetPixel(x, y, fill);
                }
            }
            tex.Apply(false, false);
            _bevelBtnSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(3f, 3f, 3f, 3f));
            return _bevelBtnSprite;
        }

        private static Sprite GetTabSprite()
        {
            if (_tabSprite != null) return _tabSprite;
            int w = 10, h = 10;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color hi = new Color(1f, 1f, 1f, 0.14f);
            Color fill = Color.white;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if ((x == 0 || x == w - 1) && y == h - 1) { tex.SetPixel(x, y, clear); continue; }
                    if (y == h - 1) { tex.SetPixel(x, y, new Color(0.95f, 0.95f, 0.95f, 1f)); continue; }
                    if (y == h - 2 && x > 0 && x < w - 1) { tex.SetPixel(x, y, Color.Lerp(fill, hi, 0.15f)); continue; }
                    tex.SetPixel(x, y, fill);
                }
            }
            tex.Apply(false, false);
            _tabSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(2f, 2f, 2f, 2f));
            return _tabSprite;
        }

        private static Sprite GetZoomIconSprite()
        {
            if (_zoomIconSprite != null) return _zoomIconSprite;
            int w = 14, h = 14;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color rim = new Color(0.15f, 0.14f, 0.17f, 1f);
            Color hi = new Color(0.84f, 0.83f, 0.74f, 1f);
            Color sh = new Color(0.50f, 0.49f, 0.47f, 1f);
            Color fill = new Color(0.65f, 0.66f, 0.63f, 1f);
            Color stepLight = new Color(0.76f, 0.84f, 0.94f, 1f);
            Color stepMid = new Color(0.52f, 0.61f, 0.78f, 1f);
            Color stepDark = new Color(0.36f, 0.44f, 0.64f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool corner = (x == 0 || x == w - 1) && (y == 0 || y == h - 1);
                    if (corner) { tex.SetPixel(x, y, clear); continue; }
                    if (x == 0 || x == w - 1 || y == 0 || y == h - 1) { tex.SetPixel(x, y, rim); continue; }
                    if (y == h - 2 && x >= 2 && x <= w - 3) { tex.SetPixel(x, y, hi); continue; }
                    if (x == 1 || x == w - 2 || y == 1) { tex.SetPixel(x, y, sh); continue; }
                    tex.SetPixel(x, y, fill);
                }
            }

            // Blue pixel staircase triangle (exact match to native storage zoom icon)
            for (int dy = 0; dy < 6; dy++)
            {
                for (int dx = 0; dx < 6; dx++)
                {
                    if (dx + dy >= 5)
                    {
                        int px = 4 + dx;
                        int py = 4 + dy;
                        if (dx + dy == 5) tex.SetPixel(px, py, stepLight);
                        else if (dx == 5 || dy == 0) tex.SetPixel(px, py, stepDark);
                        else tex.SetPixel(px, py, stepMid);
                    }
                }
            }

            tex.Apply(false, false);
            _zoomIconSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            return _zoomIconSprite;
        }

        private static Sprite GetCloseIconSprite()
        {
            if (_closeIconSprite != null) return _closeIconSprite;
            int w = 14, h = 14;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color rim = new Color(0.15f, 0.14f, 0.17f, 1f);
            Color hi = new Color(0.84f, 0.83f, 0.74f, 1f);
            Color sh = new Color(0.50f, 0.49f, 0.47f, 1f);
            Color fill = new Color(0.65f, 0.66f, 0.63f, 1f);
            Color xCol = new Color(0.16f, 0.15f, 0.18f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool corner = (x == 0 || x == w - 1) && (y == 0 || y == h - 1);
                    if (corner) { tex.SetPixel(x, y, clear); continue; }
                    if (x == 0 || x == w - 1 || y == 0 || y == h - 1) { tex.SetPixel(x, y, rim); continue; }
                    if (y == h - 2 && x >= 2 && x <= w - 3) { tex.SetPixel(x, y, hi); continue; }
                    if (x == 1 || x == w - 2 || y == 1) { tex.SetPixel(x, y, sh); continue; }
                    tex.SetPixel(x, y, fill);
                }
            }

            for (int i = 0; i < 6; i++)
            {
                tex.SetPixel(4 + i, 4 + i, xCol);
                tex.SetPixel(9 - i, 4 + i, xCol);
                if (i < 5)
                {
                    tex.SetPixel(5 + i, 4 + i, xCol);
                    tex.SetPixel(8 - i, 4 + i, xCol);
                }
            }

            tex.Apply(false, false);
            _closeIconSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            return _closeIconSprite;
        }

        private static Sprite GetNextClientSprite()
        {
            if (_nextClientSprite != null && _nextClientSprite.texture != null) return _nextClientSprite;
            // 28x22 exact 1:1 pixel-art sprite matching sizeDelta (28, 22),
            // styled with the vanilla desk call-bell's rounded 3D cap, palette, and recessed green bell.
            string[] map = new string[]
            {
                ".....TTTTEEEEEEEEEETTTT.....",
                "...TTMMMHHHHHHHHHHHHMMTTT...",
                "..TMMMMMMHHHHHHHHHHHHMMMET..",
                ".TMMMMMMMMMMMTTMMMMMMMHHHET.",
                ".TMMMMMMMMMTTBBTTMMMMMHHHET.",
                "TMMMMMMMMMTBBBBBBTMMMMMHHHET",
                "TMMMMMMMMMTBBBBBBTMMMMMHHHET",
                "TMMMMMMMMMTBBBBBBTMMMMMHHHET",
                "TMMMMMMMMMTBBBBBBTMMMMMHHHET",
                "TMMMMMMMMTBBBBBBBBTMMMMHHHET",
                "TMMMMMMMMTBBBBBBBBTMMMMHHHET",
                "TMMMMMMMTBBBBBBBBBBTMMMHHHET",
                "TMMMMMMMTBBBBBBBBBBTMMMHHHET",
                "TMMMMMMMMMMMBBBBMMMMMMMHHHTT",
                "TMMMMMMMMMMMMBBMMMMMMMMHHHTT",
                ".TMMMMMMMMMMMMMMMMMMMMHHHHT.",
                ".TTMMMMMMMMMMMMMMMMMMHHHHTT.",
                ".TTTTEEEEEEEEEEEEEEEEEETTTT.",
                "..TTTTEEEEEEEEEEEEEEEETTTT..",
                "...TTTTEEEEEEEEEEEEEETTTT...",
                "....KKKTEEEEEEEEEEEETKKK....",
                "......KKKKKKKKKKKKKKKK......"
            };

            int h = map.Length;
            int w = map[0].Length;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color teal  = new Color(0.13f, 0.33f, 0.29f, 1f); // #215349 vanilla dark teal rim & bell outline
            Color emld  = new Color(0.23f, 0.51f, 0.22f, 1f); // #3A8339 vanilla 3D front lip & top rim
            Color bell  = new Color(0.24f, 0.49f, 0.23f, 1f); // #3E7E3A vanilla recessed bell fill
            Color mid   = new Color(0.47f, 0.67f, 0.30f, 1f); // #77AA4D vanilla fresh lime cap
            Color hi    = new Color(0.66f, 0.75f, 0.49f, 1f); // #A8BE7C vanilla top-right highlight
            Color shad  = new Color(0.20f, 0.17f, 0.20f, 1f); // #322B32 vanilla bottom drop shadow

            for (int row = 0; row < h; row++)
            {
                string line = map[row];
                int y = (h - 1) - row;
                for (int x = 0; x < w; x++)
                {
                    char c = line[x];
                    Color col = clear;
                    if (c == 'T') col = teal;
                    else if (c == 'E') col = emld;
                    else if (c == 'B') col = bell;
                    else if (c == 'M') col = mid;
                    else if (c == 'H') col = hi;
                    else if (c == 'K') col = shad;
                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply(false, false);
            _nextClientSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            return _nextClientSprite;
        }

        internal static void EnsureChineseFontFallback()
        {
            try
            {
                List<TMP_FontAsset> fallbacks = TMP_Settings.fallbackFontAssets;
                if (fallbacks == null) return;
                TMP_FontAsset zhFont = FindChineseFontAsset();
                if (zhFont == null) return;
                if (!fallbacks.Contains(zhFont))
                {
                    fallbacks.Add(zhFont);
                    _registeredFallbackFont = zhFont;
                }
            }
            catch { }
        }

        internal static void RemoveChineseFontFallback()
        {
            try
            {
                if (_registeredFallbackFont != null)
                {
                    List<TMP_FontAsset> fallbacks = TMP_Settings.fallbackFontAssets;
                    if (fallbacks != null) fallbacks.Remove(_registeredFallbackFont);
                    _registeredFallbackFont = null;
                }
            }
            catch { }
        }

        private static TMP_FontAsset FindChineseFontAsset()
        {
            try
            {
                if (FontLoader.Instance != null && FontLoader.Instance.simplifiedChineseFont != null)
                    return FontLoader.Instance.simplifiedChineseFont;
            }
            catch { }
            try
            {
                FontLoader[] loaders = Resources.FindObjectsOfTypeAll<FontLoader>();
                if (loaders != null)
                {
                    for (int i = 0; i < loaders.Length; i++)
                    {
                        if (loaders[i] != null && loaders[i].simplifiedChineseFont != null)
                            return loaders[i].simplifiedChineseFont;
                    }
                }
            }
            catch { }
            try
            {
                TMP_FontAsset[] allFonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                if (allFonts != null)
                {
                    for (int i = 0; i < allFonts.Length; i++)
                    {
                        TMP_FontAsset f = allFonts[i];
                        if (f != null && !string.IsNullOrEmpty(f.name)
                            && f.name.IndexOf("NotoSansSC", StringComparison.OrdinalIgnoreCase) >= 0)
                            return f;
                    }
                }
            }
            catch { }
            return null;
        }

        private static TMP_FontAsset GetGameFont()
        {
            EnsureChineseFontFallback();
            if (_cachedFont != null && _cachedFontMat != null) return _cachedFont;
            try
            {
                if (RenderHandler.current != null && RenderHandler.current.renderNodeTextPrefab != null)
                {
                    TextMeshProUGUI prefabTmp = RenderHandler.current.renderNodeTextPrefab.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (prefabTmp != null && prefabTmp.font != null)
                    {
                        _cachedFont = prefabTmp.font;
                        _cachedFontMat = prefabTmp.fontSharedMaterial;
                        return _cachedFont;
                    }
                }
            }
            catch { }
            try
            {
                if (TooltipManager._instance != null && TooltipManager._instance.content != null && TooltipManager._instance.content.font != null)
                {
                    _cachedFont = TooltipManager._instance.content.font;
                    _cachedFontMat = TooltipManager._instance.content.fontSharedMaterial;
                    return _cachedFont;
                }
            }
            catch { }
            try
            {
                TMP_FontAsset zh = FindChineseFontAsset();
                if (zh != null)
                {
                    _cachedFont = zh;
                    _cachedFontMat = zh.material;
                    return _cachedFont;
                }
            }
            catch { }
            try
            {
                TextMeshProUGUI anyTmp = UnityEngine.Object.FindObjectOfType<TextMeshProUGUI>();
                if (anyTmp != null && anyTmp.font != null)
                {
                    _cachedFont = anyTmp.font;
                    _cachedFontMat = anyTmp.fontSharedMaterial;
                    return _cachedFont;
                }
            }
            catch { }
            return null;
        }

        private static TextMeshProUGUI CreateTMP(Transform parent, string name, string text, float fontSize, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset font = GetGameFont();
            if (font != null)
            {
                tmp.font = font;
                if (_cachedFontMat != null) tmp.fontSharedMaterial = _cachedFontMat;
            }
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            return tmp;
        }

        private static Button CreateBevelButton(Transform parent, string name, string label, float fontSize, Color tintColor, Color textColor, out Image bgImg, out TextMeshProUGUI txt)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            bgImg = go.GetComponent<Image>();
            bgImg.sprite = GetBevelBtnSprite();
            bgImg.type = Image.Type.Sliced;
            bgImg.color = tintColor;

            Button btn = go.GetComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.10f, 1.10f, 1.10f, 1f);
            cb.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            cb.disabledColor = new Color(0.52f, 0.52f, 0.52f, 0.50f);
            btn.colors = cb;

            txt = CreateTMP(go.transform, "Label", label, fontSize, textColor, TextAlignmentOptions.Center);
            txt.enableAutoSizing = true;
            txt.fontSizeMin = Mathf.Max(6.5f, fontSize - 2.5f);
            txt.fontSizeMax = fontSize;
            RectTransform trt = txt.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(3f, 2f);
            trt.offsetMax = new Vector2(-3f, -1f);
            return btn;
        }

        private static Button CreateIconButton(Transform parent, string name, Sprite iconSprite)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = iconSprite;
            img.preserveAspect = true;
            img.color = Color.white;

            Button btn = go.GetComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            btn.colors = cb;
            return btn;
        }

        private void AttachSimpleTooltip(GameObject go, Func<string> textProvider)
        {
            SimpleHoverTooltip tip = go.AddComponent<SimpleHoverTooltip>();
            tip.Controller = this;
            tip.GetText = textProvider;
        }

        public void ShowSimpleTooltip(string text, Component owner)
        {
            if (string.IsNullOrEmpty(text) || TooltipManager._instance == null) return;
            try { TooltipManager._instance.SetAndShowTooltip(text, owner); } catch { }
        }

        private static Button CreateButton(Transform parent, string name, string label, float fontSize, Color bgColor, Color textColor, out Image bgImg, out TextMeshProUGUI txt)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            bgImg = go.GetComponent<Image>();
            bgImg.sprite = GetSolidSprite();
            bgImg.color = bgColor;

            Button btn = go.GetComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            btn.colors = cb;

            txt = CreateTMP(go.transform, "Label", label, fontSize, textColor, TextAlignmentOptions.Center);
            RectTransform trt = txt.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(2f, 1f);
            trt.offsetMax = new Vector2(-2f, -1f);
            return btn;
        }

        private void BuildUI(RenderHandler rh)
        {
            // Clear stale UI references from any previously destroyed scene canvas
            _cellPool.Clear();
            _originMap.Clear();
            _rootCanvas = null;
            _lastPanelHeight = -1f;

            // Nested Canvas + GraphicRaycaster isolates our grid's UI mesh batch from windowUICanvas
            // so dialogue typewriter & store animations never trigger expensive full-grid Canvas rebuilds!
            _rootObj = new GameObject("BuyerDemandGridRoot", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            Canvas subCanvas = _rootObj.GetComponent<Canvas>();
            subCanvas.overrideSorting = false;
            AttachToCanvas(_rootObj, rh);
            RectTransform rootRt = _rootObj.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // 1) Collapsed side dock button (right edge, semi-transparent vanilla gray)
            Image dockBg;
            Button dockBtn = CreateButton(_rootObj.transform, "DockToggleButton",
                ModEntry.L("dock_btn", "買家貨欄"),
                11.5f,
                new Color(0.267f, 0.267f, 0.267f, 0.88f),
                new Color(0.784f, 0.784f, 0.737f, 1f),
                out dockBg,
                out _dockBtnText);
            _dockBtnText.enableWordWrapping = true;
            _dockBtnText.overflowMode = TextOverflowModes.Overflow;
            _dockBtnObj = dockBtn.gameObject;
            _dockRt = _dockBtnObj.GetComponent<RectTransform>();
            _dockRt.anchorMin = new Vector2(1f, 0.56f);
            _dockRt.anchorMax = new Vector2(1f, 0.56f);
            _dockRt.pivot = new Vector2(1f, 0.5f);
            _dockRt.sizeDelta = new Vector2(26f, 84f);
            _dockRt.anchoredPosition = new Vector2(-4f, 0f);
            AddOutline(_dockBtnObj, new Color(0.11f, 0.11f, 0.12f, 0.95f), 1.5f);
            dockBtn.onClick.AddListener(delegate { TogglePanelVisibility(); });

            // 2) Main right-side virtual inventory panel (top-right anchor/pivot so adaptive height keeps header rock-steady!)
            _panelObj = new GameObject("BuyerDemandGridPanel", typeof(RectTransform), typeof(Image));
            _panelObj.transform.SetParent(_rootObj.transform, false);
            _panelObj.AddComponent<PanelHoverTracker>();
            _panelRt = _panelObj.GetComponent<RectTransform>();
            _panelRt.anchorMin = new Vector2(1f, 1f);
            _panelRt.anchorMax = new Vector2(1f, 1f);
            _panelRt.pivot = new Vector2(1f, 1f);
            _panelRt.sizeDelta = new Vector2(PANEL_WIDTH, PANEL_MAX_HEIGHT);
            _lastPosXApplied = ModEntry.PanelPosX;
            _lastPosYApplied = ModEntry.PanelPosY;
            _panelRt.anchoredPosition = new Vector2(_lastPosXApplied, _lastPosYApplied);

            Image panelBg = _panelObj.GetComponent<Image>();
            panelBg.sprite = GetSolidSprite();
            panelBg.color = new Color(0.267f, 0.267f, 0.267f, 1f);
            panelBg.raycastTarget = true;
            _panelBgImg = panelBg;
            AddOutline(_panelObj, new Color(0.10f, 0.10f, 0.11f, 0.96f), 1.5f);

            // Row 1: Header bar (draggable, double-click resets position; exact native #3D3D3D)
            GameObject headerObj = new GameObject("Header", typeof(RectTransform), typeof(Image));
            headerObj.transform.SetParent(_panelObj.transform, false);
            RectTransform headerRt = headerObj.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.sizeDelta = new Vector2(0f, 26f);
            headerRt.anchoredPosition = Vector2.zero;
            Image headerBg = headerObj.GetComponent<Image>();
            headerBg.sprite = GetSolidSprite();
            headerBg.color = new Color(0.239f, 0.239f, 0.239f, 1f);
            _headerBgImg = headerBg;

            GameObject hdrDiv = new GameObject("HeaderDivider", typeof(RectTransform), typeof(Image));
            hdrDiv.transform.SetParent(headerObj.transform, false);
            RectTransform hdrDivRt = hdrDiv.GetComponent<RectTransform>();
            hdrDivRt.anchorMin = new Vector2(0f, 0f);
            hdrDivRt.anchorMax = new Vector2(1f, 0f);
            hdrDivRt.pivot = new Vector2(0.5f, 0f);
            hdrDivRt.sizeDelta = new Vector2(0f, 1.5f);
            hdrDivRt.anchoredPosition = Vector2.zero;
            Image hdrDivImg = hdrDiv.GetComponent<Image>();
            hdrDivImg.sprite = GetSolidSprite();
            hdrDivImg.color = new Color(0.10f, 0.10f, 0.10f, 0.92f);
            hdrDivImg.raycastTarget = false;

            PanelDragHandle drag = headerObj.AddComponent<PanelDragHandle>();
            drag.TargetRect = _panelRt;
            drag.ClampAction = delegate { ClampPanelToParent(); };
            drag.OnDragFinished = delegate (Vector2 pos)
            {
                ClampPanelToParent();
                Vector2 clamped = _panelRt.anchoredPosition;
                int ix = Mathf.RoundToInt(clamped.x);
                int iy = Mathf.RoundToInt(clamped.y);
                _lastPosXApplied = ix;
                _lastPosYApplied = iy;
                ModEntry.SetPanelPosition(ix, iy);
            };
            drag.OnDoubleClick = delegate { ResetPanelPositionUI(); };

            // Top-left native pixel-art blue staircase Zoom button (opens Scale / Opacity / Reset popover!)
            Button zoomIconBtn = CreateIconButton(headerObj.transform, "ZoomIconBtn", GetZoomIconSprite());
            _zoomBtnRt = zoomIconBtn.GetComponent<RectTransform>();
            _zoomBtnRt.anchorMin = new Vector2(0f, 0.5f);
            _zoomBtnRt.anchorMax = new Vector2(0f, 0.5f);
            _zoomBtnRt.pivot = new Vector2(0f, 0.5f);
            _zoomBtnRt.sizeDelta = new Vector2(18f, 18f);
            _zoomBtnRt.anchoredPosition = new Vector2(4f, 0.5f);
            zoomIconBtn.onClick.AddListener(delegate { ToggleScalePopover(); });
            AttachSimpleTooltip(zoomIconBtn.gameObject, delegate { return ModEntry.L("tip_zoom_btn", "視窗設定：縮放比例、不透明度與重設位置"); });

            // Clean native header title right next to the zoom icon
            _titleText = CreateTMP(headerObj.transform, "Title", ModEntry.L("panel_title", "買家需求欄"), 11.5f, new Color(0.784f, 0.784f, 0.737f, 1f), TextAlignmentOptions.Left);
            RectTransform titleRt = _titleText.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 0f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.offsetMin = new Vector2(26f, 1f);
            titleRt.offsetMax = new Vector2(-82f, 0f);

            // Auto-popup toggle button in header (beveled pixel tab)
            _autoToggleBtn = CreateBevelButton(headerObj.transform, "AutoPopupToggle",
                ModEntry.L("auto_on", "自動:開"),
                9.5f,
                new Color(0.62f, 0.62f, 0.62f, 0.95f),
                new Color(0.29f, 0.78f, 0.35f, 1f),
                out _autoToggleBg,
                out _autoToggleText);
            RectTransform autoRt = _autoToggleBtn.GetComponent<RectTransform>();
            autoRt.anchorMin = new Vector2(1f, 0.5f);
            autoRt.anchorMax = new Vector2(1f, 0.5f);
            autoRt.pivot = new Vector2(1f, 0.5f);
            autoRt.sizeDelta = new Vector2(54f, 18f);
            autoRt.anchoredPosition = new Vector2(-24f, 0.5f);
            _autoToggleBtn.onClick.AddListener(delegate
            {
                PanelDisplayMode cur = ModEntry.DisplayMode;
                if (cur == PanelDisplayMode.Auto) ModEntry.DisplayMode = PanelDisplayMode.Pinned;
                else if (cur == PanelDisplayMode.Pinned) ModEntry.DisplayMode = PanelDisplayMode.Manual;
                else ModEntry.DisplayMode = PanelDisplayMode.Auto;
                _dismissedForCurrentClient = false;
                UpdateToggleVisuals();
                _dirty = true;
            });
            AttachSimpleTooltip(_autoToggleBtn.gameObject, delegate
            {
                return string.Format(
                    ModEntry.L("tip_auto_btn_fmt", "切換視窗顯示模式：自動（買家來才開）/ 固定（常駐不關）/ 手動（{0}）"),
                    ModEntry.ToggleHotkeyDisplayName);
            });

            // Close button (exact native pixel-art X icon in beveled stone frame)
            Button closeBtn = CreateIconButton(headerObj.transform, "CloseBtn", GetCloseIconSprite());
            RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 0.5f);
            closeRt.anchorMax = new Vector2(1f, 0.5f);
            closeRt.pivot = new Vector2(1f, 0.5f);
            closeRt.sizeDelta = new Vector2(18f, 18f);
            closeRt.anchoredPosition = new Vector2(-3f, 0.5f);
            closeBtn.onClick.AddListener(delegate { TogglePanelVisibility(); });

            // Row 2: Dedicated Budget & Progress Bar (full width — zero collision with action buttons!)
            GameObject budgetBar = new GameObject("BudgetBar", typeof(RectTransform), typeof(Image));
            budgetBar.transform.SetParent(_panelObj.transform, false);
            RectTransform budBarRt = budgetBar.GetComponent<RectTransform>();
            budBarRt.anchorMin = new Vector2(0f, 1f);
            budBarRt.anchorMax = new Vector2(1f, 1f);
            budBarRt.pivot = new Vector2(0.5f, 1f);
            budBarRt.sizeDelta = new Vector2(-10f, 28f);
            budBarRt.anchoredPosition = new Vector2(0f, -29f);
            Image budBarBg = budgetBar.GetComponent<Image>();
            budBarBg.sprite = GetSolidSprite();
            budBarBg.color = new Color(0.165f, 0.170f, 0.190f, 0.84f);
            budBarBg.raycastTarget = false;
            _budgetBarBgImg = budBarBg;

            _budgetLeftText = CreateTMP(budgetBar.transform, "BudgetLeftText", "", 9.5f, new Color(0.90f, 0.90f, 0.86f, 1f), TextAlignmentOptions.Left);
            _budgetLeftText.enableAutoSizing = true;
            _budgetLeftText.fontSizeMin = 7.5f;
            _budgetLeftText.fontSizeMax = 9.5f;
            RectTransform blRt = _budgetLeftText.GetComponent<RectTransform>();
            blRt.anchorMin = new Vector2(0f, 0f);
            blRt.anchorMax = new Vector2(0.62f, 1f);
            blRt.offsetMin = new Vector2(5f, 7f);
            blRt.offsetMax = new Vector2(-2f, -1f);

            _budgetRightText = CreateTMP(budgetBar.transform, "BudgetRightText", "", 9.5f, new Color(0.84f, 0.92f, 0.86f, 1f), TextAlignmentOptions.Right);
            _budgetRightText.enableAutoSizing = true;
            _budgetRightText.fontSizeMin = 7.5f;
            _budgetRightText.fontSizeMax = 9.5f;
            RectTransform brRt = _budgetRightText.GetComponent<RectTransform>();
            brRt.anchorMin = new Vector2(0.62f, 0f);
            brRt.anchorMax = new Vector2(1f, 1f);
            brRt.offsetMin = new Vector2(2f, 7f);
            brRt.offsetMax = new Vector2(-5f, -1f);

            // Crisp 4px budget progress bar along bottom of BudgetBar
            _budgetProgressTrack = new GameObject("BudgetProgressTrack", typeof(RectTransform), typeof(Image));
            _budgetProgressTrack.transform.SetParent(budgetBar.transform, false);
            RectTransform trkRt = _budgetProgressTrack.GetComponent<RectTransform>();
            trkRt.anchorMin = new Vector2(0f, 0f);
            trkRt.anchorMax = new Vector2(1f, 0f);
            trkRt.pivot = new Vector2(0.5f, 0f);
            trkRt.sizeDelta = new Vector2(-10f, 4f);
            trkRt.anchoredPosition = new Vector2(0f, 3f);
            Image trkImg = _budgetProgressTrack.GetComponent<Image>();
            trkImg.sprite = GetSolidSprite();
            trkImg.color = new Color(0.09f, 0.10f, 0.12f, 0.92f);
            trkImg.raycastTarget = false;

            GameObject fillObj = new GameObject("BudgetProgressFill", typeof(RectTransform), typeof(Image));
            fillObj.transform.SetParent(_budgetProgressTrack.transform, false);
            RectTransform fillRt = fillObj.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            _budgetProgressFill = fillObj.GetComponent<Image>();
            _budgetProgressFill.sprite = GetSolidSprite();
            _budgetProgressFill.color = new Color(0.29f, 0.78f, 0.35f, 0.95f);
            _budgetProgressFill.raycastTarget = false;

            // Row 3: Dedicated Action Buttons Bar (Stock / Strategy / Cancel / Sort / Call-Bell)
            GameObject actionBar = new GameObject("ActionBar", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            actionBar.transform.SetParent(_panelObj.transform, false);
            RectTransform actRt = actionBar.GetComponent<RectTransform>();
            actRt.anchorMin = new Vector2(0f, 1f);
            actRt.anchorMax = new Vector2(1f, 1f);
            actRt.pivot = new Vector2(0.5f, 1f);
            actRt.sizeDelta = new Vector2(-10f, 26f);
            actRt.anchoredPosition = new Vector2(0f, -59f);
            Image actBg = actionBar.GetComponent<Image>();
            actBg.sprite = GetSolidSprite();
            actBg.color = new Color(0.18f, 0.185f, 0.205f, 0.78f);
            actBg.raycastTarget = false;
            _actionBarBgImg = actBg;

            HorizontalLayoutGroup actHlg = actionBar.GetComponent<HorizontalLayoutGroup>();
            actHlg.padding = new RectOffset(3, 3, 2, 2);
            actHlg.spacing = 4f;
            actHlg.childControlWidth = true;
            actHlg.childControlHeight = true;
            actHlg.childForceExpandWidth = false;
            actHlg.childForceExpandHeight = true;

            Color primaryBtnBg = new Color(0.84f, 0.90f, 0.82f, 0.98f);
            Color primaryBtnTxt = new Color(0.12f, 0.15f, 0.12f, 1f);
            Color secondaryBtnBg = new Color(0.45f, 0.46f, 0.49f, 0.96f);
            Color secondaryBtnTxt = new Color(0.90f, 0.90f, 0.88f, 1f);

            Image stockBg;
            TextMeshProUGUI stockTxt;
            _autoStockBtn = CreateBevelButton(actionBar.transform, "AutoStockBtn",
                ModEntry.L("btn_auto_stock", "上貨"),
                10f, primaryBtnBg, primaryBtnTxt, out stockBg, out stockTxt);
            AddFlexLayout(_autoStockBtn.gameObject, 44f, 1.15f);
            _autoStockBtn.onClick.AddListener(delegate { RunAutoStockByBudget(); });
            AttachSimpleTooltip(_autoStockBtn.gameObject, delegate { return ModEntry.L("tip_stock_btn", "依客人剩餘預算自動上貨到櫃台"); });

            // Low value-density ("高價 / 清倉") mode toggle next to Auto-Stock
            _junkModeBtn = CreateBevelButton(actionBar.transform, "JunkModeBtn",
                ModEntry.L("btn_junk_off", "高價"),
                9.5f,
                secondaryBtnBg,
                secondaryBtnTxt,
                out _junkModeBg,
                out _junkModeText);
            AddFlexLayout(_junkModeBtn.gameObject, 44f, 1.05f);
            _junkModeBtn.onClick.AddListener(delegate
            {
                ModEntry.JunkFirstAutoStock = !ModEntry.JunkFirstAutoStock;
                UpdateToggleVisuals();
                NotifyUser(ModEntry.JunkFirstAutoStock
                    ? ModEntry.L("notify_mode_junk", "上貨模式：低性價比優先（先賣佔空間低價垃圾）")
                    : ModEntry.L("notify_mode_high", "上貨模式：高價優先（最大化填滿預算）"));
            });
            AttachSimpleTooltip(_junkModeBtn.gameObject, delegate { return ModEntry.L("tip_junk_btn", "切換自動上貨策略：高價優先 / 清倉（先賣佔空間低價垃圾）"); });

            Image retBg;
            TextMeshProUGUI retTxt;
            _returnAllBtn = CreateBevelButton(actionBar.transform, "ReturnAllBtn",
                ModEntry.L("btn_return_all", "取消"),
                10f, secondaryBtnBg, secondaryBtnTxt, out retBg, out retTxt);
            AddFlexLayout(_returnAllBtn.gameObject, 44f, 1.0f);
            _returnAllBtn.onClick.AddListener(delegate { ReturnAllTrackedFromCounter(); });
            AttachSimpleTooltip(_returnAllBtn.gameObject, delegate { return ModEntry.L("tip_cancel_btn", "取消上貨：將櫃台上本單已擺放的商品退回原容器"); });

            // Sort button moved into ActionBar so FilterBar has 5 roomy tabs instead of 6 cramped ones!
            Image sortBg;
            _sortBtn = CreateBevelButton(actionBar.transform, "SortBtn",
                ModEntry.L("sort_desc", "價高↓"),
                9.5f, secondaryBtnBg, new Color(0.84f, 0.90f, 0.96f, 1f), out sortBg, out _sortBtnText);
            AddFlexLayout(_sortBtn.gameObject, 52f, 1.25f);
            _sortBtn.onClick.AddListener(delegate
            {
                ModEntry.CurrentSortMode = GetNextSortMode(ModEntry.CurrentSortMode, 1);
                UpdateToggleVisuals();
                _dirty = true;
            });
            RightClickTrigger sortRightClick = _sortBtn.gameObject.AddComponent<RightClickTrigger>();
            sortRightClick.OnRightClick = delegate
            {
                ModEntry.CurrentSortMode = GetNextSortMode(ModEntry.CurrentSortMode, -1);
                UpdateToggleVisuals();
                _dirty = true;
            };
            AttachSimpleTooltip(_sortBtn.gameObject, delegate { return ModEntry.L("tip_sort_btn", "切換格網排序：價高↓ / 價低↑ / 數量↓ / 來源 / 清空間（右鍵反向切換）"); });

            // Pixel-art beveled green call-bell button (flush right)
            _nextClientBtn = CreateIconButton(actionBar.transform, "NextClientBtn", GetNextClientSprite());
            LayoutElement bellLe = _nextClientBtn.gameObject.AddComponent<LayoutElement>();
            bellLe.minWidth = 28f;
            bellLe.preferredWidth = 28f;
            bellLe.flexibleWidth = 0f;
            _nextClientBtn.onClick.AddListener(delegate { CallNextCustomer(); });
            AttachSimpleTooltip(_nextClientBtn.gameObject, delegate { return GetBellButtonTooltip(); });

            // Row 4: 5 Spacious Filter Tabs (styled identically to vanilla "分頁1 / 分頁2" tabs!)
            GameObject filterBar = new GameObject("FilterBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            filterBar.transform.SetParent(_panelObj.transform, false);
            RectTransform fltRt = filterBar.GetComponent<RectTransform>();
            fltRt.anchorMin = new Vector2(0f, 1f);
            fltRt.anchorMax = new Vector2(1f, 1f);
            fltRt.pivot = new Vector2(0.5f, 1f);
            fltRt.sizeDelta = new Vector2(-10f, 20f);
            fltRt.anchoredPosition = new Vector2(0f, -88f);

            HorizontalLayoutGroup hlg = filterBar.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 3f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            _fltShowcaseBtn = CreateFilterTab(filterBar.transform, "FltShowcase", ModEntry.L("flt_showcase", "展示"), out _fltShowcaseBg, out _fltShowcaseText, out _fltShowcaseBar);
            _fltShowcaseBtn.onClick.AddListener(delegate { ModEntry.IncludeShowcase = !ModEntry.IncludeShowcase; UpdateToggleVisuals(); _dirty = true; });
            AttachSimpleTooltip(_fltShowcaseBtn.gameObject, delegate { return ModEntry.L("tip_flt_showcase", "切換是否納入展示櫃商品（預設關閉避免誤賣）"); });

            _fltSmugglerBtn = CreateFilterTab(filterBar.transform, "FltSmuggler", ModEntry.L("flt_smuggler", "暗格"), out _fltSmugglerBg, out _fltSmugglerText, out _fltSmugglerBar);
            _fltSmugglerBtn.onClick.AddListener(delegate { ModEntry.IncludeSmuggler = !ModEntry.IncludeSmuggler; UpdateToggleVisuals(); _dirty = true; });
            AttachSimpleTooltip(_fltSmugglerBtn.gameObject, delegate { return ModEntry.L("tip_flt_smuggler", "切換是否納入暗格儲藏區與海報密室物品"); });

            _fltStolenBtn = CreateFilterTab(filterBar.transform, "FltStolen", ModEntry.L("flt_stolen", "贓物"), out _fltStolenBg, out _fltStolenText, out _fltStolenBar);
            _fltStolenBtn.onClick.AddListener(delegate { ModEntry.IncludeStolen = !ModEntry.IncludeStolen; UpdateToggleVisuals(); _dirty = true; });
            AttachSimpleTooltip(_fltStolenBtn.gameObject, delegate { return ModEntry.L("tip_flt_stolen", "切換是否納入帶有贓物熱度的物品"); });

            _fltContrabandBtn = CreateFilterTab(filterBar.transform, "FltContraband", ModEntry.L("flt_contraband", "違禁"), out _fltContrabandBg, out _fltContrabandText, out _fltContrabandBar);
            _fltContrabandBtn.onClick.AddListener(delegate { ModEntry.IncludeContraband = !ModEntry.IncludeContraband; UpdateToggleVisuals(); _dirty = true; });
            AttachSimpleTooltip(_fltContrabandBtn.gameObject, delegate { return ModEntry.L("tip_flt_contraband", "切換是否納入違禁品（仍會自動排除拒收違禁品的客人）"); });

            _fltMarketBtn = CreateFilterTab(filterBar.transform, "FltMarket", ModEntry.L("flt_market_all", "市價"), out _fltMarketBg, out _fltMarketText, out _fltMarketBar);
            _fltMarketBtn.onClick.AddListener(delegate
            {
                int next = ((int)ModEntry.CurrentMarketFilter + 1) % 4;
                ModEntry.CurrentMarketFilter = (MarketFilterMode)next;
                UpdateToggleVisuals();
                _dirty = true;
            });
            AttachSimpleTooltip(_fltMarketBtn.gameObject, delegate { return ModEntry.L("tip_market_flt", "市價篩選：循環切換 全部 / 僅漲價↑ / 排除降價(不降) / 僅降價↓"); });

            // Row 5: ScrollRect Virtual Inventory Grid (wheel-only scroll + sleek right scrollbar so LMB drag does marquee box-select!)
            GameObject scrollObj = new GameObject("GridScroll", typeof(RectTransform), typeof(Image), typeof(WheelOnlyScrollRect), typeof(RectMask2D));
            scrollObj.transform.SetParent(_panelObj.transform, false);
            RectTransform scrollRt = scrollObj.GetComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0f, 0f);
            scrollRt.anchorMax = new Vector2(1f, 1f);
            scrollRt.offsetMin = new Vector2(5f, 20f);
            scrollRt.offsetMax = new Vector2(-5f, -110f);
            _gridViewportRt = scrollRt;

            Image scrollBg = scrollObj.GetComponent<Image>();
            scrollBg.sprite = GetSolidSprite();
            scrollBg.color = new Color(0.133f, 0.137f, 0.157f, 1f);
            _scrollBgImg = scrollBg;
            AddOutline(scrollObj, new Color(0.14f, 0.14f, 0.16f, 0.92f), 1f);

            GameObject contentObj = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            contentObj.transform.SetParent(scrollObj.transform, false);
            RectTransform contentRt = contentObj.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 0f);

            GridLayoutGroup glg = contentObj.GetComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(CELL_SIZE, CELL_SIZE);
            glg.spacing = new Vector2(CELL_SPACING, CELL_SPACING);
            glg.padding = new RectOffset(6, 12, 6, 6);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 6;
            glg.startCorner = GridLayoutGroup.Corner.UpperLeft;
            glg.startAxis = GridLayoutGroup.Axis.Horizontal;
            glg.childAlignment = TextAnchor.UpperLeft;

            ContentSizeFitter csf = contentObj.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Sleek pixel vertical Scrollbar in the right gutter (auto-hidden when all cells fit)
            _scrollbarObj = new GameObject("GridScrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            _scrollbarObj.transform.SetParent(scrollObj.transform, false);
            RectTransform sbRt = _scrollbarObj.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.sizeDelta = new Vector2(5f, -6f);
            sbRt.anchoredPosition = new Vector2(-2f, 0f);
            Image sbTrack = _scrollbarObj.GetComponent<Image>();
            sbTrack.sprite = GetSolidSprite();
            sbTrack.color = new Color(0.08f, 0.09f, 0.11f, 0.65f);

            GameObject slideArea = new GameObject("SlidingArea", typeof(RectTransform));
            slideArea.transform.SetParent(_scrollbarObj.transform, false);
            RectTransform saRt = slideArea.GetComponent<RectTransform>();
            saRt.anchorMin = Vector2.zero;
            saRt.anchorMax = Vector2.one;
            saRt.offsetMin = Vector2.zero;
            saRt.offsetMax = Vector2.zero;

            GameObject handleObj = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleObj.transform.SetParent(slideArea.transform, false);
            RectTransform hRt = handleObj.GetComponent<RectTransform>();
            hRt.anchorMin = Vector2.zero;
            hRt.anchorMax = Vector2.one;
            hRt.offsetMin = Vector2.zero;
            hRt.offsetMax = Vector2.zero;
            Image handleImg = handleObj.GetComponent<Image>();
            handleImg.sprite = GetSolidSprite();
            handleImg.color = new Color(0.56f, 0.58f, 0.62f, 0.85f);

            Scrollbar sb = _scrollbarObj.GetComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.handleRect = hRt;
            sb.targetGraphic = handleImg;
            ColorBlock sbCb = sb.colors;
            sbCb.normalColor = Color.white;
            sbCb.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
            sbCb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            sb.colors = sbCb;

            WheelOnlyScrollRect sr = scrollObj.GetComponent<WheelOnlyScrollRect>();
            sr.content = contentRt;
            sr.viewport = scrollRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.verticalScrollbar = sb;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            sr.scrollSensitivity = 28f;
            sr.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect = sr;

            _gridContent = contentObj.transform;

            // Marquee box-selection overlay inside grid viewport
            GameObject marqueeBoxObj = new GameObject("MarqueeBox", typeof(RectTransform), typeof(Image));
            marqueeBoxObj.transform.SetParent(scrollObj.transform, false);
            Image marqueeImg = marqueeBoxObj.GetComponent<Image>();
            marqueeImg.sprite = GetSolidSprite();
            marqueeImg.color = new Color(0.83f, 0.85f, 0.76f, 0.14f);
            marqueeImg.raycastTarget = false;
            AddOutline(marqueeBoxObj, new Color(0.83f, 0.85f, 0.76f, 0.92f), 1.5f);
            marqueeBoxObj.SetActive(false);

            _marqueeSelector = scrollObj.AddComponent<GridMarqueeSelector>();
            _marqueeSelector.Controller = this;
            _marqueeSelector.ViewportRt = scrollRt;
            _marqueeSelector.MarqueeRt = marqueeBoxObj.GetComponent<RectTransform>();

            // Row 6: Clean footer status bar
            GameObject footerObj = new GameObject("FooterBar", typeof(RectTransform));
            footerObj.transform.SetParent(_panelObj.transform, false);
            RectTransform footRt = footerObj.GetComponent<RectTransform>();
            footRt.anchorMin = new Vector2(0f, 0f);
            footRt.anchorMax = new Vector2(1f, 0f);
            footRt.pivot = new Vector2(0.5f, 0f);
            footRt.sizeDelta = new Vector2(-10f, 18f);
            footRt.anchoredPosition = new Vector2(0f, 1f);

            _statusText = CreateTMP(footerObj.transform, "StatusText", "", 9.5f, new Color(0.76f, 0.76f, 0.72f, 0.95f), TextAlignmentOptions.Left);
            RectTransform stfRt = _statusText.GetComponent<RectTransform>();
            stfRt.anchorMin = Vector2.zero;
            stfRt.anchorMax = Vector2.one;
            stfRt.offsetMin = new Vector2(2f, 0f);
            stfRt.offsetMax = new Vector2(-2f, 0f);

            // Right-aligned customer selling offer pager (< 客貨 1/2 >), shown only when current customer has multiple item pages
            _offerPagerObj = new GameObject("OfferPager", typeof(RectTransform));
            _offerPagerObj.transform.SetParent(footerObj.transform, false);
            RectTransform pgRt = _offerPagerObj.GetComponent<RectTransform>();
            pgRt.anchorMin = new Vector2(1f, 0.5f);
            pgRt.anchorMax = new Vector2(1f, 0.5f);
            pgRt.pivot = new Vector2(1f, 0.5f);
            pgRt.sizeDelta = new Vector2(108f, 16f);
            pgRt.anchoredPosition = new Vector2(0f, 0f);

            Image prevBg; TextMeshProUGUI prevTxt;
            Button prevBtn = CreateButton(_offerPagerObj.transform, "PrevOfferBtn", "<", 9.5f,
                new Color(0.24f, 0.36f, 0.38f, 0.94f), new Color(0.72f, 0.96f, 0.96f, 1f), out prevBg, out prevTxt);
            RectTransform prevRt = prevBtn.GetComponent<RectTransform>();
            prevRt.anchorMin = new Vector2(0f, 0.5f);
            prevRt.anchorMax = new Vector2(0f, 0.5f);
            prevRt.pivot = new Vector2(0f, 0.5f);
            prevRt.sizeDelta = new Vector2(20f, 16f);
            prevRt.anchoredPosition = new Vector2(0f, 0f);
            prevBtn.onClick.AddListener(delegate { CycleClientOfferPage(-1); });
            AttachSimpleTooltip(prevBtn.gameObject, delegate { return ModEntry.L("tip_prev_page", "客人物品：上一頁"); });

            _offerPagerText = CreateTMP(_offerPagerObj.transform, "OfferPageText", "1/2", 9.5f,
                new Color(0.72f, 0.96f, 0.96f, 1f), TextAlignmentOptions.Center);
            RectTransform pgTxtRt = _offerPagerText.GetComponent<RectTransform>();
            pgTxtRt.anchorMin = new Vector2(0.5f, 0.5f);
            pgTxtRt.anchorMax = new Vector2(0.5f, 0.5f);
            pgTxtRt.pivot = new Vector2(0.5f, 0.5f);
            pgTxtRt.sizeDelta = new Vector2(66f, 16f);
            pgTxtRt.anchoredPosition = new Vector2(0f, 0f);

            Image nextBg; TextMeshProUGUI nextTxt;
            Button nextBtn = CreateButton(_offerPagerObj.transform, "NextOfferBtn", ">", 9.5f,
                new Color(0.24f, 0.36f, 0.38f, 0.94f), new Color(0.72f, 0.96f, 0.96f, 1f), out nextBg, out nextTxt);
            RectTransform nextPgRt = nextBtn.GetComponent<RectTransform>();
            nextPgRt.anchorMin = new Vector2(1f, 0.5f);
            nextPgRt.anchorMax = new Vector2(1f, 0.5f);
            nextPgRt.pivot = new Vector2(1f, 0.5f);
            nextPgRt.sizeDelta = new Vector2(20f, 16f);
            nextPgRt.anchoredPosition = new Vector2(0f, 0f);
            nextBtn.onClick.AddListener(delegate { CycleClientOfferPage(1); });
            AttachSimpleTooltip(nextBtn.gameObject, delegate { return ModEntry.L("tip_next_page", "客人物品：下一頁"); });

            _offerPagerObj.SetActive(false);

            // Top-left Scale / Opacity / Reset Popover (hidden by default; opened by clicking the blue staircase Zoom icon)
            BuildScalePopover(_panelObj.transform);

            ApplyScale();
            ClampPanelToParent();
            UpdateToggleVisuals();
        }

        private static void AddFlexLayout(GameObject go, float minW, float flexW)
        {
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.minWidth = minW;
            le.preferredWidth = minW;
            le.flexibleWidth = flexW;
        }

        private void BuildScalePopover(Transform parent)
        {
            _scalePopoverObj = new GameObject("ScalePopover", typeof(RectTransform), typeof(Image));
            _scalePopoverObj.transform.SetParent(parent, false);
            _popoverRt = _scalePopoverObj.GetComponent<RectTransform>();
            _popoverRt.anchorMin = new Vector2(0f, 1f);
            _popoverRt.anchorMax = new Vector2(0f, 1f);
            _popoverRt.pivot = new Vector2(0f, 1f);
            _popoverRt.sizeDelta = new Vector2(198f, 106f);
            _popoverRt.anchoredPosition = new Vector2(4f, -27f);

            Image pbg = _scalePopoverObj.GetComponent<Image>();
            pbg.sprite = GetSolidSprite();
            pbg.color = new Color(0.18f, 0.185f, 0.21f, 0.98f);
            pbg.raycastTarget = true;
            AddOutline(_scalePopoverObj, new Color(0.10f, 0.10f, 0.11f, 1f), 1.5f);

            // Row 1: Scale (%)
            _scaleInput = CreatePopoverNumericRow(_scalePopoverObj.transform, "ScaleRow", -6f,
                ModEntry.L("lbl_scale", "縮放"), ModEntry.UiScalePercent.ToString());

            // Row 2: Opacity (%)
            _opacityInput = CreatePopoverNumericRow(_scalePopoverObj.transform, "OpacityRow", -30f,
                ModEntry.L("lbl_opacity", "不透明"), ModEntry.UiOpacityPercent.ToString());

            // Right Apply button spanning rows 1-2
            Image appBg;
            TextMeshProUGUI appTxt;
            Button applyBtn = CreateBevelButton(_scalePopoverObj.transform, "ApplyScaleBtn",
                ModEntry.L("btn_apply", "套用"),
                10f, new Color(0.84f, 0.90f, 0.82f, 0.98f), new Color(0.125f, 0.125f, 0.125f, 1f), out appBg, out appTxt);
            RectTransform apRt = applyBtn.GetComponent<RectTransform>();
            apRt.anchorMin = new Vector2(1f, 1f);
            apRt.anchorMax = new Vector2(1f, 1f);
            apRt.pivot = new Vector2(1f, 1f);
            apRt.sizeDelta = new Vector2(46f, 44f);
            apRt.anchoredPosition = new Vector2(-6f, -6f);
            applyBtn.onClick.AddListener(delegate { ApplyScaleFromPopover(); });

            // Row 3: Clear Top-Pinned Products button
            Image clrBg;
            _clearTopPinsBtn = CreateBevelButton(_scalePopoverObj.transform, "ClearTopPinsBtn",
                string.Format(ModEntry.L("btn_clear_top_pins_fmt", "清除置頂商品 ({0})"), ModEntry.TopPinnedCount),
                9f, new Color(0.36f, 0.48f, 0.54f, 0.96f), new Color(0.76f, 0.94f, 1.00f, 1f), out clrBg, out _clearTopPinsText);
            RectTransform clrRt = _clearTopPinsBtn.GetComponent<RectTransform>();
            clrRt.anchorMin = new Vector2(0f, 0f);
            clrRt.anchorMax = new Vector2(1f, 0f);
            clrRt.pivot = new Vector2(0.5f, 0f);
            clrRt.sizeDelta = new Vector2(-12f, 20f);
            clrRt.anchoredPosition = new Vector2(0f, 29f);
            _clearTopPinsBtn.onClick.AddListener(delegate
            {
                int cleared = ModEntry.ClearTopPinnedIds();
                UpdateToggleVisuals();
                _dirty = true;
                CloseScalePopover();
                if (cleared > 0)
                {
                    NotifyUser(string.Format(ModEntry.L("notify_top_pins_cleared", "已清除全部 {0} 種置頂商品"), cleared));
                }
            });

            // Row 4: Reset Position button
            Image rstBg;
            TextMeshProUGUI rstTxt;
            Button resetPosBtn = CreateBevelButton(_scalePopoverObj.transform, "ResetPosBtn",
                ModEntry.L("btn_reset_pos", "重設視窗位置"),
                9f, new Color(0.45f, 0.46f, 0.49f, 0.96f), new Color(0.90f, 0.90f, 0.88f, 1f), out rstBg, out rstTxt);
            RectTransform rstRt = resetPosBtn.GetComponent<RectTransform>();
            rstRt.anchorMin = new Vector2(0f, 0f);
            rstRt.anchorMax = new Vector2(1f, 0f);
            rstRt.pivot = new Vector2(0.5f, 0f);
            rstRt.sizeDelta = new Vector2(-12f, 20f);
            rstRt.anchoredPosition = new Vector2(0f, 6f);
            resetPosBtn.onClick.AddListener(delegate
            {
                ResetPanelPositionUI();
                CloseScalePopover();
            });

            _scalePopoverObj.SetActive(false);
        }

        private TMP_InputField CreatePopoverNumericRow(Transform parent, string name, float yOffset, string labelText, string initValue)
        {
            GameObject row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            RectTransform rrt = row.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0f, 1f);
            rrt.anchorMax = new Vector2(1f, 1f);
            rrt.pivot = new Vector2(0f, 1f);
            rrt.sizeDelta = new Vector2(-56f, 20f);
            rrt.anchoredPosition = new Vector2(0f, yOffset);

            TextMeshProUGUI lbl = CreateTMP(row.transform, "Lbl", labelText, 9.5f, new Color(0.84f, 0.84f, 0.80f, 1f), TextAlignmentOptions.Left);
            lbl.enableAutoSizing = true;
            lbl.fontSizeMin = 7.5f;
            lbl.fontSizeMax = 9.5f;
            RectTransform lrt = lbl.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0f, 0f);
            lrt.anchorMax = new Vector2(0f, 1f);
            lrt.pivot = new Vector2(0f, 0.5f);
            lrt.sizeDelta = new Vector2(54f, 0f);
            lrt.anchoredPosition = new Vector2(6f, 0f);

            GameObject inpObj = new GameObject("Input", typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            inpObj.transform.SetParent(row.transform, false);
            RectTransform irt = inpObj.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0f, 0.5f);
            irt.anchorMax = new Vector2(0f, 0.5f);
            irt.pivot = new Vector2(0f, 0.5f);
            irt.sizeDelta = new Vector2(48f, 19f);
            irt.anchoredPosition = new Vector2(62f, 0f);
            Image inpBg = inpObj.GetComponent<Image>();
            inpBg.sprite = GetSolidSprite();
            inpBg.color = new Color(0.11f, 0.11f, 0.13f, 1f);
            AddOutline(inpObj, new Color(0.36f, 0.36f, 0.38f, 1f), 1f);

            GameObject textArea = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            textArea.transform.SetParent(inpObj.transform, false);
            RectTransform tart = textArea.GetComponent<RectTransform>();
            tart.anchorMin = Vector2.zero;
            tart.anchorMax = Vector2.one;
            tart.offsetMin = new Vector2(4f, 1f);
            tart.offsetMax = new Vector2(-4f, -1f);

            TextMeshProUGUI inpText = CreateTMP(textArea.transform, "Text", initValue, 10f, new Color(0.95f, 0.95f, 0.92f, 1f), TextAlignmentOptions.Center);
            RectTransform itrt = inpText.GetComponent<RectTransform>();
            itrt.anchorMin = Vector2.zero;
            itrt.anchorMax = Vector2.one;
            itrt.offsetMin = Vector2.zero;
            itrt.offsetMax = Vector2.zero;

            TMP_InputField field = inpObj.GetComponent<TMP_InputField>();
            field.textViewport = tart;
            field.textComponent = inpText;
            field.contentType = TMP_InputField.ContentType.IntegerNumber;
            field.characterLimit = 3;
            field.text = initValue;
            field.onSubmit.AddListener(delegate { ApplyScaleFromPopover(); });

            TextMeshProUGUI pctLbl = CreateTMP(row.transform, "Pct", "%", 9.5f, new Color(0.80f, 0.80f, 0.76f, 1f), TextAlignmentOptions.Left);
            RectTransform pctRt = pctLbl.GetComponent<RectTransform>();
            pctRt.anchorMin = new Vector2(0f, 0f);
            pctRt.anchorMax = new Vector2(0f, 1f);
            pctRt.pivot = new Vector2(0f, 0.5f);
            pctRt.sizeDelta = new Vector2(14f, 0f);
            pctRt.anchoredPosition = new Vector2(113f, 0f);

            return field;
        }

        private void ToggleScalePopover()
        {
            if (_scalePopoverObj == null) return;
            bool next = !_scalePopoverObj.activeSelf;
            _scalePopoverObj.SetActive(next);
            if (next)
            {
                if (_opacityInput != null) _opacityInput.text = ModEntry.UiOpacityPercent.ToString();
                if (_scaleInput != null)
                {
                    _scaleInput.text = ModEntry.UiScalePercent.ToString();
                    _scaleInput.ActivateInputField();
                    _scaleInput.Select();
                }
            }
        }

        private void ApplyScaleFromPopover()
        {
            if (_scaleInput != null)
            {
                int parsedScale;
                if (int.TryParse(_scaleInput.text, out parsedScale))
                {
                    if (parsedScale < 65) parsedScale = 65;
                    if (parsedScale > 140) parsedScale = 140;
                    ModEntry.UiScalePercent = parsedScale;
                }
            }
            if (_opacityInput != null)
            {
                int parsedOp;
                if (int.TryParse(_opacityInput.text, out parsedOp))
                {
                    if (parsedOp < 30) parsedOp = 30;
                    if (parsedOp > 100) parsedOp = 100;
                    ModEntry.UiOpacityPercent = parsedOp;
                }
            }
            _lastScaleApplied = ModEntry.UiScalePercent;
            _lastOpacityApplied = ModEntry.UiOpacityPercent;
            ApplyScale();
            _dirty = true;
            CloseScalePopover();
        }

        private void ResetPanelPositionUI()
        {
            ModEntry.ResetPanelPosition();
            _lastPosXApplied = ModEntry.PanelPosX;
            _lastPosYApplied = ModEntry.PanelPosY;
            if (_panelRt != null)
            {
                _panelRt.anchoredPosition = new Vector2(_lastPosXApplied, _lastPosYApplied);
                ClampPanelToParent();
            }
            NotifyUser(ModEntry.L("notify_pos_reset", "已重設買家需求欄視窗位置"));
        }

        private void ClampPanelToParent()
        {
            if (_panelRt == null || _panelRt.parent == null) return;
            RectTransform parentRt = _panelRt.parent as RectTransform;
            if (parentRt == null) return;
            Rect pr = parentRt.rect;
            if (pr.width <= 1f || pr.height <= 1f) return;

            float scale = ModEntry.UiScalePercent / 100f;
            float sw = _panelRt.sizeDelta.x * scale;
            float sh = _panelRt.sizeDelta.y * scale;

            Vector2 pos = _panelRt.anchoredPosition;
            // Anchor & pivot are (1, 1): x=0 is right edge, x=-(pw-sw) is left edge
            float minX = Mathf.Min(-4f, -(pr.width - sw) + 4f);
            float maxX = -4f;
            if (sw > pr.width - 8f)
            {
                minX = -(pr.width - 48f);
                maxX = sw - 48f;
            }
            pos.x = Mathf.Clamp(pos.x, minX, maxX);

            // y=0 is top edge, y=-(ph-sh) is bottom edge; always keep header bar reachable!
            float maxY = -4f;
            float minY = (sh <= pr.height - 8f) ? (-(pr.height - sh) + 4f) : (-(pr.height - 40f));
            if (minY > maxY) minY = maxY;
            pos.y = Mathf.Clamp(pos.y, minY, maxY);

            _panelRt.anchoredPosition = pos;
        }

        private void UpdateAdaptiveHeight(bool hasBuyer, int groupCount)
        {
            if (_panelRt == null) return;
            float targetH;
            if (!ModEntry.AdaptiveHeight)
            {
                targetH = PANEL_MAX_HEIGHT;
            }
            else if (!hasBuyer)
            {
                targetH = PANEL_WAIT_HEIGHT;
            }
            else
            {
                int rows = (groupCount <= 0) ? 2 : ((groupCount + 5) / 6);
                if (rows < 2) rows = 2;
                float gridNeed = rows * CELL_SIZE + (rows - 1) * CELL_SPACING + 16f;
                targetH = Mathf.Clamp(PANEL_CHROME_HEIGHT + gridNeed, PANEL_MIN_BUYER_HEIGHT, PANEL_MAX_HEIGHT);
            }

            if (Mathf.Abs(targetH - _lastPanelHeight) > 0.5f)
            {
                _lastPanelHeight = targetH;
                _panelRt.sizeDelta = new Vector2(PANEL_WIDTH, targetH);
                ClampPanelToParent();
            }

            if (_scrollbarObj != null && _scrollRect != null)
            {
                int rows = (groupCount <= 0) ? 0 : ((groupCount + 5) / 6);
                float contentH = (rows > 0) ? (rows * CELL_SIZE + (rows - 1) * CELL_SPACING + 12f) : 0f;
                float viewH = targetH - PANEL_CHROME_HEIGHT;
                bool needScroll = hasBuyer && (contentH > viewH + 2f);
                if (_scrollbarObj.activeSelf != needScroll)
                {
                    _scrollbarObj.SetActive(needScroll);
                }
                if (!needScroll)
                {
                    _scrollRect.verticalNormalizedPosition = 1f;
                }
            }
        }

        private static Button CreateFilterTab(Transform parent, string name, string label, out Image bgImg, out TextMeshProUGUI txt, out Image indicatorBar)
        {
            Button btn = CreateButton(parent, name, label, 10f,
                new Color(0.29f, 0.29f, 0.30f, 0.90f),
                new Color(0.68f, 0.68f, 0.68f, 1f),
                out bgImg, out txt);
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 7.5f;
            txt.fontSizeMax = 10f;
            bgImg.sprite = GetTabSprite();
            bgImg.type = Image.Type.Sliced;

            GameObject barObj = new GameObject("Indicator", typeof(RectTransform), typeof(Image));
            barObj.transform.SetParent(btn.transform, false);
            RectTransform brt = barObj.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0f);
            brt.anchorMax = new Vector2(1f, 0f);
            brt.pivot = new Vector2(0.5f, 0f);
            brt.sizeDelta = new Vector2(0f, 2f);
            brt.anchoredPosition = Vector2.zero;
            indicatorBar = barObj.GetComponent<Image>();
            indicatorBar.sprite = GetSolidSprite();
            indicatorBar.raycastTarget = false;
            return btn;
        }

        private void ApplyScale()
        {
            if (_panelRt != null)
            {
                float s = ModEntry.UiScalePercent / 100f;
                _panelRt.localScale = new Vector3(s, s, 1f);
                ClampPanelToParent();
            }

            float op = ModEntry.UiOpacityPercent / 100f;
            if (_panelBgImg != null) _panelBgImg.color = new Color(0.24f, 0.245f, 0.26f, Mathf.Clamp01(op + 0.10f));
            if (_headerBgImg != null) _headerBgImg.color = new Color(0.22f, 0.225f, 0.24f, Mathf.Max(op, 0.86f));
            if (_budgetBarBgImg != null) _budgetBarBgImg.color = new Color(0.165f, 0.170f, 0.190f, Mathf.Max(op, 0.82f));
            if (_actionBarBgImg != null) _actionBarBgImg.color = new Color(0.17f, 0.175f, 0.195f, Mathf.Max(op, 0.78f));
            if (_scrollBgImg != null) _scrollBgImg.color = new Color(0.133f, 0.137f, 0.157f, op);
        }

        private static void PlayBellSound()
        {
            try
            {
                StoreBell bell = UnityEngine.Object.FindObjectOfType<StoreBell>();
                if (bell != null && bell.audioSource != null)
                {
                    bell.audioSource.Play();
                    return;
                }
                if (EmporiumAudioPlayer.Instance != null && EmporiumAudioPlayer.Instance.audioButton1 != null)
                {
                    EmporiumAudioPlayer.Instance.audioButton1.Play();
                }
            }
            catch { }
        }

        private void RefreshHologramPagerRefs()
        {
            if (_holoPagingObj != null && _holoPrevBtn != null && _holoNextBtn != null)
                return;
            if (Time.unscaledTime < _nextHoloProbeTime)
                return;
            _nextHoloProbeTime = Time.unscaledTime + 2.0f;

            try
            {
                GameObject go = GameObject.Find("CustomerStockPaging");
                if (go == null) return;
                Button[] btns = go.GetComponentsInChildren<Button>(true);
                Button prev = null;
                Button next = null;
                for (int i = 0; i < btns.Length; i++)
                {
                    if (btns[i] == null) continue;
                    TextMeshProUGUI t = btns[i].GetComponentInChildren<TextMeshProUGUI>(true);
                    string s = (t != null && t.text != null) ? t.text.Trim() : "";
                    if (s == "<") prev = btns[i];
                    else if (s == ">") next = btns[i];
                }
                if (prev == null && btns.Length >= 2) prev = btns[0];
                if (next == null && btns.Length >= 2) next = btns[1];

                TextMeshProUGUI pageTxt = null;
                TextMeshProUGUI[] allTmps = go.GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < allTmps.Length; i++)
                {
                    TextMeshProUGUI t = allTmps[i];
                    if (t == null) continue;
                    if (t.GetComponentInParent<Button>() != null) continue;
                    if (!string.IsNullOrEmpty(t.text) && t.text.IndexOf('/') >= 0)
                    {
                        pageTxt = t;
                        break;
                    }
                }

                if (prev != null && next != null)
                {
                    _holoPagingObj = go;
                    _holoPrevBtn = prev;
                    _holoNextBtn = next;
                    _holoPageText = pageTxt;
                }
            }
            catch { }
        }

        private bool IsHologramPagerActive(out string pageLabel)
        {
            pageLabel = "";
            RefreshHologramPagerRefs();
            if (_holoPagingObj == null || !_holoPagingObj.activeInHierarchy)
                return false;

            if (_holoPageText == null)
            {
                try
                {
                    TextMeshProUGUI[] allTmps = _holoPagingObj.GetComponentsInChildren<TextMeshProUGUI>(true);
                    for (int i = 0; i < allTmps.Length; i++)
                    {
                        TextMeshProUGUI t = allTmps[i];
                        if (t != null && t.GetComponentInParent<Button>() == null && !string.IsNullOrEmpty(t.text) && t.text.IndexOf('/') >= 0)
                        {
                            _holoPageText = t;
                            break;
                        }
                    }
                }
                catch { }
            }

            if (_holoPageText != null && !string.IsNullOrEmpty(_holoPageText.text))
            {
                string raw = _holoPageText.text.Trim();
                int slash = raw.IndexOf('/');
                if (slash > 0)
                {
                    pageLabel = raw.Replace(" ", "");
                    return true;
                }
            }
            return false;
        }

        private void CycleClientOfferPage(int offset)
        {
            try
            {
                // 1) Forward to HologramTrade's CustomerStockPaging if active (supports multi-page sellers like 退休水商)
                string holoLabel;
                if (IsHologramPagerActive(out holoLabel))
                {
                    Button target = (offset < 0) ? _holoPrevBtn : _holoNextBtn;
                    if (target != null && target.onClick != null)
                    {
                        target.onClick.Invoke();
                        UpdateClientOfferPager(PlayerStore.Instance);
                        return;
                    }
                }

                // 2) Fallback to vanilla multi-set BarterOffer pager
                NegociationUIManager nego = NegociationUIManager.Instance;
                if (nego != null)
                {
                    if (offset < 0) nego.OnLeftArrowButtonClick();
                    else nego.OnRightArrowButtonClick();
                }
                else
                {
                    PlayerStore store = PlayerStore.Instance;
                    if (store != null && store.currentClientInstance != null)
                    {
                        StoreClient c = store.currentClientInstance.GetClientBlueprint();
                        if (c != null && c.isIntroduced && c.barterOffer != null && c.barterOffer.UseOfferSets())
                        {
                            c.barterOffer.ShowSetByOffset(offset);
                            if (EmporiumAudioPlayer.Instance != null && EmporiumAudioPlayer.Instance.audioButton1 != null)
                                EmporiumAudioPlayer.Instance.audioButton1.Play();
                        }
                    }
                }
                UpdateClientOfferPager(PlayerStore.Instance);
            }
            catch { }
        }

        private void UpdateClientOfferPager(PlayerStore store)
        {
            if (_offerPagerObj == null) return;
            bool show = false;
            int curPage = 1;
            int totalPages = 1;
            string customLabel = "";
            try
            {
                bool hasAnyClient = (store != null && store.IsClientPresent() && store.isClientArrived && store.currentClientInstance != null);
                string holoLabel;
                if (hasAnyClient && IsHologramPagerActive(out holoLabel))
                {
                    show = true;
                    customLabel = holoLabel;
                }
                else if (hasAnyClient)
                {
                    StoreClient c = store.currentClientInstance.GetClientBlueprint();
                    if (c != null && c.isIntroduced && c.barterOffer != null && c.barterOffer.UseOfferSets())
                    {
                        totalPages = c.barterOffer.OfferSetCount();
                        if (totalPages > 1)
                        {
                            curPage = c.barterOffer.currentSetIndex + 1;
                            show = true;
                        }
                    }
                }
            }
            catch { show = false; }

            if (show == _lastOfferPagerShow
                && (!show || (curPage == _lastOfferPagerCur && totalPages == _lastOfferPagerTotal && customLabel == _lastOfferPagerCustomText)))
                return;

            _lastOfferPagerShow = show;
            _lastOfferPagerCur = curPage;
            _lastOfferPagerTotal = totalPages;
            _lastOfferPagerCustomText = customLabel;

            if (_offerPagerObj.activeSelf != show)
                _offerPagerObj.SetActive(show);

            if (show && _offerPagerText != null)
            {
                if (!string.IsNullOrEmpty(customLabel))
                {
                    _offerPagerText.text = string.Format(ModEntry.L("lbl_client_page_raw", "客貨 {0}"), customLabel);
                }
                else
                {
                    _offerPagerText.text = string.Format(ModEntry.L("lbl_client_page", "客貨 {0}/{1}"), curPage, totalPages);
                }
            }

            if (_statusText != null)
            {
                RectTransform stfRt = _statusText.GetComponent<RectTransform>();
                if (stfRt != null)
                {
                    stfRt.offsetMax = show ? new Vector2(-112f, 0f) : new Vector2(-2f, 0f);
                }
            }
        }

        public static bool CanBellOpenShutter(PlayerStore store)
        {
            if (store == null) return false;
            if (store.storeState != PlayerStore.StoreState.MORNING) return false;
            if (store.lockNextBellFlag > 0 || store.lockShutterButtonFlag > 0) return false;
            if (store.isClientBeingArrested || store.isHandlingShootout) return false;
            if (!store.CanStartDay()) return false;
            return StoreShutterButton.Instance != null;
        }

        public static bool CanBellCloseShutter(PlayerStore store)
        {
            if (store == null) return false;
            if (store.storeState != PlayerStore.StoreState.OPEN) return false;
            if (store.IsClientPresent() || store.currentClientInstance != null) return false;
            if (store.lockNextBellFlag > 0 || store.lockShutterButtonFlag > 0) return false;
            if (store.isClientBeingArrested || store.isHandlingShootout) return false;
            if (store.storeClientManager == null || store.storeClientManager.clientStack == null) return false;
            if (store.storeClientManager.clientStack.Count > 0) return false;
            try
            {
                DialogUIManager dlg = DialogUIManager.Instance;
                if (dlg != null && (dlg.isConversationActiveFlag > 0 || dlg.currentDialog != null || dlg.isSecMonologuePlaying))
                    return false;
                PhoneUIManager phone = PhoneUIManager.Instance;
                if (phone != null && phone.phonePanel != null && phone.phonePanel.activeInHierarchy)
                    return false;
            }
            catch { }
            if (!store.CanEndDay()) return false;
            return StoreShutterButton.Instance != null;
        }

        public static bool TryBellShutterAction(bool playSound)
        {
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store == null) return false;
                if (CanBellOpenShutter(store) || CanBellCloseShutter(store))
                {
                    if (playSound) PlayBellSound();
                    StoreShutterButton shutter = StoreShutterButton.Instance;
                    if (shutter != null)
                    {
                        shutter.OnClick();
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static string GetBellButtonTooltip()
        {
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (ModEntry.BellControlsShutter && store != null)
                {
                    if (CanBellOpenShutter(store))
                        return ModEntry.L("tip_bell_open_shutter", "按鈴拉起鐵門開店");
                    if (CanBellCloseShutter(store))
                        return ModEntry.L("tip_bell_close_shutter", "今日已無客人：按鈴拉下鐵門打烊");
                }
            }
            catch { }
            return ModEntry.L("tip_next_btn", "下一位客人");
        }

        private void CallNextCustomer()
        {
            PlayerStore store = PlayerStore.Instance;
            if (store == null) return;
            HideTooltipSafe();
            try
            {
                if (ModEntry.BellControlsShutter && TryBellShutterAction(true))
                {
                    return;
                }

                if (store.IsClientPresent())
                {
                    if (store.CanDismissCurrentClient())
                    {
                        PlayBellSound();
                        store.TryPlayerDismissCurrentClient(true);
                    }
                    else
                    {
                        if (EmporiumAudioPlayer.Instance != null && EmporiumAudioPlayer.Instance.audioNegativeTwoBeep != null)
                            EmporiumAudioPlayer.Instance.audioNegativeTwoBeep.Play();
                        NotifyUser(ModEntry.L("notify_cannot_dismiss", "目前無法送走這位客人"));
                    }
                }
                else if (store.CanNextClient())
                {
                    PlayBellSound();
                    store.TryCallNextClient();
                }
            }
            catch { }
        }

        private static void AddOutline(GameObject obj, Color color, float thickness)
        {
            Outline ol = obj.AddComponent<Outline>();
            ol.effectColor = color;
            ol.effectDistance = new Vector2(thickness, -thickness);
        }

        private void UpdateToggleVisuals()
        {
            if (_junkModeBg != null && _junkModeText != null)
            {
                bool junk = ModEntry.JunkFirstAutoStock;
                _junkModeBg.color = junk ? new Color(0.42f, 0.44f, 0.42f, 0.98f) : new Color(0.48f, 0.48f, 0.48f, 0.94f);
                _junkModeText.color = junk ? new Color(0.32f, 0.92f, 0.40f, 1f) : new Color(0.92f, 0.92f, 0.90f, 1f);
                _junkModeText.text = junk ? ModEntry.L("btn_junk_on", "清倉") : ModEntry.L("btn_junk_off", "高價");
            }

            if (_autoToggleBg != null && _autoToggleText != null)
            {
                PanelDisplayMode dm = ModEntry.DisplayMode;
                if (dm == PanelDisplayMode.Pinned)
                {
                    _autoToggleBg.color = new Color(0.45f, 0.43f, 0.36f, 0.98f);
                    _autoToggleText.color = new Color(0.98f, 0.84f, 0.40f, 1f);
                    _autoToggleText.text = ModEntry.L("mode_pinned", "固定");
                }
                else if (dm == PanelDisplayMode.Auto)
                {
                    _autoToggleBg.color = new Color(0.42f, 0.44f, 0.42f, 0.98f);
                    _autoToggleText.color = new Color(0.32f, 0.92f, 0.40f, 1f);
                    _autoToggleText.text = ModEntry.L("auto_on", "自動:開");
                }
                else
                {
                    _autoToggleBg.color = new Color(0.46f, 0.46f, 0.48f, 0.92f);
                    _autoToggleText.color = new Color(0.86f, 0.86f, 0.84f, 1f);
                    _autoToggleText.text = ModEntry.L("auto_off", "手動");
                }
            }

            // Match vanilla active tab (#5A5A5A with #4AC858 green text like "分頁2")
            SetFilterVisual(_fltShowcaseBg, _fltShowcaseText, _fltShowcaseBar, ModEntry.IncludeShowcase, new Color(0.29f, 0.78f, 0.35f, 1f));
            SetFilterVisual(_fltSmugglerBg, _fltSmugglerText, _fltSmugglerBar, ModEntry.IncludeSmuggler, new Color(0.29f, 0.78f, 0.35f, 1f));
            SetFilterVisual(_fltStolenBg, _fltStolenText, _fltStolenBar, ModEntry.IncludeStolen, new Color(0.84f, 0.62f, 0.24f, 1f));
            SetFilterVisual(_fltContrabandBg, _fltContrabandText, _fltContrabandBar, ModEntry.IncludeContraband, new Color(0.82f, 0.34f, 0.34f, 1f));

            MarketFilterMode mf = ModEntry.CurrentMarketFilter;
            if (_fltMarketText != null)
            {
                if (mf == MarketFilterMode.SurgeOnly)
                {
                    _fltMarketText.text = ModEntry.L("flt_market_surge", "漲價↑");
                    SetFilterVisual(_fltMarketBg, _fltMarketText, _fltMarketBar, true, new Color(0.36f, 0.86f, 0.48f, 1f));
                }
                else if (mf == MarketFilterMode.HideDiscount)
                {
                    _fltMarketText.text = ModEntry.L("flt_market_nodisc", "不降");
                    SetFilterVisual(_fltMarketBg, _fltMarketText, _fltMarketBar, true, new Color(0.92f, 0.78f, 0.36f, 1f));
                }
                else if (mf == MarketFilterMode.DiscountOnly)
                {
                    _fltMarketText.text = ModEntry.L("flt_market_disc", "降價↓");
                    SetFilterVisual(_fltMarketBg, _fltMarketText, _fltMarketBar, true, new Color(0.48f, 0.72f, 0.96f, 1f));
                }
                else
                {
                    _fltMarketText.text = ModEntry.L("flt_market_all", "市價");
                    SetFilterVisual(_fltMarketBg, _fltMarketText, _fltMarketBar, false, new Color(0.72f, 0.72f, 0.71f, 1f));
                }
            }

            if (_sortBtnText != null)
            {
                SortMode sm = ModEntry.CurrentSortMode;
                if (sm == SortMode.PriceDesc) _sortBtnText.text = ModEntry.L("sort_desc", "價高↓");
                else if (sm == SortMode.PriceAsc) _sortBtnText.text = ModEntry.L("sort_asc", "價低↑");
                else if (sm == SortMode.QuantityDesc) _sortBtnText.text = ModEntry.L("sort_qty", "數量↓");
                else if (sm == SortMode.LowDensity) _sortBtnText.text = ModEntry.L("sort_density", "清空間");
                else _sortBtnText.text = ModEntry.L("sort_src", "來源");
            }

            if (_clearTopPinsBtn != null && _clearTopPinsText != null)
            {
                int pinCnt = ModEntry.TopPinnedCount;
                _clearTopPinsBtn.interactable = pinCnt > 0;
                _clearTopPinsText.text = string.Format(ModEntry.L("btn_clear_top_pins_fmt", "清除置頂商品 ({0})"), pinCnt);
            }
        }

        private static void SetFilterVisual(Image bg, TextMeshProUGUI txt, Image bar, bool active, Color accentColor)
        {
            if (bg != null) bg.color = active ? new Color(0.353f, 0.353f, 0.353f, 0.94f) : new Color(0.302f, 0.302f, 0.302f, 0.88f);
            if (txt != null) txt.color = active ? accentColor : new Color(0.722f, 0.722f, 0.706f, 1f);
            if (bar != null) bar.color = active ? accentColor : new Color(0f, 0f, 0f, 0f);
        }

        private void UpdateBudgetProgressBar(bool visible, long counterVal, long budgetTotal)
        {
            if (_budgetProgressTrack != null)
            {
                if (_budgetProgressTrack.activeSelf != visible) _budgetProgressTrack.SetActive(visible);
            }
            if (!visible || _budgetProgressFill == null) return;

            float ratio = (budgetTotal > 0) ? ((float)counterVal / (float)budgetTotal) : 0f;
            float clamped = Mathf.Clamp01(ratio);
            RectTransform frt = _budgetProgressFill.GetComponent<RectTransform>();
            if (frt != null)
            {
                frt.anchorMax = new Vector2(clamped, 1f);
            }

            if (counterVal > budgetTotal)
            {
                _budgetProgressFill.color = new Color(0.95f, 0.36f, 0.36f, 0.96f);
            }
            else if (ratio >= 0.90f)
            {
                _budgetProgressFill.color = new Color(0.95f, 0.78f, 0.32f, 0.96f);
            }
            else
            {
                _budgetProgressFill.color = new Color(0.29f, 0.78f, 0.35f, 0.95f);
            }
        }

        private void RefreshEmptyWaitingState()
        {
            UpdateToggleVisuals();
            if (_titleText != null)
            {
                _titleText.text = ModEntry.L("panel_title", "買家需求欄") + " · " + ModEntry.L("lbl_waiting_buyer", "等待買家");
            }
            if (_budgetLeftText != null)
            {
                _budgetLeftText.text = ModEntry.L("lbl_budget_none", "預算: --  櫃台: 0₡");
            }
            if (_budgetRightText != null)
            {
                _budgetRightText.text = ModEntry.L("lbl_no_buyer", "目前無買家");
            }
            UpdateBudgetProgressBar(false, 0, 0);
            if (_autoStockBtn != null) _autoStockBtn.interactable = false;
            if (_returnAllBtn != null) _returnAllBtn.interactable = false;

            for (int i = 0; i < _cellPool.Count; i++)
            {
                if (_cellPool[i] != null && _cellPool[i].activeSelf) _cellPool[i].SetActive(false);
            }
            if (_statusText != null)
            {
                _statusText.text = ModEntry.L("status_waiting", "等待買家上門（可按鈴鐺叫下一位）");
            }
            UpdateAdaptiveHeight(false, 0);
            UpdateClientOfferPager(PlayerStore.Instance);
        }

        private void RefreshPanel(PlayerStore store, EmporiumEntry entry, StoreClient client)
        {
            UpdateToggleVisuals();

            string cname = !string.IsNullOrEmpty(client.displayName) ? client.displayName : "";
            if (_titleText != null)
            {
                string baseTitle = ModEntry.L("panel_title", "買家需求欄");
                _titleText.text = string.IsNullOrEmpty(cname) ? baseTitle : (baseTitle + " · " + cname);
            }

            long counterVal = GetCounterTotalValue(entry, client);
            long budgetTotal = client.useClientBudget ? client.GetBudget() : -1;
            long remaining = (budgetTotal >= 0) ? (budgetTotal - counterVal) : -1;
            string varietyHint = client.isRequireVariety ? ModEntry.L("lbl_variety_tag", " [不重複]") : "";

            if (budgetTotal >= 0)
            {
                if (_budgetLeftText != null)
                {
                    _budgetLeftText.text = ModEntry.L("lbl_budget", "預算:") + budgetTotal + "₡  "
                        + ModEntry.L("lbl_on_counter", "櫃台:") + counterVal + "₡";
                }
                if (_budgetRightText != null)
                {
                    string remColor = (remaining < 0) ? "#FF6B6B" : "#7AE59A";
                    _budgetRightText.text = ModEntry.L("lbl_remaining", "剩餘:") + "<color=" + remColor + ">" + remaining + "₡</color>" + varietyHint;
                }
                UpdateBudgetProgressBar(true, counterVal, budgetTotal);
            }
            else
            {
                if (_budgetLeftText != null)
                {
                    _budgetLeftText.text = ModEntry.L("lbl_budget_unlimited", "預算: 無上限") + varietyHint;
                }
                if (_budgetRightText != null)
                {
                    _budgetRightText.text = ModEntry.L("lbl_on_counter", "櫃台:") + counterVal + "₡";
                }
                UpdateBudgetProgressBar(false, counterVal, 0);
            }

            List<DemandItemInfo> items = CollectMatchingItems(store, entry, client, false);
            List<DemandItemGroup> groups = BuildGroupedItems(items);
            SortDemandGroups(groups, ModEntry.CurrentSortMode);

            bool hasReturnableOnCounter = HasReturnableCounterItems(entry, client);
            bool hasOffCounterCandidates = false;
            for (int i = 0; i < items.Count; i++)
            {
                if (!items[i].OnCounter) { hasOffCounterCandidates = true; break; }
            }
            if (_autoStockBtn != null)
            {
                _autoStockBtn.interactable = hasOffCounterCandidates && (budgetTotal < 0 || remaining > 0);
            }
            if (_returnAllBtn != null)
            {
                _returnAllBtn.interactable = hasReturnableOnCounter;
            }

            // Render virtual grid cells
            EnsureCellPoolSize(groups.Count);
            for (int i = 0; i < _cellPool.Count; i++)
            {
                GameObject cell = _cellPool[i];
                if (cell == null) continue;
                if (i < groups.Count)
                {
                    if (!cell.activeSelf) cell.SetActive(true);
                    try { BindCell(cell, groups[i], remaining); } catch { }
                }
                else
                {
                    if (cell.activeSelf) cell.SetActive(false);
                }
            }

            if (_statusText != null)
            {
                if (items.Count == 0)
                {
                    _statusText.text = ModEntry.L("status_empty_short", "無符合庫存");
                    if (_emptyRetryRemaining > 0)
                    {
                        _nextEmptyRetryTime = Time.unscaledTime + (_emptyRetryRemaining == 2 ? 0.35f : 0.9f);
                    }
                }
                else
                {
                    _emptyRetryRemaining = 0;
                    _nextEmptyRetryTime = 0f;
                    _statusText.text = string.Format(
                        ModEntry.L("status_count_short", "共 {0} 件（Ctrl+左鍵置頂 · 中鍵鎖定）"),
                        items.Count);
                }
            }
            UpdateAdaptiveHeight(true, groups.Count);
            UpdateClientOfferPager(store);
        }

        private bool HasReturnableCounterItems(EmporiumEntry entry, StoreClient client)
        {
            if (entry == null || entry.backInvinvElement == null || entry.backInvinvElement.childItems == null)
                return false;
            List<GameItem> list = entry.backInvinvElement.childItems;
            for (int i = 0; i < list.Count; i++)
            {
                GameItem it = list[i];
                if (IsReturnableByCancel(it, client)) return true;
            }
            return false;
        }

        private bool IsReturnableByCancel(GameItem it, StoreClient client)
        {
            if (it == null || !GeneralHelper.IsItemOwned(it)) return false;
            if (it.identifier == SALES_JUG_ID) return false;
            if (_originMap.ContainsKey(it)) return true;
            if (ItemPinHelper.IsPinned(it) || it.IsTag(MOD_LOCK_TAG)) return false;
            return IsItemCountedForBuyer(it, client);
        }

        private static List<DemandItemGroup> BuildGroupedItems(List<DemandItemInfo> sortedItems)
        {
            List<DemandItemGroup> groups = new List<DemandItemGroup>();
            Dictionary<string, DemandItemGroup> map = new Dictionary<string, DemandItemGroup>();
            Dictionary<string, int> productTotals = new Dictionary<string, int>(StringComparer.Ordinal);

            for (int i = 0; i < sortedItems.Count; i++)
            {
                DemandItemInfo it = sortedItems[i];
                if (it.Item == null) continue;

                string itemId = it.Item.identifier ?? "";
                string itemSprite = it.Item.spritePath ?? "";
                int units = (it.Item.unitCount > 0) ? it.Item.unitCount : 1;
                if (itemId.Length > 0)
                {
                    int prevTotal;
                    productTotals[itemId] = (productTotals.TryGetValue(itemId, out prevTotal) ? prevTotal : 0) + units;
                }

                int heat = it.IsStolen ? StolenHelper.GetFoundChance(it.Item) : 0;
                int cLvl = it.IsContraband ? ContrabandHelper.GetContrabandLevelInInt(it.Item) : 0;
                // Include spritePath, SourceLabel, and MarketEventMod so different crop sizes or Showcase/Smuggler items never merge
                string key = (it.OnCounter ? "1|" : "0|")
                    + itemId
                    + "|" + itemSprite
                    + "|" + it.EstimatedPrice
                    + "|" + it.MarketEventMod
                    + "|" + (it.IsStolen ? heat : -1)
                    + "|" + (it.IsContraband ? cLvl : -1)
                    + "|" + (it.IsPinned ? "P" : "N")
                    + "|" + (it.HasFakeLabel ? "F" : "R")
                    + "|" + (it.WillBeExposed ? "X" : "O")
                    + "|" + (it.IsRepRisk ? "D" : "S")
                    + "|" + (it.LabelSignature ?? "")
                    + "|" + (it.SourceLabel ?? "");

                DemandItemGroup grp;
                if (!map.TryGetValue(key, out grp))
                {
                    grp = new DemandItemGroup();
                    grp.ItemId = itemId;
                    grp.SpritePath = itemSprite;
                    grp.TopPinRank = ModEntry.GetTopPinRank(itemId);
                    grp.EstimatedPrice = it.EstimatedPrice;
                    grp.OnCounter = it.OnCounter;
                    grp.IsStolen = it.IsStolen;
                    grp.StolenHeat = heat;
                    grp.IsContraband = it.IsContraband;
                    grp.ContrabandLevel = cLvl;
                    grp.IsPinned = it.IsPinned;
                    grp.IsProtectedPerfume = it.IsProtectedPerfume;
                    grp.HasFakeLabel = it.HasFakeLabel;
                    grp.WillBeExposed = it.WillBeExposed;
                    grp.IsRepRisk = it.IsRepRisk;
                    grp.MarketEventMod = it.MarketEventMod;
                    grp.GridCells = (it.GridCells > 0) ? it.GridCells : 1;
                    grp.LabelSignature = it.LabelSignature;
                    grp.SourceLabel = it.SourceLabel;
                    grp.SourceOrder = it.SourceOrder;
                    map[key] = grp;
                    groups.Add(grp);
                }

                grp.Items.Add(it.Item);
                grp.TotalUnits += units;
            }

            for (int i = 0; i < groups.Count; i++)
            {
                DemandItemGroup g = groups[i];
                int tot;
                g.TotalProductUnits = (!string.IsNullOrEmpty(g.ItemId) && productTotals.TryGetValue(g.ItemId, out tot))
                    ? tot : g.TotalUnits;
            }

            return groups;
        }

        private void EnsureCellPoolSize(int needed)
        {
            for (int i = _cellPool.Count - 1; i >= 0; i--)
            {
                if (_cellPool[i] == null)
                    _cellPool.RemoveAt(i);
            }
            if (_gridContent == null) return;
            while (_cellPool.Count < needed)
            {
                _cellPool.Add(CreateVirtualCell(_gridContent));
            }
        }

        private GameObject CreateVirtualCell(Transform parent)
        {
            GameObject cell = new GameObject("VirtualSlot", typeof(RectTransform), typeof(Image));
            cell.transform.SetParent(parent, false);
            Image bg = cell.GetComponent<Image>();
            bg.sprite = GetSolidSprite();
            bg.color = new Color(0.157f, 0.161f, 0.180f, 1f); // #28292E native storage cell

            Outline ol = cell.AddComponent<Outline>();
            ol.effectColor = new Color(0.106f, 0.110f, 0.125f, 1f);
            ol.effectDistance = new Vector2(1f, -1f);

            // Item icon (clean centered padding like native storage bay)
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(cell.transform, false);
            RectTransform irt = iconObj.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0.10f, 0.22f);
            irt.anchorMax = new Vector2(0.90f, 0.90f);
            irt.offsetMin = Vector2.zero;
            irt.offsetMax = Vector2.zero;
            Image iconImg = iconObj.GetComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            // Subtle dark bottom price strip for crisp contrast even at 30% panel opacity
            GameObject priceBgObj = new GameObject("PriceStrip", typeof(RectTransform), typeof(Image));
            priceBgObj.transform.SetParent(cell.transform, false);
            RectTransform pbgRt = priceBgObj.GetComponent<RectTransform>();
            pbgRt.anchorMin = new Vector2(0f, 0f);
            pbgRt.anchorMax = new Vector2(1f, 0.30f);
            pbgRt.offsetMin = new Vector2(1f, 1f);
            pbgRt.offsetMax = new Vector2(-1f, 0f);
            Image priceBgImg = priceBgObj.GetComponent<Image>();
            priceBgImg.sprite = GetSolidSprite();
            priceBgImg.color = new Color(0.06f, 0.065f, 0.08f, 0.56f);
            priceBgImg.raycastTarget = false;

            // Compact auto-sizing price text at bottom-right
            TextMeshProUGUI priceTxt = CreateTMP(cell.transform, "Price", "", 8.5f, new Color(0.90f, 0.88f, 0.76f, 0.98f), TextAlignmentOptions.BottomRight);
            priceTxt.enableAutoSizing = true;
            priceTxt.fontSizeMin = 6.5f;
            priceTxt.fontSizeMax = 8.5f;
            RectTransform prt = priceTxt.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.22f, 0f);
            prt.anchorMax = new Vector2(1f, 0.32f);
            prt.offsetMin = new Vector2(1f, 1.5f);
            prt.offsetMax = new Vector2(-2.5f, 0f);

            // Market surge/discount badge (bottom-left: ↑ / ↓)
            TextMeshProUGUI mktTxt = CreateTMP(cell.transform, "MarketBadge", "", 8.5f, new Color(0.32f, 0.92f, 0.45f, 1f), TextAlignmentOptions.BottomLeft);
            RectTransform mrt = mktTxt.GetComponent<RectTransform>();
            mrt.anchorMin = new Vector2(0f, 0f);
            mrt.anchorMax = new Vector2(0.30f, 0.34f);
            mrt.offsetMin = new Vector2(2f, 1.5f);
            mrt.offsetMax = Vector2.zero;

            // Stack count (top-right)
            TextMeshProUGUI countTxt = CreateTMP(cell.transform, "Count", "", 8.5f, new Color(0.95f, 0.95f, 0.92f, 1f), TextAlignmentOptions.TopRight);
            RectTransform crt = countTxt.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.45f, 0.65f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = new Vector2(-2.5f, -2f);

            // Subtle counter/pin/risk badge (top-left)
            TextMeshProUGUI badgeTxt = CreateTMP(cell.transform, "Badge", "", 8.5f, new Color(0.48f, 0.86f, 0.60f, 1f), TextAlignmentOptions.TopLeft);
            badgeTxt.enableAutoSizing = true;
            badgeTxt.fontSizeMin = 6.5f;
            badgeTxt.fontSizeMax = 8.5f;
            RectTransform brt = badgeTxt.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0.65f);
            brt.anchorMax = new Vector2(0.62f, 1f);
            brt.offsetMin = new Vector2(2.5f, 0f);
            brt.offsetMax = new Vector2(0f, -2f);

            VirtualSlotHandler handler = cell.AddComponent<VirtualSlotHandler>();
            handler.Controller = this;
            handler.MarqueeSelector = _marqueeSelector;
            handler.BgImage = bg;
            handler.BorderOutline = ol;
            handler.IconImage = iconImg;
            handler.PriceText = priceTxt;
            handler.MarketBadgeText = mktTxt;
            handler.CountText = countTxt;
            handler.BadgeText = badgeTxt;

            return cell;
        }

        private void BindCell(GameObject cell, DemandItemGroup group, long remainingBudget)
        {
            VirtualSlotHandler h = cell.GetComponent<VirtualSlotHandler>();
            if (h == null || group == null || group.PrimaryItem == null) return;
            h.Group = group;
            h.MarqueeSelector = _marqueeSelector;

            bool overBudget = (!group.OnCounter && remainingBudget >= 0 && group.EstimatedPrice > remainingBudget);
            int opPct = ModEntry.UiOpacityPercent;
            int mktSign = (group.MarketEventMod > 0) ? 1 : ((group.MarketEventMod < 0) ? -1 : 0);
            string visSig = (group.PrimaryItem.identifier ?? "")
                + "|" + (group.PrimaryItem.spritePath ?? "")
                + "|" + group.EstimatedPrice
                + "|" + group.TotalUnits
                + "|" + mktSign
                + "|" + (group.OnCounter ? 1 : 0)
                + "|" + (overBudget ? 1 : 0)
                + "|" + (group.IsContraband ? 1 : 0)
                + "|" + (group.IsStolen ? 1 : 0)
                + "|" + (group.WillBeExposed ? 1 : 0)
                + "|" + (group.IsRepRisk ? 1 : 0)
                + "|" + (group.HasFakeLabel ? 1 : 0)
                + "|" + (group.IsPinned ? 1 : 0)
                + "|" + (group.IsTopPinned ? 1 : 0)
                + "|" + opPct;

            if (h.LastVisualSig == visSig)
                return;
            h.LastVisualSig = visSig;

            Sprite sp = ResolveItemSprite(group.PrimaryItem);
            h.IconImage.sprite = (sp != null) ? sp : RenderHandler.unknownSprite;
            h.IconImage.color = Color.white;

            h.PriceText.text = group.EstimatedPrice + "₡";
            h.PriceText.color = overBudget ? new Color(0.94f, 0.44f, 0.44f, 0.98f) : new Color(0.92f, 0.90f, 0.78f, 0.98f);

            if (h.MarketBadgeText != null)
            {
                if (mktSign > 0)
                {
                    h.MarketBadgeText.text = "↑";
                    h.MarketBadgeText.color = new Color(0.32f, 0.92f, 0.46f, 1f);
                }
                else if (mktSign < 0)
                {
                    h.MarketBadgeText.text = "↓";
                    h.MarketBadgeText.color = new Color(0.46f, 0.74f, 0.98f, 1f);
                }
                else
                {
                    h.MarketBadgeText.text = "";
                }
            }

            h.CountText.text = (group.TotalUnits > 1) ? ("x" + group.TotalUnits) : "";

            // Status-tinted cell backgrounds (preserving danger cues even when already placed on counter!)
            float cellAlpha = opPct / 100f;
            bool isDanger = group.WillBeExposed || group.IsRepRisk;
            if (group.OnCounter)
            {
                if (isDanger)
                    h.DefaultBgColor = new Color(0.34f, 0.16f, 0.16f, Mathf.Clamp01(cellAlpha + 0.22f));
                else
                    h.DefaultBgColor = new Color(0.15f, 0.30f, 0.19f, Mathf.Clamp01(cellAlpha + 0.18f));
            }
            else if (group.IsContraband || isDanger)
            {
                h.DefaultBgColor = new Color(0.32f, 0.15f, 0.16f, Mathf.Clamp01(cellAlpha + 0.16f));
            }
            else if (group.IsStolen)
            {
                h.DefaultBgColor = new Color(0.35f, 0.25f, 0.12f, Mathf.Clamp01(cellAlpha + 0.18f));
            }
            else if (group.HasFakeLabel)
            {
                h.DefaultBgColor = new Color(0.24f, 0.18f, 0.31f, Mathf.Clamp01(cellAlpha + 0.12f));
            }
            else if (group.IsTopPinned)
            {
                h.DefaultBgColor = new Color(0.14f, 0.23f, 0.30f, Mathf.Clamp01(cellAlpha + 0.12f));
            }
            else
            {
                h.DefaultBgColor = new Color(0.165f, 0.170f, 0.195f, cellAlpha);
            }

            // Show ★ inside BuyerDemandGrid for locked/protected items, and 頂/▲ for top-pinned commodities
            string star = group.IsPinned ? "★" : "";
            string topMark = group.IsTopPinned ? ModEntry.L("badge_top_pin", "頂") : "";

            if (group.OnCounter)
            {
                string cBadge = ModEntry.L("badge_counter", "櫃");
                if (isDanger)
                {
                    h.DefaultBorderColor = new Color(0.92f, 0.28f, 0.28f, 1f);
                    h.BadgeText.text = cBadge + "!";
                    h.BadgeText.color = new Color(1.00f, 0.34f, 0.34f, 1f);
                }
                else if (group.IsContraband)
                {
                    h.DefaultBorderColor = new Color(0.84f, 0.34f, 0.34f, 1f);
                    h.BadgeText.text = cBadge + topMark + star;
                    h.BadgeText.color = new Color(0.95f, 0.56f, 0.48f, 1f);
                }
                else if (group.IsStolen)
                {
                    h.DefaultBorderColor = new Color(0.84f, 0.62f, 0.24f, 1f);
                    h.BadgeText.text = cBadge + topMark + star;
                    h.BadgeText.color = new Color(0.95f, 0.78f, 0.38f, 1f);
                }
                else if (group.HasFakeLabel)
                {
                    h.DefaultBorderColor = new Color(0.29f, 0.78f, 0.35f, 1f);
                    h.BadgeText.text = cBadge + ModEntry.L("badge_fake", "假");
                    h.BadgeText.color = new Color(0.82f, 0.76f, 0.98f, 1f);
                }
                else
                {
                    h.DefaultBorderColor = new Color(0.29f, 0.78f, 0.35f, 1f);
                    h.BadgeText.text = cBadge + topMark + star;
                    h.BadgeText.color = group.IsTopPinned ? new Color(0.42f, 0.92f, 0.88f, 1f) : new Color(0.35f, 0.86f, 0.42f, 1f);
                }
            }
            else
            {
                if (group.IsContraband)
                {
                    h.DefaultBorderColor = new Color(0.76f, 0.28f, 0.28f, 0.95f);
                }
                else if (group.IsStolen)
                {
                    h.DefaultBorderColor = new Color(0.80f, 0.56f, 0.22f, 0.95f);
                }
                else if (isDanger)
                {
                    h.DefaultBorderColor = new Color(0.76f, 0.28f, 0.28f, 0.90f);
                }
                else if (group.IsTopPinned)
                {
                    h.DefaultBorderColor = new Color(0.30f, 0.76f, 0.92f, 0.96f);
                }
                else
                {
                    h.DefaultBorderColor = new Color(0.11f, 0.115f, 0.13f, 0.95f);
                }

                if (isDanger)
                {
                    h.BadgeText.text = topMark + star + "!";
                    h.BadgeText.color = new Color(0.96f, 0.32f, 0.32f, 1f);
                }
                else if (group.HasFakeLabel)
                {
                    h.BadgeText.text = topMark + star + ModEntry.L("badge_fake", "假");
                    h.BadgeText.color = new Color(0.84f, 0.72f, 0.96f, 1f);
                }
                else if (group.IsTopPinned)
                {
                    h.BadgeText.text = topMark + star;
                    h.BadgeText.color = new Color(0.40f, 0.90f, 1.00f, 1f);
                }
                else if (group.IsPinned)
                {
                    h.BadgeText.text = "★";
                    h.BadgeText.color = new Color(0.98f, 0.86f, 0.36f, 1f);
                }
                else
                {
                    h.BadgeText.text = "";
                }
            }
            h.RefreshVisualState();
        }

        private static bool IsCtrlOrCmdHeld()
        {
            return Input.GetKey(KeyCode.LeftControl)
                || Input.GetKey(KeyCode.RightControl)
                || Input.GetKey(KeyCode.LeftCommand)
                || Input.GetKey(KeyCode.RightCommand);
        }

        private void ToggleTopPinForGroup(DemandItemGroup group)
        {
            if (group == null || group.PrimaryItem == null) return;
            string itemId = !string.IsNullOrEmpty(group.ItemId) ? group.ItemId : group.PrimaryItem.identifier;
            if (string.IsNullOrEmpty(itemId)) return;

            string dispName = itemId;
            try
            {
                string n = group.PrimaryItem.GetDisplayName(false);
                if (!string.IsNullOrEmpty(n)) dispName = n;
            }
            catch { }

            bool nowPinned = ModEntry.ToggleTopPinnedId(itemId);
            UpdateToggleVisuals();
            NotifyUser(nowPinned
                ? string.Format(ModEntry.L("notify_top_pinned", "已置頂「{0}」（固定於最上方不亂動）"), dispName)
                : string.Format(ModEntry.L("notify_top_unpinned", "已取消置頂「{0}」"), dispName));
            _dirty = true;
        }

        public void OnSlotLeftClick(DemandItemGroup group)
        {
            if (_suppressSlotClickFrame == Time.frameCount)
            {
                return;
            }
            if (group == null || group.Items.Count == 0) return;

            HideTooltipSafe();

            if (IsCtrlOrCmdHeld())
            {
                ToggleTopPinForGroup(group);
                return;
            }

            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null || entry.backInvinvElement == null) return;

            bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool altHeld = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            StoreClient client = GetActiveBuyingClient(PlayerStore.Instance);

            // Alt+Left-Click on off-counter stock: batch-fill counter with THIS single commodity up to remaining budget!
            if (!group.OnCounter && altHeld && !shiftHeld)
            {
                FillGroupWithinBudget(group, entry, client);
                return;
            }

            bool moveAll = shiftHeld || (group.OnCounter && altHeld);

            // Prevent sending duplicate variety items or multiple items to single-buy buyers on Shift+Click
            int limit = moveAll ? group.Items.Count : 1;
            if (!group.OnCounter && moveAll && client != null && (client.isRequireVariety || client.isMultiBuyDisabled))
            {
                limit = 1;
            }

            bool hitFull = false;
            for (int i = 0; i < limit; i++)
            {
                GameItem it = group.Items[i];
                if (it == null) continue;
                int reqAmt = moveAll ? ((it.unitCount > 0) ? it.unitCount : 1) : 1;
                if (group.OnCounter)
                {
                    if (!ReturnItemFromCounter(it, entry, reqAmt, true))
                    {
                        hitFull = true;
                        break;
                    }
                }
                else
                {
                    if (!MoveItemToCounter(it, entry, reqAmt, true))
                    {
                        hitFull = true;
                        break;
                    }
                }
            }
            if (hitFull)
            {
                NotifyUser(group.OnCounter
                    ? ModEntry.L("notify_return_fail", "原容器空間不足，無法收回該物品")
                    : ModEntry.L("notify_counter_full", "櫃台空間不足，無法放入該物品"));
            }
            _dirty = true;
        }

        private void FillGroupWithinBudget(DemandItemGroup group, EmporiumEntry entry, StoreClient client)
        {
            if (group == null || group.Items.Count == 0 || entry == null || entry.backInvinvElement == null)
                return;

            bool useBudget = (client != null && client.useClientBudget);
            long budgetLimit = useBudget ? client.GetBudget() : long.MaxValue;
            long currentTotal = GetCounterTotalValue(entry, client);

            if (useBudget && currentTotal >= budgetLimit)
            {
                NotifyUser(ModEntry.L("notify_budget_full", "櫃台金額已達買家預算上限"));
                return;
            }

            if (client != null && client.isMultiBuyDisabled && GetBuyableCounterItemCount(entry, client) > 0)
            {
                return;
            }

            string groupId = !string.IsNullOrEmpty(group.ItemId)
                ? group.ItemId
                : ((group.PrimaryItem != null) ? group.PrimaryItem.identifier : "");

            if (client != null && client.isRequireVariety && !string.IsNullOrEmpty(groupId))
            {
                if (group.PrimaryItem != null && client.IsItemInVarietyList(group.PrimaryItem))
                    return;
                if (entry.backInvinvElement.childItems != null)
                {
                    for (int i = 0; i < entry.backInvinvElement.childItems.Count; i++)
                    {
                        GameItem ci = entry.backInvinvElement.childItems[i];
                        if (ci != null && ci.identifier == groupId && IsItemCountedForBuyer(ci, client))
                            return;
                    }
                }
            }

            int placedUnits = 0;
            bool hitCounterFull = false;
            bool stopBudget = false;

            for (int i = 0; i < group.Items.Count; i++)
            {
                GameItem it = group.Items[i];
                if (it == null || it.parentInventory == entry.backInvinvElement) continue;

                int startUnits = (it.unitCount > 0) ? it.unitCount : 1;
                if (startUnits <= 1 || !useBudget)
                {
                    GameInventory prevInv = it.parentInventory;
                    if (!MoveItemToCounter(it, entry, startUnits, true))
                    {
                        hitCounterFull = true;
                        break;
                    }
                    try { if (PlayerStore.Instance != null) PlayerStore.Instance.RefreshCounterItem(); } catch { }
                    long newTotal = GetCounterTotalValue(entry, client);
                    if (useBudget && newTotal > budgetLimit)
                    {
                        RollbackSinglePlacement(it, prevInv, entry, startUnits);
                        currentTotal = GetCounterTotalValue(entry, client);
                        stopBudget = true;
                        break;
                    }
                    currentTotal = newTotal;
                    placedUnits += startUnits;
                }
                else
                {
                    // Stackable item (unitCount > 1) with active budget cap: move 1 unit at a time up to exact budget
                    GameInventory prevInv = it.parentInventory;
                    for (int u = 0; u < startUnits; u++)
                    {
                        if (useBudget && group.EstimatedPrice > 0 && currentTotal >= budgetLimit)
                        {
                            stopBudget = true;
                            break;
                        }
                        if (!MoveItemToCounter(it, entry, 1, true))
                        {
                            hitCounterFull = true;
                            break;
                        }
                        try { if (PlayerStore.Instance != null) PlayerStore.Instance.RefreshCounterItem(); } catch { }
                        long newTotal = GetCounterTotalValue(entry, client);
                        if (useBudget && newTotal > budgetLimit)
                        {
                            RollbackOneStackedUnitFromCounter(groupId, prevInv, entry);
                            currentTotal = GetCounterTotalValue(entry, client);
                            stopBudget = true;
                            break;
                        }
                        currentTotal = newTotal;
                        placedUnits++;
                    }
                }

                if (stopBudget || hitCounterFull) break;
                if (client != null && (client.isRequireVariety || client.isMultiBuyDisabled)) break;
                if (useBudget && currentTotal >= budgetLimit) break;
            }

            if (placedUnits > 0)
            {
                string dispName = groupId;
                try
                {
                    if (group.PrimaryItem != null)
                    {
                        string n = group.PrimaryItem.GetDisplayName(false);
                        if (!string.IsNullOrEmpty(n)) dispName = n;
                    }
                }
                catch { }
                NotifyUser(string.Format(
                    ModEntry.L("notify_fill_item_done", "已依預算上櫃 {0} 件「{1}」（櫃台總計 {2}₡）"),
                    placedUnits, dispName, currentTotal));
            }
            else if (hitCounterFull)
            {
                NotifyUser(ModEntry.L("notify_counter_full", "櫃台空間不足，無法放入該物品"));
            }
            else
            {
                NotifyUser(ModEntry.L("notify_autostock_none", "預算內沒有合適的商品可上櫃台"));
            }
            _dirty = true;
        }

        private void RollbackSinglePlacement(GameItem item, GameInventory prevInv, EmporiumEntry entry, int count)
        {
            if (item == null || entry == null || item.parentInventory != entry.backInvinvElement) return;
            bool rolledBack = false;
            int rw = (item.unitCount > 0) ? Math.Min(count, item.unitCount) : 1;
            if (prevInv != null)
            {
                int r1 = GraphUtils.TryAcceptAll(prevInv, item, rw);
                rolledBack = (r1 <= 0 || item.parentInventory == prevInv);
            }
            if (!rolledBack && entry.invElement != null)
            {
                int r2 = GraphUtils.TryAcceptAll(entry.invElement, item, rw);
                rolledBack = (r2 <= 0 || item.parentInventory == entry.invElement);
            }
            if (rolledBack && item.parentInventory != entry.backInvinvElement)
                _originMap.Remove(item);
            try { if (PlayerStore.Instance != null) PlayerStore.Instance.RefreshCounterItem(); } catch { }
        }

        private void RollbackOneStackedUnitFromCounter(string itemId, GameInventory prevInv, EmporiumEntry entry)
        {
            if (entry == null || entry.backInvinvElement == null || entry.backInvinvElement.childItems == null) return;
            List<GameItem> list = entry.backInvinvElement.childItems;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                GameItem ci = list[i];
                if (ci == null || !GeneralHelper.IsItemOwned(ci)) continue;
                if (!string.IsNullOrEmpty(itemId) && ci.identifier != itemId) continue;
                RollbackSinglePlacement(ci, prevInv, entry, 1);
                break;
            }
        }

        public void OnSlotRightClick(DemandItemGroup group)
        {
            if (group == null || group.PrimaryItem == null) return;
            HideTooltipSafe();
            if (IsCtrlOrCmdHeld())
            {
                ToggleTopPinForGroup(group);
                return;
            }
            OpenItemContainerWindow(group.PrimaryItem);
        }

        public void OnSlotMiddleClick(DemandItemGroup group)
        {
            if (group == null || group.Items.Count == 0) return;
            HideTooltipSafe();

            bool targetPin = !group.IsPinned;
            int changed = 0;
            for (int i = 0; i < group.Items.Count; i++)
            {
                GameItem it = group.Items[i];
                if (it == null) continue;
                try
                {
                    // Store lock as a lightweight persistent tag so real inventory icons never get vanilla pin stripes
                    it.SetEnableDisableTag(MOD_LOCK_TAG, targetPin);
                    if (!targetPin && ItemPinHelper.IsPinned(it))
                    {
                        ItemPinHelper.SetPinned(it, false);
                    }
                    changed++;
                }
                catch { }
            }

            if (changed > 0)
            {
                NotifyUser(targetPin
                    ? string.Format(ModEntry.L("notify_pinned", "已鎖定 {0} 件物品（自動上貨將略過）"), changed)
                    : string.Format(ModEntry.L("notify_unpinned", "已解除鎖定 {0} 件物品"), changed));
            }
            _dirty = true;
        }

        public void SetMarqueeHighlight(Rect marqueeRectInViewport, bool active)
        {
            for (int i = 0; i < _cellPool.Count; i++)
            {
                GameObject cell = _cellPool[i];
                if (cell == null || !cell.activeSelf) continue;
                VirtualSlotHandler h = cell.GetComponent<VirtualSlotHandler>();
                if (h == null) continue;

                bool hit = active && IsCellOverlappingMarquee(cell.GetComponent<RectTransform>(), marqueeRectInViewport);
                h.SetMarqueeSelected(hit);
            }
        }

        public void OnMarqueeSelectionFinished(Rect marqueeRectInViewport)
        {
            // Suppress only an OnPointerClick fired on the exact same frame as drag release (never leaks to future clicks!)
            _suppressSlotClickFrame = Time.frameCount;
            HideTooltipSafe();

            List<DemandItemGroup> selected = new List<DemandItemGroup>();
            for (int i = 0; i < _cellPool.Count; i++)
            {
                GameObject cell = _cellPool[i];
                if (cell == null || !cell.activeSelf) continue;
                VirtualSlotHandler h = cell.GetComponent<VirtualSlotHandler>();
                if (h == null || h.Group == null) continue;
                h.SetMarqueeSelected(false);

                if (IsCellOverlappingMarquee(cell.GetComponent<RectTransform>(), marqueeRectInViewport))
                {
                    selected.Add(h.Group);
                }
            }

            if (selected.Count == 0)
            {
                return;
            }

            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null || entry.backInvinvElement == null) return;
            StoreClient client = GetActiveBuyingClient(PlayerStore.Instance);

            // If every selected slot is already on the counter, return them all; otherwise send all off-counter ones to counter
            bool allOnCounter = true;
            for (int i = 0; i < selected.Count; i++)
            {
                if (!selected[i].OnCounter) { allOnCounter = false; break; }
            }

            HashSet<string> usedIds = null;
            if (!allOnCounter && client != null && client.isRequireVariety)
            {
                usedIds = new HashSet<string>();
                if (entry.backInvinvElement.childItems != null)
                {
                    for (int i = 0; i < entry.backInvinvElement.childItems.Count; i++)
                    {
                        GameItem ci = entry.backInvinvElement.childItems[i];
                        if (ci != null && !string.IsNullOrEmpty(ci.identifier) && IsItemCountedForBuyer(ci, client))
                            usedIds.Add(ci.identifier);
                    }
                }
            }

            int movedCount = 0;
            bool hitFull = false;
            for (int i = 0; i < selected.Count; i++)
            {
                DemandItemGroup grp = selected[i];
                if (allOnCounter)
                {
                    for (int j = 0; j < grp.Items.Count; j++)
                    {
                        GameItem it = grp.Items[j];
                        if (it == null) continue;
                        int amt = (it.unitCount > 0) ? it.unitCount : 1;
                        if (ReturnItemFromCounter(it, entry, amt, true)) movedCount++;
                        else hitFull = true;
                    }
                }
                else
                {
                    if (grp.OnCounter) continue;
                    bool stopAll = false;
                    for (int j = 0; j < grp.Items.Count; j++)
                    {
                        GameItem it = grp.Items[j];
                        if (it == null) continue;
                        if (client != null && client.isMultiBuyDisabled && (movedCount > 0 || GetBuyableCounterItemCount(entry, client) > 0))
                        {
                            stopAll = true;
                            break;
                        }
                        if (usedIds != null && !string.IsNullOrEmpty(it.identifier) && usedIds.Contains(it.identifier))
                        {
                            continue;
                        }
                        int amt = (it.unitCount > 0) ? it.unitCount : 1;
                        if (!MoveItemToCounter(it, entry, amt, true))
                        {
                            hitFull = true;
                            stopAll = true;
                            break;
                        }
                        movedCount++;
                        if (usedIds != null && !string.IsNullOrEmpty(it.identifier)) usedIds.Add(it.identifier);
                    }
                    if (stopAll) break;
                }
            }

            if (movedCount > 0)
            {
                string msg = allOnCounter
                    ? string.Format(ModEntry.L("notify_returned", "已收回 {0} 件物品"), movedCount)
                    : string.Format(ModEntry.L("notify_batch_moved", "已框選上櫃 {0} 件物品"), movedCount);
                NotifyUser(msg);
            }
            else if (hitFull)
            {
                NotifyUser(allOnCounter
                    ? ModEntry.L("notify_return_fail", "原容器空間不足，無法收回該物品")
                    : ModEntry.L("notify_counter_full", "櫃台空間不足，無法放入該物品"));
            }
            _dirty = true;
        }

        private bool IsCellOverlappingMarquee(RectTransform cellRt, Rect marqueeRectInViewport)
        {
            if (cellRt == null || _gridViewportRt == null) return false;
            Vector3[] corners = new Vector3[4];
            cellRt.GetWorldCorners(corners);
            float minX = float.MaxValue, minY = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 lp = _gridViewportRt.InverseTransformPoint(corners[i]);
                if (lp.x < minX) minX = lp.x;
                if (lp.y < minY) minY = lp.y;
                if (lp.x > maxX) maxX = lp.x;
                if (lp.y > maxY) maxY = lp.y;
            }
            Rect cellRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return cellRect.Overlaps(marqueeRectInViewport);
        }

        public void ShowSlotTooltip(DemandItemGroup group, Component owner)
        {
            if (group == null || group.PrimaryItem == null || TooltipManager._instance == null) return;
            try
            {
                string tip = BuildItemTooltipText(group);
                if (!string.IsNullOrEmpty(tip))
                {
                    TooltipManager._instance.SetAndShowTooltip(tip, owner);
                }
            }
            catch { }
        }

        public void HideTooltipSafe(Component owner)
        {
            _isInternalTooltipHide = true;
            try
            {
                if (TooltipManager._instance != null)
                {
                    if (owner != null) TooltipManager._instance.HideTooltip(owner);
                    else TooltipManager._instance.HideTooltip();
                }
            }
            catch { }
            finally
            {
                _isInternalTooltipHide = false;
            }
        }

        private void HideTooltipSafe()
        {
            HideTooltipSafe(null);
        }

        private string BuildItemTooltipText(DemandItemGroup group)
        {
            GameItem item = group.PrimaryItem;
            string nativeBody = "";

            // Use the item's full native tooltip (includes module effects, purity, gun mods, durability, flavor text, and all mod hooks!)
            try
            {
                TooltipListener tl = item as TooltipListener;
                if (tl != null)
                {
                    RichText nativeRt = tl.GetTooltip();
                    if (nativeRt != null && !string.IsNullOrEmpty(nativeRt.richTextForeground))
                    {
                        nativeBody = nativeRt.richTextForeground;
                    }
                }
            }
            catch { }

            RichTextBuilder b = new RichTextBuilder(ItemTooltipHandler.BASE_TOOLTIP_CHAR_WIDTH);
            if (string.IsNullOrEmpty(nativeBody))
            {
                try
                {
                    string dispName = item.GetDisplayName(true);
                    if (!string.IsNullOrEmpty(dispName))
                    {
                        if (group.Items.Count > 1)
                        {
                            dispName = dispName + " (x" + group.TotalUnits + ")";
                        }
                        b.AddLine(dispName, true, RenderHandler.ColorPalette.White, true, false, false, false,
                            RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);
                    }
                }
                catch { }

                try { GeneralHelper.CreateGeneralItemTooltip(b, item); } catch { }
                try { StolenHelper.CreateStolenItemTooltip(b, item); } catch { }
                try { ItemPinHelper.CreatePinnedTooltip(b, item); } catch { }
                try { CommonTooltipHelper.CreateItemTypeTooltip(b, item); } catch { }
                try { ContrabandHelper.CreateContrabandItemTooltip(b, item); } catch { }
            }

            b.AddEmptyLine(4);
            if (group.IsTopPinned)
            {
                b.AddLine(ModEntry.L("tip_top_pinned_item", "▲ 已置頂商品（固定於最上方不亂動，Ctrl+左鍵取消）"), true, RenderHandler.ColorPalette.Cyan, false, false, false, false,
                    RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);
            }
            if (group.IsPinned)
            {
                string lockLine = group.IsProtectedPerfume
                    ? ModEntry.L("tip_protected_perfume", "★ 功能香水自動保護（自動上貨已略過，可在設定關閉）")
                    : ModEntry.L("tip_locked_item", "★ 已鎖定（自動上貨已略過，中鍵可解除）");
                b.AddLine(lockLine, true, RenderHandler.ColorPalette.Yellow, false, false, false, false,
                    RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);
            }
            if (group.WillBeExposed)
            {
                b.AddLine(ModEntry.L("tip_will_expose", "⚠ 此買家會拆穿虛假標籤／瑕疵（自動上貨已略過）"), true, RenderHandler.ColorPalette.Red, true, false, false, false,
                    RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);
            }
            else if (group.HasFakeLabel)
            {
                b.AddLine(ModEntry.L("tip_safe_fake", "虛假標籤：此買家無法拆穿（自動上貨優先售出）"), true, RenderHandler.ColorPalette.Yellow, false, false, false, false,
                    RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);
            }
            if (group.IsRepRisk)
            {
                b.AddLine(ModEntry.L("tip_rep_risk", "⚠ 毒性過量／藥效不足風險（會扣聲望或索賠，自動上貨已略過）"), true, RenderHandler.ColorPalette.Red, true, false, false, false,
                    RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);
            }
            if (group.MarketEventMod != 0)
            {
                string mktLine = (group.MarketEventMod > 0)
                    ? string.Format(ModEntry.L("tip_market_surge", "市場事件：漲價 +{0}%"), group.MarketEventMod)
                    : string.Format(ModEntry.L("tip_market_disc", "市場事件：降價 {0}%"), group.MarketEventMod);
                b.AddLine(mktLine, true, (group.MarketEventMod > 0) ? RenderHandler.ColorPalette.Green : RenderHandler.ColorPalette.Cyan,
                    false, false, false, false, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);
            }
            b.AddLine(ModEntry.L("tip_source", "來源：") + group.SourceLabel, true, RenderHandler.ColorPalette.Cyan, false, false, false, false,
                RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);

            string priceLine = ModEntry.L("tip_est_price", "預估售價：") + group.EstimatedPrice + "₡";
            if (group.GridCells > 1)
            {
                long perCell = (long)Math.Round((double)group.EstimatedPrice / group.GridCells);
                priceLine = priceLine + string.Format(ModEntry.L("tip_density_suffix", "（{0}格 · {1}₡/格）"), group.GridCells, perCell);
            }
            b.AddLine(priceLine, true, RenderHandler.ColorPalette.Yellow, false, false, false, false,
                RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);

            string hint = group.OnCounter
                ? ModEntry.L("tip_hint_counter", "[左鍵] 收回1件  [Alt/Shift+左鍵] 整組收回  [Ctrl+左鍵] 置頂  [中鍵] 鎖定  [右鍵] 開容器")
                : ModEntry.L("tip_hint_normal", "[左鍵] 上櫃1件  [Alt+左鍵] 依預算上滿  [Shift+左鍵] 整組  [Ctrl+左鍵] 置頂  [中鍵] 鎖定  [右鍵] 開容器");
            b.AddLine(hint, true, RenderHandler.ColorPalette.Green, false, false, false, false,
                RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);

            RichText rt = b.Build(-1);
            string extra = (rt != null) ? rt.richTextForeground : "";
            if (!string.IsNullOrEmpty(nativeBody))
            {
                return string.IsNullOrEmpty(extra) ? nativeBody : (nativeBody + "\n" + extra);
            }
            return extra;
        }

        private bool MoveItemToCounter(GameItem item, EmporiumEntry entry, int requestedAmount, bool suppressNotify)
        {
            if (item == null || entry == null || entry.backInvinvElement == null) return false;
            GameInventory src = item.parentInventory;
            if (src == entry.backInvinvElement) return true;

            int have = (item.unitCount > 0) ? item.unitCount : 1;
            int want = (requestedAmount > 0 && requestedAmount < have) ? requestedAmount : have;
            int rem = GraphUtils.TryAcceptAll(entry.backInvinvElement, item, want);
            bool moved = (rem < want || item.parentInventory == entry.backInvinvElement);
            if (moved && src != null && item.parentInventory == entry.backInvinvElement && !_originMap.ContainsKey(item))
            {
                _originMap[item] = src;
            }
            else if (!moved && !suppressNotify)
            {
                NotifyUser(ModEntry.L("notify_counter_full", "櫃台空間不足，無法放入該物品"));
            }
            return moved;
        }

        private bool ReturnItemFromCounter(GameItem item, EmporiumEntry entry, int requestedAmount, bool suppressNotify)
        {
            if (item == null || entry == null) return false;
            int have = (item.unitCount > 0) ? item.unitCount : 1;
            int want = (requestedAmount > 0 && requestedAmount < have) ? requestedAmount : have;

            GameInventory target = null;
            if (_originMap.TryGetValue(item, out target))
            {
                if (target != null && target != entry.backInvinvElement && !IsInventoryInsideDiscardedTrash(target, entry))
                {
                    int rem = GraphUtils.TryAcceptAll(target, item, want);
                    if (rem < want || item.parentInventory == target)
                    {
                        if (item.parentInventory != entry.backInvinvElement || item.unitCount <= 0)
                            _originMap.Remove(item);
                        return true;
                    }
                }
            }

            if (entry.invElement != null)
            {
                int rem2 = GraphUtils.TryAcceptAll(entry.invElement, item, want);
                if (rem2 < want || item.parentInventory == entry.invElement)
                {
                    if (item.parentInventory != entry.backInvinvElement || item.unitCount <= 0)
                        _originMap.Remove(item);
                    return true;
                }
            }

            if (!suppressNotify)
            {
                NotifyUser(ModEntry.L("notify_return_fail", "原容器空間不足，無法收回該物品"));
            }
            return false;
        }

        private void ReturnAllTrackedFromCounter()
        {
            EmporiumEntry entry = EmporiumEntry.Instance;
            PlayerStore store = PlayerStore.Instance;
            StoreClient client = GetActiveBuyingClient(store);
            if (entry == null || entry.backInvinvElement == null || entry.backInvinvElement.childItems == null) return;

            List<GameItem> onCounter = new List<GameItem>(entry.backInvinvElement.childItems);
            int returned = 0;
            int failed = 0;
            for (int i = 0; i < onCounter.Count; i++)
            {
                GameItem it = onCounter[i];
                if (!IsReturnableByCancel(it, client)) continue;
                int amt = (it.unitCount > 0) ? it.unitCount : 1;
                if (ReturnItemFromCounter(it, entry, amt, true))
                {
                    returned++;
                }
                else
                {
                    failed++;
                }
            }
            if (returned > 0)
            {
                NotifyUser(string.Format(ModEntry.L("notify_returned", "已收回 {0} 件物品"), returned));
            }
            if (failed > 0)
            {
                NotifyUser(ModEntry.L("notify_return_fail", "原容器空間不足，無法收回該物品"));
            }
            _dirty = true;
        }

        private void RunAutoStockByBudget()
        {
            PlayerStore store = PlayerStore.Instance;
            EmporiumEntry entry = EmporiumEntry.Instance;
            StoreClient client = GetActiveBuyingClient(store);
            if (store == null || entry == null || client == null || entry.backInvinvElement == null) return;

            HideTooltipSafe();

            List<DemandItemInfo> candidates = CollectMatchingItems(store, entry, client, true);
            if (candidates.Count == 0)
            {
                NotifyUser(ModEntry.L("notify_no_candidates", "沒有可自動上貨的符合條件商品"));
                return;
            }

            bool useBudget = client.useClientBudget;
            long budgetLimit = useBudget ? client.GetBudget() : long.MaxValue;
            long currentTotal = GetCounterTotalValue(entry, client);

            if (useBudget && currentTotal >= budgetLimit)
            {
                NotifyUser(ModEntry.L("notify_budget_full", "櫃台金額已達買家預算上限"));
                return;
            }

            // Track variety already on counter (only count items this client is buying)
            HashSet<string> usedIds = new HashSet<string>();
            if (entry.backInvinvElement.childItems != null)
            {
                for (int i = 0; i < entry.backInvinvElement.childItems.Count; i++)
                {
                    GameItem ci = entry.backInvinvElement.childItems[i];
                    if (ci == null || string.IsNullOrEmpty(ci.identifier)) continue;
                    if (IsItemCountedForBuyer(ci, client))
                    {
                        usedIds.Add(ci.identifier);
                    }
                }
            }

            // Filter out pinned / already-used variety / over-remaining-budget items
            long remBudgetInitial = useBudget ? (budgetLimit - currentTotal) : long.MaxValue;
            List<DemandItemInfo> pool = new List<DemandItemInfo>();
            for (int i = 0; i < candidates.Count; i++)
            {
                DemandItemInfo c = candidates[i];
                if (c.Item == null || c.OnCounter || c.IsPinned) continue;
                if (c.EstimatedPrice <= 0) continue;
                if (useBudget && c.EstimatedPrice > remBudgetInitial) continue;
                if (client.isRequireVariety && !string.IsNullOrEmpty(c.Item.identifier))
                {
                    if (usedIds.Contains(c.Item.identifier) || client.IsItemInVarietyList(c.Item))
                        continue;
                }
                pool.Add(c);
            }

            if (pool.Count == 0)
            {
                NotifyUser(ModEntry.L("notify_autostock_none", "預算內沒有合適的商品可上櫃台"));
                return;
            }

            bool junkFirst = ModEntry.JunkFirstAutoStock;
            bool topPinFirst = ModEntry.AutoStockTopPinnedFirst && ModEntry.TopPinnedCount > 0;

            // Priority sort: optional top-pinned priority first, then clean normal items -> stolen -> contraband;
            // within same risk tier: safe fake-labeled items FIRST (sell fakes when buyer cannot expose them!);
            // then lowest value-per-cell first if JunkFirst, else highest value first
            pool.Sort(delegate (DemandItemInfo a, DemandItemInfo b)
            {
                if (topPinFirst)
                {
                    int pinA = (a.Item != null) ? ModEntry.GetTopPinRank(a.Item.identifier) : -1;
                    int pinB = (b.Item != null) ? ModEntry.GetTopPinRank(b.Item.identifier) : -1;
                    bool hasA = pinA >= 0;
                    bool hasB = pinB >= 0;
                    if (hasA != hasB) return hasA ? -1 : 1;
                    if (hasA && pinA != pinB) return pinA.CompareTo(pinB);
                }

                int riskA = a.IsContraband ? 2 : (a.IsStolen ? 1 : 0);
                int riskB = b.IsContraband ? 2 : (b.IsStolen ? 1 : 0);
                if (riskA != riskB) return riskA.CompareTo(riskB);

                if (a.HasFakeLabel != b.HasFakeLabel) return a.HasFakeLabel ? -1 : 1;

                if (junkFirst)
                {
                    double densA = (double)a.EstimatedPrice / GetItemGridCells(a.Item);
                    double densB = (double)b.EstimatedPrice / GetItemGridCells(b.Item);
                    int dc = densA.CompareTo(densB);
                    if (dc != 0) return dc;
                    return a.EstimatedPrice.CompareTo(b.EstimatedPrice);
                }

                return b.EstimatedPrice.CompareTo(a.EstimatedPrice);
            });

            // If variety is required, keep the best item per identifier
            if (client.isRequireVariety)
            {
                HashSet<string> seenPoolIds = new HashSet<string>();
                List<DemandItemInfo> dedup = new List<DemandItemInfo>();
                for (int i = 0; i < pool.Count; i++)
                {
                    string id = pool[i].Item.identifier;
                    if (string.IsNullOrEmpty(id) || seenPoolIds.Add(id))
                    {
                        dedup.Add(pool[i]);
                    }
                }
                pool = dedup;
            }

            HashSet<GameItem> attempted = new HashSet<GameItem>();
            int placedCount = 0;

            // Phase 0 (optional): place top-pinned products first in pin order before solving general knapsack
            if (topPinFirst)
            {
                for (int i = 0; i < pool.Count; i++)
                {
                    DemandItemInfo cand = pool[i];
                    if (cand.Item == null || !ModEntry.IsTopPinnedId(cand.Item.identifier)) break;
                    if (client.isMultiBuyDisabled && GetBuyableCounterItemCount(entry, client) > 0) break;
                    if (client.isRequireVariety && !string.IsNullOrEmpty(cand.Item.identifier) && usedIds.Contains(cand.Item.identifier))
                        continue;

                    long rem = useBudget ? (budgetLimit - currentTotal) : long.MaxValue;
                    if (useBudget && cand.EstimatedPrice > rem) continue;

                    attempted.Add(cand.Item);
                    if (TryPlaceWithinBudget(cand, entry, client, useBudget, budgetLimit, ref currentTotal))
                    {
                        placedCount++;
                        if (!string.IsNullOrEmpty(cand.Item.identifier)) usedIds.Add(cand.Item.identifier);
                        if (client.isMultiBuyDisabled || (useBudget && currentTotal >= budgetLimit)) break;
                    }
                }
            }

            // Build remaining pool for Phase 1 knapsack / junk-first planning
            long remForPlan = useBudget ? (budgetLimit - currentTotal) : long.MaxValue;
            List<DemandItemInfo> planPool = pool;
            if (attempted.Count > 0)
            {
                planPool = new List<DemandItemInfo>();
                for (int i = 0; i < pool.Count; i++)
                {
                    DemandItemInfo cand = pool[i];
                    if (cand.Item == null || attempted.Contains(cand.Item)) continue;
                    if (useBudget && cand.EstimatedPrice > remForPlan) continue;
                    if (client.isRequireVariety && !string.IsNullOrEmpty(cand.Item.identifier) && usedIds.Contains(cand.Item.identifier))
                        continue;
                    planPool.Add(cand);
                }
            }

            // Select optimal subset: Junk-First greedy packing, or 0/1 Knapsack DP for max value
            List<DemandItemInfo> plan;
            if (client.isMultiBuyDisabled)
            {
                plan = new List<DemandItemInfo>();
                if (GetBuyableCounterItemCount(entry, client) == 0 && planPool.Count > 0)
                {
                    plan.Add(planPool[0]);
                }
            }
            else if (!useBudget || remForPlan > 0)
            {
                if (junkFirst)
                {
                    plan = new List<DemandItemInfo>();
                    long rem = useBudget ? remForPlan : long.MaxValue;
                    for (int i = 0; i < planPool.Count; i++)
                    {
                        if (!useBudget || planPool[i].EstimatedPrice <= rem)
                        {
                            plan.Add(planPool[i]);
                            if (useBudget) rem -= planPool[i].EstimatedPrice;
                        }
                    }
                }
                else if (useBudget)
                {
                    plan = SolveKnapsackPlan(planPool, remForPlan);
                }
                else
                {
                    plan = new List<DemandItemInfo>(planPool);
                }
            }
            else
            {
                plan = new List<DemandItemInfo>();
            }

            // Phase 1: place knapsack-selected items
            for (int i = 0; i < plan.Count; i++)
            {
                DemandItemInfo cand = plan[i];
                if (cand.Item == null) continue;
                attempted.Add(cand.Item);

                if (TryPlaceWithinBudget(cand, entry, client, useBudget, budgetLimit, ref currentTotal))
                {
                    placedCount++;
                    if (!string.IsNullOrEmpty(cand.Item.identifier)) usedIds.Add(cand.Item.identifier);
                    if (client.isMultiBuyDisabled || (useBudget && currentTotal >= budgetLimit)) break;
                }
            }

            // Phase 2: greedy top-up with any remaining items if actual negotiated prices left extra budget
            if (!client.isMultiBuyDisabled && (!useBudget || currentTotal < budgetLimit))
            {
                for (int i = 0; i < pool.Count; i++)
                {
                    DemandItemInfo cand = pool[i];
                    if (cand.Item == null || attempted.Contains(cand.Item)) continue;
                    if (client.isRequireVariety && !string.IsNullOrEmpty(cand.Item.identifier) && usedIds.Contains(cand.Item.identifier))
                        continue;

                    long rem = useBudget ? (budgetLimit - currentTotal) : long.MaxValue;
                    if (useBudget && cand.EstimatedPrice > rem) continue;

                    if (TryPlaceWithinBudget(cand, entry, client, useBudget, budgetLimit, ref currentTotal))
                    {
                        placedCount++;
                        if (!string.IsNullOrEmpty(cand.Item.identifier)) usedIds.Add(cand.Item.identifier);
                        if (useBudget && currentTotal >= budgetLimit) break;
                    }
                }
            }

            if (placedCount > 0)
            {
                NotifyUser(string.Format(
                    ModEntry.L("notify_autostock_done", "已依預算自動上貨 {0} 件（櫃台總計 {1}₡）"),
                    placedCount, currentTotal));
            }
            else
            {
                NotifyUser(ModEntry.L("notify_autostock_none", "預算內沒有合適的商品可上櫃台"));
            }

            _dirty = true;
        }

        private bool TryPlaceWithinBudget(DemandItemInfo cand, EmporiumEntry entry, StoreClient client, bool useBudget, long budgetLimit, ref long currentTotal)
        {
            GameInventory prevInv = cand.Item.parentInventory;
            int want = (cand.Item.unitCount > 0) ? cand.Item.unitCount : 1;
            if (!MoveItemToCounter(cand.Item, entry, want, true))
            {
                return false;
            }

            // Force counter item features (retail markup, perfume, variety, events) to refresh immediately
            // so GetCounterTotalValue reads the exact final negotiated price before budget rollback check.
            try
            {
                if (PlayerStore.Instance != null) PlayerStore.Instance.RefreshCounterItem();
            }
            catch { }

            long newTotal = GetCounterTotalValue(entry, client);
            if (useBudget && newTotal > budgetLimit)
            {
                bool rolledBack = false;
                if (cand.Item != null && cand.Item.unitCount > 0 && cand.Item.parentInventory == entry.backInvinvElement)
                {
                    int rw = cand.Item.unitCount;
                    if (prevInv != null)
                    {
                        int r1 = GraphUtils.TryAcceptAll(prevInv, cand.Item, rw);
                        rolledBack = (r1 <= 0 || cand.Item.parentInventory == prevInv);
                    }
                    if (!rolledBack && entry.invElement != null)
                    {
                        int r2 = GraphUtils.TryAcceptAll(entry.invElement, cand.Item, rw);
                        rolledBack = (r2 <= 0 || cand.Item.parentInventory == entry.invElement);
                    }
                    if (rolledBack) _originMap.Remove(cand.Item);
                }
                try
                {
                    if (PlayerStore.Instance != null) PlayerStore.Instance.RefreshCounterItem();
                }
                catch { }
                currentTotal = GetCounterTotalValue(entry, client);
                return false;
            }

            currentTotal = newTotal;
            return true;
        }

        private static List<DemandItemInfo> SolveKnapsackPlan(List<DemandItemInfo> pool, long capacity)
        {
            List<DemandItemInfo> selected = new List<DemandItemInfo>();
            if (pool == null || pool.Count == 0 || capacity <= 0) return selected;

            // Exact 0/1 Knapsack DP for reasonable budgets (<= 20000); greedy fallback for huge budgets
            int cap = (capacity > 20000L) ? -1 : (int)capacity;
            if (cap <= 0 || pool.Count > 120)
            {
                long rem = capacity;
                for (int i = 0; i < pool.Count; i++)
                {
                    if (pool[i].EstimatedPrice <= rem)
                    {
                        selected.Add(pool[i]);
                        rem -= pool[i].EstimatedPrice;
                    }
                }
                return selected;
            }

            int n = pool.Count;
            // dp[w] = max score achievable with total price <= w
            // Score prioritizes total value (1000 * price) and slightly penalizes stolen/contraband so clean items win ties
            long[] dp = new long[cap + 1];
            bool[,] take = new bool[n, cap + 1];

            for (int i = 0; i < n; i++)
            {
                int cost = (int)pool[i].EstimatedPrice;
                if (cost <= 0 || cost > cap) continue;
                int riskPenalty = pool[i].IsContraband ? 20 : (pool[i].IsStolen ? 5 : 0);
                int fakeBonus = pool[i].HasFakeLabel ? 15 : 0;
                long score = (long)cost * 1000L + fakeBonus - riskPenalty;

                for (int w = cap; w >= cost; w--)
                {
                    long candScore = dp[w - cost] + score;
                    if (candScore > dp[w])
                    {
                        dp[w] = candScore;
                        take[i, w] = true;
                    }
                }
            }

            int curW = cap;
            for (int i = n - 1; i >= 0 && curW > 0; i--)
            {
                if (take[i, curW])
                {
                    selected.Add(pool[i]);
                    curW -= (int)pool[i].EstimatedPrice;
                }
            }

            selected.Reverse();
            return selected;
        }

        private static int GetBuyableCounterItemCount(EmporiumEntry entry, StoreClient client)
        {
            if (entry == null || entry.backInvinvElement == null || entry.backInvinvElement.childItems == null)
                return 0;
            int count = 0;
            List<GameItem> list = entry.backInvinvElement.childItems;
            for (int i = 0; i < list.Count; i++)
            {
                if (IsItemCountedForBuyer(list[i], client)) count++;
            }
            return count;
        }

        private List<DemandItemInfo> CollectMatchingItems(PlayerStore store, EmporiumEntry entry, StoreClient client, bool forAutoStock)
        {
            List<DemandItemInfo> results = new List<DemandItemInfo>();
            if (store == null || entry == null || client == null) return results;

            List<GameItem> allOwned = store.FindAllItem(true);
            if (allOwned == null || allOwned.Count == 0) return results;

            // Precompute client-only price modifiers & active market events ONCE per scan instead of per item
            int clientExtraPct;
            double clientFinalFactor;
            bool isZeroPriceClient;
            ComputeClientPriceModifiers(client, out clientExtraPct, out clientFinalFactor, out isZeroPriceClient);
            double bargainFactor = ComputeBargainFinalFactor();
            double totalFinalFactor = clientFinalFactor * bargainFactor;
            if (totalFinalFactor <= 0.0001) isZeroPriceClient = true;

            bool retailAccept = false;
            try { retailAccept = store.IsCurrentClientAcceptMarkup(); }
            catch { retailAccept = client.acceptRetailMarkup; }

            IReadOnlyList<StoreEvent> activeEvents = GetActivePricingEvents();
            bool isSecurityClient = IsSecurityClient(client);

            // Per-scan GameInventory classification cache: reduces O(N * 5 BFS) down to O(unique inventories)
            Dictionary<GameInventory, InvClassification> invCache = new Dictionary<GameInventory, InvClassification>();
            HashSet<GameItem> seen = new HashSet<GameItem>();

            for (int i = 0; i < allOwned.Count; i++)
            {
                GameItem item = allOwned[i];
                if (item == null || !seen.Add(item)) continue;
                if (item.identifier == SALES_JUG_ID || IsPermanentTrashStashContainer(item)) continue;
                if (!GeneralHelper.IsItemOwned(item)) continue;

                GameInventory parentInv = item.parentInventory;
                if (parentInv == null) continue;

                bool onCounter = (parentInv == entry.backInvinvElement);
                if (forAutoStock && onCounter) continue;

                InvClassification invInfo;
                if (!onCounter)
                {
                    if (!invCache.TryGetValue(parentInv, out invInfo))
                    {
                        invInfo = ClassifyInventory(item, parentInv, entry, client);
                        invCache[parentInv] = invInfo;
                    }
                    if (invInfo.IsExcluded || invInfo.IsLocked || invInfo.IsInsideSellableContainer) continue;
                    if (invInfo.IsInsideRetailPackage)
                    {
                        bool explicitIdWanted = !string.IsNullOrEmpty(item.identifier)
                            && client.clientBuyingIdList != null
                            && client.clientBuyingIdList.Contains(item.identifier);
                        if (!explicitIdWanted) continue;
                    }
                    if (!item.MayRemove() || parentInv.IsRemoveLocked()) continue;
                    if (invInfo.InShowcase && !ModEntry.IncludeShowcase) continue;
                    if (invInfo.InSmuggler && !ModEntry.IncludeSmuggler) continue;

                    // Never offer to sell an occupied Storage Bay or Machine (e.g. an active Fridge holding beer or a battery)
                    if ((IsStorageBayContainer(item) || IsMachineContainer(item)) && HasAnyChildItems(item)) continue;
                }
                else
                {
                    invInfo = new InvClassification();
                    invInfo.SourceLabel = ModEntry.L("src_counter", "櫃台");
                    invInfo.SourceOrder = 0;
                }

                bool isProtectedPerfume = ModEntry.ProtectDeskPerfumes && IsProtectedPerfume(item);
                bool isPinned = item.IsTag(MOD_LOCK_TAG) || ItemPinHelper.IsPinned(item) || isProtectedPerfume;
                if (forAutoStock && isPinned) continue;

                bool isContraband = IsActiveContraband(item);
                bool isStolen = StolenHelper.IsStolenItem(item);
                if (client.noAcceptingContraband && isContraband) continue;
                if (!onCounter && isSecurityClient && (isContraband || isStolen || ContainsContrabandOrStolenInside(item))) continue;
                if (!onCounter && isContraband && !ModEntry.IncludeContraband) continue;
                if (!onCounter && isStolen && !ModEntry.IncludeStolen) continue;

                int marketMod = GetMarketEventModPercent(item, activeEvents);
                MarketFilterMode marketFlt = ModEntry.CurrentMarketFilter;
                if (!onCounter && marketFlt != MarketFilterMode.All)
                {
                    if (marketFlt == MarketFilterMode.SurgeOnly && marketMod <= 0) continue;
                    if (marketFlt == MarketFilterMode.HideDiscount && marketMod < 0) continue;
                    if (marketFlt == MarketFilterMode.DiscountOnly && marketMod >= 0) continue;
                }

                if (client.isRequireVariety && !onCounter && client.IsItemInVarietyList(item)) continue;

                bool wants = false;
                try
                {
                    // IsClientBuyingThisItem already calls IsClientRefusingItem(item, false) internally
                    wants = client.IsClientBuyingThisItem(item);
                }
                catch { wants = false; }

                if (!wants) continue;

                bool willExpose = false;
                try
                {
                    willExpose = client.CanClientExposeAnyFeatureDeep(item);
                }
                catch { }

                bool isRepRisk = CheckChemicalRepRisk(item, client);

                // Skip items that would be exposed or cause chemical/contraband reputation loss / compensation in Auto-Stock
                if (forAutoStock && (willExpose || isRepRisk)) continue;

                long estPrice = EstimateSellPrice(item, client, onCounter, retailAccept, clientExtraPct, totalFinalFactor, isZeroPriceClient);
                if (estPrice <= 0 && !onCounter && !isZeroPriceClient) continue;

                bool hasFakeLabel;
                string labelSig = GetLabelSignature(item, out hasFakeLabel);

                DemandItemInfo info = new DemandItemInfo();
                info.Item = item;
                info.EstimatedPrice = estPrice;
                info.OnCounter = onCounter;
                info.IsStolen = isStolen;
                info.IsContraband = isContraband;
                info.IsPinned = isPinned;
                info.IsProtectedPerfume = isProtectedPerfume;
                info.HasFakeLabel = hasFakeLabel;
                info.WillBeExposed = willExpose;
                info.IsRepRisk = isRepRisk;
                info.MarketEventMod = marketMod;
                info.LabelSignature = labelSig;
                info.SourceLabel = invInfo.SourceLabel;
                info.SourceOrder = invInfo.SourceOrder;
                info.GridCells = GetItemGridCells(item);
                results.Add(info);
            }

            return results;
        }

        private static bool IsRetailPackageContainer(GameItem container)
        {
            if (container == null) return false;
            if (container.IsTag("PRE_CONTAINER_TAG") || container.IsTag("STORABLE_PACKAGE_TAG"))
                return true;
            string id = container.identifier;
            if (string.IsNullOrEmpty(id)) return false;
            return id.IndexOf("beerCase", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("beer_case", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("water_tablet_container", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("nutrient_tablet_container", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("water_test_container", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("water_test_kit", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("seed_packet", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("pill_bottle", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("cigarette_pack", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("ammo_box", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static InvClassification ClassifyInventory(GameItem sampleItem, GameInventory inv, EmporiumEntry entry, StoreClient client)
        {
            InvClassification c = new InvClassification();
            c.IsExcluded = IsExcludedInventory(sampleItem, inv, entry);
            if (c.IsExcluded) return c;

            c.IsLocked = IsInsideLockedContainer(sampleItem);
            if (c.IsLocked) return c;

            // Do not split intact retail multi-packs / dispenser containers (Beer Case "beerCase", Water Tablet Bottle,
            // Water Test Kit, Seed Packet, Pill Bottle, etc.) — even when Variety (多樣化) already rejected
            // a duplicate outer container! Never treat Storage Bays or Machines (e.g. Fridge, Wine Rack) as outer packages.
            try
            {
                GameItem directContainer = inv.GetParentItem();
                if (directContainer != null
                    && !IsStorageBayContainer(directContainer)
                    && !IsMachineContainer(directContainer)
                    && !ContrabandHelper.IsSmugglerBay(directContainer)
                    && directContainer.parentInventory != null
                    && !GeneralHelper.IsItemLocked(directContainer))
                {
                    if (client != null && (client.IsClientBuyingThisItem(directContainer)
                        || (client.isRequireVariety && client.IsItemInVarietyList(directContainer))))
                    {
                        c.IsInsideSellableContainer = true;
                        return c;
                    }
                    if (IsRetailPackageContainer(directContainer))
                    {
                        c.IsInsideRetailPackage = true;
                        return c;
                    }
                }
            }
            catch { }

            c.InShowcase = IsInShowcase(sampleItem, entry);
            c.InSmuggler = IsInSmugglerOrHidden(sampleItem, entry);

            int srcOrder;
            c.SourceLabel = ResolveSourceLabel(sampleItem, entry, false, c.InShowcase, c.InSmuggler, out srcOrder);
            c.SourceOrder = srcOrder;
            return c;
        }

        private static IReadOnlyList<StoreEvent> GetActivePricingEvents()
        {
            try
            {
                StoreStation ss = StoreStation.Instance;
                if (ss != null && ss.storeEventManager != null)
                {
                    return ss.storeEventManager.GetActiveEventsForPricing();
                }
            }
            catch { }
            return null;
        }

        private static int GetMarketEventModPercent(GameItem item, IReadOnlyList<StoreEvent> activeEvents)
        {
            if (item == null) return 0;
            int total = 0;

            // Match GameItem.GetCurrentValue verbatim: active pricing events live on StoreEventManager
            // (off-counter items do NOT carry stamped FeatureType.Event ItemFeatures until placed on counter!)
            if (activeEvents != null && activeEvents.Count > 0)
            {
                for (int i = 0; i < activeEvents.Count; i++)
                {
                    StoreEvent ev = activeEvents[i];
                    if (ev == null || ev.negociationDatas == null) continue;
                    for (int j = 0; j < ev.negociationDatas.Count; j++)
                    {
                        NegociationData nd = ev.negociationDatas[j];
                        if (nd != null && !string.IsNullOrEmpty(nd.itemType) && item.IsTag(nd.itemType))
                        {
                            total += nd.value;
                        }
                    }
                }
                return total;
            }

            // Fallback: check stamped FeatureType.Event features only (never non-event ValueStage.Market features)
            if (item.itemFeatures != null)
            {
                for (int i = 0; i < item.itemFeatures.Count; i++)
                {
                    ItemFeature f = item.itemFeatures[i];
                    if (f == null || f.isDisabled) continue;
                    if (f.featureType == ItemFeature.FeatureType.Event)
                    {
                        total += f.GetCurrentValueMod();
                    }
                }
            }
            return total;
        }

        internal static bool EvaluateChemicalRiskFlags(
            bool hasPurity,
            bool gradeAccepted,
            bool isEndangermentItem,
            bool clientNoEvidence,
            int intentCode,
            bool isLethal,
            bool isToxic,
            bool isBirthControl,
            bool isSynaprest,
            bool isNarcotic,
            int euphoriaLevel,
            double purity,
            int purityGradeDiff,
            int rawFeedbackLevel,
            bool isContraband,
            bool hasClient,
            bool clientPersonalUse,
            bool clientCanReturn,
            bool clientIsAug,
            string clientFaction)
        {
            if (hasPurity && !gradeAccepted) return true;
            if (isEndangermentItem && !clientNoEvidence) return true;

            // ChemicalFeedbackHelper.ChemicalIntent:
            // 0=NONE, 1=HYDRATION, 2=NUTRITION, 3=NARCOTIC, 4=MEDICAL, 5=POISON, 6=BIRTH_CONTROL, 7=SYNAPREST
            if (intentCode == 0) return false;

            bool canCustomerComplain = !hasClient
                || (clientPersonalUse
                    && clientCanReturn
                    && !clientIsAug
                    && !string.Equals(clientFaction, "FACTION_TOURIST", StringComparison.Ordinal));

            if (canCustomerComplain)
            {
                if (intentCode == 5)
                {
                    // POISON (zyanide_pill, nightmare_dust): lethal = effective, non-lethal = customer complaint
                    if (!isLethal || !isToxic) return true;
                }
                else
                {
                    // Non-poison items: toxic (>=750) or lethal (>=1000) causes overdose rep loss & 2x compensation
                    // (e.g. >=75% pure fanta_pill; whereas lab-pure dream_dust has 0 lethality and only brings repeat buyers!)
                    if (isLethal || isToxic) return true;

                    // Ineffective birth control (<50 contraceptive)
                    if (intentCode == 6 && !isBirthControl) return true;

                    // Ineffective synaprest (<1000 synaprest)
                    if (intentCode == 7 && !isSynaprest) return true;

                    // Weak / bunk narcotic (<1000 euphoria -> euphoriaLevel 0 or 1 causes -3/-4 rep & refund demand)
                    if (intentCode == 3 && euphoriaLevel <= 1) return true;

                    // Weak medical product (<45% purity causes -5 rep loss)
                    if (intentCode == 4 && hasPurity && purity < 45.0) return true;

                    // Unintended contraceptive side-effect contamination on non-birth-control items
                    if (intentCode != 6 && isBirthControl) return true;

                    // Forged inflated chemical purity grade triggers overnight scam complaint (-3/-4 rep) even if unexposed at counter
                    if (hasPurity && purityGradeDiff > 0) return true;
                }
            }

            // SecData.CheckSoldChem: reportable legal items sold to non-BlackMarket / non-Revolution factions
            bool canSecReport = !isContraband
                && (!hasClient
                    || (!string.Equals(clientFaction, "FACTION_BLACK_MARKET", StringComparison.Ordinal)
                        && !string.Equals(clientFaction, "FACTION_REVOLUTION", StringComparison.Ordinal)));
            if (canSecReport)
            {
                int secScore = rawFeedbackLevel;
                if (isNarcotic)
                    secScore -= euphoriaLevel;
                if (secScore > 0)
                    return true;
            }

            return false;
        }

        private static bool CheckChemicalRepRisk(GameItem item, StoreClient client)
        {
            if (item == null) return false;
            try
            {
                bool hasPurity = ChemicalProductHelper.HasChemicalPurity(item);
                bool gradeAccepted = true;
                if (hasPurity && client != null)
                {
                    gradeAccepted = ChemicalProductHelper.WillAcceptNarcotic(item, client.acceptedChemicalProductGrade);
                }

                bool isEndangerment = item.IsTag("ENDANGERMENT_ITEM_TAG");
                bool noEvidence = (client != null) && client.isNoContributeToEvidence;

                if (!isEndangerment && !hasPurity && item.IsTag("LIQUID_CONTAINER_TAG") && WaterHelper.IsEmpty(item))
                    return false;

                int intentCode = (int)ChemicalFeedbackHelper.GetChemicalIntent(item);
                if (intentCode == 0)
                {
                    return EvaluateChemicalRiskFlags(
                        hasPurity, gradeAccepted, isEndangerment, noEvidence,
                        0, false, false, false, false, false, 0, 100.0, 0, 0,
                        false, client != null, true, true, false, null);
                }

                bool isLethal = ChemicalFeedbackHelper.IsLethal(item);
                bool isToxic = isLethal || ChemicalFeedbackHelper.IsToxic(item);
                bool isBirthControl = ChemicalFeedbackHelper.IsBirthControl(item);
                bool isSynaprest = (intentCode == 7) && ChemicalFeedbackHelper.IsSynaprest(item);
                bool isNarcotic = ChemicalFeedbackHelper.IsNarcotic(item);
                int euphoriaLevel = (intentCode == 3 || isNarcotic) ? ChemicalFeedbackHelper.GetEuphoriaLevel(item) : 0;
                double purity = hasPurity ? ChemicalProductHelper.GetPurity(item) : 100.0;
                int purityGradeDiff = hasPurity ? ChemicalFeedbackHelper.GetPurityGradeDifference(item) : 0;
                int rawFeedbackLevel = ChemicalFeedbackHelper.GetItemFeedbackLevel(item);
                bool isContraband = ContrabandHelper.IsContraband(item);

                bool hasClient = (client != null);
                bool personalUse = !hasClient || client.IsPersonalConsumption;
                bool canReturn = !hasClient || client.CanReturn;
                bool isAug = hasClient && client.isAug;
                string faction = hasClient ? client.clientFaction : null;

                return EvaluateChemicalRiskFlags(
                    hasPurity, gradeAccepted, isEndangerment, noEvidence,
                    intentCode, isLethal, isToxic, isBirthControl, isSynaprest, isNarcotic,
                    euphoriaLevel, purity, purityGradeDiff, rawFeedbackLevel, isContraband,
                    hasClient, personalUse, canReturn, isAug, faction);
            }
            catch { }
            return false;
        }

        private static string GetLabelSignature(GameItem item, out bool hasFakeLabel)
        {
            hasFakeLabel = false;
            if (item == null || item.itemFeatures == null || item.itemFeatures.Count == 0)
                return "";

            List<string> parts = null;
            for (int i = 0; i < item.itemFeatures.Count; i++)
            {
                ItemFeature f = item.itemFeatures[i];
                if (f == null || f.isDisabled) continue;

                bool match = true;
                try { match = f.IsFeatureMatch(); } catch { match = true; }
                if (!match) hasFakeLabel = true;

                if (f.useCondition || !match)
                {
                    if (parts == null) parts = new List<string>();
                    string tag = (match ? "R:" : "F:")
                        + f.GetFakeValueModifier() + "/" + f.GetActualValueModifier()
                        + ":" + ((f.fakeCondition != null) ? f.fakeCondition.ToString() : "")
                        + ">" + ((f.realCondition != null) ? f.realCondition.ToString() : "");
                    parts.Add(tag);
                }
            }

            if (parts == null || parts.Count == 0) return "";
            parts.Sort(StringComparer.Ordinal);
            return string.Join(";", parts.ToArray());
        }

        private static int GetItemGridCells(GameItem item)
        {
            if (item == null) return 1;
            try
            {
                Sprite sp = ResolveItemSprite(item);
                if (sp != null && sp.rect.width > 0f && sp.rect.height > 0f)
                {
                    int w = Math.Max(1, (int)Math.Round(sp.rect.width / 16f));
                    int h = Math.Max(1, (int)Math.Round(sp.rect.height / 16f));
                    return w * h;
                }
            }
            catch { }
            return 1;
        }

        private static readonly SortMode[] SORT_CYCLE_ORDER = new SortMode[]
        {
            SortMode.PriceDesc,
            SortMode.PriceAsc,
            SortMode.QuantityDesc,
            SortMode.Source,
            SortMode.LowDensity
        };

        internal static SortMode GetNextSortMode(SortMode current, int delta)
        {
            int len = SORT_CYCLE_ORDER.Length;
            int idx = 0;
            for (int i = 0; i < len; i++)
            {
                if (SORT_CYCLE_ORDER[i] == current)
                {
                    idx = i;
                    break;
                }
            }
            int nextIdx = ((idx + delta) % len + len) % len;
            return SORT_CYCLE_ORDER[nextIdx];
        }

        internal static int GetGroupSortTier(DemandItemGroup g)
        {
            if (g == null) return 4;
            if (g.TopPinRank >= 0)
            {
                // Off-counter stock of top-pinned products stays FIXED at Tier 0 so clicking never shifts the slot!
                return g.OnCounter ? 1 : 0;
            }
            return g.OnCounter ? 2 : 3;
        }

        internal static void SortDemandGroups(List<DemandItemGroup> groups, SortMode mode)
        {
            if (groups == null || groups.Count <= 1) return;
            groups.Sort(delegate (DemandItemGroup a, DemandItemGroup b)
            {
                int tierA = GetGroupSortTier(a);
                int tierB = GetGroupSortTier(b);
                if (tierA != tierB) return tierA.CompareTo(tierB);

                // Tiers 0 & 1: Top-pinned products — locked to pin order & quantity-invariant keys so cells never jump!
                if (tierA <= 1)
                {
                    int rc = a.TopPinRank.CompareTo(b.TopPinRank);
                    if (rc != 0) return rc;

                    int sc = a.SourceOrder.CompareTo(b.SourceOrder);
                    if (sc != 0) return sc;

                    int slc = string.Compare(a.SourceLabel ?? "", b.SourceLabel ?? "", StringComparison.Ordinal);
                    if (slc != 0) return slc;

                    int pc = b.EstimatedPrice.CompareTo(a.EstimatedPrice);
                    if (pc != 0) return pc;

                    int spc = string.Compare(a.SpritePath ?? "", b.SpritePath ?? "", StringComparison.Ordinal);
                    if (spc != 0) return spc;

                    return string.Compare(a.ItemId ?? "", b.ItemId ?? "", StringComparison.Ordinal);
                }

                // Tiers 2 & 3: Normal items — sorted by active SortMode
                if (mode == SortMode.PriceDesc)
                {
                    int c = b.EstimatedPrice.CompareTo(a.EstimatedPrice);
                    if (c != 0) return c;
                }
                else if (mode == SortMode.PriceAsc)
                {
                    int c = a.EstimatedPrice.CompareTo(b.EstimatedPrice);
                    if (c != 0) return c;
                }
                else if (mode == SortMode.QuantityDesc)
                {
                    int c = b.TotalUnits.CompareTo(a.TotalUnits);
                    if (c != 0) return c;
                    int tc = b.TotalProductUnits.CompareTo(a.TotalProductUnits);
                    if (tc != 0) return tc;
                    int p = b.EstimatedPrice.CompareTo(a.EstimatedPrice);
                    if (p != 0) return p;
                }
                else if (mode == SortMode.LowDensity)
                {
                    double da = (double)a.EstimatedPrice / (a.GridCells > 0 ? a.GridCells : 1);
                    double db = (double)b.EstimatedPrice / (b.GridCells > 0 ? b.GridCells : 1);
                    int c = da.CompareTo(db);
                    if (c != 0) return c;
                    int p = a.EstimatedPrice.CompareTo(a.EstimatedPrice);
                    if (p != 0) return p;
                }
                else
                {
                    int c = a.SourceOrder.CompareTo(b.SourceOrder);
                    if (c != 0) return c;
                    int slc = string.Compare(a.SourceLabel ?? "", b.SourceLabel ?? "", StringComparison.Ordinal);
                    if (slc != 0) return slc;
                    int p = b.EstimatedPrice.CompareTo(a.EstimatedPrice);
                    if (p != 0) return p;
                }

                int idc = string.Compare(a.ItemId ?? "", b.ItemId ?? "", StringComparison.Ordinal);
                if (idc != 0) return idc;
                int sp2 = string.Compare(a.SpritePath ?? "", b.SpritePath ?? "", StringComparison.Ordinal);
                if (sp2 != 0) return sp2;
                return string.Compare(a.SourceLabel ?? "", b.SourceLabel ?? "", StringComparison.Ordinal);
            });
        }

        private static void ComputeClientPriceModifiers(StoreClient client, out int extraMarketPct, out double finalFactor, out bool isZeroPriceClient)
        {
            extraMarketPct = 0;
            finalFactor = 1.0;
            isZeroPriceClient = false;
            if (client == null) return;

            try
            {
                // Perfume influence is an enum code (1 = NeuroActive +15%, 2 = Pheromone +25%), NOT a raw percentage!
                if (client.perfumeInfluence == 1)
                {
                    ItemFeature pf = ItemFeatureList.NeuroActivePerfumeSelling();
                    if (pf != null) extraMarketPct += pf.GetCurrentValueMod();
                }
                else if (client.perfumeInfluence == 2)
                {
                    ItemFeature pf = ItemFeatureList.PheromonePerfumeSelling();
                    if (pf != null) extraMarketPct += pf.GetCurrentValueMod();
                }

                // Addiction sell penalty (OnAddedToWeightedArea)
                try
                {
                    PlayerStore ps = PlayerStore.Instance;
                    if (HealthData.HasAnyAddiction() && ps != null && ps.healthData != null && ps.healthData.GetTotalAddictionPenalty() != 0)
                    {
                        ItemFeature ap = ItemFeatureList.AddictionSellPenalty();
                        if (ap != null) extraMarketPct += ap.GetCurrentValueMod();
                    }
                }
                catch { }

                // Awful Negotiator starting perk sell penalty (OnAddedToWeightedArea)
                try
                {
                    if (StartingPerk.IsAwfulNegotiator())
                    {
                        ItemFeature an = ItemFeatureList.AwfulNegotiatorSellPenalty();
                        if (an != null) extraMarketPct += an.GetCurrentValueMod();
                    }
                }
                catch { }

                // Upper Level Tips perk (Pourboire +15%)
                try
                {
                    if (client.clientFaction == "FACTION_UPPER_LEVEL" && StoreReputation.IsPerkUnlocked("UL_TIPS"))
                    {
                        ItemFeature tip = ItemFeatureList.Pourboire();
                        if (tip != null) extraMarketPct += tip.GetCurrentValueMod();
                    }
                }
                catch { }

                // TouristTax (+15%) stamped by StoreClient.SetTourist() (InitTourist adds "TOURIST" tag & FACTION_TOURIST)
                bool isTourist = false;
                try { isTourist = client.IsTag("TOURIST") || client.clientFaction == "FACTION_TOURIST"; } catch { }
                if (isTourist)
                {
                    try
                    {
                        ItemFeature tax = ItemFeatureList.TouristTax();
                        if (tax != null) extraMarketPct += tax.GetCurrentValueMod();
                    }
                    catch { }
                }

                // Client special buying features (stage-aware: Market adds, Final multiplies; detect zero-price donations!)
                if (client.clientItemFeatureBuying != null && ItemFeatureList.SpecialFeature != null)
                {
                    for (int i = 0; i < client.clientItemFeatureBuying.Count; i++)
                    {
                        string fid = client.clientItemFeatureBuying[i];
                        if (string.IsNullOrEmpty(fid)) continue;
                        if (fid == "bribeDonation") isZeroPriceClient = true;
                        Func<ItemFeature> factory;
                        if (ItemFeatureList.SpecialFeature.TryGetValue(fid, out factory) && factory != null)
                        {
                            ItemFeature feat = factory();
                            if (feat != null)
                            {
                                int mod = feat.GetCurrentValueMod();
                                if (mod <= -999) isZeroPriceClient = true;
                                ItemFeature.ValueStage stage = feat.GetValueStage();
                                if (stage == ItemFeature.ValueStage.Final)
                                {
                                    finalFactor *= Math.Max(0.0, 1.0 + mod / 100.0);
                                }
                                else
                                {
                                    extraMarketPct += mod;
                                }
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private static bool HasFeatureCategory(GameItem item, string category)
        {
            if (item == null || item.itemFeatures == null || string.IsNullOrEmpty(category)) return false;
            for (int i = 0; i < item.itemFeatures.Count; i++)
            {
                ItemFeature f = item.itemFeatures[i];
                if (f != null && !f.isDisabled && string.Equals(f.category, category, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private static int GetItemCounterExtraMarketMod(GameItem item)
        {
            if (item == null) return 0;
            int extra = 0;
            try
            {
                // ContrabandHelper.ApplyContrabandFeature stamps Market markup on counter placement
                if (item.IsTag("CONTRABAND_ITEM_TAG") && !HasFeatureCategory(item, "contrabandMarkUp"))
                {
                    TagState ts = item.GetTagReadonly("CONTRABAND_LEVEL");
                    string lvl = (ts != null) ? ts.GetString() : null;
                    ItemFeature cf = null;
                    if (lvl == "CONTRABAND_LEVEL_LOW") cf = ItemFeatureList.ContrabandLowMarkUp();
                    else if (lvl == "CONTRABAND_LEVEL_MID") cf = ItemFeatureList.ContrabandMidMarkUp();
                    else if (lvl == "CONTRABAND_LEVEL_HIGH") cf = ItemFeatureList.ContrabandHighMarkUp();
                    else if (lvl == "CONTRABAND_LEVEL_CRITICAL") cf = ItemFeatureList.ContrabandCriticalMarkUp();
                    if (cf != null) extra += cf.GetCurrentValueMod();
                }

                // PermitHelper.ApplyRestrictedFeature stamps Market markup on counter placement
                if (!HasFeatureCategory(item, "restritedMarkUp"))
                {
                    ItemFeature rf = null;
                    if (item.IsGameItemType("RESTRICTED_1")) rf = ItemFeatureList.RestrictedLowMarkUp();
                    else if (item.IsGameItemType("RESTRICTED_2")) rf = ItemFeatureList.RestrictedMidMarkUp();
                    else if (item.IsGameItemType("RESTRICTED_3")) rf = ItemFeatureList.RestrictedHighMarkUp();
                    if (rf != null) extra += rf.GetCurrentValueMod();
                }
            }
            catch { }
            return extra;
        }

        private static long EstimateSellPrice(GameItem item, StoreClient client, bool onCounter, bool acceptRetailMarkup, int clientExtraMarketPct, double finalFactor, bool isZeroPriceClient)
        {
            if (item == null) return 0;
            try
            {
                if (onCounter)
                {
                    return item.GetNegociatedValue();
                }

                if (isZeroPriceClient)
                {
                    return 0;
                }

                int totalMarketMod = clientExtraMarketPct + GetItemCounterExtraMarketMod(item);
                long val = item.GetCurrentValue(acceptRetailMarkup, true, true, acceptRetailMarkup, totalMarketMod);

                // Off-counter containers (e.g. Beer Case full of Red Beer) do not yet have client counter features
                // stamped on them, so GameItem.GetInheritableClientMarketMod() returns 0 inside GetCurrentChildValue.
                // Propagate clientExtraMarketPct & child counter markups to unlocked child items before finalFactor!
                if (item.contentWindow != null && !item.IsTag("IGNORE_CHILD_VALUE") && !LockHelper.IsCurrentlyLocked(item))
                {
                    List<GameItem> children = item.FindAllChildItems();
                    if (children != null && children.Count > 0)
                    {
                        for (int i = 0; i < children.Count; i++)
                        {
                            GameItem child = children[i];
                            if (child == null || child == item || child.IsTag("ITEM_BEHIND_LOCK_TAG")) continue;
                            int childExtra = clientExtraMarketPct + GetItemCounterExtraMarketMod(child);
                            if (childExtra != 0)
                            {
                                long cWith = child.GetCurrentValue(acceptRetailMarkup, false, true, acceptRetailMarkup, childExtra);
                                long cBase = child.GetCurrentValue(acceptRetailMarkup, false, true, acceptRetailMarkup, 0);
                                val += (cWith - cBase);
                            }
                        }
                    }
                }

                if (Math.Abs(finalFactor - 1.0) > 0.0001)
                {
                    val = (long)Math.Round(val * finalFactor);
                }
                return val > 0 ? val : 0;
            }
            catch
            {
                return 0;
            }
        }

        private static bool IsItemCountedForBuyer(GameItem item, StoreClient client)
        {
            if (item == null || client == null) return false;
            if (item.identifier == SALES_JUG_ID) return false;
            if (!GeneralHelper.IsItemOwned(item)) return false;
            if (ItemPinHelper.IsPinned(item)) return false;
            if (client.noAcceptingContraband && IsActiveContraband(item)) return false;
            try
            {
                if (client.IsClientRefusingItem(item, false)) return false;
                if (!client.IsClientBuyingThisItem(item)) return false;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static long GetCounterTotalValue(EmporiumEntry entry, StoreClient client)
        {
            try
            {
                NegociationUIManager neg = NegociationUIManager.Instance;
                if (neg != null)
                {
                    return neg.GetMultiSellValue();
                }
            }
            catch { }

            if (entry == null || entry.backInvinvElement == null || entry.backInvinvElement.childItems == null)
                return 0;

            long total = 0;
            List<GameItem> list = entry.backInvinvElement.childItems;
            for (int i = 0; i < list.Count; i++)
            {
                GameItem it = list[i];
                if (!IsItemCountedForBuyer(it, client)) continue;
                try { total += it.GetNegociatedValue(); } catch { }
            }
            return total;
        }

        private static readonly List<GraphNodeStorage> _sharedPanelStorages = new List<GraphNodeStorage>(8);

        private static bool TryGetMachineryPanelRole(GameItem parentItem, GameInventory inv, out string role)
        {
            role = null;
            if (parentItem == null || inv == null || parentItem.contentWindow == null) return false;
            MachineryPanelRow row = parentItem.contentWindow.childElement as MachineryPanelRow;
            if (row == null || row.Panels == null) return false;

            IReadOnlyList<MachineryPanel> panels = row.Panels;
            for (int i = 0; i < panels.Count; i++)
            {
                MachineryPanel p = panels[i];
                if (p == null) continue;
                _sharedPanelStorages.Clear();
                p.CollectStorage(_sharedPanelStorages);
                for (int j = 0; j < _sharedPanelStorages.Count; j++)
                {
                    if (_sharedPanelStorages[j] == inv)
                    {
                        _sharedPanelStorages.Clear();
                        role = p.role ?? "";
                        return true;
                    }
                }
            }
            _sharedPanelStorages.Clear();
            return false;
        }

        internal static bool IsExcludedMachineryPanelRole(string role)
        {
            if (string.IsNullOrEmpty(role)) return false;
            string r = role.ToLowerInvariant();
            // Exclude installed modules, power/note sockets, and queued processing inputs / live pens,
            // while preserving sellable storage & output zones ("chill", "freeze", "wine", "output", "storage", "distillate", "butcher").
            return r == "module"
                || r == "modules"
                || r == "power"
                || r == "note"
                || r == "input"
                || r == "input_disk"
                || r == "ingredients"
                || r == "seed"
                || r == "filters"
                || r == "chip"
                || r == "bottles"
                || r == "yeast"
                || r == "batteries"
                || r == "dispenser"
                || r == "tank"
                || r == "cage"
                || r == "plate";
        }

        internal static bool IsPermanentTrashStashId(string itemId)
        {
            return itemId == "smuggler_bay_mod";
        }

        internal static bool IsPermanentTrashStashContainer(GameItem gi)
        {
            return gi != null && IsPermanentTrashStashId(gi.identifier);
        }

        internal static GameInventory GetLiveTrashcanGrid(EmporiumEntry entry)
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

        internal static bool IsInventoryInsideDiscardedTrash(GameInventory inv, EmporiumEntry entry)
        {
            if (inv == null || entry == null) return true;

            GameInventory liveTrash = GetLiveTrashcanGrid(entry);
            if (inv == entry.trashInvElement) return true;
            if (liveTrash != null && inv == liveTrash) return true;
            if (entry.trashcanInvElement != null && inv == entry.trashcanInvElement) return true;

            // BFS upward across GraphNodeWindow.parentItems, GameInventory.parent, and GraphNodeStorage.parents.
            // Stop expanding upward past smuggler_bay_mod (which permanently lives inside the Trashcan via
            // PlayerStore.IsNeverCleared), so merchandise inside smuggler_bay_mod is treated as active Smuggler
            // stash rather than discarded trash, while normal boxes/items thrown into the Trashcan remain excluded.
            Queue<GraphNodeStorage> queue = new Queue<GraphNodeStorage>();
            HashSet<GraphNodeStorage> visited = new HashSet<GraphNodeStorage>();
            queue.Enqueue(inv);
            visited.Add(inv);

            int guard = 0;
            while (queue.Count > 0 && guard < 64)
            {
                guard++;
                GraphNodeStorage node = queue.Dequeue();
                if (node == null) continue;

                if (node == entry.trashInvElement) return true;
                if (liveTrash != null && node == liveTrash) return true;
                if (entry.trashcanInvElement != null && node == entry.trashcanInvElement) return true;
                if (entry.trashcan != null && node == entry.trashcan) return true;

                GameItem gi = node as GameItem;
                if (gi != null && IsPermanentTrashStashContainer(gi))
                {
                    // Shielded inside permanent upgraded Smuggler's Bay; do not walk further into Trashcan
                    continue;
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

                if (node.parents != null)
                {
                    for (int i = 0; i < node.parents.Count; i++)
                    {
                        GraphNodeStorage p = node.parents[i];
                        if (p != null && visited.Add(p)) queue.Enqueue(p);
                    }
                }
            }

            return false;
        }

        private static bool IsExcludedInventory(GameItem item, GameInventory inv, EmporiumEntry entry)
        {
            if (inv == null || entry == null) return true;

            if (inv == entry.frontInvinvElement) return true;
            if (inv == entry.drainInvElement || inv == entry.docInvElement) return true;
            if (inv == entry.vendingMachineElement || inv == entry.vendingFountainElement) return true;
            if (inv == entry.afterhourInventory || inv == entry.responseInventory || inv == entry.responseInventoryClosable) return true;
            if (inv == entry.hirelingInv) return true;

            // Exclude discarded trashcan contents at any depth (resolving live trashcan.contentWindow.child
            // against clobbered trashcanInvElement, while exempting permanent smuggler_bay_mod interiors)
            if (IsInventoryInsideDiscardedTrash(inv, entry)) return true;
            if (entry.frontInvinvElement != null && (item != null ? GraphUtils.FindParentEquals(item, entry.frontInvinvElement) : GraphUtils.FindParentEquals(inv, entry.frontInvinvElement)))
                return true;

            // Exclude single-slot machine sockets (batteries, filters, fuel, seeds, inputs)
            if (inv is GameSlotInventory) return true;

            // Check exact MachineryPanel.role first!
            // MachineHelper.IsModuleBay(inv) naively checks GetBodyStorage(parent, 1) == inv, which false-positives on:
            //   - Fridge Chill Zone ("chill" at index 1, after "power" at index 0) -> hid Beer Cases & drinks in Fridge!
            //   - Bottle Printer / Box Dispenser / Meat Culture / Vacuum Robot ("output"/"storage" at index 1)
            //   - Expanded multi-tab Storage Bays (Tab 2 at index 1)
            try
            {
                GameItem parentMachine = inv.GetParentItem();
                if (parentMachine != null && !IsStorageBayContainer(parentMachine))
                {
                    string panelRole;
                    if (TryGetMachineryPanelRole(parentMachine, inv, out panelRole))
                    {
                        if (IsExcludedMachineryPanelRole(panelRole))
                        {
                            return true;
                        }
                    }
                    else if ((parentMachine.IsTag(MachineryHelper.MACHINERY_TAG) || parentMachine.IsTag(MachineHelper.STANDARD_MACHINE_TAG))
                        && !parentMachine.IsTag("FRIDGE_TAG")
                        && MachineHelper.IsModuleBay(inv))
                    {
                        return true;
                    }
                }
            }
            catch { }

            string invId = inv.identifier;
            if (!string.IsNullOrEmpty(invId))
            {
                string low = invId.ToLowerInvariant();
                if (low.IndexOf("input", StringComparison.Ordinal) >= 0
                    || low.IndexOf("battery", StringComparison.Ordinal) >= 0
                    || low.IndexOf("fuel", StringComparison.Ordinal) >= 0
                    || low.IndexOf("filter", StringComparison.Ordinal) >= 0
                    || low.IndexOf("seed", StringComparison.Ordinal) >= 0
                    || low.IndexOf("trash", StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsProtectedPerfume(GameItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.identifier)) return false;
            string id = item.identifier;
            return id == "pheromone_perfume"
                || id == "self_refilling_neuroactive_perfume"
                || id == "neuroactive_perfume";
        }

        private static bool IsStorageBayContainer(GameItem gi)
        {
            if (gi == null) return false;
            if (gi.IsGameItemType("STORAGE") || gi.IsTag("SYSTEM_TAG")) return true;
            if (string.IsNullOrEmpty(gi.identifier)) return false;
            string id = gi.identifier.ToLowerInvariant();
            return id.IndexOf("storage_bay", StringComparison.Ordinal) >= 0
                || id.IndexOf("smuggler_bay", StringComparison.Ordinal) >= 0
                || id.IndexOf("hypertech_bay", StringComparison.Ordinal) >= 0
                || id.IndexOf("machine_bay", StringComparison.Ordinal) >= 0
                || id.IndexOf("mini_storage", StringComparison.Ordinal) >= 0
                || id.IndexOf("multi_storage", StringComparison.Ordinal) >= 0;
        }

        private static bool IsMachineContainer(GameItem gi)
        {
            if (gi == null) return false;
            return gi.IsGameItemType("MACHINE")
                || gi.IsTag(MachineryHelper.MACHINERY_TAG)
                || gi.IsTag(MachineHelper.STANDARD_MACHINE_TAG)
                || gi.IsTag("FRIDGE_TAG");
        }

        private static bool HasAnyChildItems(GameItem item)
        {
            if (item == null || item.contentWindow == null) return false;
            try
            {
                List<GameItem> children = item.FindAllChildItems();
                if (children != null)
                {
                    for (int i = 0; i < children.Count; i++)
                    {
                        GameItem child = children[i];
                        if (child != null && child != item) return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static List<GameItem> FindAncestorContainers(GameItem item)
        {
            List<GameItem> containers = new List<GameItem>();
            if (item == null || item.parentInventory == null) return containers;

            Queue<GraphNodeStorage> queue = new Queue<GraphNodeStorage>();
            HashSet<GraphNodeStorage> visited = new HashSet<GraphNodeStorage>();
            visited.Add(item);
            queue.Enqueue(item.parentInventory);
            visited.Add(item.parentInventory);

            int guard = 0;
            while (queue.Count > 0 && guard < 64)
            {
                guard++;
                GraphNodeStorage node = queue.Dequeue();
                if (node == null) continue;

                GameItem gi = node as GameItem;
                if (gi != null && gi != item)
                {
                    containers.Add(gi);
                }

                // Walk GraphNodeWindow.parentItems (connects Furnace / Bay inventories to their owning GameItem)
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

                if (node.parents != null)
                {
                    for (int i = 0; i < node.parents.Count; i++)
                    {
                        GraphNodeStorage p = node.parents[i];
                        if (p != null && visited.Add(p)) queue.Enqueue(p);
                    }
                }
            }

            return containers;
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

        private static bool IsStealUiEmbeddedContainer(GameItem container)
        {
            if (container == null || container.contentWindow == null) return false;
            GameSlotInventory slotInv = container.parentInventory as GameSlotInventory;
            return slotInv != null && slotInv.stealUI && !IsOwnerGameplayLocked(container);
        }

        private static bool IsInsideLockedContainer(GameItem item)
        {
            if (item == null || IsOwnerGameplayLocked(item)) return true;
            List<GameItem> ancestors = FindAncestorContainers(item);
            for (int i = 0; i < ancestors.Count; i++)
            {
                GameItem anc = ancestors[i];
                if (IsOwnerGameplayLocked(anc) || IsWindowLockedForGameplay(anc.contentWindow))
                    return true;
            }
            return false;
        }

        private static bool IsInShowcase(GameItem item, EmporiumEntry entry)
        {
            if (item == null || entry == null || entry.showcaseElement == null) return false;
            return item.parentInventory == entry.showcaseElement || GraphUtils.FindParentEquals(item, entry.showcaseElement);
        }

        private static bool IsInSmugglerOrHidden(GameItem item, EmporiumEntry entry)
        {
            if (item == null || entry == null) return false;
            if (entry.hiddenElement != null && (item.parentInventory == entry.hiddenElement || GraphUtils.FindParentEquals(item, entry.hiddenElement)))
                return true;

            List<GameItem> ancestors = FindAncestorContainers(item);
            for (int i = 0; i < ancestors.Count; i++)
            {
                GameItem gi = ancestors[i];
                if (ContrabandHelper.IsSmugglerBay(gi)) return true;
                if (!string.IsNullOrEmpty(gi.identifier) && gi.identifier.IndexOf("smuggler_bay", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                if (gi.IsTag("ITEM_HIDDEN_TAG") && gi.IsTag("CONTAINER_TAG"))
                    return true;
            }
            return false;
        }

        private static bool IsSecurityClient(StoreClient client)
        {
            if (client == null) return false;
            try
            {
                if (client.isSecurity) return true;
                if (client.IsFaction(StoreClient.FACTION_SECURITY)) return true;
                if (client.clientFaction == StoreClient.FACTION_SECURITY) return true;
                if (client.IsTag("SECURITY")) return true;
                string cid = client.identifier;
                if (!string.IsNullOrEmpty(cid))
                {
                    if (cid.IndexOf("security", StringComparison.OrdinalIgnoreCase) >= 0
                        || cid.IndexOf("officer", StringComparison.OrdinalIgnoreCase) >= 0
                        || cid.IndexOf("officier", StringComparison.OrdinalIgnoreCase) >= 0
                        || cid.IndexOf("secRequisition", StringComparison.OrdinalIgnoreCase) >= 0
                        || cid.IndexOf("secSurplus", StringComparison.OrdinalIgnoreCase) >= 0
                        || cid.IndexOf("secLeader", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static bool ContainsContrabandOrStolenInside(GameItem item)
        {
            if (item == null || item.contentWindow == null || IsOwnerGameplayLocked(item) || IsWindowLockedForGameplay(item.contentWindow))
                return false;
            try
            {
                List<GameItem> inner = GraphUtils.FindAllChildrenType<GameItem>(
                    item,
                    null,
                    delegate (GameItem node)
                    {
                        return node != null && !IsOwnerGameplayLocked(node) && !IsWindowLockedForGameplay(node.contentWindow);
                    });
                if (inner != null)
                {
                    for (int i = 0; i < inner.Count; i++)
                    {
                        GameItem child = inner[i];
                        if (child != null && child != item && !IsOwnerGameplayLocked(child) && (IsActiveContraband(child) || StolenHelper.IsStolenItem(child)))
                            return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static bool IsActiveContraband(GameItem item)
        {
            if (item == null) return false;
            if (ContrabandHelper.IsContraband(item)) return true;
            if (item.IsTag("CONTRABAND_ITEM_TAG")) return true;
            if (item.HaveType("CONTRABAND") || item.HaveType("RESTRICTED_1") || item.HaveType("RESTRICTED_2") || item.HaveType("RESTRICTED_3"))
                return true;
            int lvl = ContrabandHelper.GetContrabandLevelInInt(item);
            return lvl > 0;
        }

        private static string ResolveSourceLabel(GameItem item, EmporiumEntry entry, bool onCounter, bool inShowcase, bool inSmuggler, out int order)
        {
            if (onCounter)
            {
                order = 0;
                return ModEntry.L("src_counter", "後櫃台");
            }
            if (inShowcase)
            {
                order = 4;
                return ModEntry.L("src_showcase", "展示櫃");
            }
            if (inSmuggler)
            {
                order = 5;
                return ModEntry.L("src_smuggler", "暗格");
            }
            if (item.parentInventory == entry.invElement)
            {
                order = 1;
                return ModEntry.L("src_desk", "桌面物品欄");
            }

            List<GameItem> ancestors = FindAncestorContainers(item);
            if (ancestors.Count > 0)
            {
                order = 2;
                string directName = ancestors[0].GetDisplayName(true);
                if (ancestors.Count > 1)
                {
                    string outerName = ancestors[1].GetDisplayName(true);
                    if (!string.IsNullOrEmpty(outerName) && !string.IsNullOrEmpty(directName) && outerName != directName)
                    {
                        return outerName + " > " + directName;
                    }
                }
                return string.IsNullOrEmpty(directName) ? ModEntry.L("src_container", "容器") : directName;
            }

            order = 3;
            return ModEntry.L("src_store", "店內庫存");
        }

        private static void OpenItemContainerWindow(GameItem item)
        {
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (item == null || entry == null) return;

            GameInventory inv = item.parentInventory;
            if (inv == null) return;

            // Docked store panels (initial warehouse, back counter, showcase, hidden) are fixed windows (canMove=false).
            // Never call parameterless PixelWindow.Show() on them — Show() resets anchoredPosition to DockAnchorOffset() (top-left)!
            if (inv == entry.invElement)
            {
                NotifyUser(ModEntry.L("notify_in_desk", "此物品就在初始桌面物品欄中"));
                return;
            }
            if (inv == entry.backInvinvElement)
            {
                NotifyUser(ModEntry.L("notify_in_counter", "此物品目前就在後櫃台上"));
                return;
            }
            if (inv == entry.showcaseElement)
            {
                NotifyUser(ModEntry.L("notify_in_showcase", "此物品目前就在展示櫃中"));
                return;
            }
            if (inv == entry.hiddenElement)
            {
                NotifyUser(ModEntry.L("notify_in_hidden", "此物品目前就在海報暗格中"));
                return;
            }

            // BFS through GraphNodeWindow.parentItems & GraphNodeStorage.parents (works for Furnaces inside Machine Bays!)
            List<GameItem> ancestors = FindAncestorContainers(item);
            for (int i = 0; i < ancestors.Count; i++)
            {
                GameItem container = ancestors[i];
                if (container != null && container.contentWindow != null)
                {
                    // Skip stealUI-embedded pouches (e.g. Modular Backpack pouches whose contentWindow is inline-embedded
                    // and pw.isLocked == true) so right-click opens the enclosing floating Modular Backpack window cleanly!
                    if (IsStealUiEmbeddedContainer(container))
                        continue;

                    SelectContainerTabForItem(container, item);
                    PixelWindow win = container.contentWindow;
                    if (win.IsVisible())
                    {
                        // Already open: ONLY bring to front! Calling Show() again resets anchoredPosition to top-left.
                        win.ToFront(false);
                    }
                    else
                    {
                        try
                        {
                            string title = container.GetDisplayName(false);
                            if (!string.IsNullOrEmpty(title)) win.SetTitle(title);
                        }
                        catch { }
                        win.Show(new Vector2(Input.mousePosition.x, Input.mousePosition.y), Vector2.zero, false);
                        try { container.RestoreContentWindowPosition(); } catch { }
                        win.ToFront(false);
                    }
                    return;
                }
            }
        }

        private static void SelectContainerTabForItem(GameItem container, GameItem item)
        {
            if (container == null || item == null || container.contentWindow == null) return;
            try
            {
                MachineryPanelRow row = container.contentWindow.childElement as MachineryPanelRow;
                if (row == null || row.Panels == null) return;

                IReadOnlyList<MachineryPanel> panels = row.Panels;
                for (int p = 0; p < panels.Count; p++)
                {
                    MachineryPanel panel = panels[p];
                    if (panel == null) continue;
                    MachineryTabs tabs = panel.content as MachineryTabs;
                    if (tabs == null) continue;

                    int count = tabs.count;
                    for (int t = 0; t < count; t++)
                    {
                        PixelElement page = tabs.GetPage(t);
                        GameGridInventory grid = page as GameGridInventory;
                        if (grid == null)
                        {
                            MachineryIntake intake = page as MachineryIntake;
                            if (intake != null) grid = intake.content as GameGridInventory;
                        }
                        if (grid != null && (item.parentInventory == grid || GraphUtils.FindParentEquals(item, grid)))
                        {
                            if (tabs.selected != t)
                            {
                                tabs.Select(t, false);
                            }
                            return;
                        }
                    }
                }
            }
            catch { }
        }

        private static readonly Dictionary<string, Sprite> _itemSpriteCache = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        private static Sprite ResolveItemSprite(GameItem item)
        {
            if (item == null) return null;
            try
            {
                string atlas = item.spriteAtlasPath ?? "";
                string spName = item.spritePath ?? "";
                string cacheKey = (item.useSpriteFromMod ? "M|" : "V|") + atlas + "|" + spName;
                Sprite cached;
                if (_itemSpriteCache.TryGetValue(cacheKey, out cached) && cached != null && cached.texture != null)
                {
                    return cached;
                }

                if (item.useSpriteFromMod)
                {
                    List<LoadedMod> mods = ModLoader.Mods;
                    if (mods != null)
                    {
                        for (int i = 0; i < mods.Count; i++)
                        {
                            LoadedMod m = mods[i];
                            if (m != null && m.Manifest != null && m.Manifest.ID == atlas && m.Sprites != null)
                            {
                                Sprite s;
                                if (m.Sprites.TryGetValue(spName, out s) && s != null)
                                {
                                    _itemSpriteCache[cacheKey] = s;
                                    return s;
                                }
                                break;
                            }
                        }
                    }
                    return RenderHandler.unknownSprite;
                }

                if (!string.IsNullOrEmpty(atlas) && !string.IsNullOrEmpty(spName))
                {
                    Sprite s = RenderHandler.TryLoadFromAtlas(atlas, spName);
                    if (s != null)
                    {
                        _itemSpriteCache[cacheKey] = s;
                        return s;
                    }
                }
            }
            catch { }
            return RenderHandler.unknownSprite;
        }

        private static void NotifyUser(string msg)
        {
            try
            {
                if (StoreUIManager.Instance != null && !string.IsNullOrEmpty(msg))
                {
                    StoreUIManager.Instance.Notify(msg, "default");
                }
            }
            catch { }
        }
    }

    internal class WheelOnlyScrollRect : ScrollRect
    {
        public override void OnBeginDrag(PointerEventData eventData) { }
        public override void OnDrag(PointerEventData eventData) { }
        public override void OnEndDrag(PointerEventData eventData) { }
    }

    internal class GridMarqueeSelector : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public BuyerDemandGridController Controller;
        public RectTransform ViewportRt;
        public RectTransform MarqueeRt;

        private bool _dragging;
        private Vector2 _startLocal;

        private void OnDisable()
        {
            if (_dragging)
            {
                _dragging = false;
                if (MarqueeRt != null) MarqueeRt.gameObject.SetActive(false);
                if (Controller != null) Controller.SetMarqueeHighlight(new Rect(), false);
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData == null || eventData.button != PointerEventData.InputButton.Left) return;
            if (ViewportRt == null || MarqueeRt == null) return;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(ViewportRt, eventData.position, eventData.pressEventCamera, out _startLocal))
            {
                _dragging = true;
                MarqueeRt.gameObject.SetActive(true);
                UpdateMarqueeRect(_startLocal);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging || eventData == null || ViewportRt == null || MarqueeRt == null) return;
            Vector2 curLocal;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(ViewportRt, eventData.position, eventData.pressEventCamera, out curLocal))
            {
                Rect r = UpdateMarqueeRect(curLocal);
                if (Controller != null)
                {
                    Controller.SetMarqueeHighlight(r, true);
                }
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            _dragging = false;
            if (MarqueeRt != null) MarqueeRt.gameObject.SetActive(false);

            Vector2 endLocal = _startLocal;
            if (eventData != null && ViewportRt != null)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(ViewportRt, eventData.position, eventData.pressEventCamera, out endLocal);
            }

            Rect finalRect = MakeRect(_startLocal, endLocal);
            if (Controller != null)
            {
                if (finalRect.width >= 6f || finalRect.height >= 6f)
                {
                    Controller.OnMarqueeSelectionFinished(finalRect);
                }
                else
                {
                    Controller.SetMarqueeHighlight(finalRect, false);
                }
            }
        }

        private Rect UpdateMarqueeRect(Vector2 curLocal)
        {
            Rect r = MakeRect(_startLocal, curLocal);
            MarqueeRt.anchorMin = new Vector2(0.5f, 0.5f);
            MarqueeRt.anchorMax = new Vector2(0.5f, 0.5f);
            MarqueeRt.pivot = new Vector2(0.5f, 0.5f);
            MarqueeRt.anchoredPosition = r.center;
            MarqueeRt.sizeDelta = r.size;
            return r;
        }

        private static Rect MakeRect(Vector2 a, Vector2 b)
        {
            return Rect.MinMaxRect(
                Mathf.Min(a.x, b.x),
                Mathf.Min(a.y, b.y),
                Mathf.Max(a.x, b.x),
                Mathf.Max(a.y, b.y));
        }
    }

    internal class VirtualSlotHandler : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public BuyerDemandGridController Controller;
        public GridMarqueeSelector MarqueeSelector;
        public DemandItemGroup Group;
        public Image BgImage;
        public Outline BorderOutline;
        public Image IconImage;
        public TextMeshProUGUI PriceText;
        public TextMeshProUGUI MarketBadgeText;
        public TextMeshProUGUI CountText;
        public TextMeshProUGUI BadgeText;
        public Color DefaultBgColor;
        public Color DefaultBorderColor;
        public string LastVisualSig;

        private bool _isHovered;
        private bool _isMarqueeSelected;

        public void RefreshVisualState()
        {
            if (BgImage != null)
            {
                if (_isMarqueeSelected)
                {
                    BgImage.color = new Color(0.32f, 0.38f, 0.30f, 0.96f);
                }
                else if (_isHovered)
                {
                    BgImage.color = new Color(
                        Mathf.Clamp01(DefaultBgColor.r + 0.11f),
                        Mathf.Clamp01(DefaultBgColor.g + 0.11f),
                        Mathf.Clamp01(DefaultBgColor.b + 0.11f),
                        Mathf.Clamp01(DefaultBgColor.a + 0.16f));
                }
                else
                {
                    BgImage.color = DefaultBgColor;
                }
            }
            if (BorderOutline != null)
            {
                if (_isMarqueeSelected)
                {
                    BorderOutline.effectColor = new Color(0.86f, 0.90f, 0.76f, 1f);
                }
                else if (_isHovered)
                {
                    BorderOutline.effectColor = new Color(0.82f, 0.84f, 0.78f, 0.98f);
                }
                else
                {
                    BorderOutline.effectColor = DefaultBorderColor;
                }
            }
        }

        public void SetMarqueeSelected(bool selected)
        {
            _isMarqueeSelected = selected;
            RefreshVisualState();
        }

        private void OnDisable()
        {
            _isHovered = false;
            _isMarqueeSelected = false;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (MarqueeSelector != null) MarqueeSelector.OnBeginDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (MarqueeSelector != null) MarqueeSelector.OnDrag(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (MarqueeSelector != null) MarqueeSelector.OnEndDrag(eventData);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (Controller == null || eventData == null) return;
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                Controller.OnSlotLeftClick(Group);
            }
            else if (eventData.button == PointerEventData.InputButton.Right)
            {
                Controller.OnSlotRightClick(Group);
            }
            else if (eventData.button == PointerEventData.InputButton.Middle)
            {
                Controller.OnSlotMiddleClick(Group);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
            RefreshVisualState();
            if (Controller != null)
            {
                Controller.ShowSlotTooltip(Group, this);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            RefreshVisualState();
            if (Controller != null)
            {
                Controller.HideTooltipSafe(this);
            }
        }
    }

    internal class SimpleHoverTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public BuyerDemandGridController Controller;
        public Func<string> GetText;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Controller != null && GetText != null)
            {
                Controller.ShowSimpleTooltip(GetText(), this);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (Controller != null)
            {
                Controller.HideTooltipSafe(this);
            }
        }
    }

    internal class PanelHoverTracker : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public void OnPointerEnter(PointerEventData eventData)
        {
            BuyerDemandGridController.SetPointerOverPanel(true);
            try
            {
                if (OverlayHandler.current != null) OverlayHandler.current.HideTooltip();
            }
            catch { }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            BuyerDemandGridController.SetPointerOverPanel(false);
        }

        private void OnDisable()
        {
            BuyerDemandGridController.SetPointerOverPanel(false);
        }
    }

    internal class PanelDragHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public RectTransform TargetRect;
        public Action ClampAction;
        public Action<Vector2> OnDragFinished;
        public Action OnDoubleClick;

        private Vector2 _startPointerLocal;
        private Vector2 _startAnchoredPos;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button == PointerEventData.InputButton.Left && eventData.clickCount == 2)
            {
                if (OnDoubleClick != null) OnDoubleClick();
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (TargetRect == null || TargetRect.parent == null) return;
            RectTransform parentRt = TargetRect.parent as RectTransform;
            if (parentRt == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, eventData.position, eventData.pressEventCamera, out _startPointerLocal);
            _startAnchoredPos = TargetRect.anchoredPosition;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (TargetRect == null || TargetRect.parent == null) return;
            RectTransform parentRt = TargetRect.parent as RectTransform;
            if (parentRt == null) return;
            Vector2 curLocal;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, eventData.position, eventData.pressEventCamera, out curLocal))
            {
                TargetRect.anchoredPosition = _startAnchoredPos + (curLocal - _startPointerLocal);
                if (ClampAction != null) ClampAction();
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (ClampAction != null) ClampAction();
            if (TargetRect != null && OnDragFinished != null)
            {
                OnDragFinished(TargetRect.anchoredPosition);
            }
        }
    }
}
