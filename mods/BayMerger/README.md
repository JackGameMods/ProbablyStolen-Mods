# 倉儲區合併與分頁解限 | Storage & Machine Bay Merger

> ⭐ **喜歡這個模組嗎？歡迎在 [ProbablyStolen-Mods](https://github.com/JackGameMods/ProbablyStolen-Mods) 按一顆 Star 支持作者！**

將同類型的機器區與儲藏區直接拖曳到另一台上，確認後即可實體合併成單一倉儲區，所有物品、格位與分頁名稱完整保留不遺失，並徹底解除原版 5 頁分頁上限。

## 功能特色 | Features

- **拖曳實體合併（含確認視窗）**：將同類型倉儲區拖曳到另一台上，彈出確認視窗顯示來源頁數、物品數與合併後總頁數，點擊確認才合併。
- **支援類型**：
  - 機器區（Machine Bay）、擴充機器區（Extended Machine Bay）
  - 儲藏區（Storage Bay）、大型／擴充儲藏區（Large Storage Bay）
  - 槍械儲藏區（Gunsmith Storage Bay）、化學儲藏區（Chemist Storage Bay）、超科技儲藏區（Hypertech Storage Bay）
  - **走私客暗格（一般 `5×5` ／ 改良 `8×8`）**（Smuggler's Bay & Modified Smuggler's Bay：各自開放**同型拖曳合併**、**原版倉儲區擴建套件無限擴頁**與 **`2合1`（一般 `5×5 → 10×5`、改良 `8×8 → 16×8`）**，放置在垃圾桶內的暗格亦可直接執行 `2合1` 與同型合併；一般暗格不可直接拖曳合併進改良暗格，但透過垃圾桶**地下黑市以物易物升級**為改良暗格時，原有的全部分頁與 `2合1` 都會自動放大成完整 `8×8`／`16×8` 改良格，絕不吃格子，全分頁保留防搜查效果！）
  - 完整相容 **《釀酒拓展》（Brewing Expansion）**：`xuxu 迷你儲存區`、`多功能收納倉`、`四十七「小」暗格`（其中 `多功能收納倉` 與 `四十七「小」暗格` 支援**雙向互相合併**、修正拖曳時優先被收入暗格的問題，且所有新增／合併／2合1 分頁皆完整保留防搜查保護；大併小時若空間不足會自動原子回滾不掉物）與 **《原版槍械拓展》（Vanilla Gun Expansion）**
- **物品零遺失保護**：來源各分頁的所有物品按原格位與旋轉方向安全轉移至新分頁，並保留自訂分頁名稱與合併價值；確認來源完全清空前絕不銷毀來源倉儲區。
- **2 合 1 單頁擴容（含原生鎖定格）**：在支援的倉儲區視窗標題列新增「2合1 / 2in1」按鈕，可將 2 個標準分頁合併為 1 個雙倍空間單頁（儲藏區 `10×10 → 20×10`、大型／槍械／化學儲藏區 `17×10 → 17×20`、機器區 `6×8 → 12×8`、擴充機器區 `11×14 → 22×14`、一般走私暗格 `5×5 → 10×5`、改良走私暗格 `8×8 → 16×8`、xuxu 迷你儲存區 `12×20 → 24×20`、多功能收納倉 `15×20 → 30×20`、四十七「小」暗格 `12×12 → 24×12`）。其餘未合併分頁的空出區域會自動以原生鎖定格填充，保持視窗尺寸統一、無留白，存讀檔完整還原。
- **解除分頁上限**：移除原版 5 頁限制，實體合併與儲藏區擴建套件皆可無限新增分頁，存讀檔完整還原。
- **多語系支援**：繁體中文、簡體中文、英文。

## 使用提醒 | Notes

- **單行分頁列寬度提醒**：遊戲原版分頁標籤採單行水平排列（不會自動換行或捲動）。若單一倉儲區新增過多分頁（特別是分頁自訂名稱較長時），視窗寬度會隨標籤列拉寬、可能超出螢幕邊緣；建議適時使用「2合1」減少分頁數並保持分頁名稱精簡。
- **贓物／乾淨倉儲區不可混併**：為避免繞過贓物熱度機制，贓物倉儲區與乾淨倉儲區無法互相合併（兩台皆為贓物時可合併並保留較高熱度）；位於交易櫃檯、待鑑定或上鎖狀態的倉儲區亦不可合併。
- **Window Width with Many Tabs**: Vanilla tabs are laid out in a single horizontal row without wrapping or scrolling. Adding too many tabs to a single bay (especially with long custom tab names) can stretch the window beyond screen edges — consider pairing tabs with **2in1** and keeping tab names concise.
- **Stolen / Clean Bay Restriction**: Stolen bays and clean bays cannot be merged together (merging two stolen bays is allowed and preserves the higher heat). Bays on the trade counter, under appraisal, or locked are also protected from merging.

## 自行編譯 | Build

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Audit -Deploy
```
