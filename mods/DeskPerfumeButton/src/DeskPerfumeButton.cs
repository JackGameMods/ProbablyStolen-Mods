using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeskPerfumeButton
{
    public class ModEntry : IMod
    {
        public const string MOD_ID = "desk_perfume_button";

        public const string ID_SELF_REFILL = "self_refilling_neuroactive_perfume";
        public const string ID_NEUROACTIVE = "neuroactive_perfume";
        public const string ID_PHEROMONE = "pheromone_perfume";

        private static Harmony _harmony;
        private static ConfigEntry<bool> _enabledEntry;
        private static ConfigEntry<bool> _includeSmugglerEntry;
        private static ConfigEntry<int> _offsetXEntry;
        private static ConfigEntry<int> _offsetYEntry;
        private static ConfigEntry<int> _scalePercentEntry;

        private static readonly Dictionary<string, Sprite> _bottleSprites = new Dictionary<string, Sprite>();
        private static Sprite _mistSprite;
        private static Sprite _tooltipBgSprite;
        private static PerfumeDockController _dock;

        public static bool Enabled { get { return _enabledEntry == null || _enabledEntry.Value; } }
        public static bool IncludeSmugglerBays { get { return _includeSmugglerEntry == null || _includeSmugglerEntry.Value; } }
        public static int OffsetX { get { return _offsetXEntry != null ? _offsetXEntry.Value : 0; } }
        public static int OffsetY { get { return _offsetYEntry != null ? _offsetYEntry.Value : 0; } }
        public static float BottleScale
        {
            get
            {
                int pct = (_scalePercentEntry != null) ? _scalePercentEntry.Value : 60;
                return Mathf.Clamp(pct, 30, 120) / 100f;
            }
        }

        public void Init(ModManifest modManifest)
        {
            ModConfig cfg = ModHelper.GetConfig(modManifest.ID);
            if (cfg != null)
            {
                string sec = "Desk Perfume Button";
                _enabledEntry = cfg.Define("enabled", true, sec,
                    delegate { return L("cfg_enabled", "啟用桌面香水快捷按鈕"); },
                    delegate { return L("cfg_enabled_desc", "在櫃檯電話下方顯示倉庫中可使用的各類費洛蒙／神經活性香水快捷按鈕。"); }, false);
                _includeSmugglerEntry = cfg.Define("include_smuggler_bays", true, sec,
                    delegate { return L("cfg_smuggler", "包含走私暗格內的香水"); },
                    delegate { return L("cfg_smuggler_desc", "搜尋可用香水時是否一併包含藏在走私暗格內的違禁費洛蒙香水。"); }, false);
                _offsetXEntry = cfg.Define("offset_x", 0, sec,
                    delegate { return L("cfg_offset_x", "按鈕水平位置微調（X）"); }, -400, 400,
                    delegate { return L("cfg_offset_x_desc", "調整電話下方香水按鈕列的水平偏移像素（正數往右、負數往左）。"); }, false);
                _offsetYEntry = cfg.Define("offset_y", 0, sec,
                    delegate { return L("cfg_offset_y", "按鈕垂直位置微調（Y）"); }, -400, 400,
                    delegate { return L("cfg_offset_y_desc", "調整電話下方香水按鈕列的垂直偏移像素（正數往上、負數往下）。"); }, false);
                _scalePercentEntry = cfg.Define("scale_percent", 60, sec,
                    delegate { return L("cfg_scale", "香水瓶縮放比例（%）"); }, 30, 120,
                    delegate { return L("cfg_scale_desc", "調整櫃檯上香水瓶模型的顯示大小（預設 60%，範圍 30%～120%，不影響提示文字大小）。"); }, false);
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

        public static string GetPerfumeDisplayName(string perfumeId)
        {
            if (perfumeId == ID_PHEROMONE) return L("name_pheromone", "費洛蒙香水");
            if (perfumeId == ID_SELF_REFILL) return L("name_self_refill", "自動回充香水");
            return L("name_neuroactive", "神經活性香水");
        }

        // Procedural 2.5D standing glass perfume bottle with cast counter shadow,
        // angled glass facet, colored glowing liquid, specular highlight, and metallic atomizer nozzle.
        public static Sprite GetStandingBottleSprite(string perfumeId)
        {
            Sprite cached;
            if (_bottleSprites.TryGetValue(perfumeId, out cached) && cached != null) return cached;

            const int w = 24;
            const int h = 32;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;

            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, clear);

            // Palette per perfume type
            Color liqBright, liqMid, liqDark, metalLight, metalMid, metalDark, glassTint;
            bool isTallCrystal = (perfumeId == ID_SELF_REFILL);
            if (perfumeId == ID_PHEROMONE)
            {
                // Pheromone (+25%): deep magenta-rose glass with brass/gold atomizer
                liqBright = new Color(1.00f, 0.45f, 0.76f, 1f);
                liqMid = new Color(0.84f, 0.22f, 0.56f, 1f);
                liqDark = new Color(0.52f, 0.10f, 0.34f, 1f);
                metalLight = new Color(0.95f, 0.82f, 0.44f, 1f);
                metalMid = new Color(0.76f, 0.58f, 0.24f, 1f);
                metalDark = new Color(0.45f, 0.32f, 0.12f, 1f);
                glassTint = new Color(0.95f, 0.72f, 0.86f, 0.85f);
            }
            else if (perfumeId == ID_SELF_REFILL)
            {
                // Eleanor Self-Refilling (+15%): elegant cyan-ice crystal bottle with silver cap
                liqBright = new Color(0.52f, 0.96f, 1.00f, 1f);
                liqMid = new Color(0.22f, 0.74f, 0.86f, 1f);
                liqDark = new Color(0.10f, 0.44f, 0.58f, 1f);
                metalLight = new Color(0.88f, 0.94f, 0.98f, 1f);
                metalMid = new Color(0.62f, 0.70f, 0.78f, 1f);
                metalDark = new Color(0.36f, 0.42f, 0.48f, 1f);
                glassTint = new Color(0.78f, 0.96f, 1.00f, 0.85f);
            }
            else
            {
                // Neuroactive (+15%): emerald-teal glass bottle with brushed steel atomizer
                liqBright = new Color(0.44f, 0.95f, 0.76f, 1f);
                liqMid = new Color(0.18f, 0.72f, 0.55f, 1f);
                liqDark = new Color(0.08f, 0.44f, 0.34f, 1f);
                metalLight = new Color(0.84f, 0.88f, 0.90f, 1f);
                metalMid = new Color(0.56f, 0.62f, 0.66f, 1f);
                metalDark = new Color(0.32f, 0.36f, 0.40f, 1f);
                glassTint = new Color(0.76f, 0.94f, 0.88f, 0.85f);
            }

            Color outline = new Color(0.11f, 0.11f, 0.14f, 1f);
            Color glassBase = new Color(0.22f, 0.26f, 0.30f, 0.92f);
            Color spec = new Color(1f, 1f, 1f, 0.92f);
            Color shadow = new Color(0.06f, 0.08f, 0.10f, 0.48f);

            // 1. Cast elliptical desk shadow at y = 0..4
            for (int y = 0; y <= 4; y++)
            {
                for (int x = 3; x <= 21; x++)
                {
                    float dx = (x - 12.2f) / 8.5f;
                    float dy = (y - 2.0f) / 2.2f;
                    if (dx * dx + dy * dy <= 1f)
                    {
                        tex.SetPixel(x, y, shadow);
                    }
                }
            }

            // 2. Standing 3D bottle body (left-front lit face + right shaded 3D side facet!)
            int xLeft = isTallCrystal ? 6 : 5;
            int xRight = isTallCrystal ? 17 : 18;
            int xSplit = isTallCrystal ? 14 : 15; // 3D side facet starts here
            int yBot = 3;
            int yTop = isTallCrystal ? 21 : 19;

            for (int y = yBot; y <= yTop; y++)
            {
                // Slight tapered shoulder at top 2 rows
                int inset = (y == yTop) ? 2 : ((y == yTop - 1) ? 1 : 0);
                int xl = xLeft + inset;
                int xr = xRight - inset;

                for (int x = xl; x <= xr; x++)
                {
                    bool isBorder = (x == xl || x == xr || y == yBot || y == yTop);
                    if (isBorder)
                    {
                        tex.SetPixel(x, y, outline);
                        continue;
                    }

                    // Thick glass base row
                    if (y == yBot + 1)
                    {
                        tex.SetPixel(x, y, (x >= xSplit) ? glassBase : glassTint);
                        continue;
                    }

                    // Upper air gap inside glass shoulder
                    if (y >= yTop - 2)
                    {
                        tex.SetPixel(x, y, (x >= xSplit) ? glassBase : glassTint);
                        continue;
                    }

                    // Liquid interior with 3D front face vs shaded right facet
                    if (x >= xSplit)
                    {
                        tex.SetPixel(x, y, liqDark);
                    }
                    else if (y == yTop - 3)
                    {
                        // Meniscus top surface of liquid
                        tex.SetPixel(x, y, liqBright);
                    }
                    else if (x == xl + 1 && y >= yBot + 3 && y <= yTop - 4)
                    {
                        // Crisp vertical specular reflection on front-left glass edge
                        tex.SetPixel(x, y, spec);
                    }
                    else if (x <= xl + 3)
                    {
                        tex.SetPixel(x, y, liqBright);
                    }
                    else
                    {
                        tex.SetPixel(x, y, liqMid);
                    }
                }
            }

            // Small decorative label plate on front face
            int lblY1 = yBot + 4;
            int lblY2 = yBot + 8;
            for (int y = lblY1; y <= lblY2; y++)
            {
                for (int x = xLeft + 3; x <= xSplit - 2; x++)
                {
                    bool isLblEdge = (x == xLeft + 3 || x == xSplit - 2 || y == lblY1 || y == lblY2);
                    tex.SetPixel(x, y, isLblEdge ? metalMid : new Color(0.92f, 0.90f, 0.84f, 0.92f));
                }
            }

            // 3. Metallic collar / neck (yTop+1 .. yTop+3)
            for (int y = yTop + 1; y <= yTop + 3; y++)
            {
                for (int x = 9; x <= 14; x++)
                {
                    if (x == 9 || x == 14) tex.SetPixel(x, y, outline);
                    else if (x == 10) tex.SetPixel(x, y, metalLight);
                    else if (x == 13) tex.SetPixel(x, y, metalDark);
                    else tex.SetPixel(x, y, metalMid);
                }
            }

            // 4. Atomizer spray head (yTop+4 .. yTop+7)
            int headTop = Mathf.Min(h - 2, yTop + 7);
            for (int y = yTop + 4; y <= headTop; y++)
            {
                for (int x = 8; x <= 15; x++)
                {
                    bool isEdge = (x == 8 || x == 15 || y == yTop + 4 || y == headTop);
                    if (isEdge) tex.SetPixel(x, y, outline);
                    else if (x <= 10 || y == headTop - 1) tex.SetPixel(x, y, metalLight);
                    else if (x >= 13) tex.SetPixel(x, y, metalDark);
                    else tex.SetPixel(x, y, metalMid);
                }
            }
            // Tiny dark spray nozzle dot facing right (towards the customer!)
            int nozzleY = yTop + 5;
            if (nozzleY < h - 1)
            {
                tex.SetPixel(15, nozzleY, new Color(0.05f, 0.05f, 0.07f, 1f));
                tex.SetPixel(16, nozzleY, outline);
            }

            tex.Apply(false, false);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 16f);
            _bottleSprites[perfumeId] = sp;
            return sp;
        }

        public static Sprite GetMistSprite()
        {
            if (_mistSprite != null) return _mistSprite;
            const int s = 16;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - 7.5f) / 7f;
                    float dy = (y - 7.5f) / 7f;
                    float d = dx * dx + dy * dy;
                    if (d > 1f) tex.SetPixel(x, y, clear);
                    else
                    {
                        // Pixelated mist cloud dots
                        bool dot = ((x + y) % 2 == 0) || d < 0.35f;
                        tex.SetPixel(x, y, dot ? new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d) * 0.85f) : clear);
                    }
                }
            }
            tex.Apply(false, false);
            _mistSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 16f);
            return _mistSprite;
        }

        public static Sprite GetTooltipBgSprite()
        {
            if (_tooltipBgSprite != null) return _tooltipBgSprite;
            const int w = 12;
            const int h = 12;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            Color edge = new Color(0.42f, 0.50f, 0.54f, 0.95f);
            Color fill = new Color(0.08f, 0.10f, 0.13f, 0.94f);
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

        private static bool IsInTrash(GameItem item)
        {
            if (item == null) return true;
            EmporiumEntry entry = EmporiumEntry.Instance;
            if (entry == null) return false;
            if (entry.trashcanInvElement != null && item.parentInventory == entry.trashcanInvElement) return true;
            if (entry.trashInvElement != null && item.parentInventory == entry.trashInvElement) return true;
            return false;
        }

        public static int GetUseCount(GameItem item)
        {
            if (item == null) return 0;
            if (!UseCountHelper.CanUse(item, 1)) return 0;
            TagState ts = item.GetTagReadonly("CURRENT_USE_COUNT_INT");
            if (ts == null) return 1;
            int c = ts.GetInt();
            return c > 0 ? c : 1;
        }

        public static int CountChargesAndBestBottle(string perfumeId, out GameItem bestBottle)
        {
            bestBottle = null;
            int totalCharges = 0;
            int bestCharges = int.MaxValue;

            PlayerStore store = PlayerStore.Instance;
            if (store == null) return 0;

            List<GameItem> all = store.FindAllItem(true);
            if (all == null) return 0;

            for (int i = 0; i < all.Count; i++)
            {
                GameItem it = all[i];
                if (it == null || it.identifier != perfumeId) continue;
                if (!GeneralHelper.IsItemOwned(it)) continue;
                if (IsInTrash(it)) continue;
                if (GeneralHelper.IsItemLocked(it) || it.IsTag("ITEM_BEHIND_LOCK_TAG")) continue;
                if (!IncludeSmugglerBays && it.IsRootedInSmugglerBay()) continue;

                int c = GetUseCount(it);
                if (c <= 0) continue;

                totalCharges += c;
                if (c < bestCharges)
                {
                    bestCharges = c;
                    bestBottle = it;
                }
            }
            return totalCharges;
        }

        public static bool CanSprayCurrentClient(out bool alreadyActive)
        {
            alreadyActive = false;
            PlayerStore store = PlayerStore.Instance;
            if (store == null || store.currentClientInstance == null) return false;
            StoreClient bp = store.currentClientInstance.GetClientBlueprint();
            if (bp == null) return false;
            if (bp.perfumeInfluence != 0)
            {
                alreadyActive = true;
                return false;
            }
            return true;
        }

        public static bool TrySprayPerfume(string perfumeId)
        {
            if (!Enabled) return false;
            try
            {
                bool alreadyActive;
                if (!CanSprayCurrentClient(out alreadyActive)) return false;

                GameItem bottle;
                int charges = CountChargesAndBestBottle(perfumeId, out bottle);
                if (charges <= 0 || bottle == null) return false;

                bottle.ActivateSlotItem();
                if (_dock != null)
                {
                    _dock.TriggerSprayAnim(perfumeId);
                    _dock.ForceRefresh();
                }
                return true;
            }
            catch
            {
                return false;
            }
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

        public static void AttachDockToPhone(StorePhoneObject phone)
        {
            if (phone == null) return;
            try
            {
                if (_dock != null && _dock.gameObject != null)
                {
                    if (_dock.Phone == phone)
                    {
                        PlaceBeforeWindowRoot(_dock.transform);
                        _dock.ForceRefresh();
                        return;
                    }
                    _dock.DestroyCanvas();
                    _dock = null;
                }

                RenderHandler rh = RenderHandler.current;
                Canvas baseCanvas = (rh != null) ? rh.windowUICanvas : null;
                EmporiumEntry entry = EmporiumEntry.Instance;
                if (baseCanvas == null && entry != null && entry.invWindow != null && entry.invWindow.rectTransform != null)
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
                    canvasObj = new GameObject("DeskPerfumeCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                    Canvas canvas = canvasObj.GetComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 1;

                    CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.matchWidthOrHeight = 0.5f;
                    parentTr = canvasObj.transform;
                }

                GameObject root = new GameObject("DeskPerfumeDock", typeof(RectTransform));
                root.transform.SetParent(parentTr, false);
                PlaceBeforeWindowRoot(root.transform);
                PerfumeDockController ctrl = root.AddComponent<PerfumeDockController>();
                ctrl.Initialize(phone, canvasObj);
                _dock = ctrl;
            }
            catch
            {
            }
        }
    }

    public class PerfumeHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public PerfumeDockController Controller;
        public string PerfumeId;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Controller != null) Controller.SetHovered(PerfumeId);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (Controller != null) Controller.ClearHovered(PerfumeId);
        }
    }

    public class PerfumeDockController : MonoBehaviour
    {
        private class PerfumeSlot
        {
            public string PerfumeId;
            public string BonusLabel;
            public Color AccentColor;
            public GameObject Root;
            public RectTransform BottleRt;
            public Button Button;
            public Image BottleImage;
            public Image MistImage;
            public RectTransform MistRt;
            public float SprayAnimTimer;
            public int CachedCharges;
        }

        private const float BASE_ANCHOR_X = 0.295f;
        private const float BASE_ANCHOR_Y = 0.385f;

        private StorePhoneObject _phone;
        private GameObject _canvasObj;
        private RectTransform _dockRt;
        private GameObject _bottlesRow;
        private GameObject _tooltipObj;
        private TextMeshProUGUI _tooltipText;
        private readonly List<PerfumeSlot> _slots = new List<PerfumeSlot>();
        private string _hoveredId;
        private float _refreshTimer;
        private bool _hasHomePhoneVp;
        private Vector2 _homePhoneVp;
        private bool _hasHomeCamPos;
        private Vector2 _homeCamPos;
        private bool _wasSceneVisible;
        private bool _hasAnyBottles;

        public StorePhoneObject Phone { get { return _phone; } }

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

        public void Initialize(StorePhoneObject phone, GameObject canvasObj)
        {
            _phone = phone;
            _canvasObj = canvasObj;
            _dockRt = GetComponent<RectTransform>();
            // Directly on the counter ledge below the phone (chunky native desk prop scale)
            _dockRt.anchorMin = new Vector2(BASE_ANCHOR_X, BASE_ANCHOR_Y);
            _dockRt.anchorMax = new Vector2(BASE_ANCHOR_X, BASE_ANCHOR_Y);
            _dockRt.pivot = new Vector2(0.5f, 0f);
            _dockRt.sizeDelta = new Vector2(180f, 68f);
            _dockRt.localScale = new Vector3(0.88f, 0.88f, 1f);

            _bottlesRow = new GameObject("BottlesRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            _bottlesRow.transform.SetParent(transform, false);
            RectTransform rowRt = _bottlesRow.GetComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0.5f, 0f);
            rowRt.anchorMax = new Vector2(0.5f, 0f);
            rowRt.pivot = new Vector2(0.5f, 0f);
            rowRt.sizeDelta = new Vector2(180f, 68f);
            rowRt.anchoredPosition = Vector2.zero;

            HorizontalLayoutGroup hlg = _bottlesRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.LowerCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            CreateSlot(ModEntry.ID_PHEROMONE, "+25%", new Color(0.98f, 0.45f, 0.76f, 1f));
            CreateSlot(ModEntry.ID_SELF_REFILL, "+15%", new Color(0.45f, 0.92f, 0.98f, 1f));
            CreateSlot(ModEntry.ID_NEUROACTIVE, "+15%", new Color(0.40f, 0.90f, 0.72f, 1f));

            // Single-line auto-sizing hover tooltip below the bottles
            _tooltipObj = new GameObject("HoverTooltip", typeof(RectTransform), typeof(Image));
            _tooltipObj.transform.SetParent(transform, false);
            RectTransform tRt = _tooltipObj.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.5f, 0f);
            tRt.anchorMax = new Vector2(0.5f, 0f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.sizeDelta = new Vector2(190f, 26f);
            tRt.anchoredPosition = new Vector2(0f, -6f);

            Image tImg = _tooltipObj.GetComponent<Image>();
            tImg.sprite = ModEntry.GetTooltipBgSprite();
            tImg.type = Image.Type.Sliced;
            tImg.raycastTarget = false;

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(_tooltipObj.transform, false);
            RectTransform txtRt = txtObj.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(8f, 2f);
            txtRt.offsetMax = new Vector2(-8f, -2f);

            ModEntry.EnsureChineseFontFallback();
            _tooltipText = txtObj.GetComponent<TextMeshProUGUI>();
            _tooltipText.fontSize = 11f;
            _tooltipText.enableWordWrapping = false;
            _tooltipText.overflowMode = TextOverflowModes.Overflow;
            _tooltipText.alignment = TextAlignmentOptions.Center;
            _tooltipText.raycastTarget = false;
            _tooltipObj.SetActive(false);

            UpdatePosition(Vector2.zero);
            ForceRefresh();
        }

        private void CreateSlot(string perfumeId, string bonusLabel, Color accentColor)
        {
            GameObject slotObj = new GameObject("StandingBottle_" + perfumeId, typeof(RectTransform), typeof(Image), typeof(Button));
            slotObj.transform.SetParent(_bottlesRow.transform, false);

            RectTransform rt = slotObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(46f, 62f);

            // Transparent click surface
            Image hitImg = slotObj.GetComponent<Image>();
            hitImg.color = new Color(0f, 0f, 0f, 0f);

            // 2.5D standing bottle sprite
            GameObject bottleObj = new GameObject("BottleModel", typeof(RectTransform), typeof(Image));
            bottleObj.transform.SetParent(slotObj.transform, false);
            RectTransform bottleRt = bottleObj.GetComponent<RectTransform>();
            bottleRt.anchorMin = new Vector2(0.5f, 0f);
            bottleRt.anchorMax = new Vector2(0.5f, 0f);
            bottleRt.pivot = new Vector2(0.5f, 0f);
            bottleRt.sizeDelta = new Vector2(46f, 62f);
            bottleRt.anchoredPosition = Vector2.zero;

            Image bottleImg = bottleObj.GetComponent<Image>();
            bottleImg.sprite = ModEntry.GetStandingBottleSprite(perfumeId);
            bottleImg.preserveAspect = true;
            bottleImg.raycastTarget = false;

            // Spray mist puff sprite positioned at the right-facing nozzle
            GameObject mistObj = new GameObject("SprayMist", typeof(RectTransform), typeof(Image));
            mistObj.transform.SetParent(slotObj.transform, false);
            RectTransform mistRt = mistObj.GetComponent<RectTransform>();
            mistRt.anchorMin = new Vector2(0.5f, 0f);
            mistRt.anchorMax = new Vector2(0.5f, 0f);
            mistRt.pivot = new Vector2(0f, 0.5f);
            mistRt.sizeDelta = new Vector2(28f, 28f);
            mistRt.anchoredPosition = new Vector2(12f, 48f);

            Image mistImg = mistObj.GetComponent<Image>();
            mistImg.sprite = ModEntry.GetMistSprite();
            mistImg.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0f);
            mistImg.raycastTarget = false;
            mistObj.SetActive(false);

            Button btn = slotObj.GetComponent<Button>();
            btn.targetGraphic = bottleImg;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            cb.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            cb.disabledColor = new Color(0.72f, 0.72f, 0.76f, 0.90f);
            btn.colors = cb;

            string capturedId = perfumeId;
            btn.onClick.AddListener(delegate
            {
                ModEntry.TrySprayPerfume(capturedId);
            });

            PerfumeHoverRelay relay = slotObj.AddComponent<PerfumeHoverRelay>();
            relay.Controller = this;
            relay.PerfumeId = perfumeId;

            PerfumeSlot slot = new PerfumeSlot();
            slot.PerfumeId = perfumeId;
            slot.BonusLabel = bonusLabel;
            slot.AccentColor = accentColor;
            slot.Root = slotObj;
            slot.BottleRt = bottleRt;
            slot.Button = btn;
            slot.BottleImage = bottleImg;
            slot.MistImage = mistImg;
            slot.MistRt = mistRt;
            _slots.Add(slot);
        }

        public void TriggerSprayAnim(string perfumeId)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].PerfumeId == perfumeId)
                {
                    _slots[i].SprayAnimTimer = 0.45f;
                    _slots[i].MistImage.gameObject.SetActive(true);
                }
            }
        }

        public void SetHovered(string perfumeId)
        {
            _hoveredId = perfumeId;
            RefreshTooltip();
        }

        public void ClearHovered(string perfumeId)
        {
            if (_hoveredId == perfumeId)
            {
                _hoveredId = null;
                RefreshTooltip();
            }
        }

        private void RefreshTooltip()
        {
            if (_tooltipObj == null || _tooltipText == null) return;
            if (string.IsNullOrEmpty(_hoveredId) || !_bottlesRow.activeSelf)
            {
                _tooltipObj.SetActive(false);
                return;
            }

            PerfumeSlot found = null;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].PerfumeId == _hoveredId && _slots[i].Root.activeSelf)
                {
                    found = _slots[i];
                    break;
                }
            }
            if (found == null)
            {
                _tooltipObj.SetActive(false);
                return;
            }

            bool alreadyActive;
            bool canSpray = ModEntry.CanSprayCurrentClient(out alreadyActive);
            string name = ModEntry.GetPerfumeDisplayName(found.PerfumeId);
            string suffix = alreadyActive
                ? ModEntry.L("tip_active", "[已生效]")
                : (canSpray ? ModEntry.L("tip_ready", "[點擊噴灑]") : ModEntry.L("tip_no_client", "[無顧客]"));

            string fullText = name + " (" + found.BonusLabel + ") x" + found.CachedCharges + " " + suffix;
            _tooltipText.text = fullText;
            _tooltipText.color = alreadyActive ? new Color(0.45f, 1f, 0.55f, 1f) : found.AccentColor;
            Vector2 pref = _tooltipText.GetPreferredValues(fullText);
            RectTransform tRt = _tooltipObj.GetComponent<RectTransform>();
            if (tRt != null)
            {
                tRt.sizeDelta = new Vector2(Mathf.Max(150f, pref.x + 22f), 26f);
            }
            _tooltipObj.SetActive(true);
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
            bool phoneActive)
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
                && phoneActive;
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
            bool invWindowVisible = (entry == null || entry.invWindow == null || (entry.invWindow.IsVisible() && (entry.invWindow.rectTransform == null || entry.invWindow.rectTransform.gameObject.activeInHierarchy)));
            bool backInvWindowVisible = (entry == null || entry.backInvWindow == null || (entry.backInvWindow.IsVisible() && (entry.backInvWindow.rectTransform == null || entry.backInvWindow.rectTransform.gameObject.activeInHierarchy)));
            bool isShootingMode = (sui != null && sui.isShootingMode);
            bool isMagnifyingMode = (sui != null && sui.isMagnifyingMode);
            bool worldInteractCanvasActive = (sui == null || sui.worldInteractCanvas == null || sui.worldInteractCanvas.activeInHierarchy);
            bool inventoryCanvasActive = (sui == null || sui.inventoryCanvas == null || sui.inventoryCanvas.activeInHierarchy);
            bool mainCameraActive = (sui == null || sui.mainCamera == null || sui.mainCamera.activeInHierarchy);
            bool phoneActive = (_phone != null && _phone.gameObject.activeInHierarchy);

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
                phoneActive))
            {
                return false;
            }

            Camera mainCam = (sui != null && sui.mainCamera != null) ? sui.mainCamera.GetComponent<Camera>() : null;
            if (mainCam == null) mainCam = Camera.main;

            Renderer phoneRenderer = _phone.GetComponent<Renderer>();
            if (phoneRenderer != null && !phoneRenderer.enabled) return false;

            CanvasGroup phoneGroup = _phone.GetComponentInParent<CanvasGroup>();
            if (phoneGroup != null && phoneGroup.alpha <= 0.05f) return false;

            Canvas phoneCanvas = _phone.GetComponentInParent<Canvas>();
            if (phoneCanvas != null && !phoneCanvas.enabled) return false;
            bool isOverlayPhone = (phoneCanvas != null && phoneCanvas.renderMode == RenderMode.ScreenSpaceOverlay);

            if (mainCam != null)
            {
                if (!mainCam.enabled || !mainCam.gameObject.activeInHierarchy) return false;

                Camera projCam = mainCam;
                if (!isOverlayPhone && phoneCanvas != null && phoneCanvas.renderMode == RenderMode.ScreenSpaceCamera && phoneCanvas.worldCamera != null)
                {
                    projCam = phoneCanvas.worldCamera;
                    if (!projCam.enabled || !projCam.gameObject.activeInHierarchy) return false;
                }

                if (!isOverlayPhone)
                {
                    Vector3 vp = projCam.WorldToViewportPoint(_phone.transform.position);
                    if (vp.z <= 0f || vp.x < -0.05f || vp.x > 1.05f || vp.y < -0.05f || vp.y > 1.05f)
                    {
                        return false;
                    }

                    if (!_hasHomePhoneVp)
                    {
                        if (vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f)
                        {
                            _homePhoneVp = new Vector2(vp.x, vp.y);
                            _hasHomePhoneVp = true;
                        }
                        else
                        {
                            return false;
                        }
                    }

                    float ax, ay;
                    if (!IsViewportAnchorVisible(BASE_ANCHOR_X, BASE_ANCHOR_Y, _homePhoneVp.x, _homePhoneVp.y, vp.x, vp.y, vp.z, out ax, out ay))
                    {
                        return false;
                    }
                    vpDelta = new Vector2(ax - BASE_ANCHOR_X, ay - BASE_ANCHOR_Y);

                    // If the phone uses a separate screen-space camera from mainCam, also hide when mainCam pans away
                    if (projCam != mainCam)
                    {
                        Vector3 camPos = mainCam.transform.position;
                        if (!_hasHomeCamPos)
                        {
                            _homeCamPos = new Vector2(camPos.x, camPos.y);
                            _hasHomeCamPos = true;
                        }
                        else
                        {
                            float dx = camPos.x - _homeCamPos.x;
                            float dy = camPos.y - _homeCamPos.y;
                            if (dx * dx + dy * dy > 0.25f) return false;
                        }
                    }
                }
                else
                {
                    Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, _phone.transform.position);
                    if (sp.x < -50f || sp.x > Screen.width + 50f || sp.y < -50f || sp.y > Screen.height + 50f)
                    {
                        return false;
                    }

                    Vector3 camPos = mainCam.transform.position;
                    if (!_hasHomeCamPos)
                    {
                        _homeCamPos = new Vector2(camPos.x, camPos.y);
                        _hasHomeCamPos = true;
                    }
                    else
                    {
                        float dx = camPos.x - _homeCamPos.x;
                        float dy = camPos.y - _homeCamPos.y;
                        if (dx * dx + dy * dy > 0.25f) return false;
                    }
                }
            }

            return true;
        }

        private void UpdatePosition(Vector2 vpDelta)
        {
            if (_dockRt == null) return;
            _dockRt.anchorMin = new Vector2(BASE_ANCHOR_X + vpDelta.x, BASE_ANCHOR_Y + vpDelta.y);
            _dockRt.anchorMax = new Vector2(BASE_ANCHOR_X + vpDelta.x, BASE_ANCHOR_Y + vpDelta.y);
            _dockRt.anchoredPosition = new Vector2(ModEntry.OffsetX, ModEntry.OffsetY);
            if (_bottlesRow != null)
            {
                float s = ModEntry.BottleScale;
                _bottlesRow.transform.localScale = new Vector3(s, s, 1f);
            }
        }

        public void ForceRefresh()
        {
            _refreshTimer = 0f;
            RefreshNow();
        }

        private void Update()
        {
            // Animate active spray puffs & bottle press tilt
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _slots.Count; i++)
            {
                PerfumeSlot s = _slots[i];
                if (s.SprayAnimTimer > 0f)
                {
                    s.SprayAnimTimer -= dt;
                    float progress = 1f - Mathf.Clamp01(s.SprayAnimTimer / 0.45f);
                    float tilt = (progress < 0.35f) ? (-10f * (progress / 0.35f)) : (-10f * (1f - (progress - 0.35f) / 0.65f));
                    s.BottleRt.localEulerAngles = new Vector3(0f, 0f, tilt);
                    s.MistRt.anchoredPosition = new Vector2(12f + progress * 34f, 48f + progress * 10f);
                    float scale = 0.7f + progress * 1.1f;
                    s.MistRt.localScale = new Vector3(scale, scale, 1f);
                    float alpha = (1f - progress) * 0.9f;
                    s.MistImage.color = new Color(s.AccentColor.r, s.AccentColor.g, s.AccentColor.b, alpha);

                    if (s.SprayAnimTimer <= 0f)
                    {
                        s.BottleRt.localEulerAngles = Vector3.zero;
                        s.MistImage.gameObject.SetActive(false);
                    }
                }
            }

            _refreshTimer -= dt;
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
                if (_bottlesRow != null && _bottlesRow.activeSelf) _bottlesRow.SetActive(false);
                if (_tooltipObj != null && _tooltipObj.activeSelf) _tooltipObj.SetActive(false);
                return;
            }

            UpdatePosition(vpDelta);
            if (!_wasSceneVisible)
            {
                _wasSceneVisible = true;
                RefreshNow();
            }
            else if (_bottlesRow != null && _bottlesRow.activeSelf != _hasAnyBottles)
            {
                _bottlesRow.SetActive(_hasAnyBottles);
            }
        }

        private void RefreshNow()
        {
            ModEntry.PlaceBeforeWindowRoot(transform);

            Vector2 vpDelta;
            bool visible = EvaluateSceneVisibility(out vpDelta);
            _wasSceneVisible = visible;
            if (!visible)
            {
                if (_bottlesRow != null && _bottlesRow.activeSelf) _bottlesRow.SetActive(false);
                if (_tooltipObj != null && _tooltipObj.activeSelf) _tooltipObj.SetActive(false);
                return;
            }

            UpdatePosition(vpDelta);

            bool alreadyActive;
            bool canSpray = ModEntry.CanSprayCurrentClient(out alreadyActive);
            int shownCount = 0;

            for (int i = 0; i < _slots.Count; i++)
            {
                PerfumeSlot slot = _slots[i];
                GameItem bottle;
                int totalCharges = ModEntry.CountChargesAndBestBottle(slot.PerfumeId, out bottle);
                slot.CachedCharges = totalCharges;
                bool hasAny = (totalCharges > 0 && bottle != null);

                slot.Root.SetActive(hasAny);
                if (!hasAny) continue;

                shownCount++;
                slot.Button.interactable = canSpray;
            }

            _hasAnyBottles = shownCount > 0;
            if (_bottlesRow != null) _bottlesRow.SetActive(_hasAnyBottles);
            if (!_hasAnyBottles && _tooltipObj != null)
            {
                _tooltipObj.SetActive(false);
            }
            else
            {
                RefreshTooltip();
            }
        }
    }

    [HarmonyPatch(typeof(StorePhoneObject), "Start")]
    public static class Patch_StorePhoneStart
    {
        public static void Postfix(StorePhoneObject __instance)
        {
            ModEntry.AttachDockToPhone(__instance);
        }
    }
}
