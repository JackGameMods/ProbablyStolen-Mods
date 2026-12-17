using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using BayMerger;
using DseCecil;
using DseCecil.Cil;

namespace BayMergerTests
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
                Console.WriteLine("Usage: BayMergerTests.exe <ModDllPath> <AssemblyCSharpPath> <TestDataJsonPath>");
                return 2;
            }

            string modDllPath = args[0];
            string gameDllPath = args[1];
            string testDataPath = args[2];

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            Dictionary<string, object> data = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(testDataPath));

            Console.WriteLine("=== 1. Live ModEntry & Null-Safety Guards ===");
            RunLiveGuards();

            Console.WriteLine("=== 2. Supported Bays, Grid Sizes & 2-in-1 Expanded Layouts ===");
            RunBayLayoutTests(data);

            Console.WriteLine("=== 3. Half-Locked & Second-Half-Only Shape Generation ===");
            RunHalfLockedShapeTests();

            Console.WriteLine("=== 4. TagState Enable/Disable & Legacy Save Persistence Semantics ===");
            RunTagStatePersistenceTests();

            Console.WriteLine("=== 5. Save/Load & Safety Regression IL Audit ===");
            RunSaveLoadIlRegressionAudit(modDllPath, gameDllPath);

            Console.WriteLine("=== 6. Harmony Patch Target & Signature Audit ===");
            RunHarmonySignatureAudit(modDllPath, gameDllPath, data);

            Console.WriteLine("");
            Console.WriteLine("============================================================");
            Console.WriteLine("TEST SUMMARY: Passed=" + _passed + ", Failed=" + _failed);
            Console.WriteLine("============================================================");

            return _failed == 0 ? 0 : 1;
        }

        private static Type GetBayMergeCoreType()
        {
            return typeof(ModEntry).Assembly.GetType("BayMerger.BayMergeCore");
        }

        private static void RunLiveGuards()
        {
            AssertEqual("ModEntry.MOD_ID", "jackgamemods.bay_merger", ModEntry.MOD_ID);

            Type core = GetBayMergeCoreType();
            AssertTrue("Locate BayMergeCore type", core != null, "BayMergeCore not found");
            if (core == null) return;

            MethodInfo mSetExtra = core.GetMethod("SetExtraTabsTag", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo mSetTiers = core.GetMethod("SetPageTiers", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo mGetTiers = core.GetMethod("GetPageTiers", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo mCanMerge = core.GetMethod("CanMergeBays", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo mApplyShapes = core.GetMethod("ApplyPageShapes", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo mAddTabs = core.GetMethod("AddTabs", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

            AssertTrue("Locate SetExtraTabsTag", mSetExtra != null, "Not found");
            AssertTrue("Locate SetPageTiers", mSetTiers != null, "Not found");
            AssertTrue("Locate GetPageTiers", mGetTiers != null, "Not found");
            AssertTrue("Locate CanMergeBays", mCanMerge != null, "Not found");
            AssertTrue("Locate ApplyPageShapes", mApplyShapes != null, "Not found");
            AssertTrue("Locate AddTabs", mAddTabs != null, "Not found");

            if (mSetExtra != null)
            {
                mSetExtra.Invoke(null, new object[] { null, 1 });
                Pass("SetExtraTabsTag(null, 1) null-safe");
            }
            if (mSetTiers != null)
            {
                mSetTiers.Invoke(null, new object[] { null, new List<int> { 2, 1 } });
                Pass("SetPageTiers(null, ...) null-safe");
            }
            // Note: CanMergeBays / ApplyPageShapes / AddTabs reference Unity C# 8 DIM types
            // (EmporiumEntry / GameGridInventory), verified via reflection presence & IL audit.
        }

        private static void RunBayLayoutTests(Dictionary<string, object> data)
        {
            Type core = GetBayMergeCoreType();
            if (core == null) return;

            MethodInfo mSupported = core.GetMethod("IsSupportedBay", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo mHiddenSupported = core.GetMethod("IsHiddenSmugglerSupportedBay", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo mCompatTypes = core.GetMethod("AreCompatibleBayTypes", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo mUnlockedDims = core.GetMethod("GetUnlockedTabDimensions", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo mGridSize = core.GetMethod("GetBayGridSize", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo mExpanded = core.GetMethod("GetExpandedBayLayout", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

            AssertEqual("IsSupportedBay(null) == false", false, (bool)mSupported.Invoke(null, new object[] { null }));
            AssertEqual("IsSupportedBay('') == false", false, (bool)mSupported.Invoke(null, new object[] { "" }));
            AssertTrue("Locate IsHiddenSmugglerSupportedBay", mHiddenSupported != null, "Not found");
            if (mHiddenSupported != null)
            {
                AssertEqual("IsHiddenSmugglerSupportedBay('smuggler_bay') == true", true, (bool)mHiddenSupported.Invoke(null, new object[] { "smuggler_bay" }));
                AssertEqual("IsHiddenSmugglerSupportedBay('smuggler_bay_mod') == true", true, (bool)mHiddenSupported.Invoke(null, new object[] { "smuggler_bay_mod" }));
                AssertEqual("IsHiddenSmugglerSupportedBay('be_multi_storage') == true", true, (bool)mHiddenSupported.Invoke(null, new object[] { "be_multi_storage" }));
                AssertEqual("IsHiddenSmugglerSupportedBay('be_compact_smuggler_bay') == true", true, (bool)mHiddenSupported.Invoke(null, new object[] { "be_compact_smuggler_bay" }));
                AssertEqual("IsHiddenSmugglerSupportedBay('be_xuxu_mini_storage') == false", false, (bool)mHiddenSupported.Invoke(null, new object[] { "be_xuxu_mini_storage" }));
                AssertEqual("IsHiddenSmugglerSupportedBay('storage_bay') == false", false, (bool)mHiddenSupported.Invoke(null, new object[] { "storage_bay" }));
            }

            AssertTrue("Locate AreCompatibleBayTypes", mCompatTypes != null, "Not found");
            if (mCompatTypes != null)
            {
                AssertEqual("AreCompatibleBayTypes(smuggler_bay, smuggler_bay) == true", true, (bool)mCompatTypes.Invoke(null, new object[] { "smuggler_bay", "smuggler_bay" }));
                AssertEqual("AreCompatibleBayTypes(smuggler_bay_mod, smuggler_bay_mod) == true", true, (bool)mCompatTypes.Invoke(null, new object[] { "smuggler_bay_mod", "smuggler_bay_mod" }));
                AssertEqual("AreCompatibleBayTypes(smuggler_bay, smuggler_bay_mod) == false", false, (bool)mCompatTypes.Invoke(null, new object[] { "smuggler_bay", "smuggler_bay_mod" }));
                AssertEqual("AreCompatibleBayTypes(smuggler_bay_mod, smuggler_bay) == false", false, (bool)mCompatTypes.Invoke(null, new object[] { "smuggler_bay_mod", "smuggler_bay" }));
                AssertEqual("AreCompatibleBayTypes(smuggler_bay_mod, be_multi_storage) == false", false, (bool)mCompatTypes.Invoke(null, new object[] { "smuggler_bay_mod", "be_multi_storage" }));
                AssertEqual("AreCompatibleBayTypes(smuggler_bay_mini, smuggler_bay) == false", false, (bool)mCompatTypes.Invoke(null, new object[] { "smuggler_bay_mini", "smuggler_bay" }));
                AssertEqual("AreCompatibleBayTypes(be_multi_storage, be_compact_smuggler_bay) == true", true, (bool)mCompatTypes.Invoke(null, new object[] { "be_multi_storage", "be_compact_smuggler_bay" }));
                AssertEqual("AreCompatibleBayTypes(be_compact_smuggler_bay, be_multi_storage) == true", true, (bool)mCompatTypes.Invoke(null, new object[] { "be_compact_smuggler_bay", "be_multi_storage" }));
                AssertEqual("AreCompatibleBayTypes(be_xuxu_mini_storage, be_xuxu_mini_storage) == true", true, (bool)mCompatTypes.Invoke(null, new object[] { "be_xuxu_mini_storage", "be_xuxu_mini_storage" }));
                AssertEqual("AreCompatibleBayTypes(be_xuxu_mini_storage, be_multi_storage) == false", false, (bool)mCompatTypes.Invoke(null, new object[] { "be_xuxu_mini_storage", "be_multi_storage" }));
                AssertEqual("AreCompatibleBayTypes(be_xuxu_mini_storage, be_compact_smuggler_bay) == false", false, (bool)mCompatTypes.Invoke(null, new object[] { "be_xuxu_mini_storage", "be_compact_smuggler_bay" }));
                AssertEqual("AreCompatibleBayTypes(storage_bay, storage_bay_large) == false", false, (bool)mCompatTypes.Invoke(null, new object[] { "storage_bay", "storage_bay_large" }));
                AssertEqual("AreCompatibleBayTypes(smuggler_bay, be_compact_smuggler_bay) == false", false, (bool)mCompatTypes.Invoke(null, new object[] { "smuggler_bay", "be_compact_smuggler_bay" }));
            }

            AssertTrue("Locate GetUnlockedTabDimensions", mUnlockedDims != null, "Not found");
            if (mUnlockedDims != null)
            {
                object[] d1 = new object[] { "be_compact_smuggler_bay", 1, 0, 0 };
                mUnlockedDims.Invoke(null, d1);
                AssertEqual("GetUnlockedTabDimensions(be_compact_smuggler_bay, tier 1) == 12x12", "12x12", d1[2] + "x" + d1[3]);

                object[] d2 = new object[] { "be_multi_storage", 2, 0, 0 };
                mUnlockedDims.Invoke(null, d2);
                AssertEqual("GetUnlockedTabDimensions(be_multi_storage, tier 2) == 30x20", "30x20", d2[2] + "x" + d2[3]);
            }

            IList bays = (IList)data["supportedBays"];
            for (int i = 0; i < bays.Count; i++)
            {
                Dictionary<string, object> b = (Dictionary<string, object>)bays[i];
                string id = (string)b["id"];
                bool expSup = Convert.ToBoolean(b["supported"]);
                AssertEqual("IsSupportedBay('" + id + "')", expSup, (bool)mSupported.Invoke(null, new object[] { id }));

                object[] sizeArgs = new object[] { id, 0, 0 };
                bool okSize = (bool)mGridSize.Invoke(null, sizeArgs);
                AssertEqual("GetBayGridSize('" + id + "') ok", expSup, okSize);
                if (expSup)
                {
                    AssertEqual("GetBayGridSize('" + id + "') width", Convert.ToInt32(b["width"]), (int)sizeArgs[1]);
                    AssertEqual("GetBayGridSize('" + id + "') height", Convert.ToInt32(b["height"]), (int)sizeArgs[2]);
                }

                object[] expArgs = new object[] { id, 0, 0, 0, 0, 0, 0 };
                bool okExp = (bool)mExpanded.Invoke(null, expArgs);
                bool canExp = Convert.ToBoolean(b["canExpand2in1"]);
                AssertEqual("GetExpandedBayLayout('" + id + "') supported", canExp, okExp);
                if (canExp)
                {
                    AssertEqual("Expanded('" + id + "') expW", Convert.ToInt32(b["expW"]), (int)expArgs[3]);
                    AssertEqual("Expanded('" + id + "') expH", Convert.ToInt32(b["expH"]), (int)expArgs[4]);
                    AssertEqual("Expanded('" + id + "') offsetX", Convert.ToInt32(b["offsetX"]), (int)expArgs[5]);
                    AssertEqual("Expanded('" + id + "') offsetY", Convert.ToInt32(b["offsetY"]), (int)expArgs[6]);
                }
            }
        }

        private static void RunHalfLockedShapeTests()
        {
            Type core = GetBayMergeCoreType();
            if (core == null) return;
            MethodInfo mShape = core.GetMethod("BuildHalfLockedShape", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

            // machine_bay: 6x8 inside 12x8
            string mbShape = (string)mShape.Invoke(null, new object[] { 6, 8, 12, 8 });
            AssertEqual("BuildHalfLockedShape(machine_bay) length", 12 * 8, mbShape.Length);
            AssertEqual("BuildHalfLockedShape(machine_bay) cell (0,0) open", '0', mbShape[0]);
            AssertEqual("BuildHalfLockedShape(machine_bay) cell (5,0) open", '0', mbShape[5]);
            AssertEqual("BuildHalfLockedShape(machine_bay) cell (6,0) locked", '1', mbShape[6]);
            AssertEqual("BuildHalfLockedShape(machine_bay) cell (11,7) locked", '1', mbShape[7 * 12 + 11]);

            // storage_bay_large: 17x10 inside 17x20
            string sbShape = (string)mShape.Invoke(null, new object[] { 17, 10, 17, 20 });
            AssertEqual("BuildHalfLockedShape(storage_bay_large) length", 17 * 20, sbShape.Length);
            AssertEqual("BuildHalfLockedShape(storage_bay_large) row 9 open", '0', sbShape[9 * 17 + 16]);
            AssertEqual("BuildHalfLockedShape(storage_bay_large) row 10 locked", '1', sbShape[10 * 17]);

            MethodInfo mSecondHalf = core.GetMethod("BuildSecondHalfOnlyShape", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            AssertTrue("Locate BuildSecondHalfOnlyShape", mSecondHalf != null, "Not found");
            if (mSecondHalf != null)
            {
                string mbSecond = (string)mSecondHalf.Invoke(null, new object[] { 6, 8, 12, 8 });
                AssertEqual("BuildSecondHalfOnlyShape(machine_bay) length", 12 * 8, mbSecond.Length);
                AssertEqual("BuildSecondHalfOnlyShape(machine_bay) cell (0,0) locked", '1', mbSecond[0]);
                AssertEqual("BuildSecondHalfOnlyShape(machine_bay) cell (5,7) locked", '1', mbSecond[7 * 12 + 5]);
                AssertEqual("BuildSecondHalfOnlyShape(machine_bay) cell (6,0) open", '0', mbSecond[6]);
                AssertEqual("BuildSecondHalfOnlyShape(machine_bay) cell (11,7) open", '0', mbSecond[7 * 12 + 11]);

                string sbSecond = (string)mSecondHalf.Invoke(null, new object[] { 17, 10, 17, 20 });
                AssertEqual("BuildSecondHalfOnlyShape(storage_bay_large) length", 17 * 20, sbSecond.Length);
                AssertEqual("BuildSecondHalfOnlyShape(storage_bay_large) row 9 locked", '1', sbSecond[9 * 17 + 16]);
                AssertEqual("BuildSecondHalfOnlyShape(storage_bay_large) row 10 open", '0', sbSecond[10 * 17]);
                AssertEqual("BuildSecondHalfOnlyShape(storage_bay_large) row 19 open", '0', sbSecond[19 * 17 + 16]);

                // be_xuxu_mini_storage: 12x20 inside 24x20
                string xuxuHalf = (string)mShape.Invoke(null, new object[] { 12, 20, 24, 20 });
                string xuxuSecond = (string)mSecondHalf.Invoke(null, new object[] { 12, 20, 24, 20 });
                AssertEqual("BuildHalfLockedShape(be_xuxu_mini_storage) length", 24 * 20, xuxuHalf.Length);
                AssertEqual("BuildHalfLockedShape(be_xuxu_mini_storage) cell (11,19) open", '0', xuxuHalf[19 * 24 + 11]);
                AssertEqual("BuildHalfLockedShape(be_xuxu_mini_storage) cell (12,0) locked", '1', xuxuHalf[12]);
                AssertEqual("BuildSecondHalfOnlyShape(be_xuxu_mini_storage) cell (11,19) locked", '1', xuxuSecond[19 * 24 + 11]);
                AssertEqual("BuildSecondHalfOnlyShape(be_xuxu_mini_storage) cell (12,0) open", '0', xuxuSecond[12]);
            }
        }

        private static void RunTagStatePersistenceTests()
        {
            // Directly verify game's TagState semantics that caused the v1.0.0 bug:
            // Setting valueInt alone leaves valueEnabled == false, so GameItem.IsTag() returns false
            // and StorageExpansionHelper.GetExtraTabs() returns 0 on reload!
            TagState legacyBroken = new TagState("STORAGE_EXPANSION_TABS_INT");
            legacyBroken.valueInt = 1;
            AssertEqual("TagState raw valueInt assignment leaves valueEnabled == false", false, legacyBroken.valueEnabled);
            AssertEqual("TagState raw valueInt is still readable via GetInt() for legacy recovery", 1, legacyBroken.GetInt());

            // Verify fixed pattern: state.Enable().SetInt(val)
            TagState fixedEnabled = new TagState("STORAGE_EXPANSION_TABS_INT");
            fixedEnabled.Enable().SetInt(1);
            AssertEqual("TagState.Enable().SetInt(1) sets valueEnabled == true", true, fixedEnabled.valueEnabled);
            AssertEqual("TagState.Enable().SetInt(1) sets GetInt() == 1", 1, fixedEnabled.GetInt());

            // Verify reset pattern: state.Disable().SetInt(0)
            fixedEnabled.Disable().SetInt(0);
            AssertEqual("TagState.Disable().SetInt(0) sets valueEnabled == false", false, fixedEnabled.valueEnabled);
            AssertEqual("TagState.Disable().SetInt(0) sets GetInt() == 0", 0, fixedEnabled.GetInt());
        }

        private static List<string> CollectAllCallTargets(MethodDefinition method, TypeDefinition ownerType)
        {
            List<string> calls = new List<string>();
            if (method == null || !method.HasBody) return calls;

            Queue<MethodDefinition> queue = new Queue<MethodDefinition>();
            HashSet<MethodDefinition> visited = new HashSet<MethodDefinition>();
            queue.Enqueue(method);
            visited.Add(method);

            while (queue.Count > 0)
            {
                MethodDefinition cur = queue.Dequeue();
                if (!cur.HasBody) continue;
                foreach (Instruction ins in cur.Body.Instructions)
                {
                    if (ins.Operand is MethodReference)
                    {
                        MethodReference mr = (MethodReference)ins.Operand;
                        calls.Add(mr.FullName);

                        // Follow compiler-generated delegate/closure methods inside ownerType or its nested types.
                        MethodDefinition resolved = null;
                        try { resolved = mr.Resolve(); } catch { }
                        if (resolved != null && !visited.Contains(resolved) && resolved.DeclaringType != null)
                        {
                            bool isNestedClosure = (resolved.DeclaringType == ownerType)
                                || (resolved.DeclaringType.DeclaringType == ownerType);
                            if (isNestedClosure && resolved.Name.Contains("<" + method.Name + ">"))
                            {
                                visited.Add(resolved);
                                queue.Enqueue(resolved);
                            }
                        }
                    }
                }
            }
            return calls;
        }

        private static List<string> CollectAllStringLiterals(MethodDefinition method)
        {
            List<string> lits = new List<string>();
            if (method == null || !method.HasBody) return lits;
            foreach (Instruction ins in method.Body.Instructions)
            {
                if (ins.OpCode == OpCodes.Ldstr && ins.Operand is string)
                {
                    lits.Add((string)ins.Operand);
                }
            }
            return lits;
        }

        private static bool ContainsFieldWrite(MethodDefinition method, string fieldSubstring)
        {
            if (method == null || !method.HasBody) return false;
            foreach (Instruction ins in method.Body.Instructions)
            {
                if ((ins.OpCode == OpCodes.Stfld || ins.OpCode == OpCodes.Stsfld) && ins.Operand != null)
                {
                    if (ins.Operand.ToString().IndexOf(fieldSubstring, StringComparison.Ordinal) >= 0)
                        return true;
                }
            }
            return false;
        }

        private static MethodDefinition FindMethod(TypeDefinition t, string name)
        {
            if (t == null) return null;
            foreach (MethodDefinition m in t.Methods)
            {
                if (m.Name == name) return m;
            }
            return null;
        }

        private static bool ContainsCall(List<string> calls, string substring)
        {
            for (int i = 0; i < calls.Count; i++)
            {
                if (calls[i].IndexOf(substring, StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        private static void RunSaveLoadIlRegressionAudit(string modDllPath, string gameDllPath)
        {
            AssemblyDefinition modAsm = AssemblyDefinition.ReadAssembly(modDllPath);
            AssemblyDefinition gameAsm = AssemblyDefinition.ReadAssembly(gameDllPath);

            // 1. Confirm game's StorageExpansionHelper.GetExtraTabs gates on GameItem::IsTag(String)
            TypeDefinition sehType = gameAsm.MainModule.GetType("StorageExpansionHelper");
            MethodDefinition getExtra = null;
            foreach (MethodDefinition m in sehType.Methods)
            {
                if (m.Name == "GetExtraTabs") { getExtra = m; break; }
            }
            AssertTrue("Game StorageExpansionHelper.GetExtraTabs exists", getExtra != null, "Missing in Assembly-CSharp.dll");
            if (getExtra != null)
            {
                List<string> gameCalls = CollectAllCallTargets(getExtra, sehType);
                AssertTrue(
                    "Game GetExtraTabs checks GameItem::IsTag (requires valueEnabled=true)",
                    ContainsCall(gameCalls, "GameItem::IsTag(System.String)"),
                    "StorageExpansionHelper.GetExtraTabs IL changed"
                );
            }

            // 2. Regression check: BayMergeCore.SetExtraTabsTag MUST call TagState::Enable(), TagState::SetInt(Int32), and TagState::Disable()
            TypeDefinition coreType = modAsm.MainModule.GetType("BayMerger.BayMergeCore");
            AssertTrue("BayMerger.BayMergeCore exists in compiled DLL", coreType != null, "Not found");
            if (coreType != null)
            {
                MethodDefinition setExtra = null;
                MethodDefinition setTiers = null;
                foreach (MethodDefinition m in coreType.Methods)
                {
                    if (m.Name == "SetExtraTabsTag") setExtra = m;
                    if (m.Name == "SetPageTiers") setTiers = m;
                }

                AssertTrue("BayMergeCore.SetExtraTabsTag exists", setExtra != null, "Not found");
                if (setExtra != null)
                {
                    List<string> calls = CollectAllCallTargets(setExtra, coreType);
                    AssertTrue(
                        "[REGRESSION] SetExtraTabsTag calls TagState::Enable() so merged Machine Bays persist across restart",
                        ContainsCall(calls, "TagState::Enable()"),
                        "Missing TagState::Enable() — merged bays with valueEnabled=false lose all child items on reload!"
                    );
                    AssertTrue(
                        "[REGRESSION] SetExtraTabsTag calls TagState::SetInt(System.Int32)",
                        ContainsCall(calls, "TagState::SetInt(System.Int32)"),
                        "Missing TagState::SetInt(Int32)"
                    );
                    AssertTrue(
                        "[REGRESSION] SetExtraTabsTag calls TagState::Disable() when extraTabs == 0",
                        ContainsCall(calls, "TagState::Disable()"),
                        "Missing TagState::Disable()"
                    );
                }

                AssertTrue("BayMergeCore.SetPageTiers exists", setTiers != null, "Not found");
                if (setTiers != null)
                {
                    List<string> calls = CollectAllCallTargets(setTiers, coreType);
                    AssertTrue(
                        "[REGRESSION] SetPageTiers calls TagState::Enable() and TagState::SetString(System.String)",
                        ContainsCall(calls, "TagState::Enable()") && ContainsCall(calls, "TagState::SetString(System.String)"),
                        "SetPageTiers must enable tag when writing expanded page tiers"
                    );
                    AssertTrue(
                        "[REGRESSION] SetPageTiers calls TagState::Disable() when no expanded pages remain",
                        ContainsCall(calls, "TagState::Disable()"),
                        "Missing TagState::Disable() in SetPageTiers"
                    );
                }
            }

            // 3. Regression check: Patch_StorageExpansionHelper_RestoreTabs MUST recover legacy saves (valueEnabled=false, valueInt>0)
            TypeDefinition restorePatch = modAsm.MainModule.GetType("BayMerger.Patch_StorageExpansionHelper_RestoreTabs");
            AssertTrue("Patch_StorageExpansionHelper_RestoreTabs exists", restorePatch != null, "Not found");
            if (restorePatch != null)
            {
                MethodDefinition prefix = null;
                foreach (MethodDefinition m in restorePatch.Methods)
                {
                    if (m.Name == "Prefix") { prefix = m; break; }
                }
                AssertTrue("Patch_StorageExpansionHelper_RestoreTabs.Prefix exists", prefix != null, "Not found");
                if (prefix != null)
                {
                    List<string> calls = CollectAllCallTargets(prefix, restorePatch);
                    AssertTrue(
                        "[REGRESSION] RestoreTabs.Prefix calls StorageExpansionHelper::GetExtraTabs",
                        ContainsCall(calls, "StorageExpansionHelper::GetExtraTabs(GameItem)"),
                        "Missing GetExtraTabs call"
                    );
                    AssertTrue(
                        "[REGRESSION] RestoreTabs.Prefix falls back to GameItem::GetTagReadonly + TagState::GetInt for legacy v1.0.0 saves",
                        ContainsCall(calls, "GameItem::GetTagReadonly(System.String)") && ContainsCall(calls, "TagState::GetInt()"),
                        "Missing legacy save recovery fallback when valueEnabled was left false!"
                    );
                    AssertTrue(
                        "[REGRESSION] RestoreTabs.Prefix heals legacy tag via BayMergeCore::SetExtraTabsTag",
                        ContainsCall(calls, "BayMergeCore::SetExtraTabsTag(GameItem,System.Int32)"),
                        "Missing SetExtraTabsTag self-healing call in RestoreTabs"
                    );
                    AssertTrue(
                        "[REGRESSION] RestoreTabs.Prefix restores tabs and applies expanded page shapes before child items decode",
                        ContainsCall(calls, "BayMergeCore::AddTabs(GameItem,System.Int32)") && ContainsCall(calls, "BayMergeCore::ApplyPageShapes(GameItem)"),
                        "Missing AddTabs or ApplyPageShapes in RestoreTabs"
                    );
                }
            }

            // 4. Regression checks for v1.1.1 audit fixes (#1-#5, #7-#10)
            if (coreType != null)
            {
                // #1: TryTransferItemForPageMerge must NEVER overwrite SlotMarker::numTransfer (prevents stack cap bypass)
                MethodDefinition mTransferPage = FindMethod(coreType, "TryTransferItemForPageMerge");
                AssertTrue("BayMergeCore.TryTransferItemForPageMerge exists", mTransferPage != null, "Not found");
                if (mTransferPage != null)
                {
                    AssertTrue(
                        "[REGRESSION #1] TryTransferItemForPageMerge never overwrites SlotMarker::numTransfer",
                        !ContainsFieldWrite(mTransferPage, "SlotMarker::numTransfer"),
                        "Overwriting SlotMarker::numTransfer bypasses max stack capacity on targetItem!"
                    );
                    List<string> calls = CollectAllCallTargets(mTransferPage, coreType);
                    AssertTrue(
                        "[REGRESSION #1] TryTransferItemForPageMerge checks SlotMarker::IsValid()",
                        ContainsCall(calls, "SlotMarker::IsValid()"),
                        "Missing SlotMarker::IsValid() check"
                    );
                }

                // #2, #3, #4, #9, #10: ExecutePageMerge uses second-half separation, atomic rollback, Destroy(oldRoot),
                // preserves 1-tab custom name & CONTENT_TABS_STRING, and preserves window scale.
                MethodDefinition mPageMerge = FindMethod(coreType, "ExecutePageMerge");
                AssertTrue("BayMergeCore.ExecutePageMerge exists", mPageMerge != null, "Not found");
                if (mPageMerge != null)
                {
                    List<string> calls = CollectAllCallTargets(mPageMerge, coreType);
                    AssertTrue(
                        "[REGRESSION #2] ExecutePageMerge uses BuildSecondHalfOnlyShape + RollbackPageMergeTransfers",
                        ContainsCall(calls, "BayMergeCore::BuildSecondHalfOnlyShape(") && ContainsCall(calls, "BayMergeCore::RollbackPageMergeTransfers("),
                        "Missing second-half separation or atomic rollback in ExecutePageMerge"
                    );
                    AssertTrue(
                        "[REGRESSION #3] ExecutePageMerge destroys detached oldRoot GameObject to prevent MachineryTabs.all leaks",
                        ContainsCall(calls, "UnityEngine.Object::Destroy(UnityEngine.Object)"),
                        "Missing UnityEngine.Object.Destroy on detached oldRoot"
                    );
                    AssertTrue(
                        "[REGRESSION #9] ExecutePageMerge saves and restores PixelWindow localScale (ContainerWindowScale compat)",
                        ContainsCall(calls, "BayMergeCore::SaveAndResetWindowScale(") && ContainsCall(calls, "BayMergeCore::RestoreWindowScale("),
                        "Missing window scale save/restore in ExecutePageMerge"
                    );
                    List<string> pageMergeLits = CollectAllStringLiterals(mPageMerge);
                    AssertTrue(
                        "[REGRESSION #4] ExecutePageMerge writes STORAGE_TAB_NAMES_STRING directly on 1-tab collapse",
                        pageMergeLits.Contains("STORAGE_TAB_NAMES_STRING"),
                        "Missing STORAGE_TAB_NAMES_STRING persistence in ExecutePageMerge"
                    );
                    AssertTrue(
                        "[REGRESSION #10] ExecutePageMerge syncs GameItem.CONTENT_TABS_STRING",
                        pageMergeLits.Contains("CONTENT_TABS_STRING"),
                        "Missing CONTENT_TABS_STRING sync in ExecutePageMerge"
                    );
                }

                // #7: CanMergeBays blocks stolen/clean mix, counter bays, locked/appraising bays, and destroyed/detached bays
                MethodDefinition mCanMerge = FindMethod(coreType, "CanMergeBays");
                AssertTrue("BayMergeCore.CanMergeBays exists", mCanMerge != null, "Not found");
                if (mCanMerge != null)
                {
                    List<string> calls = CollectAllCallTargets(mCanMerge, coreType);
                    AssertTrue(
                        "[REGRESSION #7] CanMergeBays checks stolen/contraband mismatch, counter, locked/appraising, and destroyed state",
                        ContainsCall(calls, "BayMergeCore::HasStolenOrContrabandMismatch(")
                            && ContainsCall(calls, "BayMergeCore::IsOnCounter(")
                            && ContainsCall(calls, "BayMergeCore::IsLockedOrAppraising(")
                            && ContainsCall(calls, "BayMergeCore::IsDestroyed("),
                        "Missing safety guard call in CanMergeBays"
                    );
                }

                MethodDefinition mMismatch = FindMethod(coreType, "HasStolenOrContrabandMismatch");
                AssertTrue("BayMergeCore.HasStolenOrContrabandMismatch exists", mMismatch != null, "Not found");
                if (mMismatch != null)
                {
                    List<string> calls = CollectAllCallTargets(mMismatch, coreType);
                    AssertTrue(
                        "[REGRESSION #7] HasStolenOrContrabandMismatch calls StolenHelper::IsStolenItem & ContrabandHelper::IsContraband",
                        ContainsCall(calls, "StolenHelper::IsStolenItem(GameItem)") && ContainsCall(calls, "ContrabandHelper::IsContraband(GameItem)"),
                        "Missing StolenHelper or ContrabandHelper check"
                    );
                }

                // #9: AddTabs saves/restores window scale & preserves GameInventory.identifier ("smuggler_bay" for BrewingExpansion hidden bays)
                MethodDefinition mAddTabs = FindMethod(coreType, "AddTabs");
                if (mAddTabs != null)
                {
                    List<string> calls = CollectAllCallTargets(mAddTabs, coreType);
                    AssertTrue(
                        "[REGRESSION #9] AddTabs saves and restores PixelWindow localScale (ContainerWindowScale compat)",
                        ContainsCall(calls, "BayMergeCore::SaveAndResetWindowScale(") && ContainsCall(calls, "BayMergeCore::RestoreWindowScale("),
                        "Missing window scale save/restore in AddTabs"
                    );
                    List<string> addLits = CollectAllStringLiterals(mAddTabs);
                    AssertTrue(
                        "[REGRESSION #11] AddTabs preserves GameInventory::identifier ('smuggler_bay') for BrewingExpansion hidden bays",
                        ContainsFieldWrite(mAddTabs, "GameInventory::identifier") && addLits.Contains("smuggler_bay"),
                        "AddTabs must copy/set GameInventory::identifier = 'smuggler_bay' so expanded hidden bays evade Security raids!"
                    );
                }

                MethodDefinition mApplyShapes = FindMethod(coreType, "ApplyPageShapes");
                if (mApplyShapes != null)
                {
                    List<string> shapeLits = CollectAllStringLiterals(mApplyShapes);
                    AssertTrue(
                        "[REGRESSION #11] ApplyPageShapes self-heals GameInventory::identifier ('smuggler_bay') on hidden bays",
                        ContainsFieldWrite(mApplyShapes, "GameInventory::identifier") && shapeLits.Contains("smuggler_bay"),
                        "ApplyPageShapes must ensure GameInventory::identifier == 'smuggler_bay' on hidden bays"
                    );
                }

                MethodDefinition mGetKitTabs = FindMethod(coreType, "GetKitTabs");
                if (mGetKitTabs != null)
                {
                    List<string> kitLits = CollectAllStringLiterals(mGetKitTabs);
                    AssertTrue(
                        "[REGRESSION #11] GetKitTabs supports smuggler_bay, smuggler_bay_mod, and BrewingExpansion storage bays",
                        kitLits.Contains("smuggler_bay")
                            && kitLits.Contains("smuggler_bay_mod")
                            && kitLits.Contains("be_xuxu_mini_storage")
                            && kitLits.Contains("be_multi_storage")
                            && kitLits.Contains("be_compact_smuggler_bay"),
                        "Missing smuggler_bay / smuggler_bay_mod or BrewingExpansion storage bay identifier in GetKitTabs"
                    );
                }

                MethodDefinition mUpgradeSmuggler = FindMethod(coreType, "UpgradeSmugglerBayToModified");
                AssertTrue("BayMergeCore.UpgradeSmugglerBayToModified exists", mUpgradeSmuggler != null, "Not found");
                if (mUpgradeSmuggler != null)
                {
                    List<string> upgCalls = CollectAllCallTargets(mUpgradeSmuggler, coreType);
                    AssertTrue(
                        "[REGRESSION #13] UpgradeSmugglerBayToModified expands all tabs & 2-in-1 tiers onto smuggler_bay_mod at 8x8 / 16x8",
                        ContainsCall(upgCalls, "BayMergeCore::AddTabs(")
                            && ContainsCall(upgCalls, "BayMergeCore::SetPageTiers(")
                            && ContainsCall(upgCalls, "BayMergeCore::ApplyPageShapes(")
                            && ContainsCall(upgCalls, "BayMergeCore::SetExtraTabsTag("),
                        "UpgradeSmugglerBayToModified must preserve tabs, page tiers, shapes, and extraTabs tag on barter upgrade!"
                    );
                }

                MethodDefinition mBlockInsert = FindMethod(coreType, "ShouldBlockInsertingBayIntoContainer");
                AssertTrue("[REGRESSION #14] BayMergeCore.ShouldBlockInsertingBayIntoContainer exists (prevents swallowing mergeable bays)", mBlockInsert != null, "Not found");

                MethodDefinition mIsInTrash = FindMethod(coreType, "IsInTrash");
                AssertTrue("BayMergeCore.IsInTrash exists", mIsInTrash != null, "Not found");
                if (mIsInTrash != null)
                {
                    List<string> trashCalls = CollectAllCallTargets(mIsInTrash, coreType);
                    AssertTrue(
                        "[REGRESSION #15] IsInTrash allows bays stored inside trashcanInvElement to use 2-in-1 and merge",
                        !ContainsCall(trashCalls, "EmporiumEntry::get_trashcanInvElement()")
                            && !ContainsCall(trashCalls, "EmporiumEntry::get_trashInvElement()"),
                        "IsInTrash must not block bays placed inside the shop Trashcan (smuggler_bay_mod lives permanently in Trashcan via IsNeverCleared)"
                    );
                }
                MethodDefinition mHookSprite = FindMethod(coreType, "HookMachineBaySpriteCallbacks");
                if (mHookSprite != null)
                {
                    List<string> calls = CollectAllCallTargets(mHookSprite, coreType);
                    AssertTrue(
                        "[REGRESSION #9] HookMachineBaySpriteCallbacks appends delegates via Delegate.Combine instead of overwriting",
                        ContainsCall(calls, "System.Delegate::Combine("),
                        "HookMachineBaySpriteCallbacks should append via += so other mods' callbacks are preserved"
                    );
                }

                // #5 & #7: ExecuteMerge checks geometry compatibility before TryAcceptOnce and preserves higher stolen heat
                MethodDefinition mExecMerge = FindMethod(coreType, "ExecuteMerge");
                if (mExecMerge != null)
                {
                    List<string> calls = CollectAllCallTargets(mExecMerge, coreType);
                    AssertTrue(
                        "[REGRESSION #5] ExecuteMerge checks widthPixels/heightPixels/renderDynamicBackground before unchecked exact-slot transfer",
                        ContainsCall(calls, "GameGridInventory::get_widthPixels()") && ContainsCall(calls, "GameGridInventory::get_heightPixels()"),
                        "Missing grid geometry match check in ExecuteMerge"
                    );
                    AssertTrue(
                        "[REGRESSION #7] ExecuteMerge preserves higher stolen heat when merging two stolen bays",
                        ContainsCall(calls, "StolenHelper::GetFoundChance(GameItem)") && ContainsCall(calls, "StolenHelper::SetHeat(GameItem,System.Int32)"),
                        "Missing stolen heat preservation in ExecuteMerge"
                    );
                    AssertTrue(
                        "[REGRESSION #12] ExecuteMerge atomically rolls back items and added tabs on cross-size overflow",
                        ContainsCall(calls, "BayMergeCore::RollbackPageMergeTransfers(")
                            && ContainsCall(calls, "BayMergeCore::RollbackTargetBayAddedTabs(")
                            && ContainsCall(calls, "GenericConfirmationUIManager::OpenPanelSingleButton("),
                        "ExecuteMerge must roll back transfers & added tabs and show single-button notice when target bay overflows"
                    );
                }
            }

            // #8: ModEntry.IsTraditionalChineseModActive checks both seacucu.zh-tw and jackgamemods.zh_tw
            TypeDefinition entryType = modAsm.MainModule.GetType("BayMerger.ModEntry");
            MethodDefinition mTcActive = FindMethod(entryType, "IsTraditionalChineseModActive");
            AssertTrue("ModEntry.IsTraditionalChineseModActive exists", mTcActive != null, "Not found");
            if (mTcActive != null)
            {
                List<string> lits = CollectAllStringLiterals(mTcActive);
                AssertTrue(
                    "[REGRESSION #8] IsTraditionalChineseModActive recognizes both seacucu.zh-tw and jackgamemods.zh_tw",
                    lits.Contains("seacucu.zh-tw") && lits.Contains("jackgamemods.zh_tw"),
                    "Missing seacucu.zh-tw or jackgamemods.zh_tw in IsTraditionalChineseModActive"
                );
            }

            // #10: Patch_StorageExpansionHelper_Expand calls AddTabs BEFORE SetExtraTabsTag
            TypeDefinition expandPatch = modAsm.MainModule.GetType("BayMerger.Patch_StorageExpansionHelper_Expand");
            MethodDefinition mExpandPrefix = FindMethod(expandPatch, "Prefix");
            AssertTrue("Patch_StorageExpansionHelper_Expand.Prefix exists", mExpandPrefix != null, "Not found");
            if (mExpandPrefix != null)
            {
                int addIdx = -1;
                int setTagIdx = -1;
                for (int idx = 0; idx < mExpandPrefix.Body.Instructions.Count; idx++)
                {
                    Instruction ins = mExpandPrefix.Body.Instructions[idx];
                    if (ins.Operand is MethodReference)
                    {
                        string fn = ((MethodReference)ins.Operand).FullName;
                        if (addIdx < 0 && fn.IndexOf("BayMergeCore::AddTabs(", StringComparison.Ordinal) >= 0) addIdx = idx;
                        if (setTagIdx < 0 && fn.IndexOf("BayMergeCore::SetExtraTabsTag(", StringComparison.Ordinal) >= 0) setTagIdx = idx;
                    }
                }
                AssertTrue(
                    "[REGRESSION #10] Expand.Prefix calls AddTabs before persisting STORAGE_EXPANSION_TABS_INT",
                    addIdx >= 0 && setTagIdx > addIdx,
                    "Expected AddTabs (IL idx=" + addIdx + ") before SetExtraTabsTag (IL idx=" + setTagIdx + ")"
                );
                List<string> expandCalls = CollectAllCallTargets(mExpandPrefix, expandPatch);
                AssertTrue(
                    "[REGRESSION #11] Expand.Prefix checks IsSupportedBay so unsupported third-party bays fall through to vanilla Expand",
                    ContainsCall(expandCalls, "BayMergeCore::IsSupportedBay(System.String)"),
                    "Expand.Prefix must check IsSupportedBay and return true for unsupported bays"
                );
            }

            TypeDefinition canExpandPatch = modAsm.MainModule.GetType("BayMerger.Patch_StorageExpansionHelper_CanExpand");
            MethodDefinition mCanExpandPrefix = FindMethod(canExpandPatch, "Prefix");
            AssertTrue("Patch_StorageExpansionHelper_CanExpand.Prefix exists", mCanExpandPrefix != null, "Not found");
            if (mCanExpandPrefix != null)
            {
                List<string> canExpandCalls = CollectAllCallTargets(mCanExpandPrefix, canExpandPatch);
                AssertTrue(
                    "[REGRESSION #11] CanExpand.Prefix checks IsSupportedBay so unsupported third-party bays fall through to vanilla CanExpand",
                    ContainsCall(canExpandCalls, "BayMergeCore::IsSupportedBay(System.String)"),
                    "CanExpand.Prefix must check IsSupportedBay and return true for unsupported bays"
                );
            }
        }

        private static void RunHarmonySignatureAudit(string modDllPath, string gameDllPath, Dictionary<string, object> data)
        {
            AssemblyDefinition modAsm = AssemblyDefinition.ReadAssembly(modDllPath);
            AssemblyDefinition gameAsm = AssemblyDefinition.ReadAssembly(gameDllPath);

            IList expected = (IList)data["expectedHarmonyPatches"];
            for (int i = 0; i < expected.Count; i++)
            {
                Dictionary<string, object> entry = (Dictionary<string, object>)expected[i];
                string patchClass = (string)entry["patchClass"];
                string targetTypeName = (string)entry["targetType"];
                string targetMethodName = (string)entry["targetMethod"];

                TypeDefinition pType = modAsm.MainModule.GetType(patchClass);
                AssertTrue("Patch class exists: " + patchClass, pType != null, "Not found in BayMerger.dll");

                TypeDefinition gType = gameAsm.MainModule.GetType(targetTypeName);
                AssertTrue("Game target type exists: " + targetTypeName, gType != null, "Not found in Assembly-CSharp.dll");
                if (pType == null || gType == null) continue;

                MethodDefinition targetMethod = null;
                foreach (MethodDefinition m in gType.Methods)
                {
                    if (m.Name == targetMethodName) { targetMethod = m; break; }
                }
                AssertTrue("Game target method exists: " + targetTypeName + "." + targetMethodName, targetMethod != null, "Not found");
                if (targetMethod == null) continue;

                HashSet<string> targetParamNames = new HashSet<string>();
                foreach (ParameterDefinition pd in targetMethod.Parameters)
                {
                    targetParamNames.Add(pd.Name);
                }

                foreach (MethodDefinition pm in pType.Methods)
                {
                    if (pm.Name != "Prefix" && pm.Name != "Postfix") continue;
                    foreach (ParameterDefinition pp in pm.Parameters)
                    {
                        if (pp.Name.StartsWith("__")) continue;
                        AssertTrue(
                            patchClass + "." + pm.Name + " param '" + pp.Name + "' matches " + targetTypeName + "." + targetMethodName,
                            targetParamNames.Contains(pp.Name),
                            "Parameter '" + pp.Name + "' not found in target method!"
                        );
                    }
                }
            }
        }
    }
}
