# 櫥窗拒絕銷贓暗燈 | Reject Fence Lamp

> **Author**: `JackGameMods`  
> **Version**: `1.2.1`  
> **Game**: *Probably Stolen*（《深空當鋪：可能是偷的》, Steam AppID `4348910`）  
> **Steam Workshop**: [Workshop #3852791631](https://steamcommunity.com/sharedfiles/filedetails/?id=3852791631)  
> **License**: [MIT License](./LICENSE)

---

## 功能介紹（繁體中文）

在牆上展示櫥窗正下方安裝一組 **3 盞「拒絕暗號燈」**，讓你可以隨時決定今天要不要接待特定類型的銷贓人：

- **獨立控制三種銷贓人**：
  - **1 號燈**：食物竊賊（Food Thief）
  - **2 號燈**：慣竊（Petty Thief）
  - **3 號燈**：職業大盜（Professional Thief）
- **點亮即拒絕，不減少每日客流量**：點亮哪一盞紅燈，該類銷贓人就不會再進店，並會**自動改抽其他正常顧客補位**，完全不會減少每日來客數。
- **即時撤回待進店佇列**：營業途中點亮紅燈時，當天排隊中尚未進門的對應銷贓人也會立即撤回換人。
- **自動跟隨大／小櫥窗與微調位置**：開關盒會自動對齊大／小櫥窗位置，也可在模組設定中同步開關或微調水平／垂直座標。
- 支援繁體中文、簡體中文與英文。

---

## Features (English)

Mounts a **3-bulb signal switchbox** directly below your wall showcase so you can choose which thief/fence types you want to turn away:

- **Individual Controls for All 3 Fence Types**:
  - **Lamp 1**: Food Thief
  - **Lamp 2**: Petty Thief
  - **Lamp 3**: Professional Thief
- **Block Without Losing Customers**: Lit red lamps prevent matching fence types from spawning and **automatically reroll them into normal customers**, keeping your daily foot traffic intact.
- **Instant Queue Purge**: Turning on a lamp mid-day immediately removes matching fences from the remaining queue before they enter.
- **Responsive Placement**: Automatically follows both small and large showcase layouts, with optional horizontal/vertical offset sliders in mod settings.
- Supports English, Traditional Chinese, and Simplified Chinese.

---

## Building from Source

```powershell
# Compile & audit
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Audit

# Compile, audit & deploy to Probably Stolen\Mods\RejectFenceLamp
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Audit -Deploy
```
