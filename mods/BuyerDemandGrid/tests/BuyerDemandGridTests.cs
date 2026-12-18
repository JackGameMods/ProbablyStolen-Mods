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

            // ------------------------------------------------------------------
            // T13: Bug Fix — Market filter must read StoreEventManager.GetActiveEventsForPricing()
            // ------------------------------------------------------------------
            Assert(
                _srcText.Contains("GetActiveEventsForPricing()")
                && _srcText.Contains("ev.negociationDatas")
                && !_srcText.Contains("f.GetValueStage() == ItemFeature.ValueStage.Market"),
                "T13_MarketFilterReadsActiveStoreEvents",
                "Off-counter market event filter must read StoreEventManager.GetActiveEventsForPricing() instead of non-event ValueStage.Market features."
            );

            // ------------------------------------------------------------------
            // T14: Bug Fix — Off-counter pricing maps perfumeInfluence enum, omits buyPriceModifier, tracks Bargain & perks
            // ------------------------------------------------------------------
            Assert(
                _srcText.Contains("NeuroActivePerfumeSelling()")
                && _srcText.Contains("PheromonePerfumeSelling()")
                && _srcText.Contains("Pourboire()")
                && _srcText.Contains("AddictionSellPenalty()")
                && _srcText.Contains("AwfulNegotiatorSellPenalty()")
                && _srcText.Contains("ApplyOwnedItemFeature")
                && _srcText.Contains("IsCurrentClientAcceptMarkup()")
                && !_srcText.Contains("extraPct += client.buyPriceModifier")
                && !_srcText.Contains("extraPct += client.perfumeInfluence"),
                "T14_ExactOffCounterPricingAndBargainTracking",
                "EstimateSellPrice must map perfumeInfluence (1/2) to vanilla ItemFeatures, omit buyPriceModifier, and include Bargain & counter perks."
            );

            // ------------------------------------------------------------------
            // T15: Bug Fix — ToggleHotkey works even when no buyer is at counter
            // ------------------------------------------------------------------
            int hotkeyIdx = _srcText.IndexOf("Input.GetKeyDown(toggleKey)", StringComparison.Ordinal);
            int showRootReturnIdx = _srcText.IndexOf("if (!showRoot)", StringComparison.Ordinal);
            Assert(
                hotkeyIdx > 0 && showRootReturnIdx > 0 && hotkeyIdx < showRootReturnIdx,
                "T15_ToggleHotkeyRunsBeforeNoBuyerEarlyReturn",
                "ToggleHotkey check must execute before `if (!showRoot) return;` so F6 can open the panel when no buyer is present."
            );

            // ------------------------------------------------------------------
            // T16: Bug Fix — Scene visibility guard & pinned/sales-jug protection on Cancel
            // ------------------------------------------------------------------
            Assert(
                _srcText.Contains("EvaluateSceneVisibility(")
                && _srcText.Contains("isShootingMode")
                && _srcText.Contains("jgm_sales_jug")
                && _srcText.Contains("if (ItemPinHelper.IsPinned(item)) return false;"),
                "T16_SceneVisibilityAndCounterProtection",
                "Must gate panel on scene visibility (shooting/magnifying/outside/closed) and exclude vanilla-pinned items & jgm_sales_jug from counter buy/return."
            );

            // ------------------------------------------------------------------
            // T17: Bug Fix — Frame-scoped marquee click suppression, OnDisable cleanup & TryAcceptAll partial-transfer refresh
            // ------------------------------------------------------------------
            Assert(
                _srcText.Contains("_suppressSlotClickFrame == Time.frameCount")
                && !_srcText.Contains("_suppressNextSlotClick")
                && _srcText.Contains("private void OnDisable()")
                && _srcText.Contains("if (__state > 0 && __result < __state)"),
                "T17_MarqueeCleanupAndPartialTransferRefresh",
                "Marquee click suppression must be frame-scoped, GridMarqueeSelector must clean up on OnDisable, and TryAcceptAll must refresh on partial transfers."
            );

            // ------------------------------------------------------------------
            // T18: UI/UX — Dedicated budget bar + progress bar, scrollbar, hover feedback, clamp & source-separated grouping
            // ------------------------------------------------------------------
            Assert(
                _srcText.Contains("BudgetProgressFill")
                && _srcText.Contains("GridScrollbar")
                && _srcText.Contains("ClampPanelToParent()")
                && _srcText.Contains("UpdateAdaptiveHeight(")
                && _srcText.Contains("MarketBadgeText")
                && _srcText.Contains("RefreshVisualState()")
                && _srcText.Contains("+ \"|\" + (it.SourceLabel ?? \"\")"),
                "T18_UiLayoutErgonomicsAndSourceGrouping",
                "Must include dedicated budget progress bar, grid scrollbar, screen clamping, adaptive height, market badge, hover highlight, and source-separated grouping."
            );

            // ------------------------------------------------------------------
            // T19: Bug Fix — Main-menu NullReferenceException spam via lazy PlayerStore.Instance
            // ------------------------------------------------------------------
            int updateIdx = _srcText.IndexOf("private void Update()", StringComparison.Ordinal);
            int guardIdx = (updateIdx > 0) ? _srcText.IndexOf("rh.tempRoot == null", updateIdx, StringComparison.Ordinal) : -1;
            int storeIdx = (updateIdx > 0) ? _srcText.IndexOf("PlayerStore store = PlayerStore.Instance;", updateIdx, StringComparison.Ordinal) : -1;
            Assert(
                updateIdx > 0 && guardIdx > updateIdx && storeIdx > guardIdx,
                "T19_MainMenuGuardBeforePlayerStoreInstance",
                "Update() must guard EmporiumEntry.Instance and RenderHandler.current/tempRoot BEFORE accessing lazy PlayerStore.Instance to prevent main-menu NRE spam."
            );

            // ------------------------------------------------------------------
            // T20: Bug Fix — Fridge Chill/Freeze Zones & MachineryPanel.role detection
            // (MachineHelper.IsModuleBay false-positived on Fridge Chill Zone at index 1!)
            // ------------------------------------------------------------------
            MethodInfo isExcludedRole = _controllerType.GetMethod("IsExcludedMachineryPanelRole", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            bool rolesOk = isExcludedRole != null
                && !(bool)isExcludedRole.Invoke(null, new object[] { "chill" })
                && !(bool)isExcludedRole.Invoke(null, new object[] { "freeze" })
                && !(bool)isExcludedRole.Invoke(null, new object[] { "wine" })
                && !(bool)isExcludedRole.Invoke(null, new object[] { "output" })
                && !(bool)isExcludedRole.Invoke(null, new object[] { "storage" })
                && !(bool)isExcludedRole.Invoke(null, new object[] { "distillate" })
                && !(bool)isExcludedRole.Invoke(null, new object[] { "butcher" })
                && (bool)isExcludedRole.Invoke(null, new object[] { "module" })
                && (bool)isExcludedRole.Invoke(null, new object[] { "modules" })
                && (bool)isExcludedRole.Invoke(null, new object[] { "power" })
                && (bool)isExcludedRole.Invoke(null, new object[] { "input" })
                && (bool)isExcludedRole.Invoke(null, new object[] { "ingredients" })
                && (bool)isExcludedRole.Invoke(null, new object[] { "seed" })
                && (bool)isExcludedRole.Invoke(null, new object[] { "filters" })
                && (bool)isExcludedRole.Invoke(null, new object[] { "bottles" })
                && (bool)isExcludedRole.Invoke(null, new object[] { "yeast" })
                && (bool)isExcludedRole.Invoke(null, new object[] { "batteries" });
            Assert(
                rolesOk && _srcText.Contains("TryGetMachineryPanelRole("),
                "T20_FridgeChillAndFreezeZonesNotExcludedAsModuleBay",
                "MachineryPanel.role must allow 'chill', 'freeze', 'wine', 'output', 'storage' while excluding 'module', 'input', 'ingredients', etc."
            );

            // ------------------------------------------------------------------
            // T21: Bug Fix — Beer Case ('beerCase') retail package ID & Fridge/Machine outer container guard
            // ------------------------------------------------------------------
            Assert(
                _srcText.Contains("\"beerCase\"")
                && _srcText.Contains("\"PRE_CONTAINER_TAG\"")
                && _srcText.Contains("\"STORABLE_PACKAGE_TAG\"")
                && _srcText.Contains("!IsMachineContainer(directContainer)")
                && _srcText.Contains("\"FRIDGE_TAG\"")
                && _srcText.Contains("\"mini_storage\"")
                && _srcText.Contains("\"multi_storage\""),
                "T21_BeerCaseIdAndMachineOuterContainerGuard",
                "Must recognize vanilla camelCase 'beerCase' / PRE_CONTAINER_TAG and never hide items inside Machines (Fridge, Wine Rack) or modded Storage Bays."
            );

            // ------------------------------------------------------------------
            // T22: Bug Fix — Protect occupied Machines/Bays from sale & propagate client market mods to Beer Case children
            // ------------------------------------------------------------------
            Assert(
                _srcText.Contains("HasAnyChildItems(item)")
                && _srcText.Contains("item.FindAllChildItems()")
                && _srcText.Contains("val += (cWith - cBase);"),
                "T22_ProtectOccupiedMachinesAndExactContainerChildPricing",
                "Occupied machines/storage bays must not be offered for sale, and off-counter containers (e.g. Beer Case) must propagate clientExtraMarketPct to child items."
            );

            // ------------------------------------------------------------------
            // T23: Bug Fix — Live trashcan.contentWindow.child resolution (vs clobbered trashcanInvElement)
            //      & permanent trash-resident smuggler_bay_mod stash exemption
            // ------------------------------------------------------------------
            MethodInfo isPermStashId = _controllerType.GetMethod("IsPermanentTrashStashId", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            MethodInfo isPermStash = _controllerType.GetMethod("IsPermanentTrashStashContainer", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            MethodInfo getLiveTrash = _controllerType.GetMethod("GetLiveTrashcanGrid", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            MethodInfo isInvTrash = _controllerType.GetMethod("IsInventoryInsideDiscardedTrash", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            bool trashMethodsOk = isPermStashId != null
                && isPermStash != null
                && getLiveTrash != null
                && isInvTrash != null
                && (bool)isPermStashId.Invoke(null, new object[] { "smuggler_bay_mod" })
                && !(bool)isPermStashId.Invoke(null, new object[] { "smuggler_bay" })
                && !(bool)isPermStashId.Invoke(null, new object[] { "storage_bay" })
                && !(bool)isPermStashId.Invoke(null, new object[] { null });
            Assert(
                trashMethodsOk
                && _srcText.Contains("entry.trashcan.contentWindow.child")
                && _srcText.Contains("entry.trashcanInvElement = liveGrid")
                && _srcText.Contains("IsPermanentTrashStashContainer(gi)")
                && _srcText.Contains("IsPermanentTrashStashContainer(item)")
                && _srcText.Contains("!IsInventoryInsideDiscardedTrash(target, entry)")
                && !_srcText.Contains("GraphUtils.FindParentEquals(item, entry.trashcanInvElement)"),
                "T23_LiveTrashcanResolutionAndSmugglerBayModStashExemption",
                "Must resolve live trashcan.contentWindow.child (healing clobbered trashcanInvElement) while exempting merchandise inside permanent trash-resident smuggler_bay_mod."
            );

            // ------------------------------------------------------------------
            // T24: UX / Multi-Tab Bay — Right-clicking an item auto-selects its MachineryTabs tab
            // ------------------------------------------------------------------
            MethodInfo selectTab = _controllerType.GetMethod("SelectContainerTabForItem", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            Assert(
                selectTab != null
                && _srcText.Contains("SelectContainerTabForItem(container, item);")
                && _srcText.Contains("tabs.Select(t, false);"),
                "T24_RightClickOpenContainerAutoSelectsMatchingTab",
                "OpenItemContainerWindow must auto-select the exact MachineryTabs page holding the right-clicked item."
            );

            // ------------------------------------------------------------------
            // T25: UX Default — IncludeSmuggler defaults to true (risk is already gated by IncludeStolen / IncludeContraband)
            // ------------------------------------------------------------------
            Type modEntryType = _controllerType.Assembly.GetType("BuyerDemandGrid.ModEntry");
            PropertyInfo incSmugProp = (modEntryType != null) ? modEntryType.GetProperty("IncludeSmuggler", BindingFlags.Public | BindingFlags.Static) : null;
            Assert(
                incSmugProp != null
                && (bool)incSmugProp.GetValue(null, null)
                && _srcText.Contains("cfg.Define(\"include_smuggler\", true,"),
                "T25_IncludeSmugglerDefaultsToTrue",
                "IncludeSmuggler must default to true so clean merchandise stored inside high-capacity Smuggler Bays is visible out of the box."
            );

            Console.WriteLine(string.Format("\nSummary: {0} passed, {1} failed.", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }
    }
}
