using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;

namespace JackGameMods.TraditionalChineseTW
{
    public class TraditionalChineseTWMod : IMod
    {
        public const string MOD_ID = "jackgamemods.zh_tw";
        private const string HARMONY_ID = "jackgamemods.zh_tw.harmony";

        internal static bool IsEnabled;
        internal static Harmony HarmonyInstance;
        private static GameObject _hostGo;

        // TableName -> (EntryKey -> zh-TW text)
        internal static Dictionary<string, Dictionary<string, string>> TableMap =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        // Runtime S2TW converter data
        internal static Dictionary<char, char> CharMap = new Dictionary<char, char>();
        internal static Dictionary<string, string> PhraseMap = new Dictionary<string, string>(StringComparer.Ordinal);
        internal static HashSet<char> PhraseFirstChars = new HashSet<char>();
        internal static int MaxPhraseLen = 1;

        // Fast O(1) conversion cache
        private static readonly Dictionary<string, string> _convertCache =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private const int MAX_CACHE_ENTRIES = 4096;

        // Hardcoded English scene labels (e.g., desk security monitor) missing from vanilla StringTables
        internal static readonly Dictionary<string, string> HardcodedEnglishMap =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Suspected criminal activity", "涉嫌犯罪活動" },
                { "Estimated total", "預估總計" },
                { "Operation Progress", "行動進度" },
                { "Investigation progress", "調查進度" },
                { "Projected sentence", "預計刑期" },
                { "Replicant Threat", "改造體威脅" }
            };

        // Track patched StringTables & original values for clean OnDisable restore
        internal static readonly HashSet<int> PatchedTableIds = new HashSet<int>();
        internal static readonly Dictionary<StringTableEntry, string> OriginalEntryValues =
            new Dictionary<StringTableEntry, string>();

        // Custom Traditional Chinese TMP_FontAssets & original FontLoader backups
        internal static TMP_FontAsset TcBodyFont;
        internal static TMP_FontAsset TcHandwrittenFont;
        internal static TMP_FontAsset TcDisplayFont;

        private static TMP_FontAsset _origScFont;
        private static TMP_FontAsset _origScHandwrittenFont;
        private static bool _fontsSwapped;
        private static bool _fallbackRegistered;

        internal static bool NeedsTableScan;
        internal static bool NativeZhTwHit;
        internal static bool DataLoaded;

        private static string _lastStaticCacheLocale;
        private static readonly object[] EmptyArgs = new object[0];

        // Static .cctor localization mappings (all public static fields, zero reflection / caps=none)
        private static readonly string[][] LiquidLocPairs = new string[][]
        {
            new string[] { Liquid.LIQUID_WATER, "liquid_water" },
            new string[] { Liquid.LIQUID_HEAVY_METAL, "liquid_heavy_metal" },
            new string[] { Liquid.LIQUID_ORGANIC_WASTE, "liquid_organic_waste" },
            new string[] { Liquid.LIQUID_MICROPLASTIC, "liquid_microplastic" },
            new string[] { Liquid.LIQUID_MICROBE, "liquid_microbes" },
            new string[] { Liquid.LIQUID_CHEMICAL_CONTAMINANT, "liquid_chemical_contaminant" },
            new string[] { Liquid.LIQUID_PHYSICAL_CONTAMINANT, "liquid_physical_contaminant" },
            new string[] { Liquid.LIQUID_MINERAL, "liquid_mineral" },
            new string[] { Liquid.LIQUID_DREAM_CAP_MUSH, "liquid_dream_cap_mush" },
            new string[] { Liquid.LIQUID_DREAM_CAP_EXTRACT, "liquid_dream_cap_extract" },
            new string[] { Liquid.LIQUID_PLANT_MATTER, "liquid_plant_matter" },
            new string[] { Liquid.LIQUID_ALCOHOL, "liquid_alcohol" },
            new string[] { Liquid.LIQUID_CAFFEINE, "liquid_caffeine" },
            new string[] { Liquid.LIQUID_PROTEIN, "liquid_protein" },
            new string[] { Liquid.LIQUID_FAT, "liquid_fat_oil" },
            new string[] { Liquid.LIQUID_STARCH, "liquid_starch" },
            new string[] { Liquid.LIQUID_SUGAR, "liquid_sugar" },
            new string[] { Liquid.LIQUID_COFFEE_MUSH, "liquid_coffee_bean_mush" },
            new string[] { Liquid.LIQUID_CONTRACEPTIVE, "liquid_contraceptive_hormones" },
            new string[] { Liquid.LIQUID_ZYANIDE, "liquid_zyanide" },
            new string[] { Liquid.LIQUID_NIGHTMARE_EXTRACT, "liquid_nightmare_extract" },
            new string[] { Liquid.LIQUID_NIGHTMARE_CAP_MUSH, "liquid_nightmare_cap_mush" },
            new string[] { Liquid.LIQUID_CHLORINE, "liquid_chlorine" },
            new string[] { Liquid.LIQUID_SYNAPREST, "liquid_synaprest" },
            new string[] { Liquid.LIQUID_FANTA, "liquid_fanta" },
            new string[] { Liquid.LIQUID_METHYLOL, "liquid_n_methylol_base" },
            new string[] { Liquid.LIQUID_REDUCING_AGENT, "liquid_reducing_agent" },
            new string[] { Liquid.LIQUID_ACID, "liquid_acid" },
            new string[] { Liquid.LIQUID_BASE, "liquid_base" },
            new string[] { Liquid.LIQUID_STABILIZING_AGENT, "liquid_stabilizing_agent" },
            new string[] { Liquid.LIQUID_DEBRIS, "liquid_insoluble_debris" },
            new string[] { Liquid.LIQUID_LIPOBOND_AGENT, "liquid_lipobond_agent" },
            new string[] { Liquid.LIQUID_LIVESTOCK_STEROID, "liquid_livestock_steroid" },
            new string[] { Liquid.LIQUID_LIVESTOCK_IMMUNITY, "liquid_livestock_immunity" },
            new string[] { Liquid.LIQUID_WINE_EXTRACT, "liquid_wine_extract" },
            new string[] { Liquid.LIQUID_NOMORE, "liquid_nomore" },
            new string[] { Liquid.LIQUID_CHAR, "liquid_char" },
            new string[] { Liquid.LIQUID_SALTPETER, "liquid_saltpeter" },
            new string[] { Liquid.LIQUID_CATALYTIC_CULTURE, "liquid_catalytic_culture" },
            new string[] { Liquid.LIQUID_SULFUR, "liquid_sulfur" },
            new string[] { Liquid.LIQUID_BLACK_POWDER, "liquid_gunpowder" }
        };

