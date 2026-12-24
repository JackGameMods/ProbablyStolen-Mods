# AutoFillAppraisal 開發測試資料與驗收清單

> 適用模組：`AutoFillAppraisal`（`auto_fill_appraisal`）  
> 對應測試資料：[test-data.json](./test-data.json)｜自動化執行腳本：[run-tests.ps1](./run-tests.ps1)｜C# 單元與 IL 回歸測試：[AutoFillAppraisalTests.cs](./AutoFillAppraisalTests.cs)

---

## 一鍵執行自動化驗收

開發修改完 `src/AutoFillAppraisal.cs` 或多語系檔後，直接執行：

```powershell
powershell -ExecutionPolicy Bypass -File ".\tests\run-tests.ps1"
```

自動化測試會依序驗證：
1. **編譯與 ModScanner 安全掃描**：C# 5 `/noconfig` 編譯無錯誤 + 5 項安全門檻全部通過（`caps=none`、`0 Pending`、`0 Findings`、`0 HardFlags`）。
2. **語系與 Manifest 完整性**：`en.csv`、`zh-TW.csv`、`zh.csv` Key 100% 一致（11 個鍵值）、`manifest.xml` 結構合法、`Mod/` 資料夾無殘留檔。
3. **Harmony 補丁簽名與 IL 靜態回歸**：
   - 自動比對 5 個 `[HarmonyPatch]` 目標（`OnInspectItem`、`ItemMouseDoubleClickHandler.ClickAction`、`OpenCigaretteConfrontPanel`、`OpenStampConfrontPanel`、`OpenInjectorConfrontPanel`）與 `Assembly-CSharp.dll` 完全一致，並確認已移除會覆蓋手動輸入的每幀 `Patch_UpdateAppraisalPanel`。
   - 驗證 `CalculateQuoteValue` 呼叫 `RNG.CalculatePercentage(..., 105)`。
   - 驗證 `ApplyCorrectAppraisalValue` 檢查 `isEditingAppraisalField`、`IsActiveAppraisalCommission`，一次性寫入 `APPRAISAL_DEFAULT_VALUE` 並使用 `SetTextWithoutNotify`。
   - 驗證 `TryUltimateLazyAppraise` 驗證 `IsActiveAppraisalCommission`（含 `StoreClient.clientIntent`）、呼叫 `TryPrepareDialogueForEstimate`、清除櫃檯高亮並執行 `AppraisalServiceHelper.OnEstimate`。
   - 驗證 `TryDoubleClickInspect` 與自動估價開關 `Enabled` 解耦，且無條件避讓 `CanActivateSlotItem` 與 `CanSelectSlotItem`。
   - 驗證香菸／郵票／注射器 3 個對質預選方法全數經由 `SelectSingleToggle`，且真品判定直接比對 `ItemFeature.realCondition`。
   - 驗證繁體中文偵測支援 `jackgamemods.zh_tw`、`seacucu.zh-tw`、`elio.lang.zh-TW` 與 `LocHelper.GetCurrentLocaleCode`。
4. **C# 單元與邊界值測試**：實測遊戲原生 `RNG.CalculatePercentage(val, 105)`、真實 `Dialogue` 物件的 `HasDialogueConsequences` 9 項邊界案例、進行中委託守衛、放大鏡雙擊權限隔離（含 `SingleClickInteract`）與三類對質面板嚴格單選預勾。

---

## 進遊戲手動驗收測試案例（含邊緣測資）

| 編號 | 測試情境（含邊緣測資） | 操作步驟 | 預期結果 |
| :--- | :--- | :--- | :--- |
| **AFA-01** | **+5% 最優報價整數下取整** | 檢視標價為 `19`、`20`、`99`、`100` 等不同價位鑑定委託物品。 | 估價框自動預填 `19`、`21`、`103`、`105`，送出後皆獲得**完美（Perfect）評級**且鑑定費最大化。 |
| **AFA-02** | **關閉最優報價（原價模式）** | 關閉 `use_optimal_quote` 後再檢視鑑定委託品。 | 估價框精確填入原始基準價，不加 5%。 |
| **AFA-03** | **手動輸入與 `+/-` 微調鈕不覆蓋** | 關閉 `ultimate_lazy_mode`，檢視委託品開啟面板後，分別點擊 `+`/`-` 按鈕或手動輸入自訂價格後點擊送出。 | 面板開啟時一次性預填最優價；手動輸入失焦或點擊 `+`/`-` 按鈕皆正常生效，不會被每幀蓋回。 |
| **AFA-04** | **多件鑑定委託快速連點不卡客** | 鑑定委託客一次放下 2～4 件物品時，開啟究極偷懶模式於 1 秒內連續快速雙擊所有物品。 | 最後一件結算時正常觸發結束對話與客戶離開，絕不卡在櫃檯。 |
| **AFA-05** | **非鑑定客／已擁有物品守衛** | 無客戶或一般買賣客在場時，檢視帶有 `APPRAISAL_ITEM` 的物品。 | 絕不誤觸 `OnEstimate`、不誤刪物品、不誤送走其他客戶。 |
| **AFA-06** | **獨立開關與 `SingleClickInteract` 避讓** | 1. 關閉 `enabled` 後雙擊可檢視物品；2. 開啟遊戲「單擊互動（關閉單擊啟用）」後點擊已購入的食物券／香菸／疫苗針。 | 1. 雙擊檢視仍正常運作；2. 已購入可啟動物品不會被第一下點擊搶開檢視面板，可正常雙擊兌換／使用。 |
| **AFA-07** | **香菸／郵票／注射器嚴格單選預勾（相容 `ItemDetails`）** | 開啟 `auto_preselect_confront`，檢視真品、單一瑕疵、多重瑕疵的香菸／郵票／注射器對質面板（含同時啟用 `ItemDetails`）。 | 5 選項模式：真品不勾、多重瑕疵嚴格只勾 1 項；單選項確認模式依真實條件判斷，真品勾選、假貨不勾。 |
