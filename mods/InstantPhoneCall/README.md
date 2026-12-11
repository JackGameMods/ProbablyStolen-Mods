# 快速電話與週期訂購 | Instant Phone & Auto-Order

> Steam Workshop: https://steamcommunity.com/sharedfiles/filedetails/?id=3852826306  
> Mod ID: `instant_phone_call` | Version: `1.2.0`

跳過撥號響鈴、重複開場白與結尾確認廢話，撥打福利社與喬・懷爾德網路直達頁面，並為四大批發商新增**週期自動訂購**功能。

## 主要功能 / Features

- **跳過響鈴與接通等待 (`skip_ringing`)**：撥號後零延遲立即接通。
- **直開商店／網路介面 (`direct_open_commissary`, `direct_open_wild`)**：撥打福利社或喬・懷爾德助理時略過語音，直接開啟購買／升級頁面。
- **跳過開場白並立即顯示選項 (`skip_intro_to_choices`)**：自動略過無副作用的純問候開場白並零延遲顯示選項按鈕（冷卻與重要通知完整保留）。
- **選擇後跳過結尾廢話 (`skip_post_choice_chatter`)**：點選訂貨或掛斷後立即完成下單並結束通話，省去對方確認對話與掛斷等待。
- **供應商週期自動訂購 (`enable_recurring_orders`)**：
  - 支援四大批發商：**紅魔鬼代表（4 天）**、**阿希什（4 天）**、**科爾森（5 天）**、**戴爾（7 天）**。
  - 就緒時撥打新增「週期訂購」選項，啟用後立即下第一單，之後照原版冷卻於換日時自動補貨並寫入夜間紀錄。
  - 解鎖大份量後支援「週期小單／大單」選擇與一鍵切換。
  - 週期訂購期間停用手動訂購，快速撥號清單即時顯示 `[週期 X天後]` 標記，隨時致電即可取消或切換方案。
  - 週期狀態隨遊戲存檔獨立保存，移除模組不影響存檔。

## 支援語言 / Languages

- 繁體中文 (`zh-TW`)
- 简体中文 (`zh`)
- English (`en`)

## 建置與測試 / Build & Test

```powershell
# 編譯並執行 ModScanner 安全稽核
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Audit

# 執行完整自動化測試套件
powershell -ExecutionPolicy Bypass -File .\tests\run-tests.ps1
```
