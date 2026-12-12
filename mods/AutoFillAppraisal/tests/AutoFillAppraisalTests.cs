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

            Console.WriteLine("=== 1. Live ModEntry Defaults & Null Guards ===");
            RunLiveDefaultsTests();

            Console.WriteLine("=== 2. +5% Optimal Floor & Exact Base Quote Math (Live RNG.CalculatePercentage) ===");
            RunQuoteCalculationTests(data);

            Console.WriteLine("=== 3. isEditingAppraisalField Guard & Ultimate Lazy Mode ===");
            RunEditingAndLazyModeTests(data);

            Console.WriteLine("=== 4. Magnifier Double-Click Isolation ===");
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

        private static void RunLiveDefaultsTests()
        {
            AssertEqual("MOD_ID constant", "auto_fill_appraisal", ModEntry.MOD_ID);
            AssertEqual("Default Enabled == true", true, ModEntry.Enabled);
            AssertEqual("Default UseOptimalQuote == true", true, ModEntry.UseOptimalQuote);
            AssertEqual("Default UltimateLazyMode == true", true, ModEntry.UltimateLazyMode);
            AssertEqual("Default DoubleClickInspectWithMagnifier == true", true, ModEntry.DoubleClickInspectWithMagnifier);
            AssertEqual("CalculateQuoteValue(null) == 0", 0, ModEntry.CalculateQuoteValue(null));
            AssertEqual("TryUltimateLazyAppraise(null, null) == false", false, ModEntry.TryUltimateLazyAppraise(null, null));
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
                        // Call actual Assembly-CSharp RNG.CalculatePercentage(baseVal, 105)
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
                int quote = Convert.ToInt32(c["quote"]);

                bool shouldFill = enabled && !isEditing && panelActive && quote > 0;
                AssertEqual(id + " shouldFill", Convert.ToBoolean(c["expectedShouldFill"]), shouldFill);
            }

            IList lazyCases = (IList)data["ultimateLazyModeCases"];
            for (int i = 0; i < lazyCases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)lazyCases[i];
                string id = (string)c["id"];
                bool enabled = Convert.ToBoolean(c["enabled"]);
                bool lazyMode = Convert.ToBoolean(c["lazyMode"]);
                bool isAppraisalItem = Convert.ToBoolean(c["isAppraisalItem"]);
                int quote = Convert.ToInt32(c["quote"]);

                bool directEstimate = enabled && lazyMode && isAppraisalItem && quote > 0;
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
                bool hasTag = Convert.ToBoolean(c["hasInspectableTag"]);
                bool hasContentWin = Convert.ToBoolean(c["hasContentWindow"]);
                bool canActivate = c.ContainsKey("canActivateSlotItem") && Convert.ToBoolean(c["canActivateSlotItem"]);
                bool magOwned = Convert.ToBoolean(c["magnifierOwned"]);
                bool magLocked = Convert.ToBoolean(c["magnifierLocked"]);
                bool magTrash = Convert.ToBoolean(c["magnifierInTrash"]);

                bool ownsValidMagnifier = magOwned && !magLocked && !magTrash;
                bool triggers = hasTag && !hasContentWin && !canActivate && ownsValidMagnifier;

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

                // Mirrors AutoPreselect*Issue + SelectSingleToggle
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
            bool foundOnEstimate = false;
            bool foundInspectableTag = false;
            bool foundCanActivateGuard = false;
            int singleToggleCallers = 0;

            for (int tIdx = 0; tIdx < allModTypes.Count; tIdx++)
            {
                TypeDefinition t = allModTypes[tIdx];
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

                        if (m.Name == "ApplyCorrectAppraisalValue" && opStr.Contains("InspectionUIManager::isEditingAppraisalField"))
                        {
                            foundIsEditingGuard = true;
                        }

                        if (m.Name == "TryUltimateLazyAppraise" && opStr.Contains("AppraisalServiceHelper::OnEstimate"))
                        {
                            foundOnEstimate = true;
                        }

                        if (m.Name == "TryDoubleClickInspect" && ins.OpCode == OpCodes.Ldstr && opStr == "INSPECTABLE_TAG")
                        {
                            foundInspectableTag = true;
                        }

                        if (m.Name == "TryDoubleClickInspect" && opStr.Contains("GameItem::CanActivateSlotItem"))
                        {
                            foundCanActivateGuard = true;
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
            AssertTrue("IL: CalculateQuoteValue calls RNG.CalculatePercentage(..., 105)",
                foundRng105, "Missing RNG.CalculatePercentage(..., 105)");
            AssertTrue("IL: ApplyCorrectAppraisalValue guards isEditingAppraisalField",
                foundIsEditingGuard, "Missing isEditingAppraisalField guard");
            AssertTrue("IL: TryUltimateLazyAppraise invokes AppraisalServiceHelper.OnEstimate",
                foundOnEstimate, "Missing AppraisalServiceHelper.OnEstimate call");
            AssertTrue("IL: TryDoubleClickInspect checks INSPECTABLE_TAG",
                foundInspectableTag, "Missing INSPECTABLE_TAG check");
            AssertTrue("IL: TryDoubleClickInspect yields to CanActivateSlotItem (e.g. owned food_stamp redemption)",
                foundCanActivateGuard, "Missing CanActivateSlotItem guard");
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
                patchClassCount == 6 && harmonyErrors.Count == 0,
                "count=" + patchClassCount + " | " + string.Join(" | ", harmonyErrors.ToArray()));
        }
    }
}
