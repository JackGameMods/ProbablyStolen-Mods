# AutoUnlockWithHotKeycard 開發測試資料與驗收清單

> 適用模組：`AutoUnlockWithHotKeycard`（`auto_unlock_hot_keycard` v1.1.0）  
> 對應測試資料：[test-data.json](./test-data.json)｜自動化執行腳本：[run-tests.ps1](./run-tests.ps1)｜C# 單元與 IL 回歸測試：[AutoUnlockWithHotKeycardTests.cs](./AutoUnlockWithHotKeycardTests.cs)

---

## 一鍵執行自動化驗收

開發修改完 `src/AutoUnlockWithHotKeycard.cs` 或多語系檔後，直接執行：

```powershell
powershell -ExecutionPolicy Bypass -File ".\tests\run-tests.ps1"
```

自動化測試會依序驗證：
1. **編譯與 ModScanner 安全掃描**：C# 5 `/noconfig` 編譯無錯誤 + `Capabilities` / `DeprecatedCapabilities` / `Pending` / `Findings` / `HardFlags` 全部為 0。
2. **語系與 Manifest 完整性**：`en.csv`、`zh-TW.csv`、`zh.csv` Key 100% 一致（17 Keys）、`Mod/` 資料夾無 `.bak`/多餘二進位檔。
3. **Harmony 補丁簽名與 IL 靜態回歸**：
   - 自動比對 `Patch_OpenContentAction`（物資箱）與 `Patch_ClickAction`（報廢機器刷卡鎖、螺絲組、卡住模組）與 `Assembly-CSharp.dll` 的目標方法與參數名稱。
   - 驗證透過原版 `LockHelper.TryOpenLock`（相容 `KeycardStack` 疊卡拆分 1 張）、`HackedKeycardHelper.UseOnLock`（扣減 1 次破解卡認證次數）、`RuinedMachineHelper.OnScrewdriverUsed`（拆螺絲）與 `ModuleHelper.SetModuleUnstuck` + `UseCountHelper`（模組提取器）執行。
4. **C# 單元與邊界值測試**：讀取 `test-data.json` 直接呼叫 `ModEntry.CompareCandidateSpecs`、`CompareScrewToolSpecs`、`CompareExtractorSpecs` 與 `GetKeycardLockIdByIdentifier` 驗證全部規則。

---

## 進遊戲手動驗收測試案例（含邊緣測資）

| 編號 | 測試情境（含邊緣測資） | 操作步驟 | 預期結果 |
| :--- | :--- | :--- | :--- |
| **K-01** | **優先消耗贓物度最高實體卡** | 店內同時有乾淨卡、高熱度贓物卡與「空白門禁卡（已破解）」，雙擊上鎖箱。 | 優先消耗高熱度贓物實體卡並立即開箱。 |
| **K-02** | **空白門禁卡（已破解）雙擊開鎖** | 將預存次數的「空白門禁卡（已破解）」放在背包、垃圾桶或密碼解序器內，雙擊對應部門上鎖箱。 | 自動扣減該部門認證次數 1 次並立即開箱。 |
| **K-03** | **報廢機器「刷卡鎖」雙擊解鎖** | 打開擁有的報廢機器，雙擊內部上鎖的「刷卡鎖」。 | 自動消耗對應部門門禁卡或破解卡認證次數解鎖刷卡鎖，解除相鄰零件凍結。 |
| **K-04** | **雙擊拆除報廢機器「螺絲組」** | 店內擁有「零件收納盒」或「螺絲起子」，雙擊報廢機器內的螺絲組。 | 自動拆下螺絲（若有未滿的零件收納盒，拆出的金屬螺絲會直接收進盒內），拆完 4 顆螺絲後再雙擊蓋板即可直接撬開。 |
| **K-05** | **雙擊自動使用「模組提取器」** | 店內擁有高階或基礎「模組提取器」，雙擊報廢機器或化學設備內「已卡住」的模組。 | 優先使用無限次數的高階提取器（或剩餘次數較少的基礎提取器扣 1 次），立即解除 `[已卡住]` 狀態，可直接拖出模組。 |
| **K-06** | **無工具／次數耗盡防呆** | 店內無螺絲起子時雙擊螺絲，或僅有 `0/6` 耗盡的基礎模組提取器時雙擊卡住模組。 | 不會誤拆或報錯，維持原版行為。 |
