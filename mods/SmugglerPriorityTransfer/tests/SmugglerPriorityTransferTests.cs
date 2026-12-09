using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using DseCecil;
using DseCecil.Cil;
using HarmonyLib;
using SmugglerPriorityTransfer;

namespace SmugglerPriorityTransferTests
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
                Console.WriteLine("Usage: SmugglerPriorityTransferTests.exe <ModDllPath> <AssemblyCSharpPath> <TestDataJsonPath>");
                return 2;
            }

            string modDllPath = args[0];
            string gameDllPath = args[1];
            string testDataPath = args[2];

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            Dictionary<string, object> data = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(testDataPath));

            Console.WriteLine("=== 1. Live ModEntry Defaults & Null-Safety Guards ===");
            RunLiveModEntryGuards();

            Console.WriteLine("=== 2. Smuggler Bay Priority Ordering ===");
            RunBayPriorityTests(data);

            Console.WriteLine("=== 3. Risk Scoring Boundaries (Contraband + Stolen Tiers) ===");
            RunRiskScoringTests(data);

            Console.WriteLine("=== 4. Transfer Routing, Overflow & TryAcceptAll Semantics ===");
            RunTransferRoutingTests(data);

            Console.WriteLine("=== 5. Compiled IL & Harmony Signature Static Regression Audit ===");
            RunIlAndHarmonyAudit(modDllPath, gameDllPath);

            Console.WriteLine("");
            Console.WriteLine("============================================================");
            Console.WriteLine("TEST SUMMARY: Passed=" + _passed + ", Failed=" + _failed);
            Console.WriteLine("============================================================");

            return _failed == 0 ? 0 : 1;
        }

        private static void RunLiveModEntryGuards()
        {
            AssertEqual("ModEntry.MOD_ID", "smuggler_priority_transfer", ModEntry.MOD_ID);
            AssertEqual("ModEntry.Enabled default == true", true, ModEntry.Enabled);
            AssertEqual("ModEntry.RouteContraband default == true", true, ModEntry.RouteContraband);
            AssertEqual("ModEntry.RouteStolen default == true", true, ModEntry.RouteStolen);
            AssertEqual("ModEntry.CheckContainers default == true", true, ModEntry.CheckContainers);
            AssertEqual("ModEntry.HighRiskFirst default == true", true, ModEntry.HighRiskFirst);
            AssertEqual("ModEntry.KeepOverflowOnCounter default == false", false, ModEntry.KeepOverflowOnCounter);

            AssertEqual("IsSmugglerCompartment(null) == false", false, ModEntry.IsSmugglerCompartment(null));
            int score;
            AssertEqual("ShouldRouteToSmugglerBay(null) == false", false, ModEntry.ShouldRouteToSmugglerBay(null, out score));
            AssertEqual("ShouldRouteToSmugglerBay(null) score == 0", 0, score);

            // Verify EmporiumEntry-referencing entry points via reflection (avoids .NET 4.8 JIT on Unity C# 8 DIM interface)
            MethodInfo mPriority = typeof(ModEntry).GetMethod("HandlePriorityTransfer", BindingFlags.Static | BindingFlags.Public);
            MethodInfo mMoveDeal = typeof(ModEntry).GetMethod("HandleMoveDealItem", BindingFlags.Static | BindingFlags.Public);
            AssertTrue("Locate ModEntry.HandlePriorityTransfer", mPriority != null, "Not found");
            AssertTrue("Locate ModEntry.HandleMoveDealItem", mMoveDeal != null, "Not found");

            MethodInfo mBayPrio = typeof(ModEntry).GetMethod("GetSmugglerBayPriority", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            AssertTrue("Locate ModEntry.GetSmugglerBayPriority", mBayPrio != null, "Not found");
            if (mBayPrio != null)
            {
                AssertEqual("GetSmugglerBayPriority(null) == 99", 99, (int)mBayPrio.Invoke(null, new object[] { null }));
            }
        }

        private static int SimBayPriority(string id)
        {
            if (id == "smuggler_bay_mod") return 0;
            if (id == "smuggler_bay") return 1;
            if (id == "be_compact_smuggler_bay") return 2;
            if (id == "smuggler_bay_mini") return 3;
            return 4;
        }

        private static void RunBayPriorityTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["bayPriorityCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                string bayId = (string)c["bayId"];
                int expected = Convert.ToInt32(c["expectedPriority"]);
                AssertEqual(id + " priority(" + bayId + ")", expected, SimBayPriority(bayId));
            }
        }

        private static bool SimScoreSingle(bool contraActive, int contraLvl, bool stolen, long baseVal, long negVal, bool routeContra, bool routeStolen, out int score)
        {
            score = 0;
            bool flagged = false;
            if (routeContra && contraActive)
            {
                flagged = true;
                int lvl = contraLvl <= 0 ? 1 : contraLvl;
                score += lvl * 1000;
            }
            if (routeStolen && stolen)
            {
                flagged = true;
                if (baseVal >= 140L) score += 2500;
                else if (baseVal >= 85L) score += 2000;
                else if (baseVal >= 50L) score += 1500;
                else if (baseVal > 17L) score += 1000;
                else score += 500;
            }
            if (flagged)
            {
                long v = negVal > 999L ? 999L : negVal;
                if (v > 0L) score += (int)v;
            }
            return flagged;
        }

        private static void RunRiskScoringTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["riskScoringCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                int score;
                bool flagged = SimScoreSingle(
                    Convert.ToBoolean(c["contrabandActive"]),
                    Convert.ToInt32(c["contrabandLevel"]),
                    Convert.ToBoolean(c["stolen"]),
                    Convert.ToInt64(c["baseValue"]),
                    Convert.ToInt64(c["negValue"]),
                    Convert.ToBoolean(c["routeContra"]),
                    Convert.ToBoolean(c["routeStolen"]),
                    out score);
                AssertEqual(id + " flagged", Convert.ToBoolean(c["expectedFlagged"]), flagged);
                AssertEqual(id + " score", Convert.ToInt32(c["expectedScore"]), score);
            }
        }

        private class SimBay
        {
            public string Name;
            public int FreeSlots;
            public List<string> Accepted = new List<string>();

            // Mirrors GraphUtils.TryAcceptAll: returns 0 when fully accepted, > 0 when leftover
            public int TryAcceptAll(string itemId)
            {
                if (FreeSlots <= 0) return 1;
                FreeSlots--;
                Accepted.Add(itemId);
                return 0;
            }
        }

        private class SimTransferItem
        {
            public string Id;
            public bool Owned;
            public bool Stolen;
            public bool Contraband;
            public int ContraLvl;
            public long BaseVal;
            public bool Locked;
            public bool IsBay;
            public bool ChildFlagged;
            public int ChildScore;
            public int Score;
            public int OrigIdx;
            public string Location = "counter";
        }

        private static void RunTransferRoutingTests(Dictionary<string, object> data)
        {
            IList scenarios = (IList)data["transferRoutingScenarios"];
            for (int s = 0; s < scenarios.Count; s++)
            {
                Dictionary<string, object> sc = (Dictionary<string, object>)scenarios[s];
                string id = (string)sc["id"];
                bool routeContra = Convert.ToBoolean(sc["routeContraband"]);
                bool routeStolen = Convert.ToBoolean(sc["routeStolen"]);
                bool checkContainers = Convert.ToBoolean(sc["checkContainers"]);
                bool highRiskFirst = Convert.ToBoolean(sc["highRiskFirst"]);
                bool keepOverflow = Convert.ToBoolean(sc["keepOverflow"]);

                List<SimBay> bays = new List<SimBay>();
                IList rawBays = (IList)sc["bays"];
                for (int i = 0; i < rawBays.Count; i++)
                {
                    Dictionary<string, object> rb = (Dictionary<string, object>)rawBays[i];
                    SimBay b = new SimBay();
                    b.Name = (string)rb["name"];
                    b.FreeSlots = Convert.ToInt32(rb["freeSlots"]);
                    bays.Add(b);
                }

                List<SimTransferItem> items = new List<SimTransferItem>();
                IList rawItems = (IList)sc["items"];
                for (int i = 0; i < rawItems.Count; i++)
                {
                    Dictionary<string, object> ri = (Dictionary<string, object>)rawItems[i];
                    SimTransferItem it = new SimTransferItem();
                    it.Id = (string)ri["id"];
                    it.Owned = Convert.ToBoolean(ri["owned"]);
                    it.Stolen = Convert.ToBoolean(ri["stolen"]);
                    it.Contraband = Convert.ToBoolean(ri["contraband"]);
                    it.ContraLvl = Convert.ToInt32(ri["contraLvl"]);
                    it.BaseVal = Convert.ToInt64(ri["baseVal"]);
                    it.Locked = Convert.ToBoolean(ri["locked"]);
                    it.IsBay = Convert.ToBoolean(ri["isBay"]);
                    it.ChildFlagged = Convert.ToBoolean(ri["childFlagged"]);
                    it.ChildScore = Convert.ToInt32(ri["childScore"]);
                    it.OrigIdx = i;
                    items.Add(it);
                }

                // Mirror ModEntry.HandlePriorityTransfer
                List<SimTransferItem> flagged = new List<SimTransferItem>();
                List<SimTransferItem> normalOwned = new List<SimTransferItem>();
                for (int i = 0; i < items.Count; i++)
                {
                    SimTransferItem it = items[i];
                    if (!it.Owned) continue;

                    int selfScore;
                    bool shouldRoute = false;
                    if (!it.IsBay)
                    {
                        shouldRoute = SimScoreSingle(it.Contraband, it.ContraLvl, it.Stolen, it.BaseVal, 0, routeContra, routeStolen, out selfScore);
                        int totalScore = shouldRoute ? selfScore : 0;
                        if (checkContainers && !it.Locked && it.ChildFlagged)
                        {
                            shouldRoute = true;
                            if (it.ChildScore > totalScore) totalScore = it.ChildScore;
                        }
                        it.Score = totalScore;
                    }

                    if (shouldRoute) flagged.Add(it);
                    else normalOwned.Add(it);
                }

                bool runVanilla = true;
                if (flagged.Count > 0)
                {
                    if (highRiskFirst && flagged.Count > 1)
                    {
                        flagged.Sort(delegate (SimTransferItem a, SimTransferItem b)
                        {
                            int cmp = b.Score.CompareTo(a.Score);
                            return cmp != 0 ? cmp : a.OrigIdx.CompareTo(b.OrigIdx);
                        });
                    }

                    for (int i = 0; i < flagged.Count; i++)
                    {
                        for (int bIdx = 0; bIdx < bays.Count; bIdx++)
                        {
                            if (flagged[i].Location != "counter") break;
                            int rem = bays[bIdx].TryAcceptAll(flagged[i].Id);
                            if (rem <= 0)
                            {
                                flagged[i].Location = "bay";
                                break;
                            }
                        }
                    }

                    if (keepOverflow)
                    {
                        for (int i = 0; i < normalOwned.Count; i++)
                        {
                            if (normalOwned[i].Location == "counter") normalOwned[i].Location = "normal";
                        }
                        runVanilla = false;
                    }
                }

                if (runVanilla)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        if (items[i].Owned && items[i].Location == "counter")
                        {
                            items[i].Location = "normal";
                        }
                    }
                }

                List<string> actualBay = new List<string>();
                List<string> actualNormal = new List<string>();
                List<string> actualCounter = new List<string>();
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i].Location == "bay") actualBay.Add(items[i].Id);
                    else if (items[i].Location == "normal") actualNormal.Add(items[i].Id);
                    else actualCounter.Add(items[i].Id);
                }

                actualBay.Sort();
                actualNormal.Sort();
                actualCounter.Sort();

                List<string> expBay = ToSortedList((IList)sc["expectedInBay"]);
                List<string> expNormal = ToSortedList((IList)sc["expectedInNormal"]);
                List<string> expCounter = ToSortedList((IList)sc["expectedOnCounter"]);

                AssertEqual(id + " inBay", string.Join(",", expBay.ToArray()), string.Join(",", actualBay.ToArray()));
                AssertEqual(id + " inNormal", string.Join(",", expNormal.ToArray()), string.Join(",", actualNormal.ToArray()));
                AssertEqual(id + " onCounter", string.Join(",", expCounter.ToArray()), string.Join(",", actualCounter.ToArray()));
                AssertEqual(id + " runVanilla", Convert.ToBoolean(sc["expectedRunVanilla"]), runVanilla);
            }
        }

        private static List<string> ToSortedList(IList raw)
        {
            List<string> res = new List<string>();
            for (int i = 0; i < raw.Count; i++) res.Add((string)raw[i]);
            res.Sort();
            return res;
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

            bool callsTryAcceptAll = false;
            bool guardsLockedContainer = false;
            bool checksMoveBoughtOption = false;
            bool checksOutsideGuard = false;
            bool checksContrabandNone = false;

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

                        if (m.Name == "TryInsertIntoSmugglerBays" && opStr.Contains("GraphUtils::TryAcceptAll"))
                        {
                            callsTryAcceptAll = true;
                        }
                        if (m.Name == "ShouldRouteToSmugglerBay" && opStr.Contains("GeneralHelper::IsItemLocked"))
                        {
                            guardsLockedContainer = true;
                        }
                        if (m.Name == "HandleMoveDealItem" && opStr.Contains("MoveBoughtItemsToInventory"))
                        {
                            checksMoveBoughtOption = true;
                        }
                        if (m.Name == "HandleMoveDealItem" && opStr.Contains("isOutside"))
                        {
                            checksOutsideGuard = true;
                        }
                        if (m.Name == "IsActiveContraband" && ins.OpCode == OpCodes.Ldstr && opStr == "CONTRABAND_LEVEL_NONE")
                        {
                            checksContrabandNone = true;
                        }
                    }
                }
            }

            AssertTrue("IL: Zero Texture2D.Apply(..., true)", badTextureApplies.Count == 0, string.Join("; ", badTextureApplies.ToArray()));
            AssertTrue("IL: Zero StartCoroutine/Invoke on MonoBehaviour", foreignCoroutines.Count == 0, string.Join("; ", foreignCoroutines.ToArray()));
            AssertTrue("IL: TryInsertIntoSmugglerBays uses GraphUtils.TryAcceptAll", callsTryAcceptAll, "Missing GraphUtils.TryAcceptAll");
            AssertTrue("IL: ShouldRouteToSmugglerBay guards locked containers via IsItemLocked", guardsLockedContainer, "Missing IsItemLocked guard");
            AssertTrue("IL: HandleMoveDealItem respects EmporiumOption.MoveBoughtItemsToInventory", checksMoveBoughtOption, "Missing MoveBoughtItemsToInventory check");
            AssertTrue("IL: HandleMoveDealItem skips when MapUIManager.isOutside", checksOutsideGuard, "Missing isOutside guard");
            AssertTrue("IL: IsActiveContraband filters CONTRABAND_LEVEL_NONE", checksContrabandNone, "Missing CONTRABAND_LEVEL_NONE check");

            VerifyHarmonyPatches(modAsm, gameAsm, 3);
        }

        private static void VerifyHarmonyPatches(AssemblyDefinition modAsm, AssemblyDefinition gameAsm, int expectedPatchCount)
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
                patchClassCount == expectedPatchCount && harmonyErrors.Count == 0,
                "expected=" + expectedPatchCount + ", actual=" + patchClassCount + " | " + string.Join(" | ", harmonyErrors.ToArray()));
        }
    }
}
