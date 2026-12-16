# 水商一條龍：全自動淨水與定量售水 | All-in-One Water System

> **Author**: `JackGameMods`  
> **Version**: `0.9.11`  
> **Game**: *Probably Stolen*（《深空當鋪：可能是偷的》, Steam AppID `4348910`）  
> **Steam Workshop**: [Workshop #3852779224](https://steamcommunity.com/sharedfiles/filedetails/?id=3852779224)  
> **License**: [MIT License](../../LICENSE)

---

## 功能介紹（繁體中文）

**《水商一條龍：全自動淨水與定量售水》** 將深空當鋪的整個水商流程——從水龍頭自動淨化、各類機器過夜產水與歸倉、全容器 6 階鮮明水質配色，到顧客上門一鍵定量售水——完整串聯成順手的自動化產線。  
所有功能共分為 **5 大分類、27 項獨立設定**，皆可在遊戲內模組設定即時切換（免重開遊戲）。

### 1. 水龍頭淨水裝備、自動管理與第三方水龍頭模組整合
- **雙擊牆上水龍頭**即可開啟裝備視窗，可放入紫外線燈與多支濾水器（支援擴充 3～12 欄共最多 24 支濾芯、水蘆葦濾芯自動從水耕箱補入、0 耐久消耗芯自動退回物品欄、高級濾水器過夜自動回耐久）；直接拿紫外線燈對準水龍頭使用即可快速裝入，懸停水龍頭即時顯示**淨化後出水純度預覽**。
- 接水時自動依序執行：**過濾 → 紫外線殺菌**，將水瓶或水桶倒入儲水槽並清空時，自動從已解鎖的水龍頭補滿並套用淨化。
- **第三方水龍頭模組無縫相容**：
  - 搭配 **《直供水源 / Water Faucet Upgrade》**（`direct_water_supply`）：自動於水龍頭視窗整合「供水水源」切換面板，並於大量補水時合併重複水龍頭音效。
  - 搭配 **《更好的水龙头 / Faucet Filter》**（`faucet_filter`）：偵測到時自動禮讓水龍頭視窗並將本模組水龍頭內的紫外線燈與濾芯安全退回玩家物品欄。

![水龍頭安裝紫外線燈視覺效果](./docs/images/faucet-uv-mounted.png)

### 2. 原生儲水槽自動接收
- 直接為遊戲內原生**儲水槽**新增雙擊設定視窗，支援 **純水 → 優質水 → 基礎水 → 幽靈水 → 鐵鏽水 → 溝渠水** 全 6 階自動接收與「立即蒐集」按鈕，完整保留原版擴容機制，不需額外購買模組水桶。

### 3. 淨水器／產水器／蒸發器／水耕箱過夜自動出貨
- 四款機器視窗皆附加「自動出貨」面板與「立即出貨」按鈕，過夜自動將達標的水送入對應水質儲水槽，絕不混水。
- **蒸發器蒸餾純水**：裝上「+品質」模組並於餾出液放入空桶，過夜自動將純水送入儲水槽，輸入瓶完全蒸乾且無化學殘留時自動從水龍頭補水。
- **水耕箱（水蘆葦淨水）**：種植水蘆葦或具淨水特性植物，過夜淨化達標後自動歸倉並自動補水。

### 4. 定量售水專用桶
- 收購水的顧客（含囤水客與一般商人）到訪時，自動在櫃檯放置**定量售水專用桶**。
- **精準對齊顧客預算**：手動倒水或調整議價折數（如 `-10%`／`+10%`）時，自動依議價、香水與事件倍率調整容量上限並截斷水量，不超過顧客剩餘預算。
- **雙擊一鍵抽水／退水**：雙擊售水桶即可自動從店內儲水槽抽水至預算上限；調高議價導致超額時，再雙擊一次即可將多餘水量退回儲水槽。
- **離開自動退水**：顧客離開或結束營業時，桶內未售出的水會自動退回儲水槽並回收空桶。

### 5. 全容器與機器 6 階鮮明水質配色 ＆ 直覺倒水
- **6 階水質一目了然**：所有透明水桶／水瓶／濾水壺（混入化學藥劑或酒類時保留原版顏色）、淨水器燈管、產水器、蒸發器、水耕箱、儲水槽 10 段水位計＋頂部目標燈條，以及售水桶皆套用一致的 6 階鮮明配色（純水冰藍／優質翠綠／基礎金黃／幽靈紫／鐵鏽橘／溝渠紅）。
- **免開窗直覺倒水**：直接拖曳淨水器／產水器／蒸發器／水耕箱對準儲水槽或售水桶即可倒水。
- 同步修復透明疊圖阻擋滑鼠拖曳與讀檔後殘留卡音效問題。

![淨水器 6 階鮮明水質燈管配色示意圖](./docs/images/purifiers-vivid-tiers.png)

### 語言與相容性
- 內建繁體中文（搭配繁中模組自動切換）、簡體中文與英文。
- 若先前使用過其他獨立版淨水／集水／售水瓶模組，建議停用舊模組以避免功能重複。

---

## Features (English)

**All-in-One Water System** streamlines the entire water business in *Probably Stolen* with **27 individually configurable settings across 5 categories**:

- **Faucet Purification, Auto-Maintenance & Faucet Mod Compatibility**: Double-click the wall faucet to equip a UV Filter and up to 24 Water Filters (3–12 configurable columns, automatic Hydroreed Filter pull from Hydroponics, depleted expendable filter auto-eject, overnight Advanced Filter durability regen, and live post-filtration purity tooltip preview). Seamlessly integrates **Water Faucet Upgrade (`direct_water_supply`)** water-source switching directly into the faucet window and automatically yields the faucet window (returning stored items safely to your inventory) when **Faucet Filter (`faucet_filter`)** is active.
- **Vanilla Water Tank Auto-Receive**: Double-click any vanilla Water Tank to configure automatic receiving across all 6 water tiers (Pure → Gutterflow) + a `Collect Now` button.
- **Purifier / Moisture Farm / Evaporator / Hydroponic Auto-Ship**: All 4 machines gain an `Auto-Ship` panel + `Ship Now` button to route finished, distilled, or Hydroreed-purified water into matching tanks overnight and refill eligible containers.
- **Quantitative Sales Jug**: Automatically spawns on the counter for water-buying customers, dynamically matches remaining budget across bargain discounts/markups (e.g. `-10%` / `+10%`), supports **double-click auto-fill & excess return** with your Water Tanks, and returns unsold water to tanks on departure.
- **6-Tier Vivid Water Visuals & Direct Pour**: Consistent 6-tier vivid water colors on all transparent jugs/bottles (preserving chemical/alcohol colors), Purifiers, Moisture Farms, Evaporators, Hydroponics, Water Tanks, and the Sales Jug, plus direct pouring from machines onto containers.

---

## Building from Source

```powershell
# Compile & audit
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Audit

# Compile, audit & deploy to Probably Stolen\Mods\AllInOneWaterSystem
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Audit -Deploy

# Update Steam Workshop item (add -UpdateDescription to sync docs/STEAM_WORKSHOP_BBCODE.txt)
powershell -ExecutionPolicy Bypass -File .\publish-workshop.ps1 -SteamUser <YourSteamAccount> -UpdateDescription
```
