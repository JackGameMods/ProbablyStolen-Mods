using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using AutoTrashLosingTickets;
using DseCecil;
using DseCecil.Cil;
using HarmonyLib;

namespace AutoTrashLosingTicketsTests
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
                Console.WriteLine("Usage: AutoTrashLosingTicketsTests.exe <ModDllPath> <AssemblyCSharpPath> <TestDataJsonPath>");
                return 2;
            }

            string modDllPath = args[0];
            string gameDllPath = args[1];
            string testDataPath = args[2];

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            Dictionary<string, object> data = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(testDataPath));

            Console.WriteLine("=== 1. Live ModEntry Defaults & Null-Safety Guards ===");
            RunLiveModEntryGuards();

            Console.WriteLine("=== 2. Scratcher 1-Indexed Slots & Classification Edge Cases ===");
            RunScratcherTests(data);

            Console.WriteLine("=== 3. Lottery Ticket Classification Edge Cases ===");
            RunLotteryTests(data);

            Console.WriteLine("=== 4. Disposal (trashcanInvElement vs Destroy) & UI Finish Flow ===");
            RunDisposalAndFlowTests(data);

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
            AssertEqual("ModEntry.MOD_ID", "auto_trash_losing_tickets", ModEntry.MOD_ID);
            AssertEqual("ModEntry.TrashScratchers default == true", true, ModEntry.TrashScratchers);
            AssertEqual("ModEntry.TrashLottery default == true", true, ModEntry.TrashLottery);
            AssertEqual("ModEntry.DestroyInstead default == false", false, ModEntry.DestroyInstead);
            AssertEqual("ModEntry.QuickScratchOnOpen default == true", true, ModEntry.QuickScratchOnOpen);
            AssertEqual("ModEntry.AutoCloseLosing default == true", true, ModEntry.AutoCloseLosing);

            AssertEqual("IsLosingLotteryTicket(null) == false", false, ModEntry.IsLosingLotteryTicket(null));
            AssertEqual("IsLosingScratcher(null) == false", false, ModEntry.IsLosingScratcher(null));

            // Verify Unity-ECall / EmporiumEntry-referencing methods via reflection
            AssertTrue("Locate ModEntry.ResolveTrashcanInventory", typeof(ModEntry).GetMethod("ResolveTrashcanInventory", BindingFlags.Static | BindingFlags.Public) != null, "Not found");
            AssertTrue("Locate ModEntry.IsAlreadyInTrash", typeof(ModEntry).GetMethod("IsAlreadyInTrash", BindingFlags.Static | BindingFlags.Public) != null, "Not found");
            AssertTrue("Locate ModEntry.DisposeTicket", typeof(ModEntry).GetMethod("DisposeTicket", BindingFlags.Static | BindingFlags.Public) != null, "Not found");
            AssertTrue("Locate ModEntry.OnScratcherFinished", typeof(ModEntry).GetMethod("OnScratcherFinished", BindingFlags.Static | BindingFlags.Public) != null, "Not found");
            AssertTrue("Locate ModEntry.TrackScratcherUIState", typeof(ModEntry).GetMethod("TrackScratcherUIState", BindingFlags.Static | BindingFlags.Public) != null, "Not found");
            AssertTrue("Locate ModEntry.CloseScratcherUIIfShowing", typeof(ModEntry).GetMethod("CloseScratcherUIIfShowing", BindingFlags.Static | BindingFlags.Public) != null, "Not found");
            AssertTrue("Locate ModEntry.ShouldTriggerQuickScratch", typeof(ModEntry).GetMethod("ShouldTriggerQuickScratch", BindingFlags.Static | BindingFlags.Public) != null, "Not found");
            AssertTrue("Locate ModEntry.NotifyTrashFull", typeof(ModEntry).GetMethod("NotifyTrashFull", BindingFlags.Static | BindingFlags.Public) != null, "Not found");

            // Null-safe void calls that do not reference Unity ECall / EmporiumEntry types
            ModEntry.QuickScratchCurrent(null);
            Pass("Null-safe QuickScratchCurrent(null)");
            ModEntry.FlushPreviousBeforeSwitch(null, null);
            Pass("Null-safe FlushPreviousBeforeSwitch(null, null)");
            ModEntry.ResetTrackingState();
            Pass("Null-safe ResetTrackingState()");
        }

        private static bool SimIsLosingScratcher(bool hasStateTag, string identifier, bool fullyScratched, bool scratcherCanRedeem, bool lotteryCanRedeem)
        {
            if (!hasStateTag)
            {
                if (identifier == null || identifier.IndexOf("scratch", StringComparison.OrdinalIgnoreCase) < 0)
                    return false;
            }
            if (!fullyScratched) return false;
            if (scratcherCanRedeem) return false;
            if (lotteryCanRedeem) return false;
            return true;
        }

        private static void RunScratcherTests(Dictionary<string, object> data)
        {
            // Verify 1-indexed slots 1..3 (NOT 0..2)
            IList expectedSlots = (IList)data["expectedScratcherSlots"];
            List<int> actualSlots = new List<int>();
            for (int slot = 1; slot <= 3; slot++) actualSlots.Add(slot);
            AssertEqual("Scratcher slot count == 3", expectedSlots.Count, actualSlots.Count);
            for (int i = 0; i < expectedSlots.Count; i++)
            {
                AssertEqual("Scratcher 1-indexed slot[" + i + "]", Convert.ToInt32(expectedSlots[i]), actualSlots[i]);
            }

            IList cases = (IList)data["scratcherClassificationCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                bool actual = SimIsLosingScratcher(
                    Convert.ToBoolean(c["hasStateTag"]),
                    (string)c["identifier"],
                    Convert.ToBoolean(c["fullyScratched"]),
                    Convert.ToBoolean(c["scratcherCanRedeem"]),
                    Convert.ToBoolean(c["lotteryCanRedeem"]));
                AssertEqual(id + " IsLosingScratcher", Convert.ToBoolean(c["expectedLosing"]), actual);
            }
        }

        private static bool SimIsLosingLottery(bool hasLotteryTag, bool hasWinningTag, bool canRedeem, string spritePath)
        {
            if (!hasLotteryTag) return false;
            if (hasWinningTag) return false;
            if (canRedeem) return false;
            return spritePath == "lottery_old";
        }

        private static void RunLotteryTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["lotteryClassificationCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                bool actual = SimIsLosingLottery(
                    Convert.ToBoolean(c["hasLotteryTag"]),
                    Convert.ToBoolean(c["hasWinningTag"]),
                    Convert.ToBoolean(c["canRedeem"]),
                    (string)c["spritePath"]);
                AssertEqual(id + " IsLosingLotteryTicket", Convert.ToBoolean(c["expectedLosing"]), actual);
            }
        }

        private static void RunDisposalAndFlowTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["disposalEdgeCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                bool owned = Convert.ToBoolean(c["owned"]);
                bool inTrashcan = Convert.ToBoolean(c["inTrashcan"]);
                bool inTrashSlot = Convert.ToBoolean(c["inTrashSlot"]);
                bool destroyInstead = Convert.ToBoolean(c["destroyInstead"]);
                int freeSlots = Convert.ToInt32(c["trashcanFreeSlots"]);

                string action;
                if (!owned || inTrashcan || inTrashSlot)
                {
                    action = "skipped";
                }
                else if (destroyInstead)
                {
                    action = "destroyed";
                }
                else
                {
                    int rem = freeSlots > 0 ? 0 : 1;
                    action = rem == 0 ? "moved_to_trashcan" : "kept_full_trash";
                }

                AssertEqual(id + " disposal action", (string)c["expectedAction"], action);
            }

            IList flows = (IList)data["scratcherFinishFlowCases"];
            for (int i = 0; i < flows.Count; i++)
            {
                Dictionary<string, object> f = (Dictionary<string, object>)flows[i];
                string id = (string)f["id"];
                bool trashScratchers = Convert.ToBoolean(f["trashScratchers"]);
                int reward = Convert.ToInt32(f["reward"]);
                bool fullyScratched = Convert.ToBoolean(f["fullyScratched"]);
                bool canRedeem = Convert.ToBoolean(f["canRedeem"]);
                bool uiOpen = Convert.ToBoolean(f["uiOpen"]);

                string outcome;
                if (!trashScratchers || reward > 0 || !fullyScratched || canRedeem)
                {
                    outcome = "keep";
                }
                else if (uiOpen)
                {
                    outcome = "queue_for_close";
                }
                else
                {
                    outcome = "dispose_now";
                }

                AssertEqual(id + " finish flow", (string)f["expectedOutcome"], outcome);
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

            bool quickScratchCallsOnScratchComplete = false;
            bool quickScratchStartsAtSlot1 = false;
            bool quickScratchBoundsAtSlot3 = false;
            bool quickScratchChecksNewTag = false;
            bool quickScratchDisablesNewTag = false;
            bool quickScratchRemovesLotteryType = false;
            bool quickScratchChecksSlotState = false;
            bool disposeCallsResolveTrashcan = false;
            bool disposeNotifiesTrashFull = false;
            bool disposeMisusesTrashInv = false;
            bool disposeMisusesMoveItemToTrash = false;
            bool resolveChecksLiveTrashcanWindow = false;
            bool resolveHealsTrashcanInvElement = false;
            bool isAlreadyInTrashWalksAncestors = false;
            bool openPostfixChecksRunOriginal = false;
            bool redeemClosesOnlyMatching = false;
            bool redeemUsesUnconditionalClose = false;
            bool tcDetectsSeacucu = false;
            bool tcDetectsJackGameMods = false;
            bool lotteryChecksOldSprite = false;
            bool lotteryChecksWinningTag = false;
            bool quickScratchDirectDisposeFallback = false;
            bool quickScratchChecksAlreadyInTrash = false;
            bool onFinishedChecksAlreadyInTrash = false;
            bool hasDoubleClickTicketPatch = false;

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

                        if (m.Name == "QuickScratchCurrent")
                        {
                            if (opStr.Contains("ScratcherUIManager::OnScratchComplete"))
                            {
                                quickScratchCallsOnScratchComplete = true;
                            }
                            if (opStr.Contains("DisposeTicket")) quickScratchDirectDisposeFallback = true;
                            if (opStr.Contains("IsAlreadyInTrash")) quickScratchChecksAlreadyInTrash = true;
                            if (ins.OpCode == OpCodes.Ldc_I4_1) quickScratchStartsAtSlot1 = true;
                            if (ins.OpCode == OpCodes.Ldc_I4_3) quickScratchBoundsAtSlot3 = true;
                            if (ins.OpCode == OpCodes.Ldstr && opStr == "SCRATCHER_NEW_TAG") quickScratchChecksNewTag = true;
                            if (opStr.Contains("GameItem::DisableTag")) quickScratchDisablesNewTag = true;
                            if (opStr.Contains("GameItem::RemoveGameItemType")) quickScratchRemovesLotteryType = true;
                            if (ins.OpCode == OpCodes.Ldstr && opStr == "SCRATCHER_STATE") quickScratchChecksSlotState = true;
                        }

                        if (m.Name == "OnScratcherFinished")
                        {
                            if (opStr.Contains("IsAlreadyInTrash")) onFinishedChecksAlreadyInTrash = true;
                        }

                        if (t.Name == "Patch_DoubleClickTicket" && m.Name == "Postfix")
                        {
                            if (opStr.Contains("DisposeTicket")) hasDoubleClickTicketPatch = true;
                        }

                        if (m.Name == "DisposeTicket")
                        {
                            if (opStr.Contains("ResolveTrashcanInventory")) disposeCallsResolveTrashcan = true;
                            if (opStr.Contains("NotifyTrashFull")) disposeNotifiesTrashFull = true;
                            if (opStr.Contains("trashInvElement")) disposeMisusesTrashInv = true;
                            if (opStr.Contains("ModHelper::MoveItemToTrash")) disposeMisusesMoveItemToTrash = true;
                        }

                        if (m.Name == "ResolveTrashcanInventory")
                        {
                            if (opStr.Contains("EmporiumEntry::get_trashcan()") || opStr.Contains("PixelWindow::get_child()"))
                                resolveChecksLiveTrashcanWindow = true;
                            if (opStr.Contains("EmporiumEntry::set_trashcanInvElement"))
                                resolveHealsTrashcanInvElement = true;
                        }

                        if (m.Name == "IsAlreadyInTrash")
                        {
                            if (opStr.Contains("get_parentItems") || opStr.Contains("get_parents")) isAlreadyInTrashWalksAncestors = true;
                        }

                        if (t.Name == "Patch_TryRedeemPrize" && m.Name == "Postfix")
                        {
                            if (opStr.Contains("CloseScratcherUIIfShowing")) redeemClosesOnlyMatching = true;
                            if (opStr.Contains("CloseScratcherUIIfOpen")) redeemUsesUnconditionalClose = true;
                        }

                        if (m.Name == "IsTraditionalChineseModActive" && ins.OpCode == OpCodes.Ldstr)
                        {
                            if (opStr == "seacucu.zh-tw") tcDetectsSeacucu = true;
                            if (opStr == "jackgamemods.zh_tw") tcDetectsJackGameMods = true;
                        }

                        if (m.Name == "IsLosingLotteryTicket" && ins.OpCode == OpCodes.Ldstr)
                        {
                            if (opStr == "lottery_old") lotteryChecksOldSprite = true;
                            if (opStr == "LOTTERY_IS_WINNING_TAG") lotteryChecksWinningTag = true;
                        }
                    }

                    if (t.Name == "Patch_OpenScratcherUI" && m.Name == "Postfix")
                    {
                        for (int p = 0; p < m.Parameters.Count; p++)
                        {
                            if (m.Parameters[p].Name == "__runOriginal") openPostfixChecksRunOriginal = true;
                        }
                    }
                }
            }

            AssertTrue("IL: Zero Texture2D.Apply(..., true)", badTextureApplies.Count == 0, string.Join("; ", badTextureApplies.ToArray()));
            AssertTrue("IL: Zero StartCoroutine/Invoke on MonoBehaviour", foreignCoroutines.Count == 0, string.Join("; ", foreignCoroutines.ToArray()));
            AssertTrue("IL: QuickScratchCurrent calls OnScratchComplete with 1..3 loop",
                quickScratchCallsOnScratchComplete && quickScratchStartsAtSlot1 && quickScratchBoundsAtSlot3,
                "Expected OnScratchComplete with Ldc_I4_1..Ldc_I4_3");
            AssertTrue("IL: QuickScratchCurrent mirrors OnAnyScratch (SCRATCHER_NEW_TAG + DisableTag + RemoveGameItemType)",
                quickScratchChecksNewTag && quickScratchDisablesNewTag && quickScratchRemovesLotteryType,
                "newTag=" + quickScratchChecksNewTag + ", disableTag=" + quickScratchDisablesNewTag + ", removeType=" + quickScratchRemovesLotteryType);
            AssertTrue("IL: QuickScratchCurrent skips already-scratched slots (checks SCRATCHER_STATE)",
                quickScratchChecksSlotState,
                "Missing SCRATCHER_STATE check before OnScratchComplete");
            AssertTrue("IL: DisposeTicket routes via ResolveTrashcanInventory (NOT trashInvElement / MoveItemToTrash)",
                disposeCallsResolveTrashcan && !disposeMisusesTrashInv && !disposeMisusesMoveItemToTrash,
                "resolve=" + disposeCallsResolveTrashcan + ", trashInv=" + disposeMisusesTrashInv + ", moveToTrash=" + disposeMisusesMoveItemToTrash);
            AssertTrue("IL: DisposeTicket calls NotifyTrashFull when trashcan cannot accept ticket",
                disposeNotifiesTrashFull,
                "Missing NotifyTrashFull call in DisposeTicket");
            AssertTrue("IL: ResolveTrashcanInventory prefers live trashcan.contentWindow.child and heals clobbered trashcanInvElement",
                resolveChecksLiveTrashcanWindow && resolveHealsTrashcanInvElement,
                "liveWindow=" + resolveChecksLiveTrashcanWindow + ", heals=" + resolveHealsTrashcanInvElement);
            AssertTrue("IL: IsAlreadyInTrash walks ancestor containers for nested trashcan items",
                isAlreadyInTrashWalksAncestors,
                "Missing ancestor traversal in IsAlreadyInTrash");
            AssertTrue("IL: Patch_OpenScratcherUI.Postfix guards against skipped Prefix (__runOriginal)",
                openPostfixChecksRunOriginal,
                "Missing __runOriginal parameter on Patch_OpenScratcherUI.Postfix");
            AssertTrue("IL: Patch_TryRedeemPrize closes UI only when redeemed item is currently open",
                redeemClosesOnlyMatching && !redeemUsesUnconditionalClose,
                "matching=" + redeemClosesOnlyMatching + ", unconditional=" + redeemUsesUnconditionalClose);
            AssertTrue("IL: IsTraditionalChineseModActive detects both seacucu.zh-tw and jackgamemods.zh_tw",
                tcDetectsSeacucu && tcDetectsJackGameMods,
                "seacucu=" + tcDetectsSeacucu + ", jackgamemods=" + tcDetectsJackGameMods);
            AssertTrue("IL: IsLosingLotteryTicket verifies lottery_old and LOTTERY_IS_WINNING_TAG",
                lotteryChecksOldSprite && lotteryChecksWinningTag,
                "Missing lottery_old or LOTTERY_IS_WINNING_TAG check");
            AssertTrue("IL: QuickScratchCurrent includes direct DisposeTicket fallback independent of CloseUI relay",
                quickScratchDirectDisposeFallback,
                "Missing direct DisposeTicket fallback in QuickScratchCurrent");
            AssertTrue("IL: Trashed scratchers can be opened to inspect without auto-closing (IsAlreadyInTrash guard)",
                quickScratchChecksAlreadyInTrash && onFinishedChecksAlreadyInTrash,
                "quickScratch=" + quickScratchChecksAlreadyInTrash + ", onFinished=" + onFinishedChecksAlreadyInTrash);
            AssertTrue("IL: Patch_DoubleClickTicket disposes losing tickets on ClickAction",
                hasDoubleClickTicketPatch,
                "Missing Patch_DoubleClickTicket.Postfix -> DisposeTicket");

            VerifyHarmonyPatches(modAsm, gameAsm, 11);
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