        private static readonly string[][] FeatureCategoryLocPairs = new string[][]
        {
            new string[] { ItemFeatureList.CATEGORY_OPEN_BOX, "item_feature_category_open_box" },
            new string[] { ItemFeatureList.CATEGORY_RUSTED, "item_feature_category_rusted" },
            new string[] { ItemFeatureList.CATEGORY_EXPIRED, "item_feature_category_expired" },
            new string[] { ItemFeatureList.CATEGORY_DENTED, "item_feature_category_dented" },
            new string[] { ItemFeatureList.CATEGORY_INGOT_PURITY, "item_feature_category_ingot_purity" },
            new string[] { ItemFeatureList.CATEGORY_WATER_PURITY, "item_feature_category_water_purity" },
            new string[] { ItemFeatureList.CATEGORY_FRESHNESS, "item_feature_category_freshness" },
            new string[] { ItemFeatureList.CATEGORY_GENUINE_CIGARETTE, "item_feature_category_cigarette" },
            new string[] { ItemFeatureList.CATEGORY_GENUINE_STAMP, "item_feature_category_stamp" },
            new string[] { ItemFeatureList.CATEGORY_GENUINE_INJECTOR, "item_feature_category_injector" },
            new string[] { ItemFeatureList.CATEGORY_MODULE_STUCK, "item_feature_category_module_stuck" },
            new string[] { ItemFeatureList.CATEGORY_FREE, "item_feature_category_free" },
            new string[] { ItemFeatureList.CATEGORY_CHEMICAL_PURITY, "item_feature_category_chemical_purity" },
            new string[] { ItemFeatureList.CATEGORY_SHABBY, "item_feature_category_shabby" },
            new string[] { ItemFeatureList.CATEGORY_SECOND_HAND, "mech_condition_second_hand" }
        };

        private static readonly string[][] ModuleEffectLocTriples = new string[][]
        {
            new string[] { ModuleEffectHelper.MODULE_EFFECT_PREMIUM, "mech_module_effect_premium_name", "mech_module_effect_premium_desc" },
            new string[] { ModuleEffectHelper.MODULE_EFFECT_INFERIOR, "mech_module_effect_inferior_name", "mech_module_effect_inferior_desc" },
            new string[] { ModuleEffectHelper.MODULE_EFFECT_RECEIVER, "mech_module_effect_receiver_name", "mech_module_effect_receiver_desc" },
            new string[] { ModuleEffectHelper.MODULE_EFFECT_TOP_MOUNT, "mech_module_effect_top_mount_name", "mech_module_effect_top_mount_desc" },
            new string[] { ModuleEffectHelper.MODULE_EFFECT_SIDE_MOUNT, "mech_module_effect_side_mount_name", "mech_module_effect_side_mount_desc" },
            new string[] { ModuleEffectHelper.MODULE_EFFECT_OVERVOLTED, "mech_module_effect_overvolted_name", "mech_module_effect_overvolted_desc" },
            new string[] { ModuleEffectHelper.MODULE_EFFECT_DEGRADING, "mech_module_effect_degrading_name", "mech_module_effect_degrading_desc" },
            new string[] { ModuleEffectHelper.MODULE_EFFECT_LEARNING_ALGORITHM, "mech_module_effect_learning_algorithm_name", "mech_module_effect_learning_algorithm_desc" },
            new string[] { ModuleEffectHelper.MODULE_EFFECT_NEGATIVE_FEEDBACK, "mech_module_effect_negative_feedback_name", "mech_module_effect_negative_feedback_desc" },
            new string[] { ModuleEffectHelper.NODE_EFFECT_SUPPORT, "mech_module_effect_support_node_name", "mech_module_effect_support_node_desc" }
        };

        private static readonly string[][] ChemFinisherLocPairs = new string[][]
        {
            new string[] { "dream_dust", "item_dream_dust_name" },
            new string[] { "nightmare_dust", "item_nightmare_dust_name" },
            new string[] { "caffeine_pill", "item_caffeine_pill_name" },
            new string[] { "zyanide_pill", "item_zyanide_pill_name" },
            new string[] { "birth_control_pill", "item_birth_control_pill_name" },
            new string[] { "fanta_pill", "item_fanta_pill_name" },
            new string[] { "pink_alt_injector", "item_pink_alt_injector_name" },
            new string[] { "gun_powder", "item_gun_powder_name" }
        };

        public void Init(ModManifest manifest)
        {
        }

        public void OnEnable()
        {
            IsEnabled = true;
            DataLoaded = false;
            _lastStaticCacheLocale = null;

            try
            {
                EnsureDataLoaded();
                InitFonts();
                ApplyFontsToLoader();

                HarmonyInstance = new Harmony(HARMONY_ID);
                ApplyPatches();

                LocalizationSettings.SelectedLocaleChanged += OnSelectedLocaleChanged;
                SceneManager.sceneLoaded += OnSceneLoaded;

                _hostGo = new GameObject("TraditionalChineseTW_Host");
                UnityEngine.Object.DontDestroyOnLoad(_hostGo);
                _hostGo.AddComponent<TraditionalChineseTWHost>();

                NeedsTableScan = true;
                if (DataLoaded)
                {
                    ScanAndPatchLoadedTables();
                }

                Debug.Log("[TraditionalChineseTW] Enabled (dataLoaded=" + DataLoaded + ").");
            }
            catch (Exception ex)
            {
                Debug.LogError("[TraditionalChineseTW] OnEnable error: " + ex);
            }
        }

        public void OnDisable()
        {
            IsEnabled = false;

            try
            {
                LocalizationSettings.SelectedLocaleChanged -= OnSelectedLocaleChanged;
                SceneManager.sceneLoaded -= OnSceneLoaded;

                if (HarmonyInstance != null)
                {
                    HarmonyInstance.UnpatchAll(HARMONY_ID);
                    HarmonyInstance = null;
                }

                if (_hostGo != null)
                {
                    UnityEngine.Object.Destroy(_hostGo);
                    _hostGo = null;
                }

                RestoreOriginalTables();
                RefreshStaticLocalizedCaches(true);
                RestoreFonts();
                _convertCache.Clear();
                _lastStaticCacheLocale = null;

                Debug.Log("[TraditionalChineseTW] Disabled and restored.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[TraditionalChineseTW] OnDisable error: " + ex);
            }
        }

