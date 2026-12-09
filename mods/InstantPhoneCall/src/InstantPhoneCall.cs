using System;
using System.Collections.Generic;
using HarmonyLib;

namespace InstantPhoneCall
{
    public class ModEntry : IMod
    {
        public const string MOD_ID = "instant_phone_call";

        private static Harmony _harmony;
        private static bool _handledDirectOpenInAutoCall;
        private static ConfigEntry<bool> _enabledEntry;
        private static ConfigEntry<bool> _skipRingingEntry;
        private static ConfigEntry<bool> _directCommissaryEntry;
        private static ConfigEntry<bool> _directWildEntry;
        private static ConfigEntry<bool> _skipIntroToChoicesEntry;

        public static bool Enabled { get { return _enabledEntry == null || _enabledEntry.Value; } }
        public static bool SkipRinging { get { return _skipRingingEntry == null || _skipRingingEntry.Value; } }
        public static bool DirectOpenCommissary { get { return _directCommissaryEntry == null || _directCommissaryEntry.Value; } }
        public static bool DirectOpenWild { get { return _directWildEntry == null || _directWildEntry.Value; } }
        public static bool SkipIntroToChoices { get { return _skipIntroToChoicesEntry == null || _skipIntroToChoicesEntry.Value; } }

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
                string sec = "Instant Phone Call";
                _enabledEntry = cfg.Define("enabled", true, sec,
                    delegate { return L("cfg_enabled", "啟用快速電話"); },
                    delegate { return L("cfg_enabled_desc", "啟用後，撥打電話時會跳過響鈴等待並支援直達購買頁面或對話選項。"); }, false);
                _skipRingingEntry = cfg.Define("skip_ringing", true, sec,
                    delegate { return L("cfg_skip_ringing", "跳過響鈴與接通等待"); },
                    delegate { return L("cfg_skip_ringing_desc", "撥號後不需等待響鈴聲與接通延遲，立刻進入通話。"); }, false);
                _directCommissaryEntry = cfg.Define("direct_open_commissary", true, sec,
                    delegate { return L("cfg_direct_commissary", "福利社直接開啟購買頁面"); },
                    delegate { return L("cfg_direct_commissary_desc", "撥打福利社時略過語音問候，直接開啟購買視窗並收起電話。"); }, false);
                _directWildEntry = cfg.Define("direct_open_wild", true, sec,
                    delegate { return L("cfg_direct_wild", "喬・懷爾德直接開啟網路頁面"); },
                    delegate { return L("cfg_direct_wild_desc", "撥打喬・懷爾德助理時略過對話，直接開啟網路升級／購買頁面。"); }, false);
                _skipIntroToChoicesEntry = cfg.Define("skip_intro_to_choices", true, sec,
                    delegate { return L("cfg_skip_intro", "跳過通話開場白直達選項"); },
                    delegate { return L("cfg_skip_intro_desc", "與其他聯絡人通話時，自動略過重複問候開場白直接顯示選項（冷卻或重要通知仍完整顯示）。"); }, false);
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

        public static void BeginAutoCall()
        {
            _handledDirectOpenInAutoCall = false;
        }

        public static void EndAutoCall(PhoneUIManager phone)
        {
            if (!_handledDirectOpenInAutoCall) return;
            _handledDirectOpenInAutoCall = false;
            if (phone != null)
            {
                try { phone.StopCall(); } catch { }
            }
        }

        public static bool TryHandleDirectOpen(PhoneUIManager phone, long currentNumber)
        {
            if (!Enabled || phone == null) return false;
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store == null || store.PhoneClientDict == null) return false;
                if (!store.PhoneClientDict.ContainsKey(currentNumber)) return false;

                StorePhoneClient client = store.PhoneClientDict[currentNumber];
                if (client == null) return false;

                string funcId = client.dialogFuncId;
                if (DirectOpenCommissary && funcId == "Commissary")
                {
                    CommissaryUIManager comm = CommissaryUIManager.Instance;
                    if (comm != null)
                    {
                        client.dialedBefore = true;
                        _handledDirectOpenInAutoCall = true;
                        phone.OnPhoneDialogEnd(false);
                        phone.CloseUI();
                        comm.OpenUI();
                        return true;
                    }
                }
                else if (DirectOpenWild && funcId == "Wild")
                {
                    client.dialedBefore = true;
                    _handledDirectOpenInAutoCall = true;
                    WildNetworkUI.Open(false);
                    phone.CloseUI();
                    phone.OnPhoneDialogEnd(false);
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        public static Dialogue FastForwardToChoicesIfSafe(Dialogue root)
        {
            if (!Enabled || !SkipIntroToChoices || root == null) return root;
            try
            {
                Dialogue cur = root;
                int guard = 0;
                while (cur != null && guard < 16)
                {
                    guard++;
                    if (cur.choices != null && cur.choices.Count > 0)
                    {
                        return cur;
                    }
                    // Never skip past any node that executes a start/end side-effect action
                    if (cur.startAction != null || cur.endAction != null)
                    {
                        return root;
                    }
                    if (cur.nextDialogue == null)
                    {
                        return root;
                    }
                    cur = cur.nextDialogue;
                }
            }
            catch
            {
            }
            return root;
        }
    }

    [HarmonyPatch(typeof(PhoneUIManager), "AutoCall")]
    public static class Patch_AutoCall
    {
        public static void Prefix()
        {
            ModEntry.BeginAutoCall();
        }

        public static void Postfix(PhoneUIManager __instance)
        {
            ModEntry.EndAutoCall(__instance);
        }
    }

    [HarmonyPatch(typeof(PhoneUIManager), "StartCalling")]
    public static class Patch_StartCalling
    {
        public static void Postfix(PhoneUIManager __instance, ref float ___callTimerRoll)
        {
            if (!ModEntry.Enabled || !ModEntry.SkipRinging) return;
            ___callTimerRoll = 0f;
            if (__instance != null && __instance.phoneCalling != null)
            {
                __instance.phoneCalling.Stop();
            }
        }
    }

    [HarmonyPatch(typeof(PhoneUIManager), "StartPhoneDialogSequence")]
    public static class Patch_StartPhoneDialogSequence
    {
        public static void Postfix(ref float ___sequenceTimer)
        {
            if (!ModEntry.Enabled || !ModEntry.SkipRinging) return;
            ___sequenceTimer = 0.001f;
        }
    }

    [HarmonyPatch(typeof(PhoneUIManager), "StartPhoneDialog")]
    public static class Patch_StartPhoneDialog
    {
        public static bool Prefix(PhoneUIManager __instance, long currentNumber)
        {
            if (ModEntry.TryHandleDirectOpen(__instance, currentNumber))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(DialoguePhoneUIManager), "StartDialogue")]
    public static class Patch_StartPhoneDialogue
    {
        public static void Prefix(ref Dialogue dialogue)
        {
            dialogue = ModEntry.FastForwardToChoicesIfSafe(dialogue);
        }
    }
}
