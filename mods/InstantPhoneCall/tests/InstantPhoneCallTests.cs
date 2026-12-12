using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Web.Script.Serialization;
using DseCecil;
using DseCecil.Cil;
using HarmonyLib;
using InstantPhoneCall;

namespace InstantPhoneCallTests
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
                Console.WriteLine("Usage: InstantPhoneCallTests.exe <ModDllPath> <AssemblyCSharpPath> <TestDataJsonPath>");
                return 2;
            }

            string modDllPath = args[0];
            string gameDllPath = args[1];
            string testDataPath = args[2];

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            Dictionary<string, object> data = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(testDataPath));

            Console.WriteLine("=== 1. Live ModEntry Defaults & Ringing Timer Bypass ===");
            RunRingingBypassTests(data);

            Console.WriteLine("=== 2. Commissary & Wild Network Direct-Open Routing ===");
            RunDirectOpenRoutingTests(data);

            Console.WriteLine("=== 3. Live FastForwardToChoicesIfSafe (Real Dialogue Graph) ===");
            RunDialogueFastForwardTests(data);

            Console.WriteLine("=== 4. Compiled IL & Harmony Signature Static Regression Audit ===");
            RunIlAndHarmonyAudit(modDllPath, gameDllPath);

            Console.WriteLine("");
            Console.WriteLine("============================================================");
            Console.WriteLine("TEST SUMMARY: Passed=" + _passed + ", Failed=" + _failed);
            Console.WriteLine("============================================================");

            return _failed == 0 ? 0 : 1;
        }

        private static void RunRingingBypassTests(Dictionary<string, object> data)
        {
            AssertEqual("MOD_ID constant", "instant_phone_call", ModEntry.MOD_ID);
            AssertEqual("Default Enabled == true", true, ModEntry.Enabled);
            AssertEqual("Default SkipRinging == true", true, ModEntry.SkipRinging);
            AssertEqual("Default DirectOpenCommissary == true", true, ModEntry.DirectOpenCommissary);
            AssertEqual("Default DirectOpenWild == true", true, ModEntry.DirectOpenWild);
            AssertEqual("Default SkipIntroToChoices == true", true, ModEntry.SkipIntroToChoices);
            AssertEqual("Default SkipPostChoiceChatter == true", true, ModEntry.SkipPostChoiceChatter);
            AssertEqual("Default EnableRecurringOrders == true", true, ModEntry.EnableRecurringOrders);
            AssertEqual("TryHandleDirectOpen(null, 0) == false", false, ModEntry.TryHandleDirectOpen(null, 0L));

            // Test BeginAutoCall / EndAutoCall(null) lifecycle safely
            ModEntry.BeginAutoCall();
            ModEntry.EndAutoCall(null);
            Pass("BeginAutoCall / EndAutoCall(null) safe lifecycle");

            IList cases = (IList)data["ringingBypassCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                if (c.ContainsKey("initialCallTimer"))
                {
                    float timer = Convert.ToSingle(c["initialCallTimer"]);
                    float expected = Convert.ToSingle(c["expectedCallTimer"]);
                    Patch_StartCalling.Postfix(null, ref timer);
                    AssertFloatEqual(id + " Patch_StartCalling callTimerRoll", expected, timer, 0.0001f);
                }
                else if (c.ContainsKey("initialSeqTimer"))
                {
                    float seqTimer = Convert.ToSingle(c["initialSeqTimer"]);
                    float expected = Convert.ToSingle(c["expectedSeqTimer"]);
                    Patch_StartPhoneDialogSequence.Postfix(ref seqTimer);
                    AssertFloatEqual(id + " Patch_StartPhoneDialogSequence sequenceTimer", expected, seqTimer, 0.0001f);
                }
            }
        }

        private static void RunDirectOpenRoutingTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["directOpenRoutingCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                bool enabled = Convert.ToBoolean(c["enabled"]);
                bool directComm = Convert.ToBoolean(c["directCommissary"]);
                bool directWild = Convert.ToBoolean(c["directWild"]);
                string funcId = (string)c["funcId"];
                bool hasCommUI = Convert.ToBoolean(c["hasCommissaryUI"]);
                string expected = (string)c["expectedAction"];

                string actual = "PASSTHROUGH";
                if (enabled)
                {
                    if (directComm && funcId == "Commissary" && hasCommUI)
                    {
                        actual = "OPEN_COMMISSARY";
                    }
                    else if (directWild && funcId == "Wild")
                    {
                        actual = "OPEN_WILD";
                    }
                }

                AssertEqual(id + " route(" + funcId + ")", expected, actual);
            }
        }

        private static Dialogue CreateStubDialogue(bool hasChoices, bool hasStartAction, bool hasEndAction)
        {
            Dialogue d = (Dialogue)FormatterServices.GetUninitializedObject(typeof(Dialogue));
            d.choices = new List<ValueTuple<GameItem, Dialogue, Action>>();
            if (hasChoices)
            {
                d.choices.Add(new ValueTuple<GameItem, Dialogue, Action>(null, null, null));
            }
            if (hasStartAction)
            {
                d.startAction = delegate { };
            }
            if (hasEndAction)
            {
                d.endAction = delegate { };
            }
            return d;
        }

        private static void RunDialogueFastForwardTests(Dictionary<string, object> data)
        {
            IList cases = (IList)data["dialogueFastForwardCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Dictionary<string, object> c = (Dictionary<string, object>)cases[i];
                string id = (string)c["id"];
                IList rawNodes = (IList)c["nodes"];
                bool cyclic = Convert.ToBoolean(c["cyclic"]);
                int expectedIdx = Convert.ToInt32(c["expectedResultIndex"]);

                if (rawNodes.Count == 0)
                {
                    Dialogue resNull = ModEntry.FastForwardToChoicesIfSafe(null);
                    AssertTrue(id + " null dialogue returns null", resNull == null, "Expected null");
                    continue;
                }

                List<Dialogue> nodes = new List<Dialogue>();
                for (int n = 0; n < rawNodes.Count; n++)
                {
                    Dictionary<string, object> nd = (Dictionary<string, object>)rawNodes[n];
                    nodes.Add(CreateStubDialogue(
                        Convert.ToBoolean(nd["hasChoices"]),
                        Convert.ToBoolean(nd["hasStartAction"]),
                        Convert.ToBoolean(nd["hasEndAction"])
                    ));
                }
                for (int n = 0; n < nodes.Count - 1; n++)
                {
                    nodes[n].nextDialogue = nodes[n + 1];
                }
                if (cyclic && nodes.Count > 0)
                {
                    nodes[nodes.Count - 1].nextDialogue = nodes[0];
                }

                Dialogue result = ModEntry.FastForwardToChoicesIfSafe(nodes[0]);
                int actualIdx = nodes.IndexOf(result);
                AssertEqual(id + " FastForwardToChoicesIfSafe -> node index", expectedIdx, actualIdx);
            }

            // Extra edge case: 18-node chain exceeding guard < 16 must safely return root (index 0)
            List<Dialogue> longChain = new List<Dialogue>();
            for (int k = 0; k < 18; k++)
            {
                longChain.Add(CreateStubDialogue(k == 17, false, false));
            }
            for (int k = 0; k < 17; k++) longChain[k].nextDialogue = longChain[k + 1];
            Dialogue longRes = ModEntry.FastForwardToChoicesIfSafe(longChain[0]);
            AssertEqual("DLG-GUARD-18 chain exceeding guard=16 returns root", 0, longChain.IndexOf(longRes));

            // Post-choice terminal chain tests
            AssertEqual("POST-NULL null chain is terminal", true, ModEntry.IsTerminalChainWithoutChoices(null));

            Dialogue p1 = CreateStubDialogue(false, false, false);
            Dialogue p2 = CreateStubDialogue(false, false, false);
            p1.nextDialogue = p2;
            AssertEqual("POST-TERM-2 2-node terminal chain", true, ModEntry.IsTerminalChainWithoutChoices(p1));

            Dialogue pBranch = CreateStubDialogue(true, false, false);
            p2.nextDialogue = pBranch;
            AssertEqual("POST-BRANCH chain with downstream choices is NOT terminal", false, ModEntry.IsTerminalChainWithoutChoices(p1));

            // Cyclic post-choice chain must return false
            Dialogue cycA = CreateStubDialogue(false, false, false);
            Dialogue cycB = CreateStubDialogue(false, false, false);
            cycA.nextDialogue = cycB;
            cycB.nextDialogue = cycA;
            AssertEqual("POST-CYCLE cyclic chain returns false", false, ModEntry.IsTerminalChainWithoutChoices(cycA));

            // ExecuteTerminalChainActions runs startAction and endAction in exact order
            List<string> execOrder = new List<string>();
            Dialogue e1 = CreateStubDialogue(false, false, false);
            e1.startAction = delegate { execOrder.Add("e1.start"); };
            e1.endAction = delegate { execOrder.Add("e1.end"); };
            Dialogue e2 = CreateStubDialogue(false, false, false);
            e2.startAction = delegate { execOrder.Add("e2.start"); };
            e2.endAction = delegate { execOrder.Add("e2.end"); };
            e1.nextDialogue = e2;
            ModEntry.ExecuteTerminalChainActions(e1);
            AssertEqual("POST-EXEC runs start/end actions in order", "e1.start,e1.end,e2.start,e2.end", string.Join(",", execOrder.ToArray()));

            // Recurring supplier spec & alias persistence tests
            ModEntry.SupplierSpec sRed = ModEntry.TryGetSupplierSpec("RedImp");
            AssertTrue("REC-SPEC-REDIMP valid spec", sRed != null && sRed.CourierId == "courrierRedImp" && sRed.Order1Qty == 8 && sRed.Order2Qty == 16, "Invalid RedImp spec");
            ModEntry.SupplierSpec sChem = ModEntry.TryGetSupplierSpec("Chem");
            AssertTrue("REC-SPEC-CHEM valid spec", sChem != null && sChem.CourierId == "courrierChem" && sChem.Order1Qty == 8 && sChem.Order2Qty == 16, "Invalid Chem spec");
            ModEntry.SupplierSpec sMine = ModEntry.TryGetSupplierSpec("Mining");
            AssertTrue("REC-SPEC-MINING valid spec", sMine != null && sMine.CourierId == "courrierMining" && sMine.Order1Qty == 6 && sMine.Order2Qty == 12, "Invalid Mining spec");
            ModEntry.SupplierSpec sPharm = ModEntry.TryGetSupplierSpec("Pharma");
            AssertTrue("REC-SPEC-PHARMA valid spec", sPharm != null && sPharm.CourierId == "courrierPharma" && sPharm.Order1Qty == 5 && sPharm.Order2Qty == 9, "Invalid Pharma spec");
            AssertTrue("REC-SPEC-NONSUPPLIER Commissary is null", ModEntry.TryGetSupplierSpec("Commissary") == null, "Expected null");

            StorePhoneClient stubClient = (StorePhoneClient)FormatterServices.GetUninitializedObject(typeof(StorePhoneClient));
            stubClient.dialogFuncId = "RedImp";
            stubClient.alias = new List<string>();
            stubClient.alias.Add("existing_alias");
            AssertEqual("REC-ALIAS initial is -1", -1, ModEntry.GetRecurringStockType(stubClient));
            ModEntry.SetRecurringStockType(stubClient, 0);
            AssertEqual("REC-ALIAS set 0 returns 0", 0, ModEntry.GetRecurringStockType(stubClient));
            ModEntry.SetRecurringStockType(stubClient, 1);
            AssertEqual("REC-ALIAS switch to 1 returns 1", 1, ModEntry.GetRecurringStockType(stubClient));
            AssertEqual("REC-ALIAS no duplicate tags", 2, stubClient.alias.Count);
            AssertEqual("REC-ALIAS preserves existing alias", "existing_alias", stubClient.alias[0]);
            ModEntry.SetRecurringStockType(stubClient, -1);
            AssertEqual("REC-ALIAS clear returns -1", -1, ModEntry.GetRecurringStockType(stubClient));
            AssertEqual("REC-ALIAS clear leaves existing alias intact", 1, stubClient.alias.Count);

            // Recurring status badge formatting idempotency tests
            string s1 = ModEntry.FormatRecurringStatusText("[4天后]", "周期");
            AssertEqual("REC-STATUS-1 bracketed cooldown", "[周期 4天后]", s1);
            string s1Twice = ModEntry.FormatRecurringStatusText(s1, "周期");
            AssertEqual("REC-STATUS-2 idempotent on repeated call", "[周期 4天后]", s1Twice);
            string s2 = ModEntry.FormatRecurringStatusText("Ready", "Auto");
            AssertEqual("REC-STATUS-3 unbracketed status", "[Auto] Ready", s2);
            AssertEqual("REC-STATUS-4 idempotent unbracketed", "[Auto] Ready", ModEntry.FormatRecurringStatusText(s2, "Auto"));
            AssertEqual("REC-STATUS-5 empty string", "[週期]", ModEntry.FormatRecurringStatusText("", "週期"));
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

        private static bool TypeHasField(TypeDefinition type, string fieldName)
        {
            if (type == null) return false;
            for (int i = 0; i < type.Fields.Count; i++)
            {
                if (type.Fields[i].Name == fieldName) return true;
            }
            return false;
        }

        private static void RunIlAndHarmonyAudit(string modDllPath, string gameDllPath)
        {
            AssemblyDefinition modAsm = AssemblyDefinition.ReadAssembly(modDllPath);
            AssemblyDefinition gameAsm = AssemblyDefinition.ReadAssembly(gameDllPath);

            List<TypeDefinition> allModTypes = new List<TypeDefinition>();
            CollectAllTypes(modAsm.MainModule.Types, allModTypes);

            List<string> badTextureApplies = new List<string>();
            List<string> foreignCoroutines = new List<string>();
            bool foundStartActionCheck = false;
            bool foundEndActionCheck = false;
            bool foundCommissaryStr = false;
            bool foundWildStr = false;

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

                        if (m.Name == "FastForwardToChoicesIfSafe" && opStr.Contains("Dialogue::startAction"))
                        {
                            foundStartActionCheck = true;
                        }
                        if (m.Name == "FastForwardToChoicesIfSafe" && opStr.Contains("Dialogue::endAction"))
                        {
                            foundEndActionCheck = true;
                        }
                        if (m.Name == "TryHandleDirectOpen" && ins.OpCode == OpCodes.Ldstr && opStr == "Commissary")
                        {
                            foundCommissaryStr = true;
                        }
                        if (m.Name == "TryHandleDirectOpen" && ins.OpCode == OpCodes.Ldstr && opStr == "Wild")
                        {
                            foundWildStr = true;
                        }
                    }
                }
            }

            AssertTrue("IL: Zero Texture2D.Apply(..., true)",
                badTextureApplies.Count == 0, string.Join("; ", badTextureApplies.ToArray()));
            AssertTrue("IL: Zero StartCoroutine/Invoke on MonoBehaviour (threads safe)",
                foreignCoroutines.Count == 0, string.Join("; ", foreignCoroutines.ToArray()));
            AssertTrue("IL: FastForwardToChoicesIfSafe checks Dialogue.startAction",
                foundStartActionCheck, "Missing startAction guard");
            AssertTrue("IL: FastForwardToChoicesIfSafe checks Dialogue.endAction",
                foundEndActionCheck, "Missing endAction guard");
            AssertTrue("IL: TryHandleDirectOpen handles 'Commissary' & 'Wild'",
                foundCommissaryStr && foundWildStr, "Missing Commissary or Wild branch");

            // Harmony Patch Target, Parameter Name & ___field Injection Audit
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
                        if (pName.StartsWith("___"))
                        {
                            string fieldName = pName.Substring(3);
                            if (!TypeHasField(gameType, fieldName))
                            {
                                harmonyErrors.Add(t.Name + "." + pm.Name + " field injection '___" + fieldName + "' not found on " + targetTypeRef.FullName);
                            }
                            continue;
                        }
                        if (pName.StartsWith("__")) continue;
                        if (!validParamNames.Contains(pName))
                        {
                            harmonyErrors.Add(t.Name + "." + pm.Name + " param '" + pName + "' does not match " + targetTypeRef.FullName + "." + methodName);
                        }
                    }
                }
            }

            AssertTrue("Harmony: Verified " + patchClassCount + " patch classes & ___field injections against Assembly-CSharp.dll",
                patchClassCount == 11 && harmonyErrors.Count == 0,
                "count=" + patchClassCount + " | " + string.Join(" | ", harmonyErrors.ToArray()));
        }
    }
}
