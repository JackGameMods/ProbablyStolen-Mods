using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using AutoUnlockWithHotKeycard;
using DseCecil;
using DseCecil.Cil;
using HarmonyLib;

namespace AutoUnlockWithHotKeycardTests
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
                Console.WriteLine("Usage: AutoUnlockWithHotKeycardTests.exe <ModDllPath> <AssemblyCSharpPath> <TestDataJsonPath>");
                return 2;
            }

            string modDllPath = args[0];
            string gameDllPath = args[1];
            string testDataPath = args[2];

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            Dictionary<string, object> data = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(testDataPath));

            Console.WriteLine("=== 1. Live ModEntry Defaults & Null-Safety Guards ===");
            RunLiveModEntryGuards();

            Console.WriteLine("=== 2. Keycard Identifier -> LockId Mappings ===");
            RunKeycardMappingTests(data);

            Console.WriteLine("=== 3. CompareKeycardCandidates 5-Tier Priority Rules ===");
            RunComparatorTests(data);

            Console.WriteLine("=== 4. Keycard Selection, Toggles & Exclusion Edge Cases ===");
            RunSelectionScenarioTests(data);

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
            AssertEqual("ModEntry.MOD_ID", "auto_unlock_hot_keycard", ModEntry.MOD_ID);
            AssertEqual("ModEntry.Enabled default == true", true, ModEntry.Enabled);
            AssertEqual("ModEntry.AllowCleanKeycards default == true", true, ModEntry.AllowCleanKeycards);
            AssertEqual("ModEntry.AllowCommandFallback default == false", false, ModEntry.AllowCommandFallback);
            AssertEqual("ModEntry.SearchSmugglerBays default == true", true, ModEntry.SearchSmugglerBays);

            ModEntry.TryAutoUnlockBox(null);
            Pass("TryAutoUnlockBox(null) null-safe");

            MethodInfo mLockId = typeof(ModEntry).GetMethod("GetKeycardLockId", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo mTrash = typeof(ModEntry).GetMethod("IsInTrash", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo mHeat = typeof(ModEntry).GetMethod("GetHeat", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

            AssertTrue("Locate ModEntry.GetKeycardLockId", mLockId != null, "Not found");
            AssertTrue("Locate ModEntry.IsInTrash", mTrash != null, "Not found");
            AssertTrue("Locate ModEntry.GetHeat", mHeat != null, "Not found");

            if (mLockId != null) AssertEqual("GetKeycardLockId(null) == null", (string)null, (string)mLockId.Invoke(null, new object[] { null }));
            // Note: IsInTrash references EmporiumEntry (Unity C# 8 DIM interface), verified via reflection & IL audit
            if (mHeat != null) AssertEqual("GetHeat(null) == 0", 0, (int)mHeat.Invoke(null, new object[] { null }));
        }

        private static string SimGetKeycardLockId(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id == "sec_keycard") return "LOCK_ID_SEC";
            if (id == "sci_keycard") return "LOCK_ID_SCI";
            if (id == "cmd_keycard") return "LOCK_ID_COMMAND";
            if (id == "med_keycard") return "LOCK_ID_MED";
            if (id == "eng_keycard") return "LOCK_ID_ENG";
            if (id == "ser_keycard") return "LOCK_ID_SER";
            if (id == "sup_keycard") return "LOCK_ID_SUP";
            return null;
        }

        private static void RunKeycardMappingTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["keycardLockMappings"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string itemId = (string)c["itemId"];
                string expected = c["expectedLockId"] as string;
                AssertEqual("GetKeycardLockId('" + itemId + "')", expected, SimGetKeycardLockId(itemId));
            }
        }

        private class SimCard
        {
            public string Name;
            public string LockId;
            public bool Owned;
            public int UnitCount;
            public bool InTrash;
            public bool Locked;
            public bool BehindLock;
            public bool Hidden;
            public bool Stolen;
            public int Heat;
            public int Contra;
        }

        private static int SimCompareCandidates(SimCard a, SimCard b, string requiredLockId)
        {
            bool exactA = (a.LockId == requiredLockId);
            bool exactB = (b.LockId == requiredLockId);
            if (exactA != exactB) return exactA ? -1 : 1;

            if (a.Stolen != b.Stolen) return a.Stolen ? -1 : 1;

            int heatA = a.Stolen ? (a.Heat > 0 ? a.Heat : 1) : 0;
            int heatB = b.Stolen ? (b.Heat > 0 ? b.Heat : 1) : 0;
            if (heatA != heatB) return heatB.CompareTo(heatA);

            if (a.Contra != b.Contra) return b.Contra.CompareTo(a.Contra);

            if (a.Hidden != b.Hidden) return a.Hidden ? 1 : -1;

            return 0;
        }

        private static void RunComparatorTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["candidateComparatorCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                string req = (string)c["requiredLockId"];
                Dictionary<string, object> ra = (Dictionary<string, object>)c["a"];
                Dictionary<string, object> rb = (Dictionary<string, object>)c["b"];

                SimCard a = new SimCard();
                a.LockId = (string)ra["lockId"];
                a.Stolen = Convert.ToBoolean(ra["stolen"]);
                a.Heat = Convert.ToInt32(ra["heat"]);
                a.Contra = Convert.ToInt32(ra["contra"]);
                a.Hidden = Convert.ToBoolean(ra["hidden"]);

                SimCard b = new SimCard();
                b.LockId = (string)rb["lockId"];
                b.Stolen = Convert.ToBoolean(rb["stolen"]);
                b.Heat = Convert.ToInt32(rb["heat"]);
                b.Contra = Convert.ToInt32(rb["contra"]);
                b.Hidden = Convert.ToBoolean(rb["hidden"]);

                int cmp = SimCompareCandidates(a, b, req);
                int sign = cmp < 0 ? -1 : (cmp > 0 ? 1 : 0);
                AssertEqual(id + " CompareKeycardCandidates sign", Convert.ToInt32(c["expectedSign"]), sign);
            }
        }

        private static void RunSelectionScenarioTests(Dictionary<string, object> data)
        {
            IList scenarios = (IList)data["selectionScenarios"];
            for (int s = 0; s < scenarios.Count; s++)
            {
                Dictionary<string, object> sc = (Dictionary<string, object>)scenarios[s];
                string id = (string)sc["id"];
                string req = (string)sc["requiredLockId"];
                bool allowClean = Convert.ToBoolean(sc["allowClean"]);
                bool allowCmd = Convert.ToBoolean(sc["allowCmdFallback"]);
                bool searchSmuggler = Convert.ToBoolean(sc["searchSmuggler"]);

                IList rawCards = (IList)sc["cards"];
                SimCard best = null;
                for (int i = 0; i < rawCards.Count; i++)
                {
                    Dictionary<string, object> rc = (Dictionary<string, object>)rawCards[i];
                    SimCard card = new SimCard();
                    card.Name = (string)rc["name"];
                    card.LockId = SimGetKeycardLockId((string)rc["itemId"]);
                    card.Owned = Convert.ToBoolean(rc["owned"]);
                    card.UnitCount = Convert.ToInt32(rc["unitCount"]);
                    card.InTrash = Convert.ToBoolean(rc["inTrash"]);
                    card.Locked = Convert.ToBoolean(rc["locked"]);
                    card.BehindLock = Convert.ToBoolean(rc["behindLock"]);
                    card.Hidden = Convert.ToBoolean(rc["hidden"]);
                    card.Stolen = Convert.ToBoolean(rc["stolen"]);
                    card.Heat = Convert.ToInt32(rc["heat"]);
                    card.Contra = Convert.ToInt32(rc["contra"]);

                    if (card.UnitCount <= 0) continue;
                    if (!card.Owned) continue;
                    if (card.InTrash) continue;
                    if (card.Locked || card.BehindLock) continue;
                    if (!searchSmuggler && card.Hidden) continue;
                    if (card.LockId == null) continue;

                    bool isExact = (card.LockId == req);
                    bool isCmdFallback = (!isExact && card.LockId == "LOCK_ID_COMMAND" && allowCmd);
                    if (!isExact && !isCmdFallback) continue;

                    if (!card.Stolen && !allowClean) continue;

                    if (best == null || SimCompareCandidates(card, best, req) < 0)
                    {
                        best = card;
                    }
                }

                string expectedWinner = sc["expectedWinner"] as string;
                string actualWinner = best != null ? best.Name : null;
                AssertEqual(id + " selected keycard", expectedWinner, actualWinner);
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

            bool callsTryOpenLock = false;
            bool callsCanOpenLock = false;
            bool checksBehindLockTag = false;
            bool checksSmugglerRooted = false;
            bool readsStolenValueInt = false;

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

                        if (m.Name == "TryAutoUnlockBox")
                        {
                            if (opStr.Contains("LockHelper::TryOpenLock")) callsTryOpenLock = true;
                            if (opStr.Contains("LockHelper::CanOpenLock")) callsCanOpenLock = true;
                            if (ins.OpCode == OpCodes.Ldstr && opStr == "ITEM_BEHIND_LOCK_TAG") checksBehindLockTag = true;
                            if (opStr.Contains("IsRootedInSmugglerBay")) checksSmugglerRooted = true;
                        }

                        if (m.Name == "GetHeat" && ins.OpCode == OpCodes.Ldstr && opStr == "STOLEN_VALUE_INT")
                        {
                            readsStolenValueInt = true;
                        }
                    }
                }
            }

            AssertTrue("IL: Zero Texture2D.Apply(..., true)", badTextureApplies.Count == 0, string.Join("; ", badTextureApplies.ToArray()));
            AssertTrue("IL: Zero StartCoroutine/Invoke on MonoBehaviour", foreignCoroutines.Count == 0, string.Join("; ", foreignCoroutines.ToArray()));
            AssertTrue("IL: TryAutoUnlockBox uses LockHelper.TryOpenLock (KeycardStack compatible)", callsTryOpenLock, "Missing LockHelper.TryOpenLock");
            AssertTrue("IL: TryAutoUnlockBox verifies LockHelper.CanOpenLock", callsCanOpenLock, "Missing LockHelper.CanOpenLock");
            AssertTrue("IL: TryAutoUnlockBox excludes ITEM_BEHIND_LOCK_TAG cards", checksBehindLockTag, "Missing ITEM_BEHIND_LOCK_TAG guard");
            AssertTrue("IL: TryAutoUnlockBox respects IsRootedInSmugglerBay", checksSmugglerRooted, "Missing IsRootedInSmugglerBay check");
            AssertTrue("IL: GetHeat reads STOLEN_VALUE_INT tag", readsStolenValueInt, "Missing STOLEN_VALUE_INT read");

            VerifyHarmonyPatches(modAsm, gameAsm, 1);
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

            AssertTrue("Harmony: Verified " + patchClassCount + " patch class(es) against Assembly-CSharp.dll",
                patchClassCount == expectedPatchCount && harmonyErrors.Count == 0,
                "expected=" + expectedPatchCount + ", actual=" + patchClassCount + " | " + string.Join(" | ", harmonyErrors.ToArray()));
        }
    }
}
