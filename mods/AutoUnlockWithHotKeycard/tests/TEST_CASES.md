# AutoUnlockWithHotKeycard 開發測試資料與驗收清單

> 適用模組：`AutoUnlockWithHotKeycard`（`auto_unlock_hot_keycard`）  
> 對應測試資料：[test-data.json](./test-data.json)｜自動化執行腳本：[run-tests.ps1](./run-tests.ps1)｜C# 單元與 IL 回歸測試：[AutoUnlockWithHotKeycardTests.cs](./AutoUnlockWithHotKeycardTests.cs)

---

## 一鍵執行自動化驗收

開發修改完 `src/AutoUnlockWithHotKeycard.cs` 或多語系檔後，直接執行：

```powershell
powershell -ExecutionPolicy Bypass -File ".\tests\run-tests.ps1"
```

自動化測試會依序驗證：
1. **編譯與 ModScanner 安全掃描**：C# 5 `/noconfig` 編譯無錯誤 + `Capabilities` / `DeprecatedCapabilities` / `Pending` / `Findings` / `HardFlags` 全部為 0。
2. **語系與 Manifest 完整性**：`en.csv`、`zh-TW.csv`、`zh.csv` Key 100% 一致、`Mod/` 資料夾無 `.bak`/多餘二進位檔。
3. **Harmony 補丁簽名與 IL 靜態回歸**：
   - 自動比對 `Patch_OpenContentAction`（`ItemMouseDoubleClickHandler.OpenContentAction`）與 `Assembly-CSharp.dll` 的目標方法與參數名稱（`newItem`, `mousePosition`）。
   - 驗證透過原版 `LockHelper.TryOpenLock` 開鎖（完整相容 `KeycardStack` 疊卡拆分 1 張）、排除 `ITEM_BEHIND_LOCK_TAG`、遵守 `IsRootedInSmugglerBay` 與讀取 `STOLEN_VALUE_INT`。
4. **C# 單元與邊界值測試**：讀取 `test-data.json` 驗證 7 種部門門禁卡對應、5 層 `CompareKeycardCandidates` 優先序規則、開關組合與各種無效卡排除。

---

## 進遊戲手動驗收測試案例（含邊緣測資）

| 編號 | 測試情境（含邊緣測資） | 操作步驟 | 預期結果 |
| :--- | :--- | :--- | :--- |
| **K-01** | **優先消耗贓物度最高卡** | 店內同時有 1 張乾淨保全卡、1 張低熱度贓物保全卡、1 張高熱度贓物保全卡，雙擊擁有的保全上鎖箱。 | 消耗熱度最高的那張贓物保全卡並立即開箱，其餘卡片保留。 |
| **K-02** | **同熱度時優先消耗暗格外卡片** | 店內暗格外與暗格內各有 1 張相同熱度的工程贓物卡，雙擊工程上鎖箱。 | 優先消耗暗格外暴露的卡片以降低安檢風險。 |
| **K-03** | **可疊門禁卡（`KeycardStack`）相容性** | 持有 1 疊 5 張同部門門禁卡，雙擊上鎖箱。 | 僅消耗 **1 張**（剩餘 4 張），絕不整疊消失。 |
| **K-04** | **關閉 `allow_clean_keycards`** | 店內僅有乾淨卡且關閉 `allow_clean_keycards`，雙擊上鎖箱。 | 不開鎖、不消耗乾淨卡。 |
| **K-05** | **萬用指揮卡（`allow_command_fallback`）** | 預設關閉時雙擊無專屬卡的部門箱 → 不消耗指揮卡；開啟後再雙擊 → 改用指揮卡開鎖；若箱子本身就是 `LOCK_ID_COMMAND` → 即使關閉 fallback 仍正常使用指揮卡。 | 完全符合指揮卡保護規則。 |
| **K-06** | **排除暗格／上鎖內／垃圾桶／未購卡片** | 關閉 `search_smuggler_bays` 測試暗格內卡片；或僅在垃圾桶／未開上鎖箱內（`ITEM_BEHIND_LOCK_TAG`）／櫃檯未購區有對應卡。 | 全部安全跳過，不會隔空取用不可用的門禁卡。 |
| **K-07** | **雙擊櫃檯上未購買的上鎖箱** | 客人尚未賣出的上鎖箱擺在櫃檯上，雙擊查看。 | 因 `!IsItemOwned(box)`，**不會**消耗玩家的門禁卡替客人開鎖。 |
