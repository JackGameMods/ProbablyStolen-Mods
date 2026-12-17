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
2. **Supported Bays, Cross-Merge & 2-in-1 Layouts**: Verifies all 12 supported bays (9 vanilla: `storage_bay`, `storage_bay_large`, `storage_bay_gun`, `storage_bay_chem`, `hypertech_bay`, `machine_bay`, `machine_bay_ext`, `smuggler_bay` `5×5 → 10×5`, `smuggler_bay_mod` `8×8 → 16×8`; plus 3 Brewing Expansion bays: `be_xuxu_mini_storage` `12×20 → 24×20`, `be_multi_storage` `15×20 → 30×20`, `be_compact_smuggler_bay` `12×12 → 24×12`), bidirectional cross-merge between `be_multi_storage` and `be_compact_smuggler_bay`, rejection of direct drag-to-merge between `smuggler_bay` and `smuggler_bay_mod` (upgrading requires Underground Exchange `smuggler_barter`), allowance of `2合1` & merging on bays stored inside the shop Trashcan (`trashcanInvElement`), container-swallowing blocker (`ShouldBlockInsertingBayIntoContainer` on `MayHaveValidInventorySlot`), hidden-smuggler bay classification (`IsHiddenSmugglerSupportedBay`), and unsupported bay/bag rejections (`makeshift_storage_bay`, `smuggler_bay_mini`, `be_sakura_bag`, `backpack_large`).
3. **Half-Locked & Second-Half-Only Shape Generation**: Verifies `BuildHalfLockedShape` and `BuildSecondHalfOnlyShape` cell coordinates for horizontal (`machine_bay`: 6×8 → 12×8, `smuggler_bay`: 5×5 → 10×5, `smuggler_bay_mod`: 8×8 → 16×8, `be_xuxu_mini_storage`: 12×20 → 24×20) and vertical (`storage_bay_large`: 17×10 → 17×20) expansions.
4. **TagState Persistence Semantics (v1.0.0 Machine Bay Item Loss Regression)**:
   - Reproduces and documents the game's `TagState` behavior: assigning `valueInt = 1` without `Enable()` leaves `valueEnabled == false`, causing `StorageExpansionHelper.GetExtraTabs()` (which gates on `GameItem.IsTag()`) to return `0` on reload and `SaveManager.DecodeNodesInternal` to drop all child items in `Inv ID >= 2` (`Warning, child item load failure`).
   - Verifies `Enable().SetInt(1)` and `Disable().SetInt(0)` semantics.
5. **Compiled IL Regression Audit**:
   - Verifies `Assembly-CSharp.dll`'s `StorageExpansionHelper.GetExtraTabs` still gates on `GameItem.IsTag(string)`.
   - Asserts `BayMergeCore.SetExtraTabsTag` calls `TagState.Enable()`, `TagState.SetInt(int)`, and `TagState.Disable()`.
   - Asserts `BayMergeCore.SetPageTiers` calls `TagState.Enable()`, `TagState.SetString(string)`, and `TagState.Disable()`.
   - Asserts `Patch_StorageExpansionHelper_RestoreTabs.Prefix` includes the legacy v1.0.0 recovery fallback (`GetTagReadonly` + `GetInt()` + `SetExtraTabsTag`) and invokes `AddTabs` + `ApplyPageShapes` before child items decode.
   - Asserts `TryTransferItemForPageMerge` never overwrites `SlotMarker.numTransfer` and checks `SlotMarker.IsValid()` (no stack-cap bypass).
   - Asserts `ExecutePageMerge` separates second-half placement (`BuildSecondHalfOnlyShape`), performs atomic rollback (`RollbackPageMergeTransfers`), destroys detached `oldRoot` GameObjects, preserves `PixelWindow` scale, and syncs `GameItem.CONTENT_TABS_STRING`.
   - Asserts `CanMergeBays` blocks stolen/clean mixing, counter/locked/appraising bays, and destroyed/detached bays; `ExecuteMerge` supports cross-geometry / upgrade transfer (`smuggler_bay` ↔ `smuggler_bay_mod` and `be_multi_storage` ↔ `be_compact_smuggler_bay`) with atomic rollback on overflow and preserves higher stolen heat when merging two stolen bays.
   - Asserts `Patch_GameItem_MayHaveValidInventorySlot` and `Patch_GameGridInventory_MayHaveValidInventorySlot` call `ShouldBlockInsertingBayIntoContainer` so dragging compatible bays onto smuggler-based containers opens the merge dialog instead of swallowing the dragged bay inside the container.
   - Asserts `Patch_ExchangeBarter_TryAccept` and `UpgradeSmugglerBayToModified` preserve all expanded tabs, `2合1` tiers, custom names, invested value, and stored items at full `8×8` / `16×8` modified dimensions when upgrading `smuggler_bay` via Underground Exchange (`smuggler_barter`).
   - Asserts `AddTabs` preserves `PixelWindow` scale and copies/sets `GameInventory.identifier` (`"smuggler_bay"`) so hidden smuggler bays evade Security raids across all tabs (`ApplyPageShapes` also self-heals `GameInventory.identifier`), `GetKitTabs` supports `smuggler_bay`, `smuggler_bay_mod`, and all 3 Brewing Expansion bays, `CanExpand.Prefix` and `Expand.Prefix` fall through (`return true`) for unsupported third-party bays, `HookMachineBaySpriteCallbacks` appends via `Delegate.Combine`, `IsTraditionalChineseModActive` recognizes both `seacucu.zh-tw` and `jackgamemods.zh_tw`, and `Expand.Prefix` calls `AddTabs` before `SetExtraTabsTag`.
6. **Harmony Signature Audit**: Verifies all 13 `[HarmonyPatch]` classes target valid methods in `Assembly-CSharp.dll` with exact parameter name matches.
