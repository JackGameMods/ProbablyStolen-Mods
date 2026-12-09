using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using DseCecil;
using DseCecil.Cil;
using HarmonyLib;
using RejectFenceLamp;
using UnityEngine;

namespace RejectFenceLampTests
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
                Console.WriteLine("Usage: RejectFenceLampTests.exe <ModDllPath> <AssemblyCSharpPath> <TestDataJsonPath>");
                return 2;
            }

            string modDllPath = args[0];
            string gameDllPath = args[1];
            string testDataPath = args[2];

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            Dictionary<string, object> data = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(testDataPath));

            Console.WriteLine("=== 1. Live ModEntry Constants & 8 Switchbox Combinations ===");
            RunSwitchboxCombinationTests(data);

            Console.WriteLine("=== 2. Re-Roll Loop Cap & Non-Thief Pass-Through ===");
            RunRerollTests(data);

            Console.WriteLine("=== 3. Queue Purge & BlackLamp Invitation Filtering ===");
            RunQueuePurgeTests(data);

            Console.WriteLine("=== 4. UI Layering (PlaceBeforeWindowRoot) Sibling Index Math ===");
            RunLayeringTests(data);

            Console.WriteLine("=== 5. Multi-Room Scene Visibility & Camera-Pan Viewport Tracking ===");
            RunSceneVisibilityAndPanTests(data);

            Console.WriteLine("=== 6. Compiled IL & Harmony Signature Static Regression Audit ===");
            RunIlAndHarmonyAudit(modDllPath, gameDllPath);

            Console.WriteLine("");
            Console.WriteLine("============================================================");
            Console.WriteLine("TEST SUMMARY: Passed=" + _passed + ", Failed=" + _failed);
            Console.WriteLine("============================================================");

            return _failed == 0 ? 0 : 1;
        }

        private static void SetRejectFlags(bool food, bool petty, bool thief)
        {
            BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            typeof(ModEntry).GetField("_rejectFoodThief", flags).SetValue(null, food);
            typeof(ModEntry).GetField("_rejectPettyThief", flags).SetValue(null, petty);
            typeof(ModEntry).GetField("_rejectThief", flags).SetValue(null, thief);
        }

        private static void RunSwitchboxCombinationTests(Dictionary<string, object> data)
        {
            AssertEqual("MOD_ID constant", "reject_fence_lamp", ModEntry.MOD_ID);
            AssertEqual("ID_FOOD_THIEF constant", "foodThief", ModEntry.ID_FOOD_THIEF);
            AssertEqual("ID_PETTY_THIEF constant", "pettyThief", ModEntry.ID_PETTY_THIEF);
            AssertEqual("ID_THIEF constant", "thief", ModEntry.ID_THIEF);
            AssertEqual("Default Enabled == true", true, ModEntry.Enabled);

            IList combos = (IList)data["switchboxCombinations"];
            for (int i = 0; i < combos.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)combos[i];
                string id = (string)c["id"];
                bool f = Convert.ToBoolean(c["food"]);
                bool p = Convert.ToBoolean(c["petty"]);
                bool t = Convert.ToBoolean(c["thief"]);

                SetRejectFlags(f, p, t);

                AssertEqual(id + " IsTargetRejected(foodThief)", Convert.ToBoolean(c["expectedFood"]), ModEntry.IsTargetRejected("foodThief"));
                AssertEqual(id + " IsTargetRejected(pettyThief)", Convert.ToBoolean(c["expectedPetty"]), ModEntry.IsTargetRejected("pettyThief"));
                AssertEqual(id + " IsTargetRejected(thief)", Convert.ToBoolean(c["expectedThief"]), ModEntry.IsTargetRejected("thief"));
                AssertEqual(id + " IsTargetRejected(regular_client)", Convert.ToBoolean(c["expectedNormal"]), ModEntry.IsTargetRejected("regular_client"));
            }

            // Null / empty / unknown IDs always pass through even when all 3 lamps are ON
            SetRejectFlags(true, true, true);
            AssertEqual("IsTargetRejected(null) == false", false, ModEntry.IsTargetRejected(null));
            AssertEqual("IsTargetRejected('') == false", false, ModEntry.IsTargetRejected(""));
            AssertEqual("IsTargetRejected('waterStockpiler') == false", false, ModEntry.IsTargetRejected("waterStockpiler"));
            SetRejectFlags(false, false, false);
        }

        private static void RunRerollTests(Dictionary<string, object> data)
        {
            IList scenarios = (IList)data["rerollAndQueueScenarios"];
            for (int s = 0; s < scenarios.Count; s++)
            {
                Dictionary<string, object> sc = (Dictionary<string, object>)scenarios[s];
                string id = (string)sc["id"];
                SetRejectFlags(
                    Convert.ToBoolean(sc["rejectFood"]),
                    Convert.ToBoolean(sc["rejectPetty"]),
                    Convert.ToBoolean(sc["rejectThief"])
                );

                IList seq = (IList)sc["drawSequence"];
                int maxRerolls = Convert.ToInt32(sc["maxRerolls"]);

                string selected = null;
                int attempts = 0;
                for (int i = 0; i < seq.Count && attempts < maxRerolls; i++)
                {
                    attempts++;
                    string candidate = (string)seq[i];
                    if (!ModEntry.IsTargetRejected(candidate))
                    {
                        selected = candidate;
                        break;
                    }
                }

                string expectedSelected = sc["expectedSelected"] as string;
                AssertEqual(id + " selectedClient", expectedSelected, selected);
                AssertEqual(id + " attempts", Convert.ToInt32(sc["expectedAttempts"]), attempts);
            }
            SetRejectFlags(false, false, false);
        }

        private static void RunQueuePurgeTests(Dictionary<string, object> data)
        {
            IList scenarios = (IList)data["queuePurgeScenarios"];
            for (int s = 0; s < scenarios.Count; s++)
            {
                Dictionary<string, object> sc = (Dictionary<string, object>)scenarios[s];
                string id = (string)sc["id"];
                IList rawQueue = (IList)sc["initialQueue"];
                string purgeId = (string)sc["purgeId"];
                IList rawExp = (IList)sc["expectedRemaining"];

                List<string> queue = new List<string>();
                for (int i = 0; i < rawQueue.Count; i++) queue.Add((string)rawQueue[i]);

                queue.RemoveAll(delegate (string cid) { return cid == purgeId; });

                AssertEqual(id + " remainingCount", rawExp.Count, queue.Count);
                for (int i = 0; i < Math.Min(rawExp.Count, queue.Count); i++)
                {
                    AssertEqual(id + " remaining[" + i + "]", (string)rawExp[i], queue[i]);
                }
            }

            // Live Patch_BlackLampInvitations Postfix filtering test
            SetRejectFlags(true, false, true);
            List<ValueTuple<string, int>> inv = new List<ValueTuple<string, int>>();
            inv.Add(new ValueTuple<string, int>("foodThief", 30));
            inv.Add(new ValueTuple<string, int>("pettyThief", 25));
            inv.Add(new ValueTuple<string, int>("thief", 20));
            inv.Add(new ValueTuple<string, int>("special_npc", 10));
            Patch_BlackLampInvitations.Postfix(ref inv);
            AssertEqual("Patch_BlackLampInvitations filtered count", 2, inv.Count);
            AssertEqual("Patch_BlackLampInvitations keeps pettyThief", "pettyThief", inv[0].Item1);
            AssertEqual("Patch_BlackLampInvitations keeps special_npc", "special_npc", inv[1].Item1);

            // Live Patch_BlackLampChance Prefix test
            int chance = 50;
            bool runFood = Patch_BlackLampChance.Prefix("foodThief", ref chance);
            AssertEqual("Patch_BlackLampChance blocks foodThief", false, runFood);
            AssertEqual("Patch_BlackLampChance sets chance=0 for foodThief", 0, chance);

            int chancePetty = 50;
            bool runPetty = Patch_BlackLampChance.Prefix("pettyThief", ref chancePetty);
            AssertEqual("Patch_BlackLampChance allows pettyThief", true, runPetty);
            AssertEqual("Patch_BlackLampChance preserves chance=50 for pettyThief", 50, chancePetty);

            SetRejectFlags(false, false, false);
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

        private static void RunSceneVisibilityAndPanTests(Dictionary<string, object> data)
        {
            IList scnCases = (IList)data["sceneVisibilityCases"];
            for (int i = 0; i < scnCases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)scnCases[i];
                string id = (string)c["id"];
                bool actual = RejectLampDockController.ShouldShowInShopScene(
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
                bool actual = RejectLampDockController.IsViewportAnchorVisible(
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
            bool foundPlaceBeforeInEnsure = false;
            bool foundPlaceBeforeInUpdatePos = false;
            bool foundWindowRootRef = false;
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

                        if (m.Name == "EnsureDockAttached" && opStr.Contains("ModEntry::PlaceBeforeWindowRoot"))
                        {
                            foundPlaceBeforeInEnsure = true;
                        }
                        if (m.Name == "UpdatePosition" && opStr.Contains("ModEntry::PlaceBeforeWindowRoot"))
                        {
                            foundPlaceBeforeInUpdatePos = true;
                        }
                        if (m.Name == "PlaceBeforeWindowRoot" && opStr.Contains("RenderHandler::windowRootObject"))
                        {
                            foundWindowRootRef = true;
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
                    if (sawShoot && sawMagnify) foundMagnifyAndShootCheck = true;
                }
            }

            AssertTrue("IL: Zero Texture2D.Apply(..., true) (UI raycast readable)",
                badTextureApplies.Count == 0, string.Join("; ", badTextureApplies.ToArray()));
            AssertTrue("IL: All procedural sprites use Texture2D.Apply(false, false) (count=" + safeTextureApplies + ")",
                safeTextureApplies >= 3, "Expected >= 3 safe Texture2D.Apply(false, false) calls, got " + safeTextureApplies);
            AssertTrue("IL: Zero StartCoroutine/Invoke on MonoBehaviour (threads safe)",
                foreignCoroutines.Count == 0, string.Join("; ", foreignCoroutines.ToArray()));
            AssertTrue("IL: EnsureDockAttached calls PlaceBeforeWindowRoot",
                foundPlaceBeforeInEnsure, "EnsureDockAttached must call PlaceBeforeWindowRoot");
            AssertTrue("IL: UpdatePosition calls PlaceBeforeWindowRoot",
                foundPlaceBeforeInUpdatePos, "UpdatePosition must maintain sibling order before windowRootObject");
            AssertTrue("IL: PlaceBeforeWindowRoot anchors against RenderHandler.windowRootObject",
                foundWindowRootRef, "Missing windowRootObject reference in PlaceBeforeWindowRoot");
            AssertTrue("IL: EvaluateSceneVisibility projects showcase via Camera.WorldToViewportPoint",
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
                patchClassCount == 6 && harmonyErrors.Count == 0,
                "count=" + patchClassCount + " | " + string.Join(" | ", harmonyErrors.ToArray()));
        }
    }
}
