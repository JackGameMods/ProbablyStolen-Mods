using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using AllInOneWaterSystem;
using DseCecil;
using DseCecil.Cil;
using HarmonyLib;
using UnityEngine;

namespace AllInOneWaterSystemTests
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
                Console.WriteLine("Usage: AllInOneWaterTests.exe <ModDllPath> <AssemblyCSharpPath> <TestDataJsonPath>");
                return 2;
            }

            string modDllPath = args[0];
            string gameDllPath = args[1];
            string testDataPath = args[2];

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            Dictionary<string, object> data = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(testDataPath));

            Console.WriteLine("=== 1. Purity Tier Boundaries (vs Assembly-CSharp WATER_PURITIES) ===");
            RunPurityBoundaryTests(gameDllPath, data);

            Console.WriteLine("=== 2. Tank Mode & Machine Capability Unit Tests (Live ModEntry) ===");
            RunTankModeAndMachineTests(data);

            Console.WriteLine("=== 2b. Filter Grid Expansion, Tank Upgrade Cap & Transfer-All Guard (v0.9.5) ===");
            RunFilterGridAndTankCapTests(data);

            Console.WriteLine("=== 3. ScalePartsProportionally Edge Cases (Live ModEntry) ===");
            RunScalePartsTests(data);

            Console.WriteLine("=== 4. Container Visual Sub-1ml / Dropper / Wine / Chem Logic ===");
            RunContainerVisualLogicTests(data);

            Console.WriteLine("=== 5. Multi-Tank Shipping & Deferred Refill State Machine (v0.9.3) ===");
            RunMultiTankShippingTests(data);

            Console.WriteLine("=== 6. Faucet Purification Order & Threshold Logic ===");
            RunFaucetPurificationTests(data);

            Console.WriteLine("=== 6b. Chemistry Culture Protection & Pin / Storage Exclusion (v0.9.12) ===");
            RunChemistryAndPinExclusionTests();

            Console.WriteLine("=== 6c. Filter Hub, RAS Auto-Swap, Nightly 3-for-1 Barter, Pitcher & Container Hub (v0.10.0) ===");
            RunFilterHubPitcherRasAndContainerHubTests();

            Console.WriteLine("=== 7. Compiled IL & Harmony Signature Static Regression Audit ===");
            RunIlAndHarmonyAudit(modDllPath, gameDllPath);

            Console.WriteLine("");
            Console.WriteLine("============================================================");
            Console.WriteLine("TEST SUMMARY: Passed=" + _passed + ", Failed=" + _failed);
            Console.WriteLine("============================================================");

            return _failed == 0 ? 0 : 1;
        }

        private static int[] ReadWaterPuritiesFromAssembly(string gameDllPath)
        {
            AssemblyDefinition gameAsm = AssemblyDefinition.ReadAssembly(gameDllPath);
            TypeDefinition wfType = gameAsm.MainModule.GetType("WaterFeatureHelper");
            MethodDefinition cctor = null;
            for (int i = 0; i < wfType.Methods.Count; i++)
            {
                if (wfType.Methods[i].Name == ".cctor") { cctor = wfType.Methods[i]; break; }
            }
            if (cctor == null || !cctor.HasBody) return new int[0];

            FieldDefinition tokenField = null;
            for (int i = 0; i < cctor.Body.Instructions.Count; i++)
            {
                Instruction ins = cctor.Body.Instructions[i];
                if (ins.OpCode == OpCodes.Stsfld && ins.Operand != null && ins.Operand.ToString().Contains("WaterFeatureHelper::WATER_PURITIES"))
                {
                    for (int j = i - 1; j >= 0 && j >= i - 5; j--)
                    {
                        if (cctor.Body.Instructions[j].OpCode == OpCodes.Ldtoken)
                        {
                            tokenField = cctor.Body.Instructions[j].Operand as FieldDefinition;
                            break;
                        }
                    }
                    break;
                }
            }
            if (tokenField == null || tokenField.InitialValue == null) return new int[0];

            byte[] bytes = tokenField.InitialValue;
            int[] res = new int[bytes.Length / 4];
            for (int i = 0; i < res.Length; i++)
            {
                res[i] = BitConverter.ToInt32(bytes, i * 4);
            }
            return res;
        }

        private static int ClassifyPurity(int purity, int[] thresholds)
        {
            for (int i = 0; i < thresholds.Length; i++)
            {
                if (purity >= thresholds[i]) return i;
            }
            return -1;
        }

        private static void RunPurityBoundaryTests(string gameDllPath, Dictionary<string, object> data)
        {
            int[] thresholds = ReadWaterPuritiesFromAssembly(gameDllPath);
            AssertEqual("Read WATER_PURITIES length == 6", 6, thresholds.Length);

            IList cases = (IList)data["purityTierBoundaries"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                int purity = Convert.ToInt32(c["purity"]);
                int expectedTier = Convert.ToInt32(c["expectedTier"]);
                string expectedHex = (string)c["expectedHex"];

                int actualTier = ClassifyPurity(purity, thresholds);
                AssertEqual(id + " purity=" + purity + " -> tier", expectedTier, actualTier);

                string actualHex = ModEntry.GetTierHex(actualTier);
                AssertEqual(id + " tier=" + actualTier + " -> hex", expectedHex, actualHex);
            }
        }

        private static void RunTankModeAndMachineTests(Dictionary<string, object> data)
        {
            IList modes = (IList)data["tankModeMappings"];
            for (int i = 0; i < modes.Count; i++)
            {
                Dictionary<string, object> m = (Dictionary<string, object>)modes[i];
                int mode = Convert.ToInt32(m["mode"]);
                int expected = Convert.ToInt32(m["expectedWaterIndex"]);
                int actual = ModEntry.TankModeToWaterIndex(mode);
                AssertEqual("TankModeToWaterIndex(" + mode + ")", expected, actual);
            }

            IList machines = (IList)data["machineAnyMatchCapabilities"];
            for (int i = 0; i < machines.Count; i++)
            {
                Dictionary<string, object> mc = (Dictionary<string, object>)machines[i];
                string machineId = (string)mc["machineId"];
                bool expected = Convert.ToBoolean(mc["expectedAllowAny"]);
                bool actual = ModEntry.MachineAllowsAnyMatchMode(machineId);
                AssertEqual("MachineAllowsAnyMatchMode('" + machineId + "')", expected, actual);
            }

            AssertEqual("MachineAllowsAnyMatchMode(null)", false, ModEntry.MachineAllowsAnyMatchMode(null));
            AssertEqual("IsSupportedWaterMachine(null)", false, ModEntry.IsSupportedWaterMachine(null));
            AssertEqual("IsSolidRectWaterItem(null)", false, ModEntry.IsSolidRectWaterItem(null));
        }

        private static void RunFilterGridAndTankCapTests(Dictionary<string, object> data)
        {
            AssertEqual("DEFAULT_FILTER_GRID_COLS == 6 (12 filters)", 6, ModEntry.DEFAULT_FILTER_GRID_COLS);
            AssertEqual("FILTER_GRID_ROWS == 6", 6, ModEntry.FILTER_GRID_ROWS);
            AssertEqual("DEFAULT_TANK_MAX_LITERS == 500", 500, ModEntry.DEFAULT_TANK_MAX_LITERS);
            AssertEqual("MAX_SAFE_TANK_LITERS == 2000", 2000, ModEntry.MAX_SAFE_TANK_LITERS);

            ArrayList tankCases = (ArrayList)data["tankUpgradeCapCases"];
            for (int i = 0; i < tankCases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)tankCases[i];
                string id = (string)c["id"];
                int currentMl = Convert.ToInt32(c["currentMl"]);
                int addMl = Convert.ToInt32(c["addMl"]);
                int maxMl = Convert.ToInt32(c["maxMl"]);
                int expectedMl = Convert.ToInt32(c["expectedMl"]);
                AssertEqual(id + " ComputeUpgradedTankCapacityMl(" + currentMl + ", +" + addMl + ", cap=" + maxMl + ")",
                    expectedMl, ModEntry.ComputeUpgradedTankCapacityMl(currentMl, addMl, maxMl));
            }

            ArrayList transferCases = (ArrayList)data["transferAllProtectionCases"];
            for (int i = 0; i < transferCases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)transferCases[i];
                string id = (string)c["id"];
                string ident = (string)c["identifier"];
                bool inTransferAll = Convert.ToBoolean(c["inTransferAll"]);
                bool expectedBlocked = Convert.ToBoolean(c["expectedBlocked"]);
                AssertEqual(id + " ShouldBlockTransferAllItemId('" + ident + "', " + inTransferAll + ")",
                    expectedBlocked, ModEntry.ShouldBlockTransferAllItemId(ident, inTransferAll));
            }

            // Batch faucet audio coalescing (play once per overnight / collect-all batch)
            AssertEqual("BatchAudio: non-batch always plays faucet SFX",
                true, ModEntry.ShouldPlayFaucetAudio(false, false));
            AssertEqual("BatchAudio: first refill in batch plays faucet SFX once",
                true, ModEntry.ShouldPlayFaucetAudio(true, false));
            AssertEqual("BatchAudio: subsequent refills in batch suppress duplicate SFX",
                false, ModEntry.ShouldPlayFaucetAudio(true, true));

            // Faucet post-filter simulation (pure mirror of WaterHelper.HandleFilter)
            int dur1 = 400;
            int after1 = ModEntry.SimulateSingleFilterPass(20000, 1, 2, 0.1, 5000, 1, ref dur1);
            AssertEqual("FilterSim: removes down to 10% floor (20000 -> 2000)", 2000, after1);
            AssertEqual("FilterSim: consumes 4 durability steps (400 -> 396)", 396, dur1);

            int dur2 = 400;
            int after2 = ModEntry.SimulateSingleFilterPass(20000, 3, 2, 0.1, 5000, 1, ref dur2);
            AssertEqual("FilterSim: filterSize > particleSize cannot trap contaminant", 20000, after2);
            AssertEqual("FilterSim: unchanged durability when mesh too coarse", 400, dur2);

            int dur3 = 2;
            int after3 = ModEntry.SimulateSingleFilterPass(20000, 1, 2, 0.0, 5000, 1, ref dur3);
            AssertEqual("FilterSim: stops when simulated durability hits 0 (20000 -> 10000)", 10000, after3);
            AssertEqual("FilterSim: durability reaches 0", 0, dur3);

            // Auto-eject depleted expendable filters & auto-receive Hydroreed filters (v0.9.8)
            AssertEqual("AutoEject: depleted hydroreed/standard filter (dur=0, regen=false) -> true",
                true, ModEntry.ShouldAutoEjectFilter(true, false, 0));
            AssertEqual("AutoEject: regenerating advanced filter (dur=0, regen=true) -> false (stays to regen)",
                false, ModEntry.ShouldAutoEjectFilter(true, true, 0));
            AssertEqual("AutoEject: healthy hydroreed filter (dur=10, regen=false) -> false",
                false, ModEntry.ShouldAutoEjectFilter(true, false, 10));
            AssertEqual("AutoEject: disabled toggle -> false",
                false, ModEntry.ShouldAutoEjectFilter(false, false, 0));

            AssertEqual("AutoReceiveHydroreed: fresh hydroreed_filter (dur=250) -> true",
                true, ModEntry.ShouldAutoReceiveHydroreedFilter(true, "hydroreed_filter", 250));
            AssertEqual("AutoReceiveHydroreed: depleted hydroreed_filter (dur=0) -> false",
                false, ModEntry.ShouldAutoReceiveHydroreedFilter(true, "hydroreed_filter", 0));
            AssertEqual("AutoReceiveHydroreed: non-hydroreed item (hydroreed_seed) -> false",
                false, ModEntry.ShouldAutoReceiveHydroreedFilter(true, "hydroreed_seed", 100));
            AssertEqual("AutoReceiveHydroreed: disabled toggle -> false",
                false, ModEntry.ShouldAutoReceiveHydroreedFilter(false, "hydroreed_filter", 250));

            // Faucet ownership & third-party mod coexistence (v0.9.11)
            AssertEqual("FaucetManage: enabled & no FaucetFilter -> true",
                true, ModEntry.ShouldManageFaucetWindowEval(true, false));
            AssertEqual("FaucetManage: FaucetFilter active -> yields cleanly (false)",
                false, ModEntry.ShouldManageFaucetWindowEval(true, true));
            AssertEqual("FaucetManage: disabled in config -> false",
                false, ModEntry.ShouldManageFaucetWindowEval(false, false));

            AssertEqual("FaucetOpenBlock: unmanaged + own window -> blocks opening stale window",
                true, ModEntry.ShouldBlockFaucetOpenAction(false, true));
            AssertEqual("FaucetOpenBlock: unmanaged + third-party window -> NEVER blocks FaucetFilter/DirectWaterSupply",
                false, ModEntry.ShouldBlockFaucetOpenAction(false, false));
            AssertEqual("FaucetOpenBlock: managed + own window -> allows opening",
                true, !ModEntry.ShouldBlockFaucetOpenAction(true, true));

            AssertEqual("FaucetFactoryGuard: initial store faucet (currentNull=true) -> attach",
                true, ModEntry.ShouldAttachFaucetForFactoryResult(true, true, true, false));
            AssertEqual("FaucetFactoryGuard: stray/icon-probe faucet while store faucet exists -> IGNORE",
                false, ModEntry.ShouldAttachFaucetForFactoryResult(true, true, false, false));
            AssertEqual("FaucetFactoryGuard: same store faucet -> attach",
                true, ModEntry.ShouldAttachFaucetForFactoryResult(true, true, false, true));
            AssertEqual("FaucetFactoryGuard: yielded to FaucetFilter -> IGNORE",
                false, ModEntry.ShouldAttachFaucetForFactoryResult(false, true, true, false));

            // Batch faucet audio permit (AudioManager.Play2 deduplication)
            AssertEqual("BatchPermit: outside batch (depth=0) -> allowed", true, ModEntry.ShouldAllowBatchFaucetAudio(0, false));
            AssertEqual("BatchPermit: outside batch even if stale flag -> allowed", true, ModEntry.ShouldAllowBatchFaucetAudio(0, true));
            AssertEqual("BatchPermit: 1st use_faucet in batch (depth=1, played=false) -> allowed", true, ModEntry.ShouldAllowBatchFaucetAudio(1, false));
            AssertEqual("BatchPermit: 2nd use_faucet in batch (depth=1, played=true) -> suppressed", false, ModEntry.ShouldAllowBatchFaucetAudio(1, true));

            // DirectWaterSupply (Water Faucet Upgrade) purity & source resolution
            AssertEqual("DWS Purity: rust=9000 -> ghost min 9600",
                9600, ModEntry.ComputeDirectWaterSupplyPurity(9000, 9600, 9790));
            AssertEqual("DWS Purity: rust=9150 -> ghost max 9790",
                9790, ModEntry.ComputeDirectWaterSupplyPurity(9150, 9600, 9790));
            AssertEqual("DWS Purity: rust=9075 (mid) -> base 9845",
                9845, ModEntry.ComputeDirectWaterSupplyPurity(9075, 9800, 9890));
            AssertEqual("DWS Purity: rust clamped below 9000 -> min",
                9900, ModEntry.ComputeDirectWaterSupplyPurity(8500, 9900, 9980));

            AssertEqual("DWS Resolve: no rust tap -> null",
                (string)null, ModEntry.ResolveDirectWaterSupplyKey(false, true, true, true, true, "ghost"));
            AssertEqual("DWS Resolve: ghost upgrade only -> ghost",
                "ghost", ModEntry.ResolveDirectWaterSupplyKey(true, true, false, false, false, "rust"));
            AssertEqual("DWS Resolve: base upgrade -> base",
                "base", ModEntry.ResolveDirectWaterSupplyKey(true, true, true, false, false, "ghost"));
            AssertEqual("DWS Resolve: max upgrade honors saved ghost",
                "ghost", ModEntry.ResolveDirectWaterSupplyKey(true, true, true, true, false, "ghost"));
            AssertEqual("DWS Resolve: max upgrade rejects pure when allowPure=false -> quality",
                "quality", ModEntry.ResolveDirectWaterSupplyKey(true, true, true, true, false, "pure"));
            AssertEqual("DWS Resolve: max upgrade allows ultrapure when allowPure=true",
                "ultrapure", ModEntry.ResolveDirectWaterSupplyKey(true, true, true, true, true, "ultrapure"));

            // Cross-save New Game protection: only migrate live items when previous PixelWindow MonoBehaviour is still alive
            AssertEqual("LiveRebuildGuard: live window + alive handler -> migrate",
                true, ModEntry.ShouldMigrateLiveFaucetItemsOnRebuild(true, true));
            AssertEqual("LiveRebuildGuard: unloaded previous scene (handler==null) -> DO NOT migrate dead items",
                false, ModEntry.ShouldMigrateLiveFaucetItemsOnRebuild(true, false));
            AssertEqual("LiveRebuildGuard: no previous window -> false",
                false, ModEntry.ShouldMigrateLiveFaucetItemsOnRebuild(false, false));

            // Full-inventory safety: DidItemMoveIntoTargetInventory must return false when inventory rejects item
            AssertEqual("MoveVerify: live item rejected by full inventory (rem=1, parent unchanged) -> false",
                false, ModEntry.DidItemMoveIntoTargetInventory(1, 1, false, true, false));
            AssertEqual("MoveVerify: decoded item rejected by full inventory (rem=1, prevParent=null, parent=null) -> false",
                false, ModEntry.DidItemMoveIntoTargetInventory(1, 1, false, false, false));
            AssertEqual("MoveVerify: item accepted into target (rem=0, parent==target) -> true",
                true, ModEntry.DidItemMoveIntoTargetInventory(0, 1, true, true, true));
            AssertEqual("MoveVerify: stack merged into existing slot (unitCount=0) -> true",
                true, ModEntry.DidItemMoveIntoTargetInventory(0, 0, false, true, false));

            // WaterHelper.AddWater exact grade & contaminant distribution parity
            AssertEqual("TapGrade: ultrapure -> grade 0", 0, ModEntry.ResolveFaucetTapGrade("ultrapure"));
            AssertEqual("TapGrade: pure -> grade 0", 0, ModEntry.ResolveFaucetTapGrade("pure"));
            AssertEqual("TapGrade: quality -> grade 1", 1, ModEntry.ResolveFaucetTapGrade("quality"));
            AssertEqual("TapGrade: rust -> grade 1 (vanilla faucet parity)", 1, ModEntry.ResolveFaucetTapGrade("rust"));
            AssertEqual("TapGrade: gutterflow -> grade 1 (vanilla faucet parity)", 1, ModEntry.ResolveFaucetTapGrade("gutterflow"));
            AssertEqual("TapGrade: base -> grade 2", 2, ModEntry.ResolveFaucetTapGrade("base"));
            AssertEqual("TapGrade: ghost -> grade 3", 3, ModEntry.ResolveFaucetTapGrade("ghost"));

            AssertEqual("TapDist: grade 2 uses baseWaterContaminantDistribution",
                true, ModEntry.UsesBaseWaterContaminantDistribution(2));
            AssertEqual("TapDist: grade 1 uses waterContaminantDistribution",
                false, ModEntry.UsesBaseWaterContaminantDistribution(1));
            AssertEqual("TapDist: grade 3 uses waterContaminantDistribution",
                false, ModEntry.UsesBaseWaterContaminantDistribution(3));

            AssertEqual("AddWaterMath: 1,000,000 parts @ 9075 purity -> 907,500",
                907500, ModEntry.ComputeAddWaterPartsFromPurity(1000000, 9075));
            AssertEqual("AddWaterMath: ceiling division (333,333 @ 9075 -> 302,500, matching AddWater IL)",
                302500, ModEntry.ComputeAddWaterPartsFromPurity(333333, 9075));
            AssertEqual("AddWaterMath: 100% ultrapure -> clamped to sampleTotal",
                1000000, ModEntry.ComputeAddWaterPartsFromPurity(1000000, 10000));
            AssertEqual("AddWaterMath: zero purity -> 0",
                0, ModEntry.ComputeAddWaterPartsFromPurity(1000000, 0));
        }

        private static void RunScalePartsTests(Dictionary<string, object> data)
        {
            MethodInfo mi = typeof(ModEntry).GetMethod("ScalePartsProportionally", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            AssertTrue("Locate ModEntry.ScalePartsProportionally", mi != null, "Method not found");
            if (mi == null) return;

            IList cases = (IList)data["scalePartsProportionallyCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                IList rawRef = (IList)c["refParts"];
                int[] refParts = new int[rawRef.Count];
                for (int j = 0; j < rawRef.Count; j++) refParts[j] = Convert.ToInt32(rawRef[j]);

                int targetTotal = Convert.ToInt32(c["targetTotalParts"]);
                int expectedSum = Convert.ToInt32(c["expectedSum"]);

                int[] scaled = (int[])mi.Invoke(null, new object[] { refParts, targetTotal });
                long sum = 0L;
                bool anyNegative = false;
                for (int j = 0; j < scaled.Length; j++)
                {
                    if (scaled[j] < 0) anyNegative = true;
                    sum += scaled[j];
                }
                AssertTrue(id + " non-negative components", !anyNegative, "Negative component detected (possible Int32 overflow)");
                AssertEqual(id + " sum conservation", (long)expectedSum, sum);
            }

            // Null refParts guard
            int[] nullOut = (int[])mi.Invoke(null, new object[] { null, 1000 });
            AssertEqual("SCL-NULL null refParts -> empty array", 0, nullOut.Length);
        }

        private static bool ShouldRenderVividContainerFill(bool isDropper, int volumeParts, int capacityParts, bool hasWineTag, bool hasNonWaterChem)
        {
            if (volumeParts <= 0 || capacityParts <= 0) return false;
            if (hasWineTag || hasNonWaterChem) return false;
            int curCapPct = (int)((long)volumeParts * 100L / (long)capacityParts);
            int curMl = volumeParts / 1000;
            if (curCapPct <= 0 && !isDropper) return false;
            if (!isDropper && curMl <= 0) return false;
            return true;
        }

        private static void RunContainerVisualLogicTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["containerVisualEdgeCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                bool isDropper = Convert.ToBoolean(c["isDropper"]);
                int vol = Convert.ToInt32(c["volumeParts"]);
                int cap = Convert.ToInt32(c["capacityParts"]);
                bool wine = Convert.ToBoolean(c["hasWineTag"]);
                bool chem = Convert.ToBoolean(c["hasNonWaterChem"]);
                bool expected = Convert.ToBoolean(c["expectedRenderVividFill"]);

                bool actual = ShouldRenderVividContainerFill(isDropper, vol, cap, wine, chem);
                AssertEqual(id + " (" + c["itemId"] + ", vol=" + vol + ")", expected, actual);
            }
        }

        private class SimTank
        {
            public string Name;
            public int TargetTier;
            public int CapacityMl;
            public int CurrentMl;
            public int CurrentTier;
            public bool Owned;
            public bool Locked;
            public bool InTrash;
        }

        private static void RunMultiTankShippingTests(Dictionary<string, object> data)
        {
            IList scenarios = (IList)data["multiTankShippingScenarios"];
            for (int s = 0; s < scenarios.Count; s++)
            {
                Dictionary<string, object> sc = (Dictionary<string, object>)scenarios[s];
                string id = (string)sc["id"];
                string machineId = (string)sc["machineId"];
                int targetTier = Convert.ToInt32(sc["machineTargetTier"]);
                int bottleMl = Convert.ToInt32(sc["bottleVolumeMl"]);
                int bottleTier = Convert.ToInt32(sc["bottleTier"]);
                int faucetTier = Convert.ToInt32(sc["faucetWaterTier"]);
                bool faucetRefill = Convert.ToBoolean(sc["faucetAutoRefill"]);

                IList rawTanks = (IList)sc["tanks"];
                List<SimTank> tanks = new List<SimTank>();
                for (int i = 0; i < rawTanks.Count; i++)
                {
                    Dictionary<string, object> rt = (Dictionary<string, object>)rawTanks[i];
                    SimTank t = new SimTank();
                    t.Name = (string)rt["name"];
                    t.TargetTier = Convert.ToInt32(rt["targetTier"]);
                    t.CapacityMl = Convert.ToInt32(rt["capacityMl"]);
                    t.CurrentMl = Convert.ToInt32(rt["currentMl"]);
                    t.CurrentTier = Convert.ToInt32(rt["currentTier"]);
                    t.Owned = Convert.ToBoolean(rt["owned"]);
                    t.Locked = Convert.ToBoolean(rt["locked"]);
                    t.InTrash = Convert.ToBoolean(rt["inTrash"]);
                    tanks.Add(t);
                }

                // Mirrors v0.9.3 ShipMachineToTanks + TransferBottleToTank(..., allowRefill: false)
                int totalMoved = 0;
                for (int i = 0; i < tanks.Count; i++)
                {
                    SimTank tk = tanks[i];
                    if (!tk.Owned || tk.Locked || tk.InTrash) continue;
                    if (tk.TargetTier != targetTier) continue;
                    if (bottleMl <= 0) break;
                    if (bottleTier != targetTier) break;
                    if (tk.CurrentMl > 0 && tk.CurrentTier != targetTier) continue;

                    int free = tk.CapacityMl - tk.CurrentMl;
                    if (free <= 0) continue;

                    int moved = Math.Min(bottleMl, free);
                    tk.CurrentMl += moved;
                    tk.CurrentTier = targetTier;
                    bottleMl -= moved;
                    totalMoved += moved;
                    if (bottleMl <= 0)
                    {
                        bottleTier = -1;
                        break;
                    }
                }

                bool refillableMachine = (machineId == "water_purifier" || machineId == "hydroponic");
                bool didRefill = false;
                if (totalMoved > 0 && bottleMl <= 0 && refillableMachine && faucetRefill)
                {
                    bottleMl = 2000;
                    bottleTier = faucetTier;
                    didRefill = true;
                }

                IList expMl = (IList)sc["expectedTankFinalMl"];
                IList expTier = (IList)sc["expectedTankFinalTier"];
                for (int i = 0; i < tanks.Count; i++)
                {
                    AssertEqual(id + " " + tanks[i].Name + " finalMl", Convert.ToInt32(expMl[i]), tanks[i].CurrentMl);
                    AssertEqual(id + " " + tanks[i].Name + " finalTier", Convert.ToInt32(expTier[i]), tanks[i].CurrentTier);
                }
                AssertEqual(id + " bottleRefilledAfterLoop", Convert.ToBoolean(sc["expectedBottleRefilledAfterLoop"]), didRefill);
                AssertEqual(id + " bottleFinalTier", Convert.ToInt32(sc["expectedBottleFinalTier"]), bottleTier);
            }
        }

        private static void RunFaucetPurificationTests(Dictionary<string, object> data)
        {
            IList scenarios = (IList)data["faucetPurificationScenarios"];
            for (int i = 0; i < scenarios.Count; i++)
            {
                Dictionary<string, object> sc = (Dictionary<string, object>)scenarios[i];
                string id = (string)sc["id"];
                bool hasUv = Convert.ToBoolean(sc["hasUv"]);
                bool hasTablet = Convert.ToBoolean(sc["hasTablet"]);
                int microbe = Convert.ToInt32(sc["microbeBefore"]);
                int chem = Convert.ToInt32(sc["chemBefore"]);

                bool uvTriggered = false;
                bool tabletConsumed = false;

                if (hasUv && microbe > 0)
                {
                    microbe = 0;
                    uvTriggered = true;
                }
                if (hasTablet && (microbe > 0 || chem > 500))
                {
                    tabletConsumed = true;
                }

                AssertEqual(id + " uvTriggered", Convert.ToBoolean(sc["expectedUvTriggered"]), uvTriggered);
                AssertEqual(id + " tabletConsumed", Convert.ToBoolean(sc["expectedTabletConsumed"]), tabletConsumed);
            }

            IList fltCases = (IList)data["faucetFilterLoadBalanceCases"];
            for (int s = 0; s < fltCases.Count; s++)
            {
                Dictionary<string, object> sc = (Dictionary<string, object>)fltCases[s];
                string id = (string)sc["id"];
                IList rawRegen = (IList)sc["isRegen"];
                IList rawDur = (IList)sc["durabilities"];
                IList rawExp = (IList)sc["expectedOrder"];

                bool[] isRegen = new bool[rawRegen.Count];
                int[] durs = new int[rawDur.Count];
                for (int i = 0; i < rawRegen.Count; i++) isRegen[i] = Convert.ToBoolean(rawRegen[i]);
                for (int i = 0; i < rawDur.Count; i++) durs[i] = Convert.ToInt32(rawDur[i]);

                List<int> actual = ModEntry.OrderFilterIndicesByLoadBalance(isRegen, durs);
                AssertEqual(id + " orderedCount", rawExp.Count, actual.Count);
                for (int i = 0; i < Math.Min(rawExp.Count, actual.Count); i++)
                {
                    AssertEqual(id + " order[" + i + "]", Convert.ToInt32(rawExp[i]), actual[i]);
                }
            }
        }

        private static void RunChemistryAndPinExclusionTests()
        {
            // 1. Liquid content protection (exact cthulhu bug reproduction: 99.5% catalytic_culture + 0.5% microbe + 0% water)
            AssertEqual("ChemLiquid: 99.5% catalytic_culture (248750) + 0.5% microbe (1250) + 0 water -> PROTECTED",
                true, ModEntry.IsProtectedChemistryLiquidContent(250000, 0, true));
            AssertEqual("ChemLiquid: Saltpeter step 1 blended feces (organic_waste + microbe, 0 water, nonWaterChem=false) -> PROTECTED",
                true, ModEntry.IsProtectedChemistryLiquidContent(200000, 0, false));
            AssertEqual("ChemLiquid: 100% isolated microbe culture (0 water, nonWaterChem=false) -> PROTECTED",
                true, ModEntry.IsProtectedChemistryLiquidContent(50000, 0, false));
            AssertEqual("ChemLiquid: Saltpeter step 2 diluted culture (water > 0 + catalytic_culture > 0) -> PROTECTED",
                true, ModEntry.IsProtectedChemistryLiquidContent(500000, 400000, true));
            AssertEqual("ChemLiquid: Gunpowder slurry (water + saltpeter + char + sulfur) -> PROTECTED",
                true, ModEntry.IsProtectedChemistryLiquidContent(100000, 50000, true));
            AssertEqual("ChemLiquid: Normal Rustwater (907500 water + 92500 natural contaminants) -> NOT blocked",
                false, ModEntry.IsProtectedChemistryLiquidContent(1000000, 907500, false));
            AssertEqual("ChemLiquid: 100% Pure Water (1000000 water, 0 chem) -> NOT blocked",
                false, ModEntry.IsProtectedChemistryLiquidContent(1000000, 1000000, false));
            AssertEqual("ChemLiquid: Empty container (0 total, 0 water, 0 chem) -> NOT blocked by content check",
                false, ModEntry.IsProtectedChemistryLiquidContent(0, 0, false));

            // 2. Dedicated chemistry / medical / wine / aquaculture container identities
            AssertEqual("ChemId: med_bottle_catalytic_culture -> PROTECTED",
                true, ModEntry.IsProtectedChemistryContainerIdentity("med_bottle_catalytic_culture", false, false, false, false));
            AssertEqual("ChemId: med_bottle_saltpeter -> PROTECTED",
                true, ModEntry.IsProtectedChemistryContainerIdentity("med_bottle_saltpeter", false, false, false, false));
            AssertEqual("ChemId: med_bottle_sulfur -> PROTECTED",
                true, ModEntry.IsProtectedChemistryContainerIdentity("med_bottle_sulfur", false, false, false, false));
            AssertEqual("ChemId: med_bottle_red -> PROTECTED",
                true, ModEntry.IsProtectedChemistryContainerIdentity("med_bottle_red", false, false, false, false));
            AssertEqual("ChemId: 1ml_dropper -> PROTECTED",
                true, ModEntry.IsProtectedChemistryContainerIdentity("1ml_dropper", false, false, false, false));
            AssertEqual("ChemId: 5ml_dropper -> PROTECTED",
                true, ModEntry.IsProtectedChemistryContainerIdentity("5ml_dropper", false, true, false, false));
            AssertEqual("ChemId: CHEMICAL_PRODUCT_TAG -> PROTECTED",
                true, ModEntry.IsProtectedChemistryContainerIdentity("water_jug", true, false, false, false));
            AssertEqual("ChemId: WINE_CONTAINER_TAG -> PROTECTED",
                true, ModEntry.IsProtectedChemistryContainerIdentity("water_jug", false, false, true, false));
            AssertEqual("ChemId: ras_water_tank -> PROTECTED",
                true, ModEntry.IsProtectedChemistryContainerIdentity("ras_water_tank", false, false, false, false));
            AssertEqual("ChemId: RAS_WATER_TANK_TAG -> PROTECTED",
                true, ModEntry.IsProtectedChemistryContainerIdentity("custom_tank", false, false, false, true));
            AssertEqual("ChemId: normal water_jug -> NOT blocked",
                false, ModEntry.IsProtectedChemistryContainerIdentity("water_jug", false, false, false, false));
            AssertEqual("ChemId: large_bottled_water -> NOT blocked",
                false, ModEntry.IsProtectedChemistryContainerIdentity("large_bottled_water", false, false, false, false));
            AssertEqual("ChemId: 100ml_cylinder (clean water) -> NOT blocked by identity",
                false, ModEntry.IsProtectedChemistryContainerIdentity("100ml_cylinder", false, false, false, false));

            // 3. Ancestor storage & machine exclusion rules (auto chemistry hosts + native Pin exclusion without breaking pinned Machine Bays)
            AssertEqual("Ancestor: storage_bay_chem (unpinned) -> EXCLUDE_CHEMISTRY_HOST",
                ModEntry.EXCLUDE_CHEMISTRY_HOST, ModEntry.EvaluateAncestorContainerExclusion("storage_bay_chem", false, false, false, false));
            AssertEqual("Ancestor: blender -> EXCLUDE_CHEMISTRY_HOST",
                ModEntry.EXCLUDE_CHEMISTRY_HOST, ModEntry.EvaluateAncestorContainerExclusion("blender", false, false, false, false));
            AssertEqual("Ancestor: heating_plate -> EXCLUDE_CHEMISTRY_HOST",
                ModEntry.EXCLUDE_CHEMISTRY_HOST, ModEntry.EvaluateAncestorContainerExclusion("heating_plate", false, false, false, false));
            AssertEqual("Ancestor: chem_finisher -> EXCLUDE_CHEMISTRY_HOST",
                ModEntry.EXCLUDE_CHEMISTRY_HOST, ModEntry.EvaluateAncestorContainerExclusion("chem_finisher", false, false, false, false));
            AssertEqual("Ancestor: ras -> EXCLUDE_CHEMISTRY_HOST",
                ModEntry.EXCLUDE_CHEMISTRY_HOST, ModEntry.EvaluateAncestorContainerExclusion("ras", false, false, false, false));
            AssertEqual("Ancestor: evaporator with solvent recovery module -> EXCLUDE_CHEMISTRY_HOST",
                ModEntry.EXCLUDE_CHEMISTRY_HOST, ModEntry.EvaluateAncestorContainerExclusion("evaporator", false, true, false, true));
            AssertEqual("Ancestor: evaporator WITHOUT solvent module -> EXCLUDE_NONE",
                ModEntry.EXCLUDE_NONE, ModEntry.EvaluateAncestorContainerExclusion("evaporator", false, true, false, false));
            AssertEqual("Ancestor: PINNED storage_bay -> EXCLUDE_PINNED_STORAGE",
                ModEntry.EXCLUDE_PINNED_STORAGE, ModEntry.EvaluateAncestorContainerExclusion("storage_bay", true, false, false, false));
            AssertEqual("Ancestor: UNPINNED storage_bay -> EXCLUDE_NONE",
                ModEntry.EXCLUDE_NONE, ModEntry.EvaluateAncestorContainerExclusion("storage_bay", false, false, false, false));
            AssertEqual("Ancestor: PINNED storage_bay_large -> EXCLUDE_PINNED_STORAGE",
                ModEntry.EXCLUDE_PINNED_STORAGE, ModEntry.EvaluateAncestorContainerExclusion("storage_bay_large", true, false, false, false));
            AssertEqual("Ancestor: PINNED fridge -> EXCLUDE_PINNED_STORAGE",
                ModEntry.EXCLUDE_PINNED_STORAGE, ModEntry.EvaluateAncestorContainerExclusion("fridge", true, false, false, false));
            AssertEqual("Ancestor: PINNED be_xuxu_mini_storage -> EXCLUDE_PINNED_STORAGE",
                ModEntry.EXCLUDE_PINNED_STORAGE, ModEntry.EvaluateAncestorContainerExclusion("be_xuxu_mini_storage", true, false, false, false));
            AssertEqual("Ancestor: PINNED machine_bay (grid-anchor pin) -> EXCLUDE_NONE (never breaks purifiers)",
                ModEntry.EXCLUDE_NONE, ModEntry.EvaluateAncestorContainerExclusion("machine_bay", true, false, false, false));
            AssertEqual("Ancestor: PINNED machine_bay_ext (grid-anchor pin) -> EXCLUDE_NONE",
                ModEntry.EXCLUDE_NONE, ModEntry.EvaluateAncestorContainerExclusion("machine_bay_ext", true, false, false, false));
            AssertEqual("Ancestor: PINNED water_purifier (grid-anchor pin) -> EXCLUDE_NONE (has own Auto-Ship toggle)",
                ModEntry.EXCLUDE_NONE, ModEntry.EvaluateAncestorContainerExclusion("water_purifier", true, true, false, false));
            AssertEqual("Ancestor: PINNED water_tank -> EXCLUDE_NONE (has own Auto-Receive toggle)",
                ModEntry.EXCLUDE_NONE, ModEntry.EvaluateAncestorContainerExclusion("water_tank", true, false, true, false));
            AssertEqual("Ancestor: PINNED storage_bay_gun -> EXCLUDE_NONE",
                ModEntry.EXCLUDE_NONE, ModEntry.EvaluateAncestorContainerExclusion("storage_bay_gun", true, false, false, false));

            // 4. Scoped machine auto-UV eligibility
            AssertEqual("MachineUV: Auto-Ship OFF (mode=0) -> NEVER sterilizes",
                false, ModEntry.ShouldAutoSterilizeMachineOutputEval(true, "water_purifier", true, 0, false, false, false));
            AssertEqual("MachineUV: Faucet UV absent -> false",
                false, ModEntry.ShouldAutoSterilizeMachineOutputEval(false, "moisture_farm", true, 1, false, false, false));
            AssertEqual("MachineUV: evaporator WITH solvent recovery module -> NEVER sterilizes",
                false, ModEntry.ShouldAutoSterilizeMachineOutputEval(true, "evaporator", true, 1, false, false, true));
            AssertEqual("MachineUV: evaporator WITHOUT solvent module & Auto-Ship Pure -> true",
                true, ModEntry.ShouldAutoSterilizeMachineOutputEval(true, "evaporator", true, 1, false, false, false));
            AssertEqual("MachineUV: moisture_farm Auto-Match (mode=4) -> true",
                true, ModEntry.ShouldAutoSterilizeMachineOutputEval(true, "moisture_farm", true, 4, false, false, false));
            AssertEqual("MachineUV: hydroponic Auto-Match overnight WITHOUT purifying plant -> false",
                false, ModEntry.ShouldAutoSterilizeMachineOutputEval(true, "hydroponic", true, 4, false, false, false));
            AssertEqual("MachineUV: hydroponic Auto-Match overnight WITH hydroreed purifying plant -> true",
                true, ModEntry.ShouldAutoSterilizeMachineOutputEval(true, "hydroponic", true, 4, false, true, false));

            // 5. Per-Container Faucet Auto-Refill Eligibility, Multi-Pass Tank Fill & Machine Output Protection (v0.9.13)
            AssertEqual("RefillEligible: water_tank -> true",
                true, ModEntry.IsEligibleForFaucetAutoRefillToggleEval("water_tank", false, true, true, false, false, false, false));
            AssertEqual("RefillEligible: bottled_water -> true",
                true, ModEntry.IsEligibleForFaucetAutoRefillToggleEval("bottled_water", false, true, false, false, false, false, false));
            AssertEqual("RefillEligible: water_pitcher -> true",
                true, ModEntry.IsEligibleForFaucetAutoRefillToggleEval("water_pitcher", false, true, false, false, false, false, false));
            AssertEqual("RefillEligible: 100ml_cylinder -> true",
                true, ModEntry.IsEligibleForFaucetAutoRefillToggleEval("100ml_cylinder", false, true, false, false, false, false, false));
            AssertEqual("RefillEligible: jgm_sales_jug -> false",
                false, ModEntry.IsEligibleForFaucetAutoRefillToggleEval("jgm_sales_jug", true, true, false, false, false, false, false));
            AssertEqual("RefillEligible: 1ml_dropper / pipette -> false (preserves pipette double-click toggle)",
                false, ModEntry.IsEligibleForFaucetAutoRefillToggleEval("1ml_dropper", false, true, false, false, true, false, false));
            AssertEqual("RefillEligible: med_bottle_catalytic_culture -> false",
                false, ModEntry.IsEligibleForFaucetAutoRefillToggleEval("med_bottle_catalytic_culture", false, true, false, false, false, false, false));
            AssertEqual("RefillEligible: WINE_CONTAINER_TAG -> false",
                false, ModEntry.IsEligibleForFaucetAutoRefillToggleEval("wine_bottle", false, true, false, false, false, true, false));
            AssertEqual("RefillEligible: ras_water_tank -> false",
                false, ModEntry.IsEligibleForFaucetAutoRefillToggleEval("ras_water_tank", false, true, false, false, false, false, true));

            AssertEqual("RefillPasses: 750mL bottle (750,000 parts <= 10L) -> 1 pass",
                1, ModEntry.ComputeMaxFaucetRefillPasses(750000));
            AssertEqual("RefillPasses: 6L water_jug (6,000,000 parts <= 10L) -> 1 pass",
                1, ModEntry.ComputeMaxFaucetRefillPasses(6000000));
            AssertEqual("RefillPasses: 25L water_tank (25,000,000 parts) -> >= 3 passes (never stops at 10L!)",
                true, ModEntry.ComputeMaxFaucetRefillPasses(25000000) >= 3);
            AssertEqual("RefillPasses: 500L upgraded water_tank (500,000,000 parts) -> >= 51 passes",
                true, ModEntry.ComputeMaxFaucetRefillPasses(500000000) >= 51);
            AssertEqual("RefillPasses: 2000L max water_tank (2,000,000,000 parts) -> >= 201 & <= 256 passes",
                true, ModEntry.ComputeMaxFaucetRefillPasses(2000000000) >= 201 && ModEntry.ComputeMaxFaucetRefillPasses(2000000000) <= 256);

            AssertEqual("MachineOwner: moisture_farm -> true (protects distillate output bottle from tap water)",
                true, ModEntry.IsMachineOwnerEval("moisture_farm", true, false, true));
            AssertEqual("MachineOwner: evaporator -> true (protects distillate output bottle from tap water)",
                true, ModEntry.IsMachineOwnerEval("evaporator", true, false, true));
            AssertEqual("MachineOwner: blender -> true",
                true, ModEntry.IsMachineOwnerEval("blender", false, true, true));
            AssertEqual("MachineOwner: storage_bay -> false (bottles inside normal storage bay CAN refill)",
                false, ModEntry.IsMachineOwnerEval("storage_bay", false, false, false));
            AssertEqual("MachineOwner: storage_bay_chem -> false (handled by EXCLUDE_CHEMISTRY_HOST)",
                false, ModEntry.IsMachineOwnerEval("storage_bay_chem", false, true, false));
            AssertEqual("MachineOwner: machine_bay -> false",
                false, ModEntry.IsMachineOwnerEval("machine_bay", false, false, false));

            AssertEqual("FaucetFilterDelta: empty container (base=0, cur=100000) -> filters full 100000",
                100000, ModEntry.ComputeFaucetFilterAddedDelta(100000, 0));
            AssertEqual("FaucetFilterDelta: pass 2 with 200 residual (base=200, cur=100200) -> filters ONLY newly dispensed 100000",
                100000, ModEntry.ComputeFaucetFilterAddedDelta(100200, 200));
            AssertEqual("FaucetFilterDelta: no new contaminant added (base=500, cur=500) -> 0 (zero extra durability burn)",
                0, ModEntry.ComputeFaucetFilterAddedDelta(500, 500));

            // 6. Auto-Refill Sub-Options: Skip UV & Skip Filters gated by Auto-Refill (v0.9.14)
            AssertEqual("SubOptionGate: Auto-Refill OFF -> sub-options locked",
                false, ModEntry.ShouldAllowAutoRefillSubOptionEval(false));
            AssertEqual("SubOptionGate: Auto-Refill ON -> sub-options unlocked",
                true, ModEntry.ShouldAllowAutoRefillSubOptionEval(true));
            AssertEqual("SkipUV: Auto-Refill ON + SkipUV tag -> skips UV",
                true, ModEntry.ShouldApplyContainerSkipUv(true, true));
            AssertEqual("SkipUV: Auto-Refill OFF + stale SkipUV tag -> does NOT skip UV",
                false, ModEntry.ShouldApplyContainerSkipUv(false, true));
            AssertEqual("SkipFilter: Auto-Refill ON + SkipFilter tag -> skips faucet filters & durability drain",
                true, ModEntry.ShouldApplyContainerSkipFilter(true, true, true));
            AssertEqual("SkipFilter: Auto-Refill OFF + stale SkipFilter tag -> does NOT skip faucet filters",
                false, ModEntry.ShouldApplyContainerSkipFilter(true, false, true));
        }

        private static void RunFilterHubPitcherRasAndContainerHubTests()
        {
            // 1. Fine Filter vs Filter Cloth classification (organic_waste particleSize=40 vs kotton_fabric FILTER_SIZE=150)
            AssertEqual("FineFilter: water_filter (size 22) -> true",
                true, ModEntry.IsFineWaterFilterIdentity("water_filter", true, 22));
            AssertEqual("FineFilter: hydroreed_filter (size 22) -> true",
                true, ModEntry.IsFineWaterFilterIdentity("hydroreed_filter", true, 22));
            AssertEqual("FineFilter: water_filter_adv (size 22) -> true",
                true, ModEntry.IsFineWaterFilterIdentity("water_filter_adv", true, 22));
            AssertEqual("FineFilter: kotton_fabric (size 150) -> false (cannot filter fine / RAS waste)",
                false, ModEntry.IsFineWaterFilterIdentity("kotton_fabric", true, 150));
            AssertEqual("FineFilter: uv_filter -> false",
                false, ModEntry.IsFineWaterFilterIdentity("uv_filter", true, 22));
            AssertEqual("FilterCloth: kotton_fabric -> true",
                true, ModEntry.IsFilterClothIdentity("kotton_fabric", true));
            AssertEqual("FilterCloth: water_filter -> false",
                false, ModEntry.IsFilterClothIdentity("water_filter", true));

            // 2. Pitcher in-game 3-way replace mode (Off / Auto Filter / Auto Cloth)
            AssertEqual("PitcherMode: neither tag -> OFF (0)",
                ModEntry.PITCHER_REPLACE_OFF, ModEntry.ResolvePitcherReplaceMode(false, false));
            AssertEqual("PitcherMode: filter tag -> FILTER (1)",
                ModEntry.PITCHER_REPLACE_FILTER, ModEntry.ResolvePitcherReplaceMode(true, false));
            AssertEqual("PitcherMode: cloth tag -> CLOTH (2)",
                ModEntry.PITCHER_REPLACE_CLOTH, ModEntry.ResolvePitcherReplaceMode(false, true));

            AssertEqual("PitcherMatch: Mode=Filter accepts water_filter dur=400",
                true, ModEntry.MatchesPitcherReplaceMode(ModEntry.PITCHER_REPLACE_FILTER, "water_filter", true, 22, 400));
            AssertEqual("PitcherMatch: Mode=Filter rejects kotton_fabric (never mixes cloth when filter chosen)",
                false, ModEntry.MatchesPitcherReplaceMode(ModEntry.PITCHER_REPLACE_FILTER, "kotton_fabric", true, 150, 1000));
            AssertEqual("PitcherMatch: Mode=Filter rejects 0-durability water_filter",
                false, ModEntry.MatchesPitcherReplaceMode(ModEntry.PITCHER_REPLACE_FILTER, "water_filter", true, 22, 0));
            AssertEqual("PitcherMatch: Mode=Cloth accepts kotton_fabric dur=1000",
                true, ModEntry.MatchesPitcherReplaceMode(ModEntry.PITCHER_REPLACE_CLOTH, "kotton_fabric", true, 150, 1000));
            AssertEqual("PitcherMatch: Mode=Cloth rejects water_filter (never wastes fine filter when cloth chosen)",
                false, ModEntry.MatchesPitcherReplaceMode(ModEntry.PITCHER_REPLACE_CLOTH, "water_filter", true, 22, 400));

            // 3. Depleted Hydroreed Auto-Discard
            AssertEqual("HydroreedDiscard: 0-dur hydroreed_filter -> true",
                true, ModEntry.ShouldAutoDiscardDepletedFilterEval(true, "hydroreed_filter", false, 0));
            AssertEqual("HydroreedDiscard: >0-dur hydroreed_filter -> false",
                false, ModEntry.ShouldAutoDiscardDepletedFilterEval(true, "hydroreed_filter", false, 15));
            AssertEqual("HydroreedDiscard: 0-dur water_filter -> false (must keep for 3-for-1 barter!)",
                false, ModEntry.ShouldAutoDiscardDepletedFilterEval(true, "water_filter", false, 0));
            AssertEqual("HydroreedDiscard: 0-dur regenerating filter -> false",
                false, ModEntry.ShouldAutoDiscardDepletedFilterEval(true, "water_filter_adv", true, 0));
            AssertEqual("HydroreedDiscard: toggle off -> false",
                false, ModEntry.ShouldAutoDiscardDepletedFilterEval(false, "hydroreed_filter", false, 0));

            // 4. RAS Aquaculture Tank auto-servicing guard
            AssertEqual("RASGuard: active tank with water -> true",
                true, ModEntry.ShouldServiceRasMachineEval(true, false, true, false, false));
            AssertEqual("RASGuard: active tank with fish -> true",
                true, ModEntry.ShouldServiceRasMachineEval(true, false, false, true, false));
            AssertEqual("RASGuard: tank that just ejected depleted filter -> true",
                true, ModEntry.ShouldServiceRasMachineEval(true, false, false, false, true));
            AssertEqual("RASGuard: dry empty undeployed spare RAS in storage -> false (never waste 4 filters)",
                false, ModEntry.ShouldServiceRasMachineEval(true, false, false, false, false));
            AssertEqual("RASGuard: pinned RAS -> false",
                false, ModEntry.ShouldServiceRasMachineEval(true, true, true, true, true));

            // 5. Nightly 3-for-1 Trashcan FilterBarter exact staging (barterCounterPerNight = 1 protection)
            AssertEqual("BarterStage: 0 in trash + 6 depleted in hub -> stage exact 3 (protect remaining 3 from ClearTrash)",
                3, ModEntry.ComputeNightlyFilterBarterStageCount(true, true, true, true, false, 0, 6));
            AssertEqual("BarterStage: 2 already in trash + 4 depleted in hub -> stage exact 1",
                1, ModEntry.ComputeNightlyFilterBarterStageCount(true, true, true, true, false, 2, 4));
            AssertEqual("BarterStage: 3 already in trash -> stage 0",
                0, ModEntry.ComputeNightlyFilterBarterStageCount(true, true, true, true, false, 3, 5));
            AssertEqual("BarterStage: 0 in trash + only 2 depleted in hub -> stage 0 (never lose <3 to ClearTrash!)",
                0, ModEntry.ComputeNightlyFilterBarterStageCount(true, true, true, true, false, 0, 2));
            AssertEqual("BarterStage: Janitorial service NOT active tonight -> stage 0",
                0, ModEntry.ComputeNightlyFilterBarterStageCount(true, true, false, true, false, 0, 5));
            AssertEqual("BarterStage: Underground Exchange locked -> stage 0 (ClearTrash would wipe!)",
                0, ModEntry.ComputeNightlyFilterBarterStageCount(true, true, true, false, false, 0, 5));
            AssertEqual("BarterStage: Black Market distrusted (BM_DISTRUSTED) -> stage 0",
                0, ModEntry.ComputeNightlyFilterBarterStageCount(true, true, true, true, true, 0, 5));

            // 6. Centralized Water Container Manager classification & exclusion parity
            AssertEqual("ContainerHub: normal water_tank -> TANK (1)",
                ModEntry.CONTAINER_HUB_TAB_TANK, ModEntry.ClassifyContainerHubCategory(true, false, true, false, ModEntry.EXCLUDE_NONE));
            AssertEqual("ContainerHub: normal water_pitcher -> PITCHER (2)",
                ModEntry.CONTAINER_HUB_TAB_PITCHER, ModEntry.ClassifyContainerHubCategory(false, true, true, false, ModEntry.EXCLUDE_NONE));
            AssertEqual("ContainerHub: normal water_jug -> BOTTLE (3)",
                ModEntry.CONTAINER_HUB_TAB_BOTTLE, ModEntry.ClassifyContainerHubCategory(false, false, true, false, ModEntry.EXCLUDE_NONE));
            AssertEqual("ContainerHub: bottle inside water_purifier -> excluded (-1)",
                -1, ModEntry.ClassifyContainerHubCategory(false, false, true, true, ModEntry.EXCLUDE_NONE));
            AssertEqual("ContainerHub: pinned water_tank -> excluded (-1)",
                -1, ModEntry.ClassifyContainerHubCategory(true, false, true, false, ModEntry.EXCLUDE_PINNED_ITEM));
            AssertEqual("ContainerHub: bottle in storage_bay_chem -> excluded (-1)",
                -1, ModEntry.ClassifyContainerHubCategory(false, false, true, false, ModEntry.EXCLUDE_CHEMISTRY_HOST));
            AssertEqual("ContainerHubTab: TAB_ALL matches TANK/PITCHER/BOTTLE",
                true, ModEntry.MatchesContainerHubTab(ModEntry.CONTAINER_HUB_TAB_ALL, ModEntry.CONTAINER_HUB_TAB_PITCHER));
            AssertEqual("ContainerHubTab: TAB_TANK rejects BOTTLE",
                false, ModEntry.MatchesContainerHubTab(ModEntry.CONTAINER_HUB_TAB_TANK, ModEntry.CONTAINER_HUB_TAB_BOTTLE));

            // 7. Unified Faucet 3-Tab & 5x4 Visual Container Grid layout invariants
            AssertEqual("FaucetTabs: FAUCET_TAB_PURIFY == 0", 0, ModEntry.FAUCET_TAB_PURIFY);
            AssertEqual("FaucetTabs: FAUCET_TAB_FILTERS == 1", 1, ModEntry.FAUCET_TAB_FILTERS);
            AssertEqual("FaucetTabs: FAUCET_TAB_CONTAINERS == 2", 2, ModEntry.FAUCET_TAB_CONTAINERS);
            AssertEqual("ContainerGrid: 5 columns", 5, ModEntry.CONTAINER_GRID_COLS);
            AssertEqual("ContainerGrid: 4 rows", 4, ModEntry.CONTAINER_GRID_ROWS);
            AssertEqual("ContainerGrid: 20 tiles per viewport", 20, ModEntry.CONTAINER_HUB_PAGE_SIZE);
            AssertEqual("ContainerGrid: 28x28 logical pixel tile size", 28, ModEntry.CONTAINER_TILE_PX);

            // 8. Water Pitcher Filter Slot Save/Load Compatibility & v0.9.14 Inv ID 2 -> 1 Rescue
            AssertEqual("PitcherSaveHeal: legacy v0.9.14 water_pitcher Inv ID 2 healed to vanilla Inv ID 1",
                1, ModEntry.HealLegacyPitcherChildInventoryIndex("water_pitcher", 2));
            AssertEqual("PitcherSaveHeal: vanilla / v0.10.0 water_pitcher Inv ID 1 preserved as 1",
                1, ModEntry.HealLegacyPitcherChildInventoryIndex("water_pitcher", 1));
            AssertEqual("PitcherSaveHeal: non-pitcher item Inv ID 2 untouched",
                2, ModEntry.HealLegacyPitcherChildInventoryIndex("water_purifier", 2));
            AssertEqual("PitcherSaveHeal: null list safe",
                0, ModEntry.HealLegacyPitcherSaveNodes(null));

            SaveItemNode brokenPitcherNode = new SaveItemNode();
            brokenPitcherNode.identifier = "water_pitcher";
            brokenPitcherNode.childItems = new List<long> { 123456L };
            brokenPitcherNode.childItemInventoryNode = new List<int> { 2 };

            SaveItemNode cleanPitcherNode = new SaveItemNode();
            cleanPitcherNode.identifier = "water_pitcher";
            cleanPitcherNode.childItems = new List<long> { 654321L };
            cleanPitcherNode.childItemInventoryNode = new List<int> { 1 };

            SaveItemNode purifierNode = new SaveItemNode();
            purifierNode.identifier = "water_purifier";
            purifierNode.childItems = new List<long> { 999999L };
            purifierNode.childItemInventoryNode = new List<int> { 2 };

            List<SaveItemNode> batchNodes = new List<SaveItemNode> { brokenPitcherNode, cleanPitcherNode, purifierNode };
            int healedCount = ModEntry.HealLegacyPitcherSaveNodes(batchNodes);
            AssertEqual("PitcherSaveHealBatch: heals exact 1 broken v0.9.14 pitcher node", 1, healedCount);
            AssertEqual("PitcherSaveHealBatch: broken pitcher Inv ID 2 -> 1", 1, brokenPitcherNode.childItemInventoryNode[0]);
            AssertEqual("PitcherSaveHealBatch: clean pitcher Inv ID 1 stays 1", 1, cleanPitcherNode.childItemInventoryNode[0]);
            AssertEqual("PitcherSaveHealBatch: purifier Inv ID 2 stays 2", 2, purifierNode.childItemInventoryNode[0]);

            // On-encode normalization ensures flush MachineryPanelRow pitchers ALWAYS write pure vanilla Inv ID 1 to .es3
            SaveItemNode encodedWrappedPitcher = new SaveItemNode();
            encodedWrappedPitcher.identifier = "water_pitcher";
            encodedWrappedPitcher.childItems = new List<long> { 777777L };
            encodedWrappedPitcher.childItemInventoryNode = new List<int> { 2 };
            AssertEqual("PitcherSaveEncode: wrapped water_pitcher Inv ID 2 normalized to 1 on save",
                1, ModEntry.NormalizePitcherSaveNodeOnEncode(encodedWrappedPitcher));
            AssertEqual("PitcherSaveEncode: saved childItemInventoryNode[0] == 1 (vanilla compatible)",
                1, encodedWrappedPitcher.childItemInventoryNode[0]);
            AssertEqual("PitcherSaveEncode: already-1 water_pitcher returns 0 changes",
                0, ModEntry.NormalizePitcherSaveNodeOnEncode(encodedWrappedPitcher));
            AssertEqual("PitcherSaveEncode: non-pitcher Inv ID 2 untouched on save",
                0, ModEntry.NormalizePitcherSaveNodeOnEncode(purifierNode));
            AssertEqual("PitcherSaveEncode: purifier Inv ID 2 still 2",
                2, purifierNode.childItemInventoryNode[0]);
            AssertEqual("PitcherSaveEncode: null node safe",
                0, ModEntry.NormalizePitcherSaveNodeOnEncode(null));

            // 9. Code-Review P0/P1 Regressions: Pitcher Cloth Extract Automation, Loose Filter Cloth Protection & AutoFishFarm RAS Isolation
            AssertEqual("PitcherLiquidCheck: pitcher internal filter/cloth maintenance skips chemistry-liquid block (allows dream_cap_mush / plant_matter)",
                false, ModEntry.ShouldCheckLiquidContentsForAutomationEval(true, false));
            AssertEqual("PitcherLiquidCheck: pitcher tap-water auto-refill KEEPS chemistry-liquid block (never overwrites extracts with tap water)",
                true, ModEntry.ShouldCheckLiquidContentsForAutomationEval(true, true));
            AssertEqual("PitcherLiquidCheck: non-pitcher containers always check chemistry-liquid block",
                true, ModEntry.ShouldCheckLiquidContentsForAutomationEval(false, false));

            AssertEqual("LooseFilterCollect: usable water_filter (dur=400) -> collected to Good Filter Grid",
                true, ModEntry.ShouldCollectLooseFilterToHubEval("water_filter", true, 22, false, 400));
            AssertEqual("LooseFilterCollect: usable hydroreed_filter (dur=120) -> collected to Good Filter Grid",
                true, ModEntry.ShouldCollectLooseFilterToHubEval("hydroreed_filter", true, 22, false, 120));
            AssertEqual("LooseFilterCollect: regenerating water_filter_adv (dur=0) -> collected to Good Filter Grid",
                true, ModEntry.ShouldCollectLooseFilterToHubEval("water_filter_adv", true, 22, true, 0));
            AssertEqual("LooseFilterCollect: usable kotton_fabric (dur=1000, trade commodity) -> NOT swept out of storage!",
                false, ModEntry.ShouldCollectLooseFilterToHubEval("kotton_fabric", true, 150, false, 1000));
            AssertEqual("LooseFilterCollect: 0-durability spent kotton_fabric -> collected to Depleted Grid",
                true, ModEntry.ShouldCollectLooseFilterToHubEval("kotton_fabric", true, 150, false, 0));
            AssertEqual("LooseFilterCollect: uv_filter -> excluded from filter grids",
                false, ModEntry.ShouldCollectLooseFilterToHubEval("uv_filter", true, 22, false, 100));

            AssertEqual("AutoFishFarmRAS: aff_ras_0 slot -> managed by AutoFishFarm (skip)",
                true, ModEntry.IsRasManagedByExternalFishFarmEval("aff_ras_0", "storage_bay"));
            AssertEqual("AutoFishFarmRAS: auto_fish_farm ancestor -> managed by AutoFishFarm (skip)",
                true, ModEntry.IsRasManagedByExternalFishFarmEval("", "auto_fish_farm"));
            AssertEqual("AutoFishFarmRAS: standalone ras in machine_bay -> serviced by AllInOneWaterSystem",
                false, ModEntry.IsRasManagedByExternalFishFarmEval("machine_bay_grid", "machine_bay"));

            // 10. Faucet Good Filter Grid Only Accepts Fine Water Filters (Rejects Kotton Fabric During Gameplay; Allows Decode On Load For Safe Return)
            AssertEqual("GoodFilterGrid: accepts usable water_filter (dur=400)",
                true, ModEntry.MayAddItemToGoodFilterGridEval("water_filter", true, 22, false, 400, false));
            AssertEqual("GoodFilterGrid: accepts usable hydroreed_filter (dur=120)",
                true, ModEntry.MayAddItemToGoodFilterGridEval("hydroreed_filter", true, 22, false, 120, false));
            AssertEqual("GoodFilterGrid: accepts regenerating water_filter_adv even at dur=0",
                true, ModEntry.MayAddItemToGoodFilterGridEval("water_filter_adv", true, 22, true, 0, false));
            AssertEqual("GoodFilterGrid: rejects kotton_fabric during gameplay (0 tap-water filtration effect)",
                false, ModEntry.MayAddItemToGoodFilterGridEval("kotton_fabric", true, 150, false, 1000, false));
            AssertEqual("GoodFilterGrid: temporarily accepts kotton_fabric during save decode so LoadFaucetContents can return it to bag",
                true, ModEntry.MayAddItemToGoodFilterGridEval("kotton_fabric", true, 150, false, 1000, true));
            AssertEqual("GoodFilterGrid: rejects uv_filter even during save decode",
                false, ModEntry.MayAddItemToGoodFilterGridEval("uv_filter", true, 22, false, 100, true));
            AssertEqual("GoodFilterGrid: rejects 0-durability expendable water_filter during gameplay",
                false, ModEntry.MayAddItemToGoodFilterGridEval("water_filter", true, 22, false, 0, false));

            // 11. v0.10.1 Container Hub 20-Tank Performance & Zero-Tooltip-Storm Optimizations
            AssertEqual("ColorCacheQuantize: 1-bit chlorine decay #5CA8B7 == #5CA8B8 (zero 60-Texture2D cache thrash)",
                ModEntry.QuantizeLiquidColorCacheKey("#5CA8B7"), ModEntry.QuantizeLiquidColorCacheKey("#5CA8B8"));
            AssertEqual("ColorCacheQuantize: #5CA8B7 -> 5AB",
                "5AB", ModEntry.QuantizeLiquidColorCacheKey("#5CA8B7"));
            AssertEqual("ColorCacheQuantize: lowercase without # and 8-digit RGBA supported",
                "5AB", ModEntry.QuantizeLiquidColorCacheKey("5ca8b7ff"));
            AssertEqual("ColorCacheQuantize: distinct water tiers produce distinct keys",
                true, ModEntry.QuantizeLiquidColorCacheKey("#5CA8B7") != ModEntry.QuantizeLiquidColorCacheKey("#A87A4C"));
            AssertEqual("ColorCacheQuantize: null/short fallback -> DEF",
                "DEF", ModEntry.QuantizeLiquidColorCacheKey(""));
            AssertEqual("ClosedPopupSkip: closed tank/bottle popup skips RelayoutMachineryWindow",
                false, ModEntry.ShouldRelayoutContainerPopupWindowEval(true, false));
            AssertEqual("ClosedPopupSkip: null popup skips RelayoutMachineryWindow",
                false, ModEntry.ShouldRelayoutContainerPopupWindowEval(false, true));
            AssertEqual("ClosedPopupSkip: visible popup relayouts normally",
                true, ModEntry.ShouldRelayoutContainerPopupWindowEval(true, true));
            AssertEqual("DebounceCoalesce: idle timer (-1f) arms leading-edge refresh",
                true, ModEntry.ShouldScheduleDebouncedTimerEval(-1f));
            AssertEqual("DebounceCoalesce: active timer (0.12f) coalesces without postponing deadline",
                false, ModEntry.ShouldScheduleDebouncedTimerEval(0.12f));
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

            // 1. Zero writes to mayItemTargetItemFunc / canItemTargetItemFunc / onItemTargetItemFunc
            List<string> badTargetWrites = new List<string>();
            List<string> badTextureApplies = new List<string>();
            List<string> foreignCoroutines = new List<string>();

            bool foundNonOwnedTagOnTestKit = false;
            bool foundSub1MlGuard = false;
            bool foundTransferTierGuard = false;
            bool foundDeferredRefillFalse = false;
            bool foundTierColorsArray = false;
            bool foundStartNewGamePatch = false;
            bool foundDurabilityFeatureRepair = false;
            bool foundSavedFeatureListCleanup = false;
            bool foundLegacyGlobalPurifyMethod = false;
            bool foundPourIntoUvPatch = false;
            bool foundOnLiquidChangedUvCall = false;
            bool foundBuyItemUvCall = false;
            bool foundTryPurifyChemGuard = false;
            bool foundDoubleClickBottleAttachPatch = false;
            bool foundPourOutOfRefillPatch = false;
            bool foundRasCreatePatch = false;
            bool foundJanitorialBarterPatch = false;
            bool foundPitcherMultiPassHook = false;
            bool foundPitcherSaveEncodeNormalizePatch = false;
            bool foundPitcherSaveDecodeHealPatch = false;
            bool foundPitcherCreateHookPatch = false;
            bool foundOnWaterAddedPitcherMultiPass = false;
            bool foundBarterPreSweep = false;
            bool foundBarterFullGridFallback = false;
            bool foundFastLocalDispenseFilterCheck = false;
            bool foundSlowFullSweepInTryPurify = false;
            bool foundLocateBadTrySelectItem = false;
            bool foundLocateCleanEndSelect = false;
            bool foundNativePanelSetHiddenInHub = false;
            bool foundTileSetDescriptionInRefreshHub = false;
            bool foundDebouncedHubSchedule = false;
            bool foundSyncHubRefreshInIfVisible = false;
            bool foundInPanelHoverEnter = false;
            bool foundInPanelHoverExit = false;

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

                        if (ins.OpCode == OpCodes.Stfld &&
                            (opStr.Contains("GameItem::mayItemTargetItemFunc")
                             || opStr.Contains("GameItem::canItemTargetItemFunc")
                             || opStr.Contains("GameItem::onItemTargetItemFunc")))
                        {
                            badTargetWrites.Add(t.Name + "." + m.Name + " -> " + opStr);
                        }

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

                        if (m.Name == "AttachDirectUseSupplyContainer" && ins.OpCode == OpCodes.Ldstr && opStr == "CAN_USE_ON_NON_OWNED_TAG")
                        {
                            foundNonOwnedTagOnTestKit = true;
                        }

                        if ((m.Name.Contains("AttachGeneralContainerVividTint") || t.FullName.Contains("ModEntry"))
                            && opStr.Contains("WaterHelper::GetCurrentCapacityML"))
                        {
                            // Verify it's inside a sprite-modifier delegate (calls MapCapacity in same method)
                            for (int k = 0; k < insList.Count; k++)
                            {
                                if (insList[k].Operand != null && insList[k].Operand.ToString().Contains("SpriteHelper::MapCapacity"))
                                {
                                    foundSub1MlGuard = true;
                                    break;
                                }
                            }
                        }

                        if (m.Name == "TransferBottleToTank" && opStr.Contains("WaterFeatureHelper::GetWaterIndex"))
                        {
                            foundTransferTierGuard = true;
                        }

                        if (m.Name == ".cctor" && ins.OpCode == OpCodes.Stsfld && opStr.Contains("ModEntry::TIER_COLORS"))
                        {
                            foundTierColorsArray = true;
                        }

                        if (m.Name == "ShipMachineToTanks"
                            && (ins.OpCode == OpCodes.Call)
                            && opStr.Contains("ModEntry::TransferBottleToTank")
                            && i > 0 && insList[i - 1].OpCode == OpCodes.Ldc_I4_0)
                        {
                            foundDeferredRefillFalse = true;
                        }

                        if (t.Name == "Patch_PlayerStore_StartNewGame" && opStr.Contains("ModEntry::ClearRuntimeCaches"))
                        {
                            foundStartNewGamePatch = true;
                        }

                        if (m.Name == "EnsureItemDurabilityFeatureSynced" && opStr.Contains("DurabilityHelper::FeatureDurability"))
                        {
                            foundDurabilityFeatureRepair = true;
                        }

                        if (m.Name == "EncodeSingleItemSafely" && opStr.Contains("RemoveRange"))
                        {
                            foundSavedFeatureListCleanup = true;
                        }

                        if (m.Name == "PurifyAllOwnedContainers")
                        {
                            foundLegacyGlobalPurifyMethod = true;
                        }

                        if (t.Name == "Patch_WaterFeatureHelper_PourInto")
                        {
                            foundPourIntoUvPatch = true;
                        }

                        if (t.Name == "Patch_WaterFeatureHelper_OnLiquidChanged" && opStr.Contains("ModEntry::TryPurifyItem"))
                        {
                            foundOnLiquidChangedUvCall = true;
                        }

                        if (t.Name == "Patch_PlayerStore_BuyItem" && opStr.Contains("ModEntry::TryPurifyItem"))
                        {
                            foundBuyItemUvCall = true;
                        }

                        if (m.Name == "TryPurifyItem" && opStr.Contains("ModEntry::IsContainerExcludedFromWaterAutomation"))
                        {
                            foundTryPurifyChemGuard = true;
                        }

                        if (t.Name == "Patch_ItemMouseDoubleClickHandler_DoubleClickAction" && opStr.Contains("ModEntry::AttachWaterContainerConfigWindow"))
                        {
                            foundDoubleClickBottleAttachPatch = true;
                        }

                        if (t.Name == "Patch_WaterFeatureHelper_OnLiquidContainerPourOutOf" && opStr.Contains("ModEntry::TryRefillContainerFromFaucet"))
                        {
                            foundPourOutOfRefillPatch = true;
                        }

                        if (t.Name == "Patch_MachineRAS_CreateRAS" && opStr.Contains("ModEntry::ConfigureRasMachine"))
                        {
                            foundRasCreatePatch = true;
                        }

                        if (t.Name == "Patch_PlayerStore_HandleJanitorial" && opStr.Contains("ModEntry::TryStageNightlyDepletedWaterFilterBarter"))
                        {
                            foundJanitorialBarterPatch = true;
                        }

                        if (t.Name == "Patch_WaterHelper_TransferLiquid" && opStr.Contains("ModEntry::ApplyPitcherMultiPassFiltration"))
                        {
                            foundPitcherMultiPassHook = true;
                        }

                        if (t.Name == "Patch_SaveManager_EncodeNode" && opStr.Contains("ModEntry::NormalizePitcherSaveNodeOnEncode"))
                        {
                            foundPitcherSaveEncodeNormalizePatch = true;
                        }

                        if (t.Name == "Patch_SaveManager_DecodeNodes" && opStr.Contains("ModEntry::HealLegacyPitcherSaveNodes"))
                        {
                            foundPitcherSaveDecodeHealPatch = true;
                        }

                        if (t.Name == "Patch_AmenitiesItemDirectory_WaterPitcher" && opStr.Contains("ModEntry::HookWaterPitcherSlotOnCreate"))
                        {
                            foundPitcherCreateHookPatch = true;
                        }

                        if (m.Name == "OnWaterAdded" && opStr.Contains("ModEntry::ApplyPitcherMultiPassFiltration"))
                        {
                            foundOnWaterAddedPitcherMultiPass = true;
                        }

                        if (m.Name == "TryStageNightlyDepletedWaterFilterBarter" && opStr.Contains("ModEntry::MaintainFaucetFilters"))
                        {
                            foundBarterPreSweep = true;
                        }

                        if (m.Name == "TryCollectNightlyBarteredWaterFilter" && opStr.Contains("ModEntry::MoveItemToPlayerInventoryOrCounter"))
                        {
                            foundBarterFullGridFallback = true;
                        }

                        if (m.Name == "TryPurifyItem" && opStr.Contains("ModEntry::MaintainLocalFaucetFiltersOnDispense"))
                        {
                            foundFastLocalDispenseFilterCheck = true;
                        }

                        if (m.Name == "TryPurifyItem" && opStr.Contains("ModEntry::MaintainFaucetFilters"))
                        {
                            foundSlowFullSweepInTryPurify = true;
                        }

                        if (m.Name == "LocateContainerInStore" && opStr.Contains("ItemSelectHandler::TrySelectItem"))
                        {
                            foundLocateBadTrySelectItem = true;
                        }

                        if (m.Name == "LocateContainerInStore" && opStr.Contains("ItemSelectHandler::EndSelect"))
                        {
                            foundLocateCleanEndSelect = true;
                        }

                        if (m.Name == "RefreshContainerHubUI" && opStr.Contains("MachineryPanel::SetHidden"))
                        {
                            foundNativePanelSetHiddenInHub = true;
                        }

                        if (m.Name == "RefreshContainerHubUI" && opStr.Contains("MachineryButton::SetDescription"))
                        {
                            foundTileSetDescriptionInRefreshHub = true;
                        }

                        if (m.Name == "RefreshContainerHubIfVisible" && opStr.Contains("WaterMaintenanceHost::ScheduleContainerHubRefresh"))
                        {
                            foundDebouncedHubSchedule = true;
                        }

                        if (m.Name == "RefreshContainerHubIfVisible" && opStr.Contains("ModEntry::RefreshContainerHubUI"))
                        {
                            foundSyncHubRefreshInIfVisible = true;
                        }

                        if (m.Name == "WireContainerTilePointerEvents" && opStr.Contains("MultiEventHandler::mouseEnterFunc"))
                        {
                            foundInPanelHoverEnter = true;
                        }

                        if (m.Name == "WireContainerTilePointerEvents" && opStr.Contains("MultiEventHandler::mouseExitFunc"))
                        {
                            foundInPanelHoverExit = true;
                        }
                    }
                }
            }

            AssertTrue("IL: Zero writes to mayItemTargetItemFunc/can/on (module_bay_expansion_kit safe)",
                badTargetWrites.Count == 0, string.Join("; ", badTargetWrites.ToArray()));
            AssertTrue("IL: Zero Texture2D.Apply(..., true) (UI raycast readable)",
                badTextureApplies.Count == 0, string.Join("; ", badTextureApplies.ToArray()));
            AssertTrue("IL: Zero StartCoroutine/Invoke on MonoBehaviour (2026/12/10 threads safe)",
                foreignCoroutines.Count == 0, string.Join("; ", foreignCoroutines.ToArray()));
            AssertTrue("IL: water_test_container enables CAN_USE_ON_NON_OWNED_TAG",
                foundNonOwnedTagOnTestKit, "Missing CAN_USE_ON_NON_OWNED_TAG in AttachDirectUseSupplyContainer");
            AssertTrue("IL: AttachGeneralContainerVividTint guards sub-1ml via GetCurrentCapacityML",
                foundSub1MlGuard, "Missing GetCurrentCapacityML guard in AttachGeneralContainerVividTint");
            AssertTrue("IL: TransferBottleToTank re-validates bottle tier via GetWaterIndex",
                foundTransferTierGuard, "Missing GetWaterIndex guard in TransferBottleToTank");
            AssertTrue("IL: ShipMachineToTanks calls TransferBottleToTank with allowRefill=false",
                foundDeferredRefillFalse, "ShipMachineToTanks must pass allowRefill=false inside multi-tank loop");
            AssertTrue("IL: ModEntry.TIER_COLORS static palette initialized",
                foundTierColorsArray, "Missing TIER_COLORS initialization in ModEntry..cctor");
            AssertTrue("IL: Patch_PlayerStore_StartNewGame clears runtime caches on New Game",
                foundStartNewGamePatch, "Missing Patch_PlayerStore_StartNewGame -> ClearRuntimeCaches");
            AssertTrue("IL: EnsureItemDurabilityFeatureSynced repairs missing DURABILITY_TAG ItemFeature",
                foundDurabilityFeatureRepair, "Missing EnsureItemDurabilityFeatureSynced -> DurabilityHelper.FeatureDurability");
            AssertTrue("IL: EncodeSingleItemSafely cleans up temporary savedItemFeatureList entries",
                foundSavedFeatureListCleanup, "Missing EncodeSingleItemSafely -> savedItemFeatureList.RemoveRange");
            AssertTrue("IL: Removed legacy global PurifyAllOwnedContainers sweep (catalytic_culture safe)",
                !foundLegacyGlobalPurifyMethod, "PurifyAllOwnedContainers still exists in compiled IL");
            AssertTrue("IL: Removed Patch_WaterFeatureHelper_PourInto global UV hook",
                !foundPourIntoUvPatch, "Patch_WaterFeatureHelper_PourInto still exists in compiled IL");
            AssertTrue("IL: Patch_WaterFeatureHelper_OnLiquidChanged never triggers background UV",
                !foundOnLiquidChangedUvCall, "Patch_WaterFeatureHelper_OnLiquidChanged still calls TryPurifyItem");
            AssertTrue("IL: Patch_PlayerStore_BuyItem never triggers background UV on bought containers",
                !foundBuyItemUvCall, "Patch_PlayerStore_BuyItem still calls TryPurifyItem");
            AssertTrue("IL: TryPurifyItem enforces IsContainerExcludedFromWaterAutomation guard",
                foundTryPurifyChemGuard, "Missing IsContainerExcludedFromWaterAutomation guard in TryPurifyItem");
            AssertTrue("IL: Patch_ItemMouseDoubleClickHandler_DoubleClickAction attaches bottle config window before contentWindow null check",
                foundDoubleClickBottleAttachPatch, "Missing AttachWaterContainerConfigWindow in Patch_ItemMouseDoubleClickHandler_DoubleClickAction");
            AssertTrue("IL: Patch_WaterFeatureHelper_OnLiquidContainerPourOutOf triggers faucet auto-refill on pour/consume depletion",
                foundPourOutOfRefillPatch, "Missing TryRefillContainerFromFaucet in Patch_WaterFeatureHelper_OnLiquidContainerPourOutOf");
            AssertTrue("IL: Patch_MachineRAS_CreateRAS hooks ConfigureRasMachine for Aquaculture filter management",
                foundRasCreatePatch, "Missing ConfigureRasMachine in Patch_MachineRAS_CreateRAS");
            AssertTrue("IL: Patch_PlayerStore_HandleJanitorial stages exact nightly 3-for-1 FilterBarter",
                foundJanitorialBarterPatch, "Missing TryStageNightlyDepletedWaterFilterBarter in Patch_PlayerStore_HandleJanitorial");
            AssertTrue("IL: Patch_WaterHelper_TransferLiquid triggers pitcher multi-pass filtration",
                foundPitcherMultiPassHook, "Missing ApplyPitcherMultiPassFiltration in Patch_WaterHelper_TransferLiquid");
            AssertTrue("IL: Patch_SaveManager_EncodeNode normalizes wrapped water_pitcher Inv ID 2 -> 1 on save (vanilla .es3 format)",
                foundPitcherSaveEncodeNormalizePatch, "Missing NormalizePitcherSaveNodeOnEncode in Patch_SaveManager_EncodeNode");
            AssertTrue("IL: Patch_SaveManager_DecodeNodes rescues legacy v0.9.14 water_pitcher Inv ID 2 -> 1 on load",
                foundPitcherSaveDecodeHealPatch, "Missing HealLegacyPitcherSaveNodes in Patch_SaveManager_DecodeNodes");
            AssertTrue("IL: Patch_AmenitiesItemDirectory_WaterPitcher hooks pitcher filter slot on item creation",
                foundPitcherCreateHookPatch, "Missing HookWaterPitcherSlotOnCreate in Patch_AmenitiesItemDirectory_WaterPitcher");
            AssertTrue("IL: OnWaterAdded runs ApplyPitcherMultiPassFiltration when filling a water_pitcher from faucet",
                foundOnWaterAddedPitcherMultiPass, "Missing ApplyPitcherMultiPassFiltration in OnWaterAdded");
            AssertTrue("IL: TryStageNightlyDepletedWaterFilterBarter sweeps daytime depleted filters before counting",
                foundBarterPreSweep, "Missing MaintainFaucetFilters pre-sweep in TryStageNightlyDepletedWaterFilterBarter");
            AssertTrue("IL: TryCollectNightlyBarteredWaterFilter falls back to player bag/counter if Good Filter Grid is full",
                foundBarterFullGridFallback, "Missing MoveItemToPlayerInventoryOrCounter fallback in TryCollectNightlyBarteredWaterFilter");
            AssertTrue("IL: TryPurifyItem uses O(K) MaintainLocalFaucetFiltersOnDispense (zero FindAllItem lag during tank refill)",
                foundFastLocalDispenseFilterCheck && !foundSlowFullSweepInTryPurify,
                "TryPurifyItem must call MaintainLocalFaucetFiltersOnDispense and never call full-shop MaintainFaucetFilters");
            AssertTrue("IL: LocateContainerInStore calls EndSelect and never TrySelectItem (prevents highlighting all shop water containers)",
                foundLocateCleanEndSelect && !foundLocateBadTrySelectItem,
                "LocateContainerInStore must call ItemSelectHandler.EndSelect and never TrySelectItem");
            AssertTrue("IL: RefreshContainerHubUI uses native MachineryPanel.SetHidden (eliminates transparent hole & floating divider)",
                foundNativePanelSetHiddenInHub,
                "Missing MachineryPanel.SetHidden in RefreshContainerHubUI");
            AssertTrue("IL: RefreshContainerHubUI never sets floating SetDescription tooltips on 5x4 grid tiles (zero 60Hz OverlayHandler storm)",
                !foundTileSetDescriptionInRefreshHub,
                "RefreshContainerHubUI still calls MachineryButton.SetDescription");
            AssertTrue("IL: RefreshContainerHubIfVisible debounces via ScheduleContainerHubRefresh (coalesces 20-tank 1s OnLiquidChanged burst)",
                foundDebouncedHubSchedule && !foundSyncHubRefreshInIfVisible,
                "RefreshContainerHubIfVisible must call ScheduleContainerHubRefresh and never synchronously call RefreshContainerHubUI");
            AssertTrue("IL: WireContainerTilePointerEvents wires mouseEnterFunc & mouseExitFunc for 0ms in-panel hover preview",
                foundInPanelHoverEnter && foundInPanelHoverExit,
                "Missing mouseEnterFunc/mouseExitFunc wiring in WireContainerTilePointerEvents");

            // 2. Harmony Patch Target & Parameter Name Audit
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
                        if (pName.StartsWith("__")) continue; // __instance, __result, __state, ___field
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

            // 3. Verify Transfer-All guard Prefixes declare [HarmonyPriority(Priority.First)]
            //    so they run BEFORE storage mods (e.g. AllInOneStorageSystem) that return false in Prefix
            string[] priorityFirstPatches = new string[]
            {
                "Patch_EmporiumEntry_TransferOwnedItemBackToInv",
                "Patch_EmporiumEntry_TransferOwnedItemFrontToInv",
                "Patch_GraphUtils_TryAcceptAll",
                "Patch_GraphUtils_TryAcceptAllMid",
                "Patch_GraphUtils_TryAccept"
            };
            List<string> missingPriority = new List<string>();
            for (int i = 0; i < priorityFirstPatches.Length; i++)
            {
                string typeName = "AllInOneWaterSystem." + priorityFirstPatches[i];
                TypeDefinition pt = modAsm.MainModule.GetType(typeName);
                bool hasFirst = false;
                if (pt != null)
                {
                    for (int mIdx = 0; mIdx < pt.Methods.Count; mIdx++)
                    {
                        MethodDefinition pm = pt.Methods[mIdx];
                        if (pm.Name != "Prefix") continue;
                        for (int a = 0; a < pm.CustomAttributes.Count; a++)
                        {
                            CustomAttribute ca = pm.CustomAttributes[a];
                            if (ca.AttributeType.Name == "HarmonyPriority"
                                && ca.ConstructorArguments.Count == 1
                                && Convert.ToInt32(ca.ConstructorArguments[0].Value) == Priority.First)
                            {
                                hasFirst = true;
                                break;
                            }
                        }
                    }
                }
                if (!hasFirst) missingPriority.Add(priorityFirstPatches[i]);
            }
            AssertTrue("IL: Transfer-All guard Prefixes use [HarmonyPriority(Priority.First)] (AllInOneStorageSystem safe)",
                missingPriority.Count == 0,
                "Missing Priority.First on: " + string.Join(", ", missingPriority.ToArray()));
        }
    }
}
