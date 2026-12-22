# 雙擊開上鎖箱與全拆解 | Double-Click Unlock Crate

> **Author**: `JackGameMods`  
> **Version**: `1.2.0`  
> **Game**: *Probably Stolen*（《深空當鋪：可能是偷的》, Steam AppID `4348910`）  
> **Steam Workshop**: [Workshop #3852826646](https://steamcommunity.com/sharedfiles/filedetails/?id=3852826646)  
> **License**: [MIT License](./LICENSE)

---

## 功能介紹（繁體中文）

雙擊擁有的上鎖物資箱或報廢機器內的刷卡鎖、螺絲組、結構面板、檢修蓋板、電線、防拆裝置與卡死模組即可一鍵處理，不用再來回翻倉庫拖曳門禁卡與拆解工具：

- **雙擊開上鎖箱 ＆ 報廢機器「刷卡鎖」**：自動搜尋店內對應門禁卡（優先消耗贓物熱度與違禁等級最高的實體卡，相容可疊鑰匙卡 `KeycardStack`）或新版「空白門禁卡（已破解）」認證次數（即使將破解卡常駐放在垃圾桶供地下交易使用或放在閒置密碼解序器內也可感應）。
- **雙擊切割「結構面板」＆ 撬開「檢修蓋板」自動收納**：擁有「廢鐵壓縮機」或「電漿切割機」時雙擊結構面板直接切除；優先使用有空間的廢鐵壓縮機，連雙擊撬開檢修蓋板掉出的廢鐵也會一併自動壓縮收納。
- **雙擊剪斷「電線」**：擁有「捲線器」或「剪線鉗」時雙擊電線直接剪斷（優先使用有空間的捲線器自動收納電線，並自動遵循捲線器目前的「整串剪斷／逐段剪斷」切換狀態）。
- **雙擊拆除「螺絲組」與「防拆裝置」**：擁有「零件收納盒」或「螺絲起子」時雙擊螺絲或防拆裝置直接拆除，優先將螺絲與電子零件自動收進有空間的零件收納盒。
- **雙擊拔除「卡死模組」**：擁有「模組提取器」時雙擊卡死模組原地解除卡死（優先使用無限次數的高階提取器，其次消耗剩餘次數較少的基礎提取器）。
- **預設不作弊、保留原版解謎挑戰（另附可選防爆保護開關）**：預設完全遵循原版防拆電路規則（剪錯活線或未斷電強拆防拆裝置仍會引爆自毀）；若想避免手滑炸機，亦可在模組設定手動開啟「防拆警報防爆保護」（預設關閉）。每項功能皆可獨立開關，支援繁體中文、簡體中文與英文。

---

## Features (English)

Double-click owned locked crates or ruined-machine Card Swipers, screws, structural panels, access panels, wires, anti-tamper devices, and stuck modules to handle them instantly—no more hunting through storage to drag keycards or tools:

- **Locked Crates, Card Swipers & Hacked Blank Keycards**: Consumes stolen physical keycards with highest heat first (`KeycardStack` compatible) or stored department charges from your Hacked Blank Keycard (including cards parked in the Trashcan for Underground Exchange deals or idle in a Desequencer).
- **Double-Click Structural & Access Panels**: Cuts structural panels automatically when you own a Scrap Compactor or Plasma Cutter, preferring a Scrap Compactor with room so salvaged scrap metal packs automatically (including when prying open unfrozen access panels).
- **Double-Click Wires**: Cuts wires automatically when you own a Wire Spooler or Wire Cutter, preferring a Wire Spooler with room and respecting its connected-run / single-wire mode toggle.
- **Double-Click Screws & Anti-Tamper Devices**: Removes screws and extracts anti-tamper devices when you own a Parts Organizer or Screwdriver, preferring a Parts Organizer with room to auto-pack screws and electronic parts.
- **Double-Click Stuck Modules**: Unsticks modules in place using an owned Module Extractor (prefers infinite-use Advanced Module Extractors first, then Basic Module Extractors with fewer remaining uses).
- **Fair Vanilla Defaults + Optional Blast Guard**: Preserves vanilla puzzle rules by default (cutting the wrong live wire or extracting an armed anti-tamper still triggers it), while offering an optional **Anti-Tamper Blast Guard** toggle in Mod Settings (off by default). Every feature can be toggled independently. Supports English, Traditional Chinese, and Simplified Chinese.
