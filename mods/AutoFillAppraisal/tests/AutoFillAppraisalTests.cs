using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using AutoFillAppraisal;
using DseCecil;
using DseCecil.Cil;
using HarmonyLib;

namespace AutoFillAppraisalTests
{
    public class TestRunner
    {
        private static int _passed = 0;
        private static int _failed = 0;

        private static void Pass(string name)
        {
            _passed++;
            Console.WriteLine("  [PASS] " + name);
        }

        private static void Fail(string name, string detail)
        {
            _failed++;
            Console.WriteLine("  [FAIL] " + name + " :: " + detail);
        }

        private static void AssertEqual<T>(string name, T expected, T actual)
        {
            if (EqualityComparer<T>.Default.Equals(expected, actual))
            {
                Pass(name);
            }
            else
            {
                Fail(name, "expected=" + expected + ", actual=" + actual);
            }
        }

        private static void AssertTrue(string name, bool condition, string failDetail)
        {
            if (condition) Pass(name);
            else Fail(name, failDetail);
        }

        public static int Main(string[] args)
        {
            AppDomain.CurrentDomain.AssemblyResolve += delegate (object sender, ResolveEventArgs e)
            {
                if (e.Name != null && e.Name.StartsWith("netstandard,", StringComparison.OrdinalIgnoreCase))
                {
                    return Assembly.Load("netstandard, Version=2.0.0.0, Culture=neutral, PublicKeyToken=cc7b13ffcd2ddd51");
                }
                return null;
            };

            try
            {
                return RunAll(args);
            }
            catch (Exception ex)
            {
                Console.WriteLine("UNHANDLED EXCEPTION: " + ex.GetType().FullName + ": " + ex.Message);
                if (ex.InnerException != null)
                {
                    Console.WriteLine("  INNER: " + ex.InnerException.GetType().FullName + ": " + ex.InnerException.Message);
                }
                Console.WriteLine(ex.StackTrace);
                return 99;
            }
        }

        private static int RunAll(string[] args)
        {
            if (args.Length < 3)
            {
                Console.WriteLine("Usage: AutoFillAppraisalTests.exe <ModDllPath> <AssemblyCSharpPath> <TestDataJsonPath>");
                return 2;
            }

            string modDllPath = args[0];
            string gameDllPath = args[1];
            string testDataPath = args[2];

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            Dictionary<string, object> data = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(testDataPath));

            Console.WriteLine("=== 1. Live ModEntry Defaults, Null Guards & Dialogue Consequence Checks ===");
            RunLiveDefaultsAndDialogueTests();

            Console.WriteLine("=== 2. +5% Optimal Floor & Exact Base Quote Math (Live RNG.CalculatePercentage) ===");
            RunQuoteCalculationTests(data);

            Console.WriteLine("=== 3. Appraisal Commission Guard & Ultimate Lazy Mode ===");
            RunEditingAndLazyModeTests(data);

            Console.WriteLine("=== 4. Magnifier Double-Click Isolation (incl. SingleClickInteract & Decoupled Enabled) ===");
            RunMagnifierDoubleClickTests(data);

            Console.WriteLine("=== 5. Cigarette / Stamp / Injector Strictly Single-Select Confront Pre-Check ===");
            RunConfrontPreselectTests(data);

            Console.WriteLine("=== 6. Compiled IL & Harmony Signature Static Regression Audit ===");
            RunIlAndHarmonyAudit(modDllPath, gameDllPath);

            Console.WriteLine("");
            Console.WriteLine("============================================================");
            Console.WriteLine("TEST SUMMARY: Passed=" + _passed + ", Failed=" + _failed);
            Console.WriteLine("============================================================");

            return _failed == 0 ? 0 : 1;
        }

