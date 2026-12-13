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

        public void Init(ModManifest manifest)
        {
        }

        public void OnEnable()
        {
            IsEnabled = true;
            DataLoaded = false;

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
                RestoreFonts();
                _convertCache.Clear();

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

            // 7. SaveSlotElement.OnLoadClick (suppress zh <-> zh-TW / zh-Hant / zh-CN locale mismatch popup)
            var saveLoadClick = AccessTools.Method(typeof(SaveSlotElement), "OnLoadClick");
            if (saveLoadClick != null)
            {
                HarmonyInstance.Patch(
                    saveLoadClick,
                    prefix: new HarmonyMethod(typeof(TraditionalChineseTWPatches), "SaveSlotElement_OnLoadClick_Prefix")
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

        internal static bool IsActiveZh()
        {
            if (!IsEnabled) return false;
            Locale loc = LocalizationSettings.SelectedLocale;
            if (loc == null) return false;
            return IsZhLocaleCode(loc.Identifier.Code);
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
            }

            if (IsActiveZh())
            {
                ScanAndTranslateSceneTexts();
            }
            RenameLocaleDropdownIfPresent();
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
                    new string[] { "Noto Sans TC", "Microsoft JhengHei", "PingFang TC", "Source Han Sans TC" },
                    44,
                    "TraditionalChineseTW_Body"
                );
            }

            if (TcHandwrittenFont == null)
            {
                TcHandwrittenFont = CreateOsTmpFont(
                    new string[] { "DFKai-SB", "BiauKai", "Noto Serif TC", "Microsoft JhengHei" },
                    44,
                    "TraditionalChineseTW_Handwritten"
                );
            }

            if (TcDisplayFont == null)
            {
                TcDisplayFont = CreateOsTmpFont(
                    new string[] { "Microsoft JhengHei Bold", "Noto Sans TC Bold", "Noto Sans TC", "Microsoft JhengHei" },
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

            // Keep original SC font as fallback on our TC font just in case of rare glyphs
            if (_origScFont != null)
            {
                if (TcBodyFont.fallbackFontAssetTable == null)
                    TcBodyFont.fallbackFontAssetTable = new List<TMP_FontAsset>();
                if (!TcBodyFont.fallbackFontAssetTable.Contains(_origScFont))
                    TcBodyFont.fallbackFontAssetTable.Add(_origScFont);
            }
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
            if (!TraditionalChineseTWMod.IsActiveZh()) return;
            if (!TraditionalChineseTWMod.DataLoaded)
                TraditionalChineseTWMod.EnsureDataLoaded();
            if (string.IsNullOrEmpty(table)) return;

            // Ensure the requested StringTable is patched before formatting
            try
            {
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
            if (!TraditionalChineseTWMod.IsActiveZh()) return;
            if (string.IsNullOrEmpty(__result)) return;
            __result = TraditionalChineseTWMod.ConvertS2TW(__result);
        }

        internal static bool ModHelper_GetLocalized_Prefix(string modId, string key, object[] args, ref string __result)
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

        internal static void ModHelper_GetLocalized_Postfix(ref string __result)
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

        internal static void TMP_Text_SetText_Prefix(ref string value)
        {
            if (!TraditionalChineseTWMod.IsActiveZh()) return;
            if (string.IsNullOrEmpty(value)) return;
            value = TraditionalChineseTWMod.ConvertS2TW(value);
        }

        internal static void TMP_Text_SetTextMethod_Prefix(ref string sourceText)
        {
            if (!TraditionalChineseTWMod.IsActiveZh()) return;
            if (string.IsNullOrEmpty(sourceText)) return;
            sourceText = TraditionalChineseTWMod.ConvertS2TW(sourceText);
        }

        internal static void TMP_PopulateString_Prefix(ref string sourceText)
        {
            if (!TraditionalChineseTWMod.IsActiveZh()) return;
            if (string.IsNullOrEmpty(sourceText)) return;
            sourceText = TraditionalChineseTWMod.ConvertS2TW(sourceText);
        }

        internal static void TMP_PopulateStringRange_Prefix(ref string sourceText, ref int start, ref int length)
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

        internal static void ItemFeature_Display_Postfix(ref string __result)
        {
            if (!TraditionalChineseTWMod.IsActiveZh()) return;
            if (string.IsNullOrEmpty(__result)) return;
            __result = TraditionalChineseTWMod.ConvertS2TW(__result);
        }

        internal static void FontLoader_GetFontByRole_Postfix(FontLoader.FontRole role, Locale locale, ref TMP_FontAsset __result)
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
            if (!TraditionalChineseTWMod.IsEnabled) return;
            TraditionalChineseTWMod.ApplyFontsToLoader();
        }

        internal static void SaveSlotElement_OnLoadClick_Prefix(SaveSlotElement __instance)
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
    }
}
