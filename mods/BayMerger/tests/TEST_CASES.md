# BayMerger Acceptance & Regression Test Cases

Run via:
```powershell
powershell -ExecutionPolicy Bypass -File ".\tests\run-tests.ps1"
```
(Or across the whole monorepo via `..\..\run-all-tests.ps1 -Mod BayMerger`.)

---

## Phase 1: Build & ModScanner Security Audit
- Compiles `src/BayMerger.cs` via `.NET Framework 4.0 csc.exe` (`/noconfig /nostdlib`).
- Runs `Probably Stolen`'s `ModScanner.Scan` and asserts all 5 metrics are clean:
  - `Capabilities` == empty
  - `DeprecatedCapabilities` == empty
  - `Pending.Count` == 0
  - `Findings.Count` == 0
  - `HardFlags.Count` == 0

## Phase 2: Package Hygiene, UTF-8 Integrity & Localization Parity
- Verifies `Mod/` contains no stray `.bak`, `.cs`, `.pdb`, `.exe`, or extra `.dll` files.
- Validates `Mod/manifest.xml` schema (`jackgamemods.bay_merger`, `BayMerger.dll`, `<Capabilities />`) and asserts **zero UTF-8 mojibake**.
- Verifies 100% key parity across `en.csv`, `zh-TW.csv`, and `zh.csv`.

## Phase 3: Unit, Save/Load Persistence Regression & IL Audit (`BayMergerTests.cs`)
1. **Live Guards**: `ModEntry.MOD_ID` and null-safety of `SetExtraTabsTag`, `SetPageTiers`, `GetPageTiers`, `CanMergeBays`, `ApplyPageShapes`, and `AddTabs`.
2. **Supported Bays & 2-in-1 Layouts**: Verifies all 7 supported bays (`storage_bay`, `storage_bay_large`, `storage_bay_gun`, `storage_bay_chem`, `hypertech_bay`, `machine_bay`, `machine_bay_ext`), grid sizes, 2-in-1 expanded dimensions, and unsupported bay rejections (`smuggler_bay`, `backpack_large`).
3. **Half-Locked Shape Generation**: Verifies `BuildHalfLockedShape` cell coordinates for horizontal (`machine_bay`: 6×8 → 12×8) and vertical (`storage_bay_large`: 17×10 → 17×20) expansions.
4. **TagState Persistence Semantics (v1.0.0 Machine Bay Item Loss Regression)**:
   - Reproduces and documents the game's `TagState` behavior: assigning `valueInt = 1` without `Enable()` leaves `valueEnabled == false`, causing `StorageExpansionHelper.GetExtraTabs()` (which gates on `GameItem.IsTag()`) to return `0` on reload and `SaveManager.DecodeNodesInternal` to drop all child items in `Inv ID >= 2` (`Warning, child item load failure`).
   - Verifies `Enable().SetInt(1)` and `Disable().SetInt(0)` semantics.
5. **Compiled IL Regression Audit**:
   - Verifies `Assembly-CSharp.dll`'s `StorageExpansionHelper.GetExtraTabs` still gates on `GameItem.IsTag(string)`.
   - Asserts `BayMergeCore.SetExtraTabsTag` calls `TagState.Enable()`, `TagState.SetInt(int)`, and `TagState.Disable()`.
   - Asserts `BayMergeCore.SetPageTiers` calls `TagState.Enable()`, `TagState.SetString(string)`, and `TagState.Disable()`.
   - Asserts `Patch_StorageExpansionHelper_RestoreTabs.Prefix` includes the legacy v1.0.0 recovery fallback (`GetTagReadonly` + `GetInt()` + `SetExtraTabsTag`) and invokes `AddTabs` + `ApplyPageShapes` before child items decode.
6. **Harmony Signature Audit**: Verifies all 9 `[HarmonyPatch]` classes target valid methods in `Assembly-CSharp.dll` with exact parameter name matches.
