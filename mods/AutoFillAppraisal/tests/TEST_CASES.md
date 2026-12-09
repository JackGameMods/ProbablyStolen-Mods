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
1. **編譯與 ModScanner 安全掃描**：C# 5 `/noconfig` 編譯無錯誤 + 5 項安全門檻全部通過。
2. **語系與 Manifest 完整性**：`en.csv`、`zh-TW.csv`、`zh.csv` Key 100% 一致、`manifest.xml` 結構合法、`Mod/` 資料夾無殘留檔。
3. **Harmony 補丁簽名與 IL 靜態回歸**：
   - 自動比對 6 個 `[HarmonyPatch]` 目標（`UpdateAppraisalPanel`、`OnInspectItem`、`ItemMouseDoubleClickHandler.ClickAction`、`OpenCigaretteConfrontPanel`、`OpenStampConfrontPanel`、`OpenInjectorConfrontPanel`）與 `Assembly-CSharp.dll` 完全一致。
   - 驗證 `CalculateQuoteValue` 呼叫 `RNG.CalculatePercentage(..., 105)`。
   - 驗證 `ApplyCorrectAppraisalValue` 檢查 `isEditingAppraisalField`。
   - 驗證 `TryUltimateLazyAppraise` 呼叫 `AppraisalServiceHelper.OnEstimate`。
   - 驗證 `TryDoubleClickInspect` 檢查 `INSPECTABLE_TAG`。
   - 驗證香菸／郵票／注射器 3 個對質預選方法全數經由 `SelectSingleToggle`（嚴格單選）。
4. **C# 單元與邊界值測試**：實測遊戲原生 `RNG.CalculatePercentage(val, 105)` 與 `(val * 105) / 100` 邊界值（`0, 1, 19, 20, 21, 99, 100, 101, 999999`）、原價模式、手動編輯鎖定、究極偷懶模式、放大鏡雙擊權限隔離與三類對質面板嚴格單選預勾。

---

## 進遊戲手動驗收測試案例（含邊緣測資）

| 編號 | 測試情境（含邊緣測資） | 操作步驟 | 預期結果 |
| :--- | :--- | :--- | :--- |
| **AFA-01** | **+5% 最優報價整數下取整** | 檢視標價為 `19`、`20`、`99`、`100` 等不同價位鑑定委託物品。 | 估價框自動預填 `19`、`21`、`103`、`105`，送出後皆獲得**完美（Perfect）評級**且鑑定費最大化。 |
| **AFA-02** | **關閉最優報價（原價模式）** | 關閉 `use_optimal_quote` 後再檢視鑑定委託品。 | 估價框精確填入原始基準價，不加 5%。 |
| **AFA-03** | **手動輸入不覆蓋（`isEditingAppraisalField`）** | 檢視面板開啟後點擊估價輸入框，手動刪除並輸入自訂數字。 | 編輯期間 Mod 絕不把玩家正在打的數字蓋回預設值。 |
| **AFA-04** | **放大鏡雙擊檢視與權限隔離** | 1. 倉庫持有合法放大鏡時雙擊委託品／香菸／郵票／注射器；2. 將放大鏡丟垃圾桶或上鎖或尚未購買時再雙擊。 | 持有合法放大鏡時直接開啟檢視（帶 `contentWindow` 的容器維持原版開啟）；放大鏡無效時不觸發。 |
| **AFA-05** | **究極偷懶模式－委託品免開介面** | 開啟 `ultimate_lazy_mode`，雙擊或拖放大鏡至鑑定委託品。 | 不彈出鑑定面板，直接呼叫 `OnEstimate` 完成完美鑑定並結算。 |
| **AFA-06** | **究極偷懶模式－香菸／郵票／注射器嚴格單選預勾** | 開啟 `ultimate_lazy_mode`，分別檢視「真品（0 瑕疵）」、「1 處瑕疵」、「多重瑕疵」的香菸、郵票、注射器並開啟對質面板。 | 5 選項模式：真品全部不勾、單一瑕疵精準單選、多重瑕疵**嚴格只勾 1 項**（絕不複選）；單選項確認模式：真品自動勾選第 1 項、假貨不勾。 |
| **AFA-07** | **總開關關閉** | 關閉 `cfg_enabled`。 | 所有預填、雙擊檢視、究極偷懶與瑕疵預選皆安全停用，回歸純原版操作。 |