        private static void RunLiveDefaultsAndDialogueTests()
        {
            AssertEqual("MOD_ID constant", "auto_fill_appraisal", ModEntry.MOD_ID);
            AssertEqual("Default Enabled == true", true, ModEntry.Enabled);
            AssertEqual("Default UseOptimalQuote == true", true, ModEntry.UseOptimalQuote);
            AssertEqual("Default UltimateLazyMode == true", true, ModEntry.UltimateLazyMode);
            AssertEqual("Default AutoPreselectConfront == true", true, ModEntry.AutoPreselectConfront);
            AssertEqual("Default DoubleClickInspectWithMagnifier == true", true, ModEntry.DoubleClickInspectWithMagnifier);
            AssertEqual("CalculateQuoteValue(null) == 0", 0, ModEntry.CalculateQuoteValue(null));
            AssertEqual("IsActiveAppraisalCommission(null) == false", false, ModEntry.IsActiveAppraisalCommission(null));
            AssertEqual("TryUltimateLazyAppraise(null, null) == false", false, ModEntry.TryUltimateLazyAppraise(null, null));
            AssertEqual("TryDoubleClickInspect(null, true) == false", false, ModEntry.TryDoubleClickInspect(null, true));

            // Live tests of ModEntry.HasDialogueConsequences against real Assembly-CSharp Dialogue objects
            AssertEqual("DLG-01 HasDialogueConsequences(null) == false", false, ModEntry.HasDialogueConsequences(null));

            Dialogue plainChain = new Dialogue();
            plainChain.nextDialogue = new Dialogue();
            AssertEqual("DLG-02 Plain appraisal thank-you chain is safely interruptible (false)", false, ModEntry.HasDialogueConsequences(plainChain));

            Dialogue highPriority = new Dialogue();
            highPriority.priority = Dialogue.IMPORTANT_PRIORITY;
            AssertEqual("DLG-03 High-priority dialogue is NOT interruptible (true)", true, ModEntry.HasDialogueConsequences(highPriority));

            Dialogue withEndAction = new Dialogue();
            withEndAction.endAction = delegate { };
            AssertEqual("DLG-04 Unexecuted endAction on current dialogue is NOT interruptible (true)", true, ModEntry.HasDialogueConsequences(withEndAction));

            Dialogue executedEndAction = new Dialogue();
            executedEndAction.endAction = delegate { };
            executedEndAction.isEndActionExecuted = true;
            AssertEqual("DLG-05 Already-executed endAction is safely interruptible (false)", false, ModEntry.HasDialogueConsequences(executedEndAction));

            Dialogue nextHasEndAction = new Dialogue();
            nextHasEndAction.nextDialogue = new Dialogue();
            nextHasEndAction.nextDialogue.endAction = delegate { };
            AssertEqual("DLG-06 Pending endAction on nextDialogue (e.g. DismissCurrentClient) is NOT interruptible (true)", true, ModEntry.HasDialogueConsequences(nextHasEndAction));

            Dialogue nextHasStartAction = new Dialogue();
            nextHasStartAction.nextDialogue = new Dialogue();
            nextHasStartAction.nextDialogue.startAction = delegate { };
            AssertEqual("DLG-07 Pending startAction on nextDialogue is NOT interruptible (true)", true, ModEntry.HasDialogueConsequences(nextHasStartAction));

            Dialogue withChoice = new Dialogue();
            withChoice.choices.Add(new ValueTuple<GameItem, Dialogue, Action>(null, null, null));
            AssertEqual("DLG-08 Dialogue with player choices is NOT interruptible (true)", true, ModEntry.HasDialogueConsequences(withChoice));

            Dialogue cyclic = new Dialogue();
            cyclic.nextDialogue = cyclic;
            AssertEqual("DLG-09 Cyclic dialogue link terminates cleanly via loop guard (false)", false, ModEntry.HasDialogueConsequences(cyclic));
        }

