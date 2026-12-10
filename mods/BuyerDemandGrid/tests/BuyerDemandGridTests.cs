using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;

namespace BuyerDemandGridTests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;
        private static string _srcText;
        private static Assembly _modAsm;
        private static Type _controllerType;
        private static Type _infoType;

        private static void Assert(bool condition, string name, string detail)
        {
            if (condition)
            {
                _passed++;
                Console.WriteLine("  [PASS] " + name);
            }
            else
            {
                _failed++;
                Console.WriteLine("  [FAIL] " + name + " -- " + detail);
            }
        }

        private static object MakeDemandInfo(long price, bool isStolen, bool isContraband, bool hasFakeLabel)
        {
            object obj = Activator.CreateInstance(_infoType);
            _infoType.GetField("EstimatedPrice").SetValue(obj, price);
            _infoType.GetField("IsStolen").SetValue(obj, isStolen);
            _infoType.GetField("IsContraband").SetValue(obj, isContraband);
            _infoType.GetField("HasFakeLabel").SetValue(obj, hasFakeLabel);
            return obj;
        }

        private static List<object> RunKnapsack(object[] items, long capacity)
        {
            Type listType = typeof(List<>).MakeGenericType(_infoType);
            object pool = Activator.CreateInstance(listType);
            MethodInfo addMethod = listType.GetMethod("Add");
            for (int i = 0; i < items.Length; i++) addMethod.Invoke(pool, new object[] { items[i] });

            MethodInfo solve = _controllerType.GetMethod("SolveKnapsackPlan", BindingFlags.NonPublic | BindingFlags.Static);
            object resultObj = solve.Invoke(null, new object[] { pool, capacity });

            List<object> res = new List<object>();
            System.Collections.IEnumerable en = resultObj as System.Collections.IEnumerable;
            if (en != null)
            {
                foreach (object x in en) res.Add(x);
            }
            return res;
        }

        private static long SumPrices(List<object> list)
        {
            long sum = 0;
            FieldInfo fp = _infoType.GetField("EstimatedPrice");
            for (int i = 0; i < list.Count; i++) sum += (long)fp.GetValue(list[i]);
            return sum;
        }

        public static int Main(string[] args)
        {
            if (args.Length < 3)
            {
                Console.WriteLine("Usage: BuyerDemandGridTests.exe <ModDll> <SourceCs> <ManagedDir>");
                return 2;
            }

            string modDll = args[0];
            string sourceCs = args[1];
            string managedDir = args[2];

            AppDomain.CurrentDomain.AssemblyResolve += delegate (object sender, ResolveEventArgs e)
            {
                string name = new AssemblyName(e.Name).Name + ".dll";
                string p = Path.Combine(managedDir, name);
                if (File.Exists(p)) return Assembly.LoadFrom(p);
                return null;
            };

            _srcText = File.ReadAllText(sourceCs);
            _modAsm = Assembly.LoadFrom(modDll);
            _controllerType = _modAsm.GetType("BuyerDemandGrid.BuyerDemandGridController", true);
            _infoType = _modAsm.GetType("BuyerDemandGrid.DemandItemInfo", true);

            Console.WriteLine("Running BuyerDemandGrid Regression & Unit Tests...");

            // ------------------------------------------------------------------
            // T01: Bug Fix — RichTextBuilder.Build(0) truncated tooltips to 0 chars
            // ------------------------------------------------------------------
            Assert(
                !_srcText.Contains(".Build(0)") && _srcText.Contains(".Build(-1)"),
                "T01_TooltipUsesBuildMinusOne",
                "RichTextBuilder.Build(0) truncates tooltip to empty string; must use Build(-1)."
            );

            // ------------------------------------------------------------------
            // T02: Bug Fix — Counter total must exclude non-buyable counter items
            // ------------------------------------------------------------------
            Assert(
                _srcText.Contains("GetMultiSellValue()") && _srcText.Contains("IsItemCountedForBuyer"),
                "T02_CounterTotalExcludesNonBuyables",
                "GetCounterTotalValue must use NegociationUIManager.GetMultiSellValue() and filter by IsItemCountedForBuyer."
            );

            // ------------------------------------------------------------------
            // T03: Bug Fix — MachineHelper.IsModuleBay false-positive on Storage Bay Tab 2
            // ------------------------------------------------------------------
            MethodInfo isStorageBay = _controllerType.GetMethod("IsStorageBayContainer", BindingFlags.NonPublic | BindingFlags.Static);
            Assert(
                isStorageBay != null
                && _srcText.Contains("MachineryHelper.MACHINERY_TAG")
                && _srcText.Contains("!IsStorageBayContainer("),
                "T03_ModuleBayGuardProtectsStorageBayTab2",
                "MachineHelper.IsModuleBay(inv) checks GetBodyStorage(parent, 1) which false-positives on Storage Bay Tab 2; must guard with MACHINERY_TAG and !IsStorageBayContainer."
            );

            // ------------------------------------------------------------------
            // T04: Bug Fix — 0/1 Knapsack DP beats naive greedy (e.g., 60, 50, 50 for cap 100 -> 100)
            // ------------------------------------------------------------------
            List<object> knap1 = RunKnapsack(new object[]
            {
                MakeDemandInfo(60, false, false, false),
                MakeDemandInfo(50, false, false, false),
                MakeDemandInfo(50, false, false, false)
            }, 100);
            Assert(
                knap1.Count == 2 && SumPrices(knap1) == 100,
                "T04_KnapsackBeatsNaiveGreedy",
                "Expected 50+50=100 (2 items), got count=" + knap1.Count + " sum=" + SumPrices(knap1)
            );

            // ------------------------------------------------------------------
            // T05: Bug Fix — Knapsack prefers clean over stolen/contraband & safe fake over genuine
            // ------------------------------------------------------------------
            List<object> knapCleanVsStolen = RunKnapsack(new object[]
            {
                MakeDemandInfo(100, true, false, false),
                MakeDemandInfo(100, false, false, false)
            }, 100);
            bool pickedClean = knapCleanVsStolen.Count == 1 && !(bool)_infoType.GetField("IsStolen").GetValue(knapCleanVsStolen[0]);
            Assert(
                pickedClean,
                "T05a_KnapsackPrefersCleanOverStolenOnTie",
                "Expected clean 100-credit item to beat stolen 100-credit item on equal value."
            );

            List<object> knapFakeVsGenuine = RunKnapsack(new object[]
            {
                MakeDemandInfo(100, false, false, false),
                MakeDemandInfo(100, false, false, true)
            }, 100);
            bool pickedFake = knapFakeVsGenuine.Count == 1 && (bool)_infoType.GetField("HasFakeLabel").GetValue(knapFakeVsGenuine[0]);
            Assert(
                pickedFake,
                "T05b_KnapsackPrefersSafeFakeOverGenuineOnTie",
                "Expected unexposable fake-labeled item to beat genuine item of equal value."
            );

            // ------------------------------------------------------------------
            // T06: Bug Fix — Furnace inside Machine Bay right-click & source label BFS
            // ------------------------------------------------------------------
            Assert(
                _srcText.Contains("GraphNodeWindow") && _srcText.Contains(".parentItems") && _srcText.Contains("FindAncestorContainers"),
                "T06_AncestorBfsWalksGraphNodeWindow",
                "Container lookup must BFS through GraphNodeWindow.parentItems to reach Furnaces inside Machine Bays."
            );

            // ------------------------------------------------------------------
            // T07: Bug Fix — Genuine and fake-labeled items must NOT merge in the same slot
            // ------------------------------------------------------------------
            Assert(
                _srcText.Contains("GetLabelSignature") && _srcText.Contains("it.HasFakeLabel") && _srcText.Contains("it.WillBeExposed") && _srcText.Contains("it.LabelSignature"),
                "T07_GroupingSeparatesRealAndFakeLabels",
                "Virtual slot grouping key must include HasFakeLabel, WillBeExposed, and LabelSignature."
            );

            // ------------------------------------------------------------------
            // T08: Bug Fix — Tourist (+30% TouristTax) and perfumeInfluence in off-counter pricing
            // ------------------------------------------------------------------
            Assert(
                _srcText.Contains("ItemFeatureList.TouristTax()") && _srcText.Contains("client.perfumeInfluence"),
                "T08_OffCounterPriceIncludesTouristAndPerfume",
                "EstimateSellPrice must include TouristTax and perfumeInfluence."
            );

            // ------------------------------------------------------------------
            // T09: Bug Fix — Chemical rep-loss guard active WITHOUT sunk-cost BOUGHT_PRICE_TAG skip
            // ------------------------------------------------------------------
            Assert(
                _srcText.Contains("ChemicalFeedbackHelper.IsLethal")
                && _srcText.Contains("ChemicalProductHelper.WillAcceptNarcotic")
                && !_srcText.Contains("BOUGHT_PRICE_TAG"),
                "T09_ChemicalRepRiskGuardWithoutSunkCostFilter",
                "Must guard lethal/rep-loss chemicals and must NOT skip items based on BOUGHT_PRICE_TAG sunk cost."
            );

            // ------------------------------------------------------------------
            // T10: Compiler / Unity Safety — No GridShape CS0648, Texture2D stays readable
            // ------------------------------------------------------------------
            Assert(
                !_srcText.Contains("GridShape") && !_srcText.Contains(".Apply(false, true)"),
                "T10_CSharp5AndReadableTextureSafety",
                "Must avoid GridShape (CS0648 under C# 5 csc.exe) and never call Texture2D.Apply(false, true)."
            );

            // ------------------------------------------------------------------
            // T11: UI UX — Scale popover uses Apply button (no live-resizing Slider)
            // ------------------------------------------------------------------
            Assert(
                _srcText.Contains("ApplyScaleFromPopover") && !_srcText.Contains("BuildScaleSlider"),
                "T11_ScalePopoverRequiresExplicitApply",
                "Window scaling must use numeric popover with Apply button rather than live-resizing slider."
            );

            // ------------------------------------------------------------------
            // T12: Bug Fix — Pin star shows on stolen/contraband & desk perfumes protected by default
            // ------------------------------------------------------------------
            Assert(
                _srcText.Contains("string star = group.IsPinned ?")
                && _srcText.Contains("pheromone_perfume")
                && _srcText.Contains("self_refilling_neuroactive_perfume")
                && _srcText.Contains("neuroactive_perfume"),
                "T12_PinnedStarAndProtectedPerfumes",
                "Pinned star badge must render on stolen/contraband cells and functional perfumes must be protected by default."
            );

            Console.WriteLine(string.Format("\nSummary: {0} passed, {1} failed.", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }
    }
}
