# DeskPerfumeButton 開發測試資料與驗收清單

> 適用模組：`DeskPerfumeButton`（`desk_perfume_button`）  
> 對應測試資料：[test-data.json](./test-data.json)｜自動化執行腳本：[run-tests.ps1](./run-tests.ps1)｜C# 單元與 IL 回歸測試：[DeskPerfumeButtonTests.cs](./DeskPerfumeButtonTests.cs)

---

## 一鍵執行自動化驗收

開發修改完 `src/DeskPerfumeButton.cs` 或多語系檔後，直接執行：

```powershell
powershell -ExecutionPolicy Bypass -File ".\tests\run-tests.ps1"
```

自動化測試會依序驗證：
1. **編譯與 ModScanner 安全掃描**：C# 5 `/noconfig` 編譯無錯誤 + 5 項安全門檻全部通過（`Capabilities` / `DeprecatedCapabilities` / `Pending` / `Findings` / `HardFlags` 皆為 0）。
2. **語系與 Manifest 完整性**：`en.csv`、`zh-TW.csv`、`zh.csv` Key 100% 一致、`manifest.xml` 結構合法、`Mod/` 資料夾無 `.bak`/多餘二進位檔。
3. **Harmony 補丁簽名與 IL 靜態回歸**：
   - 自動比對 `[HarmonyPatch]` 目標型別與方法（`StorePhoneObject.Start`）是否存在於 `Assembly-CSharp.dll`。
   - 驗證 **所有程序化紋理皆使用 `Texture2D.Apply(false, false)`**（零 `Apply(..., true)`）。
   - 驗證 **零 `MonoBehaviour.StartCoroutine`/`Invoke`**。
   - 驗證 `AttachDockToPhone` 呼叫 `PlaceBeforeWindowRoot`（確保按鈕列永遠位於 `windowRootObject` 之前，絕不遮擋倉庫／機器／彈窗視窗）。
   - 驗證 `CountChargesAndBestBottle` 具備 `ITEM_BEHIND_LOCK_TAG` 與 `IsRootedInSmugglerBay` 防護，以及縮放 `30..120`／偏移 `-400..400` 邊界設定。
4. **C# 單元與邊界值測試**：讀取 `test-data.json` 驗證瓶身最少次數優先消耗、平手穩定序、權限隔離、走私暗格開關、縮放／偏移夾緊與噴灑狀態機。

---

## 進遊戲手動驗收測試案例（含邊緣測資）

| 編號 | 測試情境（含邊緣測資） | 操作步驟 | 預期結果 |
| :--- | :--- | :--- | :--- |
| **DPB-01** | **最少次數瓶身優先消耗** | 倉庫同時放 1 瓶剩 `1` 次、1 瓶剩 `5` 次的費洛蒙香水，點擊桌面香水按鈕噴灑。 | 顯示總次數 `x6`，噴灑後優先消耗剩 `1` 次的瓶子（變空／銷毀），剩 `5` 次的完整保留，按鈕總數變 `x5`。 |
| **DPB-02** | **走私暗格開關切換** | 僅在走私暗格內放入費洛蒙香水，分別切換設定 `include_smuggler_bays` 開／關。 | 開啟時桌面顯示費洛蒙香水瓶且可正常噴灑；關閉時桌面自動隱藏該按鈕。 |
| **DPB-03** | **未購買／上鎖／垃圾桶隔離** | 將香水放在商店未購買狀態、丟進垃圾桶、或鎖在未解鎖箱子（`ITEM_BEHIND_LOCK_TAG`）中。 | 桌面按鈕列完全不計入這些香水的次數，也不會顯示空按鈕。 |
| **DPB-04** | **無顧客／已生效狀態防呆** | 1. 櫃檯無顧客時懸停與點擊；2. 對顧客噴灑一次後再次懸停與點擊。 | 無顧客顯示 `[無顧客]` 且按鈕停用；已噴灑顯示 `[已生效]` 且按鈕停用，絕不重複消耗香水次數。 |
| **DPB-05** | **視窗層級遮擋檢查（`PlaceBeforeWindowRoot`）** | 開啟倉庫、淨水器、電話、對話框或設定視窗並拖曳經過電話下方香水瓶上方。 | 所有遊戲原生視窗皆乾淨蓋在香水瓶上方，香水瓶絕不穿透浮在視窗上面。 |
| **DPB-06** | **縮放與偏移邊界測試** | 調整設定 `scale_percent` 至 `30%` / `60%` / `120%`，以及 `offset_x` / `offset_y` 至 `-400` / `+400`。 | 瓶身依比例縮放且懸停提示文字保持清晰可讀；偏移即時生效無報錯。 |
| **DPB-07** | **外出地圖隱藏與總開關關閉** | 切換至外出地圖（`MapUIManager.isOutside`），或關閉 `cfg_enabled`。 | 香水按鈕列與提示文字立即隱藏，返回店內後恢復正常顯示。 |
