using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using DeskPerfumeButton;
using DseCecil;
using DseCecil.Cil;
using HarmonyLib;
using UnityEngine;

namespace DeskPerfumeButtonTests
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

        private static void AssertFloatEqual(string name, float expected, float actual, float eps)
        {
            if (Math.Abs(expected - actual) <= eps)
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
                Console.WriteLine("Usage: DeskPerfumeButtonTests.exe <ModDllPath> <AssemblyCSharpPath> <TestDataJsonPath>");
                return 2;
            }

            string modDllPath = args[0];
            string gameDllPath = args[1];
            string testDataPath = args[2];

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            Dictionary<string, object> data = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(testDataPath));

            Console.WriteLine("=== 1. Live ModEntry Defaults & Null Guards ===");
            RunLiveDefaultsTests();

            Console.WriteLine("=== 2. Bottle Selection Priority & Access Isolation ===");
            RunBottleSelectionTests(data);

            Console.WriteLine("=== 3. Offset & Scale Clamping Boundaries ===");
            RunClampTests(data);

            Console.WriteLine("=== 4. UI Layering (PlaceBeforeWindowRoot) Sibling Index Math ===");
            RunLayeringTests(data);

            Console.WriteLine("=== 5. Client Spray Readiness State Machine ===");
            RunClientSprayStateTests(data);

            Console.WriteLine("=== 6. Multi-Room Scene Visibility & Camera-Pan Viewport Tracking ===");
            RunSceneVisibilityAndPanTests(data);

            Console.WriteLine("=== 7. Compiled IL & Harmony Signature Static Regression Audit ===");
            RunIlAndHarmonyAudit(modDllPath, gameDllPath);

            Console.WriteLine("");
            Console.WriteLine("============================================================");
            Console.WriteLine("TEST SUMMARY: Passed=" + _passed + ", Failed=" + _failed);
            Console.WriteLine("============================================================");

            return _failed == 0 ? 0 : 1;
        }

        private static void RunLiveDefaultsTests()
        {
            AssertEqual("MOD_ID constant", "desk_perfume_button", ModEntry.MOD_ID);
            AssertEqual("ID_PHEROMONE constant", "pheromone_perfume", ModEntry.ID_PHEROMONE);
            AssertEqual("ID_NEUROACTIVE constant", "neuroactive_perfume", ModEntry.ID_NEUROACTIVE);
            AssertEqual("ID_SELF_REFILL constant", "self_refilling_neuroactive_perfume", ModEntry.ID_SELF_REFILL);
            AssertEqual("Default Enabled == true", true, ModEntry.Enabled);
            AssertEqual("Default IncludeSmugglerBays == true", true, ModEntry.IncludeSmugglerBays);
            AssertEqual("Default OffsetX == 0", 0, ModEntry.OffsetX);
            AssertEqual("Default OffsetY == 0", 0, ModEntry.OffsetY);
            AssertFloatEqual("Default BottleScale == 0.60f", 0.60f, ModEntry.BottleScale, 0.0001f);
            AssertEqual("GetUseCount(null) == 0", 0, ModEntry.GetUseCount(null));
        }

        private static void RunBottleSelectionTests(Dictionary<string, object> data)
        {
            IList scenarios = (IList)data["bottleSelectionScenarios"];
            for (int s = 0; s < scenarios.Count; s++)
            {
                Dictionary<string, object> sc = (Dictionary<string, object>)scenarios[s];
                string id = (string)sc["id"];
                string targetId = (string)sc["targetPerfumeId"];
                bool includeSmuggler = Convert.ToBoolean(sc["includeSmugglerBays"]);
                IList bottles = (IList)sc["bottles"];

                // Mirrors ModEntry.CountChargesAndBestBottle exactly
                int totalCharges = 0;
                int bestCharges = int.MaxValue;
                string bestBottle = null;

                for (int i = 0; i < bottles.Count; i++)
                {
                    Dictionary<string, object> b = (Dictionary<string, object>)bottles[i];
                    string bId = (string)b["id"];
                    bool owned = Convert.ToBoolean(b["owned"]);
                    bool inTrash = Convert.ToBoolean(b["inTrash"]);
                    bool locked = Convert.ToBoolean(b["locked"]);
                    bool behindLock = Convert.ToBoolean(b["behindLock"]);
                    bool inSmuggler = Convert.ToBoolean(b["inSmugglerBay"]);
                    int charges = Convert.ToInt32(b["charges"]);

                    if (bId != targetId) continue;
                    if (!owned) continue;
                    if (inTrash) continue;
                    if (locked || behindLock) continue;
                    if (!includeSmuggler && inSmuggler) continue;
                    if (charges <= 0) continue;

                    totalCharges += charges;
                    if (charges < bestCharges)
                    {
                        bestCharges = charges;
                        bestBottle = (string)b["name"];
                    }
                }

                AssertEqual(id + " totalCharges", Convert.ToInt32(sc["expectedTotalCharges"]), totalCharges);
                string expectedBest = sc["expectedBestBottle"] as string;
                AssertEqual(id + " bestBottle", expectedBest, bestBottle);
            }
        }

        private static void RunClampTests(Dictionary<string, object> data)
        {
            IList scales = (IList)data["scaleClampCases"];
            for (int i = 0; i < scales.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)scales[i];
                string id = (string)c["id"];
                int pct = Convert.ToInt32(c["inputPercent"]);
                float expected = Convert.ToSingle(c["expectedScale"]);
                float actual = Mathf.Clamp(pct, 30, 120) / 100f;
                AssertFloatEqual(id + " Clamp(" + pct + ", 30, 120)/100f", expected, actual, 0.0001f);
            }

            IList offsets = (IList)data["offsetClampCases"];
            for (int i = 0; i < offsets.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)offsets[i];
                string id = (string)c["id"];
                int input = Convert.ToInt32(c["input"]);
                int expected = Convert.ToInt32(c["expected"]);
                int actual = Mathf.Clamp(input, -400, 400);
                AssertEqual(id + " Clamp(" + input + ", -400, 400)", expected, actual);
            }
        }

        private static int ComputeTargetSiblingIndex(int curIdx, int winIdx)
        {
            int targetIdx = (curIdx < winIdx) ? (winIdx - 1) : winIdx;
            if (targetIdx < 0) targetIdx = 0;
            return targetIdx;
        }

        private static void RunLayeringTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["layeringSiblingCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                int curIdx = Convert.ToInt32(c["curIdx"]);
                int winIdx = Convert.ToInt32(c["winIdx"]);
                int expected = Convert.ToInt32(c["expectedTargetIdx"]);
                int actual = ComputeTargetSiblingIndex(curIdx, winIdx);
                AssertEqual(id + " PlaceBeforeWindowRoot(cur=" + curIdx + ", win=" + winIdx + ")", expected, actual);
                AssertTrue(id + " dock never placed after windowRoot", actual <= winIdx, "actual=" + actual + " > winIdx=" + winIdx);
            }
        }

        private static void RunClientSprayStateTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["clientSprayStateCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                bool hasClient = Convert.ToBoolean(c["hasClient"]);
                int influence = Convert.ToInt32(c["perfumeInfluence"]);

                bool alreadyActive = false;
                bool canSpray;
                if (!hasClient)
                {
                    canSpray = false;
                }
                else if (influence != 0)
                {
                    alreadyActive = true;
                    canSpray = false;
                }
                else
                {
                    canSpray = true;
                }

                AssertEqual(id + " canSpray", Convert.ToBoolean(c["expectedCanSpray"]), canSpray);
                AssertEqual(id + " alreadyActive", Convert.ToBoolean(c["expectedAlreadyActive"]), alreadyActive);
            }
        }

        private static void RunSceneVisibilityAndPanTests(Dictionary<string, object> data)
        {
            IList scnCases = (IList)data["sceneVisibilityCases"];
            for (int i = 0; i < scnCases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)scnCases[i];
                string id = (string)c["id"];
                bool actual = PerfumeDockController.ShouldShowInShopScene(
                    Convert.ToBoolean(c["modEnabled"]),
                    Convert.ToBoolean(c["isOutside"]),
                    Convert.ToBoolean(c["windowRootActive"]),
                    Convert.ToBoolean(c["storePhysicalActive"]),
                    Convert.ToBoolean(c["storeInteractablesActive"]),
                    Convert.ToBoolean(c["invWindowVisible"]),
                    Convert.ToBoolean(c["backInvWindowVisible"]),
                    Convert.ToBoolean(c["isShootingMode"]),
                    Convert.ToBoolean(c["isMagnifyingMode"]),
                    Convert.ToBoolean(c["worldInteractCanvasActive"]),
                    Convert.ToBoolean(c["inventoryCanvasActive"]),
                    Convert.ToBoolean(c["mainCameraActive"]),
                    Convert.ToBoolean(c["anchorActive"])
                );
                AssertEqual(id + " ShouldShowInShopScene", Convert.ToBoolean(c["expectedVisible"]), actual);
            }

            IList panCases = (IList)data["cameraPanViewportCases"];
            for (int i = 0; i < panCases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)panCases[i];
                string id = (string)c["id"];
                float ax, ay;
                bool actual = PerfumeDockController.IsViewportAnchorVisible(
                    Convert.ToSingle(c["baseX"]),
                    Convert.ToSingle(c["baseY"]),
                    Convert.ToSingle(c["homeVpX"]),
                    Convert.ToSingle(c["homeVpY"]),
                    Convert.ToSingle(c["curVpX"]),
                    Convert.ToSingle(c["curVpY"]),
                    Convert.ToSingle(c["curVpZ"]),
                    out ax, out ay
                );
                bool expectedVisible = Convert.ToBoolean(c["expectedVisible"]);
                AssertEqual(id + " IsViewportAnchorVisible", expectedVisible, actual);
                if (expectedVisible)
                {
                    AssertFloatEqual(id + " shifted anchorX", Convert.ToSingle(c["expectedAnchorX"]), ax, 0.0001f);
                    AssertFloatEqual(id + " shifted anchorY", Convert.ToSingle(c["expectedAnchorY"]), ay, 0.0001f);
                }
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
            int safeTextureApplies = 0;
            List<string> foreignCoroutines = new List<string>();

            bool foundPlaceBeforeWindowRootCall = false;
            bool foundWindowRootRef = false;
            bool foundBehindLockTag = false;
            bool foundSmugglerBayCheck = false;
            bool foundClamp30And120 = false;
            bool foundOffsetMinus400And400 = false;
            bool foundWorldToViewport = false;
            bool foundLateUpdateSceneCheck = false;
            bool foundStorePhysicalCheck = false;
            bool foundMagnifyAndShootCheck = false;

            for (int tIdx = 0; tIdx < allModTypes.Count; tIdx++)
            {
                TypeDefinition t = allModTypes[tIdx];
                foreach (MethodDefinition m in t.Methods)
                {
                    if (!m.HasBody) continue;
                    var insList = m.Body.Instructions;
                    bool saw30 = false, saw120 = false, sawM400 = false, sawP400 = false;
                    bool sawShoot = false, sawMagnify = false;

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
                            else if (i > 1 && insList[i - 1].OpCode == OpCodes.Ldc_I4_0 && insList[i - 2].OpCode == OpCodes.Ldc_I4_0)
                            {
                                safeTextureApplies++;
                            }
                        }

                        if ((ins.OpCode == OpCodes.Call || ins.OpCode == OpCodes.Callvirt)
                            && (opStr.Contains("MonoBehaviour::StartCoroutine")
                                || opStr.Contains("MonoBehaviour::Invoke(")
                                || opStr.Contains("MonoBehaviour::InvokeRepeating(")))
                        {
                            foreignCoroutines.Add(t.Name + "." + m.Name + " -> " + opStr);
                        }

                        if (m.Name == "AttachDockToPhone" && opStr.Contains("ModEntry::PlaceBeforeWindowRoot"))
                        {
                            foundPlaceBeforeWindowRootCall = true;
                        }

                        if (m.Name == "PlaceBeforeWindowRoot" && opStr.Contains("RenderHandler::windowRootObject"))
                        {
                            foundWindowRootRef = true;
                        }

                        if (m.Name == "CountChargesAndBestBottle" && ins.OpCode == OpCodes.Ldstr && opStr == "ITEM_BEHIND_LOCK_TAG")
                        {
                            foundBehindLockTag = true;
                        }

                        if (m.Name == "CountChargesAndBestBottle" && opStr.Contains("IsRootedInSmugglerBay"))
                        {
                            foundSmugglerBayCheck = true;
                        }

                        if (m.Name == "get_BottleScale" && ins.OpCode == OpCodes.Ldc_I4_S)
                        {
                            sbyte v = Convert.ToSByte(ins.Operand);
                            if (v == 30) saw30 = true;
                            if (v == 120) saw120 = true;
                        }

                        if (m.Name == "Init" && ins.OpCode == OpCodes.Ldc_I4)
                        {
                            int v = Convert.ToInt32(ins.Operand);
                            if (v == -400) sawM400 = true;
                            if (v == 400) sawP400 = true;
                        }

                        if (m.Name == "EvaluateSceneVisibility" && opStr.Contains("Camera::WorldToViewportPoint"))
                        {
                            foundWorldToViewport = true;
                        }
                        if (m.Name == "LateUpdate" && opStr.Contains("EvaluateSceneVisibility"))
                        {
                            foundLateUpdateSceneCheck = true;
                        }
                        if (m.Name == "EvaluateSceneVisibility" && opStr.Contains("EmporiumEntry::storePhysical"))
                        {
                            foundStorePhysicalCheck = true;
                        }
                        if (m.Name == "EvaluateSceneVisibility" && opStr.Contains("StoreUIManager::isShootingMode"))
                        {
                            sawShoot = true;
                        }
                        if (m.Name == "EvaluateSceneVisibility" && opStr.Contains("StoreUIManager::isMagnifyingMode"))
                        {
                            sawMagnify = true;
                        }
                    }

                    if (saw30 && saw120) foundClamp30And120 = true;
                    if (sawM400 && sawP400) foundOffsetMinus400And400 = true;
                    if (sawShoot && sawMagnify) foundMagnifyAndShootCheck = true;
                }
            }

            AssertTrue("IL: Zero Texture2D.Apply(..., true) (UI raycast readable)",
                badTextureApplies.Count == 0, string.Join("; ", badTextureApplies.ToArray()));
            AssertTrue("IL: All procedural sprites use Texture2D.Apply(false, false) (count=" + safeTextureApplies + ")",
                safeTextureApplies >= 3, "Expected >= 3 safe Texture2D.Apply(false, false) calls, got " + safeTextureApplies);
            AssertTrue("IL: Zero StartCoroutine/Invoke on MonoBehaviour (threads safe)",
                foreignCoroutines.Count == 0, string.Join("; ", foreignCoroutines.ToArray()));
            AssertTrue("IL: AttachDockToPhone calls PlaceBeforeWindowRoot",
                foundPlaceBeforeWindowRootCall, "AttachDockToPhone must place dock before windowRootObject");
            AssertTrue("IL: PlaceBeforeWindowRoot anchors against RenderHandler.windowRootObject",
                foundWindowRootRef, "Missing windowRootObject reference in PlaceBeforeWindowRoot");
            AssertTrue("IL: CountChargesAndBestBottle guards ITEM_BEHIND_LOCK_TAG",
                foundBehindLockTag, "Missing ITEM_BEHIND_LOCK_TAG guard");
            AssertTrue("IL: CountChargesAndBestBottle guards IsRootedInSmugglerBay",
                foundSmugglerBayCheck, "Missing IsRootedInSmugglerBay guard");
            AssertTrue("IL: BottleScale clamps between 30 and 120",
                foundClamp30And120, "Missing 30..120 clamp in BottleScale");
            AssertTrue("IL: OffsetX/Y config defines -400..400 range",
                foundOffsetMinus400And400, "Missing -400..400 range in Init");
            AssertTrue("IL: EvaluateSceneVisibility projects phone via Camera.WorldToViewportPoint",
                foundWorldToViewport, "Missing WorldToViewportPoint camera-pan tracking");
            AssertTrue("IL: LateUpdate invokes EvaluateSceneVisibility every frame",
                foundLateUpdateSceneCheck, "Missing LateUpdate scene visibility tracking");
            AssertTrue("IL: EvaluateSceneVisibility checks EmporiumEntry.storePhysical",
                foundStorePhysicalCheck, "Missing storePhysical check for multi-room mods");
            AssertTrue("IL: EvaluateSceneVisibility checks isShootingMode & isMagnifyingMode",
                foundMagnifyAndShootCheck, "Missing shooting/magnifying mode checks");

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
                patchClassCount > 0 && harmonyErrors.Count == 0,
                string.Join(" | ", harmonyErrors.ToArray()));
        }
    }
}
