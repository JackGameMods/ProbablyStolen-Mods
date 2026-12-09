# CounterRiskAutoCallGuard 開發測試資料與驗收清單

> 適用模組：`CounterRiskAutoCallGuard`（`counter_risk_autocall_guard`）  
> 對應測試資料：[test-data.json](./test-data.json)｜自動化執行腳本：[run-tests.ps1](./run-tests.ps1)｜C# 單元與 IL 回歸測試：[CounterRiskAutoCallGuardTests.cs](./CounterRiskAutoCallGuardTests.cs)

---

## 一鍵執行自動化驗收

開發修改完 `src/CounterRiskAutoCallGuard.cs` 或多語系檔後，直接執行：

```powershell
powershell -ExecutionPolicy Bypass -File ".\tests\run-tests.ps1"
```

自動化測試會依序驗證：
1. **編譯與 ModScanner 安全掃描**：C# 5 `/noconfig` 編譯無錯誤 + `Capabilities` / `DeprecatedCapabilities` / `Pending` / `Findings` / `HardFlags` 全部為 0。
2. **語系與 Manifest 完整性**：`en.csv`、`zh-TW.csv`、`zh.csv` Key 100% 一致、`Mod/` 資料夾無 `.bak`/多餘二進位檔。
3. **Harmony 補丁簽名與 IL 靜態回歸**：
   - 自動比對 `Patch_ClientOnLeft`（`StoreClientMono.OnLeft`）目標方法與參數簽名是否與 `Assembly-CSharp.dll` 完全一致。
   - 驗證同時檢查 `backInvinvElement` 與 `frontInvinvElement`、正確寫入 `PlayerStore.callNextWhenPossible = false`、跳過上鎖容器與無效 `CONTRABAND_LEVEL_NONE` 標籤。
   - 驗證零 `Texture2D.Apply(..., true)` 與零外部 `MonoBehaviour.StartCoroutine` / `Invoke`。
4. **C# 單元與邊界值測試**：讀取 `test-data.json` 執行實例預設值、Null 防護、違禁品有效性分類與 13 組櫃檯風險偵測／開關組合矩陣測試。

---

## 進遊戲手動驗收測試案例（含邊緣測資）

| 編號 | 測試情境（含邊緣測資） | 操作步驟 | 預期結果 |
| :--- | :--- | :--- | :--- |
| **G-01** | **乾淨櫃檯正常自動叫客** | 開啟自動叫號，櫃檯前後區皆無贓物或違禁品，送走當前客人。 | 正常自動叫下一位客人，不跳出暫停通知。 |
| **G-02** | **後櫃檯留有已購買贓物** | 買下贓物後不收進倉庫／暗格，直接送走客人。 | 立即將自動叫號切為關閉並跳出提示「櫃檯仍有贓物／違禁品，已暫停自動叫號」。 |
| **G-03** | **前櫃檯留有違禁品（含未購／交易殘留）** | 讓違禁品留在櫃檯前側（`frontInvinvElement`），送走客人。 | 同樣偵測到並暫停自動叫號，避免下一位是安檢員直接抓包。 |
| **G-04** | **未上鎖容器內含贓物／違禁品** | 將贓物放進未上鎖箱子擺在櫃檯上，保持 `check_containers` 開啟，送走客人。 | 遞迴偵測到箱內風險物，暫停自動叫號。 |
| **G-05** | **已上鎖容器內含贓物／違禁品** | 櫃檯上擺放尚未解鎖的上鎖箱（內含贓物／違禁品），送走客人。 | **不觸發**暫停（安檢員看不到上鎖箱內部）。 |
| **G-06** | **已擁有走私暗格擺在櫃檯** | 將已購買的走私暗格（內含違禁品）置於櫃檯，送走客人。 | 視為已安全隱藏，**不觸發**暫停。 |
| **G-07** | **獨立開關組合驗證** | 分別關閉 `pause_on_stolen`、`pause_on_contraband`、`check_containers` 或總開關 `enabled`。 | 對應項目不再觸發暫停；關閉總開關時完全退回原版行為。 |
| **G-08** | **原本未開啟自動叫號** | 手動關閉自動叫號，桌上留有贓物並送走客人。 | 不會多餘彈出「已暫停自動叫號」通知。 |
