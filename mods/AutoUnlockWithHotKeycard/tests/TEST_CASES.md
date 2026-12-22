# AutoUnlockWithHotKeycard 開發測試資料與驗收清單

> 適用模組：`AutoUnlockWithHotKeycard`（`auto_unlock_hot_keycard` v1.2.0）  
> 對應測試資料：[test-data.json](./test-data.json)｜自動化執行腳本：[run-tests.ps1](./run-tests.ps1)｜C# 單元與 IL 回歸測試：[AutoUnlockWithHotKeycardTests.cs](./AutoUnlockWithHotKeycardTests.cs)

---

## 一鍵執行自動化驗收

開發修改完 `src/AutoUnlockWithHotKeycard.cs` 或多語系檔後，直接執行：

```powershell
powershell -ExecutionPolicy Bypass -File ".\tests\run-tests.ps1"
```

自動化測試會依序驗證：
1. **編譯與 ModScanner 安全掃描**：C# 5 `/noconfig` 編譯無錯誤 + `Capabilities` / `DeprecatedCapabilities` / `Pending` / `Findings` / `HardFlags` 全部為 0。
2. **語系與 Manifest 完整性**：`en.csv`、`zh-TW.csv`、`zh.csv` Key 100% 一致（25 Keys）、`Mod/` 資料夾無 `.bak`/多餘二進位檔。
3. **Harmony 補丁簽名與 IL 靜態回歸**：
   - 自動比對 `Patch_OpenContentAction`（物資箱）與 `Patch_DoubleClickAction`（報廢機器刷卡鎖、螺絲組、結構面板、檢修蓋板、電線、防拆裝置、卡死模組；確保單擊模式不會誤觸）與 `Assembly-CSharp.dll` 的目標方法與參數名稱。
   - 驗證原版 API 呼叫與預設關閉輔助功能（`SafeDismantleGuard == false`、`AllowCommandFallback == false`）。
4. **C# 單元與電路防爆拓撲模擬測試**：讀取 `test-data.json` 驗證門禁卡／收納工具／提取器優先序比較器，以及 `CIR-01..06` 電線與防拆裝置電路斷電／引爆判定。

---

## 進遊戲手動驗收測試案例（含邊緣測資）

| 編號 | 測試情境（含邊緣測資） | 操作步驟 | 預期結果 |
| :--- | :--- | :--- | :--- |
| **K-01** | **優先消耗贓物度最高實體卡 & 破解卡支援** | 店內有贓物卡與「空白門禁卡（已破解）」，雙擊上鎖箱與報廢機器「刷卡鎖」。 | 優先消耗高熱度贓物實體卡，無贓物卡時正常消耗破解卡認證次數解鎖。 |
| **K-02** | **雙擊切割「結構面板」與撬開「檢修蓋板」自動壓縮** | 店內擁有「廢鐵壓縮機」或「電漿切割機」，雙擊報廢機器外層／內層結構面板與未鎖住的檢修蓋板。 | 自動切除面板與撬開蓋板，產出的廢鐵優先直接壓入廢鐵壓縮機。 |
| **K-03** | **雙擊剪斷「電線」（遵循捲線器切換狀態）** | 店內擁有「捲線器」或「剪線鉗」，分別在捲線器「整串剪斷」與「逐段剪斷」模式下雙擊電線。 | 對應整串或逐段剪斷並自動收進捲線器；預設（未開防爆保護）剪錯活線會依原版規則引爆防拆裝置。 |
| **K-04** | **雙擊拆除「螺絲組」與「防拆裝置」** | 店內擁有「零件收納盒」或「螺絲起子」，雙擊螺絲組與已斷電／解除的防拆裝置。 | 自動拆下並將螺絲、電子零件收進零件收納盒；未斷電時雙擊防拆裝置依原版規則引爆。 |
| **K-05** | **防拆警報防爆保護（可選設定，預設關閉）** | 到模組設定開啟「防拆警報防爆保護」，對著仍通電警戒中的防拆裝置或剪了仍不斷電的支線電線雙擊。 | 發出兩聲警示音並阻止引爆；對著能一刀切斷電源的安全供電線雙擊則正常剪斷斷電。 |
| **K-06** | **雙擊拔除「卡死模組」** | 店內擁有高階或基礎「模組提取器」，雙擊卡死模組。 | 原地解除卡死狀態，優先使用高階提取器，其次消耗剩餘次數較少的基礎提取器。 |
