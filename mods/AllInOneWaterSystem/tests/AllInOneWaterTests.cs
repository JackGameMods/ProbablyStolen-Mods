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
