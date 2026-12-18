# AutoTrashLosingTickets 開發測試資料與驗收清單

> 適用模組：`AutoTrashLosingTickets`（`auto_trash_losing_tickets`）  
> 對應測試資料：[test-data.json](./test-data.json)｜自動化執行腳本：[run-tests.ps1](./run-tests.ps1)｜C# 單元與 IL 回歸測試：[AutoTrashLosingTicketsTests.cs](./AutoTrashLosingTicketsTests.cs)

---

## 一鍵執行自動化驗收

開發修改完 `src/AutoTrashLosingTickets.cs` 或多語系檔後，直接執行：

```powershell
powershell -ExecutionPolicy Bypass -File ".\tests\run-tests.ps1"
```

自動化測試會依序驗證：
1. **編譯與 ModScanner 安全掃描**：C# 5 `/noconfig` 編譯無錯誤 + `Capabilities` / `DeprecatedCapabilities` / `Pending` / `Findings` / `HardFlags` 全部為 0。
2. **語系與 Manifest 完整性**：`en.csv`、`zh-TW.csv`、`zh.csv` Key 100% 一致、`Mod/` 資料夾無 `.bak`/多餘二進位檔。
3. **Harmony 補丁簽名與 IL 靜態回歸**：
   - 自動比對全部 10 個 `[HarmonyPatch]` 補丁類與 `Assembly-CSharp.dll` 的目標方法與參數名稱（含 `CommissaryUIManager.OnRedeemAllLottery` 與 `OpenUI.Postfix` 的 `__runOriginal` 防護）。
   - 驗證 `QuickScratchCurrent` 嚴格使用 **1-indexed（`1..3`，非 `0..2`）**、跳過已刮格子（檢查 `SCRATCHER_STATE`），且完整鏡像原版 `OnAnyScratch()`（清除 `SCRATCHER_NEW_TAG` 與移除 `LOTTERY` 類型，避免重複累加已刮張數）。
   - 驗證 `DisposeTicket` 僅移入 `EmporiumEntry.trashcanInvElement`（絕不呼叫原版有 Bug 的 `ModHelper.MoveItemToTrash` 或誤用 `trashInvElement`），且 `IsAlreadyInTrash` 支援垃圾桶內巢狀容器防護。
   - 驗證 `Patch_TryRedeemPrize` 僅在兌獎票券即為當前開啟刮刮樂時關窗，且 `IsLosingLotteryTicket` 同時檢查 `lottery_old` 與 `LOTTERY_IS_WINNING_TAG`。
4. **C# 單元與邊界值測試**：讀取 `test-data.json` 驗證刮刮樂／彩券未中獎判定、直接銷毀 vs 垃圾桶模式、垃圾桶滿載、未購／已在垃圾桶防護及 UI 開關流程。

---

## 進遊戲手動驗收測試案例（含邊緣測資）

| 編號 | 測試情境（含邊緣測資） | 操作步驟 | 預期結果 |
| :--- | :--- | :--- | :--- |
| **T-01** | **開啟未中獎刮刮樂自動一鍵全刮與關閉** | 雙擊開啟 1 張尚未刮開的未中獎刮刮樂（`quick_scratch_on_open = true`, `auto_close_losing = true`）。 | 3 格（slot `1, 2, 3`）全部立即刮開並結算，視窗自動關閉且票券移入店內垃圾桶（`trashcanInvElement`）。 |
| **T-02** | **開啟中獎刮刮樂** | 雙擊開啟 1 張中獎刮刮樂。 | 3 格全刮開後視窗**保持開啟**，票券保留不丟棄；兌獎完成後自動關閉介面。 |
| **T-03** | **手動刮開與空白鍵／右鍵快捷全刮** | 關閉 `quick_scratch_on_open`，打開刮刮樂後按空白鍵或滑鼠右鍵；或手動刮完後按 Esc 關閉。 | 空白鍵／右鍵可即時全刮 3 格；Esc 關閉後未中獎票券立即移入垃圾桶。 |
| **T-04** | **重複點擊已刮完的未中獎刮刮樂** | 若倉庫內有先前已刮完未中獎的刮刮樂，雙擊打開。 | 不開啟視窗，直接清理至垃圾桶。 |
| **T-05** | **已開獎未中獎彩券 vs 未開獎／中獎彩券** | 身上同時持有：未開獎彩券、已開獎中獎彩券、已開獎未中獎彩券，觸發開獎（`CheckTicket`）或換日／讀檔。 | 僅「已開獎未中獎（`lottery_old` 且無 `LOTTERY_IS_WINNING_TAG`）」移入垃圾桶；未開獎與中獎彩券完整保留。 |
| **T-06** | **直接銷毀模式（`destroy_instead_of_trash = true`）** | 開啟直接銷毀選項後刮未中獎刮刮樂。 | 票券直接銷毀，不佔用垃圾桶空間。 |
| **T-07** | **垃圾桶已滿／未購買票券邊界** | 垃圾桶 100% 滿載且 `destroy_instead_of_trash = false`；或櫃檯上有客人未購票券。 | 垃圾桶滿時票券安全留在原處不報錯；未購票券絕不被動。 |
| **T-08** | **半刮票券一鍵補刮 & 中獎票標籤檢查** | 先手動刮開 1 格後按空白鍵／右鍵全刮；觀察賭徒硬幣已刮張數與中獎刮刮樂 Tooltip。 | 已刮張數僅增加 1（不重複計數），不重複跳幸運通知，中獎票不再顯示 `LOTTERY` 類型標籤。 |
| **T-09** | **連續開多張票／翻面／畫面外右鍵保護** | 關閉 `auto_close_losing` 後連開兩張未中獎刮刮樂；翻面或拖曳物品／在視窗外按右鍵；開啟刮刮樂 A 時兌換另一張彩券 B。 | 切換至新票時前一張未中獎票立即清理；翻面或視窗外右鍵不誤刮；兌換 B 不誤關 A。 |