        private static void ApplyPatches()
        {
            // 1. LocHelper.Get(string table, string key, object[] arguments)
            var locGet = AccessTools.Method(typeof(LocHelper), "Get", new Type[] { typeof(string), typeof(string), typeof(object[]) });
            if (locGet != null)
            {
                HarmonyInstance.Patch(
                    locGet,
                    prefix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "LocHelper_Get_Prefix"),
                    postfix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "LocHelper_Get_Postfix")
                );
            }

            // 2. ModHelper.GetLocalized(string modId, string key, object[] args)
            var modLoc = AccessTools.Method(typeof(ModHelper), "GetLocalized", new Type[] { typeof(string), typeof(string), typeof(object[]) });
            if (modLoc != null)
            {
                HarmonyInstance.Patch(
                    modLoc,
                    prefix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "ModHelper_GetLocalized_Prefix"),
                    postfix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "ModHelper_GetLocalized_Postfix")
                );
            }

            // 3. TMP_Text.set_text / SetText / PopulateTextBackingArray (catches ALL TMP text paths!)
            var tmpSetText = AccessTools.Method(typeof(TMP_Text), "set_text", new Type[] { typeof(string) });
            if (tmpSetText != null)
            {
                HarmonyInstance.Patch(
                    tmpSetText,
                    prefix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "TMP_Text_SetText_Prefix")
                );
            }
            var tmpSetTextMethod = AccessTools.Method(typeof(TMP_Text), "SetText", new Type[] { typeof(string), typeof(bool) });
            if (tmpSetTextMethod != null)
            {
                HarmonyInstance.Patch(
                    tmpSetTextMethod,
                    prefix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "TMP_Text_SetTextMethod_Prefix")
                );
            }
            var popStr = AccessTools.Method(typeof(TMP_Text), "PopulateTextBackingArray", new Type[] { typeof(string) });
            if (popStr != null)
            {
                HarmonyInstance.Patch(
                    popStr,
                    prefix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "TMP_PopulateString_Prefix")
                );
            }
            var popStrRange = AccessTools.Method(typeof(TMP_Text), "PopulateTextBackingArray", new Type[] { typeof(string), typeof(int), typeof(int) });
            if (popStrRange != null)
            {
                HarmonyInstance.Patch(
                    popStrRange,
                    prefix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "TMP_PopulateStringRange_Prefix")
                );
            }

            // 4. MainMenuUIController.HandleLocaleDropdown()
            var handleDropdown = AccessTools.Method(typeof(MainMenuUIController), "HandleLocaleDropdown");
            if (handleDropdown != null)
            {
                HarmonyInstance.Patch(
                    handleDropdown,
                    postfix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "MainMenu_HandleLocaleDropdown_Postfix")
                );
            }

            // 5. FontLoader.Awake() and FontLoader.GetFontByRole(FontRole, Locale)
            var fontAwake = AccessTools.Method(typeof(FontLoader), "Awake");
            if (fontAwake != null)
            {
                HarmonyInstance.Patch(
                    fontAwake,
                    postfix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "FontLoader_Awake_Postfix")
                );
            }
            var fontByRole = AccessTools.Method(typeof(FontLoader), "GetFontByRole", new Type[] { typeof(FontLoader.FontRole), typeof(Locale) });
            if (fontByRole != null)
            {
                HarmonyInstance.Patch(
                    fontByRole,
                    postfix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "FontLoader_GetFontByRole_Postfix")
                );
            }

            // 6. ItemFeature.GetBaseRealDisplay / GetBaseFakeDisplay (for tooltips & third-party mods)
            var featReal = AccessTools.Method(typeof(ItemFeature), "GetBaseRealDisplay");
            if (featReal != null)
            {
                HarmonyInstance.Patch(
                    featReal,
                    postfix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "ItemFeature_Display_Postfix")
                );
            }
            var featFake = AccessTools.Method(typeof(ItemFeature), "GetBaseFakeDisplay");
            if (featFake != null)
            {
                HarmonyInstance.Patch(
                    featFake,
                    postfix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "ItemFeature_Display_Postfix")
                );
            }

            // 7. SaveSlotElement.OnLoadClick & LoadGameUI.OnLoadClicked (suppress zh <-> zh-TW / zh-Hant / zh-CN locale mismatch popup)
            var saveLoadClick = AccessTools.Method(typeof(SaveSlotElement), "OnLoadClick");
            if (saveLoadClick != null)
            {
                HarmonyInstance.Patch(
                    saveLoadClick,
                    prefix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "SaveSlotElement_OnLoadClick_Prefix")
                );
            }
            var loadGameUiClick = AccessTools.Method(typeof(LoadGameUI), "OnLoadClicked", new Type[] { typeof(int), typeof(string), typeof(string) });
            if (loadGameUiClick != null)
            {
                HarmonyInstance.Patch(
                    loadGameUiClick,
                    prefix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "LoadGameUI_OnLoadClicked_Prefix")
                );
            }

            // 8. LocHelper.ResolveStartupLocale (remap leftover zh-TW / zh-Hant from other TC mods -> zh so game won't fall back to English)
            var resolveLocale = AccessTools.Method(typeof(LocHelper), "ResolveStartupLocale");
            if (resolveLocale != null)
            {
                HarmonyInstance.Patch(
                    resolveLocale,
                    postfix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "LocHelper_ResolveStartupLocale_Postfix")
                );
            }

            // 9. RecorderUIManager.RefreshUI (trim stray leading half-width space prepended to CJK dialogue log lines)
            var recorderRefresh = AccessTools.Method(typeof(RecorderUIManager), "RefreshUI");
            if (recorderRefresh != null)
            {
                HarmonyInstance.Patch(
                    recorderRefresh,
                    postfix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "RecorderUIManager_RefreshUI_Postfix")
                );
            }
        }

        internal static bool EnsureDataLoaded()
        {
            if (DataLoaded) return true;
            if (string.IsNullOrEmpty(ModHelper.GetModFolder(MOD_ID)))
                return false;

            LoadDataFiles();
            DataLoaded = true;
            PatchedTableIds.Clear();
            _convertCache.Clear();
            NeedsTableScan = true;

            int entryCount = 0;
            foreach (KeyValuePair<string, Dictionary<string, string>> kv in TableMap)
                entryCount += kv.Value.Count;

            Debug.Log("[TraditionalChineseTW] Data loaded: " + TableMap.Count + " tables (" +
                      entryCount + " entries), " + CharMap.Count + " chars, " + PhraseMap.Count + " phrases.");
            return true;
        }

        private static void LoadDataFiles()
        {
            TableMap.Clear();
            CharMap.Clear();
            PhraseMap.Clear();
            PhraseFirstChars.Clear();
            MaxPhraseLen = 1;

            // Load pre-built vanilla zh-TW tables
            if (ModHelper.ModFileExists(MOD_ID, "data/zh_tw_tables.tsv"))
            {
                string raw = ModHelper.ReadModFileText(MOD_ID, "data/zh_tw_tables.tsv");
                if (!string.IsNullOrEmpty(raw))
                {
                    string[] lines = raw.Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = lines[i];
                        if (string.IsNullOrEmpty(line)) continue;
                        if (line[line.Length - 1] == '\r')
                            line = line.Substring(0, line.Length - 1);
                        if (line.Length == 0) continue;

                        int t1 = line.IndexOf('\t');
                        if (t1 <= 0) continue;
                        int t2 = line.IndexOf('\t', t1 + 1);
                        if (t2 <= t1 + 1) continue;

                        string tname = line.Substring(0, t1);
                        string key = UnescapeTsv(line.Substring(t1 + 1, t2 - t1 - 1));
                        string val = UnescapeTsv(line.Substring(t2 + 1));

                        Dictionary<string, string> tbl;
                        if (!TableMap.TryGetValue(tname, out tbl))
                        {
                            tbl = new Dictionary<string, string>(StringComparer.Ordinal);
                            TableMap[tname] = tbl;
                        }
                        tbl[key] = val;
                    }
                }
            }
            else
            {
                Debug.LogWarning("[TraditionalChineseTW] Missing data/zh_tw_tables.tsv");
            }

            // Load runtime S2TW dictionary (for other mods & future vanilla updates)
            if (ModHelper.ModFileExists(MOD_ID, "data/s2tw_dict.tsv"))
            {
                string raw = ModHelper.ReadModFileText(MOD_ID, "data/s2tw_dict.tsv");
                if (!string.IsNullOrEmpty(raw))
                {
                    string[] lines = raw.Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = lines[i];
                        if (string.IsNullOrEmpty(line)) continue;
                        if (line[line.Length - 1] == '\r')
                            line = line.Substring(0, line.Length - 1);
                        if (line.Length < 5) continue;

                        char kind = line[0];
                        if (line[1] != '\t') continue;
                        int t2 = line.IndexOf('\t', 2);
                        if (t2 <= 2) continue;

                        string src = UnescapeTsv(line.Substring(2, t2 - 2));
                        string dst = UnescapeTsv(line.Substring(t2 + 1));
                        if (string.IsNullOrEmpty(src)) continue;

                        if (kind == 'C' && src.Length == 1 && dst.Length == 1)
                        {
                            CharMap[src[0]] = dst[0];
                        }
                        else if (kind == 'P' && src.Length >= 2)
                        {
                            PhraseMap[src] = dst;
                            PhraseFirstChars.Add(src[0]);
                            if (src.Length > MaxPhraseLen && src.Length <= 16)
                                MaxPhraseLen = src.Length;
                        }
                    }
                }
            }
            else
            {
                Debug.LogWarning("[TraditionalChineseTW] Missing data/s2tw_dict.tsv");
            }
        }

        private static string UnescapeTsv(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('\\') < 0)
                return s;

            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char next = s[i + 1];
                    if (next == 'n') { sb.Append('\n'); i++; continue; }
                    if (next == 't') { sb.Append('\t'); i++; continue; }
                    if (next == '\\') { sb.Append('\\'); i++; continue; }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        internal static bool IsAnyChineseLocaleCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return false;
            return code.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsZhLocaleCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return false;
            return string.Equals(code, "zh", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(code, "zh-Hans", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(code, "zh-CN", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool ContainsCjk(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= '\u4E00' && c <= '\u9FFF')
                    return true;
            }
            return false;
        }

        internal static bool IsActiveZh()
        {
            if (!IsEnabled) return false;
            try
            {
                if (!LocalizationSettings.InitializationOperation.IsDone)
                    return false;
                Locale loc = LocalizationSettings.SelectedLocale;
                if (loc == null) return false;
                return IsZhLocaleCode(loc.Identifier.Code);
            }
            catch
            {
                return false;
            }
        }

        internal static string ConvertS2TW(string input)
        {
            if (string.IsNullOrEmpty(input))
                return input;

            // Check hardcoded English scene labels (exact trimmed match)
            string trimmed = input.Trim();
            string hardTw;
            if (trimmed.Length > 0 && trimmed.Length <= 48 && HardcodedEnglishMap.TryGetValue(trimmed, out hardTw))
            {
                return hardTw;
            }

            // Instant fast-path: skip pure ASCII / Latin / numeric strings
            bool hasCjkOrQuote = false;
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if ((c >= '\u4E00' && c <= '\u9FFF') ||
                    c == '\u201C' || c == '\u201D' || c == '\u2018' || c == '\u2019')
                {
                    hasCjkOrQuote = true;
                    break;
                }
            }
            if (!hasCjkOrQuote)
                return input;

            string cached;
            if (_convertCache.TryGetValue(input, out cached))
                return cached;

            StringBuilder sb = new StringBuilder(input.Length);
            int len = input.Length;
            int idx = 0;

            while (idx < len)
            {
                char c = input[idx];

                // Preserve Unity rich text tags <...> untouched
                if (c == '<')
                {
                    int close = input.IndexOf('>', idx + 1);
                    if (close > idx && close - idx <= 64)
                    {
                        sb.Append(input, idx, close - idx + 1);
                        idx = close + 1;
                        continue;
                    }
                }

                // Taiwan quotation marks
                if (c == '\u201C') { sb.Append('\u300C'); idx++; continue; }
                if (c == '\u201D') { sb.Append('\u300D'); idx++; continue; }
                if (c == '\u2018') { sb.Append('\u300E'); idx++; continue; }
                if (c == '\u2019') { sb.Append('\u300F'); idx++; continue; }

                // Greedy longest-match phrase conversion
                if (PhraseFirstChars.Contains(c))
                {
                    int maxL = len - idx;
                    if (maxL > MaxPhraseLen) maxL = MaxPhraseLen;

                    bool matched = false;
                    for (int l = maxL; l >= 2; l--)
                    {
                        string sub = input.Substring(idx, l);
                        string rep;
                        if (PhraseMap.TryGetValue(sub, out rep))
                        {
                            sb.Append(rep);
                            idx += l;
                            matched = true;
                            break;
                        }
                    }
                    if (matched) continue;
                }

                // Single-char S2TW mapping
                char mapped;
                if (CharMap.TryGetValue(c, out mapped))
                {
                    sb.Append(mapped);
                }
                else
                {
                    sb.Append(c);
                }
                idx++;
            }

            string result = sb.ToString();
            if (_convertCache.Count >= MAX_CACHE_ENTRIES)
                _convertCache.Clear();
            _convertCache[input] = result;
            return result;
        }

        internal static void ScanAndPatchLoadedTables()
        {
            if (!IsEnabled) return;

            StringTable[] tables = Resources.FindObjectsOfTypeAll<StringTable>();
            if (tables == null || tables.Length == 0) return;

            bool anyPatched = false;
            for (int i = 0; i < tables.Length; i++)
            {
                if (PatchStringTable(tables[i]))
                    anyPatched = true;
            }

            if (anyPatched && IsActiveZh())
            {
                RefreshActiveLocalizers();
                RefreshStaticLocalizedCaches(true);
            }
            else if (IsActiveZh())
            {
                RefreshStaticLocalizedCaches(false);
            }

            if (IsActiveZh())
            {
                ScanAndTranslateSceneTexts();
            }
            RenameLocaleDropdownIfPresent();
        }

        private static string SafeLocMechanic(string key, string fallback)
        {
            try
            {
                string val = LocHelper.GetLocalizedMechanic(key, EmptyArgs);
                if (!string.IsNullOrEmpty(val) && !string.Equals(val, key, StringComparison.Ordinal))
                    return val;
            }
            catch { }
            return fallback;
        }

        private static string SafeLocItem(string key, string fallback)
        {
            try
            {
                string val = LocHelper.GetLocalizedItem(key, EmptyArgs);
                if (!string.IsNullOrEmpty(val) && !string.Equals(val, key, StringComparison.Ordinal))
                    return val;
            }
            catch { }
            return fallback;
        }

        // Refresh vanilla static .cctor caches that do not subscribe to SelectedLocaleChanged
        internal static void RefreshStaticLocalizedCaches(bool force)
        {
            Locale loc = null;
            try
            {
                if (!LocalizationSettings.InitializationOperation.IsDone)
                    return;
                loc = LocalizationSettings.SelectedLocale;
            }
            catch { }
            if (loc == null) return;

            string code = loc.Identifier.Code;
            if (!force && string.Equals(_lastStaticCacheLocale, code, StringComparison.Ordinal))
                return;
            _lastStaticCacheLocale = code;

            // 1. WaterFeatureHelper water grade display labels
            try
            {
                WaterFeatureHelper.PURE_WATER_DISPLAY = SafeLocMechanic("mech_condition_pure_water", WaterFeatureHelper.PURE_WATER_DISPLAY);
                WaterFeatureHelper.HIGH_QUALITY_WATER_DISPLAY = SafeLocMechanic("mech_condition_high_quality_water", WaterFeatureHelper.HIGH_QUALITY_WATER_DISPLAY);
                WaterFeatureHelper.BASE_WATER_DISPLAY = SafeLocMechanic("mech_condition_basewater", WaterFeatureHelper.BASE_WATER_DISPLAY);
                WaterFeatureHelper.GHOSTWATER_DISPLAY = SafeLocMechanic("mech_condition_ghostwater", WaterFeatureHelper.GHOSTWATER_DISPLAY);
                WaterFeatureHelper.RUST_WATER_DISPLAY = SafeLocMechanic("mech_condition_rustwater", WaterFeatureHelper.RUST_WATER_DISPLAY);
                WaterFeatureHelper.GUTTERFLOW_WATER_DISPLAY = SafeLocMechanic("mech_condition_gutterflow", WaterFeatureHelper.GUTTERFLOW_WATER_DISPLAY);
                if (WaterFeatureHelper.WATER_DISPLAY != null && WaterFeatureHelper.WATER_DISPLAY.Length >= 6)
                {
                    WaterFeatureHelper.WATER_DISPLAY[0] = WaterFeatureHelper.PURE_WATER_DISPLAY;
                    WaterFeatureHelper.WATER_DISPLAY[1] = WaterFeatureHelper.HIGH_QUALITY_WATER_DISPLAY;
                    WaterFeatureHelper.WATER_DISPLAY[2] = WaterFeatureHelper.BASE_WATER_DISPLAY;
                    WaterFeatureHelper.WATER_DISPLAY[3] = WaterFeatureHelper.GHOSTWATER_DISPLAY;
                    WaterFeatureHelper.WATER_DISPLAY[4] = WaterFeatureHelper.RUST_WATER_DISPLAY;
                    WaterFeatureHelper.WATER_DISPLAY[5] = WaterFeatureHelper.GUTTERFLOW_WATER_DISPLAY;
                }
            }
            catch { }

            // 2. Liquid.LiquidDict (in-place update keeps Liquids / IngestableLiquids references intact)
            try
            {
                if (Liquid.LiquidDict != null)
                {
                    for (int i = 0; i < LiquidLocPairs.Length; i++)
                    {
                        Liquid liq;
                        if (Liquid.LiquidDict.TryGetValue(LiquidLocPairs[i][0], out liq) && liq != null)
                        {
                            liq.displayName = SafeLocMechanic(LiquidLocPairs[i][1], liq.displayName);
                        }
                    }
                }
            }
            catch { }

            // 3. ItemFeatureList.CategoryNames
            try
            {
                if (ItemFeatureList.CategoryNames != null)
                {
                    for (int i = 0; i < FeatureCategoryLocPairs.Length; i++)
                    {
                        string catKey = FeatureCategoryLocPairs[i][0];
                        string oldVal;
                        if (ItemFeatureList.CategoryNames.TryGetValue(catKey, out oldVal))
                        {
                            ItemFeatureList.CategoryNames[catKey] = SafeLocMechanic(FeatureCategoryLocPairs[i][1], oldVal);
                        }
                    }
                }
            }
            catch { }

            // 4. ModuleEffectHelper.moduleEffects
            try
            {
                if (ModuleEffectHelper.moduleEffects != null)
                {
                    for (int i = 0; i < ModuleEffectLocTriples.Length; i++)
                    {
                        ModuleEffectHelper.ModuleEffect eff;
                        if (ModuleEffectHelper.moduleEffects.TryGetValue(ModuleEffectLocTriples[i][0], out eff) && eff != null)
                        {
                            eff.displayName = SafeLocMechanic(ModuleEffectLocTriples[i][1], eff.displayName);
                            eff.description = SafeLocMechanic(ModuleEffectLocTriples[i][2], eff.description);
                        }
                    }
                }
            }
            catch { }

            // 5. ChemFinisherRecipe.chemFinisherRecipes
            try
            {
                List<ChemFinisherRecipe> recipes = ChemFinisherRecipe.chemFinisherRecipes;
                if (recipes != null)
                {
                    for (int i = 0; i < recipes.Count; i++)
                    {
                        ChemFinisherRecipe rec = recipes[i];
                        if (rec == null || string.IsNullOrEmpty(rec.identifier)) continue;
                        for (int j = 0; j < ChemFinisherLocPairs.Length; j++)
                        {
                            if (string.Equals(rec.identifier, ChemFinisherLocPairs[j][0], StringComparison.Ordinal))
                            {
                                rec.displayName = SafeLocItem(ChemFinisherLocPairs[j][1], rec.displayName);
                                break;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        internal static void RenameLocaleDropdownIfPresent()
        {
            try
            {
                MainMenuUIController mm = MainMenuUIController.Instance;
                if (mm != null)
                {
                    RenameLocaleDropdown(mm.localeDropdown);
                }
            }
            catch { }
        }

        internal static void RenameLocaleDropdown(TMP_Dropdown dd)
        {
            if (dd == null || dd.options == null) return;
            bool changed = false;
            for (int i = 0; i < dd.options.Count; i++)
            {
                TMP_Dropdown.OptionData opt = dd.options[i];
                if (opt != null && !string.IsNullOrEmpty(opt.text))
                {
                    string trimmed = opt.text.Trim();
                    if (trimmed.IndexOf("Simplified Chinese", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        trimmed.IndexOf("简体中文", StringComparison.Ordinal) >= 0 ||
                        trimmed.IndexOf("簡體中文", StringComparison.Ordinal) >= 0 ||
                        string.Equals(trimmed, "中文", StringComparison.Ordinal))
                    {
                        opt.text = "繁體中文";
                        changed = true;
                    }
                }
            }
            if (changed)
            {
                dd.RefreshShownValue();
            }
        }

        internal static void ScanAndTranslateSceneTexts()
        {
            try
            {
                TMP_Text[] allTexts = UnityEngine.Object.FindObjectsOfType<TMP_Text>(true);
                if (allTexts == null) return;
                for (int i = 0; i < allTexts.Length; i++)
                {
                    TMP_Text t = allTexts[i];
                    if (t == null) continue;
                    string cur = t.text;
                    if (string.IsNullOrEmpty(cur)) continue;
                    string conv = ConvertS2TW(cur);
                    if (!string.Equals(cur, conv, StringComparison.Ordinal))
                    {
                        t.text = conv;
                    }
                }
            }
            catch { }
        }

        internal static bool PatchStringTable(StringTable table)
        {
            if (table == null) return false;
            int id = table.GetInstanceID();
            if (PatchedTableIds.Contains(id)) return false;
            if (!IsZhLocaleCode(table.LocaleIdentifier.Code)) return false;

            PatchedTableIds.Add(id);

            string tname = table.TableCollectionName;
            Dictionary<string, string> twTable;
            TableMap.TryGetValue(tname, out twTable);

            int patchedCount = 0;
            HashSet<string> existingKeys = new HashSet<string>(StringComparer.Ordinal);

            foreach (StringTableEntry entry in table.Values)
            {
                if (entry == null) continue;
                string key = entry.Key;
                if (!string.IsNullOrEmpty(key))
                    existingKeys.Add(key);

                string orig = entry.Value;
                if (!OriginalEntryValues.ContainsKey(entry))
                    OriginalEntryValues[entry] = orig;

                string tw;
                if (twTable != null && !string.IsNullOrEmpty(key) && twTable.TryGetValue(key, out tw))
                {
                    if (!string.Equals(orig, tw, StringComparison.Ordinal))
                    {
                        entry.Value = tw;
                        patchedCount++;
                    }
                }
                else if (!string.IsNullOrEmpty(orig))
                {
                    // Future-proof fallback for newly added vanilla keys
                    string conv = ConvertS2TW(orig);
                    if (!string.Equals(orig, conv, StringComparison.Ordinal))
                    {
                        entry.Value = conv;
                        patchedCount++;
                    }
                }
            }

            // Fill in any keys missing from vanilla zh table (e.g., door_agoraphobia, perk_agoraphobia_desc)
            if (twTable != null)
            {
                foreach (KeyValuePair<string, string> kv in twTable)
                {
                    if (!existingKeys.Contains(kv.Key))
                    {
                        try
                        {
                            StringTableEntry added = table.AddEntry(kv.Key, kv.Value);
                            if (added != null && !OriginalEntryValues.ContainsKey(added))
                                OriginalEntryValues[added] = "";
                            patchedCount++;
                        }
                        catch
                        {
                            // Ignore if shared data doesn't contain the key
                        }
                    }
                }
            }

            if (patchedCount > 0)
            {
                Debug.Log("[TraditionalChineseTW] Patched StringTable '" + tname + "' (" + patchedCount + " entries).");
            }
            return patchedCount > 0;
        }

        private static void RefreshActiveLocalizers()
        {
            LocalizeStringEvent[] events = UnityEngine.Object.FindObjectsOfType<LocalizeStringEvent>();
            if (events != null)
            {
                for (int i = 0; i < events.Length; i++)
                {
                    if (events[i] != null && events[i].isActiveAndEnabled)
                    {
                        try { events[i].RefreshString(); } catch { }
                    }
                }
            }

            DropdownLocalizer[] dds = UnityEngine.Object.FindObjectsOfType<DropdownLocalizer>();
            if (dds != null)
            {
                for (int i = 0; i < dds.Length; i++)
                {
                    if (dds[i] != null && dds[i].isActiveAndEnabled)
                    {
                        try { dds[i].UpdateOptions(); } catch { }
                    }
                }
            }
        }

        private static void RestoreOriginalTables()
        {
            foreach (KeyValuePair<StringTableEntry, string> kv in OriginalEntryValues)
            {
                if (kv.Key != null)
                {
                    try { kv.Key.Value = kv.Value; } catch { }
                }
            }
            OriginalEntryValues.Clear();
            PatchedTableIds.Clear();
        }

        private static void InitFonts()
        {
            if (TcBodyFont == null)
            {
                TcBodyFont = CreateOsTmpFont(
                    new string[]
                    {
                        "Noto Sans TC", "Noto Sans CJK TC", "Source Han Sans TC",
                        "Microsoft JhengHei", "PingFang TC", "Heiti TC",
                        "WenQuanYi Zen Hei", "Droid Sans Fallback"
                    },
                    44,
                    "TraditionalChineseTW_Body"
                );
            }

            if (TcHandwrittenFont == null)
            {
                TcHandwrittenFont = CreateOsTmpFont(
                    new string[]
                    {
                        "DFKai-SB", "BiauKaiTC", "BiauKai",
                        "Noto Serif TC", "Noto Serif CJK TC", "Source Han Serif TC",
                        "Microsoft JhengHei", "PingFang TC", "Noto Sans CJK TC"
                    },
                    44,
                    "TraditionalChineseTW_Handwritten"
                );
            }

            if (TcDisplayFont == null)
            {
                TcDisplayFont = CreateOsTmpFont(
                    new string[]
                    {
                        "Microsoft JhengHei Bold", "Noto Sans TC Bold", "Noto Sans CJK TC Bold",
                        "Noto Sans TC", "Noto Sans CJK TC", "Microsoft JhengHei",
                        "PingFang TC", "Source Han Sans TC"
                    },
                    44,
                    "TraditionalChineseTW_Display"
                );
            }

            RegisterFallbackFont();
        }

        private static TMP_FontAsset CreateOsTmpFont(string[] osNames, int pointSize, string assetName)
        {
            try
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(osNames, pointSize);
                if (osFont == null) return null;

                TMP_FontAsset tmpFont = TMP_FontAsset.CreateFontAsset(osFont);
                if (tmpFont == null) return null;

                tmpFont.name = assetName;
                UnityEngine.Object.DontDestroyOnLoad(tmpFont);
                if (tmpFont.material != null)
                    UnityEngine.Object.DontDestroyOnLoad(tmpFont.material);
                return tmpFont;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TraditionalChineseTW] Failed to create OS font '" + assetName + "': " + ex.Message);
                return null;
            }
        }

        private static void RegisterFallbackFont()
        {
            if (_fallbackRegistered || TcBodyFont == null) return;
            try
            {
                List<TMP_FontAsset> list = TMP_Settings.fallbackFontAssets;
                if (list != null && !list.Contains(TcBodyFont))
                {
                    list.Insert(0, TcBodyFont);
                    _fallbackRegistered = true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TraditionalChineseTW] Fallback font registration failed: " + ex.Message);
            }
        }

        internal static void ApplyFontsToLoader()
        {
            FontLoader loader = FontLoader.Instance;
            if (loader == null || TcBodyFont == null) return;

            if (!_fontsSwapped)
            {
                _origScFont = loader.simplifiedChineseFont;
                _origScHandwrittenFont = loader.simplifiedChineseHandwrittenFont;
                _fontsSwapped = true;
            }

            loader.simplifiedChineseFont = TcBodyFont;
            if (TcHandwrittenFont != null)
                loader.simplifiedChineseHandwrittenFont = TcHandwrittenFont;

            // Keep TC body & original SC fonts as fallbacks on all three custom fonts to prevent missing glyphs
            EnsureFontFallback(TcBodyFont, _origScFont);
            EnsureFontFallback(TcDisplayFont, TcBodyFont);
            EnsureFontFallback(TcDisplayFont, _origScFont);
            EnsureFontFallback(TcHandwrittenFont, TcBodyFont);
            EnsureFontFallback(TcHandwrittenFont, _origScHandwrittenFont);
            EnsureFontFallback(TcHandwrittenFont, _origScFont);
        }

        private static void EnsureFontFallback(TMP_FontAsset target, TMP_FontAsset fallback)
        {
            if (target == null || fallback == null || object.ReferenceEquals(target, fallback))
                return;
            if (target.fallbackFontAssetTable == null)
                target.fallbackFontAssetTable = new List<TMP_FontAsset>();
            if (!target.fallbackFontAssetTable.Contains(fallback))
                target.fallbackFontAssetTable.Add(fallback);
        }

        private static void RestoreFonts()
        {
            try
            {
                if (_fallbackRegistered && TcBodyFont != null)
                {
                    List<TMP_FontAsset> list = TMP_Settings.fallbackFontAssets;
                    if (list != null)
                        list.Remove(TcBodyFont);
                    _fallbackRegistered = false;
                }

                if (_fontsSwapped && FontLoader.Instance != null)
                {
                    if (_origScFont != null)
                        FontLoader.Instance.simplifiedChineseFont = _origScFont;
                    if (_origScHandwrittenFont != null)
                        FontLoader.Instance.simplifiedChineseHandwrittenFont = _origScHandwrittenFont;
                    _fontsSwapped = false;
                }

                if (TcBodyFont != null) { UnityEngine.Object.Destroy(TcBodyFont); TcBodyFont = null; }
                if (TcHandwrittenFont != null) { UnityEngine.Object.Destroy(TcHandwrittenFont); TcHandwrittenFont = null; }
                if (TcDisplayFont != null) { UnityEngine.Object.Destroy(TcDisplayFont); TcDisplayFont = null; }
            }
            catch { }
        }

        private static void OnSelectedLocaleChanged(Locale newLocale)
        {
            NeedsTableScan = true;
            if (newLocale != null && IsZhLocaleCode(newLocale.Identifier.Code))
            {
                ApplyFontsToLoader();
                ScanAndPatchLoadedTables();
                RefreshStaticLocalizedCaches(true);
            }
            else if (newLocale != null)
            {
                RefreshStaticLocalizedCaches(true);
            }
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            NeedsTableScan = true;
            ApplyFontsToLoader();
        }
    }

    internal class TraditionalChineseTWHost : MonoBehaviour
    {
        private float _nextScanTime;
        private int _startupScansRemaining = 12;

        private void Update()
        {
            if (!TraditionalChineseTWMod.IsEnabled) return;

            if (!TraditionalChineseTWMod.DataLoaded)
            {
                if (TraditionalChineseTWMod.EnsureDataLoaded())
                {
                    TraditionalChineseTWMod.ApplyFontsToLoader();
                    TraditionalChineseTWMod.ScanAndPatchLoadedTables();
                }
                return;
            }

            float now = Time.unscaledTime;
            if (TraditionalChineseTWMod.NeedsTableScan || (_startupScansRemaining > 0 && now >= _nextScanTime))
            {
                TraditionalChineseTWMod.NeedsTableScan = false;
                _nextScanTime = now + 0.5f;
                if (_startupScansRemaining > 0) _startupScansRemaining--;

                TraditionalChineseTWMod.ApplyFontsToLoader();
                TraditionalChineseTWMod.ScanAndPatchLoadedTables();
            }
        }
    }

    internal static class TraditionalChineseTWPatches
    {
        internal static void LocHelper_Get_Prefix(string table)
        {
            try
            {
                if (!TraditionalChineseTWMod.IsActiveZh()) return;
                if (!TraditionalChineseTWMod.DataLoaded)
                    TraditionalChineseTWMod.EnsureDataLoaded();
                if (string.IsNullOrEmpty(table)) return;

                // Ensure the requested StringTable is patched before formatting
                Locale loc = LocalizationSettings.SelectedLocale;
                if (loc != null)
                {
                    StringTable st = LocalizationSettings.StringDatabase.GetTable(table, loc);
                    if (st != null && !TraditionalChineseTWMod.PatchedTableIds.Contains(st.GetInstanceID()))
                    {
                        TraditionalChineseTWMod.PatchStringTable(st);
                    }
                }
            }
            catch { }
        }

        internal static void LocHelper_Get_Postfix(ref string __result)
        {
            try
            {
                if (!TraditionalChineseTWMod.IsActiveZh()) return;
                if (string.IsNullOrEmpty(__result)) return;
                __result = TraditionalChineseTWMod.ConvertS2TW(__result);
            }
            catch { }
        }

        internal static bool ModHelper_GetLocalized_Prefix(string modId, string key, object[] args, ref string __result)
        {
            try
            {
                TraditionalChineseTWMod.NativeZhTwHit = false;
                if (!TraditionalChineseTWMod.IsActiveZh()) return true;
                if (string.IsNullOrEmpty(modId) || string.IsNullOrEmpty(key)) return true;

                List<LoadedMod> mods = ModLoader.Mods;
                if (mods == null) return true;
                LoadedMod target = null;
                for (int i = 0; i < mods.Count; i++)
                {
                    if (mods[i] != null && mods[i].Manifest != null &&
                        string.Equals(mods[i].Manifest.ID, modId, StringComparison.Ordinal))
                    {
                        target = mods[i];
                        break;
                    }
                }

                if (target == null || target.Localization == null) return true;

                Dictionary<string, string> twDict;
                if (!target.Localization.TryGetValue("zh-TW", out twDict) &&
                    !target.Localization.TryGetValue("zh_TW", out twDict))
                {
                    return true;
                }

                string raw;
                if (twDict == null || !twDict.TryGetValue(key, out raw))
                    return true;

                if (args != null && args.Length > 0)
                {
                    try { __result = string.Format(raw, args); }
                    catch { __result = raw; }
                }
                else
                {
                    __result = raw;
                }

                TraditionalChineseTWMod.NativeZhTwHit = true;
                return false;
            }
            catch
            {
                TraditionalChineseTWMod.NativeZhTwHit = false;
                return true;
            }
        }

        internal static void ModHelper_GetLocalized_Postfix(ref string __result)
        {
            try
            {
                if (TraditionalChineseTWMod.NativeZhTwHit)
                {
                    TraditionalChineseTWMod.NativeZhTwHit = false;
                    return;
                }
                if (!TraditionalChineseTWMod.IsActiveZh()) return;
                if (string.IsNullOrEmpty(__result)) return;

                __result = TraditionalChineseTWMod.ConvertS2TW(__result);
            }
            catch { }
        }

        internal static void TMP_Text_SetText_Prefix(ref string value)
        {
            try
            {
                if (!TraditionalChineseTWMod.IsActiveZh()) return;
                if (string.IsNullOrEmpty(value)) return;
                value = TraditionalChineseTWMod.ConvertS2TW(value);
            }
            catch { }
        }

        internal static void TMP_Text_SetTextMethod_Prefix(ref string sourceText)
        {
            try
            {
                if (!TraditionalChineseTWMod.IsActiveZh()) return;
                if (string.IsNullOrEmpty(sourceText)) return;
                sourceText = TraditionalChineseTWMod.ConvertS2TW(sourceText);
            }
            catch { }
        }

        internal static void TMP_PopulateString_Prefix(ref string sourceText)
        {
            try
            {
                if (!TraditionalChineseTWMod.IsActiveZh()) return;
                if (string.IsNullOrEmpty(sourceText)) return;
                sourceText = TraditionalChineseTWMod.ConvertS2TW(sourceText);
            }
            catch { }
        }

        internal static void TMP_PopulateStringRange_Prefix(ref string sourceText, ref int start, ref int length)
        {
            try
            {
                if (!TraditionalChineseTWMod.IsActiveZh()) return;
                if (string.IsNullOrEmpty(sourceText) || length <= 0) return;
                if (start == 0 && length == sourceText.Length)
                {
                    string conv = TraditionalChineseTWMod.ConvertS2TW(sourceText);
                    if (!object.ReferenceEquals(conv, sourceText))
                    {
                        sourceText = conv;
                        length = conv.Length;
                    }
                }
            }
            catch { }
        }

        internal static void ItemFeature_Display_Postfix(ref string __result)
        {
            try
            {
                if (!TraditionalChineseTWMod.IsActiveZh()) return;
                if (string.IsNullOrEmpty(__result)) return;
                __result = TraditionalChineseTWMod.ConvertS2TW(__result);
            }
            catch { }
        }

        internal static void FontLoader_GetFontByRole_Postfix(FontLoader.FontRole role, Locale locale, ref TMP_FontAsset __result)
        {
            try
            {
                if (!TraditionalChineseTWMod.IsEnabled) return;
                if (locale == null || !TraditionalChineseTWMod.IsZhLocaleCode(locale.Identifier.Code)) return;

                if (role == FontLoader.FontRole.Caveat)
                {
                    if (TraditionalChineseTWMod.TcHandwrittenFont != null)
                        __result = TraditionalChineseTWMod.TcHandwrittenFont;
                }
                else if (role == FontLoader.FontRole.Lubrifont ||
                         role == FontLoader.FontRole.Tektur ||
                         role == FontLoader.FontRole.Tektur_Bold ||
                         role == FontLoader.FontRole.Noto_Sans_Bold ||
                         role == FontLoader.FontRole.Noto_Serif_Bold)
                {
                    if (TraditionalChineseTWMod.TcDisplayFont != null)
                        __result = TraditionalChineseTWMod.TcDisplayFont;
                }
                else
                {
                    if (TraditionalChineseTWMod.TcBodyFont != null)
                        __result = TraditionalChineseTWMod.TcBodyFont;
                }
            }
            catch { }
        }

        internal static void MainMenu_HandleLocaleDropdown_Postfix(MainMenuUIController __instance)
        {
            if (!TraditionalChineseTWMod.IsEnabled || __instance == null) return;
            try
            {
                TraditionalChineseTWMod.RenameLocaleDropdown(__instance.localeDropdown);
            }
            catch { }
        }

        internal static void FontLoader_Awake_Postfix()
        {
            try
            {
                if (!TraditionalChineseTWMod.IsEnabled) return;
                TraditionalChineseTWMod.ApplyFontsToLoader();
            }
            catch { }
        }

        internal static void SaveSlotElement_OnLoadClick_Prefix(SaveSlotElement __instance)
        {
            try
            {
                if (!TraditionalChineseTWMod.IsActiveZh() || __instance == null) return;
                if (TraditionalChineseTWMod.IsAnyChineseLocaleCode(__instance.startLocale))
                {
                    string cur = LocHelper.GetCurrentLocaleCode();
                    if (!string.IsNullOrEmpty(cur))
                    {
                        __instance.startLocale = cur;
                    }
                }
            }
            catch { }
        }

        internal static void LoadGameUI_OnLoadClicked_Prefix(int slotId)
        {
            try
            {
                if (!TraditionalChineseTWMod.IsActiveZh()) return;
                SavePreviewData data = SaveUIManager.GetPreview(slotId);
                if (data != null && TraditionalChineseTWMod.IsAnyChineseLocaleCode(data.startLocale))
                {
                    string cur = LocHelper.GetCurrentLocaleCode();
                    if (!string.IsNullOrEmpty(cur))
                    {
                        data.startLocale = cur;
                    }
                }
            }
            catch { }
        }

        internal static void LocHelper_ResolveStartupLocale_Postfix(ref string __result)
        {
            try
            {
                if (!TraditionalChineseTWMod.IsEnabled) return;
                if (TraditionalChineseTWMod.IsAnyChineseLocaleCode(__result) &&
                    !string.Equals(__result, "zh", StringComparison.Ordinal))
                {
                    __result = "zh";
                }
            }
            catch { }
        }

        internal static void RecorderUIManager_RefreshUI_Postfix(RecorderUIManager __instance)
        {
            if (!TraditionalChineseTWMod.IsActiveZh() || __instance == null || __instance.ScrollViewContent == null)
                return;

            try
            {
                TextMeshProUGUI[] labels = __instance.ScrollViewContent.GetComponentsInChildren<TextMeshProUGUI>(false);
                if (labels == null) return;
                for (int i = 0; i < labels.Length; i++)
                {
                    TextMeshProUGUI label = labels[i];
                    if (label == null) continue;
                    string s = label.text;
                    if (!string.IsNullOrEmpty(s) && s.Length > 1 && s[0] == ' ' && TraditionalChineseTWMod.ContainsCjk(s))
                    {
                        label.text = s.Substring(1);
                    }
                }
            }
            catch { }
        }
    }
}
