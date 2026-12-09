# 桌面香水快捷按鈕 | Desk Perfume Button

> **Author**: `JackGameMods`  
> **Version**: `1.2.5`  
> **Game**: *Probably Stolen*（《深空當鋪：可能是偷的》, Steam AppID `4348910`）  
> **Steam Workshop**: [Workshop #3852791583](https://steamcommunity.com/sharedfiles/filedetails/?id=3852791583)  
> **License**: [MIT License](./LICENSE)

---

## 功能介紹（繁體中文）

在櫃檯電話下方新增立體香水瓶快捷按鈕列，省去每次開倉庫翻找香水的麻煩：

- **自動偵測倉庫與走私暗格**：只要店內倉庫（或走私暗格）持有尚有使用次數的香水，就會依持有種類自動顯示對應的立體香水瓶與總剩餘次數。
- **支援全部 3 款香水**：
  - **費洛蒙香水（+25%）**
  - **自動回充香水（+15%）**
  - **神經活性香水（+15%）**
- **點擊一下立即噴灑**：顧客到訪時點一下對應香水瓶即可直接噴灑並播放噴霧特效，自動消耗剩餘次數最少的瓶子（自動回充香水免費回充免浪費）。
- **彈性位置與大小設定**：可在模組設定中微調水平／垂直位置、香水瓶縮放比例（30%～120%），並可獨立開關是否搜尋走私暗格內的香水。
- 支援繁體中文、簡體中文與英文。

---

## Features (English)

Adds quick-spray standing perfume bottles directly below the counter phone so you never have to dig through storage mid-negotiation:

- **Automatic Inventory Detection**: Automatically displays standing perfume bottles and total remaining charges whenever usable perfumes are stored in your warehouse (or Smuggler Bays).
- **Supports All 3 Perfume Types**:
  - **Pheromone Perfume (+25%)**
  - **Self-Refilling Neuroactive Perfume (+15%)**
  - **Neuroactive Perfume (+15%)**
- **One-Click Spray**: Click a bottle while a customer is at the counter to spray immediately with a mist animation, automatically consuming from the lowest-charge bottle first.
- **Customizable Layout**: Adjust horizontal/vertical offset, bottle scale (30%–120%), and whether to include contraband perfumes stored in Smuggler Bays from the in-game mod settings.
- Supports English, Traditional Chinese, and Simplified Chinese.

---

## Building from Source

```powershell
# Compile & audit
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Audit

# Compile, audit & deploy to Probably Stolen\Mods\DeskPerfumeButton
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Audit -Deploy
```
