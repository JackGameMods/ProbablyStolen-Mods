# SmugglerPriorityTransfer 開發測試資料與驗收清單

> 適用模組：`SmugglerPriorityTransfer`（`smuggler_priority_transfer`）  
> 對應測試資料：[test-data.json](./test-data.json)｜自動化執行腳本：[run-tests.ps1](./run-tests.ps1)｜C# 單元與 IL 回歸測試：[SmugglerPriorityTransferTests.cs](./SmugglerPriorityTransferTests.cs)

---

## 一鍵執行自動化驗收

開發修改完 `src/SmugglerPriorityTransfer.cs` 或多語系檔後，直接執行：

```powershell
powershell -ExecutionPolicy Bypass -File ".\tests\run-tests.ps1"
```

自動化測試會依序驗證：
1. **編譯與 ModScanner 安全掃描**：C# 5 `/noconfig` 編譯無錯誤 + `Capabilities` / `DeprecatedCapabilities` / `Pending` / `Findings` / `HardFlags` 全部為 0。
2. **語系與 Manifest 完整性**：`en.csv`、`zh-TW.csv`、`zh.csv` Key 100% 一致、`Mod/` 資料夾無 `.bak`/多餘二進位檔。
3. **Harmony 補丁簽名與 IL 靜態回歸**：
   - 自動比對全部 3 個 `[HarmonyPatch]`（`PlayerStore.MoveDealItemToInventory`、`EmporiumEntry.TransferOwnedItemBackToInv`、`EmporiumEntry.TransferOwnedItemFrontToInv`）與 `Assembly-CSharp.dll` 的目標型別、方法與參數簽名。
   - 驗證 `TryInsertIntoSmugglerBays` 使用 `GraphUtils.TryAcceptAll`、`ShouldRouteToSmugglerBay` 跳過上鎖容器、`HandleMoveDealItem` 遵守 `MoveBoughtItemsToInventory` 與 `isOutside` 防護。
4. **C# 單元與邊界值測試**：讀取 `test-data.json` 驗證暗格優先序、違禁品與贓物風險評分公式、滿載溢出行為（`keep_overflow_on_counter` 開／關）及 `TryAcceptAll` 回傳值語意（`0` = 已接收、`> 0` = 剩餘量）。

---

## 進遊戲手動驗收測試案例（含邊緣測資）

| 編號 | 測試情境（含邊緣測資） | 操作步驟 | 預期結果 |
| :--- | :--- | :--- | :--- |
| **S-01** | **乾淨物品不佔用暗格** | 櫃檯僅放置乾淨物品，點擊「轉移所有物品」或開啟自動入倉收購。 | 物品直接進入一般倉庫，走私暗格完全不受佔用。 |
| **S-02** | **贓物與違禁品優先進暗格** | 櫃檯混合擺放乾淨物、贓物與違禁品，點擊「轉移所有物品」。 | 贓物與違禁品優先進入走私暗格（`smuggler_bay_mod` → `smuggler_bay` → `be_compact_smuggler_bay` → `smuggler_bay_mini`），乾淨物進一般倉庫。 |
| **S-03** | **未上鎖容器內含贓物／違禁品** | 將贓物放入未上鎖小箱置於櫃檯（`check_containers = true`），點擊轉移。 | 若暗格放得下，整箱優先轉入走私暗格。 |
| **S-04** | **已上鎖容器內含贓物／違禁品** | 櫃檯擺放尚未開鎖的上鎖箱，點擊轉移。 | 不檢視箱內，直接進入一般倉庫（不浪費暗格空間）。 |
| **S-05** | **暗格滿載（預設退回一般倉庫）** | 暗格僅剩 1 格，櫃檯同時有低價贓物與 3 級違禁品，`keep_overflow_on_counter = false`。 | 3 級違禁品優先佔住暗格，溢出的低價贓物優雅退回一般倉庫，不卡死、不丟物。 |
| **S-06** | **暗格滿載（保留於櫃檯模式）** | 開啟 `keep_overflow_on_counter = true`，重複 S-05 並同場放 1 件乾淨物品。 | 3 級違禁品進暗格、乾淨物品進一般倉庫、溢出的低價贓物**留在櫃檯**（搭配 `CounterRiskAutoCallGuard` 可防誤叫客）。 |
| **S-07** | **可堆疊違禁品／贓物優先併堆** | 擁有 2 個暗格，2 號暗格內已有半疊同款違禁品，轉移新買的同款違禁品。 | 優先併堆至 2 號暗格既有堆疊，節省空格。 |
| **S-08** | **外出探索（`isOutside = true`）收購** | 外出地圖中觸發交易／自動入倉。 | `HandleMoveDealItem` 安全交由原版處理，不強塞回店內暗格。 |
