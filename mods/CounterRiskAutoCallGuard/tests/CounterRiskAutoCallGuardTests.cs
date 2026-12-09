using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using CounterRiskAutoCallGuard;
using DseCecil;
using DseCecil.Cil;
using HarmonyLib;

namespace CounterRiskAutoCallGuardTests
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
                Console.WriteLine("Usage: CounterRiskAutoCallGuardTests.exe <ModDllPath> <AssemblyCSharpPath> <TestDataJsonPath>");
                return 2;
            }

            string modDllPath = args[0];
            string gameDllPath = args[1];
            string testDataPath = args[2];

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            Dictionary<string, object> data = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(testDataPath));

            Console.WriteLine("=== 1. Live ModEntry Defaults & Null-Safety Guards ===");
            RunLiveModEntryGuards();

            Console.WriteLine("=== 2. Contraband Active Classification Edge Cases ===");
            RunContrabandActiveTests(data);

            Console.WriteLine("=== 3. Counter Risk Detection & Toggle Matrix ===");
            RunCounterRiskScenarioTests(data);

            Console.WriteLine("=== 4. Compiled IL & Harmony Signature Static Regression Audit ===");
            RunIlAndHarmonyAudit(modDllPath, gameDllPath);

            Console.WriteLine("");
            Console.WriteLine("============================================================");
            Console.WriteLine("TEST SUMMARY: Passed=" + _passed + ", Failed=" + _failed);
            Console.WriteLine("============================================================");

            return _failed == 0 ? 0 : 1;
        }

        private static void RunLiveModEntryGuards()
        {
            AssertEqual("ModEntry.MOD_ID", "counter_risk_autocall_guard", ModEntry.MOD_ID);
            AssertEqual("ModEntry.Enabled default == true", true, ModEntry.Enabled);
            AssertEqual("ModEntry.PauseOnStolen default == true", true, ModEntry.PauseOnStolen);
            AssertEqual("ModEntry.PauseOnContraband default == true", true, ModEntry.PauseOnContraband);
            AssertEqual("ModEntry.CheckContainers default == true", true, ModEntry.CheckContainers);

            MethodInfo mContraband = typeof(ModEntry).GetMethod("IsActiveContraband", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo mSmuggler = typeof(ModEntry).GetMethod("IsSmugglerCompartment", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo mInvRisk = typeof(ModEntry).GetMethod("InventoryHasCounterRisk", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

            AssertTrue("Locate ModEntry.IsActiveContraband", mContraband != null, "Not found");
            AssertTrue("Locate ModEntry.IsSmugglerCompartment", mSmuggler != null, "Not found");
            AssertTrue("Locate ModEntry.InventoryHasCounterRisk", mInvRisk != null, "Not found");

            if (mContraband != null)
            {
                AssertEqual("IsActiveContraband(null) == false", false, (bool)mContraband.Invoke(null, new object[] { null }));
            }
            if (mSmuggler != null)
            {
                AssertEqual("IsSmugglerCompartment(null) == false", false, (bool)mSmuggler.Invoke(null, new object[] { null }));
            }
            if (mInvRisk != null)
            {
                AssertEqual("InventoryHasCounterRisk(null, true, true) == false", false, (bool)mInvRisk.Invoke(null, new object[] { null, true, true }));
            }
        }

        private static bool SimIsActiveContraband(bool hasTag, int levelInt, string levelString)
        {
            if (!hasTag) return false;
            if (levelInt > 0) return true;
            if (!string.IsNullOrEmpty(levelString) && levelString == "CONTRABAND_LEVEL_NONE") return false;
            return true;
        }

        private static void RunContrabandActiveTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["contrabandActiveCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                bool hasTag = Convert.ToBoolean(c["hasContrabandTag"]);
                int lvl = Convert.ToInt32(c["levelInt"]);
                string lvlStr = (string)c["levelString"];
                bool expected = Convert.ToBoolean(c["expectedActive"]);

                bool actual = SimIsActiveContraband(hasTag, lvl, lvlStr);
                AssertEqual(id + " activeContraband", expected, actual);
            }
        }

        private class SimItem
        {
            public string Id;
            public bool Owned;
            public bool Stolen;
            public bool Contraband;
            public bool Locked;
            public bool SmugglerBay;
            public List<SimItem> Children = new List<SimItem>();
        }

        private static SimItem ParseSimItem(Dictionary<string, object> raw)
        {
            SimItem it = new SimItem();
            it.Id = (string)raw["id"];
            it.Owned = Convert.ToBoolean(raw["owned"]);
            it.Stolen = Convert.ToBoolean(raw["stolen"]);
            it.Contraband = Convert.ToBoolean(raw["contraband"]);
            it.Locked = Convert.ToBoolean(raw["locked"]);
            it.SmugglerBay = Convert.ToBoolean(raw["smugglerBay"]);
            IList children = (IList)raw["children"];
            if (children != null)
            {
                for (int i = 0; i < children.Count; i++)
                {
                    it.Children.Add(ParseSimItem((Dictionary<string, object>)children[i]));
                }
            }
            return it;
        }

        private static bool SimIsSmugglerCompartment(SimItem item)
        {
            return item != null && item.Owned && item.SmugglerBay;
        }

        private static void CollectUnlockedNonSmugglerChildren(SimItem root, List<SimItem> results)
        {
            for (int i = 0; i < root.Children.Count; i++)
            {
                SimItem child = root.Children[i];
                if (child == null) continue;
                if (child.Locked || SimIsSmugglerCompartment(child)) continue;
                results.Add(child);
                CollectUnlockedNonSmugglerChildren(child, results);
            }
        }

        private static bool SimInventoryHasRisk(List<SimItem> items, bool checkStolen, bool checkContraband, bool checkContainers)
        {
            if (items == null || items.Count == 0) return false;
            for (int i = 0; i < items.Count; i++)
            {
                SimItem it = items[i];
                if (it == null) continue;
                if (SimIsSmugglerCompartment(it)) continue;

                if (checkStolen && it.Stolen) return true;
                if (checkContraband && it.Contraband) return true;

                if (checkContainers && !it.Locked)
                {
                    List<SimItem> inner = new List<SimItem>();
                    CollectUnlockedNonSmugglerChildren(it, inner);
                    for (int j = 0; j < inner.Count; j++)
                    {
                        SimItem c = inner[j];
                        if (c == null || c == it || c.Locked) continue;
                        if (checkStolen && c.Stolen) return true;
                        if (checkContraband && c.Contraband) return true;
                    }
                }
            }
            return false;
        }

        private static void RunCounterRiskScenarioTests(Dictionary<string, object> data)
        {
            IList scenarios = (IList)data["counterRiskScenarios"];
            for (int i = 0; i < scenarios.Count; i++)
            {
                Dictionary<string, object> sc = (Dictionary<string, object>)scenarios[i];
                string id = (string)sc["id"];
                bool enabled = Convert.ToBoolean(sc["enabled"]);
                bool pauseStolen = Convert.ToBoolean(sc["pauseOnStolen"]);
                bool pauseContra = Convert.ToBoolean(sc["pauseOnContraband"]);
                bool checkContainers = Convert.ToBoolean(sc["checkContainers"]);
                bool callNextBefore = Convert.ToBoolean(sc["callNextBefore"]);

                List<SimItem> back = new List<SimItem>();
                IList rawBack = (IList)sc["backItems"];
                for (int j = 0; j < rawBack.Count; j++) back.Add(ParseSimItem((Dictionary<string, object>)rawBack[j]));

                List<SimItem> front = new List<SimItem>();
                IList rawFront = (IList)sc["frontItems"];
                for (int j = 0; j < rawFront.Count; j++) front.Add(ParseSimItem((Dictionary<string, object>)rawFront[j]));

                bool paused = false;
                bool notified = false;
                if (enabled && (pauseStolen || pauseContra) && callNextBefore)
                {
                    bool hasRisk = SimInventoryHasRisk(back, pauseStolen, pauseContra, checkContainers)
                        || SimInventoryHasRisk(front, pauseStolen, pauseContra, checkContainers);
                    if (hasRisk)
                    {
                        paused = true;
                        notified = true;
                    }
                }

                AssertEqual(id + " paused", Convert.ToBoolean(sc["expectedPause"]), paused);
                AssertEqual(id + " notified", Convert.ToBoolean(sc["expectedNotify"]), notified);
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

            bool checksBackCounter = false;
            bool checksFrontCounter = false;
            bool clearsCallNext = false;
            bool callsNotify = false;
            bool checksContrabandNone = false;
            bool checksLockedGuard = false;

            for (int tIdx = 0; tIdx < allModTypes.Count; tIdx++)
            {
                TypeDefinition t = allModTypes[tIdx];
                foreach (MethodDefinition m in t.Methods)
                {
                    if (!m.HasBody) continue;
                    var insList = m.Body.Instructions;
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

                        if (m.Name == "GuardAutoCallNextOnCounterRisk")
                        {
                            if (opStr.Contains("backInvinvElement")) checksBackCounter = true;
                            if (opStr.Contains("frontInvinvElement")) checksFrontCounter = true;
                            if (ins.OpCode == OpCodes.Stfld && opStr.Contains("callNextWhenPossible")) clearsCallNext = true;
                            if (opStr.Contains("StoreUIManager::Notify")) callsNotify = true;
                        }

                        if (m.Name == "IsActiveContraband" && ins.OpCode == OpCodes.Ldstr && opStr == "CONTRABAND_LEVEL_NONE")
                        {
                            checksContrabandNone = true;
                        }

                        if (m.Name == "InventoryHasCounterRisk" && opStr.Contains("GeneralHelper::IsItemLocked"))
                        {
                            checksLockedGuard = true;
                        }
                    }
                }
            }

            AssertTrue("IL: Zero Texture2D.Apply(..., true)", badTextureApplies.Count == 0, string.Join("; ", badTextureApplies.ToArray()));
            AssertTrue("IL: Zero StartCoroutine/Invoke on MonoBehaviour", foreignCoroutines.Count == 0, string.Join("; ", foreignCoroutines.ToArray()));
            AssertTrue("IL: GuardAutoCallNextOnCounterRisk inspects backInvinvElement", checksBackCounter, "Missing backInvinvElement check");
            AssertTrue("IL: GuardAutoCallNextOnCounterRisk inspects frontInvinvElement", checksFrontCounter, "Missing frontInvinvElement check");
            AssertTrue("IL: GuardAutoCallNextOnCounterRisk sets PlayerStore.callNextWhenPossible", clearsCallNext, "Missing Stfld callNextWhenPossible");
            AssertTrue("IL: GuardAutoCallNextOnCounterRisk notifies via StoreUIManager.Notify", callsNotify, "Missing StoreUIManager.Notify call");
            AssertTrue("IL: IsActiveContraband filters CONTRABAND_LEVEL_NONE", checksContrabandNone, "Missing CONTRABAND_LEVEL_NONE guard");
            AssertTrue("IL: InventoryHasCounterRisk skips locked containers via IsItemLocked", checksLockedGuard, "Missing GeneralHelper.IsItemLocked guard");

            VerifyHarmonyPatches(modAsm, gameAsm);
        }

        private static void VerifyHarmonyPatches(AssemblyDefinition modAsm, AssemblyDefinition gameAsm)
        {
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

                string[] explicitArgTypes = null;
                if (patchAttr.ConstructorArguments.Count >= 3)
                {
                    CustomAttributeArgument[] arr = patchAttr.ConstructorArguments[2].Value as CustomAttributeArgument[];
                    if (arr != null)
                    {
                        explicitArgTypes = new string[arr.Length];
                        for (int k = 0; k < arr.Length; k++)
                        {
                            TypeReference tr = arr[k].Value as TypeReference;
                            explicitArgTypes[k] = tr != null ? tr.FullName : "";
                        }
                    }
                }

                TypeDefinition gameType = gameAsm.MainModule.GetType(targetTypeRef.FullName);
                if (gameType == null)
                {
                    harmonyErrors.Add(t.Name + ": target type not found: " + targetTypeRef.FullName);
                    continue;
                }

                MethodDefinition targetMethod = null;
                for (int i = 0; i < gameType.Methods.Count; i++)
                {
                    MethodDefinition gm = gameType.Methods[i];
                    if (gm.Name != methodName) continue;
                    if (explicitArgTypes != null)
                    {
                        if (gm.Parameters.Count != explicitArgTypes.Length) continue;
                        bool allMatch = true;
                        for (int k = 0; k < explicitArgTypes.Length; k++)
                        {
                            if (gm.Parameters[k].ParameterType.FullName != explicitArgTypes[k])
                            {
                                allMatch = false;
                                break;
                            }
                        }
                        if (!allMatch) continue;
                    }
                    targetMethod = gm;
                    break;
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

            AssertTrue("Harmony: Verified " + patchClassCount + " patch class(es) against Assembly-CSharp.dll",
                patchClassCount > 0 && harmonyErrors.Count == 0,
                string.Join(" | ", harmonyErrors.ToArray()));
        }
    }
}
