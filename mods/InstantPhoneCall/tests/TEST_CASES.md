# InstantPhoneCall 開發測試資料與驗收清單

> 適用模組：`InstantPhoneCall`（`instant_phone_call`）  
> 對應測試資料：[test-data.json](./test-data.json)｜自動化執行腳本：[run-tests.ps1](./run-tests.ps1)｜C# 單元與 IL 回歸測試：[InstantPhoneCallTests.cs](./InstantPhoneCallTests.cs)

---

## 一鍵執行自動化驗收

開發修改完 `src/InstantPhoneCall.cs` 或多語系檔後，直接執行：

```powershell
powershell -ExecutionPolicy Bypass -File ".\tests\run-tests.ps1"
```

自動化測試會依序驗證：
1. **編譯與 ModScanner 安全掃描**：C# 5 `/noconfig` 編譯無錯誤 + 5 項安全門檻全部通過。
2. **語系與 Manifest 完整性**：`en.csv`、`zh-TW.csv`、`zh.csv` Key 100% 一致、`manifest.xml` 結構合法、`Mod/` 資料夾無殘留檔。
3. **Harmony 補丁簽名與欄位注入驗證**：
   - 自動比對 5 個 `[HarmonyPatch]` 目標（`PhoneUIManager.AutoCall`、`StartCalling`、`StartPhoneDialogSequence`、`StartPhoneDialog` 與 `DialoguePhoneUIManager.StartDialogue`）與 `Assembly-CSharp.dll` 完全一致。
   - 額外驗證 `___callTimerRoll` 與 `___sequenceTimer` 私有欄位真實存在於 `PhoneUIManager`。
   - 驗證 `FastForwardToChoicesIfSafe` 具備 `startAction` 與 `endAction` 副作用防護。
4. **C# 單元與邊界值測試**：直接呼叫 `Patch_StartCalling.Postfix`、`Patch_StartPhoneDialogSequence.Postfix` 與真實 `Dialogue` 物件圖上的 `ModEntry.FastForwardToChoicesIfSafe`，涵蓋純問候跳轉、含副作用絕不跳過、無選項通知保留、環狀圖防死迴圈與超長鏈 `guard < 16` 防護。

---

## 進遊戲手動驗收測試案例（含邊緣測資）

| 編號 | 測試情境（含邊緣測資） | 操作步驟 | 預期結果 |
| :--- | :--- | :--- | :--- |
| **IPC-01** | **零響鈴即時接通** | 撥打任意聯絡人號碼或使用快捷鍵自動撥號（`AutoCall`）。 | 不播放長響鈴、不卡接通延遲，立即進入通話畫面或直開視窗。 |
| **IPC-02** | **福利社直開購買頁** | 撥打福利社（`Commissary`）。 | 略過語音問候，自動收起電話視窗並立即開啟福利社購買頁面，電話不會殘留「通話中」狀態或撥號音。 |
| **IPC-03** | **喬・懷爾德網路直開** | 撥打喬・懷爾德（`Wild`）。 | 略過助理對話，直接開啟網路升級／購買視窗並正常結束通話狀態。 |
| **IPC-04** | **純問候開場白安全跳轉** | 撥打水商、黑市或其他含重複問候語的一般聯絡人。 | 直接跳過無副作用問候句並顯示選項列表；若聯絡人處於冷卻或重要劇情通知（無選項或含 `startAction`/`endAction`），必須完整顯示不可跳過。 |
| **IPC-05** | **獨立開關個別關閉** | 分別關閉 `skip_ringing`、`direct_open_commissary`、`direct_open_wild`、`skip_intro_to_choices` 或總開關 `cfg_enabled`。 | 對應功能精準回歸原版行為，其餘仍開啟的功能不受影響。 |
