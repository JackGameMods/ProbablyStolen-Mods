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

            Console.WriteLine("=== 2. Keycard Identifier -> LockId Mappings (Live ModEntry.GetKeycardLockIdByIdentifier) ===");
            RunKeycardMappingTests(data);

            Console.WriteLine("=== 3. Keycard, Compactor Tool & Module Extractor Priority Rules ===");
            RunComparatorTests(data);

            Console.WriteLine("=== 4. Keycard & Hacked Keycard Selection, Toggles & Exclusion Edge Cases ===");
            RunSelectionScenarioTests(data);

            Console.WriteLine("=== 5. Anti-Tamper Wire Circuit Detonation Topology Simulator ===");
            RunCircuitTopologyTests(data);

            Console.WriteLine("=== 6. Compiled IL & Harmony Signature Static Regression Audit ===");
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
            AssertEqual("ModEntry.UseHackedKeycards default == true", true, ModEntry.UseHackedKeycards);
            AssertEqual("ModEntry.UnlockCardSwipers default == true", true, ModEntry.UnlockCardSwipers);
            AssertEqual("ModEntry.UnscrewOnDoubleClick default == true", true, ModEntry.UnscrewOnDoubleClick);
            AssertEqual("ModEntry.CutStructuralPanels default == true", true, ModEntry.CutStructuralPanels);
            AssertEqual("ModEntry.CutWiresOnDoubleClick default == true", true, ModEntry.CutWiresOnDoubleClick);
            AssertEqual("ModEntry.ExtractAntiTamperOnDoubleClick default == true", true, ModEntry.ExtractAntiTamperOnDoubleClick);
            AssertEqual("ModEntry.ExtractStuckModules default == true", true, ModEntry.ExtractStuckModules);
            AssertEqual("ModEntry.SafeDismantleGuard (cheat/assist) default == false", false, ModEntry.SafeDismantleGuard);
            AssertEqual("ModEntry.AllowCleanKeycards default == true", true, ModEntry.AllowCleanKeycards);
            AssertEqual("ModEntry.AllowCommandFallback default == false", false, ModEntry.AllowCommandFallback);
            AssertEqual("ModEntry.SearchSmugglerBays default == true", true, ModEntry.SearchSmugglerBays);

            ModEntry.TryAutoUnlockBox(null);
            Pass("TryAutoUnlockBox(null) null-safe");
            AssertEqual("TryAutoUnlockTarget(null) == false", false, ModEntry.TryAutoUnlockTarget(null));
            AssertEqual("TryAutoUnscrew(null) == false", false, ModEntry.TryAutoUnscrew(null));
            AssertEqual("TryAutoCutStructuralPanel(null) == false", false, ModEntry.TryAutoCutStructuralPanel(null));
            AssertEqual("TryAutoPryAccessPanel(null) == false", false, ModEntry.TryAutoPryAccessPanel(null));
            AssertEqual("TryAutoCutWire(null) == false", false, ModEntry.TryAutoCutWire(null));
            AssertEqual("TryAutoExtractAntiTamper(null) == false", false, ModEntry.TryAutoExtractAntiTamper(null));
            AssertEqual("TryAutoExtractStuckModule(null) == false", false, ModEntry.TryAutoExtractStuckModule(null));
            AssertEqual("WouldWireCutDetonateCircuit null-safe", false, ModEntry.WouldWireCutDetonateCircuit(0, null, null, null, null, false));
            AssertEqual("IsOwnerGameplayLocked(null) == false", false, ModEntry.IsOwnerGameplayLocked(null));
            AssertEqual("ShouldTreatWindowLockAsGameplayLock(unlocked, false) == false", false, ModEntry.ShouldTreatWindowLockAsGameplayLock(false, false));
            AssertEqual("ShouldTreatWindowLockAsGameplayLock(locked, stealUI unlocked owner) == false", false, ModEntry.ShouldTreatWindowLockAsGameplayLock(true, true));
            AssertEqual("ShouldTreatWindowLockAsGameplayLock(locked, genuine lock) == true", true, ModEntry.ShouldTreatWindowLockAsGameplayLock(true, false));

            MethodInfo mWinLock = typeof(ModEntry).GetMethod("IsWindowLockedForGameplay", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            AssertTrue("Locate ModEntry.IsWindowLockedForGameplay", mWinLock != null, "Not found");

            MethodInfo mLockId = typeof(ModEntry).GetMethod("GetKeycardLockId", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo mTrash = typeof(ModEntry).GetMethod("IsInTrash", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo mAncestor = typeof(ModEntry).GetMethod("IsBlockedByAncestorLockOrSelf", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo mHeat = typeof(ModEntry).GetMethod("GetHeat", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo mUses = typeof(ModEntry).GetMethod("GetRemainingUses", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

            AssertTrue("Locate ModEntry.GetKeycardLockId", mLockId != null, "Not found");
            AssertTrue("Locate ModEntry.IsInTrash", mTrash != null, "Not found");
            AssertTrue("Locate ModEntry.IsBlockedByAncestorLockOrSelf", mAncestor != null, "Not found");
            AssertTrue("Locate ModEntry.GetHeat", mHeat != null, "Not found");
            AssertTrue("Locate ModEntry.GetRemainingUses", mUses != null, "Not found");

            if (mLockId != null) AssertEqual("GetKeycardLockId(null) == null", (string)null, (string)mLockId.Invoke(null, new object[] { null }));
            if (mHeat != null) AssertEqual("GetHeat(null) == 0", 0, (int)mHeat.Invoke(null, new object[] { null }));
            if (mUses != null) AssertEqual("GetRemainingUses(null) == 0", 0, (int)mUses.Invoke(null, new object[] { null }));
        }

        private static void RunKeycardMappingTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["keycardLockMappings"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string itemId = (string)c["itemId"];
                string expected = c["expectedLockId"] as string;
                AssertEqual("GetKeycardLockIdByIdentifier('" + itemId + "')", expected, ModEntry.GetKeycardLockIdByIdentifier(itemId));
            }
        }

        private class SimCard
        {
            public string Name;
            public string ItemId;
            public bool IsHacked;
            public Dictionary<string, int> Charges;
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

        private static int GetChargeCount(SimCard card, string lockId)
        {
            if (card == null || card.Charges == null || string.IsNullOrEmpty(lockId)) return 0;
            int val;
            return card.Charges.TryGetValue(lockId, out val) ? val : 0;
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

                int cmp = ModEntry.CompareCandidateSpecs(
                    (string)ra["lockId"],
                    Convert.ToBoolean(ra["isHacked"]),
                    Convert.ToBoolean(ra["stolen"]),
                    Convert.ToInt32(ra["heat"]),
                    Convert.ToInt32(ra["contra"]),
                    Convert.ToBoolean(ra["inTrash"]),
                    Convert.ToBoolean(ra["hidden"]),
                    (string)rb["lockId"],
                    Convert.ToBoolean(rb["isHacked"]),
                    Convert.ToBoolean(rb["stolen"]),
                    Convert.ToInt32(rb["heat"]),
                    Convert.ToInt32(rb["contra"]),
                    Convert.ToBoolean(rb["inTrash"]),
                    Convert.ToBoolean(rb["hidden"]),
                    req);

                int sign = cmp < 0 ? -1 : (cmp > 0 ? 1 : 0);
                AssertEqual(id + " ModEntry.CompareCandidateSpecs sign", Convert.ToInt32(c["expectedSign"]), sign);
            }

            IList screwCases = (IList)data["screwToolComparatorCases"];
            for (int i = 0; i < screwCases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)screwCases[i];
                string id = (string)c["id"];
                Dictionary<string, object> ra = (Dictionary<string, object>)c["a"];
                Dictionary<string, object> rb = (Dictionary<string, object>)c["b"];

                int cmp = ModEntry.CompareScrewToolSpecs(
                    Convert.ToBoolean(ra["isOrganizer"]),
                    Convert.ToBoolean(ra["hasRoom"]),
                    Convert.ToBoolean(ra["hidden"]),
                    Convert.ToBoolean(rb["isOrganizer"]),
                    Convert.ToBoolean(rb["hasRoom"]),
                    Convert.ToBoolean(rb["hidden"]));

                int sign = cmp < 0 ? -1 : (cmp > 0 ? 1 : 0);
                AssertEqual(id + " ModEntry.CompareScrewToolSpecs sign", Convert.ToInt32(c["expectedSign"]), sign);
            }

            IList extCases = (IList)data["extractorComparatorCases"];
            for (int i = 0; i < extCases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)extCases[i];
                string id = (string)c["id"];
                Dictionary<string, object> ra = (Dictionary<string, object>)c["a"];
                Dictionary<string, object> rb = (Dictionary<string, object>)c["b"];

                int cmp = ModEntry.CompareExtractorSpecs(
                    Convert.ToBoolean(ra["isAdvanced"]),
                    Convert.ToInt32(ra["uses"]),
                    Convert.ToBoolean(ra["hidden"]),
                    Convert.ToBoolean(rb["isAdvanced"]),
                    Convert.ToInt32(rb["uses"]),
                    Convert.ToBoolean(rb["hidden"]));

                int sign = cmp < 0 ? -1 : (cmp > 0 ? 1 : 0);
                AssertEqual(id + " ModEntry.CompareExtractorSpecs sign", Convert.ToInt32(c["expectedSign"]), sign);
            }

            // Outside / Dumping Ground (inReach) priority tie-breaker checks
            AssertEqual("DG-01 Backpack compactor with room beats shop compactor with room",
                -1, Math.Sign(ModEntry.CompareScrewToolSpecs(true, true, true, false, true, true, false, false)));
            AssertEqual("DG-02 Shop compactor with room beats backpack basic tool (absorbs salvage)",
                -1, Math.Sign(ModEntry.CompareScrewToolSpecs(true, true, false, false, false, false, true, false)));
            AssertEqual("DG-03 Backpack basic tool beats shop basic tool",
                -1, Math.Sign(ModEntry.CompareScrewToolSpecs(false, false, true, false, false, false, false, false)));
            AssertEqual("DG-04 Backpack Advanced Extractor beats shop Advanced Extractor",
                -1, Math.Sign(ModEntry.CompareExtractorSpecs(true, 999, true, false, true, 999, false, false)));
            AssertEqual("DG-05 Backpack keycard beats identical shop keycard when outside",
                -1, Math.Sign(ModEntry.CompareCandidateSpecs(
                    "LOCK_ID_SEC", false, true, 2, 1, true, false, false,
                    "LOCK_ID_SEC", false, true, 2, 1, false, false, false,
                    "LOCK_ID_SEC")));
        }

        private static void RunCircuitTopologyTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["circuitAntiTamperCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                int targetIdx = Convert.ToInt32(c["targetWireIdx"]);
                bool cutRun = Convert.ToBoolean(c["cutConnectedRun"]);
                bool expected = Convert.ToBoolean(c["expectedDetonate"]);

                IList rawAdj = (IList)c["adj"];
                int n = rawAdj.Count;
                int[][] adj = new int[n][];
                for (int u = 0; u < n; u++)
                {
                    IList row = (IList)rawAdj[u];
                    adj[u] = new int[row.Count];
                    for (int k = 0; k < row.Count; k++) adj[u][k] = Convert.ToInt32(row[k]);
                }

                IList rawWire = (IList)c["isWire"];
                IList rawPower = (IList)c["isLivePower"];
                IList rawAt = (IList)c["isArmedAntiTamper"];
                bool[] isWire = new bool[n];
                bool[] isPower = new bool[n];
                bool[] isAt = new bool[n];
                for (int u = 0; u < n; u++)
                {
                    isWire[u] = Convert.ToBoolean(rawWire[u]);
                    isPower[u] = Convert.ToBoolean(rawPower[u]);
                    isAt[u] = Convert.ToBoolean(rawAt[u]);
                }

                bool actual = ModEntry.WouldWireCutDetonateCircuit(targetIdx, adj, isWire, isPower, isAt, cutRun);
                AssertEqual(id + " ModEntry.WouldWireCutDetonateCircuit", expected, actual);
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
                bool useHacked = Convert.ToBoolean(sc["useHacked"]);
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
                    card.ItemId = (string)rc["itemId"];
                    card.IsHacked = Convert.ToBoolean(rc["isHacked"]);
                    card.Charges = new Dictionary<string, int>();
                    if (rc.ContainsKey("charges") && rc["charges"] != null)
                    {
                        Dictionary<string, object> chMap = (Dictionary<string, object>)rc["charges"];
                        foreach (KeyValuePair<string, object> kv in chMap)
                        {
                            card.Charges[kv.Key] = Convert.ToInt32(kv.Value);
                        }
                    }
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

                    if (card.IsHacked)
                    {
                        if (!useHacked) continue;
                        if (GetChargeCount(card, req) > 0)
                        {
                            card.LockId = req;
                        }
                        else if (req != "LOCK_ID_COMMAND" && allowCmd && GetChargeCount(card, "LOCK_ID_COMMAND") > 0)
                        {
                            card.LockId = "LOCK_ID_COMMAND";
                        }
                        if (card.LockId == null) continue;
                    }
                    else
                    {
                        card.LockId = ModEntry.GetKeycardLockIdByIdentifier(card.ItemId);
                        if (card.LockId == null) continue;

                        bool isExact = (card.LockId == req);
                        bool isCmdFallback = (!isExact && card.LockId == "LOCK_ID_COMMAND" && allowCmd);
                        if (!isExact && !isCmdFallback) continue;
                        if (!card.Stolen && !allowClean) continue;
                    }

                    if (!card.Owned) continue;
                    if (card.Locked || card.BehindLock) continue;
                    if (card.InTrash && !card.IsHacked) continue;
                    if (!searchSmuggler && card.Hidden) continue;

                    if (best == null || ModEntry.CompareCandidateSpecs(
                        card.LockId, card.IsHacked, card.Stolen, card.Heat, card.Contra, card.InTrash, card.Hidden,
                        best.LockId, best.IsHacked, best.Stolen, best.Heat, best.Contra, best.InTrash, best.Hidden,
                        req) < 0)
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
            bool callsIsHackedKeycard = false;
            bool callsGetCharges = false;
            bool callsUseOnLock = false;
            bool callsIsLockedSwiper = false;
            bool callsOnScrewdriverUsed = false;
            bool callsOnWelderUsed = false;
            bool callsPryAccessPanel = false;
            bool callsOnWireCutterUsed = false;
            bool callsOnWireSpoolerUsed = false;
            bool callsCutsConnectedWires = false;
            bool callsExtractAntiTamperViaScrewdriver = false;
            bool callsSetModuleUnstuck = false;
            bool callsUseCountCanUse = false;
            bool callsUseCountUse = false;
            bool checksBehindLockTag = false;
            bool checksSmugglerRooted = false;
            bool checksLiveTrashcanWindow = false;
            bool checksSmugglerBayModExemption = false;
            bool readsStolenValueInt = false;
            bool checksStealUiEmbeddedWindow = false;
            bool checksIsOutsideReach = false;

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

                        if (m.Name == "TryAutoUnlockTarget")
                        {
                            if (opStr.Contains("LockHelper::TryOpenLock")) callsTryOpenLock = true;
                            if (opStr.Contains("LockHelper::CanOpenLock")) callsCanOpenLock = true;
                            if (opStr.Contains("HackedKeycardHelper::IsHackedKeycard")) callsIsHackedKeycard = true;
                            if (opStr.Contains("HackedKeycardHelper::GetCharges")) callsGetCharges = true;
                            if (opStr.Contains("HackedKeycardHelper::UseOnLock")) callsUseOnLock = true;
                            if (opStr.Contains("RuinedMachineHelper::IsLockedSwiper")) callsIsLockedSwiper = true;
                            if (ins.OpCode == OpCodes.Ldstr && opStr == "ITEM_BEHIND_LOCK_TAG") checksBehindLockTag = true;
                            if (opStr.Contains("IsRootedInSmugglerBay")) checksSmugglerRooted = true;
                        }

                        if (m.Name == "TryAutoUnscrew" && opStr.Contains("RuinedMachineHelper::OnScrewdriverUsed"))
                        {
                            callsOnScrewdriverUsed = true;
                        }

                        if (m.Name == "TryAutoCutStructuralPanel" && opStr.Contains("RuinedMachineHelper::OnWelderUsed"))
                        {
                            callsOnWelderUsed = true;
                        }

                        if (m.Name == "TryAutoPryAccessPanel" && opStr.Contains("RuinedMachineHelper::PryAccessPanel"))
                        {
                            callsPryAccessPanel = true;
                        }

                        if (m.Name == "TryAutoCutWire")
                        {
                            if (opStr.Contains("RuinedMachineHelper::OnWireCutterUsed")) callsOnWireCutterUsed = true;
                            if (opStr.Contains("RuinedMachineHelper::OnWireSpoolerUsed")) callsOnWireSpoolerUsed = true;
                            if (opStr.Contains("MaterialCompactorHelper::CutsConnectedWires")) callsCutsConnectedWires = true;
                        }

                        if (m.Name == "TryAutoExtractAntiTamper" && opStr.Contains("RuinedMachineHelper::OnScrewdriverUsed"))
                        {
                            callsExtractAntiTamperViaScrewdriver = true;
                        }

                        if (m.Name == "TryAutoExtractStuckModule")
                        {
                            if (opStr.Contains("ModuleHelper::SetModuleUnstuck")) callsSetModuleUnstuck = true;
                            if (opStr.Contains("UseCountHelper::CanUse")) callsUseCountCanUse = true;
                            if (opStr.Contains("UseCountHelper::Use")) callsUseCountUse = true;
                        }

                        if (m.Name == "GetLiveTrashcanGrid" && opStr.Contains("EmporiumEntry::get_trashcan"))
                        {
                            checksLiveTrashcanWindow = true;
                        }

                        if (m.Name == "IsInTrash" && ins.OpCode == OpCodes.Ldstr && opStr == "smuggler_bay_mod")
                        {
                            checksSmugglerBayModExemption = true;
                        }

                        if (m.Name == "GetHeat" && ins.OpCode == OpCodes.Ldstr && opStr == "STOLEN_VALUE_INT")
                        {
                            readsStolenValueInt = true;
                        }

                        if (m.Name == "IsWindowLockedForGameplay" && opStr.Contains("GameSlotInventory::stealUI"))
                        {
                            checksStealUiEmbeddedWindow = true;
                        }

                        if (m.Name == "IsInLocalReach" && opStr.Contains("MapUIManager::get_isOutside"))
                        {
                            checksIsOutsideReach = true;
                        }
                    }
                }
            }

            AssertTrue("IL: Zero Texture2D.Apply(..., true)", badTextureApplies.Count == 0, string.Join("; ", badTextureApplies.ToArray()));
            AssertTrue("IL: Zero StartCoroutine/Invoke on MonoBehaviour", foreignCoroutines.Count == 0, string.Join("; ", foreignCoroutines.ToArray()));
            AssertTrue("IL: TryAutoUnlockTarget uses LockHelper.TryOpenLock (KeycardStack compatible)", callsTryOpenLock, "Missing LockHelper.TryOpenLock");
            AssertTrue("IL: TryAutoUnlockTarget verifies LockHelper.CanOpenLock", callsCanOpenLock, "Missing LockHelper.CanOpenLock");
            AssertTrue("IL: TryAutoUnlockTarget checks HackedKeycardHelper.IsHackedKeycard", callsIsHackedKeycard, "Missing IsHackedKeycard");
            AssertTrue("IL: TryAutoUnlockTarget reads HackedKeycardHelper.GetCharges", callsGetCharges, "Missing GetCharges");
            AssertTrue("IL: TryAutoUnlockTarget unlocks hacked cards via HackedKeycardHelper.UseOnLock", callsUseOnLock, "Missing UseOnLock");
            AssertTrue("IL: TryAutoUnlockTarget checks RuinedMachineHelper.IsLockedSwiper", callsIsLockedSwiper, "Missing IsLockedSwiper");
            AssertTrue("IL: TryAutoUnscrew calls RuinedMachineHelper.OnScrewdriverUsed", callsOnScrewdriverUsed, "Missing OnScrewdriverUsed");
            AssertTrue("IL: TryAutoCutStructuralPanel calls RuinedMachineHelper.OnWelderUsed", callsOnWelderUsed, "Missing OnWelderUsed");
            AssertTrue("IL: TryAutoPryAccessPanel calls RuinedMachineHelper.PryAccessPanel", callsPryAccessPanel, "Missing PryAccessPanel");
            AssertTrue("IL: TryAutoCutWire calls RuinedMachineHelper.OnWireCutterUsed", callsOnWireCutterUsed, "Missing OnWireCutterUsed");
            AssertTrue("IL: TryAutoCutWire calls RuinedMachineHelper.OnWireSpoolerUsed", callsOnWireSpoolerUsed, "Missing OnWireSpoolerUsed");
            AssertTrue("IL: TryAutoCutWire respects MaterialCompactorHelper.CutsConnectedWires", callsCutsConnectedWires, "Missing CutsConnectedWires");
            AssertTrue("IL: TryAutoExtractAntiTamper calls RuinedMachineHelper.OnScrewdriverUsed", callsExtractAntiTamperViaScrewdriver, "Missing OnScrewdriverUsed");
            AssertTrue("IL: TryAutoExtractStuckModule calls ModuleHelper.SetModuleUnstuck", callsSetModuleUnstuck, "Missing SetModuleUnstuck");
            AssertTrue("IL: TryAutoExtractStuckModule verifies UseCountHelper.CanUse", callsUseCountCanUse, "Missing UseCountHelper.CanUse");
            AssertTrue("IL: TryAutoExtractStuckModule deducts charge via UseCountHelper.Use", callsUseCountUse, "Missing UseCountHelper.Use");
            AssertTrue("IL: TryAutoUnlockTarget excludes ITEM_BEHIND_LOCK_TAG cards", checksBehindLockTag, "Missing ITEM_BEHIND_LOCK_TAG guard");
            AssertTrue("IL: TryAutoUnlockTarget respects IsRootedInSmugglerBay", checksSmugglerRooted, "Missing IsRootedInSmugglerBay check");
            AssertTrue("IL: Live trashcan resolution checks entry.trashcan.contentWindow", checksLiveTrashcanWindow, "Missing live trashcan resolution");
            AssertTrue("IL: IsInTrash exempts permanent trash-resident smuggler_bay_mod", checksSmugglerBayModExemption, "Missing smuggler_bay_mod exemption");
            AssertTrue("IL: GetHeat reads STOLEN_VALUE_INT tag", readsStolenValueInt, "Missing STOLEN_VALUE_INT read");
            AssertTrue("IL: IsWindowLockedForGameplay exempts GameSlotInventory.stealUI embedded open containers (Dumping Ground backpack / Modular pouches / Trashcan)", checksStealUiEmbeddedWindow, "Missing GameSlotInventory.stealUI check");
            AssertTrue("IL: IsInLocalReach checks MapUIManager.isOutside for afterhour tool/keycard priority", checksIsOutsideReach, "Missing MapUIManager.isOutside check");

            VerifyHarmonyPatches(modAsm, gameAsm, 2);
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
