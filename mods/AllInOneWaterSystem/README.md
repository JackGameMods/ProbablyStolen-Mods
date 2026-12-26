# 水商一條龍：全自動淨水與定量售水 | All-in-One Water System

> **Author**: `JackGameMods`  
> **Version**: `0.9.14`  
> **Game**: *Probably Stolen*（《深空當鋪：可能是偷的》, Steam AppID `4348910`）  
> **Steam Workshop**: [Workshop #3852779224](https://steamcommunity.com/sharedfiles/filedetails/?id=3852779224)  
> **License**: [MIT License](../../LICENSE)

---

## 功能介紹（繁體中文）

**每天賣水都要反覆接水、逐台打開淨水器收水，還要自己心算顧客預算能買多少毫升？**  
**《水商一條龍：全自動淨水與定量售水》** 把深空當鋪的整個水商產線——從**水龍頭自動淨化補水**、**儲水槽擴容與四台機器過夜歸倉**，到**自動對齊預算的定量售水專用桶**——串聯成最順手的自動化流程，並**完美支援與工作坊其他熱門水模組搭配使用**！

### 核心特色
- **水龍頭淨水裝備、擴容濾芯槽、自動管理與濾後水質預覽**：
  - **雙擊牆上水龍頭**開啟裝備視窗，可放入**紫外線燈**與**濾水器**（預設擴大為 **6×6＝12 支**，支援設定 3～12 欄即時調整，最高容納 24 支；相容水培蘆葦濾芯與高級濾水器過夜回耐久），並內建**自動管理**面板（自動退還 0 耐久耗盡濾芯、自動從水耕箱補入新鮮水培蘆葦濾芯）；直接拿紫外線燈對準水龍頭也可快速裝入。
  - 接水時自動依 **過濾 → 紫外線殺菌** 順序處理；滑鼠懸停水龍頭即可**即時預覽濾後出水水質與殘留雜質**（不扣耐久）。
  - 水瓶倒入儲水槽清空後自動從已解鎖水龍頭補滿淨化；此外**所有儲水槽、一般水瓶與濾水壺**雙擊視窗內皆提供獨立的 **「空時自動補水」** 開關，並可自由搭配 **「不照 UV」** 與 **「不經過濾器」** 兩個子選項（想讓大水箱或養菌瓶自動接原水時免耗濾芯耐久、不殺微生物；倒入排水孔則維持清空）。
- **原生儲水槽自動接收 ＆ 金屬升級擴容上限提高**：
  - 直接賦予原生**儲水槽**雙擊設定視窗，支援 **純水 → 優質水 → 基礎水 → 幽靈水 → 鐵鏽水 → 溝渠水** 全 6 階自動接收、「空時自動補水」開關與「立即蒐集」按鈕，正面自帶 10 段式水位計。
  - 提高以廢金屬／金屬錠升級儲水槽的容量上限：由原版 50L 預設提高至 **500L**（可自由設定 **50L～2000L**）。
- **淨水器／產水器／蒸發器／水耕箱過夜自動收發 ＆ 智慧化學保護／釘選排除**：
  - 四款水資源機器視窗皆附加「自動出貨」面板與「立即出貨」按鈕，過夜自動將達標的水送入對應水質儲水槽、絕不混水，並自動替符合條件的機器水瓶補滿新水。
  - 支援**蒸發器蒸餾 100% 純水**自動歸倉，以及**水耕箱水蘆葦淨水**達標自動收水補水。
  - **免設定保護化學配方與菌種**：自動避開含有催化菌種、硝石、酸鹼、溶劑等化學成分或無水培養基底的容器（含儲水槽與水瓶），以及**化學家儲藏區**與各類化學加工設備內的瓶罐（絕不誤照紫外線或誤收水）；同時支援**原版固定／釘選（Pin）排除**——對任意水瓶、儲水槽或一般儲物空間按下固定，即可將其排除於水商自動化之外並顯示提示。
- **定量售水專用桶（精準對齊顧客預算）**：
  - 收購水的顧客（含囤水客與一般商人）到訪時自動放置於櫃檯，按下「轉移所有物品」也不會誤收進包包。
  - 隨議價折數（如 `-10%`／`+10%`）、香水與事件倍率動態對齊顧客剩餘預算並截斷水量。
  - **雙擊一鍵從儲水槽精準抽水**至預算上限（自動篩選當前顧客實際收購的水質，絕不抽錯水）；調高議價超額時再雙擊一次即可自動退水，顧客離開時餘水自動退回儲水槽並回收空桶。
- **直覺倒水、直接拖曳檢水／投片 ＆ 可選 6 階鮮明配色**：
  - 無須打開機器視窗，直接拖曳機器對準儲水槽或售水桶即可倒水；直接拖曳**水質檢驗組**或**瓶裝淨水錠**到水瓶上即可檢水或投片。
  - **預設保留官方原版水色**（儲水槽與售水桶水位計同步採用官方液色），想一眼區分水質時，可在設定中自由勾選各容器與機器的 **6 階鮮明水質配色**（純水冰藍／優質翠綠／基礎金黃／幽靈紫／鐵鏽橘／溝渠紅）。

![水龍頭安裝紫外線燈視覺效果](./docs/images/faucet-uv-mounted.png)
![淨水器 6 階鮮明水質燈管配色示意圖](./docs/images/purifiers-vivid-tiers.png)

### 全面支援其他熱門水模組（無縫整合 · 智慧禮讓）
- **《水龍頭升級擴展》**：**深度整合！** 在王爾德人脈網路解鎖高階供水管線後，本模組的水龍頭視窗內會自動嵌入**「供水水源」切換面板**（支援切換溝渠水～優質水；開啟該模組「純水直供」時亦完整支援**純水與 100% 超純水**）。懸停水質預覽、手動接水與所有自動補水皆即時同步所選水源；就算關閉本模組水龍頭淨水裝備，雙擊水龍頭依然能切換水源。
- **《更好的水龍頭（Faucet Filter）》**：**自動禮讓、兩邊優勢兼得！** 偵測到已安裝該模組時，自動將水龍頭面板交由其接管（原本放在本模組水龍頭內的紫外線燈與濾芯會安全退回物品欄或櫃檯，絕不吃裝），讓你能完整使用它的三段開關與礦物質回收面板，**同時繼續享受本模組的儲水槽 500L～2000L 擴容與自動接收、四機過夜自動收發、櫃檯定量售水專用桶與水質配色**。
- **《水瓶印表機增強》、《更好的液體掃描儀》、《釀酒拓展》與各類倉儲／交易模組**：列印出的各類水瓶、水桶、循環水箱與儲水槽完整支援自動補水、儲水槽上限擴容與 6 階自動接收；水瓶混入化學藥劑或酒類時自動保留原版液體顏色不覆蓋，搭配《買家需求虛擬物品欄》一鍵取消時也會自動保護櫃檯售水桶。

- 🌐 內建 **繁體中文 / 簡體中文 / English** 三語介面，**5 大分類、27 項獨立設定**（遊戲內即時生效免重開），不影響存檔且完全通過遊戲安全掃描。

---

## Features (English)

**Tired of manually refilling bottles, checking purifiers one by one, and calculating how much water fits a customer's budget?**  
**All-in-One Water System** connects your entire water business — from **faucet purification & auto-refill**, **expanded Water Tanks & 4-machine overnight logistics**, to a **budget-matched Quantitative Sales Jug** — into one smooth automated pipeline, while **working seamlessly alongside other popular Workshop water mods**!

- **Wall Faucet Purification, Auto-Manage, Live Output Preview & Per-Container Auto-Refill**: Double-click the wall faucet to equip a **UV Lamp** and up to **24 Water Filters** (6×6 = 12 filters by default, adjustable live from 3–12 columns; supports Hydroreed Filters, overnight Advanced Filter durability recovery, auto-ejecting spent disposable filters, and auto-pulling fresh Hydroreed Filters from Hydroponics). Hover for a live post-filter purity preview without consuming durability, and double-click **any Water Tank, Water Pitcher, or ordinary water bottle** to toggle **Auto-Refill When Empty** with optional **Skip UV** and **Skip Filters** sub-toggles (great for raw-water tanks or microbe cultivation without draining filter durability; pouring into the Drain stays empty).
- **Vanilla Water Tanks: Auto-Receive & Higher Upgrade Cap**: Double-click any vanilla Water Tank to set **Auto-Receive** across all 6 tiers (**Pure → Gutterflow**), toggle **Auto-Refill When Empty**, or click **Collect Now**, and upgrade capacity with Scrap Metal / Ingots up to **500L by default** (configurable **50L–2000L**).
- **4-Machine Overnight Auto-Ship, Auto-Refill & Smart Chemistry / Pin Exclusion**: Adds **Auto-Ship** & **Ship Now** to **Water Purifiers**, **Moisture Farms**, **Evaporators** (100% Pure Water distillation), and **Hydroponics** (Hydroreed purification), routing finished water into matching tanks overnight without mixing tiers. Automatically protects catalytic cultures, chemical reagents, waterless culture bases, and containers (both bottles and Water Tanks) inside **Chemist Storage Bays** or lab machines from UV & auto-collection — plus you can **Pin** any individual bottle, Water Tank, or storage container to exclude it manually with a clear tooltip indicator.
- **Quantitative Sales Jug (Budget-Matched Water Selling)**: Automatically appears on the counter for water buyers (protected from *Transfer All Items*), matches remaining budget dynamically across bargain discounts/markups, and supports **double-click auto-fill & excess return** filtered to the exact tiers the current buyer accepts.
- **Direct Pour, Drag-to-Use Supplies & Optional 6-Tier Vivid Colors**: Pour directly from machines onto containers, drag **Water Testing Kits** or **Purification Tablet Bottles** straight onto bottles, and keep **official vanilla water colors by default** (or toggle optional **6-tier vivid water colors** per container/machine in Mod Settings).
- **Works Seamlessly with Other Water Mods**:
  - **Water Faucet Upgrade (水龙头升级扩展)**: Integrates a **Water Source** switcher right inside the faucet window (including Pure & 100% Ultrapure Water when enabled), syncing live previews and auto-refills to your chosen supply line.
  - **Faucet Filter (更好的水龙头)**: Automatically hands the faucet window over to *Faucet Filter* (safely returning any stored UV lamp/filters to your inventory) so you can use its custom faucet panel alongside our expanded Water Tanks, 4-machine overnight logistics, and Quantitative Sales Jug.
  - **Better Bottle Printer, Better Liquid Scanner, Brewing Expansion & Storage/Trade Mods**: Printed bottles/tanks work natively, chemical/alcohol mixtures keep their native liquid colors, and *Buyer Demand Grid* protects the counter Sales Jug.
- 🌐 Built-in **English / 繁體中文 / 简体中文** localization, **27 live settings across 5 categories**, save-safe, and passes game security checks with zero warnings.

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
