using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RejectFenceLamp
{
    public class ModEntry : IMod
    {
        public const string MOD_ID = "reject_fence_lamp";

        public const string ID_FOOD_THIEF = "foodThief";
        public const string ID_PETTY_THIEF = "pettyThief";
        public const string ID_THIEF = "thief";

        private static Harmony _harmony;
        private static ModConfig _config;
        private static ConfigEntry<bool> _enabledEntry;
        private static ConfigEntry<bool> _rejectFoodThiefEntry;
        private static ConfigEntry<bool> _rejectPettyThiefEntry;
        private static ConfigEntry<bool> _rejectThiefEntry;
        private static ConfigEntry<int> _offsetXEntry;
        private static ConfigEntry<int> _offsetYEntry;

        private static bool _rejectFoodThief;
        private static bool _rejectPettyThief;
        private static bool _rejectThief;

        private static Sprite _housingSprite;
        private static Sprite _tooltipBgSprite;
        private static readonly Dictionary<string, Sprite> _bulbSprites = new Dictionary<string, Sprite>();
        private static RejectLampDockController _dock;

        public static bool Enabled { get { return _enabledEntry == null || _enabledEntry.Value; } }
        public static int OffsetX { get { return _offsetXEntry != null ? _offsetXEntry.Value : 0; } }
        public static int OffsetY { get { return _offsetYEntry != null ? _offsetYEntry.Value : 0; } }

        private static void LoadSavedLampStates()
        {
            _rejectFoodThief = PlayerPrefs.GetInt("rfl_reject_" + ID_FOOD_THIEF, 0) != 0;
            _rejectPettyThief = PlayerPrefs.GetInt("rfl_reject_" + ID_PETTY_THIEF, 0) != 0;
            _rejectThief = PlayerPrefs.GetInt("rfl_reject_" + ID_THIEF, 0) != 0;
        }

        private static void SaveLampState(string id, bool value)
        {
            PlayerPrefs.SetInt("rfl_reject_" + id, value ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void Init(ModManifest modManifest)
        {
            LoadSavedLampStates();
            ModConfig cfg = ModHelper.GetConfig(modManifest.ID);
            _config = cfg;
            if (cfg != null)
            {
                string sec = "Reject Fence Lamp";
                _enabledEntry = cfg.Define("enabled", true, sec,
                    delegate { return L("cfg_enabled", "啟用櫥窗拒絕銷贓暗燈"); },
                    delegate { return L("cfg_enabled_desc", "在櫥窗正下方顯示三盞拒絕暗號燈，用來拒絕不想接待的銷贓人類型。"); }, false);
                _rejectFoodThiefEntry = cfg.Define("reject_food_thief", false, sec,
                    delegate { return L("cfg_reject_food", "拒絕 1 號銷贓人（食物竊賊 / foodThief）"); },
                    delegate { return L("cfg_reject_food_desc", "點亮 1 號紅燈暗號，拒絕食物竊賊進店。"); }, false);
                _rejectPettyThiefEntry = cfg.Define("reject_petty_thief", false, sec,
                    delegate { return L("cfg_reject_petty", "拒絕 2 號銷贓人（慣竊 / pettyThief）"); },
                    delegate { return L("cfg_reject_petty_desc", "點亮 2 號紅燈暗號，拒絕慣竊進店。"); }, false);
                _rejectThiefEntry = cfg.Define("reject_thief", false, sec,
                    delegate { return L("cfg_reject_thief", "拒絕 3 號銷贓人（職業大盜 / thief）"); },
                    delegate { return L("cfg_reject_thief_desc", "點亮 3 號紅燈暗號，拒絕職業大盜進店。"); }, false);
                _offsetXEntry = cfg.Define("offset_x", 0, sec,
                    delegate { return L("cfg_offset_x", "暗燈水平位置微調（X）"); }, -400, 400,
                    delegate { return L("cfg_offset_x_desc", "調整櫥窗下方拒絕暗燈列的水平偏移像素。"); }, false);
                _offsetYEntry = cfg.Define("offset_y", 0, sec,
                    delegate { return L("cfg_offset_y", "暗燈垂直位置微調（Y）"); }, -400, 400,
                    delegate { return L("cfg_offset_y_desc", "調整櫥窗下方拒絕暗燈列的垂直偏移像素。"); }, false);

                // One-time migration from legacy PlayerPrefs state into ModConfig so both UIs share one source of truth
                if (PlayerPrefs.GetInt("rfl_migrated_cfg_v1", 0) == 0)
                {
                    bool changed = false;
                    if (_rejectFoodThief && _rejectFoodThiefEntry != null && !_rejectFoodThiefEntry.Value)
                    {
                        _rejectFoodThiefEntry.Set(true);
                        changed = true;
                    }
                    if (_rejectPettyThief && _rejectPettyThiefEntry != null && !_rejectPettyThiefEntry.Value)
                    {
                        _rejectPettyThiefEntry.Set(true);
                        changed = true;
                    }
                    if (_rejectThief && _rejectThiefEntry != null && !_rejectThiefEntry.Value)
                    {
                        _rejectThiefEntry.Set(true);
                        changed = true;
                    }
                    if (changed)
                    {
                        try { cfg.Save(); } catch { }
                    }
                    PlayerPrefs.SetInt("rfl_migrated_cfg_v1", 1);
                    PlayerPrefs.Save();
                }
            }
        }

        private static TMP_FontAsset _registeredFallbackFont;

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
            return null;
        }

        public void OnEnable()
        {
            EnsureChineseFontFallback();
            if (_harmony == null)
            {
                _harmony = new Harmony(MOD_ID);
                _harmony.PatchAll(typeof(ModEntry).Assembly);
            }
        }

        public void OnDisable()
        {
            RemoveChineseFontFallback();
            if (_harmony != null)
            {
                _harmony.UnpatchAll(MOD_ID);
                _harmony = null;
            }
            if (_dock != null)
            {
                _dock.DestroyCanvas();
                _dock = null;
            }
        }

        public static bool IsTargetRejected(string clientId)
        {
            if (!Enabled || string.IsNullOrEmpty(clientId)) return false;
            if (clientId == ID_FOOD_THIEF) return _rejectFoodThiefEntry != null ? _rejectFoodThiefEntry.Value : _rejectFoodThief;
            if (clientId == ID_PETTY_THIEF) return _rejectPettyThiefEntry != null ? _rejectPettyThiefEntry.Value : _rejectPettyThief;
            if (clientId == ID_THIEF) return _rejectThiefEntry != null ? _rejectThiefEntry.Value : _rejectThief;
            return false;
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

        public static string GetTargetDisplayName(string clientId)
        {
            try
            {
                string n = StoreClientListDict.GetClientDisplayName(clientId);
                if (!string.IsNullOrEmpty(n)) return n;
            }
            catch
            {
            }
            if (clientId == ID_FOOD_THIEF) return "食物竊賊";
            if (clientId == ID_PETTY_THIEF) return "慣竊";
            if (clientId == ID_THIEF) return "職業大盜";
            return clientId;
        }

        public static void ToggleTargetRejected(string clientId)
        {
            if (!Enabled || string.IsNullOrEmpty(clientId)) return;

            bool newState = !IsTargetRejected(clientId);
            if (clientId == ID_FOOD_THIEF)
            {
                _rejectFoodThief = newState;
                if (_rejectFoodThiefEntry != null) _rejectFoodThiefEntry.Set(newState);
                SaveLampState(ID_FOOD_THIEF, newState);
            }
            else if (clientId == ID_PETTY_THIEF)
            {
                _rejectPettyThief = newState;
                if (_rejectPettyThiefEntry != null) _rejectPettyThiefEntry.Set(newState);
                SaveLampState(ID_PETTY_THIEF, newState);
            }
            else if (clientId == ID_THIEF)
            {
                _rejectThief = newState;
                if (_rejectThiefEntry != null) _rejectThiefEntry.Set(newState);
                SaveLampState(ID_THIEF, newState);
            }
            else
            {
                return;
            }

            if (_config != null)
            {
                try { _config.Save(); } catch { }
            }

            try
            {
                AudioManager audio = AudioManager.Instance;
                if (audio != null) audio.Play2("click_vintage");
            }
            catch
            {
            }

            if (newState)
            {
                PurgeQueuedClient(clientId);
            }

            try
            {
                string displayName = GetTargetDisplayName(clientId);
                string key = newState ? "notify_reject_on" : "notify_reject_off";
                string template = L(key, newState ? "已點亮拒絕暗號：不再接待「{0}」" : "已關閉拒絕暗號：恢復接待「{0}」");
                if (!string.IsNullOrEmpty(template))
                {
                    string msg = template.Replace("{0}", displayName);
                    StoreUIManager ui = StoreUIManager.Instance;
                    if (ui != null) ui.Notify(msg, "default");
                }
            }
            catch
            {
            }

            if (_dock != null)
            {
                _dock.ForceRefresh();
            }
        }

        public static void PurgeQueuedClient(string clientId)
        {
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store == null || store.storeClientManager == null || store.storeClientManager.clientStack == null) return;
                store.storeClientManager.clientStack.RemoveAll(delegate (StoreClient c)
                {
                    return c != null && c.identifier == clientId;
                });
            }
            catch
            {
            }
        }

        // Riveted industrial steel wall switchbox matching the showcase's rusted purple-gray frame
        public static Sprite GetHousingSprite()
        {
            if (_housingSprite != null) return _housingSprite;
            const int w = 52;
            const int h = 22;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color outline = new Color(0.11f, 0.09f, 0.13f, 1f);
            Color highlight = new Color(0.42f, 0.36f, 0.43f, 1f);
            Color body = new Color(0.29f, 0.25f, 0.31f, 1f);
            Color rust = new Color(0.45f, 0.26f, 0.20f, 1f);
            Color recess = new Color(0.14f, 0.13f, 0.17f, 1f);
            Color shadow = new Color(0.18f, 0.15f, 0.20f, 1f);
            Color bolt = new Color(0.55f, 0.50f, 0.54f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // Top conduit mounting ears (y == h-1 or h-2)
                    if (y >= h - 2)
                    {
                        bool inPipe = (x >= 23 && x <= 28);
                        if (inPipe)
                        {
                            tex.SetPixel(x, y, (x == 23 || x == 28) ? outline : ((x == 24) ? highlight : body));
                        }
                        else
                        {
                            tex.SetPixel(x, y, clear);
                        }
                        continue;
                    }

                    // Main box y: 0..h-3 (20px tall)
                    if (x == 0 || x == w - 1 || y == 0 || y == h - 3)
                    {
                        tex.SetPixel(x, y, outline);
                    }
                    else if (y == h - 4 || x == 1)
                    {
                        tex.SetPixel(x, y, (x > 3 && x < 11 && y == h - 4) ? rust : highlight);
                    }
                    else if (y == 1 || x == w - 2)
                    {
                        tex.SetPixel(x, y, (x > 36 && x < 45 && y == 1) ? rust : shadow);
                    }
                    else if (x >= 4 && x <= w - 5 && y >= 3 && y <= h - 6)
                    {
                        tex.SetPixel(x, y, recess);
                    }
                    else
                    {
                        tex.SetPixel(x, y, body);
                    }
                }
            }

            // 4 corner rivets
            tex.SetPixel(2, h - 5, bolt);
            tex.SetPixel(w - 3, h - 5, bolt);
            tex.SetPixel(2, 2, bolt);
            tex.SetPixel(w - 3, 2, bolt);

            tex.Apply(false, false);
            _housingSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return _housingSprite;
        }

        // Diegetic pixel-art glass signal bulb inside a recessed metal bezel
        // - Allow state: soft warm color indicator bulb (amber / violet / cyan)
        // - Reject state: glowing crimson warning bulb with crisp dark-red forbidden 'X' filament
        public static Sprite GetBulbSprite(string key, Color color, bool isRejecting)
        {
            string cacheKey = key + (isRejecting ? "_rej" : "_ok");
            Sprite cached;
            if (_bulbSprites.TryGetValue(cacheKey, out cached) && cached != null) return cached;

            const int s = 16;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color bezelOuter = new Color(0.10f, 0.09f, 0.12f, 1f);
            Color bezelRim = new Color(0.36f, 0.34f, 0.40f, 1f);
            Color darkCore = new Color(color.r * 0.35f, color.g * 0.35f, color.b * 0.35f, 1f);
            Color midCore = new Color(color.r * 0.72f, color.g * 0.72f, color.b * 0.72f, 1f);
            Color brightCore = new Color(Mathf.Min(1f, color.r * 1.15f), Mathf.Min(1f, color.g * 1.15f), Mathf.Min(1f, color.b * 1.15f), 1f);
            Color specular = new Color(1f, 0.96f, 0.94f, 0.95f);

            float cx = 7.5f;
            float cy = 7.5f;

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist > 7.4f)
                    {
                        tex.SetPixel(x, y, clear);
                    }
                    else if (dist > 6.3f)
                    {
                        tex.SetPixel(x, y, bezelOuter);
                    }
                    else if (dist > 5.4f)
                    {
                        tex.SetPixel(x, y, bezelRim);
                    }
                    else if (isRejecting)
                    {
                        // Glowing crimson reject signal with crisp 'X' filament
                        bool onDiag1 = (Mathf.Abs((x - 4) - (y - 4)) <= 0.6f) && x >= 4 && x <= 11 && y >= 4 && y <= 11;
                        bool onDiag2 = (Mathf.Abs((x - 4) - (11 - y)) <= 0.6f) && x >= 4 && x <= 11 && y >= 4 && y <= 11;
                        if (onDiag1 || onDiag2)
                        {
                            tex.SetPixel(x, y, new Color(1f, 0.88f, 0.85f, 1f));
                        }
                        else if (dist < 3.6f)
                        {
                            tex.SetPixel(x, y, new Color(0.95f, 0.18f, 0.18f, 1f));
                        }
                        else
                        {
                            tex.SetPixel(x, y, new Color(0.55f, 0.10f, 0.12f, 1f));
                        }
                    }
                    else
                    {
                        // Calm color-coded indicator lamp (allowing this fence)
                        if (x == 5 && y == 10)
                        {
                            tex.SetPixel(x, y, specular);
                        }
                        else if (dist < 2.8f)
                        {
                            tex.SetPixel(x, y, brightCore);
                        }
                        else if (dist < 4.5f)
                        {
                            tex.SetPixel(x, y, midCore);
                        }
                        else
                        {
                            tex.SetPixel(x, y, darkCore);
                        }
                    }
                }
            }

            tex.Apply(false, false);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 16f);
            _bulbSprites[cacheKey] = sp;
            return sp;
        }

        public static Sprite GetTooltipBgSprite()
        {
            if (_tooltipBgSprite != null) return _tooltipBgSprite;
            const int w = 12;
            const int h = 12;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            Color edge = new Color(0.45f, 0.36f, 0.42f, 0.95f);
            Color fill = new Color(0.09f, 0.08f, 0.12f, 0.94f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool isEdge = (x == 0 || y == 0 || x == w - 1 || y == h - 1);
                    tex.SetPixel(x, y, isEdge ? edge : fill);
                }
            }
            tex.Apply(false, false);
            _tooltipBgSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f, 0, SpriteMeshType.FullRect, new Vector4(2, 2, 2, 2));
            return _tooltipBgSprite;
        }

        public static void PlaceBeforeWindowRoot(Transform dockTr)
        {
            if (dockTr == null || dockTr.parent == null) return;
            RenderHandler rh = RenderHandler.current;
            if (rh != null && rh.windowRootObject != null && rh.windowRootObject.transform.parent == dockTr.parent)
            {
                int winIdx = rh.windowRootObject.transform.GetSiblingIndex();
                int curIdx = dockTr.GetSiblingIndex();
                int targetIdx = (curIdx < winIdx) ? (winIdx - 1) : winIdx;
                if (targetIdx < 0) targetIdx = 0;
                if (curIdx != targetIdx)
                {
                    dockTr.SetSiblingIndex(targetIdx);
                }
            }
        }

        public static void EnsureDockAttached()
        {
            RenderHandler rh = RenderHandler.current;
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (_dock != null && _dock.gameObject != null)
            {
                bool sameEntry = (_dock.Entry == entry);
                bool sameCanvas = (rh == null || rh.windowUICanvas == null || _dock.transform.parent == rh.windowUICanvas.transform);
                if (sameEntry && sameCanvas)
                {
                    PlaceBeforeWindowRoot(_dock.transform);
                    _dock.ForceRefresh();
                    return;
                }
                _dock.DestroyCanvas();
                _dock = null;
            }

            try
            {
                if (entry == null) return;

                Canvas baseCanvas = (rh != null) ? rh.windowUICanvas : null;
                if (baseCanvas == null && entry.invWindow != null && entry.invWindow.rectTransform != null)
                {
                    baseCanvas = entry.invWindow.rectTransform.GetComponentInParent<Canvas>();
                    if (baseCanvas != null) baseCanvas = baseCanvas.rootCanvas;
                }

                GameObject canvasObj = null;
                Transform parentTr;
                if (baseCanvas != null)
                {
                    parentTr = baseCanvas.transform;
                }
                else
                {
                    canvasObj = new GameObject("RejectFenceLampCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                    Canvas canvas = canvasObj.GetComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 1;

                    CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.matchWidthOrHeight = 0.5f;
                    parentTr = canvasObj.transform;
                }

                GameObject root = new GameObject("RejectFenceLampDock", typeof(RectTransform));
                root.transform.SetParent(parentTr, false);
                // Place right BEFORE windowRootObject so all PixelWindows (storage bays, machines, popups, overlays) render cleanly above the switchbox.
                PlaceBeforeWindowRoot(root.transform);

                RejectLampDockController ctrl = root.AddComponent<RejectLampDockController>();
                ctrl.Initialize(entry, canvasObj);
                _dock = ctrl;
            }
            catch
            {
            }
        }
    }

    public class LampHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public RejectLampDockController Controller;
        public string TargetId;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Controller != null) Controller.SetHovered(TargetId);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (Controller != null) Controller.ClearHovered(TargetId);
        }
    }

    public class RejectLampDockController : MonoBehaviour
    {
        private class LampSlot
        {
            public string TargetId;
            public Color BaseColor;
            public Button Button;
            public Image BulbImage;
        }

        private EmporiumEntry _entry;
        private GameObject _canvasObj;
        private RectTransform _dockRt;
        private GameObject _housingObj;
        private GameObject _tooltipObj;
        private TextMeshProUGUI _tooltipText;
        private readonly List<LampSlot> _slots = new List<LampSlot>();
        private string _hoveredId;
        private float _refreshTimer;
        private bool _hasHomeAnchorVp;
        private Vector2 _homeAnchorVp;
        private bool _wasSceneVisible;

        public EmporiumEntry Entry { get { return _entry; } }

        public void DestroyCanvas()
        {
            if (_canvasObj != null)
            {
                UnityEngine.Object.Destroy(_canvasObj);
                _canvasObj = null;
            }
            else if (gameObject != null)
            {
                UnityEngine.Object.Destroy(gameObject);
            }
        }

        public void Initialize(EmporiumEntry entry, GameObject canvasObj)
        {
            _entry = entry;
            _canvasObj = canvasObj;
            _dockRt = GetComponent<RectTransform>();
            // Anchored directly beneath the rusty showcase frame on the left-center wall
            _dockRt.anchorMin = new Vector2(0.185f, 0.514f);
            _dockRt.anchorMax = new Vector2(0.185f, 0.514f);
            _dockRt.pivot = new Vector2(0.5f, 1f);
            _dockRt.sizeDelta = new Vector2(156f, 66f);
            // Match the game's low-res UI canvas scale so the switchbox stays compact and crisp
            _dockRt.localScale = new Vector3(0.52f, 0.52f, 1f);

            // Riveted industrial steel switchbox housing
            _housingObj = new GameObject("SwitchboxHousing", typeof(RectTransform), typeof(Image));
            _housingObj.transform.SetParent(transform, false);
            RectTransform hRt = _housingObj.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.5f, 1f);
            hRt.anchorMax = new Vector2(0.5f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.sizeDelta = new Vector2(156f, 66f);
            hRt.anchoredPosition = Vector2.zero;

            Image hImg = _housingObj.GetComponent<Image>();
            hImg.sprite = ModEntry.GetHousingSprite();
            hImg.raycastTarget = false;

            // 3 glowing glass indicator lamps inside the recessed panel
            CreateBulb(ModEntry.ID_FOOD_THIEF, new Color(0.95f, 0.64f, 0.24f, 1f), -44f);
            CreateBulb(ModEntry.ID_PETTY_THIEF, new Color(0.74f, 0.44f, 0.96f, 1f), 0f);
            CreateBulb(ModEntry.ID_THIEF, new Color(0.32f, 0.84f, 0.94f, 1f), 44f);

            // Clean hover-only status pill right underneath the switchbox
            _tooltipObj = new GameObject("HoverTooltip", typeof(RectTransform), typeof(Image));
            _tooltipObj.transform.SetParent(transform, false);
            RectTransform tRt = _tooltipObj.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.5f, 0f);
            tRt.anchorMax = new Vector2(0.5f, 0f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.sizeDelta = new Vector2(210f, 28f);
            tRt.anchoredPosition = new Vector2(0f, -4f);

            Image tImg = _tooltipObj.GetComponent<Image>();
            tImg.sprite = ModEntry.GetTooltipBgSprite();
            tImg.type = Image.Type.Sliced;
            tImg.raycastTarget = false;

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(_tooltipObj.transform, false);
            RectTransform txtRt = txtObj.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(6f, 2f);
            txtRt.offsetMax = new Vector2(-6f, -2f);

            ModEntry.EnsureChineseFontFallback();
            _tooltipText = txtObj.GetComponent<TextMeshProUGUI>();
            _tooltipText.fontSize = 13f;
            _tooltipText.enableWordWrapping = false;
            _tooltipText.overflowMode = TextOverflowModes.Overflow;
            _tooltipText.alignment = TextAlignmentOptions.Center;
            _tooltipText.color = new Color(0.92f, 0.92f, 0.95f, 1f);
            _tooltipText.raycastTarget = false;
            _tooltipObj.SetActive(false);

            UpdatePosition(Vector2.zero);
            ForceRefresh();
        }

        private void CreateBulb(string targetId, Color baseColor, float localX)
        {
            GameObject btnObj = new GameObject("Bulb_" + targetId, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(_housingObj.transform, false);

            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(34f, 34f);
            rt.anchoredPosition = new Vector2(localX, -3f);

            Image img = btnObj.GetComponent<Image>();
            img.preserveAspect = true;

            Button btn = btnObj.GetComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.22f, 1.22f, 1.22f, 1f);
            cb.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            btn.colors = cb;

            string capturedId = targetId;
            btn.onClick.AddListener(delegate
            {
                ModEntry.ToggleTargetRejected(capturedId);
            });

            LampHoverRelay relay = btnObj.AddComponent<LampHoverRelay>();
            relay.Controller = this;
            relay.TargetId = targetId;

            LampSlot slot = new LampSlot();
            slot.TargetId = targetId;
            slot.BaseColor = baseColor;
            slot.Button = btn;
            slot.BulbImage = img;
            _slots.Add(slot);
        }

        public void SetHovered(string targetId)
        {
            _hoveredId = targetId;
            RefreshTooltip();
        }

        public void ClearHovered(string targetId)
        {
            if (_hoveredId == targetId)
            {
                _hoveredId = null;
                RefreshTooltip();
            }
        }

        private void RefreshTooltip()
        {
            if (_tooltipObj == null || _tooltipText == null) return;
            if (string.IsNullOrEmpty(_hoveredId) || !_housingObj.activeSelf)
            {
                _tooltipObj.SetActive(false);
                return;
            }

            bool rejecting = ModEntry.IsTargetRejected(_hoveredId);
            string name = ModEntry.GetTargetDisplayName(_hoveredId);
            string status = ModEntry.L(rejecting ? "tip_rejected" : "tip_allowed", rejecting ? "已拒絕" : "允許進店");

            string fullText = name + "：" + status;
            _tooltipText.text = fullText;
            _tooltipText.color = rejecting ? new Color(1f, 0.42f, 0.42f, 1f) : new Color(0.86f, 0.94f, 0.96f, 1f);
            Vector2 pref = _tooltipText.GetPreferredValues(fullText);
            RectTransform tRt = _tooltipObj.GetComponent<RectTransform>();
            if (tRt != null)
            {
                tRt.sizeDelta = new Vector2(Mathf.Max(130f, pref.x + 22f), 26f);
            }
            _tooltipObj.SetActive(true);
        }

        private static bool IsShowcaseLarge()
        {
            StoreUIManager sui = StoreUIManager.Instance;
            if (sui != null && sui.showcaseRenderer != null && sui.showcaseLarge != null)
            {
                return sui.showcaseRenderer.sprite == sui.showcaseLarge;
            }
            PlayerStore store = PlayerStore.Instance;
            if (store != null && store.networkUpgrade != null)
            {
                NetworkUpgrade up;
                if (store.networkUpgrade.TryGetValue("SHOWCASE_II", out up) && up != null)
                {
                    return up.IsUnlocked();
                }
            }
            return false;
        }

        private static bool IsShowcaseMedium()
        {
            StoreUIManager sui = StoreUIManager.Instance;
            if (sui != null && sui.showcaseRenderer != null && sui.showcaseMedium != null)
            {
                return sui.showcaseRenderer.sprite == sui.showcaseMedium;
            }
            PlayerStore store = PlayerStore.Instance;
            if (store != null && store.networkUpgrade != null)
            {
                NetworkUpgrade up;
                if (store.networkUpgrade.TryGetValue("SHOWCASE_I", out up) && up != null)
                {
                    return up.IsUnlocked();
                }
            }
            return false;
        }

        public static bool ShouldShowInShopScene(
            bool modEnabled,
            bool isOutside,
            bool windowRootActive,
            bool storePhysicalActive,
            bool storeInteractablesActive,
            bool invWindowVisible,
            bool backInvWindowVisible,
            bool isShootingMode,
            bool isMagnifyingMode,
            bool worldInteractCanvasActive,
            bool inventoryCanvasActive,
            bool mainCameraActive,
            bool anchorObjectActive)
        {
            return modEnabled
                && !isOutside
                && windowRootActive
                && storePhysicalActive
                && storeInteractablesActive
                && invWindowVisible
                && backInvWindowVisible
                && !isShootingMode
                && !isMagnifyingMode
                && worldInteractCanvasActive
                && inventoryCanvasActive
                && mainCameraActive
                && anchorObjectActive;
        }

        public static bool IsViewportAnchorVisible(
            float baseAnchorX, float baseAnchorY,
            float homeVpX, float homeVpY,
            float curVpX, float curVpY, float curVpZ,
            out float anchorX, out float anchorY)
        {
            anchorX = baseAnchorX;
            anchorY = baseAnchorY;
            if (curVpZ <= 0f || curVpX < -0.05f || curVpX > 1.05f || curVpY < -0.05f || curVpY > 1.05f)
            {
                return false;
            }
            anchorX = baseAnchorX + (curVpX - homeVpX);
            anchorY = baseAnchorY + (curVpY - homeVpY);
            if (anchorX < -0.05f || anchorX > 1.05f || anchorY < -0.05f || anchorY > 1.05f)
            {
                return false;
            }
            return true;
        }

        private static void ComputeBaseAnchor(out float anchorX, out float anchorY, out float scale)
        {
            EmporiumEntry entry = EmporiumEntry.Instance;
            bool hasFaucet = (entry != null && entry.faucetWindow != null && entry.faucetWindow.IsVisible());
            bool isLarge = IsShowcaseLarge();
            bool isMedium = !isLarge && IsShowcaseMedium();

            anchorX = 0.185f;
            anchorY = 0.514f;
            scale = 0.52f;

            if (!hasFaucet)
            {
                if (isLarge)
                {
                    anchorX = 0.185f;
                    anchorY = 0.514f;
                    scale = 0.52f;
                }
                else if (isMedium)
                {
                    anchorX = 0.185f;
                    anchorY = 0.542f;
                    scale = 0.50f;
                }
                else
                {
                    anchorX = 0.195f;
                    anchorY = 0.568f;
                    scale = 0.48f;
                }
            }
            else
            {
                if (!isLarge && !isMedium)
                {
                    // Small showcase + Rusty Pipe: fit snugly in the wall gap between showcase bottom and pipe top
                    anchorX = 0.195f;
                    anchorY = 0.573f;
                    scale = 0.44f;
                }
                else
                {
                    // Medium/Large showcase + Rusty Pipe: mount on the open wall below the pipe's valve box & left of trashcan
                    anchorX = 0.148f;
                    anchorY = 0.372f;
                    scale = 0.46f;
                }
            }
        }

        private bool EvaluateSceneVisibility(out Vector2 vpDelta)
        {
            vpDelta = Vector2.zero;

            MapUIManager map = MapUIManager.Instance;
            RenderHandler rh = RenderHandler.current;
            EmporiumEntry entry = EmporiumEntry.Instance;
            StoreUIManager sui = StoreUIManager.Instance;

            bool isOutside = (map != null && map.isOutside);
            bool windowRootActive = (rh == null || rh.windowRootObject == null || rh.windowRootObject.activeInHierarchy);
            bool storePhysicalActive = (entry == null || entry.storePhysical == null || entry.storePhysical.activeInHierarchy);
            bool storeInteractablesActive = (entry == null || entry.storeInteractables == null || entry.storeInteractables.activeInHierarchy);
            bool invWindowVisible = (entry != null && entry.invWindow != null && entry.invWindow.IsVisible() && (entry.invWindow.rectTransform == null || entry.invWindow.rectTransform.gameObject.activeInHierarchy));
            bool backInvWindowVisible = (entry == null || entry.backInvWindow == null || (entry.backInvWindow.IsVisible() && (entry.backInvWindow.rectTransform == null || entry.backInvWindow.rectTransform.gameObject.activeInHierarchy)));
            bool isShootingMode = (sui != null && sui.isShootingMode);
            bool isMagnifyingMode = (sui != null && sui.isMagnifyingMode);
            bool worldInteractCanvasActive = (sui == null || sui.worldInteractCanvas == null || sui.worldInteractCanvas.activeInHierarchy);
            bool inventoryCanvasActive = (sui == null || sui.inventoryCanvas == null || sui.inventoryCanvas.activeInHierarchy);
            bool mainCameraActive = (sui == null || sui.mainCamera == null || sui.mainCamera.activeInHierarchy);

            Transform anchorTr = null;
            Renderer anchorRenderer = null;
            if (sui != null && sui.showcaseRenderer != null)
            {
                anchorTr = sui.showcaseRenderer.transform;
                anchorRenderer = sui.showcaseRenderer;
            }
            else if (sui != null && sui.wallRenderer != null)
            {
                anchorTr = sui.wallRenderer.transform;
                anchorRenderer = sui.wallRenderer;
            }
            else if (entry != null && entry.storePhysical != null)
            {
                anchorTr = entry.storePhysical.transform;
            }

            bool anchorActive = (anchorTr == null || anchorTr.gameObject.activeInHierarchy);
            if (anchorRenderer != null && !anchorRenderer.enabled) anchorActive = false;

            if (!ShouldShowInShopScene(
                ModEntry.Enabled,
                isOutside,
                windowRootActive,
                storePhysicalActive,
                storeInteractablesActive,
                invWindowVisible,
                backInvWindowVisible,
                isShootingMode,
                isMagnifyingMode,
                worldInteractCanvasActive,
                inventoryCanvasActive,
                mainCameraActive,
                anchorActive))
            {
                return false;
            }

            Camera mainCam = (sui != null && sui.mainCamera != null) ? sui.mainCamera.GetComponent<Camera>() : null;
            if (mainCam == null) mainCam = Camera.main;

            if (mainCam != null)
            {
                if (!mainCam.enabled || !mainCam.gameObject.activeInHierarchy) return false;

                if (anchorTr != null)
                {
                    Vector3 vp = mainCam.WorldToViewportPoint(anchorTr.position);
                    if (vp.z <= 0f || vp.x < -0.05f || vp.x > 1.05f || vp.y < -0.05f || vp.y > 1.05f)
                    {
                        return false;
                    }

                    if (!_hasHomeAnchorVp)
                    {
                        if (vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f)
                        {
                            _homeAnchorVp = new Vector2(vp.x, vp.y);
                            _hasHomeAnchorVp = true;
                        }
                        else
                        {
                            return false;
                        }
                    }

                    float baseX, baseY, baseScale;
                    ComputeBaseAnchor(out baseX, out baseY, out baseScale);

                    float ax, ay;
                    if (!IsViewportAnchorVisible(baseX, baseY, _homeAnchorVp.x, _homeAnchorVp.y, vp.x, vp.y, vp.z, out ax, out ay))
                    {
                        return false;
                    }
                    vpDelta = new Vector2(ax - baseX, ay - baseY);
                }
            }

            return true;
        }

        private void UpdatePosition(Vector2 vpDelta)
        {
            if (_dockRt == null) return;
            ModEntry.PlaceBeforeWindowRoot(transform);

            float anchorX, anchorY, scale;
            ComputeBaseAnchor(out anchorX, out anchorY, out scale);

            _dockRt.anchorMin = new Vector2(anchorX + vpDelta.x, anchorY + vpDelta.y);
            _dockRt.anchorMax = new Vector2(anchorX + vpDelta.x, anchorY + vpDelta.y);
            _dockRt.localScale = new Vector3(scale, scale, 1f);
            _dockRt.anchoredPosition = new Vector2(ModEntry.OffsetX, ModEntry.OffsetY);
        }

        public void ForceRefresh()
        {
            _refreshTimer = 0f;
            RefreshNow();
        }

        private void Update()
        {
            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer <= 0f)
            {
                _refreshTimer = 0.25f;
                RefreshNow();
            }
        }

        private void LateUpdate()
        {
            Vector2 vpDelta;
            bool sceneVisible = EvaluateSceneVisibility(out vpDelta);
            if (!sceneVisible)
            {
                _wasSceneVisible = false;
                if (_housingObj != null && _housingObj.activeSelf) _housingObj.SetActive(false);
                if (_tooltipObj != null && _tooltipObj.activeSelf) _tooltipObj.SetActive(false);
                return;
            }

            UpdatePosition(vpDelta);
            if (!_wasSceneVisible)
            {
                _wasSceneVisible = true;
                RefreshNow();
            }
            else if (_housingObj != null && !_housingObj.activeSelf)
            {
                _housingObj.SetActive(true);
            }
        }

        private void RefreshNow()
        {
            Vector2 vpDelta;
            bool visible = EvaluateSceneVisibility(out vpDelta);
            _wasSceneVisible = visible;

            if (_housingObj != null) _housingObj.SetActive(visible);
            if (!visible)
            {
                if (_tooltipObj != null && _tooltipObj.activeSelf) _tooltipObj.SetActive(false);
                return;
            }

            UpdatePosition(vpDelta);

            for (int i = 0; i < _slots.Count; i++)
            {
                LampSlot slot = _slots[i];
                bool rejecting = ModEntry.IsTargetRejected(slot.TargetId);
                slot.BulbImage.sprite = ModEntry.GetBulbSprite(slot.TargetId, slot.BaseColor, rejecting);
            }

            RefreshTooltip();
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "Start")]
    public static class Patch_EmporiumStart
    {
        public static void Postfix()
        {
            ModEntry.EnsureDockAttached();
        }
    }

    [HarmonyPatch(typeof(EmporiumEntry), "ApplyFaucetState")]
    public static class Patch_ApplyFaucetState
    {
        public static void Postfix()
        {
            ModEntry.EnsureDockAttached();
        }
    }

    [HarmonyPatch(typeof(StoreClientManager), "IsClientValid")]
    public static class Patch_IsClientValid
    {
        public static bool Prefix(StoreClient storeClient, ref bool __result)
        {
            if (storeClient != null && ModEntry.IsTargetRejected(storeClient.identifier))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(StoreClientManager), "AddClient")]
    public static class Patch_AddClient
    {
        public static bool Prefix(StoreClient storeClient)
        {
            if (storeClient != null && ModEntry.IsTargetRejected(storeClient.identifier))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(BlackLampHelper), "GetChanceForTarget")]
    public static class Patch_BlackLampChance
    {
        public static bool Prefix(string targetId, ref int __result)
        {
            if (ModEntry.IsTargetRejected(targetId))
            {
                __result = 0;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(BlackLampHelper), "GetActiveInvitations")]
    public static class Patch_BlackLampInvitations
    {
        public static void Postfix(ref List<ValueTuple<string, int>> __result)
        {
            if (!ModEntry.Enabled || __result == null || __result.Count == 0) return;
            for (int i = __result.Count - 1; i >= 0; i--)
            {
                if (ModEntry.IsTargetRejected(__result[i].Item1))
                {
                    __result.RemoveAt(i);
                }
            }
        }
    }
}
