# RejectFenceLamp 開發測試資料與驗收清單

> 適用模組：`RejectFenceLamp`（`reject_fence_lamp`）  
> 對應測試資料：[test-data.json](./test-data.json)｜自動化執行腳本：[run-tests.ps1](./run-tests.ps1)｜C# 單元與 IL 回歸測試：[RejectFenceLampTests.cs](./RejectFenceLampTests.cs)

---

## 一鍵執行自動化驗收

開發修改完 `src/RejectFenceLamp.cs` 或多語系檔後，直接執行：

```powershell
powershell -ExecutionPolicy Bypass -File ".\tests\run-tests.ps1"
```

自動化測試會依序驗證：
1. **編譯與 ModScanner 安全掃描**：C# 5 `/noconfig` 編譯無錯誤 + 5 項安全門檻全部通過。
2. **語系與 Manifest 完整性**：`en.csv`、`zh-TW.csv`、`zh.csv` Key 100% 一致、`manifest.xml` 結構合法、`Mod/` 資料夾無殘留檔。
3. **Harmony 補丁簽名與 IL 靜態回歸**：
   - 自動比對 6 個 `[HarmonyPatch]` 目標（`EmporiumEntry.Start`、`EmporiumEntry.ApplyFaucetState`、`StoreClientManager.IsClientValid`、`StoreClientManager.AddClient`、`BlackLampHelper.GetChanceForTarget`、`BlackLampHelper.GetActiveInvitations`）與 `Assembly-CSharp.dll` 完全相符。
   - 驗證 **所有程序化紋理皆使用 `Texture2D.Apply(false, false)`**（零 `Apply(..., true)`）。
   - 驗證 **零 `MonoBehaviour.StartCoroutine`/`Invoke`**。
   - 驗證 `EnsureDockAttached` 與 `UpdatePosition` 皆呼叫 `PlaceBeforeWindowRoot`（確保開關盒永遠位於 `windowRootObject` 之前，絕不蓋住倉庫或彈窗）。
4. **C# 單元與邊界值測試**：直接測試 `ModEntry.IsTargetRejected` 全部 8 種三燈開關組合、非銷贓人直通、重抽上限防死迴圈、`PurgeQueuedClient` 與 `Patch_BlackLampChance`／`Patch_BlackLampInvitations` 實測。

---

## 進遊戲手動驗收測試案例（含邊緣測資）

| 編號 | 測試情境（含邊緣測資） | 操作步驟 | 預期結果 |
| :--- | :--- | :--- | :--- |
| **RFL-01** | **三燈全滅 / 單燈 / 三燈全亮切換** | 依序點擊櫥窗下方 3 盞暗燈（`foodThief`、`pettyThief`、`thief`）。 | 燈泡即時切換為紅光帶 `X` 燈絲、播放 `click_vintage` 音效並彈出通知，且與 ModConfig 設定頁雙向同步。 |
| **RFL-02** | **拒絕後當日佇列即時撤回** | 當日營業中點亮某銷贓人紅燈，持續接待剩餘顧客。 | 已排在 `clientStack` 中尚未進門的該類銷贓人立即被移除，不再進店；正常顧客客流量不受影響。 |
| **RFL-03** | **黑燈邀請連動過濾** | 櫥窗放置黑燈邀請銷贓人，同時點亮對應拒絕紅燈。 | `BlackLampHelper.GetChanceForTarget` 回傳 `0` 且 `GetActiveInvitations` 移除該目標，不會出現矛盾邀請。 |
| **RFL-04** | **櫥窗尺寸 × 生鏽水管自動閃避排版** | 在「小／中／大櫥窗」與「無水管／有生鏽水管」各種組合下觀察開關盒位置。 | 小櫥窗＋水管時緊貼櫥窗與水管縫隙；中／大櫥窗＋水管時自動移至水管閥門箱下方空牆，不重疊不遮擋。 |
| **RFL-05** | **視窗層級遮擋檢查（`PlaceBeforeWindowRoot`）** | 開啟倉庫、機器或對話視窗並拖曳經過開關盒上方。 | 所有遊戲視窗乾淨渲染在開關盒上方，開關盒絕不穿透浮在視窗上面。 |
| **RFL-06** | **讀檔持久化與外出地圖隱藏** | 設定好 1~3 盞拒絕燈後存檔重開遊戲，並切換外出地圖。 | 讀檔後開關狀態完整保留；外出地圖（`MapUIManager.isOutside`）自動隱藏開關盒與提示文字。 |
