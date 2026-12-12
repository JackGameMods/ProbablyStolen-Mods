using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace InstantPhoneCall
{
    public class ModEntry : IMod
    {
        public const string MOD_ID = "instant_phone_call";
        public const string RECURRING_TAG_PREFIX = "__ipc_auto_order:";
        private static readonly HashSet<Dialogue> _injectedChoiceNodes = new HashSet<Dialogue>();

        public sealed class SupplierSpec
        {
            public string FuncId;
            public string CourierId;
            public int Order1Qty;
            public int Order1Days;
            public int Order2Qty;
            public int Order2Days;
            public int UnlockThreshold;

            public int GetQuantity(int stockType)
            {
                return stockType == 1 ? Order2Qty : Order1Qty;
            }

            public int GetDeliveryDays(int stockType)
            {
                return stockType == 1 ? Order2Days : Order1Days;
            }
        }

        private static Harmony _harmony;
        private static bool _handledDirectOpenInAutoCall;
        private static ConfigEntry<bool> _enabledEntry;
        private static ConfigEntry<bool> _skipRingingEntry;
        private static ConfigEntry<bool> _directCommissaryEntry;
        private static ConfigEntry<bool> _directWildEntry;
        private static ConfigEntry<bool> _skipIntroToChoicesEntry;
        private static ConfigEntry<bool> _skipPostChoiceChatterEntry;
        private static ConfigEntry<bool> _enableRecurringOrdersEntry;

        public static bool Enabled { get { return _enabledEntry == null || _enabledEntry.Value; } }
        public static bool SkipRinging { get { return _skipRingingEntry == null || _skipRingingEntry.Value; } }
        public static bool DirectOpenCommissary { get { return _directCommissaryEntry == null || _directCommissaryEntry.Value; } }
        public static bool DirectOpenWild { get { return _directWildEntry == null || _directWildEntry.Value; } }
        public static bool SkipIntroToChoices { get { return _skipIntroToChoicesEntry == null || _skipIntroToChoicesEntry.Value; } }
        public static bool SkipPostChoiceChatter { get { return _skipPostChoiceChatterEntry == null || _skipPostChoiceChatterEntry.Value; } }
        public static bool EnableRecurringOrders { get { return _enableRecurringOrdersEntry == null || _enableRecurringOrdersEntry.Value; } }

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
                    delegate { return L("cfg_skip_intro_desc", "與其他聯絡人通話時，自動略過重複問候開場白並立即顯示選項（冷卻或重要通知仍完整顯示）。"); }, false);
                _skipPostChoiceChatterEntry = cfg.Define("skip_post_choice_chatter", true, sec,
                    delegate { return L("cfg_skip_post_choice", "選擇後跳過結尾廢話立即完成"); },
                    delegate { return L("cfg_skip_post_choice_desc", "選擇訂貨或掛斷等選項後，立即執行下單並跳過對方的結尾確認對話與掛斷延遲（若有後續選項則正常繼續）。"); }, false);
                _enableRecurringOrdersEntry = cfg.Define("enable_recurring_orders", true, sec,
                    delegate { return L("cfg_recurring_orders", "啟用供應商週期自動訂購"); },
                    delegate { return L("cfg_recurring_orders_desc", "致電批發商／供應商時新增「週期訂購」選項，依遊戲冷卻自動定期下單；週期中無法手動訂購，再次致電即可取消。"); }, false);
            }
        }

        public void OnEnable()
        {
            if (_harmony == null)
            {
                _harmony = new Harmony(MOD_ID);
                _harmony.UnpatchAll(MOD_ID);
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

        public static bool IsTerminalChainWithoutChoices(Dialogue startNode)
        {
            if (startNode == null) return true;
            HashSet<Dialogue> visited = new HashSet<Dialogue>();
            Dialogue cur = startNode;
            int guard = 0;
            while (cur != null)
            {
                if (guard >= 16 || !visited.Add(cur))
                {
                    return false;
                }
                guard++;
                if (cur.choices != null && cur.choices.Count > 0)
                {
                    return false;
                }
                cur = cur.nextDialogue;
            }
            return true;
        }

        public static void ExecuteTerminalChainActions(Dialogue startNode)
        {
            if (startNode == null) return;
            HashSet<Dialogue> visited = new HashSet<Dialogue>();
            Dialogue cur = startNode;
            int guard = 0;
            while (cur != null && guard < 16 && visited.Add(cur))
            {
                guard++;
                if (cur.startAction != null)
                {
                    try { cur.startAction.Invoke(); } catch { }
                }
                if (cur.endAction != null)
                {
                    try { cur.ExecuteEndAction(); } catch { }
                }
                cur = cur.nextDialogue;
            }
        }

        public static SupplierSpec TryGetSupplierSpec(string funcId)
        {
            if (string.IsNullOrEmpty(funcId)) return null;
            if (funcId == "RedImp")
            {
                SupplierSpec s = new SupplierSpec();
                s.FuncId = "RedImp";
                s.CourierId = "courrierRedImp";
                s.Order1Qty = 8;
                s.Order1Days = 1;
                s.Order2Qty = 16;
                s.Order2Days = 2;
                s.UnlockThreshold = 400;
                return s;
            }
            if (funcId == "Chem")
            {
                SupplierSpec s = new SupplierSpec();
                s.FuncId = "Chem";
                s.CourierId = "courrierChem";
                s.Order1Qty = 8;
                s.Order1Days = 1;
                s.Order2Qty = 16;
                s.Order2Days = 2;
                s.UnlockThreshold = 400;
                return s;
            }
            if (funcId == "Mining")
            {
                SupplierSpec s = new SupplierSpec();
                s.FuncId = "Mining";
                s.CourierId = "courrierMining";
                s.Order1Qty = 6;
                s.Order1Days = 1;
                s.Order2Qty = 12;
                s.Order2Days = 2;
                s.UnlockThreshold = 350;
                return s;
            }
            if (funcId == "Pharma")
            {
                SupplierSpec s = new SupplierSpec();
                s.FuncId = "Pharma";
                s.CourierId = "courrierPharma";
                s.Order1Qty = 5;
                s.Order1Days = 1;
                s.Order2Qty = 9;
                s.Order2Days = 2;
                s.UnlockThreshold = 500;
                return s;
            }
            return null;
        }

        public static bool IsRecurringEligibleSupplier(StorePhoneClient client)
        {
            return client != null && TryGetSupplierSpec(client.dialogFuncId) != null;
        }

        public static int GetRecurringStockType(StorePhoneClient client)
        {
            if (client == null || client.alias == null) return -1;
            for (int i = 0; i < client.alias.Count; i++)
            {
                string entry = client.alias[i];
                if (entry != null && entry.StartsWith(RECURRING_TAG_PREFIX, StringComparison.Ordinal))
                {
                    int parsed;
                    if (int.TryParse(entry.Substring(RECURRING_TAG_PREFIX.Length), out parsed) && (parsed == 0 || parsed == 1))
                    {
                        return parsed;
                    }
                }
            }
            return -1;
        }

        public static void SetRecurringStockType(StorePhoneClient client, int stockType)
        {
            if (client == null) return;
            if (client.alias == null)
            {
                client.alias = new List<string>();
            }
            for (int i = client.alias.Count - 1; i >= 0; i--)
            {
                string entry = client.alias[i];
                if (entry != null && entry.StartsWith(RECURRING_TAG_PREFIX, StringComparison.Ordinal))
                {
                    client.alias.RemoveAt(i);
                }
            }
            if (stockType == 0 || stockType == 1)
            {
                client.alias.Add(RECURRING_TAG_PREFIX + stockType.ToString());
            }
        }

        public static void PlaceSupplierOrder(StorePhoneClient client, SupplierSpec spec, int stockType, bool addNightLog)
        {
            if (client == null || spec == null) return;
            int clampedStock = (stockType == 1 && client.amountSpent >= spec.UnlockThreshold) ? 1 : 0;
            client.stockType = clampedStock;
            client.UseService();
            PlayerStore store = PlayerStore.Instance;
            if (store != null)
            {
                int deliveryDays = spec.GetDeliveryDays(clampedStock);
                store.QueueFuturClient(spec.CourierId, deliveryDays);
                if (addNightLog)
                {
                    string name = client.GetLocalizedDisplayName();
                    int qty = spec.GetQuantity(clampedStock);
                    string tmpl = L("nightlog_recurring_ordered", "已自動週期訂購：{0}（{1} 件，{2} 天後送達）");
                    string msg = string.Format(tmpl, name, qty, deliveryDays);
                    store.AddNightLog(msg, "5c6f46");
                }
            }
        }

        public static string FormatRecurringStatusText(string currentText, string tag)
        {
            string cur = currentText ?? "";
            if (string.IsNullOrEmpty(tag)) return cur;

            string bracketPrefix = "[" + tag + " ";
            string exactBracket = "[" + tag + "]";
            if (cur.StartsWith(bracketPrefix, StringComparison.Ordinal)
                || cur.StartsWith(exactBracket, StringComparison.Ordinal))
            {
                return cur;
            }

            if (cur.StartsWith("[", StringComparison.Ordinal))
            {
                return bracketPrefix + cur.Substring(1);
            }
            if (cur.Length > 0)
            {
                return exactBracket + " " + cur;
            }
            return exactBracket;
        }

        public static void RefreshActiveContactElements()
        {
            try
            {
                ContactElement[] elements = UnityEngine.Object.FindObjectsOfType<ContactElement>();
                if (elements == null) return;
                for (int i = 0; i < elements.Length; i++)
                {
                    ContactElement el = elements[i];
                    if (el != null && el.gameObject.activeInHierarchy && el.number != 0L)
                    {
                        el.OnInit(el.number);
                    }
                }
            }
            catch
            {
            }
        }

        private static Dialogue CreateEndCallNode(string speakerName, string lineText)
        {
            Dialogue d = new Dialogue();
            d.SetText(speakerName, lineText);
            d.SetEndAction(delegate
            {
                PhoneUIManager p = PhoneUIManager.Instance;
                if (p != null) p.OnPhoneDialogEnd(false);
                RefreshActiveContactElements();
            });
            return d;
        }

        public static Dialogue BuildCancelRecurringDialogue(StorePhoneClient client, int activeStockType)
        {
            SupplierSpec spec = TryGetSupplierSpec(client.dialogFuncId);
            string speaker = client.GetLocalizedDisplayName();
            int qty = spec != null ? spec.GetQuantity(activeStockType) : 0;
            int cd = client.cooldownDuration;
            string statusLine;
            if (client.phoneState == StorePhoneClient.PhoneState.Cooldown && client.currentCooldown > 0)
            {
                statusLine = string.Format(
                    L("dlg_recurring_active_cd", "目前為週期訂購中（每 {0} 天自動訂購 {1} 件，下次訂購：{2} 天後）。週期中無法手動訂購。"),
                    cd, qty, client.currentCooldown);
            }
            else
            {
                statusLine = string.Format(
                    L("dlg_recurring_active_ready", "目前為週期訂購中（每 {0} 天自動訂購 {1} 件）。週期中無法手動訂購。"),
                    cd, qty);
            }

            Dialogue root = new Dialogue();
            root.SetText(speaker, statusLine);

            Dialogue cancelChoice = new Dialogue();
            cancelChoice.SetText("PLAYER", L("choice_cancel_recurring", "取消週期訂購"));
            Dialogue keepChoice = new Dialogue();
            keepChoice.SetText("PLAYER", L("choice_keep_recurring", "維持週期訂購（掛斷）"));

            if (spec != null && client.amountSpent >= spec.UnlockThreshold)
            {
                int targetStock = activeStockType == 1 ? 0 : 1;
                int targetQty = spec.GetQuantity(targetStock);
                int targetDays = spec.GetDeliveryDays(targetStock);
                Dialogue switchChoice = new Dialogue();
                string switchLabel = targetStock == 1
                    ? string.Format(L("choice_switch_recurring_tier2", "切換為週期大單：{0} 件（{1} 天送達／每 {2} 天）"), targetQty, targetDays, cd)
                    : string.Format(L("choice_switch_recurring_tier1", "切換為週期小單：{0} 件（{1} 天送達／每 {2} 天）"), targetQty, targetDays, cd);
                switchChoice.SetText("PLAYER", switchLabel);

                root.AddChoice(DirectoryMaster.Item("$", false), "", "", switchChoice, delegate
                {
                    SetRecurringStockType(client, targetStock);
                    RefreshActiveContactElements();
                    switchChoice.SetNextDialogue(CreateEndCallNode(speaker, L("dlg_recurring_switched", "已切換週期訂購方案，下次起生效。")));
                }, null);
            }

            root.AddChoice(DirectoryMaster.Item("$", false), "", "", cancelChoice, delegate
            {
                SetRecurringStockType(client, -1);
                RefreshActiveContactElements();
                cancelChoice.SetNextDialogue(CreateEndCallNode(speaker, L("dlg_recurring_cancelled", "好的，已為您取消週期訂購。")));
            }, null);

            root.AddChoice(DirectoryMaster.Item("$", false), "", "", keepChoice, delegate
            {
                keepChoice.SetNextDialogue(CreateEndCallNode(speaker, L("dlg_recurring_kept", "好的，維持週期訂購。")));
            }, null);

            return root;
        }

        public static void InjectRecurringOrderChoice(StorePhoneClient client, Dialogue root)
        {
            SupplierSpec spec = TryGetSupplierSpec(client.dialogFuncId);
            if (spec == null || root == null) return;

            Dialogue choiceNode = root;
            int guard = 0;
            while (choiceNode != null && guard < 16)
            {
                guard++;
                if (choiceNode.choices != null && choiceNode.choices.Count > 0)
                {
                    break;
                }
                choiceNode = choiceNode.nextDialogue;
            }
            if (choiceNode == null || choiceNode.choices == null || choiceNode.choices.Count == 0)
            {
                return;
            }
            if (_injectedChoiceNodes.Count > 64)
            {
                _injectedChoiceNodes.Clear();
            }
            if (!_injectedChoiceNodes.Add(choiceNode))
            {
                return;
            }

            string speaker = client.GetLocalizedDisplayName();
            int cd = client.cooldownDuration;
            bool hasTier2 = client.amountSpent >= spec.UnlockThreshold;

            Dialogue recurringChoice = new Dialogue();
            string choiceLabel;
            if (hasTier2)
            {
                choiceLabel = string.Format(L("choice_recurring_menu", "週期訂購（每 {0} 天自動下單…）"), cd);
            }
            else
            {
                choiceLabel = string.Format(L("choice_recurring_single", "週期訂購：{0} 件（每 {1} 天自動下單）"), spec.Order1Qty, cd);
            }
            recurringChoice.SetText("PLAYER", choiceLabel);

            Action onPickRecurring;
            if (!hasTier2)
            {
                onPickRecurring = delegate
                {
                    SetRecurringStockType(client, 0);
                    PlaceSupplierOrder(client, spec, 0, false);
                    RefreshActiveContactElements();
                    recurringChoice.SetNextDialogue(CreateEndCallNode(speaker, L("dlg_recurring_started", "已啟用週期訂購並立即下單。")));
                };
            }
            else
            {
                Dialogue tierPrompt = new Dialogue();
                tierPrompt.SetText(speaker, L("dlg_choose_recurring_tier", "請選擇週期自動訂購方案（將立即下第一單）："));

                Dialogue tier1Choice = new Dialogue();
                tier1Choice.SetText("PLAYER", string.Format(
                    L("choice_recurring_tier1", "週期小單：{0} 件（{1} 天送達／每 {2} 天）"),
                    spec.Order1Qty, spec.Order1Days, cd));

                Dialogue tier2Choice = new Dialogue();
                tier2Choice.SetText("PLAYER", string.Format(
                    L("choice_recurring_tier2", "週期大單：{0} 件（{1} 天送達／每 {2} 天）"),
                    spec.Order2Qty, spec.Order2Days, cd));

                Dialogue cancelTierChoice = new Dialogue();
                cancelTierChoice.SetText("PLAYER", L("choice_recurring_back", "取消"));

                tierPrompt.AddChoice(DirectoryMaster.Item("$", false), "", "", tier1Choice, delegate
                {
                    SetRecurringStockType(client, 0);
                    PlaceSupplierOrder(client, spec, 0, false);
                    RefreshActiveContactElements();
                    tier1Choice.SetNextDialogue(CreateEndCallNode(speaker, L("dlg_recurring_started", "已啟用週期訂購並立即下單。")));
                }, null);

                tierPrompt.AddChoice(DirectoryMaster.Item("$", false), "", "", tier2Choice, delegate
                {
                    SetRecurringStockType(client, 1);
                    PlaceSupplierOrder(client, spec, 1, false);
                    RefreshActiveContactElements();
                    tier2Choice.SetNextDialogue(CreateEndCallNode(speaker, L("dlg_recurring_started", "已啟用週期訂購並立即下單。")));
                }, null);

                tierPrompt.AddChoice(DirectoryMaster.Item("$", false), "", "", cancelTierChoice, delegate
                {
                    cancelTierChoice.SetNextDialogue(CreateEndCallNode(speaker, L("dlg_recurring_aborted", "已取消。")));
                }, null);

                onPickRecurring = delegate
                {
                    recurringChoice.SetNextDialogue(tierPrompt);
                };
            }

            choiceNode.AddChoice(DirectoryMaster.Item("$", false), "", "", recurringChoice, onPickRecurring, null);

            // Keep the vanilla "End Call" option at the bottom of the list
            int cnt = choiceNode.choices.Count;
            if (cnt >= 2)
            {
                ValueTuple<GameItem, Dialogue, Action> added = choiceNode.choices[cnt - 1];
                choiceNode.choices[cnt - 1] = choiceNode.choices[cnt - 2];
                choiceNode.choices[cnt - 2] = added;
            }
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

        public static void Postfix(DialoguePhoneUIManager __instance)
        {
            if (!ModEntry.Enabled || !ModEntry.SkipIntroToChoices || __instance == null) return;
            try
            {
                if (__instance.currentDialog != null && __instance.IsChoice())
                {
                    __instance.OnAdvancePressed();
                }
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(DialoguePhoneUIManager), "OnCurrentTextDisplayed")]
    public static class Patch_OnCurrentTextDisplayed
    {
        public static bool Prefix(DialoguePhoneUIManager __instance, ref Dialogue ___displayingUncompletedDialog)
        {
            if (!ModEntry.Enabled || !ModEntry.SkipIntroToChoices || __instance == null) return true;
            try
            {
                Dialogue cur = __instance.currentDialog;
                if (cur != null && __instance.IsChoice() && cur.endAction == null)
                {
                    ___displayingUncompletedDialog = null;
                    __instance.isSkipCurrentDialog = false;
                    __instance.DisplayChoice();
                    return false;
                }
            }
            catch
            {
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(DialoguePhoneUIManager), "SelectChoice")]
    public static class Patch_SelectChoice
    {
        public static bool Prefix(DialoguePhoneUIManager __instance, int index)
        {
            if (!ModEntry.Enabled || !ModEntry.SkipPostChoiceChatter || __instance == null) return true;
            try
            {
                Dialogue dialog = __instance.currentDialog;
                if (dialog == null || dialog.choices == null || index < 0 || index >= dialog.choices.Count)
                {
                    return true;
                }
                if (!dialog.IsChoiceEnabledAt(index))
                {
                    return false;
                }

                ValueTuple<GameItem, Dialogue, Action> choice = dialog.choices[index];
                if (choice.Item3 != null)
                {
                    choice.Item3.Invoke();
                }

                Dialogue nextAfterChoice = choice.Item2 != null ? choice.Item2.nextDialogue : null;
                if (ModEntry.IsTerminalChainWithoutChoices(nextAfterChoice))
                {
                    __instance.InterruptDialog();
                    ModEntry.ExecuteTerminalChainActions(nextAfterChoice);
                    return false;
                }

                __instance.currentDialog = choice.Item2;
                __instance.HideChoiceBubble();
                __instance.ContinueConversation();
                if (ModEntry.SkipIntroToChoices && __instance.currentDialog != null && __instance.IsChoice())
                {
                    __instance.OnAdvancePressed();
                }
                return false;
            }
            catch
            {
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(DialoguePhoneUIManager), "DisplayChoice")]
    public static class Patch_DisplayChoice
    {
        public static void Prefix(DialoguePhoneUIManager __instance)
        {
            if (__instance == null || __instance.currentDialog == null || __instance.currentDialog.choices == null || __instance.dialogChoiceBubbles == null)
                return;
            try
            {
                int needed = __instance.currentDialog.choices.Count;
                if (__instance.dialogChoiceBubbles.Count == 0)
                    return;

                // Deactivate any stale extra bubbles before displaying the new choice set
                for (int i = needed; i < __instance.dialogChoiceBubbles.Count; i++)
                {
                    DialogChoiceBubble extra = __instance.dialogChoiceBubbles[i];
                    if (extra != null && extra.gameObject.activeSelf)
                    {
                        extra.gameObject.SetActive(false);
                    }
                }

                if (needed <= __instance.dialogChoiceBubbles.Count)
                    return;

                DialogChoiceBubble first = __instance.dialogChoiceBubbles[0];
                RectTransform rt0 = first != null ? first.GetComponent<RectTransform>() : null;
                float stepY = -60f;
                if (__instance.dialogChoiceBubbles.Count >= 2 && rt0 != null)
                {
                    DialogChoiceBubble second = __instance.dialogChoiceBubbles[1];
                    RectTransform rt1 = second != null ? second.GetComponent<RectTransform>() : null;
                    if (rt1 != null)
                    {
                        float diff = rt1.anchoredPosition.y - rt0.anchoredPosition.y;
                        if (Math.Abs(diff) > 1f)
                        {
                            stepY = diff;
                        }
                    }
                }

                DialogChoiceBubble template = __instance.dialogChoiceBubbles[__instance.dialogChoiceBubbles.Count - 1];
                if (template == null) return;

                while (__instance.dialogChoiceBubbles.Count < needed)
                {
                    int newIdx = __instance.dialogChoiceBubbles.Count;
                    DialogChoiceBubble prev = __instance.dialogChoiceBubbles[newIdx - 1];
                    DialogChoiceBubble clone = UnityEngine.Object.Instantiate<DialogChoiceBubble>(template, template.transform.parent);
                    clone.index = newIdx;
                    clone.type = template.type;
                    clone.transform.SetAsLastSibling();

                    RectTransform rtPrev = prev != null ? prev.GetComponent<RectTransform>() : null;
                    RectTransform rtClone = clone.GetComponent<RectTransform>();
                    if (rtPrev != null && rtClone != null)
                    {
                        Vector2 pos = rtPrev.anchoredPosition;
                        pos.y += stepY;
                        rtClone.anchoredPosition = pos;
                    }

                    clone.gameObject.SetActive(false);
                    __instance.dialogChoiceBubbles.Add(clone);
                }
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(StorePhoneClient), "GetCallDialog")]
    public static class Patch_GetCallDialog
    {
        public static bool Prefix(StorePhoneClient __instance, ref Dialogue __result)
        {
            if (!ModEntry.Enabled || !ModEntry.EnableRecurringOrders || __instance == null)
                return true;
            if (!ModEntry.IsRecurringEligibleSupplier(__instance))
                return true;
            try
            {
                int activeStock = ModEntry.GetRecurringStockType(__instance);
                if (activeStock >= 0)
                {
                    __result = ModEntry.BuildCancelRecurringDialogue(__instance, activeStock);
                    return false;
                }
            }
            catch
            {
            }
            return true;
        }

        public static void Postfix(StorePhoneClient __instance, ref Dialogue __result)
        {
            if (!ModEntry.Enabled || !ModEntry.EnableRecurringOrders || __instance == null || __result == null)
                return;
            if (!ModEntry.IsRecurringEligibleSupplier(__instance))
                return;
            if (__instance.phoneState != StorePhoneClient.PhoneState.Regular)
                return;
            if (ModEntry.GetRecurringStockType(__instance) >= 0)
                return;
            try
            {
                ModEntry.InjectRecurringOrderChoice(__instance, __result);
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(StorePhoneClient), "OnNewDay")]
    public static class Patch_StorePhoneClient_OnNewDay
    {
        public static bool Prefix(StorePhoneClient __instance)
        {
            if (!ModEntry.Enabled || !ModEntry.EnableRecurringOrders || __instance == null)
                return true;
            try
            {
                int activeStock = ModEntry.GetRecurringStockType(__instance);
                if (activeStock < 0) return true;
                ModEntry.SupplierSpec spec = ModEntry.TryGetSupplierSpec(__instance.dialogFuncId);
                if (spec == null) return true;
                if (StoreReputation.IsPerkUnlocked("LLAVOIDED")) return true;

                if (__instance.phoneState == StorePhoneClient.PhoneState.Cooldown)
                {
                    if (__instance.currentCooldown > 0)
                    {
                        __instance.currentCooldown--;
                    }
                    if (__instance.currentCooldown <= 0)
                    {
                        ModEntry.PlaceSupplierOrder(__instance, spec, activeStock, true);
                    }
                    return false;
                }
                if (__instance.phoneState == StorePhoneClient.PhoneState.Regular)
                {
                    ModEntry.PlaceSupplierOrder(__instance, spec, activeStock, true);
                    return false;
                }
            }
            catch
            {
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ContactElement), "OnInit")]
    public static class Patch_ContactElement_OnInit
    {
        public static void Postfix(ContactElement __instance)
        {
            if (!ModEntry.Enabled || !ModEntry.EnableRecurringOrders || __instance == null || __instance.statusTMP == null)
                return;
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store == null || store.PhoneClientDict == null) return;
                StorePhoneClient client;
                if (!store.PhoneClientDict.TryGetValue(__instance.number, out client) || client == null) return;
                if (ModEntry.GetRecurringStockType(client) < 0) return;

                string tag = ModEntry.L("status_recurring_tag", "週期");
                __instance.statusTMP.text = ModEntry.FormatRecurringStatusText(__instance.statusTMP.text, tag);
            }
            catch
            {
            }
        }
    }
}