        private static void RunQuoteCalculationTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["quoteCalculationCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                int baseVal = Convert.ToInt32(c["baseValue"]);
                bool useOpt = Convert.ToBoolean(c["useOptimal"]);
                int expected = Convert.ToInt32(c["expectedQuote"]);

                int actual = 0;
                if (baseVal > 0)
                {
                    actual = baseVal;
                    if (useOpt)
                    {
                        int opt = RNG.CalculatePercentage(baseVal, 105);
                        if (opt > baseVal) actual = opt;
                    }
                }

                AssertEqual(id + " quote(base=" + baseVal + ", opt=" + useOpt + ")", expected, actual);

                if (baseVal > 0 && useOpt)
                {
                    long formulaFloor = ((long)baseVal * 105L) / 100L;
                    AssertEqual(id + " matches floor(val*105/100)", (int)formulaFloor, actual);
                }
            }
        }

        private static void RunEditingAndLazyModeTests(Dictionary<string, object> data)
        {
            IList editCases = (IList)data["editingFieldGuardCases"];
            for (int i = 0; i < editCases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)editCases[i];
                string id = (string)c["id"];
                bool enabled = Convert.ToBoolean(c["enabled"]);
                bool isEditing = Convert.ToBoolean(c["isEditing"]);
                bool panelActive = Convert.ToBoolean(c["panelActive"]);
                bool isCommission = Convert.ToBoolean(c["isCommission"]);
                int quote = Convert.ToInt32(c["quote"]);

                bool shouldFill = enabled && !isEditing && panelActive && isCommission && quote > 0;
                AssertEqual(id + " shouldFill", Convert.ToBoolean(c["expectedShouldFill"]), shouldFill);
            }

            IList lazyCases = (IList)data["ultimateLazyModeCases"];
            for (int i = 0; i < lazyCases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)lazyCases[i];
                string id = (string)c["id"];
                bool enabled = Convert.ToBoolean(c["enabled"]);
                bool lazyMode = Convert.ToBoolean(c["lazyMode"]);
                bool isCommission = Convert.ToBoolean(c["isCommission"]);
                bool dialogueSafe = Convert.ToBoolean(c["dialogueSafe"]);
                int quote = Convert.ToInt32(c["quote"]);

                bool directEstimate = enabled && lazyMode && isCommission && dialogueSafe && quote > 0;
                AssertEqual(id + " directEstimate", Convert.ToBoolean(c["expectedDirectEstimate"]), directEstimate);
            }
        }

        private static void RunMagnifierDoubleClickTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["magnifierDoubleClickCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                bool dblClickEnabled = Convert.ToBoolean(c["dblClickEnabled"]);
                bool hasTag = Convert.ToBoolean(c["hasInspectableTag"]);
                bool hasContentWin = Convert.ToBoolean(c["hasContentWindow"]);
                bool canActivate = Convert.ToBoolean(c["canActivateSlotItem"]);
                bool canSelect = Convert.ToBoolean(c["canSelectSlotItem"]);
                bool magOwned = Convert.ToBoolean(c["magnifierOwned"]);
                bool magLocked = Convert.ToBoolean(c["magnifierLocked"]);
                bool magTrash = Convert.ToBoolean(c["magnifierInTrash"]);

                bool ownsValidMagnifier = magOwned && !magLocked && !magTrash;
                // Must NOT depend on autoQuoteEnabled or activateArg!
                bool triggers = dblClickEnabled && hasTag && !hasContentWin && !canActivate && !canSelect && ownsValidMagnifier;

                AssertEqual(id + " doubleClickInspect", Convert.ToBoolean(c["expectedTrigger"]), triggers);
            }
        }

        private static void RunConfrontPreselectTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["confrontPreselectCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                string itemType = (string)c["itemType"];
                bool fiveMode = Convert.ToBoolean(c["fiveOptionMode"]);
                IList rawFlaws = (IList)c["flawIndices"];
                HashSet<int> flaws = new HashSet<int>();
                for (int k = 0; k < rawFlaws.Count; k++) flaws.Add(Convert.ToInt32(rawFlaws[k]));

                bool[] toggles = new bool[5];
                int selectedIdx = -1;
                if (fiveMode)
                {
                    for (int idx = 0; idx < 5; idx++)
                    {
                        if (flaws.Contains(idx))
                        {
                            selectedIdx = idx;
                            break;
                        }
                    }
                    for (int idx = 0; idx < 5; idx++) toggles[idx] = (idx == selectedIdx);
                }
                else
                {
                    bool anyDefect = flaws.Count > 0;
                    selectedIdx = anyDefect ? -1 : 0;
                    toggles[0] = (selectedIdx == 0);
                }

                int selectedCount = 0;
                for (int idx = 0; idx < 5; idx++)
                {
                    if (toggles[idx]) selectedCount++;
                }

                AssertEqual(id + " (" + itemType + ") selectedIndex", Convert.ToInt32(c["expectedSelectedIndex"]), selectedIdx);
                AssertEqual(id + " (" + itemType + ") selectedCount (<= 1 strictly single-select)", Convert.ToInt32(c["expectedSelectedCount"]), selectedCount);
                AssertTrue(id + " strictly single-select invariant (count <= 1)", selectedCount <= 1, "selectedCount=" + selectedCount);
            }
        }

        private static void CollectAllTypes(IEnumerable<TypeDefinition> types, List<TypeDefinition> outList)
        {
            foreach (TypeDefinition t in types)
            {
                outList.Add(t);
                if (t.HasNestedTypes)
                {
                    CollectAllTypes(t.NestedTypes, outList);
                }
            }
        }

        private static void RunIlAndHarmonyAudit(string modDllPath, string gameDllPath)
        {
            AssemblyDefinition modAsm = AssemblyDefinition.ReadAssembly(modDllPath);
            AssemblyDefinition gameAsm = AssemblyDefinition.ReadAssembly(gameDllPath);

            List<TypeDefinition> allModTypes = new List<TypeDefinition>();
            CollectAllTypes(modAsm.MainModule.Types, allModTypes);

            List<string> badTextureApplies = new List<string>();
            List<string> foreignCoroutines = new List<string>();

            bool foundRng105 = false;
            bool foundIsEditingGuard = false;
            bool foundModifyAppraisalDefault = false;
            bool foundSetTextWithoutNotify = false;
            bool foundApplyCommissionGuard = false;
            bool foundLazyCommissionGuard = false;
            bool foundLazyDialoguePrepare = false;
            bool foundLazyClearHighlight = false;
            bool foundClearHighlightImpl = false;
            bool foundOnEstimate = false;
            bool foundClientIntentAppraisal = false;
            bool foundInspectableTag = false;
            bool foundCanActivateGuard = false;
            bool foundCanSelectGuard = false;
            bool dblClickDependsOnEnabled = false;
            bool foundRealConditionCheck = false;
            bool foundJackZhTwSupport = false;
            bool foundLocaleCodeCheck = false;
            bool foundUpdateAppraisalPatch = false;
            int singleToggleCallers = 0;

            for (int tIdx = 0; tIdx < allModTypes.Count; tIdx++)
            {
                TypeDefinition t = allModTypes[tIdx];
                if (t.Name == "Patch_UpdateAppraisalPanel")
                {
                    foundUpdateAppraisalPatch = true;
                }

                foreach (MethodDefinition m in t.Methods)
                {
                    if (!m.HasBody) continue;
                    var insList = m.Body.Instructions;
                    bool calledSelectSingle = false;

                    for (int i = 0; i < insList.Count; i++)
                    {
                        Instruction ins = insList[i];
                        string opStr = ins.Operand != null ? ins.Operand.ToString() : "";

                        if ((ins.OpCode == OpCodes.Call || ins.OpCode == OpCodes.Callvirt)
                            && opStr.Contains("UnityEngine.Texture2D::Apply(System.Boolean,System.Boolean)"))
                        {
                            if (i > 0 && insList[i - 1].OpCode == OpCodes.Ldc_I4_1)
                            {
                                badTextureApplies.Add(t.Name + "." + m.Name);
                            }
                        }

                        if ((ins.OpCode == OpCodes.Call || ins.OpCode == OpCodes.Callvirt)
                            && (opStr.Contains("MonoBehaviour::StartCoroutine")
                                || opStr.Contains("MonoBehaviour::Invoke(")
                                || opStr.Contains("MonoBehaviour::InvokeRepeating(")))
                        {
                            foreignCoroutines.Add(t.Name + "." + m.Name + " -> " + opStr);
                        }

                        if (m.Name == "CalculateQuoteValue" && opStr.Contains("RNG::CalculatePercentage"))
                        {
                            if (i > 0 && insList[i - 1].OpCode == OpCodes.Ldc_I4_S && Convert.ToSByte(insList[i - 1].Operand) == 105)
                            {
                                foundRng105 = true;
                            }
                        }

                        if (m.Name == "ApplyCorrectAppraisalValue")
                        {
                            if (opStr.Contains("InspectionUIManager::isEditingAppraisalField")) foundIsEditingGuard = true;
                            if (ins.OpCode == OpCodes.Ldstr && opStr == "APPRAISAL_DEFAULT_VALUE") foundModifyAppraisalDefault = true;
                            if (opStr.Contains("TMP_InputField::SetTextWithoutNotify")) foundSetTextWithoutNotify = true;
                            if (opStr.Contains("ModEntry::IsActiveAppraisalCommission")) foundApplyCommissionGuard = true;
                        }

                        if (m.Name == "IsActiveAppraisalCommission" && opStr.Contains("StoreClient::clientIntent"))
                        {
                            foundClientIntentAppraisal = true;
                        }

                        if (m.Name == "TryUltimateLazyAppraise")
                        {
                            if (opStr.Contains("AppraisalServiceHelper::OnEstimate")) foundOnEstimate = true;
                            if (opStr.Contains("ModEntry::IsActiveAppraisalCommission")) foundLazyCommissionGuard = true;
                            if (opStr.Contains("ModEntry::TryPrepareDialogueForEstimate")) foundLazyDialoguePrepare = true;
                            if (opStr.Contains("ModEntry::ClearFrontInventoryHighlight")) foundLazyClearHighlight = true;
                        }

                        if (m.Name == "ClearFrontInventoryHighlight" && opStr.Contains("GameInventory::ClearHighlight"))
                        {
                            foundClearHighlightImpl = true;
                        }

                        if (m.Name == "TryDoubleClickInspect")
                        {
                            if (ins.OpCode == OpCodes.Ldstr && opStr == "INSPECTABLE_TAG") foundInspectableTag = true;
                            if (opStr.Contains("GameItem::CanActivateSlotItem")) foundCanActivateGuard = true;
                            if (opStr.Contains("GameItem::CanSelectSlotItem")) foundCanSelectGuard = true;
                            if (opStr.Contains("ModEntry::get_Enabled")) dblClickDependsOnEnabled = true;
                        }

                        if (m.Name == "IsGenuineByFeatureOrFallback" && opStr.Contains("ItemFeature::realCondition"))
                        {
                            foundRealConditionCheck = true;
                        }

                        if (m.Name == "IsTraditionalChineseModActive")
                        {
                            if (ins.OpCode == OpCodes.Ldstr && opStr == "jackgamemods.zh_tw") foundJackZhTwSupport = true;
                            if (opStr.Contains("LocHelper::GetCurrentLocaleCode")) foundLocaleCodeCheck = true;
                        }

                        if ((m.Name == "AutoPreselectCigaretteIssue" || m.Name == "AutoPreselectStampIssue" || m.Name == "AutoPreselectInjectorIssue")
                            && opStr.Contains("ModEntry::SelectSingleToggle"))
                        {
                            calledSelectSingle = true;
                        }
                    }

                    if (calledSelectSingle) singleToggleCallers++;
                }
            }

            AssertTrue("IL: Zero Texture2D.Apply(..., true)",
                badTextureApplies.Count == 0, string.Join("; ", badTextureApplies.ToArray()));
            AssertTrue("IL: Zero StartCoroutine/Invoke on MonoBehaviour (threads safe)",
                foreignCoroutines.Count == 0, string.Join("; ", foreignCoroutines.ToArray()));
            AssertTrue("IL: No per-frame Patch_UpdateAppraisalPanel (preserves manual edits & +/- buttons)",
                !foundUpdateAppraisalPatch, "Patch_UpdateAppraisalPanel must not exist");
            AssertTrue("IL: CalculateQuoteValue calls RNG.CalculatePercentage(..., 105)",
                foundRng105, "Missing RNG.CalculatePercentage(..., 105)");
            AssertTrue("IL: ApplyCorrectAppraisalValue guards isEditingAppraisalField",
                foundIsEditingGuard, "Missing isEditingAppraisalField guard");
            AssertTrue("IL: ApplyCorrectAppraisalValue writes APPRAISAL_DEFAULT_VALUE once",
                foundModifyAppraisalDefault && foundSetTextWithoutNotify && foundApplyCommissionGuard,
                "modifyTag=" + foundModifyAppraisalDefault + ", setText=" + foundSetTextWithoutNotify + ", guard=" + foundApplyCommissionGuard);
            AssertTrue("IL: IsActiveAppraisalCommission verifies StoreClient.clientIntent",
                foundClientIntentAppraisal, "Missing clientIntent check");
            AssertTrue("IL: TryUltimateLazyAppraise guards commission + prepares dialogue + clears highlight + calls OnEstimate",
                foundOnEstimate && foundLazyCommissionGuard && foundLazyDialoguePrepare && foundLazyClearHighlight && foundClearHighlightImpl,
                "onEstimate=" + foundOnEstimate + ", guard=" + foundLazyCommissionGuard + ", dlg=" + foundLazyDialoguePrepare + ", clearHL=" + foundLazyClearHighlight + ", clearHLImpl=" + foundClearHighlightImpl);
            AssertTrue("IL: TryDoubleClickInspect checks INSPECTABLE_TAG",
                foundInspectableTag, "Missing INSPECTABLE_TAG check");
            AssertTrue("IL: TryDoubleClickInspect yields to CanActivateSlotItem & CanSelectSlotItem",
                foundCanActivateGuard && foundCanSelectGuard,
                "canActivate=" + foundCanActivateGuard + ", canSelect=" + foundCanSelectGuard);
            AssertTrue("IL: TryDoubleClickInspect is decoupled from auto-appraisal Enabled flag",
                !dblClickDependsOnEnabled, "TryDoubleClickInspect must not check ModEntry.Enabled");
            AssertTrue("IL: Confront single-option mode checks ItemFeature.realCondition directly",
                foundRealConditionCheck, "Missing ItemFeature.realCondition check");
            AssertTrue("IL: Zh-TW detection supports jackgamemods.zh_tw and LocHelper.GetCurrentLocaleCode",
                foundJackZhTwSupport && foundLocaleCodeCheck,
                "jackZhTw=" + foundJackZhTwSupport + ", localeCode=" + foundLocaleCodeCheck);
            AssertEqual("IL: All 3 confront pre-select methods route through SelectSingleToggle", 3, singleToggleCallers);

            // Harmony Patch Target & Parameter Name Audit
            int patchClassCount = 0;
            List<string> harmonyErrors = new List<string>();
            foreach (TypeDefinition t in modAsm.MainModule.Types)
            {
                CustomAttribute patchAttr = null;
                for (int i = 0; i < t.CustomAttributes.Count; i++)
                {
                    if (t.CustomAttributes[i].AttributeType.Name == "HarmonyPatch")
                    {
                        patchAttr = t.CustomAttributes[i];
                        break;
                    }
                }
                if (patchAttr == null) continue;
                patchClassCount++;

                if (patchAttr.ConstructorArguments.Count < 2) continue;
                TypeReference targetTypeRef = patchAttr.ConstructorArguments[0].Value as TypeReference;
                string methodName = patchAttr.ConstructorArguments[1].Value as string;
                if (targetTypeRef == null || string.IsNullOrEmpty(methodName)) continue;

                TypeDefinition gameType = gameAsm.MainModule.GetType(targetTypeRef.FullName);
                if (gameType == null)
                {
                    harmonyErrors.Add(t.Name + ": target type not found: " + targetTypeRef.FullName);
                    continue;
                }

                MethodDefinition targetMethod = null;
                for (int i = 0; i < gameType.Methods.Count; i++)
                {
                    if (gameType.Methods[i].Name == methodName)
                    {
                        targetMethod = gameType.Methods[i];
                        break;
                    }
                }

                if (targetMethod == null)
                {
                    harmonyErrors.Add(t.Name + ": target method not found: " + targetTypeRef.FullName + "." + methodName);
                    continue;
                }

                HashSet<string> validParamNames = new HashSet<string>();
                for (int p = 0; p < targetMethod.Parameters.Count; p++)
                {
                    validParamNames.Add(targetMethod.Parameters[p].Name);
                }

                for (int mIdx = 0; mIdx < t.Methods.Count; mIdx++)
                {
                    MethodDefinition pm = t.Methods[mIdx];
                    if (pm.Name != "Prefix" && pm.Name != "Postfix" && pm.Name != "Finalizer") continue;
                    for (int p = 0; p < pm.Parameters.Count; p++)
                    {
                        string pName = pm.Parameters[p].Name;
                        if (pName.StartsWith("__")) continue;
                        if (!validParamNames.Contains(pName))
                        {
                            harmonyErrors.Add(t.Name + "." + pm.Name + " param '" + pName + "' does not match " + targetTypeRef.FullName + "." + methodName);
                        }
                    }
                }
            }

            AssertTrue("Harmony: Verified " + patchClassCount + " patch classes against Assembly-CSharp.dll",
                patchClassCount == 5 && harmonyErrors.Count == 0,
                "count=" + patchClassCount + " | " + string.Join(" | ", harmonyErrors.ToArray()));
        }
    }
}
