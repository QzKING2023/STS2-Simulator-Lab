# STS2 0.114.0 & Core Mod Library API Delta Survey (vs. 0.113.1 Baseline)

- **Wayfinder Map:** [#58](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/58)
- **Research Ticket:** [#59](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/59)
- **Date:** 2026-11-28
- **Method:** Read-only metadata/PE reflection (`System.Reflection.Metadata` / `PEReader`), SHA-256 verification, scratch compile check of `tools/native-run` against `0.114.0`, and upstream GitHub release/commit inspection (`Alchyr/BaseLib-StS2`, `BAKAOLC/STS2-RitsuLib`, `FuYnAloft/MinionLib`). No game binary or decompiled source was copied into the repository.

---

## 1. Executive Summary

1. **Game binary delta is isolated to `sts2.dll` and `release_info.json`**: Across the 21 locked `0.113.1` game inputs in `.build/pinned-inputs/sts2-0.113.1/input-lock.json`, **`GodotSharp.dll` (`4.5.1`), `0Harmony.dll` (`2.4.2.0`), `Sentry*.dll`, `Steamworks.NET.dll`, and all 19 other managed/native runtime DLLs are byte-for-byte identical** in local `0.114.0`. Only `release_info.json` and `data_sts2_windows_x86_64/sts2.dll` changed.
2. **Four breaking `sts2.dll` API changes in `0.114.0` affect Mods and precompiled IL**:
   - `CardModel.UpgradeInternal()` -> `UpgradeInternal(bool silent = false)` and `DowngradeInternal()` -> `DowngradeInternal(int downgradeAmount = 1)` (source-compatible via default parameters, **IL-breaking for `0.113.x` binaries**).
   - `NHotkeyManager` push/remove binding methods now require a `Godot.Node owner` argument; `ClearHotkeys()` was removed and `GetPrioritized*` became `GetFiring*`.
   - Combat damage/block internals (`Creature.LoseHpInternal`, `Creature.DamageBlockInternal`, `CreatureCmd.GetDamageResults`/`ApplyDamageResults`, `HardToKillPower`) were refactored around `DamageResults`, `HpLossResult`, and `dryRun`.
   - `AttackCommand.Execute` async body moved to private `AttackCommand.ExecuteInternal(PlayerChoiceContext)`.
3. **Core Mod Library readiness on `0.114.0` is split**:
   - **`STS2-RitsuLib` (Workshop `3747602295`)**: **Ready.** Locally updated to `v0.6.16` with an explicit `compat/0.114.0/` variant whose `1,794` `sts2` member references all resolve cleanly against `0.114.0`.
   - **`BaseLib` (Workshop `3737335127`)**: **Not yet updated.** Local Workshop and upstream GitHub are still `v3.4.8` (`2026-11-12`), containing 3 broken `0.113.x` `sts2` member references (`CardModel.UpgradeInternal()`, `NHotkeyManager.PushHotkeyPressedBinding`, `NHotkeyManager.RemoveHotkeyPressedBinding`).
   - **`MinionLib` (Workshop `3747595039`)**: **Upstream fixed, Workshop stale.** Upstream commit `42125c46` (`2026-11-26`) adapted `MinionGuardianOwnerDamageSuppressPatch` from `Creature.LoseHpInternal(decimal, ValueProp)` (removed in `0.114.0`) to `CreatureCmd.GetDamageResults`, but local Workshop is still `v0.7.0` (`bb3e420e`), whose Harmony target fails to bind on `0.114.0`.
4. **`NativeRun` and `HeadlessGodot` compile and align cleanly, with hardcoded version/variant paths to update**:
   - `tools/native-run` compiles with **0 errors** against `0.114.0` `sts2.dll`, and every Harmony/reflection target in `GameBootstrap.cs`, `HeadlessGodot.cs`, `NativeHost.cs`, `NativeLifecycle.cs`, and `NativeFoundationModLoop.cs` matches `0.114.0` with unchanged arity.
   - `HeadlessGodot` needs **no** new `GodotSharp` patches (`GodotSharp.dll` is unchanged; `sts2.dll` added only `DisplayServer.WindowMoveToForeground` and `InputEventAction.set_Strength`, neither hit headlessly).
   - `ModWorker` / `ModCatalogParser` and `MinionNativeModLoop` have RitsuLib variant-assembly (`shared/*.dll`) and hardcoded `0.111.0` path coupling that must be addressed for `0.114.0` workbench runs.

---

## 2. Local Environment & Binary Inventory (0.113.1 vs. 0.114.0)

### 2.1 Installed STS2 Game Identity

Primary sources: `<SteamLibrary>/steamapps/common/Slay the Spire 2/release_info.json`, `<SteamLibrary>/steamapps/appmanifest_2868840.acf`, and `.build/pinned-inputs/sts2-0.113.1/input-lock.json` (`docs/reports/phase0-1-01131-freeze.md`).

| Field | `0.113.1` Baseline (Pinned) | `0.114.0` Local Install (`public-beta`) |
| --- | --- | --- |
| `version` | `v0.113.1` | `v0.114.0` |
| `commit` | `d09d48e5` | `a7b9a9c0` |
| `branch` | `v0.113.1` (pinned) | `v0.114.0` |
| `date` | — | `2026-11-25T01:08:25+00:00` |
| `main_assembly_hash` | `358281912` | `-1918903744` |
| Steam `buildid` | `26660232` (snapshot ACF) | `26909018` |
| `release_info.json` bytes / SHA-256 | `149` / `8157f563549c40a03ac60487954b3d3fd6c1177a089d0d4097105d525e776ae6` | `151` / `3a41b8d7982cd800a93b7363e5b3c11043d8acb0a0979ae717547675d17dfce1` |
| `sts2.dll` bytes / SHA-256 | `10,648,064` / `62ecbe91093e1fa862de4329aac865209dc297804caf0f0520d92d8c0b4a9c3` | `10,700,288` / `ddceb87905b6096deb7be975922e24a53992453675df26df545b1c46b1826c5d` |
| `sts2.dll` MVID / TypeDefs | `9d417b39-1d40-4fc7-b993-28acdc29e151` / `9,371` | `5ea39e07-070b-4c4e-a0a4-4ba0e29ff9a5` / `9,397` |

### 2.2 Runtime & Third-Party Assemblies

Comparing the 21 locked files in `.build/pinned-inputs/sts2-0.113.1/input-lock.json` against `<SteamLibrary>/steamapps/common/Slay the Spire 2`:

- **Unchanged (19 / 21 locked files, identical SHA-256):**
  - `data_sts2_windows_x86_64/GodotSharp.dll` (`4.5.1.0`, `5,613,568` bytes, SHA-256 `0e4897ecdfb31456a97c7d8028dfb8d7dbdc632e2f73fc9b438d7b266a139289`)
  - `data_sts2_windows_x86_64/0Harmony.dll` (`2.4.2.0`, `2,328,064` bytes, SHA-256 `ef1898322c9f5c86dc1b0758b272a9c440823b4a41ca9a0b82a3aa6b3d206387`)
  - `Sentry.dll`, `Sentry.Godot.dll`, `Steamworks.NET.dll`, `SmartFormat.dll`, `SmartFormat.ZString.dll`, `JetBrains.Annotations.dll`, `MonoMod.Backports.dll`, `MonoMod.ILHelpers.dll`, `SharpGen.Runtime.dll`, `SharpGen.Runtime.COM.dll`, `Vortice.DirectX.dll`, `Vortice.DXGI.dll`, `Vortice.Mathematics.dll`, `System.IO.Hashing.dll`
  - Root native DLLs: `libGodotFmod.windows.template_release.x86_64.dll`, `libsentry.windows.release.x86_64.dll`, `libspine_godot.windows.template_release.x86_64.dll`
- **Additional files observed in `0.114.0` `data_sts2_windows_x86_64/`:** `sts2.deps.json` (`.NETCoreApp,Version=v9.0/win-x64`, `Microsoft.NETCore.App` `9.0.7`), `sts2.runtimeconfig.json`, `sts2.xml` (`6,127,465` bytes), `Sentry.Godot.xml`, `steam_api64.dll`, and the `.NET 9.0.7` runtime pack DLLs (`coreclr.dll`, `hostfxr.dll`, `System.*.dll`).
- **`sts2.dll` AssemblyReferences:** Zero version or dependency changes between `0.113.1` and `0.114.0`.

---

## 3. `sts2.dll` API & Schema Deltas (`0.113.1` -> `0.114.0`)

Primary source: PE metadata diff of `0.113.1` `sts2.dll` vs. `0.114.0` `sts2.dll` (total: `217` added types including compiler-generated async state machines, `191` removed types, and member changes across ~80 types).

### 3.1 Breaking / High-Impact Gameplay & Framework APIs

1. **`CardModel` Upgrade/Downgrade Signatures & Bulk Reset**
   - `MegaCrit.Sts2.Core.Models.CardModel`:
     - `void UpgradeInternal()` -> `void UpgradeInternal(bool silent = false)` (parameter `silent` has `Boolean` default value).
     - `void DowngradeInternal()` -> `void DowngradeInternal(int downgradeAmount = 1)` (parameter `downgradeAmount` has `Int32` default value).
     - Added `void RemoveAllUpgradesInternal()` and `CardCmd.RemoveAllUpgrades(CardModel)`.
   - **Impact:** Source code compiling against `0.114.0` with zero arguments (`card.UpgradeInternal()`) still compiles cleanly because of the optional parameters, **but precompiled `0.113.x` Mod DLLs emit 0-arg `callvirt` IL that throws `MissingMethodException` at runtime on `0.114.0`**.

2. **`NHotkeyManager` & `Binding` Ownership Refactor**
   - `MegaCrit.Sts2.Core.Nodes.CommonUi.NHotkeyManager`:
     - `PushHotkeyPressedBinding(string, Action, long)` -> `PushHotkeyPressedBinding(string hotkey, Godot.Node owner, Action action, long sequence = ...)`
     - `PushHotkeyReleasedBinding(string, Action, long)` -> `PushHotkeyReleasedBinding(string hotkey, Godot.Node owner, Action action, long sequence = ...)`
     - `RemoveHotkeyPressedBinding(string, Action)` -> `RemoveHotkeyPressedBinding(string hotkey, Godot.Node owner, Action action)`
     - `RemoveHotkeyReleasedBinding(string, Action)` -> `RemoveHotkeyReleasedBinding(string hotkey, Godot.Node owner, Action action)`
     - `GetPrioritizedPressedBinding(string)` / `GetPrioritizedReleasedBinding(string)` -> `GetFiringPressedBinding(string)` / `GetFiringReleasedBinding(string)`
     - Removed `ClearHotkeys()`; `_blockingScreens` changed from `Dictionary<Godot.Node, Action>` to `List<Godot.Node>`; added `HasBlockingScreen(Node)`, `BlockingScreens`, `PruneFreed()`, `PruneFreedBlockingScreens()`.
     - `NHotkeyManager+Binding` ctor changed from `(long, Action)` to `(long, Godot.Node, Action)` with `Owner` property.
   - **Impact:** Direct `MissingMethodException` for any Mod library (`BaseLib v3.4.8`, older `RitsuLib` UI/settings code) calling the old hotkey APIs without a `Node` owner or reflection shim.

3. **Combat Damage, Block & Osty/Guardian Deferral Pipeline**
   - `MegaCrit.Sts2.Core.Entities.Creatures.Creature`:
     - `DamageResult LoseHpInternal(decimal, ValueProp)` -> `HpLossResult LoseHpInternal(decimal amount, bool dryRun = false)` (new type `MegaCrit.Sts2.Core.Entities.Creatures.HpLossResult`).
     - `decimal DamageBlockInternal(decimal, ValueProp)` -> `decimal DamageBlockInternal(decimal amount, ValueProp props, bool dryRun = false)`.
     - Added `bool IsAttacking` property.
   - `MegaCrit.Sts2.Core.Commands.CreatureCmd`:
     - Added `DamageResults GetDamageResults(IRunState, ICombatState, Creature, decimal, ValueProp, Creature, CardModel, CardPlay)` (new type `DamageResults`), `Task ApplyDamageResults(IRunState, ICombatState, DamageResults)`, and `List<DamageResult> GetDamageResultsPreview(...)`.
   - `MegaCrit.Sts2.Core.Models.Powers.HardToKillPower`:
     - Removed `ModifyDamageCap(...)` and `AfterModifyingDamageAmount(CardModel)`.
     - Added `ModifyHpLostBeforeOstyLate(Creature, decimal, ValueProp, Creature, CardModel)` and `AfterModifyingHpLostBeforeOsty()`.
   - **Impact:** Mods patching `Creature.LoseHpInternal(decimal, ValueProp)` (e.g., `MinionLib v0.7.0`) or `HardToKillPower` damage hooks break at Harmony target resolution or damage-deferral semantics.

4. **`AttackCommand` Async Implementation Split**
   - `MegaCrit.Sts2.Core.Commands.Builders.AttackCommand`:
     - Added `private Task ExecuteInternal(PlayerChoiceContext)` (async state machine `AttackCommand+<ExecuteInternal>d__92`).
   - **Impact:** Harmony async-state-machine transpilers targeting `AttackCommand.Execute` no longer intercept the per-hit damage loop unless retargeted to `AttackCommand.ExecuteInternal` (verified in `RitsuLib` commit `cbb0af3f`).

5. **Relic Picking, Hooks, Events, and Content Additions/Removals**
   - `Hook` & `AbstractModel`: added `Hook.BeforeActEntered(IRunState)` and `AbstractModel.BeforeActEntered()`.
   - `PickRelicAction` ctor, `NetPickRelicAction`, and `TreasureRoomRelicSynchronizer.OnPicked` gained `int roundIndex`; `TreasureRoomRelicSynchronizer` added `FlushBufferedVotes()`, `VoteForDummyPlayers()`, `BufferedVote`, `_currentRound`, `_rounds` (replacing `_roundsLeft`).
   - `EventModel`: added `void FinishAfterFault()`.
   - `CloneRestSiteOption` gained `IsEnabled`; `MegaCrit.Sts2.Core.Models.Enchantments.Clone` gained `TryModifyRestSiteOptions` (removed from `PaelsGrowth`).
   - `MegaCrit.Sts2.Core.Multiplayer.NetSingleplayerGameService`: added `SimulateConnectionLost(NetErrorInfo)`.
   - Fool/Arrow & card adjustments: removed `ArrowSlot.DestroyAfterImpaled`, `ArrowStatus.Destroyed`, `ArrowCmd.DestroyArrow`, `ImpaledPower.ForceRemoveArrow`, `QuietusPower.AfterArrowShot`, `MelodyCmd.MelodyCardsPlayedThisTurn`, `RapidShot`, `TrickShot.GetResultLocationForCardPlay`; added `Optimism`, `TwinShot`, `FreeCardPower`, `LagavulinMatriarchBoss.CustomBgm`.

### 3.2 Save, Migration & Schema Changes

- Added migration classes `ProgressSaveV24ToV25`, `RunHistoryV11ToV12`, `SerializableRunV21ToV22` (`IMigrationSubtypes` grew from `_t23` to `_t26`).
- Added `MegaCrit.Sts2.Core.Saves.Migrations.Shared.SharedMigrationHelper.v114Renames` (`IReadOnlyDictionary<string, string>`).
- Added `UnmarkFtueAsComplete(string)` on `ProgressState`, `ProgressSaveManager`, and `SaveManager`; added `CloudSaveStore.CountLocalOnlyFiles(string)` and `SyncCloudToLocalDirectory(string, bool)` (replacing 1-arg overload).
- **Modding schemas (`ModManifest`, `ModSettings`, `ModManager`):** Zero type/field/method schema changes between `0.113.1` and `0.114.0`.

### 3.3 Godot UI & `GodotSharp` Surface Changes

- `MegaCrit.Sts2.Core.Nodes.Ftue.NFtue`: constructor changed from `public` to `protected`; added `protected string SeenOnShowId` (propagated across all `N*Ftue` subclasses).
- `MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NSubmenu`: added `SubmenuClosed` signal (`SignalName.SubmenuClosed`).
- `MegaCrit.Sts2.Core.Nodes.NGame`: `LaunchMainMenu(bool)` changed from `private` to `internal`.
- `GodotSharp` member references inside `sts2.dll` (scanned by `GodotNativeApiDependencyPredictor`):
  - `0.113.1`: `227` types (`19` adapted), `1,075` members (`82` adapted).
  - `0.114.0`: `227` types (`19` adapted), `1,077` members (`82` adapted).
  - **Only 2 newly referenced `GodotSharp` members in `0.114.0`**: `Godot.DisplayServer.WindowMoveToForeground` and `Godot.InputEventAction.set_Strength`.

---

## 4. Core Mod Library Status (`BaseLib`, `RitsuLib`, `MinionLib`)

Local Workshop state (`<SteamLibrary>/steamapps/workshop/appworkshop_2868840.acf`): `NeedsUpdate=0`, `NeedsDownload=0`, `LastBuildID=26909018` (compared against frozen `0.113.1` baseline `local-mods/workshop-snapshot-20261116-082333.manifest.json` and upstream GitHub repositories).

| Library (Workshop ID) | `0.113.1` Snapshot | Local Workshop (2026-11-28) | Upstream GitHub Latest | `0.114.0` Compatibility Status |
| --- | --- | --- | --- | --- |
| **`STS2-RitsuLib`** (`3747602295`) | `v0.6.14` (`0.107.1`, `0.111.0`, `0.113.0`) | **`v0.6.16`** (`compat/0.114.0` added `2026-11-28`) | `v0.6.16` (`2026-11-25`, `cbb0af3f` + `d1e06656`) | **READY.** All `1,794` `sts2` member refs in `compat/0.114.0/STS2-RitsuLib.Runtime.dll` match `0.114.0`. |
| **`BaseLib`** (`3737335127`) + Helper | `v3.4.8` | `v3.4.8` (**byte-identical** to snapshot) | `v3.4.8` (`2026-11-12`, `6fc4adb7`) | **BROKEN ON `0.114.0`.** 3 `sts2` member refs fail signature match (`CardModel.UpgradeInternal()`, `NHotkeyManager.Push/RemoveHotkeyPressedBinding`). |
| **`MinionLib`** (`3747595039`) | `v0.7.0` (`min_game_version: 0.113.0`) | `v0.7.0` (**byte-identical** to snapshot) | `42125c46` (`2026-11-26`: *"adapt MinionLib to STS2 0.114"*) | **WORKSHOP STALE / BROKEN.** `v0.7.0` Harmony patches `Creature.LoseHpInternal(decimal, ValueProp)` (removed in `0.114.0`). Fixed in upstream `42125c46`. |

### 4.1 `STS2-RitsuLib` `0.6.16` Structural & API Details

- **Package layout:** `ritsulib-variants.manifest` (`schema: 2`) declares `shared/` (`STS2-RitsuLib.Shared.dll`, `STS2-RitsuLib.Ui.dll`, `STS2-RitsuLib.Settings.dll`, built against `Sts2ApiCompat=0.107.1`) and 4 `compat/<version>/` variants (`0.107.1`, `0.111.0`, `0.113.0`, `0.114.0`), plus root loader `STS2-RitsuLib.dll` (`STS2-RitsuLib.Loader` `1.0.0.0`) and `RitsuLib.References.props`.
- **Changes in `0.114.0` adaptation (`cbb0af3f`):**
  1. `build/RitsuLib.CompatDefines.targets` & `Compatibility.props`: added `0.114.0` target and `STS2_AT_LEAST_0_114_0` compile constant.
  2. `CardModelCapabilityPatches` & `RitsuDebugCardActions`: `UpgradeInternalPatch` retargeted to `[typeof(bool)]`, `DowngradeInternalPatch` retargeted to `[typeof(int)]` and transpiler updated for `CardEnergyCost.ResetForDowngrade` + secondary-resource/capability-var reset before replaying silent upgrades; `ResetCardToUpgradeLevel` uses `RemoveAllUpgradesInternal()` under `STS2_AT_LEAST_0_114_0`.
  3. `AttackCommandExecuteHitHookPatch`: retargeted async transpiler from `AttackCommand.Execute` to `AttackCommand.ExecuteInternal(PlayerChoiceContext)`.
  4. `Sts2HotkeyBindings` (new in `shared/`/`Ui`): runtime reflection delegate resolver supporting `(string, Node, Action, long)`, `(string, Action, long)`, and legacy `(string, Action)`.
- **Why `compat/0.113.0` cannot be reused directly:** PE scan of `compat/0.113.0/STS2-RitsuLib.Runtime.dll` (`v0.6.16`) against `0.114.0` `sts2.dll` flags 2 missing signatures (`CardModel.UpgradeInternal()` and `CardModel.DowngradeInternal()`).

### 4.2 `BaseLib` `v3.4.8` & `BaseLibCompatibilityHelper` Details

- `BaseLib.dll` (`v3.4.8.0`, MVID `a5354499-4a1f-43c8-9908-5d0f827bb473`, `862` types) + `BaseLibCompatibilityHelper.dll` (`v1.0.0.0`, `3` types) have **no** `compat/` directory structure.
- Against `0.114.0` `sts2.dll`, `BaseLib.dll` fails 3 `MemberReference` checks:
  1. `MegaCrit.Sts2.Core.Models.CardModel.UpgradeInternal()` (now `UpgradeInternal(bool silent = false)`)
  2. `MegaCrit.Sts2.Core.Nodes.CommonUi.NHotkeyManager.PushHotkeyPressedBinding(string, Action, long)` (now requires `Godot.Node owner`)
  3. `MegaCrit.Sts2.Core.Nodes.CommonUi.NHotkeyManager.RemoveHotkeyPressedBinding(string, Action)` (now requires `Godot.Node owner`)
- Note: The two content-registration patches invoked explicitly by `WatcherNativeModLoop.cs` and `KaguyaNativeModLoop.cs` (`BaseLib.Patches.Content.AddCustomCharacters` and `ModelDbSharedCardPoolsPatch`) are separate from UI hotkey/card-upgrade helpers, so minimal content loading may survive until a Mod triggers `UpgradeInternal` or `NHotkeyManager`; full `BaseLib` compatibility requires an upstream release or `adapter-rule` / clean-room repair.

### 4.3 `MinionLib` `v0.7.0` vs. Upstream `42125c46`

- All `224` static `MemberReference`s in `MinionLib.dll` `v0.7.0` exist in `0.114.0` `sts2.dll`, **but** `[HarmonyPatch(typeof(Creature), nameof(Creature.LoseHpInternal), typeof(decimal), typeof(ValueProp))]` on `MinionGuardianOwnerDamageSuppressPatch` targets a **removed overload** in `0.114.0` (where `LoseHpInternal` became `(decimal amount, bool dryRun = false)`).
- Upstream `FuYnAloft/MinionLib` commit `42125c46` (`2026-11-26`) updated `Directory.Build.props` (`Sts2Version=0.114.0`) and moved `MinionGuardianOwnerDamageSuppressPatch` to `[HarmonyPatch(typeof(CreatureCmd), "GetDamageResults")]` postfix (`DamageResults.unblockedRedirect` / `afterOstyHpLossModifiers2`).

*(Side note on other Workshop foundation/workbench tools: `CombatSolver` is at `v0.51.9` with `min_game_version: 0.113.0`; `RandomForeseer` is at `v0.16.1` with `lib/0.13.21` and `lib/0.16.1` (`min_game_version: 0.113.1`); `CrossVersionCompat` is at `v0.10.1` with payloads `0110`, `0111`, `0113`.)*

---

## 5. Impact Analysis: `NativeRun`, `ModWorker`, and `HeadlessGodot` Adapters

### 5.1 `NativeRun` (`tools/native-run/`)

1. **Compilation & Harmony/Reflection Seams — PASS against `0.114.0`:**
   - Scratch build of all `tools/native-run/*.cs` + `SimulatorLab.Core` against `0.114.0` `sts2.dll`, `GodotSharp.dll`, and `0Harmony.dll` succeeded with **0 errors** (6 pre-existing warnings).
   - Every `AccessTools` / reflection lookup in `GameBootstrap.cs`, `NativeHost.cs`, `NativeLifecycle.cs`, `NativeFoundationModLoop.cs`, `KaguyaNativeModLoop.cs`, and `WatcherNativeModLoop.cs` (`Logger`, `ConsoleLogPrinter`, `LocString`, `PreloadManager`, `NCombatRulesFtue.Create`, `MigrationRegistry.RegisterAllMigrations`, `NGame`, `PlatformUtil`, `ReflectionHelper._modTypes`, `ModManager`, `RunManager`, `ProgressSaveManager.SaveProgress`, `CombatManager.EndCombatInternal`/`IsCombatEnding`/`ProcessPendingLoss`, `RewardsCmd.OfferForRoomEnd`, `SteamStatsManager.RefreshGlobalStats`) was audited against `0.114.0` `sts2.dll` and **100% matched with unchanged arity**.
   - `build-native-run.ps1` requires **no structural changes** for `0.114.0`: all 21 runtime/native dependencies it copies (`sts2.dll`, `GodotSharp.dll`, `0Harmony.dll`, `Sentry*`, `Vortice*`, `SharpGen*`, `MonoMod*`, `SmartFormat*`, `Steamworks.NET.dll`, `System.IO.Hashing.dll`, `libGodotFmod*`, `libsentry*`, `libspine_godot*`) exist at the exact same paths, and its `native-cache-key/v2` already hashes `sts2.dll` and `release_info.json`.
   - `NativeReflections.cs` (lines 39 & 45) calls `DowngradeInternal()` and `UpgradeInternal()` without arguments; this compiles cleanly against `0.114.0` (`silent = false`, `downgradeAmount = 1`), **provided** `NativeRun` is built against `0.114.0` `sts2.dll` (do not run a `0.113.1`-compiled `NativeRun` binary against `0.114.0` `sts2.dll`).

2. **Specific `NativeRun` Coupling / Updates Needed for `0.114.0+`:**
   - **`tools/native-run/MinionNativeModLoop.cs` (lines 48–49, 224, 248):** Hardcodes `"compat/0.111.0/STS2-RitsuLib.dll"` and `"compat/0.111.0/STS2-RitsuLib.Runtime.dll"` (and `MinionStage9Constants.TargetGameVersion = "0.111.0"`). Must resolve the selected variant path from profile/config (e.g. `compat/0.114.0/`) and await Workshop `MinionLib` `>= 0.114.0` update (or use `NativeFoundationModLoop` config-driven loading).
   - **`tools/native-run/run-native-slice.ps1` (lines 9–11, 88, 188, 202) & `tools/native-run/Program.cs` (line 371):** When `-CanonicalProfilePath` is omitted, `run-native-slice.ps1` falls back to `0.111.0` / `41cef1ea` / `workshop-snapshot-20261106-163352`, and `Program.cs` emits literal `version="v0.111.0/41cef1ea"` in `native-header/v1`. Workbench `0.114.0` runs should supply a `0.114.0` `CanonicalProfilePath` and parameterize `Program.cs`'s header stamp from `sts2` / `release_info.json` or runtime metadata rather than hardcoding `v0.111.0/41cef1ea` (consistent with `docs/architecture/DEFENSE_BOUNDARY_POLICY.md` §三.1).
   - **`tools/native-run/NativeFoundationModLoop.cs` (line 1675):** `FoundationConfig.TargetGameVersion` defaults to `"0.111.0"` if omitted from the run config JSON; callers must pass `"0.114.0"` explicitly.
   - **Canonical input pin:** Neither `.build/pinned-inputs/sts2-0.114.0/` nor a frozen `0.114.0` Workshop snapshot exists in the repo yet. Note also that `BaseLib` (`v3.4.8`) and live Workshop `MinionLib` (`v0.7.0`) lack `0.114.0` fixes on Workshop at the time of inspection.

### 5.2 `ModWorker` & `SimulatorLab.Core/Mods/`

1. **RitsuLib `schema: 2` variant + `shared/` assembly resolution gap (`ModCatalog.cs` & `tools/mod-worker/Program.cs`):**
   - `ModCatalogParser.ParseVariants()` (`src/SimulatorLab.Core/Mods/ModCatalog.cs:444-454`) reads `ritsulib-variants.manifest` `variants[].compatTarget` and correctly discovers `compat/0.114.0`, **but only adds files under `compat/0.114.0/`** to `ModCompatibilityVariant.Files`. It ignores the manifest's `shared` array (`shared/STS2-RitsuLib.Shared.dll`, `shared/STS2-RitsuLib.Ui.dll`, `shared/STS2-RitsuLib.Settings.dll`) and root `STS2-RitsuLib.dll` (`STS2-RitsuLib.Loader`).
   - In `tools/mod-worker/Program.cs:368-369`, `GetApprovedFiles()` selects `variant?.Files ?? manifest.PackageFiles`. Consequently, when `STS2-RitsuLib` resolves to `compat/0.114.0`, `shared/*.dll` are **excluded from `approved`**, so `ModWorker` discovery (`ApprovedLoadContext`, `GodotNativeApiDependencyPredictor`) does not see or analyze `STS2-RitsuLib.Shared/Ui/Settings` alongside `compat/0.114.0`.
   - **Fix needed:** Include manifest `shared` assemblies (when declared in `variants.manifest` `schema: 2`) in the variant's approved file set, while keeping `STS2-RitsuLib.Loader` (`STS2-RitsuLib.dll` at package root) distinct from `compat/<ver>/STS2-RitsuLib.dll`.
2. **Default `TargetGameVersion` (`ModCatalog.cs:13`):** `ModCatalogConstants.TargetGameVersion` is `"0.111.0"`. New `0.114.0` callers must always pass a `CanonicalInputProfileV1` or explicit `targetGameVersion: "0.114.0"`.
3. **Foundation library compatibility status under `DependencyResolver`:** Because `DependencyResolver` falls back via `SelectionMode = "fallback-variant"` per `DEFENSE_BOUNDARY_POLICY.md` §三.5 when `compat/<target>` is absent, `BaseLib` (`v3.4.8`) and `MinionLib` (`v0.7.0`) pass static dependency closure on `0.114.0`, even though both have runtime `0.114.0` breaks (`MissingMethodException` / unpatched `LoseHpInternal` Harmony target). Compatibility preflight / workbench smoke runs for `0.114.0` must gate or track `BaseLib` (`> v3.4.8` needed) and `MinionLib` (`>= 42125c46` needed) explicitly rather than assuming static closure implies `0.114.0` runtime readiness.

### 5.3 `HeadlessGodot` (`tools/native-run/HeadlessGodot.cs`, `GodotNativeTripwire.cs`, `GodotNativeApiDependencyPrediction.cs`)

- **No breaking changes.** `GodotSharp.dll` (`4.5.1.0`) is byte-for-byte identical between `0.113.1` and `0.114.0`.
- All 24 adapted `GodotSharp` types in `HeadlessGodot` (`HeadlessGodotAdaptationCatalog.AdaptedTypes`) and `GodotNativeTripwire` (`Godot.NativeInterop.NativeFuncs._unmanagedCallbacks`) remain identical.
- `sts2.dll` `0.114.0` added only 2 new `GodotSharp` member references (`Godot.DisplayServer.WindowMoveToForeground`, `Godot.InputEventAction.set_Strength`), both display/input-UI calls not exercised in headless execution.
- `STS2-RitsuLib.Ui` + `Settings` + `Runtime-0.114.0` add `Sts2HotkeyBindings` (reflection over `NHotkeyManager`, which accepts `Godot.Node owner`) without introducing new unadapted headless blockers for non-UI gameplay execution.

---

## 6. Primary Sources Cited

- Local `0.114.0` game files (read-only): `<SteamLibrary>/steamapps/common/Slay the Spire 2/release_info.json`, `data_sts2_windows_x86_64/sts2.dll`, `data_sts2_windows_x86_64/sts2.deps.json`, `<SteamLibrary>/steamapps/appmanifest_2868840.acf`, `<SteamLibrary>/steamapps/workshop/appworkshop_2868840.acf`.
- Local Workshop packages (read-only): `3737335127` (`BaseLib v3.4.8`, `BaseLibCompatibilityHelper v1.0.0`), `3747602295` (`STS2-RitsuLib v0.6.16`), `3747595039` (`MinionLib v0.7.0`), `3747531952` (`RandomForeseer v0.16.1`), `3790899961` (`CombatSolver v0.51.9`), `3783150604` (`CrossVersionCompat v0.10.1`).
- Upstream GitHub commits & releases:
  - `Alchyr/BaseLib-StS2`: release `v3.4.8` (`6fc4adb7`, `2026-11-12`).
  - `BAKAOLC/STS2-RitsuLib`: release `v0.6.16` (`d1e06656`, `2026-11-25`) and `0.114.0` compatibility commit `cbb0af3f` (`2026-11-19`).
  - `FuYnAloft/MinionLib`: `0.114` adaptation commit `42125c46` (`2026-11-26`) vs. `0.113` commit `bb3e420e` (`2026-11-13`).
- Repository baseline & adapter files:
  - [`docs/research/STS2_0113_GAME_INPUT_RESEARCH.md`](STS2_0113_GAME_INPUT_RESEARCH.md)
  - [`docs/reports/phase0-1-01131-freeze.md`](../reports/phase0-1-01131-freeze.md)
  - [`docs/architecture/DEFENSE_BOUNDARY_POLICY.md`](../architecture/DEFENSE_BOUNDARY_POLICY.md)
  - [`tools/native-run/GameBootstrap.cs`](../../tools/native-run/GameBootstrap.cs)
  - [`tools/native-run/HeadlessGodot.cs`](../../tools/native-run/HeadlessGodot.cs)
  - [`tools/native-run/build-native-run.ps1`](../../tools/native-run/build-native-run.ps1)
  - [`tools/native-run/NativeHost.cs`](../../tools/native-run/NativeHost.cs)
  - [`tools/native-run/NativeLifecycle.cs`](../../tools/native-run/NativeLifecycle.cs)
  - [`tools/native-run/NativeReflections.cs`](../../tools/native-run/NativeReflections.cs)
  - [`tools/native-run/NativeFoundationModLoop.cs`](../../tools/native-run/NativeFoundationModLoop.cs)
  - [`tools/native-run/MinionNativeModLoop.cs`](../../tools/native-run/MinionNativeModLoop.cs)
  - [`tools/native-run/run-native-slice.ps1`](../../tools/native-run/run-native-slice.ps1)
  - [`tools/mod-worker/Program.cs`](../../tools/mod-worker/Program.cs)
  - [`src/SimulatorLab.Core/Mods/ModCatalog.cs`](../../src/SimulatorLab.Core/Mods/ModCatalog.cs)
  - [`src/SimulatorLab.Core/Mods/DependencyResolver.cs`](../../src/SimulatorLab.Core/Mods/DependencyResolver.cs)
  - [`src/SimulatorLab.Core/Mods/GodotNativeApiDependencyPrediction.cs`](../../src/SimulatorLab.Core/Mods/GodotNativeApiDependencyPrediction.cs)
